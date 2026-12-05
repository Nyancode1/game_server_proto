using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

// Asks the home router (UPnP Internet Gateway Device) to forward a TCP port to this PC, so a friend on another
// network can join without anyone opening the router's admin page. Plain SSDP + SOAP: no extra packages.
// Only works when the router has UPnP turned on and this PC is behind exactly one router.
internal sealed class UpnpPortMapper : IAsyncDisposable
{
    const string Description = "P90 Dodgeball";
    static readonly string[] Services = { "urn:schemas-upnp-org:service:WANIPConnection:2", "urn:schemas-upnp-org:service:WANIPConnection:1", "urn:schemas-upnp-org:service:WANPPPConnection:1" };
    readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
    string controlUrl, service, localIp;
    int port;
    bool mapped;

    internal string PublicIp { get; private set; }

    // Opens the mapping, keeps it alive, and removes it when the token is cancelled. Never throws: a failed
    // UPnP request only means friends on other networks cannot join, while LAN play keeps working.
    internal async Task Run(int port, CancellationToken token)
    {
        this.port = port;
        try
        {
            if (!await Discover(token)) { Console.WriteLine("P90_PUBLIC_FAILED router does not answer UPnP"); return; }
            // A 1 hour lease renewed every 30 minutes: if the server crashes, the router closes the port by itself.
            int lease = 3600;
            string error = await Map(lease, token);
            if (error != null && error.Contains("725")) { lease = 0; error = await Map(0, token); }   // OnlyPermanentLeasesSupported
            if (error != null) { Console.WriteLine("P90_PUBLIC_FAILED " + error); return; }
            mapped = true;
            PublicIp = Match(await Soap("GetExternalIPAddress", "", token), "NewExternalIPAddress");
            bool privateWan = PublicIp == null || IsPrivate(PublicIp);
            Console.WriteLine(privateWan
                ? "P90_PUBLIC_FAILED router WAN address " + (PublicIp ?? "unknown") + " is private (double router or carrier NAT)"
                : "P90_PUBLIC " + PublicIp + ":" + port);
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMinutes(30), token);
                if (lease > 0) await Map(lease, token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is HttpRequestException || e is SocketException || e is IOException || e is TimeoutException)
        { Console.WriteLine("P90_PUBLIC_FAILED " + e.Message); }
    }

    public async ValueTask DisposeAsync()
    {
        if (mapped)
        {
            try
            {
                using var quick = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                await Soap("DeletePortMapping", "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + port + "</NewExternalPort><NewProtocol>TCP</NewProtocol>", quick.Token);
                Console.WriteLine("UPnP port " + port + " closed");
            }
            catch (Exception e) { Console.Error.WriteLine("UPnP port " + port + " not closed (the 1 hour lease will expire): " + e.Message); }
        }
        http.Dispose();
    }

    Task<string> Map(int lease, CancellationToken token) => SoapError("AddPortMapping",
        "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + port + "</NewExternalPort><NewProtocol>TCP</NewProtocol>" +
        "<NewInternalPort>" + port + "</NewInternalPort><NewInternalClient>" + localIp + "</NewInternalClient>" +
        "<NewEnabled>1</NewEnabled><NewPortMappingDescription>" + Description + "</NewPortMappingDescription>" +
        "<NewLeaseDuration>" + lease + "</NewLeaseDuration>", token);

    async Task<bool> Discover(CancellationToken token)
    {
        // Ask from every adapter that has a default gateway (a VPN or virtual adapter would otherwise swallow the
        // multicast), both by multicast and directly to the gateway: some routers only answer one of the two.
        byte[] search = Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\n\r\n");
        var routes = new List<(IPAddress local, IPAddress gateway)>();
        foreach (var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
            var props = nic.GetIPProperties();
            var gateway = props.GatewayAddresses.Select(g => g.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
            var local = props.UnicastAddresses.Select(u => u.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
            if (gateway != null && local != null) routes.Add((local, gateway));
        }
        if (routes.Count == 0) routes.Add((IPAddress.Any, null));
        var sockets = routes.Select(r => (route: r, udp: new UdpClient(new IPEndPoint(r.local, 0)))).ToList();
        try
        {
            var multicast = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                foreach (var (route, udp) in sockets)
                {
                    try { await udp.SendAsync(search, search.Length, multicast); } catch (SocketException) { }
                    if (route.gateway != null) try { await udp.SendAsync(search, search.Length, new IPEndPoint(route.gateway, 1900)); } catch (SocketException) { }
                }
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(token);
                wait.CancelAfter(TimeSpan.FromSeconds(2.5));
                var listeners = sockets.Select(x => Listen(x.udp, wait.Token)).ToList();
                while (listeners.Count > 0)
                {
                    var done = await Task.WhenAny(listeners);
                    listeners.Remove(done);
                    if (await done) return true;
                }
            }
            return false;
        }
        finally { foreach (var x in sockets) x.udp.Dispose(); }

        async Task<bool> Listen(UdpClient udp, CancellationToken wait)
        {
            try
            {
                while (true)
                {
                    var reply = await udp.ReceiveAsync(wait);
                    string location = Regex.Match(Encoding.ASCII.GetString(reply.Buffer), @"(?im)^location:\s*(\S+)").Groups[1].Value;
                    if (location.Length > 0 && await ReadDescription(new Uri(location), token)) return true;
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { return false; }
            catch (Exception e) when (e is HttpRequestException || e is SocketException || e is UriFormatException) { return false; }
        }
    }

    async Task<bool> ReadDescription(Uri location, CancellationToken token)
    {
        string xml = await http.GetStringAsync(location, token);
        foreach (string candidate in Services)
        {
            var block = Regex.Match(xml, "<serviceType>" + Regex.Escape(candidate) + "</serviceType>.*?<controlURL>([^<]+)</controlURL>", RegexOptions.Singleline);
            if (!block.Success) continue;
            service = candidate;
            controlUrl = new Uri(location, block.Groups[1].Value.Trim()).ToString();
            // The address this PC uses to reach the router is the one the router must forward to.
            using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            probe.Connect(location.Host, location.Port);
            localIp = ((IPEndPoint)probe.LocalEndPoint).Address.ToString();
            return true;
        }
        return false;
    }

    async Task<string> SoapError(string action, string body, CancellationToken token)
    {
        try { await Soap(action, body, token); return null; }
        catch (HttpRequestException e) { return e.Message; }
    }

    async Task<string> Soap(string action, string body, CancellationToken token)
    {
        string envelope = "<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body>" +
            "<u:" + action + " xmlns:u=\"" + service + "\">" + body + "</u:" + action + "></s:Body></s:Envelope>";
        using var request = new HttpRequestMessage(HttpMethod.Post, controlUrl) { Content = new StringContent(envelope, Encoding.UTF8, "text/xml") };
        request.Headers.TryAddWithoutValidation("SOAPAction", "\"" + service + "#" + action + "\"");
        using var response = await http.SendAsync(request, token);
        string text = await response.Content.ReadAsStringAsync(token);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(action + " refused: UPnP error " + (Match(text, "errorCode") ?? ((int)response.StatusCode).ToString()) + " " + (Match(text, "errorDescription") ?? ""));
        return text;
    }

    static string Match(string xml, string tag)
    {
        var m = Regex.Match(xml, "<(?:\\w+:)?" + tag + ">([^<]*)</");
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    static bool IsPrivate(string ip)
    {
        if (!IPAddress.TryParse(ip, out var a)) return true;
        byte[] b = a.GetAddressBytes();
        return b[0] == 10 || b[0] == 127 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) || b[0] == 0;
    }
}

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace DodgeballPrototype
{
    [Serializable]
    public struct V3
    {
        public float x, y, z;
        public V3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public float Length { get { return (float)Math.Sqrt(x * x + y * y + z * z); } }
        public V3 Normalized { get { float n = Length; return n > .0001f ? this / n : new V3(); } }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static V3 operator *(V3 a, float n) { return new V3(a.x * n, a.y * n, a.z * n); }
        public static V3 operator /(V3 a, float n) { return a * (1f / n); }
        public static float Dot(V3 a, V3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static V3 Cross(V3 a, V3 b) { return new V3(a.y*b.z-a.z*b.y, a.z*b.x-a.x*b.z, a.x*b.y-a.y*b.x); }
        public static V3 Lerp(V3 a, V3 b, float t) { return a + (b - a) * Clamp(t, 0, 1); }
        public static float Clamp(float n, float lo, float hi) { return Math.Max(lo, Math.Min(hi, n)); }
        public static bool Finite(float n) { return !float.IsNaN(n) && !float.IsInfinity(n); }
        public static V3 Forward(float yaw, float pitch = 0)
        {
            float a = yaw * (float)Math.PI / 180f, b = pitch * (float)Math.PI / 180f;
            return new V3((float)(Math.Sin(a)*Math.Cos(b)), -(float)Math.Sin(b), (float)(Math.Cos(a)*Math.Cos(b)));
        }
    }

    [Serializable]
    public class InputCommand
    {
        public int sequence;
        public float moveX, moveZ, yaw, pitch, aspect = 1.7778f;
        public V3 cameraPosition;
        public double clientTime;
        public bool jump, dash, catchBall, charge, throwBall, fake, punch, skill;
        // Right click while holding the ball: drop the current charge without throwing.
        public bool cancel;
    }

    [Serializable]
    public class PlayerState
    {
        public int id, hp = 2, wins, ack, throwCount, dashCount, catchCount, catchSuccessCount, feintCount, dodgeCount;
        public int punchCount, punchHitCount, skillCount;
        public string name = "PLAYER";
        public V3 position, dashDirection;
        public float yaw, pitch, verticalSpeed, dashLeft, dashCooldown, catchLeft, catchCooldown;
        public float stunLeft, charge, bonusLeft, fakeLeft, invulnerableLeft, throwLeft;
        public float punchLeft, punchCooldown, skillCooldown;
        // Wall cling: an airborne roll into a wall sticks to it; roll or jump again to launch along the look direction.
        public float clingLeft;
        // After a wall dash the player cannot grab a wall again for a moment (no endless wall dashing in a pit).
        public float wallCooldown;
        public V3 wallNormal;
        public int wallClings, wallDashCount, cancelCount;
        public bool wallDashing, throwCancelled;
        // Knockback from a shockwave: horizontal velocity that fades out over knockLeft seconds.
        public float knockLeft;
        // Daze after a hit: movement at DazeSpeed and no rolling until it runs out.
        public float dazeLeft;
        public V3 knockVelocity;
        public bool grounded = true, charging, catchArmed;
        // 2 vs 2: team 1 = cyan (south), team 2 = coral (north). ready = lobby ready flag.
        public int team = 1;
        public bool ready;
        // Rival fixed by lock-on while charging (0 = none). The HUD draws the lock ring on them.
        public int lockTarget;
        // Match counters for the results screen: hits landed with the ball, knockouts, passes to a teammate.
        public int hitCount, koCount, passCount;
        // Shown in the lobby and on the avatar. Sent by the client in its hello (kept on that PC, see Progress).
        public int level = 1, rankPoints, color, hat, trail;
        public double echoedTime;
    }

    [Serializable]
    public class BallState
    {
        // ground, held, flying, falling, pulled (gravity field), respawning
        public string mode = "ground";
        public int owner, thrower, target;
        // aim = smoothed point the locked curve bends toward
        public V3 position, velocity, curveStart, curveForward, aim;
        public float holdLeft, flightTime, pickupDelay, respawnLeft, power, curveProgress;
        // The player who was just punched cannot grab this ball back until lockoutLeft runs out.
        public int lockout;
        public float lockoutLeft;
        public bool bomb, curveInitialized;
        // Rally heat the ball was thrown with (0-3): faster and sharper the longer a rally lasts.
        public int heat;
        // Bounces since the ball last flew: the floor gives at most one extra bounce after an impact.
        public int bounces;
        // The gravity field pulls this ball to the spot its caster stood on.
        public V3 pullTo;
    }

    [Serializable]
    public class ChatLine
    {
        public int id, team;
        public string name, text;
    }

    [Serializable]
    public class WorldState
    {
        public int tick, round = 1, eventId, explosionId, explosionOwner;
        public V3 explosionPosition;
        public float explosionTime;
        // Gravity field event: id increases on every cast so clients play the effect once.
        public int fieldId, fieldOwner;
        public V3 fieldPosition;
        public float fieldTime;
        public bool fieldStole;
        // Rally: throws that alternate between the two players. Reset by any damage or a new round.
        public int rally, rallyThrower;
        // Ball bounce event (walls, floor, players): clients play the thud once per id.
        public int bounceId;
        public float bounceSpeed;
        public V3 bouncePosition;
        // Shockwave event: a point-blank hit blasts nearby players away. Clients draw it once per id.
        public int shockId;
        public V3 shockPosition;
        public float shockTime;
        public float time, roundTime, phaseLeft;
        // waiting (room lobby), countdown, playing, roundOver, matchOver
        public string phase = "waiting", notice = "WAITING FOR PLAYERS";
        public PlayerState[] players = new PlayerState[0];
        public BallState ball = new BallState();
        // Second ball, only used when the room plays with two balls (mode "off" otherwise).
        public BallState ball2 = new BallState{mode="off"};
        // Room settings (host): balls 1-2, rounds needed to win 1-3, ranked on/off.
        public int hostId, ballCount = 1, roundsToWin = 2;
        // Map being played (ArenaMap.Layouts index) and the host's pick: a map index, or -1 for a random map each match.
        public int map, mapChoice;
        // Ball model (Cosmetics.Balls index) the host picked for the room.
        public int ballSkin;
        // Room size the host allows (2-4).
        public int capacity = 4;
        public bool ranked = true;
        // Team round wins, and the team that won the last finished match (matchId counts finished matches).
        public int winsA, winsB, matchId, winnerTeam;
        public int chatId;
        public ChatLine[] chat = new ChatLine[0];
    }

    [Serializable]
    public class Packet
    {
        public string type, name, error;
        public int protocol = 1, localId;
        // type "lobby": command (ready, team, move, kick, host, shuffle, balance, balls, rounds, ranked, capacity, start, chat)
        public string command, text;
        public int target, value;
        // hello: the player's local profile (level, rank points, cosmetics).
        public int level, rankPoints, color, hat, trail;
        public InputCommand input;
        public WorldState world;
    }

    // A TCP Read is not a message. Both ends use a 4-byte little-endian length prefix.
    public static class WireProtocol
    {
        public const int MaxFrame = 65536;
        public static byte[] Frame(string json)
        {
            byte[] body = System.Text.Encoding.UTF8.GetBytes(json);
            if (body.Length < 1 || body.Length > MaxFrame) throw new IOException("Invalid message length");
            byte[] frame = new byte[body.Length + 4];
            int n = body.Length;
            for (int i = 0; i < 4; i++) frame[i] = (byte)(n >> (i * 8));
            Buffer.BlockCopy(body, 0, frame, 4, body.Length);
            return frame;
        }
        public static async Task<string> ReadAsync(Stream stream, CancellationToken cancellation)
        {
            byte[] header = new byte[4];
            if (!await ReadExactly(stream, header, cancellation).ConfigureAwait(false)) return null;
            int n = header[0] | header[1] << 8 | header[2] << 16 | header[3] << 24;
            if (n <= 0 || n > MaxFrame) throw new IOException("Invalid frame length");
            byte[] body = new byte[n];
            if (!await ReadExactly(stream, body, cancellation).ConfigureAwait(false)) throw new EndOfStreamException();
            return System.Text.Encoding.UTF8.GetString(body);
        }
        static async Task<bool> ReadExactly(Stream stream, byte[] bytes, CancellationToken cancellation)
        {
            int count = 0;
            while (count < bytes.Length)
            {
                int n = await stream.ReadAsync(bytes, count, bytes.Length - count, cancellation).ConfigureAwait(false);
                if (n == 0) return false;
                count += n;
            }
            return true;
        }
    }
}

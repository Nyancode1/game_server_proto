using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DodgeballPrototype.Editor
{
    public static class PrototypeBuilder
    {
        public const string ScenePath="Assets/DodgeballPrototype/Scenes/P90Arena.unity";
        [MenuItem("P90/Create or Open Arena")]
        public static void CreateScene()
        {
            if(File.Exists(ScenePath)){EditorSceneManager.OpenScene(ScenePath);return;}
            if(EditorSceneManager.GetActiveScene().isDirty)throw new System.InvalidOperationException("Save the current scene before creating the arena.");
            Directory.CreateDirectory("Assets/DodgeballPrototype/Resources");Directory.CreateDirectory("Assets/DodgeballPrototype/Scenes");
            if(!File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))TMP_PackageResourceImporter.ImportResources(true,false,false);
            string path="Assets/DodgeballPrototype/Resources/P90Surface.mat";
            if(!File.Exists(path))AssetDatabase.CreateAsset(new Material(Shader.Find("Universal Render Pipeline/Lit")),path);
            AssetDatabase.Refresh();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var arena=ArenaView.Build();
            // Persist each generated material so the scene and shader references survive reopening/building.
            Directory.CreateDirectory("Assets/DodgeballPrototype/Materials");int index=0;
            foreach(Material material in arena.GetComponentsInChildren<Renderer>().Select(r=>r.sharedMaterial).Distinct())
                AssetDatabase.CreateAsset(material,"Assets/DodgeballPrototype/Materials/Arena"+(index++)+".mat");
            new GameObject("P90 Game").AddComponent<DodgeballGame>();
            var camera=new GameObject("Main Camera");camera.tag="MainCamera";camera.AddComponent<Camera>();camera.AddComponent<AudioListener>();
            camera.transform.position=new Vector3(20,22,-22);camera.transform.LookAt(Vector3.zero);
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
            Debug.Log("P90 arena created. Press Play. Use HOST LOCAL to start the separate socket server.");
        }
        [MenuItem("P90/Build Windows Client")]
        public static void BuildClient()
        {
            if(!File.Exists(ScenePath))CreateScene();
            Directory.CreateDirectory("Builds/Dodgeball");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{ScenePath},locationPathName="Builds/Dodgeball/Dodgeball.exe",target=BuildTarget.StandaloneWindows64,
                options=BuildOptions.Development
            });
            string result=report.summary.result+" errors="+report.summary.totalErrors;
            Directory.CreateDirectory("Temp/P90");File.WriteAllText("Temp/P90/build-result.txt",result);
            if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new System.Exception(result);
            Debug.Log("P90 client build succeeded: Builds/Dodgeball/Dodgeball.exe");
        }
        public static void ScheduleBuild(){EditorApplication.delayCall+=BuildClient;}
    }

    // Unity invokes these callbacks for both Build Profiles / Build And Run and our P90 menu.
    public sealed class PrototypeBuildPackaging : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder { get { return 0; } }
        public void OnPreprocessBuild(BuildReport report)
        {
            if(report.summary.platform!=BuildTarget.StandaloneWindows64)return;
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            var info=new System.Diagnostics.ProcessStartInfo("dotnet","publish \""+Path.Combine(root,"Server","Dodgeball.Server.csproj")+"\" -c Release -p:PublishProfile=WindowsStandalone --nologo")
            {
                WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,
                WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true
            };
            try
            {
                using(var process=System.Diagnostics.Process.Start(info))
                {
                    var output=process.StandardOutput.ReadToEndAsync();
                    var error=process.StandardError.ReadToEndAsync();
                    if(!process.WaitForExit(180000))
                    {
                        process.Kill();
                        throw new BuildFailedException("P90 server publish timed out. Run dotnet publish Server/Dodgeball.Server.csproj -c Release -p:PublishProfile=WindowsStandalone and check its output.");
                    }
                    string log=output.GetAwaiter().GetResult()+error.GetAwaiter().GetResult();
                    if(process.ExitCode!=0)throw new BuildFailedException("P90 self-contained server publish failed:\n"+log);
                    ValidatePublishedServer(Path.Combine(root,"Server","publish","win-x64"));
                    Debug.Log("P90 dedicated server published with its own .NET runtime.");
                }
            }
            catch(System.ComponentModel.Win32Exception e)
            {
                throw new BuildFailedException("P90 requires the .NET 10 SDK on the build PC. Could not launch dotnet: "+e.Message);
            }
        }
        public void OnPostprocessBuild(BuildReport report)
        {
            if(report.summary.platform!=BuildTarget.StandaloneWindows64)return;
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            string source=Path.Combine(root,"Server","publish","win-x64");
            string destination=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report.summary.outputPath)),"Server");
            ValidatePublishedServer(source);
            Directory.CreateDirectory(destination);
            try
            {
                foreach(string file in Directory.GetFiles(source,"*",SearchOption.AllDirectories))
                {
                    string target=Path.Combine(destination,file.Substring(source.Length+1));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(file,target,true);
                }
                ValidatePublishedServer(destination);
            }
            catch(IOException e)
            {
                throw new BuildFailedException("Could not package the P90 server. Close the server running from the output folder and rebuild. "+e.Message);
            }
            Debug.Log("P90 dedicated server included: "+destination);
            string output=Path.GetFullPath(report.summary.outputPath);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(output),"Play-Fullscreen.cmd"),
                "@echo off\r\nstart \"\" \"%~dp0"+Path.GetFileName(output)+"\" -screen-fullscreen 1 -window-mode borderless\r\n");
        }
        static void ValidatePublishedServer(string folder)
        {
            // Refuse to ship the small framework-dependent build by mistake.
            foreach(string file in new[]{"Dodgeball.Server.exe","Dodgeball.Server.dll","Dodgeball.Server.runtimeconfig.json","hostfxr.dll","hostpolicy.dll","coreclr.dll","System.Private.CoreLib.dll"})
                if(!File.Exists(Path.Combine(folder,file)))throw new BuildFailedException("Incomplete self-contained server: missing "+file+" in "+folder);
            string config=File.ReadAllText(Path.Combine(folder,"Dodgeball.Server.runtimeconfig.json"));
            if(!config.Contains("\"includedFrameworks\"")||config.Contains("\"framework\"")||config.Contains("\"frameworks\""))
                throw new BuildFailedException("Server still requires an installed .NET runtime: "+folder);
        }
    }
}

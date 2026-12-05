using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DodgeballPrototype
{
    // Player options, saved in PlayerPrefs and applied on start. Read by the HUD settings panel,
    // GameAudio (volumes) and DodgeballGame (mouse sensitivity).
    public static class GameSettings
    {
        public static readonly string[] WindowModes={"FULLSCREEN","BORDERLESS","WINDOWED"};
        public static readonly int[] FrameLimits={60,90,120,144,240,0};

        public static int WindowMode {get;private set;}
        public static int ResolutionIndex {get;private set;}
        public static int FrameLimitIndex {get;private set;}
        public static bool VSync {get;private set;}
        public static float MasterVolume {get;private set;}
        public static float MusicVolume {get;private set;}
        public static float EffectsVolume {get;private set;}
        public static float Sensitivity {get;private set;}
        public static event System.Action Changed;

        static List<Vector2Int> resolutions;
        public static IReadOnlyList<Vector2Int> Resolutions
        {
            get
            {
                if(resolutions==null)
                {
                    resolutions=Screen.resolutions.Select(r=>new Vector2Int(r.width,r.height)).Where(r=>r.x>=1024&&r.y>=600).Distinct().OrderBy(r=>r.x*r.y).ToList();
                    if(resolutions.Count==0)resolutions.Add(new Vector2Int(Screen.currentResolution.width,Screen.currentResolution.height));
                }
                return resolutions;
            }
        }

        public static void Load()
        {
            WindowMode=Mathf.Clamp(PlayerPrefs.GetInt("P90.WindowMode",Screen.fullScreenMode==FullScreenMode.Windowed?2:1),0,2);
            var native=new Vector2Int(Screen.currentResolution.width,Screen.currentResolution.height);
            int nativeIndex=Mathf.Max(0,IndexOf(native));
            ResolutionIndex=Mathf.Clamp(PlayerPrefs.GetInt("P90.Resolution",nativeIndex),0,Resolutions.Count-1);
            FrameLimitIndex=Mathf.Clamp(PlayerPrefs.GetInt("P90.FrameLimit",1),0,FrameLimits.Length-1);
            VSync=PlayerPrefs.GetInt("P90.VSync",0)==1;
            MasterVolume=PlayerPrefs.GetFloat("P90.Master",.8f);
            MusicVolume=PlayerPrefs.GetFloat("P90.Music",.45f);
            EffectsVolume=PlayerPrefs.GetFloat("P90.Effects",.8f);
            Sensitivity=PlayerPrefs.GetFloat("P90.Sensitivity",1f);
        }

        static int IndexOf(Vector2Int r){for(int i=0;i<Resolutions.Count;i++)if(Resolutions[i]==r)return i;return -1;}

        public static string ResolutionLabel(int i){var r=Resolutions[Mathf.Clamp(i,0,Resolutions.Count-1)];return r.x+" x "+r.y;}
        public static string FrameLimitLabel(int i){return FrameLimits[i]==0?"UNLIMITED":FrameLimits[i]+" FPS";}

        public static void SetWindowMode(int v){WindowMode=(v%3+3)%3;Save();ApplyDisplay();}
        public static void SetResolution(int v){ResolutionIndex=(v%Resolutions.Count+Resolutions.Count)%Resolutions.Count;Save();ApplyDisplay();}
        public static void SetFrameLimit(int v){FrameLimitIndex=(v%FrameLimits.Length+FrameLimits.Length)%FrameLimits.Length;Save();ApplyDisplay();}
        public static void SetVSync(bool v){VSync=v;Save();ApplyDisplay();}
        public static void SetMaster(float v){MasterVolume=Mathf.Clamp01(v);Save();}
        public static void SetMusic(float v){MusicVolume=Mathf.Clamp01(v);Save();}
        public static void SetEffects(float v){EffectsVolume=Mathf.Clamp01(v);Save();}
        public static void SetSensitivity(float v){Sensitivity=Mathf.Clamp(v,.2f,3f);Save();}

        static void Save()
        {
            try
            {
                PlayerPrefs.SetInt("P90.WindowMode",WindowMode);PlayerPrefs.SetInt("P90.Resolution",ResolutionIndex);
                PlayerPrefs.SetInt("P90.FrameLimit",FrameLimitIndex);PlayerPrefs.SetInt("P90.VSync",VSync?1:0);
                PlayerPrefs.SetFloat("P90.Master",MasterVolume);PlayerPrefs.SetFloat("P90.Music",MusicVolume);
                PlayerPrefs.SetFloat("P90.Effects",EffectsVolume);PlayerPrefs.SetFloat("P90.Sensitivity",Sensitivity);
                PlayerPrefs.Save();
            }
            catch(PlayerPrefsException){}
            Changed?.Invoke();
        }

        // Command-line windows (the local test client opens a 1100x720 window) keep their own size.
        public static void ApplyDisplay(bool resizeWindow=true)
        {
            if(resizeWindow&&!Application.isEditor)
            {
                var mode=WindowMode==0?FullScreenMode.ExclusiveFullScreen:WindowMode==1?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed;
                var r=Resolutions[ResolutionIndex];
                if(mode==FullScreenMode.Windowed)
                {
                    // A window as large as the desktop has no visible frame; keep it a little smaller.
                    var desk=Screen.currentResolution;
                    if(r.x>=desk.width||r.y>=desk.height){r=new Vector2Int(Mathf.RoundToInt(desk.width*.8f),Mathf.RoundToInt(desk.height*.8f));}
                }
                Screen.SetResolution(r.x,r.y,mode);
            }
            QualitySettings.vSyncCount=VSync?1:0;
            Application.targetFrameRate=VSync?-1:FrameLimits[FrameLimitIndex]==0?-1:FrameLimits[FrameLimitIndex];
        }
    }
}

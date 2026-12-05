using System;
using System.Collections.Generic;
using UnityEngine;

namespace DodgeballPrototype
{
    // Interface text. One file per language in Resources/Localization (ko.txt, en.txt), one "key=value" per line,
    // "\n" for a line break, "#" for comments. Korean is the default; the choice is saved in PlayerPrefs.
    // Missing keys fall back to English, then to the key itself, so an unfinished translation never shows blank.
    public static class Loc
    {
        public static readonly string[] Languages={"ko","en"};
        public static string Language {get;private set;}
        public static event Action Changed;
        static Dictionary<string,string> table,english;

        public static void Load()
        {
            Language=PlayerPrefs.GetString("P90.Language","ko");
            if(Array.IndexOf(Languages,Language)<0)Language="ko";
            table=Read(Language);english=Language=="en"?table:Read("en");
        }

        public static void Set(string language)
        {
            if(Array.IndexOf(Languages,language)<0||language==Language)return;
            try{PlayerPrefs.SetString("P90.Language",language);PlayerPrefs.Save();}catch(PlayerPrefsException){}
            Language=language;table=Read(language);english=language=="en"?table:Read("en");
            Changed?.Invoke();
        }

        public static string T(string key)
        {
            if(table==null)Load();
            if(table.TryGetValue(key,out string value)||english.TryGetValue(key,out value))return value;
            return key;
        }
        public static string F(string key,params object[] args){return string.Format(T(key),args);}

        static Dictionary<string,string> Read(string language)
        {
            var result=new Dictionary<string,string>();
            var asset=Resources.Load<TextAsset>("Localization/"+language);
            if(!asset){Debug.LogWarning("Missing language file Resources/Localization/"+language+".txt");return result;}
            foreach(string raw in asset.text.Split('\n'))
            {
                string line=raw.TrimEnd('\r');
                if(line.Length==0||line[0]=='#')continue;
                int split=line.IndexOf('=');if(split<=0)continue;
                result[line.Substring(0,split).Trim()]=line.Substring(split+1).Replace("\\n","\n");
            }
            return result;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TurboVerse
{
    [Serializable]
    public struct LeaderboardEntry
    {
        public string Initials;
        public int Score, Level, Played;
        public string Date;
    }

    /// <summary>Local top-10 leaderboard. Nothing is stored until the player consents; revoking consent deletes the data.</summary>
    public sealed class Leaderboard
    {
        public const int Size = 10, MaxScore = 999999999;
        private const string ConsentKey = "turbo.leaderboard.consent", DataKey = "turbo.leaderboard.v1";
        public static string FilePath=>Path.Combine(Application.persistentDataPath,"turboverse-leaderboard.json");
        private readonly List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
        public IReadOnlyList<LeaderboardEntry> Entries => entries;
        public bool? Consent { get; private set; }
        public string LastError { get; private set; } = string.Empty;

        [Serializable] private sealed class Store { public int Version = 1; public List<LeaderboardEntry> Entries = new List<LeaderboardEntry>(); }

        public static bool ValidInitials(string value)
        {
            if (value == null || value.Length != 3) return false;
            foreach (var c in value) if (!(c >= 'A' && c <= 'Z' || c >= '0' && c <= '9')) return false;
            return true;
        }

        public bool Qualifies(int score)
        {
            if (score <= 0) return false;
            return entries.Count < Size || score > entries[entries.Count - 1].Score;
        }

        public bool Add(string initials, int score, int level, int played, DateTime when)
        {
            initials = initials?.ToUpperInvariant();
            score = Mathf.Clamp(score, 0, MaxScore);
            if (Consent != true || !ValidInitials(initials) || !Qualifies(score)) return false;
            foreach (var e in entries) if (e.Initials == initials && e.Score == score) return false;
            var entry=new LeaderboardEntry { Initials = initials, Score = score, Level = Mathf.Clamp(level, 1, 20), Played = Mathf.Max(1, played), Date = when.ToString("yyyy-MM-dd HH:mm") };
            entries.Add(entry);
            entries.Sort((a, b) => b.Score.CompareTo(a.Score));
            LeaderboardEntry? removed=null;
            if(entries.Count>Size){removed=entries[Size];entries.RemoveAt(Size);}
            if(Save())return true;
            entries.Remove(entry);if(removed.HasValue)entries.Add(removed.Value);
            return false;
        }

        public void SetConsent(bool value)
        {
            Consent = value;
            string deleteError=null;
            if (!value)
            {
                entries.Clear();PlayerPrefs.DeleteKey(DataKey);
                try{if(File.Exists(FilePath))File.Delete(FilePath);}
                catch(Exception exception){deleteError="LEADERBOARD DELETE FAILED: "+exception.Message;}
            }
            PlayerPrefs.SetInt(ConsentKey, value ? 1 : 0);
            Save();
            if(deleteError!=null)LastError=deleteError;
        }

        public void Load()
        {
            entries.Clear();
            Consent = PlayerPrefs.HasKey(ConsentKey) ? PlayerPrefs.GetInt(ConsentKey) == 1 : (bool?)null;
            if (Consent != true) return;
            try
            {
                var json=File.Exists(FilePath)?File.ReadAllText(FilePath):PlayerPrefs.GetString(DataKey,"{}");
                var store = JsonUtility.FromJson<Store>(json);
                if (store?.Entries == null) return;
                foreach (var e in store.Entries)
                    if (ValidInitials(e.Initials) && e.Score > 0 && e.Score <= MaxScore && entries.Count < Size) entries.Add(e);
                entries.Sort((a, b) => b.Score.CompareTo(a.Score));
            }
            catch (Exception exception) { LastError = "LEADERBOARD READ FAILED: " + exception.Message; entries.Clear(); }
        }

        private bool Save()
        {
            try
            {
                if(Consent==true&&entries.Count>0)
                {
                    var path=FilePath;var folder=Path.GetDirectoryName(path);
                    if(!Directory.Exists(folder))Directory.CreateDirectory(folder);
                    var json=JsonUtility.ToJson(new Store{Entries=entries});
                    var temp=path+".tmp";File.WriteAllText(temp,json);
                    if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
                    PlayerPrefs.DeleteKey(DataKey);
                }
                PlayerPrefs.Save();
                LastError = string.Empty;
                return true;
            }
            catch (Exception exception) { LastError = "LEADERBOARD SAVE FAILED: " + exception.Message;return false; }
        }
    }
}

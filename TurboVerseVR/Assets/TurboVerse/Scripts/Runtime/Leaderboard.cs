using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace TurboVerse
{
    public enum LeaderboardCategory { Campaign,Daily,Endless }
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
        private readonly Dictionary<LeaderboardCategory,List<LeaderboardEntry>> entriesByCategory=
            new Dictionary<LeaderboardCategory,List<LeaderboardEntry>>
            {
                {LeaderboardCategory.Campaign,new List<LeaderboardEntry>()},
                {LeaderboardCategory.Daily,new List<LeaderboardEntry>()},
                {LeaderboardCategory.Endless,new List<LeaderboardEntry>()}
            };
        public LeaderboardCategory Category { get; set; } = LeaderboardCategory.Campaign;
        public IReadOnlyList<LeaderboardEntry> Entries => entriesByCategory[Category];
        public bool? Consent { get; private set; }
        public string LastError { get; private set; } = string.Empty;

        [Serializable] private sealed class Store
        {
            public int Version = 2;
            public List<LeaderboardEntry> Entries = new List<LeaderboardEntry>();
            public List<LeaderboardEntry> Daily = new List<LeaderboardEntry>();
            public List<LeaderboardEntry> Endless = new List<LeaderboardEntry>();
        }

        public static bool ValidInitials(string value)
        {
            if (value == null || value.Length != 3) return false;
            foreach (var c in value) if (!(c >= 'A' && c <= 'Z' || c >= '0' && c <= '9')) return false;
            return true;
        }

        public bool Qualifies(int score)
        {
            if (score <= 0 || score > MaxScore) return false;
            var entries=Entries;
            return entries.Count < Size || score > entries[entries.Count - 1].Score;
        }

        private static bool ValidEntry(LeaderboardEntry entry)
        {
            if(!ValidInitials(entry.Initials)||entry.Score<=0||entry.Score>MaxScore||entry.Level<1||entry.Level>20||entry.Played<1||entry.Played>entry.Level)return false;
            return DateTime.TryParseExact(entry.Date,new[]{"yyyy-MM-dd HH:mm","yyyy-MM-dd"},CultureInfo.InvariantCulture,DateTimeStyles.None,out _);
        }

        public bool Add(string initials, int score, int level, int played, DateTime when)
        {
            initials = initials?.ToUpperInvariant();
            if (Consent != true || !ValidInitials(initials) || !Qualifies(score) || level<1 || level>20 || played<1 || played>level) return false;
            var entries=entriesByCategory[Category];
            foreach (var e in entries) if (e.Initials == initials && e.Score == score) return false;
            var entry=new LeaderboardEntry { Initials = initials, Score = score, Level = level, Played = played, Date = when.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture) };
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
                foreach(var category in entriesByCategory.Values)category.Clear();
                PlayerPrefs.DeleteKey(DataKey);
                try{if(File.Exists(FilePath))File.Delete(FilePath);}
                catch(Exception exception){deleteError="LEADERBOARD DELETE FAILED: "+exception.Message;}
            }
            PlayerPrefs.SetInt(ConsentKey, value ? 1 : 0);
            Save();
            if(deleteError!=null)LastError=deleteError;
        }

        public void Load()
        {
            foreach(var category in entriesByCategory.Values)category.Clear();
            Consent = PlayerPrefs.HasKey(ConsentKey) ? PlayerPrefs.GetInt(ConsentKey) == 1 : (bool?)null;
            if (Consent != true) return;
            try
            {
                var json=File.Exists(FilePath)?File.ReadAllText(FilePath):PlayerPrefs.GetString(DataKey,"{}");
                var store = JsonUtility.FromJson<Store>(json);
                if (store == null) return;
                LoadCategory(LeaderboardCategory.Campaign,store.Entries);
                LoadCategory(LeaderboardCategory.Daily,store.Daily);
                LoadCategory(LeaderboardCategory.Endless,store.Endless);
            }
            catch (Exception exception)
            {
                LastError = "LEADERBOARD READ FAILED: " + exception.Message;
                foreach(var category in entriesByCategory.Values)category.Clear();
            }
        }
        private void LoadCategory(LeaderboardCategory category,List<LeaderboardEntry> source)
        {
            var entries=entriesByCategory[category];
            if(source==null)return;
            foreach(var e in source)
                if(ValidEntry(e)&&!entries.Exists(old=>old.Initials==e.Initials&&old.Score==e.Score))entries.Add(e);
            entries.Sort((a,b)=>b.Score.CompareTo(a.Score));
            if(entries.Count>Size)entries.RemoveRange(Size,entries.Count-Size);
        }

        private bool Save()
        {
            try
            {
                var campaign=entriesByCategory[LeaderboardCategory.Campaign];
                var daily=entriesByCategory[LeaderboardCategory.Daily];
                var endless=entriesByCategory[LeaderboardCategory.Endless];
                if(Consent==true&&(campaign.Count>0||daily.Count>0||endless.Count>0))
                {
                    var path=FilePath;var folder=Path.GetDirectoryName(path);
                    if(!Directory.Exists(folder))Directory.CreateDirectory(folder);
                    var json=JsonUtility.ToJson(new Store{Entries=campaign,Daily=daily,Endless=endless});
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

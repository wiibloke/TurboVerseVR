using System;
using System.IO;
using NUnit.Framework;
using TurboVerse;
using UnityEngine;

public sealed class LeaderboardTests
{
    private const string ConsentKey = "turbo.leaderboard.consent", DataKey = "turbo.leaderboard.v1";
    private string savedData,savedFile; private int savedConsent; private bool hadData, hadConsent,hadFile;

    [SetUp]
    public void Backup()
    {
        hadData = PlayerPrefs.HasKey(DataKey); savedData = PlayerPrefs.GetString(DataKey);
        hadConsent = PlayerPrefs.HasKey(ConsentKey); savedConsent = PlayerPrefs.GetInt(ConsentKey);
        PlayerPrefs.DeleteKey(DataKey); PlayerPrefs.DeleteKey(ConsentKey);
        hadFile=File.Exists(Leaderboard.FilePath);savedFile=hadFile?File.ReadAllText(Leaderboard.FilePath):null;
        if(hadFile)File.Delete(Leaderboard.FilePath);
    }

    [TearDown]
    public void Restore()
    {
        if (hadData) PlayerPrefs.SetString(DataKey, savedData); else PlayerPrefs.DeleteKey(DataKey);
        if (hadConsent) PlayerPrefs.SetInt(ConsentKey, savedConsent); else PlayerPrefs.DeleteKey(ConsentKey);
        if(File.Exists(Leaderboard.FilePath))File.Delete(Leaderboard.FilePath);
        if(hadFile)File.WriteAllText(Leaderboard.FilePath,savedFile);
        PlayerPrefs.Save();
    }

    [Test]
    public void NothingIsStoredWithoutConsent()
    {
        var board = new Leaderboard(); board.Load();
        Assert.IsNull(board.Consent);
        Assert.IsFalse(board.Add("ABC", 500, 1, 1, DateTime.Now));
        Assert.IsFalse(PlayerPrefs.HasKey(DataKey));
        Assert.IsFalse(File.Exists(Leaderboard.FilePath));
    }

    [Test]
    public void KeepsTopTenSortedAndRejectsInvalidInitials()
    {
        var board = new Leaderboard(); board.Load(); board.SetConsent(true);
        Assert.IsFalse(board.Add("AB", 100, 1, 1, DateTime.Now));
        Assert.IsFalse(board.Add("A!C", 100, 1, 1, DateTime.Now));
        for (var i = 1; i <= 12; i++) Assert.IsTrue(board.Add("P" + (i % 10) + "X", i * 100, 1, 1, DateTime.Now));
        Assert.AreEqual(Leaderboard.Size, board.Entries.Count);
        Assert.AreEqual(1200, board.Entries[0].Score);
        Assert.AreEqual(300, board.Entries[9].Score);
        Assert.IsFalse(board.Qualifies(200));
        Assert.IsTrue(File.Exists(Leaderboard.FilePath));
        StringAssert.Contains("\"Score\":1200",File.ReadAllText(Leaderboard.FilePath));
        Assert.IsFalse(PlayerPrefs.HasKey(DataKey));

        var reloaded = new Leaderboard(); reloaded.Load();
        Assert.AreEqual(Leaderboard.Size, reloaded.Entries.Count);
        Assert.AreEqual(1200, reloaded.Entries[0].Score);
    }

    [Test]
    public void RevokingConsentDeletesScores()
    {
        var board = new Leaderboard(); board.Load(); board.SetConsent(true);
        Assert.IsTrue(board.Add("TVR", 900, 3, 2, DateTime.Now));
        board.SetConsent(false);
        Assert.AreEqual(0, board.Entries.Count);
        Assert.IsFalse(PlayerPrefs.HasKey(DataKey));
        Assert.IsFalse(File.Exists(Leaderboard.FilePath));
        var reloaded = new Leaderboard(); reloaded.Load();
        Assert.AreEqual(false, reloaded.Consent);
        Assert.AreEqual(0, reloaded.Entries.Count);
    }

    [Test]
    public void CorruptDataIsIgnored()
    {
        PlayerPrefs.SetInt(ConsentKey, 1); PlayerPrefs.SetString(DataKey, "{not json");
        var board = new Leaderboard(); board.Load();
        Assert.AreEqual(0, board.Entries.Count);
    }
    [Test]
    public void LegacyPreferencesAreReadWhenTheGameFileDoesNotExist()
    {
        PlayerPrefs.SetInt(ConsentKey,1);
        PlayerPrefs.SetString(DataKey,"{\"Version\":1,\"Entries\":[{\"Initials\":\"OLD\",\"Score\":750,\"Level\":2,\"Played\":1,\"Date\":\"2026-01-01\"}]}");
        var board=new Leaderboard();board.Load();
        Assert.AreEqual(750,board.Entries[0].Score);
        Assert.IsTrue(board.Add("NEW",900,3,2,DateTime.Now));
        Assert.IsTrue(File.Exists(Leaderboard.FilePath));
        Assert.IsFalse(PlayerPrefs.HasKey(DataKey));
    }

    [Test]
    public void InvalidSavedFieldsAndDuplicateEntriesAreIgnored()
    {
        PlayerPrefs.SetInt(ConsentKey,1);
        PlayerPrefs.SetString(DataKey,"{\"Version\":1,\"Entries\":[{\"Initials\":\"BAD\",\"Score\":900,\"Level\":0,\"Played\":1,\"Date\":\"2026-01-01\"},{\"Initials\":\"BAD\",\"Score\":800,\"Level\":2,\"Played\":3,\"Date\":\"2026-01-01\"},{\"Initials\":\"BAD\",\"Score\":700,\"Level\":2,\"Played\":1,\"Date\":\"not a date\"},{\"Initials\":\"OK1\",\"Score\":600,\"Level\":2,\"Played\":1,\"Date\":\"2026-01-01\"},{\"Initials\":\"OK1\",\"Score\":600,\"Level\":2,\"Played\":1,\"Date\":\"2026-01-01\"}]}");
        var board=new Leaderboard();board.Load();
        Assert.AreEqual(1,board.Entries.Count);
        Assert.AreEqual("OK1",board.Entries[0].Initials);
        Assert.IsFalse(board.Add("BAD",950,0,1,DateTime.Now));
        Assert.IsFalse(board.Add("BAD",950,2,3,DateTime.Now));
    }

    [Test]
    public void InvalidAdditionsAreRejectedAndSavedScoresAreRankedAfterValidation()
    {
        PlayerPrefs.SetInt(ConsentKey,1);
        var entries=new System.Collections.Generic.List<string>();
        for(var i=0;i<12;i++)entries.Add("{\"Initials\":\"A"+i.ToString("D2")+"\",\"Score\":"+(100+i)+",\"Level\":20,\"Played\":1,\"Date\":\"2026-01-01\"}");
        entries.Add("{\"Initials\":\"BAD\",\"Score\":999999999,\"Level\":21,\"Played\":1,\"Date\":\"2026-01-01\"}");
        entries.Add("{\"Initials\":\"BAD\",\"Score\":999999998,\"Level\":3,\"Played\":4,\"Date\":\"2026-01-01\"}");
        entries.Add("{\"Initials\":\"BAD\",\"Score\":999999997,\"Level\":3,\"Played\":2,\"Date\":\"2026-02-30\"}");
        entries.Add("{\"Initials\":\"TOP\",\"Score\":999999999,\"Level\":20,\"Played\":20,\"Date\":\"2026-01-01 14:25\"}");
        PlayerPrefs.SetString(DataKey,"{\"Version\":1,\"Entries\":["+string.Join(",",entries)+"]}");
        var board=new Leaderboard();board.Load();
        Assert.AreEqual(Leaderboard.Size,board.Entries.Count);
        Assert.AreEqual("TOP",board.Entries[0].Initials);
        Assert.AreEqual(103,board.Entries[9].Score);
        Assert.IsFalse(board.Add("BAD",Leaderboard.MaxScore+1,20,1,DateTime.Now));
        Assert.IsFalse(board.Add("BAD",-1,20,1,DateTime.Now));
        Assert.IsFalse(board.Add("BAD",500,20,21,DateTime.Now));
        Assert.IsFalse(board.Qualifies(Leaderboard.MaxScore+1));
    }

    [Test]
    public void DailyAndEndlessCategoriesStoreSeparateTopTens()
    {
        var board=new Leaderboard();board.Load();board.SetConsent(true);
        board.Category=LeaderboardCategory.Daily;
        Assert.IsTrue(board.Add("DAY",1200,5,5,DateTime.Now));
        board.Category=LeaderboardCategory.Endless;
        Assert.IsTrue(board.Add("END",800,7,7,DateTime.Now));
        board.Category=LeaderboardCategory.Campaign;
        Assert.IsTrue(board.Add("CAM",600,3,3,DateTime.Now));
        var reloaded=new Leaderboard();reloaded.Load();
        reloaded.Category=LeaderboardCategory.Daily;
        Assert.AreEqual(1,reloaded.Entries.Count);
        Assert.AreEqual("DAY",reloaded.Entries[0].Initials);
        reloaded.Category=LeaderboardCategory.Endless;
        Assert.AreEqual("END",reloaded.Entries[0].Initials);
        reloaded.Category=LeaderboardCategory.Campaign;
        Assert.AreEqual("CAM",reloaded.Entries[0].Initials);
    }
}

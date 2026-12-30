using NUnit.Framework;
using TurboVerse;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResultTests
{
    [TestCase(150,30,300)] [TestCase(210,-30,-300)] [TestCase(180,0,0)] [TestCase(179.5f,1,10)] [TestCase(180.5f,0,0)] [TestCase(181,-1,-10)]
    public void TimeBonusRoundsAndAnimatesToItsFinalValue(float actual,int seconds,int points)
    {
        var bonus=new RaceResult(actual);
        Assert.AreEqual(seconds,bonus.Seconds);Assert.AreEqual(points,bonus.Points);
        Assert.AreEqual(seconds,bonus.Display.Remaining);
        if(seconds==0){Assert.IsTrue(bonus.Display.Complete);return;}
        Assert.That(bonus.Duration,Is.InRange(1.2f,4.5f));
        bonus.Tick(bonus.Duration/2);Assert.LessOrEqual(Mathf.Abs(bonus.Display.Remaining),Mathf.Abs(seconds));
        if(Mathf.Abs(seconds)>1)Assert.Less(Mathf.Abs(bonus.Display.Remaining),Mathf.Abs(seconds));
        bonus.Tick(bonus.Duration);Assert.IsTrue(bonus.Display.Complete);Assert.AreEqual(points,bonus.Display.Points);
    }
    [Test]
    public void ResultScoresBankImmediatelyAndRetryKeepsOnlyTheBankedRun()
    {
        var race=new RaceSimulation();race.Start(1,RaceMode.Campaign,1);race.AddPickup(100);race.CompleteLevel(TrackSchedule.Duration(1)-30);
        Assert.AreEqual(400,race.Score);Assert.AreEqual(100,race.DisplayedScore);
        race.AdvanceTimeBonus(2);Assert.AreEqual(400,race.DisplayedScore);
        race.Next();Assert.AreEqual(2,race.Level);Assert.AreEqual(400,race.BankedScore);Assert.AreEqual(400,race.Score);
        race.AddPickup(75);Assert.AreEqual(75,race.LevelScore);race.ApplyDamage(100);
        for(var i=0;i<80&&race.State!=RaceState.Over;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.AreEqual(RaceState.Over,race.State);Assert.AreEqual(75,race.LevelScore);
        race.Retry();Assert.AreEqual(2,race.Level);Assert.AreEqual(2,race.LevelsPlayed);Assert.AreEqual(400,race.Score);Assert.AreEqual(0,race.LevelScore);
        race.RestartCampaign();Assert.AreEqual(1,race.Level);Assert.AreEqual(1,race.LevelsPlayed);Assert.AreEqual(0,race.Score);
        race.Start(8,RaceMode.ExplicitLevel,1);Assert.AreEqual(0,race.BankedScore);Assert.AreEqual(1,race.LevelsPlayed);
    }
    [Test]
    public void FinalPromptWaitsAndGameOverPromptIsImmediateUnlessDenied()
    {
        var race=new RaceSimulation();race.Start(20);race.AddPickup(100);race.CompleteLevel(150);
        var board=new Leaderboard();var flow=new ResultFlow();
        flow.Tick(4.4f,race,board);Assert.IsFalse(flow.Prompt);
        flow.Tick(.2f,race,board);Assert.IsTrue(flow.Prompt);
        flow.Reset();race.Start(1);race.AddPickup(100);race.ApplyDamage(100);
        for(var i=0;i<80&&race.State!=RaceState.Over;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
        flow.Tick(0,race,board);Assert.IsTrue(flow.Prompt);
        var had=PlayerPrefs.HasKey("turbo.leaderboard.consent");var consent=PlayerPrefs.GetInt("turbo.leaderboard.consent");
        var hadFile=System.IO.File.Exists(Leaderboard.FilePath);var file=hadFile?System.IO.File.ReadAllText(Leaderboard.FilePath):null;
        flow.Reset();board.SetConsent(false);flow.Tick(0,race,board);Assert.IsFalse(flow.Prompt);
        if(had)PlayerPrefs.SetInt("turbo.leaderboard.consent",consent);else PlayerPrefs.DeleteKey("turbo.leaderboard.consent");
        if(hadFile)System.IO.File.WriteAllText(Leaderboard.FilePath,file);
    }
    [Test]
    public void ResultDockUsesTwoColumnsOnlyForOrdinaryCompletion()
    {
        var go=new GameObject("Result test");
        try
        {
            var hud=go.AddComponent<ArcadeHud>();hud.Build(Camera.main??new GameObject("Camera",typeof(Camera)).GetComponent<Camera>(),go.transform);
            var race=new RaceSimulation();race.Start(1);race.AddPickup(1976);race.CompleteLevel(TrackSchedule.Duration(1)-30);
            var flow=new ResultFlow();var board=new Leaderboard();
            hud.Result(race,flow,board,new[]{'A','A','A'},0,false);
            var root=go.transform.Find("Arcade HUD/Front menu/Result");
            Assert.IsTrue(root.Find("Result dock/Result right").gameObject.activeSelf);
            Assert.IsNotNull(root.Find("Result dock/Result right/Next course card/Next artwork").GetComponent<Graphic>());
            Assert.AreEqual("LEVEL COMPLETE",root.Find("Result dock/Result left/Result title").GetComponent<Text>().text);
            Assert.AreEqual("LEVEL SCORE: 001976 • TOTAL: 001976",root.Find("Result dock/Result left/Result score").GetComponent<Text>().text);
            race.AdvanceTimeBonus(2);hud.Result(race,flow,board,new[]{'A','A','A'},0,false);
            Assert.AreEqual("LEVEL SCORE: 002276 • TOTAL: 002276",root.Find("Result dock/Result left/Result score").GetComponent<Text>().text);
            race.Start(20);race.CompleteLevel(180);hud.Result(race,flow,board,new[]{'A','A','A'},0,false);
            Assert.IsFalse(root.Find("Result dock/Result right").gameObject.activeSelf);
            Assert.AreEqual("CAMPAIGN COMPLETE",root.Find("Result dock/Result left/Result title").GetComponent<Text>().text);
            race.Start(1);race.ApplyDamage(100);
            for(var i=0;i<80&&race.State!=RaceState.Over;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
            hud.Result(race,flow,board,new[]{'A','A','A'},0,false);
            Assert.AreEqual("GAME OVER",root.Find("Result dock/Result left/Result title").GetComponent<Text>().text);
            Assert.IsFalse(root.Find("Result dock/Result left/Result bonus").gameObject.activeSelf);
        }
        finally{Object.DestroyImmediate(go);}
    }
    [Test]
    public void GameOverDoesNotReportARoadJumpFailure()
    {
        var race=new RaceSimulation();race.Start(2);race.AccelerationAssist=Assist.Off;
        for(var i=0;i<120;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.AreEqual(RacePhase.Road,race.Phase);
        Assert.AreEqual(0,race.JumpHeight);
        race.ApplyDamage(100);
        for(var i=0;i<80&&race.State!=RaceState.Over;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.AreEqual(RaceState.Over,race.State);
    }

    [Test]
    public void OnlyRealCompletionUnlocksTheNextLevel()
    {
        var race=new RaceSimulation();race.Start(2,RaceMode.LevelPreviewDemo);
        race.CompleteLevel(120);Assert.AreEqual(1,race.Unlocked);
        race.Start(2,RaceMode.AttractDemo);
        race.CompleteLevel(120);Assert.AreEqual(1,race.Unlocked);
        race.Start(2,RaceMode.ExplicitLevel);
        race.CompleteLevel(120);Assert.AreEqual(3,race.Unlocked);
    }
}

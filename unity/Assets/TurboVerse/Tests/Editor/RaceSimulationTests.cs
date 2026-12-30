using NUnit.Framework;
using TurboVerse;

public sealed class RaceSimulationTests
{
    [Test]
    public void StartClampsTheCampaignLevelAndResetsTheRace()
    {
        var race = new RaceSimulation();
        race.Start(99);
        Assert.AreEqual(20, race.Level);
        Assert.AreEqual(0f, race.Distance);
        Assert.AreEqual(0, race.Score);
        race.Start(0);
        Assert.AreEqual(1, race.Level);
    }

    [Test]
    public void AccelerationBrakingAndSteeringStayWithinBounds()
    {
        var race = new RaceSimulation();
        race.Start(1);
        for (var index = 0; index < 100; index++)
            race.Step(0.05f, new RaceInput(1f, true, false, false));
        Assert.Greater(race.Speed, 25f);
        Assert.LessOrEqual(race.Lateral, RaceSimulation.RoadWidth * 0.5f - 1f);
        race.Step(0.05f, new RaceInput(0f, false, true, false));
        Assert.Less(race.Speed, 43f);
    }

    [Test]
    public void DamageRepairAndFirePickupsAreBounded()
    {
        var race = new RaceSimulation();
        race.ApplyDamage(150);
        Assert.AreEqual(100, race.Damage);
        race.Repair(40);
        Assert.AreEqual(60, race.Damage);
        race.AddPickup(50, 20);
        Assert.AreEqual(50, race.Score);
        Assert.AreEqual(8, race.FireMultiplier);
    }

    [Test]
    public void WorldSwitchingDoesNotResetRaceProgress()
    {
        var race = new RaceSimulation();
        race.Start(4);
        race.Step(0.05f, new RaceInput(0f, true, false, false));
        var distance = race.Distance;
        race.SetWorld(WorldKind.SciFi);
        Assert.AreEqual(WorldKind.SciFi, race.World);
        Assert.AreEqual(distance, race.Distance);
    }
}

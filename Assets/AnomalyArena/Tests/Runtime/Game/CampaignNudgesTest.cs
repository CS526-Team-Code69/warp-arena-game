using System;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>The afternoon's reminders (V2Campaign.Nudges.cs): from Day 1 the goal names the night's lamps while tonight has more sites
    /// than the player has lamps (once the first night at the sites is behind the player) and the fuel would come short of a full tank, and
    /// the base's fortification until it has been fortified once, though not on a day that can end with the ignition; each sentence goes once that is done. The
    /// afternoon is opened by the campaign's own call for checks, so the test need not play a morning.</summary>
    [TestFixture]
    public class CampaignNudgesTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task AfternoonGoal_NamesTheLampsAndTheFortification_UntilTheyAreDone()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && ArenaText.Ready, 12f, "scene and localization");
            var game = GameManager.Instance;
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");

            float deadline = Time.realtimeSinceStartup + 5f;
            while (!game.CampaignRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"StartCampaign timed out in {game.RunPhase}");
                game.ExecuteUiCommand(ArenaUiCommand.StartCampaign, -1);
                await Awaitable.NextFrameAsync();
            }
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 15f, "Day 0's walk begins");

            // A day whose night has more sites than the day's free lamps light, with the first night at the sites behind the player.
            int day = 1;
            while (day < campaign.rules.days && campaign.rules.PortalsOn(day) <= campaign.rules.dailyFreeLamps) day++;
            campaign.SiteNightTaught = true;
            campaign.DebugBeginAfternoon(day);
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Dusk), "the afternoon has begun");
            await Awaitable.NextFrameAsync();
            int wanted = campaign.SiteCount;
            Assume.That(campaign.LampsCraftable, Is.True, "the rocket can make lamps");
            Assume.That(campaign.LampsHeld, Is.LessThan(wanted), $"day {day}'s night has more sites than the player has lamps");

            string lamp = ArenaText.Pair("火箭页造矿灯", "rocket page"), fortify = ArenaText.Pair("基地可以加固", "can be fortified");
            Assert.That(campaign.LampsWanted, Is.True, "the lamps are wanted");
            Assert.That(campaign.ObjectiveText, Does.Contain(lamp), "the afternoon's goal says where the lamps are made");
            Assert.That(campaign.FortifyWanted, Is.True, "a base never fortified is worth fortifying");
            Assert.That(campaign.ObjectiveText, Does.Contain(fortify), "the afternoon's goal says the base can be fortified");
            Assert.That(campaign.ObjectiveText, Does.Not.Contain("..").And.Not.Contain("。。"), "no sentence ends twice: " + campaign.ObjectiveText);

            // Enough alloy for a lamp to every site and a fortification.
            campaign.DebugGrant(campaign.LampPrice.alloy * wanted + 20000, 0, 0);
            while (campaign.LampsHeld < wanted) Assert.That(campaign.TryCraftLamp(), Is.True, "a lamp is made");
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Assert.That(campaign.LampsWanted, Is.False, "with a lamp to every site none is wanted");
            Assert.That(campaign.ObjectiveText, Does.Not.Contain(lamp), "and the goal no longer names them");
            Assert.That(campaign.ObjectiveText, Does.Contain(fortify), "the fortification is still named");

            Assert.That(campaign.TryFortify(), Is.True, "the base is fortified once");
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Assert.That(campaign.FortifyWanted, Is.False, "fortified once and unhurt, it is not pointed at again");
            Assert.That(campaign.ObjectiveText, Does.Not.Contain(fortify), "and the goal no longer names it");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task AfternoonGoal_NamesTheFortification_WhenTheLastMorningCostAFifthOfTheBase_EvenAtFullHp()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && ArenaText.Ready, 12f, "scene and localization");
            var game = GameManager.Instance;
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!game.CampaignRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"StartCampaign timed out in {game.RunPhase}");
                game.ExecuteUiCommand(ArenaUiCommand.StartCampaign, -1);
                await Awaitable.NextFrameAsync();
            }
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 15f, "Day 0's walk begins");
            campaign.DebugBeginAfternoon(2);
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Dusk), "the afternoon has begun");
            campaign.DebugGrant(4000, 0, 0);
            Assert.That(campaign.TryFortify(), Is.True, "the base is fortified once");
            await Awaitable.NextFrameAsync();
            Assume.That(campaign.BaseHp, Is.EqualTo(campaign.BaseMaxHp).Within(.5f), "the base stands at full HP");
            Assume.That(campaign.FortifyPrice, Is.Not.Null, "a higher level is for sale");
            string fortify = ArenaText.Pair("基地可以加固", "can be fortified");
            Assert.That(campaign.FortifyWanted, Is.False, "fortified once, at full HP and with no morning's loss, it is not pointed at");

            campaign.DebugMorningLoss(campaign.BaseMaxHp * .25f);
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Assert.That(campaign.FortifyWanted, Is.True, "a morning that took 25% of the max HP points at it, though the repair filled the base");
            Assert.That(campaign.ObjectiveText, Does.Contain(fortify), "and the afternoon's goal names it");

            campaign.DebugMorningLoss(campaign.BaseMaxHp * .15f);
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Assert.That(campaign.FortifyWanted, Is.False, "a morning that took 15% does not");
            Assert.That(campaign.ObjectiveText, Does.Not.Contain(fortify), "and the goal no longer names it");
        }

        /// <summary>More lamps are named only to a player whose fuel would come short: not to one who has brought home all that the free
        /// lamps lit so far.</summary>
        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task AfternoonGoal_NamesTheLamps_OnlyWhileTheFuelWouldComeShort()
        {
            var campaign = await StartStory();
            var rules = campaign.rules;
            int day = 1, lit = rules.nodesPerCluster * rules.darkPerNode;
            for (; day < rules.days && rules.PortalsOn(day) <= rules.dailyFreeLamps; day++) lit += rules.DarkLitOn(day, rules.dailyFreeLamps);
            campaign.SiteNightTaught = true;
            campaign.DebugBeginAfternoon(day);
            await Awaitable.NextFrameAsync();
            Assume.That(campaign.LampsHeld, Is.LessThan(campaign.SiteCount), $"day {day}'s night has more sites than the player has lamps");
            string lamp = ArenaText.Pair("火箭页造矿灯", "rocket page");

            campaign.DebugGrant(0, 0, lit / 2);
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Assert.That((campaign.LampsWanted, campaign.ObjectiveText.Contains(lamp)), Is.EqualTo((true, true)), "half of the dark matter brought home so far: the tank would not fill in time");

            campaign.DebugGrant(0, 0, lit - lit / 2);
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Assert.That((campaign.LampsWanted, campaign.ObjectiveText.Contains(lamp)), Is.EqualTo((false, false)), "all of it: the day's free lamps fill the tank");
        }

        /// <summary>A visit to the base at night: what was mined tonight is in hand, but it is no measure of the nights before, so the lamps
        /// wanted in the afternoon stay wanted.</summary>
        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task LampsWanted_AtNight_TakesTonightsHaulForNoOrdinaryPace()
        {
            var campaign = await StartStory();
            var rules = campaign.rules;
            int day = 1, lit = rules.nodesPerCluster * rules.darkPerNode;
            for (; day < rules.days && rules.PortalsOn(day) <= rules.dailyFreeLamps; day++) lit += rules.DarkLitOn(day, rules.dailyFreeLamps);
            campaign.SiteNightTaught = true;
            campaign.DebugBeginAfternoon(day);
            campaign.DebugGrant(0, 0, lit * 2 / 5);
            await Awaitable.NextFrameAsync();
            Assume.That(campaign.LampsWanted, Is.True, "two fifths of the dark matter brought home so far");
            campaign.DebugWorkshopNoticesSeen();
            campaign.RequestBaseScreen(V2Campaign.BaseScreen.Workshop);
            campaign.EnterNight();
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Night), "the night has begun");

            int mined = rules.DarkLitOn(day, rules.dailyFreeLamps) * 2 / 3;
            typeof(V2Campaign).GetField("nightDark", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(campaign, mined);
            campaign.DebugGrant(0, 0, mined);

            Assert.That(campaign.LampsWanted, Is.True, $"{mined} mined tonight");
        }

        /// <summary>On the last planned day a ship that can ignite tonight leaves the base nothing to be fortified for.</summary>
        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task AfternoonGoal_OnTheLastDay_NamesNoFortificationOnceTonightCanEndWithTheIgnition()
        {
            var campaign = await StartStory();
            string fortify = ArenaText.Pair("基地可以加固", "can be fortified");
            campaign.DebugGrant(0, 0, campaign.FuelTop);
            campaign.DebugBeginAfternoon(campaign.rules.days - 1);
            await Awaitable.NextFrameAsync();
            Assert.That((campaign.FortifyWanted, campaign.ObjectiveText.Contains(fortify)), Is.EqualTo((true, true)), "the day before, another raid comes");

            campaign.DebugBeginAfternoon(campaign.rules.days);
            await Awaitable.NextFrameAsync();
            Assert.That(campaign.LastDayInReach, Is.True, "the day's ore pays for the ship and the dark matter fills the tank");
            Assert.That((campaign.FortifyWanted, campaign.ObjectiveText.Contains(fortify)), Is.EqualTo((false, false)), "nothing attacks the base after tonight");

            campaign.rules = rulesCopy = UnityEngine.Object.Instantiate(campaign.rules);
            rulesCopy.fuelTankDark = 1000;
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Assert.That((campaign.FortifyWanted, campaign.ObjectiveText.Contains(fortify)), Is.EqualTo((true, true)), "with a tank that tonight cannot fill, the base has another morning to hold");
        }

        CampaignRules rulesCopy;

        [TearDown]
        public void Release()
        {
            if (rulesCopy) UnityEngine.Object.Destroy(rulesCopy);
            rulesCopy = null;
        }

        static async Task<V2Campaign> StartStory()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && ArenaText.Ready, 12f, "scene and localization");
            var game = GameManager.Instance;
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!game.CampaignRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"StartCampaign timed out in {game.RunPhase}");
                game.ExecuteUiCommand(ArenaUiCommand.StartCampaign, -1);
                await Awaitable.NextFrameAsync();
            }
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 15f, "Day 0's walk begins");
            return campaign;
        }

        static async Task Until(Func<bool> completed, float timeout, string operation)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (!completed())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out waiting for: " + operation);
                await Awaitable.NextFrameAsync();
            }
        }
    }
}

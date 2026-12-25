using System;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>The first site's two lines (V2Campaign.Portals.cs, TellSiteResidue): the base system's line about the residue (P01) is said
    /// once the afternoon's own lines are over; the hero's "I'll set a lamp down here" (P02) only while the player stands at a site that has
    /// no lamp yet. A player who sets the lamp at once does not hear the hero promise to set one where it already stands.</summary>
    [TestFixture]
    public class SiteLampLineTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task TheHerosLampLine_IsNotSaid_AtASiteWhereALampAlreadyStands()
        {
            var (game, campaign) = await StartStory();
            campaign.DebugBeginAfternoon(1);
            Assume.That((campaign.Day, campaign.Stage), Is.EqualTo((1, CampaignStage.Dusk)), "day 1's afternoon");
            game.player.ProtectFor(600f);
            await Awaitable.NextFrameAsync();
            Assume.That(campaign.LampStock, Is.GreaterThan(1), "lamps in hand");

            // The first site found, and a lamp set down there at once with F, before the base system has spoken.
            campaign.DebugPlacePlayer(campaign.SitePosition(0));
            string amount = ArenaText.Pair($"（+{campaign.SiteDark(0)}）", $"(+{campaign.SiteDark(0)})");
            await Until(() => campaign.PromptText.Contains(amount), 3f, "the site's words");
            int lamps = campaign.LampCount;
            campaign.debugPressF = true;
            await Until(() => campaign.LampCount == lamps + 1, 3f, "the lamp set down");
            await Until(() => campaign.PromptText.Contains(ArenaText.Pair("这里已经放了矿灯", "A lamp stands here")), 3f, "the site says a lamp stands there");

            // The afternoon's own lines cleared away: the base system's line is said, and the hero's is not.
            for (float until = Time.realtimeSinceStartup + 30f; campaign.LastSaid != V2Campaign.Line.P01;)
            {
                if (Time.realtimeSinceStartup > until) Assert.Fail($"P01 was never said (last said {campaign.LastSaid})");
                campaign.Ui.ClearSubtitle();
                await Awaitable.NextFrameAsync();
            }
            for (float until = Time.realtimeSinceStartup + 3f; Time.realtimeSinceStartup < until;)
            {
                campaign.Ui.ClearSubtitle();
                await Awaitable.NextFrameAsync();
            }
            Assert.That(campaign.LastSaid, Is.Not.EqualTo(V2Campaign.Line.P02), "the hero does not say he will set a lamp where one already stands");
        }

        /// <summary>The words that offer a lamp for a site show from far off (rules.siteNoteReach); F pressed there sets the lamp where its light
        /// reaches the site's crystals, not at the player's feet (2026-12-25).</summary>
        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task ALampSetDownAtASitesEdge_LightsTheWholeSite_AndTheNextOneStandsAtThePlayersFeet()
        {
            var (game, campaign) = await StartStory();
            campaign.DebugBeginAfternoon(1);
            game.player.ProtectFor(600f);
            await Awaitable.NextFrameAsync();
            Vector3 site = campaign.SitePosition(0);
            // The map is another one each run: round the site until a spot at its edge offers the lamp (ore, the ship or a wall may stand in one).
            bool offered = false;
            for (int i = 0; i < 8 && !offered; i++)
            {
                campaign.DebugPlacePlayer(site + Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward * (campaign.rules.siteNoteReach - .8f));
                for (int frame = 0; frame < 4; frame++) await Awaitable.NextFrameAsync();
                offered = Query.Flat(game.player.Position - site).magnitude > 5f && campaign.PromptText.Contains(ArenaText.Pair("现在就能放矿灯", "to set a lamp now"));
            }
            Assert.That(offered, Is.True, "the words offer a lamp at the site's edge");
            int stock = campaign.LampStock;

            campaign.debugPressF = true;
            await Until(() => campaign.LampCount == 1, 3f, "the lamp set down");
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Vector3 first = campaign.LampPosition(0);
            string words = campaign.PromptText;
            campaign.debugPressF = true;
            await Until(() => campaign.LampCount == 2, 3f, "a second lamp set down");

            Assert.That(campaign.LampStock, Is.EqualTo(stock - 2), "each lamp is spent once");
            Assert.That(Query.Flat(first - site).magnitude, Is.LessThan(2f), "the lamp stands in the middle of the site");
            Assert.That(words, Does.Contain(ArenaText.Pair("这里已经放了矿灯", "A lamp stands here")), "and the site knows its lamp");
            Assert.That(Query.Flat(campaign.LampPosition(1) - game.player.Position).magnitude, Is.LessThan(1.5f), "a lit site takes no more: the next lamp goes at the player's feet");
        }

        /// <summary>F and E are the field's keys: behind the pause menu neither spends a lamp nor opens the base, and a press made there does not
        /// come true once the menu closes (2026-12-25).</summary>
        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task BehindThePauseMenu_FSpendsNoLamp_AndEDoesNotOpenTheBase()
        {
            var (game, campaign) = await StartStory();
            campaign.DebugBeginAfternoon(1); // at the base door
            game.player.ProtectFor(600f);
            await Awaitable.NextFrameAsync();
            Assume.That(campaign.PromptText, Does.Contain(ArenaText.Pair("进入基地", "to enter the base")), "E at the door opens the base");
            int stock = campaign.LampStock;
            await PauseOrResume(game, true);

            campaign.debugPressF = campaign.debugPressE = true;
            for (int i = 0; i < 5; i++) await Awaitable.NextFrameAsync();
            var behindTheMenu = (game.RunPhase, campaign.Stage, campaign.LampStock, campaign.LampCount);
            await PauseOrResume(game, false);
            for (int i = 0; i < 5; i++) await Awaitable.NextFrameAsync();
            var afterwards = (campaign.Stage, campaign.LampStock, campaign.LampCount);
            campaign.debugPressF = true;
            await Until(() => campaign.LampCount == 1, 3f, "F sets a lamp down in play");
            campaign.debugPressE = true;
            await Until(() => campaign.Stage == CampaignStage.Base, 3f, "E opens the base in play");

            Assert.That(behindTheMenu, Is.EqualTo((ArenaUiState.Paused, CampaignStage.Dusk, stock, 0)), "nothing happened behind the menu");
            Assert.That(afterwards, Is.EqualTo((CampaignStage.Dusk, stock, 0)), "nor when it closed");
        }

        static async Task PauseOrResume(GameManager game, bool pause)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (game.RunPhase == ArenaUiState.Paused != pause)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"{(pause ? "Pause" : "Resume")} timed out in {game.RunPhase}");
                game.ExecuteUiCommand(pause ? ArenaUiCommand.Pause : ArenaUiCommand.Resume, -1);
                await Awaitable.NextFrameAsync();
            }
        }

        static async Task<(GameManager, V2Campaign)> StartStory()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && GameManager.Instance.didStart && ArenaText.Ready && WorldMap.Active, 20f, "scene, localization and map initialize");
            var game = GameManager.Instance;
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!game.CampaignRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"StartCampaign timed out in {game.RunPhase}");
                game.ExecuteUiCommand(ArenaUiCommand.StartCampaign, -1);
                await Awaitable.NextFrameAsync();
            }
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 30f, "Day 0's walk begins");
            return (game, campaign);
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

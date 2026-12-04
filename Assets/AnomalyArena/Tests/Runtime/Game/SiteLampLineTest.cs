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

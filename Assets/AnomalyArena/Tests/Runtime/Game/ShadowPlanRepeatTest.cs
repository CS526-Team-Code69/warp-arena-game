using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>Tonight's shadow plan (V2Campaign.Shadows.cs PlanShadows) is the same each time it is made for the same map, day and
    /// morning's kills, whatever the shared Random did in between, so a continued afternoon save names the same shadows at each site as
    /// the afternoon it was saved in.</summary>
    [TestFixture]
    public class ShadowPlanRepeatTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task TonightsShadows_PlannedAgain_StandWhereTheyStood_AndEachSiteKeepsItsCount()
        {
            var (game, campaign) = await StartStory();
            campaign.DebugBeginAfternoon(2);
            Assume.That((campaign.Day, campaign.Stage), Is.EqualTo((2, CampaignStage.Dusk)), "day 2's afternoon");
            game.player.ProtectFor(600f);
            await Awaitable.NextFrameAsync();
            Assume.That(campaign.SiteCount, Is.GreaterThan(0), "the afternoon has its sites");
            var counts = Enumerable.Range(0, campaign.SiteCount).Select(i => campaign.SiteShadows(i)).ToArray();

            UnityEngine.Random.InitState(12345);
            var first = campaign.DebugPlanShadowsAgain();
            var firstCounts = Enumerable.Range(0, campaign.SiteCount).Select(i => campaign.SiteShadows(i)).ToArray();
            UnityEngine.Random.InitState(98765);
            for (int i = 0; i < 50; i++) UnityEngine.Random.Range(0f, 1f);
            var second = campaign.DebugPlanShadowsAgain();
            var secondCounts = Enumerable.Range(0, campaign.SiteCount).Select(i => campaign.SiteShadows(i)).ToArray();

            Assert.That(first.Count, Is.GreaterThan(0), "tonight has shadows");
            Assert.That(second, Is.EqualTo(first), "the shadows planned again stand where they stood");
            Assert.That(secondCounts, Is.EqualTo(firstCounts), "each site names the same count");
            Assert.That(firstCounts, Is.EqualTo(counts), "the same count the afternoon named as it began");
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

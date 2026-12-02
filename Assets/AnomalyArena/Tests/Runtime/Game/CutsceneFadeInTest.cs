using System;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>A story cutscene that hands play back (the memory, the failed ignition) ends on black, and the play view then fades in
    /// from that black over about half a second instead of cutting straight to the game; a skipped one does the same, and so does the
    /// black Day 0 card as it lifts. A cutscene closed without handing play back (the ending, which closes on its white-out) leaves no
    /// black. The ignition is reached through the campaign's own calls, as FinalBattleAftermathTest reaches it, and skipped.</summary>
    [TestFixture]
    public class CutsceneFadeInTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

        [Test, LoadScene(Scene), Category("Integration"), Timeout(180000)]
        public async Task SkippedIgnition_HandsPlayBack_ThePlayViewFadesInFromBlack()
        {
            var (game, campaign) = await StartStory();
            var ui = campaign.Ui;
            Assume.That(ui, Is.Not.Null, "the campaign has its screen");
            await Until(() => ui.PlayFadeAlpha <= 0f, 5f, "the walk's fade out of the Day 0 card ends");

            // The ending's way out: no black is left over the result page.
            ui.BeginCg();
            ui.EndCg();
            Assert.That(ui.PlayFadeAlpha, Is.Zero, "a cutscene closed without handing play back leaves no black");

            // The last planned day's afternoon, the ship made ready, and the ignition.
            campaign.DebugBeginAfternoon(campaign.rules.days);
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Dusk), "the afternoon has begun");
            campaign.DebugGrant(2000, 0, 2000);
            foreach (V2Campaign.ShipPartKind part in Enum.GetValues(typeof(V2Campaign.ShipPartKind)))
                Assume.That(campaign.TryBuyShipPart(part), Is.True, $"the ship's {part} is bought");
            Assume.That(campaign.TryAddFuel(), Is.True, "the fuel goes in");
            Assume.That(campaign.CanIgnite, Is.True, "the ship can ignite");
            campaign.Ignite();
            float deadline = Time.realtimeSinceStartup + 60f;
            while (campaign.Stage != CampaignStage.FinalBoss)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"The final battle never began: {campaign.Stage}, {game.RunPhase}.");
                ui.SkipCg();
                await Awaitable.NextFrameAsync();
            }

            float first = ui.PlayFadeAlpha, start = Time.realtimeSinceStartup, last = first;
            Assert.That(first, Is.GreaterThan(.8f), "play comes back under the black the cutscene ended on, not straight into view");
            bool between = false;
            while (ui.PlayFadeAlpha > 0f)
            {
                if (Time.realtimeSinceStartup - start > 5f) Assert.Fail($"the black never lifted: it stands at {ui.PlayFadeAlpha:0.00}");
                await Awaitable.NextFrameAsync();
                float now = ui.PlayFadeAlpha;
                Assert.That(now, Is.LessThanOrEqualTo(last), "the black only ever lifts");
                between |= now > 0f && now < first;
                last = now;
            }
            float took = Time.realtimeSinceStartup - start;
            Assert.That(between, Is.True, "the play view fades in over several frames rather than appearing at once");
            Assert.That(took, Is.GreaterThan(.35f), $"the fade lasts about half a second (it took {took:0.00} s)");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(120000)]
        public async Task DayZeroCard_Lifts_IntoAFadeFromBlack()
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
            var ui = campaign.Ui;
            await Until(() => ui.TitleCardShown, 3f, "the Day 0 card");
            Assert.That(ui.PlayFadeAlpha, Is.Zero, "the card itself is the black while it shows");
            await Until(() => !ui.TitleCardShown, 10f, "the Day 0 card lifts");
            float first = ui.PlayFadeAlpha, start = Time.realtimeSinceStartup;
            Assert.That(first, Is.GreaterThan(.8f), "the walk comes out of the card's black, not straight into view");
            await Until(() => ui.PlayFadeAlpha <= 0f, 5f, "the black lifts");
            Assert.That(Time.realtimeSinceStartup - start, Is.GreaterThan(.35f), "over about half a second");
        }

        static async Task<(GameManager game, V2Campaign campaign)> StartStory()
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

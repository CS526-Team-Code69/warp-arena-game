using System;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>top-C-P35 (2026-11-10): a fall in the campaign's afternoon is no night death. Only a death at night raises
    /// CampaignEvents.NightDeath, which the analytics count as the day's night_death; the afternoon fall still wakes the player at the
    /// base with the afternoon going on. The afternoon and the night are opened by hand (V2Campaign.BeginDusk and BeginNight, as the end
    /// of a day's wave and the base door open them) so the test need not play through Day 0 and a whole morning. A fall on Day 0's walk
    /// is caught too: the player gets up and the tutorial goes on from the same step.</summary>
    [TestFixture]
    public class CampaignNightDeathTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        int nightDeaths;

        void CountNightDeath(CampaignCost lost, int day) => nightDeaths++;

        [SetUp]
        public void Listen()
        {
            nightDeaths = 0;
            CampaignEvents.NightDeath += CountNightDeath;
        }

        [TearDown]
        public void StopListening() => CampaignEvents.NightDeath -= CountNightDeath;

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task FallInTheAfternoon_IsNoNightDeath_ButADeathAtNightIs()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && ArenaText.Ready, 12f, "scene and localization");
            var game = GameManager.Instance;
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");
            var beginDusk = typeof(V2Campaign).GetMethod("BeginDusk", Private);
            var beginNight = typeof(V2Campaign).GetMethod("BeginNight", Private);
            var knockedOut = typeof(V2Campaign).GetField("knockedOut", Private);
            Assume.That(beginDusk != null && beginNight != null && knockedOut != null, Is.True, "V2Campaign still has BeginDusk, BeginNight and knockedOut");
            bool KnockedOut() => (bool)knockedOut.GetValue(campaign);

            float deadline = Time.realtimeSinceStartup + 5f;
            while (!game.CampaignRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"StartCampaign timed out in {game.RunPhase}");
                game.ExecuteUiCommand(ArenaUiCommand.StartCampaign, -1);
                await Awaitable.NextFrameAsync();
            }
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 15f, "Day 0's walk begins");

            beginDusk.Invoke(campaign, null);
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Dusk), "the afternoon has begun");
            Assert.That(campaign.CatchesPlayerDeath(), Is.True, "the campaign catches a death in the afternoon");
            // Wall damage is not an attack, so hit protection does not block it.
            Assert.That(game.player.ReceiveDamage(new DamageInfo { amount = 99999f, source = DamageSource.Wall }), Is.True, "the player falls in the afternoon");
            await Until(KnockedOut, 5f, "the campaign catches the afternoon fall");
            Assert.That(nightDeaths, Is.Zero, "a fall in the afternoon is no night death");
            await Until(() => !KnockedOut() && game.player.IsAlive, 10f, "the player gets up at the base");
            Assert.That((campaign.Stage, game.State), Is.EqualTo((CampaignStage.Dusk, GameState.Playing)), "the afternoon goes on");
            Assert.That(nightDeaths, Is.Zero, "getting up raises no night death either");

            beginNight.Invoke(campaign, null);
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Night), "the night has begun");
            Assert.That(game.player.ReceiveDamage(new DamageInfo { amount = 99999f, source = DamageSource.Wall }), Is.True, "the player dies at night");
            await Until(KnockedOut, 5f, "the campaign catches the death at night");
            Assert.That(nightDeaths, Is.EqualTo(1), "a death at night is a night death");

            // The fall's long line stands clear of the goal's lines: its plate used to lie over the goal panel's note line.
            var flash = campaign.Ui.transform.Find("Flash") as RectTransform;
            var goal = campaign.Ui.transform.Find("Hud/ObjectiveBack") as RectTransform;
            Assume.That(flash && goal, Is.True, "the campaign's interface still has its flash plate and its goal panel");
            await Until(() => flash.gameObject.activeInHierarchy && goal.gameObject.activeInHierarchy, 3f, "the fall's line and the goal panel both show");
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Assert.That(Covered(flash, goal), Is.LessThan(15f), "the fall's line does not lie over the goal's lines (it may brush the panel's lower edge)");
        }

        /// <summary>The wait after a fall at night stands still under the pause: the dawn does not close the menu and start the morning with
        /// nobody at the keys (2026-12-25).</summary>
        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task PausedAfterAFallAtNight_TheDawnWaitsForThePlayer()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && ArenaText.Ready, 12f, "scene and localization");
            var game = GameManager.Instance;
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");
            async Task Command(ArenaUiCommand command, Func<bool> done)
            {
                float deadline = Time.realtimeSinceStartup + 5f;
                while (!done())
                {
                    if (Time.realtimeSinceStartup > deadline) Assert.Fail($"{command} timed out in {game.RunPhase}");
                    game.ExecuteUiCommand(command, -1);
                    await Awaitable.NextFrameAsync();
                }
            }
            await Command(ArenaUiCommand.StartCampaign, () => game.CampaignRunning);
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 15f, "Day 0's walk begins");
            campaign.DebugBeginNight(1, Array.Empty<Vector3>(), Array.Empty<int>(), Array.Empty<EnemyKind>(), 0);
            Assume.That((campaign.Day, campaign.Stage), Is.EqualTo((1, CampaignStage.Night)), "the first night");
            await Until(() => Time.timeScale > 0f && game.RunPhase == ArenaUiState.Night, 5f, "the night is in play");
            Assert.That(game.player.ReceiveDamage(new DamageInfo { amount = 99999f, source = DamageSource.Wall }), Is.True, "the player dies at night");
            await Until(() => nightDeaths == 1, 5f, "the campaign catches the death");

            await Command(ArenaUiCommand.Pause, () => game.RunPhase == ArenaUiState.Paused);
            for (float until = Time.realtimeSinceStartup + campaign.rules.nightDeathSeconds + 1.5f; Time.realtimeSinceStartup < until;)
            {
                await Awaitable.NextFrameAsync();
                Assert.That((game.RunPhase, campaign.Day, campaign.Stage), Is.EqualTo((ArenaUiState.Paused, 1, CampaignStage.Night)), "the pause holds the night");
            }
            await Command(ArenaUiCommand.Resume, () => game.RunPhase != ArenaUiState.Paused);
            await Until(() => campaign.Day == 2 && campaign.Stage == CampaignStage.Day, campaign.rules.nightDeathSeconds + 4f, "back in play, the dawn comes");
            Assert.That(game.player.IsAlive, Is.True, "with the player up again");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task FallOnDayZerosWalk_WakesThePlayer_AndTheTutorialGoesOnFromTheSameStep()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && ArenaText.Ready, 12f, "scene and localization");
            var game = GameManager.Instance;
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");
            var knockedOut = typeof(V2Campaign).GetField("knockedOut", Private);
            Assume.That(knockedOut, Is.Not.Null, "V2Campaign still has knockedOut");
            bool KnockedOut() => (bool)knockedOut.GetValue(campaign);

            float deadline = Time.realtimeSinceStartup + 5f;
            while (!game.CampaignRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"StartCampaign timed out in {game.RunPhase}");
                game.ExecuteUiCommand(ArenaUiCommand.StartCampaign, -1);
                await Awaitable.NextFrameAsync();
            }
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 15f, "Day 0's walk begins");
            var step = campaign.TutorialStepNow;
            Assert.That(campaign.CatchesPlayerDeath(), Is.True, "the campaign catches a death on Day 0's walk");
            // Wall damage is not an attack, so hit protection does not block it.
            Assert.That(game.player.ReceiveDamage(new DamageInfo { amount = 99999f, source = DamageSource.Wall }), Is.True, "the player falls on the walk");
            await Until(KnockedOut, 5f, "the campaign catches the fall");
            await Until(() => !KnockedOut() && game.player.IsAlive, 10f, "the player gets up");
            Assert.That((campaign.Stage, game.State, campaign.TutorialStepNow), Is.EqualTo((CampaignStage.Tutorial, GameState.Playing, step)),
                "the walk goes on from the step it was at");
            Assert.That(nightDeaths, Is.Zero, "a fall on the walk is no night death");
        }

        /// <summary>How much of the panel's height the plate lies over, in canvas units; 0 when they stand apart.</summary>
        static float Covered(RectTransform plate, RectTransform panel)
        {
            Rect a = WorldRect(plate), b = WorldRect(panel);
            if (a.xMax <= b.xMin || a.xMin >= b.xMax) return 0f;
            return Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin)) / Mathf.Max(1e-5f, panel.lossyScale.y);
        }

        static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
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

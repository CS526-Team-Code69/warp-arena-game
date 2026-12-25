using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>The story mode's black hole is fed (V2Campaign.HoleFeed.cs): until it has swallowed rules.holeFeedGoal monsters a hit
    /// starts no check; then it opens its portal at once, with no damage check (since 2026-11-24, rules.holeCheckAfterFeed off). Its pull is a
    /// little faster than the player's walk. The side quest says nothing until the hole's purple shards are seen in the afternoon, then
    /// only to follow them; the hole is met when it is first seen, with no cutscene, and its warnings stand in the side quest only near
    /// it. The afternoon is opened by the campaign's own call for checks, so the tests need not play a morning.</summary>
    [TestFixture]
    public class CampaignHoleFeedTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task Hole_TakesNoHitsUntilItIsFed_ThenOpensItsPortal()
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

            campaign.DebugBeginAfternoon(1);
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Dusk), "the afternoon has begun");
            var map = WorldMap.Active;
            var hole = map ? map.CampaignHole : null;
            Assume.That(hole, Is.Not.Null, "the campaign's map has its black hole");
            Assume.That(campaign.HoleFeedGoal, Is.GreaterThan(1), "the rules ask for the hole to be fed");
            Assume.That(campaign.rules.holeCheckAfterFeed, Is.False, "the rules open the portal without a damage check");

            // Beside the hole, outside its pull: the first sight meets it.
            campaign.DebugPlacePlayer(hole.Centre + new Vector3(-(hole.GravityRadius + 7f), 0f, 0f));
            await Until(() => campaign.HoleSeen, 20f, "the black hole is met at first sight");
            await Awaitable.NextFrameAsync();

            Assert.That(campaign.HoleAwake, Is.False, "met, the hole is not awake yet");
            Assert.That(campaign.HoleFed, Is.Zero, "nothing has been lured into it yet");
            Assert.That(hole.pullSpeed, Is.EqualTo(game.player.moveSpeed * campaign.rules.holePullFactor).Within(.01f), "it pulls as fast as the player walks");
            Assert.That(hole.pullSpeed, Is.GreaterThanOrEqualTo(game.player.moveSpeed - .01f).And.LessThan(game.player.moveSpeed * 2f), "no slower than a walk, slower than a sprint");

            Assume.That(campaign.HoleTarget, Is.Not.Null, "the hole has its body for hits");
            campaign.HoleTarget.ReceiveDamage(new DamageInfo { amount = 50f, dealer = game.player, source = DamageSource.Hit });
            Assert.That(campaign.CheckState, Is.EqualTo(HoleCheckState.Idle), "a hit while it is being fed starts no check");

            campaign.DebugFeedHole(campaign.HoleFeedGoal - 1);
            Assert.That((campaign.HoleFed, campaign.HoleAwake), Is.EqualTo((campaign.HoleFeedGoal - 1, false)), "one short of the goal it is still being fed");

            campaign.DebugFeedHole(1);
            Assert.That(campaign.HoleAwake, Is.True, "with the goal swallowed it is fed");
            Assert.That(campaign.HoleLureAlive, Is.Zero, "its packs have left");
            Assert.That(hole.Phase, Is.Not.EqualTo(HolePhase.Active), "fed, the hole collapses into the portal at once");
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Assert.That(campaign.HoleTarget.gameObject.activeInHierarchy, Is.False, "the portal has no body to hit");

            campaign.HoleTarget.ReceiveDamage(new DamageInfo { amount = 5f, dealer = game.player, source = DamageSource.Hit });
            Assert.That(campaign.CheckState, Is.EqualTo(HoleCheckState.Idle), "and no timed check starts");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(120000)]
        public async Task SideQuest_ShowsOnceTheShardsAreSeen_TheHoleIsMetWithoutACutscene_AndItsWarningsStandAtTheHole()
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

            campaign.DebugBeginAfternoon(1);
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Dusk), "the afternoon has begun");
            game.player.ProtectFor(600f);
            var map = WorldMap.Active;
            var hole = map ? map.CampaignHole : null;
            Assume.That(hole, Is.Not.Null, "the campaign's map has its black hole");
            Assume.That(campaign.HoleShardSpots.Count, Is.GreaterThan(0), "the hole's shards lie on the map");

            // On the side of the base away from the hole, no shard in sight: the side quest says nothing.
            Vector3 toHole = Query.Flat(hole.Centre - V2Campaign.BaseCentre).normalized;
            campaign.DebugPlacePlayer(V2Campaign.BaseCentre - toHole * 22f);
            for (int frame = 0; frame < 30; frame++) await Awaitable.NextFrameAsync();
            Assert.That(campaign.HoleShardsSeen, Is.False, "no shard has been seen");
            Assert.That(campaign.SideQuestLine, Is.Null.Or.Empty, "and the side quest says nothing about the hole yet");

            // Among the shards nearest the base: the side quest shows, and only says to follow them.
            Vector3 shard = campaign.HoleShardSpots.OrderBy(s => Query.Flat(s - V2Campaign.BaseCentre).sqrMagnitude).First();
            campaign.DebugPlacePlayer(shard);
            await Until(() => campaign.HoleShardsSeen, 5f, "the shards are seen");
            string follow = ArenaText.Pair("跟随紫色碎晶。", "Follow the purple shards.");
            await Until(() => campaign.SideQuestLine == follow, 3f, "the side quest says to follow the shards");
            Assert.That(campaign.HoleSeen, Is.False, "the hole itself is not met yet");

            // At the hole, a cell outside its pull so its centre is on screen: met at its first sight, with no cutscene and the world
            // never stopped; its warnings stand in the side quest.
            campaign.DebugPlacePlayer(hole.Centre - toHole * (hole.GravityRadius + 1f));
            float sight = Time.realtimeSinceStartup + 20f;
            while (!campaign.HoleSeen)
            {
                if (Time.realtimeSinceStartup > sight) Assert.Fail("the black hole was never met");
                Assert.That(game.RunPhase, Is.Not.EqualTo(ArenaUiState.Cutscene), "no cutscene plays at the hole's first sight");
                Assert.That(Time.timeScale, Is.GreaterThan(0f), "the world never stops for it");
                await Awaitable.NextFrameAsync();
            }
            Assert.That(campaign.HoleFed, Is.Zero, "nothing is fed to the hole for the player");
            await Until(() => campaign.SideQuestLine != null && campaign.SideQuestLine.Contains("<color="), 3f, "near the hole its warning stands in the side quest");
            Assert.That(campaign.SideQuestLine, Does.Contain(campaign.HoleFeedGoal.ToString()), "under the feeding line");

            // Away from the hole: the feeding line without the warning.
            campaign.DebugPlacePlayer(campaign.DoorPoint);
            await Until(() => campaign.SideQuestLine != null && !campaign.SideQuestLine.Contains("<color="), 3f, "away from the hole its warning goes");
            Assert.That(campaign.SideQuestLine, Does.Contain(campaign.HoleFeedGoal.ToString()), "the feeding line stays");
        }

        /// <summary>The player and the Nash Prophet fall in the same frame in the afternoon: it counts as the player's fall, so nothing is paid, and
        /// as after any fall there the player wakes at the base with the portal still open for another try (2026-12-25).</summary>
        [Test, LoadScene(Scene), Category("Integration"), Timeout(120000)]
        public async Task FallingWithTheProphetInTheAfternoon_PaysNothing_AndLeavesThePortalOpen()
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
            var map = WorldMap.Active;
            var hole = map.CampaignHole;
            campaign.DebugPlacePlayer(hole.Centre + new Vector3(-(hole.GravityRadius + 7f), 0f, 0f));
            await Until(() => campaign.HoleSeen, 20f, "the black hole is met");
            campaign.DebugFeedHole(campaign.HoleFeedGoal);
            await Until(() => hole.Phase == HolePhase.Portal, 10f, "the hole becomes the portal");
            await EnterTheTrial(game, campaign, map, hole);

            var prophet = map.hollow;
            prophet.Invulnerable = false;
            game.player.ReceiveDamage(new DamageInfo { amount = 99999f, source = DamageSource.Wall });
            prophet.Kill();
            Assume.That((game.player.IsAlive, prophet.IsAlive), Is.EqualTo((false, false)), "both are down in the same frame");

            await Until(() => game.player.IsAlive, campaign.rules.nightDeathSeconds + 4f, "the player to wake");
            Assert.That((game.State, campaign.Stage), Is.EqualTo((GameState.Playing, CampaignStage.Dusk)), "the afternoon goes on");
            Assert.That(campaign.ProphetBeaten, Is.False, "a fall is not paid");
            Assert.That((map.TrialWon, hole.Phase), Is.EqualTo((false, HolePhase.Portal)), "the portal is still open");
            await EnterTheTrial(game, campaign, map, hole);
            Assert.That(map.TrialActive, Is.True, "and lets the player in again");
        }

        /// <summary>E on the portal and a yes to its question, as the player does it.</summary>
        static async Task EnterTheTrial(GameManager game, V2Campaign campaign, WorldMap map, BlackHole hole)
        {
            game.player.ClearWaveState();
            var body = game.player.GetComponent<Rigidbody>();
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!map.TrialActive)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"The trial was never entered: {hole.Phase}, {campaign.Stage}, {game.RunPhase}.");
                body.position = game.player.transform.position = hole.Centre;
                Physics.SyncTransforms();
                bool asked = campaign.Ui.ConfirmOpen;
                if (asked) campaign.Ui.DebugAnswerConfirm(true);
                else map.TryEnterPortal(game.player);
                // A yes enters on a later frame, once play goes on.
                for (int i = 0; i < (asked ? 6 : 1) && !map.TrialActive; i++) await Awaitable.NextFrameAsync();
            }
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

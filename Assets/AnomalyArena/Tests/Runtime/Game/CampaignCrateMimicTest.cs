using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>The mimic (V2Campaign.Mimic.cs): with CampaignRules.crateMimicChance at 1, E at Day 2's afternoon crate opens no panel; the
    /// crate bites the player and becomes a monster. Once that monster is dead the real crate lies on the map, and E at it opens the
    /// usual panel (a crate a mimic left is never a mimic again). With MIMIC_SHOT_DIR set, the test saves a screenshot of the mimic
    /// there (mimic.png) and one of the real crate (mimic-real-crate.png).</summary>
    [TestFixture]
    public class CampaignCrateMimicTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";
        static readonly Vector3[] Spots = { Vector3.zero, new(1.2f, 0f, 0f), new(-1.2f, 0f, 0f), new(0f, 0f, 1.2f), new(0f, 0f, -1.2f) };
        CampaignRules rules;
        float chanceBefore;

        [TearDown]
        public void TearDown()
        {
            // The rules are an asset: what the test set must not stay in it.
            if (rules) rules.crateMimicChance = chanceBefore;
            rules = null;
            Time.timeScale = 1f;
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(120000)]
        public async Task Mimic_AtChanceOne_BitesAndBecomesAMonster_WhoseDeathLeavesTheRealCrate()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && ArenaText.Ready, 12f, "scene and localization");
            var game = GameManager.Instance;
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");
            rules = campaign.rules;
            chanceBefore = rules.crateMimicChance;
            rules.crateMimicChance = 1f;

            float deadline = Time.realtimeSinceStartup + 5f;
            while (!game.CampaignRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"StartCampaign timed out in {game.RunPhase}");
                game.ExecuteUiCommand(ArenaUiCommand.StartCampaign, -1);
                await Awaitable.NextFrameAsync();
            }
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 15f, "Day 0's walk begins");

            campaign.DebugBeginAfternoon(Mathf.Max(2, rules.crateMimicFromDay));
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Dusk), "the afternoon has begun");
            Assume.That(campaign.TryNearestCrate(game.player.Position, out var crateAt), Is.True, "the afternoon put its crate on the ore trail");
            int cratesBefore = campaign.CratesOnMap;
            float hpBefore = game.player.Hp;

            // E at the crate: with the chance at 1 it is a mimic.
            await PressEAt(campaign, crateAt, () => campaign.MimicBody || campaign.CratePanelOpen, "the crate was never opened");
            Assert.That(campaign.CratePanelOpen, Is.False, "a mimic opens no panel");
            var monster = campaign.MimicBody;
            Assert.That(monster, Is.Not.Null, "the crate became a monster");
            Assert.That(monster.IsAlive, Is.True);
            Assert.That(campaign.CratesOnMap, Is.EqualTo(cratesBefore - 1), "the mimic's crate is gone while its monster stands");
            Assert.That(game.player.Hp, Is.LessThan(hpBefore), "the mimic bit the player");
            Assert.That(Query.Flat(monster.Position - crateAt).magnitude, Is.LessThan(5f), "the monster stands where the crate was");

            Debug.Log("[MimicTest] the crate became a mimic");
            await Shot("mimic.png");

            // The monster dies: the real crate lies on the map.
            monster.Kill(game.player);
            await Until(() => campaign.CratesOnMap == cratesBefore, 5f, "the real crate after the mimic's death");
            Debug.Log("[MimicTest] the real crate lies on the map");
            Assert.That(campaign.MimicBody, Is.Null, "no mimic stands any more");
            Assert.That(campaign.TryNearestCrate(game.player.Position, out var realAt), Is.True);
            await Shot("mimic-real-crate.png");

            // E at the real crate opens its panel, even with the chance still at 1.
            await PressEAt(campaign, realAt, () => campaign.CratePanelOpen || campaign.MimicBody, "the real crate was never opened");
            Assert.That(campaign.MimicBody, Is.Null, "a crate a mimic left is never a mimic again");
            Assert.That(campaign.CratePanelOpen, Is.True, "the real crate opens its panel");
            Assert.That(campaign.CrateOfferForms.Length, Is.InRange(1, RunWeapons.ArmoryOfferCount), "with weapons on it");
            campaign.DebugLeaveCrate();
        }

        static async Task PressEAt(V2Campaign campaign, Vector3 at, Func<bool> done, string failure)
        {
            var map = WorldMap.Active;
            float until = Time.realtimeSinceStartup + 20f;
            for (int frame = 0; !done(); frame++)
            {
                if (Time.realtimeSinceStartup > until) Assert.Fail($"{failure} (stage {campaign.Stage}, crates on the map {campaign.CratesOnMap})");
                if (map && map.HoleIntroPlaying) map.SkipHoleIntro();
                if (frame % 20 == 0) campaign.DebugPlacePlayer(at + Spots[frame / 20 % Spots.Length]);
                campaign.debugPressE = true;
                await Awaitable.NextFrameAsync();
            }
            campaign.debugPressE = false;
        }

        /// <summary>A screenshot into MIMIC_SHOT_DIR, when it is set (a batch run with graphics); otherwise nothing.</summary>
        static async Task Shot(string name)
        {
            string dir = Environment.GetEnvironmentVariable("MIMIC_SHOT_DIR");
            if (string.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            for (int i = 0; i < 20; i++) await Awaitable.NextFrameAsync(); // let the bite's push and the flash settle
            // CaptureScreenshot itself waits for the frame's end (an end-of-frame await never comes in a batch run).
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
            Debug.Log("[MimicTest] screenshot " + name);
            for (int i = 0; i < 3; i++) await Awaitable.NextFrameAsync();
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

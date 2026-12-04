using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>The workshop's words are brief (V2Campaign.Study.cs, V2Campaign.StudyWords.cs, ArenaTerms.BriefUpgradeDescription): every
    /// tile of every tab, the void room's among them, says what it does in at most three short lines with every number filled in, and
    /// every hand weapon's Twist and Tame has short words of its own. A late afternoon is opened by the campaign's own call for checks,
    /// with two anomaly weapons in hand, their anomalies known, and the Prophet beaten; in Chinese and in English.</summary>
    [TestFixture]
    public class WorkshopWordsTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";
        // The most a line of a tile's words may hold, in characters, by language; the most lines.
        const int ChineseLine = 60, EnglishLine = 170, MostLines = 3;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            TestStartLanguage.Reset();
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(120000)]
        public async Task EveryWorkshopTile_SaysWhatItDoesInAFewShortLines() => await LookAtEveryTile();

        [Test, BuildScene(Scene), Category("Integration"), Timeout(120000)]
        public async Task EveryWorkshopTile_InEnglish_SaysWhatItDoesInAFewShortLines()
        {
            TestStartLanguage.Use(StartupLanguage.English);
            await SceneManagerHelper.LoadSceneAsync(Scene);
            await LookAtEveryTile();
            Assert.That(ArenaText.IsChinese, Is.False, "the words were read in English");
        }

        static async Task LookAtEveryTile()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && GameManager.Instance.didStart && ArenaText.Ready && WorldMap.Active, 12f, "scene, localization and map initialize");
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
            campaign.DebugBeginAfternoon(campaign.rules.days);
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Dusk), "the afternoon has begun");
            game.runWeapons.GiveToHand(0, WeaponForm.Railgun);
            game.runWeapons.GiveToHand(1, WeaponForm.RocketLauncher);
            foreach (var weapon in game.runWeapons.Hand) if (weapon != null) weapon.revealed = true;
            campaign.DebugBeatProphet();
            await Awaitable.NextFrameAsync();

            bool chinese = ArenaText.IsChinese;
            int longest = chinese ? ChineseLine : EnglishLine, looked = 0;
            var wrong = new List<string>();
            var tabs = campaign.BuildStudy();
            Assume.That(tabs.Select(t => t.key), Does.Contain("arm.tame").And.Contain("eng.skill").And.Contain("ctl.overload"), "the workshop's tabs, the final overload's among them");
            Assert.That(tabs.Any(t => t.key.StartsWith("void.", StringComparison.Ordinal)), Is.True, "and the void room's");
            foreach (var tab in tabs)
                foreach (var entry in tab.entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.detail) || entry.state == StudyState.Locked) continue;
                    looked++;
                    // The red line a tile adds when the stock does not pay for it is not its words.
                    string words = entry.detail.Split(new[] { "\n\n<color" }, StringSplitOptions.None)[0];
                    var lines = words.Split('\n');
                    if (lines.Length > MostLines) wrong.Add($"{tab.key} / {entry.id}: {lines.Length} lines");
                    foreach (var line in lines)
                        if (line.Length > longest) wrong.Add($"{tab.key} / {entry.id}: a line of {line.Length} characters: {line}");
                    if (words.Contains("{") || words.Contains("}")) wrong.Add($"{tab.key} / {entry.id}: a number not filled in: {words}");
                }
            Assert.That(looked, Is.GreaterThan(20), "the tiles' words were read on every tab");
            // Every hand weapon's Twist and Tame has short words of its own, every number filled in.
            foreach (WeaponForm form in Enum.GetValues(typeof(WeaponForm)))
            {
                if (form is WeaponForm.OrbitBlades or WeaponForm.SentryDrone or WeaponForm.ShieldRing or WeaponForm.Pistol) continue;
                for (int variant = 0; variant < 2; variant++)
                    foreach (var axis in new[] { UpgradeAxis.Twist, UpgradeAxis.Tame })
                    {
                        string brief = ArenaTerms.BriefUpgradeDescription(form, variant, axis);
                        if (string.IsNullOrEmpty(brief) || brief.Contains("{") || brief.Length > longest)
                            wrong.Add($"{form} {variant} {axis}: \"{brief}\"");
                    }
            }
            Assert.That(wrong, Is.Empty, $"{wrong.Count} workshop words are not brief ({(chinese ? "Chinese" : "English")}, {looked} tiles read):\n  " + string.Join("\n  ", wrong));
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

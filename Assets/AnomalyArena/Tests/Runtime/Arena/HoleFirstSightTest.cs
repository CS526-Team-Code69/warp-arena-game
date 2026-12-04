using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>The open mode's first sight of a black hole (WorldMap.TickHoleWarning): the first time an active hole is on screen during a
    /// wave, the banner says that the hole swallows the player too and names the sprint key that breaks its pull. No cutscene plays: the
    /// wave runs on and the world never stops. It lives in run memory only, so a new run warns again.</summary>
    [TestFixture]
    public class HoleFirstSightTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

        [Test, LoadScene(Scene), Category("Integration"), Timeout(60000)]
        public async Task FirstSight_ActiveHoleOnScreen_TheWarningShows_WithNoCutscene()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && ArenaText.Ready && WorldMap.Active, 12f, "scene, localization and map initialize");
            Assume.That(V5HudKit.On, Is.True, "the whole game's pages (the English Alpha shows no such banner)");
            var game = GameManager.Instance;
            await CommandUntil(game, ArenaUiCommand.Start, () => game.RunPhase == ArenaUiState.SupplyDrop);
            await Until(() => game.SupplyDropReady, 4f, "supply crate lands");
            await CommandUntil(game, ArenaUiCommand.OpenSupply, () => game.RunPhase == ArenaUiState.Loadout);
            await CommandUntil(game, ArenaUiCommand.ChooseLoadout, () => game.RunPhase == ArenaUiState.WeaponIntro, 1);
            await CommandUntil(game, ArenaUiCommand.DismissWeaponIntro, () => game.RunPhase != ArenaUiState.WeaponIntro);
            game.player.ProtectFor(30f);
            await Until(() => game.RunPhase == ArenaUiState.WaveActive, 10f, "the first wave starts");

            var map = WorldMap.Active;
            var hole = map.holes.FirstOrDefault(h => h && h.Phase == HolePhase.Active);
            Assume.That(hole, Is.Not.Null, "the arena has an active fixed hole");
            // Stand just outside the gravity ring, a cell from its edge, so the hole's centre is on screen.
            Vector3 away = Query.Flat(game.player.Position - hole.Centre);
            away = away.sqrMagnitude > .01f ? away.normalized : Vector3.forward;
            Vector3 spot = hole.Centre + away * (hole.GravityRadius + 1f);
            game.player.GetComponent<Rigidbody>().position = spot;
            game.player.transform.position = spot;
            Physics.SyncTransforms();

            string warning = ArenaText.Pair("黑洞也会吞掉你", "THE BLACK HOLE SWALLOWS YOU TOO");
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!V2WorldLabels.LastShown.StartsWith(warning, StringComparison.Ordinal))
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"the open mode's banner never said that the hole swallows the player too (warned {map.HoleWarned})");
                Assert.That(game.RunPhase, Is.Not.EqualTo(ArenaUiState.Cutscene), "no cutscene plays at the hole's first sight");
                Assert.That(Time.timeScale, Is.GreaterThan(0f), "the world never stops for it");
                await Awaitable.NextFrameAsync();
            }
            Assert.That(map.HoleWarned, Is.True, "the first sight has passed");
            Assert.That(V2WorldLabels.LastShown, Does.Contain(ArenaKeys.SprintKey), "and the banner names the sprint key that breaks its pull");
            Assert.That(game.RunPhase, Is.EqualTo(ArenaUiState.WaveActive), "the wave runs on");
        }

        static async Task CommandUntil(GameManager game, ArenaUiCommand command, Func<bool> completed, int index = -1)
        {
            float deadline = Time.realtimeSinceStartup + 4f;
            while (!completed())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"Command {command} timed out in {game.RunPhase}.");
                game.ExecuteUiCommand(command, index);
                await Awaitable.NextFrameAsync();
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

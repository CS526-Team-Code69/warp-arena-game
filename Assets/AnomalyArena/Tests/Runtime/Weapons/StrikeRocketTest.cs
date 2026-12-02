using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>The Rocket Launcher Strike's rocket (RpgRocketVisual): it leaves the muzzle, arcs over and lands on the mark when the
    /// strike's blast resolves, while the strike stays the delayed Blast field it was.</summary>
    [TestFixture]
    public class StrikeRocketTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [Test]
        public void Arc_StartsAtTheMuzzle_TopsOutHalfway_AndLandsOnTheTarget()
        {
            var start = new Vector3(0f, 1f, 0f);
            var end = new Vector3(10f, .1f, 0f);
            float height = RpgRocketVisual.ArcHeightFor(start, end);

            var (first, rising) = RpgRocketVisual.Arc(start, end, height, 0f);
            var (middle, level) = RpgRocketVisual.Arc(start, end, height, .5f);
            var (last, falling) = RpgRocketVisual.Arc(start, end, height, 1f);

            Assert.That(height, Is.EqualTo(10f * RpgRocketVisual.ArcShare).Within(1e-4f), "the arc's top follows the distance");
            Assert.That(Vector3.Distance(first, start), Is.LessThan(1e-4f), "it starts at the muzzle");
            Assert.That(middle.y, Is.EqualTo((start.y + end.y) / 2f + height).Within(1e-4f), "halfway it is at the top of the arc");
            Assert.That(Vector3.Distance(last, end), Is.LessThan(1e-4f), "it lands on the target");
            Assert.That(rising.y, Is.GreaterThan(0f), "it leaves the muzzle climbing");
            Assert.That(level.y, Is.LessThan(0f).And.GreaterThan(-.2f), "at the top it flies almost level");
            Assert.That(falling.y, Is.LessThan(0f), "it comes down on the mark");
            Assert.That(rising.x, Is.GreaterThan(0f), "it heads toward the target");
        }

        [TestCase(1f, RpgRocketVisual.ArcMin)]
        [TestCase(40f, RpgRocketVisual.ArcMax)]
        public void ArcHeightFor_ShortAndLongShots_StayWithinTheLimits(float distance, float expected)
        {
            float actual = RpgRocketVisual.ArcHeightFor(Vector3.zero, Vector3.forward * distance);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Strike_Fired_ARocketFliesFromTheMuzzleAndLandsWhenTheBlastGoesOff()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            foreach (var t in targets) t.DiscardWithoutReward();
            var player = game.player;
            Vector3 origin = player.Position;
            Vector3 mark = origin + Vector3.forward * 7f;
            player.DebugSetAimPoint(mark);
            game.runWeapons.ClearWaveEffects();
            var weapon = new RunWeapon { form = WeaponForm.RocketLauncher, variant = 0, revealed = true, rounds = game.runWeapons.ClipSize(WeaponForm.RocketLauncher, 0) };
            game.runWeapons.Hand[game.runWeapons.ActiveIndex] = weapon;

            game.runWeapons.HandleInput(true, true, false);
            var strike = AttackPool.Instance.actors.FirstOrDefault(a => a && a.gameObject.activeSelf && a.weapon == weapon && a.mode == AttackMode.Blast);
            Assert.That(strike, Is.Not.Null, "the strike is still a Blast field");
            Assert.That(strike.delay, Is.GreaterThan(0f), "and it still goes off after its delay");
            Assert.That(RpgRocketVisual.Carries(strike), Is.True, "a rocket flies to it");
            Vector3 target = Query.Flat(strike.transform.position);
            var rocket = UnityEngine.Object.FindObjectsByType<RpgRocketVisual>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Single(r => r.Strike == strike);
            Assert.That(Query.Flat(rocket.Position - origin).magnitude, Is.LessThan(player.radius + 1f), "it starts at the muzzle");

            int sequence = strike.Sequence;
            float total = strike.delay, highest = 0f, lastDelay = total;
            Vector3 lastSeen = rocket.Position;
            float deadline = Time.realtimeSinceStartup + 5f;
            while (strike.Sequence == sequence && strike.delay > 0f && strike.gameObject.activeSelf)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out waiting for the strike to go off.");
                await Awaitable.NextFrameAsync();
                if (!rocket.gameObject.activeSelf) break;
                highest = Mathf.Max(highest, rocket.Position.y);
                lastSeen = rocket.Position;
                lastDelay = strike.delay;
            }
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();

            Assert.That(highest, Is.GreaterThan(RpgRocketVisual.ArcMin), "it climbs on an arc");
            Assert.That(lastDelay / total, Is.LessThan(.2f), "it was seen close to the landing");
            Assert.That(Query.Flat(lastSeen) - target, Has.Property("magnitude").LessThan(2f), "it came down on the mark");
            Assert.That(RpgRocketVisual.Carries(strike), Is.False, "the rocket is gone once the blast has gone off");
            Assert.That(rocket.gameObject.activeSelf, Is.False);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AnomalyArena
{
    /// <summary>
    /// The enemy lab's weapon lab (EnemyLab.Weapons.cs). Every weapon the collection lists, in each of its anomalies, goes through the lab's
    /// entry point (EnemyLab.Equip, RunWeapons.LabEquip) into the right slot, known, and attacks through the game's own path: a hand weapon
    /// through RunWeapons.HandleInput (a press; a charged one held, then let go), an auto weapon through the game's own tick, where the Orbit
    /// Blades and the Gunner must also hit or shoot the target in reach. The picker (ArenaCodex.OpenWeaponPicker) has a button for every
    /// anomaly, equips on a click, and keeps the mouse buttons from the weapon while it is open.
    /// </summary>
    [TestFixture]
    public class WeaponLabTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/EnemyLab.unity";

        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

        [Test, LoadScene(Scene), Category("Integration"), Timeout(240000)]
        public async Task LabEquip_EveryWeaponAndAnomaly_TakesItsSlotAndAttacks()
        {
            var (game, lab) = await StartLab();
            var weapons = game.runWeapons;
            var player = game.player;
            Vector3 start = Query.Flat(player.Position), lane = OpenLane(start);
            var failures = new List<string>();
            Enemy target = null;
            foreach (var form in ArenaCodex.ListedWeapons())
                for (int variant = 0; variant < (RunWeapon.IsAnomalousForm(form) ? 2 : 1); variant++)
                {
                    string name = $"{form} {variant}";
                    lab.ClearAutoSlots();
                    V3CombatSmokeTest.Teleport(player, start);
                    player.CancelDisplacement();
                    if (!await Ready(game))
                    {
                        failures.Add($"{name}: the player never got ready to fire ({player.State})");
                        continue;
                    }
                    if (!target || !target.IsAlive) target = SpawnTarget(lab, player, lane);
                    if (target) V3CombatSmokeTest.Teleport(target, start + lane * 5f);
                    Physics.SyncTransforms();

                    var w = lab.Equip(form, variant);
                    if (w == null)
                    {
                        failures.Add(name + ": the lab equipped nothing");
                        continue;
                    }
                    bool auto = RunWeapon.IsAutoForm(form);
                    if (w.form != form || w.variant != variant || !w.revealed) failures.Add($"{name}: got {w.form} {w.variant}, known {w.revealed}");
                    if (auto ? Array.IndexOf(weapons.Auto, w) < 0 : weapons.Hand[weapons.ActiveIndex] != w)
                        failures.Add(name + (auto ? ": not in an auto slot" : ": not in the hand in use"));
                    if (!(auto ? await RunAuto(game, w, target) : await FireHand(game, w, target, lane))) failures.Add(name + ": no attack started");
                }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));

            // The panel's settings go onto the weapon equipped next: Mk, Tame and Twist on a hand anomaly weapon, none of them on the Pistol.
            lab.weaponMk = 3;
            lab.weaponTame = lab.weaponTwist = true;
            var rifle = lab.Equip(WeaponForm.Rifle, 0);
            Assert.That(rifle.mk, Is.EqualTo(3), "the lab's Mk");
            Assert.That(rifle.Has(UpgradeAxis.Tame) && rifle.Has(UpgradeAxis.Twist), Is.True, "the lab's Tame and Twist");
            var pistol = lab.Equip(WeaponForm.Pistol, 0);
            Assert.That(pistol.mk, Is.EqualTo(1), "the Pistol takes no Mk");
            Assert.That(pistol.axes & (UpgradeAxis.Tame | UpgradeAxis.Twist), Is.EqualTo(UpgradeAxis.None), "nor Tame or Twist");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(60000)]
        public async Task Picker_HasEveryAnomaly_EquipsOnClick_AndKeepsTheButtonsFromTheWeaponWhileOpen()
        {
            var (game, lab) = await StartLab();
            lab.TogglePicker();
            var codex = Object.FindAnyObjectByType<ArenaCodex>();
            Assert.That(codex && codex.PickingWeapon, Is.True, "F4 opens the collection's weapons page as the picker");
            Assert.That(PlayerController.InputGate, Is.Not.Null, "the lab gates the weapon's buttons");
            Assert.That(PlayerController.InputGate(PlayerAct.Fire), Is.False, "the left button does not reach the weapon while the picker is open");
            Assert.That(PlayerController.InputGate(PlayerAct.Move), Is.True, "the player still walks");

            var picks = Object.FindObjectsByType<V5Plate>(FindObjectsSortMode.None).Where(plate => plate.name.StartsWith("Pick.", StringComparison.Ordinal)).ToList();
            int expected = ArenaCodex.ListedWeapons().Sum(form => RunWeapon.IsAnomalousForm(form) ? 2 : 1);
            Assert.That(picks.Count, Is.EqualTo(expected), "a button for each anomaly of every listed weapon, none hidden as not met");
            foreach (var plate in picks)
            {
                var detail = plate.transform.parent.Find("Detail")?.GetComponent<UnityEngine.UI.Text>();
                Assert.That(detail ? detail.text : "", Is.Empty, plate.name + ": the picker's entry is its picture, name and buttons, no text");
            }

            picks.First(plate => plate.name == $"Pick.{WeaponForm.Railgun}.1").Button.onClick.Invoke();
            Assert.That(codex.PickingWeapon, Is.False, "a pick closes the picker");
            var held = game.runWeapons.Active;
            Assert.That(held != null && held.form == WeaponForm.Railgun && held.variant == 1, Is.True, "the picked anomaly is in the hand in use");
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Assert.That(PlayerController.InputGate(PlayerAct.Fire), Is.True, "the weapon fires again once the picker is closed");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(60000)]
        public async Task FlameStream_IsDrawnAheadOfTheMuzzle_WhileAPointBlankEnemyIsStillBurnt() =>
            await SprayIsDrawnAheadOfTheMuzzle(WeaponForm.Flamethrower, 0, weapons => weapons.upgrades.streamDrawOffset, weapons => weapons.StreamDrawnFrom);

        [Test, LoadScene(Scene), Category("Integration"), Timeout(60000)]
        public async Task BlizzardSpray_IsDrawnAheadOfTheMuzzle_WhileAPointBlankEnemyIsStillHit() =>
            await SprayIsDrawnAheadOfTheMuzzle(WeaponForm.CryoCannon, 1, weapons => weapons.upgrades.blizzardDrawOffset, weapons => weapons.BlizzardDrawnFrom);

        /// <summary>A spray's picture starts its offset ahead of the player, straight along the aim, while an enemy touching the player,
        /// inside that offset, is still hit.</summary>
        static async Task SprayIsDrawnAheadOfTheMuzzle(WeaponForm form, int variant, Func<RunWeapons, float> offsetOf, Func<RunWeapons, Vector3> drawnFrom)
        {
            var (game, lab) = await StartLab();
            var weapons = game.runWeapons;
            var player = game.player;
            Vector3 start = Query.Flat(player.Position), lane = OpenLane(start);
            var target = SpawnTarget(lab, player, lane);
            Assume.That(target, Is.Not.Null, "a target spawned");
            await Awaitable.WaitForSecondsAsync(.5f);
            var spray = lab.Equip(form, variant);
            Assume.That(spray, Is.Not.Null);
            V3CombatSmokeTest.Teleport(player, start);
            player.CancelDisplacement();
            // Touching the player, straight ahead.
            V3CombatSmokeTest.Teleport(target, start + lane * (player.radius + target.radius));
            Physics.SyncTransforms();
            await Awaitable.FixedUpdateAsync();
            player.DebugSetAim(Query.Flat(target.Position - player.Position));
            float offset = offsetOf(weapons), dealt = PlayerOutput.Total;
            Assume.That(offset, Is.GreaterThan(.5f), "the drawn spray starts beyond the muzzle by default");

            weapons.HandleInput(true, true, false);
            Vector3 drawn = Query.Flat(drawnFrom(weapons) - player.Position);
            weapons.HandleInput(false, false, true);

            Assert.That(drawn.magnitude, Is.EqualTo(offset).Within(.02f), "the spray is drawn from the offset ahead of the player");
            Assert.That(Vector3.Dot(drawn.normalized, player.AimDirection), Is.GreaterThan(.99f), "straight along the aim");
            Assert.That(PlayerOutput.Total, Is.GreaterThan(dealt), "an enemy touching the player, inside the offset, is still hit");
        }

        /// <summary>A hand weapon pressed through the game's input path, then held (or let go, for a charged shot) until it attacks.</summary>
        static async Task<bool> FireHand(GameManager game, RunWeapon w, Enemy target, Vector3 lane)
        {
            var weapons = game.runWeapons;
            Aim(game.player, target, lane);
            // The Capacitor fires only the charge it stored by walking: a full one here.
            if (w.form == WeaponForm.ArcCoil && w.variant == 1) w.charge = weapons.upgrades.capacitorMax;
            int before = Pulses(game, w);
            weapons.HandleInput(true, true, false);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!Attacked(game, w, before) && Time.realtimeSinceStartup < deadline)
            {
                await Awaitable.NextFrameAsync();
                Aim(game.player, target, lane);
                // Charged Shot and Scatter Focus leave on release; the Railgun's Lance leaves by itself once charged.
                if (w.charging && (w.form is WeaponForm.Rifle or WeaponForm.ScatterCannon)) weapons.HandleInput(false, false, true);
                else weapons.HandleInput(false, true, false);
            }
            bool attacked = Attacked(game, w, before);
            weapons.HandleInput(false, false, true);
            return attacked;
        }

        /// <summary>An auto weapon left to the game's tick: it must run (its clock turns), and the Orbit Blades and the Gunner must also hit
        /// or shoot the target put in their reach.</summary>
        static async Task<bool> RunAuto(GameManager game, RunWeapon w, Enemy target)
        {
            var weapons = game.runWeapons;
            int before = Pulses(game, w);
            float angle = w.orbitAngle;
            // The Orbit Blades cut what stands on their circle: the target goes just ahead of the first blade.
            if (w.form == WeaponForm.OrbitBlades && target)
            {
                float radius = weapons.roster.Get(w.form).rangeA * w.Reach, at = (w.orbitAngle + 25f) * Mathf.Deg2Rad;
                V3CombatSmokeTest.Teleport(target, Query.Flat(game.player.Position) + new Vector3(Mathf.Cos(at), 0f, Mathf.Sin(at)) * radius);
                Physics.SyncTransforms();
            }
            bool mustHit = w.form == WeaponForm.OrbitBlades || w.form == WeaponForm.SentryDrone && w.variant == 0;
            float deadline = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < deadline && !(mustHit ? Pulses(game, w) > before : w.orbitAngle > angle + 1f))
                await Awaitable.NextFrameAsync();
            return weapons.Holds(w) && w.orbitAngle > angle && (!mustHit || Pulses(game, w) > before);
        }

        /// <summary>The weapon attacked: its slot's attack count rose (GameManager.NoteWeaponAttack, the bottom row's flash), one of its
        /// shots is out, or it flies the player (Launch Yourself).</summary>
        static bool Attacked(GameManager game, RunWeapon w, int before)
        {
            if (Pulses(game, w) > before || game.player.State == CharacterState.Dashing) return true;
            foreach (var actor in AttackPool.Instance.actors)
                if (actor && actor.gameObject.activeSelf && actor.weapon == w) return true;
            return false;
        }

        static int Pulses(GameManager game, RunWeapon w)
        {
            var ui = game.UiSnapshot;
            int slot = Array.IndexOf(game.runWeapons.Hand, w);
            if (slot >= 0) return ui.handSlots[slot].pulses;
            slot = Array.IndexOf(game.runWeapons.Auto, w);
            return slot >= 0 && slot < ui.autoSlots.Length ? ui.autoSlots[slot].pulses : 0;
        }

        static void Aim(PlayerController player, Enemy target, Vector3 lane)
        {
            if (target && target.IsAlive) player.DebugSetAimPoint(target.Position);
            else player.DebugSetAim(lane);
        }

        /// <summary>A Brute down the lane that walks up but never strikes, so nothing stuns the player between weapons.</summary>
        static Enemy SpawnTarget(EnemyLab lab, PlayerController player, Vector3 lane)
        {
            player.DebugSetAim(lane);
            lab.selected = EnemyKind.Brute;
            lab.spawnDistance = 5f;
            var enemy = lab.Spawn();
            if (enemy) enemy.HoldAttacks(1e4f);
            return enemy;
        }

        static async Task<bool> Ready(GameManager game)
        {
            float deadline = Time.realtimeSinceStartup + 6f;
            while (!game.IsCombatActive || game.player.State != CharacterState.Normal || game.player.ActionsBlocked)
            {
                if (Time.realtimeSinceStartup > deadline) return false;
                await Awaitable.NextFrameAsync();
            }
            return true;
        }

        /// <summary>One of eight ways from the start with 8 cells of open ground and no wall.</summary>
        static Vector3 OpenLane(Vector3 from)
        {
            var map = WorldMap.Active;
            for (int i = 0; i < 8; i++)
            {
                var dir = Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward;
                bool open = true;
                for (float d = 0f; d <= 8f && open; d += .5f) open = map.IsWalkable(from + dir * d, 1f, true);
                if (open && !Physics.SphereCast(Query.AtCastHeight(from), .8f, dir, out _, 8f, GameManager.WallMask, QueryTriggerInteraction.Ignore)) return dir;
            }
            Assert.Inconclusive("No open lane of 8 cells from the lab player's start.");
            return Vector3.forward;
        }

        static async Task<(GameManager game, EnemyLab lab)> StartLab()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && ArenaText.Ready && WorldMap.Active && Object.FindAnyObjectByType<EnemyLab>(), 12f, "scene, localization, map and lab");
            var game = GameManager.Instance;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (game.RunPhase != ArenaUiState.WaveActive)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"The lab never reached combat; stuck in {game.RunPhase}.");
                if (game.RunPhase == ArenaUiState.Loadout) game.ExecuteUiCommand(ArenaUiCommand.ChooseLoadout, 0);
                await Awaitable.NextFrameAsync();
            }
            var lab = Object.FindAnyObjectByType<EnemyLab>();
            lab.invulnerable = true;
            lab.slowMotion = false;
            lab.rewards = false;
            lab.elite = false;
            await Awaitable.NextFrameAsync();
            return (game, lab);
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

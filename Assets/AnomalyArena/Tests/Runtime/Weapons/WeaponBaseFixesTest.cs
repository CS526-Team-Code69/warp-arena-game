using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>Weapon base fixes: self-hits, spawn points in walls, Bombard, Chain Coil,
    /// lost knives, flat self-damage, Whirl, Capacitor, Deflect, Shatter, Blizzard, walls shielding area hits, ice patches,
    /// Execute and Chain lines, hook hold, lob landing, Gunner, re-infuse cards and the changed numbers.</summary>
    [TestFixture]
    public class WeaponBaseFixesTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [TearDown]
        public void RestoreClock()
        {
            Time.timeScale = 1f;
            DifficultyScales.Neutral = true;
        }

        static RunWeapon Equip(GameManager game, WeaponForm form, int variant, UpgradeAxis axes = UpgradeAxis.None, int mk = 1)
        {
            game.runWeapons.ClearWaveEffects();
            var weapon = new RunWeapon { form = form, variant = variant, revealed = true, axes = axes, mk = mk, rounds = game.runWeapons.ClipSize(form, variant) };
            // Built-in elements as CreateWeapon sets them.
            weapon.element = form switch { WeaponForm.Flamethrower => ElementKind.Fire, WeaponForm.CryoCannon => ElementKind.Frost, WeaponForm.ArcCoil => ElementKind.Lightning, WeaponForm.SporeLauncher => ElementKind.Poison, _ => ElementKind.None };
            weapon.builtInElement = weapon.element != ElementKind.None;
            if (weapon.builtInElement) weapon.axes |= UpgradeAxis.Infusion;
            game.runWeapons.Hand[game.runWeapons.ActiveIndex] = weapon;
            return weapon;
        }

        static RunWeapon EquipAuto(GameManager game, WeaponForm form, int variant)
        {
            var weapon = new RunWeapon { form = form, variant = variant, revealed = true };
            game.runWeapons.Auto[0] = weapon;
            return weapon;
        }

        /// <summary>The weapon's damage multiplier now (Mk, cards, global factors): one hit divided by its asset value.</summary>
        static float Scale(GameManager game, RunWeapon w)
        {
            var d = game.runWeapons.roster.Get(w.form);
            return game.runWeapons.HitDamage(w) / (w.variant == 0 ? d.damageA : d.damageB);
        }

        static float TakenFactor(GameManager game) => game.progression.Stats.DamageTakenMultiplier;

        /// <summary>A Bulwark wall across the aim, centred this far ahead of the player.</summary>
        static void WallAhead(GameManager game, float distance, float width = 4f)
        {
            WorldMap.Active.CreateWall(game.player.Position + Query.Flat(game.player.AimDirection).normalized * distance, width, 60f, 0f, game.player);
            Physics.SyncTransforms();
        }

        static void ClearWalls()
        {
            foreach (var wall in WorldMap.Active.temporaryWalls) if (wall && wall.gameObject.activeSelf) wall.gameObject.SetActive(false);
            Physics.SyncTransforms();
        }

        static void Place(Enemy enemy, Vector3 at, bool movable = false)
        {
            V3CombatSmokeTest.Teleport(enemy, at);
            if (movable) enemy.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
            Physics.SyncTransforms();
        }

        static void LeaveHp(Combatant body, float hp) =>
            body.ReceiveDamage(new DamageInfo { amount = body.Hp - hp, source = DamageSource.Poison, ignoreShield = true });

        static async Task Until(Func<bool> done, float timeout, string operation)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (!done())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"Timed out waiting for {operation}.");
                await Awaitable.NextFrameAsync();
            }
        }

        static async Task Seconds(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) await Awaitable.NextFrameAsync();
        }

        static bool ActiveActors(RunWeapon w, AttackMode mode) =>
            AttackPool.Instance.actors.Any(a => a && a.gameObject.activeSelf && a.weapon == w && a.mode == mode);

        // ───── The charged weapons read whether the button is held (2026-12-25) ─────

        [TestCase(WeaponForm.Rifle, 0)]
        [TestCase(WeaponForm.ScatterCannon, 1)]
        [TestCase(WeaponForm.Railgun, 0)]
        [LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task ChargedWeapon_PressedDuringItsCooldownAndHeld_ChargesOnceItIsReady(WeaponForm form, int variant)
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            var weapons = game.runWeapons;
            var sut = Equip(game, form, variant);
            sut.cooldown = .3f;

            weapons.HandleInput(true, true, false);
            bool tooEarly = sut.charging;
            await Until(() => { weapons.HandleInput(false, true, false); return sut.charging; }, 3f, "the held button to start the charge");

            Assert.That(tooEarly, Is.False, "nothing starts during the cooldown");
            Assert.That(sut.charging, Is.True, "the button still held starts the charge once the cooldown is over");
        }

        [TestCase(WeaponForm.Rifle, 0)]
        [TestCase(WeaponForm.ScatterCannon, 1)]
        [LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task ChargedWeapon_ButtonFoundUpWithNoReleaseSeen_DropsTheChargeWithoutAShot(WeaponForm form, int variant)
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            var weapons = game.runWeapons;
            var sut = Equip(game, form, variant);
            weapons.HandleInput(true, true, false);
            await Seconds(.2f);
            Assume.That(sut.charging && sut.charge > 0f, Is.True, "it charges");

            // The pause, a card pick or the character page had the input when the button came up.
            weapons.HandleInput(false, false, false);

            Assert.That((sut.charging, sut.charge), Is.EqualTo((false, 0f)), "the charge is gone");
            Assert.That(weapons.MoveMultiplier, Is.EqualTo(1f), "and the player walks at full speed again");
            Assert.That(ActiveActors(sut, AttackMode.Bolt) || sut.burstLeft > 0, Is.False, "nothing was fired");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task DropCharge_EndsAHeldCharge_ButNotTheLancesOwnWindUp()
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            var weapons = game.runWeapons;
            var rifle = Equip(game, WeaponForm.Rifle, 0);
            weapons.HandleInput(true, true, false);
            weapons.DropCharge();
            bool rifleCharges = rifle.charging;
            var lance = Equip(game, WeaponForm.Railgun, 0);
            weapons.HandleInput(true, true, false);
            weapons.DropCharge();

            Assert.That(rifleCharges, Is.False, "a charge kept by holding the button ends with it");
            Assert.That(lance.charging, Is.True, "the Lance, set off by one press, goes on");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task ChargedShot_PressedAndLetGoInOneFrame_LeavesAtOnce()
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            var rifle = Equip(game, WeaponForm.Rifle, 0);

            game.runWeapons.HandleInput(true, false, true);

            Assert.That(rifle.charging, Is.False, "it does not wait for a release that has already been");
            Assert.That(ActiveActors(rifle, AttackMode.Bolt), Is.True, "the tap fires its weak round");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Lance_HeldDown_FiresOnceForEachPress()
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            var weapons = game.runWeapons;
            var lance = Equip(game, WeaponForm.Railgun, 0);
            weapons.HandleInput(true, true, false);
            await Until(() => { weapons.HandleInput(false, true, false); return !lance.charging; }, 3f, "the Lance's own shot");
            Assume.That(lance.cooldown, Is.GreaterThan(0f), "it fired");
            lance.cooldown = 0f;

            for (int i = 0; i < 5; i++)
            {
                await Awaitable.NextFrameAsync();
                weapons.HandleInput(false, true, false);
            }
            bool againWhileHeld = lance.charging;
            weapons.HandleInput(false, false, true);
            weapons.HandleInput(true, true, false);

            Assert.That(againWhileHeld, Is.False, "holding on does not set it off again");
            Assert.That(lance.charging, Is.True, "the next press does");
        }

        // ───── A. Broken ─────

        /// <summary>The scene's self-damage scale (RunWeapons.selfDamageScale) holds for damage that comes a point at a tick too: the floor of
        /// 1 for every tick used to undo it (2026-12-25).</summary>
        [TestCase(DamageSource.Hit, 1f, 50)]
        [TestCase(DamageSource.Burn, 1f, 50)]
        [TestCase(DamageSource.Burn, 3f, 20)]
        [LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task OwnDamageOverTime_TakesTheScenesSelfScale_InWholePoints(DamageSource source, float tick, int ticks)
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            DifficultyScales.Neutral = false;
            var player = game.player;
            float scale = game.runWeapons.SelfDamageScale;
            Assume.That(scale, Is.InRange(.1f, .9f), "the scene softens the player's own weapons");
            Assume.That(TakenFactor(game), Is.EqualTo(1f), "no card changes the damage taken");
            player.maxHp = 1000f;
            player.ResetForSpawn();
            var fire = Equip(game, WeaponForm.Flamethrower, 1);
            var hurt = new System.Collections.Generic.List<float>();
            player.DamageTaken += (_, amount) => hurt.Add(amount);

            for (int i = 0; i < ticks; i++)
            {
                // A tick of standing in the player's own fire patch, or of a burn the player's own weapon started.
                var info = source == DamageSource.Hit ? DamageInfo.Attack(tick, player) : new DamageInfo { amount = tick, source = source, dealer = player };
                if (source == DamageSource.Hit) { info.weapon = fire; info.continuousSource = fire; }
                player.ReceiveDamage(info);
            }

            Assert.That(1000f - player.Hp, Is.EqualTo(tick * ticks * scale).Within(1f), "the ticks hurt their scaled sum");
            Assert.That(hurt, Has.All.Matches<float>(amount => Mathf.Approximately(amount, Mathf.Round(amount))), "a whole point or more at a time");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task SelfHit_OwnAttack_IgnoresProtectionGrantsNoneAndAddsNoStacks()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var player = game.player; var status = ElementStatus.For(player);
            status.ClearStatuses();
            float hp = player.Hp;
            var self = DamageInfo.Attack(2f, player); self.element = ElementKind.Fire;

            Assert.That(player.ReceiveDamage(self), Is.True);
            Assert.That(player.Hp, Is.EqualTo(hp - 2f * TakenFactor(game)).Within(.01f), "a self-hit still hurts");
            Assert.That(player.Protected, Is.False, "a self-hit grants no hit protection");
            Assert.That(status.Fire, Is.Zero, "a self-hit adds no element stacks");

            player.ProtectFor(5f);
            hp = player.Hp;
            Assert.That(player.ReceiveDamage(self), Is.True, "protection does not block a self-hit");
            Assert.That(player.Hp, Is.LessThan(hp));
            Assert.That(player.ReceiveDamage(DamageInfo.Attack(1f, targets[0])), Is.False, "protection still blocks enemies");

            player.ClearWaveState();
            Assert.That(player.ReceiveDamage(DamageInfo.Attack(1f, targets[0])), Is.True);
            Assert.That(player.Protected, Is.True, "an enemy hit still grants protection");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Wildfire_PatchAtYourFeet_BurnsYouAtTheBaseShareOfItsTicks()
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            var player = game.player; var status = ElementStatus.For(player);
            var wildfire = Equip(game, WeaponForm.Flamethrower, 1);
            status.ClearStatuses();
            player.DebugSetAimPoint(player.Position);
            Assume.That(TakenFactor(game), Is.EqualTo(1f).Within(.001f), "starting stats take damage as dealt");
            float hp = player.Hp;

            game.runWeapons.HandleInput(true, true, false);
            await Until(() => player.Hp < hp, 2f, "the patch lands under the player and burns");
            float first = player.Hp;
            Assert.That(player.Protected, Is.False, "the own patch grants no protection");
            // Ticks come every 0.25 s and a self-hit grants no protection, so the patch keeps burning: over 2 s, 8 ticks of the
            // base share. The fraction a tick cannot deal carries over instead of each tick rounding up to the 1-damage floor.
            float share = game.runWeapons.roster.Get(WeaponForm.Flamethrower).damageB * game.runWeapons.upgrades.wildfireSelfShare;
            Assume.That(share, Is.LessThan(1f), "a share below the floor is the case the carry is for");
            await Seconds(2f);
            float lost = first - player.Hp;
            Assert.That(lost, Is.EqualTo(8f * share).Within(1.01f), "about the base share per tick, not the floor of 1 per tick");
            Assert.That(lost, Is.LessThan(8f), "the 1-damage floor no longer rounds every tick up");
            Assert.That(status.Fire, Is.Zero, "the own fire adds no burn stacks");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task ReverseShot_BackAgainstAWall_BouncesOffItIntoTheLane()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            Equip(game, WeaponForm.Rifle, 1);
            // A wall whose face touches the player's back: the round must start in front of it and bounce.
            game.player.DebugSetAim(Vector3.back);
            WallAhead(game, game.player.radius + .5f);
            game.player.DebugSetAim(Vector3.forward);

            game.runWeapons.HandleInput(true, true, false);

            await Until(() => targets[0].Hp < targets[0].maxHp, 3f, "the round bounces off the wall behind and hits the first target ahead");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task SwarmRocket_StartingInsideAnEnemy_BurstsOnThatEnemy()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var rocket = AttackPool.Instance.Acquire();
            Assert.That(rocket, Is.Not.Null);
            rocket.Configure(AttackMode.Bolt, game.player, new RunWeapon { form = WeaponForm.SwarmLauncher, variant = 0, revealed = true },
                targets[0].Position, Vector3.forward, 10f, 0f, 15f, 15f, 0f, 3f);
            rocket.mode = AttackMode.Swarm; rocket.radius = 1.5f;

            await Until(() => !rocket.gameObject.activeSelf, 1f, "the rocket bursts");

            Assert.That(targets[0].Hp, Is.EqualTo(targets[0].maxHp - 10f).Within(.01f), "a start overlap bursts where the rocket is, not at the map centre");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Bombard_StandingStill_FirstBlastWaitsAndMissesYouAndStopsAtAWall()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var tuning = game.runWeapons.upgrades;
            var bombard = Equip(game, WeaponForm.SwarmLauncher, 1);
            float hp = game.player.Hp;

            game.runWeapons.HandleInput(true, true, false);
            var blasts = AttackPool.Instance.actors.Where(a => a && a.gameObject.activeSelf && a.weapon == bombard && a.mode == AttackMode.Blast).ToArray();
            Assert.That(blasts, Has.Length.EqualTo(tuning.bombardBlasts), "an open lane gets every blast");
            Assert.That(blasts.Min(a => a.delay), Is.GreaterThanOrEqualTo(tuning.bombardFuse - .001f), "even the first blast waits for its fuse");
            Assert.That(blasts.Min(a => Query.Flat(a.point - game.player.Position).magnitude), Is.EqualTo(tuning.bombardStart).Within(.01f));
            float far = blasts.Max(a => Query.Flat(a.point - game.player.Position).magnitude);
            Assert.That(far, Is.EqualTo(game.runWeapons.roster.Get(WeaponForm.SwarmLauncher).rangeB).Within(.01f), "the last blast sits at the range");
            await Until(() => !ActiveActors(bombard, AttackMode.Blast), 3f, "all blasts go off");
            Assert.That(game.player.Hp, Is.EqualTo(hp), "standing still is safe");
            Assert.That(targets[0].Hp, Is.LessThan(targets[0].maxHp), "the line hits the first target");

            WallAhead(game, 5f);
            bombard.cooldown = 0f;
            game.runWeapons.HandleInput(true, true, false);
            blasts = AttackPool.Instance.actors.Where(a => a && a.gameObject.activeSelf && a.weapon == bombard && a.mode == AttackMode.Blast).ToArray();
            Assert.That(blasts.Length, Is.InRange(1, tuning.bombardBlasts - 1), "blasts past the wall are not placed");
            Assert.That(blasts.Max(a => Query.Flat(a.point - game.player.Position).magnitude), Is.LessThan(4.5f), "none beyond the wall face");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task ChainCoil_NobodyInTheCone_DischargesNothing()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var chain = Equip(game, WeaponForm.ArcCoil, 0);
            var status = ElementStatus.For(game.player);
            status.ClearStatuses();
            // Close by but 90° off an aim pointing away from the lane.
            Place(targets[0], game.player.Position + Vector3.right * 2f);
            game.player.DebugSetAim(Vector3.back);

            game.runWeapons.HandleInput(true, true, false);

            Assert.That(targets[0].Hp, Is.EqualTo(targets[0].maxHp), "no backlash on the enemy beside you");
            Assert.That(status.Lightning, Is.Zero, "no current returns to you");
            Assert.That(chain.cooldown, Is.GreaterThan(0f), "the dry click still costs the cooldown");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task ChainCoil_ThreeInALane_HitsEachOnceDrawsArcs_UnusedJumpsChargeOnlyYou()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var chain = Equip(game, WeaponForm.ArcCoil, 0);
            var status = ElementStatus.For(game.player);
            status.ClearStatuses();
            float hit = game.runWeapons.HitDamage(chain);

            game.runWeapons.HandleInput(true, true, false);

            // Five jumps, three targets: two unused jumps return. The first target stands 3 cells away, inside the return ring.
            Assert.That(targets[1].Hp, Is.EqualTo(targets[1].maxHp - hit).Within(.01f), "no element jump adds damage on top of the chain");
            Assert.That(targets[2].Hp, Is.EqualTo(targets[2].maxHp - hit).Within(.01f));
            // The 10-27 doc (document 0149, P21): the returning current no longer shocks the enemies around you.
            Assert.That(targets[0].Hp, Is.EqualTo(targets[0].maxHp - hit).Within(.01f), "only the arc's own hit");
            Assert.That(status.Lightning + (status.Paralysed ? 99f : 0f), Is.EqualTo(2f).Within(.01f), "one Lightning per unused jump on you");
            Assert.That(game.runWeapons.Tracers.Count, Is.EqualTo(3), "an arc to each target");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task ChainCoil_FourUnusedJumps_EachChargesYou_NoEnemyNearYouIsShocked()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var chain = Equip(game, WeaponForm.ArcCoil, 0);
            var status = ElementStatus.For(game.player);
            status.ClearStatuses();
            targets[2].DiscardWithoutReward();
            // Everyone stays inside the sandbox's clear lane: on some map variants a wall stands right behind the lane's start, and it
            // would hide the body behind you from the return ring.
            V3CombatSmokeTest.Teleport(game.player, game.player.Position + Vector3.forward * 4f);
            Place(targets[0], game.player.Position + Vector3.forward * 5f);
            Place(targets[1], game.player.Position + Vector3.back * 2f);

            game.runWeapons.HandleInput(true, true, false);

            Assert.That(targets[0].Hp, Is.EqualTo(targets[0].maxHp - game.runWeapons.HitDamage(chain)).Within(.01f), "the arc hits the target in the cone");
            Assert.That(targets[1].Hp, Is.EqualTo(targets[1].maxHp), "the enemy beside you takes nothing from the returning current (P21)");
            Assert.That(status.Lightning, Is.EqualTo(4f).Within(.01f), "your own Lightning still counts every unused jump");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task LightningHit_NoJumpFlag_AddsStacksWithoutJumping()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            Place(targets[1], targets[0].Position + Vector3.right * 1.5f);
            var info = DamageInfo.Attack(5f, game.player); info.element = ElementKind.Lightning; info.noLightningJump = true;

            targets[0].ReceiveDamage(info);
            Assert.That(ElementStatus.For(targets[0]).Lightning, Is.GreaterThan(0f), "the hit still adds Lightning");
            Assert.That(targets[1].Hp, Is.EqualTo(targets[1].maxHp), "no element jump to the neighbour");

            info.noLightningJump = false;
            targets[0].ReceiveDamage(info);
            Assert.That(targets[1].Hp, Is.LessThan(targets[1].maxHp), "an ordinary Lightning hit still jumps");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task ThrowingKnife_SwallowedByAHole_ComesBackToItsSlotAfterTheWait()
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            var tuning = game.runWeapons.upgrades;
            float wait = tuning.knifeHoleReturn;
            try
            {
                tuning.knifeHoleReturn = .6f;
                var knife = Equip(game, WeaponForm.Knife, 0);
                int slot = game.runWeapons.ActiveIndex;
                game.runWeapons.HandleInput(true, true, false);
                var actor = AttackPool.Instance.actors.First(a => a && a.gameObject.activeSelf && a.weapon == knife);

                actor.SwallowedByHole();

                Assert.That(game.runWeapons.Hand[slot], Is.SameAs(knife), "the knife stays in its slot");
                Assert.That(knife.inFlight, Is.False);
                Assert.That(knife.cooldown, Is.EqualTo(.6f).Within(.02f), "it is back after the wait");
                Assert.That(game.runWeapons.GetCooldownDuration(knife), Is.EqualTo(.6f).Within(.001f), "the slot shows the wait as a cooldown");
                Assert.That(game.UiSnapshot.handSlots[slot].cooldown01, Is.GreaterThan(.9f));
                await Until(() => knife.cooldown <= 0f, 2f, "the knife comes back");
                game.runWeapons.HandleInput(true, true, false);
                Assert.That(knife.inFlight, Is.True, "it can be thrown again");
            }
            finally { tuning.knifeHoleReturn = wait; }
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Meltdown_HighMk_HurtsEnemiesScaledButYouOnlyTheFlatBase()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var tuning = game.runWeapons.upgrades;
            var gun = Equip(game, WeaponForm.Minigun, 1, mk: 5);
            Place(targets[0], game.player.Position + Vector3.forward * 2f);
            ElementStatus.For(game.player).ClearStatuses();
            float hp = game.player.Hp, scale = Scale(game, gun);
            gun.heat = 3.95f;

            game.runWeapons.HandleInput(true, true, false);

            Assert.That(game.player.Hp, Is.EqualTo(hp - tuning.meltdownDamage * TakenFactor(game)).Within(.01f), "you take the flat 20");
            Assert.That(targets[0].Hp, Is.EqualTo(targets[0].maxHp - tuning.meltdownDamage * scale).Within(.01f), "enemies take the scaled blast");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Strike_AtYourOwnFeet_HurtsYouTheBaseValue()
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            Equip(game, WeaponForm.RocketLauncher, 0, mk: 4);
            game.player.DebugSetAimPoint(game.player.Position);
            float hp = game.player.Hp;

            game.runWeapons.HandleInput(true, true, false);
            await Until(() => game.player.Hp < hp, 2f, "the strike lands on the player");

            // Rule R6, Q105: a starting form's backfire also takes the starting-form factor (10 -> 5), never the Mk or cards.
            float starting = game.runWeapons.StartingFormDamageFactor(WeaponForm.RocketLauncher);
            Assume.That(starting, Is.LessThan(1f), "the Rocket Launcher is a starting form with a damage factor below 1");
            Assert.That(hp - game.player.Hp, Is.EqualTo(game.runWeapons.roster.Get(WeaponForm.RocketLauncher).damageA * starting * TakenFactor(game)).Within(.01f),
                "the wielder takes damageA times the starting factor, not the Mk-scaled hit");
        }

        // Q87: the Whirl pulls only a lone enemy 5 to 12 cells away that you can see and that can be moved.
        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Whirl_SpireIsTheNearestLoneOne_GrabsTheMovableEnemyInstead()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            game.runWeapons.Hand[0] = game.runWeapons.Hand[1] = null;
            targets[2].DiscardWithoutReward();
            targets[0].Configure(game.waves.DefinitionOf(EnemyKind.Spire), 1f, false);
            targets[0].enabled = false;
            Place(targets[0], game.player.Position + Vector3.forward * 6f);
            Place(targets[1], game.player.Position + Vector3.forward * 11f, movable: true);
            Assume.That(targets[0].Immovable, Is.True);
            var whirl = EquipAuto(game, WeaponForm.SentryDrone, 1);

            await Until(() => whirl.whirled, 2f, "the drone grabs someone");

            Assert.That(whirl.whirled, Is.SameAs(targets[1]), "the immovable Spire is skipped");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Whirl_NoLoneEnemyFiveToTwelveCellsAway_LooksAgainAfterTheRetry()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            game.runWeapons.Hand[0] = game.runWeapons.Hand[1] = null;
            var tuning = game.runWeapons.upgrades;
            Place(targets[0], game.player.Position + Vector3.forward * 7f, movable: true);
            Place(targets[1], game.player.Position + Vector3.forward * 8.5f, movable: true);
            Place(targets[2], game.player.Position + Vector3.forward * 3f, movable: true);
            Assume.That(1.5f, Is.LessThan(tuning.whirlLoneRadius), "the pair stands too close to count as alone");
            Assume.That(3f, Is.LessThan(tuning.whirlMinRange), "the lone one is too close to count as far");
            var whirl = EquipAuto(game, WeaponForm.SentryDrone, 1);

            await Awaitable.NextFrameAsync(); await Awaitable.NextFrameAsync();

            Assert.That(whirl.whirled, Is.Null);
            Assert.That(whirl.cooldown, Is.GreaterThan(0f).And.LessThanOrEqualTo(tuning.whirlRetry), "it waits before looking again");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Whirl_WallInTheThrow_SlamsTheEnemyInFrontOfIt()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            game.runWeapons.Hand[0] = game.runWeapons.Hand[1] = null;
            targets[1].DiscardWithoutReward(); targets[2].DiscardWithoutReward();
            Vector3 origin = game.player.Position;
            Place(targets[0], origin + Vector3.forward * 10f, movable: true);
            game.runWeapons.ClearWaveEffects(); // the afterimage spot starts here, not where the wave began
            var whirl = EquipAuto(game, WeaponForm.SentryDrone, 1);
            float hit = game.runWeapons.HitDamage(whirl);

            await Until(() => whirl.whirled, 2f, "the beam locks on");
            WallAhead(game, 5f, 8f);
            await Until(() => !whirl.whirled, 3f, "the throw ends");
            await Awaitable.FixedUpdateAsync();

            float along = Vector3.Dot(Query.Flat(targets[0].Position - origin), Vector3.forward);
            Assert.That(along, Is.GreaterThan(5f), "the enemy comes down on its side of the wall");
            Assert.That(RunWeapons.ValidTeleportPoint(targets[0].Position, targets[0].radius * .9f), Is.True, "and not inside the wall");
            Assert.That(targets[0].State, Is.EqualTo(CharacterState.Normal), "it is let go");
            Assert.That(targets[0].maxHp - targets[0].Hp, Is.EqualTo(hit).Within(.01f), "the slam still hits it");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Capacitor_ChargesOnlyInHandFastNearEnemiesAndDischargesByShare()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var tuning = game.runWeapons.upgrades;
            var weapons = game.runWeapons;
            var capacitor = Equip(game, WeaponForm.ArcCoil, 1);
            int hand = weapons.ActiveIndex;
            weapons.Hand[1 - hand] = new RunWeapon { form = WeaponForm.Rifle, variant = 0, revealed = true };
            foreach (var t in targets) Place(t, t.Position + Vector3.forward * 8f);
            Vector3 home = game.player.Position;

            async Task Walk(int steps)
            {
                for (int i = 0; i < steps; i++)
                {
                    V3CombatSmokeTest.Teleport(game.player, home + (i % 2 == 0 ? Vector3.right : Vector3.zero));
                    await Awaitable.NextFrameAsync();
                }
                V3CombatSmokeTest.Teleport(game.player, home);
                await Awaitable.NextFrameAsync();
            }

            weapons.Switch();
            await Walk(4);
            Assert.That(capacitor.charge, Is.Zero, "a stowed Capacitor does not charge");
            weapons.Switch();

            await Walk(4);
            float far = capacitor.charge;
            Assert.That(far, Is.EqualTo(tuning.capacitorChargeFar * 4f).Within(.05f), "slow charge with no enemy close");

            capacitor.charge = 0f;
            Place(targets[0], home + Vector3.forward * 2f);
            await Walk(4);
            Assert.That(capacitor.charge, Is.EqualTo(tuning.capacitorChargeNear * 4f).Within(.05f), "fast charge with an enemy close");
            Assert.That(weapons.Charge01, Is.EqualTo(capacitor.charge / tuning.capacitorMax).Within(.001f), "the HUD bar shows the share of the maximum");

            float hit = weapons.HitDamage(capacitor);
            capacitor.charge = tuning.capacitorMinCharge - .5f;
            weapons.HandleInput(true, true, false);
            Assert.That(targets[0].Hp, Is.EqualTo(targets[0].maxHp), "a nearly empty click does nothing");
            Assert.That(capacitor.cooldown, Is.Zero, "and costs no cooldown");

            capacitor.charge = tuning.capacitorMax * .5f;
            float before = targets[0].Hp;
            weapons.HandleInput(true, true, false);
            Assert.That(before - targets[0].Hp, Is.EqualTo(hit * .5f).Within(.01f), "half the charge, half of damageB");

            capacitor.cooldown = 0f; capacitor.charge = tuning.capacitorMax;
            before = targets[0].Hp;
            // The last discharge left its Lightning on the target, and each stack adds to a player attack.
            float lightning = ElementStatus.For(targets[0]).LightningDamageTaken;
            weapons.HandleInput(true, true, false);
            Assert.That(before - targets[0].Hp, Is.EqualTo(hit * tuning.capacitorFullBonus * lightning).Within(.01f), "a full discharge hits harder");

            var status = ElementStatus.For(game.player);
            status.ClearStatuses();
            float hp = game.player.Hp;
            capacitor.cooldown = 0f; capacitor.charge = tuning.capacitorMax; capacitor.chargeFullTime = 3.98f;
            await Until(() => game.player.Hp < hp, 1f, "the full Capacitor discharges on you");
            Assert.That(hp - game.player.Hp, Is.EqualTo(tuning.capacitorSelfBlast * TakenFactor(game)).Within(.01f), "the self-discharge is the flat base");
            Assert.That(status.Lightning, Is.Zero, "your own discharge adds no Lightning");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Deflect_EnemyInTheField_TakesTheScaledLightHit()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            Place(targets[0], game.player.Position + Vector3.forward * 2f);
            var ring = EquipAuto(game, WeaponForm.ShieldRing, 0);
            float hit = game.runWeapons.HitDamage(ring);
            Assume.That(hit, Is.GreaterThan(1f));

            await Until(() => targets[0].Hp < targets[0].maxHp, 2f, "the field hits");

            Assert.That(targets[0].maxHp - targets[0].Hp, Is.EqualTo(hit).Within(.01f), "damageA times the weapon's multiplier, not the floor of 1");
        }

        // ───── B. Unfun / balance ─────

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Shatter_ThreeShardsAtOneEnemy_HitItOnceAndFrozenBonusIsAboutDouble()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var shatter = Equip(game, WeaponForm.CryoCannon, 0);
            targets[1].DiscardWithoutReward(); targets[2].DiscardWithoutReward();
            Place(targets[0], game.player.Position + Vector3.forward * 2f);
            float hit = game.runWeapons.HitDamage(shatter);

            game.runWeapons.HandleInput(true, true, false);
            await Until(() => !ActiveActors(shatter, AttackMode.Shard), 2f, "the shards land");
            Assert.That(targets[0].maxHp - targets[0].Hp, Is.EqualTo(hit).Within(.01f), "one shard per enemy per shot");

            var status = ElementStatus.For(targets[0]);
            status.ClearStatuses();
            status.Add(ElementKind.Frost, status.FrostThreshold + 1f, game.player);
            Assume.That(status.Frozen, Is.True);
            float before = targets[0].Hp;
            shatter.cooldown = 0f;
            game.runWeapons.HandleInput(true, true, false);
            await Until(() => !ActiveActors(shatter, AttackMode.Shard), 2f, "the shards land");
            Assert.That(before - targets[0].Hp, Is.EqualTo(hit * game.runWeapons.upgrades.shatterFrozenBonus * status.Rules.frozenDamageTaken).Within(.01f),
                "own bonus times the global frozen bonus");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Blizzard_FrozenTarget_TakesOnlyTheGlobalFrozenBonus()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var blizzard = Equip(game, WeaponForm.CryoCannon, 1);
            targets[1].DiscardWithoutReward(); targets[2].DiscardWithoutReward();
            Place(targets[0], game.player.Position + Vector3.forward * 2f);
            var status = ElementStatus.For(targets[0]);
            status.Add(ElementKind.Frost, status.FrostThreshold + 1f, game.player);
            Assume.That(status.Frozen, Is.True);

            game.runWeapons.HandleInput(true, true, false);

            Assert.That(targets[0].maxHp - targets[0].Hp, Is.EqualTo(game.runWeapons.HitDamage(blizzard) * status.Rules.frozenDamageTaken).Within(.01f));
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task AreaHits_EnemyBehindAWall_IsShieldedExceptFromTheStrike()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            WallAhead(game, 1.8f);

            void Blast(WeaponForm form, int variant)
            {
                var actor = AttackPool.Instance.Acquire();
                actor.Configure(AttackMode.Blast, game.player, new RunWeapon { form = form, variant = variant, revealed = true },
                    game.player.Position, Vector3.forward, 10f, 0f, 0f, 0f, 4f);
                actor.Explode(); actor.Release();
            }

            Blast(WeaponForm.SwarmLauncher, 0);
            Assert.That(targets[0].Hp, Is.EqualTo(targets[0].maxHp), "a blast does not reach through the wall");
            Blast(WeaponForm.RocketLauncher, 0);
            Assert.That(targets[0].Hp, Is.EqualTo(targets[0].maxHp - 10f).Within(.01f), "the strike falls from the sky over the wall");
            game.player.CancelDisplacement();

            float hp = targets[0].Hp;
            Equip(game, WeaponForm.ScatterCannon, 0);
            game.runWeapons.HandleInput(true, true, false);
            Assert.That(targets[0].Hp, Is.EqualTo(hp), "Scatter Blast needs a line of sight");
            ClearWalls();
            Equip(game, WeaponForm.ScatterCannon, 0);
            game.runWeapons.HandleInput(true, true, false);
            Assert.That(targets[0].Hp, Is.LessThan(hp), "with the wall gone it hits");
        }

        /// <summary>Lands one Shatter ice patch of the given radius at a point, as a shard ending there would.</summary>
        static void LandIce(GameManager game, RunWeapon shatter, Vector3 at, float radius)
        {
            var tuning = game.runWeapons.upgrades;
            float saved = tuning.iceRadius, life = tuning.iceLife;
            var shard = AttackPool.Instance.Acquire();
            try
            {
                tuning.iceRadius = radius; tuning.iceLife = 30f;
                shard.Configure(AttackMode.Shard, game.player, shatter, at, Vector3.forward, 0f, 0f, 0f, 1f, 0f, 1f);
                game.runWeapons.ShardLanded(shard, at);
            }
            finally { shard.Release(); tuning.iceRadius = saved; tuning.iceLife = life; }
        }

        static float FlatSpeed(Combatant body) => Query.Flat(body.GetComponent<Rigidbody>().linearVelocity).magnitude;

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task IcePatch_YouSlipOnIt_StartingAndStoppingGraduallyButItNoLongerChillsYou()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var tuning = game.runWeapons.upgrades;
            var player = game.player;
            var shatter = Equip(game, WeaponForm.CryoCannon, 0);
            Vector3 origin = player.Position;
            LandIce(game, shatter, origin + Vector3.forward * 3f, 8f);
            // Ordinary enemies slip too; bosses and the Spire do not.
            targets[1].Configure(game.waves.DefinitionOf(EnemyKind.Spire), 1f, false);
            Assert.That(game.runWeapons.IceGrip(targets[0]), Is.GreaterThan(0f), "an ordinary enemy on the ice slips");
            Assert.That(game.runWeapons.IceGrip(targets[1]), Is.Zero, "the Spire keeps its footing");
            foreach (var t in targets) t.DiscardWithoutReward(); // clear the lane
            var status = ElementStatus.For(player);
            status.ClearStatuses();
            float speed = player.moveSpeed;
            player.enabled = true;
            // The speed of the first physics steps once the key is down.
            async Task<float> FirstStep()
            {
                float first = 0f;
                for (int i = 0; i < 50 && first <= .01f; i++) { await Awaitable.FixedUpdateAsync(); first = FlatSpeed(player); }
                return first;
            }
            try
            {
                player.CancelDisplacement();
                player.debugMoveHeld = Vector2.up;
                Assert.That(await FirstStep(), Is.GreaterThan(0f).And.LessThan(speed * .6f), "on ice you get going gradually");
                await Seconds(1f);
                Assert.That(FlatSpeed(player), Is.GreaterThan(speed * .85f), "and then walk at your speed");
                Vector3 letGo = player.Position;
                player.debugMoveHeld = Vector2.zero;
                await Seconds(1.5f);
                float slid = Query.Flat(player.Position - letGo).magnitude;
                Assert.That(slid, Is.EqualTo(tuning.iceSlideDistance).Within(.5f), "letting go you slide on about this far");
                Assert.That(status.Frost, Is.Zero, "the patch no longer chills you");

                // Off the ice you start and stop at once.
                game.runWeapons.ClearWaveEffects();
                player.CancelDisplacement();
                player.debugMoveHeld = Vector2.up;
                Assert.That(await FirstStep(), Is.GreaterThan(speed * .9f), "off the ice you are at full speed from the first step");
                await Seconds(.4f);
                letGo = player.Position;
                player.debugMoveHeld = Vector2.zero;
                await Seconds(.5f);
                Assert.That(Query.Flat(player.Position - letGo).magnitude, Is.LessThan(.3f), "off the ice you stop where you let go");
            }
            finally { player.debugMoveHeld = null; player.enabled = false; }
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task IcePatch_EnemySlidingTowardABlackHole_StopsShortOfItsRing()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            targets[1].DiscardWithoutReward(); targets[2].DiscardWithoutReward();
            var enemy = targets[0];
            var world = WorldMap.Active;
            var hole = world.holes.FirstOrDefault(h => h && h.Phase == HolePhase.Active);
            Assume.That(hole, Is.Not.Null, "the map has an active black hole");
            // Open ground just outside the gravity ring, with an open path down to it.
            Vector3 spot = default, inward = default;
            bool found = false;
            for (int angle = 0; angle < 360 && !found; angle += 15)
            {
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                spot = Query.Flat(hole.Centre) + dir * (hole.GravityRadius + enemy.radius + 1.2f);
                inward = -dir;
                found = world.IsWalkable(spot, enemy.radius + .3f);
                for (float along = 0f; found && along <= 1.2f + enemy.radius; along += .25f)
                    found = world.Contains(spot + inward * along, enemy.radius) && !world.IsWall(spot + inward * along, enemy.radius);
            }
            Assume.That(found, Is.True, "open ground beside the black hole");
            var shatter = Equip(game, WeaponForm.CryoCannon, 0);
            LandIce(game, shatter, spot, 4f);
            Place(enemy, spot, movable: true);
            enemy.enabled = true;
            // It is already sliding toward the hole (its own walk is still: the sandbox set its speed to 0).
            typeof(Combatant).GetField("slideVel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(enemy, inward * 8f);
            for (int i = 0; i < 40; i++) await Awaitable.FixedUpdateAsync();

            Assert.That(enemy.IsAlive, Is.True, "it is not swallowed");
            Assert.That(hole.InGravity(enemy.Position), Is.False, "the slide stops at the edge of the gravity ring");
            Assert.That(Query.Flat(enemy.Position - spot).magnitude, Is.GreaterThan(.3f), "after sliding toward it");
        }

        /// <summary>Turns a frozen sandbox target into a live enemy of this kind at a point; it does not walk (speed 0) and attacks on its own.</summary>
        static void Arm(Enemy enemy, GameManager game, EnemyKind kind, Vector3 at)
        {
            enemy.Configure(game.waves.DefinitionOf(kind), 1f, false);
            V3CombatSmokeTest.Teleport(enemy, at);
            enemy.moveSpeed = 0f;
            enemy.enabled = true;
            Physics.SyncTransforms();
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task IcePatch_RammerChargeAndBloaterRush_AreNoWalksAndKeepTheirFullReachOnIce()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            targets[1].DiscardWithoutReward(); targets[2].DiscardWithoutReward();
            var player = game.player;
            var enemy = targets[0];
            var shatter = Equip(game, WeaponForm.CryoCannon, 0);
            // One wide patch under you and the whole lane in front of you.
            LandIce(game, shatter, player.Position + Vector3.forward * 4f, 9f);
            Enemy hitBy = null;
            player.AttackReceived += info => hitBy = info.dealer?.Owner as Enemy;

            // Only the walk slips. A charge that slipped would start from a standstill (the armed enemy's walk is 0)
            // and use up its distance long before it reached you.
            Arm(enemy, game, EnemyKind.Rammer, player.Position + Vector3.forward * 8f);
            Assert.That(game.runWeapons.IceGrip(enemy), Is.GreaterThan(0f), "the Rammer stands on the ice");
            await Until(() => enemy.Charging, 4f, "the Rammer charges");
            await Until(() => !enemy.Charging, 2f, "the charge ends");
            Assert.That(hitBy, Is.EqualTo(enemy), "the charge itself reaches you across the ice");
            Assert.That(player.Stunned, Is.True, "and stuns you, as only the charge does");

            player.ClearWaveState();
            hitBy = null;
            Arm(enemy, game, EnemyKind.Bloater, player.Position + Vector3.forward * 6.5f);
            Assert.That(game.runWeapons.IceGrip(enemy), Is.GreaterThan(0f), "the Bloater stands on the ice");
            await Until(() => enemy.Rushing, 4f, "the Bloater rushes");
            await Until(() => !enemy.Rushing, 2f, "the rush ends");
            float edge = Query.Flat(player.Position - enemy.Position).magnitude - enemy.Radius - player.Radius;
            Assert.That(edge, Is.LessThanOrEqualTo(enemy.definition.reach + .05f), "the rush itself brings it up to you");
            await Until(() => hitBy == enemy, 2f, "and it blows up on you");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Execute_EveryShotDrawsATracer_AndHeldItMarksHpBarsAndTheSlot()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var rail = Equip(game, WeaponForm.Railgun, 1);
            game.player.DebugSetAim(Vector3.back);

            game.runWeapons.HandleInput(true, true, false);
            Assert.That(game.runWeapons.Tracers.Count, Is.EqualTo(1), "a miss still shows its line");
            Assert.That(rail.cooldown, Is.GreaterThan(0f));
            var miss = game.runWeapons.Tracers[0];
            Assert.That(Query.Flat(miss.to - miss.from).magnitude, Is.GreaterThan(1f));

            game.player.DebugSetAim(Vector3.forward);
            rail.cooldown = 0f;
            game.runWeapons.HandleInput(true, true, false);
            var shot = game.runWeapons.Tracers[game.runWeapons.Tracers.Count - 1];
            Assert.That(Query.Flat(shot.to - targets[0].Position).magnitude, Is.LessThan(.01f), "a hit ends on its target");

            var labels = UnityEngine.Object.FindFirstObjectByType<V2WorldLabels>();
            Assume.That(labels, Is.Not.Null);
            await Seconds(.3f);
            Assert.That(labels.ShowsExecuteLine(targets[1], out bool below), Is.True, "held Execute marks the threshold");
            Assert.That(below, Is.False);
            LeaveHp(targets[1], targets[1].maxHp * .3f);
            await Seconds(.3f);
            labels.ShowsExecuteLine(targets[1], out below);
            Assert.That(below, Is.True, "the bar turns red under the line");
            string line = $"{game.runWeapons.ExecuteThreshold(rail) * 100f:0}%";
            Assert.That(game.UiSnapshot.handSlots[game.runWeapons.ActiveIndex].detail, Does.Contain(line), "the slot shows the execute line");

            Equip(game, WeaponForm.Rifle, 0);
            await Seconds(.3f);
            Assert.That(labels.ShowsExecuteLine(targets[1], out _), Is.False, "another weapon hides it");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task HookHold_FacingAWall_KeepsTheEnemyOutOfIt()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var held = targets[0];
            Vector3 open = game.runWeapons.HookHoldPoint(held);
            Assert.That(Query.Flat(open - game.player.Position).magnitude, Is.EqualTo(game.player.radius + held.radius + .3f).Within(.01f), "open ground keeps the usual distance");

            WallAhead(game, 1.5f);
            // The sandbox enemy kind is random; a big body (Stomper-sized and up) starts the hold cast already touching the wall.
            foreach (float radius in new[] { held.radius, 1f })
            {
                held.radius = radius;
                Vector3 point = game.runWeapons.HookHoldPoint(held);
                Assert.That(Physics.CheckSphere(Query.AtCastHeight(point), held.radius * .95f, GameManager.WallMask, QueryTriggerInteraction.Ignore), Is.False,
                    $"the held enemy (radius {radius}) stays in front of the wall");
            }
            await Awaitable.NextFrameAsync();
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Wildfire_AimedIntoAWall_ThrowsToTheNearestFreeSpot()
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            var wildfire = Equip(game, WeaponForm.Flamethrower, 1);
            WallAhead(game, 5f);
            game.player.DebugSetAimPoint(game.player.Position + Vector3.forward * 5f);

            game.runWeapons.HandleInput(true, true, false);

            var lob = AttackPool.Instance.actors.FirstOrDefault(a => a && a.gameObject.activeSelf && a.weapon == wildfire);
            Assert.That(lob, Is.Not.Null, "the fireball is still thrown");
            Assert.That(wildfire.cooldown, Is.GreaterThan(0f));
            float landing = Query.Flat(lob.point - game.player.Position).magnitude;
            Assert.That(landing, Is.InRange(3.5f, 4.5f), "it lands just in front of the wall");
            await Awaitable.NextFrameAsync();
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Gunner_EnemiesBehindAWall_HoldFireThenShotsCostNoEnergy()
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            game.runWeapons.Hand[0] = game.runWeapons.Hand[1] = null;
            game.progression.UnlockEnergy(); // to see that no shot spends it
            WallAhead(game, 1.5f, 6f);
            var gunner = EquipAuto(game, WeaponForm.SentryDrone, 0);

            await Seconds(.4f);
            Assert.That(ActiveActors(gunner, AttackMode.Bolt), Is.False, "no shot at enemies it cannot see");
            Assert.That(gunner.cooldown, Is.Zero, "it did not fire");

            ClearWalls();
            float energy = game.progression.Energy;
            await Until(() => ActiveActors(gunner, AttackMode.Bolt), 2f, "the drone fires once it can see");
            Assert.That(game.progression.Energy, Is.EqualTo(energy).Within(.01f), "2026-10-27 (Q86): its shots cost no Energy");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(30000)]
        public async Task UpgradeCards_ChangeElementOnlyStandsInForAnOpenAxis()
        {
            await Until(() => GameManager.Instance && ArenaText.Ready, 12f, "scene and localization");
            var weapons = GameManager.Instance.runWeapons;
            var tuning = weapons.upgrades;
            float chance = tuning.reinfuseChance;
            try
            {
                var rifle = new RunWeapon { form = WeaponForm.Rifle, variant = 0, revealed = true, element = ElementKind.Fire,
                    axes = UpgradeAxis.Infusion | UpgradeAxis.Twist | UpgradeAxis.Tame };
                var blades = new RunWeapon { form = WeaponForm.OrbitBlades, variant = 0, revealed = true, element = ElementKind.Poison, axes = UpgradeAxis.Infusion };
                weapons.Hand = new[] { rifle, null };
                weapons.Auto = new[] { blades, null };
                tuning.reinfuseChance = 1f;
                for (int i = 0; i < 20; i++) Assert.That(weapons.RollUpgradeCard(), Is.Null, "weapons with no axis left get no card, not a change-element card");

                rifle.axes = UpgradeAxis.Infusion | UpgradeAxis.Twist;
                var card = weapons.RollUpgradeCard();
                Assert.That(((WeaponUpgradeOffer)card.Payload).Axis, Is.EqualTo(UpgradeAxis.Infusion), "with an axis open it may change the element");
                tuning.reinfuseChance = 0f;
                card = weapons.RollUpgradeCard();
                Assert.That(((WeaponUpgradeOffer)card.Payload).Axis, Is.EqualTo(UpgradeAxis.Tame), "otherwise it offers the open axis");
            }
            finally { tuning.reinfuseChance = chance; }
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task Numbers_TunedWeapons_UseTheNewValues()
        {
            var (game, _) = await V3CombatSmokeTest.StartSandbox();
            var weapons = game.runWeapons; var roster = weapons.roster;
            Assert.That(roster.Get(WeaponForm.Flamethrower).damageA, Is.EqualTo(1.25f), "Stream");
            Assert.That(roster.Get(WeaponForm.Minigun).damageA, Is.EqualTo(2.5f), "Spin-up");
            Assert.That(roster.Get(WeaponForm.RocketLauncher).damageB, Is.EqualTo(7f), "Launch Yourself");
            Assert.That(roster.Get(WeaponForm.SwarmLauncher).rangeB, Is.EqualTo(12.75f), "Bombard range");
            Assert.That(roster.Get(WeaponForm.ShieldRing).damageA, Is.EqualTo(1f), "Deflect: one light hit (2026-10-27, Q99)");
            Assert.That(roster.Get(WeaponForm.ShieldRing).cooldownA, Is.EqualTo(1f), "a second");
            Assert.That(roster.Get(WeaponForm.SentryDrone).damageA, Is.EqualTo(1.5f), "Gunner (Q83)");
            Assert.That(roster.Get(WeaponForm.SentryDrone).cooldownA, Is.EqualTo(.15f), "every 0.15 s");
            Assert.That(weapons.upgrades.gunnerClip, Is.EqualTo(20), "20 rounds a magazine");
            Assert.That(roster.Get(WeaponForm.SentryDrone).rangeB, Is.EqualTo(12f), "Whirl reaches 12 cells (Q87)");
            Assert.That(roster.Get(WeaponForm.ArcCoil).damageB, Is.EqualTo(15f), "Capacitor stays 15");

            var spin = Equip(game, WeaponForm.Minigun, 0);
            Assert.That(weapons.GetCooldownDuration(spin), Is.EqualTo(1f / weapons.upgrades.spinUpStartRate).Within(.001f));
            spin.heldTime = 3f;
            Assert.That(weapons.GetCooldownDuration(spin), Is.EqualTo(1f / weapons.upgrades.spinUpTopRate).Within(.001f));
            Assert.That(weapons.upgrades.spinUpTopRate, Is.EqualTo(10f));
            Assert.That(roster.Get(WeaponForm.ShieldRing).damageB, Is.EqualTo(4f), "Drain Infusion: 4 per released hit");
        }
    }
}

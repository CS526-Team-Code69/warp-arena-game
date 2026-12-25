using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AnomalyArena
{
    /// <summary>
    /// Tinfoil Hat, Inside Out (SkillId.MindControl) in a running story. On day 1's afternoon the workshop's skill tab sells it and it is
    /// bought there. On day 2's morning it is cast at a Grunt set to raid the base, with a second Grunt three cells away and the player
    /// farther off: while held, the Grunt is on the player's side (Team Player, a violet line from the player to it), hurts the other
    /// Grunt, and neither the player nor the base loses HP; about eight seconds later it is a monster again. A monster with an affix cannot be
    /// taken over below max level. A picture of the line goes to the copy's Logs/mind-control-line.png. Every other monster the morning sends is
    /// taken away each frame; both Grunts are kept alive (Invulnerable) so the hold always runs out on its own.
    /// </summary>
    [TestFixture]
    public class MindControlSkillTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";
        CampaignRules rulesCopy;

        [TearDown]
        public void TearDown()
        {
            if (rulesCopy) Object.Destroy(rulesCopy);
            rulesCopy = null;
            Time.timeScale = 1f;
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(180000)]
        public async Task Day1sSkillTab_SellsTinfoilHat_AndTheHeldGruntFightsForThePlayerUntilItRunsOut()
        {
            var game = await ReadyScene();
            var campaign = await StartStory(game);
            BeginDay1(game, campaign);
            await FinishTheMorning(game, campaign);
            Assume.That((campaign.Day, campaign.Stage), Is.EqualTo((1, CampaignStage.Dusk)), "day 1's afternoon");

            // The workshop's skill tab on day 1 sells it at level 1.
            var tab = campaign.BuildStudy().Find(t => t.key == "eng.skill");
            Assert.That(tab, Is.Not.Null, "the workshop has a skill tab");
            Assert.That(tab.locked, Is.False, "the skill tab is open on day 1");
            var entry = tab.entries.Find(e => e.id == "skill." + SkillId.MindControl);
            Assert.That(entry, Is.Not.Null, "the skill tab lists Tinfoil Hat");
            Assert.That(entry.title, Is.EqualTo(ArenaTerms.Skill(SkillId.MindControl)));
            Assert.That(entry.state, Is.Not.EqualTo(StudyState.Locked), "it is not locked on day 1");
            campaign.DebugGrant(0, 1000, 0);
            Assert.That(entry.buy(), Is.True, "it is bought");
            var skills = game.skills;
            int slot = Array.FindIndex(skills.Slots, s => !s.Empty && s.Id == SkillId.MindControl);
            Assert.That(slot, Is.GreaterThanOrEqualTo(0), "the loadout has it");
            Assert.That(skills.Slots[slot].Level, Is.EqualTo(1));

            // Day 2's morning, long enough for the whole hold.
            rulesCopy.morningSeconds = 120f;
            campaign.DebugBeginNight(1, Array.Empty<Vector3>(), Array.Empty<int>(), Array.Empty<EnemyKind>(), 0);
            campaign.EndNight(false);
            Assume.That((campaign.Day, campaign.Stage), Is.EqualTo((2, CampaignStage.Day)), "day 2's morning");
            await Until(() =>
            {
                return game.IsCombatActive;
            }, 15f, "day 2's morning fight begins");

            var player = game.player;
            Assume.That(FindOpenGround(WorldMap.Active, V2Campaign.BaseCentre, out Vector3 centre), Is.True, "open ground away from the base");
            Vector3 playerAt = centre + new Vector3(-6f, 0f, 0f);
            Place(player, playerAt);
            var held = game.waves.SpawnLab(EnemyKind.Grunt, centre, false, ElementKind.None);
            var other = game.waves.SpawnLab(EnemyKind.Grunt, centre + new Vector3(3f, 0f, 0f), false, ElementKind.None);
            var affixed = game.waves.SpawnLab(EnemyKind.Grunt, centre + new Vector3(0f, 0f, 5f), false, ElementKind.Fire);
            Assume.That(held && other && affixed && affixed.Affix == ElementKind.Fire, Is.True, "the Grunts are set down, one with a Fire affix");
            Assert.That((affixed.CanBeMindControlled(false), affixed.CanBeMindControlled(true)), Is.EqualTo((false, true)),
                "a monster with an affix only at max level");
            affixed.DiscardWithoutReward();
            held.Invulnerable = other.Invulnerable = true;
            held.Raider = true; // were it raiding, a held monster would still never strike the base
            await Hold(game, player, playerAt, held, other);

            game.progression.GainEnergy(200f);
            player.DebugSetAimPoint(held.Position);
            float playerHp = player.Hp, baseHp = campaign.BaseHp, otherHp = other.Hp;
            Assert.That(skills.TryCast(slot), Is.True, "Tinfoil Hat is cast at the Grunt");
            float castAt = Time.time;
            Assert.That((held.MindControlled, held.Team), Is.EqualTo((true, Team.Player)), "the Grunt is held, on the player's side");
            Assert.That(other.MindControlled, Is.False, "one monster at level 1");
            Assert.That(skills.EffectActive(SkillId.MindControl), Is.True, "not again while it holds");

            var link = held.GetComponent<MindControlLink>();
            bool pictured = false;
            float lowestOther = otherHp;
            while (skills.MindControlled.Count > 0)
            {
                if (Time.time - castAt > 12f) Assert.Fail("the hold never ran out");
                await Hold(game, player, playerAt, held, other);
                if (!held.MindControlled) break;
                Assert.That(held.Team, Is.EqualTo(Team.Player), "held, it stays on the player's side");
                Assert.That(link && link.Showing, Is.True, "the line shows while it holds");
                Assert.That(player.Hp, Is.EqualTo(playerHp), "the player loses no HP");
                Assert.That(campaign.BaseHp, Is.EqualTo(baseHp), "the base loses no HP");
                lowestOther = Mathf.Min(lowestOther, other.Hp);
                if (!pictured && lowestOther < otherHp && Time.time - castAt > 4.5f) // after the dawn banner of the skipped night has gone
                {
                    Assert.That(Vector3.Distance(Query.Flat(link.From), Query.Flat(player.Position)), Is.LessThan(.5f), "the line starts at the player");
                    Assert.That(Vector3.Distance(Query.Flat(link.To), Query.Flat(held.Position)), Is.LessThan(.5f), "and ends at the Grunt");
                    Capture(game.cam ? game.cam : Camera.main, "mind-control-line");
                    pictured = true;
                }
            }
            float lasted = Time.time - castAt;
            Assert.That(lowestOther, Is.LessThan(otherHp), "the held Grunt hurt the other one");
            Assert.That(pictured, Is.True, "the line was pictured");
            Assert.That(lasted, Is.EqualTo(8f).Within(.5f), "about eight seconds");
            Assert.That((held.MindControlled, held.Team), Is.EqualTo((false, Team.Enemy)), "then it is a monster again");
            await Hold(game, player, playerAt, held, other);
            Assert.That(link.Showing, Is.False, "the line is gone");
            Assert.That(skills.EffectActive(SkillId.MindControl), Is.False);
            held.DiscardWithoutReward();
            other.DiscardWithoutReward();
        }

        /// <summary>Every weapon of the player's leaves a monster Tinfoil Hat holds alone (2026-12-25): the hand weapons fired straight at it,
        /// the Orbit Blades turning through it and the Gunner looking for a target. The monster behind it is still hit, so each weapon did
        /// attack.</summary>
        [Test, LoadScene(Scene), Category("Integration"), Timeout(180000)]
        public async Task ThePlayersWeapons_FiredAtAHeldMonster_NeverHurtOrMoveIt_AndStillHitTheOneBehind()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var weapons = game.runWeapons;
            var player = game.player;
            Enemy held = targets[0], behind = targets[1];
            targets[2].DiscardWithoutReward();
            Vector3 origin = player.Position, heldAt = origin + Vector3.forward * 2.6f;
            foreach (var body in new[] { held, behind }) { body.maxHp = 100000f; body.ResetForSpawn(); }
            held.TakeMindControl(player);
            Assume.That((held.MindControlled, held.Team), Is.EqualTo((true, Team.Player)), "the nearer one is held");
            var wrong = new System.Collections.Generic.List<string>();
            var missed = new System.Collections.Generic.List<string>();

            foreach (WeaponForm form in Enum.GetValues(typeof(WeaponForm)))
            {
                if (WeaponRoster.IsRetired(form) || form == WeaponForm.ShieldRing) continue;
                for (int variant = 0; variant < 2; variant++)
                {
                    string name = $"{form} {variant}";
                    weapons.ClearWaveEffects();
                    weapons.Hand[0] = weapons.Hand[1] = null;
                    weapons.Auto[0] = weapons.Auto[1] = null;
                    ElementStatus.For(player)?.ClearStatuses();
                    player.ResetForSpawn();
                    player.enabled = false;
                    V3CombatSmokeTest.Teleport(player, origin);
                    // The Backfire form shoots out of the player's back.
                    player.DebugSetAim(form == WeaponForm.Rifle && variant == 1 ? Vector3.back : Vector3.forward);
                    V3CombatSmokeTest.Teleport(held, heldAt);
                    // Right behind the held one, within the shortest weapon's reach.
                    V3CombatSmokeTest.Teleport(behind, heldAt + Vector3.forward * (held.Radius + behind.Radius + .1f));
                    Physics.SyncTransforms();
                    held.ClearWaveState();
                    behind.ClearWaveState();
                    var w = new RunWeapon { form = form, variant = variant, revealed = true, rounds = weapons.ClipSize(form, variant) };
                    if (w.IsAuto) weapons.Auto[0] = w; else weapons.Hand[weapons.ActiveIndex] = w;
                    if (form == WeaponForm.OrbitBlades)
                        V3CombatSmokeTest.Teleport(held, origin + Vector3.forward * weapons.roster.Get(form).rangeA);
                    if (form == WeaponForm.ArcCoil && variant == 1) w.charge = weapons.upgrades.capacitorMax;
                    if (!w.IsAuto) player.DebugSetAimPoint(form == WeaponForm.Rifle && variant == 1 ? origin + Vector3.back * 5f : behind.Position);
                    float heldHp = held.Hp, behindHp = behind.Hp;
                    bool heldMoved = false;

                    if (!w.IsAuto) weapons.HandleInput(true, true, false);
                    float most = Time.time + 3f, until = most;
                    while (Time.time < until)
                    {
                        await Awaitable.NextFrameAsync();
                        // Long enough after the first hit for what comes later: a blade's return, a cloud's ticks.
                        if (until == most && !Mathf.Approximately(behind.Hp, behindHp)) until = Mathf.Min(most, Time.time + 1f);
                        if (!w.IsAuto)
                        {
                            bool let = w.charging && w.charge >= .5f && form != WeaponForm.Railgun;
                            weapons.HandleInput(false, !let, let);
                        }
                        heldMoved |= held.State != CharacterState.Normal;
                    }
                    weapons.HandleInput(false, false, true);
                    if (!Mathf.Approximately(held.Hp, heldHp)) wrong.Add($"{name}: the held one lost {heldHp - held.Hp:0.##} HP");
                    if (heldMoved) wrong.Add($"{name}: the held one was thrown, hooked or stunned ({held.State})");
                    // The Orbit Blades and the Whirl have no business with the one behind here; the others, the Gunner among them, must have hit it.
                    bool aims = !w.IsAuto || form == WeaponForm.SentryDrone && variant == 0;
                    if (aims && Mathf.Approximately(behind.Hp, behindHp)) missed.Add(name);
                }
            }

            Assert.That(wrong, Is.Empty, "the player's weapons hurt or moved the held monster:\n  " + string.Join("\n  ", wrong));
            Assert.That(missed, Is.Empty, "these never hit the monster behind it, so they prove nothing:\n  " + string.Join("\n  ", missed));
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(40000)]
        public async Task AMonsterTakenOver_StopsBurningFromThePlayersFire_AndTakesItsDamageAgainOnceLetGo()
        {
            var (game, targets) = await V3CombatSmokeTest.StartSandbox();
            var held = targets[0];
            var burn = new DamageInfo { amount = 5f, source = DamageSource.Burn, dealer = game.player };
            float hp = held.Hp;

            held.TakeMindControl(game.player);
            bool whileHeld = held.ReceiveDamage(burn);
            float heldHp = held.Hp;
            bool byAMonster = held.ReceiveDamage(DamageInfo.Attack(3f, targets[1]));
            held.ReleaseMindControl();
            bool letGo = held.ReceiveDamage(burn);

            Assert.That((whileHeld, heldHp), Is.EqualTo((false, hp)), "held, the player's own fire does not hurt it");
            Assert.That(byAMonster, Is.True, "another monster still does");
            Assert.That(letGo, Is.True, "let go, it burns again");
        }

        // ───── Helpers ─────

        /// <summary>One frame with the player where it stands and every monster but the kept ones taken away.</summary>
        static async Task Hold(GameManager game, PlayerController player, Vector3 at, Enemy a, Enemy b)
        {
            Place(player, at);
            foreach (var monster in game.waves.Alive.ToArray())
                if (monster && monster != a && monster != b && monster.IsAlive) monster.DiscardWithoutReward();
            await Awaitable.NextFrameAsync();
        }

        static void Place(Combatant body, Vector3 at)
        {
            at.y = body.transform.position.y;
            if (body.TryGetComponent(out Rigidbody rb))
            {
                rb.position = at;
                if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
            }
            body.transform.position = at;
        }

        /// <summary>A point with open ground 8 cells round it, at least 16 cells from the base.</summary>
        static bool FindOpenGround(WorldMap map, Vector3 baseCentre, out Vector3 centre)
        {
            for (float x = -40f; x <= 40f; x += 2f)
            for (float z = -30f; z <= 30f; z += 2f)
            {
                var c = new Vector3(x, 0f, z);
                if (Query.Flat(baseCentre - c).magnitude < 16f) continue;
                bool clear = true;
                for (float dx = -8f; dx <= 8f && clear; dx += .5f)
                for (float dz = -8f; dz <= 8f && clear; dz += .5f)
                    if (dx * dx + dz * dz <= 64f) clear = map.IsWalkable(c + new Vector3(dx, 0f, dz), 1f);
                if (!clear) continue;
                centre = c;
                return true;
            }
            centre = Vector3.zero;
            return false;
        }

        /// <summary>The camera's frame with every overlay canvas drawn into it (as IgniteAskTest does), 1920 x 1080, into the copy's Logs.</summary>
        static void Capture(Camera cam, string name)
        {
            const int width = 1920, height = 1080;
            var rt = new RenderTexture(width, height, 24);
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            var overlays = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            var saved = overlays.Select(c => (canvas: c, camera: c.worldCamera, plane: c.planeDistance)).ToArray();
            foreach (var c in overlays)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + .05f;
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            foreach (var s in saved)
            {
                s.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                s.canvas.worldCamera = s.camera;
                s.canvas.planeDistance = s.plane;
            }
            cam.targetTexture = previous;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = active;
            var folder = Path.Combine(Application.dataPath, "..", "Logs");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG());
            Object.Destroy(texture);
            rt.Release();
            Object.Destroy(rt);
        }

        static async Task<GameManager> ReadyScene()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && GameManager.Instance.didStart && ArenaText.Ready && WorldMap.Active, 12f, "scene, localization and map initialize");
            await Awaitable.NextFrameAsync();
            return GameManager.Instance;
        }

        /// <summary>The story mode from the title, up to Day 0's walk, with mornings of 3 seconds (a copy of the rules).</summary>
        async Task<V2Campaign> StartStory(GameManager game)
        {
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");
            rulesCopy = Object.Instantiate(campaign.rules);
            rulesCopy.morningSeconds = 3f;
            campaign.rules = rulesCopy;
            await CommandUntil(game, ArenaUiCommand.StartCampaign, () => game.CampaignRunning);
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 15f, "Day 0's walk begins");
            return campaign;
        }

        /// <summary>Day 0's night begun and ended at once (the campaign's calls for checks): its dawn starts day 1's morning. The player is
        /// not protected, so the later check that it loses no HP means something; the morning lasts three seconds.</summary>
        static void BeginDay1(GameManager game, V2Campaign campaign)
        {
            campaign.DebugBeginNight(0, Array.Empty<Vector3>(), Array.Empty<int>(), Array.Empty<EnemyKind>(), 0);
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Night), "Day 0's night has begun");
            campaign.EndNight(false);
            Assume.That((campaign.Day, campaign.Stage), Is.EqualTo((1, CampaignStage.Day)), "the dawn began day 1's morning");
        }

        static async Task FinishTheMorning(GameManager game, V2Campaign campaign)
        {
            float deadline = Time.realtimeSinceStartup + 45f;
            while (campaign.Stage != CampaignStage.Dusk)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"The morning never ended: {campaign.Stage}, {game.RunPhase}, {game.waves.Remaining} enemies left.");
                if (game.waves.TimeExpired) KillAll(game);
                await Awaitable.NextFrameAsync();
            }
        }

        static void KillAll(GameManager game)
        {
            foreach (var enemy in game.waves.Alive.ToArray())
            {
                if (!enemy || !enemy.IsAlive) continue;
                enemy.SuppressRewards = true;
                enemy.ReceiveDamage(new DamageInfo { amount = 99999f, source = DamageSource.Poison, ignoreShield = true });
            }
        }

        static async Task CommandUntil(GameManager game, ArenaUiCommand command, Func<bool> completed, float timeout = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (!completed())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"Command {command} timed out in {game.RunPhase}.");
                game.ExecuteUiCommand(command);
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

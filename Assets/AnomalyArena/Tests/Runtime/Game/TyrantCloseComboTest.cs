using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AnomalyArena
{
    /// <summary>The Tyrant's close combo (Enemy.Tyrant.cs): unlike the Nash Prophet it fights hand to hand. Between two skills, a player who
    /// stands close gets up to three ordinary blows in a row, a slash, a thrust and a slam, each warned by its yellow body and a fan on the
    /// ground that fills until the blow lands, each hitting once by its own damage and knockback tier. The skills keep their own clock and
    /// ranges: a skill that is due goes first, the combo fills the walk between skills, the skill that falls due during a combo goes as
    /// soon as it is over, and a far player gets the skills alone. A player who gets out of reach ends the combo early; after a combo it
    /// rests. In the enemy lab, which shows the illustrated art, the Tyrant does the same and each blow plays a clip of its model.
    /// Every blow can be dodged: its fan is locked from the warning to the blow, the blow lands on where you are at that moment, and a
    /// player right by its body who sprints or void-dashes straight away a human reaction into the wind-up is clear of it in time, in both
    /// phases; one who stays is hit.</summary>
    [TestFixture]
    [Category("V3Smoke")]
    public class TyrantCloseComboTest
    {
        const string ArenaScene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";
        const string LabScene = "Assets/AnomalyArena/Scenes/EnemyLab.unity";

        /// <summary>Seconds a player takes to see a warning and react: the dodges below start this long into each wind-up.</summary>
        const float Reaction = .3f;

        /// <summary>Cells between the edge of your body and the edge of its body where the dodges below start: right by it.</summary>
        const float StartGap = .3f;

        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

        // ───── No scene ─────

        [Test]
        public void ComboTuning_ThreeBlowsInOrder_EachWarnsLongEnough_HitsLighterThanTheTailSweep_StartsOnlyCloseWithNoSkillDue()
        {
            var b = new BossTuning();
            Assert.That(b.comboBlows, Is.EqualTo(3), "a whole combo is three blows");
            var blows = new[] { Enemy.ComboSlashMove, Enemy.ComboThrustMove, Enemy.ComboSlamMove }.Select(m => Enemy.BlowOf(m, b)).ToArray();
            // The sprint's speed: the walk doubled, reached at once (PlayerController sets the velocity each step).
            float sprint = new RunStats().moveSpeed * new Stamina().sprintMultiplier;
            foreach (var blow in blows)
            {
                Assert.That(blow.windup, Is.GreaterThanOrEqualTo(.5f), "each blow warns at least half a second, in both phases");
                Assert.That(Reaction + blow.reach / sprint, Is.LessThanOrEqualTo(blow.windup),
                    "time to see it, react and sprint straight out of its fan from right against its body before it lands");
                Assert.That(blow.damage, Is.GreaterThan(0f).And.LessThan(b.sweepDamage), "an ordinary blow hits, lighter than the Tail Sweep");
                Assert.That(blow.reach, Is.GreaterThanOrEqualTo(b.comboStartReach), "every blow reaches a player close enough to start the combo");
            }

            Assert.That(blows[2].damage, Is.GreaterThan(blows[0].damage), "the slam ends the combo harder than the slash");
            Assert.That(blows[2].knock, Is.GreaterThan(blows[0].knock), "and throws you farther");
            Assert.That(blows.Sum(x => x.damage), Is.LessThan(2f * b.sweepDamage), "a whole combo landing costs less than two Tail Sweeps");
            Assert.That(b.comboChainReach, Is.GreaterThan(b.comboStartReach), "a small step back does not end the combo");

            Assert.That(Enemy.TyrantCombosNow(false, 0f, b.comboStartReach - .1f, b), Is.True, "close, no skill due, rested: the combo");
            Assert.That(Enemy.TyrantCombosNow(true, 0f, .5f, b), Is.False, "a skill that is due goes first");
            Assert.That(Enemy.TyrantCombosNow(false, .1f, .5f, b), Is.False, "not before its rest is over");
            Assert.That(Enemy.TyrantCombosNow(false, 0f, b.comboStartReach + .1f, b), Is.False, "not from farther away: there its skills fight");
        }

        // ───── Arena sandbox ─────

        [Test, LoadScene(ArenaScene), Category("Integration"), Timeout(60000)]
        public async Task CloseCombo_YouStandClose_SlashThrustSlam_EachWarnsOnItsFanFirst_HitsOnce_ThenItRests()
        {
            var (game, targets, tyrant) = await TyrantRedesignTest.TyrantSandbox(5f);
            foreach (var target in targets) target.DiscardWithoutReward();
            var b = game.waves.bosses;
            var player = game.player;
            Assert.That(tyrant.ComboRestRemaining, Is.GreaterThan(b.tyrantOpeningGrace - .5f), "no combo while the fight's opening banner is up");
            Assert.That(b.tyrantWalkStop - tyrant.Radius - player.Radius, Is.LessThanOrEqualTo(b.comboStartReach),
                "its walk between skills ends close enough to start the combo on a player who stays by it");
            PlaceClose(player, tyrant, 1.5f);
            var body = player.GetComponent<Rigidbody>();
            var constraints = body.constraints;
            var hits = new List<(DamageInfo hit, int move)>();
            void Count(DamageInfo hit) { if (hit.dealer?.Owner == tyrant) hits.Add((hit, tyrant.BossAttackIndex)); }
            player.AttackReceived += Count;
            try
            {
                body.constraints = RigidbodyConstraints.FreezeAll; // held where you stand, so every blow can reach
                // Between two skills: no skill is due for a long while, and its last combo has rested.
                SetPrivate(tyrant, "cooldown", 30f);
                SetPrivate(tyrant, "comboWait", 0f);
                int[] order = { Enemy.ComboSlashMove, Enemy.ComboThrustMove, Enemy.ComboSlamMove };
                for (int i = 0; i < order.Length; i++)
                {
                    int move = order[i];
                    var blow = Enemy.BlowOf(move, b);
                    await Until(() => tyrant.BlowWarningShown && tyrant.BossAttackIndex == move, 4f, $"blow {i + 1} winds up");
                    float started = Time.time;
                    Assert.That(tyrant.InCombo && tyrant.WindupTinted, Is.True, "its body turns yellow as the blow winds up");
                    Assert.That(tyrant.BlowReach, Is.EqualTo(tyrant.Radius + blow.reach).Within(.01f), "its fan reaches as far as the blow");
                    Assert.That(tyrant.BlowArc, Is.EqualTo(blow.arc).Within(.01f), "and is as wide");
                    Assert.That(Vector3.Angle(tyrant.TelegraphFacing, Flat(player.Position - tyrant.Position)), Is.LessThan(5f), "aimed at you");
                    Assert.That(hits, Has.Count.EqualTo(i), "nothing lands during the wind-up");
                    await Awaitable.NextFrameAsync();
                    var rim = Line(tyrant, "TyrantBlowRim");
                    var fill = Line(tyrant, "TyrantBlowFill");
                    Assert.That(rim && rim.enabled && fill && fill.enabled, Is.True, "the fan is drawn on the ground");
                    float filled = fill.widthMultiplier;
                    await Seconds(.15f);
                    if (tyrant.BlowWarningShown) Assert.That(fill.widthMultiplier, Is.GreaterThan(filled), "and fills toward its edge as the blow nears");

                    await Until(() => !tyrant.BlowWarningShown, blow.windup + 1f, $"blow {i + 1} lands");
                    Assert.That(Time.time - started, Is.GreaterThanOrEqualTo(blow.windup - .1f), "after its whole wind-up");
                    Assert.That(hits, Has.Count.EqualTo(i + 1), "the blow hits you once");
                    Assert.That(hits[i].move, Is.EqualTo(move));
                    Assert.That(hits[i].hit.amount, Is.EqualTo(tyrant.attackDamage * blow.damage).Within(.01f), "by its own damage");
                    Assert.That(hits[i].hit.knockDistance, Is.EqualTo(KnockbackRules.Active.Distance(blow.knock)), "and knockback tier");
                    await Awaitable.NextFrameAsync();
                    Assert.That(rim.enabled || fill.enabled, Is.False, "its fan is gone once it has landed");
                }

                await Until(() => !tyrant.InCombo, 3f, "the combo ends after the slam");
                Assert.That(tyrant.ComboRestRemaining, Is.EqualTo(b.comboRest).Within(.15f), "and it rests before the next combo");
                await Seconds(.5f);
                Assert.That(hits, Has.Count.EqualTo(3), "three blows, no more");
                Assert.That(tyrant.WindingUp, Is.False, "nothing winds up while it rests and no skill is due");
            }
            finally
            {
                player.AttackReceived -= Count;
                body.constraints = constraints;
            }
        }

        [Test, LoadScene(ArenaScene), Category("Integration"), Timeout(60000)]
        public async Task CloseCombo_ASkillThatIsDueGoesFirst_TheComboFillsTheWalkBetweenSkills_TheNextSkillFollowsIt()
        {
            var (game, targets, tyrant) = await TyrantRedesignTest.TyrantSandbox(5f);
            foreach (var target in targets) target.DiscardWithoutReward();
            var b = game.waves.bosses;
            var player = game.player;
            PlaceClose(player, tyrant, 1.5f);
            var body = player.GetComponent<Rigidbody>();
            var constraints = body.constraints;
            try
            {
                body.constraints = RigidbodyConstraints.FreezeAll;
                SetPrivate(tyrant, "cooldown", 0f);
                SetPrivate(tyrant, "comboWait", 0f);
                await Until(() => tyrant.WindingUp, 3f, "its first move");
                Assert.That(tyrant.BossAttackIndex, Is.EqualTo(Enemy.TailSweepMove), "a skill that is due goes first: close by, the Tail Sweep");
                await Until(() => tyrant.TailSweeping, 3f, "the sweep");
                await Until(() => !tyrant.TailSweeping, 3f, "the sweep ends");
                Assert.That(tyrant.CooldownRemaining, Is.EqualTo(b.tyrantMoveGap).Within(.1f), "the skills' clock starts the walk to the next skill");

                await Until(() => tyrant.BlowWarningShown, 1f, "the combo fills the walk between skills");
                Assert.That(tyrant.BossAttackIndex, Is.EqualTo(Enemy.ComboSlashMove), "from its first blow");
                Assert.That(tyrant.CooldownRemaining, Is.GreaterThan(0f), "while no skill is due");
                await Until(() => !tyrant.InCombo, 6f, "the combo ends");
                Assert.That(tyrant.CooldownRemaining, Is.Zero, "the skills' clock ran on through the combo");
                await Until(() => tyrant.WindingUp, .5f, "the skill that fell due meanwhile");
                Assert.That(tyrant.BossAttackIndex, Is.EqualTo(Enemy.TailSweepMove), "goes next, straight after the combo");
            }
            finally { body.constraints = constraints; }
        }

        [Test, LoadScene(ArenaScene), Category("Integration"), Timeout(60000)]
        public async Task CloseCombo_SkillsStillFireAtRange_AFarPlayerGetsTheStarThrow_AndNoCombo()
        {
            var (game, targets, tyrant) = await TyrantRedesignTest.TyrantSandbox(14f);
            foreach (var target in targets) target.DiscardWithoutReward();
            var b = game.waves.bosses;
            Assume.That(Flat(game.player.Position - tyrant.Position).magnitude, Is.GreaterThan(Enemy.TyrantMiddleReach(1, b)), "you stand far from it");
            SetPrivate(tyrant, "cooldown", 0f);
            SetPrivate(tyrant, "comboWait", 0f);
            await Until(() => tyrant.WindingUp, 3f, "its move");
            Assert.That(tyrant.BossAttackIndex, Is.EqualTo(Enemy.StarThrowMove), "far away, its skill: the Star Throw");
            await Until(() => !tyrant.WindingUp, b.meteorWindup + 1f, "the throw");
            // Through the walk after the throw it never swings at a player out of reach.
            float until = Time.time + b.tyrantMoveGap * .8f;
            while (Time.time < until)
            {
                Assert.That(tyrant.InCombo, Is.False, "no combo from afar");
                await Awaitable.FixedUpdateAsync();
            }
        }

        [Test, LoadScene(ArenaScene), Category("Integration"), Timeout(60000)]
        public async Task CloseCombo_YouGetOutOfReachAfterABlow_ItEndsThereAndRests()
        {
            var (game, targets, tyrant) = await TyrantRedesignTest.TyrantSandbox(8f);
            foreach (var target in targets) target.DiscardWithoutReward();
            var b = game.waves.bosses;
            var player = game.player;
            Vector3 stood = player.Position;
            PlaceClose(player, tyrant, 1.5f);
            SetPrivate(tyrant, "cooldown", 30f);
            SetPrivate(tyrant, "comboWait", 0f);
            await Until(() => tyrant.BlowWarningShown && tyrant.BossAttackIndex == Enemy.ComboSlashMove, 3f, "the slash winds up");
            await Until(() => !tyrant.BlowWarningShown, b.comboSlash.windup + 1f, "the slash lands");
            Assert.That(tyrant.InCombo, Is.True, "it holds after the blow, ready for the next");
            TyrantRedesignTest.Place(player, stood);
            Assume.That(Flat(player.Position - tyrant.Position).magnitude - tyrant.Radius - player.Radius, Is.GreaterThan(b.comboChainReach),
                "you are out of its reach");
            await Until(() => !tyrant.InCombo, b.comboSlash.recover + 1f, "the combo ends after that blow");
            Assert.That(tyrant.WindingUp, Is.False, "no second blow at a player out of reach");
            Assert.That(tyrant.ComboRestRemaining, Is.EqualTo(b.comboRest).Within(.2f), "and it rests");
        }

        // ───── Dodging ─────

        [Test, LoadScene(ArenaScene), Category("Integration"), Timeout(90000)]
        public async Task CloseCombo_YouSprintOutOfEachBlowsFanAReactionIntoItsWindup_EveryBlowMisses_InBothPhases()
        {
            var (game, targets, tyrant) = await TyrantRedesignTest.TyrantSandbox(8f);
            foreach (var target in targets) target.DiscardWithoutReward();
            var b = game.waves.bosses;
            var hit = await EachBlow(game, tyrant, Dodge.Sprint);
            Assert.That(hit, Is.All.False, "phase 1: a sprint straight away once the warning shows gets out of every blow's fan in time");

            ElementStatus.For(tyrant).SetShield(0f);
            tyrant.ReceiveDamage(new DamageInfo { amount = tyrant.maxHp * (1f - b.tyrantPhase2At) + 1f, source = DamageSource.Wall, ignoreShield = true });
            await Until(() => tyrant.BossPhase == 2, 2f, "phase 2");
            tyrant.EndPhaseShiftNow(); // this check is about its blows in phase 2; BossPhaseShiftTest checks the change itself
            hit = await EachBlow(game, tyrant, Dodge.Sprint);
            Assert.That(hit, Is.All.False, "phase 2 as well: enraged, its blows still wind up as long");
        }

        [Test, LoadScene(ArenaScene), Category("Integration"), Timeout(90000)]
        public async Task CloseCombo_YouStayInEachBlowsFan_EveryBlowHitsYou()
        {
            var (game, targets, tyrant) = await TyrantRedesignTest.TyrantSandbox(8f);
            foreach (var target in targets) target.DiscardWithoutReward();
            var hit = await EachBlow(game, tyrant, Dodge.Stay);
            Assert.That(hit, Is.All.True, "the same blows from the same spot hit a player who stays");
        }

        [Test, LoadScene(ArenaScene), Category("Integration"), Timeout(90000)]
        public async Task CloseCombo_YouVoidDashOutOfEachBlowsFanAReactionIntoItsWindup_EveryBlowMisses()
        {
            var (game, targets, tyrant) = await TyrantRedesignTest.TyrantSandbox(8f);
            foreach (var target in targets) target.DiscardWithoutReward();
            var hit = await EachBlow(game, tyrant, Dodge.VoidDash);
            Assert.That(hit, Is.All.False, "a void dash straight away gets out of every blow's fan in time");
        }

        enum Dodge { Stay, Sprint, VoidDash }

        /// <summary>For each blow in turn (the slash, the thrust, the slam) you stand on the line from its centre to where you stood at the
        /// start, StartGap cells off its body, and that blow is forced on it. Reaction seconds into the wind-up, the fan showing, you dodge:
        /// not at all, by sprinting straight away from it on a full stamina bar, or by a void dash straight away. Returns whether each blow
        /// hit you. On the way it checks that each wind-up runs its whole length, that the fan never turns between the warning and the
        /// blow, and that the dodge starts while the blow still winds up. The Tyrant is held where it stands, and between blows you go
        /// back where you stood, out of its reach, so the combo ends before the next blow is forced; no skill comes in between.</summary>
        static async Task<bool[]> EachBlow(GameManager game, Enemy tyrant, Dodge dodge)
        {
            var player = game.player;
            var b = game.waves.bosses;
            int[] moves = { Enemy.ComboSlashMove, Enemy.ComboThrustMove, Enemy.ComboSlamMove };
            var hit = new bool[moves.Length];
            int hits = 0;
            void Count(DamageInfo info) { if (info.dealer?.Owner == tyrant) hits++; }
            var body = tyrant.GetComponent<Rigidbody>();
            var constraints = body.constraints;
            Vector3 stood = Flat(tyrant.Position) + Flat(player.Position - tyrant.Position).normalized * 8f;
            player.AttackReceived += Count;
            try
            {
                body.constraints = RigidbodyConstraints.FreezeAll;
                SetPrivate(tyrant, "cooldown", 300f);
                for (int i = 0; i < moves.Length; i++)
                {
                    int move = moves[i];
                    var blow = Enemy.BlowOf(move, b);
                    await Until(() => !tyrant.InCombo && !tyrant.WindingUp, 4f, "the Tyrant free before the next blow");
                    TyrantRedesignTest.Place(player, stood);
                    PlaceClose(player, tyrant, StartGap);
                    Assume.That(WorldMap.Active.IsWalkable(player.Position, player.Radius), Is.True, "open ground by its body");
                    Vector3 away = Flat(player.Position - tyrant.Position).normalized;
                    player.stamina.Refill();
                    int before = hits;
                    tyrant.ForceNextBossMove(move);
                    await Until(() => tyrant.BlowWarningShown && tyrant.BossAttackIndex == move, 3f, $"blow {i + 1} winds up");
                    Assert.That(tyrant.WindupSecondsRemaining, Is.GreaterThan(blow.windup - .1f), "its whole wind-up, in either phase");
                    Vector3 facing = tyrant.TelegraphFacing;
                    float warned = Time.time;
                    while (Time.time < warned + Reaction)
                    {
                        Assert.That(Vector3.Angle(tyrant.TelegraphFacing, facing), Is.LessThan(.01f), "the fan does not follow you");
                        await Awaitable.NextFrameAsync();
                    }

                    Assert.That(tyrant.BlowWarningShown, Is.True, "your dodge starts while the blow still winds up");
                    if (dodge == Dodge.Sprint)
                    {
                        player.debugMoveHeld = new Vector2(away.x, away.z);
                        player.debugSprintHeld = true;
                    }
                    else if (dodge == Dodge.VoidDash)
                    {
                        player.DebugSetAimPoint(player.Position + away * 20f);
                        Assert.That(player.TryVoidDash(), Is.True, "the void dash goes");
                    }

                    float deadline = Time.realtimeSinceStartup + 3f;
                    while (tyrant.BlowWarningShown)
                    {
                        if (Time.realtimeSinceStartup > deadline) Assert.Fail("The blow never landed.");
                        Assert.That(Vector3.Angle(tyrant.TelegraphFacing, facing), Is.LessThan(.01f), "nor turns before it lands");
                        await Awaitable.NextFrameAsync();
                    }

                    float stamina = player.stamina.Value;
                    player.debugMoveHeld = null;
                    player.debugSprintHeld = null;
                    hit[i] = hits > before;
                    if (dodge == Dodge.Sprint) Assert.That(stamina, Is.LessThan(1f), "you really sprinted: it cost stamina");
                    TyrantRedesignTest.Place(player, stood); // out of its reach: the combo ends after this blow
                    await Until(() => !tyrant.InCombo, 3f, "the combo ends with you out of reach");
                }
            }
            finally
            {
                player.AttackReceived -= Count;
                player.debugMoveHeld = null;
                player.debugSprintHeld = null;
                body.constraints = constraints;
            }

            return hit;
        }

        // ───── Enemy lab ─────

        [Test, LoadScene(LabScene), Category("Integration"), Timeout(60000)]
        public async Task EnemyLab_TheTyrant_AfterItsOpeningGrace_SweepsThenCombosAPlayerWhoStaysClose()
        {
            var (game, lab) = await StartLab();
            lab.selected = EnemyKind.Tyrant;
            var tyrant = lab.Spawn();
            Assume.That(tyrant && tyrant.definition && tyrant.definition.kind == EnemyKind.Tyrant, Is.True, "the lab spawns the Tyrant");
            float spawned = Time.time;
            var b = game.waves.bosses;
            var player = game.player;
            Assert.That(tyrant.ComboRestRemaining, Is.EqualTo(b.tyrantOpeningGrace).Within(.2f), "its combo waits out the opening grace as its skills do");
            // Close to you on the line it was spawned on, where the lab found open ground.
            Vector3 toIt = Flat(tyrant.Position - player.Position).normalized;
            Vector3 spot = Flat(player.Position) + toIt * (tyrant.Radius + player.Radius + 1.5f);
            Assume.That(WorldMap.Active.IsWalkable(spot, tyrant.Radius), Is.True, "open ground beside you");
            TyrantRedesignTest.Place(tyrant, spot);
            var body = player.GetComponent<Rigidbody>();
            var constraints = body.constraints;
            int blowsLanded = 0;
            void Count(DamageInfo hit) { if (hit.dealer?.Owner == tyrant && Enemy.IsComboMove(tyrant.BossAttackIndex)) blowsLanded++; }
            player.AttackReceived += Count;
            try
            {
                body.constraints = RigidbodyConstraints.FreezeAll;
                await Until(() => tyrant.WindingUp, b.tyrantOpeningGrace + 2f, "its first move");
                Assert.That(Time.time - spawned, Is.GreaterThanOrEqualTo(b.tyrantOpeningGrace - .1f), "nothing during the opening grace");
                Assert.That(tyrant.BossAttackIndex, Is.EqualTo(Enemy.TailSweepMove), "close by, the skill that is due first: the Tail Sweep");
                await Until(() => tyrant.BlowWarningShown, 4f, "then a blow of its combo");
                // The lab shows only the illustrated art: the blow plays its own clip of the model, the slash its StarThrow clip.
                var model = tyrant.GetComponent<V2ModelPresentation>();
                Assume.That(Art.Enabled && model && model.UsingModel, Is.True, "the lab shows the Tyrant's model");
                await Awaitable.NextFrameAsync();
                Assert.That(tyrant.BossAttackIndex, Is.EqualTo(Enemy.ComboSlashMove), "the combo opens with the slash");
                Assert.That(model.animator.GetCurrentAnimatorStateInfo(0).IsName("StarThrow"), Is.True, "which plays the model's StarThrow clip");
                await Until(() => blowsLanded > 0, 3f, "the blow lands");
            }
            finally
            {
                player.AttackReceived -= Count;
                body.constraints = constraints;
            }
        }

        // ───── Helpers ─────

        static Vector3 Flat(Vector3 v) => Query.Flat(v);

        static void SetPrivate(Enemy enemy, string field, float value) =>
            typeof(Enemy).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(enemy, value);

        /// <summary>Puts the player on the line from the Tyrant toward where they stand, gap cells from the edge of its body.</summary>
        static void PlaceClose(PlayerController player, Enemy tyrant, float gap)
        {
            Vector3 away = Flat(player.Position - tyrant.Position);
            if (away.sqrMagnitude < .01f) away = Vector3.back;
            TyrantRedesignTest.Place(player, tyrant.Position + away.normalized * (tyrant.Radius + player.Radius + gap));
        }

        /// <summary>A ground mark the Tyrant draws (V2TyrantGroundMarks makes them on first use), or null.</summary>
        static LineRenderer Line(Enemy tyrant, string name) =>
            tyrant.GetComponentsInChildren<LineRenderer>(true).FirstOrDefault(l => l.name == name);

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

            return (game, Object.FindAnyObjectByType<EnemyLab>());
        }

        static async Task Seconds(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) await Awaitable.NextFrameAsync();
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

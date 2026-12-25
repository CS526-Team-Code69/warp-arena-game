using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AnomalyArena
{
    /// <summary>The campaign's numbers by day (2026-11-10, CampaignRules.Days.cs) as pure rules with their default values, checked against
    /// the number ledger's tables (work/v2-doc-1110/numbers/params.json): each day's kinds, the HP of every kind by day, the two bosses and
    /// the black hole's requirement, the skill scale and the payoff by day, the day's kill energy, the night's energy, the stat lines and
    /// Day 0's gifts.</summary>
    [TestFixture]
    public class CampaignDaysRulesTest
    {
        // The shield share of the Stomper's definition (V2/Data/Enemies/Stomper.asset) and the shield's direct damage factor (StatusRules).
        const float StomperShield = .5f, ShieldDirect = .7f;

        CampaignRules rules;

        CampaignRules CreateRules() => rules = ScriptableObject.CreateInstance<CampaignRules>();

        [TearDown]
        public void Release()
        {
            if (rules) Object.DestroyImmediate(rules);
        }

        // ───── Each day's kinds (the implementation spec's section F) ─────

        [TestCase(1, EnemyKind.Grunt, 60, 60)]
        [TestCase(1, EnemyKind.Skitter, 20, 20)]
        [TestCase(1, EnemyKind.Brute, 0, 6)]
        [TestCase(1, EnemyKind.Spitter, 15, 0)]
        [TestCase(1, EnemyKind.Warden, 0, 0)]
        [TestCase(2, EnemyKind.Spitter, 15, 15)]
        [TestCase(2, EnemyKind.Warden, 6, 6)]
        [TestCase(2, EnemyKind.Chanter, 6, 0)]
        [TestCase(3, EnemyKind.Spire, 6, 6)]
        [TestCase(4, EnemyKind.Bloater, 0, 6)]
        [TestCase(4, EnemyKind.Stomper, 6, 0)]
        [TestCase(5, EnemyKind.Stomper, 6, 6)]
        [TestCase(6, EnemyKind.Stomper, 0, 0)]
        [TestCase(6, EnemyKind.Shade, 0, 6)]
        [TestCase(6, EnemyKind.Brute, 18, 18)]
        [TestCase(6, EnemyKind.Splitter, 20, 0)]
        [TestCase(7, EnemyKind.Skitter, 25, 25)]
        [TestCase(7, EnemyKind.Splitter, 20, 20)]
        [TestCase(9, EnemyKind.Brute, 18, 18)]
        public void DayKindWeight_DayAndKind_FollowsTheDaysTable(int day, EnemyKind kind, int saved, int expected)
        {
            var sut = CreateRules();

            int actual = sut.DayKindWeight(day, kind, saved);

            Assert.That(actual, Is.EqualTo(expected));
        }

        // ───── The kinds a day brings for the first time (the afternoon banner before it names them) ─────

        [TestCase(1, new[] { EnemyKind.Grunt, EnemyKind.Skitter, EnemyKind.Brute })]
        [TestCase(2, new[] { EnemyKind.Spitter, EnemyKind.Warden })]
        [TestCase(3, new[] { EnemyKind.Spire, EnemyKind.Chanter })]
        [TestCase(4, new[] { EnemyKind.Bloater, EnemyKind.Rammer })]
        [TestCase(5, new[] { EnemyKind.Stomper })]
        [TestCase(6, new[] { EnemyKind.Shade })]
        [TestCase(7, new[] { EnemyKind.Splitter })] // the Stomper came on day 5 (it sat out day 6), so it is no newcomer on day 7
        [TestCase(8, new EnemyKind[0])]
        public void NewcomersOn_Day_AreTheKindsNoEarlierDayBrought(int day, EnemyKind[] expected)
        {
            var sut = CreateRules();

            var actual = V2Campaign.NewcomersOn(sut, day);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void NewcomersOn_EmptyTableOrDayZero_NamesNone()
        {
            var sut = CreateRules();
            Assert.That(V2Campaign.NewcomersOn(sut, 0), Is.Empty, "Day 0 has no afternoon banner before it");
            sut.dayKinds = new DayKinds[0];
            Assert.That(V2Campaign.NewcomersOn(sut, 2), Is.Empty, "an empty table allows every kind every day: nothing is new");
        }

        // ───── HP by day ─────

        static readonly Dictionary<EnemyKind, int[]> PlainHp = new()
        {
            [EnemyKind.Grunt] = new[] { 3, 4, 10, 22, 43, 86, 174 },
            [EnemyKind.Skitter] = new[] { 3, 4, 10, 22, 43, 86, 174 },
            [EnemyKind.Splitter] = new[] { 3, 4, 10, 22, 43, 86, 174 },
            [EnemyKind.Brute] = new[] { 6, 8, 20, 44, 86, 172, 348 },
            [EnemyKind.Spitter] = new[] { 6, 8, 20, 44, 86, 172, 348 },
            [EnemyKind.Warden] = new[] { 15, 21, 51, 111, 216, 432, 872 },
            [EnemyKind.Chanter] = new[] { 15, 21, 51, 111, 216, 432, 872 },
            [EnemyKind.Rammer] = new[] { 16, 22, 53, 116, 225, 451, 909 },
            [EnemyKind.Bloater] = new[] { 10, 14, 35, 77, 151, 301, 608 },
            [EnemyKind.Spire] = new[] { 20, 27, 66, 145, 282, 564, 1137 },
            [EnemyKind.Stomper] = new[] { 11, 15, 36, 79, 154, 307, 620 },
            [EnemyKind.Shade] = new[] { 9, 13, 31, 68, 132, 264, 534 },
        };

        static readonly Dictionary<EnemyKind, int[]> EliteHp = new()
        {
            [EnemyKind.Chanter] = new[] { 50, 68, 168, 366, 714, 1428, 2881 },
            [EnemyKind.Rammer] = new[] { 50, 68, 168, 366, 714, 1428, 2881 },
            [EnemyKind.Bloater] = new[] { 43, 59, 145, 317, 619, 1237, 2496 },
            [EnemyKind.Spire] = new[] { 36, 50, 122, 266, 518, 1035, 2088 },
            [EnemyKind.Stomper] = new[] { 31, 42, 104, 228, 444, 888, 1792 },
            [EnemyKind.Shade] = new[] { 40, 55, 134, 293, 572, 1143, 2306 },
        };

        static IEnumerable<TestCaseData> HpCases(Dictionary<EnemyKind, int[]> table)
        {
            foreach (var pair in table)
                for (int day = 1; day <= pair.Value.Length; day++)
                    yield return new TestCaseData(pair.Key, day, pair.Value[day - 1]).SetName($"{{m}}({pair.Key},day {day})");
        }

        static IEnumerable<TestCaseData> PlainHpCases() => HpCases(PlainHp);
        static IEnumerable<TestCaseData> EliteHpCases() => HpCases(EliteHp);

        [TestCaseSource(nameof(PlainHpCases))]
        public void BodyHp_PlainBodyOnDay_IsTheLedgersEnemyHpByDay(EnemyKind kind, int day, int expected)
        {
            var sut = CreateRules();

            float actual = sut.BodyHp(kind, day, false, kind == EnemyKind.Stomper ? StomperShield : 0f, ShieldDirect);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [TestCaseSource(nameof(EliteHpCases))]
        public void BodyHp_EliteOnDay_IsTheLedgersEliteHpByDay(EnemyKind kind, int day, int expected)
        {
            var sut = CreateRules();

            float actual = sut.BodyHp(kind, day, true, kind == EnemyKind.Stomper ? StomperShield : 0f, ShieldDirect);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void BodyHp_MiniSplitterOnDaySeven_IsItsShareOfASplitter()
        {
            var sut = CreateRules();

            float actual = sut.BodyHp(EnemyKind.Splitter, 7, false, 0f, ShieldDirect, .4f);

            Assert.That(actual, Is.EqualTo(70f));
        }

        [Test]
        public void BodyHp_DayZero_IsDayOnes()
        {
            var sut = CreateRules();

            float actual = sut.BodyHp(EnemyKind.Grunt, 0, false, 0f, ShieldDirect);

            Assert.That(actual, Is.EqualTo(3f));
        }

        [Test]
        public void BodyHp_InTheTyrantsFight_UsesItsReferenceDps()
        {
            var sut = CreateRules();

            float actual = sut.BodyHp(EnemyKind.Grunt, 7, false, 0f, ShieldDirect, 1f, true);

            Assert.That(actual, Is.EqualTo(Mathf.Round(744f * .375f)));
        }

        [TestCase(EnemyKind.Hollow, 1, 8200f)]
        [TestCase(EnemyKind.Hollow, 7, 8200f)]
        [TestCase(EnemyKind.Tyrant, 7, 34400f)]
        public void BodyHp_Boss_IsFixedWhateverTheDay(EnemyKind kind, int day, float expected)
        {
            var sut = CreateRules();

            float actual = sut.BodyHp(kind, day, false, 0f, ShieldDirect);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void HoleCheckRequirement_ByDefault_IsHalfTheCampaignsProphet()
        {
            var sut = CreateRules();

            float actual = CampaignRules.HoleCheckRequirement(sut.holeCheckDamage, sut.holeCheckProphetShare, sut.BodyHp(EnemyKind.Hollow, 5, false, 0f, 1f));

            Assert.That(actual, Is.EqualTo(4100f));
        }

        [Test]
        public void TyrantShields_BothShares_AddUpToAboutTheLedgersShield()
        {
            var sut = CreateRules();

            float actual = sut.tyrantHp * (sut.tyrantStartShieldShare + sut.tyrantPhaseShieldShare);

            Assert.That(actual, Is.EqualTo(10010f).Within(10f));
        }

        // ───── Skills, statuses, payoffs ─────

        [TestCase(0, false, 0f)]
        [TestCase(1, false, 1.1f)]
        [TestCase(4, false, 3.4f)]
        [TestCase(7, false, 20f)]
        [TestCase(9, false, 20f)]
        [TestCase(7, true, 30f)]
        public void CombatScaleOn_DayOrTyrantFight_IsTheTable(int day, bool tyrantFight, float expected)
        {
            var sut = CreateRules();

            float actual = sut.CombatScaleOn(day, tyrantFight);

            Assert.That(actual, Is.EqualTo(expected).Within(.0001f));
        }

        [TestCase(0, 1f)]
        [TestCase(1, .85f)]
        [TestCase(3, .457f)]
        [TestCase(9, .064f)]
        public void PayoffScaleOn_Day_IsTheTable(int day, float expected)
        {
            var sut = CreateRules();

            float actual = sut.PayoffScaleOn(day);

            Assert.That(actual, Is.EqualTo(expected).Within(.0001f));
        }

        [Test]
        public void PayoffScaleOn_InTheTyrantsFight_IsItsOwnFactor()
        {
            var sut = CreateRules();

            float actual = sut.PayoffScaleOn(7, tyrantFight: true);

            Assert.That(actual, Is.EqualTo(.043f).Within(.0001f));
        }

        // ───── Each day's monster damage ─────

        [TestCase(0, .6f)]
        [TestCase(1, .6f)]
        [TestCase(3, .67f)]
        [TestCase(5, .89f)]
        [TestCase(7, 1.25f)]
        [TestCase(9, 1.25f)]
        public void EnemyDamageOn_Day_IsTheTable(int day, float expected)
        {
            var sut = CreateRules();

            float actual = sut.EnemyDamageOn(day);

            Assert.That(actual, Is.EqualTo(expected).Within(.0001f));
        }

        [Test]
        public void EnemyDamageOn_InTheTyrantsFight_LeavesTheClassicFactor()
        {
            var sut = CreateRules();

            float actual = sut.EnemyDamageOn(7, tyrantFight: true);

            Assert.That(actual, Is.EqualTo(0f));
        }

        // The monsters' damage eases in over the seven days: p(d) = p1 + (p7 - p1) x ((d - 1) / 6)^2 with p1 = .6 and p7 = 1.25, so the
        // first days hurt little and the last day hits as the definitions say (the table holds the curve rounded to two decimals).
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void EnemyDamageOn_Day_FollowsTheEasingCurve(int day)
        {
            var sut = CreateRules();
            float t = (day - 1) / 6f, expected = .6f + (1.25f - .6f) * t * t;

            float actual = sut.EnemyDamageOn(day);

            Assert.That(actual, Is.EqualTo(expected).Within(.006f));
        }

        [Test]
        public void EnemyDamageOn_WithAnEmptyTable_LeavesTheClassicFactor()
        {
            var sut = CreateRules();
            sut.dayEnemyDamage = new float[0];

            float actual = sut.EnemyDamageOn(4);

            Assert.That(actual, Is.EqualTo(0f));
        }

        // ───── The day's kill energy ─────

        // A day's bodies in the order they die, as seconds to kill: a melee swarm with specials and elites among it.
        static float[] DayBodies(int count)
        {
            var bodies = new float[count];
            for (int i = 0; i < count; i++) bodies[i] = i % 11 == 10 ? 6f : i % 4 == 3 ? 1.8f : .375f;
            return bodies;
        }

        /// <summary>Pays a day's kills: each kill sees the bodies still to come as their true weight times misjudge (the last kill sees none).</summary>
        static int PayDay(int purse, float[] bodies, float misjudge, int seed)
        {
            var random = new System.Random(seed);
            int paid = 0, left = purse;
            for (int i = 0; i < bodies.Length; i++)
            {
                float rest = 0f;
                for (int j = i + 1; j < bodies.Length; j++) rest += bodies[j];
                int share = CampaignRules.KillEnergyShare(left, bodies[i], rest * misjudge, (float)random.NextDouble());
                left -= share;
                paid += share;
            }
            return paid;
        }

        [TestCase(1, 1f)]
        [TestCase(2, 1f)]
        [TestCase(3, 3f)]
        [TestCase(4, .3f)]
        [TestCase(5, 1f)]
        [TestCase(6, 2f)]
        [TestCase(7, .5f)]
        public void KillEnergyShare_EveryMonsterOfTheDayKilled_PaysExactlyTheDaysTable(int day, float misjudge)
        {
            var sut = CreateRules();
            int purse = sut.DayKillEnergy(day);

            int actual = PayDay(purse, DayBodies(40 + 15 * day), misjudge, day);

            Assert.That(actual, Is.EqualTo(new[] { 20, 32, 52, 80, 120, 176, 240 }[day - 1]));
        }

        [Test]
        public void KillEnergyShare_NothingStillToCome_DropsAllThatIsLeft()
        {
            int actual = CampaignRules.KillEnergyShare(17, .375f, 0f, .99f);

            Assert.That(actual, Is.EqualTo(17));
        }

        [Test]
        public void KillEnergyShare_HeavierBody_DropsMoreThanALighterOne()
        {
            int light = CampaignRules.KillEnergyShare(100, .375f, 50f, 0f);
            int heavy = CampaignRules.KillEnergyShare(100, 6f, 50f, 0f);

            Assert.That(heavy, Is.GreaterThan(light));
        }

        [TestCase(1, 5)]
        [TestCase(7, 60)]
        [TestCase(9, 60)]
        public void NightEnergy_SharedOverEightNodes_AddsUpToTheTable(int night, int expected)
        {
            var sut = CreateRules();

            int actual = System.Linq.Enumerable.Sum(CampaignRules.Split(sut.NightEnergy(night), 8));

            Assert.That(actual, Is.EqualTo(expected));
        }

        // ───── Stat lines ─────

        [TestCase(0, CardRarity.Common)]
        [TestCase(2, CardRarity.Exceptional)]
        [TestCase(3, CardRarity.Epic)]
        [TestCase(4, CardRarity.Legendary)]
        public void StatLineRarity_StepsBought_IsTheNextColour(int steps, CardRarity expected)
        {
            var actual = CampaignRules.StatLineRarity(steps);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void StatLineRarity_LineFull_IsNull()
        {
            var actual = CampaignRules.StatLineRarity(5);

            Assert.That(actual, Is.Null);
        }

        [TestCase(StatId.Damage, .5f)]
        [TestCase(StatId.CritChance, .2f)]
        [TestCase(StatId.MaxEnergy, 40f)]
        public void StatLineStep_EveryStepFromWhiteToOrange_EndsAtTheOrangeValueNotTheSum(StatId stat, float white)
        {
            var values = new StatCardValues(stat, white);
            var stats = new RunStats { damageBonus = 0f, critChance = 0f, maxEnergy = 0f, critCap = 10f };
            stats.caps = null;
            float from = 0f;
            for (int steps = 0; steps < 5; steps++)
            {
                var rarity = CampaignRules.StatLineRarity(steps) ?? CardRarity.Legendary;
                stats.Add(stat, CampaignRules.StatLineStep(stat, from, values.At(rarity)));
                from = values.At(rarity);
            }

            float actual = stats.Value(stat);

            Assert.That(actual, Is.EqualTo(values.legendary).Within(.0001f));
        }

        [Test]
        public void StatLineMode_ByDefault_IsReplace()
        {
            var sut = CreateRules();

            var actual = sut.statLineMode;

            Assert.That(actual, Is.EqualTo(StatLineMode.Replace));
        }

        // ───── The morning's crowd by day ─────

        // The wave table's concurrent target for the wave each day fights (waves 2, 4, 6 and 14 of the table), and the monsters at once
        // that the story's morning puts on the map: WaveManager rounds the target times the day's factor up.
        [TestCase(1, 12, 8)]
        [TestCase(2, 16, 14)]
        [TestCase(3, 20, 20)]
        [TestCase(7, 34, 34)]
        public void MorningCrowdOn_Day_ScalesTheWaveTablesTargetFor8Then14ThenTheTablesOwn(int day, int tableTarget, int expected)
        {
            var sut = CreateRules();

            int actual = Mathf.CeilToInt(tableTarget * sut.MorningCrowdOn(day));

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void MorningCrowdOn_DayPastTheTable_TakesItsLastEntryTimesMorningCrowd()
        {
            var sut = CreateRules();
            sut.morningCrowd = 1.5f;
            sut.morningCrowdByDay = new[] { .5f, .8f };

            Assert.That(sut.MorningCrowdOn(1), Is.EqualTo(.75f).Within(1e-5f), "day 1: 1.5 x 0.5");
            Assert.That(sut.MorningCrowdOn(2), Is.EqualTo(1.2f).Within(1e-5f), "day 2: 1.5 x 0.8");
            Assert.That(sut.MorningCrowdOn(9), Is.EqualTo(1.2f).Within(1e-5f), "past the table: its last entry");
        }

        [Test]
        public void MorningCrowdOn_EmptyTableOrDayZero_IsMorningCrowdAlone()
        {
            var sut = CreateRules();
            sut.morningCrowd = 1.25f;

            Assert.That(sut.MorningCrowdOn(0), Is.EqualTo(1.25f).Within(1e-5f), "Day 0 fights no morning: the plain factor");
            sut.morningCrowdByDay = new float[0];
            Assert.That(sut.MorningCrowdOn(2), Is.EqualTo(1.25f).Within(1e-5f), "an empty table changes nothing");
        }

        // ───── A night's dark matter that lamps light ─────

        [TestCase(1, 5, 10)]
        [TestCase(5, 5, 26)]
        [TestCase(6, 5, 33)]
        [TestCase(7, 5, 38)]
        [TestCase(7, 7, 45)]
        [TestCase(7, 0, 0)]
        public void DarkLitOn_LampsAtTheBiggestSites_IsTheirShareOfTheNight(int day, int lamps, int expected)
        {
            var sut = CreateRules();

            int actual = sut.DarkLitOn(day, lamps);

            Assert.That(actual, Is.EqualTo(expected));
        }

        // ───── Day 0's gifts ─────

        [Test]
        public void DayZeroOreAlloy_TwoOresOnTheWay_ShareTenLessTheArrivalsTwo()
        {
            var sut = CreateRules();

            var actual = sut.DayZeroOreAlloy(2);

            Assert.That(actual, Is.EqualTo(new[] { 4, 4 }));
        }

        [Test]
        public void DayZeroArrival_BothOresMinedAndFourEnergyPickedUp_GivesTwoAlloyAndElevenEnergy()
        {
            var sut = CreateRules();

            var actual = sut.DayZeroArrival(8, 4);

            Assert.That(actual, Is.EqualTo(new CampaignCost(2, 11)));
        }

        [Test]
        public void DayZeroArrival_SecondOreSkipped_StillMakesTenAlloy()
        {
            var sut = CreateRules();

            var actual = sut.DayZeroArrival(4, 4);

            Assert.That(actual, Is.EqualTo(new CampaignCost(6, 11)));
        }
    }
}

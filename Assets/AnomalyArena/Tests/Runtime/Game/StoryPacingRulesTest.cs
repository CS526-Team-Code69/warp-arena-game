using NUnit.Framework;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// The story's pacing rules that need no scene: the kill energy's chance and pity, a crafted lamp's price by day, the portals' shares, a map hole's wider ring and
    /// its pull against the player's walk, and the monsters' walk under that pull.
    /// </summary>
    [TestFixture]
    public class StoryPacingRulesTest
    {
        CampaignRules rules;
        GameObject holeObject;

        [SetUp]
        public void SetUp() => rules = ScriptableObject.CreateInstance<CampaignRules>();

        [TearDown]
        public void TearDown()
        {
            if (rules) Object.DestroyImmediate(rules);
            if (holeObject) Object.DestroyImmediate(holeObject);
        }

        [TestCase(0, .99f, ExpectedResult = false, TestName = "A roll over the chance drops nothing")]
        [TestCase(0, .1f, ExpectedResult = true, TestName = "A roll under the chance drops")]
        [TestCase(2, .99f, ExpectedResult = false, TestName = "Two misses in a row: still by chance")]
        [TestCase(3, .99f, ExpectedResult = true, TestName = "Three misses in a row: the next always drops")]
        public bool KillDrops_ByChance_AndAlwaysAfterThePity(int missesInARow, float roll) => CampaignRules.KillDrops(.35f, missesInARow, 3, roll);

        [Test]
        public void DropChance_AnEliteAlways_ASupportMoreOftenThanABasic_ASmallSplitterLessOften()
        {
            Assert.That(rules.DropChance(EnemyKind.Grunt, true, false), Is.EqualTo(1f), "an elite always drops");
            Assert.That(rules.DropChance(EnemyKind.Warden, false, false), Is.GreaterThan(rules.DropChance(EnemyKind.Grunt, false, false)),
                "a support monster drops more often than a basic one");
            Assert.That(rules.DropChance(EnemyKind.Splitter, false, true), Is.LessThan(rules.DropChance(EnemyKind.Splitter, false, false)),
                "a Splitter's small one drops less often than a whole one");
        }

        [Test]
        public void LampPrice_AShareOfTheAfternoonsAlloy_RisingEachDay_NeverUnderTheLeastPrice()
        {
            Assert.That(rules.dailyFreeLamps, Is.EqualTo(5), "five free lamps a day");
            int[] prices = { 5, 8, 12, 18, 27, 40, 60 };
            int previous = 0;
            for (int day = 1; day <= 7; day++)
            {
                int price = rules.LampCostOn(day);
                Assert.That(price, Is.EqualTo(prices[day - 1]), $"day {day}: a quarter of the afternoon's alloy, rounded up");
                Assert.That(price, Is.GreaterThan(previous), $"day {day}: a lamp costs more than the day before");
                previous = price;
            }
            Assert.That(rules.LampCostOn(0), Is.EqualTo(rules.LampCostOn(1)), "Day 0 takes day 1's price");
            Assert.That(rules.LampCostOn(9), Is.EqualTo(rules.LampCostOn(7)), "a day past the table takes its last entry");
            rules.lampCostShare = 0f;
            Assert.That(rules.LampCostOn(4), Is.EqualTo(rules.lampCost), "with no share the least price stands");
        }

        [Test]
        public void Portals_MoreByDay_TheirSharesAddUpToOne_AndShareTheNightsDarkMatterWhole()
        {
            Assert.That(rules.PortalsOn(0), Is.Zero, "Day 0 has no portal");
            int previous = 0;
            for (int day = 1; day <= 7; day++)
            {
                int portals = rules.PortalsOn(day);
                Assert.That(portals, Is.GreaterThanOrEqualTo(previous), $"day {day}: never fewer portals than the day before");
                previous = portals;
                float[] shares = CampaignRules.PortalShares(portals, rules.portalShareStep);
                float sum = 0f;
                for (int i = 0; i < shares.Length; i++)
                {
                    sum += shares[i];
                    if (i > 0) Assert.That(shares[i], Is.LessThan(shares[i - 1]), $"day {day}: each portal is smaller than the one before");
                }
                Assert.That(sum, Is.EqualTo(1f).Within(1e-4f), $"day {day}: the shares add up to one");
                int night = CampaignRules.ByDay(rules.nightDark, day), given = 0;
                int[] dark = CampaignRules.SplitByShare(night, shares);
                for (int i = 0; i < dark.Length; i++)
                {
                    given += dark[i];
                    Assert.That(dark[i], Is.GreaterThan(0), $"day {day}: every site holds dark matter");
                    if (i > 0) Assert.That(dark[i], Is.LessThanOrEqualTo(dark[i - 1]), $"day {day}: a smaller portal leaves no more than a bigger one");
                    int nodes = rules.SiteNodes(shares[i], portals, dark[i]);
                    Assert.That(nodes, Is.InRange(1, 6).And.LessThanOrEqualTo(dark[i]), $"day {day}: a site's nodes each hold dark matter");
                }
                Assert.That(given, Is.EqualTo(night), $"day {day}: the sites hold the night's dark matter, no more and no less");
            }
            Assert.That(rules.PortalsOn(7), Is.GreaterThan(rules.dailyFreeLamps), "the last night has more sites than the day's free lamps light");
            Assert.That(rules.PortalsOn(1), Is.LessThanOrEqualTo(rules.dailyFreeLamps), "the first night's sites can all be lit");
        }

        [Test]
        public void MapHole_RingIsWiderThanAMomentsHole()
        {
            holeObject = new GameObject("StoryPacingRulesTest hole");
            var hole = holeObject.AddComponent<BlackHole>();
            hole.size = 7f;
            hole.gravityCells = 3f;

            Assert.That(hole.GravityRadius, Is.EqualTo(3.5f + 3f * BlackHole.MapRingScale).Within(.001f), "a map hole's ring is MapRingScale times as wide");

            hole.MakeTemporary(Vector3.zero, 7f, 5f, null, false, 3f);

            Assert.That(hole.GravityRadius, Is.EqualTo(3.5f + 3f).Within(.001f), "a hole made for a moment keeps its own width");
        }

        [TestCase(6f, TestName = "At the starting walk")]
        [TestCase(7.5f, TestName = "At a faster walk")]
        public void Pull_AsFastAsAWalk_SlowerThanASprint_FasterThanEveryMonster(float walk)
        {
            float pull = BlackHole.MapPull(walk);

            Assert.That(pull, Is.GreaterThanOrEqualTo(walk), "walking out of the ring gains no ground");
            Assert.That(pull, Is.LessThan(walk * 2f), "a sprint (twice the walk) gets out");
            Assert.That(rules.monsterWalkCap * walk, Is.LessThan(pull), "no monster walks out of the pull");
        }
    }
}

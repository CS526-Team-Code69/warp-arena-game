using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>The morning's portals and the sites they leave (V2Campaign.Portals.cs), in a running story. Morning: the day's portals
    /// stand a short way from the base and the raid is born inside them. Afternoon: the player's HP is full again; each portal has become a
    /// site that shows and says what it holds to a player who stands at it, the first one found with the base system's and the hero's
    /// lines, and the day's ore lies scattered round the base with no marker on it. Night: the night's
    /// dark matter stands at the sites, and the first such night teaches the lamp. Lamps: five free each afternoon, a crafted one kept,
    /// the price the day's, and one set down by day lights at nightfall. The afternoon and the night are opened with the campaign's own
    /// calls for checks; only the first test plays a morning.</summary>
    [TestFixture]
    public class CampaignPortalSitesTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

        [Test, LoadScene(Scene), Category("Integration"), Timeout(120000)]
        public async Task Morning_TheDaysPortalsStandNearTheBase_AndTheRaidIsBornInsideThem()
        {
            var (game, campaign) = await StartStory();
            var rules = campaign.rules;
            campaign.DebugBeginNight(0, Array.Empty<Vector3>(), Array.Empty<int>(), Array.Empty<EnemyKind>(), 0);
            campaign.EndNight(false);
            await Until(() => campaign.Stage == CampaignStage.Day && game.IsCombatActive && game.waves.Phase == WavePhase.WaveActive, 30f, "day 1's morning");
            game.player.Invulnerable = true;
            string where = $"map seed {campaign.MapSeed}";

            Assert.That(campaign.PortalsOpen, Is.True, "the morning's portals stand open");
            Assert.That(campaign.SiteCount, Is.EqualTo(rules.PortalsOn(1)), $"{where}: day 1 opens its portals");
            float shares = 0f;
            for (int i = 0; i < campaign.SiteCount; i++)
            {
                Vector3 at = campaign.SitePosition(i);
                Assert.That(Query.Flat(at - V2Campaign.BaseCentre).magnitude, Is.InRange(rules.baseLightRadius + 4f, rules.portalDistanceMax + 12f),
                    $"{where}: portal {i} at {at} stands a short way from the base, outside its night light");
                Assert.That(campaign.SiteShown(i), Is.True, $"portal {i} shows");
                for (int j = 0; j < i; j++)
                    Assert.That(Query.Flat(at - campaign.SitePosition(j)).magnitude, Is.GreaterThanOrEqualTo(rules.portalSpacing - .01f), $"{where}: portals {j} and {i} keep apart");
                shares += campaign.SiteShare(i);
            }
            Assert.That(shares, Is.EqualTo(1f).Within(1e-3f), "the portals' shares of the raid add up to one");

            // What the campaign answers the wave with lies inside a portal.
            for (int n = 0; n < 60; n++)
            {
                Vector3? point = campaign.DebugPortalSpawnPoint();
                Assert.That(point.HasValue, Is.True, "an open portal gives a birth point");
                Assert.That(InsideASite(campaign, point.Value, .01f), Is.True, $"{where}: the birth point {point.Value} lies inside a portal");
            }

            // And the morning's monsters are born there: each is first seen at a portal (the Spire, which cannot walk, keeps its birth
            // near the player).
            var seen = new HashSet<Enemy>();
            int born = 0;
            float until = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < until && born < 10)
            {
                foreach (var enemy in game.waves.Alive)
                {
                    if (!enemy || !enemy.IsAlive || !seen.Add(enemy)) continue;
                    if (enemy.definition && enemy.definition.kind == EnemyKind.Spire) continue;
                    born++;
                    Assert.That(InsideASite(campaign, enemy.Position, 3f), Is.True,
                        $"{where}: a {(enemy.definition ? enemy.definition.kind.ToString() : "monster")} first seen at {enemy.Position} was born at a portal");
                }
                await Awaitable.NextFrameAsync();
            }
            Assert.That(born, Is.GreaterThan(0), "the morning's monsters were born");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task ADaysPortals_StandWhereTheyStood_WhenTheDayIsPlannedAgain()
        {
            var (_, campaign) = await StartStory();
            campaign.DebugOpenPortals(3);
            var first = Enumerable.Range(0, campaign.SiteCount).Select(i => (campaign.SitePosition(i), campaign.SiteRadius(i), campaign.SiteShare(i))).ToArray();
            Assume.That(first.Length, Is.GreaterThan(0), "day 3 has portals");

            campaign.DebugOpenPortals(2);
            campaign.DebugOpenPortals(3);
            var again = Enumerable.Range(0, campaign.SiteCount).Select(i => (campaign.SitePosition(i), campaign.SiteRadius(i), campaign.SiteShare(i))).ToArray();
            Assert.That(again, Is.EqualTo(first), "the same day of the same map opens the same portals (a continued save, a morning played again)");

            campaign.DebugBeginAfternoon(3);
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Dusk), "the afternoon has begun");
            Assert.That(campaign.PortalsOpen, Is.False, "by the afternoon the portals have closed");
            Assert.That(Enumerable.Range(0, campaign.SiteCount).Select(i => campaign.SitePosition(i)), Is.EqualTo(first.Select(p => p.Item1)),
                "and their sites lie where the portals stood");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task Afternoon_TheSitesShowAndSayWhatTheyAre_AndTheOreLiesScatteredWithNoMarker()
        {
            var (game, campaign) = await StartStory();
            var rules = campaign.rules;
            campaign.DebugBeginAfternoon(1);
            Assume.That((campaign.Day, campaign.Stage), Is.EqualTo((1, CampaignStage.Dusk)), "day 1's afternoon");
            game.player.ProtectFor(600f);
            await Awaitable.NextFrameAsync();
            string where = $"map seed {campaign.MapSeed}";

            // The sites: closed, shown, and sharing the night's dark matter whole.
            Assert.That((campaign.PortalsOpen, campaign.SiteCount), Is.EqualTo((false, rules.PortalsOn(1))), $"{where}: the morning's portals have closed into sites");
            int dark = 0;
            for (int i = 0; i < campaign.SiteCount; i++)
            {
                Assert.That(campaign.SiteShown(i), Is.True, $"site {i} shows its leftover energy");
                Assert.That(campaign.SiteDark(i), Is.GreaterThan(0), $"site {i} will hold dark matter tonight");
                dark += campaign.SiteDark(i);
            }
            Assert.That(dark, Is.EqualTo(CampaignRules.ByDay(rules.nightDark, 1)), "the sites share the night's dark matter, no more and no less");

            // The ore: all of it up at once, round the base, off the sites, and the goal points at none of it.
            var ore = new List<(V2Campaign.NodeKind kind, Vector3 top)>();
            campaign.NodesNear(V2Campaign.BaseCentre, 400f, ore);
            ore.RemoveAll(n => n.kind != V2Campaign.NodeKind.Ore);
            Assert.That(ore.Count, Is.EqualTo(rules.AfternoonOreNodes(1)), $"{where}: all of the day's ore is up from the start");
            Assert.That(campaign.NodesLeft(V2Campaign.NodeKind.Ore), Is.EqualTo(ore.Count), "and all of it can be mined");
            int within = ore.Count(n => Query.Flat(n.top - V2Campaign.BaseCentre).magnitude <= rules.OreReachOn(1) + .01f);
            Assert.That(within, Is.GreaterThanOrEqualTo(ore.Count - 1), $"{where}: the ore lies within the day's reach of the base (one node may have found no ground there)");
            foreach (var node in ore)
            {
                Assert.That(Query.Flat(node.top - V2Campaign.BaseCentre).magnitude, Is.GreaterThanOrEqualTo(rules.nodeBaseClearance - .01f), "no ore on the base's own ground");
                Assert.That(InsideASite(campaign, node.top, 0f), Is.False, $"{where}: no ore on a site ({node.top})");
            }
            // One node to each slice of the circle: no half of it is left empty.
            var bearings = ore.Select(n => Mathf.Atan2(n.top.z - V2Campaign.BaseCentre.z, n.top.x - V2Campaign.BaseCentre.x) * Mathf.Rad2Deg).OrderBy(a => a).ToList();
            float widest = 360f - (bearings[bearings.Count - 1] - bearings[0]);
            for (int i = 1; i < bearings.Count; i++) widest = Mathf.Max(widest, bearings[i] - bearings[i - 1]);
            Assert.That(widest, Is.LessThan(180f), $"{where}: every side of the base holds ore (the widest empty arc is {widest:0} degrees)");
            Assert.That(campaign.ObjectivePoint, Is.Null, "the afternoon's goal puts no marker on the ore");
            Assert.That(campaign.ObjectiveText, Does.Contain(ArenaText.Pair("矿石散在基地四周", "scattered round the base")), "the first afternoon says the ore lies scattered");
            Assert.That(campaign.ObjectiveText, Does.Not.Contain("矿脉").And.Not.Contain("ore trail"), "and names no ore trail: " + campaign.ObjectiveText);

            // Until a site is found, the first afternoon's goal points at where the portals stood.
            string sitesLine = ArenaText.Pair("上午传送门的位置还残留着能量", "Energy still lingers where the morning's portals stood");
            Assert.That(campaign.ObjectiveText, Does.Contain(sitesLine), "the first afternoon points at the portals' sites");

            // Standing at a site says from the first afternoon on what it holds: its portal's size, tonight's dark matter, the shadows
            // and the lamp key.
            campaign.DebugPlacePlayer(campaign.SitePosition(0));
            string amount = ArenaText.Pair($"（+{campaign.SiteDark(0)}）", $"(+{campaign.SiteDark(0)})");
            await Until(() => campaign.PromptText.Contains(amount), 3f, "the site's words: tonight's dark matter here");
            Assert.That(campaign.PromptText, Is.EqualTo(campaign.DebugSiteWords(0)), "the prompt is the site's words");
            Assert.That(campaign.PromptText, Does.Contain(ArenaText.Pair("传送门留下的能量残留", "Energy left by")), "it names the portal that left it");
            Assert.That(campaign.PromptText, Does.Contain(ArenaText.Pair("影子", "shadows")), "it names the shadows that will be near");
            Assert.That(campaign.PromptText, Does.Contain(ArenaKeys.LampKey), "and, with a lamp in hand and none set here, the lamp key");
            Assert.That(campaign.PromptText, Does.Not.Contain(ArenaText.Pair("灭灯", "put a lamp out")), "nothing puts a lamp out");
            Assert.That(campaign.ObjectiveText, Does.Not.Contain(sitesLine), "a site found, the goal no longer points at the sites");
            var byShare = Enumerable.Range(0, campaign.SiteCount).OrderByDescending(i => campaign.SiteShare(i)).ToArray();
            Assert.That(campaign.DebugSiteWords(byShare[0]), Does.StartWith(ArenaText.Pair("大传送门", "Energy left by a large portal")), "the biggest portal's site says it was large");
            Assert.That(campaign.DebugSiteWords(byShare[byShare.Length - 1]), Does.StartWith(ArenaText.Pair("小传送门", "Energy left by a small portal")), "the smallest portal's that it was small");

            // The first site found: the base system says what the residue is, then the hero says to set a lamp there while it is light.
            // The afternoon's own lines are cleared away rather than waited out.
            foreach (var line in new[] { V2Campaign.Line.P01, V2Campaign.Line.P02 })
                for (float until = Time.realtimeSinceStartup + 30f; campaign.LastSaid != line;)
                {
                    if (Time.realtimeSinceStartup > until) Assert.Fail($"{line} was never said (last said {campaign.LastSaid})");
                    campaign.Ui.ClearSubtitle();
                    await Awaitable.NextFrameAsync();
                }
            Assert.That(new[] { "P01", "P02" }.All(id => campaign.art.voices.Any(v => v.line == id && v.clip)), Is.True, "both lines have their recording");

            // Away from every site the prompt is gone; at the base door it names the sites still without a lamp.
            campaign.DebugPlacePlayer(campaign.DoorPoint + Vector3.back * 6f);
            await Until(() => !campaign.PromptText.Contains(amount), 3f, "away from the site its words go");
            campaign.DebugPlacePlayer(campaign.DoorPoint);
            string door = ArenaText.Pair($"还有 {campaign.SiteCount} 处能量残留没放矿灯", $"{campaign.SiteCount} sites of leftover energy still have no lamp");
            await Until(() => campaign.PromptText.Contains(door), 3f, "at the base door the sites still without a lamp are named");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task AfternoonBegins_WithThePlayersHpFullAgain()
        {
            var (game, campaign) = await StartStory();
            campaign.DebugBeginAfternoon(1);
            var player = game.player;
            player.ReceiveDamage(new DamageInfo { amount = player.maxHp * .6f, source = DamageSource.Hit, ignoreShield = true });
            Assume.That(player.IsAlive && player.Hp < player.maxHp - 1f, Is.True, "the player is hurt");

            campaign.DebugBeginAfternoon(2);

            Assert.That(player.Hp, Is.EqualTo(player.maxHp).Within(.01f), "the held morning's afternoon begins with full HP");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task Night_TheDarkMatterStandsAtTheSites_AndTheFirstNightTeachesTheLamp()
        {
            var (game, campaign) = await StartStory();
            var rules = campaign.rules;
            campaign.DebugBeginNight(1, Array.Empty<Vector3>(), Array.Empty<int>(), Array.Empty<EnemyKind>(), rules.dailyFreeLamps);
            Assume.That((campaign.Day, campaign.Stage), Is.EqualTo((1, CampaignStage.Night)), "day 1's night");
            game.player.ProtectFor(600f);
            string where = $"map seed {campaign.MapSeed}";

            // Every crystal stands at a site, and the sites hold the night's dark matter.
            Assert.That(campaign.SiteCount, Is.EqualTo(rules.PortalsOn(1)), $"{where}: the night has its sites");
            var near = new List<(V2Campaign.NodeKind kind, Vector3 top)>();
            int atSites = 0;
            for (int i = 0; i < campaign.SiteCount; i++)
            {
                Assert.That(campaign.SiteShown(i), Is.False, $"site {i}'s leftover energy has become crystals");
                campaign.NodesNear(campaign.SitePosition(i), 6.5f, near);
                int here = near.Count(n => n.kind == V2Campaign.NodeKind.Dark);
                Assert.That(here, Is.GreaterThan(0), $"{where}: site {i} holds dark matter");
                atSites += here;
            }
            Assert.That(atSites, Is.EqualTo(campaign.NodesLeft(V2Campaign.NodeKind.Dark)), $"{where}: all of the night's dark matter stands at the sites");

            // The first night's goal says where the dark matter formed and to set a lamp beside it.
            string lesson = ArenaText.Pair("它结在上午怪物出来的地方", "It has formed where the morning's monsters came out");
            string usual = ArenaText.Pair("在灯光里采集暗物质", "Mine dark matter in the lamplight");
            await Until(() => campaign.ObjectiveText.Contains(lesson), 3f, "the first night's goal says where the dark matter formed");
            Assert.That(campaign.ObjectiveText, Does.StartWith(usual), "under the night's usual goal");
            Assume.That(campaign.ObjectivePoint.HasValue, Is.True, "the goal's marker is on dark matter");
            Vector3 marked = campaign.ObjectivePoint.Value;
            Assert.That(InsideASite(campaign, marked, 4f), Is.True, "the marker is on a site's crystal");

            // A lamp beside it: the goal no longer says to set one.
            campaign.DebugPlaceLamp(marked + Vector3.right * 1.5f);
            await Until(() => !campaign.ObjectiveText.Contains(lesson), 3f, "with a lamp beside the dark matter the goal no longer says to set one");
            Assert.That(campaign.ObjectiveText, Does.Contain(usual), "the night's usual goal stays");
            Assert.That(campaign.SiteNightTaught, Is.False, "the lesson runs until a crystal is mined");

            // Mining the first crystal ends the lesson.
            int darkBefore = campaign.Dark;
            campaign.DebugPlacePlayer(marked + Vector3.forward * 1.1f);
            campaign.debugHoldE = true;
            try { await Until(() => campaign.SiteNightTaught, 8f, "the first crystal mined ends the lesson"); }
            finally { campaign.debugHoldE = false; }
            Assert.That(campaign.Dark, Is.GreaterThan(darkBefore), "its dark matter is in hand");
            await Awaitable.NextFrameAsync();
            Assert.That(campaign.ObjectiveText, Does.Not.Contain(lesson), "and the goal does not teach again");
        }

        [Test, LoadScene(Scene), Category("Integration"), Timeout(120000)]
        public async Task Lamps_FiveFreeEachAfternoon_ACraftedOneIsKept_AndOneSetByDayLightsAtNightfall()
        {
            var (game, campaign) = await StartStory();
            var rules = campaign.rules;
            Assume.That(rules.dailyFreeLamps, Is.EqualTo(5), "the rules give five free lamps a day");
            campaign.DebugBeginAfternoon(2);
            Assume.That((campaign.Day, campaign.Stage), Is.EqualTo((2, CampaignStage.Dusk)), "day 2's afternoon");
            game.player.ProtectFor(600f);
            Assert.That((campaign.LampStock, campaign.CraftedLamps), Is.EqualTo((5, 0)), "the afternoon begins with the five free lamps");

            // A crafted lamp costs the day's price and comes on top.
            Assume.That(campaign.LampsCraftable, Is.True, "the rocket can make lamps");
            int price = rules.LampCostOn(2);
            Assert.That(campaign.LampPrice.alloy, Is.EqualTo(price), "a lamp's price is the day's");
            Assert.That(price, Is.GreaterThan(rules.LampCostOn(1)), "and day 2's is above day 1's");
            campaign.DebugGrant(1000, 0, 0);
            int alloy = campaign.Alloy;
            Assert.That(campaign.TryCraftLamp() && campaign.TryCraftLamp(), Is.True, "two lamps are crafted");
            Assert.That((campaign.LampStock, campaign.CraftedLamps, campaign.Alloy), Is.EqualTo((7, 2, alloy - 2 * price)), "seven in hand, two of them crafted, paid for at the day's price");

            // The lamp key sets one down in the afternoon: a free one, and it stands dark.
            await SetDownLamps(campaign, 1);
            Assert.That((campaign.LampCount, campaign.LampStock, campaign.CraftedLamps), Is.EqualTo((1, 6, 2)), "one lamp stands, taken from the free ones");
            Assert.That(campaign.DebugLampLit(0), Is.False, "a lamp set down by day stands dark");
            Assert.That(campaign.LampsHeld, Is.EqualTo(7), "it still counts as one of tonight's lamps");

            // Into the night from the base: the lamp is still there, and lit.
            campaign.RequestBaseScreen(V2Campaign.BaseScreen.Rocket);
            Assume.That(campaign.BaseFromDusk, Is.True, "a base visit from the afternoon");
            for (int frame = 0; frame < 3; frame++) await Awaitable.NextFrameAsync();
            campaign.EnterNight();
            Assume.That(campaign.Stage, Is.EqualTo(CampaignStage.Night), "the night has begun");
            Assert.That(campaign.LampCount, Is.EqualTo(1), "the lamp set down by day stands into the night");
            Assert.That(campaign.DebugLampLit(0), Is.True, "and lights at nightfall");
            await SetDownLamps(campaign, 1);
            Assert.That((campaign.LampCount, campaign.DebugLampLit(1)), Is.EqualTo((2, true)), "a lamp set down at night gives light at once");
            Assert.That((campaign.LampStock, campaign.CraftedLamps), Is.EqualTo((5, 2)), "three free lamps and the two crafted are left in hand");

            // The next afternoon: the free ones are five again, the crafted ones are kept; the lamps set down are gone.
            campaign.DebugBeginAfternoon(3);
            Assert.That((campaign.LampStock, campaign.CraftedLamps, campaign.LampCount), Is.EqualTo((7, 2, 0)), "five free again, and the two crafted");
            await SetDownLamps(campaign, 6);
            Assert.That((campaign.LampStock, campaign.CraftedLamps), Is.EqualTo((1, 1)), "the free lamps go first: the one left is a crafted one");
            campaign.DebugBeginAfternoon(4);
            Assert.That((campaign.LampStock, campaign.CraftedLamps), Is.EqualTo((6, 1)), "five free again, and the crafted one that was left");
        }

        [Test]
        public void StorySave_KeepsTheCraftedLampsAndTheLessons_AndAnOlderSaveKeepsEveryLamp()
        {
            var save = new StorySave { lampStock = 7, craftedLamps = 2, siteHintSeen = true, siteNightTaught = true, dayLampSaid = true, oreScatterTaught = true, holeShardsSeen = true };
            var back = JsonUtility.FromJson<StorySave>(JsonUtility.ToJson(save));
            Assert.That((back.lampStock, back.craftedLamps), Is.EqualTo((7, 2)), "the lamps in hand and how many of them were crafted");
            Assert.That((back.siteHintSeen, back.siteNightTaught, back.dayLampSaid, back.oreScatterTaught), Is.EqualTo((true, true, true, true)), "what was taught once");
            Assert.That(back.holeShardsSeen, Is.True, "and that the black hole's shards were seen, so the side quest shows");

            var older = JsonUtility.FromJson<StorySave>("{\"lampStock\":4}");
            Assert.That((older.lampStock, older.craftedLamps), Is.EqualTo((4, -1)), "a save from before the two were told apart: -1, so every lamp it holds is kept");
            Assert.That((older.siteHintSeen, older.siteNightTaught, older.holeShardsSeen), Is.EqualTo((false, false, false)), "and nothing of the sites was taught yet, nor the shards seen");
        }

        // ───── Helpers ─────

        /// <summary>The point lies within a site's radius and margin more.</summary>
        static bool InsideASite(V2Campaign campaign, Vector3 point, float margin)
        {
            for (int i = 0; i < campaign.SiteCount; i++)
                if (Query.Flat(point - campaign.SitePosition(i)).magnitude <= campaign.SiteRadius(i) + margin) return true;
            return false;
        }

        /// <summary>Presses the lamp key until count more lamps stand.</summary>
        static async Task SetDownLamps(V2Campaign campaign, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int before = campaign.LampCount;
                float deadline = Time.realtimeSinceStartup + 5f;
                while (campaign.LampCount == before)
                {
                    if (Time.realtimeSinceStartup > deadline) Assert.Fail($"the lamp key set no lamp down (lamp {i + 1} of {count}, stage {campaign.Stage}, in hand {campaign.LampStock})");
                    campaign.debugPressF = true;
                    await Awaitable.NextFrameAsync();
                }
            }
            campaign.debugPressF = false;
        }

        static async Task<(GameManager, V2Campaign)> StartStory()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && GameManager.Instance.didStart && ArenaText.Ready && WorldMap.Active, 20f, "scene, localization and map initialize");
            var game = GameManager.Instance;
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!game.CampaignRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"StartCampaign timed out in {game.RunPhase}");
                game.ExecuteUiCommand(ArenaUiCommand.StartCampaign, -1);
                await Awaitable.NextFrameAsync();
            }
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 30f, "Day 0's walk begins");
            return (game, campaign);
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

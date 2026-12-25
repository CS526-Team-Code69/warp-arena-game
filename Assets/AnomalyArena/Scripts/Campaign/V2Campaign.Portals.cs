using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// The morning's portals and the sites they leave (from day 1; Day 0 has none and its tutorial night keeps its own cluster).
    /// Morning: the raid comes out of rules.PortalsOn(day) alien portals, each rules.portalDistanceMin to portalDistanceMax cells from
    /// the base in a slice of the circle of its own. A portal takes a share of the morning's monsters (CampaignRules.PortalShares: each
    /// rules.portalShareStep of the one before, in a shuffled order), and a bigger share is a wider portal. Where they open comes from
    /// the map's seed and the day, so a continued save and a morning played again find the same portals.
    /// Afternoon: each portal has closed into a site of leftover energy. Until one is found, the first afternoon's goal points at where
    /// the portals stood. Standing at one says in the goal panel (SiteWords) how big its portal was, how much dark matter forms there
    /// tonight and how many shadows will hunt there, which is what the day's lamps are spread by, and that a lamp can be set down there
    /// now. The first site found also has the base system say what the residue is and that a portal that let out more monsters leaves
    /// more, and the hero say to set a lamp there while it is light (TellSiteResidue).
    /// Night: the night's dark matter (rules.nightDark) crystallises at the sites by the same shares, a few nodes in a ring that one
    /// lamp lights; the night's alien energy rides on the nodes. The first such night the goal says where the dark matter stands and to
    /// set a lamp there (SiteLessonGoal), and the first crystal mined sums the rule up.
    /// The whitebox shows a portal as plain boxes (a pad, a tall beam, a ring of posts) and a site as the pad with four low blocks; the
    /// illustrated art as a pool of light with the effects the void's portal and the gravity well already have (V5Vfx.PortalTick,
    /// GravityWellTick) and a site with rising motes (PillarTick). Both draw the edge as a ring that breathes and send rings of light
    /// out from it.
    /// </summary>
    public sealed partial class V2Campaign
    {
        sealed class PortalSite
        {
            public Vector3 position;
            /// <summary>Its part of the morning's monsters and of the night's dark matter (the sites' shares add up to 1), and its radius.</summary>
            public float share, radius;
            /// <summary>Tonight's dark matter here, and the shadows that will hunt a player who stands here.</summary>
            public int dark, shadowsNear;
            public Transform view, beam; public LightWaveRing ring; public MeshRenderer disc;
            /// <summary>Its view is the open portal's (the morning) or the leftover energy's, and was built for the illustrated art or
            /// for the whitebox.</summary>
            public bool open, art;
            public float pulseAt, phase, beamWidth, beamHeight;
        }

        readonly List<PortalSite> sites = new();
        // The day the sites were planned for (0: none), and whether they stand open as portals (the morning) or have closed.
        int sitesDay;
        bool portalsOpen;
        // Said or taught once in a run, and kept by the story's save: a site was found in the afternoon, the first night at the sites
        // was played to its first crystal, a lamp set down by day said that it lights at nightfall, the first afternoon's ore was found.
        bool siteHintSeen, siteNightTaught, dayLampSaid, oreScatterTaught;

        // A portal's smallest radius as a share of rules.portalRadius; how far inside the map's edge a portal keeps and how far from
        // where the black hole stands (outside its pull, whether or not it still stands); the ring its crystals stand on round its
        // centre; how far beyond a site's edge the afternoon's ore and crates keep; and how near the player a site must be for its
        // effects to be drawn.
        const float PortalSmallest = .6f, PortalEdgeMargin = 8f, PortalHoleKeepOut = 20f, SiteCrystalRing = 2.6f, SiteKeepClear = 1.5f, SiteFxReach = 36f;
        // Room a birth point inside a portal keeps from walls: more than the widest raider's body (a Brute's, 1 cell).
        const float SpawnBodyRoom = 1.2f;
        // Tries for a portal's ground: the first PortalStrictTries ask for ground that takes its whole disc, the rest only for room
        // at its middle, so a portal is rarely left out on a map thick with rocks.
        const int PortalTries = 16, PortalStrictTries = 10;

        // ───── Where they stand ─────

        /// <summary>The portals of a day: rules.PortalsOn(day) of them, one to each slice of the circle round the base, on open ground
        /// clear of the base's light, the ship, the black hole and each other. A generator of its own, seeded from the map's seed and
        /// the day, gives the same portals for the same day of the same map. A portal that finds no ground is left out, and its share
        /// goes to the others.</summary>
        void PlanSites(int day)
        {
            ClearSites();
            sitesDay = day;
            int count = rules ? rules.PortalsOn(day) : 0;
            if (count <= 0) return;
            var rng = new System.Random(MapSeed * 31 + day * 7919 + 13);
            float[] shares = CampaignRules.PortalShares(count, rules.portalShareStep);
            // The shares go round the base in a shuffled order, so the biggest portal is not always on the same bearing.
            for (int i = count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (shares[i], shares[j]) = (shares[j], shares[i]);
            }
            float most = 0f, least = float.MaxValue;
            foreach (float share in shares) { most = Mathf.Max(most, share); least = Mathf.Min(least, share); }
            float turn = Unit(rng) * Mathf.PI * 2f, slice = Mathf.PI * 2f / count;
            float near = Mathf.Max(rules.portalDistanceMin, rules.baseLightRadius + 4f), far = Mathf.Max(near, rules.portalDistanceMax);
            for (int i = 0; i < count; i++)
            {
                float radius = rules.portalRadius * (most - least < 1e-4f ? 1f : Mathf.Lerp(PortalSmallest, 1f, Mathf.InverseLerp(least, most, shares[i])));
                for (int attempt = 0; attempt < PortalTries; attempt++)
                {
                    // The first tries keep to the middle of the slice; later ones may use most of it and a little more distance.
                    bool wide = attempt >= PortalTries / 2;
                    float a = turn + (i + .5f + (Unit(rng) - .5f) * (wide ? .8f : .4f)) * slice;
                    float distance = Mathf.Lerp(near, far, Unit(rng)) + (wide ? Unit(rng) * 6f : 0f);
                    float room = attempt < PortalStrictTries ? Mathf.Max(2f, radius) : 2f;
                    Vector3 at = FindOpen(BaseCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * distance, room, 6f);
                    if (!PortalSpotOk(at, radius, room)) continue;
                    sites.Add(new PortalSite { position = at, share = shares[i], radius = radius, phase = Unit(rng) * 6f });
                    break;
                }
            }
            float total = 0f;
            foreach (var site in sites) total += site.share;
            if (total > 0f) foreach (var site in sites) site.share /= total;
        }

        /// <summary>Ground a portal may open on: inside the map with room to its edge, walkable with room cells clear round its middle
        /// (its whole disc when room is its radius), no quicksand under its middle or its edge, outside the base's night light, clear of
        /// the ship and of where the black hole stands, and rules.portalSpacing from the others. Nothing here changes during a run, so a
        /// day's portals can be planned again and stand where they stood.</summary>
        bool PortalSpotOk(Vector3 at, float radius, float room)
        {
            Vector2 half = MapHalfSize;
            if (Mathf.Abs(at.x) > half.x - PortalEdgeMargin || Mathf.Abs(at.z) > half.y - PortalEdgeMargin) return false;
            var map = WorldMap.Active;
            if (map && (!map.IsWalkable(at, room) || Quicksand.SpeedFactor(at) < .99f)) return false;
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                if (Quicksand.SpeedFactor(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius) < .99f) return false;
            }
            if (Query.Flat(at - BaseCentre).magnitude < rules.baseLightRadius + 4f + radius) return false;
            if (ShipGap(at) < radius + 6f) return false;
            if (trailTarget is Vector3 hole && Query.Flat(at - hole).magnitude < PortalHoleKeepOut + radius) return false;
            foreach (var other in sites) if (Query.Flat(other.position - at).magnitude < rules.portalSpacing) return false;
            return true;
        }

        // ───── The morning: open portals ─────

        /// <summary>A new day's morning (StartNextWave): the day's portals open, and the raid is born in them (PortalSpawnPoint).</summary>
        void OpenPortals()
        {
            PlanSites(Day);
            portalsOpen = sites.Count > 0;
            foreach (var site in sites)
            {
                BuildSiteView(site, true);
                Fx.Ring(site.position, site.radius * 2.2f, SiteColour(), .7f);
            }
        }

        /// <summary>Where the next of the morning's monsters is born while the portals stand open, or null without one: a portal picked
        /// by its share, then a point inside it with room for the widest raider (SpawnBodyRoom), so the wave need not move the birth
        /// out of the portal to find ground. The point keeps SpawnPlayerClearance from the player when the portal has such a point; a
        /// player who stands in a portal still has its monsters born beside them, at the far side.</summary>
        Vector3? PortalSpawnPoint()
        {
            if (!portalsOpen || sites.Count == 0) return null;
            var site = SiteByShare(Random.value);
            var map = WorldMap.Active;
            Vector3 player = gm && gm.player ? Query.Flat(gm.player.Position) : new Vector3(float.MaxValue, 0f, float.MaxValue);
            Vector3 best = site.position;
            float bestDistance = -1f;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * Mathf.Max(.5f, site.radius - .6f);
                Vector3 p = site.position + new Vector3(offset.x, 0f, offset.y);
                if (map && !map.IsWalkable(p, SpawnBodyRoom)) continue;
                float distance = Query.Flat(p - player).magnitude;
                if (distance >= SpawnPlayerClearance) return p;
                if (distance > bestDistance) { bestDistance = distance; best = p; }
            }
            return best;
        }

        /// <summary>The site a roll of 0 to 1 falls on, each as wide as its share.</summary>
        PortalSite SiteByShare(float roll)
        {
            float sum = 0f;
            foreach (var site in sites)
            {
                sum += site.share;
                if (roll < sum) return site;
            }
            return sites[sites.Count - 1];
        }

        // ───── The afternoon: sites of leftover energy ─────

        /// <summary>The afternoon or the night begins: the portals have closed, and each site has its part of tonight's dark matter
        /// (rules.nightDark by the sites' shares). A day whose morning was not played here (a continued save, a check that begins in
        /// the afternoon) plans the same portals first.</summary>
        void SettleSites()
        {
            if (Day < 1) { ClearSites(); return; }
            if (sitesDay != Day) PlanSites(Day);
            portalsOpen = false;
            var shares = new float[sites.Count];
            for (int i = 0; i < sites.Count; i++) shares[i] = sites[i].share;
            int[] dark = CampaignRules.SplitByShare(CampaignRules.ByDay(rules.nightDark, Day), shares);
            for (int i = 0; i < sites.Count; i++) sites[i].dark = dark[i];
        }

        /// <summary>BeginDusk: every site shows as leftover energy.</summary>
        void ShowSitesAsResidue()
        {
            foreach (var site in sites) BuildSiteView(site, false);
        }

        /// <summary>How many of tonight's planned shadows will hunt a player who stands at each site: those that rise within
        /// rules.shadowTerritory of it (V2Campaign.Shadows.cs shadowPlan).</summary>
        void NoteSiteShadows()
        {
            float reach = rules.shadowTerritory;
            foreach (var site in sites)
            {
                site.shadowsNear = 0;
                foreach (var planned in shadowPlan)
                    if (Query.Flat(planned.at - site.position).sqrMagnitude <= reach * reach) site.shadowsNear++;
            }
        }

        /// <summary>The site whose centre is within rules.siteNoteReach of a point (the nearest of them), or null.</summary>
        PortalSite SiteNear(Vector3 at)
        {
            PortalSite best = null;
            float nearest = rules.siteNoteReach;
            foreach (var site in sites)
            {
                float distance = Query.Flat(site.position - at).magnitude;
                if (distance <= nearest) { nearest = distance; best = site; }
            }
            return best;
        }

        /// <summary>TickDusk, once the ore's prompt had its turn: standing at a site, the goal panel's prompt says what the site is.
        /// The first site found also answers with a ring of light and a sound.</summary>
        void TickSitePrompt()
        {
            if (prompt.Length > 0 || sites.Count == 0) return;
            var p = gm.player;
            if (!p || !p.IsAlive) return;
            var site = SiteNear(p.Position);
            if (site == null) return;
            if (!siteHintSeen)
            {
                siteHintSeen = true;
                Fx.Ring(site.position, site.radius * 1.8f, SiteAccent(), .7f);
                V3WorldAudio.Instance?.Play(ArenaWorldCue.PickupEnergy, site.position, .7f, .7f);
                StartCoroutine(TellSiteResidue(Day));
                AfternoonObjective(); // the first afternoon's sentence about the sites has done its work
            }
            prompt = SiteWords(site);
        }

        // How long the first site's line waits at most for the subtitle on screen to end before it is said over it, in seconds. From
        // then until the two lines are said, the lines waiting their turn (SayingWhenQuiet) are held back (linesHeldUntil).
        const float SiteLineJump = 3f;
        float linesHeldUntil;

        /// <summary>The first site found, ahead of the afternoon's other lines (the one on screen has SiteLineJump to end): the base system says what the
        /// residue is, that it crystallises into dark matter after dark and that a portal that let out more monsters leaves more (P01);
        /// with a lamp in hand the hero then says to set one down here while it is light (P02), only while the player still stands at a
        /// site with no lamp (PlayerAtUnlitSite). Nothing is said once the afternoon is over.</summary>
        IEnumerator TellSiteResidue(int day)
        {
            float giveUp = Time.realtimeSinceStartup + SiteLineJump;
            linesHeldUntil = giveUp + SpeakingSeconds(Line.P01) + SpeakingSeconds(Line.P02) + 2f;
            do yield return null;
            while (ui && ui.SubtitleShowing && Time.realtimeSinceStartup < giveUp);
            if (!Running || Day != day || Stage != CampaignStage.Dusk)
            {
                linesHeldUntil = 0f;
                yield break;
            }
            Say(Line.P01);
            float said = Time.realtimeSinceStartup + SpeakingSeconds(Line.P01);
            do yield return null;
            while (ui && ui.SubtitleShowing && Time.realtimeSinceStartup < said);
            bool answer = Running && Day == day && Stage == CampaignStage.Dusk && lampStock > 0 && PlayerAtUnlitSite();
            if (answer) Say(Line.P02);
            linesHeldUntil = answer ? Time.realtimeSinceStartup + SpeakingSeconds(Line.P02) : 0f;
        }

        /// <summary>The player stands within rules.siteNoteReach of a site that has no lamp yet.</summary>
        bool PlayerAtUnlitSite()
        {
            var p = gm ? gm.player : null;
            var site = p && p.IsAlive ? SiteNear(p.Position) : null;
            return site != null && !SiteHasLamp(site);
        }

        /// <summary>What a site says in the afternoon, from the first afternoon on: the size of the portal that left it (SiteSizeRank),
        /// tonight's dark matter here, the shadows that will hunt here, and either that a lamp stands here or, with one in hand, that one
        /// can be set down now and lights at nightfall.</summary>
        string SiteWords(PortalSite site)
        {
            int size = SiteSizeRank(site);
            string zhSize = size switch { 0 => "大", 1 => "中", 2 => "小", _ => "" };
            string enSize = size switch { 0 => "a large portal", 1 => "a medium portal", 2 => "a small portal", _ => "a portal" };
            string words = ArenaText.Pair($"{zhSize}传送门留下的能量残留：今晚这里会结出暗物质（+{site.dark}）", $"Energy left by {enSize}: dark matter (+{site.dark}) will form here tonight");
            words += site.shadowsNear <= 0 ? ArenaText.Pair("，附近没有影子。", ", with no shadows near.")
                : ArenaText.Pair($"，附近会有 {site.shadowsNear} 只影子。", site.shadowsNear == 1 ? ", with 1 shadow near." : $", with {site.shadowsNear} shadows near.");
            if (SiteHasLamp(site)) words += ArenaText.Pair("这里已经放了矿灯。", " A lamp stands here.");
            else if (lampStock > 0)
                words += ArenaText.Pair($"按 {ArenaKeys.LampKey} 现在就能放矿灯，天黑后它自己亮。", $" Press {ArenaKeys.LampKey} to set a lamp now; it lights at nightfall.");
            return words;
        }

        /// <summary>How big a site's portal was among the day's, by its share: 0 large (the biggest third), 2 small (the smallest third),
        /// 1 between; of two, the larger and the smaller. -1 when the day has one site or all are alike.</summary>
        int SiteSizeRank(PortalSite site)
        {
            int count = sites.Count;
            if (count < 2) return -1;
            float most = 0f, least = float.MaxValue;
            foreach (var other in sites) { most = Mathf.Max(most, other.share); least = Mathf.Min(least, other.share); }
            if (most - least < 1e-4f) return -1;
            int bigger = 0;
            foreach (var other in sites) if (other != site && other.share > site.share + 1e-5f) bigger++;
            int third = Mathf.Max(1, count / 3);
            return bigger < third ? 0 : bigger >= count - third ? 2 : 1;
        }

        /// <summary>How near a site's centre a lamp has to stand for its light to reach every crystal.</summary>
        float SiteLampReach => Mathf.Max(0f, LampRadius - SiteCrystalRing);

        // A lamp put at a site's middle stands this far from its centre, toward the player and inside the ring of crystals.
        const float SiteLampGap = .8f;

        /// <summary>Where a lamp set down by day goes, for a player who asked for it at at. The words that offer a lamp for a site show
        /// from rules.siteNoteReach out, farther than its light would reach the crystals, and a lamp cannot be taken back: one that would
        /// miss some of them goes to the middle of the site instead. A site that has its lamp, and any other ground, takes it at at.</summary>
        Vector3 SiteLampSpot(Vector3 player, Vector3 at)
        {
            var site = SiteNear(player);
            if (site == null || SiteHasLamp(site) || Query.Flat(at - site.position).magnitude <= SiteLampReach) return at;
            Vector3 middle = Query.Flat(site.position) + Vector3.ClampMagnitude(Query.Flat(player - site.position), SiteLampGap);
            var map = WorldMap.Active;
            return map && (map.IsWall(middle, .4f) || !map.Contains(middle, .5f)) ? at : middle;
        }

        /// <summary>A lamp stands where its light reaches the site's crystals.</summary>
        bool SiteHasLamp(PortalSite site)
        {
            float reach = SiteLampReach;
            foreach (var lamp in lamps)
                if (Query.Flat(lamp.position - site.position).sqrMagnitude <= reach * reach) return true;
            return false;
        }

        // ───── The night: dark matter at the sites ─────

        /// <summary>Nightfall: tonight's dark matter crystallises at the sites, each site's part in rules.SiteNodes nodes on a ring
        /// round its centre that one lamp set there lights, and the night's alien energy (rules.nightEnergy) rides on the nodes, shared
        /// evenly. The sites' views go as their crystals come. Returns the sites' centres for the night's ore (SpawnNightOre). A night
        /// with no site (no portal stood that morning) lays the clusters of before (SpawnDarkClusters).</summary>
        List<Vector3> CrystalliseSites()
        {
            if (Day <= 0) return new List<Vector3>();
            if (sites.Count == 0) return SpawnDarkClusters();
            var centres = new List<Vector3>();
            var tonight = new List<Node>();
            var map = WorldMap.Active;
            foreach (var site in sites)
            {
                DropSiteView(site);
                if (site.dark <= 0) continue;
                int count = rules.SiteNodes(site.share, sites.Count, site.dark);
                int[] amounts = CampaignRules.Split(site.dark, count);
                float turn = Random.value * Mathf.PI * 2f;
                for (int n = 0; n < count; n++)
                {
                    if (amounts[n] <= 0) continue;
                    float a = turn + n * Mathf.PI * 2f / count + Random.Range(-.1f, .1f);
                    Vector3 at = FindOpen(site.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * SiteCrystalRing, .8f, 3f);
                    if (map && !map.IsWalkable(at, .8f)) at = site.position;
                    tonight.Add(AddNode(NodeKind.Dark, at, amounts[n]));
                }
                centres.Add(site.position);
                Fx.Ring(site.position, site.radius * 1.4f, SiteAccent(), .8f);
            }
            int[] energyShares = CampaignRules.Split(rules.NightEnergy(Day), tonight.Count);
            for (int i = 0; i < tonight.Count; i++) tonight[i].energy = energyShares[i];
            return centres;
        }

        /// <summary>The first night at the sites runs until its first crystal is mined: the night's goal says where the dark matter
        /// stands and what to do there.</summary>
        bool SiteLessonRuns => Day >= 1 && !siteNightTaught && sites.Count > 0;

        /// <summary>The night's goal during the first night at the sites, while the dark matter it points at stands unlit: the night's
        /// usual goal, and under it where the dark matter formed and that a lamp goes beside it.</summary>
        static string SiteLessonGoal() => ArenaText.Pair(
            "在灯光里采集暗物质。它结在上午怪物出来的地方：到那里以后，在旁边放一盏矿灯。",
            "Mine dark matter in the lamplight. It has formed where the morning's monsters came out: go there and set a lamp beside it.");

        /// <summary>CompleteMining: the first afternoon's sentence about the scattered ore has done its work once a node of it is
        /// mined, and the first night's lesson ends with its first crystal, which sums the rule up.</summary>
        void NoteMinedForTeaching(NodeKind kind)
        {
            if (Day < 1) return;
            if (kind == NodeKind.Ore && Stage == CampaignStage.Dusk) oreScatterTaught = true;
            if (kind != NodeKind.Dark || Stage != CampaignStage.Night || !SiteLessonRuns) return;
            siteNightTaught = true;
            ui.Flash(ArenaText.Pair("上午每座传送门的位置，夜里都会结出暗物质：传送门越大，结得越多；上午死在它附近的怪物越多，夜里那里的影子越多。",
                "Dark matter forms each night where a morning portal stood: the bigger the portal, the more it leaves; the more monsters died near it, the more shadows wait there."), 7f);
        }

        // ───── What they look like ─────

        /// <summary>The colour of a portal and of the energy it leaves (alien energy's; a closed site draws it fainter), and the colour
        /// of what that energy is turning into (dark matter's): a closed site's blocks, motes and sparks. The whitebox takes its own
        /// table's colours.</summary>
        static Color SiteColour() => Art.Enabled ? ResourceColours.Energy : Whitebox.Colour("energy");
        static Color SiteAccent() => Art.Enabled ? ResourceColours.Dark : Whitebox.Colour("dark");

        static Color Faded(Color colour, float alpha) => new(colour.r, colour.g, colour.b, alpha);

        void BuildSiteView(PortalSite site, bool open)
        {
            DropSiteView(site);
            site.open = open;
            site.art = V5Vfx.On;
            var root = new GameObject(open ? "AlienPortal" : "EnergySite").transform;
            root.SetParent(worldRoot, false);
            root.position = site.position;
            site.view = root;
            float r = site.radius;
            Color colour = SiteColour();
            if (site.art)
                // The illustrated art: a pool of light on the ground. The swirl, the sparks and the motes over it are drawn each frame
                // (TickSiteViews).
                site.disc = V5Vfx.I.MakeFlatDisc(open ? "PortalPool" : "SitePool", "glow", root);
            else
            {
                // The whitebox, in plain boxes: a dark pad of two squares, and on it a tall beam inside a ring of posts while the
                // portal is open, or four low blocks in dark matter's colour once it has closed.
                Color pad = Color.Lerp(colour, Color.black, .7f);
                Box(root, "Pad", new Vector3(0f, .03f, 0f), new Vector3(r * 1.35f, .06f, r * 1.35f), pad);
                Box(root, "PadTurned", new Vector3(0f, .04f, 0f), new Vector3(r * 1.35f, .06f, r * 1.35f), pad).transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                if (open)
                {
                    site.beamWidth = r * .32f;
                    site.beamHeight = 5f + r;
                    var beam = Box(root, "Beam", new Vector3(0f, site.beamHeight * .5f, 0f), new Vector3(site.beamWidth, site.beamHeight, site.beamWidth), colour);
                    beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    site.beam = beam.transform;
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        Box(root, "Post", new Vector3(Mathf.Cos(a) * r, .9f, Mathf.Sin(a) * r), new Vector3(.45f, 1.8f, .45f), Color.Lerp(colour, Color.black, .35f));
                    }
                }
                else
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i + .5f) * Mathf.PI * .5f;
                        var block = Box(root, "Block", new Vector3(Mathf.Cos(a) * r * .55f, .3f, Mathf.Sin(a) * r * .55f), new Vector3(.6f, .6f, .6f), SiteAccent());
                        block.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
            }
            site.ring = LightWaveRing.Create(root, "SiteEdge");
            site.ring.sparkleRate = 0f;
            DrawSite(site, 1f);
        }

        /// <summary>The site's edge ring, its pool of light and its beam at this breath (1 at rest): the energy is seen to swell and
        /// sink.</summary>
        void DrawSite(PortalSite site, float breath)
        {
            float r = site.radius;
            Color colour = SiteColour();
            if (site.ring) site.ring.Draw(site.position, r * breath, site.open ? .5f : .32f, Faded(colour, site.open ? .95f : .7f), site.open ? 1.25f : .9f);
            if (site.disc) V5Vfx.PlaceDisc(site.disc, site.position, r * (site.open ? 1.9f : 1.4f) * breath, .06f, 0f, Faded(colour, site.open ? .6f : .42f));
            if (site.beam)
            {
                float width = site.beamWidth * (1f + (breath - 1f) * 4f);
                site.beam.localScale = new Vector3(width, site.beamHeight, width);
            }
        }

        /// <summary>Every frame of a run out on the map (Update): the sites near the player breathe and send out rings of light, an
        /// open portal fast and bright with sparks, a closed site slowly and faintly. A view built for the other look (the art was
        /// switched) is built again.</summary>
        void TickSiteViews()
        {
            if (sites.Count == 0) return;
            Vector3 eye = gm && gm.player ? Query.Flat(gm.player.Position) : BaseCentre;
            bool art = V5Vfx.On;
            foreach (var site in sites)
            {
                if (!site.view) continue;
                if (site.art != art) BuildSiteView(site, site.open);
                if (Query.Flat(site.position - eye).sqrMagnitude > SiteFxReach * SiteFxReach) continue;
                float t = Time.time + site.phase;
                DrawSite(site, 1f + (site.open ? .07f : .04f) * Mathf.Sin(t * (site.open ? 3.1f : 1.3f)));
                if (art)
                {
                    // The void portal's light and the gravity well's swirl make the open portal; a closed site only lets motes rise.
                    if (site.open) { V5Vfx.I.PortalTick(site.position, site.radius); V5Vfx.I.GravityWellTick(site.position, site.radius); }
                    else V5Vfx.I.PillarTick(site.position, site.radius * .7f);
                }
                if (Time.time < site.pulseAt) continue;
                Color colour = SiteColour();
                if (site.open)
                {
                    site.pulseAt = Time.time + Random.Range(.8f, 1.3f);
                    Fx.Ring(site.position, site.radius * 1.7f, Faded(colour, .8f), .55f);
                    Fx.Burst(site.position + Vector3.up * .6f, Vector3.zero, colour, 6, 5f, 360f, .3f);
                }
                else
                {
                    site.pulseAt = Time.time + Random.Range(1.4f, 2f);
                    Fx.Ring(site.position, site.radius * 1.1f, Faded(colour, .55f), .7f);
                    Vector2 offset = Random.insideUnitCircle * site.radius * .7f;
                    Fx.Pop(site.position + new Vector3(offset.x, Random.Range(.4f, 1.4f), offset.y), SiteAccent(), .6f);
                }
            }
        }

        /// <summary>UpdateDarkness: a site shows through the afternoon's fading light as a soft glow that swells and sinks.</summary>
        void AddSiteLights(Vector3 eye)
        {
            foreach (var site in sites)
            {
                if (!site.view || Query.Flat(site.position - eye).sqrMagnitude > DarknessLightReach * DarknessLightReach) continue;
                darkness.AddLight(site.position, site.radius * .9f, .32f + .12f * Mathf.Sin((Time.unscaledTime + site.phase) * 1.4f));
            }
        }

        void DropSiteView(PortalSite site)
        {
            if (site.view) Destroy(site.view.gameObject);
            site.view = null; site.beam = null; site.ring = null; site.disc = null;
        }

        /// <summary>The sites go with the night's things (ClearNight: at dawn, at the ignition, when a run ends or starts anew) and
        /// before a new day's are planned.</summary>
        void ClearSites()
        {
            foreach (var site in sites) DropSiteView(site);
            sites.Clear();
            sitesDay = 0;
            portalsOpen = false;
        }

        // ───── For automated checks ─────

        /// <summary>The morning's portals, or the sites they left (afternoon and night): how many there are and whether they stand open.</summary>
        public int SiteCount => sites.Count;
        public bool PortalsOpen => portalsOpen;
        /// <summary>Site index's centre, its radius, its share (of the morning's monsters and the night's dark matter), tonight's dark
        /// matter there and the shadows planned to hunt there.</summary>
        public Vector3 SitePosition(int index) => sites[index].position;
        public float SiteRadius(int index) => sites[index].radius;
        public float SiteShare(int index) => sites[index].share;
        public int SiteDark(int index) => sites[index].dark;
        public int SiteShadows(int index) => sites[index].shadowsNear;
        /// <summary>Site index shows its view (the open portal's or the leftover energy's; none once its crystals stand).</summary>
        public bool SiteShown(int index) => sites[index].view;
        /// <summary>What site index says in the afternoon (SiteWords).</summary>
        public string DebugSiteWords(int index) => SiteWords(sites[index]);
        /// <summary>The first night at the sites has been played to its first crystal; checks may set it.</summary>
        public bool SiteNightTaught { get => siteNightTaught; set => siteNightTaught = value; }
        /// <summary>Lamps in hand that the player crafted (kept from day to day; the rest are the day's free ones).</summary>
        public int CraftedLamps => craftedLamps;
        /// <summary>Lamp index gives light (false for one set down by day until nightfall, and when there is no such lamp).</summary>
        public bool DebugLampLit(int index) => index >= 0 && index < lamps.Count && lamps[index].lit;
        /// <summary>A point the next of the morning's monsters would be born at (PortalSpawnPoint), or null while no portal is open.</summary>
        public Vector3? DebugPortalSpawnPoint() => PortalSpawnPoint();
        /// <summary>The morning's portals of a day open at once, as StartNextWave opens them, without a wave.</summary>
        public void DebugOpenPortals(int day)
        {
            if (!Running) return;
            Day = day;
            OpenPortals();
        }
    }
}

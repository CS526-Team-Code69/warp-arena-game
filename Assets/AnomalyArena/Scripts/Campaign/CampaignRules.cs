using System;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>One value per enemy tier: melee swarm and mini Splitters, ordinary specials, elites (affixed specials).</summary>
    [Serializable]
    public struct TierValues
    {
        public float fodder, special, elite;
        public TierValues(float fodder, float special, float elite) { this.fodder = fodder; this.special = special; this.elite = elite; }
        public float For(CampaignDropTier tier) => tier switch { CampaignDropTier.Elite => elite, CampaignDropTier.Special => special, _ => fodder };
    }

    public enum CampaignDropTier { Fodder, Special, Elite }

    /// <summary>A price in the three V2 currencies.</summary>
    [Serializable]
    public struct CampaignCost
    {
        [Min(0)] public int alloy, energy, dark;
        public CampaignCost(int alloy, int energy = 0, int dark = 0) { this.alloy = alloy; this.energy = energy; this.dark = dark; }
        public bool IsFree => alloy <= 0 && energy <= 0 && dark <= 0;
    }

    /// <summary>
    /// Numbers of the V2 day campaign: waves become days with a day and a night, a base with HP, a workshop and a ship of three parts
    /// (CampaignRules.Rooms.cs), three currencies, shadow monsters at night. The older defaults came from
    /// work/v2-campaign-1106/economy/ledger.py; change a price or a drop here and rerun the number ledger with the same value.
    /// </summary>
    [CreateAssetMenu(menuName = "Anomaly Arena/Campaign/Rules")]
    public sealed partial class CampaignRules : ScriptableObject
    {
        [Header("Days")]
        [Min(1), Tooltip("Days before the ignition is forced: 7 since 2026-11-06, one wave a day. Day d fights wave d x waveStride of the table, so day 7 is wave 14 and the 15th (the Tyrant) comes after the failed ignition.")]
        public int days = 7;
        [Min(1), Tooltip("Waves of the wave table fought each day, back to back with a short lull between them (1 since 2026-11-06).")]
        public int wavesPerDay = 1;
        [Min(1), Tooltip("Waves of the table one day steps over: 2 since 2026-11-06, so the 7 days fight waves 2, 4 ... 14 and the difficulty meets the Tyrant.")]
        public int waveStride = 2;
        [Min(0f), Tooltip("Seconds between the waves of one day.")] public float lullSeconds = 4f;
        [Min(0f), Tooltip("The afternoon (dusk) after the day's last wave: rest and mining time, the day's ore shows, no shadows yet. The light fades over this many seconds; without openEndedEvenings the afternoon also ends then and the night begins.")]
        public float duskSeconds = 15f;
        [Min(5f), Tooltip("Seconds of night on day 1; the night is longer by nightSecondsPerDay each day. Only without openEndedEvenings: with it the night lasts until the player waits for dawn at the base.")] public float nightSeconds = 35f;
        [Min(0f)] public float nightSecondsPerDay = 1f;
        [Min(5f), Tooltip("The Day 0 tutorial night. With openEndedEvenings it has no end of its own: after this many seconds its goal points back to the base door, where waiting for dawn starts day 1.")] public float tutorialNightSeconds = 55f;
        [Min(0), Tooltip("Free air drops (armory rounds) per dawn: 0 since 2026-11-06. Every upgrade is bought in its room as the V2 doc places it and takes effect at once.")]
        public int armoryRoundsPerDawn = 0;

        [Header("Kill drops: alien energy (star matter); since 2026-11-06 no alloy")]
        [Tooltip("Chance a kill drops alien energy, per enemy tier (0 = never). Since 2026-11-06 kills drop nothing else: alloy and dark matter are only mined.")] public TierValues energyChance = new(.05f, .30f, 1f);
        [Tooltip("Alien energy in one drop, per enemy tier; grows by energyGrowthPerDay a day.")] public TierValues energyAmount = new(1f, 2f, 2f);
        [Min(0f)] public float energyGrowthPerDay = .06f;
        [Tooltip("Chance a kill drops an alloy shard, per enemy tier. 0 since 2026-11-06 (big map): all alloy is mined.")] public TierValues alloyChance = new(0f, 0f, 0f);
        [Tooltip("Alloy in one shard, per enemy tier; grows by alloyGrowthPerDay a day. Not read since 2026-11-06: kills drop no alloy.")] public TierValues alloyAmount = new(1f, 1f, 2f);
        [Min(0f)] public float alloyGrowthPerDay = .10f;
        [Min(.5f), Tooltip("Cells within which a dropped shard flies to the player.")] public float pickupMagnet = 3.5f;

        [Header("Mining (afternoon and night)")]
        [Min(0), Tooltip("Alloy ore nodes that surface in the afternoon of day 1; one more each later day. Since 2026-11-06 (big map, no clock) every node can be mined, so the nodes are the day's alloy ceiling.")] public int oreNodes = 4;
        [Min(1), Tooltip("Alloy from one ore node: oreYield on days 1-2, + oreYieldStep every oreYieldStepDays days.")] public int oreYield = 3;
        [Min(0)] public int oreYieldStep = 1;
        [Min(1)] public int oreYieldStepDays = 2;
        [Min(0), Tooltip("Only while no portal opens in the morning (dayPortals empty): dark matter clusters that surface each night, at most one per region. Since 2026-11-06 (big map, no clock) every cluster can be mined, so they are the night's dark matter ceiling.")] public int darkClusters = 2;
        [Min(1), Tooltip("Dark matter nodes in one cluster (4 since 2026-11-06, up from 3); the Day 0 night's cluster has as many.")] public int nodesPerCluster = 4;
        [Min(1), Tooltip("Dark matter from one node.")] public int darkPerNode = 1;
        [Min(0f), Tooltip("Seconds of holding E to mine a node.")] public float mineSeconds = 1.1f;
        [Min(.5f), Tooltip("Cells from a node within which E mines it.")] public float mineRange = 1.9f;
        [Min(0f), Tooltip("No node surfaces closer than this to the base centre.")] public float nodeBaseClearance = 16f;

        [Header("Night: light and darkness")]
        [Range(0f, 1f), Tooltip("Darkness outside every light at night (1 = black).")] public float nightDarkness = .9f;
        [Range(0f, 1f), Tooltip("Extra darkness in a region full of shadows; danger shows as darkness and sound, no marks on the ground.")]
        public float crowdedDarkness = .08f;
        [Range(0f, 1f), Tooltip("Darkness at the end of dusk.")] public float duskDarkness = .55f;
        [Range(0f, 1f), Tooltip("With open-ended evenings, how far the afternoon's light turns toward dusk's end (0 = full daylight, 1 = duskDarkness and the evening light): the afternoon is a rest and mining time in daylight, and the dark comes when the player goes into the night.")]
        public float afternoonLight = .25f;
        [Min(1f), Tooltip("Radius of a placed mining lamp, in cells.")] public float lampRadius = 6.5f;
        [Min(1f), Tooltip("Radius of the base's light at night, in cells: its floodlights light this circle; shadows keep out of it, and one caught inside burns (shadowLightSeconds) until it is out.")] public float baseLightRadius = 15f;
        [Min(0f), Tooltip("The player's own faint glow: shows the feet, neither scares nor burns shadows, does not allow mining.")] public float playerGlowRadius = 2.4f;
        [Min(0), Tooltip("Mining lamps in the base's store for the tutorial night (day 0). From day 1 on the base hands out dailyFreeLamps each afternoon and more are crafted (LampCostOn).")] public int freeLampsPerNight = 3;
        [Min(0), Tooltip("Free mining lamps the player holds at the start of each afternoon from day 1 on: the base makes the free ones up to this number again, so a free lamp left unused is not kept for the next day. Lamps the player crafted come on top and are kept until used. 0: every lamp is crafted.")] public int dailyFreeLamps = 5;
        [Min(1f), Tooltip("How long a lamp lasts once a crowd of shadows has gone into its light: this many seconds against two of them, less against more. The light burns the crowd meanwhile (shadowLightSeconds), so only a crowd that wears the lamp out first puts it out.")] public float lampHp = 4f;

        [Header("Night: shadow monsters")]
        [Tooltip("Columns and rows of regions the map is cut into for the kills-to-shadows rule.")] public Vector2Int regions = new(6, 4);
        [Min(1f), Tooltip("Day kills in a region per shadow those kills raise there at night; each is the dark double of a monster killed there.")] public float killsPerShadow = 4f;
        [Min(1), Tooltip("Shadows that make a crowd: that many at one lamp go into its light together and wear it down while it burns them, and a region holding that many sounds and looks its darkest.")] public int overrunShadows = 5;
        [Min(1), Tooltip("Most shadows the kills raise in one region.")] public int maxShadowsPerRegion = 8;
        [Min(1), Tooltip("Most shadows on the whole map.")] public int maxShadows = 72;
        [Min(0f), Tooltip("Shadows every region holds at night whatever was killed there, so the whole map has them.")] public float ambientShadows = 1f;
        [Min(0f), Tooltip("More of those for each day after the first (the sum is rounded). 0: the neighbouring regions' shadows alone must not make a crowd at a lamp, or no place is safe to mine.")] public float ambientShadowsPerDay = 0f;
        [Min(0), Tooltip("Shadows on the tutorial night (Day 0): they hunt wherever the player goes, a little slower than a walk.")] public int tutorialShadows = 4;
        [Range(0f, 1f), Tooltip("A tutorial night shadow's touch as a share of a normal one (shadowHitShare): it hurts, so the first night shows what a touch does, but only a little.")] public float tutorialShadowHitScale = .33f;
        [Min(0f), Tooltip("A shadow's speed while it only roams.")] public float shadowSpeed = 3.4f;
        [Range(.1f, 1f), Tooltip("A hunting shadow's speed as a share of the player's walking speed. At most 1: no shadow moves faster than the player walks, so a walk takes the player away from a hunt and dark matter can be mined while the shadows are still coming.")] public float shadowChaseFactor = .9f;
        [Min(0f), Tooltip("Cells within which a shadow notices the player and comes: to the edge of the light the player stands in, or all the way in the dark.")] public float shadowSense = 26f;
        [Min(1f), Tooltip("Cells from the place a shadow rose at within which it hunts: a player farther from that place is left alone, and a shadow on the hunt turns back. It keeps the danger in and beside the regions where the kills fell, so the regions far from them can still be mined.")] public float shadowTerritory = 16f;
        [Min(0f), Tooltip("Cells past a lamp's edge within which a shadow counts toward the crowd at that lamp.")] public float lampGatherBand = 3.5f;
        [Min(0f), Tooltip("Seconds a crowd of shadows (overrunShadows) shows itself at a lamp's edge before it rushes into the light: meanwhile the lamp's ring is violet and the lamp flickers hard.")]
        public float lampCrowdWarning = 3f;
        [Min(1), Tooltip("Shadows gathered at the lamp the player stands in from which the goal panel's note names them, as this many of overrunShadows. The lamp's ring turns from its warm colour toward violet with every shadow that gathers, whatever this is.")]
        public int lampCrowdNotice = 3;
        [Range(0f, 1f), Tooltip("Share of the player's max HP one shadow touch takes.")] public float shadowHitShare = .15f;
        [Min(.1f)] public float shadowHitInterval = .9f;
        [Min(.1f), Tooltip("Seconds of light that burn a shadow away. A shadow in a lamp's or the base's light loses itself second by second and leaves by the nearest edge; what it lost stays lost all night, and at this many seconds in all it dissolves.")]
        public float shadowLightSeconds = 3f;
        [Range(0f, 1f), Tooltip("Share of tonight's haul (everything mined or picked up since dusk, or since the last base visit that night) lost when the player dies at night; 1 = all of it, the rule since 2026-11-06. The base's stock, the rooms and the ship stay, and the next day starts as usual.")]
        public float nightDeathLoss = 1f;
        [Min(.5f), Tooltip("Seconds the fallen player lies in the dark (the death animation plays) before waking at the base.")]
        public float nightDeathSeconds = 2.8f;

        /// <summary>Shadows a region holds at night whatever was killed there, on this day.</summary>
        public int AmbientShadows(int day) => Mathf.Max(0, Mathf.RoundToInt(ambientShadows + ambientShadowsPerDay * Mathf.Max(0, day - 1)));
        /// <summary>Shadows this many kills raise in their region.</summary>
        public int KillShadows(int kills) => Mathf.Clamp(Mathf.FloorToInt(kills / Mathf.Max(1f, killsPerShadow)), 0, maxShadowsPerRegion);
        /// <summary>A hunting shadow's speed against a player who walks at this speed: a share of the walk, never above it.</summary>
        public float ShadowChaseSpeed(float playerWalkSpeed) => Mathf.Max(0f, playerWalkSpeed) * Mathf.Clamp(shadowChaseFactor, .1f, 1f);
        /// <summary>A roaming shadow's speed: its own, but never above a hunting one, so no shadow outruns a walking player.</summary>
        public float ShadowRoamSpeed(float playerWalkSpeed) => Mathf.Min(shadowSpeed, ShadowChaseSpeed(playerWalkSpeed));
        /// <summary>This many shadows at one lamp are a crowd: they go into its light.</summary>
        public bool Crowd(int shadows) => shadows >= overrunShadows;
        /// <summary>How far a lamp's ring has turned from its warm colour toward violet: the shadows gathered there as a share of a crowd.</summary>
        public float LampCrowdShare(int shadows) => Mathf.Clamp01(shadows / (float)Mathf.Max(1, overrunShadows));
        /// <summary>This many shadows gathered at the lamp the player stands in are named in the goal panel's note.</summary>
        public bool LampCrowdNoticed(int shadows) => shadows >= Mathf.Max(1, lampCrowdNotice);
        /// <summary>A shadow hunts a player it can sense who stands inside its territory, the ground round the place it rose at.</summary>
        public bool ShadowHunts(float shadowToPlayer, float homeToPlayer) => shadowToPlayer <= shadowSense && homeToPlayer <= shadowTerritory;
        /// <summary>A shadow's light exposure after dt more seconds: it grows only while the shadow stands in light and never falls back
        /// during the night, because what the light burned stays burned.</summary>
        public static float ShadowExposure(float exposure, bool inLight, float dt) => inLight ? exposure + Mathf.Max(0f, dt) : exposure;
        /// <summary>A shadow that has taken this much light has burned away.</summary>
        public bool ShadowBurnedAway(float exposure) => exposure >= shadowLightSeconds;
        /// <summary>How much of a shadow the light has burned: 0 whole, 1 gone. Its body fades with it.</summary>
        public float ShadowBurnShare(float exposure) => Mathf.Clamp01(exposure / Mathf.Max(.1f, shadowLightSeconds));
        /// <summary>Two regions of a grid cols wide touch: side by side or corner to corner, never one and the same.</summary>
        public static bool RegionsTouch(int a, int b, int cols)
        {
            cols = Mathf.Max(1, cols);
            return a != b && Mathf.Abs(a % cols - b % cols) <= 1 && Mathf.Abs(a / cols - b / cols) <= 1;
        }

        [Header("Base")]
        [Min(1f), Tooltip("Base max HP at durability level 1; each level multiplies it by baseHpGrowth (explosive growth, like the enemy pressure).")]
        public float baseHp = 300f;
        [Min(1f)] public float baseHpGrowth = 1.5f;
        [Range(0f, 1f), Tooltip("HP the base mends by itself each day, as the afternoon begins, as a share of its max HP (never past the max). The base has no shield and no paid repair: this and the fortification levels are what keep it standing.")] public float nightSelfRepair = .25f;
        [Min(0f), Tooltip("Every monster of a day wave raids the base (since 2026-11-06; bosses and monsters that cannot walk excepted). A raider within this many cells of the player fights the player instead; 0 = never.")]
        public float raiderAggroRadius = 7f;
        [Min(0f), Tooltip("Since 2026-11-24: seconds a raider the player hits keeps coming for the player from any distance; each hit starts the time again. Within raiderAggroRadius it fights the player anyway. 0 = a hit does not turn it.")]
        public float raiderProvokeSeconds = 6f;

        // ----- Since 2026-11-06 (values from the economy ledger): the campaign's own large map with terrain, an afternoon and a
        // night without a clock (the player moves on from the base door), a limited mineral budget each day, mineral trails that lead to
        // the black hole, and the black hole's side quest that opens the hidden boss. -----
        [Header("Big map, open-ended afternoon and night, mineral trails")]
        [Tooltip("The campaign map's size in cells (x, z). The classic arena is 180 x 120 (WreckField and DustFlats maps).")] public Vector2Int mapSize = new(200, 140);
        [Tooltip("No clock in the afternoon (dusk) or at night: the player goes into the night and on to the next day from the base door (its panel's Into the night and Wait for dawn). Off: both run on duskSeconds and NightLength as before.")] public bool openEndedEvenings = true;
        [Min(0f), Tooltip("Only while no portal is open (dayPortals empty, or no ground for one): the far spawn ring. Day monsters are born on a ring this many cells from the base centre (not on the far rim of the big map), then walk in. nearSpawnShare of them come from the near ring instead.")] public float daySpawnRing = 56f;
        [Min(0f), Tooltip("Cells from the base centre of the near spawn ring, which brings part of each morning close at once.")] public float nearSpawnRing = 30f;
        [Range(0f, 1f), Tooltip("Share of a morning's monsters born on the near ring; the rest come from the far one (daySpawnRing).")] public float nearSpawnShare = .4f;
        [Min(0f), Tooltip("Seconds monsters keep coming each morning, the same every day (the open mode keeps its wave table's).")] public float morningSeconds = 60f;
        [Min(0f), Tooltip("Each morning's concurrent monsters: the wave table's target times this (and times the day's morningCrowdByDay).")] public float morningCrowd = 1f;
        [Tooltip("A factor by day (days 1, 2, 3 ...) on each story morning's concurrent monsters, times the wave table's target and morningCrowd and rounded up; a day past the table takes its last entry. 0.66 and 0.85 bring day 1 to 8 at once (the table's 12) and day 2 to 14 (its 16); from day 3 the table's own number. The open mode keeps its wave table's.")]
        public float[] morningCrowdByDay = { .66f, .85f, 1f };
        [Min(0f), Tooltip("Monsters walk at their table speed times this in the story (the open mode keeps WaveManager.movementSpeedMultiplier): a Grunt then walks at 0.85 of the player's 6 cells a second.")] public float monsterWalkScale = .944f;
        [Range(.1f, 1f), Tooltip("No monster walks faster than this share of the player's walking speed, so a black hole (BlackHole.PullOverWalk of it) always takes it.")] public float monsterWalkCap = .95f;
        [Min(0), Tooltip("Ore nodes among each night's nodes, each beside one of the night's dark matter clusters; the rest of the night's nodes are dark matter. 0 since 2026-11-06 (it was 1): its alloy went to the afternoon's scattered nodes (scatterNodes), and afternoon ore left unmined still lies there at night.")] public int nightOreNodes = 0;
        [Min(0), Tooltip("No longer read: the afternoon's ore is scattered round the base (oreReach) and no trail is laid. It was how many of each afternoon's ore nodes lie on the trail toward the black hole (newly seen minerals point the way). At least OreNodes(days) puts every afternoon node on the trail (once the hidden boss has turned the hole into ground, the trail still leads to where it stood); the rest lie at random over the map.")] public int trailNodes = 10;
        [Min(0f), Tooltip("With trailReachPerDay, how far out the afternoon's weapon crate lies on the line from the base to the black hole: crateTrailShare of trailReach + trailReachPerDay x (day - 1), never past the hole. The ore trail it once measured is gone.")] public float trailReach = 36f;
        [Min(0f), Tooltip("Cells further out each later day for the weapon crate's line (trailReach).")] public float trailReachPerDay = 25f;
        [Min(1), Tooltip("No longer read (no ore trail). It was the trail nodes up at once (2 since 2026-11-06): the next one toward the black hole shows while the nearer one is still there, and mining a trail node brings up the next hidden one, always further toward the hole.")] public int trailShown = 2;
        [Range(.2f, 1f), Tooltip("No longer read (no ore trail). It was the trail's last gap (nearest the black hole) as a share of its first (nearest the base); the gaps in between shrink evenly, so the ore lies closer together the nearer the hole. 1 = evenly spaced. Where the nodes lie, not how many: the day's alloy stays the same.")] public float trailEndGap = .5f;
        [Min(0), Tooltip("Ore nodes each afternoon on top of OreNodes(day): the afternoon scatters OreNodes(day) + scatterNodes nodes round the base (oreReach), and the day's alloy is shared by all of them.")] public int scatterNodes = 2;
        [Min(1), Tooltip("No longer read: every node takes its share of the day's alloy.")] public int scatterYield = 2;
        [Min(0f), Tooltip("No longer read: the afternoon's ore lies within oreReach + oreReachPerDay x (day - 1) cells of the base.")] public float scatterReach = 60f;
        [Min(0f), Tooltip("Cells from the base centre within which day 1's afternoon ore is scattered (from nodeBaseClearance out), one node in each direction; oreReachPerDay more each later day.")] public float oreReach = 42f;
        [Min(0f), Tooltip("Cells the afternoon's ore reaches further each later day, as its nodes grow by one a day.")] public float oreReachPerDay = 5f;

        [Header("The morning's portals and the night's sites")]
        [Tooltip("Days 1, 2, 3 ...: the alien portals each morning's raid comes out of; later days use the last entry. Each leaves a site where that night's dark matter crystallises, so this is also the number of sites a night's lamps are spread over (the free lamps are dailyFreeLamps). Empty: no portals, the morning is born on the spawn rings and the night's dark matter lies in darkClusters clusters.")]
        public int[] dayPortals = { 3, 4, 5, 5, 6, 6, 7 };
        [Min(8f), Tooltip("Nearest a portal opens to the base centre, in cells: beyond the base's own ground and its night light.")] public float portalDistanceMin = 26f;
        [Min(8f), Tooltip("Farthest a portal opens from the base centre, in cells.")] public float portalDistanceMax = 34f;
        [Min(4f), Tooltip("Portals keep at least this many cells from one another, so each site is a place of its own: a lamp set at one does not light the next.")] public float portalSpacing = 16f;
        [Min(1f), Tooltip("Radius of the morning's biggest portal, in cells; its monsters are born inside it. A portal with a smaller share is smaller, down to 0.6 of this.")] public float portalRadius = 4.5f;
        [Range(.3f, 1f), Tooltip("Each next portal's share as a part of the one before; 1 makes them alike. A portal's share is its part of the morning's monsters and of the night's dark matter: at 0.8 three portals hold 41, 33 and 26 in a hundred, seven hold 25 down to 7.")] public float portalShareStep = .8f;
        [Min(1), Tooltip("Dark matter nodes at an average site; a bigger share has more, 2 to 6 (SiteNodes). The site's dark matter is shared by its nodes.")] public int siteNodes = 3;
        [Min(1f), Tooltip("How near a site's centre the player stands in the afternoon, in cells, for the goal panel's prompt to say what the site is.")] public float siteNoteReach = 9f;
        [Header("Black hole side quest")]
        [Min(1), Tooltip("Monsters fed to the campaign's black hole to open the hidden boss portal; the three of its first sight count.")] public int holeFeedsToOpen = 20;
        [Min(.5f), Tooltip("Seconds between side-quest monsters while the player is near the black hole and the portal is not open.")] public float holeQuestSpawnSeconds = 3f;
        [Min(0), Tooltip("Most side-quest monsters alive at once.")] public int holeQuestMaxAlive = 5;
        [Min(0f), Tooltip("Cells from the player at which side-quest monsters appear.")] public float holeQuestSpawnDistance = 12f;
        [Min(0f), Tooltip("Cells from the black hole within which the side quest sends monsters.")] public float holeQuestRadius = 18f;
        [Header("Black hole hum (heard only while the hole is out)")]
        [Min(1f), Tooltip("Cells from the black hole's centre within which its hum is heard: silent this far out, growing to full at the hole's gravity ring.")] public float holeHumReach = 45f;
        [Range(0f, 1f), Tooltip("Volume of the hum at the gravity ring, times V3WorldAudio's master gain. The hum is the Nash Prophet's gravity pull loop (Resources/V5/Audio/loop-gravity), which plays at 0.116 during his pull.")] public float holeHumVolume = .15f;
        [Header("Raids")]
        [Min(0f), Tooltip("Base damage per raider strike, as a share of that raider's attack damage. 0.15 since 2026-11-06, when every day monster became a raider (it was 0.6 for a fifth of the melee swarm).")] public float raidDamage = .15f;

        [Header("Player levels (bought at the Armament Bay since 2026-11-06)")]
        [Tooltip("Price of the armor upgrade to level 2 (the player's level); each later level costs playerLevelCostPerLevel more. A level gives what an XP level gives in the classic run: max HP and max energy. Kills give no XP in the campaign.")]
        public CampaignCost playerLevelCost = new(2, 3);
        public CampaignCost playerLevelCostPerLevel = new(0, 1);

        [Header("Upgrades bought in the rooms (since 2026-11-06; each takes effect at once, each price rises with every purchase of its kind)")]
        [Tooltip("Armament Bay level 1: boost weapon damage. The weapon in hand (or else another held weapon) rises to a higher Mk.")]
        public CampaignCost weaponResearchCost = new(2, 0, 0);
        public CampaignCost weaponResearchCostPerBuy = new(1, 0, 0);
        [Tooltip("Armament Bay level 2: research a new weapon, which goes into a free weapon slot.")]
        public CampaignCost newWeaponCost = new(4, 0, 0);
        public CampaignCost newWeaponCostPerBuy = new(4, 0, 0);
        [Tooltip("Armament Bay level 2: the rocket launcher, bought once at Mk 1. It takes the place of the hand weapon not in use.")]
        public CampaignCost rocketLauncherCost = new(6);
        [Tooltip("Armament Bay level 2: tame a weapon (a random held weapon that can take it).")]
        public CampaignCost tameCost = new(5, 0, 0);
        public CampaignCost tameCostPerBuy = new(3, 0, 0);
        [Tooltip("Armament Bay level 3: a weapon twist (a random held weapon that can take it).")]
        public CampaignCost twistCost = new(8, 0, 0);
        public CampaignCost twistCostPerBuy = new(4, 0, 0);
        [Tooltip("Energy Lab level 1: upgrade the body (one random stat rises).")]
        public CampaignCost statCost = new(0, 2, 0);
        public CampaignCost statCostPerBuy = new(0, 2, 0);
        [Tooltip("Energy Lab level 2: unlock an alien skill (a new skill, or a level for one already learned).")]
        public CampaignCost skillCost = new(0, 5, 0);
        public CampaignCost skillCostPerBuy = new(0, 3, 0);
        [Tooltip("Energy Lab level 3: infuse a weapon with an element (a random held weapon that can take it).")]
        public CampaignCost infusionCost = new(0, 8, 0);
        public CampaignCost infusionCostPerBuy = new(0, 4, 0);

        [Header("Prices (to level 1, 2, 3)")]
        public CampaignCost[] armamentLevels = { new(8), new(4), new(10) };
        public CampaignCost[] energyLevels = { new(2, 6), new(2, 9), new(5, 24) };
        public CampaignCost[] shipLevels = { new(2), new(7), new(18) };
        [Tooltip("Durability levels 2 to 7.")] public CampaignCost[] durabilityLevels = { new(4), new(7), new(12), new(18), new(26), new(36) };
        [Tooltip("Shield levels 1 to 5.")] public CampaignCost[] shieldLevels = { new(0, 6), new(0, 10), new(0, 17), new(0, 25), new(0, 34) };
        public CampaignCost engineRepair = new(6);
        public CampaignCost armorRepair = new(9);
        [Min(1)] public int fuelUnits = 6;
        [Min(1)] public int darkPerFuelUnit = 5;
        [Min(0), Tooltip("The least a mining lamp costs to craft, in alloy. The day's price is lampCostShare of that afternoon's alloy when that is more (LampCostOn).")] public int lampCost = 3;
        [Range(0f, 1f), Tooltip("A crafted mining lamp costs this share of the day's afternoon alloy (afternoonAlloy, before the ship's ore bonus), rounded up and never under lampCost: 5, 8, 12, 18, 27, 40, 60 alloy on days 1 to 7 at 0.25. The free lamps (dailyFreeLamps) light the early nights' sites; a crafted one pays only for a site holding about a quarter of the night's dark matter.")] public float lampCostShare = .25f;
        [Min(0), Tooltip("Room repair, alloy: this + roomRepairPerLevel x level + roomRepairPerDay x day.")] public int roomRepair = 2;
        [Min(0)] public int roomRepairPerLevel = 2;
        [Min(0)] public int roomRepairPerDay = 1;
        [Min(0), Tooltip("Hand repair of central control, alloy: this + controlRepairPerDay x day.")] public int controlRepair = 5;
        [Min(0)] public int controlRepairPerDay = 1;
        [Min(0f), Tooltip("Alloy for repairing the whole hull at durability level 1; each durability level adds hullRepairPerLevel.")]
        public float hullRepair = 6f;
        [Min(0f)] public float hullRepairPerLevel = 3f;

        [Header("Hints after Day 0")]
        [Min(0f), Tooltip("A hand weapon taken from an afternoon crate gets the hint \"Try your new weapon\" (the right button first when it is not the hand in use) once no monster stands within this many cells of the player.")]
        public float tryWeaponClearance = 16f;

        [Header("Day 0 tutorial")]
        [Min(0)] public int tutorialOreAlloy = 8;
        [Min(0)] public int tutorialGrunts = 6;
        [Min(0), Tooltip("Reserve the base hands over on arrival (with the tutorial's ore and star matter it pays for the first two rooms).")]
        public int arrivalAlloy = 2;
        [Min(0)] public int arrivalEnergy = 4;
        [Min(0)] public int tutorialNightOre = 2;
        [Min(0)] public int tutorialNightOreAlloy = 2;

        public float NightLength(int day) => day <= 0 ? tutorialNightSeconds : nightSeconds + nightSecondsPerDay * (day - 1);
        public int OreYield(int day) => oreYield + oreYieldStep * ((Mathf.Max(1, day) - 1) / Mathf.Max(1, oreYieldStepDays));
        public int OreNodes(int day) => oreNodes + Mathf.Max(0, day - 1);
        /// <summary>Ore nodes an afternoon scatters round the base: OreNodes(day) and the scatterNodes on top.</summary>
        public int AfternoonOreNodes(int day) => OreNodes(day) + Mathf.Max(0, scatterNodes);
        /// <summary>How far from the base centre an afternoon's ore may lie, in cells: oreReach on day 1, oreReachPerDay more each later day.</summary>
        public float OreReachOn(int day) => Mathf.Max(nodeBaseClearance + 4f, oreReach + oreReachPerDay * Mathf.Max(0, day - 1));
        /// <summary>One crafted mining lamp's price on a day, in alloy: lampCostShare of that afternoon's alloy rounded up, never under
        /// lampCost. Day 0 takes day 1's.</summary>
        public int LampCostOn(int day) => Mathf.Max(lampCost, Mathf.CeilToInt(lampCostShare * ByDay(afternoonAlloy, Mathf.Max(1, day)) - 1e-4f));
        /// <summary>The portals a day's morning opens, which are that night's sites: the table's entry, a day past it its last; none on
        /// Day 0 or with an empty table.</summary>
        public int PortalsOn(int day) => ByDay(dayPortals, day);

        /// <summary>The shares of count portals, biggest first: each is step of the one before, and they add up to 1.</summary>
        public static float[] PortalShares(int count, float step)
        {
            if (count <= 0) return new float[0];
            var shares = new float[count];
            float weight = 1f, sum = 0f;
            step = Mathf.Clamp(step, .05f, 1f);
            for (int i = 0; i < count; i++) { shares[i] = weight; sum += weight; weight *= step; }
            for (int i = 0; i < count; i++) shares[i] /= sum;
            return shares;
        }

        /// <summary>total shared out by shares in whole numbers that add up to total: each part gets its share rounded down, and what
        /// is left goes one each to the parts the rounding took the most from (the earlier part on a tie). Evenly when no share counts.</summary>
        public static int[] SplitByShare(int total, float[] shares)
        {
            int count = shares?.Length ?? 0;
            var parts = new int[count];
            if (count == 0) return parts;
            total = Mathf.Max(0, total);
            float sum = 0f;
            foreach (float share in shares) sum += Mathf.Max(0f, share);
            if (sum <= 0f) return Split(total, count);
            var lost = new float[count];
            int given = 0;
            for (int i = 0; i < count; i++)
            {
                float exact = total * Mathf.Max(0f, shares[i]) / sum;
                parts[i] = Mathf.FloorToInt(exact + 1e-4f);
                lost[i] = exact - parts[i];
                given += parts[i];
            }
            for (; given < total; given++)
            {
                int most = 0;
                for (int i = 1; i < count; i++) if (lost[i] > lost[most] + 1e-5f) most = i;
                parts[most]++; lost[most] -= 1f;
            }
            for (; given > total; given--)
            {
                int least = -1;
                for (int i = 0; i < count; i++) if (parts[i] > 0 && (least < 0 || lost[i] < lost[least])) least = i;
                if (least < 0) break;
                parts[least]--; lost[least] += 1f;
            }
            return parts;
        }

        /// <summary>The dark matter nodes of a site that holds dark of the night's dark matter with this share among count sites:
        /// siteNodes at an average site and more at a bigger one, 2 to 6, never more than its dark matter.</summary>
        public int SiteNodes(float share, int count, int dark) =>
            dark <= 0 ? 0 : Mathf.Clamp(Mathf.FloorToInt(siteNodes * count * share + .5f), Mathf.Min(2, dark), Mathf.Min(6, dark));
        /// <summary>A story morning's concurrent monsters as a factor on the wave table's target (WaveManager rounds the product up):
        /// morningCrowd times the day's morningCrowdByDay (its last entry past the table, 1 with the table empty or on Day 0).</summary>
        public float MorningCrowdOn(int day) => morningCrowd * Mathf.Max(0f, ByDay(morningCrowdByDay, day, 1f));
        public float BaseMaxHp(int durability) => baseHp * Mathf.Pow(baseHpGrowth, Mathf.Max(0, durability - 1));
        public int MaxDurability => durabilityLevels.Length + 1;
        public int MaxShield => shieldLevels.Length;
        public int FuelNeed => fuelUnits * darkPerFuelUnit;
        public int RoomRepairCost(int level, int day) => roomRepair + roomRepairPerLevel * level + roomRepairPerDay * Mathf.Max(0, day);
        public int ControlRepairCost(int day) => controlRepair + controlRepairPerDay * Mathf.Max(0, day);
        /// <summary>The table's wave number (from 1) of a day's k-th wave (k from 0): day d, wave k is ((d - 1) x wavesPerDay + k + 1) x waveStride.</summary>
        public int WaveNumber(int day, int waveOfDay) => ((Mathf.Max(1, day) - 1) * wavesPerDay + waveOfDay + 1) * Mathf.Max(1, waveStride);
        /// <summary>A room purchase's price after `bought` earlier purchases of the same kind: the base price plus one step per purchase.</summary>
        public static CampaignCost Rising(CampaignCost price, CampaignCost step, int bought)
        {
            int n = Mathf.Max(0, bought);
            return new CampaignCost(price.alloy + step.alloy * n, price.energy + step.energy * n, price.dark + step.dark * n);
        }
        /// <summary>The price of the level after `level` (buying level 2 when the player is level 1).</summary>
        public CampaignCost PlayerLevelCost(int level)
        {
            int steps = Mathf.Max(0, level - 1);
            return new CampaignCost(playerLevelCost.alloy + playerLevelCostPerLevel.alloy * steps, playerLevelCost.energy + playerLevelCostPerLevel.energy * steps,
                playerLevelCost.dark + playerLevelCostPerLevel.dark * steps);
        }
        public int HullRepairCost(float missingShare, int durability) => Mathf.CeilToInt(Mathf.Clamp01(missingShare) * (hullRepair + hullRepairPerLevel * (durability - 1)));
    }
}

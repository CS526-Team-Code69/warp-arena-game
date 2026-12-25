using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// Afternoon and night (V2 doc section 4; the stages keep the names Dusk and Night in code, the screen says afternoon and night since
    /// 2026-11-06). Afternoon: rest and mining time, the light fades, and the day's alloy ore surfaces round the base: a limited
    /// amount each day (kills drop none), scattered one node to each direction within rules.OreReachOn cells and with no marker on it,
    /// so the player looks for it. The morning's portals have closed into sites of leftover energy (V2Campaign.Portals.cs), and mining
    /// lamps can already be set down: one set by day stands dark and lights at nightfall. Night: the
    /// ground is dark except in lights (placed mining lamps, the base, the player's own faint glow); a lamp's light and the base's end at
    /// a ring drawn on the ground, and what stands inside the ring is lit. Weapons and skills work but hurt no shadow; only light does.
    /// Every region holds shadow monsters, more where the morning's kills fell (V2Campaign.Shadows.cs): light burns them away within
    /// rules.shadowLightSeconds, so they wait at a light's edge however many gather there, and a lit lamp stays a safe place all night;
    /// they hunt a player in the dark a little slower than the player walks. The night's nodes are dark matter, crystallised at the
    /// morning's sites (and rules.nightOreNodes
    /// ore nodes, 0 since 2026-11-06), mined only in lamp light; afternoon ore left unmined lies there too and needs the light as well.
    /// Lamps: each afternoon from day 1 the free ones in hand are made up to rules.dailyFreeLamps again; lamps crafted at the rocket
    /// (rules.LampCostOn) come on top and are kept until used.
    /// The base door opens in the afternoon and at night. With CampaignRules.openEndedEvenings (the rule since 2026-11-06) neither has a
    /// clock: the base panel's "into the night" ends the afternoon and its "wait for dawn" ends the night, and mining everything out moves
    /// nothing on. Without it both run on their clocks, which wait while the base panel is open. Dawn starts the next day at once: no dawn
    /// panel and no build phase.
    /// </summary>
    public sealed partial class V2Campaign
    {
        /// <summary>VoidAlloy (since 2026-11-10): the void alloy that lies out each afternoon once the Nash Prophet is beaten.</summary>
        public enum NodeKind { Ore, Dark, Core, VoidAlloy }

        sealed class Node
        {
            public NodeKind kind; public Vector3 position; public int amount; public bool mined; public Transform view; public float glint;
            /// <summary>Alien energy a dark matter node carries besides its dark matter (the night's share of rules.nightEnergy).</summary>
            public int energy;
            /// <summary>Not surfaced yet (no view, cannot be mined). No node is laid hidden any more; what skips one stays.</summary>
            public bool hidden;
            /// <summary>The height of the top of its view (world units), where its name stands (V2WorldLabels).</summary>
            public float top;
        }

        sealed class Lamp
        {
            public Vector3 position; public int region; public Transform view; public Light light; public LightWaveRing ring;
            /// <summary>It gives light: always at night. A lamp set down in the afternoon stands dark until nightfall (LightLamps). Nothing
            /// puts a lit lamp out: its light is a safe place for the whole night.</summary>
            public bool lit;
            /// <summary>The lamp radius its ring and light were last drawn for (the ship's night light can widen it during a night).</summary>
            public float drawnRadius;
        }

        readonly List<Node> nodes = new();
        readonly List<Lamp> lamps = new();
        readonly List<Shadow> shadows = new();
        readonly Dictionary<int, int> regionKills = new();
        readonly Dictionary<int, int> regionShadows = new();
        int lampStock, nightAlloy, nightDark;
        // Lamps in hand that the player crafted at the rocket: kept from day to day. The rest of lampStock are the day's free lamps,
        // made up to rules.dailyFreeLamps again each afternoon. A lamp set down is taken from the free ones first.
        int craftedLamps;
        bool knockedOut;
        Node mining; float mineProgress;
        string prompt = "";
        V2Darkness darkness;
        float[] regionDarkness;
        float darknessLevel, enhancementPulse;

        void ResetNight()
        {
            ClearNight(true);
            regionKills.Clear(); regionKindKills.Clear(); regionShadows.Clear();
            lampStock = craftedLamps = 0; nightAlloy = nightDark = 0; knockedOut = false;
            siteHintSeen = siteNightTaught = dayLampSaid = oreScatterTaught = false;
            baseVisitFrom = CampaignStage.Off;
            touchSaidNight = -1;
        }

        void BuildDarkness()
        {
            if (!darkness) darkness = V2Darkness.Create(gm);
            darkness.SetActive(false);
        }

        // ───── Regions (over the campaign map since 2026-11-06) ─────

        public int RegionOf(Vector3 p)
        {
            var b = CampaignBounds;
            int cols = Mathf.Max(1, rules.regions.x), rows = Mathf.Max(1, rules.regions.y);
            int cx = Mathf.Clamp(Mathf.FloorToInt((p.x - b.min.x) / b.size.x * cols), 0, cols - 1);
            int cz = Mathf.Clamp(Mathf.FloorToInt((p.z - b.min.z) / b.size.z * rows), 0, rows - 1);
            return cz * cols + cx;
        }

        Vector3 RegionCentre(int region, out Vector2 half)
        {
            var b = CampaignBounds;
            int cols = Mathf.Max(1, rules.regions.x), rows = Mathf.Max(1, rules.regions.y);
            float w = b.size.x / cols, h = b.size.z / rows;
            half = new Vector2(w * .5f, h * .5f);
            return new Vector3(b.min.x + (region % cols + .5f) * w, 0f, b.min.z + (region / cols + .5f) * h);
        }

        int RegionCount => Mathf.Max(1, rules.regions.x) * Mathf.Max(1, rules.regions.y);
        public bool Overrun(int region) => regionShadows.TryGetValue(region, out int n) && n >= rules.overrunShadows;
        public int ShadowsIn(int region) => regionShadows.TryGetValue(region, out int n) ? n : 0;

        void OnEnemyEliminated(Enemy enemy)
        {
            if (!Running || !enemy) return;
            raidSpots.Remove(enemy);
            RestoreEnergyOnKill(enemy); // a point of the player's energy for each death (V2Campaign.Days.cs, since 2026-11-10)
            if (Stage is not (CampaignStage.Day or CampaignStage.Lull or CampaignStage.Tutorial)) return;
            if (enemy.SuppressRewards || enemy.IsTrialSummon || enemy.DeathCause == DeathCause.FellIntoGap || enemy.IsBoss) return;
            int region = RegionOf(enemy.Position);
            regionKills[region] = (regionKills.TryGetValue(region, out int n) ? n : 0) + 1;
            NoteKillKind(region, enemy);
            DropCurrencies(enemy);
        }

        // ───── Afternoon ─────

        bool afternoonCombat;
        /// <summary>Combat in the afternoon (CampaignStage.Dusk), for the black hole's side quest: while on, the GameManager's phase is
        /// WaveActive (weapons fire, monsters act) instead of Night, in which monsters stand still and weapons do not fire. It turns on by
        /// itself once a monster is alive in the afternoon (TickDusk), and since 2026-11-10 near the black hole or while its timed check
        /// runs (V2Campaign.Hole.cs), and stays on until nightfall; going in and out of the base keeps it. Every afternoon starts with it
        /// off. Only the afternoon's own phase is switched: a cutscene, a question, the void trial or the pause keeps its phase and returns
        /// to the afternoon's own.</summary>
        internal bool AfternoonCombat
        {
            get => afternoonCombat;
            set
            {
                if (afternoonCombat == value) return;
                afternoonCombat = value;
                if (Running && Stage == CampaignStage.Dusk && gm.RunPhase is ArenaUiState.Night or ArenaUiState.WaveActive) gm.CampaignSetPhase(DuskPhase);
            }
        }
        ArenaUiState DuskPhase => afternoonCombat ? ArenaUiState.WaveActive : ArenaUiState.Night;

        /// <summary>Monsters still standing when the night falls or the day breaks (the black hole's side quest brings them by day and in
        /// the afternoon) leave without a kill or a drop: the night holds no fight, and the next morning's wave starts on its own.</summary>
        void DismissStragglers()
        {
            if (!gm.waves) return;
            var standing = new List<Enemy>();
            foreach (var enemy in gm.waves.Alive) if (enemy && enemy.IsAlive && !enemy.IsBoss) standing.Add(enemy);
            foreach (var enemy in standing)
            {
                enemy.SuppressRewards = true;
                raidSpots.Remove(enemy);
                enemy.DiscardWithoutReward();
            }
        }

        void BeginDusk()
        {
            Stage = CampaignStage.Dusk; stageClock = 0f; stageLength = rules.duskSeconds;
            CampaignEvents.RaisePhase("dusk", Day);
            afternoonCombat = false;
            gm.CampaignSetPhase(ArenaUiState.Night);
            NoteMorningLoss(); // before the repair, which would hide it
            NightlyBaseUpkeep();
            RefillAfterMorning(); // the morning is held: the player's HP is full again
            // From day 1 the free lamps are made up to rules.dailyFreeLamps again each afternoon: a free lamp left over is not kept,
            // a crafted one is.
            craftedLamps = Mathf.Clamp(craftedLamps, 0, lampStock);
            lampStock = craftedLamps + rules.dailyFreeLamps;
            nightAlloy = nightDark = 0; knockedOut = false;
            BankHaul();
            // The morning's portals have closed into sites of leftover energy, where tonight's dark matter will form
            // (V2Campaign.Portals.cs). They are settled before the ore, which keeps off them.
            SettleSites();
            ShowSitesAsResidue();
            SpawnAfternoonOre(Day);
            // Each afternoon's extra finds, in their own files (the partial methods compile away where a part is missing).
            AfternoonCrates();
            AfternoonVoidOre();
            // Tonight's shadows are settled now and rise at nightfall, so a site can say in the afternoon how many will hunt there.
            PlanShadows();
            NoteSiteShadows();
            darkness.SetActive(true);
            enhancementPulse = 1.4f;
            // V2 doc 4.3 (VIS-V07): the nightly strengthening has text and a visual. The numbers are the wave curve's own step from today
            // to tomorrow; nothing is added on top of the measured balance.
            ShowEnhancement();
            Say(Line.D01);
            AfternoonObjective();
        }

        /// <summary>The afternoon begins, so the morning was held (a continued afternoon save comes this way too): the player's HP is full
        /// again, and a short flash says so when at least one point was missing.</summary>
        void RefillAfterMorning()
        {
            var p = gm ? gm.player : null;
            if (!p || !p.IsAlive) return;
            float missing = p.maxHp - p.Hp;
            p.Heal(p.maxHp);
            if (missing >= 1f && ui) ui.Flash(ArenaText.Pair("上午守住了，生命已经回满。", "The morning is held: your HP is full again."), 2.5f);
        }

        void ShowEnhancement()
        {
            var set = gm.waves ? gm.waves.waveSet : null;
            if (!set || Day >= rules.days && !Overtime)
            {
                gm.hud?.Banner(ArenaText.Pair("下午 · 休整与采矿", "AFTERNOON · REST AND MINING"),
                    ArenaText.Pair("今天的合金矿露出了地表。数量有限，采完就没有了。", "Today's ore has surfaced. There is only so much; once mined, it is gone."));
                return;
            }
            int today = Mathf.Clamp(rules.WaveNumber(Day, rules.wavesPerDay - 1), 1, set.waves.Length), tomorrow = Mathf.Clamp(rules.WaveNumber(Day + 1, rules.wavesPerDay - 1), 1, set.waves.Length);
            // Since 2026-11-10 the HP follows the campaign's own reference DPS by day (CampaignRules.Days.cs), not the classic wave's.
            float hp = rules.DayReferenceDps(Day + 1) / rules.DayReferenceDps(Day) - 1f;
            float damageToday = rules.EnemyDamageOn(Day), damageTomorrow = rules.EnemyDamageOn(Day + 1);
            float damage = damageToday > 0f && damageTomorrow > 0f ? damageTomorrow / damageToday - 1f
                : set.DamageFactor(tomorrow) / set.DamageFactor(today) - 1f;
            // Only what rises is named: a "+0%" says nothing.
            int hpUp = Mathf.RoundToInt(hp * 100f), damageUp = Mathf.RoundToInt(damage * 100f);
            string zhRise = hpUp > 0 && damageUp > 0 ? $"明天的怪物生命 +{hpUp}%、伤害 +{damageUp}%"
                : hpUp > 0 ? $"明天的怪物生命 +{hpUp}%" : damageUp > 0 ? $"明天的怪物伤害 +{damageUp}%" : "明天的怪物和今天一样强";
            string enRise = hpUp > 0 && damageUp > 0 ? $"Tomorrow's monsters get HP +{hpUp}% and damage +{damageUp}%"
                : hpUp > 0 ? $"Tomorrow's monsters get HP +{hpUp}%" : damageUp > 0 ? $"Tomorrow's monsters get damage +{damageUp}%" : "Tomorrow's monsters are as strong as today's";
            // The kinds tomorrow brings for the first time are named with them. The banner's line is a single line, so on those days the
            // ore's sentence gives way (the afternoon's goal already counts the ore).
            var newcomers = NewcomersOn(rules, Day + 1);
            string names = KindList(newcomers), joins = newcomers.Count == 1 ? "joins" : "join";
            string line = newcomers.Count == 0
                ? ArenaText.Pair(zhRise + "。合金矿数量有限，采完就没了。", enRise + ". The ore is limited; once mined, it's gone.")
                : hpUp > 0 || damageUp > 0 ? ArenaText.Pair($"{zhRise}，还会多出{names}。", $"{enRise}, and {names} {joins} them.")
                : ArenaText.Pair($"{zhRise}，但会多出{names}。", $"{enRise}, but {names} {joins} them.");
            gm.hud?.Banner(ArenaText.Pair("下午 · 异星力量正在增强怪物", "AFTERNOON · ALIEN POWER STRENGTHENS THE MONSTERS"), line);
        }

        /// <summary>The kinds day brings that no earlier day (from day 1) brought: the newcomers the afternoon before it names. A day past
        /// the table brings nothing new, and neither does an empty table (it allows every kind on every day).</summary>
        public static List<EnemyKind> NewcomersOn(CampaignRules rules, int day)
        {
            var newcomers = new List<EnemyKind>();
            var table = rules ? rules.dayKinds : null;
            if (table == null || table.Length == 0 || day < 1) return newcomers;
            var kinds = table[Mathf.Min(day, table.Length) - 1].kinds;
            if (kinds == null) return newcomers;
            foreach (var kind in kinds)
            {
                bool met = false;
                for (int earlier = 1; earlier < day && !met; earlier++) met = rules.KindOnDay(earlier, kind);
                if (!met && !newcomers.Contains(kind)) newcomers.Add(kind);
            }
            return newcomers;
        }

        /// <summary>Kind names in one sentence, as the text table has them: "the Spitter and the Warden" (in Chinese, joined by its own word for "and"); three or more
        /// take commas before the last "and".</summary>
        static string KindList(List<EnemyKind> kinds)
        {
            var names = new List<string>();
            foreach (var kind in kinds) names.Add(ArenaText.Pair("", "the ") + ArenaText.Text("enemy." + kind));
            if (names.Count <= 1) return names.Count == 1 ? names[0] : "";
            return string.Join(ArenaText.Pair("、", ", "), names.GetRange(0, names.Count - 1)) + ArenaText.Pair("和", " and ") + names[names.Count - 1];
        }

        /// <summary>The afternoon's goal: how much of today's ore is left. The ore has no marker: it lies scattered round the base and
        /// the player looks for it (the first afternoon says so, until its first node is mined). Until the first of the morning's sites is
        /// found, a sentence says that energy lingers where the portals stood (V2Campaign.Portals.cs). Once all of the ore is mined: back to
        /// the base for nightfall, the marker on the base door. While the day's weapon crate lies out, a sentence says which way: the way
        /// the black hole's purple shards lead (V2Campaign.Guide.cs), or without them only that one lies out.</summary>
        void AfternoonObjective()
        {
            if (Stage != CampaignStage.Dusk) return;
            int left = OreLeftToday;
            // The goal says what to do; the keys are on the hint line and the prompts.
            string goal = left > 0 ? ArenaText.Pair($"采集合金矿（还剩 {left} 处）", $"Mine the alloy ore ({left} left)")
                : ArenaText.Pair("合金矿采完了，可以回基地入夜", "The alloy ore is mined out. Head back to the base for nightfall");
            // What follows the goal's own sentence stands after a full stop, so the goal plate shows it as the body under the goal
            // (V5StoryGoal).
            goalTeachesOre = left > 0 && Day >= 1 && !oreScatterTaught;
            if (goalTeachesOre) goal += ArenaText.Pair("。矿石散在基地四周，会微微发亮，自己去找。", ". The ore lies scattered round the base and glints. Go and look for it.");
            bool teachesSites = Day >= 1 && !siteHintSeen && sites.Count > 0;
            if (teachesSites)
                goal += (goalTeachesOre ? ArenaText.Pair("", " ") : ArenaText.Pair("。", ". "))
                    + ArenaText.Pair("上午传送门的位置还残留着能量，过去看看。", "Energy still lingers where the morning's portals stood. Go and look.");
            goalNamesCrate = AfternoonCrateOnMap;
            goalCrateByShards = ShardsLeadOut;
            if (goalNamesCrate)
                goal += (goalTeachesOre || teachesSites ? ArenaText.Pair("", " ") : ArenaText.Pair("。", ". "))
                    + (goalCrateByShards ? ArenaText.Pair("朝地上紫色碎晶指的方向走，有一个武器箱。", "A weapon crate lies the way the purple shards on the ground lead.")
                        : ArenaText.Pair("外面还有一个武器箱。", "A weapon crate lies out there."));
            goal = WithAfternoonNudges(goal); // the night's lamps and the base's fortification, while wanted (V2Campaign.Nudges.cs)
            Objective(goal, left <= 0 ? DoorPoint : (Vector3?)null);
        }

        // What the afternoon's goal said when it was last written: it names the day's weapon crate (one lay out), by the black hole's
        // shards or without them, and still says that the ore is scattered. TickDusk writes the goal again once the crate is opened
        // or left or the shards go; mining a node writes it anyway.
        bool goalNamesCrate, goalCrateByShards, goalTeachesOre;
        bool AfternoonCrateOnMap => crates.Exists(c => c.kind == CrateKind.Afternoon);
        /// <summary>The black hole's purple shards lie out this afternoon and lead toward it (V2Campaign.Guide.cs): the hole stands and
        /// has not been put away for the day.</summary>
        bool ShardsLeadOut => guideShards && HoleCentre != null && !HoleFailedToday;

        void TickDusk(float dt)
        {
            prompt = "";
            if (CaughtNightDeath()) return;
            // A monster alive in the plain afternoon (the side quest's) turns the afternoon into a fight until nightfall.
            if (!afternoonCombat && gm.RunPhase == ArenaUiState.Night && gm.waves && gm.waves.LivingCount > 0) AfternoonCombat = true;
            stageClock += dt;
            // The light fades over duskSeconds. With open-ended evenings the afternoon is a rest and mining time in daylight
            // (a brighter afternoon): it turns only rules.afternoonLight of the way toward dusk's end and holds there; the dark
            // comes with the night the player goes into (BeginNight).
            float t = Mathf.Clamp01(stageClock / Mathf.Max(.1f, rules.duskSeconds)) * (EveningsOpenEnded ? rules.afternoonLight : 1f);
            darknessLevel = rules.duskDarkness * t;
            LerpLighting(t);
            TickPickups(dt);
            TickMining(dt, true);
            TickSitePrompt(); // standing at one of the morning's sites says what it is (V2Campaign.Portals.cs)
            TickLampPlacement(); // a lamp may be set down by day; it lights at nightfall
            // The crate opened or left (or the shards that lead to it went), lamps made, the base fortified.
            if (goalNamesCrate != AfternoonCrateOnMap || goalNamesCrate && goalCrateByShards != ShardsLeadOut || AfternoonNudgesChanged) AfternoonObjective();
            if (TickBaseDoor() || TickShipDoor()) return; // in the base the afternoon waits
            if (!EveningsOpenEnded && stageClock >= stageLength) BeginNight();
        }

        // The night's own light, as shares of the map's night ambient and night sun. It is what shows wherever the darkness is cut away
        // (in a lamp's light, in the base's): high enough that ground there reads as lit ground with nothing painted over it. Everything
        // else is dark because the darkness image covers it, not because the scene is unlit.
        const float NightAmbientShare = 1.15f, NightSunShare = .85f;

        void LerpLighting(float t)
        {
            var biome = WorldMap.Active ? WorldMap.Active.biome : null;
            if (!biome) return;
            RenderSettings.ambientLight = Color.Lerp(biome.dayAmbient, biome.ambient * NightAmbientShare, t);
            var sun = RenderSettings.sun;
            if (!sun) foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (light.type == LightType.Directional && light.enabled) { sun = light; break; }
            if (!sun) return;
            sun.color = Color.Lerp(biome.daySun, Color.Lerp(biome.nightSun, new Color(1f, .55f, .35f), (1f - t) * .6f), t);
            sun.intensity = Mathf.Lerp(biome.daySunIntensity, biome.nightSunIntensity * NightSunShare, t);
        }

        void ApplyDaylight()
        {
            var biome = WorldMap.Active ? WorldMap.Active.biome : null;
            if (biome) biome.ApplyLighting(false);
            darknessLevel = 0f;
            darkness?.SetActive(false);
            SetBaseLights(false);
        }

        // ───── Night ─────

        void BeginNight()
        {
            Stage = CampaignStage.Night; stageClock = 0f; stageLength = rules.NightLength(Day);
            afternoonCombat = false;
            if (gm.RunPhase != ArenaUiState.Night) gm.CampaignSetPhase(ArenaUiState.Night);
            CampaignEvents.RaisePhase("night", Day);
            DismissStragglers();
            LerpLighting(1f);
            darknessLevel = rules.nightDarkness;
            SetBaseLights(true);
            SettleSites(); // a night entered without its afternoon (a continued save, a check) has its sites all the same
            LightLamps(); // the lamps set down by day come on
            SpawnShadows();
            SpawnNightOre(Day, CrystalliseSites()); // tonight's dark matter forms at the morning's sites (V2Campaign.Portals.cs)
            Say(Line.S02);
            NightObjective();
        }

        /// <summary>The night's goal (from day 1; the tutorial night has its own), with a marker on the nearest dark matter left (it
        /// stands at the morning's sites, a short walk from the base). The first night at the sites the goal also says where the dark
        /// matter formed and to set a lamp beside it, while the dark matter the marker is on stands unlit (SiteLessonGoal,
        /// V2Campaign.Portals.cs). Once it is all mined, or no lamp is lit on the ground and none is left in hand, the goal sends the
        /// player back to the base to wait for dawn and the marker points to the base door.</summary>
        void NightObjective()
        {
            if (Stage != CampaignStage.Night || Day <= 0) return;
            Vector3 from = gm.player ? gm.player.Position : DoorPoint;
            nightGoalUnlit = NoLampLeft;
            if (!nightGoalUnlit && TryNearestNode(NodeKind.Dark, from, out var dark))
            {
                nightGoalDark = dark;
                nightGoalDarkLit = InLampLight(dark);
                Objective(SiteLessonRuns && !nightGoalDarkLit ? SiteLessonGoal() : ArenaText.Pair("在灯光里采集暗物质", "Mine dark matter in the lamplight"), dark);
            }
            else
            {
                nightGoalDark = null;
                Objective(ArenaText.Pair("可以回基地等天亮", "You can head back to the base and wait for dawn"), DoorPoint);
            }
        }

        // The night's goal was last written with no lamp lit and none in hand; and the dark matter its marker is on, with whether
        // that stood in a lamp's light. TickNight writes the goal again when the first changes, and during the first night's lesson
        // when the last does.
        bool nightGoalUnlit, nightGoalDarkLit;
        Vector3? nightGoalDark;

        /// <summary>No lamp is left to mine by: none in hand and none on the ground.</summary>
        bool NoLampLeft => lampStock <= 0 && lamps.Count == 0;

        void TickNight(float dt)
        {
            prompt = "";
            if (CaughtNightDeath()) return;
            stageClock += dt;
            TickPickups(dt);
            TickShadows(dt);
            TickLamps(dt);
            TickMining(dt, false);
            TickLampPlacement();
            // The last lamp went out, or one was set down again; during the first night's lesson, the dark matter the goal points at
            // came into a lamp's light or lost it.
            if (Day > 0 && (nightGoalUnlit != NoLampLeft || SiteLessonRuns && nightGoalDark is Vector3 marked && nightGoalDarkLit != InLampLight(marked))) NightObjective();
            if (TickBaseDoor() || TickShipDoor()) return; // in the base the night waits
            if (Day == 0) TickTutorialNight(dt);
            if (!EveningsOpenEnded && stageClock >= stageLength) EndNight(false);
        }

        /// <summary>Dawn: the night is over (the player chose to wait for dawn at the base, the dark knocked the player out, or without
        /// open-ended evenings its time ran out). Since 2026-11-06 there is no dawn panel and no build phase: the player stands at the base
        /// door and the next day begins at once. Every node not mined is gone: nothing of a day's ore or dark matter carries over. After the
        /// last planned day with the ship ready, the ignition starts instead; without it the days go on.</summary>
        public void EndNight(bool waitedAtBase)
        {
            if (Stage != CampaignStage.Night && Stage != CampaignStage.Base) return;
            if (Day == 0) RememberDayZeroFinished(); // the pause menu may offer to skip Day 0 from now on (V2Campaign.DayZeroSkip.cs)
            if (Stage == CampaignStage.Base) ui.HideBase();
            baseVisitFrom = CampaignStage.Off;
            CampaignEvents.RaisePhase("dawn", Day);
            CampaignEvents.RaiseDawn(Day, new CampaignCost(alloy, energy, dark), new CampaignCost(EarnedAlloy, EarnedEnergy, EarnedDark));
            ClearNight(false); // the day's sites go with its night; the new morning opens its own portals
            DismissStragglers(); // a death in the afternoon skips the night: the side quest's monsters may still stand
            ApplyDaylight();
            Objective("", null);
            PlacePlayer(DoorPoint);
            if (Day >= rules.days && CanIgnite) { Ignite(); return; }
            if (Day >= rules.days)
            {
                // The last planned day is over and the ship cannot leave yet: the days go on (the last day's wave again) until it can.
                ui.Flash(ArenaText.Pair($"回家还差：{StillToDo(true)}。飞船飞不起来，得再撑一天。",
                    $"Still needed to fly home: {StillToDo(false)}. The ship can't leave yet; hold out one more day."), 3.5f);
            }
            SaveStoryPhase(SavePhase.Morning); // the morning's save, before the new day's one-shot effects (V2Campaign.Save.cs)
            Stage = CampaignStage.Build; // StartNextWave begins a new day from this stage
            gm.CampaignStartDay();
        }

        void ClearNight(bool everything)
        {
            foreach (var s in shadows) if (s.view) Destroy(s.view.gameObject);
            shadows.Clear();
            shadowsRaised = 0;
            foreach (var l in lamps) if (l.view) Destroy(l.view.gameObject);
            lamps.Clear();
            for (int i = nodes.Count - 1; i >= 0; i--)
                if (everything || nodes[i].kind != NodeKind.Core) { if (nodes[i].view) Destroy(nodes[i].view.gameObject); nodes.RemoveAt(i); }
            regionShadows.Clear();
            shadowPlan.Clear(); shadowsPlanned = false;
            ClearSites(); // an afternoon or a night entered after this plans the day's sites again, where they stood (SettleSites)
            mining = null; mineProgress = 0f;
            if (everything) { ClearPickups(); lampStock = craftedLamps = 0; }
        }

        /// <summary>What the ship still needs before the ignition, in a list (the engine, the hull, the fuel tank, the fuel x/100; a step
        /// done drops out), in Chinese or in English.</summary>
        string StillToDo(bool chinese)
        {
            var parts = new List<string>();
            if (!engineFixed) parts.Add(chinese ? "修好引擎" : "the engine repaired");
            if (!armorFixed) parts.Add(chinese ? "修好船体" : "the hull repaired");
            if (!fuelTankFitted) parts.Add(chinese ? "装上燃料舱" : "the fuel tank fitted");
            if (!FuelFull) parts.Add(chinese ? $"燃料 {fuel}/{FuelTop}" : $"fuel {fuel}/{FuelTop}");
            if (chinese || parts.Count < 2) return string.Join("、", parts);
            return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        /// <summary>E beside the ship, in the afternoon or at night, opens the base on the rocket page (RequestBaseScreen), as the base door
        /// opens it on the workshop. True when the base opened this frame (the caller ends its tick there).</summary>
        bool TickShipDoor()
        {
            var p = gm.player;
            if (!p || mining != null || ShipGap(p.Position) >= ShipReach) return false;
            prompt = ArenaText.Pair($"按 {ArenaKeys.InteractKey} 查看飞船", $"Press {ArenaKeys.InteractKey} to check the ship");
            if (!EPressed) return false;
            RequestBaseScreen(BaseScreen.Rocket);
            return Stage == CampaignStage.Base;
        }

        /// <summary>How near the ship's footprint the player stands for its E (cells from its edge). The ship is a wall of
        /// ShipHalfLength x ShipHalfWidth round ShipCentre, so the player is measured from its edge rather than its centre.</summary>
        const float ShipReach = 2.4f;

        /// <summary>Cells from a point to the edge of the ship's footprint (0 on or inside it).</summary>
        static float ShipGap(Vector3 at)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(at.x - ShipCentre.x) - ShipHalfLength), dz = Mathf.Max(0f, Mathf.Abs(at.z - ShipCentre.z) - ShipHalfWidth);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>E at the base door, in the afternoon or at night, goes into the base (without open-ended evenings that clock waits while
        /// the panel is open). True when the base opened this frame (the caller ends its tick there).</summary>
        bool TickBaseDoor()
        {
            var p = gm.player;
            if (!p || mining != null || Query.Flat(p.Position - DoorPoint).magnitude >= 3.2f) return false;
            prompt = ArenaText.Pair($"按 {ArenaKeys.InteractKey} 进入基地", $"Press {ArenaKeys.InteractKey} to enter the base") + DoorLampNote();
            if (!EPressed) return false;
            OpenBase();
            return true;
        }

        /// <summary>At the base door in the afternoon, the way into the night, while lamps are in hand and some of tonight's sites have
        /// none: how many still have none, and that a lamp set down now lights at nightfall. Empty otherwise.</summary>
        string DoorLampNote()
        {
            if (Stage != CampaignStage.Dusk || Day < 1 || lampStock <= 0) return "";
            int unlit = 0;
            foreach (var site in sites) if (!SiteHasLamp(site)) unlit++;
            return unlit <= 0 ? ""
                : ArenaText.Pair($"。还有 {unlit} 处能量残留没放矿灯，天黑前放好，入夜它就会亮。", $". {unlit} sites of leftover energy still have no lamp: set one down before dark and it lights at nightfall.");
        }

        string NightHint()
        {
            if (Stage == CampaignStage.Dusk)
                return EveningsOpenEnded ? ArenaText.Pair("下午不会自己结束，想入夜时就回基地。", "No time limit: go back to base for the night.")
                    : ArenaText.Pair($"今天采到：合金 +{nightAlloy}", $"Mined today: alloy +{nightAlloy}");
            // At night the note names what a death would cost: everything gained since nightfall or the last base visit (the afternoon is kept).
            // That weapons pass through shadows is said where it shows, the first time a shot crosses one (RippleUnderFire).
            var risk = TonightsHaul;
            string atRisk = HaulAtRiskWords(risk.alloy, risk.energy, risk.dark);
            return atRisk + (EveningsOpenEnded ? ArenaText.Pair("想结束今晚，就回基地等待天亮。", "When you're done for the night, wait for dawn at the base.")
                : ArenaText.Pair($"今晚已采到合金 {nightAlloy}、暗物质 {nightDark}。", $"Tonight so far: {nightAlloy} alloy, {nightDark} dark matter."));
        }

        /// <summary>The night note's sentence about what a death would cost, naming only the currencies carried (none carried: empty).</summary>
        public static string HaulAtRiskWords(int alloy, int energy, int dark)
        {
            var zh = new List<string>();
            var en = new List<string>();
            if (alloy > 0) { zh.Add($"合金 {alloy}"); en.Add($"{alloy} alloy"); }
            if (energy > 0) { zh.Add($"异星能量 {energy}"); en.Add($"{energy} alien energy"); }
            if (dark > 0) { zh.Add($"暗物质 {dark}"); en.Add($"{dark} dark matter"); }
            if (en.Count == 0) return "";
            string english = en.Count == 1 ? en[0] : string.Join(", ", en.GetRange(0, en.Count - 1)) + " and " + en[en.Count - 1];
            return ArenaText.Pair($"现在倒下，会丢掉身上的{string.Join("、", zh)}，回到基地就能存下。",
                $"If you fall now, you lose the {english} you carry; reach the base to keep {(en.Count == 1 ? "it" : "them")}. ");
        }

        /// <summary>The notice of a death at night: what tonight's haul lost, naming only the currencies that were carried; with nothing
        /// carried, that nothing was lost.</summary>
        public static string NightDeathWords(int alloy, int energy, int dark)
        {
            var zh = new List<string>();
            var en = new List<string>();
            if (alloy > 0) { zh.Add($"合金 {alloy}"); en.Add($"{alloy} alloy"); }
            if (energy > 0) { zh.Add($"异星能量 {energy}"); en.Add($"{energy} alien energy"); }
            if (dark > 0) { zh.Add($"暗物质 {dark}"); en.Add($"{dark} dark matter"); }
            if (en.Count == 0)
                return ArenaText.Pair("你在黑暗中倒下了。今晚还没有采到、捡到东西，没有丢失。", "You fell in the dark. You had picked up nothing tonight, so nothing is lost.");
            return ArenaText.Pair($"你在黑暗中倒下了。今晚采到、捡到的全部丢失：{string.Join("、", zh)}",
                $"You fell in the dark. Everything mined or picked up tonight is lost: {string.Join(", ", en)}");
        }

        // ───── Lamps ─────

        void TickLampPlacement()
        {
            if (!FPressed || WorldMap.Active && WorldMap.Active.TrialActive) return;
            var p = gm.player;
            if (!p || !p.IsAlive) return;
            if (lampStock <= 0)
            {
                ui.Flash(ArenaText.Pair($"矿灯用完了。回基地，在火箭页还能造，今天每盏 {LampPrice.alloy} 合金。",
                    $"You're out of lamps. Craft more on the rocket page at the base: {LampPrice.alloy} alloy each today."));
                return;
            }
            Vector3 at = Query.Flat(p.Position + p.AimDirection.normalized * .8f);
            if (WorldMap.Active && (WorldMap.Active.IsWall(at, .4f) || !WorldMap.Active.Contains(at, .5f))) at = Query.Flat(p.Position);
            if (Stage == CampaignStage.Dusk) at = SiteLampSpot(p.Position, at);
            PlaceLamp(at);
            lampStock--;
            craftedLamps = Mathf.Min(craftedLamps, lampStock); // the free lamps go first
        }

        /// <summary>A lamp's light radius: rules.lampRadius, larger by the ship's night light (lampRadiusScale, since 2026-11-10). Its light,
        /// its glow in the darkness, the mining it allows and the shadows it scares all follow it.</summary>
        float LampRadius => rules.lampRadius * Mathf.Max(.1f, lampRadiusScale);

        void PlaceLamp(Vector3 at)
        {
            var lamp = new Lamp { position = at, region = RegionOf(at) };
            var root = new GameObject("Lamp").transform;
            root.SetParent(worldRoot, false);
            root.position = at;
            if (art && art.lampPrefab && Art.Enabled)
            {
                var model = Instantiate(art.lampPrefab, root);
                StripColliders(model);
                FitHeight(model.transform, 1.6f);
            }
            else if (!Art.Enabled) Whitebox.Build("lamp", root, "LampWhitebox"); // the whitebox table's lamp (2026-11-10)
            else
            {
                Box(root, "Post", new Vector3(0f, .6f, 0f), new Vector3(.18f, 1.2f, .18f), new Color(.3f, .3f, .32f));
                var head = Box(root, "Head", new Vector3(0f, 1.35f, 0f), new Vector3(.5f, .4f, .5f), new Color(1f, .9f, .55f));
                head.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var lightGo = new GameObject("LampLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            lamp.light = lightGo.AddComponent<Light>();
            lamp.light.type = LightType.Point; lamp.light.range = LampRadius * 1.15f; lamp.light.intensity = LampLightFull; lamp.light.color = new Color(1f, .9f, .7f);
            // At night a lamp gives light from the moment it is set down (the tutorial night's too). One set down in the afternoon
            // stands dark, its reach drawn faintly, and comes on at nightfall (LightLamps).
            lamp.lit = Stage != CampaignStage.Dusk;
            lamp.light.enabled = lamp.lit;
            lamp.view = root;
            lamps.Add(lamp);
            lamp.ring = LightWaveRing.Create(root, "LampEdge");
            lamp.ring.sparkleRate = 0f;
            DrawLampEdge(lamp);
            Fx.Ring(at, LampRadius, new Color(1f, .9f, .6f, lamp.lit ? 1f : .5f), .45f);
            if (lamp.lit || dayLampSaid) return;
            dayLampSaid = true;
            ui.Flash(ArenaText.Pair("矿灯放下了，天黑后它会自己亮起来。", "The lamp is set. It lights by itself at nightfall."), 3.5f);
        }

        /// <summary>Nightfall: the lamps set down in the afternoon come on.</summary>
        void LightLamps()
        {
            foreach (var lamp in lamps)
            {
                if (lamp.lit) continue;
                lamp.lit = true;
                if (lamp.light) lamp.light.enabled = true;
                DrawLampEdge(lamp);
                Fx.Ring(lamp.position, LampRadius, new Color(1f, .9f, .6f), .6f);
            }
        }

        // A lamp's own light only warms the ground round it (the darkness cut away is what shows its reach).
        const float LampLightFull = 1.5f;
        // The line at a light's edge: thin and faint, so it marks where the light ends without glowing.
        const float LightEdgeWidth = .16f, LightEdgeAlpha = .5f, LightEdgeGlow = .7f;
        // The ring's warm colour.
        static readonly Color LampEdgeWarm = new(1f, .9f, .7f, LightEdgeAlpha);

        /// <summary>The ring on the ground at the edge of a lamp's light: what stands inside it is lit, can be mined, and is out of the
        /// shadows' reach however many wait at its edge. A lamp set down by day and not lit yet shows its reach as a faint line.</summary>
        void DrawLampEdge(Lamp lamp)
        {
            lamp.drawnRadius = LampRadius;
            if (lamp.light) lamp.light.range = LampRadius * 1.15f;
            if (!lamp.ring) return;
            if (!lamp.lit)
            {
                lamp.ring.Draw(lamp.position, LampRadius, LightEdgeWidth, new Color(LampEdgeWarm.r, LampEdgeWarm.g, LampEdgeWarm.b, LightEdgeAlpha * .5f), LightEdgeGlow * .5f);
                return;
            }
            lamp.ring.Draw(lamp.position, LampRadius, LightEdgeWidth, LampEdgeWarm, LightEdgeGlow);
        }

        /// <summary>Each night frame: a ring drawn for another radius is drawn again, and a lamp's light flickers a little, as a flame
        /// does. Nothing wears a lamp down.</summary>
        void TickLamps(float dt)
        {
            for (int i = 0; i < lamps.Count; i++)
            {
                var lamp = lamps[i];
                if (!Mathf.Approximately(lamp.drawnRadius, LampRadius)) DrawLampEdge(lamp);
                if (lamp.light) lamp.light.intensity = LampLightFull * (1f + .05f * Mathf.Sin(Time.time * 9f + i));
            }
        }

        /// <summary>The ground point lies in a lamp's light or the base's: inside the ring drawn on the ground, where a node can be
        /// mined. A lamp set down by day lights nothing until nightfall. The player's own glow does not count: it neither holds shadows
        /// back nor lets the player mine.</summary>
        bool InLampLight(Vector3 p)
        {
            if (InBaseLight(p)) return true;
            float radius = LampRadius;
            foreach (var lamp in lamps)
                if (lamp.lit && Query.Flat(p - lamp.position).sqrMagnitude <= radius * radius) return true;
            return false;
        }
        bool InBaseLight(Vector3 p) => Query.Flat(p - BaseCentre).magnitude < rules.baseLightRadius;

        // ───── Nodes and mining ─────

        // Nodes keep this far apart and this far inside the campaign map's edge. The weapon crate's line toward the black hole ends
        // HoleKeepOut cells short of its centre and TrailRingGap outside its pull ring. A node's point is tried OreTriesPerSlice times
        // within its slice of the circle round the base before it may lie anywhere on the map.
        const float NodeSpacing = 2.6f, NodeEdgeMargin = 6f, HoleKeepOut = 7f, TrailRingGap = 3f;
        const int OreTriesPerSlice = 30;

        /// <summary>How far short of the black hole's centre the crate's line ends: outside its pull ring with TrailRingGap cells to
        /// spare, and never nearer than HoleKeepOut.</summary>
        float TrailHoleKeepOut
        {
            get
            {
                var map = WorldMap.Active;
                float ring = map && map.CampaignHole ? map.CampaignHole.GravityRadius : 0f;
                return Mathf.Max(HoleKeepOut, ring + TrailRingGap);
            }
        }

        /// <summary>Every afternoon the day's alloy ore surfaces round the base (kills drop none): rules.AfternoonOreNodes(day) nodes,
        /// so a day's alloy has a ceiling. They are scattered round the base (ScatterRoundBase), all up from the start and none with a
        /// marker: the player looks for them. The day's alloy is the table's (rules.afternoonAlloy, times the ship's afternoonOreScale),
        /// shared evenly by today's nodes with the remainder one each to the nodes farthest from the base (ShareAfternoonAlloy). Ore not
        /// mined stays into the night (where it needs lamp light) and is gone at dawn: nothing carries over to the next day.</summary>
        void SpawnAfternoonOre(int day)
        {
            if (HoleCentre is Vector3 standing) trailTarget = standing;
            int first = nodes.Count;
            ScatterRoundBase(NodeKind.Ore, rules.AfternoonOreNodes(day), day, 0);
            // The day's alloy, with the ship's ore bonus.
            ShareAfternoonAlloy(first, CampaignRules.AfternoonAlloyTotal(rules.afternoonAlloy, day, afternoonOreScale));
        }

        /// <summary>Lays count nodes of a kind round the base, one to each slice of the circle so that every direction holds some,
        /// between rules.nodeBaseClearance and rules.OreReachOn(day) cells out. A slice with no usable ground gives its node to open
        /// ground elsewhere in that ring, and anywhere on the map only once the ring has none.</summary>
        void ScatterRoundBase(NodeKind kind, int count, int day, int amount)
        {
            float near = rules.nodeBaseClearance, far = Mathf.Max(near + 4f, rules.OreReachOn(day));
            float turn = Random.value * Mathf.PI * 2f, slice = Mathf.PI * 2f / Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
                if (TryRingPoint(near, far, turn + i * slice, slice, out var at) || TryRingPoint(near, far, 0f, Mathf.PI * 2f, out at) || TryNodePoint(out at))
                    AddNode(kind, at, amount);
        }

        /// <summary>A random point for a node near to far cells from the base, in the slice of the circle that begins at from and is width
        /// wide (radians).</summary>
        bool TryRingPoint(float near, float far, float from, float width, out Vector3 at)
        {
            for (int attempt = 0; attempt < OreTriesPerSlice; attempt++)
            {
                // Uniform over the slice's area, so the nodes are no thicker near the base than further out.
                float a = from + Random.value * width, r = Mathf.Sqrt(Random.Range(near * near, far * far));
                at = BaseCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (OreSpotOk(at, 1.2f)) return true;
            }
            at = Vector3.zero;
            return false;
        }

        /// <summary>The day's alloy over the ore nodes placed from index first on: evenly, the remainder one each to the nodes farthest
        /// from the base, so the longer walk pays a little more. A node left with nothing (more nodes than alloy) is taken away again.</summary>
        void ShareAfternoonAlloy(int first, int total)
        {
            var today = new List<Node>();
            for (int i = first; i < nodes.Count; i++) if (nodes[i].kind == NodeKind.Ore) today.Add(nodes[i]);
            if (today.Count == 0) return;
            today.Sort((a, b) => Query.Flat(b.position - BaseCentre).sqrMagnitude.CompareTo(Query.Flat(a.position - BaseCentre).sqrMagnitude));
            var shares = CampaignRules.Split(total, today.Count);
            for (int i = 0; i < today.Count; i++)
            {
                today[i].amount = shares[i];
                if (shares[i] > 0) continue;
                if (today[i].view) Destroy(today[i].view.gameObject);
                nodes.Remove(today[i]);
            }
        }

        // Where the black hole stands, and once the hidden boss has turned the hole into ground, the place where it stood: the
        // afternoon's weapon crate lies on the line from the base toward it (V2Campaign.Crates.cs), and the morning's portals keep
        // clear of it. Set in StartRun and each afternoon while the hole stands (SpawnAfternoonOre); the story's save keeps it.
        Vector3? trailTarget;

        /// <summary>Ore nodes of today not mined yet: what is left of the day's alloy.</summary>
        int OreLeftToday { get { int n = 0; foreach (var node in nodes) if (!node.mined && node.kind == NodeKind.Ore) n++; return n; } }

        // A night ore node lies this far from its cluster's centre: beside the dark matter, inside the light of a lamp set at the cluster.
        const float NightOreFromCluster = 4f;

        /// <summary>The night's few ore nodes (rules.nightOreNodes of rules.OreYield(day) alloy; the night's nodes are mostly dark matter):
        /// each beside one of tonight's sites by turns (their centres; the clusters' on a night without sites), inside the light of a
        /// lamp set there, or at random on open ground when none has room.</summary>
        void SpawnNightOre(int day, List<Vector3> clusters)
        {
            if (day <= 0) return; // the tutorial night places its own
            int yield = rules.OreYield(day);
            for (int i = 0; i < rules.nightOreNodes; i++)
            {
                bool placed = false;
                if (clusters.Count > 0)
                {
                    Vector3 centre = clusters[i % clusters.Count];
                    float a = Random.value * Mathf.PI * 2f;
                    for (int attempt = 0; attempt < 8 && !placed; attempt++, a += Mathf.PI / 4f)
                    {
                        Vector3 at = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * NightOreFromCluster;
                        if (!OreSpotOk(at, 1f)) continue;
                        AddNode(NodeKind.Ore, at, yield);
                        placed = true;
                    }
                }
                if (!placed && TryNodePoint(out var free)) AddNode(NodeKind.Ore, free, yield);
            }
        }

        /// <summary>Only on a night without sites (no portal stood that morning; otherwise CrystalliseSites, V2Campaign.Portals.cs, lays
        /// the night's dark matter). Tonight's dark matter: rules.darkClusters clusters of rules.nodesPerCluster nodes, at most one per region of the campaign
        /// map, on open ground clear of the base. Since 2026-11-10 the night's dark matter is the table's (rules.nightDark; a night past it
        /// takes its last entry), shared evenly by tonight's nodes (ShareNightDark). Returns the clusters' centres (none on the tutorial
        /// night, which places its own).</summary>
        List<Vector3> SpawnDarkClusters()
        {
            int first = nodes.Count;
            var centres = PlaceDarkClusters();
            ShareNightDark(first, CampaignRules.ByDay(rules.nightDark, Day));
            return centres;
        }

        /// <summary>The night's dark matter over the dark matter nodes placed from index first on: evenly, the remainder one each to the
        /// first nodes. A node left with nothing (more nodes than dark matter) is taken away again.</summary>
        void ShareNightDark(int first, int total)
        {
            var tonight = new List<Node>();
            for (int i = first; i < nodes.Count; i++) if (nodes[i].kind == NodeKind.Dark) tonight.Add(nodes[i]);
            var shares = CampaignRules.Split(total, tonight.Count);
            for (int i = 0; i < tonight.Count; i++)
            {
                tonight[i].amount = shares[i];
                if (shares[i] > 0) continue;
                if (tonight[i].view) Destroy(tonight[i].view.gameObject);
                nodes.Remove(tonight[i]);
            }
            // Since 2026-11-10 the night's dark matter also carries the night's alien energy (rules.nightEnergy), shared the same way by
            // the nodes left.
            tonight.RemoveAll(node => node.amount <= 0);
            var energyShares = CampaignRules.Split(rules.NightEnergy(Day), tonight.Count);
            for (int i = 0; i < tonight.Count; i++) tonight[i].energy = energyShares[i];
        }

        List<Vector3> PlaceDarkClusters()
        {
            var centres = new List<Vector3>();
            if (Day == 0) return centres;
            var regionsLeft = new List<int>();
            for (int r = 0; r < RegionCount; r++) regionsLeft.Add(r);
            int cols = Mathf.Max(1, rules.regions.x);
            var taken = new List<int>();
            while (centres.Count < rules.darkClusters && regionsLeft.Count > 0)
            {
                // The night's clusters lie in regions that touch, so that after one is mined the next is a short walk on. Two regions
                // picked from the whole map could lie at its two ends, and the goal's marker then pointed right across it.
                int pick = Random.Range(0, regionsLeft.Count);
                if (taken.Count > 0)
                {
                    var touching = new List<int>();
                    for (int i = 0; i < regionsLeft.Count; i++)
                        foreach (int other in taken)
                            if (CampaignRules.RegionsTouch(regionsLeft[i], other, cols)) { touching.Add(i); break; }
                    if (touching.Count > 0) pick = touching[Random.Range(0, touching.Count)];
                }
                int region = regionsLeft[pick]; regionsLeft.RemoveAt(pick);
                var centre = RegionCentre(region, out var half);
                // A region whose ground cannot take a cluster gives its turn to another.
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    Vector3 at = FindOpen(centre + new Vector3(Random.Range(-half.x * .7f, half.x * .7f), 0f, Random.Range(-half.y * .7f, half.y * .7f)), 1.2f, 6f);
                    // Dark matter lies outside the base's light: a lamp has to be carried to it.
                    if (!OreSpotOk(at, 1.2f) || Query.Flat(at - BaseCentre).magnitude < rules.baseLightRadius + 4f) continue;
                    AddCluster(at);
                    centres.Add(at);
                    taken.Add(region);
                    break;
                }
            }
            return centres;
        }

        void AddCluster(Vector3 centre)
        {
            for (int n = 0; n < rules.nodesPerCluster; n++)
            {
                float a = n * Mathf.PI * 2f / rules.nodesPerCluster + Random.Range(-.3f, .3f);
                Vector3 at = FindOpen(centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.1f, .8f, 4f);
                if (WorldMap.Active && !WorldMap.Active.IsWalkable(at, .8f)) at = centre;
                AddNode(NodeKind.Dark, at, rules.darkPerNode);
            }
        }

        /// <summary>A random point for a node on open ground of the campaign map, clear of the base and of other nodes.</summary>
        bool TryNodePoint(out Vector3 at)
        {
            Vector2 half = MapHalfSize;
            float hx = Mathf.Max(1f, half.x - NodeEdgeMargin), hz = Mathf.Max(1f, half.y - NodeEdgeMargin);
            for (int attempt = 0; attempt < 40; attempt++)
            {
                at = new Vector3(Random.Range(-hx, hx), 0f, Random.Range(-hz, hz));
                if (OreSpotOk(at, 1.2f)) return true;
            }
            at = Vector3.zero;
            return false;
        }

        /// <summary>Ground a node may stand on: inside the campaign map, walkable (no terrain, hole or gravity ring), no quicksand, at least
        /// nodeBaseClearance from the base centre, clear of the nodes already out and, while the morning's sites show, off them.</summary>
        bool OreSpotOk(Vector3 at, float radius)
        {
            Vector2 half = MapHalfSize;
            if (Mathf.Abs(at.x) > half.x - 2f || Mathf.Abs(at.z) > half.y - 2f) return false;
            if (Query.Flat(at - BaseCentre).magnitude < rules.nodeBaseClearance) return false;
            var map = WorldMap.Active;
            if (map && (!map.IsWalkable(at, radius) || Quicksand.SpeedFactor(at) < .99f)) return false;
            foreach (var node in nodes) if (Query.Flat(node.position - at).sqrMagnitude < NodeSpacing * NodeSpacing) return false;
            // Nor on the sealed void ore of the hole's line (V2Campaign.Guide.cs).
            foreach (var sealedAt in sealedOre) if (Query.Flat(sealedAt - at).sqrMagnitude < NodeSpacing * NodeSpacing) return false;
            foreach (var sealedAt in sealedMapOre) if (Query.Flat(sealedAt - at).sqrMagnitude < NodeSpacing * NodeSpacing) return false;
            // Nor on one of the morning's sites while its leftover energy shows: tonight's dark matter forms there (V2Campaign.Portals.cs).
            foreach (var site in sites) if (site.view && Query.Flat(site.position - at).magnitude < site.radius + SiteKeepClear) return false;
            return true;
        }

        Node AddNode(NodeKind kind, Vector3 at, int amount, bool hidden = false)
        {
            var node = new Node { kind = kind, position = at, amount = amount, hidden = hidden, glint = Random.value * 6f };
            nodes.Add(node);
            if (!hidden) BuildNodeView(node);
            return node;
        }

        void BuildNodeView(Node node)
        {
            var kind = node.kind;
            var root = new GameObject(kind + "Node").transform;
            root.SetParent(worldRoot, false);
            root.position = node.position;
            root.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            // Void alloy is the alloy ore's model in the void's black and violet (VoidAlloyMaterial). The dark matter node is the void
            // crystal's model (DarkMatterNode.prefab): a black body with violet edges, a shape of its own beside the copper alloy ore.
            var prefab = !art || !Art.Enabled ? null
                : kind switch
                {
                    NodeKind.Ore or NodeKind.VoidAlloy => art.oreNodePrefab, NodeKind.Dark => art.darkNodePrefab, NodeKind.Core => art.darkCorePrefab,
                    _ => null
                };
            if (prefab)
            {
                var model = Instantiate(prefab, root);
                StripColliders(model);
                // The core, the story's last find, stands as tall as the player (1.8); the dark matter node is fitted by its height, the
                // alloy ore (and the void alloy on its model) by its footprint.
                if (kind == NodeKind.Core) FitHeight(model.transform, 1.8f);
                else if (kind == NodeKind.Dark)
                {
                    // The crystal's model stands on a pale slab of sand about a fifteenth of its height: it is fitted that much taller
                    // and sunk by the slab, so the slab lies under the ground and the crystal shows at about 1.5.
                    FitHeight(model.transform, DarkNodeHeight);
                    model.transform.position += Vector3.down * (DarkNodeHeight * DarkNodeSlab);
                }
                else FitFootprint(model.transform, 1.8f);
                if (kind == NodeKind.VoidAlloy) PaintVoidAlloy(model);
            }
            else if (kind == NodeKind.VoidAlloy) Whitebox.Build("voidalloy", root);
            // The whitebox (2026-11-10): the whitebox table's core, ore and dark matter node; the old boxes stay for the illustrated art
            // without a model (the core has none).
            else if (!Art.Enabled) Whitebox.Build(kind switch { NodeKind.Core => "core", NodeKind.Dark => "dark", _ => "ore" }, root);
            else if (kind == NodeKind.Core)
            {
                var core = Box(root, "Core", new Vector3(0f, .9f, 0f), new Vector3(.8f, .8f, .8f), new Color(.75f, .25f, 1f));
                core.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            }
            else
            {
                Box(root, "Rock", new Vector3(0f, .35f, 0f), new Vector3(1.4f, .7f, 1.1f), kind == NodeKind.Ore ? new Color(.45f, .4f, .36f) : new Color(.16f, .1f, .22f));
                Box(root, "Crystal", new Vector3(.15f, .9f, 0f), new Vector3(.35f, .9f, .35f), kind == NodeKind.Ore ? ResourceColours.Alloy : new Color(.55f, .15f, .85f));
            }
            node.view = root;
            node.top = TopOf(root, node.position.y + 1.5f);
        }

        // The dark matter node's height with its slab (DarkMatterNode.prefab, the void crystal's model) and the slab's share of it.
        const float DarkNodeHeight = 1.6f, DarkNodeSlab = .07f;

        /// <summary>The highest point of a view's renderers; fallback when it has none.</summary>
        static float TopOf(Transform view, float fallback)
        {
            bool any = false;
            float top = fallback;
            foreach (var r in view.GetComponentsInChildren<Renderer>())
            {
                top = any ? Mathf.Max(top, r.bounds.max.y) : r.bounds.max.y;
                any = true;
            }
            return top;
        }

        // ───── The names over the nodes near the player (V2WorldLabels) ─────

        /// <summary>How near the player a node must be for its name to show over it, in cells.</summary>
        public const float NodeNameReach = 6f;

        /// <summary>The name a node that can be mined shows over it (empty for the core, which has its own prompt).</summary>
        public static string NodeName(NodeKind kind) => kind switch
        {
            NodeKind.Ore => ArenaText.Pair("合金矿", "Alloy ore"),
            NodeKind.Dark => ArenaText.Pair("暗物质", "Dark matter"),
            NodeKind.VoidAlloy => ArenaText.Pair("虚空合金", "Void alloy"),
            _ => ""
        };

        /// <summary>The nodes that can be mined (surfaced, not mined, not the core) within reach of a point, nearest first, each with the
        /// point over its view where its name stands. Fills into, which it clears first; empty while the story is not out on the map.</summary>
        public void NodesNear(Vector3 from, float reach, List<(NodeKind kind, Vector3 top)> into)
        {
            into.Clear();
            if (!Running || Stage is not (CampaignStage.Tutorial or CampaignStage.Dusk or CampaignStage.Night)) return;
            foreach (var node in nodes)
            {
                if (node.mined || node.hidden || node.kind == NodeKind.Core || !node.view) continue;
                if (Query.Flat(node.position - from).sqrMagnitude > reach * reach) continue;
                into.Add((node.kind, new Vector3(node.position.x, node.top, node.position.z)));
            }
            if (into.Count < 2) return;
            sortFrom = from;
            into.Sort(NearerFirst);
        }

        static Vector3 sortFrom;
        static readonly System.Comparison<(NodeKind kind, Vector3 top)> NearerFirst =
            (a, b) => Query.Flat(a.top - sortFrom).sqrMagnitude.CompareTo(Query.Flat(b.top - sortFrom).sqrMagnitude);

        static Material voidAlloyMaterial;

        /// <summary>The alloy ore's model in the void's colours: near-black rock with violet light in its veins, the same texture as the
        /// alloy ore so it reads as its void kind. One material, made from the model's own the first time.</summary>
        static void PaintVoidAlloy(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!voidAlloyMaterial && r.sharedMaterial)
                {
                    voidAlloyMaterial = new Material(r.sharedMaterial) { name = "VoidAlloyNode" };
                    voidAlloyMaterial.SetColor("_BaseColor", new Color(.2f, .12f, .3f));
                    if (r.sharedMaterial.HasProperty("_BaseMap")) voidAlloyMaterial.SetTexture("_EmissionMap", r.sharedMaterial.GetTexture("_BaseMap"));
                    voidAlloyMaterial.SetColor("_EmissionColor", new Color(.55f, .14f, .95f));
                    voidAlloyMaterial.EnableKeyword("_EMISSION");
                    voidAlloyMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                if (!voidAlloyMaterial) continue;
                var materials = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++) materials[i] = voidAlloyMaterial;
                r.sharedMaterials = materials;
            }
        }

        static void FitHeight(Transform model, float height)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            if (bounds.size.y > .01f) model.localScale *= height / bounds.size.y;
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            var parent = model.parent ? model.parent.position : Vector3.zero;
            model.position += new Vector3(parent.x - bounds.center.x, parent.y - bounds.min.y, parent.z - bounds.center.z);
        }

        // ───── For automated checks ─────
        public int ShadowCount => shadows.Count;
        /// <summary>Shadows the night raised, those the light has burned away included.</summary>
        public int ShadowsRaised => shadowsRaised;
        public int LampCount => lamps.Count;
        public Vector3 LampPosition(int index) => lamps[index].position;
        public int OverrunRegions { get { int n = 0; foreach (var pair in regionShadows) if (pair.Value >= rules.overrunShadows) n++; return n; } }
        /// <summary>Nodes of a kind that can be mined now (surfaced and not mined).</summary>
        public int NodesLeft(NodeKind kind) { int n = 0; foreach (var node in nodes) if (!node.mined && !node.hidden && node.kind == kind) n++; return n; }
        /// <summary>How near the goal's marker the player must be for the goal to say "right here": on a node that can be mined, the mine
        /// range (E does nothing farther out); anywhere else 3 cells.</summary>
        public float MarkerReach(Vector3 marker)
        {
            var node = NearestNode(marker, .5f);
            return node != null && node.kind != NodeKind.Core ? Mathf.Min(3f, rules.mineRange) : 3f;
        }

        public bool TryNearestNode(NodeKind kind, Vector3 from, out Vector3 at)
        {
            at = Vector3.zero; float best = float.MaxValue; bool found = false;
            foreach (var node in nodes)
            {
                if (node.mined || node.hidden || node.kind != kind) continue;
                float d = Query.Flat(node.position - from).sqrMagnitude;
                if (d < best) { best = d; at = node.position; found = true; }
            }
            return found;
        }

        Node NearestNode(Vector3 p, float range)
        {
            Node best = null; float bestDistance = range;
            foreach (var node in nodes)
            {
                if (node.mined || node.hidden) continue;
                float d = Query.Flat(node.position - p).magnitude;
                if (d < bestDistance) { best = node; bestDistance = d; }
            }
            return best;
        }

        /// <summary>Hold E next to a node to mine it. At night the node must stand in lamp or base light; in the afternoon any node can be mined.</summary>
        void TickMining(float dt, bool dusk)
        {
            var p = gm.player;
            if (!p || !p.IsAlive) { mining = null; return; }
            var node = NearestNode(p.Position, rules.mineRange);
            if (node == null || node.kind == NodeKind.Core) { if (mining != null) { mining = null; mineProgress = 0f; } if (Stage != CampaignStage.Night) prompt = ""; return; }
            bool lit = dusk || InLampLight(node.position);
            string what = node.kind switch
            {
                NodeKind.Ore => ArenaText.Pair($"合金矿（+{node.amount}）", $"alloy ore (+{node.amount})"),
                NodeKind.VoidAlloy => ArenaText.Pair($"虚空合金（+{node.amount}）", $"void alloy (+{node.amount})"),
                _ when node.energy > 0 => ArenaText.Pair($"暗物质（+{node.amount}，异星能量 +{node.energy}）", $"dark matter (+{node.amount}, alien energy +{node.energy})"),
                _ => ArenaText.Pair($"暗物质（+{node.amount}）", $"dark matter (+{node.amount})")
            };
            if (!lit)
            {
                prompt = lampStock > 0
                    ? ArenaText.Pair($"太黑了，先按 {ArenaKeys.LampKey} 放一盏矿灯", $"It's too dark. Press {ArenaKeys.LampKey} to set down a lamp first")
                    : ArenaText.Pair($"太黑了，手里也没有矿灯。回基地，在火箭页造一盏（今天 {LampPrice.alloy} 合金）",
                        $"It's too dark, and you have no lamps left. Craft one on the rocket page at the base ({LampPrice.alloy} alloy today)");
                mining = null; mineProgress = 0f;
                return;
            }
            if (!EHeld) { prompt = ArenaText.Pair($"按住 {ArenaKeys.InteractKey} 采集{what}", $"Hold {ArenaKeys.InteractKey} to mine {what}"); mining = null; mineProgress = 0f; return; }
            if (mining != node) { mining = node; mineProgress = 0f; }
            mineProgress += dt / Mathf.Max(.05f, rules.mineSeconds);
            prompt = ""; // the mining bar shows the progress (V2CampaignUi.Feedback.cs)
            if (Random.value < dt * 12f) Fx.Pop(node.position + Vector3.up * Random.Range(.4f, 1.2f), node.kind == NodeKind.Ore ? ResourceColours.Alloy : ResourceColours.Dark, .5f);
            if (mineProgress < 1f) return;
            CompleteMining(node);
        }

        void CompleteMining(Node node)
        {
            node.mined = true; mining = null; mineProgress = 0f;
            if (node.kind == NodeKind.Ore)
            {
                Gain(new CampaignCost(node.amount));
                if (Stage is CampaignStage.Night or CampaignStage.Dusk) nightAlloy += node.amount;
                ui.ShowGain(1, node.amount, node.position);
            }
            else if (node.kind == NodeKind.VoidAlloy) MinedVoidAlloy(node.amount); // V2Campaign.Void.cs
            else
            {
                Gain(new CampaignCost(0, node.energy, node.amount));
                nightDark += node.amount;
                ui.ShowGain(2, node.amount, node.position);
                if (node.energy > 0) ui.ShowGain(0, node.energy, node.position + Vector3.up * .9f);
            }
            Fx.Burst(node.position + Vector3.up, Vector3.up, node.kind == NodeKind.Ore ? ResourceColours.Alloy : ResourceColours.Dark, 12, 7f, 360f, .35f);
            if (node.view) Destroy(node.view.gameObject);
            OnTutorialMined(node.kind);
            NoteMinedForTeaching(node.kind); // the first afternoon's ore sentence, the first night's lesson (V2Campaign.Portals.cs)
            // The goal's count and marker move on to what is left (each returns at once outside its own stage).
            AfternoonObjective();
            NightObjective();
        }

        // ───── Shadows (how they rise and move: V2Campaign.Shadows.cs) ─────

        // Nights 0 to TouchHintNights say once what to do about a shadow's touch, at the first touch of the night; the night that said
        // it last, or -1.
        const int TouchHintNights = 2;
        int touchSaidNight = -1;

        /// <summary>A shadow's touch costs a share of the player's max HP; the touch that empties it kills (since 2026-11-06 the night kills:
        /// the player falls, loses tonight's haul and wakes at the base for the next day, see NightDeath). On nights 0 to TouchHintNights
        /// the first touch of the night also says what to do: back into the light, with the sprint key (the tutorial night's shadows are a
        /// little slower than a walk and never put a light out; since 2026-11-22 no shadow is faster than a walk, rules.shadowChaseFactor).</summary>
        void HitPlayerAtNight(Shadow s)
        {
            var p = gm.player;
            if (!p.IsAlive || knockedOut) return;
            // A tutorial night shadow's touch takes a share of a normal one (rules.tutorialShadowHitScale).
            float hit = Mathf.Max(1f, p.maxHp * rules.shadowHitShare * (s.tutorial ? rules.tutorialShadowHitScale : 1f));
            if (Day <= TouchHintNights && touchSaidNight != Day)
            {
                touchSaidNight = Day;
                string key = ArenaKeys.SprintKey;
                ui.Flash(Day == 0
                    ? ArenaText.Pair($"影子碰到你了。回到灯光里，它们就碰不到你；按住 {key} 冲刺能回得更快。",
                        $"A shadow touched you. Get back into the light and they can't reach you; hold {key} to sprint there faster.")
                    : ArenaText.Pair($"影子碰到你了。它们比你走得稍慢，回到灯光里就碰不到你；按住 {key} 冲刺能回得更快。",
                        $"A shadow touched you. They are a little slower than your walk: get back into the light and they can't reach you; hold {key} to sprint there faster."), 4.5f);
            }
            gm.hud?.FlashDamage();
            gm.Shake(.18f);
            V3WorldAudio.Instance?.Play(ArenaWorldCue.PlayerHit, p.Position, .7f);
            p.ReceiveDamage(new DamageInfo { amount = hit, source = DamageSource.Hit, knockDir = Query.Flat(p.Position - s.position).normalized });
        }

        /// <summary>GameManager asks before a dead player loses the run: a death on Day 0's walk, in the afternoon or at night is the
        /// campaign's (NightDeath); a death in the morning or in the final battle still ends the run. Once the Tyrant has fallen the battle
        /// is won, so a player who fell in the same moment, or falls on the way to the core, gets up again.</summary>
        public bool CatchesPlayerDeath() => Running && (knockedOut || Stage is CampaignStage.Tutorial or CampaignStage.Dusk or CampaignStage.Night or CampaignStage.Core);

        bool CaughtNightDeath()
        {
            if (knockedOut) return true;
            if (!gm.player || gm.player.IsAlive) return false;
            StartCoroutine(NightDeath());
            return true;
        }

        // Seconds a player woken on Day 0's walk cannot be hit, so that monsters of the first fight standing near do not drop them again at once.
        const float TutorialWakeGrace = 2f;

        /// <summary>Died on Day 0's walk, in the afternoon or at night. At night the player lies in the dark while the death animation
        /// plays, everything mined or picked up tonight is lost (the base's stock, the rooms and the ship stay), and the player wakes at the
        /// base for the dawn. In the afternoon nothing is lost: after the same pause the player gets up at the base door and the afternoon
        /// goes on. On Day 0's walk nothing is lost either: the player gets up where the step being taught began (tutWake), and that step
        /// goes on as it stood, its spotlight, its marker and the first fight's monsters still there. After the Tyrant's fall the player
        /// gets up on the spot, with the core still to be taken.</summary>
        IEnumerator NightDeath()
        {
            knockedOut = true;
            mining = null; mineProgress = 0f;
            // The afternoon can hold a fight (the black hole's side quest, the void trial behind its gate), and Day 0's walk its first fight.
            bool afternoon = Stage == CampaignStage.Dusk, walk = Stage == CampaignStage.Tutorial, won = Stage == CampaignStage.Core;
            // Only what comes in after nightfall is tonight's haul (see Gain), so the afternoon loses nothing here; the walk is not touched.
            var lost = walk || won ? default(CampaignCost) : LoseHaul(rules.nightDeathLoss);
            // Only a death at night is a night death, which the analytics count as the day's night_death. The sheet has no column for
            // falls in the afternoon, on the walk or beside the core.
            bool night = !afternoon && !walk && !won;
            if (night) CampaignEvents.RaiseNightDeath(lost, Day);
            ui.Flash(walk
                ? ArenaText.Pair("你倒下了，但什么都没有丢。你在这一步开始的地方醒来，教学从这里继续。",
                    "You fell, but nothing is lost. You wake where this step began, and the tutorial goes on from here.")
                : won
                ? ArenaText.Pair("你倒下了，但暴虐君王已经被你打败。站起来，去拿暗物质核心。",
                    "You fell, but the Tyrant King is already beaten. Get up and take the dark matter core.")
                : afternoon
                ? ArenaText.Pair("你在下午倒下了。在基地醒来，什么都没丢，下午还在继续。",
                    "You fell in the afternoon. You wake at the base with nothing lost, and the afternoon goes on.")
                : NightDeathWords(lost.alloy, lost.energy, lost.dark), 5f);
            if (night) Say(Line.K01); // its line says tonight's haul is lost, which only a death at night does
            // The pause holds this wait: the dawn that follows it starts the morning, which would close the pause menu with nobody at the keys.
            for (float left = rules.nightDeathSeconds; left > 0f;)
            {
                yield return null;
                if (gm.RunPhase != ArenaUiState.Paused) left -= Time.unscaledDeltaTime;
            }
            var p = gm.player;
            if (p) p.ResetForSpawn(); // full HP, standing again (the death pose resets with the new spawn)
            knockedOut = false;
            if (walk && Stage == CampaignStage.Tutorial)
            {
                PlacePlayer(tutWake);
                if (p) p.ProtectFor(TutorialWakeGrace);
                yield break;
            }
            if (won && Stage == CampaignStage.Core)
            {
                if (p) PlacePlayer(p.Position); // the open ground nearest to where the player fell
                yield break;
            }
            if (afternoon && Stage == CampaignStage.Dusk)
            {
                PlacePlayer(DoorPoint);
                AfternoonObjective();
                yield break;
            }
            if (Stage is CampaignStage.Dusk) Stage = CampaignStage.Night; // EndNight takes it from the night
            if (AskBeforeDawnIgnites()) yield break; // a dawn that starts the ignition asks first (V2Campaign.IgniteAsk.cs)
            EndNight(false);
        }

        // ───── The darkness overlay ─────

        // Only lights this close to the player are drawn: on the large map the overlay's light budget goes to what can be on screen.
        const float DarknessLightReach = 40f;

        void UpdateDarkness()
        {
            if (!darkness) return;
            enhancementPulse = Mathf.Max(0f, enhancementPulse - Time.unscaledDeltaTime);
            bool show = darknessLevel > .001f && Stage is CampaignStage.Dusk or CampaignStage.Night or CampaignStage.Base;
            darkness.SetActive(show || enhancementPulse > 0f);
            if (!show && enhancementPulse <= 0f) return;
            darkness.BeginFrame(darknessLevel, Mathf.Clamp01(enhancementPulse) * .35f);
            // A lamp's light and the base's are flat discs that end at their ring. A lamp set down by day and not lit yet only shows where
            // it stands.
            foreach (var lamp in lamps)
                if (lamp.lit) darkness.AddLight(lamp.position, LampRadius, 1f, true);
                else darkness.AddLight(lamp.position, 1.2f, .35f);
            darkness.AddLight(BaseCentre, rules.baseLightRadius, 1f, true);
            Vector3 eye = gm.player ? Query.Flat(gm.player.Position) : BaseCentre;
            if (gm.player) darkness.AddLight(gm.player.Position, rules.playerGlowRadius, .7f);
            AddSiteLights(eye); // the morning's sites glow through the afternoon's fading light (V2Campaign.Portals.cs)
            foreach (var node in nodes)
            {
                if (node.mined || node.hidden) continue;
                node.glint += Time.unscaledDeltaTime;
                if (Query.Flat(node.position - eye).sqrMagnitude > DarknessLightReach * DarknessLightReach) continue;
                float pulse = .25f + .2f * Mathf.Sin(node.glint * (node.kind == NodeKind.Ore ? 2.3f : 1.6f));
                darkness.AddLight(node.position, node.kind == NodeKind.Ore ? 1f : 1.4f, node.kind == NodeKind.Core ? .9f : pulse);
            }
            // Shadows cut no light into the dark: outside a light only their dim eyes show (V2Campaign.Shadows.cs).
            if (regionDarkness == null || regionDarkness.Length != RegionCount) regionDarkness = new float[RegionCount];
            var extra = regionDarkness;
            for (int r = 0; r < extra.Length; r++) extra[r] = rules.crowdedDarkness * Mathf.Clamp01(ShadowsIn(r) / (float)rules.overrunShadows);
            darkness.SetRegions(rules.regions.x, rules.regions.y, extra, CampaignBounds);
            darkness.EndFrame();
        }
    }
}

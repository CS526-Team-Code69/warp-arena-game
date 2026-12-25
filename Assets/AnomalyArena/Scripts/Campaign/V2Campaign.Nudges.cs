using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// What the afternoon reminds the player of before the night, so that the lamps and the base's fortification are found: the
    /// afternoon's goal adds a sentence for each while it is wanted (AfternoonObjective, V2Campaign.Night.cs), and on the base page the
    /// lamp button and the fortify button breathe while they are wanted and the stock pays (V2CampaignUi.Nudges.cs).
    /// Lamps are wanted from Day 1, once the first night at the sites has been played, while the ship's room can make them, the
    /// player has fewer lamps than tonight has sites (V2Campaign.Portals.cs) and the tank would not be full by the last planned night
    /// without more of them (FuelAhead): dark matter has no use but the fuel, and a lamp costs a quarter of the day's alloy. A
    /// fortification is wanted from Day 1 below the top level, unless tonight ends with the ignition (LastDayInReach), after which
    /// nothing attacks the base: until the base has been fortified once, while the base has lost more than FortifyHurtShare of its HP, or
    /// while the last morning cost it more than MorningLossShare of its max HP: the afternoon's repair hides a morning's loss, and the raids grow faster than the base, so a reminder that waited
    /// for the HP to stay down came a morning too late, and the next morning could not be won from its save.
    /// </summary>
    public sealed partial class V2Campaign
    {
        const float FortifyHurtShare = .25f, MorningLossShare = .2f;

        // The base's HP as the day's first wave began, and what the last morning took from it (saved with the run).
        float dawnBaseHp = -1f, lastMorningLoss;

        /// <summary>What the last morning took from the base's HP (0 before the first morning ends).</summary>
        public float LastMorningLoss => lastMorningLoss;

        /// <summary>StartNextWave: a new day's first wave begins.</summary>
        void NoteDawnBase() => dawnBaseHp = BaseHp;

        /// <summary>BeginDusk, before the afternoon's repair: what the morning took.</summary>
        void NoteMorningLoss()
        {
            if (dawnBaseHp >= 0f) lastMorningLoss = Mathf.Max(0f, dawnBaseHp - BaseHp);
            dawnBaseHp = -1f;
        }

        /// <summary>Checks: the last morning took this much from the base.</summary>
        public void DebugMorningLoss(float hp) => lastMorningLoss = Mathf.Max(0f, hp);

        /// <summary>The night's lamps are short: from Day 1, once the first night at the sites has been played (the player knows what
        /// a site is), while the ship's room can make lamps and tonight has more sites than the player has lamps, in hand and set down
        /// (V2Campaign.Portals.cs: each of the morning's portals leaves a site), and the tank would not be full by the last planned
        /// night without more of them.</summary>
        public bool LampsWanted => Running && rules && Day >= 1 && LampsCraftable && siteNightTaught && LampsHeld < sites.Count
                                   && FuelAhead(true) < FuelTop;

        /// <summary>The lamps the player has for tonight: in hand and already set down.</summary>
        public int LampsHeld => lampStock + lamps.Count;
        // The lamps in hand and those set down, as one number that changes whenever either does (the goal names both).
        int LampCountKey => lampStock * 1000 + lamps.Count;

        // The dark matter that lamps light, for FuelAhead: on the nights behind with the day's free ones, tonight with those held, and
        // from tomorrow to the last planned night with the free ones. Worked out again when the day, the lamps or the rules change.
        CampaignRules litRules;
        int litDay = -1, litLamps = -1, litBehind, litTonight, litAhead;

        /// <summary>The dark matter for the fuel if the player goes on as so far and makes no more lamps: what is in the tank and in hand,
        /// and of what the lamps will still light the share the player had brought home before tonight of what the free ones lit until then.
        /// toTheEnd: every night to the last planned one; otherwise tonight's alone.</summary>
        float FuelAhead(bool toTheEnd)
        {
            if (litRules != rules || litDay != Day || litLamps != LampsHeld)
            {
                litRules = rules; litDay = Day; litLamps = LampsHeld;
                litBehind = rules.nodesPerCluster * rules.darkPerNode; // Day 0's night
                for (int day = 1; day < Day; day++) litBehind += rules.DarkLitOn(day, rules.dailyFreeLamps);
                litTonight = rules.DarkLitOn(Day, litLamps);
                litAhead = 0;
                for (int day = Day + 1; day <= rules.days; day++) litAhead += rules.DarkLitOn(day, rules.dailyFreeLamps);
            }
            int held = fuel + Dark, tonight = litTonight;
            if (Stage == CampaignStage.Night || Stage == CampaignStage.Base && baseVisitFrom == CampaignStage.Night)
            {
                // By night, what still stands: the rest of tonight's is in hand or lost.
                tonight = 0;
                foreach (var node in nodes) if (!node.mined && node.kind == NodeKind.Dark) tonight += node.amount;
            }
            float pace = litBehind > 0 ? Mathf.Clamp01((float)(held - nightDark) / litBehind) : 1f;
            return held + pace * (tonight + (toTheEnd ? litAhead : 0));
        }

        /// <summary>Tonight can end with the ignition: the last planned day has come, the alloy in hand and in today's ore pays for what
        /// the ship still lacks, and tonight's dark matter fills the tank (FuelAhead). Nothing attacks the base after that.</summary>
        public bool LastDayInReach
        {
            get
            {
                if (!Running || !rules || Day < rules.days) return false;
                int parts = 0, ore = 0;
                foreach (var part in shipParts) if (!PartDone(part.kind)) parts += rules.ShipPartPrice(part.kind).alloy;
                foreach (var node in nodes) if (!node.mined && node.kind == NodeKind.Ore) ore += node.amount;
                return parts <= Alloy + ore && FuelAhead(false) >= FuelTop;
            }
        }

        /// <summary>A fortification is worth pointing at: from Day 1 below the top level, until the base is fortified once, while it
        /// has lost more than FortifyHurtShare of its HP, or while the last morning cost it more than MorningLossShare of its max HP;
        /// not on a day that can end with the ignition (LastDayInReach).</summary>
        public bool FortifyWanted => Running && rules && Day >= 1 && FortifyPrice != null
                                     && (FortifyLevel <= 1 || BaseHp < BaseMaxHp * (1f - FortifyHurtShare)
                                         || lastMorningLoss > BaseMaxHp * MorningLossShare)
                                     && !LastDayInReach;

        // What the afternoon's goal named when it was last written, and the numbers it gave: the lamps held and the base's level, which
        // sets the fortification's price and HP (TickDusk writes the goal again when any of them changes).
        bool goalNamesLamps, goalNamesFortify;
        int goalLampStock = -1, goalFortifyLevel = -1;

        /// <summary>The afternoon goal with a sentence added for each thing wanted, after a full stop so the goal plate shows them under the
        /// goal (V5StoryGoal). A goal that already ends a sentence (the crate's) is not given a second full stop. The goal as it was when
        /// nothing is wanted.</summary>
        string WithAfternoonNudges(string goal)
        {
            goalNamesLamps = LampsWanted;
            goalNamesFortify = FortifyWanted;
            goalLampStock = LampCountKey;
            goalFortifyLevel = FortifyLevel;
            var sentences = new System.Collections.Generic.List<string>();
            if (goalNamesLamps)
                sentences.Add(ArenaText.Pair($"今晚有 {sites.Count} 处会结出暗物质，矿灯已放下 {lamps.Count} 盏、手里 {lampStock} 盏。想多照几处，就回基地在火箭页造矿灯，今天每盏 {LampPrice.alloy} 合金。",
                    $"{sites.Count} sites will form dark matter tonight; lamps: {lamps.Count} set down, {lampStock} in hand. To light more, craft lamps on the rocket page: {LampPrice.alloy} alloy each today."));
            if (goalNamesFortify && FortifyPrice is CampaignCost price)
                sentences.Add(ArenaText.Pair($"基地可以加固：在整备页顶部花 {price.alloy} 合金，基地生命上限 {FortifyHpNow:0} → {FortifyHpNext:0}。",
                    $"The base can be fortified at the workshop page's top: {price.alloy} alloy for max HP {FortifyHpNow:0} → {FortifyHpNext:0}."));
            if (sentences.Count == 0) return goal;
            string gap = ArenaText.Pair("", " ");
            bool ended = goal.EndsWith("。") || goal.EndsWith(".");
            return goal + (ended ? gap : ArenaText.Pair("。", ". ")) + string.Join(gap, sentences);
        }

        /// <summary>TickDusk: the lamps were made or the base fortified (or the other way round), so the goal is written again.</summary>
        bool AfternoonNudgesChanged => goalNamesLamps != LampsWanted || goalNamesFortify != FortifyWanted
                                       || goalNamesLamps && goalLampStock != LampCountKey || goalNamesFortify && goalFortifyLevel != FortifyLevel;
    }
}

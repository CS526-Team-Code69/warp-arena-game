using System;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// What one save slot holds, written as JSON (JsonUtility) by ArenaSaves. summary is what the title's save windows show; run is what
    /// both modes keep (the player's progression, skills, weapons, HP and stamina, the waves fought and the map laid); story or open holds
    /// the mode's own part, and the other part stays at its defaults. A save is the state just before a phase (story) or a wave (open
    /// mode) begins, so continuing it goes through that entry again. version says how the fields are meant: a build does not read a save
    /// of a later version than its own, and brings an earlier one up to its own as it reads it (Upgrade).
    /// Version 2: the story's base has no rooms and no shield, the ship is three parts bought once each, and the fuel counts dark matter.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public SaveSummary summary = new();
        public RunSave run = new();
        public StorySave story = new();
        public OpenSave open = new();

        /// <summary>Brings a save of an earlier version up to this build's meaning of its fields (ArenaSaves.Load calls it as it reads a
        /// slot): a version 1 story part is converted (StorySave.FromVersion1) and its summary's fuel with it. An open-mode save has nothing
        /// to convert.</summary>
        public void Upgrade()
        {
            if (version < 2)
            {
                story?.FromVersion1();
                if (summary is { mode: SaveMode.Story } && story != null)
                {
                    summary.fuel = Mathf.Max(0, summary.fuel) * StorySave.DarkPerOldFuelUnit;
                    summary.fuelMax = Mathf.Max(0, summary.fuelMax) * StorySave.DarkPerOldFuelUnit;
                    summary.fuelTank = story.fuelTank;
                }
            }
            version = CurrentVersion;
        }
    }

    /// <summary>What a run of either mode keeps.</summary>
    [Serializable]
    public sealed class RunSave
    {
        // the progression (RunProgression)
        public int level = 1;
        public float xp, energy;
        public bool energyUnlocked, voidEnergy, voidBadge;
        public RunStats stats = new();
        /// <summary>Stat cards drawn in a row below their wave band's high tier (the rarity pity).</summary>
        public int statCardPity;
        /// <summary>The wave the card draws are banded by.</summary>
        public int draftWave;
        /// <summary>Card picks banked, in order (true: stat cards only).</summary>
        public bool[] bankedPicks = Array.Empty<bool>();
        /// <summary>The upgrade cards taken, in order (RunProgression.TakenCards); empty in a save from before the list was kept.</summary>
        public TakenCard[] cardsTaken = Array.Empty<TakenCard>();

        // the skills (SkillLoadout), one entry per slot: the SkillId, -1 for an empty slot
        public int[] skills = { -1, -1, -1 };
        public int[] skillLevels = { 1, 1, 1 };
        public int skillCardPity;

        // the weapons (RunWeapons)
        public WeaponSave[] hand = { new(), new() };
        public WeaponSave[] auto = { new(), new() };
        public int activeHand;

        // the player
        public float hp, stamina = 1f;

        // the waves and the map
        /// <summary>The last wave fought, 0-based (WaveManager.WaveIndex); -1 before the first.</summary>
        public int waveIndex = -1;
        public int kills;
        /// <summary>Seconds of fighting so far (GameManager.Elapsed).</summary>
        public float elapsed;
        /// <summary>The map laid, by its place in WorldMap.biomes; -1 when unknown.</summary>
        public int mapIndex = -1;
        public bool trialWon;
        /// <summary>The open mode's first sight of a black hole has passed in this run (its warning was shown). The key keeps the name
        /// it had when that sight played a cutscene, so older saves read the same.</summary>
        public bool holeIntroDone;
    }

    /// <summary>One weapon slot; held is false for an empty one.</summary>
    [Serializable]
    public sealed class WeaponSave
    {
        public bool held;
        public WeaponForm form;
        public int variant;
        public bool revealed;
        public UpgradeAxis axes;
        public int mk = 1;
        public ElementKind element;
        public bool builtInElement;
        /// <summary>The story mode's void enchant is on this weapon.</summary>
        public bool voidEnchant;

        public static WeaponSave Of(RunWeapon weapon, bool voidEnchant = false) => weapon == null ? new WeaponSave() : new WeaponSave
        {
            held = true, form = weapon.form, variant = weapon.variant, revealed = weapon.revealed, axes = weapon.axes, mk = weapon.mk,
            element = weapon.element, builtInElement = weapon.builtInElement, voidEnchant = voidEnchant,
        };

        /// <summary>The weapon to put back, or null for an empty slot. Its clip is filled where it is put (RunWeapons.RestoreSlots).</summary>
        public RunWeapon ToWeapon() => !held ? null : new RunWeapon
        {
            form = form, variant = variant, revealed = revealed, axes = axes, mk = Mathf.Max(1, mk), element = element, builtInElement = builtInElement,
        };
    }

    /// <summary>One map black hole: where it stands, its feeds and its phase.</summary>
    [Serializable]
    public sealed class HoleSave
    {
        public Vector3 position;
        public int feeds;
        public HolePhase phase;
        public int openedWave;
        public int wavesLeft = 3;

        public static HoleSave Of(BlackHole hole) => !hole ? new HoleSave() : new HoleSave
        {
            position = hole.Centre, feeds = hole.Feeds, phase = hole.Phase, openedWave = hole.OpenedWave, wavesLeft = hole.WavesLeft,
        };
    }

    /// <summary>The story mode's own part of a save, taken just before the saved phase's entry.</summary>
    [Serializable]
    public sealed class StorySave
    {
        /// <summary>V2Campaign.Day when the save was taken. A morning is saved as the night before ends, so for a morning it is the day
        /// before the one that begins (the entry counts it up).</summary>
        public int day;
        public SavePhase phase;
        public bool overtime;
        public int waveOfDay;
        /// <summary>The terrain's seed (V2Campaign.MapSeed): the same seed on the same map lays the same terrain and black hole.</summary>
        public int mapSeed;

        // the currencies, the drops lying on the ground counted as picked up
        public int alloy, energy, dark, earnedAlloy, earnedEnergy, earnedDark;
        public int lampStock, nightAlloy, nightDark;
        /// <summary>Lamps of lampStock that the player crafted (kept from day to day; the rest are the day's free ones). -1 in a save
        /// made before the two were told apart: every lamp it holds is kept.</summary>
        public int craftedLamps = -1;
        public int voidEnergy, voidAlloy;
        public bool voidWalletSeen, prophetBeaten, voidArmor;
        public bool hasVoidOreCentre;
        public Vector3 voidOreCentre;

        // the base: durability is its fortification level. Version 1 only (read to convert it, never written since): the rooms in
        // CampaignRoom order, which were built, broken and repaired, and the base's shield.
        public int[] roomLevels = new int[4];
        public bool[] roomDamaged = new bool[4];
        public int durability = 1, shieldLevel;
        public float baseHp, baseShield;
        // what the last morning took from the base's HP (the afternoon's fortify reminder; 0 in saves written before it)
        public float baseLostLastMorning;

        // the ship: the engine, the hull (armorFixed: the old name of the hull) and the fuel tank, and the fuel in dark matter (0 to
        // CampaignRules.fuelTankDark; version 1 counted it in units of DarkPerOldFuelUnit)
        public bool engineFixed, armorFixed, fuelTank;
        public int fuel;

        // what was bought
        public int newWeaponsBought;
        public int[] upgradesBought = new int[5];
        public int teamMk = 1;
        public int shipOreFromDay = int.MaxValue;
        public int[] researchBought = new int[3];
        /// <summary>The body items bought: the StatId statsBoughtStat[i] at the CardRarity statsBoughtRarity[i].</summary>
        public int[] statsBoughtStat = Array.Empty<int>();
        public int[] statsBoughtRarity = Array.Empty<int>();
        public int overloadShieldBuys, overloadDamageBuys;
        public bool overloadShieldGiven;

        // the weapon crates lying on the map
        public int[] crateKinds = Array.Empty<int>();
        public Vector3[] cratePositions = Array.Empty<Vector3>();
        public int cratesOpened;
        public int workshopNoticeDay;

        // lines said and hints given once in a run
        public bool changedWeaponSaid, switchTaught, skillTaught, skillTeachPending, voidLineSaid, dashTaught, shadowFireSaid;
        /// <summary>The portal sites' lessons (V2Campaign.Portals.cs): a site found in the afternoon, the first night at the sites played
        /// to its first crystal, a lamp set down by day, the first afternoon's scattered ore found. False in a save made before them.</summary>
        public bool siteHintSeen, siteNightTaught, dayLampSaid, oreScatterTaught;
        /// <summary>The guide to a first purchase has had its turn (V2Campaign.BuyGuideDone); false in a save made before it was kept.</summary>
        public bool buyGuideDone;

        // the black hole's side quest
        public bool holeSeen, holeFailedToday, holeAwake;
        /// <summary>The black hole's purple shards were seen in an afternoon, so the side quest shows (V2Campaign.HoleShardsSeen); false
        /// in a save made before it was kept.</summary>
        public bool holeShardsSeen;
        public int holeCheckDay = -1, holeFed;
        public HoleCheckState checkState;
        public float checkRequired, checkSeconds, checkDealt, checkElapsed;
        public HoleSave hole = new();
        /// <summary>Where the black hole stands, or where it stood once it is gone: the weapon crate's line heads there.</summary>
        public bool hasTrailTarget;
        public Vector3 trailTarget;

        // the morning's kills by region, which raise the night's shadows: killRegion[i] holds killCount[i] kills, and a kindKill[j]
        // (EnemyKind) fell in kindRegion[j]
        public int[] killRegion = Array.Empty<int>();
        public int[] killCount = Array.Empty<int>();
        public int[] kindRegion = Array.Empty<int>();
        public int[] kindKill = Array.Empty<int>();

        /// <summary>Version 1's fuel: units of this much dark matter, ten of them to a full tank.</summary>
        public const int DarkPerOldFuelUnit = 10, OldFuelUnits = 10;
        /// <summary>The Ship Launch Bay's level from which version 1 synthesised fuel, the level that stands for the fitted fuel tank now.</summary>
        const int OldTankBayLevel = 3;

        /// <summary>A version 1 story part in version 2's terms: the room levels and the shield are dropped; the fuel tank counts as fitted
        /// where the Ship Launch Bay had reached level 3; the fuel's units become dark matter (x10); the engine and the armor (now the hull)
        /// stay repaired and the durability level is the fortification level; the engine's afternoon bonus waits for the engine.</summary>
        public void FromVersion1()
        {
            int ship = (int)CampaignRoom.Ship;
            fuelTank = roomLevels != null && roomLevels.Length > ship && roomLevels[ship] >= OldTankBayLevel;
            fuel = Mathf.Clamp(fuel, 0, OldFuelUnits) * DarkPerOldFuelUnit;
            durability = Mathf.Max(1, durability);
            shieldLevel = 0;
            baseShield = 0f;
            if (!engineFixed) shipOreFromDay = int.MaxValue;
        }
    }

    /// <summary>The open mode's own part of a save: the map's black holes (the map itself is RunSave.mapIndex).</summary>
    [Serializable]
    public sealed class OpenSave
    {
        public HoleSave[] holes = Array.Empty<HoleSave>();
    }
}

using UnityEngine;

namespace AnomalyArena
{
    // Day 0's forced spotlight tutorial and the weapon crates (implementation spec 2026-11-10, sections A and B). The spec's own numbers
    // are the step conditions (4 cells, 1 shot, 3 monsters, the 0.75 dim, the crate at six tenths of the way out); the rest are this
    // part's working values. None of these is in V2CampaignRules.asset yet, so the asset loads them at these defaults.
    public sealed partial class CampaignRules
    {
        [Header("Day 0: the forced spotlight tutorial")]
        [Range(0f, 1f), Tooltip("How dark the spotlight's dimmed screen is around its bright circle (0 none, 1 black).")]
        public float spotlightDim = .75f;
        [Min(.5f), Tooltip("Step 1: cells the player walks toward the goal's marker.")]
        public float tutorialMoveMeters = 4f;
        [Min(1), Tooltip("Step 2: pistol shots fired, in any direction.")]
        public int tutorialShots = 1;
        [Min(.05f), Tooltip("Step 5: seconds of sprinting that count as one sprint.")]
        public float tutorialSprintSeconds = .35f;
        [Min(1), Tooltip("Step 6: monsters of the first fight (the older tutorialGrunts is no longer read).")]
        public int tutorialFightGrunts = 3;
        [Min(4f), Tooltip("Step 6: cells ahead of the player, toward the base, where the first fight's monsters appear.")]
        public float tutorialFightDistance = 14f;
        [Min(1f), Tooltip("A step at a thing (the ore, the weapon crate, the dark matter) turns into its spotlight once the player is this close.")]
        public float tutorialTeachReach = 4.5f;
        [Min(0), Tooltip("Purple-black void crystals by the way home on Day 0, which cannot be mined.")]
        public int tutorialVoidCrystals = 3;
        [Min(0f), Tooltip("Seconds the next step waits at most for a line still being said, and so does the base tour once the base page is open. The line goes on over the step, and a line of the step's own waits its turn.")]
        public float tutorialLineWait = 1.5f;
        [Min(0f), Tooltip("Seconds the camera rests on the ship as the player reaches the base, before the base page opens. The arrival's two lines go on over the page.")]
        public float arrivalLook = 2f;

        [Header("Weapon crates")]
        [Min(.5f), Tooltip("Cells from a weapon crate within which E opens it.")]
        public float crateReach = 2.2f;
        [Min(1), Tooltip("The wave whose weapons Day 0's first crate offers (wave 1: the rifle, the knife and the rocket launcher).")]
        public int tutorialFirstCrateWave = 1;
        [Range(.1f, 1f), Tooltip("Where the afternoon's crate lies on the line from the base toward the black hole, as a share of the day's reach (trailReach + trailReachPerDay x (day - 1)).")]
        public float crateTrailShare = .6f;
        [Min(0f), Tooltip("Cells an afternoon crate keeps from every ore node, so E at it never mines and E at ore never opens it.")]
        public float crateNodeClearance = 3.2f;

        [Header("Weapon crates: the mimic")]
        [Range(0f, 1f), Tooltip("Chance that an afternoon crate is a mimic: E at it bites the player and it becomes a monster, whose death leaves the real crate. 0 turns mimics off.")]
        public float crateMimicChance = .5f;
        [Min(1), Tooltip("The first day whose afternoon crate may be a mimic.")]
        public int crateMimicFromDay = 2;
        [Tooltip("The afternoon crate of crateMimicFromDay is always a mimic, so every player meets one; the days after roll crateMimicChance.")]
        public bool crateMimicFirstDaySure = true;
        [Tooltip("The monster a mimic becomes.")]
        public EnemyKind crateMimicKind = EnemyKind.Grunt;
        [Min(0f), Tooltip("The mimic's bite as it is opened: damage to the player.")]
        public float crateMimicBiteDamage = 6f;
        [Min(0f), Tooltip("The mimic's bite as it is opened: cells the player is pushed away from the crate.")]
        public float crateMimicBiteKnockback = 3f;
    }
}

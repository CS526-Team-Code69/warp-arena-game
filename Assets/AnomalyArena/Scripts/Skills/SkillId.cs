namespace AnomalyArena
{
    public enum SkillId
    {
        FlameWake, Contagion, FrostNova, StormCall, Bulwark, Radiance, Devour,
        Blink, Shockwave, GravityWell, TimeSlip, Decoy, Overcharge,
        PocketVoid, VoidWalk, Singularity,
        /// <summary>Tinfoil Hat, Inside Out: added after the Greater Void skills because the enum is saved as an int; it is a normal
        /// mechanic skill all the same (SkillDefinition.IsGreaterVoidId).</summary>
        MindControl
    }

    /// <summary>Draft band of a normal skill (system doc §11.2 card-pool column). Greater Void skills never enter the draft.</summary>
    public enum SkillCategory { BasicElement, BasicMechanic, AdvancedElement, AdvancedMechanic }
}

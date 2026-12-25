using UnityEngine;

namespace AnomalyArena
{
    [CreateAssetMenu(menuName = "Anomaly Arena/Skill Definition")]
    public sealed class SkillDefinition : ScriptableObject
    {
        /// <summary>Document 7.3: skills have levels 1 to 5. Every per-level array holds five entries, level 1 first, and
        /// every max-level effect starts at this level. Greater Void skills have no levels and stay at level 1.</summary>
        public const int MaxLevel = 5;
        public SkillId id;
        public string displayName;
        public ElementKind element;
        [Tooltip("Draft band (system doc §11.2): the waves that may offer this skill as a NEW card. Upgrades of an owned skill ignore it.")]
        public SkillCategory category;
        public bool greaterVoid;
        public float cost = 30f;
        public float cooldown = 2f;
        [Tooltip("Devour's max-level (level 5) cooldown.")] public float advancedCooldown = 4f;
        [Tooltip("One value per level, levels 1 to 5 (seconds; what it times depends on the skill).")]
        public float[] duration = { 0f, 0f, 0f, 0f, 0f };
        [Tooltip("One value per level, levels 1 to 5 (area radius, trail half-width or wall width, depending on the skill).")]
        public float[] radius = { 0f, 0f, 0f, 0f, 0f };
        [Tooltip("One value per level, levels 1 to 5: how far from the player the skill may land or reach.")]
        public float[] range = { 12f, 12f, 12f, 12f, 12f };
        [Tooltip("One value per level, levels 1 to 5 (stacks, bolts, pull, shield share, HP line or speed, depending on the skill).")]
        public float[] strength = { 0f, 0f, 0f, 0f, 0f };
        [Tooltip("Storm Call direct damage per bolt.")] public float hitDamage = 6f;
        [Tooltip("Storm Call Lightning stacks per bolt, one value per level, levels 1 to 5 (document 7.3: stacking skills give "
            + "more stacks per level). Levels 1-4 do not chain; level 5 chains through ElementCombat.ApplyStacks.")]
        public float[] hitStacksByLevel = { 3f, 4f, 4f, 5f, 5f };
        [Tooltip("Gravity Well level 5 ending hit.")] public float endDamage = 10f;
        [Tooltip("Gravity Well level 5 ending push.")] public float endKnockback = 10f;
        [Tooltip("Frost Nova level 5: an enemy frozen by the cast stays frozen at least this many seconds in total (rules freeze 1.5 s + 1.5 s extra).")]
        [Min(0f)] public float freezeHold = 3f;
        [Tooltip("Bulwark: knockback distance per level (levels 1 to 5) for enemies that touch the wall (independent of Strength, which is the shield).")]
        public float[] contactKnockback = { 0f, 0f, 0f, 0f, 0f };
        [Tooltip("Radiance: status resistance per level (levels 1 to 5) while active, 0..1. Stacks enemies put on the player are multiplied by (1 - resistance).")]
        public float[] statusResistance = { 0f, 0f, 0f, 0f, 0f };
        [Tooltip("Radiance level 5 immediate heal.")] public float healOnCast = 20f;
        [Tooltip("Devour payout after its Energy cost.")] public float energyReward = 20f;
        [Tooltip("Devour can feed a hole within this distance.")] public float feedRange = 10f;
        [Tooltip("Candidate spacing between Flame Wake trail samples.")] public float trailSpacing = 0.5f;
        [Tooltip("Overcharge: cooldown timer rate of every weapon (hand and auto) while active.")]
        [Min(1f)] public float overchargeRate = 2f;
        [Tooltip("Overcharge level 5: weapon damage multiplier while active.")]
        [Min(1f)] public float overchargeDamageMultiplier = 1.25f;
        [Header("Greater Void — latest revision")]
        [Tooltip("Gravity ring width around a Pocket Void hole, in grid units. Set to 1.")]
        [Min(0f)] public float voidGravityWidth = 1f;
        [Tooltip("Void Walk: player move speed multiplier during the void state.")]
        [Min(1f)] public float voidWalkMoveMultiplier = 1.6f;
        [Min(0f), Tooltip("Void Walk (2026-10-26): when the void state runs out, both hand weapons carry the Void element for this many "
            + "seconds (their hits restore Energy, the slots show black), then get their own element back.")]
        public float voidWalkEnchantSeconds = 5f;
        [Tooltip("Singularity: move speed of the enemies it draws in (2026-10-27: slowed by 70%, so 0.3).")]
        [Range(0f, 1f)]
        public float singularitySlowMultiplier = 0.3f;
        [Tooltip("Candidate Singularity base blast damage, before the run Damage stat.")]
        [Min(0f)] public float singularityBaseDamage = 10f;
        [Tooltip("Candidate extra blast damage per distinct enemy absorbed into the blast radius.")]
        [Min(0f)] public float singularityDamagePerEnemy = 4f;
        [Tooltip("Singularity: the player's move speed multiplier while it gathers, until the blast (2026-10-26: a heavy slow instead of "
            + "the old root; the player can still fire and cast). 0.35 = 35% speed.")]
        [Range(0f, 1f)] public float singularityPlayerMoveMultiplier = 0.35f;
        [Tooltip("Inspector notes per level, levels 1 to 5. The game shows the bilingual description written in code; these are only the fallback for a skill without one.")]
        public string[] descriptions = { "", "", "", "", "" };
        public Texture2D icon;
        public float Duration(int level) => At(duration, level);
        public float Radius(int level) => At(radius, level);
        public float Range(int level) => At(range, level);
        public float Strength(int level) => At(strength, level);
        public float ContactKnockback(int level) => At(contactKnockback, level);
        public float HitStacks(int level) => At(hitStacksByLevel, level);
        public float StatusResistance(int level) => Mathf.Clamp01(At(statusResistance, level));
        /// <summary>The entry of a level; an array shorter than five (an asset saved before skills had five levels) repeats its last entry.</summary>
        static float At(float[] values, int level) => values is { Length: > 0 } ? values[Mathf.Clamp(level - 1, 0, values.Length - 1)] : 0f;
        [Min(1f), Tooltip("Growth of direct skill damage per level: × this^(level-1), then × wave scale R(w) and the player's damage multiplier. "
            + "1.161895 (the square root of 1.35) makes level 5 hit 1.82 times as hard as level 1, as level 3 did when skills had three levels.")]
        public float levelDamageGrowth = 1.161895f;
        [Tooltip("Bulwark: Strength is a fraction of max HP given as Shield (0.2 = 20% max HP); off = flat points.")]
        public bool shieldScalesWithMaxHp = true;
        [Tooltip("Bulwark level 5 (2026-10-26): while any of the Shield it gave is left, a direct hit on the Shield counts this share of "
            + "its damage, instead of the 0.7 a normal Shield lets count (Status Rules > shieldDirectFactor). 0.5 = half. The level-5 Shield "
            + "may also stand above the usual Shield cap, up to its own size.")]
        [Range(0f, 1f)] public float bulwarkShieldDirectFactor = 0.5f;
        /// <summary>Direct skill damage: base × R(w) × growth^(level−1) × the caster's damage multiplier.</summary>
        public float ScaledDamage(float baseDamage, int level, float damageMultiplier = 1f) =>
            baseDamage * ElementCombat.WaveScale * Mathf.Pow(Mathf.Max(1f, levelDamageGrowth), Mathf.Clamp(level, 1, MaxLevel) - 1) * Mathf.Max(0f, damageMultiplier);
        /// <summary>The three Greater Void skills. Tinfoil Hat (MindControl) comes after them in the enum but is a normal skill.</summary>
        public static bool IsGreaterVoidId(SkillId skill) => skill is SkillId.PocketVoid or SkillId.VoidWalk or SkillId.Singularity;
        /// <summary>Tinfoil Hat: how many monsters one cast takes over (Strength, one more per level up to level 4).</summary>
        public int MindControlCount(int level) => Mathf.Max(1, Mathf.RoundToInt(Strength(level)));
        /// <summary>Tinfoil Hat at max level also takes over elites and monsters with an element affix.</summary>
        public static bool MindControlTakesElites(int level) => level >= MaxLevel;
        public float Cooldown(int level) => id == SkillId.Devour && level >= MaxLevel ? advancedCooldown : cooldown;
        public string Description(int level) => ArenaText.Pair(ChineseDescription(level), EnglishDescription(level));
        // The V2 day campaign has no cards (since 2026-11-06): its texts name the days and the Damage bonus instead.
        static bool InCampaign => V2Campaign.Active && V2Campaign.Active.Running;
        string ChineseDescription(int level) => id switch
        {
            SkillId.FlameWake => $"身后留下燃烧尾迹，碰到的敌人会被点燃（尾迹持续 {Duration(level):0.#} 秒，每秒烧 {Strength(level):0.#} 点，随波次成长）。"
                + (level >= 2 ? "比 1 级持续更久、烧得更猛" + (level >= MaxLevel ? "，满级时尾迹还会变宽" : "") + "。" : ""),
            SkillId.Contagion => $"给你周围 {Radius(level):0.#} 单位内的敌人叠上 {Strength(level):0.#} 层毒素；之后 {Duration(level):0.#} 秒内，中毒的敌人一死，身上的毒就会跳到离它最近的敌人身上。"
                + (level >= 2 ? "比 1 级持续更久、毒素更多" + (level >= MaxLevel ? "，满级时毒会同时跳给最近的两个敌人，一路向外扩散" : "") + "。" : ""),
            SkillId.FrostNova => $"给周围敌人叠冰冻，小怪当场冻住（{Radius(level):0.#} 单位内 {Strength(level):0.#} 层冰冻）。"
                + (level >= 2 ? "比 1 级范围更大、冰冻更多" + (level >= MaxLevel ? $"，满级时被它冻住的敌人至少冻 {freezeHold:0.#} 秒" : "") + "。" : ""),
            SkillId.StormCall => $"在光标周围 {Radius(level):0.#} 单位内，{Duration(level):0.#} 秒里接连落下 {Strength(level):0} 道闪电，每道随机劈中一个敌人，造成 {ScaledDamage(hitDamage, level):0.#} 伤害并叠 {HitStacks(level):0.#} 层雷电（伤害{(InCampaign ? "随天数和伤害加成" : "随波次和伤害卡")}成长）。"
                + (level >= 2 ? "比 1 级闪电更多、范围更大" + (level >= MaxLevel ? "，满级时闪电命中后还会跳到附近的敌人身上" : "") + "。" : ""),
            SkillId.Bulwark => $"在光标处立一道墙，碰到墙的敌人会被击退，只有 Boss 能摧毁它：暴虐君王的冲锋、纳什先知的斥力脉冲；同时获得护盾（墙长 {Radius(level):0.#} 单位，{Duration(level):0.#} 秒，击退 {ContactKnockback(level):0.#} 单位，"
                + (shieldScalesWithMaxHp ? $"护盾为最大生命的 {Strength(level) * 100:0}%）。" : $"护盾 {Strength(level):0.#} 点）。")
                + (level >= 2 ? "比 1 级护盾更厚、击退更远、墙更长" + (level >= MaxLevel ? $"；满级时护盾特别厚，减伤也更高，打在这层护盾上的直接伤害只算 {bulwarkShieldDirectFactor * 100:0}%" : "") + "。" : ""),
            // The story's payoff by day shrinks the share that heals (CampaignRules.payoffScaleByDay), so it names no share there.
            SkillId.Radiance => $"清除你身上所有状态；之后攻击{(InCampaign ? "会给你回血" : "吸血")}，异常抗性提高（{Duration(level):0.#} 秒，{(InCampaign ? "" : $"吸血 {Strength(level) * 100:0}%，")}抗性 {StatusResistance(level) * 100:0}%）。"
                + (level >= 2 ? "比 1 级持续更久、抗性更高" + (level >= MaxLevel ? $"，满级时释放还会立刻回 {healOnCast:0.#} 点生命" : "") + "。" : ""),
            SkillId.Devour => $"在你周围 {Range(level):0.#} 单位内、生命低于 {Strength(level) * 100:0}% 的敌人里，吞掉离光标最近的一个，回复 {energyReward:0.#} 充能；精英也能吞，Boss 不行（冷却 {Cooldown(level):0.#} 秒）。"
                + (level >= 2 ? "比 1 级能吞的血线更高" + (level >= MaxLevel ? "，满级时冷却更短" : "") + "。" : ""),
            SkillId.Blink => $"朝光标瞬移，并取消正在进行的击退（最远 {Range(level):0.#} 单位）。"
                + (level >= 2 ? "比 1 级距离更远" + (level >= MaxLevel ? "，满级时有两次充能，各自冷却" : "") + "。" : ""),
            SkillId.Shockwave => $"把你周围的敌人全部重重推开（{Radius(level):0.#} 单位内击退 {Strength(level):0.#} 单位）。"
                + (level >= 2 ? "比 1 级范围更大" + (level >= MaxLevel ? "，满级时还能反弹敌方飞行物" : "") + "。" : ""),
            SkillId.GravityWell => $"在光标处放一个引力井，把附近敌人拉向中心（{Radius(level):0.#} 单位内每秒拉 {Strength(level):0.#} 单位，{Duration(level):0.#} 秒）。"
                + (level >= 2 ? "比 1 级持续更久" + (level >= MaxLevel ? $"，满级时引力井结束会爆炸，造成 {ScaledDamage(endDamage, level):0.#} 伤害并把敌人向外击退 {endKnockback:0.#} 单位（伤害随波次成长）" : "") + "。" : ""),
            SkillId.TimeSlip => $"除你以外的一切变慢（{Strength(level) * 100:0}% 速度，{Duration(level):0.#} 秒）。"
                + (level >= 2 ? "比 1 级持续更久" + (level >= MaxLevel ? "，满级时这段时间里你的攻速 +50%" : "") + "。" : ""),
            SkillId.Decoy => $"放一个你的镜像，敌人会去追它（{Duration(level):0.#} 秒）。"
                + (level >= 2 ? "比 1 级持续更久" + (level >= MaxLevel ? "；满级的镜像消失时，会在原地免费放出你随机一个其他技能（按该技能当前等级）" : "") + "。" : ""),
            SkillId.Overcharge => $"所有武器攻击频率翻倍（手持和自动，冷却计时 ×{overchargeRate:0.#}，{Duration(level):0.#} 秒）。"
                + (level >= 2 ? "比 1 级持续更久" + (level >= MaxLevel ? $"，满级时武器伤害还会 +{(overchargeDamageMultiplier - 1f) * 100:0}%" : "") + "。" : ""),
            SkillId.PocketVoid => $"在光标处开一个小黑洞，吞掉除 Boss 外的一切，并获得被吞怪物的经验（占地 {Radius(level):0.#}×{Radius(level):0.#} 单位，引力环 {voidGravityWidth:0.#} 单位，{Duration(level):0.#} 秒；也会吞掉你）。",
            SkillId.VoidWalk => $"进入虚空：移速提高，不能被选中、不受伤害，并打断正在进行的击退（{Duration(level):0.#} 秒，移速 ×{voidWalkMoveMultiplier:0.#}）；结束后两把手持武器带虚空属性 {voidWalkEnchantSeconds:0.#} 秒。",
            SkillId.MindControl => $"把锡纸帽给对准的怪物反着戴上：离光标最近的 {MindControlCount(level)} 只怪（施法距离 {Range(level):0.#} 单位内，Boss 和不能移动的怪除外）在 {Duration(level):0.#} 秒内变成你的手下，去打离它最近的怪，别的怪也会打它；时间到了它就清醒过来。被控的怪会小声嘀咕：“尤里大人，请指示。”"
                + (level >= 2 ? "比 1 级一次能控制更多怪" + (level >= MaxLevel ? "，满级时连精英和带词条的怪也能控制" : "") + "。" : "（精英和带词条的怪要满级才能控制。）"),
            SkillId.Singularity => $"化身奇点 {Duration(level):0.#} 秒：完全无敌（不受伤害、击退和控制）但大幅减速，仍能开火和放技能；屏幕上所有敌人被拽向你并减速，结束时爆炸，吸来的越多伤害越高（拉近 {Strength(level):0.#} 单位，敌人减速到 {singularitySlowMultiplier * 100:0}%，你移速 {singularityPlayerMoveMultiplier * 100:0}%，爆炸半径 {Radius(level):0.#}，伤害 {ScaledDamage(singularityBaseDamage, level):0.#} + 每个敌人 {ScaledDamage(singularityDamagePerEnemy, level):0.#}）。",
            _ => ""
        };
        string EnglishDescription(int level) => id switch
        {
            SkillId.FlameWake => $"Leave a burning trail that sets enemies alight when they touch it (the trail lasts {Duration(level):0.#} s and burns {Strength(level):0.#} per second, more in later waves)."
                + (level >= 2 ? " Lasts longer and burns hotter than at level 1" + (level >= MaxLevel ? "; at max level the trail is also wider" : "") + "." : ""),
            SkillId.Contagion => $"Put {Strength(level):0.#} Poison on every enemy within {Radius(level):0.#} of you. For the next {Duration(level):0.#} s, when a poisoned enemy dies, its poison jumps to the nearest enemy."
                + (level >= 2 ? " Lasts longer and puts on more Poison than at level 1" + (level >= MaxLevel ? "; at max level the poison jumps to the two nearest enemies at once, spreading outward" : "") + "." : ""),
            SkillId.FrostNova => $"Put {Strength(level):0.#} Frost on every enemy within {Radius(level):0.#} of you; small enemies freeze on the spot."
                + (level >= 2 ? " Larger area and more Frost than at level 1" + (level >= MaxLevel ? $"; at max level the enemies it freezes stay frozen for at least {freezeHold:0.#} s" : "") + "." : ""),
            SkillId.StormCall => $"Call down {Strength(level):0} bolts within {Radius(level):0.#} of the cursor over {Duration(level):0.#} s, each striking a random enemy there. Bolts deal {ScaledDamage(hitDamage, level):0.#} damage and {HitStacks(level):0.#} Lightning each; the damage grows with {(InCampaign ? "the days and the Damage bonus" : "waves and Damage cards")}."
                + (level >= 2 ? " More bolts and a wider area than at level 1" + (level >= MaxLevel ? "; at max level each hit also chains to nearby enemies" : "") + "." : ""),
            SkillId.Bulwark => $"A wall at the cursor knocks back enemies touching it; only a boss can destroy it: the Tyrant King's charge or the Nash Prophet's Repulse Pulse. You also gain a Shield (wall {Radius(level):0.#} long, {Duration(level):0.#} s, knockback {ContactKnockback(level):0.#}, "
                + (shieldScalesWithMaxHp ? $"Shield {Strength(level) * 100f:0}% of max HP)." : $"Shield {Strength(level):0.#}).")
                + (level >= 2 ? " A thicker Shield, farther knockback and a longer wall than at level 1" + (level >= MaxLevel ? $"; at max level the Shield is very thick and direct hits on it count {bulwarkShieldDirectFactor * 100f:0}%" : "") + "." : ""),
            SkillId.Radiance => $"Clear your statuses; then your attacks heal you and status resistance rises ({Duration(level):0.#} s, {(InCampaign ? "" : $"{Strength(level) * 100f:0}% lifesteal, ")}{StatusResistance(level) * 100f:0}% resistance)."
                + (level >= 2 ? " Lasts longer and resists more than at level 1" + (level >= MaxLevel ? $"; at max level it also heals {healOnCast:0.#} HP the moment you cast it" : "") + "." : ""),
            SkillId.Devour => $"Of the enemies within {Range(level):0.#} of you and below {Strength(level) * 100f:0}% HP, swallow the one nearest the cursor and restore {energyReward:0.#} Charge. Elites can be swallowed, bosses never (cooldown {Cooldown(level):0.#} s)."
                + (level >= 2 ? " Takes enemies at higher HP than at level 1" + (level >= MaxLevel ? "; at max level the cooldown is shorter" : "") + "." : ""),
            SkillId.Blink => $"Teleport toward the cursor, cancelling any knockback (up to {Range(level):0.#})."
                + (level >= 2 ? " Reaches farther than at level 1" + (level >= MaxLevel ? "; at max level it has two charges, each with its own cooldown" : "") + "." : ""),
            SkillId.Shockwave => $"Shove every enemy around you away hard (push {Strength(level):0.#} within {Radius(level):0.#})."
                + (level >= 2 ? " Larger area than at level 1" + (level >= MaxLevel ? "; at max level it also reflects enemy projectiles" : "") + "." : ""),
            SkillId.GravityWell => $"Open a gravity well at the cursor that pulls enemies within {Radius(level):0.#} toward its centre for {Duration(level):0.#} s, at {Strength(level):0.#} per second."
                + (level >= 2 ? " Lasts longer than at level 1" + (level >= MaxLevel ? $"; at max level it explodes when it ends, dealing {ScaledDamage(endDamage, level):0.#} damage and pushing enemies {endKnockback:0.#} outward (the damage grows with waves)" : "") + "." : ""),
            SkillId.TimeSlip => $"Everything but you slows down ({Strength(level) * 100f:0}% speed, {Duration(level):0.#} s)."
                + (level >= 2 ? " Lasts longer than at level 1" + (level >= MaxLevel ? "; at max level you also get +50% Attack Speed while it lasts" : "") + "." : ""),
            SkillId.Decoy => $"Place a mirror image of yourself at the cursor; enemies chase it for {Duration(level):0.#} s."
                + (level >= 2 ? " Lasts longer than at level 1" + (level >= MaxLevel ? "; at max level, when the image fades it casts one of your other skills at random on that spot for free, at that skill's level" : "") + "." : ""),
            SkillId.Overcharge => $"Every weapon attacks twice as often (hand and auto, cooldowns x{overchargeRate:0.#}, {Duration(level):0.#} s)."
                + (level >= 2 ? " Lasts longer than at level 1" + (level >= MaxLevel ? $"; at max level weapons also deal +{(overchargeDamageMultiplier - 1f) * 100f:0}% damage" : "") + "." : ""),
            SkillId.PocketVoid => $"A small black hole at the cursor swallows everything but bosses, and you gain the XP of monsters it swallows ({Radius(level):0.#}×{Radius(level):0.#} footprint, {voidGravityWidth:0.#}-wide gravity ring, {Duration(level):0.#} s; it can swallow you too).",
            SkillId.VoidWalk => $"Enter the void for {Duration(level):0.#} s: you move at x{voidWalkMoveMultiplier:0.#} speed, can't be targeted or damaged, and break free of any knockback. When it ends, both hand weapons carry Void for {voidWalkEnchantSeconds:0.#} s.",
            SkillId.MindControl => $"Put a tinfoil hat on inside out: the {MindControlCount(level)} monster(s) nearest the cursor within {Range(level):0.#} of you (not bosses or monsters that cannot move) fight for you for {Duration(level):0.#} s, going for the nearest monster while the others fight back; then they come to their senses. The held ones mutter: \"Yes, Comrade Yuri.\""
                + (level >= 2 ? " Takes over more monsters per cast than at level 1" + (level >= MaxLevel ? "; at max level it also takes over elites and monsters with an affix" : "") + "." : " (Elites and monsters with an affix need max level.)"),
            SkillId.Singularity => $"Become a singularity for {Duration(level):0.#} s: you are fully invincible (no damage, knockback or control) and heavily slowed, but can still fire and cast. Enemies on screen are dragged toward you and slowed; then you explode, harder the more you drew in (pull {Strength(level):0.#}, enemy speed {singularitySlowMultiplier * 100:0}%, your speed {singularityPlayerMoveMultiplier * 100:0}%, radius {Radius(level):0.#}, {ScaledDamage(singularityBaseDamage, level):0.#} + {ScaledDamage(singularityDamagePerEnemy, level):0.#} per enemy).",
            _ => descriptions is { Length: > 0 } ? descriptions[Mathf.Clamp(level - 1, 0, descriptions.Length - 1)] : ""
        };

        /// <summary>Used only by the editor when a new asset is made; existing tuned assets stay untouched.
        /// Level 1 keeps the old level 1, level 5 the old level 3, levels 2-4 lie evenly between; only Flame Wake's
        /// wider trail stays a max-level jump (document 7.4). The Bulwark's wall and Shield then got their own numbers,
        /// with a very thick Shield at level 5. Document 7.3 (the 10-27 doc): the four stacking skills give more stacks per level.</summary>
        public void SetDefaults(SkillId skill)
        {
            id = skill; greaterVoid = IsGreaterVoidId(skill); cooldown = 2f;
            switch (skill)
            {
                case SkillId.FlameWake:
                    displayName = "Flame Wake"; element = ElementKind.Fire; category = SkillCategory.BasicElement; cost = 25f;
                    duration = new[] { 4f, 4.5f, 5f, 5.5f, 6f }; radius = new[] { 0.75f, 0.75f, 0.75f, 0.75f, 1.5f }; strength = new[] { 3f, 3.5f, 4f, 4.5f, 5f };
                    descriptions = new[] { "Leave a burning trail for 4 s: burns 3 per second.", "Trail for 4.5 s, burns 3.5 per second.", "Trail for 5 s, burns 4 per second.", "Trail for 5.5 s, burns 4.5 per second.", "A 6 s trail, twice as wide: burns 5 per second." }; break;
                case SkillId.Contagion:
                    displayName = "Contagion"; element = ElementKind.Poison; category = SkillCategory.BasicElement; cost = 20f;
                    duration = new[] { 8f, 9f, 10f, 11f, 12f }; radius = new[] { 5f, 5f, 5f, 5f, 5f }; strength = new[] { 6f, 7f, 8f, 9f, 10f };
                    descriptions = new[] { "6 Poison to all within 5. For 8 s, Poison jumps on death within 5.", "7 Poison; jumps for 9 s.", "8 Poison; jumps for 10 s.", "9 Poison; jumps for 11 s.", "10 Poison to all within 5. For 12 s, Poison jumps to the two nearest on death." }; break;
                case SkillId.FrostNova:
                    displayName = "Frost Nova"; element = ElementKind.Frost; category = SkillCategory.BasicElement; cost = 30f;
                    radius = new[] { 4f, 4.375f, 4.75f, 5.125f, 5.5f }; strength = new[] { 6f, 7f, 8f, 9f, 10f }; freezeHold = 3f;
                    descriptions = new[] { "6 Frost within 4: small enemies freeze.", "7 Frost within 4.375.", "8 Frost within 4.75.", "9 Frost within 5.125.", "10 Frost within 5.5; enemies it freezes stay frozen at least 3 s." }; break;
                case SkillId.StormCall:
                    displayName = "Storm Call"; element = ElementKind.Lightning; category = SkillCategory.BasicElement; cost = 30f;
                    // Bolts are whole: 3 to 6 evenly would be 3, 3.75, 4.5, 5.25, 6.
                    duration = new[] { 1.5f, 1.5f, 1.5f, 1.5f, 1.5f }; radius = new[] { 5f, 5.25f, 5.5f, 5.75f, 6f }; strength = new[] { 3f, 4f, 5f, 5f, 6f }; hitStacksByLevel = new[] { 3f, 4f, 4f, 5f, 5f };
                    descriptions = new[] { "3 bolts within 5 over 1.5 s: 6 damage and 3 Lightning each.", "4 bolts within 5.25 over 1.5 s, 4 Lightning each.", "5 bolts within 5.5 over 1.5 s, 4 Lightning each.", "5 bolts within 5.75 over 1.5 s, 5 Lightning each.", "6 bolts within 6 over 1.5 s, 5 Lightning each; bolts chain to nearby enemies." }; break;
                case SkillId.Bulwark:
                    displayName = "Bulwark"; element = ElementKind.Earth; category = SkillCategory.BasicElement; cost = 30f;
                    duration = new[] { 8f, 8f, 8f, 8f, 8f }; radius = new[] { 5f, 5.5f, 6f, 6.5f, 8f }; strength = new[] { 0.2f, 0.25f, 0.3f, 0.35f, 0.6f };
                    contactKnockback = new[] { 4f, 5f, 6f, 7f, 8f }; shieldScalesWithMaxHp = true; bulwarkShieldDirectFactor = 0.5f;
                    descriptions = new[] { "Wall 5 long for 8 s, broken only by a boss (Tyrant King charge, Nash Prophet pulse), contact push 4; Shield 20% max HP.", "Wall 5.5 long, contact push 5; Shield 25% max HP.", "Wall 6 long, contact push 6; Shield 30% max HP.", "Wall 6.5 long, contact push 7; Shield 35% max HP.", "Wall 8 long, contact push 8; Shield 60% max HP, above the usual cap; direct hits on it count 50%." }; break;
                case SkillId.Radiance:
                    displayName = "Radiance"; element = ElementKind.Light; category = SkillCategory.AdvancedElement; cost = 30f;
                    duration = new[] { 5f, 5.5f, 6f, 6.5f, 7f }; strength = new[] { 0.25f, 0.25f, 0.25f, 0.25f, 0.25f }; statusResistance = new[] { 0.3f, 0.4f, 0.5f, 0.6f, 0.7f };
                    descriptions = new[] { "Clear statuses; for 5 s hits heal 25%, status resistance 30%.", "For 5.5 s hits heal 25%, status resistance 40%.", "For 6 s hits heal 25%, status resistance 50%.", "For 6.5 s hits heal 25%, status resistance 60%.", "Heal 20 HP; for 7 s hits heal 25%, status resistance 70%." }; break;
                case SkillId.Devour:
                    displayName = "Devour"; element = ElementKind.Void; category = SkillCategory.AdvancedElement; cost = 10f; cooldown = 6f; advancedCooldown = 4f;
                    range = new[] { 6f, 6f, 6f, 6f, 6f }; strength = new[] { 0.3f, 0.35f, 0.4f, 0.45f, 0.5f };
                    descriptions = new[] { "Swallow an enemy (elites too, not bosses) below 30% HP within 6; gain 20 Energy.", "Target below 35% HP; gain 20 Energy.", "Target below 40% HP; gain 20 Energy.", "Target below 45% HP; gain 20 Energy.", "Target below 50% HP; cooldown 4 s; gain 20 Energy." }; break;
                case SkillId.Blink:
                    displayName = "Blink"; element = ElementKind.None; category = SkillCategory.BasicMechanic; cost = 20f;
                    range = new[] { 6f, 6.5f, 7f, 7.5f, 8f };
                    descriptions = new[] { "Teleport up to 6.", "Teleport up to 6.5.", "Teleport up to 7.", "Teleport up to 7.5.", "Teleport up to 8; two charges, each with its own cooldown." }; break;
                case SkillId.Shockwave:
                    displayName = "Shockwave"; element = ElementKind.None; category = SkillCategory.AdvancedMechanic; cost = 30f;
                    radius = new[] { 4f, 4.25f, 4.5f, 4.75f, 5f }; strength = new[] { 8f, 8f, 8f, 8f, 8f };
                    descriptions = new[] { "Heavy push within 4.", "Heavy push within 4.25.", "Heavy push within 4.5.", "Heavy push within 4.75.", "Heavy push within 5; reflect enemy projectiles." }; break;
                case SkillId.GravityWell:
                    displayName = "Gravity Well"; element = ElementKind.None; category = SkillCategory.AdvancedMechanic; cost = 35f;
                    radius = new[] { 3f, 3f, 3f, 3f, 3f }; duration = new[] { 3f, 3.375f, 3.75f, 4.125f, 4.5f }; strength = new[] { 4f, 4f, 4f, 4f, 4f };
                    descriptions = new[] { "Pull enemies within 3 at 4/s for 3 s.", "Pull for 3.375 s.", "Pull for 3.75 s.", "Pull for 4.125 s.", "Pull for 4.5 s; end with 10 damage and Launch push." }; break;
                case SkillId.TimeSlip:
                    displayName = "Time Stop"; element = ElementKind.None; category = SkillCategory.BasicMechanic; cost = 40f;
                    duration = new[] { 2.5f, 2.75f, 3f, 3.25f, 3.5f }; strength = new[] { 0.3f, 0.3f, 0.3f, 0.3f, 0.3f };
                    descriptions = new[] { "Everything except you runs at 30% for 2.5 s.", "30% speed for 2.75 s.", "30% speed for 3 s.", "30% speed for 3.25 s.", "30% speed for 3.5 s; your Attack Speed +50%." }; break;
                case SkillId.Decoy:
                    displayName = "Mirror Image"; element = ElementKind.None; category = SkillCategory.AdvancedMechanic; cost = 20f;
                    duration = new[] { 3f, 3.5f, 4f, 4.5f, 5f };
                    descriptions = new[] { "Enemies chase a mirror image for 3 s.", "Enemies chase it for 3.5 s.", "Enemies chase it for 4 s.", "Enemies chase it for 4.5 s.", "5 s mirror; when it ends, another random skill of yours is cast there for free." }; break;
                case SkillId.Overcharge:
                    displayName = "Overcharge"; element = ElementKind.None; category = SkillCategory.BasicMechanic; cost = 25f;
                    duration = new[] { 4f, 4.5f, 5f, 5.5f, 6f }; overchargeRate = 2f; overchargeDamageMultiplier = 1.25f;
                    descriptions = new[] { "All weapon cooldowns run twice as fast for 4 s.", "Twice as fast for 4.5 s.", "Twice as fast for 5 s.", "Twice as fast for 5.5 s.", "Twice as fast for 6 s; weapon damage +25%." }; break;
                case SkillId.PocketVoid:
                    displayName = "Pocket Void"; element = ElementKind.Void; cost = 50f;
                    duration = new[] { 4f, 4f, 4f, 4f, 4f }; radius = new[] { 3f, 3f, 3f, 3f, 3f }; voidGravityWidth = 1f;
                    descriptions = new[] { "3x3 hole for 4 s, 1-wide gravity. Swallowed enemies give XP; bosses are immune; it can swallow you too.", "3x3 hole for 4 s.", "3x3 hole for 4 s.", "3x3 hole for 4 s.", "3x3 hole for 4 s." }; break;
                case SkillId.VoidWalk:
                    displayName = "Void Walk"; element = ElementKind.Void; cost = 40f;
                    duration = new[] { 5f, 5f, 5f, 5f, 5f }; voidWalkMoveMultiplier = 1.6f; voidWalkEnchantSeconds = 5f;
                    descriptions = new[] { "Enter the void for 5 s: move x1.6, cannot be targeted or damaged; then both hand weapons carry Void for 5 s.", "Void state for 5 s.", "Void state for 5 s.", "Void state for 5 s.", "Void state for 5 s." }; break;
                case SkillId.Singularity:
                    displayName = "Singularity"; element = ElementKind.Void; cost = 60f;
                    strength = new[] { 6f, 6f, 6f, 6f, 6f }; duration = new[] { 3f, 3f, 3f, 3f, 3f }; radius = new[] { 6f, 6f, 6f, 6f, 6f };
                    singularitySlowMultiplier = 0.3f; singularityBaseDamage = 10f; singularityDamagePerEnemy = 4f; singularityPlayerMoveMultiplier = 0.35f;
                    descriptions = new[] { "For 3 s you are fully invincible (no damage, knockback or control) and slowed to 35% but can still fire and cast; on-screen enemies are drawn 6 toward you and slowed, then it blasts based on distinct absorbed enemies.", "Singularity.", "Singularity.", "Singularity.", "Singularity." }; break;
                case SkillId.MindControl:
                    displayName = "Tinfoil Hat, Inside Out"; element = ElementKind.None; category = SkillCategory.BasicMechanic; cost = 30f; cooldown = 18f;
                    duration = new[] { 8f, 8f, 8f, 8f, 8f }; range = new[] { 12f, 12f, 12f, 12f, 12f }; strength = new[] { 1f, 2f, 3f, 4f, 4f };
                    descriptions = new[] { "One monster nearest the cursor fights for you for 8 s.", "Two monsters for 8 s.", "Three monsters for 8 s.", "Four monsters for 8 s.", "Four monsters for 8 s; elites and affixed monsters too." }; break;
            }
        }
    }
}

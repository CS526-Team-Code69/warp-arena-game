namespace AnomalyArena
{
    /// <summary>
    /// The workshop's short words for the skills: what a skill does and its key number at the level a tile offers, in one or two short
    /// lines, with what the top level adds when that is the level offered. The skill's own description (SkillDefinition.Description),
    /// which the cards, the codex and the HUD show, keeps its full numbers.
    /// </summary>
    public sealed partial class V2Campaign
    {
        /// <summary>A skill at a level in the workshop's words; a skill without short words shows its own description.</summary>
        static string SkillInShort(SkillDefinition d, int level)
        {
            float duration = d.Duration(level), strength = d.Strength(level);
            bool top = level >= SkillDefinition.MaxLevel;
            string Top(string zh, string en) => top ? ArenaText.Pair(zh, en) : "";
            switch (d.id)
            {
                case SkillId.FlameWake:
                    return ArenaText.Pair($"身后留下火焰尾迹，点燃碰到的敌人（每秒烧 {strength:0.#}）。", $"Leaves a burning trail that sets enemies alight ({strength:0.#} per second).")
                           + Top("满级时尾迹更宽。", " At max level the trail is wider.");
                case SkillId.Contagion:
                    return ArenaText.Pair($"给身边的敌人叠 {strength:0.#} 层毒；中毒的敌人一死，毒就跳到下一个身上。", $"Poisons the enemies around you ({strength:0.#} stacks); when one dies, its poison jumps on.")
                           + Top("满级时一次跳给两个。", " At max level it jumps to two at once.");
                case SkillId.FrostNova:
                    return ArenaText.Pair($"给身边的敌人叠 {strength:0.#} 层冰冻，小怪当场冻住。", $"Puts {strength:0.#} Frost on the enemies around you; small ones freeze on the spot.")
                           + Top($"满级时至少冻 {d.freezeHold:0.#} 秒。", $" At max level they stay frozen at least {d.freezeHold:0.#} s.");
                case SkillId.StormCall:
                    return ArenaText.Pair($"在光标附近落下 {strength:0} 道闪电，每道 {d.ScaledDamage(d.hitDamage, level):0.#} 伤害。", $"Calls {strength:0} lightning bolts near the cursor, {d.ScaledDamage(d.hitDamage, level):0.#} damage each.")
                           + Top("满级时闪电还会跳到附近的敌人身上。", " At max level each bolt chains to nearby enemies.");
                case SkillId.Bulwark:
                    string shieldZh = d.shieldScalesWithMaxHp ? $"生命上限的 {strength * 100f:0}%" : $"{strength:0.#} 点";
                    string shieldEn = d.shieldScalesWithMaxHp ? $"{strength * 100f:0}% of max HP" : $"{strength:0.#}";
                    return ArenaText.Pair($"在光标处立一道墙挡住敌人，同时给你一层护盾（{shieldZh}）。", $"Raises a wall at the cursor that holds enemies back, and gives you a shield ({shieldEn}).")
                           + Top("满级时护盾更能扛住直接伤害。", " At max level the shield takes direct hits better.");
                case SkillId.Radiance:
                    // No percentage: the share of the damage that heals shrinks as the days' damage grows (rules.payoffScaleByDay).
                    return ArenaText.Pair($"清除你身上的状态，之后 {duration:0.#} 秒内攻击会给你回血。", $"Clears your statuses; for {duration:0.#} s your attacks heal you.")
                           + Top($"满级时还会立刻回 {d.healOnCast:0.#} 点生命。", $" At max level it also heals {d.healOnCast:0.#} HP at once.");
                case SkillId.Devour:
                    return ArenaText.Pair($"吞掉附近一个生命低于 {strength * 100f:0}% 的敌人，回复 {d.energyReward:0.#} 充能（Boss 除外）。",
                               $"Swallows a nearby enemy below {strength * 100f:0}% HP and restores {d.energyReward:0.#} charge (not bosses).")
                           + Top("满级时冷却更短。", " At max level the cooldown is shorter.");
                case SkillId.Blink:
                    return ArenaText.Pair($"朝光标瞬移，最远 {d.Range(level):0.#} 格。", $"Teleports toward the cursor, up to {d.Range(level):0.#} cells.")
                           + Top("满级时可以连用两次。", " At max level it has two charges.");
                case SkillId.Shockwave:
                    return ArenaText.Pair($"把身边的敌人全部推开 {strength:0.#} 格。", $"Shoves every enemy around you {strength:0.#} cells away.")
                           + Top("满级时还能弹开敌人的飞行物。", " At max level it also reflects enemy projectiles.");
                case SkillId.GravityWell:
                    return ArenaText.Pair($"在光标处放一个引力井，把附近的敌人拉向中心（{duration:0.#} 秒）。", $"Opens a gravity well at the cursor that pulls enemies in ({duration:0.#} s).")
                           + Top("满级时结束会爆炸。", " At max level it explodes when it ends.");
                case SkillId.TimeSlip:
                    return ArenaText.Pair($"除你以外的一切变慢到 {strength * 100f:0}%（{duration:0.#} 秒）。", $"Everything but you slows to {strength * 100f:0}% ({duration:0.#} s).")
                           + Top("满级时这段时间你的攻速 +50%。", " At max level you also attack 50% faster meanwhile.");
                case SkillId.Decoy:
                    return ArenaText.Pair($"放一个你的镜像，敌人会去追它（{duration:0.#} 秒）。", $"Places a mirror image of you that enemies chase ({duration:0.#} s).")
                           + Top("满级时镜像消失前会放出你的另一个技能。", " At max level it casts another of your skills as it fades.");
                case SkillId.Overcharge:
                    return ArenaText.Pair($"所有武器攻击频率翻倍（{duration:0.#} 秒）。", $"Every weapon attacks twice as often ({duration:0.#} s).")
                           + Top($"满级时武器伤害再 +{(d.overchargeDamageMultiplier - 1f) * 100f:0}%。", $" At max level weapons also deal +{(d.overchargeDamageMultiplier - 1f) * 100f:0}% damage.");
                case SkillId.MindControl:
                    return ArenaText.Pair($"让光标附近的 {d.MindControlCount(level)} 只怪替你作战 {duration:0.#} 秒（Boss 除外）。",
                               $"Turns the {d.MindControlCount(level)} monster(s) nearest the cursor to your side for {duration:0.#} s (not bosses).")
                           + Top("满级时连精英也能控制。", " At max level elites too.");
                case SkillId.PocketVoid:
                    return ArenaText.Pair($"在光标处开一个小黑洞，吞掉除 Boss 外的一切，也会吞掉你（{duration:0.#} 秒）。",
                        $"Opens a small black hole at the cursor that swallows everything but bosses, you included ({duration:0.#} s).");
                case SkillId.VoidWalk:
                    return ArenaText.Pair($"进入虚空 {duration:0.#} 秒：不会被选中、不受伤害，移动更快。", $"Enter the void for {duration:0.#} s: untargetable, unharmed and faster.");
                case SkillId.Singularity:
                    return ArenaText.Pair($"化身奇点 {duration:0.#} 秒：无敌，把屏幕上的敌人拉向你，结束时爆炸。",
                        $"Become a singularity for {duration:0.#} s: invincible, dragging the enemies on screen toward you, then exploding.");
                default:
                    return d.Description(level);
            }
        }
    }
}

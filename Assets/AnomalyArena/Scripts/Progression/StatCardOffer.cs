namespace AnomalyArena
{
    public readonly struct StatCardOffer
    {
        public readonly StatId Stat;
        public readonly CardRarity Rarity;
        public readonly float Value;
        public readonly StatBonus Bonus;
        public readonly float BonusValue;
        public StatCardOffer(StatId stat, CardRarity rarity, float value, StatBonus bonus = StatBonus.None, float bonusValue = 0f)
        { Stat = stat; Rarity = rarity; Value = value; Bonus = bonus; BonusValue = bonusValue; }
        public string Title => ArenaTerms.Stat(Stat);
        public string Description => Main + (Bonus == StatBonus.None || BonusValue <= 0f ? "" : ArenaText.Pair("；", "; ") + BonusText);
        string Main => Stat switch
        {
            StatId.Damage => ArenaText.Pair($"{Title} ×{1f + Value:0.##}：武器和技能的伤害都更高", $"{Title} ×{1f + Value:0.##}: weapons and skills hit harder"),
            StatId.AttackSpeed => ArenaText.Pair($"{Title} +{Value * 100f:0}%：武器攻击得更快", $"{Title} +{Value * 100f:0}%: weapons attack faster"),
            StatId.Protection => ArenaText.Pair($"{Title} +{Value:0}：受到的伤害更少", $"{Title} +{Value:0}: you take less damage"),
            StatId.CritChance => ArenaText.Pair($"暴击率 +{Value * 100f:0}%", $"Crit chance +{Value * 100f:0}%"),
            StatId.ElementPenetration => ArenaText.Pair($"{Title} +{Value * 100f:0}%：打有属性免疫的目标也能打出一部分属性伤害", $"{Title} +{Value * 100f:0}%: part of your element damage gets through immunities"),
            StatId.MaxHp => ArenaText.Pair($"最大生命 +{Value:0.##}，拿到时同时回复等量的生命", $"Max HP +{Value:0.##}, and you heal the same amount when you take it"),
            StatId.MoveSpeed => ArenaText.Pair($"移动速度 +{Value * 100f:0}%", $"Move Speed +{Value * 100f:0}%"),
            StatId.MaxEnergy => ArenaText.Pair($"充能上限 +{Value:0.##}", $"Max Charge +{Value:0.##}"),
            StatId.Knockback => $"{Title} +{Value * 100f:0}%",
            _ => $"{Title} +{Value:0.##}"
        };
        string BonusText => Bonus switch
        {
            StatBonus.CritChance => ArenaText.Pair($"暴击率 +{BonusValue * 100f:0}%", $"Crit chance +{BonusValue * 100f:0}%"),
            StatBonus.CritMultiplier => ArenaText.Pair($"暴击倍率 +{BonusValue:0.##}", $"Crit multiplier +{BonusValue:0.##}"),
            StatBonus.Regeneration => ArenaText.Pair($"每 5 秒回复 {BonusValue:0.#} 点生命", $"Heal {BonusValue:0.#} HP every 5 s"),
            StatBonus.Stamina => ArenaText.Pair($"冲刺时间延长 {BonusValue:0.##} 秒", $"Sprint lasts {BonusValue:0.##} s longer"),
            StatBonus.Impact => ArenaText.Pair($"撞墙伤害 +{BonusValue:0}", $"Wall slam damage +{BonusValue:0}"),
            StatBonus.EnergySiphon => ArenaText.Pair($"每有一个敌人死亡，回复 {BonusValue:0.#} 点充能", $"Every enemy death restores {BonusValue:0.#} Charge"),
            _ => ""
        };
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// What the workshop lists (BuildStudy): one tab per kind of purchase, in two columns, each tile a StudyEntry with its rarity colour,
    /// its number before and after, its price and its purchase (V2Campaign.Rooms.cs). The weapon column (alloy): the shared weapon Mk
    /// and armor, then Tame and Twist per hand weapon. The energy research column (alien energy): body, skill and infusion items, each
    /// line's research level last. The void tabs come from CollectVoidStudy; the overload shows from its day. A tab whose day has not come
    /// is locked and says when it opens (lockedNote); Tame and Twist still list the hand weapons then, each tile locked. No text here says
    /// "card": the campaign has no cards.
    /// </summary>
    public sealed partial class V2Campaign
    {
        /// <summary>One tab of the workshop: its column's header (roomName), its name and its tiles. A locked tab's lockedNote says when it
        /// opens; emptyNote says why an open tab has nothing in it.</summary>
        public sealed class StudyTab
        {
            public string key, roomName, name, lockedNote, emptyNote;
            public bool locked;
            public readonly List<StudyEntry> entries = new();
        }

        static string StudyHidden => ArenaText.Pair("？？？", "???");
        /// <summary>A column's header: the weapons (alloy), the energy research (alien energy), the void.</summary>
        static string RoomTitle(StudyRoom room) => room switch
        {
            StudyRoom.Armament => ArenaText.Pair("武器", "Weapons"),
            StudyRoom.Energy => ArenaText.Pair("能量研究", "Energy research"),
            _ => ArenaText.Pair("虚空", "Void")
        };

        /// <summary>Every tab of the workshop with its tiles, as things stand now. Call it when a page opens and after each purchase.
        /// Keys: arm.upgrade (the weapon Mk and armor), arm.tame, arm.twist, eng.body, eng.skill, eng.infuse, void.* (once the hidden boss
        /// is beaten), ctl.overload (from the overload day).</summary>
        public List<StudyTab> BuildStudy()
        {
            var tabs = new List<StudyTab>();
            if (!Running || !rules || !gm) return tabs;
            string weapons = RoomTitle(StudyRoom.Armament), energy = RoomTitle(StudyRoom.Energy);
            tabs.Add(StudyTabOf("arm.upgrade", weapons, ArenaText.Pair("武器升级", "Upgrades"), null, FillUpgrades));
            tabs.Add(StudyTabOf("arm.tame", weapons, FeatureName(StudyFeature.Tame), StudyFeature.Tame, t => FillTameTwist(t, UpgradeAxis.Tame), true));
            tabs.Add(StudyTabOf("arm.twist", weapons, FeatureName(StudyFeature.Twist), StudyFeature.Twist, t => FillTameTwist(t, UpgradeAxis.Twist), true));
            tabs.Add(StudyTabOf("eng.body", energy, FeatureName(StudyFeature.Body), StudyFeature.Body, FillBody));
            tabs.Add(StudyTabOf("eng.skill", energy, FeatureName(StudyFeature.Skills), StudyFeature.Skills, FillSkills));
            tabs.Add(StudyTabOf("eng.infuse", energy, FeatureName(StudyFeature.Infuse), StudyFeature.Infuse, FillInfusion));
            // The void's tiles (the void currencies' part), one tab per category they name; none before the hidden boss is beaten.
            var voids = new List<StudyEntry>();
            CollectVoidStudy(voids);
            foreach (var entry in voids)
            {
                if (entry == null) continue;
                StudyVoidPrice(entry);
                string category = string.IsNullOrEmpty(entry.category) ? RoomTitle(StudyRoom.Void) : entry.category;
                var tab = tabs.Find(t => t.key == "void." + category);
                if (tab == null) tabs.Add(tab = new StudyTab { key = "void." + category, roomName = RoomTitle(StudyRoom.Void), name = category });
                tab.entries.Add(entry);
            }
            if (Day >= rules.overloadDay)
            {
                var overload = new StudyTab { key = "ctl.overload", roomName = weapons, name = ArenaText.Pair("决战过载", "Final overload") };
                FillOverload(overload);
                tabs.Add(overload);
            }
            return tabs;
        }

        /// <summary>A tab, locked until its feature's day (none: always open). A locked tab says when it opens (OpensNote) and, with
        /// listLocked, still lists its tiles, each locked (Tame and Twist name the hand weapons they will work on).</summary>
        StudyTab StudyTabOf(string key, string roomName, string name, StudyFeature? feature, Action<StudyTab> fill, bool listLocked = false)
        {
            var tab = new StudyTab { key = key, roomName = roomName, name = name };
            if (feature is { } opens && !FeatureOpen(opens))
            {
                tab.locked = true;
                tab.lockedNote = OpensNote(opens);
                if (listLocked) fill(tab);
                return tab;
            }
            fill(tab);
            return tab;
        }

        // ───── Tile builders ─────

        StudyEntry StudyItem(string id, StudyRoom room, string category, CardRarity rarity, Sprite icon, string title, string now, string after,
            string detail, CampaignCost? price, bool owned, string blocked, Func<bool> buy)
        {
            var state = owned || price == null ? StudyState.Owned : blocked != null || !CanAfford(price.Value) ? StudyState.Unaffordable : StudyState.Available;
            if (state == StudyState.Unaffordable) detail += "\n\n<color=#ff8a6a>" + (blocked ?? StudyShortOf(price.Value)) + "</color>";
            return new StudyEntry
            {
                id = id, room = room, category = category, rarity = rarity, icon = icon, title = title, now = now ?? "", after = after ?? "",
                detail = detail, costText = price is { } p && !owned ? PriceText(p) : "", price = owned ? null : price, state = state, buy = buy
            };
        }

        static StudyEntry StudyUnknown(string id, StudyRoom room, string category, string unlock) => new()
        {
            id = id, room = room, category = category, rarity = CardRarity.Common, title = StudyHidden, now = "", after = "",
            detail = unlock, costText = "", state = StudyState.Locked, buy = null
        };

        /// <summary>A Void tile's price as numbers, so a page can draw it as icons (the void currencies' part writes it in words only):
        /// what each kind of Void tile costs, as its purchase charges it. A tile that carries its numbers already, or has no price, is left
        /// as it is.</summary>
        void StudyVoidPrice(StudyEntry entry)
        {
            if (entry.voidEnergyCost > 0 || entry.voidAlloyCost > 0 || entry.state == StudyState.Owned || string.IsNullOrEmpty(entry.costText) || entry.id == null) return;
            if (entry.id.StartsWith("void.skill.", StringComparison.Ordinal)) entry.voidEnergyCost = rules.voidSkillCost;
            else if (entry.id.StartsWith("void.enchant.", StringComparison.Ordinal)) entry.voidAlloyCost = rules.voidWeaponEnchantCost;
            else if (entry.id == "void.mk") entry.voidAlloyCost = rules.voidMkCost;
            else if (entry.id == "void.armor") entry.voidAlloyCost = rules.voidArmorCost;
        }

        public static string PriceText(CampaignCost cost)
        {
            var parts = new List<string>();
            if (cost.alloy > 0) parts.Add(ArenaText.Pair($"合金 {cost.alloy}", $"{cost.alloy} alloy"));
            if (cost.energy > 0) parts.Add(ArenaText.Pair($"异星能量 {cost.energy}", $"{cost.energy} alien energy"));
            if (cost.dark > 0) parts.Add(ArenaText.Pair($"暗物质 {cost.dark}", $"{cost.dark} dark matter"));
            return parts.Count == 0 ? ArenaText.Pair("免费", "free") : string.Join(" + ", parts);
        }

        string StudyShortOf(CampaignCost cost)
        {
            var missing = new List<string>();
            if (Alloy < cost.alloy) missing.Add(ArenaText.Pair($"合金还差 {cost.alloy - Alloy}", $"{cost.alloy - Alloy} alloy short"));
            if (Energy < cost.energy) missing.Add(ArenaText.Pair($"异星能量还差 {cost.energy - Energy}", $"{cost.energy - Energy} alien energy short"));
            if (Dark < cost.dark) missing.Add(ArenaText.Pair($"暗物质还差 {cost.dark - Dark}", $"{cost.dark - Dark} dark matter short"));
            return missing.Count > 0 ? string.Join(ArenaText.Pair("，", ", "), missing) : ArenaText.Pair("现在还买不了", "Can't buy this yet");
        }

        V2ArtSet StudyArt => gm && gm.hud && gm.hud.v2Hud ? gm.hud.v2Hud.art : null;
        static Sprite StudyIcon(Sprite[] sprites, int index) => sprites != null && index >= 0 && index < sprites.Length ? sprites[index] : null;
        Sprite StudyWeaponIcon(WeaponForm form) => StudyArt ? StudyIcon(StudyArt.weaponSprites, (int)form) : null;
        Sprite StudyAxisIcon(UpgradeAxis axis) => StudyArt ? StudyIcon(StudyArt.axisIcons, axis switch { UpgradeAxis.Infusion => 0, UpgradeAxis.Power => 1, UpgradeAxis.Tempo => 2, UpgradeAxis.Reach => 3, UpgradeAxis.Twist => 4, _ => 5 }) : null;
        Sprite StudyElementIcon(ElementKind element) => StudyArt ? StudyIcon(StudyArt.elementIcons, (int)element - 1) : null;

        /// <summary>A colour for steps along a ladder of `top` steps, white first and orange last.</summary>
        static CardRarity StudyLadder(int step, int top)
        {
            float share = top <= 1 ? 1f : (step - 1) / (float)(top - 1);
            return share < .2f ? CardRarity.Common : share < .4f ? CardRarity.Rare : share < .65f ? CardRarity.Exceptional : share < .9f ? CardRarity.Epic : CardRarity.Legendary;
        }

        /// <summary>A rarity by its colour, as the research levels name what they open.</summary>
        static string RarityColourName(CardRarity rarity) => rarity switch
        {
            CardRarity.Common => ArenaText.Pair("白色", "white"),
            CardRarity.Rare => ArenaText.Pair("绿色", "green"),
            CardRarity.Exceptional => ArenaText.Pair("蓝色", "blue"),
            CardRarity.Epic => ArenaText.Pair("紫色", "purple"),
            CardRarity.Legendary => ArenaText.Pair("橙色", "orange"),
            _ => ArenaTerms.Rarity(rarity)
        };

        // ───── The weapon column ─────

        void FillUpgrades(StudyTab tab)
        {
            string category = tab.name;
            // The weapon Mk: one tile, the shared Mk (with sharedWeaponMk off, the weapon a purchase raises).
            int from = NextMkFrom;
            var target = rules.sharedWeaponMk ? null : MkTarget;
            var mkPrice = rules.MkPrice(from);
            float damageNow = rules.MkDamage(from), damageNext = rules.MkDamage(from + 1);
            string who = rules.sharedWeaponMk ? ArenaText.Pair("所有异常武器", "every anomaly weapon") : target != null ? target.FormName : ArenaText.Pair("异常武器", "the anomaly weapon");
            string mkDetail = rules.sharedWeaponMk
                ? ArenaText.Pair("所有异常武器一起升级（开局的小手枪除外）。", "Raises every anomaly weapon at once (not the starting pistol).")
                : ArenaText.Pair("先升手上这把异常武器。", "Raises the anomaly weapon in your hand first.");
            string milestones = string.Join(" / ", Array.ConvertAll(rules.weaponMkMilestones ?? Array.Empty<int>(), m => "Mk " + m));
            if (milestones.Length > 0)
                mkDetail += "\n" + ArenaText.Pair($"到 {milestones} 时，每档再加 {rules.mkMilestoneDamage * 100f:0}% 伤害和 {rules.mkMilestonePenetration * 100f:0}% 穿透。",
                    $"At {milestones}: +{rules.mkMilestoneDamage * 100f:0}% damage and +{rules.mkMilestonePenetration * 100f:0}% penetration each.");
            if (mkPrice == null) mkDetail += "\n" + ArenaText.Pair($"合金最多升到 Mk {rules.MaxAlloyMk}。", $"Alloy takes it up to Mk {rules.MaxAlloyMk}.");
            var mk = StudyItem("mk", StudyRoom.Armament, category, StudyLadder(Mathf.Min(from + 1, rules.MaxAlloyMk), rules.MaxAlloyMk), StudyAxisIcon(UpgradeAxis.Power),
                ArenaText.Pair("武器型号", "Weapon Mk"),
                $"Mk {from}", mkPrice != null ? $"Mk {from + 1}" : "",
                mkDetail, mkPrice, mkPrice == null,
                !rules.sharedWeaponMk && target == null ? ArenaText.Pair("先从武器箱拿一把异常武器", "Take an anomaly weapon from a weapon crate first") : null,
                TryBuyWeaponDamage);
            mk.effect = mkPrice != null
                ? ArenaText.Pair($"{who}的伤害 ×{damageNow:0.##} → ×{damageNext:0.##}", $"Damage of {who} ×{damageNow:0.##} → ×{damageNext:0.##}")
                : ArenaText.Pair($"{who}的伤害 ×{damageNow:0.##}", $"Damage of {who} ×{damageNow:0.##}");
            tab.entries.Add(mk);
            // Armor: five levels, each one player level (max HP and max charge).
            var progression = gm.progression;
            var growth = progression ? progression.Rules : null;
            var armorPrice = PlayerLevelCost;
            int armor = ArmorLevel;
            float hpStep = growth ? growth.maxHpPerLevel : 0f, energyStep = growth ? growth.maxEnergyPerLevel : 0f;
            float hp = (progression ? progression.Stats.maxHp : 0f) + DayHpBonus, maxEnergy = progression ? progression.Stats.maxEnergy : 0f;
            var armorItem = StudyItem("armor", StudyRoom.Armament, category, StudyLadder(Mathf.Min(armor + 1, rules.MaxArmorLevel), rules.MaxArmorLevel), art ? art.armor : null,
                ArenaText.Pair("护甲", "Armor"),
                ArenaText.Pair($"{armor} 级", $"Level {armor}"),
                armorPrice != null ? ArenaText.Pair($"{armor + 1} 级", $"Level {armor + 1}") : "",
                ArenaText.Pair($"每级生命上限 +{hpStep:0}、充能上限 +{energyStep:0}，并回满生命（共 {rules.MaxArmorLevel} 级）。",
                    $"Each level: max HP +{hpStep:0}, max charge +{energyStep:0}, and a full heal ({rules.MaxArmorLevel} levels)."),
                armorPrice, armorPrice == null, null, TryBuyPlayerLevel);
            armorItem.effect = armorPrice != null
                ? ArenaText.Pair($"生命上限 {hp:0} → {hp + hpStep:0}", $"Max HP {hp:0} → {hp + hpStep:0}")
                : ArenaText.Pair($"生命上限 {hp:0}", $"Max HP {hp:0}");
            tab.entries.Add(armorItem);
        }

        /// <summary>Tame or Twist, one tile per anomaly weapon in hand (hand: which one). Before the feature's day the tiles are locked and
        /// say when it opens, so a page can still show the weapons.</summary>
        void FillTameTwist(StudyTab tab, UpgradeAxis axis)
        {
            var weapons = gm.runWeapons;
            if (!weapons) return;
            var price = new CampaignCost(axis == UpgradeAxis.Tame ? rules.tameAlloy : rules.twistAlloy);
            string name = ArenaTerms.Upgrade(axis), kind = axis == UpgradeAxis.Tame ? "tame" : "twist";
            for (int hand = 0; hand < weapons.Hand.Length; hand++)
            {
                var w = weapons.Hand[hand];
                if (w == null || !w.IsAnomalous) continue;
                StudyEntry entry;
                if (tab.locked)
                {
                    entry = StudyUnknown($"{kind}.{w.form}", StudyRoom.Armament, tab.name, tab.lockedNote);
                    entry.title = w.Label;
                    entry.icon = StudyWeaponIcon(w.form);
                    entry.rarity = ArenaRarity.ForWeaponCard(axis);
                }
                else
                {
                    bool owned = w.Has(axis);
                    string brief = w.revealed ? ArenaTerms.BriefUpgradeDescription(w.form, w.variant, axis) : "";
                    string text = (!w.revealed ? ArenaText.Pair("这把武器的异常还没揭晓。", "This weapon's anomaly hasn't been revealed yet.")
                                      : brief.Length > 0 ? brief : weapons.UpgradeDescription(w, axis))
                        + "\n" + TameTwistBonusText(axis); // its attack speed or damage besides (V2Campaign.Days.cs)
                    string blocked = !w.revealed ? ArenaText.Pair("先用它攻击一次，揭晓它的异常", "Fire it once first to reveal its anomaly") : null;
                    var weapon = w;
                    entry = StudyItem($"{kind}.{w.form}", StudyRoom.Armament, tab.name, ArenaRarity.ForWeaponCard(axis), StudyWeaponIcon(w.form),
                        w.Label, owned ? ArenaText.Pair($"已{name}", $"Has {name}") : ArenaText.Pair($"未{name}", $"No {name} yet"), owned ? "" : ArenaText.Pair($"已{name}", $"Has {name}"),
                        text, price, owned, blocked, () => TryTameOrTwist(weapon, axis));
                }
                entry.hand = hand;
                tab.entries.Add(entry);
            }
            if (tab.entries.Count == 0) tab.emptyNote = ArenaText.Pair("这一项只能用在手持的异常武器上，你手上现在没有。", "This works only on an anomaly weapon in your hand, and you aren't holding one.");
        }

        // ───── The energy research column ─────

        /// <summary>The research level tile, last in a line's tab: its next level, coloured by the rarest items it opens; effect names the
        /// colours it opens.</summary>
        void AddResearchTile(StudyTab tab, ResearchLine line)
        {
            int tier = ResearchTierShown(line);
            var price = rules.ResearchPrice(tier);
            CardRarity opens = CardRarity.Common;
            var colours = new List<string>();
            foreach (var r in StudyRarities)
                if (rules.RarityTier(r) == tier + 1) { opens = r; colours.Add(RarityColourName(r)); }
            var tile = StudyItem("tier." + line, StudyRoom.Energy, tab.name, price != null ? opens : CardRarity.Legendary, art ? art.energyLab : null,
                ResearchName(line),
                ArenaText.Pair($"{tier} 级", $"Level {tier}"), price != null ? ArenaText.Pair($"{tier + 1} 级", $"Level {tier + 1}") : "",
                ArenaText.Pair($"每升一级开放更强的项目（共 {rules.MaxResearchTier} 级）。", $"Each level opens stronger items ({rules.MaxResearchTier} levels)."),
                price, price == null, null, () => TryBuyResearchTier(line));
            string opened = string.Join(ArenaText.Pair("和", " and "), colours);
            tile.effect = price != null && colours.Count > 0 ? ArenaText.Pair($"开放{opened}品质", $"Opens {opened} items") : "";
            tab.entries.Add(tile);
        }

        static readonly CardRarity[] StudyRarities = { CardRarity.Common, CardRarity.Rare, CardRarity.Exceptional, CardRarity.Epic, CardRarity.Legendary };

        string StudyTierNote(ResearchLine line, int level) => ArenaText.Pair($"{ResearchName(line)}到 {level} 级后揭晓。", $"Revealed at {ResearchName(line)} level {level}.");

        void FillBody(StudyTab tab)
        {
            // Stat lines (CampaignRules.statLineMode Replace): one tile per stat, its next step only (V2Campaign.Days.cs).
            if (rules.statLineMode == StatLineMode.Replace) FillBodyLines(tab);
            else FillBodyStacks(tab);
            AddResearchTile(tab, ResearchLine.Body);
        }

        /// <summary>The body tab with every stat at every rarity once (CampaignRules.statLineMode Stack).</summary>
        void FillBodyStacks(StudyTab tab)
        {
            var progression = gm.progression;
            var rows = progression && progression.Rules ? progression.Rules.statCards : null;
            if (rows == null) return;
            int tier = ResearchTierShown(ResearchLine.Body);
            foreach (var rarity in StudyRarities)
                foreach (var row in rows)
                {
                    if (row == null || row.retired || !rules.BodySells(row.stat)) continue;
                    var stat = row.stat;
                    string id = $"stat.{stat}.{rarity}";
                    if (rules.RarityTier(rarity) > tier) { tab.entries.Add(StudyUnknown(id, StudyRoom.Energy, tab.name, StudyTierNote(ResearchLine.Body, rules.RarityTier(rarity)))); continue; }
                    var offer = new StatCardOffer(stat, rarity, row.At(rarity), row.bonus, row.BonusAt(rarity));
                    var stats = progression.Stats;
                    var after = stats.Copy();
                    after.Add(stat, offer.Value);
                    if (offer.Bonus != StatBonus.None) after.AddBonus(offer.Bonus, offer.BonusValue);
                    bool owned = StatBought(stat, rarity);
                    string blocked = stats.AtCap(stat) ? ArenaText.Pair("这项已到上限", "This stat is at its cap") : null;
                    tab.entries.Add(StudyItem(id, StudyRoom.Energy, tab.name, rarity, StudyArt ? StudyIcon(StudyArt.statIcons, (int)stat) : null, offer.Title,
                        StudyStatValue(stat, stats), owned ? "" : StudyStatValue(stat, after),
                        offer.Description, new CampaignCost(0, rules.RarityEnergy(rarity)), owned, blocked, () => TryBuyStat(stat, rarity)));
                }
        }

        /// <summary>A stat as the workshop shows it.</summary>
        static string StudyStatValue(StatId stat, RunStats s) => stat switch
        {
            StatId.MaxHp => $"{s.maxHp:0}",
            StatId.MoveSpeed => $"{s.moveSpeed:0.#}",
            StatId.Damage => $"×{s.DamageMultiplier:0.##}",
            StatId.AttackSpeed => $"+{s.attackSpeedBonus * 100f:0}%",
            StatId.Protection => $"{s.armor:0}",
            StatId.MaxEnergy => $"{s.maxEnergy:0}",
            StatId.ElementPenetration => $"{s.elementPenetration * 100f:0}%",
            StatId.CritChance => $"{s.critChance * 100f:0}%",
            _ => $"{s.Value(stat):0.##}"
        };

        void FillSkills(StudyTab tab)
        {
            var skills = gm.skills;
            if (skills && skills.Catalog && skills.Catalog.skills != null)
            {
                int tier = ResearchTierShown(ResearchLine.Skills);
                float costScale = Mathf.Max(0f, SkillLoadout.CostScale?.Invoke() ?? 1f), cooldownScale = Mathf.Max(0f, SkillLoadout.CooldownScale?.Invoke() ?? 1f);
                var list = new List<SkillDefinition>();
                foreach (var definition in skills.Catalog.skills) if (definition && !definition.greaterVoid) list.Add(definition);
                list.Sort((a, b) => a.category != b.category ? a.category.CompareTo(b.category) : a.id.CompareTo(b.id));
                foreach (var definition in list)
                {
                    var id = definition.id;
                    int next = NextSkillLevel(id, out bool learned);
                    string key = "skill." + id;
                    bool top = next > SkillDefinition.MaxLevel;
                    var rarity = ArenaRarity.ForSkill(definition, Mathf.Min(next, SkillDefinition.MaxLevel));
                    if (!learned && rules.SkillCategoryTier(definition.category) > tier)
                    {
                        tab.entries.Add(StudyUnknown(key, StudyRoom.Energy, tab.name, StudyTierNote(ResearchLine.Skills, rules.SkillCategoryTier(definition.category))));
                        continue;
                    }
                    if (!top && rules.RarityTier(rarity) > tier) { tab.entries.Add(StudyUnknown(key, StudyRoom.Energy, tab.name, StudyTierNote(ResearchLine.Skills, rules.RarityTier(rarity)))); continue; }
                    string blocked = !learned && skills.OwnedCount >= skills.Slots.Length ? ArenaText.Pair($"技能栏已满（一共 {skills.Slots.Length} 个）", $"All {skills.Slots.Length} skill slots are full") : null;
                    int shown = Mathf.Min(next, SkillDefinition.MaxLevel);
                    string detail = SkillInShort(definition, shown) + "\n" + ArenaText.Pair($"消耗 {definition.cost * costScale:0} 充能 · 冷却 {definition.Cooldown(shown) * cooldownScale:0.#} 秒",
                        $"{definition.cost * costScale:0} charge · {definition.Cooldown(shown) * cooldownScale:0.#} s cooldown");
                    tab.entries.Add(StudyItem(key, StudyRoom.Energy, tab.name, rarity, StudyArt ? WhiteboxIcons.SkillOr(StudyIcon(StudyArt.skillIcons, (int)id), (int)id) : art ? art.skill : null, ArenaTerms.Skill(id),
                        learned ? ArenaText.Pair($"等级 {next - 1}", $"Level {next - 1}") : ArenaText.Pair("未学", "Not learned"),
                        top ? "" : ArenaText.Pair($"等级 {next}", $"Level {next}"),
                        detail, top ? null : new CampaignCost(0, rules.RarityEnergy(rarity)), top, blocked, () => TryBuySkill(id)));
                }
            }
            AddResearchTile(tab, ResearchLine.Skills);
        }

        void FillInfusion(StudyTab tab)
        {
            var weapons = gm.runWeapons;
            if (weapons && rules.infusionChoices != null)
            {
                int tier = ResearchTierShown(ResearchLine.Infusion);
                float floor = rules.InfusionFloor(Mathf.Max(1, Day), tier, TyrantFight);
                string floorNote = ArenaText.Pair($"附魔保底：燃烧和中毒每秒至少造成 {floor:0} 伤害。", $"Infusion floor: your burns and poisons deal at least {floor:0} per second.");
                var held = new List<(RunWeapon weapon, int hand)>();
                for (int i = 0; i < weapons.Hand.Length; i++) if (weapons.Hand[i] is { IsAnomalous: true, builtInElement: false } w) held.Add((w, i));
                foreach (var w in weapons.Auto) if (w is { IsAnomalous: true, builtInElement: false }) held.Add((w, -1));
                foreach (var (w, hand) in held)
                {
                    var weapon = w;
                    var own = weapons.ElementOf(w);
                    foreach (var choice in rules.infusionChoices)
                    {
                        var element = choice.element;
                        if (element is ElementKind.None or ElementKind.Void) continue;
                        string id = $"infuse.{w.form}.{element}";
                        StudyEntry entry;
                        if (rules.RarityTier(choice.rarity) > tier) entry = StudyUnknown(id, StudyRoom.Energy, tab.name, StudyTierNote(ResearchLine.Infusion, rules.RarityTier(choice.rarity)));
                        else
                        {
                            bool owned = own == element;
                            string rule = ElementInShort(element) + ArenaTerms.BossImmuneNote(element);
                            string detail = (string.IsNullOrEmpty(rule) ? "" : rule + "\n")
                                + (own != ElementKind.None && !owned ? ArenaText.Pair($"会替换这把武器现有的{ArenaTerms.Element(own)}属性。", $"This replaces the weapon's current {ArenaTerms.Element(own)}.") + "\n" : "") + floorNote;
                            entry = StudyItem(id, StudyRoom.Energy, tab.name, choice.rarity, StudyElementIcon(element),
                                ArenaText.Pair($"{w.FormName} · {ArenaTerms.Element(element)}", $"{w.FormName} · {ArenaTerms.Element(element)}"),
                                ArenaTerms.Element(own), owned ? "" : ArenaTerms.Element(element),
                                detail, new CampaignCost(0, rules.RarityEnergy(choice.rarity)), owned, null, () => TryInfuse(weapon, element));
                        }
                        entry.hand = hand;
                        tab.entries.Add(entry);
                    }
                }
                if (tab.entries.Count == 0) tab.emptyNote = ArenaText.Pair("你没有能附魔的异常武器。自带元素的武器不能附魔。", "None of your anomaly weapons can be infused. Weapons with a built-in element can't take an infusion.");
            }
            AddResearchTile(tab, ResearchLine.Infusion);
        }

        /// <summary>What an element does, in one short line for its infusion tile (the cards keep the full rule, ArenaTerms.ElementRule).</summary>
        static string ElementInShort(ElementKind element) => element switch
        {
            ElementKind.Fire => ArenaText.Pair("命中会点燃敌人，让它持续掉血。", "Hits set enemies on fire, so they keep losing HP."),
            ElementKind.Poison => ArenaText.Pair("命中会叠毒，毒每秒都会伤害敌人，无视护盾。", "Hits stack poison that hurts every second, through shields."),
            ElementKind.Frost => ArenaText.Pair("命中会叠冰冻，让敌人变慢，叠满会把它冻住。", "Hits stack frost that slows enemies and freezes them when full."),
            ElementKind.Lightning => ArenaText.Pair("命中会叠雷电，让敌人受到更多伤害，叠满会麻痹它；雷电还会传给附近的敌人。",
                "Hits stack lightning: enemies take more damage and are paralysed when full, and it jumps to enemies nearby."),
            ElementKind.Earth => ArenaText.Pair("命中时把一部分伤害变成你的护盾。", "Hits turn part of their damage into your shield."),
            ElementKind.Light => ArenaText.Pair("命中时按伤害给你回血，对虚空敌人伤害更高。", "Hits heal you by part of their damage and hurt void enemies more."),
            ElementKind.Void => ArenaText.Pair("命中时按伤害给你回充能。", "Hits restore your charge by part of their damage."),
            _ => ""
        };

        // ───── The final overload ─────

        void FillOverload(StudyTab tab)
        {
            foreach (bool shield in new[] { true, false })
                foreach (bool withEnergy in new[] { false, true })
                {
                    int bought = shield ? overloadShieldBuys : overloadDamageBuys;
                    float share = shield ? rules.overloadShieldShare : rules.overloadDamageShare;
                    bool full = bought >= rules.overloadMaxBuys;
                    var price = withEnergy ? new CampaignCost(0, rules.overloadEnergy) : new CampaignCost(rules.overloadAlloy);
                    bool s = shield, e = withEnergy;
                    // StudyRoom has no column of its own for these: they carry Armament, and the tab sits in the weapon column.
                    tab.entries.Add(StudyItem($"overload.{(shield ? "shield" : "damage")}.{(withEnergy ? "energy" : "alloy")}", StudyRoom.Armament, tab.name, CardRarity.Legendary,
                        art ? shield ? art.shield : art.durability : null,
                        shield ? ArenaText.Pair("最终决战开局护盾", "Final Battle: opening shield") : ArenaText.Pair("最终决战伤害加成", "Final Battle: damage bonus"),
                        $"+{bought * share * 100f:0}%", full ? "" : $"+{(bought + 1) * share * 100f:0}%",
                        (shield ? ArenaText.Pair($"决战开场多一层护盾：每次 +生命上限的 {share * 100f:0}%。", $"The final battle opens with a shield: +{share * 100f:0}% of max HP each time.")
                            : ArenaText.Pair($"决战中武器和技能伤害 +{share * 100f:0}%，可以叠加。", $"Weapons and skills deal +{share * 100f:0}% in the final battle; it stacks."))
                        + "\n" + ArenaText.Pair($"合金和能量合计最多买 {rules.overloadMaxBuys} 次。", $"Up to {rules.overloadMaxBuys} times, alloy and energy together."),
                        price, full, null, () => TryBuyOverload(s, e)));
                }
        }
    }
}

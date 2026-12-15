using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 数据驱动战斗修饰器底座：汇总局内军策（及后续局外军略/羁绊）词条并实施安全上限封顶。
    public sealed class CombatModifiers
    {
        public const float MaxAttackSpeedMultiplier = 2.40f;
        public const float MaxFactionComboCooldownReduce = 0.55f;
        public const float MaxUpgradeCostDiscount = 0.40f;
        public const float MaxArmorPierce = 0.85f;
        public const float MaxStratagemRefundRatio = 0.50f;

        public float GlobalDamageAdd { get; private set; }
        public float GlobalAttackSpeedAdd { get; private set; }
        public float GlobalRangeAdd { get; private set; }
        public float ArmorPierceAdd { get; private set; }
        public float UpgradeCostDiscount { get; private set; }
        public float StratagemChargeAdd { get; private set; }
        public float StratagemRadiusAdd { get; private set; }
        public float StratagemBossStunAdd { get; private set; }
        public float StratagemRefundRatio { get; private set; }
        public float FactionComboCooldownReduce { get; private set; }
        public float FactionComboDistanceAdd { get; private set; }
        public float FactionComboWeiRadiusAdd { get; private set; }
        public float GlobalFactionComboDamageAdd { get; private set; }
        public float BurnDurationAdd { get; private set; }
        public float StatusTargetDamageAdd { get; private set; }
        public float LowHpThreshold { get; private set; }
        public float LowHpDamageAdd { get; private set; }
        public float BossDamageAdd { get; private set; }
        public float ShieldEliteDamageAdd { get; private set; }
        public float Tier3DamageAdd { get; private set; }
        public float Tier3AttackSpeedAdd { get; private set; }
        public float PerTier3HeroDamageAdd { get; private set; }
        public float PerTier3HeroDamageCap { get; private set; }
        public float FallbackDamageAdd { get; private set; }
        public int CleanWaveCastleHeal { get; private set; }

        public bool HasStratagemHaste { get; private set; }
        public bool HasBurstBonusCharge { get; private set; }
        public bool HasStratagemRefundAndExecute { get; private set; }
        public bool HasComboResetCharge { get; private set; }
        public bool HasEliteDeathSplash { get; private set; }
        public bool HasFodderFireNova { get; private set; }
        public bool HasBossStepGold { get; private set; }
        public bool HasSkillBonusPierce { get; private set; }

        internal float StratagemHasteUntil;

        private readonly Dictionary<string, float> factionDamageAdd = new Dictionary<string, float>();
        private readonly Dictionary<string, float> factionAttackSpeedAdd = new Dictionary<string, float>();
        private readonly Dictionary<string, float> factionRangeAdd = new Dictionary<string, float>();
        private readonly Dictionary<string, float> factionComboDamageAdd = new Dictionary<string, float>();
        private readonly Dictionary<string, float> roleDamageAdd = new Dictionary<string, float>();
        private readonly Dictionary<string, float> roleAttackSpeedAdd = new Dictionary<string, float>();
        private readonly Dictionary<string, float> roleRangeAdd = new Dictionary<string, float>();

        internal void Reset()
        {
            GlobalDamageAdd = 0f;
            GlobalAttackSpeedAdd = 0f;
            GlobalRangeAdd = 0f;
            ArmorPierceAdd = 0f;
            UpgradeCostDiscount = 0f;
            StratagemChargeAdd = 0f;
            StratagemRadiusAdd = 0f;
            StratagemBossStunAdd = 0f;
            StratagemRefundRatio = 0f;
            FactionComboCooldownReduce = 0f;
            FactionComboDistanceAdd = 0f;
            FactionComboWeiRadiusAdd = 0f;
            GlobalFactionComboDamageAdd = 0f;
            BurnDurationAdd = 0f;
            StatusTargetDamageAdd = 0f;
            LowHpThreshold = 0f;
            LowHpDamageAdd = 0f;
            BossDamageAdd = 0f;
            ShieldEliteDamageAdd = 0f;
            Tier3DamageAdd = 0f;
            Tier3AttackSpeedAdd = 0f;
            PerTier3HeroDamageAdd = 0f;
            PerTier3HeroDamageCap = 0f;
            FallbackDamageAdd = 0f;
            CleanWaveCastleHeal = 0;

            HasStratagemHaste = false;
            HasBurstBonusCharge = false;
            HasStratagemRefundAndExecute = false;
            HasComboResetCharge = false;
            HasEliteDeathSplash = false;
            HasFodderFireNova = false;
            HasBossStepGold = false;
            HasSkillBonusPierce = false;

            factionDamageAdd.Clear();
            factionAttackSpeedAdd.Clear();
            factionRangeAdd.Clear();
            factionComboDamageAdd.Clear();
            roleDamageAdd.Clear();
            roleAttackSpeedAdd.Clear();
            roleRangeAdd.Clear();
        }

        internal void Rebuild(IList<TacticCardDefinition> catalog, IList<PickedTacticEntry> picked, float extraFallbackDamageAdd, MetaBattleBonus metaBonus = null)
        {
            Reset();
            FallbackDamageAdd = Math.Max(0f, extraFallbackDamageAdd);
            if (metaBonus != null && metaBonus.IsActive)
            {
                GlobalDamageAdd += Math.Max(0f, metaBonus.GlobalDamageAdd);
                ArmorPierceAdd += Math.Max(0f, metaBonus.ArmorPierceAdd);
                GlobalRangeAdd += Math.Max(0f, metaBonus.GlobalRangeAdd);
                UpgradeCostDiscount += Math.Max(0f, metaBonus.UpgradeCostDiscount);
                StratagemChargeAdd += Math.Max(0f, metaBonus.StratagemChargeAdd);
                StratagemRadiusAdd += Math.Max(0f, metaBonus.StratagemRadiusAdd);
                FactionComboCooldownReduce += Math.Max(0f, metaBonus.FactionComboCooldownReduce);
                GlobalFactionComboDamageAdd += Math.Max(0f, metaBonus.GlobalFactionComboDamageAdd);
                StatusTargetDamageAdd += Math.Max(0f, metaBonus.StatusTargetDamageAdd);
            }
            if (catalog == null || picked == null) return;

            for (int i = 0; i < picked.Count; i++)
            {
                PickedTacticEntry entry = picked[i];
                if (entry == null || entry.Stacks <= 0) continue;
                TacticCardDefinition card = FindCard(catalog, entry.CardId);
                if (card == null) continue;
                int stacks = entry.Stacks;

                if (card.DamageAdd > 0f)
                {
                    if (!string.IsNullOrEmpty(card.TargetFaction))
                        AddDict(factionDamageAdd, card.TargetFaction, card.DamageAdd * stacks);
                    else if (!string.IsNullOrEmpty(card.TargetRole))
                        AddDict(roleDamageAdd, card.TargetRole, card.DamageAdd * stacks);
                    else
                        GlobalDamageAdd += card.DamageAdd * stacks;
                }
                if (card.AttackSpeedAdd > 0f)
                {
                    if (!string.IsNullOrEmpty(card.TargetFaction))
                        AddDict(factionAttackSpeedAdd, card.TargetFaction, card.AttackSpeedAdd * stacks);
                    else if (!string.IsNullOrEmpty(card.TargetRole))
                        AddDict(roleAttackSpeedAdd, card.TargetRole, card.AttackSpeedAdd * stacks);
                    else
                        GlobalAttackSpeedAdd += card.AttackSpeedAdd * stacks;
                }
                if (card.RangeAdd > 0f)
                {
                    if (!string.IsNullOrEmpty(card.TargetFaction))
                        AddDict(factionRangeAdd, card.TargetFaction, card.RangeAdd * stacks);
                    else if (!string.IsNullOrEmpty(card.TargetRole))
                        AddDict(roleRangeAdd, card.TargetRole, card.RangeAdd * stacks);
                    else
                        GlobalRangeAdd += card.RangeAdd * stacks;
                }

                ArmorPierceAdd += card.ArmorPierceAdd * stacks;
                UpgradeCostDiscount += card.UpgradeCostDiscount * stacks;
                StratagemChargeAdd += card.StratagemChargeAdd * stacks;
                StratagemRadiusAdd += card.StratagemRadiusAdd * stacks;
                StratagemBossStunAdd += card.StratagemBossStunAdd * stacks;
                FactionComboCooldownReduce += card.FactionComboCooldownReduce * stacks;
                FactionComboDistanceAdd += card.FactionComboDistanceAdd * stacks;
                if (card.FactionComboDamageAdd > 0f && !string.IsNullOrEmpty(card.TargetFaction))
                    AddDict(factionComboDamageAdd, card.TargetFaction, card.FactionComboDamageAdd * stacks);
                if (card.FactionComboRadiusAdd > 0f)
                {
                    if (string.IsNullOrEmpty(card.TargetFaction) || card.TargetFaction == "wei")
                        FactionComboWeiRadiusAdd += card.FactionComboRadiusAdd * stacks;
                }
                BurnDurationAdd += card.BurnDurationAdd * stacks;
                StatusTargetDamageAdd += card.StatusTargetDamageAdd * stacks;
                if (card.LowHpDamageAdd > 0f && card.LowHpThreshold > 0f)
                {
                    LowHpThreshold = Math.Max(LowHpThreshold, card.LowHpThreshold);
                    LowHpDamageAdd += card.LowHpDamageAdd * stacks;
                }
                BossDamageAdd += card.BossDamageAdd * stacks;
                ShieldEliteDamageAdd += card.ShieldEliteDamageAdd * stacks;
                Tier3DamageAdd += card.Tier3DamageAdd * stacks;
                Tier3AttackSpeedAdd += card.Tier3AttackSpeedAdd * stacks;
                if (card.PerTier3HeroDamageAdd > 0f)
                {
                    PerTier3HeroDamageAdd += card.PerTier3HeroDamageAdd * stacks;
                    PerTier3HeroDamageCap = Math.Max(PerTier3HeroDamageCap, card.PerTier3HeroDamageCap);
                }
                CleanWaveCastleHeal += card.CleanWaveCastleHeal * stacks;

                if (card.HookId == "stratagem_haste_6s") HasStratagemHaste = true;
                else if (card.HookId == "burst_bonus_charge") HasBurstBonusCharge = true;
                else if (card.HookId == "stratagem_refund_35")
                {
                    HasStratagemRefundAndExecute = true;
                    StratagemRefundRatio += 0.35f;
                }
                else if (card.HookId == "combo_reset_charge") HasComboResetCharge = true;
                else if (card.HookId == "elite_death_splash") HasEliteDeathSplash = true;
                else if (card.HookId == "fodder_fire_nova") HasFodderFireNova = true;
                else if (card.HookId == "boss_step_gold") HasBossStepGold = true;
                else if (card.HookId == "skill_bonus_pierce") HasSkillBonusPierce = true;
            }
        }

        public float GetOffenseDamageAdd(HeroUnit hero, int tier3HeroCount)
        {
            float add = GlobalDamageAdd + FallbackDamageAdd;
            if (PerTier3HeroDamageAdd > 0f && tier3HeroCount > 0)
            {
                float bonus = tier3HeroCount * PerTier3HeroDamageAdd;
                if (PerTier3HeroDamageCap > 0f) bonus = Math.Min(PerTier3HeroDamageCap, bonus);
                add += bonus;
            }
            if (hero != null && hero.Definition != null)
            {
                add += GetDict(factionDamageAdd, hero.Definition.Faction);
                add += GetDict(roleDamageAdd, hero.Definition.Role);
                if (hero.Level >= BattleSession.MaxHeroLevel) add += Tier3DamageAdd;
            }
            return add;
        }

        public float GetTargetConditionDamageAdd(EnemyUnit enemy, float now)
        {
            if (enemy == null || enemy.Definition == null) return 0f;
            float add = 0f;
            if (StatusTargetDamageAdd > 0f && IsUnderNegativeStatus(enemy, now))
                add += StatusTargetDamageAdd;
            if (LowHpDamageAdd > 0f && LowHpThreshold > 0f && enemy.MaxHealth > 0f && (enemy.Health / enemy.MaxHealth) < LowHpThreshold)
                add += LowHpDamageAdd;
            if (BossDamageAdd > 0f && enemy.Definition.IsBoss)
                add += BossDamageAdd;
            if (ShieldEliteDamageAdd > 0f && IsShieldOrElite(enemy))
                add += ShieldEliteDamageAdd;
            return add;
        }

        public float GetDamageMultiplier(HeroUnit hero, EnemyUnit enemy, int tier3HeroCount, float now)
        {
            float offense = GetOffenseDamageAdd(hero, tier3HeroCount);
            float cond = GetTargetConditionDamageAdd(enemy, now);
            return (1f + offense) * (1f + cond);
        }

        public float GetAttackSpeedMultiplier(HeroUnit hero, float now)
        {
            float add = GlobalAttackSpeedAdd;
            if (hero != null && hero.Definition != null)
            {
                add += GetDict(factionAttackSpeedAdd, hero.Definition.Faction);
                add += GetDict(roleAttackSpeedAdd, hero.Definition.Role);
                if (hero.Level >= BattleSession.MaxHeroLevel) add += Tier3AttackSpeedAdd;
            }
            if (HasStratagemHaste && now < StratagemHasteUntil)
                add += 0.30f;
            return Math.Min(MaxAttackSpeedMultiplier, 1f + Math.Max(0f, add));
        }

        public float GetRangeMultiplier(HeroUnit hero)
        {
            float add = GlobalRangeAdd;
            if (hero != null && hero.Definition != null)
            {
                add += GetDict(factionRangeAdd, hero.Definition.Faction);
                add += GetDict(roleRangeAdd, hero.Definition.Role);
            }
            return 1f + Math.Max(0f, add);
        }

        public float GetArmorPierce()
        {
            return Math.Min(MaxArmorPierce, Math.Max(0f, ArmorPierceAdd));
        }

        public float GetUpgradeCostMultiplier()
        {
            float discount = Math.Min(MaxUpgradeCostDiscount, Math.Max(0f, UpgradeCostDiscount));
            return 1f - discount;
        }

        public float GetFactionComboCooldownMultiplier()
        {
            float reduce = Math.Min(MaxFactionComboCooldownReduce, Math.Max(0f, FactionComboCooldownReduce));
            return 1f - reduce;
        }

        public float GetFactionComboDamageMultiplier(string faction)
        {
            return 1f + Math.Max(0f, GlobalFactionComboDamageAdd) + GetDict(factionComboDamageAdd, faction);
        }

        public float GetStratagemRefundRatio()
        {
            return Math.Min(MaxStratagemRefundRatio, Math.Max(0f, StratagemRefundRatio));
        }

        public static bool IsUnderNegativeStatus(EnemyUnit enemy, float now)
        {
            if (enemy == null) return false;
            return now < enemy.BurnUntil ||
                   now < enemy.EmberUntil ||
                   now < enemy.PoisonUntil ||
                   now < enemy.SlowUntil ||
                   now < enemy.VulnerableUntil ||
                   now < enemy.DisciplineVulnUntil ||
                   now < enemy.VendettaUntil;
        }

        public static bool IsShieldOrElite(EnemyUnit enemy)
        {
            if (enemy == null || enemy.Definition == null || enemy.Definition.IsBoss) return false;
            string id = enemy.Definition.Id;
            string skill = enemy.Definition.Skill;
            return id == "shield" || id == "elite" || skill == "shield" || skill == "armored";
        }

        private static TacticCardDefinition FindCard(IList<TacticCardDefinition> catalog, string id)
        {
            for (int i = 0; i < catalog.Count; i++)
                if (catalog[i] != null && catalog[i].Id == id) return catalog[i];
            return null;
        }

        private static void AddDict(Dictionary<string, float> dict, string key, float value)
        {
            if (string.IsNullOrEmpty(key)) return;
            float current;
            dict.TryGetValue(key, out current);
            dict[key] = current + value;
        }

        private static float GetDict(Dictionary<string, float> dict, string key)
        {
            if (string.IsNullOrEmpty(key)) return 0f;
            float value;
            return dict.TryGetValue(key, out value) ? value : 0f;
        }
    }
}

using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 子项目 A 轻肉鸽波间军策平铺数据模型（零反射，兼容 JsonUtility 与 WebGL/IL2CPP）。
    [Serializable]
    public class TacticCardDefinition
    {
        public string Id;
        public string Name;
        public string Rarity;
        public string Archetype;
        public string Summary;
        public int MaxStacks = 1;
        public string RequireFaction;
        public int RequireFactionMinCount;
        public string RequireRole;
        public int RequireRoleMinCount;
        public string TargetFaction;
        public string TargetRole;
        public float DamageAdd;
        public float AttackSpeedAdd;
        public float RangeAdd;
        public float ArmorPierceAdd;
        public float UpgradeCostDiscount;
        public float StratagemChargeAdd;
        public float StratagemRadiusAdd;
        public float StratagemBossStunAdd;
        public float FactionComboCooldownReduce;
        public float FactionComboDistanceAdd;
        public float FactionComboDamageAdd;
        public float FactionComboRadiusAdd;
        public float BurnDurationAdd;
        public float StatusTargetDamageAdd;
        public float LowHpThreshold;
        public float LowHpDamageAdd;
        public float BossDamageAdd;
        public float ShieldEliteDamageAdd;
        public float Tier3DamageAdd;
        public float Tier3AttackSpeedAdd;
        public float PerTier3HeroDamageAdd;
        public float PerTier3HeroDamageCap;
        public int InstantGold;
        public int InstantCastleHeal;
        public int InstantFreeUpgradeCount;
        public int FallbackGold;
        public float FallbackDamageAdd;
        public int CleanWaveCastleHeal;
        public string HookId;
    }

    [Serializable]
    public class TacticDraftConfig
    {
        public bool Enabled;
        public List<int> TriggerWaves = new List<int>();
        public int FreeRerollsPerBattle = 1;
        public int MaxRewardRerollsPerDraft = 1;
        public int MaxRewardTakeAllPerBattle = 1;
    }

    public sealed class PickedTacticEntry
    {
        public string CardId;
        public string Name;
        public string Rarity;
        public string Archetype;
        public string Summary;
        public int Stacks;
        public int MaxStacks;
    }

    public sealed class TacticDraftState
    {
        public int WaveCompleted;
        public int RoundIndex;
        public int TotalRounds;
        public List<TacticCardDefinition> Options = new List<TacticCardDefinition>();
        public int FreeRerollsRemaining;
        public int RewardRerollsRemaining;
        public int RewardTakeAllRemaining;
    }
}

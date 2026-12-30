using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    [Serializable]
    public struct Point2
    {
        public float X;
        public float Y;
        public Point2(float x, float y) { X = x; Y = y; }
        public static float Distance(Point2 a, Point2 b)
        { float x = a.X - b.X, y = a.Y - b.Y; return (float)Math.Sqrt(x * x + y * y); }
    }

    [Serializable]
    public class HeroDefinition
    {
        public string Id;
        public string Name;
        public string Faction;
        public string Title;
        public string Role;
        public string Description;
        public string SelectionFeature;
        public string SelectionStrength;
        public string SelectionLimitation;
        public string SelectionUseCase;
        public string Skill;
        public string SpriteId;
        public string Accent;
        public int Cost;
        public float Range;
        public float Damage;
        public float AttackInterval;
        // 旧配置为0时由规则按兵种和原输出预算补全。
        public float BasicAttackInterval;
        public float BasicDamageScale;
        public float SkillCooldown;
        public float SkillDamageScale;
    }

    [Serializable]
    public class EnemyDefinition
    {
        public string Id;
        public string Name;
        public string CharacterId;
        public string SpriteId;
        public string Skill;
        public float MaxHealth;
        public float Speed;
        public float Armor;
        public int CastleDamage;
        public int GoldReward;
        public bool IsBoss;
        public bool IsScout;
        public float RevealRadius;
    }

    [Serializable]
    public class RouteDefinition
    {
        public string Id;
        public List<Point2> Points = new List<Point2>();
        // 仅用于战役地形副本，不写入配置和历史回放。
        internal float TerrainScale = 1f;
    }

    [Serializable]
    public class SlotDefinition
    {
        public int Id;
        public Point2 Position;
        // 地形标签：vantage（湾心聚阵）、lone（孤峰瞭望）、flank（关隘侧翼），旧版为空。
        public string TerrainTag;
        public bool IsAmbushSpot;
    }

    [Serializable]
    public class SpawnGroup
    {
        public string EnemyId;
        public string RouteId;
        public int Count;
        public float Interval;
        public float Delay;
        public float HealthScale = 1f;
        public float SpeedScale = 1f;
    }

    [Serializable]
    public class WaveDefinition
    {
        public string Name;
        public float StartDelay;
        public List<SpawnGroup> Groups = new List<SpawnGroup>();
    }

    [Serializable]
    public class DeploymentDefinition
    {
        public bool Enabled;
        public Point2 Minimum;
        public Point2 Maximum;
        public float Step;
        public float RoadClearance;
        public float UnitSeparation;
        public float ProjectionY;
        public List<DeploymentBlock> BlockedAreas = new List<DeploymentBlock>();
    }

    [Serializable]
    public class DeploymentBlock
    {
        public Point2 Minimum;
        public Point2 Maximum;
    }

    [Serializable]
    public class WavePacingDefinition
    {
        public bool Enabled;
        public int EarlyCountdownThreshold = 3;
        public float CountdownSeconds = 3.5f;
    }

    [Serializable]
    public class StratagemDefinition
    {
        public bool Enabled;
        public string Id;
        public string Name;
        public string Description;
        public int MaxCharge = 100;
        public int ChargePerFodder = 2;
        public int ChargePerShield = 3;
        public int ChargePerElite = 5;
        public int ChargeBossTenPercent = 5;
        public float FinalWaveChargeMultiplier = 1f;
        public float AutoDelaySeconds = 3f;
        public float AimSlowScale = 0.3f;
        public float Radius = 180f;
        public float SegmentLength = 340f;
        public float SegmentWidth = 90f;
        public float DurationSeconds = 0f;
        public float EliteCurrentHealthRatio = 0.6f;
        public float BossMaxHealthRatio = 0.08f;
        public float BossStunSeconds = 1f;
        public float AreaStunSeconds = 0f;
        public float AreaTotalDamage = 0f;
        public float AreaDamagePerSecond = 0f;
    }

    [Serializable]
    public class FactionComboDefinition
    {
        public bool Enabled;
        public float ProximityDistance = 300f;
        public float TwoHeroCooldown = 8f;
        public float FourHeroCooldown = 5f;
        public float TwoHeroScale = 1f;
        public float FourHeroScale = 1.6f;
    }

    [Serializable]
    public class LevelDefinition
    {
        internal LevelDefinition CopyForTerrain()
        {
            var copy = (LevelDefinition)MemberwiseClone();
            copy.Routes = new List<RouteDefinition>();
            copy.Slots = new List<SlotDefinition>();
            return copy;
        }

        public string Id;
        // 变更阵位或出兵时隔离成绩；空值沿用已有规则版本。
        public string CombatRuleVersion;
        // 为空时沿用旧固定阵位；网格编号在本地图版本内稳定。
        public DeploymentDefinition Deployment;
        // 启用后按余敌阈值提前倒计时下一波；空值或 Enabled=false 时沿用清波等待。
        public WavePacingDefinition WavePacing;
        // 启用后解锁“军师下令”计策与纯 C# 充能/释放规则。
        public StratagemDefinition Stratagem;
        // 启用后取消百分比军势增伤，改为自动联合出手“阵营合击”。
        public FactionComboDefinition FactionCombo;
        // 启用后备战期可 0 费将全部所选武将出阵，战中军饷专注升阶。
        public bool FreePrepDeployment;
        // 启用后在指定波次结束弹出波间轻肉鸽「军策三选一」。
        public TacticDraftConfig TacticDraft;
        public string Name;
        public string Subtitle;
        public string Story;
        public string Theme;
        public string MapResource;
        public int InitialGold;
        public float IncomePerSecond;
        public int CastleMaxHealth;
        public List<string> BossHeroIds = new List<string>();
        public List<string> RecommendedRoster = new List<string>();
        public List<RouteDefinition> Routes = new List<RouteDefinition>();
        public List<SlotDefinition> Slots = new List<SlotDefinition>();
        public List<WaveDefinition> Waves = new List<WaveDefinition>();
    }

    [Serializable]
    public class GameDatabase
    {
        public int SchemaVersion = 1;
        public List<HeroDefinition> Heroes = new List<HeroDefinition>();
        public List<EnemyDefinition> Enemies = new List<EnemyDefinition>();
        public List<LevelDefinition> Levels = new List<LevelDefinition>();
        public List<TacticCardDefinition> TacticCards = new List<TacticCardDefinition>();
        public MetaConfig Meta;
        public HeroDefinition FindHero(string id) { return Heroes.Find(x => x.Id == id); }
        public EnemyDefinition FindEnemy(string id) { return Enemies.Find(x => x.Id == id); }
        public LevelDefinition FindLevel(string id) { return Levels.Find(x => x.Id == id); }
        public TacticCardDefinition FindTacticCard(string id) { return TacticCards == null ? null : TacticCards.Find(x => x != null && x.Id == id); }
    }
}

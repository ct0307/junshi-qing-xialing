using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public enum BattleState { Preparation, Running, Paused, TacticDraft, Victory, Defeat }

    public sealed class BreachRecord
    {
        public string EnemyName, RouteId;
        public float Health, MaxHealth;
        public bool IsBoss;
        public int Wave, Gold;
        public float Speed;
        public double ElapsedSeconds;

        internal BreachRecord Copy() { return (BreachRecord)MemberwiseClone(); }
    }

    public sealed class HeroUnit
    {
        public HeroDefinition Definition;
        public int SlotId;
        public int Level = 1;
        public Point2 Position;
        internal int InvestedGold;
        internal float NextAttackAt, ChargeUntil, NextBasicAt;
        internal int LastTargetId = -1, FocusStacks, AttackCount, BenefitUsed;
        internal float AssistReadyAt;
        internal int WaveBenefitUsed, WaveSupplyPaid, WaveSupplyBudget;
        internal bool LeakedHealUsed, AdaptiveBow, AdaptiveRelay;
        internal int FrenzyStacks, RaidKillCounter, BulwarkCastCount, WhiteHorseCycle;
        internal float LastCombatAt, RaidBuffUntil, AdaptSwitchReadyAt, BastionAssistReadyAt, TacticStrikeReadyAt;
        internal float BenevolenceUntil, HasteBuffUntil, CooldownBuffUntil, CooldownBuffBonus, TacticBonusDamage;
        internal bool LastAdaptMulti, AdaptInitialized;
        internal readonly HashSet<int> Ambushed = new HashSet<int>();
        internal readonly HashSet<int> Backstabbed = new HashSet<int>();
    }

    public sealed class EnemyUnit
    {
        public int Id;
        public EnemyDefinition Definition;
        public Point2 Position;
        public float Health, MaxHealth, Progress, SlowUntil, StunUntil, WarningUntil;
        public bool Enraged;
        internal RouteDefinition Route;
        internal float RouteLength, Travelled, MoveSpeed, NextAbilityAt, RecoverUntil, RecoverStartsAt, HasteUntil;
        internal float ControlImmuneUntil, SlowFactor = 1f, VulnerableUntil, MarkAt, MarkDamage;
        internal float BurnUntil, BurnDamage, LinkUntil, DisruptImmuneUntil;
        internal int LinkId = -1;
        internal bool FireSpreads;
        internal HeroUnit BurnOwner, MarkOwner;
        internal FireSpreadBudget BurnBudget;
        internal int BurnGeneration;
        internal float BurnSpreadAt;
        internal bool BurnSpreadUsed, MarkCanRenew, VulnerableCanSpread;
        internal HeroUnit VulnerableOwner, DisruptOwner;
        internal float RecoverExtension, AbilityDelay;
        internal bool DisruptCanRelay;
        internal bool BurnFromArea;
        internal bool BurnFromStratagem;
        internal float EmberUntil, EmberDamage;
        internal HeroUnit EmberOwner;
        internal CombatDiagnosticSource EmberDiagnosticSource;
        internal LinkGroup Links;
        internal ReplacementBudget MarkBudget, VulnerableBudget;
        internal FactionCastContext MarkContext;
        internal int BossChargeStepsAwarded;
        internal int BossTacticGoldStepsAwarded;
        internal int SpawnWave;
        internal float PoisonUntil, PoisonDamage, PoisonPercentDps;
        internal HeroUnit PoisonOwner;
        internal FireSpreadBudget PoisonBudget;
        internal int PoisonGeneration;
        internal bool PoisonAntiHeal;
        internal float ArmorBreakUntil, ArmorBreakRatio, PoisonArmorBreakUntil;
        internal float DisciplineVulnUntil;
        internal float VendettaUntil;
        internal HeroUnit VendettaOwner;
        internal bool VendettaTransferred;
        internal float BarricadeBlockedUntil;
    }

    internal sealed class FireSpreadBudget
    {
        internal readonly HashSet<int> Visited = new HashSet<int>();
        internal int Maximum, Generations;
    }

    internal sealed class LinkGroup
    {
        internal readonly List<int> Members = new List<int>();
        internal int Id;
        internal float Until;
        internal bool Replaced;
        internal HeroUnit Owner;
    }
    internal sealed class ReplacementBudget { internal int Remaining; }

    public sealed class BattleEvent
    {
        public string Kind, HeroId, Text;
        public string TriggerHeroId;
        public Point2 Position, Target;
        public float Amount;
        public float OccurredAt, ExpiresAt;
        public int TargetEnemyId;
        public int SourceEnemyId, EffectId, ReplacedEnemyId;
        public int[] RelatedEnemyIds;
        public Point2[] RelatedPositions;
        public int HeroLevel;
        public int AttackSequenceId, FactionTier;
        public float FactionMultiplier = 1;
        public float SkillRange;
        // 无尽专用可选证据：根施法、段序号、稳定阶段与实扣；旧事件保持默认值。
        public int RootSequence, Segment;
        public string Phase;
        public float ActualDamage;
        // F1：稳定动作键、预计到达模拟时刻、伤害来源与火区归属；旧事件保持默认值。
        public string ActionKey, DamageTag;
        public int ActionRoot, ZoneId;
        public float ImpactAt;
        // F1 补修：真实受击方向（领域坐标，只读元数据，展示层只转换一次 Y 轴）。旧事件保持 0,0。
        public float ImpactDirX, ImpactDirY;
    }
}

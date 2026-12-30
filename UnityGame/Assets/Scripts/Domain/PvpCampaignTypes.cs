using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public enum CampaignSide
    {
        Neutral = 0,
        West = 1, // 房主默认西方（左大营）
        East = 2  // 客机 / AI 默认东方（右大营）
    }

    public enum CampaignPhase
    {
        Lobby = 0,
        OpeningPrep = 1, // 20s 密筹初阵（单人可随时直接开战）
        Battle = 2,
        MatchResult = 3
    }

    public enum CampaignAct
    {
        Act1Vanguard = 1,  // 0:00 ~ 3:00 前哨争隘
        Act2Standoff = 2,  // 3:00 ~ 7:30 相持谋势
        Act3Showdown = 3   // 7:30 ~ 12:00 天时决战
    }

    public enum SquadClass
    {
        Vanguard = 0,   // 重盾 / 镇守
        Cavalry = 1,    // 铁骑 / 突击
        Archer = 2,     // 强弓 / 狙击
        Strategist = 3, // 谋士 / 奇谋
        Specialist = 4  // 奇兵 / 后勤
    }

    public enum SquadState
    {
        InCamp = 0,       // 大营待命（未出征或已休整完毕）
        Marching = 1,     // 行军中
        Garrisoned = 2,   // 固守要隘
        Engaged = 3,      // 正面交锋 / 阵前斗将
        AmbushPrep = 4,   // 正在林隘潜伏（2.5s 读条）
        AmbushHidden = 5, // 隐匿设伏态
        Retreating = 6,   // 鸣金撤退中
        Recovering = 7    // 败退休整冷却中
    }

    public enum CampaignOrderKind
    {
        None = 0,
        Advance = 1,     // 进军 / 攻隘
        Garrison = 2,    // 固守要隘
        RaidSupply = 3,  // 跨路奇袭 / 劫粮道
        SetAmbush = 4,   // 前往林隘设伏
        Retreat = 5      // 鸣金收兵
    }

    public enum CampaignCommandKind
    {
        SubmitLoadout = 1,      // 同步 6 将军阵 + 绝计（密筹阶段可用）
        SelectStratagem = 2,    // 切换军师绝计（密筹阶段可用）
        LockPrepReady = 3,      // 锁定密筹立即开战
        DeploySquad = 4,        // 派在营名将沿某路/向某节点出征
        IssueSquadOrder = 5,    // 给在场名将下达军令（Advance/Garrison/RaidSupply/SetAmbush/Retreat）
        ManualAmbushStrike = 6, // 主动先手暴起（240px 内打击敌军且必杀斥候）
        DispatchAuxUnit = 7,    // 派出斥候 / 疑兵 / 护粮冲车
        UpgradeOutpost = 8,     // 升级己方连通要隘至 Lv2
        CastStratagem = 9,      // 施放军师绝计
        RequestRematch = 10     // 终局原地一键再战
    }

    [Serializable]
    public sealed class CampaignNodeDef
    {
        public string Id;
        public string Name;
        public Point2 Position;
        public bool IsCamp;
        public CampaignSide InitialOwner;
        public float FoodPerSecond;
        public float Lv2FoodPerSecond;
        public int UpgradeCost;
        public float Lv2TowerDps;
        public float StratagemChargeBonus;
        public float VisionRadius;
    }

    [Serializable]
    public sealed class CampaignEdgeDef
    {
        public string Id;
        public string NodeA;
        public string NodeB;
        public float TravelLength;
        public bool IsShortcut;
        public string LaneTag; // "north" | "mid" | "south" | "shortcut"
        public List<Point2> Waypoints = new List<Point2>();
    }

    [Serializable]
    public sealed class CampaignAmbushSpotDef
    {
        public string Id;
        public string Name;
        public string EdgeId;
        public float EdgeT; // [0..1] 沿 NodeA->NodeB 的挂载比例
        public Point2 Position;
    }

    [Serializable]
    public sealed class CampaignMapDef
    {
        public string Id;
        public string Name;
        public string Subtitle;
        public string Story;
        public string Theme;
        public string MapResource;
        public float AmbushPrepSecondsOverride;
        public float SouthFoodMultiplier = 1f;
        public float MidFireDamageMultiplier = 1f;
        public bool MidFireSpreads;
        public float SouthScoutRevealRadius;
        public float SouthSpeedMultiplier = 1f;
        public float NorthVisionBonus;
        public List<string> RecommendedRoster = new List<string>();
        public List<CampaignNodeDef> Nodes = new List<CampaignNodeDef>();
        public List<CampaignEdgeDef> Edges = new List<CampaignEdgeDef>();
        public List<CampaignAmbushSpotDef> AmbushSpots = new List<CampaignAmbushSpotDef>();
    }

    [Serializable]
    public sealed class CampaignStratagemDef
    {
        public string Id;
        public string Name;
        public string Description;
        public float Radius;
        public float DurationSeconds;
        public float Dps;
        public float MoraleDrainPerSecond;
        public float SlowRatio;
        public float HasteBonus;
        public float InstantMoraleBoost;
        public bool BlocksSupplyAndRoad;
        public bool CloaksAlliesAndBreaksFlank;
    }

    [Serializable]
    public sealed class CampaignAuxUnitDef
    {
        public string Id;
        public string Name;
        public string Kind; // "scout" | "decoy" | "siege"
        public int FoodCost;
        public float CooldownSeconds;
        public int UnlockAct;
        public float MaxHealth;
        public float MoveSpeed;
        public float AttackDamage;
        public float SiegeMultiplier;
        public float VisionRadius;
        public float RevealAmbushRadius;
    }

    [Serializable]
    public sealed class CampaignBalanceConfig
    {
        public int PrepSeconds = 20;
        public int MaxMatchSeconds = 720;
        public int Act2StartSeconds = 180;
        public int Act3StartSeconds = 450;
        public float CampMaxHealth = 1000f;
        public float MaxMomentum = 1000f;
        public float InitialFood = 260f;
        public float BaseCampFoodPerSecond = 4.5f;
        public float ConvoyStartSeconds = 120f;
        public float ConvoyIntervalSeconds = 20f;
        public float ConvoyHealth = 260f;
        public float ConvoySpeed = 58f;
        public float ConvoyDeliverFood = 55f;
        public float ConvoyRaidFood = 65f;
        public float ConvoyRaidMomentumLoss = 25f;
        public float SquadRoutMomentumLoss = 24f;
        public float OutpostFlipMomentumLoss = 22f;
        public float SquadRecoverySeconds = 28f;
        public float RedeployCostRatio = 0.45f;
        public int MaxSimultaneousAmbushes = 2;
        public float AmbushPrepSeconds = 2.5f;
        public float AmbushAutoRadius = 150f;
        public float AmbushAutoMultiplier = 1.75f;
        public float AmbushAutoMoraleHit = 25f;
        public float AmbushManualRadius = 240f;
        public float AmbushManualMultiplier = 1.35f;
        public float AmbushManualMoraleHit = 15f;
        public float ScoutRevealRadius = 185f;
        public float FogDetectRadius = 480f;
        public float StratagemMaxCharge = 100f;
        public float StratagemPassiveChargePerSecond = 0.09f;
        public float OutOfSupplyMoraleLossPerSecond = 4.0f;
        public float FlankedDamageBonus = 0.25f;
        public float FlankedMoraleLossPerSecond = 7.0f;
        public int SnapshotIntervalSteps = 3;
    }

    [Serializable]
    public sealed class PvpCampaignCatalog
    {
        public int SchemaVersion = 2;
        public string ProtocolVersion = "pvp-campaign-v1";
        public string MapHash;
        public List<CampaignMapDef> Maps = new List<CampaignMapDef>();
        public List<CampaignStratagemDef> Stratagems = new List<CampaignStratagemDef>();
        public List<CampaignAuxUnitDef> AuxUnits = new List<CampaignAuxUnitDef>();
        public CampaignBalanceConfig Balance = new CampaignBalanceConfig();

        public CampaignMapDef FindMap(string mapId)
        {
            if (Maps == null || Maps.Count == 0) return null;
            if (!string.IsNullOrEmpty(mapId))
            {
                CampaignMapDef hit = Maps.Find(m => m != null && m.Id == mapId);
                if (hit != null) return hit;
            }
            return Maps[0];
        }

        public CampaignStratagemDef FindStratagem(string id)
        {
            if (Stratagems == null || Stratagems.Count == 0) return null;
            if (!string.IsNullOrEmpty(id))
            {
                CampaignStratagemDef hit = Stratagems.Find(s => s != null && s.Id == id);
                if (hit != null) return hit;
            }
            return Stratagems[0];
        }

        public CampaignAuxUnitDef FindAux(string id)
        {
            if (AuxUnits == null || string.IsNullOrEmpty(id)) return null;
            return AuxUnits.Find(u => u != null && u.Id == id);
        }
    }

    [Serializable]
    public sealed class CampaignCommand
    {
        public CampaignSide Side;
        public CampaignCommandKind Kind;
        public string HeroId;
        public string TargetNodeId;
        public string TargetAmbushId;
        public string AuxUnitId;
        public string StratagemId;
        public CampaignOrderKind OrderKind;
        public Point2 TargetPoint;
        public List<string> HeroIds = new List<string>();
    }

    [Serializable]
    public sealed class CampaignOutpostStateDto
    {
        public string NodeId;
        public CampaignSide Owner;
        public int Level;
        public float CaptureProgress; // -100..+100（负=西军占领进度，正=东军）
        public bool SupplyConnected;
        public bool UnderContest;
    }

    [Serializable]
    public sealed class CampaignSquadDto
    {
        public int RuntimeId;
        public CampaignSide Side;
        public string HeroId;
        public string Name;
        public string Faction;
        public SquadClass Class;
        public SquadState State;
        public CampaignOrderKind OrderKind;
        public string TargetNodeId;
        public string AmbushSpotId;
        public Point2 Position;
        public float Health;
        public float MaxHealth;
        public float Morale;
        public float RecoveryRemaining;
        public bool OutOfSupply;
        public bool Flanked;
        public bool InDuel;
        public int DuelTargetId;
        public bool ScoutAlertNearby; // 仅对自己隐匿伏兵为 true
        public float DamageDealt;
        public int RoutsCaused;
    }

    [Serializable]
    public sealed class CampaignAuxDto
    {
        public int RuntimeId;
        public CampaignSide Side;
        public string UnitId;
        public string Kind;
        public Point2 Position;
        public float Health;
        public float MaxHealth;
        public bool IsDecoy; // 仅己方可见真实标记；对手快照恒为 false
    }

    [Serializable]
    public sealed class CampaignConvoyDto
    {
        public int RuntimeId;
        public CampaignSide Side;
        public string TargetNodeId;
        public Point2 Position;
        public float Health;
        public float MaxHealth;
    }

    [Serializable]
    public sealed class CampaignFogContactDto
    {
        public int ContactId;
        public Point2 Position;
        public string EstimatedScale; // "Heavy"（真主力与疑兵一致，无法从尘烟区分）
        public string RoughDirection; // "E" | "W" | "N" | "S" | "HOLD"
    }

    [Serializable]
    public sealed class CampaignZoneDto
    {
        public int ZoneId;
        public CampaignSide Owner;
        public string StratagemId;
        public Point2 Center;
        public float Radius;
        public float RemainingSeconds;
    }

    [Serializable]
    public sealed class CampaignEventDto
    {
        public string Kind; // "duel_start"|"duel_win"|"ambush_auto"|"ambush_manual"|"ambush_spotted"|"decoy_exposed"|"supply_cut"|"convoy_raided"|"convoy_delivered"|"outpost_captured"|"stratagem_cast"|"squad_routed"|"flanked"
        public CampaignSide Side;
        public string HeroId;
        public string Text;
        public Point2 Position;
        public Point2 Target;
        public float Amount;
        public float OccurredAt;
    }

    [Serializable]
    public sealed class CampaignEventBatchPayload
    {
        public List<CampaignEventDto> Events = new List<CampaignEventDto>();
    }

    // 领域层内部运行态容器（不走 JsonUtility 序列化），供 PvpCampaignSession / PvpCampaignVision / PvpCampaignHeroCatalog 共享。
    public sealed class CampaignSquadRuntime
    {
        public int RuntimeId;
        public CampaignSide Side;
        public CampaignHeroProfile Profile;
        public SquadState State;
        public CampaignOrderKind OrderKind;
        public string CurrentNodeId;
        public string CurrentEdgeId;
        public string EdgeFromNodeId;
        public float EdgeProgress; // [0..1]
        public string TargetNodeId;
        public string AmbushSpotId;
        public List<string> PlannedNodePath = new List<string>();
        public Point2 Position;
        public float Health;
        public float Morale;
        public float RecoveryRemaining;
        public float AmbushPrepElapsed;
        // 本地演练的侦察进度，不进入联机快照。
        public bool DrillScoutApproaching;
        public float DrillHiddenAt;
        public float DrillSearchElapsed;
        public int DrillSearcher;
        public BowangStrike DrillStrike;
        public BowangTalentState DrillTalent;
        public bool DrillStaggerPending;
        public bool DrillAidPending;
        public float DrillRunUp;
        public string DrillRunFrom;
        public float OutOfSupplyElapsed;
        public bool OutOfSupply;
        public bool Flanked;
        public bool InDuel;
        public int DuelTargetId;
        public bool ScoutAlertNearby;
        public float AttackCooldown;
        public float SkillCooldown;
        public float ChargeReadyAt;
        public float RallyBuffUntil;
        public float SlowUntil;
        public float VulnerableUntil;
        public float BurnUntil;
        public float BurnDps;
        public float DuelBannerUntil;
        public float LogisticsHealCooldown;
        public bool HasDeployedBefore;
        public bool WasInAmbushThisTick;
        public float FlankAmbushUntil;
        public int AttackerSlotA;
        public int AttackerSlotB;
        public Point2 AttackerPosA;
        public Point2 AttackerPosB;
        public float AttackedAtA;
        public float AttackedAtB;
        public float DamageDealt;
        public int RoutsCaused;
    }

    public sealed class CampaignAuxRuntime
    {
        // 仅用于博望演练，记录车组被近身截停的截止时刻。
        public float DrillBlockedUntil;
        public int RuntimeId;
        public CampaignSide Side;
        public CampaignAuxUnitDef Definition;
        public string CurrentNodeId;
        public string CurrentEdgeId;
        public string EdgeFromNodeId;
        public float EdgeProgress;
        public string TargetNodeId;
        public List<string> PlannedNodePath = new List<string>();
        public Point2 Position;
        public float Health;
        public float AttackCooldown;
        public bool Alive;
    }

    public sealed class CampaignConvoyRuntime
    {
        public int RuntimeId;
        public CampaignSide Side;
        public string TargetNodeId;
        public string CurrentNodeId;
        public string CurrentEdgeId;
        public string EdgeFromNodeId;
        public float EdgeProgress;
        public List<string> PlannedNodePath = new List<string>();
        public Point2 Position;
        public float Health;
        public float MaxHealth;
        public bool Alive;
    }

    public sealed class CampaignZoneRuntime
    {
        public int ZoneId;
        public CampaignSide Owner;
        public CampaignStratagemDef Definition;
        public Point2 Center;
        public float Radius;
        public float RemainingSeconds;
        public string AffectedEdgeId;
    }

    public sealed class CampaignRuntimeState
    {
        public PvpCampaignCatalog Catalog;
        public CampaignMapDef Map;
        public PvpCampaignMapGraph Graph;
        public CampaignPhase Phase;
        public CampaignAct Act;
        public float MatchTime;
        public float PhaseTimerSeconds;
        public float WestCampHealth;
        public float EastCampHealth;
        public float WestMomentum;
        public float EastMomentum;
        public float WestFood;
        public float EastFood;
        public float WestFoodPerSecond;
        public float EastFoodPerSecond;
        public float WestStratagemCharge;
        public float EastStratagemCharge;
        public string WestStratagemId;
        public string EastStratagemId;
        public bool WestPrepReady;
        public bool EastPrepReady;
        public List<string> WestRoster = new List<string>();
        public List<string> EastRoster = new List<string>();
        public Dictionary<string, CampaignOutpostStateDto> Outposts = new Dictionary<string, CampaignOutpostStateDto>(StringComparer.Ordinal);
        public List<string> WestSuppliedEdges = new List<string>();
        public List<string> WestCutEdges = new List<string>();
        public List<string> EastSuppliedEdges = new List<string>();
        public List<string> EastCutEdges = new List<string>();
        public HashSet<string> WestConnectedNodes = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> EastConnectedNodes = new HashSet<string>(StringComparer.Ordinal);
        public List<CampaignSquadRuntime> Squads = new List<CampaignSquadRuntime>();
        public List<CampaignAuxRuntime> AuxUnits = new List<CampaignAuxRuntime>();
        public List<CampaignConvoyRuntime> Convoys = new List<CampaignConvoyRuntime>();
        public List<CampaignZoneRuntime> Zones = new List<CampaignZoneRuntime>();
        public List<CampaignEventDto> StepEvents = new List<CampaignEventDto>();
        public float WestScoutReadyAt;
        public float WestDecoyReadyAt;
        public float WestSiegeReadyAt;
        public float EastScoutReadyAt;
        public float EastDecoyReadyAt;
        public float EastSiegeReadyAt;
        public CampaignSideStats WestStats = new CampaignSideStats { Side = CampaignSide.West };
        public CampaignSideStats EastStats = new CampaignSideStats { Side = CampaignSide.East };
        public CampaignMatchResult Result;
    }

    [Serializable]
    public sealed class CampaignSideStats
    {
        public CampaignSide Side;
        public float RemainingCampHealth;
        public float RemainingMomentum;
        public int OutpostsHeld;
        public int SquadRoutsCaused;
        public int DuelWins;
        public int AmbushTriggers;
        public int ScoutsSpottedAmbushes;
        public int DecoysFooledOrCast;
        public int SupplyCutsCaused;
        public int ConvoysRaided;
        public int StratagemsCast;
        public string MvpHeroId;
        public float MvpHeroDamage;
    }

    [Serializable]
    public sealed class CampaignMatchResult
    {
        public string MatchId;
        public string MapId;
        public PvpMatchWinner Winner;
        public string Reason;
        public float DurationSeconds;
        public CampaignSideStats WestStats;
        public CampaignSideStats EastStats;
    }

    [Serializable]
    public sealed class CampaignSnapshot
    {
        public int Sequence;
        public string MapId;
        public CampaignPhase Phase;
        public CampaignAct Act;
        public float MatchTimeSeconds;
        public float PhaseTimerSeconds;
        public CampaignSide ViewerSide;
        public bool FullReveal;

        public float WestCampHealth;
        public float EastCampHealth;
        public float WestMomentum;
        public float EastMomentum;
        public bool WestPrepReady;
        public bool EastPrepReady;

        // 仅己方可见私密标量（对手不泄露）
        public float OwnFood;
        public float OwnFoodPerSecond;
        public float OwnStratagemCharge;
        public float OwnStratagemMaxCharge;
        public string OwnStratagemId;
        public List<string> OwnRoster = new List<string>();
        public float OwnScoutCooldown;
        public float OwnDecoyCooldown;
        public float OwnSiegeCooldown;

        public List<CampaignOutpostStateDto> Outposts = new List<CampaignOutpostStateDto>();
        public List<string> OwnSuppliedEdgeIds = new List<string>();
        public List<string> OwnCutEdgeIds = new List<string>();
        public List<CampaignSquadDto> OwnSquads = new List<CampaignSquadDto>();
        public List<CampaignSquadDto> VisibleEnemySquads = new List<CampaignSquadDto>();
        public List<CampaignAuxDto> VisibleAuxUnits = new List<CampaignAuxDto>();
        public List<CampaignConvoyDto> VisibleConvoys = new List<CampaignConvoyDto>();
        public List<CampaignFogContactDto> FogContacts = new List<CampaignFogContactDto>();
        public List<CampaignZoneDto> ActiveZones = new List<CampaignZoneDto>();

        public bool HasResult;
        public CampaignMatchResult Result;
        public bool HostRematchRequested;
        public bool ClientRematchRequested;
    }
}

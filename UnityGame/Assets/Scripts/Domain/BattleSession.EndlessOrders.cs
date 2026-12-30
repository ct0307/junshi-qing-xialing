using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public enum EndlessOrderKind { None = 0, Volley = 1, GuardGate = 2 }
    public enum EndlessContractKind { None = 0, BreakIronWall = 1, HoldFord = 2 }
    public enum EndlessFordEventChoice { None = 0, Ambush = 1, StandFirm = 2 }

    public sealed class EndlessOrderPreview
    {
        public EndlessOrderKind Kind;
        public bool Available;
        public string Reason;
        public int Cost;
        public int CenterEnemyId;
        public Point2 CenterPos;
        public float Radius;
        public int CoveredCount;
        public int[] TargetIds;
        public int PredictedKills;
        public float PredictedDamage;
        public float PredictedShieldDamage;
        public int PredictedShieldBreaks;
        public float GuardSeconds;
        public int GuardBlocks;
    }

    public sealed class EndlessContractStatus
    {
        public EndlessContractKind Kind;
        public string Name;
        public string TargetText;
        public string ProgressText;
        public bool Active;
        public bool Completed;
        public bool Passed;
        public bool Unrated;
        public string Reason;
    }

    public sealed class EndlessWaveTelemetry
    {
        public int Wave;
        public int ShieldsAppeared;
        public int ShieldsBroken;
        public int ControlledHits;
        public int Leaks;
        public int RawCastleLoss;
        public int TacticTriggers;
        public int OrderVolleyUses;
        public int OrderGuardUses;
        public int OrderGuardBlocked;
    }

    public sealed class DiagBatchEntry
    {
        public int GroupIndex;
        public string EnemyId;
        public int Spawned;
        public float Delay;
        public float First75At = -1f;
        public int Reached75;
        public int GuardedAt75;
        public int Leaked;
    }

    public sealed partial class BattleSession
    {
        // 命令编号预留：22=万箭齐发，23=斩将夺旗(暂不启用)，24=固守城门，25=战约选择，26=渡口来报事件。
        private const int OrderVolleyCommand = 22;
        private const int OrderReservedCaptureCommand = 23;
        private const int OrderGuardCommand = 24;
        private const int ContractSelectCommand = 25;
        private const int FordEventCommand = 26;

        public const float DefaultOrderVolleyRadius = 185f;
        public const int DefaultOrderVolleyMaxTargets = 14;
        public const float DefaultOrderVolleyNormalPct = 0.38f;
        public const float DefaultOrderVolleySpecialPct = 0.18f;
        public const float DefaultOrderGuardDuration = 10.0f;
        public const int DefaultOrderGuardMaxBlocks = 12;
        public const int DefaultOrderStartPoints = 60;
        public const int DefaultOrderMaxPoints = 100;
        public const int DefaultOrderWaveGain = 60;
        public const int DefaultOrderCost = 60;

        // 修订 13 判定与可选测试开关（旧修订 12 及更早始终为 false）。
        public bool IsV2Rc11 { get { return V2Rules && Endless != null && Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc11; } }
        public bool HasOrderSystem { get { return IsV2Rc11 && OrderSystemEnabled; } }
        public bool OrderSystemEnabled { get; private set; }
        public bool EnableRc11HeroRoutes { get; internal set; }
        public bool EnablePostLastStandDiscount { get; internal set; }
        public bool DisableGaoShunGuardForDiag { get; internal set; }
        public float DelayLastInfantrySecondsForDiag { get; internal set; }
        public bool EnableWaveDiagnostics { get; internal set; }

        // 可单独调参的候选数值（默认严格对齐优化方案）。
        internal float OrderVolleyRadiusTune = DefaultOrderVolleyRadius;
        internal int OrderVolleyMaxTargetsTune = DefaultOrderVolleyMaxTargets;
        internal float OrderVolleyNormalPctTune = DefaultOrderVolleyNormalPct;
        internal float OrderVolleySpecialPctTune = DefaultOrderVolleySpecialPct;
        internal float OrderGuardDurationTune = DefaultOrderGuardDuration;
        internal int OrderGuardBlocksTune = DefaultOrderGuardMaxBlocks;
        internal int OrderStartPointsTune = DefaultOrderStartPoints;
        internal int OrderMaxPointsTune = DefaultOrderMaxPoints;
        internal int OrderWaveGainTune = DefaultOrderWaveGain;
        internal int OrderCostTune = DefaultOrderCost;
        internal bool OrderCrisisGainBonusTune = false;

        public float ActiveVolleyNormalPct { get { return OrderVolleyNormalPctTune; } }
        public float ActiveVolleySpecialPct { get { return OrderVolleySpecialPctTune; } }
        public int ActiveVolleyMaxTargets { get { return OrderVolleyMaxTargetsTune; } }
        public int ActiveOrderMaxPoints { get { return OrderMaxPointsTune; } }
        public int ActiveOrderCost { get { return OrderCostTune; } }
        public int ActiveOrderWaveGain { get { return OrderWaveGainTune; } }

        // 演练隔离状态（不写入正式存档与战绩）。
        public bool IsOrderDrill { get; private set; }
        public int DrillStartWave { get; private set; }
        public int DrillEndWave { get; private set; }
        public string DrillPresetId { get; private set; }
        public bool DrillCompleted { get; private set; }

        // 军令资源与实时状态。
        public int OrderPoints { get; private set; }
        public int OrderCharges { get; private set; }
        public bool OrderUsedThisWave { get; private set; }
        public int GuardRemaining { get; private set; }
        public float GuardUntil { get; private set; }
        public int GuardWaveBlocked { get; private set; }
        public int GuardTotalBlocked { get; private set; }
        public int GuardUses { get; private set; }
        public int VolleyUses { get; private set; }
        public double VolleyTotalDamage { get; private set; }
        public int VolleyTotalKills { get; private set; }
        public int VolleyTotalShieldBroken { get; private set; }
        public float GuardRemainingSeconds { get { return GuardRemaining > 0 && GuardUntil > Time ? GuardUntil - Time : 0f; } }

        // 首漏与战报记账（修复前实损、漏兵数、背水后修复值分离）。
        public int FirstLeakWave { get; private set; }
        public int FirstLeakCount { get; private set; }
        public string FirstLeakEnemyName { get; private set; }
        public string FirstLeakEnemyId { get; private set; }
        public int FirstLeakPostRepairCastle { get; private set; }
        public int LastStandPostRepairCastle { get; private set; }
        public int WaveRawCastleLoss { get; private set; }
        public int TotalRawCastleLoss { get; private set; }
        public bool LastStandDiscountAvailable { get; private set; }
        public bool LastStandDiscountUsed { get; private set; }
        public bool LastStandPausePending { get; private set; }
        public readonly int[] WaveLeaksHistory = new int[200];
        public readonly int[] WaveRawLossHistory = new int[200];
        public readonly int[] WaveClearDenseHistory = new int[200]; // 每波同时 >= 6 名非首领位于 155 半径内的峰值。
        private readonly Dictionary<string, int> currentWaveLeakById = new Dictionary<string, int>();
        private readonly Dictionary<string, string> currentWaveLeakNames = new Dictionary<string, string>();
        private string currentWaveMainLeakName = "";
        private int currentWaveMainLeakCount;
        private int currentWaveLeakTotal;

        // 三段提示（每波至多一次，共用界面位置不叠加）。
        public int LastDangerAlertWave { get; private set; }
        public string PendingTacticPrompt { get; private set; }
        public string PendingTacticPromptKind { get; private set; }
        public int PendingTacticPromptWave { get; private set; }

        // 近 6 波与单波统计（供军议展示真实数据）。
        public readonly List<EndlessWaveTelemetry> WaveTelemetryLog = new List<EndlessWaveTelemetry>();
        private EndlessWaveTelemetry currentWaveTelemetry;
        public int[] HeroHitCountsSinceW26 = new int[EndlessRoster.MaxPool];
        public readonly List<DiagBatchEntry> DiagBatches = new List<DiagBatchEntry>();
        private readonly Dictionary<int, int> diagEnemyBatch = new Dictionary<int, int>();
        private readonly HashSet<int> diagReached75 = new HashSet<int>();

        // 战约（首批：先破铁壁、守住渡口）。
        public EndlessContractKind ActiveContract { get; private set; }
        public bool ContractFinished { get; private set; }
        public bool ContractPassed { get; private set; }
        public bool ContractUnrated { get; private set; }
        public string ContractReason { get; private set; }
        public bool ContractXuChuBroken { get; private set; }
        public bool ContractXuChuExpired { get; private set; }
        public bool ContractXuChuKilledBeforeShield { get; private set; }
        private bool contractXuChuSeen;
        private bool contractXuChuShieldOpened;
        public int ContractFordRawLoss { get; private set; }

        // 渡口来报事件（仅第 24 波已用掉机会的短局演练中出现）。
        public bool FordEventPending { get; private set; }
        public EndlessFordEventChoice FordEventChoice { get; private set; }
        public bool FordEventResolved { get; private set; }
        private bool w24OrderChargeUsed;
        private bool fordW25SupplyPending;
        private bool fordW28SupplyPending;
        private bool fordGuardBonusPending;
        private bool fordSupplyReplaced;
        public bool FordGuardBonusActive { get { return fordGuardBonusPending; } }

        // 上次背水清波后的经济诊断（供第二段实证检验）。
        public int PostLastStandStudyGap { get; private set; }
        public bool PostLastStandGapRecorded { get; private set; }

        // 个人败局首漏前只读快照回调（外部主控负责隔离保存）。
        public EndlessCheckpoint PreLeakSnapshot { get; private set; }

        private int orderCheckTickCounter;

        public static BattleSession CreateDiexiaRc11(GameDatabase db, LevelDefinition copy, int seed)
        {
            return CreateEndlessOnRoad(db, copy, seed, EndlessRoster.MaxPool, EndlessDraft.V2RulesVersion,
                EndlessDraft.V2CombatRevisionRc11, true);
        }

        private void InitOrderSystem()
        {
            if (!IsV2Rc11) return;
            OrderSystemEnabled = true;
            EnableRc11HeroRoutes = true;
            OrderPoints = OrderStartPointsTune;
            OrderCharges = 0;
            OrderUsedThisWave = false;
            GuardRemaining = 0;
            GuardUntil = 0f;
            currentWaveTelemetry = new EndlessWaveTelemetry { Wave = 1 };
        }

        private bool CanAssignContract(EndlessContractKind kind)
        {
            if (kind == EndlessContractKind.None) return true;
            if (kind == EndlessContractKind.BreakIronWall)
                return CurrentWave < 24 && (DrillEndWave == 0 || DrillEndWave >= 24);
            if (kind == EndlessContractKind.HoldFord)
                return CurrentWave < 27 && (DrillEndWave == 0 || DrillEndWave >= 29);
            return false;
        }

        // 将当前修订 13 正式局切换为隔离短局演练（用于固定起点重演、救场对照与战约测试）。
        public void EnableOrderDrill(string presetId, int startWave, int endWave, EndlessContractKind contract = EndlessContractKind.None)
        {
            if (!IsV2Rc11) throw new InvalidOperationException("军令演练需要战斗修订 13");
            if (startWave < 0 || endWave <= startWave)
                throw new ArgumentException("演练波段无效：" + startWave + ".." + endWave);
            OrderSystemEnabled = true;
            IsOrderDrill = true;
            DrillPresetId = presetId ?? "diexia_w26";
            DrillStartWave = startWave;
            DrillEndWave = endWave;
            DrillCompleted = false;
            OrderCharges = 0;
            OrderPoints = 0;
            OrderUsedThisWave = false;
            GuardRemaining = 0;
            GuardUntil = 0f;
            GuardWaveBlocked = 0;
            // 重置演练专属统计，避免混入断点前正式局历史。
            GuardTotalBlocked = 0;
            GuardUses = 0;
            VolleyUses = 0;
            VolleyTotalDamage = 0d;
            VolleyTotalKills = 0;
            VolleyTotalShieldBroken = 0;
            FirstLeakWave = 0;
            FirstLeakCount = 0;
            FirstLeakEnemyName = null;
            FirstLeakEnemyId = null;
            FirstLeakPostRepairCastle = 0;
            LastStandPostRepairCastle = 0;
            Array.Clear(WaveLeaksHistory, 0, WaveLeaksHistory.Length);
            Array.Clear(WaveRawLossHistory, 0, WaveRawLossHistory.Length);
            Array.Clear(WaveClearDenseHistory, 0, WaveClearDenseHistory.Length);
            WaveTelemetryLog.Clear();
            w24OrderChargeUsed = false;
            FordEventPending = false;
            FordEventChoice = EndlessFordEventChoice.None;
            FordEventResolved = false;
            fordW25SupplyPending = false;
            fordW28SupplyPending = false;
            fordGuardBonusPending = false;
            fordSupplyReplaced = false;
            if (CanAssignContract(contract)) SetContractInternal(contract);
            else
            {
                SetContractInternal(EndlessContractKind.None);
                ContractUnrated = contract != EndlessContractKind.None;
                ContractReason = contract != EndlessContractKind.None ? "起点波次未完整覆盖战约区间，未评" : "";
            }
        }

        public bool SelectDrillContract(EndlessContractKind kind)
        {
            if (!IsV2Rc11 || !IsOrderDrill || State == BattleState.Defeat || IsWaveActive) return false;
            if (!CanAssignContract(kind)) return false;
            SetContractInternal(kind);
            LogEndlessCommand(ContractSelectCommand, (int)kind);
            return true;
        }

        private void SetContractInternal(EndlessContractKind kind)
        {
            ActiveContract = kind;
            ContractFinished = false;
            ContractPassed = false;
            ContractUnrated = false;
            ContractReason = "";
            ContractXuChuBroken = false;
            ContractXuChuExpired = false;
            ContractXuChuKilledBeforeShield = false;
            contractXuChuSeen = false;
            contractXuChuShieldOpened = false;
            ContractFordRawLoss = 0;
        }

        public bool ChooseFordEvent(EndlessFordEventChoice choice)
        {
            if (!IsV2Rc11 || !IsOrderDrill || !FordEventPending || FordEventResolved || IsWaveActive || CurrentWave != 24)
                return false;
            if (choice != EndlessFordEventChoice.None && choice != EndlessFordEventChoice.Ambush && choice != EndlessFordEventChoice.StandFirm)
                return false;
            FordEventPending = false;
            FordEventResolved = true;
            FordEventChoice = choice;
            if (choice == EndlessFordEventChoice.Ambush)
            {
                fordW25SupplyPending = true;
                fordW28SupplyPending = false;
                fordGuardBonusPending = false;
                fordSupplyReplaced = true;
                Emit("rc11_ford_event", null, new Point2(), new Point2(), 1, "渡口来报：设伏（第25波补令）");
            }
            else if (choice == EndlessFordEventChoice.StandFirm)
            {
                fordW25SupplyPending = false;
                fordW28SupplyPending = true;
                fordGuardBonusPending = true;
                fordSupplyReplaced = true;
                Emit("rc11_ford_event", null, new Point2(), new Point2(), 2, "渡口来报：坚守（第28波补令，固守+1）");
            }
            else
            {
                Emit("rc11_ford_event", null, new Point2(), new Point2(), 0, "渡口来报：按原计划第27波补令");
            }
            LogEndlessCommand(FordEventCommand, (int)choice);
            return true;
        }

        public void ConsumeLastStandPause()
        {
            LastStandPausePending = false;
        }

        public void ClearPendingTacticPrompt()
        {
            PendingTacticPrompt = null;
            PendingTacticPromptKind = null;
        }

        public bool CanAffordCurrentOrder()
        {
            if (!HasOrderSystem) return false;
            if (IsOrderDrill) return OrderCharges > 0;
            return OrderPoints >= OrderCostTune;
        }

        public int CurrentOrderResource()
        {
            return IsOrderDrill ? OrderCharges : OrderPoints;
        }

        public int CurrentOrderCost()
        {
            return IsOrderDrill ? 1 : OrderCostTune;
        }

        public int CurrentGuardBlockCap()
        {
            return OrderGuardBlocksTune + (IsOrderDrill && fordGuardBonusPending ? 1 : 0);
        }

        private void OnOrderBeginWave(int wave)
        {
            if (!HasOrderSystem) return;
            OrderUsedThisWave = false;
            GuardRemaining = 0;
            GuardUntil = 0f;
            GuardWaveBlocked = 0;
            WaveRawCastleLoss = 0;
            currentWaveLeakById.Clear();
            currentWaveLeakNames.Clear();
            currentWaveMainLeakName = "";
            currentWaveMainLeakCount = 0;
            currentWaveLeakTotal = 0;
            if (LastStandDiscountAvailable && !LastStandDiscountUsed)
            {
                // 仅在背水后下一波有效，波末未用自动作废。
                if (Endless != null && Endless.V2 != null) Endless.V2.Rc11LastStandDiscount = EnablePostLastStandDiscount ? 10 : 0;
            }
            else if (Endless != null && Endless.V2 != null)
            {
                Endless.V2.Rc11LastStandDiscount = 0;
            }
            currentWaveTelemetry = new EndlessWaveTelemetry { Wave = wave };
            if (IsOrderDrill)
            {
                // 演练规则：第 24、27 波各补至 1 次（不累积）；渡口来报可替换第 27 波补给；个人重演首波补至 1 次。
                if (wave == 24) OrderCharges = 1;
                else if (wave == 25 && fordW25SupplyPending) { OrderCharges = 1; fordW25SupplyPending = false; }
                else if (wave == 27 && !fordSupplyReplaced) OrderCharges = 1;
                else if (wave == 28 && fordW28SupplyPending) { OrderCharges = 1; fordW28SupplyPending = false; }
                else if (DrillPresetId != null && DrillPresetId.StartsWith("personal_") && wave == DrillStartWave + 1)
                    OrderCharges = 1;
            }
            // 未选定渡口来报时进入第 25 波则视为跳过，沿用第 27 波补给。
            if (wave >= 25 && FordEventPending)
            {
                FordEventPending = false;
                FordEventResolved = true;
                FordEventChoice = EndlessFordEventChoice.None;
            }
            // 若在背水清波后未记录军功差额，此处按开波瞬间记录。
            if (Rc8LastStandWave > 0 && wave == Rc8LastStandWave + 1 && !PostLastStandGapRecorded && Endless != null && Endless.V2 != null)
            {
                PostLastStandGapRecorded = true;
                PostLastStandStudyGap = Math.Max(0, Endless.V2.StudyPrice - Endless.Funds);
            }
            diagEnemyBatch.Clear();
            diagReached75.Clear();
        }

        private void AdvanceOrderTick()
        {
            if (!HasOrderSystem) return;
            if (GuardRemaining > 0 && Time >= GuardUntil)
            {
                GuardRemaining = 0;
                GuardUntil = 0f;
            }
            orderCheckTickCounter++;
            if (IsWaveActive && orderCheckTickCounter % 5 == 0)
            {
                int nearCount = 0;
                int lowHpCount = 0;
                for (int i = 0; i < Enemies.Count; i++)
                {
                    EnemyUnit e = Enemies[i];
                    if (e.Health <= 0f || e.Definition.IsBoss) continue;
                    if (e.Progress >= 0.75f)
                    {
                        nearCount++;
                        if (e.Health <= e.MaxHealth * 0.24f) lowHpCount++;
                    }
                }
                if (nearCount >= 5 && LastDangerAlertWave != CurrentWave)
                {
                    LastDangerAlertWave = CurrentWave;
                    string msg = "桥后还有 " + nearCount + " 人，" + lowHpCount + " 人残血";
                    Emit("rc11_danger_alert", null, new Point2(), new Point2(), nearCount, msg).CalloutText = msg;
                }
                // 记录本波密集度峰值供复盘建议使用（无 GC、平方距离、达标早退）。
                if (CurrentWave >= 0 && CurrentWave < WaveClearDenseHistory.Length &&
                    WaveClearDenseHistory[CurrentWave] < 6 && orderCheckTickCounter % 15 == 0)
                {
                    if (HasDenseNonBossCluster(6, OrderVolleyRadiusTune))
                        WaveClearDenseHistory[CurrentWave] = 6;
                }
            }
            if (EnableWaveDiagnostics && IsWaveActive)
            {
                for (int i = 0; i < Enemies.Count; i++)
                {
                    EnemyUnit e = Enemies[i];
                    if (e.Health <= 0f || e.Progress < 0.75f) continue;
                    if (!diagReached75.Add(e.Id)) continue;
                    int bi;
                    if (!diagEnemyBatch.TryGetValue(e.Id, out bi)) continue;
                    if (bi < 0 || bi >= DiagBatches.Count) continue;
                    DiagBatchEntry entry = DiagBatches[bi];
                    if (entry.First75At < 0f) entry.First75At = Time;
                    entry.Reached75++;
                    if (e.Rc7GuardUntil > Time) entry.GuardedAt75++;
                }
            }
        }

        private void OrderOnEnemySpawnedForDiag(EnemyUnit enemy, int groupIndex, float delay)
        {
            if (!EnableWaveDiagnostics || enemy == null) return;
            while (DiagBatches.Count <= groupIndex)
                DiagBatches.Add(new DiagBatchEntry { GroupIndex = DiagBatches.Count, EnemyId = enemy.Definition.Id, Delay = delay });
            DiagBatches[groupIndex].Spawned++;
            diagEnemyBatch[enemy.Id] = groupIndex;
        }

        // 严格保持纯只读查询：预览不消耗随机、不改变护盾或任何状态。
        public EndlessOrderPreview QueryOrder(EndlessOrderKind kind, int preferredCenterEnemyId = 0, bool allowPaused = false)
        {
            var preview = new EndlessOrderPreview { Kind = kind, Cost = CurrentOrderCost() };
            if (!HasOrderSystem)
            {
                preview.Reason = "当前规则不支持额外计策";
                return preview;
            }
            if ((State != BattleState.Running && !(allowPaused && State == BattleState.Paused)) || !IsWaveActive)
            {
                preview.Reason = "仅战斗中进行";
                return preview;
            }
            if (PendingBlock())
            {
                preview.Reason = "请先完成觉醒选路";
                return preview;
            }
            if (OrderUsedThisWave)
            {
                preview.Reason = "本波已用";
                return preview;
            }
            if (!CanAffordCurrentOrder())
            {
                preview.Reason = IsOrderDrill ? "本段无计策次数" : ("差 " + (OrderCostTune - OrderPoints) + " 令");
                return preview;
            }
            if (kind == EndlessOrderKind.Volley)
            {
                EndlessOrderPreview v = ComputeVolleyTargets(preferredCenterEnemyId, true);
                v.Cost = CurrentOrderCost();
                if (v.CoveredCount == 0)
                {
                    v.Available = false;
                    v.Reason = "场上无非首领目标";
                }
                else
                {
                    v.Available = true;
                    v.Reason = "";
                }
                return v;
            }
            if (kind == EndlessOrderKind.GuardGate)
            {
                if (rc8Guarding)
                {
                    preview.Reason = "背水保护中禁用";
                    return preview;
                }
                bool anyNonBoss = false;
                for (int i = 0; i < Enemies.Count; i++)
                    if (Enemies[i].Health > 0f && !Enemies[i].Definition.IsBoss) { anyNonBoss = true; break; }
                if (!anyNonBoss)
                {
                    preview.Reason = "场上无非首领敌军";
                    return preview;
                }
                preview.Available = true;
                preview.GuardSeconds = OrderGuardDurationTune;
                preview.GuardBlocks = CurrentGuardBlockCap();
                preview.Reason = "";
                return preview;
            }
            preview.Reason = "未知计策";
            return preview;
        }

        // 万箭齐发选敌与预览完全共用。圆心：人数降序 -> 进度降序 -> ID 升序；圈内：进度降序 -> ID 升序，最多 10 人。
        private EndlessOrderPreview ComputeVolleyTargets(int preferredCenterEnemyId, bool computeDamage)
        {
            var result = new EndlessOrderPreview
            {
                Kind = EndlessOrderKind.Volley,
                Radius = OrderVolleyRadiusTune,
                TargetIds = new int[0]
            };
            var nonBosses = new List<EnemyUnit>();
            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyUnit e = Enemies[i];
                if (e.Health > 0f && !e.Definition.IsBoss) nonBosses.Add(e);
            }
            if (nonBosses.Count == 0) return result;

            EnemyUnit bestCenter = null;
            int bestCount = -1;
            if (preferredCenterEnemyId > 0)
            {
                for (int i = 0; i < nonBosses.Count; i++)
                    if (nonBosses[i].Id == preferredCenterEnemyId) { bestCenter = nonBosses[i]; break; }
            }
            if (bestCenter != null)
            {
                bestCount = 0;
                for (int i = 0; i < nonBosses.Count; i++)
                    if (Point2.Distance(nonBosses[i].Position, bestCenter.Position) <= OrderVolleyRadiusTune) bestCount++;
            }
            else
            {
                for (int i = 0; i < nonBosses.Count; i++)
                {
                    EnemyUnit cand = nonBosses[i];
                    int cnt = 0;
                    for (int j = 0; j < nonBosses.Count; j++)
                        if (Point2.Distance(nonBosses[j].Position, cand.Position) <= OrderVolleyRadiusTune) cnt++;
                    bool better = bestCenter == null || cnt > bestCount ||
                        (cnt == bestCount && cand.Progress > bestCenter.Progress) ||
                        (cnt == bestCount && cand.Progress == bestCenter.Progress && cand.Id < bestCenter.Id);
                    if (better) { bestCenter = cand; bestCount = cnt; }
                }
            }
            if (bestCenter == null) return result;

            var inCircle = new List<EnemyUnit>();
            for (int i = 0; i < nonBosses.Count; i++)
                if (Point2.Distance(nonBosses[i].Position, bestCenter.Position) <= OrderVolleyRadiusTune) inCircle.Add(nonBosses[i]);
            inCircle.Sort((a, b) =>
            {
                int p = b.Progress.CompareTo(a.Progress);
                return p != 0 ? p : a.Id.CompareTo(b.Id);
            });
            if (inCircle.Count > OrderVolleyMaxTargetsTune) inCircle.RemoveRange(OrderVolleyMaxTargetsTune, inCircle.Count - OrderVolleyMaxTargetsTune);

            result.CenterEnemyId = bestCenter.Id;
            result.CenterPos = bestCenter.Position;
            result.CoveredCount = inCircle.Count;
            result.TargetIds = new int[inCircle.Count];
            for (int i = 0; i < inCircle.Count; i++)
            {
                EnemyUnit e = inCircle[i];
                result.TargetIds[i] = e.Id;
                if (!computeDamage) continue;
                bool special = e.Definition.Id == "elite" || EndlessV2Enemies.IsSupport(e.Definition.Id);
                float rawDmg = e.MaxHealth * (special ? OrderVolleySpecialPctTune : OrderVolleyNormalPctTune);
                float shieldAbs = Math.Min(e.V2Shield, rawDmg);
                float hpDmg = Math.Max(0f, rawDmg - shieldAbs);
                float actualHp = Math.Min(e.Health, hpDmg);
                result.PredictedDamage += actualHp;
                result.PredictedShieldDamage += shieldAbs;
                if (e.V2Shield > 0f && shieldAbs >= e.V2Shield) result.PredictedShieldBreaks++;
                bool canRevive = e.Rc7LivesRemaining > 0;
                if (e.Health - actualHp <= 0f && !canRevive) result.PredictedKills++;
            }
            return result;
        }

        private bool HasDenseNonBossCluster(int threshold, float radius)
        {
            float rSq = radius * radius;
            int n = Enemies.Count;
            if (n < threshold) return false;
            for (int i = 0; i < n; i++)
            {
                EnemyUnit a = Enemies[i];
                if (a.Health <= 0f || a.Definition.IsBoss) continue;
                int count = 0;
                for (int j = 0; j < n; j++)
                {
                    EnemyUnit b = Enemies[j];
                    if (b.Health <= 0f || b.Definition.IsBoss) continue;
                    float dx = b.Position.X - a.Position.X;
                    float dy = b.Position.Y - a.Position.Y;
                    if (dx * dx + dy * dy <= rSq)
                    {
                        count++;
                        if (count >= threshold) return true;
                    }
                }
            }
            return false;
        }

        public bool TryUseOrder(EndlessOrderKind kind, int preferredCenterEnemyId = 0)
        {
            EndlessOrderPreview preview = QueryOrder(kind, preferredCenterEnemyId);
            if (!preview.Available) return false;

            if (IsOrderDrill) OrderCharges = Math.Max(0, OrderCharges - 1);
            else OrderPoints = Math.Max(0, OrderPoints - OrderCostTune);
            OrderUsedThisWave = true;
            if (IsOrderDrill && CurrentWave == 24) w24OrderChargeUsed = true;

            if (kind == EndlessOrderKind.Volley)
            {
                ExecuteVolleyOrder(preview);
                LogEndlessCommand(OrderVolleyCommand, preferredCenterEnemyId);
                return true;
            }
            if (kind == EndlessOrderKind.GuardGate)
            {
                int cap = CurrentGuardBlockCap();
                GuardRemaining = cap;
                GuardUntil = Time + OrderGuardDurationTune;
                GuardUses++;
                if (currentWaveTelemetry != null) currentWaveTelemetry.OrderGuardUses++;
                // 坚守事件若选箭雨则放弃额外抵挡；固守实际使用时消耗此标记。
                fordGuardBonusPending = false;
                string txt = "固守城门 · 挡 " + cap + " 点 / " + OrderGuardDurationTune.ToString("0") + "秒";
                Emit("rc11_order_guard", null, new Point2(1800, 540), new Point2(1800, 540), cap, txt).CalloutText = txt;
                LogEndlessCommand(OrderGuardCommand, 0);
                return true;
            }
            return false;
        }

        private void ExecuteVolleyOrder(EndlessOrderPreview preview)
        {
            // 若选了坚守但在第 28 波改为箭雨，放弃额外抵挡点数。
            if (IsOrderDrill && fordGuardBonusPending) fordGuardBonusPending = false;
            VolleyUses++;
            if (currentWaveTelemetry != null) currentWaveTelemetry.OrderVolleyUses++;
            float totalActual = 0f;
            int kills = 0;
            int broken = 0;
            for (int i = 0; i < preview.TargetIds.Length; i++)
            {
                int id = preview.TargetIds[i];
                EnemyUnit e = Enemies.Find(x => x.Id == id);
                if (e == null || e.Health <= 0f || e.Definition.IsBoss) continue;
                bool special = e.Definition.Id == "elite" || EndlessV2Enemies.IsSupport(e.Definition.Id);
                float rawDmg = e.MaxHealth * (special ? OrderVolleySpecialPctTune : OrderVolleyNormalPctTune);
                float shieldBefore = e.V2Shield;
                // 军令攻击：先盾后血、不暴击、不吃武将增伤、不触发追击/合击、不计入武将伤害。
                float afterShield = AbsorbRc7Shield(e, rawDmg, 1f);
                if (shieldBefore > 0f && e.V2Shield <= 0f)
                {
                    broken++;
                    VolleyTotalShieldBroken++;
                }
                float hpBefore = e.Health;
                e.Health = Math.Max(0f, e.Health - afterShield);
                float actual = hpBefore - e.Health;
                totalActual += actual;
                VolleyTotalDamage += actual;
                if (e.Health <= 0f && !Rc6Revive(e) && endlessKilled.Add(e.Id))
                {
                    kills++;
                    VolleyTotalKills++;
                    Kill(e, null);
                }
            }
            string txt = "万箭齐发 · 命中 " + preview.TargetIds.Length + " · 击破 " + kills;
            BattleEvent ev = Emit("rc11_order_volley", null, preview.CenterPos, preview.CenterPos, totalActual, txt, preview.CenterEnemyId);
            ev.SkillRange = preview.Radius;
            ev.ActualDamage = totalActual;
            ev.CalloutText = txt;
        }

        // 严格顺序：记录漏兵 -> 首领穿透 -> 背水保护不扣固守 -> 固守抵消 -> 剩余交予背水判定。
        private int ApplyOrderGuardLeak(EnemyUnit enemy, int rawLoss)
        {
            if (!HasOrderSystem) return rawLoss;
            currentWaveLeakTotal++;
            if (CurrentWave >= 0 && CurrentWave < WaveLeaksHistory.Length)
                WaveLeaksHistory[CurrentWave] = currentWaveLeakTotal;
            string eid = enemy.Definition.Id;
            string ename = enemy.Definition.Name;
            int cnt;
            currentWaveLeakById.TryGetValue(eid, out cnt);
            cnt++;
            currentWaveLeakById[eid] = cnt;
            currentWaveLeakNames[eid] = ename;
            if (cnt > currentWaveMainLeakCount)
            {
                currentWaveMainLeakCount = cnt;
                currentWaveMainLeakName = ename;
            }
            if (FirstLeakWave == 0)
            {
                FirstLeakWave = CurrentWave;
                FirstLeakEnemyId = eid;
                FirstLeakEnemyName = ename;
                // 仅记录首漏发生前的安全断点引用，供正式局只读保存。
                if (!IsOrderDrill && LastCheckpoint != null && PreLeakSnapshot == null)
                    PreLeakSnapshot = LastCheckpoint;
            }
            if (FirstLeakWave == CurrentWave) FirstLeakCount++;
            if (EnableWaveDiagnostics)
            {
                int bi;
                if (diagEnemyBatch.TryGetValue(enemy.Id, out bi) && bi >= 0 && bi < DiagBatches.Count)
                    DiagBatches[bi].Leaked++;
            }
            if (enemy.Definition.IsBoss || rc8Guarding || GuardRemaining <= 0 || Time >= GuardUntil) return rawLoss;
            int blocked = Math.Min(GuardRemaining, rawLoss);
            if (blocked <= 0) return rawLoss;
            GuardRemaining -= blocked;
            GuardWaveBlocked += blocked;
            GuardTotalBlocked += blocked;
            if (currentWaveTelemetry != null) currentWaveTelemetry.OrderGuardBlocked += blocked;
            string msg = "挡下 " + blocked + " 点";
            Emit("rc11_guard_block", null, enemy.Position, enemy.Position, blocked, msg, enemy.Id).CalloutText = msg;
            if (GuardRemaining == 0) GuardUntil = 0f;
            return rawLoss - blocked;
        }

        private void OrderRecordRawCastleLoss(int rawLossAfterGuardBeforeRepair)
        {
            if (!HasOrderSystem || rawLossAfterGuardBeforeRepair <= 0) return;
            WaveRawCastleLoss += rawLossAfterGuardBeforeRepair;
            if (CurrentWave >= 0 && CurrentWave < WaveRawLossHistory.Length)
                WaveRawLossHistory[CurrentWave] = WaveRawCastleLoss;
            TotalRawCastleLoss += rawLossAfterGuardBeforeRepair;
            if (currentWaveTelemetry != null) currentWaveTelemetry.RawCastleLoss += rawLossAfterGuardBeforeRepair;
            if (ActiveContract == EndlessContractKind.HoldFord && CurrentWave >= 27 && CurrentWave <= 29)
                ContractFordRawLoss += rawLossAfterGuardBeforeRepair;
        }

        private void OrderObserveEnemySpawned(EnemyUnit e)
        {
            if (!HasOrderSystem || e == null) return;
            if (e.Definition.Id == "boss_xu_chu" && e.SpawnWave == 24) contractXuChuSeen = true;
        }

        private void OrderObserveShieldApplied(EnemyUnit e, EnemyUnit owner)
        {
            if (!HasOrderSystem || e == null) return;
            if (currentWaveTelemetry != null && e.V2Shield > 0f) currentWaveTelemetry.ShieldsAppeared++;
            if (e.Definition.Id == "boss_xu_chu" && e.SpawnWave == 24 && owner == e) contractXuChuShieldOpened = true;
        }

        private void OrderObserveShieldBroken(EnemyUnit e, int owner)
        {
            if (!HasOrderSystem || e == null) return;
            if (currentWaveTelemetry != null) currentWaveTelemetry.ShieldsBroken++;
            if (e.Definition.Id == "boss_xu_chu" && e.SpawnWave == 24 && owner == e.Id && !ContractXuChuExpired)
                ContractXuChuBroken = true;
        }

        private void OrderObserveShieldExpired(EnemyUnit e, int owner)
        {
            if (!HasOrderSystem || e == null) return;
            if (e.Definition.Id == "boss_xu_chu" && e.SpawnWave == 24 && owner == e.Id && !ContractXuChuBroken)
                ContractXuChuExpired = true;
        }

        private void OrderObserveEnemyKilled(EnemyUnit e)
        {
            if (!HasOrderSystem || e == null) return;
            if (e.Definition.Id == "boss_xu_chu" && e.SpawnWave == 24 && !contractXuChuShieldOpened && !ContractXuChuBroken && !ContractXuChuExpired)
                ContractXuChuKilledBeforeShield = true;
        }

        private void OrderObserveControlledHit(EnemyUnit e)
        {
            if (!HasOrderSystem || e == null || currentWaveTelemetry == null) return;
            if (Time < e.SlowUntil || Time < e.StunUntil) currentWaveTelemetry.ControlledHits++;
        }

        private void OrderObserveTacticTrigger()
        {
            if (!HasOrderSystem || currentWaveTelemetry == null) return;
            currentWaveTelemetry.TacticTriggers++;
        }

        private void OnOrderWaveCleared(int clearedWave)
        {
            if (!HasOrderSystem) return;
            // 固守在清波时结束，不跨波残留。
            GuardRemaining = 0;
            GuardUntil = 0f;
            OrderUsedThisWave = false;
            if (clearedWave >= 0 && clearedWave < WaveLeaksHistory.Length)
            {
                WaveLeaksHistory[clearedWave] = currentWaveLeakTotal;
                WaveRawLossHistory[clearedWave] = WaveRawCastleLoss;
            }
            if (currentWaveTelemetry != null)
            {
                currentWaveTelemetry.Leaks = currentWaveLeakTotal;
                WaveTelemetryLog.Add(currentWaveTelemetry);
            }
            // 背水减价在波末未用则作废。
            if (LastStandDiscountAvailable && !LastStandDiscountUsed && Rc8LastStandWave > 0 && clearedWave > Rc8LastStandWave)
            {
                LastStandDiscountAvailable = false;
                if (Endless != null && Endless.V2 != null) Endless.V2.Rc11LastStandDiscount = 0;
            }
            // 首漏与背水修复后城防及三段提示（每波只保留一条最重要提示）。
            if (FirstLeakWave == clearedWave && FirstLeakPostRepairCastle == 0)
                FirstLeakPostRepairCastle = CastleHealth;
            if (Rc8LastStandWave == clearedWave && CastleHealth > 0)
            {
                LastStandPostRepairCastle = CastleHealth;
                LastStandPausePending = true;
                if (EnablePostLastStandDiscount && !LastStandDiscountUsed)
                {
                    LastStandDiscountAvailable = true;
                    if (Endless != null && Endless.V2 != null) Endless.V2.Rc11LastStandDiscount = 10;
                }
                string tip = "城防 " + CastleHealth + "，背水已用。下一波先守城门。";
                PendingTacticPrompt = tip;
                PendingTacticPromptKind = "last_stand";
                PendingTacticPromptWave = clearedWave;
                Emit("rc11_last_stand_prompt", null, new Point2(), new Point2(), CastleHealth, tip).CalloutText = tip;
            }
            else if (FirstLeakWave == clearedWave && currentWaveLeakTotal > 0)
            {
                string who = string.IsNullOrEmpty(currentWaveMainLeakName) ? "敌军" : currentWaveMainLeakName;
                string tip = who + "突破 " + currentWaveMainLeakCount + " 人。下一波先补清兵。";
                PendingTacticPrompt = tip;
                PendingTacticPromptKind = "first_leak";
                PendingTacticPromptWave = clearedWave;
                Emit("rc11_first_leak_prompt", null, new Point2(), new Point2(), currentWaveMainLeakCount, tip).CalloutText = tip;
            }

            // 战约判定（仅演练或显式选中时结算）。
            EvaluateContractOnWaveCleared(clearedWave);

            // 渡口来报：仅在第 24 波已用掉机会的短局演练中出现，第 25 波前可选（至少保留 15 战斗秒决策窗口）。
            if (IsOrderDrill && clearedWave == 24 && w24OrderChargeUsed && !FordEventResolved)
            {
                FordEventPending = true;
                nextWaveAt = Math.Max(nextWaveAt, MarchTime + 15f);
                Emit("rc11_ford_event_open", null, new Point2(), new Point2(), 24, "渡口来报：可在第 25 波前抉择").CalloutText = "渡口来报";
            }

            // 正式局令值收入：战损处理后、保存断点前只记一次（无击杀/破盾回令）。
            if (!IsOrderDrill && CastleHealth > 0)
            {
                int gain = OrderWaveGainTune + (OrderCrisisGainBonusTune && FirstLeakWave > 0 ? 10 : 0);
                OrderPoints = Math.Min(OrderMaxPointsTune, OrderPoints + gain);
            }

            // 短局演练达标标记：冻结本场不再继续出兵或重复结算。
            if (IsOrderDrill && DrillEndWave > 0 && clearedWave >= DrillEndWave && CastleHealth > 0)
            {
                DrillCompleted = true;
                SetPaused(true);
            }
        }

        private void EvaluateContractOnWaveCleared(int clearedWave)
        {
            if (ActiveContract == EndlessContractKind.None || ContractFinished) return;
            if (ActiveContract == EndlessContractKind.BreakIronWall && clearedWave == 24)
            {
                ContractFinished = true;
                if (!contractXuChuSeen)
                {
                    ContractUnrated = true;
                    ContractPassed = false;
                    ContractReason = "本波未出现许褚，未评";
                }
                else if (ContractXuChuBroken)
                {
                    ContractPassed = true;
                    ContractReason = "已在自盾到期前击破许褚铁壁";
                }
                else if (ContractXuChuKilledBeforeShield)
                {
                    ContractPassed = true;
                    ContractReason = "未开盾即击破许褚";
                }
                else if (ContractXuChuExpired)
                {
                    ContractPassed = false;
                    ContractReason = "许褚首面自盾自然到期";
                }
                else
                {
                    ContractPassed = false;
                    ContractReason = "许褚护盾未在我方击破下解除";
                }
            }
            else if (ActiveContract == EndlessContractKind.HoldFord && clearedWave == 29)
            {
                ContractFinished = true;
                ContractPassed = ContractFordRawLoss <= 6;
                ContractReason = "第 27–29 波修复前实扣 " + ContractFordRawLoss + " 点（上限 6 点）";
            }
        }

        public EndlessContractStatus GetContractStatus()
        {
            if (ActiveContract == EndlessContractKind.None) return null;
            var s = new EndlessContractStatus
            {
                Kind = ActiveContract,
                Completed = ContractFinished,
                Passed = ContractPassed,
                Unrated = ContractUnrated,
                Active = !ContractFinished,
                Reason = ContractReason ?? ""
            };
            if (ActiveContract == EndlessContractKind.BreakIronWall)
            {
                s.Name = "先破铁壁";
                s.TargetText = "第 24 波击破许褚首面自盾并守完本波";
                if (!ContractFinished && State == BattleState.Defeat)
                {
                    s.Completed = true; s.Active = false; s.Passed = false;
                    s.ProgressText = "未达成（城破中断）";
                    s.Reason = ContractXuChuBroken ? "虽已破盾但未守完第 24 波" : "守关失败，未完成战约";
                }
                else
                    s.ProgressText = ContractFinished ? (ContractUnrated ? "未评" : ContractPassed ? "达成" : "未达成")
                        : (ContractXuChuBroken ? "已破盾 · 待清波" : ContractXuChuKilledBeforeShield ? "提前击破 · 待清波" : ContractXuChuExpired ? "盾已到期" : "待许褚举盾");
            }
            else
            {
                s.Name = "守住渡口";
                s.TargetText = "第 27–29 波修复前实扣不超过 6 点";
                if (!ContractFinished && State == BattleState.Defeat)
                {
                    s.Completed = true; s.Active = false; s.Passed = false;
                    s.ProgressText = "未达成（城破中断）";
                    s.Reason = "中途城破（已实扣 " + ContractFordRawLoss + " 点）";
                }
                else
                    s.ProgressText = ContractFinished ? (ContractPassed ? "达成" : "未达成") : ("已实扣 " + ContractFordRawLoss + "/6 点");
            }
            return s;
        }

        public EndlessWaveTelemetry GetRecentSixWaveSummary(int endWave)
        {
            var sum = new EndlessWaveTelemetry { Wave = endWave };
            int from = Math.Max(1, endWave - 5);
            for (int i = 0; i < WaveTelemetryLog.Count; i++)
            {
                EndlessWaveTelemetry t = WaveTelemetryLog[i];
                if (t.Wave < from || t.Wave > endWave) continue;
                sum.ShieldsAppeared += t.ShieldsAppeared;
                sum.ShieldsBroken += t.ShieldsBroken;
                sum.ControlledHits += t.ControlledHits;
                sum.Leaks += t.Leaks;
                sum.RawCastleLoss += t.RawCastleLoss;
                sum.TacticTriggers += t.TacticTriggers;
                sum.OrderVolleyUses += t.OrderVolleyUses;
                sum.OrderGuardUses += t.OrderGuardUses;
                sum.OrderGuardBlocked += t.OrderGuardBlocked;
            }
            return sum;
        }

        public string BuildBreachSummaryLine()
        {
            if (FirstLeakWave <= 0)
                return "本局尚未出现突破。";
            string firstPart = "第 " + FirstLeakWave + " 波首次突破";
            if (Rc8LastStandWave == FirstLeakWave && LastStandPostRepairCastle > 0)
                firstPart += "，背水后余 " + LastStandPostRepairCastle + " 点";
            else if (FirstLeakPostRepairCastle > 0)
                firstPart += "，波末余 " + FirstLeakPostRepairCastle + " 点";
            else if (State == BattleState.Defeat && CurrentWave == FirstLeakWave)
                firstPart += "，当波城破";
            firstPart += "。";

            if (State == BattleState.Defeat && LastBreach != null)
            {
                if (CurrentWave != FirstLeakWave)
                {
                    return firstPart + "第 " + CurrentWave + " 波再漏 " + currentWaveLeakTotal + " 人，" + LastBreach.EnemyName + "破城。";
                }
                return firstPart + "共漏 " + currentWaveLeakTotal + " 人，" + LastBreach.EnemyName + "破城。";
            }
            return firstPart;
        }

        public string BuildReviewSuggestion()
        {
            if (HasOrderSystem && FirstLeakWave > 0 && FirstLeakWave < WaveClearDenseHistory.Length &&
                WaveClearDenseHistory[FirstLeakWave] >= 6)
            {
                return "试试把箭雨留给第 " + FirstLeakWave + " 波过桥的密集敌兵。";
            }
            return EndlessReportHelper.BuildAdvice(EndlessLossByType);
        }

        private bool ApplyOrderCommand(EndlessCommand cmd)
        {
            switch (cmd.Type)
            {
                case OrderVolleyCommand:
                    return HasOrderSystem && TryUseOrder(EndlessOrderKind.Volley, cmd.Arg);
                case OrderReservedCaptureCommand:
                    return false; // 预留给「斩将夺旗」，当前修订拒绝执行。
                case OrderGuardCommand:
                    return HasOrderSystem && cmd.Arg == 0 && TryUseOrder(EndlessOrderKind.GuardGate, 0);
                case ContractSelectCommand:
                    return IsOrderDrill && SelectDrillContract((EndlessContractKind)cmd.Arg);
                case FordEventCommand:
                    return IsOrderDrill && ChooseFordEvent((EndlessFordEventChoice)cmd.Arg);
                default:
                    return false;
            }
        }

        private int[] CaptureOrderState()
        {
            return new int[]
            {
                1,
                OrderPoints,
                OrderCharges,
                OrderUsedThisWave ? 1 : 0,
                GuardRemaining,
                GuardTotalBlocked,
                GuardUses,
                VolleyUses,
                VolleyTotalKills,
                VolleyTotalShieldBroken,
                FirstLeakWave,
                FirstLeakCount,
                TotalRawCastleLoss,
                LastStandDiscountAvailable ? 1 : 0,
                LastStandDiscountUsed ? 1 : 0,
                (int)ActiveContract,
                ContractFinished ? 1 : 0,
                ContractPassed ? 1 : 0,
                ContractUnrated ? 1 : 0,
                ContractFordRawLoss,
                (int)FordEventChoice,
                FordEventPending ? 1 : 0,
                FordEventResolved ? 1 : 0
            };
        }

        // 修订 13 关羽 / 黄忠 / 周瑜三将六路选敌与覆盖辅助（不改旧修订 12）。
        private List<EnemyUnit> FindHuangZhongRayTargets(Point2 from, EnemyUnit primary, float halfWidth, int cap)
        {
            var result = new List<EnemyUnit>();
            if (primary == null || primary.Health <= 0f) return result;
            result.Add(primary);
            float dx = primary.Position.X - from.X;
            float dy = primary.Position.Y - from.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1f) { dx = 1f; dy = 0f; len = 1f; }
            float ux = dx / len, uy = dy / len;
            var candidates = new List<KeyValuePair<float, EnemyUnit>>();
            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyUnit e = Enemies[i];
                if (e == primary || e.Health <= 0f) continue;
                float vx = e.Position.X - from.X;
                float vy = e.Position.Y - from.Y;
                float proj = vx * ux + vy * uy;
                if (proj < 0f) continue;
                float perp = Math.Abs(vx * (-uy) + vy * ux);
                if (perp <= halfWidth) candidates.Add(new KeyValuePair<float, EnemyUnit>(proj, e));
            }
            candidates.Sort((a, b) =>
            {
                int d = a.Key.CompareTo(b.Key);
                return d != 0 ? d : a.Value.Id.CompareTo(b.Value.Id);
            });
            for (int i = 0; i < candidates.Count && result.Count < cap; i++)
                result.Add(candidates[i].Value);
            return result;
        }

        private List<EnemyUnit> FindHuangZhongFrontVolleyTargets(int cap)
        {
            var list = new List<EnemyUnit>();
            for (int i = 0; i < Enemies.Count; i++)
                if (Enemies[i].Health > 0f) list.Add(Enemies[i]);
            list.Sort((a, b) =>
            {
                int p = b.Progress.CompareTo(a.Progress);
                return p != 0 ? p : a.Id.CompareTo(b.Id);
            });
            if (list.Count > cap) list.RemoveRange(cap, list.Count - cap);
            return list;
        }

        private Point2 PickZhouYuDensestFireZone(EnemyUnit fallback)
        {
            V2FireZone best = null;
            int bestCount = -1;
            for (int i = 0; i < v2FireZones.Count; i++)
            {
                V2FireZone z = v2FireZones[i];
                if (z.HeroId != 2 || z.End <= Time || (z.Kind != null && z.Kind != "fire")) continue;
                int count = 0;
                for (int j = 0; j < Enemies.Count; j++)
                    if (Enemies[j].Health > 0f && Point2.Distance(Enemies[j].Position, z.At) <= z.Radius) count++;
                bool better = best == null || count > bestCount || (count == bestCount && z.End < best.End);
                if (better) { best = z; bestCount = count; }
            }
            return best != null ? best.At : fallback.Position;
        }
    }
}

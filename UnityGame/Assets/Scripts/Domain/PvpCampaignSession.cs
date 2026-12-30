using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 30Hz 固定步长权威沙盘会战引擎：完全独立于旧塔防 BattleSession，保证五关与无尽 RC8 零改动。
    public sealed partial class PvpCampaignSession
    {
        public const float FixedStep = 1.0f / 30.0f;

        private readonly GameDatabase baseDb;
        private readonly PvpCampaignCatalog catalog;
        private readonly CampaignBalanceConfig bal;
        private readonly CampaignRuntimeState state;
        private readonly Dictionary<string, float> lastSupplyCutEventAt = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly List<CampaignEventDto> pendingWestEvents = new List<CampaignEventDto>();
        private readonly List<CampaignEventDto> pendingEastEvents = new List<CampaignEventDto>();
        private readonly List<CampaignEventDto> pendingFullEvents = new List<CampaignEventDto>();
        private readonly HashSet<string> westBlockedEdges = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> eastBlockedEdges = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> contestedNodes = new HashSet<string>(StringComparer.Ordinal);
        private readonly string matchId;

        private uint rngState;
        private float accumulator;
        private float nextSupplyRefreshAt;
        private float nextConvoyAt;
        private int nextRuntimeId = 1;
        private int nextZoneId = 1;
        private int fixedStepCount;

        private readonly Dictionary<int, BowangMarchRecord> drillMarches;

        public BowangMarchRecord DrillMarch(int id)
        {
            BowangMarchRecord record;
            return drillMarches != null && drillMarches.TryGetValue(id, out record) ? record : null;
        }

        public CampaignRuntimeState InternalState { get { return state; } }
        public CampaignPhase Phase { get { return state.Phase; } }
        public CampaignAct Act { get { return state.Act; } }
        public CampaignMatchResult Result { get { return state.Result; } }
        public int FixedStepCount { get { return fixedStepCount; } }
        public string MapId { get { return state.Map != null ? state.Map.Id : ""; } }

        public PvpCampaignSession(
            GameDatabase baseDb,
            PvpCampaignCatalog catalog,
            string mapId,
            IList<string> westRoster,
            IList<string> eastRoster,
            string westStratagemId,
            string eastStratagemId,
            uint seed = 101u)
        {
            if (baseDb == null) throw new ArgumentNullException("baseDb");
            if (catalog == null) throw new ArgumentNullException("catalog");

            this.baseDb = baseDb;
            this.catalog = catalog;
            bal = catalog.Balance ?? new CampaignBalanceConfig();
            rngState = seed == 0u ? 101u : seed;
            matchId = "camp_" + (mapId ?? "bw") + "_" + seed.ToString("X8");

            CampaignMapDef map = catalog.FindMap(mapId);
            if (map == null) throw new InvalidOperationException("缺少沙盘会战战图配置");

            if (map.Theme == PvpBowangDrill.Theme) drillMarches = new Dictionary<int, BowangMarchRecord>();
            state = new CampaignRuntimeState
            {
                Catalog = catalog,
                Map = map,
                Graph = new PvpCampaignMapGraph(map),
                Phase = CampaignPhase.OpeningPrep,
                Act = CampaignAct.Act1Vanguard,
                MatchTime = 0f,
                PhaseTimerSeconds = bal.PrepSeconds,
                WestCampHealth = bal.CampMaxHealth,
                EastCampHealth = bal.CampMaxHealth,
                WestMomentum = bal.MaxMomentum,
                EastMomentum = bal.MaxMomentum,
                WestFood = bal.InitialFood,
                EastFood = bal.InitialFood,
                WestStratagemId = NormalizeStratagemId(westStratagemId),
                EastStratagemId = NormalizeStratagemId(eastStratagemId),
                WestRoster = NormalizeRoster(westRoster, map.RecommendedRoster),
                EastRoster = NormalizeRoster(eastRoster, map.RecommendedRoster)
            };

            for (int i = 0; i < map.Nodes.Count; i++)
            {
                CampaignNodeDef n = map.Nodes[i];
                if (n == null || n.IsCamp) continue;
                state.Outposts[n.Id] = new CampaignOutpostStateDto
                {
                    NodeId = n.Id,
                    Owner = n.InitialOwner,
                    Level = 1,
                    CaptureProgress = n.InitialOwner == CampaignSide.West ? -100f : (n.InitialOwner == CampaignSide.East ? 100f : 0f),
                    SupplyConnected = n.InitialOwner != CampaignSide.Neutral,
                    UnderContest = false
                };
            }

            RebuildSideSquads(CampaignSide.West, state.WestRoster);
            RebuildSideSquads(CampaignSide.East, state.EastRoster);
            RefreshSupplyNetworks(false);
            RefreshFoodIncomeRates();
            nextConvoyAt = bal.ConvoyStartSeconds;
        }

        public void ForceStartBattle()
        {
            if (state.Phase == CampaignPhase.OpeningPrep || state.Phase == CampaignPhase.Lobby)
            {
                state.Phase = CampaignPhase.Battle;
                state.PhaseTimerSeconds = bal.MaxMatchSeconds;
                state.WestPrepReady = true;
                state.EastPrepReady = true;
                RefreshSupplyNetworks(false);
                RefreshFoodIncomeRates();
            }
        }

        public PvpCommandResult Execute(CampaignCommand cmd)
        {
            if (cmd == null) return PvpCommandResult.Fail("指令不能为空");
            if (cmd.Side != CampaignSide.West && cmd.Side != CampaignSide.East)
                return PvpCommandResult.Fail("阵营非法");
            if (state.Phase == CampaignPhase.MatchResult)
                return PvpCommandResult.Fail("对局已结束");

            switch (cmd.Kind)
            {
                case CampaignCommandKind.SubmitLoadout:
                    return HandleSubmitLoadout(cmd);
                case CampaignCommandKind.SelectStratagem:
                    return HandleSelectStratagem(cmd);
                case CampaignCommandKind.LockPrepReady:
                    return HandleLockPrepReady(cmd);
                case CampaignCommandKind.DeploySquad:
                case CampaignCommandKind.IssueSquadOrder:
                    var result = cmd.Kind == CampaignCommandKind.DeploySquad ? HandleDeploySquad(cmd) : HandleIssueSquadOrder(cmd);
                    if (result.Ok && drillMarches != null)
                    {
                        var squad = FindSquad(cmd.Side, cmd.HeroId);
                        drillMarches[squad.RuntimeId] = new BowangMarchRecord(state, squad);
                    }
                    return result;
                case CampaignCommandKind.ManualAmbushStrike:
                    return HandleManualAmbushStrike(cmd);
                case CampaignCommandKind.DispatchAuxUnit:
                    return HandleDispatchAuxUnit(cmd);
                case CampaignCommandKind.UpgradeOutpost:
                    return HandleUpgradeOutpost(cmd);
                case CampaignCommandKind.CastStratagem:
                    return HandleCastStratagem(cmd);
                default:
                    return PvpCommandResult.Fail("不支持的指令类型");
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds <= 0f) return;
            if (state.Phase == CampaignPhase.MatchResult || state.Phase == CampaignPhase.Lobby) return;

            accumulator += deltaSeconds;
            int guard = 0;
            while (accumulator >= FixedStep && guard < 36000)
            {
                accumulator -= FixedStep;
                StepSimulation(FixedStep);
                guard++;
                if (state.Phase == CampaignPhase.MatchResult) break;
            }
            if (guard >= 36000) accumulator = 0f;
        }

        public CampaignSnapshot BuildSnapshot(CampaignSide viewer, bool fullReveal, int sequence = 0)
        {
            return PvpCampaignVision.BuildFilteredSnapshot(state, viewer, fullReveal, sequence);
        }

        public List<CampaignEventDto> DrainViewEvents(CampaignSide viewer, bool fullReveal)
        {
            List<CampaignEventDto> src = fullReveal
                ? pendingFullEvents
                : (viewer == CampaignSide.West ? pendingWestEvents : pendingEastEvents);
            var copy = new List<CampaignEventDto>(src);
            src.Clear();
            return copy;
        }

        private void StepSimulation(float dt)
        {
            fixedStepCount++;
            state.StepEvents.Clear();

            if (state.Phase == CampaignPhase.OpeningPrep)
            {
                state.PhaseTimerSeconds = Math.Max(0f, state.PhaseTimerSeconds - dt);
                if (state.PhaseTimerSeconds <= 0f || (state.WestPrepReady && state.EastPrepReady))
                {
                    ForceStartBattle();
                }
                FlushStepEvents();
                return;
            }

            state.MatchTime += dt;
            state.PhaseTimerSeconds = Math.Max(0f, bal.MaxMatchSeconds - state.MatchTime);

            // 三幕演进
            if (state.MatchTime >= bal.Act3StartSeconds) state.Act = CampaignAct.Act3Showdown;
            else if (state.MatchTime >= bal.Act2StartSeconds) state.Act = CampaignAct.Act2Standoff;
            else state.Act = CampaignAct.Act1Vanguard;

            // 1. 区域绝计效果（火烧连营灼烧 / 八阵迷雾减速与掩护）
            UpdateZones(dt);

            // 2. 每 0.5s 刷新实时粮道 BFS
            if (state.MatchTime >= nextSupplyRefreshAt)
            {
                nextSupplyRefreshAt = state.MatchTime + 0.5f;
                RefreshSupplyNetworks(true);
                RefreshFoodIncomeRates();
            }

            // 3. 粮草与绝计蓄能（按 8～12 分钟会战节奏，双方合计每局释放约 3～5.5 次绝计）
            state.WestFood += state.WestFoodPerSecond * dt;
            state.EastFood += state.EastFoodPerSecond * dt;
            float westChargeBonus = ComputeStratagemChargeBonus(CampaignSide.West);
            float eastChargeBonus = ComputeStratagemChargeBonus(CampaignSide.East);
            state.WestStratagemCharge = Math.Min(bal.StratagemMaxCharge, state.WestStratagemCharge + bal.StratagemPassiveChargePerSecond * (1f + westChargeBonus) * dt);
            state.EastStratagemCharge = Math.Min(bal.StratagemMaxCharge, state.EastStratagemCharge + bal.StratagemPassiveChargePerSecond * (1f + eastChargeBonus) * dt);

            // 4. 运粮车生成、行军与劫杀/送达
            if (state.MatchTime >= nextConvoyAt)
            {
                nextConvoyAt = state.MatchTime + bal.ConvoyIntervalSeconds;
                TrySpawnConvoy(CampaignSide.West);
                TrySpawnConvoy(CampaignSide.East);
            }
            UpdateConvoys(dt);

            // 5. 名将与支援兵状态/移动/后勤/断粮/交锋/斗将/夹击
            FactionSynergySnapshot westSyn = PvpCampaignHeroCatalog.EvaluateSynergy(GetSideSquads(CampaignSide.West));
            FactionSynergySnapshot eastSyn = PvpCampaignHeroCatalog.EvaluateSynergy(GetSideSquads(CampaignSide.East));
            UpdateSquadLifecycleAndMovement(dt, westSyn, eastSyn);
            if (drillMarches != null)
            {
                foreach (var sq in state.Squads)
                {
                    // 所有队伍的补给、夹击和位置已更新，再统一判定本帧急救的结阵奖励。
                    if (sq.DrillAidPending)
                    {
                        sq.DrillAidPending = false;
                        if (sq.Morale > 0 && HasShieldLine(sq)) sq.Morale = Math.Min(100f, sq.Morale + 15f);
                    }
                    var record = DrillMarch(sq.RuntimeId);
                    if (record == null) continue;
                    if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) drillMarches.Remove(sq.RuntimeId);
                    else record.Observe(state.MatchTime, sq);
                }
            }
            UpdateAuxMovement(dt);
            UpdateCombatAndDuels(dt, westSyn, eastSyn);
            // 同一帧已经就绪的双方都可出手，断喝统一延迟下一击，避免先遍历的一方抢断。
            if (drillMarches != null)
            {
                foreach (var unit in state.Squads)
                {
                    if (!unit.DrillStaggerPending) continue;
                    unit.DrillStaggerPending = false;
                    unit.AttackCooldown += .85f;
                }
            }
            ResolveRoutsAndCleanup(westSyn, eastSyn);

            // 6. 要隘占领与 Lv2 矢塔支援
            UpdateOutpostCapturesAndTowers(dt);

            // 7. 视野、疑兵识破、伏兵潜伏与自动断后仲裁
            PvpCampaignVision.AdvanceAmbushAndDecoyArbitration(state, dt);
            ResolveRoutsAndCleanup(westSyn, eastSyn);

            // 8. 军心扣减与胜负判定
            UpdateMomentumAndCheckVictory(dt);

            FlushStepEvents();
        }

        private PvpCommandResult HandleSubmitLoadout(CampaignCommand cmd)
        {
            if (state.Phase != CampaignPhase.OpeningPrep)
                return PvpCommandResult.Fail("仅密筹阶段可调整军阵");
            List<string> roster = NormalizeRoster(cmd.HeroIds, state.Map.RecommendedRoster);
            if (cmd.Side == CampaignSide.West)
            {
                state.WestRoster = roster;
                if (!string.IsNullOrEmpty(cmd.StratagemId)) state.WestStratagemId = NormalizeStratagemId(cmd.StratagemId);
                // 密筹换阵退还已扣粮草并撤回本方在密筹期预调遣的支援兵与冷却
                state.WestFood = bal.InitialFood;
                state.WestScoutReadyAt = 0f;
                state.WestDecoyReadyAt = 0f;
                state.WestSiegeReadyAt = 0f;
            }
            else
            {
                state.EastRoster = roster;
                if (!string.IsNullOrEmpty(cmd.StratagemId)) state.EastStratagemId = NormalizeStratagemId(cmd.StratagemId);
                state.EastFood = bal.InitialFood;
                state.EastScoutReadyAt = 0f;
                state.EastDecoyReadyAt = 0f;
                state.EastSiegeReadyAt = 0f;
            }
            for (int i = state.AuxUnits.Count - 1; i >= 0; i--)
            {
                if (state.AuxUnits[i] != null && state.AuxUnits[i].Side == cmd.Side)
                    state.AuxUnits.RemoveAt(i);
            }
            RebuildSideSquads(cmd.Side, roster);
            return PvpCommandResult.Success();
        }

        private PvpCommandResult HandleSelectStratagem(CampaignCommand cmd)
        {
            if (state.Phase != CampaignPhase.OpeningPrep)
                return PvpCommandResult.Fail("仅密筹阶段可切换绝计");
            string sid = NormalizeStratagemId(cmd.StratagemId);
            if (cmd.Side == CampaignSide.West) state.WestStratagemId = sid;
            else state.EastStratagemId = sid;
            return PvpCommandResult.Success();
        }

        private PvpCommandResult HandleLockPrepReady(CampaignCommand cmd)
        {
            if (state.Phase != CampaignPhase.OpeningPrep) return PvpCommandResult.Success();
            if (cmd.Side == CampaignSide.West) state.WestPrepReady = true;
            else state.EastPrepReady = true;
            if (state.WestPrepReady && state.EastPrepReady) ForceStartBattle();
            return PvpCommandResult.Success();
        }

        private PvpCommandResult HandleDeploySquad(CampaignCommand cmd)
        {
            if (state.Phase != CampaignPhase.OpeningPrep && state.Phase != CampaignPhase.Battle)
                return PvpCommandResult.Fail("当前阶段不可出征");

            CampaignSquadRuntime sq = FindSquad(cmd.Side, cmd.HeroId);
            if (sq == null) return PvpCommandResult.Fail("名将不在己方军阵中");
            if (sq.State == SquadState.Recovering) return PvpCommandResult.Fail("名将正在休整，尚不可出征");
            if (sq.State != SquadState.InCamp) return PvpCommandResult.Fail("该名将已在战场中");

            // 演练中先检查伏位，避免超过上限后扣粮并意外转攻中路。
            if (state.Map.Theme == PvpBowangDrill.Theme && !string.IsNullOrEmpty(cmd.TargetAmbushId))
            {
                CampaignSquadRuntime preview;
                PvpCommandResult check = PreviewDrillOrder(cmd, out preview);
                if (!check.Ok) return check;
            }

            int cost = sq.HasDeployedBefore
                ? Math.Max(1, (int)Math.Round(sq.Profile.DeployCost * bal.RedeployCostRatio))
                : sq.Profile.DeployCost;
            float food = cmd.Side == CampaignSide.West ? state.WestFood : state.EastFood;
            if (food < cost) return PvpCommandResult.Fail("粮草不足（需 " + cost + "）");

            if (cmd.Side == CampaignSide.West) state.WestFood -= cost;
            else state.EastFood -= cost;

            sq.HasDeployedBefore = true;
            sq.Health = sq.Profile.MaxHealth;
            sq.Morale = 100f;
            sq.OutOfSupplyElapsed = 0f;
            sq.OutOfSupply = false;
            sq.Flanked = false;
            sq.FlankAmbushUntil = 0f;
            sq.InDuel = false;
            sq.DuelTargetId = 0;
            sq.CurrentNodeId = PvpCampaignMapGraph.CampNodeId(cmd.Side);
            sq.CurrentEdgeId = "";
            sq.Position = state.Graph.GetNode(sq.CurrentNodeId).Position;

            if (!string.IsNullOrEmpty(cmd.TargetAmbushId))
            {
                PvpCommandResult ambRes = AssignAmbushOrder(sq, cmd.TargetAmbushId);
                if (!ambRes.Ok)
                {
                    AssignMoveOrder(sq, "pass_center", CampaignOrderKind.Advance);
                }
            }
            else
            {
                string target = !string.IsNullOrEmpty(cmd.TargetNodeId) && state.Graph.GetNode(cmd.TargetNodeId) != null
                    ? cmd.TargetNodeId
                    : "pass_center";
                CampaignOrderKind ok = cmd.OrderKind == CampaignOrderKind.None ? CampaignOrderKind.Advance : cmd.OrderKind;
                AssignMoveOrder(sq, target, ok);
            }
            return PvpCommandResult.Success();
        }

        private PvpCommandResult HandleIssueSquadOrder(CampaignCommand cmd)
        {
            if (state.Phase != CampaignPhase.Battle && state.Phase != CampaignPhase.OpeningPrep)
                return PvpCommandResult.Fail("当前阶段不可下令");

            CampaignSquadRuntime sq = FindSquad(cmd.Side, cmd.HeroId);
            if (sq == null) return PvpCommandResult.Fail("未找到己方名将");
            if (sq.State == SquadState.Recovering) return PvpCommandResult.Fail("名将正在休整");
            if (sq.State == SquadState.InCamp)
                return HandleDeploySquad(cmd);

            if (cmd.OrderKind == CampaignOrderKind.Retreat)
            {
                if (sq.Flanked)
                {
                    if (sq.DrillTalent == null || !BowangTalent.CanBreakOut(sq.Profile.HeroId))
                        return PvpCommandResult.Fail("腹背受敌无法鸣金撤退");
                }
                if (sq.State == SquadState.Engaged && HasTalent(sq, "zhao_yun") && sq.DrillTalent.Trigger(state.MatchTime))
                    sq.SlowUntil = 0;
                sq.AmbushSpotId = "";
                sq.AmbushPrepElapsed = 0f;
                sq.InDuel = false;
                sq.DuelTargetId = 0;
                string retreatNode = FindNearestConnectedNode(cmd.Side, sq.Position);
                AssignMoveOrder(sq, retreatNode, CampaignOrderKind.Retreat);
                sq.State = SquadState.Retreating;
                return PvpCommandResult.Success();
            }

            if (cmd.OrderKind == CampaignOrderKind.SetAmbush)
            {
                return AssignAmbushOrder(sq, cmd.TargetAmbushId);
            }

            string target = !string.IsNullOrEmpty(cmd.TargetNodeId) && state.Graph.GetNode(cmd.TargetNodeId) != null
                ? cmd.TargetNodeId
                : FindDefaultTargetForOrder(cmd.Side, cmd.OrderKind);

            sq.AmbushSpotId = "";
            sq.AmbushPrepElapsed = 0f;
            sq.InDuel = false;
            sq.DuelTargetId = 0;
            AssignMoveOrder(sq, target, cmd.OrderKind == CampaignOrderKind.None ? CampaignOrderKind.Advance : cmd.OrderKind);
            return PvpCommandResult.Success();
        }

        private PvpCommandResult HandleManualAmbushStrike(CampaignCommand cmd)
        {
            if (state.Phase != CampaignPhase.Battle) return PvpCommandResult.Fail("仅开战后可主动暴起");
            CampaignSquadRuntime sq = FindSquad(cmd.Side, cmd.HeroId);
            if (sq == null) return PvpCommandResult.Fail("未找到己方名将");
            if (drillMarches == null) return PvpCampaignVision.ExecuteManualAmbushStrike(state, sq);
            // 手动暴起发生在固定步之间，下一帧清空事件前交给本地双方。
            state.StepEvents.Clear();
            var result = PvpCampaignVision.ExecuteManualAmbushStrike(state, sq);
            FlushStepEvents();
            return result;
        }

        private PvpCommandResult HandleDispatchAuxUnit(CampaignCommand cmd)
        {
            if (state.Phase != CampaignPhase.Battle && state.Phase != CampaignPhase.OpeningPrep)
                return PvpCommandResult.Fail("当前阶段不可调遣支援兵");

            CampaignAuxUnitDef def = catalog.FindAux(cmd.AuxUnitId);
            if (def == null) return PvpCommandResult.Fail("未知支援兵种");
            if ((int)state.Act < def.UnlockAct)
                return PvpCommandResult.Fail("第二幕起解锁" + def.Name);

            bool isWest = cmd.Side == CampaignSide.West;
            float readyAt = GetAuxReadyAt(isWest, def.Kind);
            if (state.MatchTime < readyAt)
                return PvpCommandResult.Fail(def.Name + "冷却中");

            float food = isWest ? state.WestFood : state.EastFood;
            if (food < def.FoodCost)
                return PvpCommandResult.Fail("粮草不足（需 " + def.FoodCost + "）");

            if (isWest) state.WestFood -= def.FoodCost;
            else state.EastFood -= def.FoodCost;
            SetAuxReadyAt(isWest, def.Kind, state.MatchTime + def.CooldownSeconds);

            string campId = PvpCampaignMapGraph.CampNodeId(cmd.Side);
            string targetId = !string.IsNullOrEmpty(cmd.TargetNodeId) && state.Graph.GetNode(cmd.TargetNodeId) != null
                ? cmd.TargetNodeId
                : (def.Kind == "decoy" ? "pass_north" : "pass_center");
            if (targetId == campId) targetId = "pass_center";

            List<string> path = state.Graph.FindNodePath(campId, targetId, true, null, null);
            if (path.Count < 2) return PvpCommandResult.Fail("路径不可达");

            // 演练的南北路斥候越过中立点，沿所选同一路段探到敌营，再恢复原有巡逻。
            if (state.Map.Theme == PvpBowangDrill.Theme && def.Kind == "scout" &&
                (targetId == "pass_north" || targetId == "pass_south"))
                path.Add(PvpCampaignMapGraph.CampNodeId(PvpCampaignMapGraph.OppositeSide(cmd.Side)));
            if (drillMarches != null && def.Kind == "siege")
            {
                // 保留玩家选取的途经点；从该点沿可运粮主路继续行至敌营。
                string enemyCamp = PvpCampaignMapGraph.CampNodeId(PvpCampaignMapGraph.OppositeSide(cmd.Side));
                if (targetId != enemyCamp)
                {
                    var onward = state.Graph.FindNodePath(targetId, enemyCamp, false, null, null);
                    if (onward.Count < 2) return PvpCommandResult.Fail("冲车无法从该处抵达敌营");
                    for (int n = 1; n < onward.Count; n++) path.Add(onward[n]);
                    targetId = enemyCamp;
                }
            }
            CampaignEdgeDef firstEdge = state.Graph.FindEdgeBetween(path[0], path[1]);
            var aux = new CampaignAuxRuntime
            {
                RuntimeId = nextRuntimeId++,
                Side = cmd.Side,
                Definition = def,
                CurrentNodeId = "",
                CurrentEdgeId = firstEdge != null ? firstEdge.Id : "",
                EdgeFromNodeId = path[0],
                EdgeProgress = firstEdge != null && firstEdge.NodeA == path[0] ? 0f : 1f,
                TargetNodeId = targetId,
                PlannedNodePath = path,
                Position = state.Graph.GetNode(campId).Position,
                Health = def.MaxHealth,
                Alive = true
            };
            state.AuxUnits.Add(aux);

            if (def.Kind == "decoy")
            {
                CampaignSideStats stats = isWest ? state.WestStats : state.EastStats;
                stats.DecoysFooledOrCast++;
            }
            return PvpCommandResult.Success();
        }

        private PvpCommandResult HandleUpgradeOutpost(CampaignCommand cmd)
        {
            if (state.Phase != CampaignPhase.Battle) return PvpCommandResult.Fail("仅开战后可升级要隘");
            if ((int)state.Act < 2) return PvpCommandResult.Fail("第二幕起解锁要隘 Lv2 升级");

            CampaignNodeDef node = state.Graph.GetNode(cmd.TargetNodeId);
            if (node == null || node.IsCamp) return PvpCommandResult.Fail("请选择可升级要隘");
            CampaignOutpostStateDto st;
            if (!state.Outposts.TryGetValue(node.Id, out st)) return PvpCommandResult.Fail("要隘不存在");
            if (st.Owner != cmd.Side) return PvpCommandResult.Fail("仅可升级己方要隘");
            if (!st.SupplyConnected) return PvpCommandResult.Fail("粮道断绝时无法加固要隘");
            if (st.Level >= 2) return PvpCommandResult.Fail("要隘已达 Lv2");

            float food = cmd.Side == CampaignSide.West ? state.WestFood : state.EastFood;
            if (food < node.UpgradeCost) return PvpCommandResult.Fail("粮草不足（需 " + node.UpgradeCost + "）");

            if (cmd.Side == CampaignSide.West) state.WestFood -= node.UpgradeCost;
            else state.EastFood -= node.UpgradeCost;
            st.Level = 2;
            state.StepEvents.Add(new CampaignEventDto
            {
                Kind = "outpost_upgraded",
                Side = cmd.Side,
                Text = node.Name + " 已升至 Lv2（箭塔就绪）",
                Position = node.Position,
                OccurredAt = state.MatchTime
            });
            return PvpCommandResult.Success();
        }

        private PvpCommandResult HandleCastStratagem(CampaignCommand cmd)
        {
            if (state.Phase != CampaignPhase.Battle) return PvpCommandResult.Fail("仅开战后可施放绝计");
            bool isWest = cmd.Side == CampaignSide.West;
            float charge = isWest ? state.WestStratagemCharge : state.EastStratagemCharge;
            if (charge < bal.StratagemMaxCharge - 0.01f)
                return PvpCommandResult.Fail("军策充能未满");

            string stratId = !string.IsNullOrEmpty(cmd.StratagemId)
                ? cmd.StratagemId
                : (isWest ? state.WestStratagemId : state.EastStratagemId);
            CampaignStratagemDef def = catalog.FindStratagem(stratId);
            if (def == null) return PvpCommandResult.Fail("未知绝计");

            Point2 center = cmd.TargetPoint;
            if (center.X <= 1f && center.Y <= 1f)
            {
                CampaignNodeDef fallback = !string.IsNullOrEmpty(cmd.TargetNodeId)
                    ? state.Graph.GetNode(cmd.TargetNodeId)
                    : state.Graph.GetNode("pass_center");
                center = fallback != null ? fallback.Position : new Point2(960f, 480f);
            }

            if (isWest) state.WestStratagemCharge = 0f;
            else state.EastStratagemCharge = 0f;

            var zone = new CampaignZoneRuntime
            {
                ZoneId = nextZoneId++,
                Owner = cmd.Side,
                Definition = def,
                Center = center,
                Radius = def.Radius,
                RemainingSeconds = def.DurationSeconds
            };
            state.Zones.Add(zone);

            CampaignSideStats stats = isWest ? state.WestStats : state.EastStats;
            stats.StratagemsCast++;

            // 立即效果：八阵迷雾解己方夹击锁退并驱散敌方增益 / 疾行鼓舞加士气移速攻速
            if (def.CloaksAlliesAndBreaksFlank)
            {
                CampaignSide foeSide = PvpCampaignMapGraph.OppositeSide(cmd.Side);
                for (int i = 0; i < state.Squads.Count; i++)
                {
                    CampaignSquadRuntime sq = state.Squads[i];
                    if (sq == null || sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;
                    if (Point2.Distance(sq.Position, center) > def.Radius) continue;
                    if (sq.Side == cmd.Side)
                    {
                        sq.Flanked = false;
                        sq.FlankAmbushUntil = 0f;
                        sq.AttackedAtA = -100f;
                        sq.AttackedAtB = -100f;
                    }
                    else if (sq.Side == foeSide)
                    {
                        sq.RallyBuffUntil = 0f;
                        sq.DuelBannerUntil = 0f;
                        if (def.SlowRatio > 0f)
                            sq.SlowUntil = Math.Max(sq.SlowUntil, state.MatchTime + 0.5f);
                    }
                }
            }
            if (def.InstantMoraleBoost > 0f || def.HasteBonus > 0f)
            {
                for (int i = 0; i < state.Squads.Count; i++)
                {
                    CampaignSquadRuntime sq = state.Squads[i];
                    if (sq == null || sq.Side != cmd.Side) continue;
                    if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering || sq.State == SquadState.AmbushHidden) continue;
                    if (Point2.Distance(sq.Position, center) <= def.Radius)
                    {
                        sq.Morale = Math.Min(100f, sq.Morale + def.InstantMoraleBoost);
                        sq.RallyBuffUntil = Math.Max(sq.RallyBuffUntil, state.MatchTime + def.DurationSeconds);
                    }
                }
            }

            if (def.BlocksSupplyAndRoad)
            {
                RefreshSupplyNetworks(true);
            }

            state.StepEvents.Add(new CampaignEventDto
            {
                Kind = "stratagem_cast",
                Side = cmd.Side,
                HeroId = def.Id,
                Text = (isWest ? "西军" : "东军") + "施放「" + def.Name + "」！",
                Position = center,
                Amount = def.Radius,
                OccurredAt = state.MatchTime
            });
            return PvpCommandResult.Success();
        }

        private void UpdateZones(float dt)
        {
            for (int i = state.Zones.Count - 1; i >= 0; i--)
            {
                CampaignZoneRuntime z = state.Zones[i];
                if (z == null) { state.Zones.RemoveAt(i); continue; }
                z.RemainingSeconds -= dt;
                if (z.RemainingSeconds <= 0f)
                {
                    state.Zones.RemoveAt(i);
                    continue;
                }

                CampaignStratagemDef def = z.Definition;
                if (def == null) continue;
                CampaignSide enemy = PvpCampaignMapGraph.OppositeSide(z.Owner);

                if (def.CloaksAlliesAndBreaksFlank)
                {
                    for (int s = 0; s < state.Squads.Count; s++)
                    {
                        CampaignSquadRuntime sq = state.Squads[s];
                        if (sq == null || sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;
                        if (Point2.Distance(sq.Position, z.Center) > z.Radius) continue;
                        if (sq.Side == z.Owner)
                        {
                            sq.Flanked = false;
                            sq.FlankAmbushUntil = 0f;
                        }
                        else if (sq.Side == enemy)
                        {
                            sq.RallyBuffUntil = 0f;
                            sq.DuelBannerUntil = 0f;
                            if (def.SlowRatio > 0f)
                                sq.SlowUntil = Math.Max(sq.SlowUntil, state.MatchTime + 0.3f);
                        }
                    }
                }

                if (def.Dps > 0f)
                {
                    float mapFireMult = 1f;
                    bool chibiSpread = state.Map.MidFireSpreads && z.Center.Y >= 380f && z.Center.Y <= 600f;
                    if (chibiSpread && state.Map.MidFireDamageMultiplier > 1f)
                        mapFireMult = state.Map.MidFireDamageMultiplier;

                    for (int s = 0; s < state.Squads.Count; s++)
                    {
                        CampaignSquadRuntime sq = state.Squads[s];
                        if (sq == null || sq.Side != enemy) continue;
                        if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;
                        if (Point2.Distance(sq.Position, z.Center) > z.Radius) continue;

                        sq.Health = Math.Max(0f, sq.Health - def.Dps * mapFireMult * dt);
                        sq.Morale = Math.Max(0f, sq.Morale - def.MoraleDrainPerSecond * dt);
                        if (chibiSpread)
                        {
                            sq.BurnUntil = Math.Max(sq.BurnUntil, state.MatchTime + 3.0f);
                            sq.BurnDps = Math.Max(sq.BurnDps, 14f);
                        }
                    }
                    for (int a = 0; a < state.AuxUnits.Count; a++)
                    {
                        CampaignAuxRuntime aux = state.AuxUnits[a];
                        if (aux == null || !aux.Alive || aux.Side != enemy) continue;
                        if (Point2.Distance(aux.Position, z.Center) <= z.Radius)
                        {
                            aux.Health = Math.Max(0f, aux.Health - def.Dps * mapFireMult * dt);
                            if (aux.Health <= 0f) aux.Alive = false;
                        }
                    }
                }
            }

            // 赤壁中路火势蔓延灼烧
            for (int s = 0; s < state.Squads.Count; s++)
            {
                CampaignSquadRuntime sq = state.Squads[s];
                if (sq == null || sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;
                if (sq.BurnUntil > state.MatchTime && sq.BurnDps > 0f)
                {
                    sq.Health = Math.Max(0f, sq.Health - sq.BurnDps * dt);
                }
            }
        }

        private void RefreshSupplyNetworks(bool emitEvents)
        {
            contestedNodes.Clear();
            westBlockedEdges.Clear();
            eastBlockedEdges.Clear();

            var nodeOwners = new Dictionary<string, CampaignSide>(StringComparer.Ordinal);
            if (state.Map.Nodes != null)
            {
                for (int i = 0; i < state.Map.Nodes.Count; i++)
                {
                    CampaignNodeDef n = state.Map.Nodes[i];
                    if (n == null) continue;
                    if (n.IsCamp) nodeOwners[n.Id] = n.InitialOwner;
                    else
                    {
                        CampaignOutpostStateDto st;
                        nodeOwners[n.Id] = state.Outposts.TryGetValue(n.Id, out st) ? st.Owner : CampaignSide.Neutral;
                    }
                }
            }

            foreach (KeyValuePair<string, CampaignOutpostStateDto> kv in state.Outposts)
            {
                if (kv.Value.UnderContest) contestedNodes.Add(kv.Key);
            }

            // 敌军主力驻留某主道即阻断对方该路段补给；火烧连营封锁双方路段
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq == null || string.IsNullOrEmpty(sq.CurrentEdgeId)) continue;
                if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering ||
                    sq.State == SquadState.AmbushHidden || sq.State == SquadState.Retreating) continue;
                CampaignEdgeDef e = state.Graph.GetEdge(sq.CurrentEdgeId);
                if (e == null || e.IsShortcut) continue;
                if (sq.Side == CampaignSide.West) eastBlockedEdges.Add(e.Id);
                else if (sq.Side == CampaignSide.East) westBlockedEdges.Add(e.Id);
            }

            for (int i = 0; i < state.Zones.Count; i++)
            {
                CampaignZoneRuntime z = state.Zones[i];
                if (z == null || z.RemainingSeconds <= 0f || z.Definition == null || !z.Definition.BlocksSupplyAndRoad) continue;
                for (int eIdx = 0; eIdx < state.Map.Edges.Count; eIdx++)
                {
                    CampaignEdgeDef edge = state.Map.Edges[eIdx];
                    if (edge == null || edge.IsShortcut) continue;
                    Point2 mid = state.Graph.SampleEdgePosition(edge, 0.5f);
                    Point2 q1 = state.Graph.SampleEdgePosition(edge, 0.25f);
                    Point2 q3 = state.Graph.SampleEdgePosition(edge, 0.75f);
                    if (Point2.Distance(mid, z.Center) <= z.Radius ||
                        Point2.Distance(q1, z.Center) <= z.Radius ||
                        Point2.Distance(q3, z.Center) <= z.Radius)
                    {
                        westBlockedEdges.Add(edge.Id);
                        eastBlockedEdges.Add(edge.Id);
                    }
                }
            }

            SupplyNetworkResult westNet = state.Graph.ComputeSupplyNetwork(CampaignSide.West, nodeOwners, contestedNodes, westBlockedEdges);
            SupplyNetworkResult eastNet = state.Graph.ComputeSupplyNetwork(CampaignSide.East, nodeOwners, contestedNodes, eastBlockedEdges);

            state.WestConnectedNodes = westNet.ConnectedNodes;
            state.EastConnectedNodes = eastNet.ConnectedNodes;
            state.WestSuppliedEdges = westNet.SuppliedEdgeIds;
            state.WestCutEdges = westNet.CutEdgeIds;
            state.EastSuppliedEdges = eastNet.SuppliedEdgeIds;
            state.EastCutEdges = eastNet.CutEdgeIds;

            foreach (KeyValuePair<string, CampaignOutpostStateDto> kv in state.Outposts)
            {
                CampaignOutpostStateDto st = kv.Value;
                bool wasConnected = st.SupplyConnected;
                if (st.Owner == CampaignSide.West) st.SupplyConnected = westNet.ConnectedNodes.Contains(st.NodeId);
                else if (st.Owner == CampaignSide.East) st.SupplyConnected = eastNet.ConnectedNodes.Contains(st.NodeId);
                else st.SupplyConnected = false;

                if (emitEvents && wasConnected && !st.SupplyConnected && st.Owner != CampaignSide.Neutral)
                {
                    string key = st.NodeId + "_" + ((int)st.Owner);
                    float lastAt;
                    if (!lastSupplyCutEventAt.TryGetValue(key, out lastAt) || state.MatchTime - lastAt >= 12f)
                    {
                        lastSupplyCutEventAt[key] = state.MatchTime;
                        CampaignSide enemy = PvpCampaignMapGraph.OppositeSide(st.Owner);
                        CampaignSideStats enemyStats = enemy == CampaignSide.West ? state.WestStats : state.EastStats;
                        enemyStats.SupplyCutsCaused++;
                        CampaignNodeDef node = state.Graph.GetNode(st.NodeId);
                        state.StepEvents.Add(new CampaignEventDto
                        {
                            Kind = "supply_cut",
                            Side = st.Owner,
                            Text = (node != null ? node.Name : st.NodeId) + " 粮道已断！",
                            Position = node != null ? node.Position : new Point2(),
                            OccurredAt = state.MatchTime
                        });
                    }
                }
            }
        }

        private void RefreshFoodIncomeRates()
        {
            float actFoodMult = state.Act == CampaignAct.Act3Showdown ? 1.35f : 1.0f;
            float w = bal.BaseCampFoodPerSecond * actFoodMult;
            float e = bal.BaseCampFoodPerSecond * actFoodMult;

            for (int i = 0; i < state.Map.Nodes.Count; i++)
            {
                CampaignNodeDef node = state.Map.Nodes[i];
                if (node == null || node.IsCamp) continue;
                CampaignOutpostStateDto st;
                if (!state.Outposts.TryGetValue(node.Id, out st) || st.Owner == CampaignSide.Neutral || !st.SupplyConnected)
                    continue;
                float rate = (st.Level >= 2 ? node.Lv2FoodPerSecond : node.FoodPerSecond) * actFoodMult;
                if (node.Id == "pass_south" && state.Map.SouthFoodMultiplier > 0.1f)
                    rate *= state.Map.SouthFoodMultiplier;

                // 鲁肃（supply）后勤加成
                for (int s = 0; s < state.Squads.Count; s++)
                {
                    CampaignSquadRuntime sq = state.Squads[s];
                    if (sq != null && sq.Side == st.Owner && sq.Profile.LogisticsFoodBonus > 0f &&
                        sq.State != SquadState.InCamp && sq.State != SquadState.Recovering &&
                        Point2.Distance(sq.Position, node.Position) <= 130f)
                    {
                        rate += sq.Profile.LogisticsFoodBonus;
                    }
                }

                if (st.Owner == CampaignSide.West) w += rate;
                else e += rate;
            }

            state.WestFoodPerSecond = w;
            state.EastFoodPerSecond = e;
        }

        private float ComputeStratagemChargeBonus(CampaignSide side)
        {
            CampaignOutpostStateDto south;
            if (!state.Outposts.TryGetValue("pass_south", out south)) return 0f;
            if (south.Owner != side || !south.SupplyConnected) return 0f;
            CampaignNodeDef node = state.Graph.GetNode("pass_south");
            float baseBonus = node != null ? node.StratagemChargeBonus : 0.18f;
            return south.Level >= 2 ? (baseBonus + 0.10f) : baseBonus;
        }

        private void TrySpawnConvoy(CampaignSide side)
        {
            string[] priority = side == CampaignSide.West
                ? new[] { "pass_center", "pass_north", "pass_south", "pass_west_mid" }
                : new[] { "pass_center", "pass_north", "pass_south", "pass_east_mid" };
            HashSet<string> conn = side == CampaignSide.West ? state.WestConnectedNodes : state.EastConnectedNodes;
            string campId = PvpCampaignMapGraph.CampNodeId(side);
            string target = "";
            for (int i = 0; i < priority.Length; i++)
            {
                CampaignOutpostStateDto st;
                if (state.Outposts.TryGetValue(priority[i], out st) && st.Owner == side && conn.Contains(priority[i]))
                {
                    target = priority[i];
                    break;
                }
            }
            if (string.IsNullOrEmpty(target)) return;

            HashSet<string> blocked = side == CampaignSide.West ? westBlockedEdges : eastBlockedEdges;
            List<string> path = state.Graph.FindNodePath(campId, target, false, blocked, null);
            if (path.Count < 2) return;

            CampaignEdgeDef firstEdge = state.Graph.FindEdgeBetween(path[0], path[1]);
            state.Convoys.Add(new CampaignConvoyRuntime
            {
                RuntimeId = nextRuntimeId++,
                Side = side,
                TargetNodeId = target,
                CurrentEdgeId = firstEdge != null ? firstEdge.Id : "",
                EdgeFromNodeId = path[0],
                EdgeProgress = firstEdge != null && firstEdge.NodeA == path[0] ? 0f : 1f,
                PlannedNodePath = path,
                Position = state.Graph.GetNode(campId).Position,
                Health = bal.ConvoyHealth,
                MaxHealth = bal.ConvoyHealth,
                Alive = true
            });
        }

        private void UpdateConvoys(float dt)
        {
            for (int i = state.Convoys.Count - 1; i >= 0; i--)
            {
                CampaignConvoyRuntime cv = state.Convoys[i];
                if (cv == null || !cv.Alive)
                {
                    state.Convoys.RemoveAt(i);
                    continue;
                }

                // 若敌军紧逼 100px，运粮车停步等待
                CampaignSide enemy = PvpCampaignMapGraph.OppositeSide(cv.Side);
                bool halted = false;
                for (int s = 0; s < state.Squads.Count; s++)
                {
                    CampaignSquadRuntime sq = state.Squads[s];
                    if (sq != null && sq.Side == enemy && sq.State != SquadState.InCamp &&
                        sq.State != SquadState.Recovering && sq.State != SquadState.AmbushHidden &&
                        Point2.Distance(sq.Position, cv.Position) <= 105f)
                    {
                        halted = true;
                        break;
                    }
                }
                if (halted) continue;

                CampaignEdgeDef edge = state.Graph.GetEdge(cv.CurrentEdgeId);
                if (edge == null) { cv.Alive = false; continue; }
                string toNodeId = state.Graph.GetOtherNode(edge, cv.EdgeFromNodeId);
                float dir = edge.NodeA == cv.EdgeFromNodeId ? 1f : -1f;
                float speed = bal.ConvoySpeed;
                if (drillMarches != null) speed *= BowangTerrain.TransportScale(edge.Id, cv.EdgeFromNodeId, "convoy");
                cv.EdgeProgress += dir * (speed * dt) / Math.Max(1f, edge.TravelLength);
                cv.Position = state.Graph.SampleEdgePosition(edge, cv.EdgeProgress);

                bool arrived = (dir > 0f && cv.EdgeProgress >= 1f) || (dir < 0f && cv.EdgeProgress <= 0f);
                if (arrived)
                {
                    if (toNodeId == cv.TargetNodeId)
                    {
                        // 送达收益
                        if (cv.Side == CampaignSide.West) state.WestFood += bal.ConvoyDeliverFood;
                        else state.EastFood += bal.ConvoyDeliverFood;
                        AddStratagemCharge(cv.Side, 8f);
                        CampaignNodeDef dest = state.Graph.GetNode(toNodeId);
                        Point2 dp = dest != null ? dest.Position : cv.Position;
                        for (int s = 0; s < state.Squads.Count; s++)
                        {
                            CampaignSquadRuntime sq = state.Squads[s];
                            if (sq != null && sq.Side == cv.Side && sq.State != SquadState.InCamp &&
                                sq.State != SquadState.Recovering && Point2.Distance(sq.Position, dp) <= 220f)
                            {
                                sq.Health = Math.Min(sq.Profile.MaxHealth, sq.Health + sq.Profile.MaxHealth * 0.15f);
                                sq.Morale = Math.Min(100f, sq.Morale + 18f);
                            }
                        }
                        state.StepEvents.Add(new CampaignEventDto
                        {
                            Kind = "convoy_delivered",
                            Side = cv.Side,
                            Text = "粮车送达前线 +" + (int)bal.ConvoyDeliverFood + " 粮",
                            Position = dp,
                            Amount = bal.ConvoyDeliverFood,
                            OccurredAt = state.MatchTime
                        });
                        cv.Alive = false;
                        state.Convoys.RemoveAt(i);
                    }
                    else
                    {
                        AdvanceConvoyNextSegment(cv, toNodeId);
                    }
                }
            }
        }

        private void AdvanceConvoyNextSegment(CampaignConvoyRuntime cv, string arrivedNodeId)
        {
            int idx = cv.PlannedNodePath.IndexOf(arrivedNodeId);
            if (idx < 0 || idx + 1 >= cv.PlannedNodePath.Count)
            {
                cv.Alive = false;
                return;
            }
            string nextNode = cv.PlannedNodePath[idx + 1];
            CampaignEdgeDef nextEdge = state.Graph.FindEdgeBetween(arrivedNodeId, nextNode);
            if (nextEdge == null) { cv.Alive = false; return; }
            cv.CurrentEdgeId = nextEdge.Id;
            cv.EdgeFromNodeId = arrivedNodeId;
            cv.EdgeProgress = nextEdge.NodeA == arrivedNodeId ? 0f : 1f;
            cv.Position = state.Graph.SampleEdgePosition(nextEdge, cv.EdgeProgress);
        }

        private void UpdateSquadLifecycleAndMovement(float dt, FactionSynergySnapshot westSyn, FactionSynergySnapshot eastSyn)
        {
            bool westHuaTuo = HasAliveLogisticsTrait(CampaignSide.West, "heal");
            bool eastHuaTuo = HasAliveLogisticsTrait(CampaignSide.East, "heal");
            bool westLiuBei = HasAliveLogisticsTrait(CampaignSide.West, "benevolence");
            bool eastLiuBei = HasAliveLogisticsTrait(CampaignSide.East, "benevolence");

            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq == null || sq.Profile == null) continue;
                sq.WasInAmbushThisTick = false;
                if (drillMarches != null && sq.State != SquadState.Marching) sq.DrillRunUp = 0;

                if (sq.State == SquadState.InCamp)
                {
                    sq.Health = sq.Profile.MaxHealth;
                    sq.Morale = 100f;
                    sq.OutOfSupply = false;
                    sq.Flanked = false;
                    continue;
                }

                if (sq.State == SquadState.Recovering)
                {
                    float speedFactor = (sq.Side == CampaignSide.West ? westHuaTuo : eastHuaTuo) ? 1.25f : 1.0f;
                    sq.RecoveryRemaining = Math.Max(0f, sq.RecoveryRemaining - dt * speedFactor);
                    if (sq.RecoveryRemaining <= 0f)
                    {
                        sq.State = SquadState.InCamp;
                        sq.Health = sq.Profile.MaxHealth;
                        sq.Morale = 100f;
                        sq.OutOfSupplyElapsed = 0f;
                        sq.Position = state.Graph.GetNode(PvpCampaignMapGraph.CampNodeId(sq.Side)).Position;
                    }
                    continue;
                }

                // 后勤光环：每 4s 回血 4.5% + 6 士气
                if (sq.Profile.IsLogistics && sq.State != SquadState.AmbushHidden)
                {
                    sq.LogisticsHealCooldown -= dt;
                    if (sq.LogisticsHealCooldown <= 0f)
                    {
                        sq.LogisticsHealCooldown = 4.0f;
                        FirstAid(sq);
                        for (int j = 0; j < state.Squads.Count; j++)
                        {
                            CampaignSquadRuntime ally = state.Squads[j];
                            if (ally == null || ally.Side != sq.Side || ally.State == SquadState.InCamp || ally.State == SquadState.Recovering) continue;
                            if (Point2.Distance(ally.Position, sq.Position) <= 220f)
                            {
                                ally.Health = Math.Min(ally.Profile.MaxHealth, ally.Health + ally.Profile.MaxHealth * 0.045f);
                                ally.Morale = Math.Min(100f, ally.Morale + 6f);
                            }
                        }
                    }
                }

                // 补给状态判定
                if (sq.State == SquadState.AmbushHidden || sq.State == SquadState.AmbushPrep)
                {
                    sq.OutOfSupply = false;
                    if (drillMarches != null && sq.State == SquadState.AmbushHidden) sq.OutOfSupplyElapsed = 0f;
                }
                else
                {
                    bool supplied = IsSquadSupplied(sq);
                    sq.OutOfSupply = !supplied;
                    FactionSynergySnapshot ownSyn = sq.Side == CampaignSide.West ? westSyn : eastSyn;
                    if (sq.OutOfSupply)
                    {
                        sq.OutOfSupplyElapsed += dt;
                        float mit = (sq.Side == CampaignSide.West ? westLiuBei : eastLiuBei) ? 0.60f : 1.0f;
                        float drain = bal.OutOfSupplyMoraleLossPerSecond * mit * ownSyn.GetMoraleLossScale(sq.Profile.Faction) * dt;
                        sq.Morale = Math.Max(0f, sq.Morale - drain);
                    }
                    else
                    {
                        sq.OutOfSupplyElapsed = 0f;
                    }
                }

                // 夹击过期与持续掉士气
                bool hasTwoSides = HasOpposingFlankAngles(sq);
                bool flanked = hasTwoSides || sq.FlankAmbushUntil > state.MatchTime;
                if (flanked && HasTalent(sq, "lv_bu") && (!sq.Flanked || sq.DrillTalent.Count == 0))
                    sq.DrillTalent.Trigger(state.MatchTime);
                sq.Flanked = flanked;
                if (sq.Flanked)
                {
                    FactionSynergySnapshot ownSyn = sq.Side == CampaignSide.West ? westSyn : eastSyn;
                    sq.Morale = Math.Max(0f, sq.Morale - bal.FlankedMoraleLossPerSecond * ownSyn.GetMoraleLossScale(sq.Profile.Faction) * dt);
                }

                if (sq.State == SquadState.AmbushHidden || sq.State == SquadState.AmbushPrep) continue;

                // 停步交锋时由战斗模块托管；若无敌且曾为 Engaged，恢复行军/固守
                if (sq.State == SquadState.Engaged)
                {
                    if (!HasEnemyInEngageRange(sq))
                    {
                        sq.InDuel = false;
                        sq.DuelTargetId = 0;
                        sq.State = !string.IsNullOrEmpty(sq.CurrentEdgeId) || sq.PlannedNodePath.Count > 1
                            ? SquadState.Marching
                            : SquadState.Garrisoned;
                    }
                    else
                    {
                        continue;
                    }
                }

                // 大营/连通要隘回血回士气
                if (!sq.OutOfSupply && sq.State != SquadState.Engaged)
                {
                    string campId = PvpCampaignMapGraph.CampNodeId(sq.Side);
                    if (sq.CurrentNodeId == campId)
                    {
                        sq.Health = Math.Min(sq.Profile.MaxHealth, sq.Health + sq.Profile.MaxHealth * 0.08f * dt);
                        sq.Morale = Math.Min(100f, sq.Morale + 12f * dt);
                        if (sq.OrderKind == CampaignOrderKind.Retreat && sq.Health >= sq.Profile.MaxHealth * 0.99f)
                        {
                            sq.State = SquadState.Garrisoned;
                            sq.OrderKind = CampaignOrderKind.Garrison;
                        }
                    }
                    else if (sq.State == SquadState.Garrisoned)
                    {
                        sq.Health = Math.Min(sq.Profile.MaxHealth, sq.Health + sq.Profile.MaxHealth * 0.025f * dt);
                        sq.Morale = Math.Min(100f, sq.Morale + 4f * dt);
                    }
                }

                // 行军或撤退沿边移动
                if (sq.State == SquadState.Marching || sq.State == SquadState.Retreating)
                {
                    MoveSquadAlongPath(sq, dt);
                }
            }
        }

        private void MoveSquadAlongPath(CampaignSquadRuntime sq, float dt)
        {
            if (string.IsNullOrEmpty(sq.CurrentEdgeId))
            {
                if (sq.PlannedNodePath == null || sq.PlannedNodePath.Count < 2)
                {
                    if (!string.IsNullOrEmpty(sq.AmbushSpotId) && sq.OrderKind == CampaignOrderKind.SetAmbush)
                    {
                        sq.State = SquadState.AmbushPrep;
                        sq.AmbushPrepElapsed = 0f;
                    }
                    else
                    {
                        sq.State = SquadState.Garrisoned;
                    }
                    return;
                }
                string from = sq.PlannedNodePath[0];
                string to = sq.PlannedNodePath[1];
                CampaignEdgeDef next = state.Graph.FindEdgeBetween(from, to);
                if (next == null) { sq.State = SquadState.Garrisoned; return; }
                sq.CurrentEdgeId = next.Id;
                sq.EdgeFromNodeId = from;
                sq.EdgeProgress = next.NodeA == from ? 0f : 1f;
                sq.CurrentNodeId = "";
            }

            CampaignEdgeDef edge = state.Graph.GetEdge(sq.CurrentEdgeId);
            if (edge == null) { sq.State = SquadState.Garrisoned; return; }

            float speed = sq.Profile.MoveSpeed;
            if (drillMarches != null) speed *= BowangTerrain.MarchScale(edge.Id, sq.EdgeFromNodeId, sq);
            if (sq.State == SquadState.Retreating && HasTalent(sq, "zhao_yun") &&
                sq.DrillTalent.Count > 0 && state.MatchTime < sq.DrillTalent.LastAt + 4)
                speed *= 1.45f;
            if (edge.LaneTag == "south" && state.Map.SouthSpeedMultiplier > 0.1f)
                speed *= state.Map.SouthSpeedMultiplier;
            if (sq.RallyBuffUntil > state.MatchTime) speed *= 1.35f;
            if (sq.DuelBannerUntil > state.MatchTime) speed *= 1.15f;
            if (sq.SlowUntil > state.MatchTime) speed *= 0.60f;
            if (IsPointInFireBlockZone(sq.Position)) speed *= 0.22f;

            float dir = edge.NodeA == sq.EdgeFromNodeId ? 1f : -1f;
            if (drillMarches != null && sq.Profile.Class == SquadClass.Cavalry)
            {
                // 折返或换路重新蓄势，原地改令不能攒出冲锋。
                if (sq.DrillRunFrom != sq.EdgeFromNodeId) sq.DrillRunUp = 0;
                sq.DrillRunFrom = sq.EdgeFromNodeId;
                if (sq.State == SquadState.Marching && !sq.Flanked && !BowangTerrain.Narrow(edge.Id))
                    sq.DrillRunUp = Math.Min(BowangTerrain.RunUp, sq.DrillRunUp + speed * dt);
                else sq.DrillRunUp = 0;
            }
            sq.EdgeProgress += dir * (speed * dt) / Math.Max(1f, edge.TravelLength);

            // 若目标是在当前边上的林隘伏点，到达 EdgeT 即切入 AmbushPrep
            if (sq.OrderKind == CampaignOrderKind.SetAmbush && !string.IsNullOrEmpty(sq.AmbushSpotId))
            {
                CampaignAmbushSpotDef spot = state.Graph.GetAmbushSpot(sq.AmbushSpotId);
                if (spot != null && spot.EdgeId == edge.Id)
                {
                    bool passedSpot = (dir > 0f && sq.EdgeProgress >= spot.EdgeT) || (dir < 0f && sq.EdgeProgress <= spot.EdgeT);
                    if (passedSpot)
                    {
                        sq.EdgeProgress = spot.EdgeT;
                        sq.Position = spot.Position;
                        sq.State = SquadState.AmbushPrep;
                        sq.AmbushPrepElapsed = 0f;
                        return;
                    }
                }
            }

            sq.Position = state.Graph.SampleEdgePosition(edge, sq.EdgeProgress);
            bool reachedEnd = (dir > 0f && sq.EdgeProgress >= 1f) || (dir < 0f && sq.EdgeProgress <= 0f);
            if (!reachedEnd) return;

            string arrivedNode = state.Graph.GetOtherNode(edge, sq.EdgeFromNodeId);
            sq.CurrentNodeId = arrivedNode;
            sq.CurrentEdgeId = "";
            sq.EdgeProgress = 0f;
            CampaignNodeDef nodeDef = state.Graph.GetNode(arrivedNode);
            if (nodeDef != null) sq.Position = nodeDef.Position;

            if (sq.PlannedNodePath != null && sq.PlannedNodePath.Count > 0 && sq.PlannedNodePath[0] == sq.EdgeFromNodeId)
                sq.PlannedNodePath.RemoveAt(0);
            if (sq.PlannedNodePath != null && sq.PlannedNodePath.Count >= 2 && sq.PlannedNodePath[0] == arrivedNode)
            {
                CampaignEdgeDef nextEdge = state.Graph.FindEdgeBetween(sq.PlannedNodePath[0], sq.PlannedNodePath[1]);
                if (nextEdge != null)
                {
                    sq.CurrentEdgeId = nextEdge.Id;
                    sq.EdgeFromNodeId = arrivedNode;
                    sq.EdgeProgress = nextEdge.NodeA == arrivedNode ? 0f : 1f;
                    sq.CurrentNodeId = "";
                    return;
                }
            }

            if (sq.OrderKind == CampaignOrderKind.SetAmbush && !string.IsNullOrEmpty(sq.AmbushSpotId))
            {
                CampaignAmbushSpotDef spot = state.Graph.GetAmbushSpot(sq.AmbushSpotId);
                if (spot != null && state.Graph.GetEdge(spot.EdgeId) != null)
                {
                    CampaignEdgeDef se = state.Graph.GetEdge(spot.EdgeId);
                    if (se.NodeA == arrivedNode || se.NodeB == arrivedNode)
                    {
                        sq.CurrentEdgeId = se.Id;
                        sq.EdgeFromNodeId = arrivedNode;
                        sq.EdgeProgress = se.NodeA == arrivedNode ? 0f : 1f;
                        sq.CurrentNodeId = "";
                        return;
                    }
                }
            }

            sq.State = SquadState.Garrisoned;
            if (sq.OrderKind == CampaignOrderKind.Advance || sq.OrderKind == CampaignOrderKind.RaidSupply)
            {
                // 若到达敌营，保持 Engaged/Garrisoned 持续攻营
                sq.PlannedNodePath.Clear();
            }
        }

        private void UpdateAuxMovement(float dt)
        {
            for (int i = state.AuxUnits.Count - 1; i >= 0; i--)
            {
                CampaignAuxRuntime aux = state.AuxUnits[i];
                if (aux == null || !aux.Alive || aux.Definition == null)
                {
                    state.AuxUnits.RemoveAt(i);
                    continue;
                }

                // 已抵营门的冲车继续撞门。途中遭截击则暂缓推进，护兵吸引守军后可脱困。
                if (aux.Definition.Kind == "siege")
                {
                    CampaignSide enemy = PvpCampaignMapGraph.OppositeSide(aux.Side);
                    string enemyCampId = PvpCampaignMapGraph.CampNodeId(enemy);
                    if (GetLogicalDistanceToNode(aux.Position, aux.CurrentNodeId, aux.CurrentEdgeId, aux.EdgeFromNodeId, aux.EdgeProgress, enemyCampId) <= 135f)
                    {
                        aux.AttackCooldown -= dt;
                        if (aux.AttackCooldown <= 0f)
                        {
                            aux.AttackCooldown = 1.0f;
                            ApplyCampDamage(enemy, aux.Definition.AttackDamage * aux.Definition.SiegeMultiplier * (drillMarches == null ? .16f : PvpBowangDrill.SiegeScale));
                        }
                        continue;
                    }
                    if (drillMarches != null && aux.DrillBlockedUntil > state.MatchTime) continue;
                }

                if (string.IsNullOrEmpty(aux.CurrentEdgeId)) continue;
                CampaignEdgeDef edge = state.Graph.GetEdge(aux.CurrentEdgeId);
                if (edge == null) continue;

                float speed = aux.Definition.MoveSpeed;
                if (drillMarches != null) speed *= BowangTerrain.TransportScale(edge.Id, aux.EdgeFromNodeId, aux.Definition.Kind);
                if (edge.LaneTag == "south" && state.Map.SouthSpeedMultiplier > 0.1f)
                    speed *= state.Map.SouthSpeedMultiplier;
                if (IsPointInFireBlockZone(aux.Position)) speed *= 0.22f;
                float dir = edge.NodeA == aux.EdgeFromNodeId ? 1f : -1f;
                aux.EdgeProgress += dir * (speed * dt) / Math.Max(1f, edge.TravelLength);
                aux.Position = state.Graph.SampleEdgePosition(edge, aux.EdgeProgress);

                bool arrived = (dir > 0f && aux.EdgeProgress >= 1f) || (dir < 0f && aux.EdgeProgress <= 0f);
                if (!arrived) continue;

                string arrivedNode = state.Graph.GetOtherNode(edge, aux.EdgeFromNodeId);
                if (aux.PlannedNodePath != null && aux.PlannedNodePath.Count > 0 && aux.PlannedNodePath[0] == aux.EdgeFromNodeId)
                    aux.PlannedNodePath.RemoveAt(0);
                if (aux.PlannedNodePath != null && aux.PlannedNodePath.Count >= 2 && aux.PlannedNodePath[0] == arrivedNode)
                {
                    CampaignEdgeDef next = state.Graph.FindEdgeBetween(aux.PlannedNodePath[0], aux.PlannedNodePath[1]);
                    if (next != null)
                    {
                        aux.CurrentEdgeId = next.Id;
                        aux.EdgeFromNodeId = arrivedNode;
                        aux.EdgeProgress = next.NodeA == arrivedNode ? 0f : 1f;
                        aux.CurrentNodeId = "";
                        continue;
                    }
                }

                aux.CurrentEdgeId = "";
                aux.CurrentNodeId = arrivedNode;
                CampaignNodeDef nodeDef = state.Graph.GetNode(arrivedNode);
                if (nodeDef != null) aux.Position = nodeDef.Position;
                // 斥候/疑兵到达终点后巡逻至对面中线或敌前哨继续发挥侦察/诱敌作用
                if (aux.Definition.Kind == "scout" || aux.Definition.Kind == "decoy")
                {
                    string enemyMid = aux.Side == CampaignSide.West ? "pass_east_mid" : "pass_west_mid";
                    string nextGoal = arrivedNode == enemyMid ? "pass_center" : enemyMid;
                    List<string> nextPath = state.Graph.FindNodePath(arrivedNode, nextGoal, true, null, null);
                    if (nextPath.Count >= 2)
                    {
                        CampaignEdgeDef ne = state.Graph.FindEdgeBetween(nextPath[0], nextPath[1]);
                        if (ne != null)
                        {
                            aux.PlannedNodePath = nextPath;
                            aux.CurrentEdgeId = ne.Id;
                            aux.EdgeFromNodeId = arrivedNode;
                            aux.EdgeProgress = ne.NodeA == arrivedNode ? 0f : 1f;
                            aux.CurrentNodeId = "";
                        }
                    }
                }
            }
        }

        private void UpdateCombatAndDuels(float dt, FactionSynergySnapshot westSyn, FactionSynergySnapshot eastSyn)
        {
            // 逐帧交替先后手索引顺序，消除数组前序阵营（西军）隐性先手偏差。
            bool reverse = (fixedStepCount & 1) == 1;
            int total = state.Squads.Count;
            for (int k = 0; k < total; k++)
            {
                int i = reverse ? (total - 1 - k) : k;
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq == null || sq.Profile == null) continue;
                if (sq.Health <= 0f || sq.Morale <= 0f) continue;
                if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering ||
                    sq.State == SquadState.AmbushHidden || sq.State == SquadState.AmbushPrep ||
                    sq.State == SquadState.Retreating) continue;

                sq.AttackCooldown -= dt;
                sq.SkillCooldown -= dt;

                CampaignSide foe = PvpCampaignMapGraph.OppositeSide(sq.Side);
                FactionSynergySnapshot ownSyn = sq.Side == CampaignSide.West ? westSyn : eastSyn;
                FactionSynergySnapshot foeSyn = sq.Side == CampaignSide.West ? eastSyn : westSyn;

                float range = sq.Profile.AttackRange;
                CampaignSquadRuntime targetSq = FindNearestEnemySquad(sq, foe, range);
                CampaignAuxRuntime targetAux = FindNearestEnemyAux(sq, foe, range);
                CampaignConvoyRuntime targetConvoy = FindNearestEnemyConvoy(sq, foe, range);
                string enemyCampId = PvpCampaignMapGraph.CampNodeId(foe);
                bool canHitCamp = GetLogicalDistanceToNode(sq.Position, sq.CurrentNodeId, sq.CurrentEdgeId, sq.EdgeFromNodeId, sq.EdgeProgress, enemyCampId) <= Math.Max(140f, range * 0.75f);

                // 优先：近敌交锋 / 劫粮车 / 攻大营
                bool hasTarget = targetSq != null || targetAux != null || targetConvoy != null || canHitCamp;
                if (!hasTarget)
                {
                    sq.InDuel = false;
                    sq.DuelTargetId = 0;
                    continue;
                }

                // 停步接战
                if (sq.State == SquadState.Marching || sq.State == SquadState.Garrisoned)
                {
                    sq.State = SquadState.Engaged;
                }

                // 判定阵前斗将（双方近战名将互相作为主要目标，逻辑距离确保东西对称）
                if (targetSq != null && IsMeleeClass(sq.Profile.Class) && IsMeleeClass(targetSq.Profile.Class) &&
                    GetLogicalDistanceBetweenSquads(sq, targetSq) <= 130f)
                {
                    if (!sq.InDuel || sq.DuelTargetId != targetSq.RuntimeId)
                    {
                        sq.InDuel = true;
                        sq.DuelTargetId = targetSq.RuntimeId;
                        if (!targetSq.InDuel)
                        {
                            targetSq.InDuel = true;
                            targetSq.DuelTargetId = sq.RuntimeId;
                            state.StepEvents.Add(new CampaignEventDto
                            {
                                Kind = "duel_start",
                                Side = sq.Side,
                                HeroId = sq.Profile.HeroId,
                                Text = sq.Profile.Name + " × " + targetSq.Profile.Name + " 阵前斗将！",
                                Position = MidPoint(sq.Position, targetSq.Position),
                                OccurredAt = state.MatchTime
                            });
                        }
                    }
                }
                else
                {
                    sq.InDuel = false;
                    sq.DuelTargetId = 0;
                }

                if (sq.AttackCooldown > 0f) continue;

                // 计算攻速修正（强弓贴身 -25%，疾行鼓舞 +25%）
                float interval = sq.Profile.AttackInterval;
                bool enemyClose = targetSq != null && GetLogicalDistanceBetweenSquads(sq, targetSq) <= 110f;
                if (sq.Profile.Class == SquadClass.Archer && enemyClose) interval *= 1.33f;
                if (sq.RallyBuffUntil > state.MatchTime) interval *= 0.80f;
                sq.AttackCooldown = interval;

                bool useSkill = sq.SkillCooldown <= 0f;
                if (useSkill) sq.SkillCooldown = sq.Profile.SkillCooldown;

                bool isolated = IsSquadIsolated(sq);
                float qunBonus = sq.Profile.Faction == "qun" ? ownSyn.GetQunSoloBonus(isolated) : 0f;
                float supplyPenalty = (sq.OutOfSupply && sq.OutOfSupplyElapsed >= 12f && sq.Morale < 30f) ? 0.65f : 1.0f;
                if (drillMarches != null && sq.OutOfSupply && sq.OutOfSupplyElapsed >= PvpBowangDrill.HungryAfter)
                    supplyPenalty = Math.Min(supplyPenalty, PvpBowangDrill.HungryAttack);

                float charge = 0;
                if (targetSq != null && sq.Profile.Class == SquadClass.Cavalry && state.MatchTime >= sq.ChargeReadyAt)
                    charge = drillMarches == null ? .45f : BowangTerrain.ChargeBonus(sq, targetSq);
                if (drillMarches != null)
                {
                    sq.DrillRunUp = 0;
                    sq.DrillStrike = new BowangStrike
                    {
                        At = state.MatchTime, Skill = useSkill,
                        TargetSquad = targetSq != null ? targetSq.RuntimeId : -1,
                        Charge = charge > 0,
                        Target = targetSq != null ? targetSq.Position : targetConvoy != null ? targetConvoy.Position :
                            targetAux != null ? targetAux.Position : state.Graph.GetNode(enemyCampId).Position
                    };
                }
                if (targetSq != null)
                {
                    ApplySquadAttackOnSquad(sq, targetSq, useSkill, ownSyn, foeSyn, qunBonus, supplyPenalty, charge);
                }
                else if (targetConvoy != null)
                {
                    float dmg = sq.Profile.AttackDamage * (useSkill ? sq.Profile.SkillDamageMultiplier : 1f) * supplyPenalty;
                    if (HasTalent(sq, "zhang_liao") && sq.DrillTalent.Trigger(state.MatchTime)) dmg *= 2;
                    targetConvoy.Health = Math.Max(0f, targetConvoy.Health - dmg);
                    sq.DamageDealt += dmg;
                    if (targetConvoy.Health <= 0f && targetConvoy.Alive)
                    {
                        targetConvoy.Alive = false;
                        HandleConvoyRaided(sq.Side, foe, targetConvoy.Position);
                    }
                }
                else if (targetAux != null)
                {
                    float dmg = sq.Profile.AttackDamage * supplyPenalty;
                    if (drillMarches != null && targetAux.Definition != null && targetAux.Definition.Kind == "siege")
                    {
                        dmg *= 1.25f;
                        // 须实际打到冲车。弓手、隔路部队、遭夹击的部队不能封路。
                        if (!sq.Flanked && sq.CurrentNodeId != PvpCampaignMapGraph.CampNodeId(sq.Side) &&
                            (sq.Profile.Class == SquadClass.Vanguard || sq.Profile.Class == SquadClass.Cavalry) &&
                            OnRamRoad(sq, targetAux))
                        {
                            // 重盾正面列阵能堵路，追击和骑兵穿插只能短暂打乱车组。
                            bool hold = sq.Profile.Class == SquadClass.Vanguard && InFrontOfRam(sq, targetAux);
                            float delay = hold ? interval + FixedStep : interval * .5f;
                            targetAux.DrillBlockedUntil = Math.Max(targetAux.DrillBlockedUntil, state.MatchTime + delay);
                        }
                    }
                    targetAux.Health = Math.Max(0f, targetAux.Health - dmg);
                    sq.DamageDealt += dmg;
                    if (targetAux.Health <= 0f)
                    {
                        targetAux.Alive = false;
                        if (targetAux.Definition != null && targetAux.Definition.Kind == "decoy")
                        {
                            state.StepEvents.Add(new CampaignEventDto
                            {
                                Kind = "decoy_exposed",
                                Side = sq.Side,
                                HeroId = sq.Profile.HeroId,
                                Text = (sq.Side == CampaignSide.West ? "西军" : "东军") + "击散敌方疑兵虚旗！",
                                Position = targetAux.Position,
                                OccurredAt = state.MatchTime
                            });
                        }
                    }
                }
                else if (canHitCamp)
                {
                    float siegeMult = 1f + ownSyn.GetDuelAndSiegeBonus(sq.Profile.Faction) + qunBonus;
                    float dmg = sq.Profile.AttackDamage * (useSkill ? sq.Profile.SkillDamageMultiplier : 1f) * siegeMult * supplyPenalty * (drillMarches == null ? .05f : PvpBowangDrill.CampScale);
                    if (HasTalent(sq, "zhang_liao") && sq.DrillTalent.Trigger(state.MatchTime)) dmg *= 2;
                    sq.DamageDealt += dmg;
                    ApplyCampDamage(foe, dmg);
                }
            }
        }

        private void ApplySquadAttackOnSquad(
            CampaignSquadRuntime atk,
            CampaignSquadRuntime def,
            bool useSkill,
            FactionSynergySnapshot ownSyn,
            FactionSynergySnapshot foeSyn,
            float qunBonus,
            float supplyPenalty, float charge)
        {
            float baseDmg = atk.Profile.AttackDamage;
            float moraleHit = useSkill ? atk.Profile.SkillMoraleDamage : 2.2f;

            if (useSkill)
            {
                baseDmg *= atk.Profile.SkillDamageMultiplier * (1f + ownSyn.GetSkillAndAmbushBonus(atk.Profile.Faction));
                if (atk.Profile.IsFireSkill && state.Map.MidFireDamageMultiplier > 1f && def.Position.Y >= 380f && def.Position.Y <= 600f)
                    baseDmg *= state.Map.MidFireDamageMultiplier;
                if (atk.Profile.SkillSlowSeconds > 0f)
                    def.SlowUntil = Math.Max(def.SlowUntil, state.MatchTime + atk.Profile.SkillSlowSeconds);
                if (HasTalent(atk, "zhou_yu"))
                {
                    BurnConvoy(atk, def);
                    baseDmg *= 1.25f;
                }
                if (HasTalent(atk, "zhang_fei") && atk.InDuel && atk.DrillTalent.Trigger(state.MatchTime))
                    def.DrillStaggerPending = true;
                if (HasTalent(atk, "huang_zhong") && def.Health < def.Profile.MaxHealth * .4f)
                {
                    atk.DrillTalent.Trigger(state.MatchTime);
                    baseDmg *= 1.2f;
                }
                if (atk.Profile.AppliesVulnerable)
                    def.VulnerableUntil = Math.Max(def.VulnerableUntil, state.MatchTime + 4.0f);
            }
            else
            {
                baseDmg *= (1f + ownSyn.GetBasicBonus(atk.Profile.Faction));
            }

            // 正式会战保持原冲锋，演练使用与出手演出相同的地形判定。
            if (charge > 0)
            {
                atk.ChargeReadyAt = state.MatchTime + 10.0f;
                baseDmg *= 1f + charge;
                moraleHit += charge < .45f ? 8f : 14f;
            }

            if (atk.Flanked && HasTalent(atk, "lv_bu")) baseDmg *= 1.15f;
            if (atk.InDuel) baseDmg *= (1f + ownSyn.GetDuelAndSiegeBonus(atk.Profile.Faction));
            baseDmg *= (1f + qunBonus) * supplyPenalty;

            bool defGarrisoned = def.State != SquadState.Retreating &&
                                 def.State != SquadState.InCamp &&
                                 def.State != SquadState.Recovering &&
                                 IsAtOwnOutpost(def);
            baseDmg *= PvpCampaignHeroCatalog.GetClassCounterMultiplier(atk.Profile.Class, def.Profile.Class, defGarrisoned);
            if (defGarrisoned && def.Profile.Class != SquadClass.Vanguard)
            {
                CampaignOutpostStateDto st = GetOwnedOutpostAt(def);
                if (st != null)
                    baseDmg *= st.Level >= 2 ? 0.78f : 0.85f;
            }

            // 群雄 2/4 孤军守方减伤（+10% / +20%）
            if (def.Profile.Faction == "qun")
            {
                float defQunSolo = foeSyn.GetQunSoloBonus(IsSquadIsolated(def));
                if (defQunSolo > 0f) baseDmg *= Math.Max(0.5f, 1f - defQunSolo);
            }

            if (def.VulnerableUntil > state.MatchTime) baseDmg *= 1.18f;
            if (def.Flanked) baseDmg *= (1f + bal.FlankedDamageBonus);
            if (drillMarches == null && def.OutOfSupply && def.OutOfSupplyElapsed >= 12f && def.Morale < 30f)
                baseDmg *= 1.35f;

            // 记录受击方位以判定腹背受敌夹击
            RecordAttackerPosition(def, atk.RuntimeId, atk.Position);

            // 演练先缩放主伤害和士气，群攻按缩放后的数值结算，防止溅射高过主目标。
            if (drillMarches != null)
            {
                baseDmg *= PvpBowangDrill.DamageScale;
                moraleHit *= PvpBowangDrill.MoraleScale;
                // 谋士远攻压制密集阵形，断粮削弱部队。只看战场状态，不识别阵容。
                if (atk.Profile.Class == SquadClass.Strategist) baseDmg *= 1.4f;
                if (atk.InDuel && def.Profile.Class == SquadClass.Cavalry && HasShieldLine(atk)) baseDmg *= 1.4f;
                if (IsMeleeClass(atk.Profile.Class) && HasShieldLine(def))
                {
                    baseDmg *= PvpBowangDrill.GuardScale;
                    moraleHit *= PvpBowangDrill.GuardScale;
                }
            }

            // 谋士群体战法溅射
            if (useSkill && atk.Profile.Class == SquadClass.Strategist && atk.Profile.SkillRadius > 100f)
            {
                for (int j = 0; j < state.Squads.Count; j++)
                {
                    CampaignSquadRuntime splash = state.Squads[j];
                    if (splash == null || splash.Side != def.Side || splash.RuntimeId == def.RuntimeId) continue;
                    if (splash.State == SquadState.InCamp || splash.State == SquadState.Recovering || splash.State == SquadState.AmbushHidden) continue;
                    if (Point2.Distance(splash.Position, def.Position) <= atk.Profile.SkillRadius)
                    {
                        float sd = baseDmg * 0.55f;
                        if (drillMarches != null) sd *= PvpBowangDrill.SupplyExposure(splash);
                        splash.Health = Math.Max(0f, splash.Health - sd);
                        splash.Morale = Math.Max(0f, splash.Morale - moraleHit * 0.6f * foeSyn.GetMoraleLossScale(splash.Profile.Faction));
                        atk.DamageDealt += sd;
                    }
                }
            }

            // 兵团交战节奏系数：使 1v1 交锋持续 ~38~48s、整局自然收束于 8～12 分钟
            if (drillMarches == null)
            {
                baseDmg *= 0.27f;
                moraleHit *= 0.42f;
            }

            // 易伤只对实际断粮的受击者生效，不把主目标的断粮状态传给邻队。
            if (drillMarches != null) baseDmg *= PvpBowangDrill.SupplyExposure(def);
            float totalHit = baseDmg;
            if (drillMarches != null && useSkill) ProtectAlly(def, ref baseDmg);
            def.Health = Math.Max(0f, def.Health - baseDmg);
            def.Morale = Math.Max(0f, def.Morale - moraleHit * foeSyn.GetMoraleLossScale(def.Profile.Faction));
            atk.DamageDealt += totalHit;

            if (def.Health <= 0f || def.Morale <= 0f)
            {
                atk.RoutsCaused++;
            }
        }

        private void ResolveRoutsAndCleanup(FactionSynergySnapshot westSyn, FactionSynergySnapshot eastSyn)
        {
            // 先收集全部同帧溃败单位，再统一结算斩将扬威，确保双双同归于尽时对称公平。
            var routed = new List<CampaignSquadRuntime>();
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq == null || sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;
                if (sq.Health <= 0f || sq.Morale <= 0f) routed.Add(sq);
            }
            if (routed.Count == 0) return;

            var routedSet = new HashSet<int>();
            for (int i = 0; i < routed.Count; i++) routedSet.Add(routed[i].RuntimeId);

            for (int i = 0; i < routed.Count; i++)
            {
                CampaignSquadRuntime sq = routed[i];
                CampaignSide killerSide = PvpCampaignMapGraph.OppositeSide(sq.Side);
                CampaignSideStats killerStats = killerSide == CampaignSide.West ? state.WestStats : state.EastStats;
                killerStats.SquadRoutsCaused++;
                AddStratagemCharge(killerSide, 4.5f);

                if (sq.InDuel)
                {
                    killerStats.DuelWins++;
                    for (int a = 0; a < state.Squads.Count; a++)
                    {
                        CampaignSquadRuntime ally = state.Squads[a];
                        if (ally != null && ally.Side == killerSide && !routedSet.Contains(ally.RuntimeId) &&
                            ally.State != SquadState.InCamp && ally.State != SquadState.Recovering)
                        {
                            if (HasTalent(ally, "guan_yu") && ally.RuntimeId == sq.DuelTargetId &&
                                ally.InDuel && ally.DuelTargetId == sq.RuntimeId)
                            {
                                ally.DrillTalent.Trigger(state.MatchTime);
                                ally.Health = Math.Min(ally.Profile.MaxHealth, ally.Health + ally.Profile.MaxHealth * .12f);
                                ally.SkillCooldown = 0;
                            }
                            ally.Morale = Math.Min(100f, ally.Morale + 20f);
                            ally.DuelBannerUntil = Math.Max(ally.DuelBannerUntil, state.MatchTime + 6.0f);
                        }
                    }
                    state.StepEvents.Add(new CampaignEventDto
                    {
                        Kind = "duel_win",
                        Side = killerSide,
                        HeroId = sq.Profile.HeroId,
                        Text = "阵前斩退 " + sq.Profile.Name + "！全军扬威！",
                        Position = sq.Position,
                        OccurredAt = state.MatchTime
                    });
                }

                AddMomentum(sq.Side, -bal.SquadRoutMomentumLoss);
                state.StepEvents.Add(new CampaignEventDto
                {
                    Kind = "squad_routed",
                    Side = sq.Side,
                    HeroId = sq.Profile.HeroId,
                    Text = sq.Profile.Name + " 败退回营（军心 -" + (int)bal.SquadRoutMomentumLoss + "）",
                    Position = sq.Position,
                    Amount = bal.SquadRoutMomentumLoss,
                    OccurredAt = state.MatchTime
                });
            }

            for (int i = 0; i < routed.Count; i++)
            {
                CampaignSquadRuntime sq = routed[i];
                sq.State = SquadState.Recovering;
                sq.RecoveryRemaining = bal.SquadRecoverySeconds;
                sq.InDuel = false;
                sq.DuelTargetId = 0;
                sq.Flanked = false;
                sq.FlankAmbushUntil = 0f;
                sq.AmbushSpotId = "";
                sq.CurrentEdgeId = "";
                sq.CurrentNodeId = PvpCampaignMapGraph.CampNodeId(sq.Side);
                sq.Position = state.Graph.GetNode(sq.CurrentNodeId).Position;
                sq.PlannedNodePath.Clear();
            }
        }

        private void UpdateOutpostCapturesAndTowers(float dt)
        {
            bool anyFlip = false;
            for (int i = 0; i < state.Map.Nodes.Count; i++)
            {
                CampaignNodeDef node = state.Map.Nodes[i];
                if (node == null || node.IsCamp) continue;
                CampaignOutpostStateDto st;
                if (!state.Outposts.TryGetValue(node.Id, out st)) continue;

                int westUnits = 0;
                int eastUnits = 0;
                CampaignSquadRuntime strategist = null;
                for (int s = 0; s < state.Squads.Count; s++)
                {
                    CampaignSquadRuntime sq = state.Squads[s];
                    if (!Participates(sq, node)) continue;
                    if (sq.Side == CampaignSide.West) westUnits++;
                    else if (sq.Side == CampaignSide.East) eastUnits++;
                    if (HasTalent(sq, "zhuge_liang")) strategist = sq;
                }
                if (strategist != null && st.Owner != strategist.Side && westUnits + eastUnits == 1)
                {
                    if (strategist.Side == CampaignSide.West) westUnits++;
                    else eastUnits++;
                    if (strategist.DrillTalent.Count == 0 || state.MatchTime - strategist.DrillTalent.LastAt > 5)
                        strategist.DrillTalent.Trigger(state.MatchTime);
                }

                st.UnderContest = westUnits > 0 && eastUnits > 0;
                if (!st.UnderContest)
                {
                    if (westUnits > 0 && st.Owner != CampaignSide.West)
                    {
                        float rate = westUnits >= 2 ? 28f : 16f;
                        st.CaptureProgress = Math.Max(-100f, st.CaptureProgress - rate * dt);
                        if (st.CaptureProgress <= -100f)
                        {
                            OnOutpostCaptured(node, st, CampaignSide.West);
                            anyFlip = true;
                        }
                    }
                    else if (eastUnits > 0 && st.Owner != CampaignSide.East)
                    {
                        float rate = eastUnits >= 2 ? 28f : 16f;
                        st.CaptureProgress = Math.Min(100f, st.CaptureProgress + rate * dt);
                        if (st.CaptureProgress >= 100f)
                        {
                            OnOutpostCaptured(node, st, CampaignSide.East);
                            anyFlip = true;
                        }
                    }
                }

                // Lv2 据点守备矢塔
                if (st.Owner != CampaignSide.Neutral && st.Level >= 2 && st.SupplyConnected && node.Lv2TowerDps > 0f)
                {
                    CampaignSide foe = PvpCampaignMapGraph.OppositeSide(st.Owner);
                    CampaignSquadRuntime target = null;
                    float bestD = 220f;
                    for (int s = 0; s < state.Squads.Count; s++)
                    {
                        CampaignSquadRuntime sq = state.Squads[s];
                        if (sq == null || sq.Side != foe || sq.State == SquadState.InCamp ||
                            sq.State == SquadState.Recovering || sq.State == SquadState.AmbushHidden) continue;
                        float d = Point2.Distance(sq.Position, node.Position);
                        if (d <= bestD)
                        {
                            bestD = d;
                            target = sq;
                        }
                    }
                    if (target != null)
                        target.Health = Math.Max(0f, target.Health - node.Lv2TowerDps * dt);
                }
            }

            if (anyFlip)
            {
                RefreshSupplyNetworks(true);
                RefreshFoodIncomeRates();
            }

            // 双方大营门前自带守营箭阵（防止单名残血将无脑偷家秒营）
            ApplyCampDefenseArrowVolley(CampaignSide.West, dt);
            ApplyCampDefenseArrowVolley(CampaignSide.East, dt);
        }

        internal const float CampArrowDps = 40f;

        private void ApplyCampDefenseArrowVolley(CampaignSide campSide, float dt)
        {
            CampaignSide foe = PvpCampaignMapGraph.OppositeSide(campSide);
            string campId = PvpCampaignMapGraph.CampNodeId(campSide);
            const float campDefRange = 145f;
            const float campDefDps = CampArrowDps;

            CampaignAuxRuntime targetSiege = null;
            for (int a = 0; a < state.AuxUnits.Count; a++)
            {
                CampaignAuxRuntime aux = state.AuxUnits[a];
                if (aux == null || !aux.Alive || aux.Side != foe || aux.Definition == null || aux.Definition.Kind != "siege") continue;
                if (GetLogicalDistanceToNode(aux.Position, aux.CurrentNodeId, aux.CurrentEdgeId, aux.EdgeFromNodeId, aux.EdgeProgress, campId) <= campDefRange)
                {
                    targetSiege = aux;
                    break;
                }
            }
            if (targetSiege != null)
            {
                targetSiege.Health = Math.Max(0f, targetSiege.Health - campDefDps * dt);
                if (targetSiege.Health <= 0f) targetSiege.Alive = false;
                return;
            }

            CampaignSquadRuntime nearest = null;
            float bestD = campDefRange;
            for (int s = 0; s < state.Squads.Count; s++)
            {
                CampaignSquadRuntime sq = state.Squads[s];
                if (sq == null || sq.Side != foe || sq.State == SquadState.InCamp ||
                    sq.State == SquadState.Recovering || sq.State == SquadState.AmbushHidden) continue;
                float d = GetLogicalDistanceToNode(sq.Position, sq.CurrentNodeId, sq.CurrentEdgeId, sq.EdgeFromNodeId, sq.EdgeProgress, campId);
                if (d <= bestD)
                {
                    bestD = d;
                    nearest = sq;
                }
            }
            if (nearest != null)
                nearest.Health = Math.Max(0f, nearest.Health - campDefDps * dt);
        }

        private void OnOutpostCaptured(CampaignNodeDef node, CampaignOutpostStateDto st, CampaignSide newOwner)
        {
            CampaignSide prevOwner = st.Owner;
            st.Owner = newOwner;
            st.Level = 1;
            AddStratagemCharge(newOwner, 6f);
            if (drillMarches != null) TalentOnCapture(node, newOwner);

            // 占领敌方前哨要隘扣失守方 -35 军心
            if (prevOwner != CampaignSide.Neutral && (node.Id == "pass_west_mid" || node.Id == "pass_east_mid"))
            {
                AddMomentum(prevOwner, -bal.OutpostFlipMomentumLoss);
            }

            state.StepEvents.Add(new CampaignEventDto
            {
                Kind = "outpost_captured",
                Side = newOwner,
                Text = (newOwner == CampaignSide.West ? "西军" : "东军") + "夺下" + node.Name + "！",
                Position = node.Position,
                OccurredAt = state.MatchTime
            });
        }

        private void HandleConvoyRaided(CampaignSide raider, CampaignSide victim, Point2 pos)
        {
            if (raider == CampaignSide.West) state.WestFood += bal.ConvoyRaidFood;
            else state.EastFood += bal.ConvoyRaidFood;
            AddStratagemCharge(raider, 6f);
            AddMomentum(victim, -bal.ConvoyRaidMomentumLoss);
            CampaignSideStats rStats = raider == CampaignSide.West ? state.WestStats : state.EastStats;
            rStats.ConvoysRaided++;

            state.StepEvents.Add(new CampaignEventDto
            {
                Kind = "convoy_raided",
                Side = raider,
                Text = "粮车遭劫！军心 -" + (int)bal.ConvoyRaidMomentumLoss,
                Position = pos,
                Amount = bal.ConvoyRaidFood,
                OccurredAt = state.MatchTime
            });
        }

        private void UpdateMomentumAndCheckVictory(float dt)
        {
            float actMult = state.Act == CampaignAct.Act3Showdown ? 1.80f : (state.Act == CampaignAct.Act2Standoff ? 1.25f : 1.0f);
            if (drillMarches != null && state.Act == CampaignAct.Act3Showdown) actMult *= 1.25f;
            int westHeld = 0;
            int eastHeld = 0;
            foreach (KeyValuePair<string, CampaignOutpostStateDto> kv in state.Outposts)
            {
                if (kv.Value.Owner == CampaignSide.West) westHeld++;
                else if (kv.Value.Owner == CampaignSide.East) eastHeld++;
            }

            float eastDrain = GetOutpostDrain(westHeld) * actMult * dt;
            float westDrain = GetOutpostDrain(eastHeld) * actMult * dt;
            if (eastDrain > 0f) AddMomentum(CampaignSide.East, -eastDrain);
            if (westDrain > 0f) AddMomentum(CampaignSide.West, -westDrain);

            bool westDead = state.WestCampHealth <= 0f || state.WestMomentum <= 0f;
            bool eastDead = state.EastCampHealth <= 0f || state.EastMomentum <= 0f;
            if (westDead && eastDead)
            {
                FinishMatch(PvpMatchWinner.Draw, "双方力战同归于尽，势均力敌平局", westHeld, eastHeld);
            }
            else if (westDead)
            {
                string reason = state.WestCampHealth <= 0f ? "东军攻破西军大营" : "西军全军军心溃散";
                FinishMatch(PvpMatchWinner.Client, reason, westHeld, eastHeld);
            }
            else if (eastDead)
            {
                string reason = state.EastCampHealth <= 0f ? "西军攻破东军大营" : "东军全军军心溃散";
                FinishMatch(PvpMatchWinner.Host, reason, westHeld, eastHeld);
            }
            else if (state.MatchTime >= bal.MaxMatchSeconds)
            {
                PvpMatchWinner w = PvpMatchWinner.Draw;
                string reason = "天时已尽，势均力敌平局";
                if (Math.Abs(state.WestMomentum - state.EastMomentum) > 0.5f)
                {
                    w = state.WestMomentum > state.EastMomentum ? PvpMatchWinner.Host : PvpMatchWinner.Client;
                    reason = "天时已尽，按军心裁决";
                }
                else if (Math.Abs(state.WestCampHealth - state.EastCampHealth) > 0.5f)
                {
                    w = state.WestCampHealth > state.EastCampHealth ? PvpMatchWinner.Host : PvpMatchWinner.Client;
                    reason = "天时已尽，按营防裁决";
                }
                else if (westHeld != eastHeld)
                {
                    w = westHeld > eastHeld ? PvpMatchWinner.Host : PvpMatchWinner.Client;
                    reason = "天时已尽，按要隘数裁决";
                }
                else if (state.WestStats.SquadRoutsCaused != state.EastStats.SquadRoutsCaused)
                {
                    w = state.WestStats.SquadRoutsCaused > state.EastStats.SquadRoutsCaused ? PvpMatchWinner.Host : PvpMatchWinner.Client;
                    reason = "天时已尽，按斩退敌将数裁决";
                }
                FinishMatch(w, reason, westHeld, eastHeld);
            }
        }

        private void FinishMatch(PvpMatchWinner winner, string reason, int westHeld, int eastHeld)
        {
            if (state.Phase == CampaignPhase.MatchResult) return;
            state.Phase = CampaignPhase.MatchResult;

            FinalizeSideStats(state.WestStats, CampaignSide.West, state.WestCampHealth, state.WestMomentum, westHeld);
            FinalizeSideStats(state.EastStats, CampaignSide.East, state.EastCampHealth, state.EastMomentum, eastHeld);

            state.Result = new CampaignMatchResult
            {
                MatchId = matchId,
                MapId = state.Map.Id,
                Winner = winner,
                Reason = reason,
                DurationSeconds = state.MatchTime,
                WestStats = state.WestStats,
                EastStats = state.EastStats
            };
        }

        private void FinalizeSideStats(CampaignSideStats stats, CampaignSide side, float campHp, float momentum, int held)
        {
            stats.RemainingCampHealth = campHp;
            stats.RemainingMomentum = momentum;
            stats.OutpostsHeld = held;
            float bestDmg = -1f;
            string bestHero = "";
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq == null || sq.Side != side) continue;
                if (sq.DamageDealt > bestDmg)
                {
                    bestDmg = sq.DamageDealt;
                    bestHero = sq.Profile.HeroId;
                }
            }
            stats.MvpHeroId = bestHero;
            stats.MvpHeroDamage = Math.Max(0f, bestDmg);
        }

        private void ApplyCampDamage(CampaignSide campSide, float rawDamage)
        {
            float act3Vuln = 1.0f;
            if (state.Act == CampaignAct.Act3Showdown)
            {
                float span = Math.Max(1f, bal.MaxMatchSeconds - bal.Act3StartSeconds);
                float t = Math.Min(1f, (state.MatchTime - bal.Act3StartSeconds) / span);
                act3Vuln = 1.0f + 1.8f * t;
            }
            float dmg = rawDamage * act3Vuln;
            if (campSide == CampaignSide.West)
                state.WestCampHealth = Math.Max(0f, state.WestCampHealth - dmg);
            else
                state.EastCampHealth = Math.Max(0f, state.EastCampHealth - dmg);
        }

        private void AddMomentum(CampaignSide side, float delta)
        {
            if (side == CampaignSide.West)
                state.WestMomentum = Math.Max(0f, Math.Min(bal.MaxMomentum, state.WestMomentum + delta));
            else if (side == CampaignSide.East)
                state.EastMomentum = Math.Max(0f, Math.Min(bal.MaxMomentum, state.EastMomentum + delta));
        }

        private void AddStratagemCharge(CampaignSide side, float amount)
        {
            if (side == CampaignSide.West)
                state.WestStratagemCharge = Math.Min(bal.StratagemMaxCharge, state.WestStratagemCharge + amount);
            else if (side == CampaignSide.East)
                state.EastStratagemCharge = Math.Min(bal.StratagemMaxCharge, state.EastStratagemCharge + amount);
        }

        // 只在单人演练中复用真实寻路。副本只含己方行军数据，不改变正式命令、资源或快照。
        public PvpCommandResult PreviewDrillOrder(CampaignCommand cmd, out CampaignSquadRuntime plan)
        {
            plan = null;
            if (state.Map.Theme != PvpBowangDrill.Theme || cmd == null) return PvpCommandResult.Fail("未进入演练");
            CampaignSquadRuntime sq = FindSquad(cmd.Side, cmd.HeroId);
            if (sq == null || sq.State == SquadState.Recovering) return PvpCommandResult.Fail("当前无法调遣");
            bool inCamp = sq.State == SquadState.InCamp;
            plan = new CampaignSquadRuntime
            {
                RuntimeId = sq.RuntimeId, Side = sq.Side, Profile = sq.Profile, HasDeployedBefore = sq.HasDeployedBefore,
                CurrentNodeId = inCamp ? PvpCampaignMapGraph.CampNodeId(sq.Side) : sq.CurrentNodeId,
                CurrentEdgeId = inCamp ? "" : sq.CurrentEdgeId, EdgeFromNodeId = sq.EdgeFromNodeId,
                EdgeProgress = sq.EdgeProgress, Position = sq.Position
            };
            if (!string.IsNullOrEmpty(cmd.TargetAmbushId)) return AssignAmbushOrder(plan, cmd.TargetAmbushId);
            if (state.Graph.GetNode(cmd.TargetNodeId) == null) return PvpCommandResult.Fail("请选择据点");
            AssignMoveOrder(plan, cmd.TargetNodeId, cmd.OrderKind);
            return PvpCommandResult.Success();
        }

        // 远途伏点需计入从入口到伏位的最后半段。正式对局保留原选路，避免改变旧版本联机行为。
        private float DrillApproach(CampaignEdgeDef edge, CampaignAmbushSpotDef spot, bool fromA)
        {
            if (state.Map.Theme != PvpBowangDrill.Theme) return 0f;
            return edge.TravelLength * (fromA ? spot.EdgeT : 1f - spot.EdgeT);
        }

        private PvpCommandResult AssignAmbushOrder(CampaignSquadRuntime sq, string ambushSpotId)
        {
            CampaignAmbushSpotDef spot = state.Graph.GetAmbushSpot(ambushSpotId);
            if (spot == null) return PvpCommandResult.Fail("无效伏点");
            int committed = 0;
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime other = state.Squads[i];
                if (other == null || other.Side != sq.Side || other.RuntimeId == sq.RuntimeId) continue;
                if (other.State == SquadState.AmbushHidden || other.State == SquadState.AmbushPrep ||
                    (other.OrderKind == CampaignOrderKind.SetAmbush && !string.IsNullOrEmpty(other.AmbushSpotId)))
                    committed++;
            }
            if (committed >= bal.MaxSimultaneousAmbushes)
                return PvpCommandResult.Fail("同时最多部署 " + bal.MaxSimultaneousAmbushes + " 支伏兵");

            CampaignEdgeDef spotEdge = state.Graph.GetEdge(spot.EdgeId);
            if (spotEdge == null) return PvpCommandResult.Fail("伏点未绑定合法路段");
            sq.AmbushSpotId = spot.Id;
            sq.OrderKind = CampaignOrderKind.SetAmbush;

            // 同边改令设伏：按 EdgeProgress 与 EdgeT 真实相对方向行进，禁止瞬移
            if (sq.CurrentEdgeId == spot.EdgeId)
            {
                float diff = spot.EdgeT - sq.EdgeProgress;
                if (Math.Abs(diff) <= (state.Map.Theme == PvpBowangDrill.Theme ? 0.00001f : 0.03f))
                {
                    sq.EdgeProgress = spot.EdgeT;
                    sq.Position = spot.Position;
                    sq.State = SquadState.AmbushPrep;
                    sq.AmbushPrepElapsed = 0f;
                    sq.PlannedNodePath.Clear();
                    sq.TargetNodeId = "";
                }
                else if (diff > 0f)
                {
                    sq.EdgeFromNodeId = spotEdge.NodeA;
                    sq.TargetNodeId = spotEdge.NodeB;
                    sq.PlannedNodePath = new List<string> { spotEdge.NodeA, spotEdge.NodeB };
                    sq.State = SquadState.Marching;
                }
                else
                {
                    sq.EdgeFromNodeId = spotEdge.NodeB;
                    sq.TargetNodeId = spotEdge.NodeA;
                    sq.PlannedNodePath = new List<string> { spotEdge.NodeB, spotEdge.NodeA };
                    sq.State = SquadState.Marching;
                }
                return PvpCommandResult.Success();
            }

            // 跨边途中改令设伏：从当前边两端 × 伏点边两端择最短总路程，保留当前 EdgeProgress 无缝转向
            if (!string.IsNullOrEmpty(sq.CurrentEdgeId))
            {
                CampaignEdgeDef cur = state.Graph.GetEdge(sq.CurrentEdgeId);
                if (cur != null)
                {
                    string[] exits = { cur.NodeA, cur.NodeB };
                    float[] exitRem = { cur.TravelLength * sq.EdgeProgress, cur.TravelLength * (1f - sq.EdgeProgress) };
                    string[] entries = { spotEdge.NodeA, spotEdge.NodeB };
                    string[] others = { spotEdge.NodeB, spotEdge.NodeA };

                    float bestCost = float.MaxValue;
                    string bestExit = exits[0];
                    string bestEntry = entries[0];
                    string bestOther = others[0];
                    List<string> bestPath = null;

                    for (int ei = 0; ei < 2; ei++)
                    {
                        for (int ti = 0; ti < 2; ti++)
                        {
                            List<string> p = state.Graph.FindNodePath(exits[ei], entries[ti], true, null, null);
                            if (p.Count == 0) continue;
                            float cost = exitRem[ei] + state.Graph.GetPathLength(p) + DrillApproach(spotEdge, spot, ti == 0);
                            if (cost < bestCost)
                            {
                                bestCost = cost;
                                bestExit = exits[ei];
                                bestEntry = entries[ti];
                                bestOther = others[ti];
                                bestPath = p;
                            }
                        }
                    }

                    if (bestPath != null)
                    {
                        string oppEnd = state.Graph.GetOtherNode(cur, bestExit);
                        sq.EdgeFromNodeId = oppEnd;
                        var fullPath = new List<string> { oppEnd };
                        for (int pIdx = 0; pIdx < bestPath.Count; pIdx++) fullPath.Add(bestPath[pIdx]);
                        if (fullPath[fullPath.Count - 1] != bestOther) fullPath.Add(bestOther);
                        sq.PlannedNodePath = fullPath;
                        sq.TargetNodeId = bestEntry;
                        sq.State = SquadState.Marching;
                        return PvpCommandResult.Success();
                    }
                }
            }

            string startNode = !string.IsNullOrEmpty(sq.CurrentNodeId) ? sq.CurrentNodeId : sq.EdgeFromNodeId;
            if (string.IsNullOrEmpty(startNode)) startNode = PvpCampaignMapGraph.CampNodeId(sq.Side);
            List<string> pA = state.Graph.FindNodePath(startNode, spotEdge.NodeA, true, null, null);
            List<string> pB = state.Graph.FindNodePath(startNode, spotEdge.NodeB, true, null, null);
            bool useA = pA.Count > 0 && (pB.Count == 0 || state.Graph.GetPathLength(pA) + DrillApproach(spotEdge, spot, true) <=
                state.Graph.GetPathLength(pB) + DrillApproach(spotEdge, spot, false));
            string targetEnd = useA ? spotEdge.NodeA : spotEdge.NodeB;
            string otherEnd = useA ? spotEdge.NodeB : spotEdge.NodeA;
            List<string> chosen = useA ? pA : pB;
            if (chosen.Count == 0) chosen.Add(startNode);
            if (chosen[chosen.Count - 1] != otherEnd) chosen.Add(otherEnd);
            sq.PlannedNodePath = chosen;
            sq.TargetNodeId = targetEnd;
            sq.State = SquadState.Marching;
            return PvpCommandResult.Success();
        }

        private void AssignMoveOrder(CampaignSquadRuntime sq, string targetNodeId, CampaignOrderKind order)
        {
            sq.OrderKind = order;
            sq.TargetNodeId = targetNodeId;
            string startNode = !string.IsNullOrEmpty(sq.CurrentNodeId) ? sq.CurrentNodeId : sq.EdgeFromNodeId;
            if (string.IsNullOrEmpty(startNode)) startNode = PvpCampaignMapGraph.CampNodeId(sq.Side);

            if (!string.IsNullOrEmpty(sq.CurrentEdgeId))
            {
                CampaignEdgeDef cur = state.Graph.GetEdge(sq.CurrentEdgeId);
                if (cur != null)
                {
                    if (cur.NodeA == targetNodeId || cur.NodeB == targetNodeId)
                    {
                        sq.EdgeFromNodeId = state.Graph.GetOtherNode(cur, targetNodeId);
                        sq.PlannedNodePath = new List<string> { sq.EdgeFromNodeId, targetNodeId };
                        sq.State = order == CampaignOrderKind.Retreat ? SquadState.Retreating : SquadState.Marching;
                        return;
                    }
                    // 从当前边两端择短继续
                    List<string> pA = state.Graph.FindNodePath(cur.NodeA, targetNodeId, true, null, null);
                    List<string> pB = state.Graph.FindNodePath(cur.NodeB, targetNodeId, true, null, null);
                    float distA = state.Graph.GetPathLength(pA) + cur.TravelLength * sq.EdgeProgress;
                    float distB = state.Graph.GetPathLength(pB) + cur.TravelLength * (1f - sq.EdgeProgress);
                    if (distA <= distB)
                    {
                        sq.EdgeFromNodeId = cur.NodeB;
                        sq.PlannedNodePath = pA;
                    }
                    else
                    {
                        sq.EdgeFromNodeId = cur.NodeA;
                        sq.PlannedNodePath = pB;
                    }
                    sq.State = order == CampaignOrderKind.Retreat ? SquadState.Retreating : SquadState.Marching;
                    return;
                }
            }

            List<string> path = state.Graph.FindNodePath(startNode, targetNodeId, true, null, null);
            sq.PlannedNodePath = path;
            if (path.Count >= 2)
            {
                CampaignEdgeDef first = state.Graph.FindEdgeBetween(path[0], path[1]);
                if (first != null)
                {
                    sq.CurrentEdgeId = first.Id;
                    sq.EdgeFromNodeId = path[0];
                    sq.EdgeProgress = first.NodeA == path[0] ? 0f : 1f;
                    sq.CurrentNodeId = "";
                }
                sq.State = order == CampaignOrderKind.Retreat ? SquadState.Retreating : SquadState.Marching;
            }
            else
            {
                sq.State = SquadState.Garrisoned;
            }
        }

        private bool IsSquadSupplied(CampaignSquadRuntime sq)
        {
            HashSet<string> conn = sq.Side == CampaignSide.West ? state.WestConnectedNodes : state.EastConnectedNodes;
            if (!string.IsNullOrEmpty(sq.CurrentNodeId) && conn.Contains(sq.CurrentNodeId)) return true;
            if (!string.IsNullOrEmpty(sq.CurrentEdgeId))
            {
                CampaignEdgeDef edge = state.Graph.GetEdge(sq.CurrentEdgeId);
                if (edge == null) return false;
                CampaignSide foe = PvpCampaignMapGraph.OppositeSide(sq.Side);

                // 按方向独立判定粮道：正面接战时只要背后回连大营方向未被敌军或火带截断，即仍属补给畅通。
                if (conn.Contains(edge.NodeA) && !IsEdgeSegmentBlockedForSupply(edge, foe, 0f, sq.EdgeProgress, true))
                    return true;
                if (conn.Contains(edge.NodeB) && !IsEdgeSegmentBlockedForSupply(edge, foe, sq.EdgeProgress, 1f, false))
                    return true;
            }
            return false;
        }

        private bool IsEdgeSegmentBlockedForSupply(CampaignEdgeDef edge, CampaignSide foe, float tMin, float tMax, bool checkBelowMax)
        {
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime other = state.Squads[i];
                if (other == null || other.Side != foe || other.CurrentEdgeId != edge.Id) continue;
                if (other.State == SquadState.InCamp || other.State == SquadState.Recovering ||
                    other.State == SquadState.AmbushHidden || other.State == SquadState.Retreating) continue;
                if (checkBelowMax)
                {
                    if (other.EdgeProgress < tMax - 0.005f) return true;
                }
                else
                {
                    if (other.EdgeProgress > tMin + 0.005f) return true;
                }
            }
            return IsFireBlockingEdgeInterval(edge, tMin, tMax);
        }

        private bool IsFireBlockingEdgeInterval(CampaignEdgeDef edge, float tMin, float tMax)
        {
            if (state.Zones == null || state.Zones.Count == 0) return false;
            float lo = Math.Max(0f, Math.Min(tMin, tMax));
            float hi = Math.Min(1f, Math.Max(tMin, tMax));
            for (int zIdx = 0; zIdx < state.Zones.Count; zIdx++)
            {
                CampaignZoneRuntime z = state.Zones[zIdx];
                if (z == null || z.RemainingSeconds <= 0f || z.Definition == null || !z.Definition.BlocksSupplyAndRoad) continue;
                for (int s = 0; s <= 4; s++)
                {
                    float t = lo + (hi - lo) * (s * 0.25f);
                    Point2 p = state.Graph.SampleEdgePosition(edge, t);
                    if (Point2.Distance(p, z.Center) <= z.Radius) return true;
                }
            }
            return false;
        }

        private bool IsPointInFireBlockZone(Point2 pos)
        {
            if (state.Zones == null || state.Zones.Count == 0) return false;
            for (int i = 0; i < state.Zones.Count; i++)
            {
                CampaignZoneRuntime z = state.Zones[i];
                if (z == null || z.RemainingSeconds <= 0f || z.Definition == null || !z.Definition.BlocksSupplyAndRoad) continue;
                if (Point2.Distance(pos, z.Center) <= z.Radius) return true;
            }
            return false;
        }

        private bool HasOpposingFlankAngles(CampaignSquadRuntime sq)
        {
            if (state.MatchTime - sq.AttackedAtA > 2.2f || state.MatchTime - sq.AttackedAtB > 2.2f) return false;
            float ax = sq.AttackerPosA.X - sq.Position.X;
            float ay = sq.AttackerPosA.Y - sq.Position.Y;
            float bx = sq.AttackerPosB.X - sq.Position.X;
            float by = sq.AttackerPosB.Y - sq.Position.Y;
            float la = (float)Math.Sqrt(ax * ax + ay * ay);
            float lb = (float)Math.Sqrt(bx * bx + by * by);
            if (la < 0.001f || lb < 0.001f) return false;
            float dot = (ax * bx + ay * by) / (la * lb);
            return dot < -0.25f;
        }

        private void RecordAttackerPosition(CampaignSquadRuntime def, int attackerId, Point2 pos)
        {
            if (def.AttackerSlotA == attackerId || state.MatchTime - def.AttackedAtA > 2.2f)
            {
                def.AttackerSlotA = attackerId;
                def.AttackerPosA = pos;
                def.AttackedAtA = state.MatchTime;
            }
            else
            {
                def.AttackerSlotB = attackerId;
                def.AttackerPosB = pos;
                def.AttackedAtB = state.MatchTime;
            }
        }

        private CampaignOutpostStateDto GetOwnedOutpostAt(CampaignSquadRuntime sq)
        {
            if (sq == null) return null;
            CampaignOutpostStateDto st;
            if (!string.IsNullOrEmpty(sq.CurrentNodeId) && state.Outposts.TryGetValue(sq.CurrentNodeId, out st) && st.Owner == sq.Side)
                return st;
            foreach (KeyValuePair<string, CampaignOutpostStateDto> kv in state.Outposts)
            {
                if (kv.Value == null || kv.Value.Owner != sq.Side) continue;
                if (GetLogicalDistanceToNode(sq.Position, sq.CurrentNodeId, sq.CurrentEdgeId, sq.EdgeFromNodeId, sq.EdgeProgress, kv.Key) <= 85f)
                    return kv.Value;
            }
            return null;
        }

        private bool IsAtOwnOutpost(CampaignSquadRuntime sq)
        {
            return GetOwnedOutpostAt(sq) != null;
        }

        private bool IsSquadIsolated(CampaignSquadRuntime sq)
        {
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime other = state.Squads[i];
                if (other == null || other.Side != sq.Side || other.RuntimeId == sq.RuntimeId) continue;
                if (other.State == SquadState.InCamp || other.State == SquadState.Recovering || other.State == SquadState.AmbushHidden) continue;
                if (Point2.Distance(other.Position, sq.Position) <= 220f) return false;
            }
            return true;
        }

        private bool HasAliveLogisticsTrait(CampaignSide side, string skill)
        {
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq != null && sq.Side == side && sq.Profile.SkillId == skill &&
                    sq.State != SquadState.InCamp && sq.State != SquadState.Recovering)
                    return true;
            }
            return false;
        }

        private bool HasEnemyInEngageRange(CampaignSquadRuntime sq)
        {
            CampaignSide foe = PvpCampaignMapGraph.OppositeSide(sq.Side);
            float range = sq.Profile.AttackRange + 15f;
            if (FindNearestEnemySquad(sq, foe, range) != null) return true;
            if (FindNearestEnemyAux(sq, foe, range) != null) return true;
            if (FindNearestEnemyConvoy(sq, foe, range) != null) return true;
            string campId = PvpCampaignMapGraph.CampNodeId(foe);
            return GetLogicalDistanceToNode(sq.Position, sq.CurrentNodeId, sq.CurrentEdgeId, sq.EdgeFromNodeId, sq.EdgeProgress, campId) <= Math.Max(140f, range * 0.75f);
        }

        private float GetLogicalDistanceToNode(Point2 pos, string curNodeId, string curEdgeId, string edgeFrom, float edgeT, string targetNodeId)
        {
            if (string.IsNullOrEmpty(targetNodeId)) return float.MaxValue;
            if (curNodeId == targetNodeId) return 0f;
            if (!string.IsNullOrEmpty(curEdgeId))
            {
                CampaignEdgeDef e = state.Graph.GetEdge(curEdgeId);
                if (e != null)
                {
                    if (e.NodeA == targetNodeId) return e.TravelLength * Math.Max(0f, edgeT);
                    if (e.NodeB == targetNodeId) return e.TravelLength * Math.Max(0f, 1f - edgeT);
                }
            }
            CampaignNodeDef node = state.Graph.GetNode(targetNodeId);
            return node != null ? Point2.Distance(pos, node.Position) : float.MaxValue;
        }

        private float GetLogicalDistanceBetweenSquads(CampaignSquadRuntime a, CampaignSquadRuntime b)
        {
            if (a == null || b == null) return float.MaxValue;
            if (!string.IsNullOrEmpty(a.CurrentNodeId) && a.CurrentNodeId == b.CurrentNodeId) return 0f;
            if (!string.IsNullOrEmpty(a.CurrentEdgeId) && a.CurrentEdgeId == b.CurrentEdgeId)
            {
                CampaignEdgeDef e = state.Graph.GetEdge(a.CurrentEdgeId);
                if (e != null) return e.TravelLength * Math.Abs(a.EdgeProgress - b.EdgeProgress);
            }
            // 相邻两条边汇聚于同一节点时，按逻辑边剩余路程之和测距，完全消除手绘底图弧度偏差。
            string nodeA = !string.IsNullOrEmpty(a.CurrentNodeId) ? a.CurrentNodeId : "";
            string nodeB = !string.IsNullOrEmpty(b.CurrentNodeId) ? b.CurrentNodeId : "";
            if (!string.IsNullOrEmpty(nodeA) && !string.IsNullOrEmpty(b.CurrentEdgeId))
            {
                float d = GetLogicalDistanceToNode(b.Position, b.CurrentNodeId, b.CurrentEdgeId, b.EdgeFromNodeId, b.EdgeProgress, nodeA);
                if (d < 9000f) return d;
            }
            if (!string.IsNullOrEmpty(nodeB) && !string.IsNullOrEmpty(a.CurrentEdgeId))
            {
                float d = GetLogicalDistanceToNode(a.Position, a.CurrentNodeId, a.CurrentEdgeId, a.EdgeFromNodeId, a.EdgeProgress, nodeB);
                if (d < 9000f) return d;
            }
            if (!string.IsNullOrEmpty(a.CurrentEdgeId) && !string.IsNullOrEmpty(b.CurrentEdgeId))
            {
                CampaignEdgeDef ea = state.Graph.GetEdge(a.CurrentEdgeId);
                CampaignEdgeDef eb = state.Graph.GetEdge(b.CurrentEdgeId);
                if (ea != null && eb != null)
                {
                    string shared = (ea.NodeA == eb.NodeA || ea.NodeA == eb.NodeB) ? ea.NodeA :
                                    ((ea.NodeB == eb.NodeA || ea.NodeB == eb.NodeB) ? ea.NodeB : "");
                    if (!string.IsNullOrEmpty(shared))
                    {
                        return GetLogicalDistanceToNode(a.Position, a.CurrentNodeId, a.CurrentEdgeId, a.EdgeFromNodeId, a.EdgeProgress, shared)
                             + GetLogicalDistanceToNode(b.Position, b.CurrentNodeId, b.CurrentEdgeId, b.EdgeFromNodeId, b.EdgeProgress, shared);
                    }
                }
            }
            return Point2.Distance(a.Position, b.Position);
        }

        private CampaignSquadRuntime FindNearestEnemySquad(CampaignSquadRuntime self, CampaignSide foe, float maxDist)
        {
            CampaignSquadRuntime best = null;
            bool snipe = HasTalent(self, "huang_zhong") && self.SkillCooldown <= 0;
            float lowest = .4f;
            float bestD = maxDist;
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime e = state.Squads[i];
                if (e == null || e.Side != foe) continue;
                if (e.Health <= 0f || e.Morale <= 0f) continue;
                if (e.State == SquadState.InCamp || e.State == SquadState.Recovering || e.State == SquadState.AmbushHidden) continue;
                if (PvpCampaignVision.IsPointCloakedByEnemyMist(self.Side, e.Position, state)) continue;
                float d = GetLogicalDistanceBetweenSquads(self, e);
                if (drillMarches != null && d <= maxDist &&
                    !BowangTerrain.ClearSight(self.Position, e.Position,
                        PvpCampaignVision.SquadVisionRange(self, state), false)) continue;
                if (snipe && d <= maxDist && e.Health < lowest * e.Profile.MaxHealth)
                {
                    lowest = e.Health / e.Profile.MaxHealth;
                    best = e;
                    bestD = -1;
                }
                else if (d <= bestD)
                {
                    bestD = d;
                    best = e;
                }
            }
            return best;
        }

        // 沿道路方向区分迎面拦截和车尾追击。
        private bool InFrontOfRam(CampaignSquadRuntime sq, CampaignAuxRuntime ram)
        {
            var road = state.Graph.GetEdge(ram.CurrentEdgeId);
            if (road == null) return false;
            if (sq.CurrentEdgeId == road.Id)
                return ram.EdgeFromNodeId == road.NodeA ? sq.EdgeProgress >= ram.EdgeProgress :
                    sq.EdgeProgress <= ram.EdgeProgress;
            return sq.CurrentNodeId == state.Graph.GetOtherNode(road, ram.EdgeFromNodeId);
        }

        private bool OnRamRoad(CampaignSquadRuntime sq, CampaignAuxRuntime ram)
        {
            var road = state.Graph.GetEdge(ram.CurrentEdgeId);
            return road != null && (sq.CurrentEdgeId == road.Id || sq.CurrentNodeId == road.NodeA ||
                sq.CurrentNodeId == road.NodeB);
        }

        private CampaignAuxRuntime FindNearestEnemyAux(CampaignSquadRuntime self, CampaignSide foe, float maxDist)
        {
            CampaignAuxRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < state.AuxUnits.Count; i++)
            {
                CampaignAuxRuntime e = state.AuxUnits[i];
                if (e == null || !e.Alive || e.Side != foe) continue;
                float d = Point2.Distance(self.Position, e.Position);
                if (drillMarches != null)
                {
                    if (e.Definition != null && e.Definition.Kind == "siege" &&
                        PvpCampaignVision.IsPointCloakedByEnemyMist(self.Side, e.Position, state)) continue;
                    float sight = PvpCampaignVision.SquadVisionRange(self, state);
                    // 营门的攻守双方共用道路距离，避免手绘山路拉长后守军够不到撞门的车。
                    if (e.Definition != null && e.Definition.Kind == "siege" &&
                        self.CurrentNodeId == PvpCampaignMapGraph.CampNodeId(self.Side) && OnRamRoad(self, e))
                    {
                        float gate = GetLogicalDistanceToNode(e.Position, e.CurrentNodeId, e.CurrentEdgeId,
                            e.EdgeFromNodeId, e.EdgeProgress, self.CurrentNodeId);
                        if (gate <= 145f)
                        {
                            d = Math.Min(gate, self.Profile.AttackRange);
                            sight = Math.Max(sight, state.Graph.GetNode(self.CurrentNodeId).VisionRadius);
                        }
                    }
                    if (d <= bestD && !BowangTerrain.ClearSight(self.Position, e.Position, sight, false)) continue;
                }
                if (d <= bestD)
                {
                    bestD = d;
                    best = e;
                }
            }
            return best;
        }

        private CampaignConvoyRuntime FindNearestEnemyConvoy(CampaignSquadRuntime self, CampaignSide foe, float maxDist)
        {
            CampaignConvoyRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < state.Convoys.Count; i++)
            {
                CampaignConvoyRuntime cv = state.Convoys[i];
                if (cv == null || !cv.Alive || cv.Side != foe) continue;
                float d = Point2.Distance(self.Position, cv.Position);
                if (drillMarches != null && d <= bestD &&
                    !BowangTerrain.ClearSight(self.Position, cv.Position, bestD, false)) continue;
                if (d <= bestD)
                {
                    bestD = d;
                    best = cv;
                }
            }
            return best;
        }

        private string FindNearestConnectedNode(CampaignSide side, Point2 pos)
        {
            HashSet<string> conn = side == CampaignSide.West ? state.WestConnectedNodes : state.EastConnectedNodes;
            string best = PvpCampaignMapGraph.CampNodeId(side);
            float bestD = float.MaxValue;
            foreach (string id in conn)
            {
                CampaignNodeDef n = state.Graph.GetNode(id);
                if (n == null) continue;
                float d = Point2.Distance(pos, n.Position);
                if (d < bestD)
                {
                    bestD = d;
                    best = id;
                }
            }
            return best;
        }

        private string FindDefaultTargetForOrder(CampaignSide side, CampaignOrderKind order)
        {
            if (order == CampaignOrderKind.RaidSupply)
                return side == CampaignSide.West ? "pass_east_mid" : "pass_west_mid";
            if (order == CampaignOrderKind.Garrison)
                return side == CampaignSide.West ? "pass_west_mid" : "pass_east_mid";
            return PvpCampaignMapGraph.CampNodeId(PvpCampaignMapGraph.OppositeSide(side));
        }

        private CampaignSquadRuntime FindSquad(CampaignSide side, string heroId)
        {
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq != null && sq.Side == side && sq.Profile.HeroId == heroId) return sq;
            }
            return null;
        }

        private List<CampaignSquadRuntime> GetSideSquads(CampaignSide side)
        {
            var list = new List<CampaignSquadRuntime>();
            for (int i = 0; i < state.Squads.Count; i++)
                if (state.Squads[i] != null && state.Squads[i].Side == side) list.Add(state.Squads[i]);
            return list;
        }

        private void RebuildSideSquads(CampaignSide side, List<string> roster)
        {
            for (int i = state.Squads.Count - 1; i >= 0; i--)
                if (state.Squads[i] != null && state.Squads[i].Side == side) state.Squads.RemoveAt(i);

            string campId = PvpCampaignMapGraph.CampNodeId(side);
            Point2 campPos = state.Graph.GetNode(campId).Position;
            for (int i = 0; i < roster.Count; i++)
            {
                HeroDefinition hd = baseDb.FindHero(roster[i]);
                if (hd == null) continue;
                CampaignHeroProfile profile = PvpCampaignHeroCatalog.BuildProfile(hd);
                state.Squads.Add(new CampaignSquadRuntime
                {
                    RuntimeId = nextRuntimeId++,
                    Side = side,
                    Profile = profile,
                    DrillTalent = drillMarches != null ? BowangTalentState.Create(profile.HeroId) : null,
                    State = SquadState.InCamp,
                    OrderKind = CampaignOrderKind.None,
                    CurrentNodeId = campId,
                    Position = campPos,
                    Health = profile.MaxHealth,
                    Morale = 100f,
                    AttackedAtA = -100f,
                    AttackedAtB = -100f
                });
            }
        }

        private List<string> NormalizeRoster(IList<string> input, List<string> fallback)
        {
            var clean = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (input != null)
            {
                for (int i = 0; i < input.Count && clean.Count < 6; i++)
                {
                    string id = input[i];
                    if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                    if (baseDb.FindHero(id) != null) clean.Add(id);
                }
            }
            if (fallback != null)
            {
                for (int i = 0; i < fallback.Count && clean.Count < 6; i++)
                {
                    string id = fallback[i];
                    if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                    if (baseDb.FindHero(id) != null) clean.Add(id);
                }
            }
            for (int i = 0; i < baseDb.Heroes.Count && clean.Count < 6; i++)
            {
                string id = baseDb.Heroes[i].Id;
                if (seen.Add(id)) clean.Add(id);
            }
            return clean;
        }

        private string NormalizeStratagemId(string id)
        {
            CampaignStratagemDef def = catalog.FindStratagem(id);
            return def != null ? def.Id : "camp_fire_chain";
        }

        private float GetAuxReadyAt(bool isWest, string kind)
        {
            if (kind == "scout") return isWest ? state.WestScoutReadyAt : state.EastScoutReadyAt;
            if (kind == "decoy") return isWest ? state.WestDecoyReadyAt : state.EastDecoyReadyAt;
            return isWest ? state.WestSiegeReadyAt : state.EastSiegeReadyAt;
        }

        private void SetAuxReadyAt(bool isWest, string kind, float readyAt)
        {
            if (kind == "scout") { if (isWest) state.WestScoutReadyAt = readyAt; else state.EastScoutReadyAt = readyAt; }
            else if (kind == "decoy") { if (isWest) state.WestDecoyReadyAt = readyAt; else state.EastDecoyReadyAt = readyAt; }
            else { if (isWest) state.WestSiegeReadyAt = readyAt; else state.EastSiegeReadyAt = readyAt; }
        }

        private void FlushStepEvents()
        {
            if (state.StepEvents.Count == 0) return;
            List<CampaignEventDto> wList = PvpCampaignVision.FilterEventsForViewer(state.StepEvents, state, CampaignSide.West, false);
            List<CampaignEventDto> eList = PvpCampaignVision.FilterEventsForViewer(state.StepEvents, state, CampaignSide.East, false);
            for (int i = 0; i < wList.Count; i++) pendingWestEvents.Add(wList[i]);
            for (int i = 0; i < eList.Count; i++) pendingEastEvents.Add(eList[i]);
            for (int i = 0; i < state.StepEvents.Count; i++) pendingFullEvents.Add(state.StepEvents[i]);
            TrimQueue(pendingWestEvents, 128);
            TrimQueue(pendingEastEvents, 128);
            TrimQueue(pendingFullEvents, 128);
        }

        private static void TrimQueue(List<CampaignEventDto> list, int maxCount)
        {
            if (list.Count > maxCount) list.RemoveRange(0, list.Count - maxCount);
        }

        private static float GetOutpostDrain(int heldCount)
        {
            if (heldCount >= 5) return 3.00f;
            if (heldCount == 4) return 1.55f;
            if (heldCount == 3) return 0.72f;
            return 0f;
        }

        private static bool IsMeleeClass(SquadClass cls)
        {
            return cls == SquadClass.Vanguard || cls == SquadClass.Cavalry || cls == SquadClass.Specialist;
        }

        private static Point2 MidPoint(Point2 a, Point2 b)
        {
            return new Point2((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);
        }

        private float NextRand01()
        {
            rngState ^= rngState << 13;
            rngState ^= rngState >> 17;
            rngState ^= rngState << 5;
            return (rngState & 0xFFFFFFu) / 16777216f;
        }
    }
}

using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 三档公平视野军师 AI（初阵曹仁 / 老练张郃 / 毒士司马懿）：严格仅读 CampaignSnapshot，绝不窥屏。
    public sealed class PvpCampaignBot
    {
        private readonly PvpCampaignCatalog catalog;
        private readonly CampaignSide side;
        private readonly PvpAiTier tier;
        private uint rng;

        private float nextThinkAt;
        private float nextScoutAt;
        private float nextDecoyAt;
        private int laneCycle;
        private int ambushCycle;
        private bool sentPrepCommands;
        private readonly Dictionary<int, float> drillAlertSince = new Dictionary<int, float>();
        private readonly Dictionary<int, float> drillHiddenSince = new Dictionary<int, float>();
        private PvpCampaignMapGraph drillGraph;

        public PvpAiTier Tier { get { return tier; } }
        public CampaignSide Side { get { return side; } }

        public PvpCampaignBot(PvpCampaignCatalog catalog, CampaignSide side, PvpAiTier tier, uint seed = 2026u)
        {
            this.catalog = catalog;
            this.side = side;
            this.tier = tier;
            rng = seed == 0u ? 2026u : seed;
            nextThinkAt = 0f;
            nextScoutAt = 12f;
            nextDecoyAt = 24f;
        }

        public void Reset()
        {
            nextThinkAt = 0f;
            nextScoutAt = 12f;
            nextDecoyAt = 24f;
            laneCycle = 0;
            ambushCycle = 0;
            sentPrepCommands = false;
            drillAlertSince.Clear();
            drillHiddenSince.Clear();
            drillGraph = null;
        }

        public List<CampaignCommand> Decide(CampaignSnapshot snap)
        {
            var cmds = new List<CampaignCommand>();
            if (snap == null || snap.Phase == CampaignPhase.Lobby || snap.Phase == CampaignPhase.MatchResult)
                return cmds;

            // 密筹阶段：出击双先锋 + 锁定开战
            if (snap.Phase == CampaignPhase.OpeningPrep)
            {
                if (!sentPrepCommands)
                {
                    sentPrepCommands = true;
                    EmitOpeningDeploys(snap, cmds);
                    cmds.Add(new CampaignCommand { Side = side, Kind = CampaignCommandKind.LockPrepReady });
                }
                return cmds;
            }

            // 演练 AI 也要确认斥候入圈后才能反应，计时只看己方快照。
            var activeMap = catalog != null ? catalog.FindMap(snap.MapId) : null;
            bool drill = activeMap != null && activeMap.Theme == PvpBowangDrill.Theme;
            if (drill)
            {
                foreach (var unit in snap.OwnSquads)
                {
                    if (unit.State != SquadState.AmbushHidden) drillHiddenSince.Remove(unit.RuntimeId);
                    else if (unit.ScoutAlertNearby || !drillHiddenSince.ContainsKey(unit.RuntimeId))
                        drillHiddenSince[unit.RuntimeId] = snap.MatchTimeSeconds;
                    if (!unit.ScoutAlertNearby || unit.State != SquadState.AmbushHidden)
                        drillAlertSince.Remove(unit.RuntimeId);
                    else if (!drillAlertSince.ContainsKey(unit.RuntimeId))
                        drillAlertSince.Add(unit.RuntimeId, snap.MatchTimeSeconds);
                }
            }
            float thinkInterval = tier == PvpAiTier.Master ? 0.8f : (tier == PvpAiTier.Standard ? 1.3f : 2.4f);
            if (snap.MatchTimeSeconds < nextThinkAt) return cmds;
            nextThinkAt = snap.MatchTimeSeconds + thinkInterval;

            CampaignSide enemy = PvpCampaignMapGraph.OppositeSide(side);
            string ownMid = side == CampaignSide.West ? "pass_west_mid" : "pass_east_mid";
            string enemyMid = side == CampaignSide.West ? "pass_east_mid" : "pass_west_mid";
            string enemyCamp = PvpCampaignMapGraph.CampNodeId(enemy);
            var orderedHeroes = new HashSet<string>(StringComparer.Ordinal);

            // 1. 反斥候先手暴起（毒士必触发，老练有概率触发）
            for (int i = 0; i < snap.OwnSquads.Count; i++)
            {
                CampaignSquadDto sq = snap.OwnSquads[i];
                if (sq.State == SquadState.AmbushHidden && sq.ScoutAlertNearby)
                {
                    if (drill && snap.MatchTimeSeconds - drillAlertSince[sq.RuntimeId] < (tier == PvpAiTier.Master ? .9f : 1.25f))
                        continue;
                    if (tier == PvpAiTier.Master || (tier == PvpAiTier.Standard && NextRand01() < 0.65f))
                    {
                        cmds.Add(new CampaignCommand
                        {
                            Side = side,
                            Kind = CampaignCommandKind.ManualAmbushStrike,
                            HeroId = sq.HeroId
                        });
                        orderedHeroes.Add(sq.HeroId);
                    }
                }
            }

            // 2. 低血鸣金保将（老练 / 毒士）
            if (tier != PvpAiTier.Novice)
            {
                float retreatThreshold = tier == PvpAiTier.Master ? 0.30f : 0.25f;
                for (int i = 0; i < snap.OwnSquads.Count; i++)
                {
                    CampaignSquadDto sq = snap.OwnSquads[i];
                    if (orderedHeroes.Contains(sq.HeroId)) continue;
                    if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering ||
                        sq.State == SquadState.Retreating || sq.State == SquadState.AmbushHidden) continue;
                    if ((!sq.Flanked || (drill && BowangTalent.CanBreakOut(sq.HeroId))) && sq.Health < sq.MaxHealth * retreatThreshold)
                    {
                        cmds.Add(new CampaignCommand
                        {
                            Side = side,
                            Kind = CampaignCommandKind.IssueSquadOrder,
                            HeroId = sq.HeroId,
                            OrderKind = CampaignOrderKind.Retreat
                        });
                        orderedHeroes.Add(sq.HeroId);
                    }
                }
            }

            // 伏位久候无人时转场，斥候入圈仍先处理暴起。只用己方已观察到的时间。
            if (drill)
            {
                foreach (var unit in snap.OwnSquads)
                {
                    if (unit.State != SquadState.AmbushHidden || unit.ScoutAlertNearby ||
                        snap.MatchTimeSeconds - drillHiddenSince[unit.RuntimeId] < PvpBowangDrill.AmbushWait ||
                        PvpBowangDrill.EnemyApproaching(snap, unit.Position)) continue;
                    cmds.Add(new CampaignCommand
                    {
                        Side = side, Kind = CampaignCommandKind.IssueSquadOrder, HeroId = unit.HeroId,
                        OrderKind = CampaignOrderKind.Advance,
                        TargetNodeId = PickTacticalGoal(snap, ownMid, enemyMid, enemyCamp, CountOwnedOutposts(snap, side), 0)
                    });
                    orderedHeroes.Add(unit.HeroId);
                }
            }

            // 3. 在营名将陆续出征（按需估算粮草避免频繁被拒绝）
            float budget = snap.OwnFood;
            if (drill && tier != PvpAiTier.Novice && !snap.FullReveal && snap.ViewerSide == side)
            {
                if (drillGraph == null || drillGraph.Map != activeMap) drillGraph = new PvpCampaignMapGraph(activeMap);
                var warning = BowangRamWarning.Observe(snap, drillGraph);
                if (warning.Flank)
                    GuardApproach(snap, warning, cmds, orderedHeroes, ref budget);
                if (tier == PvpAiTier.Master && snap.Act != CampaignAct.Act1Vanguard)
                    EscortRam(snap, enemyCamp, cmds, orderedHeroes);
            }
            for (int i = 0; i < snap.OwnSquads.Count; i++)
            {
                CampaignSquadDto sq = snap.OwnSquads[i];
                if (sq.State != SquadState.InCamp || orderedHeroes.Contains(sq.HeroId)) continue;
                if (budget < 65f) break;
                if (budget < 120f && i >= 2 && NextRand01() < 0.35f) continue;

                string target = PickDeployTarget(snap, sq, ownMid, enemyMid, enemyCamp);
                cmds.Add(new CampaignCommand
                {
                    Side = side,
                    Kind = CampaignCommandKind.DeploySquad,
                    HeroId = sq.HeroId,
                    TargetNodeId = target,
                    OrderKind = CampaignOrderKind.Advance
                });
                budget -= 95f;
            }

            // 4. 信息战支援兵（轻骑斥候 / 疑兵虚旗 / 护粮冲车）
            if (tier != PvpAiTier.Novice && snap.MatchTimeSeconds >= nextScoutAt &&
                snap.OwnScoutCooldown <= 0.1f && budget >= 65f)
            {
                string routeTarget = PickCycleTarget(enemyMid);
                cmds.Add(new CampaignCommand
                {
                    Side = side,
                    Kind = CampaignCommandKind.DispatchAuxUnit,
                    AuxUnitId = "aux_scout",
                    TargetNodeId = routeTarget
                });
                budget -= 30f;
                nextScoutAt = snap.MatchTimeSeconds + (tier == PvpAiTier.Master ? 20f : 28f);
            }

            if (tier == PvpAiTier.Master && snap.MatchTimeSeconds >= nextDecoyAt &&
                snap.OwnDecoyCooldown <= 0.1f && budget >= 75f)
            {
                string decoyTarget = (ambushCycle % 2 == 0) ? "pass_north" : "pass_south";
                cmds.Add(new CampaignCommand
                {
                    Side = side,
                    Kind = CampaignCommandKind.DispatchAuxUnit,
                    AuxUnitId = "aux_decoy",
                    TargetNodeId = decoyTarget
                });
                budget -= 35f;
                nextDecoyAt = snap.MatchTimeSeconds + 34f;
            }

            if ((int)snap.Act >= 2 && snap.OwnSiegeCooldown <= 0.1f && budget >= 135f)
            {
                cmds.Add(new CampaignCommand
                {
                    Side = side,
                    Kind = CampaignCommandKind.DispatchAuxUnit,
                    AuxUnitId = "aux_siege",
                    TargetNodeId = drill ? DrillSiegeRoute(snap, enemyCamp) : enemyCamp
                });
                budget -= 65f;
            }

            // 5. 要隘升 Lv2（第二幕起，粮草富余优先加固中军与本方前哨）
            if ((int)snap.Act >= 2 && budget >= 175f)
            {
                string[] upgOrder = { "pass_center", ownMid, "pass_north", "pass_south" };
                for (int i = 0; i < upgOrder.Length; i++)
                {
                    CampaignOutpostStateDto st = FindOutpost(snap, upgOrder[i]);
                    if (st != null && st.Owner == side && st.SupplyConnected && st.Level < 2)
                    {
                        cmds.Add(new CampaignCommand
                        {
                            Side = side,
                            Kind = CampaignCommandKind.UpgradeOutpost,
                            TargetNodeId = upgOrder[i]
                        });
                        budget -= 140f;
                        break;
                    }
                }
            }

            // 6. 军师绝计（蓄满即择高价值目标释放）
            if (snap.OwnStratagemCharge >= snap.OwnStratagemMaxCharge - 0.1f)
            {
                CampaignCommand stratCmd = BuildStratagemCommand(snap);
                if (stratCmd != null) cmds.Add(stratCmd);
            }

            // 7. 在场驻守名将调度（设伏 / 劫粮车 / 抢中立隘 / 压敌前哨与大营）
            int maxAmbush = tier == PvpAiTier.Master ? 2 : (tier == PvpAiTier.Standard ? 1 : 0);
            int curAmbush = CountCommittedAmbushes(snap);
            CampaignConvoyDto enemyConvoy = FindVisibleEnemyConvoy(snap);
            bool coverSiege = drill && snap.Act != CampaignAct.Act1Vanguard;
            CampaignSquadDto raider = coverSiege && enemyConvoy != null ? PickRaider(snap, enemyConvoy, orderedHeroes) : null;

            int idleCount = 0;
            int ownedOutposts = CountOwnedOutposts(snap, side);
            for (int i = 0; i < snap.OwnSquads.Count; i++)
            {
                CampaignSquadDto sq = snap.OwnSquads[i];
                if (orderedHeroes.Contains(sq.HeroId)) continue;
                if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering ||
                    sq.State == SquadState.Engaged || sq.State == SquadState.Retreating ||
                    sq.State == SquadState.AmbushHidden || sq.State == SquadState.AmbushPrep) continue;

                // 低血驻守将留营休整至 65% 以上再出击，防止刚撤回又被立即派去送死
                if (sq.State == SquadState.Garrisoned && sq.Health < sq.MaxHealth * 0.65f) continue;

                // 若敌军运粮车现身，派遣铁骑截杀
                if (enemyConvoy != null && (!coverSiege || raider == sq) && tier != PvpAiTier.Novice && sq.Class == SquadClass.Cavalry &&
                    sq.OrderKind != CampaignOrderKind.RaidSupply)
                {
                    cmds.Add(new CampaignCommand
                    {
                        Side = side,
                        Kind = CampaignCommandKind.IssueSquadOrder,
                        HeroId = sq.HeroId,
                        TargetNodeId = !string.IsNullOrEmpty(enemyConvoy.TargetNodeId) ? enemyConvoy.TargetNodeId : enemyMid,
                        OrderKind = CampaignOrderKind.RaidSupply
                    });
                    continue;
                }

                // 双骑分进，先拿稳隘口。一路直逼大营，另一路威胁敌前哨。
                if (drill && tier == PvpAiTier.Master && snap.Act == CampaignAct.Act1Vanguard &&
                    sq.State == SquadState.Garrisoned && (sq.TargetNodeId == "pass_north" || sq.TargetNodeId == "pass_south") &&
                    i < 2 && OpensWithTwoRiders(snap))
                {
                    var flank = FindOutpost(snap, sq.TargetNodeId);
                    if (flank != null && !flank.UnderContest && flank.Owner != side) continue;
                    if (flank != null && flank.Owner == side && !flank.UnderContest && !sq.OutOfSupply)
                    {
                        cmds.Add(new CampaignCommand { Side = side, Kind = CampaignCommandKind.IssueSquadOrder,
                            HeroId = sq.HeroId, TargetNodeId = i == 0 ? enemyCamp : enemyMid,
                            OrderKind = i == 0 ? CampaignOrderKind.Advance : CampaignOrderKind.RaidSupply });
                        continue;
                    }
                }

                // 若己方断粮，回援最近被夺要隘
                if (sq.OutOfSupply && sq.State == SquadState.Garrisoned)
                {
                    cmds.Add(new CampaignCommand
                    {
                        Side = side,
                        Kind = CampaignCommandKind.IssueSquadOrder,
                        HeroId = sq.HeroId,
                        TargetNodeId = ownMid,
                        OrderKind = CampaignOrderKind.Advance
                    });
                    continue;
                }

                if (sq.State != SquadState.Garrisoned) continue;
                idleCount++;

                // 满足条件则派往林隘设伏（奇兵/铁骑优先）
                if (curAmbush < maxAmbush && snap.MatchTimeSeconds >= 25f &&
                    (sq.Class == SquadClass.Specialist || sq.Class == SquadClass.Cavalry || tier == PvpAiTier.Master) &&
                    NextRand01() < (tier == PvpAiTier.Master ? 0.55f : 0.30f))
                {
                    string spotId = PickAmbushSpotId(snap);
                    if (!string.IsNullOrEmpty(spotId))
                    {
                        cmds.Add(new CampaignCommand
                        {
                            Side = side,
                            Kind = CampaignCommandKind.IssueSquadOrder,
                            HeroId = sq.HeroId,
                            TargetAmbushId = spotId,
                            OrderKind = CampaignOrderKind.SetAmbush
                        });
                        curAmbush++;
                        continue;
                    }
                }

                string goal = PickTacticalGoal(snap, ownMid, enemyMid, enemyCamp, ownedOutposts, idleCount);
                if (!string.IsNullOrEmpty(goal) && goal != sq.TargetNodeId)
                {
                    cmds.Add(new CampaignCommand
                    {
                        Side = side,
                        Kind = CampaignCommandKind.IssueSquadOrder,
                        HeroId = sq.HeroId,
                        TargetNodeId = goal,
                        OrderKind = goal == enemyCamp ? CampaignOrderKind.Advance :
                                    (goal == enemyMid ? CampaignOrderKind.RaidSupply : CampaignOrderKind.Advance)
                    });
                }
            }

            return cmds;
        }

        // 劫粮只分一骑。已在追击或向敌营开路的部队不为另一辆粮车反复改道。
        private static CampaignSquadDto PickRaider(CampaignSnapshot snap, CampaignConvoyDto convoy,
            HashSet<string> ordered)
        {
            var enemyCamp = PvpCampaignMapGraph.CampNodeId(convoy.Side);
            CampaignSquadDto pick = null;
            float best = float.MaxValue;
            foreach (var sq in snap.OwnSquads)
            {
                if (sq.Class != SquadClass.Cavalry || ordered.Contains(sq.HeroId)) continue;
                if (sq.State == SquadState.Marching && sq.OrderKind == CampaignOrderKind.RaidSupply &&
                    sq.TargetNodeId == convoy.TargetNodeId) return null;
                if ((sq.State != SquadState.Marching && sq.State != SquadState.Garrisoned) ||
                    sq.OrderKind != CampaignOrderKind.Advance || sq.TargetNodeId == enemyCamp ||
                    sq.OutOfSupply || sq.Flanked || sq.Health < sq.MaxHealth * .65f) continue;
                float d = Point2.Distance(sq.Position, convoy.Position);
                if (d < best) { pick = sq; best = d; }
            }
            return pick;
        }

        // 侧路来车，留一支后军。优先调用营内待命者或近营游骑，不从交锋、伏位抽人。
        private void GuardApproach(CampaignSnapshot snap, BowangRamWarning warning, List<CampaignCommand> cmds,
            HashSet<string> ordered, ref float budget)
        {
            string home = PvpCampaignMapGraph.CampNodeId(side);
            float camp = side == CampaignSide.West ? snap.WestCampHealth : snap.EastCampHealth;
            bool urgent = warning.Inbound > 1 || camp <= catalog.Balance.CampMaxHealth * .5f;
            var ram = catalog.FindAux("aux_siege");
            if (ram == null || ram.MoveSpeed <= 0) return;
            float left = Math.Max(0f, warning.Remaining - 135f) / ram.MoveSpeed;
            CampaignSquadDto best = null;
            float bestScore = float.MaxValue;
            foreach (var sq in snap.OwnSquads)
            {
                if (ordered.Contains(sq.HeroId) || sq.Flanked || !string.IsNullOrEmpty(sq.AmbushSpotId)) continue;
                if (sq.State != SquadState.InCamp && sq.State != SquadState.Marching &&
                    sq.State != SquadState.Garrisoned && sq.State != SquadState.Engaged) continue;
                if (sq.TargetNodeId == home && sq.State != SquadState.InCamp)
                {
                    ordered.Add(sq.HeroId);
                    return;
                }
                if (sq.State == SquadState.Engaged || sq.Health < sq.MaxHealth * .45f) continue;
                bool fresh = sq.State == SquadState.InCamp;
                // 营防尚足时不为孤车撤掉前哨，只调待命者。军情紧急才回调出营的后队。
                if (fresh && budget < 120f) continue;
                if (!fresh && (!urgent || sq.State == SquadState.Garrisoned)) continue;
                // 手绘两翼长短不同。沿己营相邻道路估算回援距离，避免隔山直线抄近。
                float distance = fresh ? 0 : float.MaxValue;
                if (!fresh)
                    foreach (var edge in drillGraph.GetIncidentEdges(home))
                        distance = Math.Min(distance, BowangRamWarning.DistanceOnApproach(edge, home, sq.Position));
                // 车开至撞门线还需多久，加上营箭可独立抵挡的时间。赶不上就不调头。
                float speed = sq.Class == SquadClass.Cavalry ? 92f : 64f;
                float score = distance / speed;
                if (score > left + warning.Health / PvpCampaignSession.CampArrowDps) continue;
                if (score >= bestScore) continue;
                bestScore = score;
                best = sq;
            }
            if (best == null) return;
            bool deploy = best.State == SquadState.InCamp;
            if (deploy) budget -= 120f;
            cmds.Add(new CampaignCommand {
                Side = side, HeroId = best.HeroId, TargetNodeId = home,
                Kind = deploy ? CampaignCommandKind.DeploySquad : CampaignCommandKind.IssueSquadOrder,
                OrderKind = CampaignOrderKind.Garrison
            });
            ordered.Add(best.HeroId);
        }

        // 在己方控制的侧隘接车。只派一队健康近战先行开路。
        private void EscortRam(CampaignSnapshot snap, string enemyCamp, List<CampaignCommand> cmds,
            HashSet<string> ordered)
        {
            foreach (var point in snap.Outposts)
            {
                if ((point.NodeId != "pass_north" && point.NodeId != "pass_south") ||
                    point.Owner != side || point.UnderContest || !point.SupplyConnected) continue;
                var at = drillGraph.GetNode(point.NodeId).Position;
                bool close = false;
                foreach (var aux in snap.VisibleAuxUnits)
                    if (aux.Side == side && aux.Kind == "siege" && Point2.Distance(aux.Position, at) <= 300f)
                    { close = true; break; }
                if (!close) continue;
                foreach (var unit in snap.OwnSquads)
                    if (unit.TargetNodeId == enemyCamp && unit.State == SquadState.Marching &&
                        Point2.Distance(unit.Position, at) <= 450f) { close = false; break; }
                if (!close) continue;
                foreach (var unit in snap.OwnSquads)
                {
                    if (unit.State != SquadState.Garrisoned || unit.TargetNodeId != point.NodeId ||
                        ordered.Contains(unit.HeroId) || unit.Health < .7f * unit.MaxHealth || unit.OutOfSupply ||
                        (unit.Class != SquadClass.Vanguard && unit.Class != SquadClass.Cavalry)) continue;
                    cmds.Add(new CampaignCommand { Kind = CampaignCommandKind.IssueSquadOrder, Side = side,
                        HeroId = unit.HeroId, TargetNodeId = enemyCamp, OrderKind = CampaignOrderKind.Advance });
                    ordered.Add(unit.HeroId);
                    break;
                }
            }
        }

        // 选已占、未争夺的侧路。优先贴近己方接应部队，不把车主动送到明处的拦截队。
        private string DrillSiegeRoute(CampaignSnapshot snap, string enemyCamp)
        {
            var center = FindOutpost(snap, "pass_center");
            bool main = center != null && center.Owner == side && !center.UnderContest;
            int best = main ? 1 : 0;
            string route = enemyCamp;
            foreach (var point in snap.Outposts)
            {
                if ((point.NodeId != "pass_north" && point.NodeId != "pass_south") ||
                    point.Owner != side || point.UnderContest) continue;
                int score = 1;
                if (drillGraph != null)
                {
                    var at = drillGraph.GetNode(point.NodeId).Position;
                    foreach (var ally in snap.OwnSquads)
                        if ((ally.State == SquadState.Garrisoned || ally.State == SquadState.Marching) &&
                            !ally.OutOfSupply && Point2.Distance(ally.Position, at) <= 360f)
                        { score++; break; }
                    if (PvpBowangDrill.EnemyApproaching(snap, at)) score--;
                }
                if (score > best) { best = score; route = point.NodeId; }
            }
            return route;
        }

        private static bool OpensWithTwoRiders(CampaignSnapshot snap)
        {
            return snap.OwnSquads.Count >= 2 && snap.OwnSquads[0].Class == SquadClass.Cavalry &&
                snap.OwnSquads[1].Class == SquadClass.Cavalry;
        }

        private void EmitOpeningDeploys(CampaignSnapshot snap, List<CampaignCommand> cmds)
        {
            if (snap.OwnSquads == null || snap.OwnSquads.Count == 0) return;
            int count = Math.Min(2, snap.OwnSquads.Count);
            string[] openingTargets = { "pass_center", (NextRand01() < 0.5f ? "pass_north" : "pass_south") };
            var map = catalog == null ? null : catalog.FindMap(snap.MapId);
            if (map != null && map.Theme == PvpBowangDrill.Theme && tier == PvpAiTier.Master &&
                OpensWithTwoRiders(snap))
                openingTargets[0] = openingTargets[1] == "pass_north" ? "pass_south" : "pass_north";
            for (int i = 0; i < count; i++)
            {
                cmds.Add(new CampaignCommand
                {
                    Side = side,
                    Kind = CampaignCommandKind.DeploySquad,
                    HeroId = snap.OwnSquads[i].HeroId,
                    TargetNodeId = openingTargets[i],
                    OrderKind = CampaignOrderKind.Advance
                });
            }
        }

        private string PickDeployTarget(CampaignSnapshot snap, CampaignSquadDto sq, string ownMid, string enemyMid, string enemyCamp)
        {
            // 若己方前哨失守或争夺中，优先回防
            CampaignOutpostStateDto myMid = FindOutpost(snap, ownMid);
            if (myMid != null && (myMid.Owner != side || myMid.UnderContest)) return ownMid;

            string[] neutrals = { "pass_center", "pass_north", "pass_south" };
            int start = (int)(NextRand01() * 3f) % 3;
            // 双骑已经分走两翼时，首支后队补古道驿站。首轮之后按战况重新调兵。
            if (drillGraph != null && tier == PvpAiTier.Master && snap.MatchTimeSeconds < 25 &&
                snap.OwnSquads.Count >= 3 && snap.OwnSquads[2] == sq)
            {
                var a = snap.OwnSquads[0];
                var b = snap.OwnSquads[1];
                if (OpensWithTwoRiders(snap) &&
                    ((a.TargetNodeId == "pass_north" && b.TargetNodeId == "pass_south") ||
                     (a.TargetNodeId == "pass_south" && b.TargetNodeId == "pass_north"))) return "pass_center";
            }

            // 先抢中立三隘
            for (int k = 0; k < 3; k++)
            {
                string nid = neutrals[(start + k) % 3];
                CampaignOutpostStateDto st = FindOutpost(snap, nid);
                if (st != null && st.Owner != side) return nid;
            }

            if (sq.Class == SquadClass.Cavalry && tier != PvpAiTier.Novice) return enemyMid;
            if (CountOwnedOutposts(snap, side) >= 4) return enemyCamp;
            return enemyMid;
        }

        private string PickTacticalGoal(
            CampaignSnapshot snap,
            string ownMid,
            string enemyMid,
            string enemyCamp,
            int ownedOutposts,
            int idleIndex)
        {
            CampaignOutpostStateDto myMid = FindOutpost(snap, ownMid);
            if (myMid != null && (myMid.Owner != side || myMid.UnderContest)) return ownMid;

            if (tier == PvpAiTier.Novice)
            {
                CampaignOutpostStateDto center = FindOutpost(snap, "pass_center");
                if (center != null && center.Owner != side) return "pass_center";
                return idleIndex % 2 == 0 ? enemyMid : (ownedOutposts >= 3 ? enemyCamp : "pass_north");
            }

            // 优先夺取未占中立/敌方三隘
            string[] order = { "pass_center", "pass_north", "pass_south" };
            for (int i = 0; i < order.Length; i++)
            {
                string nid = order[(i + idleIndex) % order.Length];
                CampaignOutpostStateDto st = FindOutpost(snap, nid);
                if (st != null && st.Owner != side) return nid;
            }

            // 控 3~4 隘后进攻敌前哨或敌大营
            if (ownedOutposts >= 4 || snap.Act == CampaignAct.Act3Showdown)
                return (idleIndex % 2 == 0) ? enemyCamp : enemyMid;
            return enemyMid;
        }

        private CampaignCommand BuildStratagemCommand(CampaignSnapshot snap)
        {
            string sid = snap.OwnStratagemId ?? "camp_fire_chain";
            if (sid == "camp_eight_mist")
            {
                for (int i = 0; i < snap.OwnSquads.Count; i++)
                {
                    CampaignSquadDto sq = snap.OwnSquads[i];
                    if (sq.Flanked || (sq.State == SquadState.Engaged && sq.Health < sq.MaxHealth * 0.55f))
                    {
                        return new CampaignCommand
                        {
                            Side = side,
                            Kind = CampaignCommandKind.CastStratagem,
                            StratagemId = sid,
                            TargetPoint = sq.Position
                        };
                    }
                }
                if (snap.OwnSquads.Count > 0)
                {
                    for (int i = 0; i < snap.OwnSquads.Count; i++)
                    {
                        if (snap.OwnSquads[i].State == SquadState.Engaged)
                        {
                            return new CampaignCommand
                            {
                                Side = side,
                                Kind = CampaignCommandKind.CastStratagem,
                                StratagemId = sid,
                                TargetPoint = snap.OwnSquads[i].Position
                            };
                        }
                    }
                }
                return null;
            }

            if (sid == "camp_forced_rally")
            {
                for (int i = 0; i < snap.OwnSquads.Count; i++)
                {
                    CampaignSquadDto sq = snap.OwnSquads[i];
                    if (sq.State == SquadState.Engaged || sq.State == SquadState.Marching)
                    {
                        return new CampaignCommand
                        {
                            Side = side,
                            Kind = CampaignCommandKind.CastStratagem,
                            StratagemId = sid,
                            TargetPoint = sq.Position
                        };
                    }
                }
                return null;
            }

            // 火烧连营：优先可见敌军最密集点，其次争夺中隘
            if (snap.VisibleEnemySquads.Count > 0)
            {
                return new CampaignCommand
                {
                    Side = side,
                    Kind = CampaignCommandKind.CastStratagem,
                    StratagemId = sid,
                    TargetPoint = snap.VisibleEnemySquads[0].Position
                };
            }
            if (snap.FogContacts.Count > 0 && tier == PvpAiTier.Master)
            {
                return new CampaignCommand
                {
                    Side = side,
                    Kind = CampaignCommandKind.CastStratagem,
                    StratagemId = sid,
                    TargetPoint = snap.FogContacts[0].Position
                };
            }
            CampaignMapDef map = catalog != null ? catalog.FindMap(snap.MapId) : null;
            if (map != null)
            {
                CampaignNodeDef center = map.Nodes.Find(n => n != null && n.Id == "pass_center");
                if (center != null)
                {
                    return new CampaignCommand
                    {
                        Side = side,
                        Kind = CampaignCommandKind.CastStratagem,
                        StratagemId = sid,
                        TargetPoint = center.Position
                    };
                }
            }
            return null;
        }

        private string PickAmbushSpotId(CampaignSnapshot snap)
        {
            string[] candidates = side == CampaignSide.West
                ? new[] { "amb_xn", "amb_ne", "amb_xs", "amb_nw" }
                : new[] { "amb_xn", "amb_nw", "amb_xs", "amb_se" };
            for (int k = 0; k < candidates.Length; k++)
            {
                string id = candidates[(ambushCycle + k) % candidates.Length];
                bool taken = false;
                for (int i = 0; i < snap.OwnSquads.Count; i++)
                {
                    if (snap.OwnSquads[i].AmbushSpotId == id) { taken = true; break; }
                }
                if (!taken)
                {
                    ambushCycle++;
                    return id;
                }
            }
            return "";
        }

        private string PickCycleTarget(string enemyMid)
        {
            string[] targets = { "pass_north", enemyMid, "pass_south" };
            string pick = targets[laneCycle % targets.Length];
            laneCycle++;
            return pick;
        }

        private static int CountCommittedAmbushes(CampaignSnapshot snap)
        {
            int count = 0;
            for (int i = 0; i < snap.OwnSquads.Count; i++)
            {
                CampaignSquadDto sq = snap.OwnSquads[i];
                if (sq.State == SquadState.AmbushHidden || sq.State == SquadState.AmbushPrep ||
                    sq.OrderKind == CampaignOrderKind.SetAmbush)
                    count++;
            }
            return count;
        }

        private static int CountOwnedOutposts(CampaignSnapshot snap, CampaignSide who)
        {
            int count = 0;
            for (int i = 0; i < snap.Outposts.Count; i++)
                if (snap.Outposts[i].Owner == who) count++;
            return count;
        }

        private static CampaignOutpostStateDto FindOutpost(CampaignSnapshot snap, string nodeId)
        {
            for (int i = 0; i < snap.Outposts.Count; i++)
                if (snap.Outposts[i].NodeId == nodeId) return snap.Outposts[i];
            return null;
        }

        private static CampaignConvoyDto FindVisibleEnemyConvoy(CampaignSnapshot snap)
        {
            for (int i = 0; i < snap.VisibleConvoys.Count; i++)
                if (snap.VisibleConvoys[i].Side != snap.ViewerSide) return snap.VisibleConvoys[i];
            return null;
        }

        private float NextRand01()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return (rng & 0xFFFFFFu) / 16777216f;
        }
    }
}

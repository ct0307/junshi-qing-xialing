using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 三态迷雾仲裁、疑兵伪装/识破、伏兵潜伏/自动断后/主动先手暴起与防窥快照裁剪。
    public static class PvpCampaignVision
    {
        public const float ScoutAlertRadius = 250f;
        public const float StrategistExposeDecoyRadius = 220f;
        public const float MistScoutPierceRadius = 155f;

        public static float GetAmbushPrepSeconds(
            CampaignMapDef map,
            CampaignAmbushSpotDef spot,
            CampaignSquadRuntime squad,
            CampaignBalanceConfig balance)
        {
            float seconds = balance != null ? balance.AmbushPrepSeconds : 2.5f;
            if (map != null && map.Theme == PvpBowangDrill.Theme && spot != null && BowangTerrain.Narrow(spot.EdgeId))
                seconds = Math.Min(seconds, BowangTerrain.SouthPrep);
            if (map != null && map.AmbushPrepSecondsOverride > 0.1f && spot != null &&
                (spot.EdgeId == "e_w_n" || spot.EdgeId == "e_e_n"))
            {
                seconds = Math.Min(seconds, map.AmbushPrepSecondsOverride);
            }
            if (squad != null && squad.Profile != null && squad.Profile.IsAmbushSpecialist)
            {
                seconds = Math.Min(seconds, 1.8f);
            }
            return seconds;
        }

        public static float GetScoutRevealRadius(
            CampaignMapDef map,
            CampaignAmbushSpotDef spot,
            CampaignBalanceConfig balance)
        {
            float r = balance != null ? balance.ScoutRevealRadius : 185f;
            if (map != null && map.Theme == PvpBowangDrill.Theme && spot != null && BowangTerrain.Narrow(spot.EdgeId))
                return Math.Min(r, BowangTerrain.SouthScoutRadius);
            if (map != null && map.SouthScoutRevealRadius > 10f && spot != null &&
                (spot.EdgeId == "e_w_s" || spot.EdgeId == "e_e_s"))
            {
                r = map.SouthScoutRevealRadius;
            }
            return r;
        }

        public static bool IsPointCloakedByEnemyMist(CampaignSide viewer, Point2 pos, CampaignRuntimeState state)
        {
            if (state == null || state.Zones == null) return false;
            CampaignSide enemy = PvpCampaignMapGraph.OppositeSide(viewer);
            bool inMist = false;
            for (int i = 0; i < state.Zones.Count; i++)
            {
                CampaignZoneRuntime z = state.Zones[i];
                if (z == null || z.RemainingSeconds <= 0f || z.Definition == null) continue;
                if (z.Owner != enemy || !z.Definition.CloaksAlliesAndBreaksFlank) continue;
                if (Point2.Distance(z.Center, pos) <= z.Radius)
                {
                    inMist = true;
                    break;
                }
            }
            if (!inMist) return false;

            // 斥候贴近 155px 可强行穿透敌方八阵迷雾。
            for (int i = 0; i < state.AuxUnits.Count; i++)
            {
                CampaignAuxRuntime aux = state.AuxUnits[i];
                if (aux == null || !aux.Alive || aux.Side != viewer || aux.Definition == null) continue;
                if (aux.Definition.Kind == "scout" && Point2.Distance(aux.Position, pos) <= MistScoutPierceRadius)
                    return false;
            }
            return true;
        }

        private static bool CanSee(CampaignRuntimeState state, Point2 source, Point2 target, float range, bool scout)
        {
            return state.Map != null && state.Map.Theme == PvpBowangDrill.Theme
                ? BowangTerrain.ClearSight(source, target, range, scout)
                : Point2.Distance(source, target) <= range;
        }

        // 原三图沿用原有高度线。演练的岗顶按道路剩余长度划定，避免手绘坡长影响登岗时间。
        private static bool OnHighGround(CampaignRuntimeState state, string node, string road, float progress, Point2 pos)
        {
            if (state.Map.Theme != PvpBowangDrill.Theme) return pos.Y <= 300f;
            if (node == "pass_north") return true;
            if (!BowangTerrain.Ridge(road)) return false;
            var edge = state.Graph.GetEdge(road);
            return edge != null && (edge.NodeA == "pass_north" ? progress : 1f - progress) * edge.TravelLength <= 180f;
        }

        internal static float SquadVisionRange(CampaignSquadRuntime squad, CampaignRuntimeState state)
        {
            float range = squad.Profile.VisionRadius > 0f ? squad.Profile.VisionRadius : 220f;
            if (state.Map.NorthVisionBonus > 0f && OnHighGround(state, squad.CurrentNodeId, squad.CurrentEdgeId,
                squad.EdgeProgress, squad.Position)) range += state.Map.NorthVisionBonus;
            return range;
        }

        public static bool IsPointInClearVision(CampaignSide viewer, Point2 pos, CampaignRuntimeState state)
        {
            if (state == null || state.Map == null) return false;
            if (IsPointCloakedByEnemyMist(viewer, pos, state)) return false;

            float northBonus = state.Map.NorthVisionBonus;

            // 1. 己方大营与己方控制要隘
            if (state.Map.Nodes != null)
            {
                for (int i = 0; i < state.Map.Nodes.Count; i++)
                {
                    CampaignNodeDef node = state.Map.Nodes[i];
                    if (node == null) continue;
                    CampaignOutpostStateDto st;
                    bool owned = false;
                    if (node.IsCamp) owned = node.InitialOwner == viewer;
                    else if (state.Outposts.TryGetValue(node.Id, out st)) owned = st.Owner == viewer;
                    if (!owned) continue;

                    float vr = node.VisionRadius > 0f ? node.VisionRadius : (node.IsCamp ? 340f : 280f);
                    if (node.Id == "pass_north" && northBonus > 0f) vr += northBonus;
                    if (CanSee(state, node.Position, pos, vr, false)) return true;
                }
            }

            // 2. 己方在场名将（含隐匿设伏态，方便玩家判断斥候逼近并暴起）
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq == null || sq.Side != viewer || sq.Profile == null) continue;
                if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;
                float vr = SquadVisionRange(sq, state);
                if (CanSee(state, sq.Position, pos, vr, false)) return true;
            }

            // 3. 己方存活辅助单位（轻骑斥候 340px / 疑兵 150px / 冲车 200px）
            for (int i = 0; i < state.AuxUnits.Count; i++)
            {
                CampaignAuxRuntime aux = state.AuxUnits[i];
                if (aux == null || !aux.Alive || aux.Side != viewer || aux.Definition == null) continue;
                float vr = aux.Definition.VisionRadius > 0f ? aux.Definition.VisionRadius : 160f;
                if (northBonus > 0f && OnHighGround(state, aux.CurrentNodeId, aux.CurrentEdgeId,
                    aux.EdgeProgress, aux.Position)) vr += northBonus;
                if (CanSee(state, aux.Position, pos, vr, aux.Definition.Kind == "scout")) return true;
            }

            return false;
        }

        public static bool IsPointInFogDetectBand(CampaignSide viewer, Point2 pos, CampaignRuntimeState state)
        {
            if (state == null || state.Catalog == null) return false;
            if (IsPointCloakedByEnemyMist(viewer, pos, state)) return false;

            float detectRadius = state.Catalog.Balance != null ? state.Catalog.Balance.FogDetectRadius : 480f;

            if (state.Map != null && state.Map.Nodes != null)
            {
                for (int i = 0; i < state.Map.Nodes.Count; i++)
                {
                    CampaignNodeDef node = state.Map.Nodes[i];
                    if (node == null) continue;
                    CampaignOutpostStateDto st;
                    bool owned = node.IsCamp
                        ? node.InitialOwner == viewer
                        : (state.Outposts.TryGetValue(node.Id, out st) && st.Owner == viewer);
                    if (owned && Point2.Distance(node.Position, pos) <= detectRadius) return true;
                }
            }

            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq == null || sq.Side != viewer) continue;
                if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;
                if (Point2.Distance(sq.Position, pos) <= detectRadius) return true;
            }

            for (int i = 0; i < state.AuxUnits.Count; i++)
            {
                CampaignAuxRuntime aux = state.AuxUnits[i];
                if (aux == null || !aux.Alive || aux.Side != viewer) continue;
                if (Point2.Distance(aux.Position, pos) <= detectRadius) return true;
            }

            return false;
        }

        public static int CountHiddenAmbushes(CampaignRuntimeState state, CampaignSide side)
        {
            int count = 0;
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq != null && sq.Side == side && sq.State == SquadState.AmbushHidden) count++;
            }
            return count;
        }

        public static void AdvanceAmbushAndDecoyArbitration(CampaignRuntimeState state, float dt)
        {
            if (state == null || state.Graph == null) return;
            CampaignBalanceConfig bal = state.Catalog != null && state.Catalog.Balance != null
                ? state.Catalog.Balance
                : new CampaignBalanceConfig();

            FactionSynergySnapshot westSyn = PvpCampaignHeroCatalog.EvaluateSynergy(FilterSideSquads(state.Squads, CampaignSide.West));
            FactionSynergySnapshot eastSyn = PvpCampaignHeroCatalog.EvaluateSynergy(FilterSideSquads(state.Squads, CampaignSide.East));

            // 1. 疑兵识破（斥候明视野 或 谋士 220px）
            for (int i = 0; i < state.AuxUnits.Count; i++)
            {
                CampaignAuxRuntime aux = state.AuxUnits[i];
                if (aux == null || !aux.Alive || aux.Definition == null || aux.Definition.Kind != "decoy") continue;

                CampaignSide viewer = PvpCampaignMapGraph.OppositeSide(aux.Side);
                bool exposed = false;
                for (int j = 0; j < state.AuxUnits.Count; j++)
                {
                    CampaignAuxRuntime other = state.AuxUnits[j];
                    if (other == null || !other.Alive || other.Side != viewer || other.Definition == null) continue;
                    if (other.Definition.Kind == "scout" &&
                        CanSee(state, other.Position, aux.Position, other.Definition.VisionRadius, true))
                    {
                        exposed = true;
                        break;
                    }
                }
                if (!exposed)
                {
                    for (int j = 0; j < state.Squads.Count; j++)
                    {
                        CampaignSquadRuntime sq = state.Squads[j];
                        if (sq == null || sq.Side != viewer || sq.Profile == null) continue;
                        if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;
                        if (sq.Profile.CanExposeDecoy &&
                            CanSee(state, sq.Position, aux.Position, StrategistExposeDecoyRadius, false))
                        {
                            exposed = true;
                            break;
                        }
                    }
                }
                if (exposed)
                {
                    aux.Alive = false;
                    aux.Health = 0f;
                    state.StepEvents.Add(new CampaignEventDto
                    {
                        Kind = "decoy_exposed",
                        Side = viewer,
                        HeroId = "",
                        Text = (viewer == CampaignSide.West ? "西军" : "东军") + "识破敌方疑兵虚旗！",
                        Position = aux.Position,
                        OccurredAt = state.MatchTime
                    });
                }
            }

            // 2. 伏兵潜伏读条、斥候逼近预警、斥候照破与自动断后截杀
            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq == null || sq.Profile == null) continue;
                sq.ScoutAlertNearby = false;
                bool drill = state.Map != null && state.Map.Theme == PvpBowangDrill.Theme;
                if (drill)
                {
                    sq.DrillScoutApproaching = false;
                    if (sq.State != SquadState.AmbushHidden) sq.DrillSearchElapsed = 0;
                }

                if (sq.State == SquadState.AmbushPrep)
                {
                    CampaignAmbushSpotDef spot = state.Graph.GetAmbushSpot(sq.AmbushSpotId);
                    if (spot == null)
                    {
                        sq.State = SquadState.Garrisoned;
                        sq.AmbushSpotId = "";
                        continue;
                    }
                    sq.Position = spot.Position;
                    CampaignSide enemy = PvpCampaignMapGraph.OppositeSide(sq.Side);
                    bool seenByEnemy = IsPointInClearVision(enemy, sq.Position, state);
                    if (seenByEnemy)
                    {
                        sq.AmbushPrepElapsed = Math.Max(0f, sq.AmbushPrepElapsed - dt * 0.5f);
                        continue;
                    }

                    sq.AmbushPrepElapsed += dt;
                    float need = GetAmbushPrepSeconds(state.Map, spot, sq, bal);
                    if (sq.AmbushPrepElapsed >= need && CountHiddenAmbushes(state, sq.Side) < bal.MaxSimultaneousAmbushes)
                    {
                        sq.State = SquadState.AmbushHidden;
                        if (drill) sq.DrillHiddenAt = state.MatchTime;
                        sq.AmbushPrepElapsed = 0f;
                        state.StepEvents.Add(new CampaignEventDto
                        {
                            Kind = "ambush_hidden",
                            Side = sq.Side,
                            HeroId = sq.Profile.HeroId,
                            Text = sq.Profile.Name + " 已隐匿于" + spot.Name,
                            Position = spot.Position,
                            OccurredAt = state.MatchTime
                        });
                    }
                    continue;
                }

                if (sq.State != SquadState.AmbushHidden) continue;

                CampaignAmbushSpotDef activeSpot = state.Graph.GetAmbushSpot(sq.AmbushSpotId);
                if (activeSpot == null)
                {
                    sq.State = SquadState.Marching;
                    sq.AmbushSpotId = "";
                    continue;
                }
                sq.Position = activeSpot.Position;

                CampaignSide foe = PvpCampaignMapGraph.OppositeSide(sq.Side);
                float revealRadius = GetScoutRevealRadius(state.Map, activeSpot, bal);
                float alertRadius = BowangTerrain.Narrow(activeSpot.EdgeId) ? BowangTerrain.SouthAlert : PvpBowangDrill.AlertRadius;
                CampaignAuxRuntime spottingScout = null;
                float minScoutDist = float.MaxValue;
                for (int j = 0; j < state.AuxUnits.Count; j++)
                {
                    CampaignAuxRuntime aux = state.AuxUnits[j];
                    if (aux == null || !aux.Alive || aux.Side != foe || aux.Definition == null) continue;
                    if (aux.Definition.Kind != "scout") continue;
                    float d = Point2.Distance(aux.Position, activeSpot.Position);
                    // 先提示接近，进入实际打击圈才允许抢先截杀。AI 和玩家使用同一入圈信号。
                    // 接近提示只报告动静，不穿林显示目标位置。跨弯时不能照破或抢杀斥候。
                    if (drill && d <= alertRadius) sq.DrillScoutApproaching = true;
                    if (drill && !BowangTerrain.ClearSight(aux.Position, activeSpot.Position, bal.AmbushManualRadius, true)) continue;
                    if (d <= (drill ? bal.AmbushManualRadius : ScoutAlertRadius)) sq.ScoutAlertNearby = true;
                    if (d <= revealRadius && d < minScoutDist)
                    {
                        minScoutDist = d;
                        spottingScout = aux;
                    }
                }

                if (drill)
                {
                    // 必须由同一名斥候持续搜索。离圈、阵亡或换人都会中断读条。
                    if (spottingScout == null || spottingScout.RuntimeId != sq.DrillSearcher)
                        sq.DrillSearchElapsed = 0;
                    if (spottingScout != null)
                    {
                        sq.DrillSearcher = spottingScout.RuntimeId;
                        sq.DrillSearchElapsed += dt;
                        if (sq.DrillSearchElapsed < PvpBowangDrill.SearchTime) spottingScout = null;
                    }
                }

                if (spottingScout != null)
                {
                    // 斥候抢先照破：失去奇袭并扣 -10 士气
                    sq.State = SquadState.Marching;
                    sq.CurrentEdgeId = activeSpot.EdgeId;
                    sq.EdgeProgress = activeSpot.EdgeT;
                    CampaignEdgeDef edge = state.Graph.GetEdge(activeSpot.EdgeId);
                    sq.EdgeFromNodeId = edge != null ? edge.NodeA : "";
                    sq.CurrentNodeId = "";
                    sq.TargetNodeId = edge != null ? (sq.Side == CampaignSide.West ? edge.NodeB : edge.NodeA) : "";
                    sq.AmbushSpotId = "";
                    sq.ScoutAlertNearby = false;

                    FactionSynergySnapshot ownSyn = sq.Side == CampaignSide.West ? westSyn : eastSyn;
                    sq.Morale = Math.Max(0f, sq.Morale - 10f * ownSyn.GetMoraleLossScale(sq.Profile.Faction));
                    CampaignSideStats foeStats = foe == CampaignSide.West ? state.WestStats : state.EastStats;
                    foeStats.ScoutsSpottedAmbushes++;

                    state.StepEvents.Add(new CampaignEventDto
                    {
                        Kind = "ambush_spotted",
                        Side = foe,
                        HeroId = sq.Profile.HeroId,
                        Text = "斥候照破 " + sq.Profile.Name + " 伏兵！",
                        Position = activeSpot.Position,
                        OccurredAt = state.MatchTime
                    });
                    continue;
                }

                // 自动断后截杀：严格仅响应绑定边 EdgeId 上的敌方非斥候主力部曲
                CampaignSquadRuntime triggerTarget = null;
                float bestTargetDist = float.MaxValue;
                for (int j = 0; j < state.Squads.Count; j++)
                {
                    CampaignSquadRuntime enemySq = state.Squads[j];
                    if (enemySq == null || enemySq.Side != foe) continue;
                    if (enemySq.State == SquadState.InCamp || enemySq.State == SquadState.Recovering || enemySq.State == SquadState.AmbushHidden)
                        continue;
                    if (enemySq.CurrentEdgeId != activeSpot.EdgeId) continue;
                    float d = Point2.Distance(enemySq.Position, activeSpot.Position);
                    if (drill && !BowangTerrain.ClearSight(activeSpot.Position, enemySq.Position, bal.AmbushAutoRadius, false)) continue;
                    if (d <= bal.AmbushAutoRadius && d < bestTargetDist)
                    {
                        bestTargetDist = d;
                        triggerTarget = enemySq;
                    }
                }

                if (triggerTarget != null)
                {
                    TriggerAmbushAuto(state, sq, triggerTarget, activeSpot, bal,
                        sq.Side == CampaignSide.West ? westSyn : eastSyn,
                        foe == CampaignSide.West ? westSyn : eastSyn);
                }
            }
        }

        private static void TriggerAmbushAuto(
            CampaignRuntimeState state,
            CampaignSquadRuntime ambusher,
            CampaignSquadRuntime target,
            CampaignAmbushSpotDef spot,
            CampaignBalanceConfig bal,
            FactionSynergySnapshot ownSyn,
            FactionSynergySnapshot foeSyn)
        {
            CampaignEdgeDef edge = state.Graph.GetEdge(spot.EdgeId);
            ambusher.State = SquadState.Engaged;
            ambusher.CurrentEdgeId = spot.EdgeId;
            ambusher.CurrentNodeId = "";
            ambusher.EdgeFromNodeId = edge != null ? edge.NodeA : "";
            // 跳上大路落于敌军后侧方向（沿行军反方向微偏 0.04）。
            float dir = target.EdgeFromNodeId == (edge != null ? edge.NodeA : "") ? 1f : -1f;
            float behindT = target.EdgeProgress - dir * 0.04f;
            if (behindT < 0.06f) behindT = 0.06f;
            if (behindT > 0.94f) behindT = 0.94f;
            ambusher.EdgeProgress = behindT;
            ambusher.Position = edge != null ? state.Graph.SampleEdgePosition(edge, behindT) : spot.Position;
            ambusher.TargetNodeId = target.EdgeFromNodeId;
            ambusher.AmbushSpotId = "";
            ambusher.ScoutAlertNearby = false;
            ambusher.WasInAmbushThisTick = true;

            float specBonus = ambusher.Profile.IsAmbushSpecialist ? 1.30f : 1.0f;
            float wuBonus = 1f + ownSyn.GetSkillAndAmbushBonus(ambusher.Profile.Faction);
            float dmg = ambusher.Profile.AttackDamage * bal.AmbushAutoMultiplier * wuBonus * specBonus;
            float moraleHit = bal.AmbushAutoMoraleHit * specBonus * foeSyn.GetMoraleLossScale(target.Profile.Faction);

            target.Health = Math.Max(0f, target.Health - dmg);
            target.Morale = Math.Max(0f, target.Morale - moraleHit);
            target.FlankAmbushUntil = state.MatchTime + 6.0f;
            if (!target.Flanked && target.DrillTalent != null && target.Profile.HeroId == "lv_bu")
                target.DrillTalent.Trigger(state.MatchTime);
            target.Flanked = true;
            ambusher.DamageDealt += dmg;

            CampaignSideStats ownStats = ambusher.Side == CampaignSide.West ? state.WestStats : state.EastStats;
            ownStats.AmbushTriggers++;
            AddStratagemCharge(state, ambusher.Side, 5f);

            state.StepEvents.Add(new CampaignEventDto
            {
                Kind = "ambush_auto",
                Side = ambusher.Side,
                HeroId = ambusher.Profile.HeroId,
                Text = ambusher.Profile.Name + " 林隘伏起断后！",
                Position = ambusher.Position,
                Target = target.Position,
                Amount = dmg,
                OccurredAt = state.MatchTime
            });
        }

        public static PvpCommandResult ExecuteManualAmbushStrike(CampaignRuntimeState state, CampaignSquadRuntime ambusher)
        {
            if (state == null || ambusher == null || ambusher.Profile == null)
                return PvpCommandResult.Fail("无效伏兵");
            if (ambusher.State != SquadState.AmbushHidden)
                return PvpCommandResult.Fail("该名将当前并非隐匿设伏状态");
            if (state.Map != null && state.Map.Theme == PvpBowangDrill.Theme &&
                ambusher.DrillScoutApproaching && !ambusher.ScoutAlertNearby)
                return PvpCommandResult.Fail("斥候尚未入圈，伏兵继续隐匿");

            CampaignBalanceConfig bal = state.Catalog != null && state.Catalog.Balance != null
                ? state.Catalog.Balance
                : new CampaignBalanceConfig();
            CampaignAmbushSpotDef spot = state.Graph.GetAmbushSpot(ambusher.AmbushSpotId);
            CampaignEdgeDef edge = spot != null ? state.Graph.GetEdge(spot.EdgeId) : null;
            CampaignSide foe = PvpCampaignMapGraph.OppositeSide(ambusher.Side);
            FactionSynergySnapshot ownSyn = PvpCampaignHeroCatalog.EvaluateSynergy(FilterSideSquads(state.Squads, ambusher.Side));
            FactionSynergySnapshot foeSyn = PvpCampaignHeroCatalog.EvaluateSynergy(FilterSideSquads(state.Squads, foe));

            float specBonus = ambusher.Profile.IsAmbushSpecialist ? 1.30f : 1.0f;
            float wuBonus = 1f + ownSyn.GetSkillAndAmbushBonus(ambusher.Profile.Faction);
            float baseDmg = ambusher.Profile.AttackDamage * bal.AmbushManualMultiplier * wuBonus * specBonus;
            float radius = bal.AmbushManualRadius;

            int hitCount = 0;
            int scoutKilled = 0;

            // 先必杀 240px 内全部敌方斥候并击散疑兵
            for (int i = 0; i < state.AuxUnits.Count; i++)
            {
                CampaignAuxRuntime aux = state.AuxUnits[i];
                if (aux == null || !aux.Alive || aux.Side != foe || aux.Definition == null) continue;
                if (Point2.Distance(aux.Position, ambusher.Position) > radius) continue;
                if (!CanSee(state, ambusher.Position, aux.Position, radius, aux.Definition.Kind == "scout")) continue;

                if (aux.Definition.Kind == "scout")
                {
                    float lethal = Math.Max(200f, aux.Health + 10f);
                    aux.Health = 0f;
                    aux.Alive = false;
                    ambusher.DamageDealt += lethal;
                    scoutKilled++;
                    hitCount++;
                }
                else if (aux.Definition.Kind == "decoy")
                {
                    aux.Health = 0f;
                    aux.Alive = false;
                    hitCount++;
                    state.StepEvents.Add(new CampaignEventDto
                    {
                        Kind = "decoy_exposed",
                        Side = ambusher.Side,
                        HeroId = ambusher.Profile.HeroId,
                        Text = (ambusher.Side == CampaignSide.West ? "西军" : "东军") + "暴起击散敌方疑兵虚旗！",
                        Position = aux.Position,
                        OccurredAt = state.MatchTime
                    });
                }
                else
                {
                    aux.Health = Math.Max(0f, aux.Health - baseDmg);
                    ambusher.DamageDealt += baseDmg;
                    if (aux.Health <= 0f) aux.Alive = false;
                    hitCount++;
                }
            }

            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime target = state.Squads[i];
                if (target == null || target.Side != foe) continue;
                if (target.State == SquadState.InCamp || target.State == SquadState.Recovering || target.State == SquadState.AmbushHidden)
                    continue;
                if (Point2.Distance(target.Position, ambusher.Position) > radius) continue;
                if (!CanSee(state, ambusher.Position, target.Position, radius, false)) continue;

                target.Health = Math.Max(0f, target.Health - baseDmg);
                float moraleHit = bal.AmbushManualMoraleHit * specBonus * foeSyn.GetMoraleLossScale(target.Profile.Faction);
                target.Morale = Math.Max(0f, target.Morale - moraleHit);
                target.FlankAmbushUntil = state.MatchTime + 4.5f;
                ambusher.DamageDealt += baseDmg;
                hitCount++;
            }

            bool stayHidden = scoutKilled > 0 && scoutKilled == hitCount && ambusher.DrillTalent != null &&
                ambusher.Profile.HeroId == "lv_meng" && ambusher.DrillTalent.Trigger(state.MatchTime);
            if (stayHidden)
            {
                ambusher.DrillHiddenAt = state.MatchTime;
                ambusher.DrillScoutApproaching = false;
                ambusher.ScoutAlertNearby = false;
                ambusher.DrillSearchElapsed = 0;
            }
            else
            {
                ambusher.State = hitCount > 0 ? SquadState.Engaged : SquadState.Marching;
                ambusher.CurrentEdgeId = spot != null ? spot.EdgeId : "";
                ambusher.EdgeProgress = spot != null ? spot.EdgeT : 0.5f;
                ambusher.EdgeFromNodeId = edge != null ? edge.NodeA : "";
                ambusher.CurrentNodeId = "";
                ambusher.TargetNodeId = edge != null ? (ambusher.Side == CampaignSide.West ? edge.NodeB : edge.NodeA) : "";
                ambusher.AmbushSpotId = "";
                ambusher.ScoutAlertNearby = false;
            }

            if (hitCount > 0)
            {
                CampaignSideStats ownStats = ambusher.Side == CampaignSide.West ? state.WestStats : state.EastStats;
                ownStats.AmbushTriggers++;
                AddStratagemCharge(state, ambusher.Side, 4f + scoutKilled * 3f);
            }

            string text = hitCount == 0
                ? "周边无敌，已转明阵"
                : (scoutKilled > 0
                    ? (ambusher.Profile.Name + " 先手暴起斩杀斥候！")
                    : (ambusher.Profile.Name + " 主动暴起突袭敌军！"));

            state.StepEvents.Add(new CampaignEventDto
            {
                Kind = "ambush_manual",
                Side = ambusher.Side,
                HeroId = ambusher.Profile.HeroId,
                Text = stayHidden ? "吕蒙斩杀斥候，仍在原地隐匿！" : text,
                Position = ambusher.Position,
                Amount = hitCount > 0 ? baseDmg : 0f,
                OccurredAt = state.MatchTime
            });
            return PvpCommandResult.Success();
        }

        public static CampaignSnapshot BuildFilteredSnapshot(
            CampaignRuntimeState state,
            CampaignSide viewer,
            bool fullReveal,
            int sequence)
        {
            bool isWest = viewer == CampaignSide.West;
            CampaignSide enemy = PvpCampaignMapGraph.OppositeSide(viewer);
            CampaignBalanceConfig bal = state.Catalog != null && state.Catalog.Balance != null
                ? state.Catalog.Balance
                : new CampaignBalanceConfig();

            var snap = new CampaignSnapshot
            {
                Sequence = sequence,
                MapId = state.Map != null ? state.Map.Id : "",
                Phase = state.Phase,
                Act = state.Act,
                MatchTimeSeconds = state.MatchTime,
                PhaseTimerSeconds = state.PhaseTimerSeconds,
                ViewerSide = viewer,
                FullReveal = fullReveal,
                WestCampHealth = state.WestCampHealth,
                EastCampHealth = state.EastCampHealth,
                WestMomentum = state.WestMomentum,
                EastMomentum = state.EastMomentum,
                WestPrepReady = state.WestPrepReady,
                EastPrepReady = state.EastPrepReady,

                OwnFood = isWest ? state.WestFood : state.EastFood,
                OwnFoodPerSecond = isWest ? state.WestFoodPerSecond : state.EastFoodPerSecond,
                OwnStratagemCharge = isWest ? state.WestStratagemCharge : state.EastStratagemCharge,
                OwnStratagemMaxCharge = bal.StratagemMaxCharge,
                OwnStratagemId = isWest ? state.WestStratagemId : state.EastStratagemId,
                OwnRoster = new List<string>(isWest ? state.WestRoster : state.EastRoster),
                OwnScoutCooldown = Math.Max(0f, (isWest ? state.WestScoutReadyAt : state.EastScoutReadyAt) - state.MatchTime),
                OwnDecoyCooldown = Math.Max(0f, (isWest ? state.WestDecoyReadyAt : state.EastDecoyReadyAt) - state.MatchTime),
                OwnSiegeCooldown = Math.Max(0f, (isWest ? state.WestSiegeReadyAt : state.EastSiegeReadyAt) - state.MatchTime),
                OwnSuppliedEdgeIds = new List<string>(isWest ? state.WestSuppliedEdges : state.EastSuppliedEdges),
                OwnCutEdgeIds = new List<string>(isWest ? state.WestCutEdges : state.EastCutEdges),
                HasResult = state.Result != null,
                Result = state.Result
            };

            foreach (KeyValuePair<string, CampaignOutpostStateDto> kv in state.Outposts)
            {
                CampaignOutpostStateDto src = kv.Value;
                snap.Outposts.Add(new CampaignOutpostStateDto
                {
                    NodeId = src.NodeId,
                    Owner = src.Owner,
                    Level = src.Level,
                    CaptureProgress = src.CaptureProgress,
                    SupplyConnected = src.SupplyConnected,
                    UnderContest = src.UnderContest
                });
            }

            for (int i = 0; i < state.Squads.Count; i++)
            {
                CampaignSquadRuntime sq = state.Squads[i];
                if (sq == null || sq.Profile == null) continue;
                if (sq.Side == viewer)
                {
                    snap.OwnSquads.Add(ToSquadDto(sq, true));
                    continue;
                }
                if (sq.Side != enemy) continue;
                if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;

                if (sq.State == SquadState.AmbushHidden && !fullReveal) continue;
                if (fullReveal || IsPointInClearVision(viewer, sq.Position, state))
                {
                    snap.VisibleEnemySquads.Add(ToSquadDto(sq, false));
                }
                else if (sq.State != SquadState.AmbushHidden && IsPointInFogDetectBand(viewer, sq.Position, state))
                {
                    snap.FogContacts.Add(new CampaignFogContactDto
                    {
                        ContactId = HashContactId(sq.RuntimeId),
                        Position = sq.Position,
                        EstimatedScale = "Heavy",
                        RoughDirection = EstimateRoughDirection(sq, state.Graph)
                    });
                }
            }

            for (int i = 0; i < state.AuxUnits.Count; i++)
            {
                CampaignAuxRuntime aux = state.AuxUnits[i];
                if (aux == null || !aux.Alive || aux.Definition == null) continue;
                if (aux.Side == viewer)
                {
                    snap.VisibleAuxUnits.Add(new CampaignAuxDto
                    {
                        RuntimeId = aux.RuntimeId,
                        Side = aux.Side,
                        UnitId = aux.Definition.Id,
                        Kind = aux.Definition.Kind,
                        Position = aux.Position,
                        Health = aux.Health,
                        MaxHealth = aux.Definition.MaxHealth,
                        IsDecoy = aux.Definition.Kind == "decoy"
                    });
                    continue;
                }

                if (fullReveal)
                {
                    snap.VisibleAuxUnits.Add(new CampaignAuxDto
                    {
                        RuntimeId = aux.RuntimeId,
                        Side = aux.Side,
                        UnitId = aux.Definition.Id,
                        Kind = aux.Definition.Kind,
                        Position = aux.Position,
                        Health = aux.Health,
                        MaxHealth = aux.Definition.MaxHealth,
                        IsDecoy = aux.Definition.Kind == "decoy"
                    });
                }
                else if (IsPointInClearVision(viewer, aux.Position, state))
                {
                    // 防窥脱敏：明视野中未识破疑兵不得泄漏 aux_decoy / decoy / 1HP 特征。
                    bool maskDecoy = aux.Definition.Kind == "decoy";
                    snap.VisibleAuxUnits.Add(new CampaignAuxDto
                    {
                        RuntimeId = aux.RuntimeId,
                        Side = aux.Side,
                        UnitId = maskDecoy ? "unknown_column" : aux.Definition.Id,
                        Kind = maskDecoy ? "squad_mask" : aux.Definition.Kind,
                        Position = aux.Position,
                        Health = maskDecoy ? 860f : aux.Health,
                        MaxHealth = maskDecoy ? 860f : aux.Definition.MaxHealth,
                        IsDecoy = false
                    });
                }
                else if (IsPointInFogDetectBand(viewer, aux.Position, state) &&
                         (aux.Definition.Kind == "decoy" || aux.Definition.Kind == "siege"))
                {
                    // 疑兵在中距侦知带与真主力呈现完全相同的 Heavy 尘烟标识。
                    snap.FogContacts.Add(new CampaignFogContactDto
                    {
                        ContactId = HashContactId(aux.RuntimeId),
                        Position = aux.Position,
                        EstimatedScale = "Heavy",
                        RoughDirection = EstimateAuxDirection(aux, state.Graph)
                    });
                }
            }

            for (int i = 0; i < state.Convoys.Count; i++)
            {
                CampaignConvoyRuntime cv = state.Convoys[i];
                if (cv == null || !cv.Alive) continue;
                if (cv.Side == viewer || fullReveal || IsPointInClearVision(viewer, cv.Position, state))
                {
                    snap.VisibleConvoys.Add(new CampaignConvoyDto
                    {
                        RuntimeId = cv.RuntimeId,
                        Side = cv.Side,
                        TargetNodeId = cv.TargetNodeId,
                        Position = cv.Position,
                        Health = cv.Health,
                        MaxHealth = cv.MaxHealth
                    });
                }
            }

            for (int i = 0; i < state.Zones.Count; i++)
            {
                CampaignZoneRuntime z = state.Zones[i];
                if (z == null || z.RemainingSeconds <= 0f || z.Definition == null) continue;
                snap.ActiveZones.Add(new CampaignZoneDto
                {
                    ZoneId = z.ZoneId,
                    Owner = z.Owner,
                    StratagemId = z.Definition.Id,
                    Center = z.Center,
                    Radius = z.Radius,
                    RemainingSeconds = z.RemainingSeconds
                });
            }

            return snap;
        }

        public static List<CampaignEventDto> FilterEventsForViewer(
            IList<CampaignEventDto> rawEvents,
            CampaignRuntimeState state,
            CampaignSide viewer,
            bool fullReveal)
        {
            var result = new List<CampaignEventDto>();
            if (rawEvents == null) return result;
            for (int i = 0; i < rawEvents.Count; i++)
            {
                CampaignEventDto ev = rawEvents[i];
                if (ev == null) continue;
                if (fullReveal || ev.Side == viewer || ev.Side == CampaignSide.Neutral)
                {
                    result.Add(ev);
                    continue;
                }
                if (ev.Kind == "ambush_hidden") continue;
                if (ev.Kind == "ambush_manual" && ev.HeroId == "lv_meng" && state.Map.Theme == PvpBowangDrill.Theme &&
                    state.Squads.Exists(s => s.Side == ev.Side && s.Profile.HeroId == ev.HeroId && s.State == SquadState.AmbushHidden))
                    continue;
                if (ev.Kind == "ambush_manual" && ev.Amount <= 0f && !IsPointInClearVision(viewer, ev.Position, state)) continue;
                if (ev.Kind == "convoy_delivered" && !IsPointInClearVision(viewer, ev.Position, state)) continue;
                result.Add(ev);
            }
            return result;
        }

        private static CampaignSquadDto ToSquadDto(CampaignSquadRuntime sq, bool isOwn)
        {
            return new CampaignSquadDto
            {
                RuntimeId = sq.RuntimeId,
                Side = sq.Side,
                HeroId = sq.Profile.HeroId,
                Name = sq.Profile.Name,
                Faction = sq.Profile.Faction,
                Class = sq.Profile.Class,
                State = sq.State,
                OrderKind = isOwn ? sq.OrderKind : CampaignOrderKind.None,
                TargetNodeId = isOwn ? (sq.TargetNodeId ?? "") : "",
                AmbushSpotId = isOwn ? (sq.AmbushSpotId ?? "") : "",
                Position = sq.Position,
                Health = sq.Health,
                MaxHealth = sq.Profile.MaxHealth,
                Morale = sq.Morale,
                RecoveryRemaining = isOwn ? sq.RecoveryRemaining : 0f,
                OutOfSupply = sq.OutOfSupply,
                Flanked = sq.Flanked,
                InDuel = sq.InDuel,
                DuelTargetId = sq.DuelTargetId,
                ScoutAlertNearby = isOwn && sq.ScoutAlertNearby,
                DamageDealt = sq.DamageDealt,
                RoutsCaused = sq.RoutsCaused
            };
        }

        private static List<CampaignSquadRuntime> FilterSideSquads(List<CampaignSquadRuntime> all, CampaignSide side)
        {
            var list = new List<CampaignSquadRuntime>();
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Side == side) list.Add(all[i]);
            return list;
        }

        private static void AddStratagemCharge(CampaignRuntimeState state, CampaignSide side, float amount)
        {
            float maxC = state.Catalog != null && state.Catalog.Balance != null
                ? state.Catalog.Balance.StratagemMaxCharge
                : 100f;
            if (side == CampaignSide.West)
                state.WestStratagemCharge = Math.Min(maxC, state.WestStratagemCharge + amount);
            else if (side == CampaignSide.East)
                state.EastStratagemCharge = Math.Min(maxC, state.EastStratagemCharge + amount);
        }

        private static int HashContactId(int runtimeId)
        {
            unchecked
            {
                return (int)(((uint)runtimeId * 2654435761u) & 0x7FFFFFFFu);
            }
        }

        private static string EstimateRoughDirection(CampaignSquadRuntime sq, PvpCampaignMapGraph graph)
        {
            if (sq == null || string.IsNullOrEmpty(sq.TargetNodeId) || graph == null) return "HOLD";
            CampaignNodeDef target = graph.GetNode(sq.TargetNodeId);
            if (target == null) return "HOLD";
            return VecToCardinal(target.Position.X - sq.Position.X, target.Position.Y - sq.Position.Y);
        }

        private static string EstimateAuxDirection(CampaignAuxRuntime aux, PvpCampaignMapGraph graph)
        {
            if (aux == null || string.IsNullOrEmpty(aux.TargetNodeId) || graph == null) return "HOLD";
            CampaignNodeDef target = graph.GetNode(aux.TargetNodeId);
            if (target == null) return "HOLD";
            return VecToCardinal(target.Position.X - aux.Position.X, target.Position.Y - aux.Position.Y);
        }

        private static string VecToCardinal(float dx, float dy)
        {
            if (Math.Abs(dx) < 5f && Math.Abs(dy) < 5f) return "HOLD";
            if (Math.Abs(dx) >= Math.Abs(dy)) return dx > 0f ? "E" : "W";
            return dy > 0f ? "S" : "N";
        }
    }
}

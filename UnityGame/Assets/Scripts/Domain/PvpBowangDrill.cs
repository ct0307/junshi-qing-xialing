using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 仅记录演练最近一次真实出手，供表现层消费，不写入网络快照。
    public struct BowangStrike
    {
        public float At;
        public Point2 Target;
        public int TargetSquad;
        public bool Charge;
        public bool Skill;
    }

    // 仅用于本地演练。按模拟时钟计时，排除密筹与暂停，保留交战、减速等途中延误。
    public sealed class BowangMarchRecord
    {
        public readonly float Departure;
        public readonly float Estimate;
        public float Elapsed { get; private set; }
        public bool Arrived { get; private set; }
        private readonly string node;
        private readonly string spot;

        public BowangMarchRecord(CampaignRuntimeState state, CampaignSquadRuntime sq)
        {
            Departure = state.MatchTime;
            float seconds;
            PvpBowangDrill.Measure(state.Graph, sq, null, out seconds);
            Estimate = seconds;
            node = sq.TargetNodeId;
            spot = sq.AmbushSpotId;
            Observe(state.MatchTime, sq);
        }

        public void Observe(float now, CampaignSquadRuntime sq)
        {
            if (Arrived) return;
            Arrived = string.IsNullOrEmpty(spot) ? sq.CurrentNodeId == node :
                sq.AmbushSpotId == spot && sq.State == SquadState.AmbushPrep;
            Elapsed = now - Departure;
        }
    }

    // 道路按七点原型选路。地形改变通行时间，不改变逻辑路长、交锋距离或补给拓扑。
    public static class BowangTerrain
    {
        public const float RunUp = 165f;
        public const float SouthPrep = 1.9f;
        public const float SouthScoutRadius = 170f;
        public const float SouthAlert = 310f;

        public static bool Narrow(string edge)
        {
            return edge == "e_w_s" || edge == "e_e_s" || edge == "e_x_sc";
        }

        public static bool Ridge(string edge)
        {
            return edge == "e_w_n" || edge == "e_e_n" || edge == "e_x_nc";
        }

        public static float MarchScale(string edge, string from, CampaignSquadRuntime squad)
        {
            bool mounted = squad.Profile.Class == SquadClass.Cavalry;
            if (Narrow(edge)) return mounted ? .78f : squad.Profile.IsAmbushSpecialist ? 1f : .94f;
            if (Ridge(edge) && from != "pass_north") return mounted ? .90f : .96f;
            return 1f;
        }

        public static float TransportScale(string edge, string from, string kind)
        {
            // 本阶段保留冲车原有攻营节奏。粮车下坡仍需控速，轻装单位下坡恢复平路速度。
            if (kind == "siege") return 1f;
            if (Narrow(edge)) return kind == "convoy" ? .80f : .95f;
            if (Ridge(edge)) return kind == "convoy" ? .85f : from == "pass_north" ? 1f : .96f;
            return 1f;
        }

        // 双方任一队已在狭道内，或骑兵刚中伏、被夹击，就不能用开阔地冲锋。
        public static float ChargeBonus(CampaignSquadRuntime rider, CampaignSquadRuntime target)
        {
            if (rider.DrillRunUp < RunUp || rider.Flanked || Narrow(rider.CurrentEdgeId) ||
                Narrow(target.CurrentEdgeId) || rider.CurrentNodeId == "pass_south" ||
                target.CurrentNodeId == "pass_south") return 0f;
            return Ridge(rider.CurrentEdgeId) || Ridge(target.CurrentEdgeId) ||
                rider.CurrentNodeId == "pass_north" || target.CurrentNodeId == "pass_north" ? .25f : .45f;
        }

        // 画面中的林带和南弯内侧两片遮挡，以 1280×720 底图坐标定义。
        // 近距离不遮挡，斥候可抵近侦察，不能越过弯内林地透视。
        private static bool AcrossGrove(Point2 a, Point2 b, float x, float y, float radius)
        {
            float scale = PvpBowangDrill.Width / 1280f;
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float cx = x * scale - a.X, cy = y * scale - a.Y;
            float t = (cx * dx + cy * dy) / (dx * dx + dy * dy);
            if (t <= 0 || t >= 1) return false;
            float ox = cx - t * dx, oy = cy - t * dy;
            return ox * ox + oy * oy <= radius * radius * scale * scale;
        }

        private static bool InSouthWoods(Point2 p)
        {
            const float u = PvpBowangDrill.Width / 1280f;
            // 南弯与上通驿站的谷口。西营在林带西北侧，不受林内视距限制。
            return (p.Y >= 430 * u && p.X >= 300 * u && p.X <= 1030 * u) ||
                (p.Y >= 365 * u && p.X >= 650 * u && p.X <= 715 * u);
        }

        public static bool ClearSight(Point2 from, Point2 to, float range, bool scout)
        {
            float d = Point2.Distance(from, to);
            if (d > range) return false;
            if (d <= 120f || (!InSouthWoods(from) && !InSouthWoods(to))) return true;
            if (d > (scout ? 270f : 180f)) return false;
            return !AcrossGrove(from, to, 570, 466, 13) && !AcrossGrove(from, to, 754, 458, 13);
        }

        public static string Hint(string edge, string node, string from)
        {
            if (Narrow(edge) || node == "pass_south") return "南道林弯 · 难展骑阵，宜先探";
            if (Ridge(edge) && from == "pass_north") return "北岗下坡 · 行军恢复，冲锋减弱";
            if (Ridge(edge) || node == "pass_north") return "北岗缓坡 · 行军慢，岗顶望远";
            return "中路开阔 · 骑兵可蓄势冲锋";
        }
    }

    // 只用快照中已辨认的车和公开的道路折线。按弧长还原该段路程，不读对方的命令或路径。
    public struct BowangRamWarning
    {
        public int Count;
        public int Inbound;
        public bool Flank;
        public string Approach;
        public float Remaining;
        public float Health;

        public static BowangRamWarning Observe(CampaignSnapshot snap, PvpCampaignMapGraph graph)
        {
            string home = PvpCampaignMapGraph.CampNodeId(snap.ViewerSide);
            var alert = new BowangRamWarning { Remaining = float.MaxValue };
            foreach (var unit in snap.VisibleAuxUnits)
            {
                if (unit.Side == snap.ViewerSide || unit.Kind != "siege") continue;
                alert.Count++;
                foreach (var edge in graph.GetIncidentEdges(home))
                {
                    float remaining = DistanceOnApproach(edge, home, unit.Position);
                    if (remaining == float.MaxValue) continue;
                    alert.Inbound++;
                    var approach = graph.GetOtherNode(edge, home);
                    if (approach == "pass_north" || approach == "pass_south") alert.Flank = true;
                    if (remaining < alert.Remaining)
                    {
                        alert.Approach = approach;
                        alert.Remaining = remaining;
                        alert.Health = unit.Health;
                    }
                    break;
                }
            }
            return alert;
        }

        // 返回到己营的逻辑路长，未在该路上的车不推测其下一步去向。
        internal static float DistanceOnApproach(CampaignEdgeDef edge, string home, Point2 pos)
        {
            var pts = edge.Waypoints;
            if (pts == null) return float.MaxValue;
            float along = -1f, length = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                Point2 a = pts[i-1], b = pts[i];
                float dx = b.X - a.X, dy = b.Y - a.Y;
                float segment = Point2.Distance(a, b);
                if (segment <= .001f) continue;
                float x = pos.X - a.X, y = pos.Y - a.Y;
                float t = Math.Max(0f, Math.Min(1f, (x * dx + y * dy) / (segment * segment)));
                x -= t * dx;
                y -= t * dy;
                if (x*x + y*y < .01f) along = length + segment * t;
                length += segment;
            }
            if (along < 0 || length <= 0) return float.MaxValue;
            return (edge.NodeA == home ? along : length - along) / length * edge.TravelLength;
        }
    }

    public static class PvpBowangDrill
    {
        public const string Theme = "bowang_drill";
        // 演练专用，正式三图和协议不读取这些系数。
        public const float DamageScale = .56f;
        public const float MoraleScale = .68f;
        public const float SiegeScale = .38f;
        public const float HungryAfter = 8f;
        public const float HungryAttack = .75f;
        public const float GuardScale = .40f;
        public const float AmbushWait = 25f;
        public const float CampScale = .15f;
        public const float AlertRadius = 365f;
        public const float SearchTime = 1.45f;
        public const float Width = 4800f;
        public const float Height = 2700f;

        internal static float SupplyExposure(CampaignSquadRuntime target)
        {
            if (!target.OutOfSupply || target.OutOfSupplyElapsed < HungryAfter) return 1f;
            return target.OutOfSupplyElapsed >= 12f && target.Morale < 30f ? 1.15f * 1.35f : 1.15f;
        }

        // AI 和军令栏共用己方明视野。远处尘烟不能用来判断目标身份。
        public static bool EnemyApproaching(CampaignSnapshot snap, Point2 position)
        {
            foreach (var enemy in snap.VisibleEnemySquads)
                if (Point2.Distance(enemy.Position, position) <= AlertRadius) return true;
            return false;
        }

        public static PvpCampaignCatalog CreateCatalog(PvpCampaignCatalog source, IPvpJsonCodec codec)
        {
            PvpCampaignCatalog copy = codec.Deserialize<PvpCampaignCatalog>(codec.Serialize(source));
            CampaignMapDef map = copy.FindMap("pvp_bowang");
            if (map == null || map.Id != "pvp_bowang") throw new InvalidOperationException("缺少博望古道");
            map.Theme = Theme;
            map.NorthVisionBonus = 65f;
            map.MapResource = "Game/MapsPvp/pvp_bowang_drill";
            map.Name = "博望古道 · 演练";
            copy.MapHash = Theme;
            copy.Balance.Act2StartSeconds = 105;
            copy.Balance.Act3StartSeconds = 270;
            copy.Balance.MaxMatchSeconds = 600;
            copy.Balance.SquadRoutMomentumLoss = 22;
            copy.Balance.OutpostFlipMomentumLoss = 18;
            var g = new PvpCampaignMapGraph(map);
            Place(g, "camp_west", "西军大营", 241, 412);
            Place(g, "camp_east", "东军大营", 1098, 267);
            Place(g, "pass_west_mid", "西前哨", 415, 343);
            Place(g, "pass_east_mid", "东前哨", 854, 297);
            Place(g, "pass_center", "古道驿站", 645, 311);
            Place(g, "pass_north", "北岗", 672, 78);
            Place(g, "pass_south", "南道狭弯", 679, 502);
            Road(g, "e_w_mid", 1000, 270,408, 286,399, 307,376, 325,360, 350,349, 380,343);
            Road(g, "e_e_mid", 1000, 881,296, 925,277, 959,273, 1007,256, 1033,253);
            Road(g, "e_wm_c", 800, 438,339, 482,319, 506,316, 566,322, 603,314);
            Road(g, "e_em_c", 800, 685,314, 727,313, 789,292, 813,292);
            Road(g, "e_w_n", 2180, 121,393, 90,357, 87,301, 125,266, 155,248, 140,206,
                153,185, 222,164, 268,158, 319,148, 352,129, 362,104, 388,98, 474,130, 541,116, 604,111);
            Road(g, "e_e_n", 2180, 724,76, 773,96, 816,92, 866,111, 918,120, 993,102, 1021,108,
                1005,142, 1056,165, 1028,213, 1048,247);
            Road(g, "e_w_s", 2050, 257,437, 248,470, 276,488, 353,491, 384,515, 421,523,
                502,503, 539,464, 569,450, 608,459, 650,497);
            Road(g, "e_e_s", 2050, 706,496, 716,454, 748,441, 838,473, 939,480, 980,464,
                1024,455, 1044,417, 1072,399, 1124,393, 1146,368, 1119,326, 1131,295);
            Road(g, "e_x_nc", 700, 663,111, 678,144, 647,196, 658,244);
            Road(g, "e_x_sc", 650, 690,433, 685,367);
            // 道路变更后重建弧长缓存，确保伏点与部队在同一条曲线上。
            g = new PvpCampaignMapGraph(map);
            Hideout(g, "amb_nw", "西仓林隘", .61f);
            Hideout(g, "amb_ne", "东仓松径", .42f);
            Hideout(g, "amb_sw", "西林竹径", .61f);
            Hideout(g, "amb_se", "弃营东弯", .37f);
            Hideout(g, "amb_xn", "北岗小径", .48f);
            Hideout(g, "amb_xs", "南道谷口", .50f);
            return copy;
        }

        // 首段可能已经走了一部分，最后一段可能停在路中的伏位。按实际路径逐段采样预览点。
        public static float Measure(PvpCampaignMapGraph graph, CampaignSquadRuntime squad, List<Point2> dots)
        {
            float seconds;
            return Measure(graph, squad, dots, out seconds);
        }

        public static float Measure(PvpCampaignMapGraph graph, CampaignSquadRuntime squad, List<Point2> dots,
            out float seconds)
        {
            seconds = 0;
            if (dots != null) dots.Clear();
            if (squad.State != SquadState.Marching && squad.State != SquadState.Retreating) return 0f;
            CampaignAmbushSpotDef spot = graph.GetAmbushSpot(squad.AmbushSpotId);
            List<string> path = squad.PlannedNodePath;
            float length = 0f;
            int start = 0;
            CampaignEdgeDef current = graph.GetEdge(squad.CurrentEdgeId);
            if (current != null)
            {
                string next = graph.GetOtherNode(current, squad.EdgeFromNodeId);
                length = Segment(graph, current, squad.EdgeProgress, next, spot, dots);
                seconds = SegmentSeconds(graph, current, squad.EdgeFromNodeId, squad, length);
                if (spot != null && spot.EdgeId == current.Id) return length;
                start = path.IndexOf(next);
                if (start < 0) return length;
            }
            for (int i = start; i + 1 < path.Count; i++)
            {
                CampaignEdgeDef edge = graph.FindEdgeBetween(path[i], path[i + 1]);
                float part = Segment(graph, edge, edge.NodeA == path[i] ? 0f : 1f, path[i + 1], spot, dots);
                length += part;
                seconds += SegmentSeconds(graph, edge, path[i], squad, part);
                if (spot != null && spot.EdgeId == edge.Id) break;
            }
            return length;
        }

        private static float SegmentSeconds(PvpCampaignMapGraph graph, CampaignEdgeDef edge, string from,
            CampaignSquadRuntime sq, float length)
        {
            float scale = graph.Map.Theme == Theme ? BowangTerrain.MarchScale(edge.Id, from, sq) : 1f;
            return length / (sq.Profile.MoveSpeed * scale);
        }

        private static float Segment(PvpCampaignMapGraph graph, CampaignEdgeDef edge, float from,
            string next, CampaignAmbushSpotDef spot, List<Point2> dots)
        {
            float to = spot != null && spot.EdgeId == edge.Id ? spot.EdgeT : next == edge.NodeA ? 0f : 1f;
            float distance = Math.Abs(to - from) * edge.TravelLength;
            if (dots != null)
            {
                int count = (int)Math.Ceiling(distance / 42f);
                for (int i = 0; i < count; i++)
                    dots.Add(graph.SampleEdgePosition(edge, from + (to - from) * i / count));
            }
            return distance;
        }

        private static Point2 OnMap(int x, int y)
        {
            return new Point2(x * Width / 1280f, y * Height / 720f);
        }

        private static void Place(PvpCampaignMapGraph g, string id, string name, int x, int y)
        {
            CampaignNodeDef node = g.GetNode(id);
            node.Position = OnMap(x, y);
            node.Name = name;
        }

        private static void Road(PvpCampaignMapGraph g, string id, float length, params int[] coords)
        {
            CampaignEdgeDef edge = g.GetEdge(id);
            edge.TravelLength = length;
            edge.Waypoints.Clear();
            edge.Waypoints.Add(g.GetNode(edge.NodeA).Position);
            for (int i = 0; i < coords.Length; i += 2) edge.Waypoints.Add(OnMap(coords[i], coords[i + 1]));
            edge.Waypoints.Add(g.GetNode(edge.NodeB).Position);
        }

        private static void Hideout(PvpCampaignMapGraph g, string id, string name, float t)
        {
            CampaignAmbushSpotDef spot = g.GetAmbushSpot(id);
            spot.Name = name;
            spot.EdgeT = t;
            spot.Position = g.SampleEdgePosition(g.GetEdge(spot.EdgeId), t);
        }
    }
}

using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed class SupplyNetworkResult
    {
        public HashSet<string> ConnectedNodes = new HashSet<string>(StringComparer.Ordinal);
        public List<string> SuppliedEdgeIds = new List<string>();
        public List<string> CutEdgeIds = new List<string>();
    }

    // 7 节点·10 边·6 伏点战略图索引、弧长插值、Dijkstra 寻路与实时粮道 BFS。
    public sealed class PvpCampaignMapGraph
    {
        private readonly CampaignMapDef mapDef;
        private readonly Dictionary<string, CampaignNodeDef> nodes = new Dictionary<string, CampaignNodeDef>(StringComparer.Ordinal);
        private readonly Dictionary<string, CampaignEdgeDef> edges = new Dictionary<string, CampaignEdgeDef>(StringComparer.Ordinal);
        private readonly Dictionary<string, CampaignAmbushSpotDef> ambushes = new Dictionary<string, CampaignAmbushSpotDef>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<CampaignEdgeDef>> adjacency = new Dictionary<string, List<CampaignEdgeDef>>(StringComparer.Ordinal);
        private readonly Dictionary<string, float[]> edgeCumulativeLengths = new Dictionary<string, float[]>(StringComparer.Ordinal);

        public CampaignMapDef Map { get { return mapDef; } }

        public PvpCampaignMapGraph(CampaignMapDef map)
        {
            if (map == null) throw new ArgumentNullException("map");
            mapDef = map;

            if (map.Nodes != null)
            {
                for (int i = 0; i < map.Nodes.Count; i++)
                {
                    CampaignNodeDef n = map.Nodes[i];
                    if (n == null || string.IsNullOrEmpty(n.Id)) continue;
                    nodes[n.Id] = n;
                    adjacency[n.Id] = new List<CampaignEdgeDef>();
                }
            }

            if (map.Edges != null)
            {
                for (int i = 0; i < map.Edges.Count; i++)
                {
                    CampaignEdgeDef e = map.Edges[i];
                    if (e == null || string.IsNullOrEmpty(e.Id)) continue;
                    edges[e.Id] = e;
                    if (adjacency.ContainsKey(e.NodeA)) adjacency[e.NodeA].Add(e);
                    if (adjacency.ContainsKey(e.NodeB)) adjacency[e.NodeB].Add(e);
                    edgeCumulativeLengths[e.Id] = BuildCumulativeLengths(e);
                }
            }

            if (map.AmbushSpots != null)
            {
                for (int i = 0; i < map.AmbushSpots.Count; i++)
                {
                    CampaignAmbushSpotDef a = map.AmbushSpots[i];
                    if (a == null || string.IsNullOrEmpty(a.Id)) continue;
                    ambushes[a.Id] = a;
                }
            }
        }

        public static string CampNodeId(CampaignSide side)
        {
            return side == CampaignSide.East ? "camp_east" : "camp_west";
        }

        public static CampaignSide OppositeSide(CampaignSide side)
        {
            if (side == CampaignSide.West) return CampaignSide.East;
            if (side == CampaignSide.East) return CampaignSide.West;
            return CampaignSide.Neutral;
        }

        public CampaignNodeDef GetNode(string nodeId)
        {
            CampaignNodeDef n;
            return !string.IsNullOrEmpty(nodeId) && nodes.TryGetValue(nodeId, out n) ? n : null;
        }

        public CampaignEdgeDef GetEdge(string edgeId)
        {
            CampaignEdgeDef e;
            return !string.IsNullOrEmpty(edgeId) && edges.TryGetValue(edgeId, out e) ? e : null;
        }

        public CampaignAmbushSpotDef GetAmbushSpot(string ambushId)
        {
            CampaignAmbushSpotDef a;
            return !string.IsNullOrEmpty(ambushId) && ambushes.TryGetValue(ambushId, out a) ? a : null;
        }

        public List<CampaignEdgeDef> GetIncidentEdges(string nodeId)
        {
            List<CampaignEdgeDef> list;
            return !string.IsNullOrEmpty(nodeId) && adjacency.TryGetValue(nodeId, out list)
                ? list
                : new List<CampaignEdgeDef>();
        }

        public CampaignEdgeDef FindEdgeBetween(string nodeA, string nodeB)
        {
            List<CampaignEdgeDef> list = GetIncidentEdges(nodeA);
            for (int i = 0; i < list.Count; i++)
            {
                if (GetOtherNode(list[i], nodeA) == nodeB) return list[i];
            }
            return null;
        }

        public string GetOtherNode(CampaignEdgeDef edge, string fromNodeId)
        {
            if (edge == null) return "";
            if (edge.NodeA == fromNodeId) return edge.NodeB;
            if (edge.NodeB == fromNodeId) return edge.NodeA;
            return "";
        }

        public Point2 SampleEdgePosition(CampaignEdgeDef edge, float t)
        {
            if (edge == null) return new Point2(0f, 0f);
            float clamped = t < 0f ? 0f : (t > 1f ? 1f : t);
            List<Point2> pts = edge.Waypoints;
            if (pts == null || pts.Count == 0)
            {
                CampaignNodeDef na = GetNode(edge.NodeA);
                CampaignNodeDef nb = GetNode(edge.NodeB);
                if (na == null || nb == null) return new Point2(0f, 0f);
                return new Point2(
                    na.Position.X + (nb.Position.X - na.Position.X) * clamped,
                    na.Position.Y + (nb.Position.Y - na.Position.Y) * clamped);
            }
            if (pts.Count == 1) return pts[0];

            float[] cum;
            if (!edgeCumulativeLengths.TryGetValue(edge.Id, out cum) || cum.Length != pts.Count)
                cum = BuildCumulativeLengths(edge);

            float total = cum[cum.Length - 1];
            if (total <= 0.001f) return pts[0];

            float targetDist = total * clamped;
            for (int i = 1; i < cum.Length; i++)
            {
                if (targetDist <= cum[i] || i == cum.Length - 1)
                {
                    float segStart = cum[i - 1];
                    float segLen = cum[i] - segStart;
                    float frac = segLen > 0.0001f ? (targetDist - segStart) / segLen : 0f;
                    Point2 a = pts[i - 1];
                    Point2 b = pts[i];
                    return new Point2(a.X + (b.X - a.X) * frac, a.Y + (b.Y - a.Y) * frac);
                }
            }
            return pts[pts.Count - 1];
        }

        public float SampleEdgeProgressForNode(CampaignEdgeDef edge, string fromNodeId, float travelRatioFromNode)
        {
            float r = travelRatioFromNode < 0f ? 0f : (travelRatioFromNode > 1f ? 1f : travelRatioFromNode);
            if (edge == null) return 0f;
            return edge.NodeA == fromNodeId ? r : (1f - r);
        }

        public float GetPathLength(IList<string> path)
        {
            if (path == null || path.Count < 2) return 0f;
            float total = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                CampaignEdgeDef e = FindEdgeBetween(path[i - 1], path[i]);
                if (e != null) total += e.TravelLength;
            }
            return total;
        }

        public List<string> FindNodePath(
            string fromNodeId,
            string toNodeId,
            bool allowShortcuts,
            HashSet<string> blockedEdges,
            HashSet<string> blockedNodes)
        {
            var empty = new List<string>();
            if (string.IsNullOrEmpty(fromNodeId) || string.IsNullOrEmpty(toNodeId)) return empty;
            if (!nodes.ContainsKey(fromNodeId) || !nodes.ContainsKey(toNodeId)) return empty;
            if (fromNodeId == toNodeId)
            {
                empty.Add(fromNodeId);
                return empty;
            }

            var dist = new Dictionary<string, float>(StringComparer.Ordinal);
            var prev = new Dictionary<string, string>(StringComparer.Ordinal);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in nodes.Keys) dist[id] = float.MaxValue;
            dist[fromNodeId] = 0f;

            while (visited.Count < nodes.Count)
            {
                string best = null;
                float bestDist = float.MaxValue;
                foreach (KeyValuePair<string, float> kv in dist)
                {
                    if (visited.Contains(kv.Key)) continue;
                    if (kv.Value < bestDist)
                    {
                        bestDist = kv.Value;
                        best = kv.Key;
                    }
                }
                if (best == null || bestDist >= float.MaxValue * 0.5f) break;
                if (best == toNodeId) break;
                visited.Add(best);

                List<CampaignEdgeDef> inc = adjacency[best];
                for (int i = 0; i < inc.Count; i++)
                {
                    CampaignEdgeDef e = inc[i];
                    if (!allowShortcuts && e.IsShortcut) continue;
                    if (blockedEdges != null && blockedEdges.Contains(e.Id)) continue;
                    string next = GetOtherNode(e, best);
                    if (visited.Contains(next)) continue;
                    if (blockedNodes != null && blockedNodes.Contains(next) && next != fromNodeId && next != toNodeId)
                        continue;

                    float nd = bestDist + Math.Max(1f, e.TravelLength);
                    if (nd < dist[next])
                    {
                        dist[next] = nd;
                        prev[next] = best;
                    }
                }
            }

            if (!prev.ContainsKey(toNodeId)) return empty;

            var result = new List<string>();
            string cur = toNodeId;
            while (!string.IsNullOrEmpty(cur))
            {
                result.Add(cur);
                if (cur == fromNodeId) break;
                string parent;
                if (!prev.TryGetValue(cur, out parent)) return empty;
                cur = parent;
            }
            result.Reverse();
            return result;
        }

        public SupplyNetworkResult ComputeSupplyNetwork(
            CampaignSide side,
            Dictionary<string, CampaignSide> nodeOwners,
            HashSet<string> contestedNodes,
            HashSet<string> blockedEdges)
        {
            var res = new SupplyNetworkResult();
            if (side != CampaignSide.West && side != CampaignSide.East) return res;

            string campId = CampNodeId(side);
            if (!nodes.ContainsKey(campId)) return res;

            var queue = new Queue<string>();
            res.ConnectedNodes.Add(campId);
            queue.Enqueue(campId);

            while (queue.Count > 0)
            {
                string cur = queue.Dequeue();
                List<CampaignEdgeDef> inc = adjacency[cur];
                for (int i = 0; i < inc.Count; i++)
                {
                    CampaignEdgeDef e = inc[i];
                    if (e.IsShortcut) continue;
                    if (blockedEdges != null && blockedEdges.Contains(e.Id)) continue;

                    string next = GetOtherNode(e, cur);
                    if (res.ConnectedNodes.Contains(next)) continue;

                    CampaignSide owner;
                    if (nodeOwners == null || !nodeOwners.TryGetValue(next, out owner) || owner != side)
                        continue;
                    if (contestedNodes != null && contestedNodes.Contains(next))
                        continue;

                    res.ConnectedNodes.Add(next);
                    queue.Enqueue(next);
                }
            }

            if (mapDef.Edges != null)
            {
                for (int i = 0; i < mapDef.Edges.Count; i++)
                {
                    CampaignEdgeDef e = mapDef.Edges[i];
                    if (e == null || e.IsShortcut) continue;

                    bool aConn = res.ConnectedNodes.Contains(e.NodeA);
                    bool bConn = res.ConnectedNodes.Contains(e.NodeB);
                    bool isBlocked = blockedEdges != null && blockedEdges.Contains(e.Id);
                    CampaignSide ownerA = CampaignSide.Neutral;
                    CampaignSide ownerB = CampaignSide.Neutral;
                    if (nodeOwners != null)
                    {
                        nodeOwners.TryGetValue(e.NodeA, out ownerA);
                        nodeOwners.TryGetValue(e.NodeB, out ownerB);
                    }

                    if (aConn && bConn && !isBlocked)
                    {
                        res.SuppliedEdgeIds.Add(e.Id);
                    }
                    else if ((ownerA == side && ownerB == side) ||
                             (isBlocked && (aConn || bConn) && (ownerA == side || ownerB == side)) ||
                             ((ownerA == side && !aConn) || (ownerB == side && !bConn)))
                    {
                        // 仅将与己方要隘相关的断连主道标为断粮告警线，避免把纯敌方后方线画红。
                        if ((ownerA == side || ownerB == side) && (aConn || bConn || (ownerA == side && ownerB == side)))
                            res.CutEdgeIds.Add(e.Id);
                    }
                }
            }

            return res;
        }

        private static float[] BuildCumulativeLengths(CampaignEdgeDef edge)
        {
            List<Point2> pts = edge.Waypoints;
            if (pts == null || pts.Count == 0) return new float[0];
            var cum = new float[pts.Count];
            cum[0] = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                cum[i] = cum[i - 1] + Point2.Distance(pts[i - 1], pts[i]);
            }
            return cum;
        }
    }
}

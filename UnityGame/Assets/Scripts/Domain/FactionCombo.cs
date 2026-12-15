using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        public bool FactionComboEnabled { get { return FactionEnabled && level.FactionCombo != null && level.FactionCombo.Enabled; } }
        private static readonly string[] ComboFactions = { "shu", "wei", "wu", "qun" };
        private readonly Dictionary<string, float> nextComboAt = new Dictionary<string, float>();

        public static string GetFactionComboTitle(string faction)
        {
            if (faction == "shu") return "蜀 · 桃园合击";
            if (faction == "wei") return "魏 · 虎豹骑";
            if (faction == "wu") return "吴 · 火船";
            if (faction == "qun") return "群 · 乱世惊雷";
            return "";
        }

        public int GetFactionComboTier(string faction)
        {
            if (!FactionComboEnabled) return 0;
            return FactionRules.GetTier(GetFactionComboMembers(faction).Count);
        }

        public List<HeroUnit> GetFactionComboMembers(string faction)
        {
            var result = new List<HeroUnit>();
            if (!FactionComboEnabled || !FactionRules.IsKnown(faction)) return result;
            float maxDist = level.FactionCombo.ProximityDistance * (1f + modifiers.FactionComboDistanceAdd);
            if (faction == "qun")
            {
                foreach (HeroUnit h in Heroes)
                    if (h.Definition.Faction == "qun" && FactionRules.IsIsolated(h, Heroes)) result.Add(h);
                return result;
            }
            var sameFaction = new List<HeroUnit>();
            foreach (HeroUnit h in Heroes)
                if (h.Definition.Faction == faction) sameFaction.Add(h);
            for (int i = 0; i < sameFaction.Count; i++)
            {
                bool linked = false;
                for (int j = 0; j < sameFaction.Count; j++)
                {
                    if (i != j && Point2.Distance(sameFaction[i].Position, sameFaction[j].Position) <= maxDist)
                    { linked = true; break; }
                }
                if (linked) result.Add(sameFaction[i]);
            }
            return result;
        }

        public int PreviewFactionCombo(HeroDefinition candidate, Point2 position, int ignoreSlotId, out List<Point2> partnerPositions)
        {
            partnerPositions = new List<Point2>();
            if (!FactionComboEnabled || candidate == null || !FactionRules.IsKnown(candidate.Faction)) return 0;
            float maxDist = level.FactionCombo.ProximityDistance * (1f + modifiers.FactionComboDistanceAdd);
            var simulated = new List<HeroUnit>();
            foreach (HeroUnit h in Heroes)
                if (h.SlotId != ignoreSlotId) simulated.Add(h);
            var ghost = new HeroUnit { Definition = candidate, SlotId = -999, Position = position };
            simulated.Add(ghost);

            if (candidate.Faction == "qun")
            {
                if (!FactionRules.IsIsolated(ghost, simulated)) return 0;
                int qunCount = 1;
                foreach (HeroUnit h in simulated)
                {
                    if (h == ghost || h.Definition.Faction != "qun") continue;
                    if (FactionRules.IsIsolated(h, simulated))
                    {
                        qunCount++;
                        partnerPositions.Add(h.Position);
                    }
                }
                return FactionRules.GetTier(qunCount);
            }

            var same = new List<HeroUnit>();
            foreach (HeroUnit h in simulated)
                if (h.Definition.Faction == candidate.Faction) same.Add(h);
            int validCount = 0;
            for (int i = 0; i < same.Count; i++)
            {
                bool linked = false;
                for (int j = 0; j < same.Count; j++)
                {
                    if (i != j && Point2.Distance(same[i].Position, same[j].Position) <= maxDist)
                    {
                        linked = true;
                        if (same[i] == ghost) partnerPositions.Add(same[j].Position);
                    }
                }
                if (linked) validCount++;
            }
            return partnerPositions.Count == 0 ? 0 : FactionRules.GetTier(validCount);
        }

        private void AdvanceFactionCombos()
        {
            if (!FactionComboEnabled) return;
            FactionComboDefinition cfg = level.FactionCombo;
            for (int f = 0; f < ComboFactions.Length; f++)
            {
                string faction = ComboFactions[f];
                List<HeroUnit> members = GetFactionComboMembers(faction);
                int tier = FactionRules.GetTier(members.Count);
                if (tier == 0)
                {
                    nextComboAt.Remove(faction);
                    continue;
                }
                float cd = (tier >= 4 ? cfg.FourHeroCooldown : cfg.TwoHeroCooldown) * modifiers.GetFactionComboCooldownMultiplier();
                float due;
                if (!nextComboAt.TryGetValue(faction, out due))
                {
                    nextComboAt[faction] = Time + Math.Min(2.5f, cd * 0.4f);
                    continue;
                }
                if (Time + 0.0001f < due) continue;
                if (Enemies.Count == 0) { nextComboAt[faction] = Time + 0.5f; continue; }

                if (ExecuteFactionCombo(faction, tier, members))
                    nextComboAt[faction] = Time + cd;
                else
                    nextComboAt[faction] = Time + 0.5f;
            }
        }

        private bool ExecuteFactionCombo(string faction, int tier, List<HeroUnit> members)
        {
            if (members.Count < 2 || Enemies.Count == 0) return false;
            FactionComboDefinition cfg = level.FactionCombo;
            float tierScale = tier >= 4 ? cfg.FourHeroScale : cfg.TwoHeroScale;
            float baseSum = 0f;
            var memberPositions = new Point2[members.Count];
            for (int i = 0; i < members.Count; i++)
            {
                baseSum += BaseDamage(members[i], members[i].Level);
                memberPositions[i] = members[i].Position;
            }
            HeroUnit leader = members[0];
            Point2 strikeTarget = leader.Position;

            if (faction == "shu")
            {
                EnemyUnit strongest = null;
                for (int i = 0; i < Enemies.Count; i++)
                    if (Enemies[i].Health > 0 && (strongest == null || Enemies[i].Health > strongest.Health))
                        strongest = Enemies[i];
                if (strongest == null) return false;
                strikeTarget = strongest.Position;
                Damage(leader, strongest, baseSum * 1.4f * tierScale * modifiers.GetFactionComboDamageMultiplier("shu"), false);
            }
            else if (faction == "wei")
            {
                EnemyUnit target = Enemies[0];
                strikeTarget = target.Position;
                Point2 dir = FindNearestRouteDirection(target.Position);
                float halfLen = tier >= 4 ? 220f : 150f;
                Point2 lineA = new Point2(target.Position.X - dir.X * halfLen, target.Position.Y - dir.Y * halfLen);
                Point2 lineB = new Point2(target.Position.X + dir.X * halfLen, target.Position.Y + dir.Y * halfLen);
                float hitDmg = baseSum * 0.9f * tierScale * modifiers.GetFactionComboDamageMultiplier("wei");
                float weiWidth = (tier >= 4 ? 75f : 58f) * (1f + modifiers.FactionComboWeiRadiusAdd);
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && SegmentDistance2D(e.Position, lineA, lineB) <= weiWidth)
                        Damage(leader, e, hitDmg, false);
            }
            else if (faction == "wu")
            {
                strikeTarget = FindDensestEnemyPosition();
                int fireId = ++nextEffectId;
                float dps = baseSum * 0.45f * tierScale * modifiers.GetFactionComboDamageMultiplier("wu");
                float wuFireDur = (tier >= 4 ? 4.0f : 3.0f) * (1f + modifiers.BurnDurationAdd);
                fires.Add(new FireArea
                {
                    Id = fireId,
                    Position = strikeTarget,
                    Owner = leader,
                    Damage = dps,
                    Until = Time + wuFireDur,
                    Route = null,
                    Embers = tier >= 4
                });
                Emit("fire", leader.Definition.Id, strikeTarget, strikeTarget, wuFireDur, "吴军火船", 0);
            }
            else if (faction == "qun")
            {
                strikeTarget = members[members.Count - 1].Position;
                float hitDmg = baseSum * 0.85f * tierScale * modifiers.GetFactionComboDamageMultiplier("qun");
                var hitIds = new HashSet<int>();
                for (int a = 0; a < members.Count; a++)
                {
                    for (int b = a + 1; b < members.Count; b++)
                    {
                        foreach (EnemyUnit e in Enemies.ToArray())
                        {
                            if (e.Health > 0 && !hitIds.Contains(e.Id) && SegmentDistance2D(e.Position, members[a].Position, members[b].Position) <= 85f)
                            {
                                hitIds.Add(e.Id);
                                Damage(leader, e, hitDmg, false);
                            }
                        }
                    }
                }
            }

            BattleEvent evt = Emit("faction_combo", faction, leader.Position, strikeTarget, tier, GetFactionComboTitle(faction));
            evt.FactionTier = tier;
            evt.RelatedPositions = memberPositions;
            OnTacticFactionComboTriggered();
            return true;
        }

        private Point2 FindNearestRouteDirection(Point2 origin)
        {
            float best = float.MaxValue;
            Point2 bestDir = new Point2(1f, 0f);
            foreach (RouteDefinition route in level.Routes)
            {
                for (int i = 1; i < route.Points.Count; i++)
                {
                    Point2 a = route.Points[i - 1], b = route.Points[i];
                    float d = SegmentDistance2D(origin, a, b);
                    if (d < best)
                    {
                        best = d;
                        float len = Math.Max(0.001f, Point2.Distance(a, b));
                        bestDir = new Point2((b.X - a.X) / len, (b.Y - a.Y) / len);
                    }
                }
            }
            return bestDir;
        }

        private static float SegmentDistance2D(Point2 p, Point2 a, Point2 b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float sq = dx * dx + dy * dy;
            float t = sq < 0.0001f ? 0f : Math.Max(0f, Math.Min(1f, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / sq));
            float cx = p.X - (a.X + dx * t), cy = p.Y - (a.Y + dy * t);
            return (float)Math.Sqrt(cx * cx + cy * cy);
        }
    }
}

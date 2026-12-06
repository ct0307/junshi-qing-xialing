using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 距离采用地面投影尺度，保证屏幕上的底座与操作空间；战斗射程仍使用原逻辑距离。
    public static class DeploymentRules
    {
        public static bool Active(LevelDefinition level) { return level.Deployment != null && level.Deployment.Enabled; }
        public static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
        public static float Distance(Point2 a, Point2 b, float projectionY)
        { float x = a.X - b.X, y = (a.Y - b.Y) * projectionY; return (float)Math.Sqrt(x * x + y * y); }

        public static bool ValidDefinition(DeploymentDefinition grid)
        {
            bool valid = grid != null && grid.Enabled && Finite(grid.Minimum.X) && Finite(grid.Minimum.Y) &&
                Finite(grid.Maximum.X) && Finite(grid.Maximum.Y) && grid.Maximum.X > grid.Minimum.X &&
                grid.Maximum.Y > grid.Minimum.Y && Finite(grid.Step) && grid.Step >= 20 &&
                Finite(grid.RoadClearance) && grid.RoadClearance >= 50 &&
                Finite(grid.UnitSeparation) && grid.UnitSeparation >= 100 &&
                Finite(grid.ProjectionY) && grid.ProjectionY > 0 && grid.ProjectionY <= 1;
            if (!valid) return false;
            if (grid.BlockedAreas != null) foreach (DeploymentBlock block in grid.BlockedAreas)
                if (block == null || !Finite(block.Minimum.X) || !Finite(block.Minimum.Y) ||
                    !Finite(block.Maximum.X) || !Finite(block.Maximum.Y) ||
                    block.Maximum.X <= block.Minimum.X || block.Maximum.Y <= block.Minimum.Y) return false;
            return true;
        }

        public static bool IsLegal(LevelDefinition level, Point2 point)
        {
            if (!Finite(point.X) || !Finite(point.Y)) return false;
            DeploymentDefinition grid = level.Deployment;
            if (!Active(level)) return true;
            if (!ValidDefinition(grid) || point.X < grid.Minimum.X || point.X > grid.Maximum.X ||
                point.Y < grid.Minimum.Y || point.Y > grid.Maximum.Y) return false;
            if (grid.BlockedAreas != null) foreach (DeploymentBlock block in grid.BlockedAreas)
                if (point.X >= block.Minimum.X && point.X <= block.Maximum.X && point.Y >= block.Minimum.Y && point.Y <= block.Maximum.Y) return false;
            float column = (point.X - grid.Minimum.X) / grid.Step, row = (point.Y - grid.Minimum.Y) / grid.Step;
            if (Math.Abs(column - Math.Round(column)) > .001 || Math.Abs(row - Math.Round(row)) > .001) return false;
            foreach (RouteDefinition route in level.Routes) {
                for (int i = 1; i < route.Points.Count; i++)
                    if (SegmentDistance(point, route.Points[i - 1], route.Points[i], grid.ProjectionY) < grid.RoadClearance - .01f) return false;
                if (route.Points.Count > 0 && Distance(point, route.Points[route.Points.Count - 1], grid.ProjectionY) < 120) return false;
            }
            return true;
        }

        public static float SegmentDistance(Point2 point, Point2 a, Point2 b, float scale)
        {
            float dx = b.X - a.X, dy = (b.Y - a.Y) * scale;
            float px = point.X - a.X, py = (point.Y - a.Y) * scale;
            float square = dx * dx + dy * dy;
            float fraction = square < .0001f ? 0 : Math.Max(0, Math.Min(1, (px * dx + py * dy) / square));
            float x = px - dx * fraction, y = py - dy * fraction;
            return (float)Math.Sqrt(x * x + y * y);
        }

        public static int FindNearest(LevelDefinition level, Point2 point)
        {
            if (!Active(level) || !Finite(point.X) || !Finite(point.Y)) return -1;
            return FindNearestSlot(level, point, level.Deployment.Step * .72f);
        }

        public static int FindNearestSlot(LevelDefinition level, Point2 point, float maxDistance)
        {
            if (level == null || level.Slots == null || !Finite(point.X) || !Finite(point.Y) || !Finite(maxDistance) || maxDistance <= 0) return -1;
            float projectionY = Active(level) ? level.Deployment.ProjectionY : 0.828f;
            float best = maxDistance;
            int result = -1;
            foreach (SlotDefinition slot in level.Slots)
            {
                if (slot == null) continue;
                float distance = Distance(point, slot.Position, projectionY);
                if (distance < best || (Math.Abs(distance - best) < .001f && slot.Id < result)) { best = distance; result = slot.Id; }
            }
            return result;
        }

        public static bool IsAvailable(LevelDefinition level, Point2 point, IList<HeroUnit> heroes, int ignoreSlot)
        {
            if (!IsLegal(level, point)) return false;
            if (!Active(level)) return true;
            foreach (HeroUnit hero in heroes)
                if (hero.SlotId != ignoreSlot && Distance(point, hero.Position, level.Deployment.ProjectionY) < level.Deployment.UnitSeparation - .01f) return false;
            return true;
        }
    }
}

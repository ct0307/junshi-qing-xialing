using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        private RectTransform frontTroops;

        private bool CoordinatedBattle
        {
            get { return Session != null && IsV2 && draft != null && draft.Roster.Count >= 3; }
        }

        // 两层使用同一逻辑坐标。只在穿越阵位边界时换层，脚点、选中框和预警不随受击移动。
        private void SortByPost(Troop troop, Vector2 foot)
        {
            if (!frontTroops) return;
            bool wasFront = troop.Root.parent == frontTroops;
            bool front = false;
            float padding = wasFront ? 12 : 0;
            float halfWidth = troop.Figure.rectTransform.sizeDelta.x * .5f;
            for (int k = 0; k < Session.Heroes.Count; k++)
            {
                Vector2 post = Spot(Session.Heroes[k].Position);
                float depth = foot.y - post.y;
                if (Mathf.Abs(foot.x-post.x) > 190 + halfWidth + padding ||
                    depth < -padding || depth > troop.Scale + 40 + padding) continue;
                // 高大的敌将只在脚点拉开后前置，避免罩住守将面部。
                if (troop.Unit.Definition.IsBoss && depth < troop.Scale*.62f-padding) continue;
                front = true;
                break;
            }
            if (front == wasFront) return;
            var target = front ? frontTroops : troopLayer;
            troop.Root.SetParent(target,false);
            if (troop.Unit.Definition.IsBoss) return;
            int index = troop.Root.GetSiblingIndex();
            foreach (var other in troops.Values)
            {
                if (other == troop || other.Root.parent != target) continue;
                if (other.Unit.Definition.IsBoss || other.Unit.V2LaneOffset > troop.Unit.V2LaneOffset)
                    index = Mathf.Min(index,other.Root.GetSiblingIndex());
            }
            troop.Root.SetSiblingIndex(index);
        }

        private enum Weight { Brush, Light, Solid, Heavy }

        // 绝技只在主拍给足分量，连弩、箭雨和范围擦伤不能逐个触发重击。
        private static Weight StrikeWeight(Contact c)
        {
            if (!c.Main) return c.Route > 0 ? Weight.Light : Weight.Brush;
            int h = c.Hero;
            bool second = c.Route == 2;
            if (c.Route == 0)
                return h == 0 || h == 3 || h == 7 || h == 8 || h == 11 || h == 13 ? Weight.Solid : Weight.Light;
            if (second && (h == 0 || h == 7 || h == 1))
                return c.Last ? Weight.Heavy : Weight.Light;
            if (c.Order != 0) return Weight.Light;
            if (second && (h == 8 || h == 10 || h == 11 || h == 14) ||
                !second && (h == 5 || h == 13)) return Weight.Heavy;
            if (h == 5 || h == 14 || h == 6 || h == 13) return Weight.Light;
            return Weight.Solid;
        }

        private void ReactToStrike(Troop s, Weight weight, float direction, int hero = -1)
        {
            // 保留较强冲击的定格和回弹，副段的伤害与跳字已独立结算。
            if (playTime < s.ResistUntil && s.Impact >= weight) return;
            bool heavy = weight == Weight.Heavy;
            bool solid = weight == Weight.Solid;
            bool light = weight == Weight.Light;
            float speed = Mathf.Sqrt(V2SpeedFactor);
            float duration = (heavy ? .208f : solid ? .143f : light ? .093f : .065f) / speed;
            float hold = (heavy ? .056f : solid ? .028f : 0) / speed;
            float kick = heavy ? 12 : solid ? 6 : light ? 3 : 1.5f;
            s.Impact = weight;
            s.ResistUntil = playTime + (heavy ? .106f : solid ? .064f : .025f) / speed;
            s.HitDuration = duration;
            s.Red = playTime + duration;
            s.HitFire = false;
            s.HitDir = new Vector2(direction, heavy ? (hero == 13 || hero == 7 ? .34f : -.44f) : -.16f).normalized;
            s.HitPush = ReduceFlash ? 0 : kick;
            s.LockEnd = playTime + (ReduceFlash ? 0 : hold);
            s.HitUntil = ReduceFlash || weight < Weight.Solid ? 0 : playTime + (heavy ? .061f : .035f) / speed;
        }

        // 落点相邻的火花共用一次主爆点，独立记录每次伤害，副光不截断主弹道。
        private struct ImpactSpot
        {
            public Vector2 Position;
            public float Until;
            public Weight Strength;
        }
        private readonly ImpactSpot[] impactSpots = new ImpactSpot[24];
        private int impactCursor;

        private bool ClaimImpact(Vector2 at, Weight weight)
        {
            if (!CoordinatedBattle) return true;
            // 仅给远离主爆点的边缘目标补一个小火星，保留横扫的宽度。
            int slot = -1;
            for (int j = 0; j < impactSpots.Length; j++)
            {
                ImpactSpot mark = impactSpots[j];
                if (mark.Until <= playTime || (mark.Position-at).sqrMagnitude > 104*104) continue;
                if (mark.Strength >= weight) return false;
                slot = j;
                break;
            }
            if (slot < 0)
            {
                slot = impactCursor;
                impactCursor = (impactCursor + 1) % impactSpots.Length;
            }
            impactSpots[slot] = new ImpactSpot { Position=at, Strength=weight, Until=playTime+.123f/Mathf.Sqrt(V2SpeedFactor) };
            return true;
        }
    }
}

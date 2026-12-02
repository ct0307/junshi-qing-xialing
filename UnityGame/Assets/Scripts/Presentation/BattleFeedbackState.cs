using System;
using System.Collections.Generic;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 只聚合真实事件，不依赖渲染帧、音频或对象池，也不改变战斗规则。
    public sealed class BattleFeedbackState
    {
        private readonly HashSet<int> defeated = new HashSet<int>();
        private readonly float window;
        private readonly bool rolling;
        private readonly int[] thresholds;
        private float until, lastAt = -1;
        private int count, windowId;
        private bool expiredReported;
        private Point2 sum;

        public Point2 LastCenter
        {
            get { return count > 0 ? new Point2(sum.X / count, sum.Y / count) : sum; }
        }

        public BattleFeedbackState(float window) : this(window, false, new[] { 3, 6, 10 }) { }

        private BattleFeedbackState(float window, bool rolling, int[] thresholds)
        {
            if (float.IsNaN(window) || float.IsInfinity(window) || window <= 0) throw new ArgumentOutOfRangeException("window");
            this.window = window;
            this.rolling = rolling;
            this.thresholds = thresholds;
        }

        public static BattleFeedbackState CreateRelief()
        {
            return new BattleFeedbackState(1.0f, true, new[] { 5, 15, 30, 50 });
        }

        public BattleFeedbackResult Observe(BattleEvent item)
        {
            if (item == null || item.Kind != "kill" || item.TargetEnemyId <= 0 ||
                float.IsNaN(item.OccurredAt) || float.IsInfinity(item.OccurredAt) || item.OccurredAt < 0 ||
                item.OccurredAt < lastAt || !defeated.Add(item.TargetEnemyId)) return new BattleFeedbackResult();
            if (count == 0 || item.OccurredAt >= until)
            {
                count = 0; sum = new Point2(); until = item.OccurredAt + window; windowId++;
            }
            else if (rolling)
            {
                until = item.OccurredAt + window;
            }
            expiredReported = false;
            int previousTier = Tier(count);
            count++; lastAt = item.OccurredAt;
            sum.X += item.Position.X; sum.Y += item.Position.Y;
            return new BattleFeedbackResult {
                Accepted = true, Count = count, Tier = Tier(count), CrossedTier = Tier(count) > previousTier,
                WindowId = windowId, At = item.OccurredAt, Center = new Point2(sum.X / count, sum.Y / count)
            };
        }

        public int FlushExpired(float currentTime)
        {
            if (float.IsNaN(currentTime) || float.IsInfinity(currentTime) || count == 0 || expiredReported || currentTime < until)
                return 0;
            int endedCount = count;
            sum = new Point2(sum.X / count, sum.Y / count);
            count = 0;
            expiredReported = true;
            return endedCount;
        }

        private int Tier(int value)
        {
            for (int i = thresholds.Length - 1; i >= 0; i--)
                if (value >= thresholds[i]) return i + 1;
            return 0;
        }

        public void Clear()
        {
            defeated.Clear(); until = 0; lastAt = -1; count = windowId = 0; expiredReported = false; sum = new Point2();
        }
    }

    public struct BattleFeedbackResult
    {
        public bool Accepted, CrossedTier;
        public int Count, Tier, WindowId;
        public float At;
        public Point2 Center;
    }
}

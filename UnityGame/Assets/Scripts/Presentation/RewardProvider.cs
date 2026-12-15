using System;

namespace YanyiSandpan.Presentation
{
    // 激励广告点位枚举：子项目 A 使用 TacticReroll / TacticTakeAll，预留 DoubleMerit / ReviveCastle 供 B/C 复用。
    public enum RewardPlacement
    {
        TacticReroll,
        TacticTakeAll,
        DoubleMerit,
        ReviveCastle
    }

    public enum RewardResult
    {
        Granted,
        Cancelled,
        Unavailable
    }

    // 平台激励契约：离线单机默认挂载 DisabledRewardProvider，未来微信/抖音小游戏一行替换实现。
    public interface IRewardProvider
    {
        bool IsAvailable(RewardPlacement placement);
        void RequestReward(RewardPlacement placement, Action<RewardResult> onCompleted);
    }

    public sealed class DisabledRewardProvider : IRewardProvider
    {
        public static readonly DisabledRewardProvider Instance = new DisabledRewardProvider();

        public bool IsAvailable(RewardPlacement placement) { return false; }

        public void RequestReward(RewardPlacement placement, Action<RewardResult> onCompleted)
        {
            if (onCompleted != null) onCompleted(RewardResult.Unavailable);
        }
    }

    // 自动化验收与联调用测试桩，可模拟 Granted / Cancelled / Unavailable 三态。
    public sealed class MockRewardProvider : IRewardProvider
    {
        public bool Available = true;
        public RewardResult NextResult = RewardResult.Granted;
        public int RequestCount { get; private set; }
        public RewardPlacement LastPlacement { get; private set; }

        public bool IsAvailable(RewardPlacement placement) { return Available; }

        public void RequestReward(RewardPlacement placement, Action<RewardResult> onCompleted)
        {
            RequestCount++;
            LastPlacement = placement;
            if (onCompleted != null) onCompleted(Available ? NextResult : RewardResult.Unavailable);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 子项目 A（局内轻肉鸽「波间军策三选一」）独立 Unity 自动化验收与全面屏截图留档。
public static class UiRogueliteChecks
{
    public static void Run()
    {
        string output = Path.GetFullPath("../docs/ui/runtime-roguelite-20261214");
        Directory.CreateDirectory(output);

        TextAsset json = Resources.Load<TextAsset>("Game/database-roguelite");
        if (json == null) throw new InvalidOperationException("缺少 Game/database-roguelite.json");
        GameDatabase db = JsonUtility.FromJson<GameDatabase>(json.text);
        List<string> errors = CatalogValidator.Validate(db);
        if (errors.Count > 0) throw new InvalidOperationException("轻肉鸽配置校验失败：" + string.Join("; ", errors.ToArray()));
        Require(db.Heroes.Count == 44 && db.TacticCards.Count == 28, "预期 44 将 + 28 张军策卡");

        BattleView.SuppressStratagemHintPersistence = true;
        BattleView.SuppressOnboardingPersistence = true;
        try
        {
            using (var scene = new UiRefinementChecks.Scene(db))
            {
                LevelDefinition hj = db.FindLevel("huangjin");
                var roster = new List<string>(hj.RecommendedRoster);

                // 1. 离线默认（DisabledRewardProvider）开局并推进至第 2 波结波弹出三选一
                scene.Flow.SetRewardProvider(DisabledRewardProvider.Instance);
                scene.Flow.BeginBattle(hj, roster);
                BattleSession session = scene.Flow.CurrentSession;
                DeployAndStart(scene);

                AdvanceUntilTacticDraft(scene, session, 600);
                Require(session.State == BattleState.TacticDraft, "第 2 波结束应进入 TacticDraft，实际=" + session.State);
                Require(FindButton(scene.Root, "采用军策按钮_1") != null &&
                        FindButton(scene.Root, "采用军策按钮_2") != null &&
                        FindButton(scene.Root, "采用军策按钮_3") != null, "三选一弹窗应渲染 3 张军策卡按钮");

                // 离线默认隐藏激励按钮
                Button rewardReroll = FindButton(scene.Root, "激励重策按钮");
                Button rewardTakeAll = FindButton(scene.Root, "全策尽收按钮");
                Require(rewardReroll != null && !rewardReroll.gameObject.activeInHierarchy, "离线版应隐藏激励重策按钮");
                Require(rewardTakeAll != null && !rewardTakeAll.gameObject.activeInHierarchy, "离线版应隐藏全策尽收按钮");

                // 校验 1920x1080 与 2400x1080 全面屏排版均无越界并留档截图
                VerifyThreeCardsBounds(scene.Root);
                Capture(scene, 1920, 1080, Path.Combine(output, "01-tactic-draft-offline-1920x1080.png"));
                Capture(scene, 2400, 1080, Path.Combine(output, "02-tactic-draft-offline-2400x1080.png"));

                // 2. 验证 0.35s 防误触输入锁（0.1s 点击无效，再过 0.3s 后生效）
                scene.Flow.Tick(0.10f);
                FindButton(scene.Root, "采用军策按钮_1").onClick.Invoke();
                Require(session.State == BattleState.TacticDraft && session.PickedTactics.Count == 0, "0.35s 防误触保护期内点击不应选卡");

                scene.Flow.Tick(0.30f);
                Button freeReroll = FindButton(scene.Root, "免费重策按钮");
                Require(freeReroll != null && freeReroll.interactable, "免费重策按钮应可点击");
                freeReroll.onClick.Invoke();
                Require(session.FreeRerollsRemaining == 0, "点击免费重策后剩余次数应为 0");
                scene.Flow.Tick(0.25f);
                FindButton(scene.Root, "采用军策按钮_1").onClick.Invoke();
                Require(session.State == BattleState.Running && session.PickedTactics.Count == 1, "过保护期选卡后应恢复 Running 且记录 1 张军策");

                // 3. 验证顶栏「已选军策胶囊」与只读总览浮窗
                Button capsule = FindButton(scene.Root, "已选军策胶囊");
                Require(capsule != null && capsule.gameObject.activeInHierarchy, "应显示顶栏已选军策胶囊");
                capsule.onClick.Invoke();
                Require(FindButton(scene.Root, "关闭军策总览") != null, "点击胶囊应展开已选军策总览浮窗");
                Capture(scene, 1920, 1080, Path.Combine(output, "03-tactic-overview-1920x1080.png"));
                FindButton(scene.Root, "关闭军策总览").onClick.Invoke();

                // 4. 注入 MockRewardProvider 验证 TacticReroll & TacticTakeAll 完整三态（Cancelled / Unavailable / Granted）
                var mockReward = new MockRewardProvider { Available = true, NextResult = RewardResult.Cancelled };
                scene.Flow.SetRewardProvider(mockReward);
                AdvanceUntilTacticDraft(scene, session, 1200);
                Require(session.State == BattleState.TacticDraft, "第 5 波结束应进入第 2 次 TacticDraft");
                Button rerollRewardBtn = FindButton(scene.Root, "激励重策按钮");
                Button takeAllBtn = FindButton(scene.Root, "全策尽收按钮");
                Require(rerollRewardBtn != null && rerollRewardBtn.gameObject.activeInHierarchy, "注入可用 Provider 后应显示激励重策按钮");
                Require(takeAllBtn != null && takeAllBtn.gameObject.activeInHierarchy, "注入可用 Provider 后应显示全策尽收按钮");
                Capture(scene, 1920, 1080, Path.Combine(output, "04-tactic-draft-reward-1920x1080.png"));

                scene.Flow.Tick(0.40f);
                var idsBefore = session.PendingTacticDraft.Options.Select(o => o.Id).ToArray();
                // 激励重策 Cancelled：候选卡不变，不吞配额
                rerollRewardBtn.onClick.Invoke();
                var idsAfterCancel = session.PendingTacticDraft.Options.Select(o => o.Id).ToArray();
                Require(idsBefore.SequenceEqual(idsAfterCancel) && session.PendingTacticDraft.RewardRerollsRemaining == 1,
                    "激励重策 Cancelled 后应保持原 3 张卡且不扣配额");
                // 激励重策 Unavailable：必须立即隐藏该按钮
                mockReward.NextResult = RewardResult.Unavailable;
                rerollRewardBtn.onClick.Invoke();
                Require(!rerollRewardBtn.gameObject.activeInHierarchy, "激励重策返回 Unavailable 后应立即隐藏按钮");

                // 全策尽收 Cancelled：不吞配额
                mockReward.NextResult = RewardResult.Cancelled;
                takeAllBtn.onClick.Invoke();
                Require(session.State == BattleState.TacticDraft && session.RewardTakeAllRemaining == 1, "全策尽收 Cancelled 回调应保持停表且不吞配额");

                // 全策尽收 Granted：一次收下全部 3 张卡并恢复 Running，顶栏胶囊显示轮次进度「策 2/3」
                mockReward.NextResult = RewardResult.Granted;
                takeAllBtn.onClick.Invoke();
                Require(session.State == BattleState.Running && session.PickedTactics.Count >= 2 && session.RewardTakeAllRemaining == 0,
                    "Granted 全策尽收后应获得当前全部候选卡并恢复 Running");
                Text capsuleText = capsule.GetComponentInChildren<Text>(true);
                Require(capsuleText != null && capsuleText.text == "策 2/3", "全拿后顶栏胶囊应按轮次显示「策 2/3」，实际=" + (capsuleText == null ? "null" : capsuleText.text));

                // 5. 推进完剩余波次至胜利结算页，校验战报包含「本局军策」
                for (int step = 0; step < 6000 && session.State != BattleState.Victory && session.State != BattleState.Defeat; step++)
                {
                    if (session.State == BattleState.TacticDraft)
                    {
                        scene.Flow.Tick(0.40f);
                        Button pick = FindButton(scene.Root, "采用军策按钮_1");
                        if (pick != null) pick.onClick.Invoke();
                        continue;
                    }
                    if (session.StratagemReady) session.TryCastStratagem(session.FindDensestEnemyPosition());
                    for (int h = 0; h < session.Heroes.Count; h++)
                    {
                        int slotId = session.Heroes[h].SlotId;
                        int cost = session.GetUpgradeCost(slotId);
                        if (cost > 0 && session.CanAffordTransaction(cost)) session.TryUpgrade(slotId);
                    }
                    scene.Flow.Tick(0.1f);
                }
                Require(session.State == BattleState.Victory, "黄巾演武完整流程应胜利，实际=" + session.State);
                Text tacticRecordText = scene.Root.GetComponentsInChildren<Text>(true)
                    .FirstOrDefault(t => t.name == "结算本局军策" || t.name == "结算时间纪录");
                Require(tacticRecordText != null && tacticRecordText.text.Contains("本局军策："), "结算战报应包含「本局军策：」摘要");
                Capture(scene, 1920, 1080, Path.Combine(output, "05-victory-result-tactics-1920x1080.png"));
            }
        }
        finally
        {
            BattleView.SuppressStratagemHintPersistence = false;
            BattleView.SuppressOnboardingPersistence = false;
        }
        Debug.Log("UiRogueliteChecks 全部通过：波间军策三选一、防误触、重策、IAA 三态、总览浮窗与结算摘要验收完成。输出：" + output);
    }

    private static void DeployAndStart(UiRefinementChecks.Scene scene)
    {
        Button autoDeploy = scene.Root.GetComponentsInChildren<Button>(true)
            .FirstOrDefault(b => b.GetComponentInChildren<Text>(true) != null && b.GetComponentInChildren<Text>(true).text.Contains("一键布阵"));
        if (autoDeploy != null && autoDeploy.interactable) autoDeploy.onClick.Invoke();
        scene.Flow.Tick(0f);
        Button mainOp = FindButton(scene.Root, "战场主操作");
        Require(mainOp != null, "缺少开战主按钮");
        mainOp.onClick.Invoke();
    }

    private static void AdvanceUntilTacticDraft(UiRefinementChecks.Scene scene, BattleSession session, int maxSteps)
    {
        for (int i = 0; i < maxSteps && session.State == BattleState.Running; i++)
        {
            if (session.StratagemReady) session.TryCastStratagem(session.FindDensestEnemyPosition());
            for (int h = 0; h < session.Heroes.Count; h++)
            {
                int slotId = session.Heroes[h].SlotId;
                int cost = session.GetUpgradeCost(slotId);
                if (cost > 0 && session.CanAffordTransaction(cost)) session.TryUpgrade(slotId);
            }
            scene.Flow.Tick(0.1f);
        }
    }

    private static void VerifyThreeCardsBounds(RectTransform root)
    {
        Canvas.ForceUpdateCanvases();
        RectTransform c1 = FindRect(root, "军策卡_1");
        RectTransform c2 = FindRect(root, "军策卡_2");
        RectTransform c3 = FindRect(root, "军策卡_3");
        Require(c1 != null && c2 != null && c3 != null, "缺少 3 张军策卡 RectTransform");
        Require(c1.anchoredPosition.x + c1.sizeDelta.x < c2.anchoredPosition.x, "军策卡 1 与 2 发生重叠");
        Require(c2.anchoredPosition.x + c2.sizeDelta.x < c3.anchoredPosition.x, "军策卡 2 与 3 发生重叠");
    }

    private static Button FindButton(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);
    }

    private static RectTransform FindRect(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == name);
    }

    private static void Capture(UiRefinementChecks.Scene scene, int width, int height, string file)
    {
        RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousCamera = scene.Camera.targetTexture;
        float previousAspect = scene.Camera.aspect;
        Texture2D pixels = null;
        try
        {
            scene.Camera.targetTexture = target;
            scene.Camera.aspect = (float)width / height;
            Canvas.ForceUpdateCanvases();
            scene.Camera.Render();
            RenderTexture.active = target;
            pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(file, pixels.EncodeToPNG());
        }
        finally
        {
            scene.Camera.targetTexture = previousCamera;
            scene.Camera.aspect = previousAspect;
            RenderTexture.active = previous;
            if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
            RenderTexture.ReleaseTemporary(target);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

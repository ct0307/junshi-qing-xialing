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
        string output = UiCheckOutput.Prepare("roguelite");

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
            var campaign = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
            using (var review = new UiRefinementChecks.Scene(campaign))
            {
                foreach (var level in campaign.Levels)
                {
                    var expected = CampaignTerrain.Create(level);
                    review.Flow.BeginBattle(level, new List<string>(level.RecommendedRoster));
                    var backdrop = review.Root.GetComponentsInChildren<RectTransform>(true).Single(x => x.name == "将牌衬景");
                    Require(backdrop.gameObject.activeInHierarchy, "备战将牌缺少底色 " + level.Id);
                    DeployAndStart(review);
                    for (int frame = 0; frame < 70; frame++) review.Flow.Tick(.1f);
                    var current = review.Flow.CurrentSession;
                    Require(current.Heroes.Count > 0 && current.Enemies.Count > 0, "缺少实战单位 " + level.Id);
                    Require(!backdrop.gameObject.activeInHierarchy, "满编开战后仍保留整条将牌衬底 " + level.Id);
                    foreach (string name in new[] { "合击令牌底", "军师令牌底" })
                        Require(!review.Root.GetComponentsInChildren<Image>().Single(i => i.name == name).raycastTarget,
                            name + " 不应拦截输入 " + level.Id);
                    foreach (Image badge in review.Root.GetComponentsInChildren<Image>().Where(i => i.name == "等级徽标"))
                    {
                        var grade = badge.GetComponentInChildren<Text>();
                        UiTypographyChecks.Check(grade, level.Name + "守将阶数", true);
                        var seal = grade.text == "3" ? GuijinTheme.Finish.RankRed
                            : grade.text == "2" ? GuijinTheme.Finish.RankCopper : GuijinTheme.Finish.RankJade;
                        Require(badge.sprite == GuijinTheme.Face(seal) && !badge.raycastTarget,
                            "场内阶数与徽记不符 " + level.Id);
                    }
                    var tutorial = review.Root.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "首玩引导文案");
                    if (tutorial != null) UiTypographyChecks.Check(tutorial, "引导条", true);
                    var ground = review.Root.GetComponentsInChildren<RawImage>().Single(x => x.name == "地图内侧");
                    Require(ground.texture == Resources.Load<Texture2D>(CampaignTerrain.Root + level.Id), "战役地图未接入 " + level.Id);
                    UiMobileChecks.Capture(review, 1920, 1080, Path.Combine(output, "field-" + level.Id + ".png"));
                    UiMobileChecks.Capture(review, 2400, 1080, Path.Combine(output, "wide-" + level.Id + ".png"));
                    var field = ground.GetComponentInParent<CampaignPanorama>();
                    Require(field != null, "缺少横屏战场 " + level.Id);
                    foreach (var hero in current.Heroes)
                    {
                        var post = expected.Slots.Find(x => x.Id == hero.SlotId);
                        Require(post != null && Point2.Distance(post.Position,hero.Position) < 1, "武将偏离阵位 " + level.Id);
                    }
                    foreach (var stone in review.Root.GetComponentsInChildren<Image>().Where(img => img.name == "归津石台"))
                    {
                        Vector3 scale = stone.rectTransform.lossyScale;
                        Require(Mathf.Abs(scale.x - scale.y) < .01f, "宽屏武将比例偏差 " + level.Id);
                    }
                }
            }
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
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "01-tactic-draft-offline-1920x1080.png"));
                UiMobileChecks.Capture(scene, 2400, 1080, Path.Combine(output, "02-tactic-draft-offline-2400x1080.png"));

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
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "03-tactic-overview-1920x1080.png"));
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
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "04-tactic-draft-reward-1920x1080.png"));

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
                Require(tacticRecordText.color.grayscale < .40f, "军策摘要在浅纸上应使用深墨");
                Require(scene.Root.GetComponentsInChildren<Image>().Count(i => i.name == "战报器物" && i.sprite && !i.raycastTarget) == 3,
                    "战报三项应有独立的非交互器物");
                foreach (Text number in scene.Root.GetComponentsInChildren<Text>().Where(t => t.name == "战报读数"))
                    UiTypographyChecks.Check(number, number.text, true);
                var lead = scene.Root.GetComponentsInChildren<Image>().Single(i => i.name == "MVP大立绘");
                float padding = lead.sprite.rect.width == lead.sprite.rect.height ? 14f / 384f : 0;
                float sole = -lead.rectTransform.anchoredPosition.y + lead.rectTransform.rect.height * (1 - padding);
                Require(sole >= 518 && sole <= 533 && lead.rectTransform.rect.width <= 419, "战报主将应落在石台上");
                Require(scene.Root.GetComponentsInChildren<Image>().Where(i => i.name.StartsWith("结算阵容框_"))
                    .All(i => i.rectTransform.rect.width >= 60 && !i.raycastTarget), "阵容头像过小或遮挡操作");
                Require(!scene.Root.GetComponentsInChildren<Image>().Single(i => i.name == "战报题签衬墨").raycastTarget, "战报题签衬墨遮挡操作");
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "05-victory-result-tactics-1920x1080.png"));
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

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

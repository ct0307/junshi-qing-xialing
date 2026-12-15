using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 子项目 B1 全屏绘卷「军功簿」：20 项成就追踪、可领取自动置顶、单卡领取与一键领取全部。
    public static class MetaAchievementsView
    {
        private static readonly Color DeepInk = UiFactory.Hex("0B2223");
        private static readonly Color CardIdle = UiFactory.Hex("122E2B");
        private static readonly Color CardClaimable = UiFactory.Hex("234A37");
        private static readonly Color CardClaimed = UiFactory.Hex("0E201E");

        public static void Build(RectTransform root, GameFlow game, UiFactory ui, GameDatabase database, MetaProfileService meta)
        {
            UiSkin.PageBackdrop(ui, root, true);
            Image ground = AppTheme.Box(ui, root, "军功簿底色", 0, 0, 1920, 1080, new Color(.024f, .087f, .091f, .92f));
            StageBleed.Attach(ground, true);
            InkWash.Fade(ui, root, "页眉墨韵", 0, 1920, 520, true, true);
            Image bar = AppTheme.Box(ui, root, "绘卷页眉底", 0, 0, 1920, 118, InkWash.Glass);
            StageBleed.Attach(bar, false);

            UiButton backBtn = AppTheme.Button(ui, root, "‹ 返回", 48, 25, 144, 68, game.ShowMainMenu, InkWash.Glass, 26);
            backBtn.Rect.name = "军功簿返回";
            backBtn.Label.color = InkWash.Silk;
            UiFactory.ExpandHitArea(backBtn.Background, 12);

            AppTheme.Title(ui, root, "军功簿 · 建功立业", 224, 18, 520, 80, 44, InkWash.Silk);

            // 右上角：军功余额 + 一键领取全部
            Image meritPill = AppTheme.Box(ui, root, "军功余额底", 1040, 26, 360, 66, DeepInk);
            UiSkin.DrawRectBorder(ui, meritPill.rectTransform, "军功余额边", 0, 0, 360, 66, 1.5f, BattlePalette.Copper);
            Text meritText = AppTheme.Title(ui, root, "", 1054, 28, 332, 62, 28, InkWash.Gold, TextAnchor.MiddleCenter);
            meritText.gameObject.name = "军功簿余额文本";

            Action rebuildList = null;
            UiButton claimAllBtn = AppTheme.Button(ui, root, "一键领取全部", 1422, 24, 450, 70, () =>
            {
                if (meta == null) return;
                int earned = meta.ClaimAllAchievements();
                if (earned > 0 && rebuildList != null) rebuildList();
            }, BattlePalette.Danger, 26);
            claimAllBtn.Rect.name = "军功一键领取全部";
            UiFactory.ExpandHitArea(claimAllBtn.Background, 10);

            string activeCategory = "all";
            var tabButtons = new Dictionary<string, UiButton>();
            string[] catIds = { "all", "claimable", "campaign", "faction", "combat", "roster" };
            string[] catNames = { "全部", "可领取", "战役", "阵营", "战场", "养成" };
            for (int i = 0; i < catIds.Length; i++)
            {
                string cid = catIds[i];
                UiButton tab = AppTheme.Button(ui, root, catNames[i], 48 + i * 164, 144, 150, 56, () =>
                {
                    activeCategory = cid;
                    if (rebuildList != null) rebuildList();
                }, InkWash.Ink, 23);
                tab.Rect.name = "军功分类_" + cid;
                tabButtons[cid] = tab;
            }

            Text summaryLabel = AppTheme.Label(ui, root, "", 1080, 144, 792, 56, 22, InkWash.Gold, TextAnchor.MiddleRight);
            summaryLabel.gameObject.name = "军功统计摘要";

            // 2 列可滚动成就列表
            const float listX = 48f;
            const float listY = 220f;
            const float listW = 1824f;
            const float listH = 812f;
            RectTransform scrollRoot = ui.Rect(root, "军功列表滚动区", listX, listY, listW, listH);
            Image listBg = AppTheme.Box(ui, scrollRoot, "军功列表底", 0, 0, listW, listH, new Color(.04f, .12f, .11f, .72f));
            listBg.raycastTarget = true;
            UiSkin.DrawRectBorder(ui, scrollRoot, "军功列表边", 0, 0, listW, listH, 1.5f, BattlePalette.CopperRim);
            RectTransform viewport = ui.Rect(scrollRoot, "视口", 8, 8, listW - 16, listH - 16);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = ui.Rect(viewport, "内容", 0, 0, listW - 16, listH - 16);
            ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 52f;
            scroll.viewport = viewport;
            scroll.content = content;

            rebuildList = () =>
            {
                for (int i = content.childCount - 1; i >= 0; i--)
                {
                    GameObject child = content.GetChild(i).gameObject;
                    child.SetActive(false);
                    if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                    else UnityEngine.Object.DestroyImmediate(child);
                }

                List<AchievementProgressSnapshot> all = meta == null ? new List<AchievementProgressSnapshot>() : meta.EvaluateAchievements();
                bool readOnly = meta != null && meta.ReadOnlyFutureVersion;
                int claimedCount = 0;
                int claimableCount = 0;
                int claimableMerit = 0;
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Claimed) claimedCount++;
                    if (all[i].Claimable)
                    {
                        claimableCount++;
                        claimableMerit += all[i].Definition.RewardMerit;
                    }
                }

                meritText.text = "当前军功  " + (meta == null ? 0 : meta.MeritBalance);
                summaryLabel.text = readOnly
                    ? "检测到更高版本存档，当前为只读保护模式（不可领取）"
                    : ("已领取 " + claimedCount + " / " + all.Count + "  ·  待领取 " + claimableCount + " 项");
                claimAllBtn.Button.interactable = !readOnly && claimableCount > 0;
                claimAllBtn.Background.color = !readOnly && claimableCount > 0 ? BattlePalette.Danger : InkWash.Ink;
                claimAllBtn.Label.color = !readOnly && claimableCount > 0 ? InkWash.Silk : BattlePalette.Muted;
                claimAllBtn.Label.text = readOnly
                    ? "高版本存档只读保护"
                    : claimableCount > 0
                        ? "一键领取全部（+" + claimableMerit + " 军功）"
                        : "暂无可领军功";

                foreach (KeyValuePair<string, UiButton> kv in tabButtons)
                {
                    bool act = kv.Key == activeCategory;
                    kv.Value.Background.color = act ? BattlePalette.Jade : InkWash.Ink;
                    kv.Value.Label.color = act ? InkWash.Gold : InkWash.Silk;
                }

                // 过滤并按「可领取 → 进行中 → 已领取」排序
                var visible = new List<AchievementProgressSnapshot>();
                for (int i = 0; i < all.Count; i++)
                {
                    AchievementProgressSnapshot s = all[i];
                    if (activeCategory == "claimable" && !s.Claimable) continue;
                    if (activeCategory != "all" && activeCategory != "claimable" && s.Definition.Category != activeCategory) continue;
                    visible.Add(s);
                }
                visible.Sort(delegate(AchievementProgressSnapshot a, AchievementProgressSnapshot b)
                {
                    int ra = a.Claimable ? 0 : (a.Claimed ? 2 : 1);
                    int rb = b.Claimable ? 0 : (b.Claimed ? 2 : 1);
                    return ra.CompareTo(rb);
                });

                const int cols = 2;
                const float cardW = 886f;
                const float cardH = 150f;
                const float gapX = 20f;
                const float gapY = 16f;

                if (visible.Count == 0)
                {
                    AppTheme.Label(ui, content, activeCategory == "claimable" ? "当前没有待领取的军功成就，继续推演解锁更多奖励吧！" : "暂无成就条目",
                        0, 120, listW - 16f, 80, 26, InkWash.Gold, TextAnchor.MiddleCenter);
                    content.sizeDelta = new Vector2(listW - 16f, listH - 16f);
                    scroll.verticalNormalizedPosition = 1f;
                    return;
                }

                for (int i = 0; i < visible.Count; i++)
                {
                    AchievementProgressSnapshot snap = visible[i];
                    int col = i % cols;
                    int row = i / cols;
                    float cx = 8f + col * (cardW + gapX);
                    float cy = 10f + row * (cardH + gapY);

                    Color bgColor = snap.Claimable ? CardClaimable : snap.Claimed ? CardClaimed : CardIdle;
                    RectTransform card = AppTheme.Box(ui, content, "成就卡_" + snap.Definition.Id, cx, cy, cardW, cardH, bgColor).rectTransform;
                    UiSkin.DrawRectBorder(ui, card, "边", 0, 0, cardW, cardH, snap.Claimable ? 2f : 1.2f,
                        snap.Claimable ? InkWash.Gold : BattlePalette.CopperRim);

                    Image catBadge = AppTheme.Box(ui, card, "类标", 18, 20, 74, 34, snap.Claimable ? BattlePalette.Danger : BattlePalette.Jade);
                    AppTheme.Label(ui, card, snap.Definition.CategoryName ?? "军功", 18, 20, 74, 34, 19, InkWash.Silk, TextAnchor.MiddleCenter);
                    AppTheme.Title(ui, card, snap.Definition.Name, 106, 12, 460, 48, 30, snap.Claimed ? BattlePalette.CopperInner : InkWash.Silk);
                    AppTheme.Label(ui, card, snap.Definition.Description, 20, 62, 610, 36, 22, InkWash.Gold);

                    // 进度条
                    float ratio = snap.Target > 0 ? Mathf.Clamp01((float)snap.Current / snap.Target) : 0f;
                    AppTheme.Box(ui, card, "进度底", 20, 108, 450, 20, DeepInk);
                    if (ratio > 0f)
                        AppTheme.Box(ui, card, "进度填", 20, 108, 450f * ratio, 20, snap.Claimed ? BattlePalette.Leaf : InkWash.Jade);
                    AppTheme.Label(ui, card, snap.Current + " / " + snap.Target, 486, 100, 150, 34, 20, InkWash.Silk);

                    // 右侧奖励与领取按钮
                    AppTheme.Title(ui, card, "+" + snap.Definition.RewardMerit + " 军功", 656, 18, 210, 40, 25, InkWash.Gold, TextAnchor.MiddleCenter);
                    string capturedId = snap.Definition.Id;
                    string btnText = snap.Claimable ? "领取奖励" : snap.Claimed ? "已领取" : "进行中";
                    Color btnColor = snap.Claimable ? BattlePalette.Danger : InkWash.Ink;
                    UiButton claimBtn = AppTheme.Button(ui, card, btnText, 666, 68, 192, 62, () =>
                    {
                        if (meta == null) return;
                        if (meta.TryClaimAchievement(capturedId) > 0 && rebuildList != null) rebuildList();
                    }, btnColor, 24);
                    claimBtn.Rect.name = "领取成就_" + snap.Definition.Id;
                    claimBtn.Button.interactable = !readOnly && snap.Claimable;
                    claimBtn.Label.color = !readOnly && snap.Claimable ? InkWash.Silk : BattlePalette.Muted;
                }

                int rows = Mathf.Max(1, Mathf.CeilToInt(visible.Count / (float)cols));
                float contentH = Mathf.Max(listH - 16f, 20f + rows * cardH + Mathf.Max(0, rows - 1) * gapY);
                content.sizeDelta = new Vector2(listW - 16f, contentH);
                scroll.verticalNormalizedPosition = 1f;
            };

            rebuildList();
        }
    }
}

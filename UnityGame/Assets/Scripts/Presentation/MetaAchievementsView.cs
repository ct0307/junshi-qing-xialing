using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 商业级国风「军功簿」：顶部总功勋进度条 + 雕花宣纸/青玉功勋简 + 实体朱砂龙纹“已领”印章 + 一键领取全部。
    public static class MetaAchievementsView
    {
        private static readonly Color DeepInk = UiFactory.Hex("0B2223");
        private static readonly Color PaperMuted = UiFactory.Hex("5A4A36");
        private static readonly Color CardClaimedBg = UiFactory.Hex("102624");

        public static void Build(RectTransform root, GameFlow game, UiFactory ui, GameDatabase database, MetaProfileService meta)
        {
            UiSkin.PageBackdrop(ui, root, true);
            Image ground = AppTheme.Box(ui, root, "军功簿底色", 0, 0, 1920, 1080, new Color(.020f, .072f, .076f, .92f));
            StageBleed.Attach(ground, true);
            InkWash.Fade(ui, root, "页眉墨韵", 0, 1920, 480, true, true);
            Image bar = AppTheme.Box(ui, root, "绘卷页眉底", 0, 0, 1920, 118, InkWash.Glass);
            StageBleed.Attach(bar, false);

            UiButton backBtn = AppTheme.Button(ui, root, "‹ 返回", 48, 25, 144, 68, game.ShowMainMenu, InkWash.Glass, 26);
            backBtn.Rect.name = "军功簿返回";
            UiSkin.ApplyButtonSkin(ui, backBtn, UiSkin.BtnInk9Slice, 1.15f);
            backBtn.Background.color = new Color(1, 1, 1, .01f);
            backBtn.Label.color = InkWash.Silk;
            UiFactory.ExpandHitArea(backBtn.Background, 12);

            AppTheme.Title(ui, root, "军功簿 · 建功立业", 220, 18, 520, 80, 44, InkWash.Silk);

            // 右上角：玉璧军功胶囊 + 朱砂一键领取全部
            Text meritText = UiSkin.MeritCapsule(ui, root, "军功余额胶囊", 1018, 26, 372, 66, "军功  0", "军功簿余额文本");

            Action rebuildList = null;
            UiButton claimAllBtn = AppTheme.Button(ui, root, "一键领取全部", 1412, 24, 460, 70, () =>
            {
                if (meta == null) return;
                int earned = meta.ClaimAllAchievements();
                if (earned > 0 && rebuildList != null) rebuildList();
            }, BattlePalette.Danger, 25);
            claimAllBtn.Rect.name = "军功一键领取全部";
            UiFactory.ExpandHitArea(claimAllBtn.Background, 10);

            string activeCategory = "all";
            var tabButtons = new Dictionary<string, UiButton>();
            string[] catIds = { "all", "claimable", "campaign", "faction", "combat", "roster" };
            string[] catNames = { "全部", "可领取", "战役", "阵营", "战场", "养成" };
            for (int i = 0; i < catIds.Length; i++)
            {
                string cid = catIds[i];
                UiButton tab = AppTheme.Button(ui, root, catNames[i], 48 + i * 162, 140, 148, 54, () =>
                {
                    activeCategory = cid;
                    if (rebuildList != null) rebuildList();
                }, InkWash.Ink, 22);
                tab.Rect.name = "军功分类_" + cid;
                tabButtons[cid] = tab;
            }

            // 顶部总功勋进度条
            Text summaryLabel = AppTheme.Label(ui, root, "", 1040, 134, 832, 30, 20, InkWash.Gold, TextAnchor.MiddleRight);
            summaryLabel.gameObject.name = "军功统计摘要";
            Image milestoneTrack = AppTheme.Box(ui, root, "总功勋轨", 1220, 172, 652, 16, DeepInk);
            UiSkin.DrawRectBorder(ui, milestoneTrack.rectTransform, "轨边", 0, 0, 652, 16, 1f, BattlePalette.Copper);
            Image milestoneFill = AppTheme.Box(ui, milestoneTrack.transform, "总功勋填", 1, 1, 0, 14, InkWash.Gold);

            // 雕花深墨功勋墙容器
            const float listX = 48f;
            const float listY = 210f;
            const float listW = 1824f;
            const float listH = 826f;
            RectTransform scrollRoot = UiSkin.OrnatePanel(ui, root, "军功列表滚动区", listX, listY, listW, listH, false, 1.75f, true);
            UiPanelReveal.Attach(scrollRoot.gameObject, 0.97f, 0.18f);
            Image listBg = AppTheme.Box(ui, scrollRoot, "军功列表底", 32, 30, listW - 64, listH - 60, new Color(0, 0, 0, .01f));
            listBg.raycastTarget = true;
            RectTransform viewport = ui.Rect(scrollRoot, "视口", 40, 36, listW - 80, listH - 72);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = ui.Rect(viewport, "内容", 0, 0, listW - 80, listH - 72);
            ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 54f;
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

                int completedCount = claimedCount + claimableCount;
                meritText.text = "军功  " + (meta == null ? 0 : meta.MeritBalance);
                summaryLabel.text = readOnly
                    ? "检测到更高版本存档，当前为只读保护模式（不可领取）"
                    : ("功勋达成进度 " + completedCount + " / " + all.Count + "  ·  待领取 " + claimableCount + " 项");
                float totalRatio = all.Count > 0 ? Mathf.Clamp01((float)completedCount / all.Count) : 0f;
                UiFactory.FillWidth(milestoneFill.rectTransform, 650f * totalRatio);

                claimAllBtn.Button.interactable = !readOnly && claimableCount > 0;
                UiSkin.ApplyButtonSkin(ui, claimAllBtn, (!readOnly && claimableCount > 0) ? UiSkin.BtnCrimson9Slice : UiSkin.BtnInk9Slice, 1.1f);
                claimAllBtn.Background.color = new Color(1, 1, 1, .01f);
                claimAllBtn.Label.color = !readOnly && claimableCount > 0 ? InkWash.Silk : BattlePalette.Muted;
                claimAllBtn.Label.text = readOnly
                    ? "高版本存档只读保护"
                    : claimableCount > 0
                        ? "一键领取全部（+" + claimableMerit + " 军功）"
                        : "暂无可领军功";

                foreach (KeyValuePair<string, UiButton> kv in tabButtons)
                {
                    bool act = kv.Key == activeCategory;
                    UiSkin.ApplyButtonSkin(ui, kv.Value, act ? UiSkin.BtnJade9Slice : UiSkin.BtnInk9Slice, 1.15f);
                    kv.Value.Background.color = new Color(1, 1, 1, .01f);
                    kv.Value.Label.color = act ? InkWash.Gold : InkWash.Silk;
                }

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
                const float cardW = 858f;
                const float cardH = 158f;
                const float gapX = 20f;
                const float gapY = 16f;

                if (visible.Count == 0)
                {
                    AppTheme.Label(ui, content, activeCategory == "claimable" ? "当前没有待领取的军功成就，继续推演解锁更多奖励吧！" : "暂无成就条目",
                        0, 140, listW - 80f, 80, 26, InkWash.Gold, TextAnchor.MiddleCenter);
                    content.sizeDelta = new Vector2(listW - 80f, listH - 72f);
                    scroll.verticalNormalizedPosition = 1f;
                    return;
                }

                for (int i = 0; i < visible.Count; i++)
                {
                    AchievementProgressSnapshot snap = visible[i];
                    int col = i % cols;
                    int row = i / cols;
                    float cx = 4f + col * (cardW + gapX);
                    float cy = 6f + row * (cardH + gapY);

                    // 可领取项用「暖宣纸雕花功勋简」强烈提亮聚焦；进行中用深玉简；已领取沉稳暗墨 + 朱砂龙纹印章
                    RectTransform card;
                    if (snap.Claimable)
                    {
                        card = UiSkin.OrnatePanel(ui, content, "成就卡_" + snap.Definition.Id, cx, cy, cardW, cardH, true, 2.85f);
                    }
                    else
                    {
                        card = AppTheme.Box(ui, content, "成就卡_" + snap.Definition.Id, cx, cy, cardW, cardH,
                            snap.Claimed ? CardClaimedBg : UiFactory.Hex("14312E")).rectTransform;
                        UiSkin.DrawRectBorder(ui, card, "边", 0, 0, cardW, cardH, 1.3f,
                            snap.Claimed ? BattlePalette.CopperRim : BattlePalette.Copper);
                    }

                    // 左侧分类纹章图标
                    string iconPath = CategoryIconPath(snap.Definition.Category);
                    UiSkin.Icon(ui, card, iconPath, 24, 34, 90,
                        snap.Claimed ? new Color(.78f, .78f, .74f, .75f) : Color.white, "成就纹章");

                    Color titleCol = snap.Claimable ? BattlePalette.Ink : (snap.Claimed ? BattlePalette.CopperInner : InkWash.Silk);
                    Color descCol = snap.Claimable ? PaperMuted : InkWash.Gold;
                    Image catBadge = AppTheme.Box(ui, card, "类标", 128, 24, 68, 30, snap.Claimable ? BattlePalette.Danger : BattlePalette.Jade);
                    AppTheme.Label(ui, catBadge.transform, snap.Definition.CategoryName ?? "军功", 0, 0, 68, 30, 17, InkWash.Silk, TextAnchor.MiddleCenter);

                    AppTheme.Title(ui, card, snap.Definition.Name, 206, 18, 430, 42, 28, titleCol);
                    AppTheme.Label(ui, card, snap.Definition.Description, 128, 62, 510, 34, 20, descCol);

                    // 进度条
                    float ratio = snap.Target > 0 ? Mathf.Clamp01((float)snap.Current / snap.Target) : 0f;
                    Image progTrack = AppTheme.Box(ui, card, "进度底", 128, 108, 380, 18, snap.Claimable ? new Color(.76f, .70f, .58f, 1f) : DeepInk);
                    UiSkin.DrawRectBorder(ui, progTrack.rectTransform, "进度边", 0, 0, 380, 18, 1f, BattlePalette.CopperRim);
                    if (ratio > 0f)
                        AppTheme.Box(ui, progTrack.transform, "进度填", 1, 1, 378f * ratio, 16, snap.Claimable ? BattlePalette.Jade : InkWash.Jade);
                    AppTheme.Label(ui, card, snap.Current + " / " + snap.Target, 520, 100, 120, 32, 19, titleCol);

                    // 右侧奖励数值 + 领取按钮或实体朱砂印章
                    UiSkin.Icon(ui, card, UiSkin.EmblemMeritToken, 654, 18, 34, Color.white, "赏金玉璧");
                    AppTheme.Title(ui, card, "+" + snap.Definition.RewardMerit, 692, 18, 148, 36, 26,
                        snap.Claimable ? BattlePalette.Danger : InkWash.Gold, TextAnchor.MiddleLeft);

                    if (snap.Claimed)
                    {
                        RectTransform mStamp = UiSkin.MeritStamp(ui, card, 704, 48, 96, "已领");
                        UiStampSlam.Attach(mStamp.gameObject, 0.04f, 0.20f);
                    }
                    else
                    {
                        string capturedId = snap.Definition.Id;
                        string btnText = snap.Claimable ? "领取军功" : "进行中";
                        UiButton claimBtn = AppTheme.Button(ui, card, btnText, 652, 68, 192, 62, () =>
                        {
                            if (meta == null) return;
                            if (meta.TryClaimAchievement(capturedId) > 0 && rebuildList != null) rebuildList();
                        }, snap.Claimable ? BattlePalette.Danger : InkWash.Ink, 23);
                        claimBtn.Rect.name = "领取成就_" + snap.Definition.Id;
                        UiSkin.ApplyButtonSkin(ui, claimBtn, snap.Claimable ? UiSkin.BtnCrimson9Slice : UiSkin.BtnInk9Slice, 1.1f);
                        claimBtn.Background.color = new Color(1, 1, 1, .01f);
                        claimBtn.Button.interactable = !readOnly && snap.Claimable;
                        claimBtn.Label.color = !readOnly && snap.Claimable ? InkWash.Silk : BattlePalette.Muted;
                    }
                }

                int rows = Mathf.Max(1, Mathf.CeilToInt(visible.Count / (float)cols));
                float contentH = Mathf.Max(listH - 72f, 20f + rows * cardH + Mathf.Max(0, rows - 1) * gapY);
                content.sizeDelta = new Vector2(listW - 80f, contentH);
                scroll.verticalNormalizedPosition = 1f;
            };

            rebuildList();
        }

        private static string CategoryIconPath(string category)
        {
            if (category == "campaign") return UiSkin.EmblemDockAchievements;
            if (category == "faction") return UiSkin.BranchEmblemPath("synergy");
            if (category == "combat") return UiSkin.BranchEmblemPath("offense");
            if (category == "roster") return UiSkin.EmblemDockRoster;
            return UiSkin.EmblemMeritToken;
        }
    }
}

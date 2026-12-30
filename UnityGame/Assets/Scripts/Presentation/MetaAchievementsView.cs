using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 顶栏统一收取军功，列表内逐项查阅进度和领取。
    public static class MetaAchievementsView
    {
        private static readonly Color DeepInk = GuijinTheme.Night;
        private static readonly Color PaperMuted = UiFactory.Hex("5A4A36");
        private static readonly Color CardClaimedBg = GuijinTheme.Night;

        public static void Build(RectTransform root, GameFlow game, UiFactory ui, GameDatabase database, MetaProfileService meta)
        {
            GuijinTheme.PageHeader(ui, root, "军功簿 · 建功立业", game.ShowMainMenu, "军功簿返回");

            // 右上角：玉璧军功胶囊 + 朱砂一键领取全部
            Text meritText = UiSkin.MeritCapsule(ui, root, "军功余额胶囊", 1018, 26, 372, 66, "军功  0", "军功簿余额文本");

            Action rebuildList = null;
            UiButton claimAllBtn = AppTheme.Button(ui, root, "一键领取全部", 1412, 24, 460, 70, () =>
            {
                if (meta == null) return;
                int earned = meta.ClaimAllAchievements();
                if (earned > 0 && rebuildList != null) rebuildList();
            }, BattlePalette.Danger, 28);
            claimAllBtn.Rect.name = "军功一键领取全部";
            UiFactory.ExpandHitArea(claimAllBtn.Background, 10);

            string activeCategory = "all";
            var tabButtons = new Dictionary<string, UiButton>();
            string[] catIds = { "all", "claimable", "campaign", "faction", "combat", "roster" };
            string[] catNames = { "全部", "可领取", "战役", "阵营", "战场", "养成" };
            for (int i = 0; i < catIds.Length; i++)
            {
                string cid = catIds[i];
                UiButton tab = AppTheme.Button(ui, root, catNames[i], 48 + i * 162, 136, 148, 60, () =>
                {
                    activeCategory = cid;
                    if (rebuildList != null) rebuildList();
                }, InkWash.Ink, 25);
                tab.Rect.name = "军功分类_" + cid;
                tabButtons[cid] = tab;
            }

            // 顶部总功勋进度条
            Text summaryLabel = AppTheme.Label(ui, root, "", 1040, 128, 832, 38, 24, InkWash.Gold, TextAnchor.MiddleRight);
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
                    : ("已达成 " + completedCount + " / " + all.Count + "  ·  待领取 " + claimableCount + " 项");
                float totalRatio = all.Count > 0 ? Mathf.Clamp01((float)completedCount / all.Count) : 0f;
                UiFactory.FillWidth(milestoneFill.rectTransform, 650f * totalRatio);

                claimAllBtn.Button.interactable = !readOnly && claimableCount > 0;
                UiSkin.ApplyButtonSkin(ui, claimAllBtn, (!readOnly && claimableCount > 0) ? UiSkin.BtnCrimson9Slice : UiSkin.BtnInk9Slice, 1.1f);
                claimAllBtn.Background.color = new Color(1, 1, 1, .01f);
                claimAllBtn.Label.color = !readOnly && claimableCount > 0 ? InkWash.Silk : GuijinTheme.Mist;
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
                const float cardH = 170f;
                const float gapX = 20f;
                const float gapY = 18f;

                if (visible.Count == 0)
                {
                    AppTheme.Label(ui, content, activeCategory == "claimable" ? "当前没有待领取的军功" : "暂无成就条目",
                        0, 300, listW - 80f, 80, 34, InkWash.Gold, TextAnchor.MiddleCenter);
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

                    // 可领取项目提亮为暖宣纸，已领取项目只保留朱砂印。
                    RectTransform card;
                    if (snap.Claimable)
                    {
                        card = UiSkin.OrnatePanel(ui, content, "成就卡_" + snap.Definition.Id, cx, cy, cardW, cardH, true, 2.85f);
                    }
                    else
                    {
                        card = AppTheme.Box(ui, content, "成就卡_" + snap.Definition.Id, cx, cy, cardW, cardH,
                            snap.Claimed ? CardClaimedBg : UiFactory.Hex("1B3345")).rectTransform;
                        UiSkin.DrawRectBorder(ui, card, "边", 0, 0, cardW, cardH, 1.3f,
                            snap.Claimed ? BattlePalette.CopperRim : BattlePalette.Copper);
                    }

                    // 左侧分类纹章图标
                    var emblem = GuijinTheme.Artifact(ui, card, AchievementIcon(snap.Definition.Id, snap.Definition.Category),
                        CategoryIconPath(snap.Definition.Category), 22, 40, 90, "成就纹章");
                    if (snap.Claimed) emblem.color = new Color(.78f, .78f, .74f, .75f);

                    Color titleCol = snap.Claimable ? BattlePalette.Ink : (snap.Claimed ? BattlePalette.CopperInner : InkWash.Silk);
                    Color descCol = snap.Claimable ? PaperMuted : GuijinTheme.Mist;
                    Image catBadge = AppTheme.Box(ui, card, "类标", 128, 26, 68, 32, snap.Claimable ? BattlePalette.Jade : DeepInk);
                    AppTheme.Label(ui, catBadge.transform, snap.Definition.CategoryName ?? "军功", 0, 0, 68, 32, 20, InkWash.Silk, TextAnchor.MiddleCenter);

                    AppTheme.Title(ui, card, snap.Definition.Name, 212, 18, 418, 46, 32, titleCol);
                    AppTheme.Label(ui, card, snap.Definition.Description, 128, 65, 510, 40, 24, descCol);

                    // 进度条
                    float ratio = snap.Target > 0 ? Mathf.Clamp01((float)snap.Current / snap.Target) : 0f;
                    Image progTrack = AppTheme.Box(ui, card, "进度底", 128, 126, 354, 10, snap.Claimable ? new Color(.76f, .70f, .58f, 1f) : DeepInk);
                    UiSkin.DrawRectBorder(ui, progTrack.rectTransform, "进度边", 0, 0, 354, 10, 1f, BattlePalette.CopperRim);
                    if (ratio > 0f)
                        AppTheme.Box(ui, progTrack.transform, "进度填", 1, 1, 352f * ratio, 8, snap.Claimable ? BattlePalette.Jade : InkWash.Jade);
                    AppTheme.Label(ui, card, snap.Current + " / " + snap.Target, 496, 112, 150, 38, 22, titleCol);

                    // 右侧奖励数值 + 领取按钮或实体朱砂印章
                    UiSkin.Icon(ui, card, UiSkin.EmblemMeritToken, 674, 23, 36, Color.white, "赏金玉璧");
                    AppTheme.Title(ui, card, "+" + snap.Definition.RewardMerit, 718, 19, 116, 44, 29,
                        snap.Claimable ? BattlePalette.Danger : InkWash.Gold, TextAnchor.MiddleLeft);

                    if (snap.Claimed)
                    {
                        RectTransform mStamp = UiSkin.MeritStamp(ui, card, 696, 60, 96, "已领");
                        UiStampSlam.Attach(mStamp.gameObject, 0.04f, 0.20f);
                    }
                    else
                    {
                        string capturedId = snap.Definition.Id;
                        string btnText = snap.Claimable ? "领取军功" : "进行中";
                        UiButton claimBtn = AppTheme.Button(ui, card, btnText, 648, 76, 184, 68, () =>
                        {
                            if (meta == null) return;
                            if (meta.TryClaimAchievement(capturedId) > 0 && rebuildList != null) rebuildList();
                        }, snap.Claimable ? BattlePalette.Jade : InkWash.Ink, 25);
                        claimBtn.Rect.name = "领取成就_" + snap.Definition.Id;
                        UiSkin.ApplyButtonSkin(ui, claimBtn, snap.Claimable ? UiSkin.BtnJade9Slice : UiSkin.BtnInk9Slice, 1.1f);
                        claimBtn.Background.color = new Color(1, 1, 1, .01f);
                        claimBtn.Button.interactable = !readOnly && snap.Claimable;
                        claimBtn.Label.color = !readOnly && snap.Claimable ? InkWash.Silk : GuijinTheme.Mist;
                    }
                }

                int rows = Mathf.Max(1, Mathf.CeilToInt(visible.Count / (float)cols));
                float contentH = Mathf.Max(listH - 72f, 20f + rows * cardH + Mathf.Max(0, rows - 1) * gapY);
                content.sizeDelta = new Vector2(listW - 80f, contentH);
                scroll.verticalNormalizedPosition = 1f;
            };

            rebuildList();
        }

        private static string AchievementIcon(string id, string category)
        {
            switch (id)
            {
                case "ach_first_battle": return "map_scroll";
                case "ach_clear_huangjin": return "crossed_swords";
                case "ach_clear_hulao": return "helmet";
                case "ach_clear_guandu": return "bamboo_scroll";
                case "ach_clear_chibi": return "command_arrow";
                case "ach_clear_finale": return "imperial_seal";
                case "ach_clear_all_5": return "castle_gate";
                case "ach_perfect_1":
                case "ach_perfect_3": return "iron_shield";
                case "ach_burst_30": return "hourglass";
                case "ach_tactics_9":
                case "ach_doctrine_10": return "doctrine_book";
            }
            if (category == "faction") return "formation_flags";
            if (category == "combat") return "war_drum";
            if (category == "roster") return "tiger_tally";
            return "jade_pendant";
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

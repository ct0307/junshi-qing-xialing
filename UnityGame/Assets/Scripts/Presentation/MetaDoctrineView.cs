using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 商业级国风「军略阵图」：左侧四脉连线兵书星图（12 枚 Google Flow 专属纹章节点）+ 右侧暖宣纸雕花卷轴单点详卡。
    public static class MetaDoctrineView
    {
        private static readonly Color DeepInk = UiFactory.Hex("0B2223");
        private static readonly Color PaperMuted = UiFactory.Hex("5A4A36");
        private static readonly Color PaperCard = UiFactory.Hex("EFE6CF");

        public static void Build(RectTransform root, GameFlow game, UiFactory ui, GameDatabase database, MetaProfileService meta)
        {
            UiSkin.PageBackdrop(ui, root, true);
            Image ground = AppTheme.Box(ui, root, "军略底色", 0, 0, 1920, 1080, new Color(.020f, .072f, .076f, .92f));
            StageBleed.Attach(ground, true);
            InkWash.Fade(ui, root, "页眉墨韵", 0, 1920, 480, true, true);
            Image bar = AppTheme.Box(ui, root, "绘卷页眉底", 0, 0, 1920, 118, InkWash.Glass);
            StageBleed.Attach(bar, false);

            UiButton backBtn = AppTheme.Button(ui, root, "‹ 返回", 48, 25, 144, 68, game.ShowMainMenu, InkWash.Glass, 26);
            backBtn.Rect.name = "军略返回";
            UiSkin.ApplyButtonSkin(ui, backBtn, UiSkin.BtnInk9Slice, 1.15f);
            backBtn.Background.color = new Color(1, 1, 1, .01f);
            backBtn.Label.color = InkWash.Silk;
            UiFactory.ExpandHitArea(backBtn.Background, 12);

            AppTheme.Title(ui, root, "军略阵图 · 兵书演武", 220, 18, 520, 80, 44, InkWash.Silk);

            // 顶栏右侧：玉璧军功胶囊 + 净阵切换 + 免费重置
            Text meritText = UiSkin.MeritCapsule(ui, root, "军略余额胶囊", 760, 26, 316, 66, "军功  0", "军略余额文本");

            Action refreshAll = null;
            string selectedDoctrineId = "doc_off_damage";
            if (database != null && database.Meta != null && database.Meta.Doctrines != null && database.Meta.Doctrines.Count > 0)
                selectedDoctrineId = database.Meta.Doctrines[0].Id;

            Text feedbackText = AppTheme.Label(ui, root, "点选左侧兵书星图节点查看详情并研习，随时可免费一键洗点或切净阵挑战。",
                48, 126, 1824, 34, 20, InkWash.Gold);
            feedbackText.gameObject.name = "军略提示文本";

            UiButton toggleModeBtn = AppTheme.Button(ui, root, "", 1100, 24, 376, 70, () =>
            {
                if (meta == null) return;
                meta.SetDoctrineEnabled(!meta.DoctrineEnabled);
                if (refreshAll != null) refreshAll();
            }, BattlePalette.Jade, 23);
            toggleModeBtn.Rect.name = "军略净阵开关";
            UiFactory.ExpandHitArea(toggleModeBtn.Background, 8);

            UiButton resetBtn = AppTheme.Button(ui, root, "", 1496, 24, 376, 70, () =>
            {
                if (meta == null) return;
                int refunded = meta.ResetAllDoctrines();
                if (refunded > 0)
                {
                    feedbackText.text = "已免费重置全部军略，全额返还 " + refunded + " 军功！";
                    if (refreshAll != null) refreshAll();
                }
            }, BattlePalette.Mist, 23);
            resetBtn.Rect.name = "军略免费重置";
            UiFactory.ExpandHitArea(resetBtn.Background, 8);

            // 左侧：雕花深松墨兵书星图盘（x=48..1224, y=166..956）
            RectTransform mapPanel = UiSkin.OrnatePanel(ui, root, "兵书星图底盘", 48, 166, 1176, 790, false, 1.70f);
            UiPanelReveal.Attach(mapPanel.gameObject, 0.97f, 0.18f);
            RectTransform mapCanvas = ui.Rect(mapPanel, "星图节点层", 44, 40, 1088, 710);

            // 右侧：暖宣纸古铜雕花卷轴详卡（x=1246..1872, y=166..956）
            RectTransform detailPanel = UiSkin.OrnatePanel(ui, root, "军略详卡卷轴", 1246, 166, 626, 790, true, 1.55f);
            UiPanelReveal.Attach(detailPanel.gameObject, 0.96f, 0.22f);
            RectTransform detailContent = ui.Rect(detailPanel, "详卡内容层", 40, 36, 546, 718);

            // 底部实时总览胶囊
            Image footer = ui.Box(root, "军略总览底", 48, 974, 1824, 70, Color.white, false);
            Sprite footCap = ui.LoadSprite(UiSkin.PillCapsule9Slice);
            if (footCap != null) { footer.sprite = footCap; footer.type = Image.Type.Sliced; footer.pixelsPerUnitMultiplier = 1.15f; }
            else { footer.color = DeepInk; UiSkin.DrawRectBorder(ui, footer.rectTransform, "总览边", 0, 0, 1824, 70, 1.5f, BattlePalette.Copper); }
            Text footerText = AppTheme.Label(ui, root, "", 76, 978, 1768, 62, 21, InkWash.Silk);
            footerText.gameObject.name = "军略总览文本";

            string[] branchKeys = { "offense", "economy", "stratagem", "synergy" };
            string[] branchTitles = { "兵法", "军政", "策令", "合击" };
            string[] branchSubs = { "锋芒破敌", "富国固防", "奇谋连发", "势如破竹" };
            Color[] branchAccents = { BattlePalette.Danger, BattlePalette.FactionQun, BattlePalette.FactionWei, BattlePalette.FactionShu };

            refreshAll = () =>
            {
                ClearChildren(mapCanvas);
                ClearChildren(detailContent);

                bool readOnly = meta != null && meta.ReadOnlyFutureVersion;
                int balance = meta == null ? 0 : meta.MeritBalance;
                int invested = meta == null ? 0 : meta.InvestedMerit;
                bool enabled = meta == null || meta.DoctrineEnabled;

                meritText.text = "军功  " + balance;
                if (readOnly)
                    feedbackText.text = "检测到更高版本存档，当前为只读保护模式（禁止升级/重置，防止覆盖新存档）。";

                toggleModeBtn.Button.interactable = !readOnly;
                UiSkin.ApplyButtonSkin(ui, toggleModeBtn, enabled ? UiSkin.BtnJade9Slice : UiSkin.BtnInk9Slice, 1.1f);
                toggleModeBtn.Background.color = new Color(1, 1, 1, .01f);
                toggleModeBtn.Label.color = enabled ? InkWash.Silk : InkWash.Gold;
                toggleModeBtn.Label.text = enabled ? "军略生效中（点切净阵）" : "净阵挑战中（点启军略）";

                resetBtn.Button.interactable = !readOnly && invested > 0;
                UiSkin.ApplyButtonSkin(ui, resetBtn, (!readOnly && invested > 0) ? UiSkin.BtnMist9Slice : UiSkin.BtnInk9Slice, 1.1f);
                resetBtn.Background.color = new Color(1, 1, 1, .01f);
                resetBtn.Label.color = (!readOnly && invested > 0) ? BattlePalette.Ink : BattlePalette.Muted;
                resetBtn.Label.text = invested > 0 ? "免费重置（返 " + invested + "）" : "免费重置（未投入）";

                MetaConfig config = database == null ? null : database.Meta;
                MetaDoctrineDefinition selectedDef = config == null ? null : config.FindDoctrine(selectedDoctrineId);
                if (selectedDef == null && config != null && config.Doctrines != null && config.Doctrines.Count > 0)
                {
                    selectedDef = config.Doctrines[0];
                    selectedDoctrineId = selectedDef.Id;
                }

                // === 绘制左侧四脉连线星图 ===
                const float rowH = 176f;
                const float branchCenterX = 104f;
                float[] nodeCentersX = { 346f, 636f, 926f };

                for (int b = 0; b < branchKeys.Length; b++)
                {
                    float rowTop = 2f + b * rowH;
                    float cy = rowTop + 74f;
                    Color accent = branchAccents[b];

                    // 轨道微底纹（区分四条兵书脉络）
                    Image trackBand = AppTheme.Box(ui, mapCanvas, "脉络底_" + branchKeys[b], 8, rowTop + 4, 1072, 160,
                        new Color(accent.r, accent.g, accent.b, .085f));
                    UiSkin.DrawRectBorder(ui, trackBand.rectTransform, "脉络细线", 0, 0, 1072, 160, 1f,
                        new Color(BattlePalette.Copper.r, BattlePalette.Copper.g, BattlePalette.Copper.b, .22f));

                    // 收集本分支 3 个节点
                    var nodes = new List<MetaDoctrineDefinition>();
                    if (config != null && config.Doctrines != null)
                    {
                        for (int i = 0; i < config.Doctrines.Count; i++)
                            if (config.Doctrines[i] != null && config.Doctrines[i].Branch == branchKeys[b])
                                nodes.Add(config.Doctrines[i]);
                    }

                    // 先画金脉连线（位于纹章下层）
                    bool anyInBranch = false;
                    for (int n = 0; n < nodes.Count && n < 3; n++)
                    {
                        int lv = meta == null ? 0 : MetaProgressionEngine.GetDoctrineLevel(meta.Profile, nodes[n].Id);
                        if (lv > 0) anyInBranch = true;
                        float xFrom = n == 0 ? branchCenterX + 44f : nodeCentersX[n - 1] + 54f;
                        float xTo = nodeCentersX[n] - 54f;
                        bool lit = enabled && lv > 0;
                        Color lineCol = lit
                            ? new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .92f)
                            : new Color(BattlePalette.CopperRim.r, BattlePalette.CopperRim.g, BattlePalette.CopperRim.b, .38f);
                        ui.Line(mapCanvas, new Vector2(xFrom, cy), new Vector2(xTo, cy), lineCol, lit ? 5f : 3f);
                        if (lit)
                            ui.Line(mapCanvas, new Vector2(xFrom, cy), new Vector2(xTo, cy), new Color(1f, .96f, .76f, .75f), 2f);
                    }

                    // 左侧分支主徽章
                    UiSkin.Icon(ui, mapCanvas, UiSkin.BranchEmblemPath(branchKeys[b]), branchCenterX - 44f, cy - 52f, 88f,
                        enabled ? Color.white : new Color(.7f, .7f, .7f, .85f), "分支纹章_" + branchKeys[b]);
                    AppTheme.Title(ui, mapCanvas, branchTitles[b], 24, cy + 36f, 176, 30, 23, anyInBranch && enabled ? InkWash.Gold : InkWash.Silk, TextAnchor.MiddleCenter);
                    AppTheme.Label(ui, mapCanvas, branchSubs[b], 24, cy + 62f, 176, 22, 15, BattlePalette.CopperInner, TextAnchor.MiddleCenter);

                    // 3 枚可点击星图纹章节点
                    for (int n = 0; n < nodes.Count && n < 3; n++)
                    {
                        MetaDoctrineDefinition def = nodes[n];
                        int curLv = meta == null ? 0 : MetaProgressionEngine.GetDoctrineLevel(meta.Profile, def.Id);
                        int nextCost = meta == null ? -1 : MetaProgressionEngine.GetNextUpgradeCost(meta.Profile, def);
                        bool isMax = curLv >= def.MaxLevel || nextCost < 0;
                        bool canAfford = !readOnly && !isMax && balance >= nextCost;
                        bool isSelected = def.Id == selectedDoctrineId;

                        float nx = nodeCentersX[n];
                        float nodeSize = 110f;

                        // 选中辉光环
                        if (isSelected)
                        {
                            Image halo = UiSkin.Icon(ui, mapCanvas, UiSkin.NodeGlowRing, nx - 72f, cy - 72f, 144f, InkWash.Gold, "选中星图辉光");
                            UiPulseEffect.Attach(halo.gameObject, 0.96f, 1.07f, 2.8f);
                        }

                        string capturedId = def.Id;
                        UiButton nodeBtn = AppTheme.Button(ui, mapCanvas, "", nx - nodeSize * 0.5f, cy - nodeSize * 0.5f, nodeSize, nodeSize, () =>
                        {
                            selectedDoctrineId = capturedId;
                            if (refreshAll != null) refreshAll();
                        }, Color.clear, 18);
                        nodeBtn.Rect.name = "选中军略_" + def.Id;
                        nodeBtn.Background.color = new Color(1, 1, 1, .01f);
                        ClearButtonRim(nodeBtn);

                        Color iconTint = !enabled
                            ? new Color(.65f, .68f, .66f, .88f)
                            : (curLv > 0 || isSelected ? Color.white : new Color(.84f, .84f, .82f, .96f));
                        UiSkin.Icon(ui, nodeBtn.Rect, UiSkin.DoctrineNodeIconPath(def.Id), 0, 0, nodeSize, iconTint, "节点纹章_" + def.Id);

                        // 右上角可升级金点标记 / 满级金星
                        if (isMax)
                        {
                            Image star = ui.Circle(nodeBtn.Rect, "满级徽", nodeSize - 26, 2, 26, 26, InkWash.Gold);
                            AppTheme.Title(ui, star.rectTransform, "满", 0, 0, 26, 26, 15, DeepInk, TextAnchor.MiddleCenter);
                        }
                        else if (canAfford)
                        {
                            Image plus = ui.Circle(nodeBtn.Rect, "可升标", nodeSize - 26, 2, 26, 26, BattlePalette.Danger);
                            AppTheme.Title(ui, plus.rectTransform, "+", 0, -1, 26, 26, 20, InkWash.Silk, TextAnchor.MiddleCenter);
                        }

                        // 节点下方名称 + 等级刻度条
                        Text nTitle = AppTheme.Title(ui, mapCanvas, def.Name, nx - 110f, cy + 54f, 220f, 28f, 20,
                            isSelected ? InkWash.Gold : InkWash.Silk, TextAnchor.MiddleCenter);
                        nTitle.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .75f);

                        float pipArea = 104f;
                        float pipGap = 4f;
                        float pipW = (pipArea - pipGap * Math.Max(0, def.MaxLevel - 1)) / Math.Max(1, def.MaxLevel);
                        for (int p = 0; p < def.MaxLevel; p++)
                        {
                            AppTheme.Box(ui, mapCanvas, "点_" + p, nx - pipArea * 0.5f + p * (pipW + pipGap), cy + 84f, pipW, 6f,
                                p < curLv ? (enabled ? InkWash.Gold : BattlePalette.CopperInner) : new Color(.08f, .16f, .15f, .92f));
                        }
                    }
                }

                // === 绘制右侧暖宣纸雕花详卡 ===
                if (selectedDef != null)
                {
                    int curLv = meta == null ? 0 : MetaProgressionEngine.GetDoctrineLevel(meta.Profile, selectedDef.Id);
                    int nextCost = meta == null ? -1 : MetaProgressionEngine.GetNextUpgradeCost(meta.Profile, selectedDef);
                    bool isMax = curLv >= selectedDef.MaxLevel || nextCost < 0;
                    bool canAfford = !readOnly && !isMax && balance >= nextCost;

                    // 顶部分支玉印 + 大号纹章居中展示
                    Image aura = UiSkin.Icon(ui, detailContent, UiSkin.HeroAuraGlow, 158, -6, 230, new Color(.88f, .76f, .44f, .55f), "详卡背光");
                    aura.raycastTarget = false;
                    UiSkin.Icon(ui, detailContent, UiSkin.DoctrineNodeIconPath(selectedDef.Id), 193, 24, 160, Color.white, "详卡主纹章");

                    Image tagPill = AppTheme.Box(ui, detailContent, "分支签", 183, 194, 180, 34, BattlePalette.Jade);
                    AppTheme.Label(ui, tagPill.transform, selectedDef.BranchName + "  ·  Lv " + curLv + " / " + selectedDef.MaxLevel,
                        0, 0, 180, 34, 19, InkWash.Silk, TextAnchor.MiddleCenter);

                    AppTheme.Title(ui, detailContent, selectedDef.Name, 20, 236, 506, 52, 38, BattlePalette.Ink, TextAnchor.MiddleCenter);

                    // 粗体金槽进度条
                    float barW = 360f;
                    float barGap = 8f;
                    float segW = (barW - barGap * Math.Max(0, selectedDef.MaxLevel - 1)) / Math.Max(1, selectedDef.MaxLevel);
                    for (int p = 0; p < selectedDef.MaxLevel; p++)
                    {
                        Image seg = AppTheme.Box(ui, detailContent, "详卡槽_" + p, 93 + p * (segW + barGap), 298, segW, 14,
                            p < curLv ? BattlePalette.Copper : new Color(.78f, .72f, .60f, .85f));
                        UiSkin.DrawRectBorder(ui, seg.rectTransform, "槽边", 0, 0, segW, 14, 1f, BattlePalette.CopperRim);
                    }

                    // 宣纸说明区
                    Image descCard = AppTheme.Box(ui, detailContent, "兵书说明卡", 22, 334, 502, 118, PaperCard);
                    UiSkin.DrawRectBorder(ui, descCard.rectTransform, "说明边", 0, 0, 502, 118, 1.2f, BattlePalette.Copper);
                    AppTheme.Label(ui, descCard.transform, "兵书要义", 18, 10, 466, 28, 18, PaperMuted);
                    AppTheme.Label(ui, descCard.transform, selectedDef.Summary, 18, 42, 466, 66, 23, BattlePalette.Ink, TextAnchor.UpperLeft);

                    // 当前 vs 下级对比双框
                    Image curBox = AppTheme.Box(ui, detailContent, "当前效果卡", 22, 470, 240, 106, PaperCard);
                    UiSkin.DrawRectBorder(ui, curBox.rectTransform, "当前边", 0, 0, 240, 106, 1.2f, BattlePalette.Copper);
                    bool doctrineOn = meta == null || meta.DoctrineEnabled;
                    AppTheme.Label(ui, curBox.transform, doctrineOn ? "当前生效" : "当前净阵（未启用）", 14, 10, 212, 28, 18, PaperMuted, TextAnchor.MiddleCenter);
                    AppTheme.Title(ui, curBox.transform, FormatEffectValue(selectedDef, curLv), 14, 42, 212, 52, 34, BattlePalette.Jade, TextAnchor.MiddleCenter);

                    AppTheme.Title(ui, detailContent, "›", 262, 496, 22, 50, 32, BattlePalette.CopperRim, TextAnchor.MiddleCenter);

                    Image nxtBox = AppTheme.Box(ui, detailContent, "下级效果卡", 284, 470, 240, 106, PaperCard);
                    UiSkin.DrawRectBorder(ui, nxtBox.rectTransform, "下级边", 0, 0, 240, 106, 1.2f, isMax ? BattlePalette.Leaf : BattlePalette.Danger);
                    AppTheme.Label(ui, nxtBox.transform, isMax ? "最高境界" : "研习后达到", 14, 10, 212, 28, 18, PaperMuted, TextAnchor.MiddleCenter);
                    AppTheme.Title(ui, nxtBox.transform, isMax ? "已臻圆满" : FormatEffectValue(selectedDef, curLv + 1),
                        14, 42, 212, 52, isMax ? 28 : 34, isMax ? BattlePalette.Jade : BattlePalette.Danger, TextAnchor.MiddleCenter);

                    // 唯一朱砂主行动按钮（保持确定性对象名「升级军略_<id>」兼容测试与自动化）
                    string capId = selectedDef.Id;
                    string capName = selectedDef.Name;
                    string btnLabel = isMax ? "已臻满级" : ("研习兵书  ·  " + nextCost + " 军功");
                    UiButton upBtn = AppTheme.Button(ui, detailContent, btnLabel, 22, 608, 502, 82, () =>
                    {
                        if (meta == null) return;
                        string err;
                        if (meta.TryUpgradeDoctrine(capId, out err))
                        {
                            feedbackText.text = meta.DoctrineEnabled
                                ? "已研习「" + capName + "」并永久生效！"
                                : "已研习「" + capName + "」（当前净阵挑战中，切回「军略生效」后启用）";
                            if (refreshAll != null) refreshAll();
                        }
                        else if (!string.IsNullOrEmpty(err))
                        {
                            feedbackText.text = err;
                        }
                    }, canAfford ? BattlePalette.Danger : InkWash.Ink, 28);
                    upBtn.Rect.name = "升级军略_" + selectedDef.Id;
                    UiSkin.ApplyButtonSkin(ui, upBtn, canAfford ? UiSkin.BtnCrimson9Slice : UiSkin.BtnInk9Slice, 1.05f);
                    upBtn.Background.color = new Color(1, 1, 1, .01f);
                    upBtn.Button.interactable = canAfford;
                    upBtn.Label.color = canAfford ? InkWash.Silk : BattlePalette.CopperInner;

                    if (isMax)
                        UiSkin.MeritStamp(ui, detailContent, 372, 16, 146, "满级");
                }

                // 刷新底部实时总览
                if (!enabled)
                {
                    footerText.color = InkWash.Gold;
                    footerText.text = "【净阵模式】本局将禁用全部局外军略，以零加成纯策略挑战五关，成绩自动记录于独立净阵榜。";
                }
                else
                {
                    MetaBattleBonus bonus = meta == null ? new MetaBattleBonus() : meta.BuildBattleBonus();
                    footerText.color = InkWash.Silk;
                    footerText.text = BuildBonusSummary(bonus);
                }
            };

            refreshAll();
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                else UnityEngine.Object.DestroyImmediate(child);
            }
        }

        private static void ClearButtonRim(UiButton btn)
        {
            if (btn == null || btn.Rect == null) return;
            for (int i = btn.Rect.childCount - 1; i >= 0; i--)
            {
                Transform c = btn.Rect.GetChild(i);
                if (c.name.Contains("边") || c.name.Contains("高光") || c.name.Contains("漆金"))
                {
                    c.gameObject.SetActive(false);
                    if (Application.isPlaying) UnityEngine.Object.Destroy(c.gameObject);
                    else UnityEngine.Object.DestroyImmediate(c.gameObject);
                }
            }
        }

        private static string FormatEffectValue(MetaDoctrineDefinition def, int level)
        {
            if (level <= 0) return def.IsPercent ? "0%" : "0";
            float v = def.ValuePerLevel * level;
            if (def.IsPercent)
                return (def.EffectKey == "upgrade_discount" || def.EffectKey == "combo_cooldown" ? "-" : "+") + Mathf.RoundToInt(v * 100f) + "%";
            return "+" + Mathf.RoundToInt(v);
        }

        public static string BuildBonusSummary(MetaBattleBonus b)
        {
            if (b == null || !b.IsActive)
                return "当前局外军略总览：尚未研习任何节点（打完任意一局即可获得军功并点亮兵书星图）。";
            var parts = new List<string>();
            if (b.GlobalDamageAdd > 0f) parts.Add("全军伤害+" + Mathf.RoundToInt(b.GlobalDamageAdd * 100f) + "%");
            if (b.ArmorPierceAdd > 0f) parts.Add("破甲+" + Mathf.RoundToInt(b.ArmorPierceAdd * 100f) + "%");
            if (b.GlobalRangeAdd > 0f) parts.Add("射程+" + Mathf.RoundToInt(b.GlobalRangeAdd * 100f) + "%");
            if (b.BonusInitialGold > 0) parts.Add("初始军饷+" + b.BonusInitialGold);
            if (b.UpgradeCostDiscount > 0f) parts.Add("升阶-" + Mathf.RoundToInt(b.UpgradeCostDiscount * 100f) + "%");
            if (b.BonusCastleHealth > 0) parts.Add("城防+" + b.BonusCastleHealth);
            if (b.StratagemChargeAdd > 0f) parts.Add("军令充能+" + Mathf.RoundToInt(b.StratagemChargeAdd * 100f) + "%");
            if (b.StratagemRadiusAdd > 0f) parts.Add("军令范围+" + Mathf.RoundToInt(b.StratagemRadiusAdd * 100f) + "%");
            if (b.BonusFreeRerolls > 0) parts.Add("免费重策+" + b.BonusFreeRerolls);
            if (b.FactionComboCooldownReduce > 0f) parts.Add("合击冷却-" + Mathf.RoundToInt(b.FactionComboCooldownReduce * 100f) + "%");
            if (b.GlobalFactionComboDamageAdd > 0f) parts.Add("合击伤+" + Mathf.RoundToInt(b.GlobalFactionComboDamageAdd * 100f) + "%");
            if (b.StatusTargetDamageAdd > 0f) parts.Add("异常增伤+" + Mathf.RoundToInt(b.StatusTargetDamageAdd * 100f) + "%");
            return "当前局外生效（总 " + b.TotalDoctrineLevel + " 级）：" + string.Join(" · ", parts.ToArray());
        }
    }
}

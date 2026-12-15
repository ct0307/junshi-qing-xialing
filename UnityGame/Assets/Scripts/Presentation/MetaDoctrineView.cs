using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 子项目 B1 全屏绘卷「军略养成」：4 分支 12 节点阶梯升级、免费一键重置、净阵模式开关与实时总览。
    public static class MetaDoctrineView
    {
        private static readonly Color DeepInk = UiFactory.Hex("0B2223");
        private static readonly Color ColumnBg = UiFactory.Hex("0E2624");
        private static readonly Color NodeBg = UiFactory.Hex("15332F");
        private static readonly Color NodeMaxBg = UiFactory.Hex("1E4434");

        public static void Build(RectTransform root, GameFlow game, UiFactory ui, GameDatabase database, MetaProfileService meta)
        {
            UiSkin.PageBackdrop(ui, root, true);
            Image ground = AppTheme.Box(ui, root, "军略底色", 0, 0, 1920, 1080, new Color(.024f, .087f, .091f, .92f));
            StageBleed.Attach(ground, true);
            InkWash.Fade(ui, root, "页眉墨韵", 0, 1920, 520, true, true);
            Image bar = AppTheme.Box(ui, root, "绘卷页眉底", 0, 0, 1920, 118, InkWash.Glass);
            StageBleed.Attach(bar, false);

            UiButton backBtn = AppTheme.Button(ui, root, "‹ 返回", 48, 25, 144, 68, game.ShowMainMenu, InkWash.Glass, 26);
            backBtn.Rect.name = "军略返回";
            backBtn.Label.color = InkWash.Silk;
            UiFactory.ExpandHitArea(backBtn.Background, 12);

            AppTheme.Title(ui, root, "军略养成 · 运筹帷幄", 224, 18, 520, 80, 44, InkWash.Silk);

            // 顶栏右侧：余额 + 净阵切换 + 免费重置
            Image meritPill = AppTheme.Box(ui, root, "军略余额底", 790, 26, 300, 66, DeepInk);
            UiSkin.DrawRectBorder(ui, meritPill.rectTransform, "军略余额边", 0, 0, 300, 66, 1.5f, BattlePalette.Copper);
            Text meritText = AppTheme.Title(ui, root, "", 802, 28, 276, 62, 27, InkWash.Gold, TextAnchor.MiddleCenter);
            meritText.gameObject.name = "军略余额文本";

            Action refreshAll = null;

            // 提示反馈条
            Text feedbackText = AppTheme.Label(ui, root, "升级军略后永久生效，随时可免费一键洗点；切换「净阵挑战」则以零加成独立计榜。",
                48, 132, 1824, 42, 22, InkWash.Gold);
            feedbackText.gameObject.name = "军略提示文本";

            UiButton toggleModeBtn = AppTheme.Button(ui, root, "", 1110, 24, 370, 70, () =>
            {
                if (meta == null) return;
                meta.SetDoctrineEnabled(!meta.DoctrineEnabled);
                if (refreshAll != null) refreshAll();
            }, BattlePalette.Jade, 24);
            toggleModeBtn.Rect.name = "军略净阵开关";
            UiFactory.ExpandHitArea(toggleModeBtn.Background, 8);

            UiButton resetBtn = AppTheme.Button(ui, root, "", 1500, 24, 372, 70, () =>
            {
                if (meta == null) return;
                int refunded = meta.ResetAllDoctrines();
                if (refunded > 0)
                {
                    feedbackText.text = "已免费重置全部军略，全额返还 " + refunded + " 军功！";
                    if (refreshAll != null) refreshAll();
                }
            }, InkWash.Ink, 24);
            resetBtn.Rect.name = "军略免费重置";
            UiFactory.ExpandHitArea(resetBtn.Background, 8);

            // 4 列分支容器
            RectTransform board = ui.Rect(root, "军略分支棋盘", 48, 184, 1824, 766);

            // 底部实时加成总览条
            Image footer = AppTheme.Box(ui, root, "军略总览底", 48, 966, 1824, 76, DeepInk);
            UiSkin.DrawRectBorder(ui, footer.rectTransform, "军略总览边", 0, 0, 1824, 76, 1.5f, BattlePalette.Copper);
            Text footerText = AppTheme.Label(ui, root, "", 70, 972, 1780, 64, 22, InkWash.Silk);
            footerText.gameObject.name = "军略总览文本";

            string[] branchKeys = { "offense", "economy", "stratagem", "synergy" };
            string[] branchTitles = { "兵法 · 锋芒破敌", "军政 · 富国固防", "策令 · 奇谋连发", "合击 · 势如破竹" };
            Color[] branchAccents = { BattlePalette.Danger, BattlePalette.FactionQun, BattlePalette.FactionWei, BattlePalette.FactionShu };

            refreshAll = () =>
            {
                for (int i = board.childCount - 1; i >= 0; i--)
                {
                    GameObject child = board.GetChild(i).gameObject;
                    child.SetActive(false);
                    if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                    else UnityEngine.Object.DestroyImmediate(child);
                }

                bool readOnly = meta != null && meta.ReadOnlyFutureVersion;
                int balance = meta == null ? 0 : meta.MeritBalance;
                int invested = meta == null ? 0 : meta.InvestedMerit;
                bool enabled = meta == null || meta.DoctrineEnabled;

                meritText.text = "当前军功  " + balance;
                if (readOnly)
                    feedbackText.text = "检测到更高版本存档，当前为只读保护模式（禁止升级/重置，防止覆盖新存档）。";
                toggleModeBtn.Button.interactable = !readOnly;
                toggleModeBtn.Background.color = enabled ? BattlePalette.Jade : BattlePalette.CopperRim;
                toggleModeBtn.Label.color = InkWash.Silk;
                toggleModeBtn.Label.text = enabled ? "军略生效中（点切净阵）" : "净阵挑战中（点启军略）";

                resetBtn.Button.interactable = !readOnly && invested > 0;
                resetBtn.Background.color = !readOnly && invested > 0 ? BattlePalette.Mist : InkWash.Ink;
                resetBtn.Label.color = !readOnly && invested > 0 ? BattlePalette.Ink : BattlePalette.Muted;
                resetBtn.Label.text = invested > 0 ? "免费重置（返 " + invested + "）" : "免费重置（未投入）";

                MetaConfig config = database == null ? null : database.Meta;
                const float colW = 441f;
                const float colGap = 20f;
                const float colH = 766f;

                for (int b = 0; b < branchKeys.Length; b++)
                {
                    float bx = b * (colW + colGap);
                    RectTransform col = AppTheme.Box(ui, board, "分支_" + branchKeys[b], bx, 0, colW, colH, ColumnBg).rectTransform;
                    UiSkin.DrawRectBorder(ui, col, "分支边", 0, 0, colW, colH, 1.5f, BattlePalette.CopperRim);
                    AppTheme.Box(ui, col, "分支顶条", 0, 0, colW, 56, new Color(branchAccents[b].r, branchAccents[b].g, branchAccents[b].b, .85f));
                    AppTheme.Title(ui, col, branchTitles[b], 18, 6, colW - 36, 44, 26, InkWash.Silk);

                    if (config == null || config.Doctrines == null) continue;
                    int slotIdx = 0;
                    for (int i = 0; i < config.Doctrines.Count; i++)
                    {
                        MetaDoctrineDefinition def = config.Doctrines[i];
                        if (def == null || def.Branch != branchKeys[b]) continue;
                        int curLv = meta == null ? 0 : MetaProgressionEngine.GetDoctrineLevel(meta.Profile, def.Id);
                        int nextCost = meta == null ? -1 : MetaProgressionEngine.GetNextUpgradeCost(meta.Profile, def);
                        bool isMax = curLv >= def.MaxLevel || nextCost < 0;
                        bool canAfford = !isMax && balance >= nextCost;

                        float ny = 72f + slotIdx * 228f;
                        RectTransform card = AppTheme.Box(ui, col, "军略卡_" + def.Id, 16, ny, colW - 32, 212, isMax ? NodeMaxBg : NodeBg).rectTransform;
                        UiSkin.DrawRectBorder(ui, card, "卡边", 0, 0, colW - 32, 212, curLv > 0 ? 1.8f : 1f,
                            isMax ? InkWash.Gold : BattlePalette.CopperRim);

                        AppTheme.Title(ui, card, def.Name, 16, 10, 260, 40, 27, InkWash.Silk);
                        AppTheme.Label(ui, card, "Lv " + curLv + " / " + def.MaxLevel, 278, 14, 114, 34, 21,
                            isMax ? InkWash.Gold : InkWash.Jade, TextAnchor.MiddleRight);

                        // 等级刻度槽
                        float pipAreaW = colW - 64f;
                        float pipGap = 6f;
                        float pipW = (pipAreaW - pipGap * Math.Max(0, def.MaxLevel - 1)) / Math.Max(1, def.MaxLevel);
                        for (int p = 0; p < def.MaxLevel; p++)
                        {
                            AppTheme.Box(ui, card, "格_" + p, 16 + p * (pipW + pipGap), 56, pipW, 10,
                                p < curLv ? InkWash.Gold : DeepInk);
                        }

                        AppTheme.Label(ui, card, def.Summary, 16, 74, colW - 64, 42, 19, BattlePalette.CopperInner, TextAnchor.UpperLeft);
                        string effectLine = "当前：" + FormatEffectValue(def, curLv) + (isMax ? "（已满级）" : "  →  下级 " + FormatEffectValue(def, curLv + 1));
                        AppTheme.Label(ui, card, effectLine, 16, 114, colW - 64, 30, 19, InkWash.Silk);

                        string capturedId = def.Id;
                        string capturedName = def.Name;
                        string btnLabel = isMax ? "已臻满级" : ("研习  ·  " + nextCost + " 军功");
                        Color btnColor = isMax ? InkWash.Ink : (canAfford ? BattlePalette.Danger : DeepInk);
                        UiButton upBtn = AppTheme.Button(ui, card, btnLabel, 16, 148, colW - 64, 50, () =>
                        {
                            if (meta == null) return;
                            string err;
                            if (meta.TryUpgradeDoctrine(capturedId, out err))
                            {
                                feedbackText.text = "已研习「" + capturedName + "」并永久生效！";
                                if (refreshAll != null) refreshAll();
                            }
                            else if (!string.IsNullOrEmpty(err))
                            {
                                feedbackText.text = err;
                            }
                        }, btnColor, 22);
                        upBtn.Rect.name = "升级军略_" + def.Id;
                        upBtn.Button.interactable = !readOnly && canAfford;
                        upBtn.Label.color = !readOnly && canAfford ? InkWash.Silk : BattlePalette.Muted;
                        slotIdx++;
                    }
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
                return "当前局外军略总览：尚未研习任何节点（打完任意一局即可获得军功并开始强化）。";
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

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 商业级左右分栏战役结算页：左 MVP 破框大立绘舞台 + 右真毛笔鎏金捷报与决策区。
    // 只读取终局快照；保存及终局去重由 GameFlow 负责。
    public static class RaceResultView
    {
        private sealed class SummaryLine
        {
            public double Time;
            public int Order;
            public string Text;
        }

        public static RectTransform Create(UiFactory ui, RectTransform parent, GameDatabase database,
            LevelDefinition level, BattleSession session, Action retry, Action adjust, Action next,
            Action levels, RaceRecordResult result, FastestRecord historical, string ordinaryRecordIssue = "",
            Action retrySameFormation = null, BattleMetaSummary metaSummary = null, MetaProfileService meta = null,
            StoryResultData story = null)
        {
            RaceSnapshot snapshot = result.Snapshot;
            bool won = session.State == BattleState.Victory;
            RectTransform overlay = ui.Rect(parent, "竞速结算遮罩", 0, 0, 1920, 1080);
            Image shade = AppTheme.Box(ui, overlay, "结算背景遮罩", 0, 0, 1920, 1080, new Color(.02f, .07f, .06f, .78f), false);
            shade.raycastTarget = true;
            StageBleed.Attach(shade, true);

            // 1540×860 宽幅雕花底板，内部严格保持左右 64px 安全内边距，绝不压古铜雕花框。
            RectTransform panel = UiSkin.OrnatePanel(ui, overlay, "结算雕花底板", 190, 110, 1540, 860, true, 1.85f, true);
            Sprite rGrain = ui.LoadSprite("Game/UiSkin/paper_grain");
            if (rGrain != null)
            {
                Image gImg = ui.Box(panel, "结算宣纸肌理", 44, 44, 1452, 772, new Color(1f, 1f, 1f, .13f), false);
                gImg.sprite = rGrain;
                gImg.preserveAspect = false;
                gImg.raycastTarget = false;
            }
            UiPanelReveal.Attach(panel.gameObject, 0.94f, 0.20f);

            var squad = new List<HeroUnit>(session.Heroes);
            squad.Sort((a, b) => b.Level != a.Level ? b.Level.CompareTo(a.Level) : a.SlotId.CompareTo(b.SlotId));

            // ════════════ 左栏：功勋名将舞台 (x=64, y=64, w=450, h=732) ════════════
            BuildMvpStage(ui, panel, database, meta, squad, won);

            // ════════════ 右栏：捷报与决策区 (x=548, y=64, w=928, h=732) ════════════
            RectTransform right = ui.Rect(panel, "结算右栏", 548, 64, 928, 732);

            // 顶部墨韵横幅 (h=118)
            Image headerBg = ui.Box(right, "军报墨顶", 0, 0, 928, 118, new Color(.06f, .14f, .13f, .94f), false);
            Sprite rWash = ui.LoadSprite(UiSkin.MenuHeaderWashPath);
            if (rWash != null) { headerBg.sprite = rWash; headerBg.preserveAspect = false; headerBg.color = new Color(1f, 1f, 1f, .95f); }
            UiSkin.DrawRectBorder(ui, headerBg.rectTransform, "军报顶金边", 0, 0, 928, 118, 1.5f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .65f));

            RectTransform stamp = UiSkin.MeritStamp(ui, right, 16, 16, 86, won ? "捷" : "失");
            UiStampSlam.Attach(stamp.gameObject, 0.14f, 0.22f);
            if (!won)
            {
                Image crest = stamp.Find("龙纹印底") != null ? stamp.Find("龙纹印底").GetComponent<Image>() : null;
                if (crest != null) crest.color = new Color(.45f, .47f, .46f, .92f);
            }

            float titleWidth = story != null ? 400f : 560f;
            Text resTitle = AppTheme.Title(ui, right, won ? "守关大捷" : "此局失守", 118, 18, titleWidth, 82, 54, Color.white, TextAnchor.MiddleLeft);
            BattleTypography.HeroTitle(resTitle, 54, true);
            if (won) UiTextGradient.ApplyGold(resTitle, true);
            else UiTextGradient.ApplyCrimson(resTitle, true);

            // 关名副标 & 剧情短句（1 行，22px，干净留白）
            Text summary = AppTheme.Label(ui, right,
                level.Name + " · " + (won ? "全部波次完成，城防仍存。" : (session.DefeatReason ?? "城防归零。")),
                6, 128, 916, 40, 22, UiFactory.Hex("6D4A1A"), TextAnchor.MiddleLeft);
            if (story != null) AddStoryResultButton(ui, right, story, summary);

            // 主战报区
            RectTransform main = ui.Rect(right, "竞速结果摘要", 0, 178, 928, 468);
            bool compare = won && result.PreviousRecord != null && result.HasValidTime;
            int maxCastle = session.EffectiveCastleMaxHealth > 0 ? session.EffectiveCastleMaxHealth : level.CastleMaxHealth;
            // 3 指标卡：宽 294px，间距 23px，总宽 294*3 + 23*2 = 928px
            Stat(ui, main, "本次用时", BattleResultView.FormatRecordTime(snapshot.ElapsedSeconds), 0, 294);
            Stat(ui, main, compare ? "此前竞速最快" : "敌将击退", compare
                ? BattleResultView.FormatRecordTime(result.PreviousRecord.ElapsedMilliseconds / 1000.0)
                : snapshot.DefeatedBossCount + " / " + snapshot.ExpectedBossCount, 317, 294);
            Stat(ui, main, compare ? "快慢差值" : won ? "剩余城防" : "守至波次", compare
                ? Difference(result) : won ? session.CastleHealth + " / " + maxCastle
                : session.CurrentWave + " / " + level.Waves.Count, 634, 294);

            // 竞速状态 / 失守原因条（低对比温润松墨底 + 左侧 3px 金/赤竖标）
            Image verdictBar = AppTheme.Box(ui, main, "战况底", 0, 126, 928, 102, new Color(.09f, .19f, .19f, .92f), false);
            ui.Box(verdictBar.rectTransform, "战况竖标", 0, 0, 3, 102, won ? InkWash.Gold : BattlePalette.Danger, false);
            UiSkin.DrawRectBorder(ui, verdictBar.rectTransform, "战况边", 0, 0, 928, 102, 1.2f, BattlePalette.Copper);
            string verdict = won ? Feedback(true, snapshot, result) : FirstBreach(level, session.FirstBreach);
            AppTheme.Label(ui, verdictBar.transform, verdict, 24, 8, 882, 86, 22, InkWash.Silk, TextAnchor.MiddleLeft);

            // 城防/漏兵/余饷 1 行摘要
            AppTheme.Label(ui, main,
                "城防 " + session.CastleHealth + " / " + maxCastle + "    漏兵 " + snapshot.LeakedCount +
                "    敌将突破 " + snapshot.BossBreachCount + "    剩余军饷 " + session.Gold,
                4, 240, 920, 38, 22, BattlePalette.Ink, TextAnchor.MiddleLeft);

            // 本局军策 1 行摘要
            float nextY = 282f;
            string tacticSummary = BattleTacticModalView.BuildResultSummaryLine(session);
            if (!string.IsNullOrEmpty(tacticSummary))
            {
                Text tacticLabel = AppTheme.Label(ui, main, tacticSummary, 4, nextY, 920, 34, 20, BattlePalette.Copper, TextAnchor.MiddleLeft);
                tacticLabel.gameObject.name = "结算本局军策";
                nextY += 38f;
            }

            // 玉璧军功胶囊（保留 结算本局军功 与 结算全领 节点名）
            if (metaSummary != null && metaSummary.TotalMeritEarned > 0)
            {
                Image meritBar = AppTheme.Box(ui, main, "结算军功底", 0, nextY, 928, 62, InkWash.Ink, false);
                Sprite cap = ui.LoadSprite(UiSkin.PillCapsule9Slice);
                if (cap != null) { meritBar.sprite = cap; meritBar.type = Image.Type.Sliced; meritBar.pixelsPerUnitMultiplier = 1.15f; meritBar.color = Color.white; }
                else UiSkin.DrawRectBorder(ui, meritBar.rectTransform, "结算军功边", 0, 0, 928, 62, 1.2f, BattlePalette.Copper);
                UiSkin.Icon(ui, meritBar.transform, UiSkin.EmblemMeritToken, 10, 9, 44, Color.white, "结算玉璧");
                Text meritLabel = AppTheme.Label(ui, main, FormatMeritSummary(metaSummary), 62, nextY + 6, 854, 50, 19, InkWash.Gold, TextAnchor.MiddleLeft);
                meritLabel.gameObject.name = "结算本局军功";
                meritLabel.resizeTextForBestFit = true;
                meritLabel.resizeTextMinSize = 14;
                meritLabel.resizeTextMaxSize = 19;
                if (meta != null && !meta.ReadOnlyFutureVersion && meta.ClaimableAchievementCount > 0)
                {
                    UiFactory.FillWidth(meritLabel.rectTransform, 668);
                    var claim = AppTheme.Button(ui, main, "全领 " + meta.ClaimableAchievementCount + " 项", 734, nextY + 4, 186, 54,
                        null, BattlePalette.Danger, 21);
                    claim.Rect.name = "结算全领";
                    UiSkin.ApplyButtonSkin(ui, claim, UiSkin.BtnCrimson9Slice, 1.25f);
                    claim.Button.onClick.AddListener(() =>
                    {
                        GameAudio.Button();
                        int oldBal = meta.MeritBalance;
                        int earned = meta.ClaimAllAchievements();
                        claim.Label.text = "已领 +" + earned;
                        claim.Button.interactable = false;
                        metaSummary.NewMeritBalance = meta.MeritBalance;
                        metaSummary.NewlyClaimableAchievements = meta.ClaimableAchievementCount;
                        string prefix = "本局军功  +" + metaSummary.TotalMeritEarned + "  ·  余额 ";
                        UiNumberRoll.Attach(meritLabel, oldBal, meta.MeritBalance, prefix, metaSummary.NewlyClaimableAchievements > 0 ? "  ·  新达 " + metaSummary.NewlyClaimableAchievements + " 项军功可领！" : "", 0.45f);
                        if (!Application.isPlaying) meritLabel.text = FormatMeritSummary(metaSummary);
                    });
                }
                else
                {
                    UiNumberRoll.Attach(meritLabel, 0, metaSummary.NewMeritBalance,
                        FormatMeritPrefix(metaSummary),
                        metaSummary.NewlyClaimableAchievements > 0 ? "  ·  新达 " + metaSummary.NewlyClaimableAchievements + " 项军功可领！" : "", 0.48f);
                    if (!Application.isPlaying) meritLabel.text = FormatMeritSummary(metaSummary);
                }
                nextY += 68f;
            }

            string tip = won ? "全敌将击退即可参与竞速 · 三档倍率共用榜单，仅更快用时刷新纪录。" : RetryTip(session);
            AppTheme.Label(ui, main, tip, 4, nextY, 920, 34, 19, BattlePalette.Jade, TextAnchor.MiddleLeft);

            // 底部紧凑历史参考（保留 "普通通关历史参考 ..." 断言文本，收紧与上方规则说明间距）
            string old = historical == null ? "—" : BattleResultView.FormatRecordTime(historical.ElapsedMilliseconds / 1000.0) + " · " + historical.SpeedSummary;
            bool useSameFormation = !won && retrySameFormation != null;
            float histY = Mathf.Min(426f, nextY + 38f);
            AppTheme.Label(ui, main,
                (string.IsNullOrEmpty(ordinaryRecordIssue) ? "普通通关历史参考 " + old : ordinaryRecordIssue) + "  ·  " +
                (next == null && won ? "已至末关，可调阵冲击竞速最快。" :
                 useSameFormation ? "原阵再战沿用上局名单与站位。" :
                 level.FreePrepDeployment ? "调整阵容保留名单，备战免费部署。" : "调整阵容保留名单，新局重新招募。"),
                4, histY, 920, 34, 18, BattlePalette.Muted, TextAnchor.MiddleLeft);

            // 复盘详情区（右栏无缝切换，左栏 MVP 舞台保留不动）
            RectTransform details = ui.Rect(right, "竞速复盘详情", 0, 178, 928, 468);
            AppTheme.Label(ui, details, "倍率时长（有效运行实秒）  1× " + Seconds(snapshot.GetSpeedSeconds(1)) +
                "    2× " + Seconds(snapshot.GetSpeedSeconds(2)) + "    3× " + Seconds(snapshot.GetSpeedSeconds(3)),
                4, 0, 920, 44, 22, BattlePalette.Jade);
            AppTheme.Label(ui, details, FirstBreach(level, session.FirstBreach), 4, 52, 920, 82, 21, BattlePalette.Ink);
            var lines = BuildSummary(database, level, session, snapshot);
            var rows = new List<Text>();
            AppTheme.Label(ui, details, "真实部署、升级与有效倍率切换" + (snapshot.SummaryTruncated ? " · 轻量摘要已达上限，后续操作未保留" : ""),
                4, 144, 920, 36, 21, BattlePalette.Jade);
            for (int i = 0; i < 6; i++) rows.Add(AppTheme.Label(ui, details, "", 4, 188 + i * 36, 920, 34, 20, BattlePalette.Ink));
            int page = 0;
            Text pageText = AppTheme.Label(ui, details, "", 314, 412, 300, 52, 21, BattlePalette.Muted, TextAnchor.MiddleCenter);
            UiButton previous = null, forward = null;
            Action refresh = () =>
            {
                int count = Math.Max(1, (lines.Count + 5) / 6);
                for (int i = 0; i < rows.Count; i++) rows[i].text = page * 6 + i < lines.Count ? lines[page * 6 + i].Text : "";
                pageText.text = "摘要 " + (page + 1) + " / " + count;
                if (previous != null) previous.Button.interactable = page > 0;
                if (forward != null) forward.Button.interactable = page + 1 < count;
            };
            previous = AppTheme.Button(ui, details, "上一页", 0, 412, 220, 52, () => { page--; refresh(); }, BattlePalette.Mist, 22);
            previous.Rect.name = "竞速摘要上一页";
            UiSkin.ApplyButtonSkin(ui, previous, UiSkin.BtnMist9Slice, 1.3f);
            previous.Label.color = BattlePalette.Ink;
            forward = AppTheme.Button(ui, details, "下一页", 708, 412, 220, 52, () => { page++; refresh(); }, BattlePalette.Mist, 22);
            forward.Rect.name = "竞速摘要下一页";
            UiSkin.ApplyButtonSkin(ui, forward, UiSkin.BtnMist9Slice, 1.3f);
            forward.Label.color = BattlePalette.Ink;
            refresh();
            details.gameObject.SetActive(false);

            // 详情开关（右栏顶右）
            UiButton toggle = null;
            toggle = AppTheme.Button(ui, right, "查看详情", 732, 27, 178, 64, () =>
            {
                bool expanded = !details.gameObject.activeSelf;
                details.gameObject.SetActive(expanded);
                main.gameObject.SetActive(!expanded);
                toggle.Label.text = expanded ? "收起详情" : "查看详情";
            }, InkWash.Ink, 22);
            UiSkin.ApplyButtonSkin(ui, toggle, UiSkin.BtnInk9Slice, 1.25f);
            toggle.Label.color = InkWash.Gold;
            toggle.Rect.name = "竞速详情开关";
            UiFactory.ExpandHitArea(toggle.Background, 8);

            // 底部 4 枚操作按钮行（严格收在右栏 928px 内：w=218, gap=18 → 926px）
            bool hasNext = won && next != null;
            UiButton primaryRetry = ResultButton(ui, right, useSameFormation ? "原阵再战" : "重新推演", 0,
                useSameFormation ? retrySameFormation : retry, !hasNext, hasNext ? UiSkin.BtnMist9Slice : UiSkin.BtnCrimson9Slice);
            if (useSameFormation) primaryRetry.Rect.name = "结算原阵再战";
            ResultButton(ui, right, "调整阵容", 236, adjust, false, UiSkin.BtnMist9Slice);
            ResultButton(ui, right, !won ? "下一关需先通关" : next == null ? "战役已结束" : "下一关", 472, next, hasNext,
                hasNext ? UiSkin.BtnCrimson9Slice : UiSkin.BtnMist9Slice);
            ResultButton(ui, right, "返回关卡", 708, levels, false, UiSkin.BtnInk9Slice);
            return overlay;
        }

        private static void BuildMvpStage(UiFactory ui, RectTransform panel, GameDatabase database, MetaProfileService meta, List<HeroUnit> squad, bool won)
        {
            RectTransform stage = ui.Rect(panel, "结算MVP舞台", 64, 64, 450, 732);
            Image bg = ui.Box(stage, "MVP卷轴底", 0, 0, 450, 732, new Color(.051f, .129f, .125f, .95f), false);
            Sprite defeatBackdrop = won ? null : ui.LoadSprite(UiSkin.ResultDefeatBackdrop);
            Sprite mvpBackdrop = defeatBackdrop != null ? defeatBackdrop : ui.LoadSprite(UiSkin.ResultMvpBackdrop);
            if (mvpBackdrop != null)
            {
                Color stageTint = (won || defeatBackdrop != null) ? Color.white : new Color(.74f, .76f, .78f, 1f);
                Image bgStage = ui.Box(stage, "MVP演武台全景", 4, 4, 442, 724, stageTint, false);
                bgStage.sprite = mvpBackdrop;
                bgStage.preserveAspect = false;
                bgStage.raycastTarget = false;
            }
            else
            {
                Sprite wash = ui.LoadSprite("Game/UiSkin/cover_mountain_wash");
                if (wash != null)
                {
                    Image bgWash = ui.Box(stage, "MVP远山墨韵", 4, 4, 442, 724, new Color(1f, 1f, 1f, .22f), false);
                    bgWash.sprite = wash;
                    bgWash.preserveAspect = false;
                    bgWash.raycastTarget = false;
                }
            }
            UiSkin.DrawRectBorder(ui, bg.rectTransform, "MVP古铜内框", 0, 0, 450, 732, 2f, BattlePalette.Copper);
            UiSkin.DrawRectBorder(ui, bg.rectTransform, "MVP细内线", 8, 8, 434, 716, 1f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .32f));

            // 居中柔和暖金背光晕
            Color auraTint = won ? new Color(1f, .88f, .60f, .26f) : new Color(.78f, .62f, .52f, .18f);
            UiSkin.Icon(ui, stage, UiSkin.HeroAuraGlow, 5, 92, 440, auraTint, "MVP暖金背光");

            // 顶部雅致细金线标题（去掉生硬红块）
            ui.Box(stage, "MVP顶左线", 68, 46, 86, 1.5f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .55f), false);
            ui.Box(stage, "MVP顶右线", 296, 46, 86, 1.5f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .55f), false);
            AppTheme.Title(ui, stage, won ? "本局柱石" : "再整旗鼓", 154, 24, 142, 44, 23, InkWash.Gold, TextAnchor.MiddleCenter);

            // 解析本局核心守将（Level 最高、同阶首位；若无守将取助理或名册首位）
            HeroDefinition mvpDef = null;
            int mvpLevel = 0;
            if (squad.Count > 0 && squad[0] != null && squad[0].Definition != null)
            {
                mvpDef = squad[0].Definition;
                mvpLevel = squad[0].Level;
            }
            else if (meta != null && database != null && !string.IsNullOrEmpty(meta.AssistantHeroId))
            {
                mvpDef = database.FindHero(meta.AssistantHeroId);
            }
            if (mvpDef == null && database != null && database.Heroes.Count > 0)
                mvpDef = database.Heroes[0];

            // 脚底接地椭圆软阴影 + 优先使用 V4 半写实七分身展示立绘（缺失时回退原战斗小人）
            if (mvpDef != null)
            {
                Sprite showcase = ui.LoadSprite(UiSkin.HeroShowcasePath(mvpDef.Id));
                Image footShadow = ui.Box(stage, "MVP接地阴影", 85, 434, 280, 44, new Color(.02f, .04f, .04f, .46f), false);
                Sprite soft = UiVisualEffects.SoftCircleSprite;
                if (soft != null) { footShadow.sprite = soft; footShadow.preserveAspect = false; }
                footShadow.raycastTarget = false;
                footShadow.gameObject.SetActive(showcase == null);

                Image heroPic;
                if (showcase != null)
                {
                    heroPic = ui.Box(stage, "MVP大立绘", 16, 68, 418, 456, Color.white, false);
                    heroPic.sprite = showcase;
                    heroPic.preserveAspect = true;
                    heroPic.raycastTarget = false;
                }
                else
                {
                    heroPic = ui.Picture(stage, mvpDef.SpriteId, 7, 72, 436, 436);
                    heroPic.name = "MVP大立绘";
                    heroPic.preserveAspect = true;
                }
                Shadow drop = heroPic.gameObject.AddComponent<Shadow>();
                drop.effectDistance = new Vector2(-3f, -5f);
                drop.effectColor = new Color(.02f, .01f, .01f, showcase != null ? .34f : .48f);

                // 下方分隔线
                ui.Box(stage, "MVP名牌分隔", 74, 518, 302, 1.5f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .48f), false);

                // 端庄宋体武将名
                Text mvpName = AppTheme.Title(ui, stage, mvpDef.Name, 20, 526, 410, 54, 38, InkWash.Silk, TextAnchor.MiddleCenter);
                BattleTypography.HeroTitle(mvpName, 38, false);
                UiTextGradient.ApplyGold(mvpName, false);

                string sub = mvpLevel > 0 ? (mvpLevel + "阶 · " + mvpDef.Role) : mvpDef.Role;
                AppTheme.Label(ui, stage, sub, 20, 582, 410, 32, 20, InkWash.Gold, TextAnchor.MiddleCenter);
            }

            // 底部紧凑横排本局出阵其他高阶将 52×52 小头像（最多 5 枚）
            int othersStart = squad.Count > 0 ? 1 : 0;
            int othersCount = Math.Min(5, Math.Max(0, squad.Count - othersStart));
            if (othersCount > 0)
            {
                float avSize = 52f;
                float avGap = 14f;
                float totalW = othersCount * avSize + (othersCount - 1) * avGap;
                float startX = (450f - totalW) * 0.5f;
                for (int i = 0; i < othersCount; i++)
                {
                    HeroUnit hu = squad[othersStart + i];
                    if (hu == null || hu.Definition == null) continue;
                    Image frame = ui.Box(stage, "结算阵容框_" + i, startX + i * (avSize + avGap), 642, avSize, avSize, new Color(.08f, .18f, .17f, .90f), false);
                    UiSkin.DrawRectBorder(ui, frame.rectTransform, "框", 0, 0, avSize, avSize, 1.2f, hu.Level >= 3 ? InkWash.Gold : BattlePalette.Copper);
                    Image port = ui.Picture(frame.transform, hu.Definition.SpriteId, 2, 2, avSize - 4, avSize - 4);
                    port.preserveAspect = true;
                    AppTheme.Label(ui, frame.transform, hu.Level + "阶", 0, avSize - 18, avSize - 2, 18, 12, InkWash.Gold, TextAnchor.LowerRight);
                }
            }
        }

        private static void AddStoryResultButton(UiFactory ui, RectTransform right, StoryResultData story, Text summary)
        {
            UiButton button = AppTheme.Button(ui, right, story.ButtonText, 526, 27, 178, 64,
                story.Open, InkWash.Ink, 21);
            button.Rect.name = "StoryResultRead";
            UiSkin.ApplyButtonSkin(ui, button, UiSkin.BtnInk9Slice, 1.25f);
            button.Label.color = InkWash.Gold;
            UiFactory.ExpandHitArea(button.Background, 8);

            if (string.IsNullOrEmpty(story.Subline)) return;
            float left = Mathf.Ceil(summary.preferredWidth) + 20f;
            float available = 916f - left;
            if (available <= 40f) return;
            Text sub = AppTheme.Label(ui, right, story.Subline, 6f + left, 128, available, 40, 22,
                BattlePalette.Jade, TextAnchor.MiddleLeft);
            sub.name = "StoryResultSubline";
            if (sub.preferredWidth > available || sub.preferredHeight > 40f)
            {
                sub.gameObject.SetActive(false);
                return;
            }
            summary.rectTransform.sizeDelta = new Vector2(left - 10f, 40f);
        }

        private static UiButton ResultButton(UiFactory ui, RectTransform parent, string text, float x, Action callback, bool primary, string skinPath)
        {
            UiButton button = AppTheme.Button(ui, parent, text, x, 662, 218, 70, callback,
                primary ? BattlePalette.Danger : BattlePalette.Mist, text.Length > 6 ? 21 : 25);
            button.Button.interactable = callback != null;
            UiSkin.ApplyButtonSkin(ui, button, skinPath, 1.2f);
            if (skinPath == UiSkin.BtnMist9Slice)
                button.Label.color = BattlePalette.Ink;
            else
                button.Label.color = InkWash.Silk;
            if (primary && callback != null) UiVisualEffects.ApplySheen(button);
            UiFactory.ExpandHitArea(button.Background, 6, 8, 6, 8);
            return button;
        }

        private static void Stat(UiFactory ui, RectTransform parent, string title, string value, float x, float width)
        {
            Image card = AppTheme.Box(ui, parent, title, x, 0, width, 108, UiFactory.Hex("F6EFE0"));
            UiSkin.DoubleFrame(ui, card.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 4);
            ui.Box(card.transform, "左侧色条", 4, 10, 4, 88, BattlePalette.Jade, false);
            AppTheme.Label(ui, parent, title, x + 20, 8, width - 36, 32, 19, BattlePalette.Muted);
            Text val = AppTheme.Label(ui, parent, value, x + 20, 38, width - 36, 62, 38, BattlePalette.Ink);
            BattleTypography.Numeric(val, 38, BattlePalette.Ink, false);
        }

        private static string RetryTip(BattleSession session)
        {
            if (session.Heroes.Count == 0)
                return "再战建议    先在备战时点「一键布阵」，再开战。";
            if (session.Gold >= 200)
                return "再战建议    还有 " + session.Gold + " 军饷未用。在首个漏兵波次前，优先升阶能覆盖该路线的守将。";
            if (session.LastBreach != null && session.LastBreach.IsBoss)
                return "再战建议    " + session.LastBreach.EnemyName + " 突破了城防。把单体强攻守将放在弯道内侧，留军令拦截敌将。";
            return "再战建议    把群攻守将放在首次漏兵路线的弯道内侧。敌军密集时切回 1×，留出更多攻击时间。";
        }

        private static string Difference(RaceRecordResult result)
        {
            if (!result.HasValidTime || result.PreviousRecord == null) return "—";
            long difference = result.CurrentRecord.ElapsedMilliseconds - result.PreviousRecord.ElapsedMilliseconds;
            return difference == 0 ? "相同用时" : (difference < 0 ? "快 " : "慢 ") + (Math.Abs(difference) / 1000.0).ToString("0.000") + " 秒";
        }

        private static string Feedback(bool won, RaceSnapshot snapshot, RaceRecordResult result)
        {
            if (!snapshot.IsEligible) return (won ? "守关成功；未满足竞速资格" : "未满足竞速资格") + "\n" + snapshot.IneligibilityReason;
            if (!string.IsNullOrEmpty(result.IneligibilityReason)) return "本局满足竞速资格，但竞速纪录未保存\n" + result.IneligibilityReason;
            if (result.IsFirstRecord) return "首次竞速纪录\n已保存本关首个全部敌将击退的合格成绩。";
            if (result.IsNewRecord) return "刷新竞速纪录 · " + Difference(result) + "\n已保存新的竞速最快。";
            if (result.IsEqualRecord) return "与竞速最快相同 · 未刷新\n保留此前纪录与策略摘要。";
            return "慢于竞速最快 · " + Difference(result) + "\n本局已完成合格通关，可调整阵容再试。";
        }

        private static string Seconds(double value) { return value.ToString("0.00") + "秒"; }

        private static string FirstBreach(LevelDefinition level, BreachRecord breach)
        {
            if (breach == null) return "首次突破：本局没有敌军突破记录。";
            string route = "未知路线";
            for (int i = 0; i < level.Routes.Count; i++) if (level.Routes[i].Id == breach.RouteId) route = "路线" + (i + 1);
            return "首次突破：" + BattleResultView.FormatRecordTime(breach.ElapsedSeconds) + " · 第" + breach.Wave + "波 · " + route + " · " + breach.EnemyName +
                (breach.IsBoss ? "（敌将）" : "") + "\n剩余生命 " + breach.Health.ToString("0.#") + "/" + breach.MaxHealth.ToString("0.#") + " · 当时军饷 " + breach.Gold + " · " + breach.Speed.ToString("0") + "×";
        }

        private static List<SummaryLine> BuildSummary(GameDatabase database, LevelDefinition level, BattleSession session, RaceSnapshot snapshot)
        {
            var lines = new List<SummaryLine>();
            foreach (RaceAction item in snapshot.Actions)
            {
                if (item.Kind == "stratagem")
                {
                    string stratagemName = level.Stratagem != null && level.Stratagem.Id == item.HeroId && !string.IsNullOrEmpty(level.Stratagem.Name)
                        ? level.Stratagem.Name : item.HeroId;
                    lines.Add(new SummaryLine { Time = item.ElapsedSeconds, Order = lines.Count, Text = BattleResultView.FormatRecordTime(item.ElapsedSeconds) + "  军师下令 " + stratagemName +
                        " · 破敌×" + item.SlotId + " · 余饷" + item.Gold });
                    continue;
                }
                HeroDefinition hero = database.FindHero(item.HeroId);
                string kind = item.Kind == "recruit" ? "招募" : item.Kind == "upgrade" ? "升阶" : item.Kind == "move" ? "调位" : item.Kind == "recall" ? "撤回" : item.Kind;
                lines.Add(new SummaryLine { Time = item.ElapsedSeconds, Order = lines.Count, Text = BattleResultView.FormatRecordTime(item.ElapsedSeconds) + "  " + kind + " " + (hero == null ? item.HeroId : hero.Name) +
                    " · " + PlacementName(level, item.SlotId) + " · " + item.Level + "阶 · 余饷" + item.Gold });
            }
            foreach (RaceSpeedChange item in snapshot.SpeedChanges)
                lines.Add(new SummaryLine { Time = item.ElapsedSeconds, Order = lines.Count, Text = BattleResultView.FormatRecordTime(item.ElapsedSeconds) + "  有效进军 " + item.Speed + "×" });
            lines.Sort((a, b) => { int time = a.Time.CompareTo(b.Time); return time == 0 ? a.Order.CompareTo(b.Order) : time; });
            if (lines.Count == 0) lines.Add(new SummaryLine { Time = 0, Text = "本局未记录部署、升级或有效倍率切换。" });
            return lines;
        }

        private static string FormatMeritPrefix(BattleMetaSummary s)
        {
            var parts = new List<string>();
            parts.Add((s.Victory ? "守关" : "保底") + " +" + s.BaseMerit);
            if (s.FirstClearBonus > 0) parts.Add("首通 +" + s.FirstClearBonus);
            if (s.PerfectClearBonus > 0) parts.Add("完美 +" + s.PerfectClearBonus);
            if (s.AllBossBonus > 0) parts.Add("斩将 +" + s.AllBossBonus);
            return "本局军功 +" + s.TotalMeritEarned + "（" + string.Join("·", parts.ToArray()) + "） · 余额 ";
        }

        private static string FormatMeritSummary(BattleMetaSummary s)
        {
            string line = FormatMeritPrefix(s) + s.NewMeritBalance;
            if (s.NewlyClaimableAchievements > 0)
                line += " · 新达 " + s.NewlyClaimableAchievements + " 项可领！";
            return line;
        }

        private static string PlacementName(LevelDefinition level, int id)
        {
            if (!DeploymentRules.Active(level)) return "阵位" + id;
            SlotDefinition slot = level.Slots.Find(s => s.Id == id);
            if (slot == null) return "已记录落位";
            string horizontal = slot.Position.X < 640 ? "左" : slot.Position.X > 1280 ? "右" : "中";
            string vertical = slot.Position.Y < 390 ? "上" : slot.Position.Y > 630 ? "下" : "部";
            return horizontal + vertical + "布阵区";
        }
    }
}

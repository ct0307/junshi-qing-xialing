using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 只读取终局快照；保存及终局去重由GameFlow负责。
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
            Image shade = AppTheme.Box(ui, overlay, "结算背景遮罩", 0, 0, 1920, 1080, new Color(.025f, .085f, .065f, .72f), false);
            shade.raycastTarget = true; StageBleed.Attach(shade, true);
            RectTransform panel = AppTheme.Box(ui, overlay, "竞速结算纸面", 340, 80, 1240, 920, BattlePalette.Silk).rectTransform;
            UiPanelReveal.Attach(panel.gameObject, 0.94f, 0.20f);
            UiSkin.DoubleFrame(ui, panel, BattlePalette.Copper, BattlePalette.CopperInner, false, 6);
            Image rTop = ui.Box(panel, "军报墨顶", 2, 2, 1236, 192, Color.white, false);
            Sprite rWash = ui.LoadSprite(UiSkin.MenuHeaderWashPath);
            if (rWash != null) { rTop.sprite = rWash; rTop.preserveAspect = false; }
            else rTop.color = InkWash.Ink;
            ui.Box(panel, "分隔", 40, 184, 1160, 1.5f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .60f), false);
            UiSkin.SealBadge(ui, panel, "结算令印", won ? "捷" : "失", 40, 36, 70, 75,
                won ? BattlePalette.FactionShu : BattlePalette.Danger, 38);
            AppTheme.Title(ui, panel, won ? "守关大捷" : "此局失守", 140, 28, story == null ? 790f : 540f, 75, 46, won ? InkWash.Silk : InkWash.Alert);
            Text summary = AppTheme.Label(ui, panel, level.Name + " · " + (won ? "全部波次完成，城防仍存。" : (session.DefeatReason ?? "城防归零。")), 42, 118, 1156, 52, 26, InkWash.Gold);
            if (story != null) AddStoryResultButton(ui, panel, story, summary);

            RectTransform main = ui.Rect(panel, "竞速结果摘要", 40, 204, 1160, 590);
            Stat(ui, main, "本次用时", BattleResultView.FormatRecordTime(snapshot.ElapsedSeconds), 0);
            bool compare = won && result.PreviousRecord != null && result.HasValidTime;
            Stat(ui, main, compare ? "此前竞速最快" : "敌将击退", compare
                ? BattleResultView.FormatRecordTime(result.PreviousRecord.ElapsedMilliseconds / 1000.0)
                : snapshot.DefeatedBossCount + " / " + snapshot.ExpectedBossCount, 394);
            int maxCastle = session.EffectiveCastleMaxHealth > 0 ? session.EffectiveCastleMaxHealth : level.CastleMaxHealth;
            Stat(ui, main, compare ? "快慢差值" : won ? "剩余城防" : "守至波次", compare
                ? Difference(result) : won ? session.CastleHealth + " / " + maxCastle
                : session.CurrentWave + " / " + level.Waves.Count, 788);
            AppTheme.Box(ui, main, "战况底", 0, 135, 1160, 140, InkWash.Ink);
            string verdict = won ? Feedback(true, snapshot, result) : FirstBreach(level, session.FirstBreach);
            AppTheme.Label(ui, main, verdict, 24, 148, 1112, 112, 27, InkWash.Silk);
            string tacticSummary = BattleTacticModalView.BuildResultSummaryLine(session);
            AppTheme.Label(ui, main, "城防 " + session.CastleHealth + " / " + maxCastle + "    漏兵 " + snapshot.LeakedCount +
                "    敌将突破 " + snapshot.BossBreachCount + "    剩余军饷 " + session.Gold,
                0, 290, 1160, 48, 27);
            float nextY = 340f;
            if (!string.IsNullOrEmpty(tacticSummary))
            {
                Text tacticLabel = AppTheme.Label(ui, main, tacticSummary, 0, nextY, 1160, 40, 23, BattlePalette.Copper);
                tacticLabel.gameObject.name = "结算本局军策";
                nextY += 42f;
            }
            if (metaSummary != null && metaSummary.TotalMeritEarned > 0)
            {
                Image meritBar = AppTheme.Box(ui, main, "结算军功底", 0, nextY, 1160, 48, InkWash.Ink);
                Sprite cap = ui.LoadSprite(UiSkin.PillCapsule9Slice);
                if (cap != null) { meritBar.sprite = cap; meritBar.type = Image.Type.Sliced; meritBar.pixelsPerUnitMultiplier = 1.15f; meritBar.color = Color.white; }
                else UiSkin.DrawRectBorder(ui, meritBar.rectTransform, "结算军功边", 0, 0, 1160, 48, 1.2f, BattlePalette.Copper);
                UiSkin.Icon(ui, meritBar.transform, UiSkin.EmblemMeritToken, 10, 4, 40, Color.white, "结算玉璧");
                Text meritLabel = AppTheme.Label(ui, main, FormatMeritSummary(metaSummary), 58, nextY + 3, 1086, 42, 22, InkWash.Gold);
                meritLabel.gameObject.name = "结算本局军功";
                if (meta != null && !meta.ReadOnlyFutureVersion && meta.ClaimableAchievementCount > 0)
                {
                    UiFactory.FillWidth(meritLabel.rectTransform, 820);
                    var claim = AppTheme.Button(ui, main, "全领 " + meta.ClaimableAchievementCount + " 项", 902, nextY - 4, 248, 56,
                        null, BattlePalette.Danger, 23);
                    claim.Rect.name = "结算全领";
                    claim.Button.onClick.AddListener(() =>
                    {
                        GameAudio.Button();
                        int earned = meta.ClaimAllAchievements();
                        claim.Label.text = "已领 +" + earned;
                        claim.Button.interactable = false;
                        metaSummary.NewMeritBalance = meta.MeritBalance;
                        metaSummary.NewlyClaimableAchievements = meta.ClaimableAchievementCount;
                        meritLabel.text = FormatMeritSummary(metaSummary);
                    });
                }
                nextY += 52f;
            }
            string tip = won ? "守关成功并击退全部敌将即可参与竞速。普通漏兵不影响资格。\n三档倍率共用榜单，只有更快的合格用时才刷新纪录。"
                : RetryTip(session);
            AppTheme.Label(ui, main, tip, 0, nextY, 1160, 82, 22, BattlePalette.Jade);
            string old = historical == null ? "—" : BattleResultView.FormatRecordTime(historical.ElapsedMilliseconds / 1000.0) + " · " + historical.SpeedSummary;
            bool useSameFormation = !won && retrySameFormation != null;
            AppTheme.Label(ui, main, (string.IsNullOrEmpty(ordinaryRecordIssue) ? "普通通关历史参考 " + old : ordinaryRecordIssue) + "\n" +
                (next == null && won ? "本战役已到末关；可调整阵容挑战自己的竞速最快。" :
                 useSameFormation ? "原阵再战沿用上局名单与可部署站位；调整阵容保留名单。" :
                 level.FreePrepDeployment ? "调整阵容保留本局名单，备战时可免费部署全部守将。" : "调整阵容保留本局名单，新局从初始军饷重新招募。"),
                0, 514, 1160, 74, 22, BattlePalette.Muted);

            RectTransform details = ui.Rect(panel, "竞速复盘详情", 40, 204, 1160, 590);
            AppTheme.Label(ui, details, "倍率时长（有效运行实秒）  1× " + Seconds(snapshot.GetSpeedSeconds(1)) +
                "    2× " + Seconds(snapshot.GetSpeedSeconds(2)) + "    3× " + Seconds(snapshot.GetSpeedSeconds(3)), 0, 0, 1160, 57, 26, BattlePalette.Jade);
            AppTheme.Label(ui, details, FirstBreach(level, session.FirstBreach), 0, 72, 1160, 100, 24);
            var lines = BuildSummary(database, level, session, snapshot);
            var rows = new List<Text>();
            AppTheme.Label(ui, details, "真实部署、升级与有效倍率切换" + (snapshot.SummaryTruncated ? " · 轻量摘要已达上限，后续操作未保留" : ""), 0, 184, 1160, 48, 25, BattlePalette.Jade);
            for (int i = 0; i < 6; i++) rows.Add(AppTheme.Label(ui, details, "", 0, 244 + i * 43, 1160, 42, 23));
            int page = 0;
            Text pageText = AppTheme.Label(ui, details, "", 410, 518, 340, 66, 24, BattlePalette.Muted, TextAnchor.MiddleCenter);
            UiButton previous = null, forward = null;
            Action refresh = () => {
                int count = Math.Max(1, (lines.Count + 5) / 6);
                for (int i = 0; i < rows.Count; i++) rows[i].text = page * 6 + i < lines.Count ? lines[page * 6 + i].Text : "";
                pageText.text = "摘要 " + (page + 1) + " / " + count;
                if (previous != null) previous.Button.interactable = page > 0;
                if (forward != null) forward.Button.interactable = page + 1 < count;
            };
            previous = AppTheme.Button(ui, details, "上一页", 0, 518, 260, 66, () => { page--; refresh(); }, BattlePalette.Mist, 25);
            previous.Rect.name = "竞速摘要上一页";
            forward = AppTheme.Button(ui, details, "下一页", 900, 518, 260, 66, () => { page++; refresh(); }, BattlePalette.Mist, 25);
            forward.Rect.name = "竞速摘要下一页";
            refresh(); details.gameObject.SetActive(false);

            UiButton toggle = null;
            toggle = AppTheme.Button(ui, panel, "查看详情", 970, 28, 230, 76, () => {
                bool expanded = !details.gameObject.activeSelf;
                details.gameObject.SetActive(expanded); main.gameObject.SetActive(!expanded);
                toggle.Label.text = expanded ? "收起详情" : "查看详情";
            }, InkWash.Glass, 26);
            toggle.Label.color = InkWash.Gold;
            toggle.Rect.name = "竞速详情开关";
            UiFactory.ExpandHitArea(toggle.Background, 10);
            bool hasNext = won && next != null;
            UiButton primaryRetry = ResultButton(ui, panel, useSameFormation ? "原阵再战" : "重新推演", 40, useSameFormation ? retrySameFormation : retry, hasNext ? BattlePalette.Mist : BattlePalette.Danger);
            if (useSameFormation) primaryRetry.Rect.name = "结算原阵再战";
            ResultButton(ui, panel, "调整阵容", 338, adjust, BattlePalette.Mist);
            ResultButton(ui, panel, !won ? "下一关需先通关" : next == null ? "战役已结束" : "下一关", 636, next, hasNext ? BattlePalette.Danger : BattlePalette.Mist);
            ResultButton(ui, panel, "返回关卡", 934, levels, BattlePalette.Mist);
            return overlay;
        }

        // 战报阅读入口：纸面相对 (714,28,220,76)，不遮盖标题下方的关名、告警、失败原因与重试反馈。
        private static void AddStoryResultButton(UiFactory ui, RectTransform panel, StoryResultData story, Text summary)
        {
            UiButton button = AppTheme.Button(ui, panel, story.ButtonText, 714, 28, 220, 76,
                story.Open, InkWash.Glass, 23);
            button.Rect.name = "StoryResultRead";
            button.Label.color = InkWash.Gold;
            // 热区向四周扩 8，仍与右侧从 970 开始的竞速详情开关（左扩 10 至 960）保持间隔。
            UiFactory.ExpandHitArea(button.Background, 8);

            // 关名和真实战况优先，剩余空间只放完整的一行剧情，保持手机横屏可读。
            if (string.IsNullOrEmpty(story.Subline)) return;
            float left = Mathf.Ceil(summary.preferredWidth) + 24f;
            float available = 1156f - left;
            if (available <= 0f) return;
            Text sub = AppTheme.Label(ui, panel, story.Subline, 42f + left, 118, available, 52, 24,
                InkWash.Silk, TextAnchor.MiddleLeft);
            sub.name = "StoryResultSubline";
            if (sub.preferredWidth > available || sub.preferredHeight > 52f)
            {
                sub.gameObject.SetActive(false);
                return;
            }
            summary.rectTransform.sizeDelta = new Vector2(left - 12f, 52f);
        }

        private static UiButton ResultButton(UiFactory ui, RectTransform panel, string text, float x, Action callback, Color color)
        {
            UiButton button = AppTheme.Button(ui, panel, text, x, 826, 266, 70, callback, color, text.Length > 6 ? 24 : 28);
            button.Button.interactable = callback != null;
            UiFactory.ExpandHitArea(button.Background, 8, 10, 8, 10);
            return button;
        }
        private static void Stat(UiFactory ui, RectTransform parent, string title, string value, float x)
        {
            Image card = AppTheme.Box(ui, parent, title, x, 0, 372, 112, BattlePalette.Card);
            UiSkin.DoubleFrame(ui, card.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 4);
            AppTheme.Label(ui, parent, title, x + 20, 8, 332, 36, 21, BattlePalette.Muted);
            AppTheme.Label(ui, parent, value, x + 20, 44, 332, 62, 35, BattlePalette.Ink);
        }
        private static string RetryTip(BattleSession session)
        {
            if (session.Heroes.Count == 0)
                return "再战建议    先在备战时点「一键布阵」，再开战。";
            if (session.Gold >= 200)
                return "再战建议    还有 " + session.Gold + " 军饷未用。\n在首个漏兵波次前，优先升阶能覆盖这条路线的守将。";
            if (session.LastBreach != null && session.LastBreach.IsBoss)
                return "再战建议    " + session.LastBreach.EnemyName + " 突破了城防。\n把单体强攻守将放在弯道内侧，留军令拦截敌将。";
            return "再战建议    把群攻守将放在首次漏兵路线的弯道内侧。\n敌军密集时切回 1×，留出更多攻击时间。";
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
            // 同时刻的备战操作保持采集顺序，不由不稳定排序重排招募先后。
            lines.Sort((a, b) => { int time = a.Time.CompareTo(b.Time); return time == 0 ? a.Order.CompareTo(b.Order) : time; });
            if (lines.Count == 0) lines.Add(new SummaryLine { Time = 0, Text = "本局未记录部署、升级或有效倍率切换。" });
            return lines;
        }
        private static string FormatMeritSummary(BattleMetaSummary s)
        {
            var parts = new List<string>();
            parts.Add((s.Victory ? "守关" : "保底") + " +" + s.BaseMerit);
            if (s.FirstClearBonus > 0) parts.Add("首通 +" + s.FirstClearBonus);
            if (s.PerfectClearBonus > 0) parts.Add("完美 +" + s.PerfectClearBonus);
            if (s.AllBossBonus > 0) parts.Add("斩将 +" + s.AllBossBonus);
            string line = "本局军功  +" + s.TotalMeritEarned + "（" + string.Join(" · ", parts.ToArray()) + "）  ·  余额 " + s.NewMeritBalance;
            if (s.NewlyClaimableAchievements > 0)
                line += "  ·  新达 " + s.NewlyClaimableAchievements + " 项军功可领！";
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

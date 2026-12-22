using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        private int v2SpeedStep; // 0 -> 1x, 1 -> 1.5x, 2 -> 2x
        private readonly Text[] v2FocusStars = new Text[EndlessRoster.MaxSeats];

        public float V2SpeedFactor
        {
            get { return v2SpeedStep == 2 ? 2.0f : v2SpeedStep == 1 ? 1.5f : 1.0f; }
        }

        private int V2MaxSeats
        {
            get
            {
                if (!IsV2 || draft == null) return EndlessRoster.MaxSeats;
                return draft.CombatRevision <= EndlessDraft.V2CombatRevisionP15 ? EndlessV2Defs.Phase1TrioPool.Length : EndlessRoster.MaxSeats;
            }
        }

        private void CycleV2Speed()
        {
            v2SpeedStep = (v2SpeedStep + 1) % 3;
            string txt = v2SpeedStep == 2 ? "同步 2×" : v2SpeedStep == 1 ? "同步 1.5×" : "同步 1×";
            if (speedLabel != null) speedLabel.text = txt;
        }

        private void BuildV2FocusStars(Transform seatRect, int seat)
        {
            var star = Type(seatRect, "★", 8, 6, 30, 30, 22, UiFactory.Hex("F4C760"), TextAnchor.MiddleCenter);
            star.name = "聚焦星标_" + seat;
            star.raycastTarget = false;
            Outline ol = star.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.05f, 0.03f, 0.01f, 0.96f);
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            star.enabled = false;
            v2FocusStars[seat] = star;
        }

        private void UpdateV2FocusStars(EndlessDraft d)
        {
            for (int i = 0; i < v2FocusStars.Length; i++)
            {
                if (v2FocusStars[i] == null) continue;
                bool show = IsV2 && d != null && d.V2 != null && i < d.Roster.Count && d.Roster[i] == d.V2.FocusHero;
                v2FocusStars[i].enabled = show;
            }
        }

        private void ToggleV2FocusSeat(int seat)
        {
            if (!IsV2 || draft == null || draft.V2 == null || seat < 0 || seat >= draft.Roster.Count) return;
            int h = draft.Roster[seat];
            int next = draft.V2.FocusHero == h ? -1 : h;
            if (Session.SetEndlessV2FocusHero(next))
            {
                string name = EndlessRoster.Get(h).Name;
                Announce(next >= 0 ? "★ 聚焦 " + name + "（研习保底 0 号槽）" : "已取消聚焦 " + name);
                RefreshHud();
            }
        }

        private static Color V2QualityColor(EndlessV2Quality q)
        {
            switch (q)
            {
                case EndlessV2Quality.BasicSkill: return UiFactory.Hex("6EC2A9");
                case EndlessV2Quality.Common: return UiFactory.Hex("6EC2A9");
                case EndlessV2Quality.Rare: return UiFactory.Hex("B87CFF");
                case EndlessV2Quality.Precious: return UiFactory.Hex("F4C760");
                case EndlessV2Quality.Mythic: return UiFactory.Hex("FF5B52");
                default: return Color.white;
            }
        }

        private static Color V2QualityBg(EndlessV2Quality q)
        {
            switch (q)
            {
                case EndlessV2Quality.BasicSkill: return new Color(0.08f, 0.24f, 0.21f, 0.94f);
                case EndlessV2Quality.Common: return new Color(0.09f, 0.22f, 0.20f, 0.94f);
                case EndlessV2Quality.Rare: return new Color(0.18f, 0.11f, 0.28f, 0.95f);
                case EndlessV2Quality.Precious: return new Color(0.28f, 0.20f, 0.06f, 0.96f);
                case EndlessV2Quality.Mythic: return new Color(0.32f, 0.08f, 0.08f, 0.97f);
                default: return new Color(0.08f, 0.18f, 0.16f, 0.94f);
            }
        }

        private static readonly Regex V2NumberRegex = new Regex(
            @"([+\-−]?\d+(?:\.\d+)?%|×\d+(?:\.\d+)?|\d+(?:\.\d+)?\s*(?:秒|名|枚|支|击|把|道|敌|颗|站|次|倍|层|段|宽幅))",
            RegexOptions.Compiled);

        private static string HighlightV2Numbers(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (text.IndexOf("<color=", StringComparison.Ordinal) >= 0) return text;
            return V2NumberRegex.Replace(text, "<color=#7BFFB8><b>$1</b></color>");
        }

        private void V2UpgradePanel()
        {
            var d = draft;
            var v2 = d.V2;
            if (v2 == null) { Show(0); return; }

            InkHeading("研 习 军 帐", 32);
            if (IsRc7) Rc7ShopControls();
            int tier = v2.ShopTier;
            int tierIdx = Mathf.Clamp(tier - 1, 0, 4);
            bool rc2 = d.CombatRevision >= EndlessDraft.V2CombatRevisionRc2;
            float wC = EndlessV2Defs.GetShopWeightPerMille(tierIdx, 0, d.CombatRevision) / 10f;
            float wR = EndlessV2Defs.GetShopWeightPerMille(tierIdx, 1, d.CombatRevision) / 10f;
            float wP = EndlessV2Defs.GetShopWeightPerMille(tierIdx, 2, d.CombatRevision) / 10f;
            float wM = EndlessV2Defs.GetShopWeightPerMille(tierIdx, 3, d.CombatRevision) / 10f;

            // 顶部概率与保底状态栏
            var topBar = ui.Box(popup, "V2顶部状态栏", 120, 128, 1680, 68, new Color(0.04f, 0.12f, 0.11f, 0.92f), false).rectTransform;
            UiSkin.DrawRectBorder(ui, topBar, "顶栏边框", 0, 0, 1680, 68, 1.5f, Bronze);
            Type(topBar, "军帐 " + tier + " 阶", 20, 8, 160, 52, 26, gold, TextAnchor.MiddleLeft);
            Text probTxt = Type(topBar,
                rc2
                    ? string.Format("<color=#6EC2A9>普{0:0.0}%</color>  <color=#B87CFF>稀{1:0.0}%</color>  <color=#F4C760>珍{2:0.0}%</color>  <color=#FF5B52>绝{3:0.0}%</color>", wC, wR, wP, wM)
                    : string.Format("<color=#6EC2A9>普 {0:0}%</color>　<color=#B87CFF>稀 {1:0}%</color>　<color=#F4C760>珍 {2:0}%</color>　<color=#FF5B52>绝 {3:0}%</color>", wC, wR, wP, wM),
                185, 8, 560, 52, 22, silk, TextAnchor.MiddleLeft);
            probTxt.supportRichText = true;
            Text pityTxt = Type(topBar,
                string.Format("<color=#F4C760>距珍贵还差 {0} 次</color>　·　<color=#FF5B52>距绝世还差 {1} 次</color>", v2.GoldPityRemaining, v2.RedPityRemaining),
                760, 8, 620, 52, 22, silk, TextAnchor.MiddleRight);
            pityTxt.supportRichText = true;
            Type(topBar, "军功 " + d.Funds, 1410, 8, 250, 52, 26, gold, TextAnchor.MiddleRight);

            if (!IsRc7 && d.Roster.Count > 0 && v2.OfferCount == 0) v2.DealOffers(d, false);
            int studyPrice = v2.StudyPrice;
            bool afford = d.Funds >= studyPrice;
            var panel = popup;

            for (int j = 0; j < 3; j++)
            {
                V2Offer offer = v2.Offers[j];
                if (offer == null) continue;
                int slot = j;
                int h = offer.HeroId;
                EndlessHeroDef hero = EndlessRoster.Get(h);
                Color qCol = V2QualityColor(offer.Quality);
                Color qBg = V2QualityBg(offer.Quality);

                float x = 196 + j * 520;
                var card = ui.Button(popup, "", x, 222, 488, 608, () =>
                {
                    if (mode != 2 || panel != popup || draft != d) return;
                    BuyV2OfferAndResume(slot);
                }, Color.clear);
                card.Rect.name = "V2研习_" + slot;
                card.Button.interactable = afford && d.Pending < 0;
                UiCardHover.Attach(card.Rect.gameObject, 12f, 1.035f);

                Image bg = card.Background;
                Sprite frameSp = ui.LoadSprite(UiSkin.FrameDark9Slice);
                if (frameSp != null)
                {
                    bg.sprite = frameSp;
                    bg.type = Image.Type.Sliced;
                    bg.pixelsPerUnitMultiplier = 2.0f;
                    bg.color = Color.Lerp(Color.white, qCol, offer.Quality >= EndlessV2Quality.Precious ? 0.50f : 0.25f);
                }
                else
                {
                    bg.color = qBg;
                }
                // 内衬暗底与品质氛围渐变
                Image innerFill = ui.Box(card.Rect, "内衬底_" + slot, 14, 14, 460, 580, new Color(qBg.r, qBg.g, qBg.b, 0.86f), false);
                innerFill.raycastTarget = false;

                // 上半区水墨山影 + 武技意象暗纹（柔化不抢半身像）
                Image wash = ui.Picture(card.Rect, "Game/UiSkin/cover_mountain_wash", 18, 18, 452, 232);
                wash.preserveAspect = false;
                wash.color = new Color(qCol.r * 0.55f, qCol.g * 0.55f, qCol.b * 0.55f, 0.42f);
                wash.raycastTarget = false;
                string artPath = UiSkin.EndlessSkillArtPath(offer.Title, offer.ActionTag, offer.IsBasicSkill ? offer.SkillSlot : (slot + 2), false);
                Sprite artSp = ui.LoadSprite(artPath);
                if (artSp != null)
                {
                    Image artImg = ui.Box(card.Rect, "意象暗纹_" + slot, 48, 22, 392, 224, new Color(1f, 1f, 1f, 0.28f), false);
                    artImg.sprite = artSp;
                    artImg.preserveAspect = true;
                    artImg.raycastTarget = false;
                }

                // 品质内框（珍贵/绝世双层发光高光）
                UiSkin.DrawRectBorder(ui, card.Rect, "品质框_" + slot, 0, 0, 488, 608, offer.Quality >= EndlessV2Quality.Precious ? 4.5f : 2.5f, qCol);
                if (offer.Quality >= EndlessV2Quality.Precious)
                    UiSkin.DrawRectBorder(ui, card.Rect, "高光内框_" + slot, 10, 10, 468, 588, 2f, new Color(1f, 0.94f, 0.72f, offer.Quality == EndlessV2Quality.Mythic ? 0.88f : 0.65f));

                // 左上角直白动作标签印章（若为四档立招额外标示「立招」角标）
                var tagBox = ui.Box(card.Rect, "动作标签_" + slot, 26, 26, 152, 42, new Color(qCol.r * 0.35f, qCol.g * 0.35f, qCol.b * 0.35f, 0.90f), false).rectTransform;
                UiSkin.DrawRectBorder(ui, tagBox, "标签边", 0, 0, 152, 42, 1.8f, qCol);
                Type(tagBox, offer.ActionTag, 0, 0, 152, 42, 21, qCol);
                if (offer.IsBasicSkill && offer.Quality != EndlessV2Quality.BasicSkill)
                {
                    var basicBadge = ui.Box(card.Rect, "立招角标_" + slot, 186, 26, 80, 42, new Color(0.06f, 0.30f, 0.26f, 0.94f), false).rectTransform;
                    UiSkin.DrawRectBorder(ui, basicBadge, "立招角标边", 0, 0, 80, 42, 1.8f, UiFactory.Hex("6EC2A9"));
                    Type(basicBadge, "立招", 0, 0, 80, 42, 20, UiFactory.Hex("B8F6DC"));
                }

                // 武将半身像与名称
                BustPortrait(card.Rect, h, d.Awaken[h], 164, 84, 160);
                string subLabel = (offer.IsBasicSkill && offer.Quality != EndlessV2Quality.BasicSkill)
                    ? (hero.Name + " · 立招 · " + EndlessV2Defs.QualityName(offer.Quality))
                    : (hero.Name + " · " + EndlessV2Defs.QualityName(offer.Quality));
                Type(card.Rect, subLabel, 24, 254, 440, 38, 23, qCol);
                BattleTypography.Display(Type(card.Rect, offer.Title, 24, 294, 440, 56, 35, silk), 35);
                Line(card.Rect, 64, 356, 360, 1.8f, new Color(qCol.r, qCol.g, qCol.b, 0.85f));

                // 三段式富文本亮色数字说明
                string descRich = HighlightV2Numbers(offer.Description);
                string bonusLine = !string.IsNullOrEmpty(offer.BonusText)
                    ? offer.BonusText
                    : (offer.IsBasicSkill && offer.Quality != EndlessV2Quality.BasicSkill ? EndlessV2Defs.BasicQualityBonusText(offer.Quality) : "");
                bool hasBonusPill = !string.IsNullOrEmpty(bonusLine);
                Text descTxt = Type(card.Rect, descRich, 34, 368, 420, hasBonusPill ? 82 : 130, 23, UiFactory.Hex("FFF3D6"));
                descTxt.supportRichText = true;
                descTxt.lineSpacing = 1.22f;

                if (hasBonusPill)
                {
                    var pill = ui.Box(card.Rect, "品质加成胶囊_" + slot, 28, 456, 432, 42, new Color(qCol.r * 0.24f, qCol.g * 0.24f, qCol.b * 0.24f, 0.94f), false);
                    Sprite pillSp = ui.LoadSprite(UiSkin.PillCapsule9Slice);
                    if (pillSp != null) { pill.sprite = pillSp; pill.type = Image.Type.Sliced; }
                    pill.raycastTarget = false;
                    UiSkin.DrawRectBorder(ui, pill.rectTransform, "胶囊边", 0, 0, 432, 42, 1.4f, qCol);
                    Text bonusTxt = Type(pill.transform, HighlightV2Numbers(bonusLine), 8, 0, 416, 42, 18, UiFactory.Hex("FFF3C4"));
                    bonusTxt.supportRichText = true;
                    bonusTxt.raycastTarget = false;
                }

                // 底部统一研习价
                var costBar = ui.Box(card.Rect, "V2费用底条", 44, 520, 400, 56, new Color(0.03f, 0.08f, 0.07f, 0.92f), false);
                Line(costBar.transform, 0, 0, 400, 1.5f, qCol);
                Type(costBar.transform, afford ? "研习  " + studyPrice + " 军功" : "军功不足  " + studyPrice, 0, 0, 400, 56, 27, afford ? gold : Mist);

                // 右上角免费单槽锁卡按钮（独立于卡片 Button，避免误买）
                string lockText = offer.Locked ? "🔒 已锁" : "锁卡";
                var lockBtn = ui.Button(popup, lockText, x + 356, 248, 106, 42, () =>
                {
                    if (mode != 2 || panel != popup || draft != d) return;
                    if (Session.ToggleEndlessV2Lock(slot)) { GameAudio.Button(); Show(2); }
                }, offer.Locked ? new Color(0.55f, 0.39f, 0.08f, 0.96f) : new Color(0.08f, 0.16f, 0.15f, 0.92f), 20);
                lockBtn.Rect.name = "锁_" + slot;
                UiSkin.DrawRectBorder(ui, lockBtn.Rect, "锁边", 0, 0, 106, 42, 1.8f, offer.Locked ? gold : Bronze);
                lockBtn.Label.color = offer.Locked ? gold : silk;
            }

            // 底部返回与免费/阶梯付费重抽键
            Button(popup, "返回战场", 420, 886, 312, 104, () => Show(0), false, 30).Rect.name = "返回战场";

            int refreshCost = v2.NextRefreshCost;
            bool freeRoll = v2.TotalFreeRefreshes > 0;
            string rollText = freeRoll ? "免费重抽 (余 " + v2.TotalFreeRefreshes + " 次)" : "重抽  " + refreshCost + " 军功";
            bool canRoll = d.Pending < 0 && (freeRoll || d.Funds >= refreshCost);
            var roll = Button(popup, rollText, 1140, 886, 380, 104, () =>
            {
                if (mode != 2 || panel != popup || draft != d) return;
                if (Session.RefreshEndlessV2Offers())
                {
                    EndlessV2Quality best = EndlessV2Quality.Common;
                    for (int s = 0; s < 3; s++)
                        if (v2.Offers[s] != null && !v2.Offers[s].Locked && v2.Offers[s].Quality > best)
                            best = v2.Offers[s].Quality;
                    if (best >= EndlessV2Quality.Precious) GameAudio.PlayV2CardOpen(best);
                    else GameAudio.Button();
                    Show(2);
                }
                else GameAudio.Reject();
            }, freeRoll, 28);
            roll.Rect.name = "V2重抽";
            roll.Button.interactable = canRoll;
            roll.Label.color = freeRoll ? silk : (canRoll ? gold : Mist);
        }

        private void BuyV2OfferAndResume(int slot)
        {
            V2Offer preview = draft.V2.Offers[slot];
            if (preview == null) return;
            int h = preview.HeroId;
            EndlessV2Quality q = preview.Quality;
            string label = preview.Title;
            if (!Session.BuyEndlessV2Offer(slot)) { GameAudio.Reject(); return; }
            if (q >= EndlessV2Quality.Precious) GameAudio.PlayV2CardOpen(q);
            else GameAudio.Button();
            PlayV2UpgradePillar(h, q, label);
            if (draft.Pending >= 0) { Show(3); return; }
            Show(0);
            Announce(EndlessRoster.Get(h).Name + " · " + label);
        }

        private Text v2InspectLeft, v2InspectRight, v2InspectAura, v2InspectDmg;

        private string V2HeroRankLabel(int h)
        {
            if (draft == null || draft.V2 == null || h < 0 || h >= EndlessRoster.MaxPool) return "0阶";
            var hs = draft.V2.Heroes[h];
            return (hs.BasicCount + hs.QualityBuyCount) + "阶";
        }

        private string V2CardsSummaryOf(int h)
        {
            if (draft == null || draft.V2 == null || h < 0 || h >= EndlessRoster.MaxPool) return "初阵";
            var hs = draft.V2.Heroes[h];
            var items = new List<string>();
            for (int k = 0; k < EndlessV2Defs.BasicSkillsPerHero; k++)
                if (hs.BasicLearned[k]) items.Add(EndlessV2Defs.BasicSkills[h][k].Name);
            if (hs.HasMythicThunder) items.Add("天雷");
            if (hs.HasMythicEchoUlt) items.Add("无双连发");
            if (hs.HasMythicExecute) items.Add("破军斩杀");
            if (hs.HasMythicDragonSlayer) items.Add("屠龙破军");
            if (hs.HasMythicRouteApex) items.Add("终极奥义");
            if (hs.QualityBuyCount > 0) items.Add("精进×" + hs.QualityBuyCount);
            return items.Count > 0 ? string.Join(" · ", items.ToArray()) : "尚未研习立招";
        }

        private void ShowV2Inspect(int h)
        {
            var d = draft;
            var v2 = d.V2;
            var hs = v2.Heroes[h];
            var def = EndlessRoster.Get(h);
            int route = d.Awaken[h];
            int totalRank = hs.BasicCount + hs.QualityBuyCount;

            var learnedList = new List<V2BasicSkillDef>();
            for (int k = 0; k < EndlessV2Defs.BasicSkillsPerHero; k++)
                if (hs.BasicLearned[k]) learnedList.Add(EndlessV2Defs.BasicSkills[h][k]);

            var mythicRows = new List<string[]>();
            if (hs.HasMythicThunder) mythicRows.Add(new[] { "天雷震爆", "暴击在目标处劈下赤金天雷，造成 120% 范围震爆" });
            if (hs.HasMythicEchoUlt) mythicRows.Add(new[] { "无双连发", "每第 3 次出手追加 100% 威力觉醒终结技" });
            if (hs.HasMythicExecute) mythicRows.Add(new[] { "破军斩杀", "全冷却缩减 24%，低血小怪直接赤红斩杀" });
            if (hs.HasMythicDragonSlayer) mythicRows.Add(new[] { "屠龙破军", "攻击敌将/精锐额外造成 3% 最大生命真实伤害" });
            if (hs.HasMythicRouteApex) mythicRows.Add(new[] { "终极奥义", route == 2 ? "觉醒大招威力 ×2 且必定暴击，全伤 +35%" : "觉醒大招威力 ×2 且每 2 击释放，全伤 +35%" });
            int routeSpec = hs.RouteSpecialACount + hs.RouteSpecialBCount;
            if (routeSpec > 0) mythicRows.Add(new[] { "路线专属强化", "已叠加 ×" + routeSpec + "（每层额外攻击 +15%）" });

            int basicRowCount = Math.Max(1, learnedList.Count);
            bool hasAura = v2.TeamAuraAtkPct > 0f || v2.TeamAuraCritPct > 0f || v2.TeamAuraSpeedPct > 0f;
            float statsH = hasAura ? 210f : 178f;
            float headerH = 132f;
            float listHeaderH = 38f;
            float mythicGap = mythicRows.Count > 0 ? (32f + mythicRows.Count * 42f) : 0f;
            float footerH = 44f;
            float panelW = 620f;
            float panelH = Mathf.Min(940f, headerH + statsH + listHeaderH + basicRowCount * 44f + mythicGap + footerH);

            int seatPos = d.Roster.IndexOf(h);
            float x = BattleSession.EndlessPostPosition(Math.Max(0, seatPos)).X < 960 ? 1264 : 36;
            foreach (Vector2 feet in bossFeet)
                if (feet.x >= x - 90 && feet.x <= x + panelW + 90) { x = x < 960 ? 1264 : 36; break; }
            float y = Mathf.Clamp(520f - panelH * 0.5f, 64f, 1016f - panelH);

            Remove(inspection);
            inspection = ui.Box(hud, "V2临阵武技", x, y, panelW, panelH, new Color(0.019f, 0.085f, 0.086f, 0.93f)).rectTransform;
            var p = inspection;
            inspectHome = p.anchoredPosition;
            inspectFade = p.gameObject.AddComponent<CanvasGroup>();
            inspectFade.blocksRaycasts = false;
            UiSkin.DrawRectBorder(ui, p, "全息金框", 0, 0, panelW, panelH, 2.0f, route > 0 ? gold : Bronze);
            Line(p, 24, 0, panelW - 48f, 2f, route > 0 ? gold : Bronze);
            var crest = Line(p, panelW * 0.5f - 5f, -5f, 10f, 10f, gold);
            crest.rectTransform.localRotation = Quaternion.Euler(0, 0, -45);

            // 1. 头部区 (132px)
            Portrait(p, h, originalLook[h] ? 0 : route, 18, 14, 104);
            Text nameTxt = Type(p, def.Name, 136, 14, 128, 44, 34, silk, TextAnchor.MiddleLeft);
            BattleTypography.Display(nameTxt, 34);
            Color specCol = EndlessV2Defs.HeroSpecialty[h] == V2HeroSpecialty.BossKiller ? UiFactory.Hex("FF8C7A")
                : EndlessV2Defs.HeroSpecialty[h] == V2HeroSpecialty.WaveClear ? UiFactory.Hex("6EC2A9")
                : UiFactory.Hex("F4C760");
            Type(p, EndlessV2Defs.SpecialtyTag(h), 266, 18, 152, 36, 20, specCol, TextAnchor.MiddleLeft);
            Type(p, totalRank + "阶 · " + (route > 0 ? "已觉醒" : "未觉醒"), 422, 16, 174, 40, 22, route > 0 ? gold : PaleJade, TextAnchor.MiddleRight);

            string awTitle = route > 0 ? def.Ultimates[route - 1] : "立招 " + hs.BasicCount + "/3";
            string awDesc = route > 0 ? AwakenText(h, route - 1) : "学满 3 招免费开启甲/乙双路觉醒";
            Type(p, awTitle, 136, 58, 156, 30, 20, route > 0 ? gold : PaleJade, TextAnchor.MiddleLeft);
            Text awDescTxt = Type(p, awDesc, 136, 86, 464, 40, 17, UiFactory.Hex("EAE0C8"), TextAnchor.MiddleLeft);
            awDescTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            awDescTxt.verticalOverflow = VerticalWrapMode.Overflow;
            Line(p, 24, headerH - 2f, panelW - 48f, 1.2f, Bronze);

            // 2. 当前实时增幅区 (双列面板)
            float sy = headerH + 8f;
            v2InspectLeft = Type(p, "", 26, sy, 280, 102, 19, silk, TextAnchor.UpperLeft);
            v2InspectLeft.supportRichText = true;
            v2InspectLeft.lineSpacing = 1.24f;
            v2InspectLeft.verticalOverflow = VerticalWrapMode.Overflow;
            v2InspectRight = Type(p, "", 314, sy, 286, 102, 19, silk, TextAnchor.UpperLeft);
            v2InspectRight.supportRichText = true;
            v2InspectRight.lineSpacing = 1.24f;
            v2InspectRight.verticalOverflow = VerticalWrapMode.Overflow;
            float barY = sy + 108f;
            if (hasAura)
            {
                v2InspectAura = Type(p, "", 26, barY, 568, 28, 18, gold, TextAnchor.MiddleLeft);
                barY += 32f;
            }
            else
            {
                v2InspectAura = null;
            }
            v2InspectDmg = Type(p, "", 26, barY, 568, 28, 20, silk, TextAnchor.MiddleLeft);
            v2InspectDmg.supportRichText = true;
            inspectStats = v2InspectDmg;
            Line(p, 26, barY + 34f, 568f, 7f, UiFactory.Hex("2D4844"));
            inspectShare = Line(p, 26, barY + 34f, 1f, 7f, route > 0 ? gold : PaleJade);
            inspectActions = v2InspectLeft;
            Line(p, 24, headerH + statsH - 2f, panelW - 48f, 1.2f, Bronze);

            // 3. 已学立招与绝世清单区
            float ly = headerH + statsH + 4f;
            Type(p, "已学立招 (" + hs.BasicCount + "/3)", 26, ly, 260, 32, 20, PaleJade, TextAnchor.MiddleLeft);
            Type(p, "绝世 / 专属强化", 360, ly, 234, 32, 18, Mist, TextAnchor.MiddleRight);
            ly += 34f;
            if (learnedList.Count == 0)
            {
                Type(p, "尚未研习立招（点击底部「研习」抽取）", 26, ly, 568, 40, 20, Mist, TextAnchor.MiddleLeft);
                ly += 44f;
            }
            else
            {
                for (int i = 0; i < learnedList.Count; i++)
                {
                    if (i % 2 == 0) ui.Box(p, "V2立招行底_" + i, 18, ly, panelW - 36f, 41, new Color(0.51f, 0.82f, 0.72f, 0.08f), false);
                    Type(p, "[" + learnedList[i].Name + "]", 26, ly, 152, 41, 20, gold, TextAnchor.MiddleLeft);
                    Text ld = Type(p, learnedList[i].PlainDesc, 178, ly, 420, 41, 18, UiFactory.Hex("F6F1E2"), TextAnchor.MiddleLeft);
                    ld.horizontalOverflow = HorizontalWrapMode.Wrap;
                    ly += 44f;
                }
            }
            if (mythicRows.Count > 0)
            {
                Line(p, 26, ly + 4f, panelW - 52f, 1f, new Color(1f, 0.42f, 0.36f, 0.45f));
                Type(p, "已获绝世与专属", 26, ly + 8f, 300, 24, 17, UiFactory.Hex("FF8C7A"), TextAnchor.MiddleLeft);
                ly += 32f;
                for (int i = 0; i < mythicRows.Count; i++)
                {
                    if (ly + 40f > panelH - footerH) break;
                    ui.Box(p, "V2绝世行底_" + i, 18, ly, panelW - 36f, 39, new Color(0.95f, 0.32f, 0.25f, 0.10f), false);
                    Type(p, mythicRows[i][0], 26, ly, 152, 39, 19, UiFactory.Hex("FF7B70"), TextAnchor.MiddleLeft);
                    Text md = Type(p, mythicRows[i][1], 178, ly, 420, 39, 17, UiFactory.Hex("FFE9DC"), TextAnchor.MiddleLeft);
                    md.horizontalOverflow = HorizontalWrapMode.Wrap;
                    ly += 42f;
                }
            }

            Type(p, "累计精进 " + hs.QualityBuyCount + " 次 · 绝世 " + hs.MythicCount + " 张 · 松开收起",
                26, panelH - footerH + 4f, panelW - 52f, 34, 18, Mist, TextAnchor.MiddleCenter);
            nextStats = 0;
            RefreshV2Inspect(h);
        }

        private void RefreshV2Inspect(int h)
        {
            var v2 = draft.V2;
            var hs = v2.Heroes[h];
            double sum = 0;
            foreach (int hero in draft.Roster) sum += Session.EndlessDamage[hero];
            float share = sum > 0 ? (float)(Session.EndlessDamage[h] / sum) : 0f;
            int route = draft.Awaken[h];
            bool rc5 = draft.CombatRevision >= EndlessDraft.V2CombatRevisionRc5;
            bool innateBk = EndlessV2Defs.HasInnateBossKiller(h, route);
            float roleMul = rc5 ? EndlessV2Defs.RolePower(h, route, draft.CombatRevision, true) : 1.0f;
            float innateBkBonus = rc5 ? EndlessV2Defs.BossKillerBonusPctRc5 : EndlessV2Defs.BossKillerBonusPct;
            float innatePen = rc5 ? EndlessV2Defs.BossKillerArmorPenPctRc5 : EndlessV2Defs.BossKillerArmorPenPct;
            float totalBossBonus = hs.BossElitePct + (innateBk ? innateBkBonus : 0f);
            float totalPen = Mathf.Min(1f, hs.ArmorPenPct + (innateBk ? innatePen : 0f));
            float effCrit, critMult;
            Session.ComputeV2CritStats(h, out effCrit, out critMult);
            float interval = Session.ComputeV2AttackInterval(h);
            float areaPct = (Session.ComputeV2AreaScale(h) - 1f) * 100f;
            float cdrPct = (1f - Session.ComputeV2CooldownMul(h)) * 100f;

            if (v2InspectLeft != null)
                v2InspectLeft.text = rc5
                    ? string.Format(
                        "攻击 <color=#7BFFB8>+{0:0}%</color> · " + (IsRc6 ? "对兵单发" : "单发") + " <color=#FFD67A>{1:0.00}×</color>\n暴击 <color=#F4C760>{2:0}%</color> · 暴伤 <color=#F4C760>{3:0}%</color>\n破将/精锐 <color=#FF8C7A>{4}</color>",
                        hs.AtkPct * 100f, roleMul, effCrit * 100f, critMult * 100f,
                        innateBk ? ("×1.55 独立" + (hs.BossElitePct > 0f ? string.Format(" (+{0:0}%)", hs.BossElitePct * 100f) : "")) : string.Format("+{0:0}%", hs.BossElitePct * 100f))
                    : string.Format(
                        "攻击 <color=#7BFFB8>+{0:0}%</color>\n暴击 <color=#F4C760>{1:0}%</color> · 暴伤 <color=#F4C760>{2:0}%</color>\n破将/精锐 <color=#FF8C7A>+{3:0}%</color>",
                        hs.AtkPct * 100f, effCrit * 100f, critMult * 100f, totalBossBonus * 100f);
            if (v2InspectRight != null)
                v2InspectRight.text = string.Format(
                    "攻速 <color=#7BFFB8>+{0:0}%</color>（{1:0.00}秒/击）\n范围 <color=#7BFFB8>+{2:0}%</color> · 冷却 <color=#7BFFB8>-{3:0}%</color>\n破甲穿透 <color=#FF8C7A>{4:0}%</color>{5}",
                    hs.SpeedPct * 100f, interval, areaPct, cdrPct, totalPen * 100f, (rc5 && innateBk) ? (IsRc6 ? " · 碎伤1.2%" : " · 碎伤1.5%") : "");
            if (v2InspectAura != null)
                v2InspectAura.text = string.Format("全军号令光环：攻+{0:0}% · 暴+{1:0}% · 速+{2:0}%",
                    v2.TeamAuraAtkPct * 100f, v2.TeamAuraCritPct * 100f, v2.TeamAuraSpeedPct * 100f);
            if (v2InspectDmg != null)
                v2InspectDmg.text = string.Format("总伤害 <color=#F4C760>{0:N0}</color>（{1:0.0}%）　·　击破 {2:N0}",
                    Session.EndlessDamage[h], share * 100f, Session.EndlessKills[h]);
            if (inspectShare != null)
                inspectShare.rectTransform.sizeDelta = new Vector2(568f * share, 7f);
            nextStats = playTime + 0.15f;
        }
    }
}

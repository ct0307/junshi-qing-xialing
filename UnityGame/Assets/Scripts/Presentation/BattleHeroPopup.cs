using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 解压版专属交互增强：
    // 1. 场上选中武将时就地弹出紧凑操作气泡（名称/阶数、醒目升阶按钮、备战撤回、详情与关闭），彻底解决点击反馈弱与误触。
    // 2. 开战后常驻底部单行 10 将快捷头像条（无“收起/展开将册”冗余切换，不翻页，实时亮起可升阶绿标）。
    public sealed partial class BattleView
    {
        private sealed class QuickHeroBadge
        {
            public readonly HeroDefinition Definition;
            public readonly UiButton Button;
            public readonly Outline Border;
            public readonly Text RankLabel;
            public readonly GameObject UpgradeDot;
            public readonly Image Portrait;

            public QuickHeroBadge(HeroDefinition definition, UiButton button, Text rankLabel, GameObject upgradeDot, Image portrait)
            {
                Definition = definition;
                Button = button;
                Border = button.Background.GetComponent<Outline>();
                RankLabel = rankLabel;
                UpgradeDot = upgradeDot;
                Portrait = portrait;
            }
        }

        private readonly List<QuickHeroBadge> quickBadges = new List<QuickHeroBadge>();
        private RectTransform heroPopupRoot;
        private Text heroPopupTitle;
        private Text heroPopupSub;
        private UiButton heroPopupUpgradeBtn;
        private UiButton heroPopupRecallBtn;
        private UiButton heroPopupDetailBtn;
        private int lastPopupSelectedSlot = -1;

        private void BuildReliefQuickRosterAndPopup()
        {
            if (!reliefMode) return;

            // 1. 构建底部常驻单行 10 将快捷头像条（位于阵营徽章与军师下令按钮之间：x=462..1612, y=1008..1074）
            quickBadges.Clear();
            int count = Mathf.Min(10, roster.Count);
            float startX = 466f;
            float totalW = 1144f;
            float gap = 6f;
            float cellW = count > 0 ? Mathf.Floor((totalW - gap * (count - 1)) / count) : 108f;
            for (int i = 0; i < count; i++)
            {
                HeroDefinition hero = database.FindHero(roster[i]);
                if (hero == null) continue;
                string heroId = hero.Id;
                float x = startX + i * (cellW + gap);
                UiButton btn = ui.Button(collapsedDockRoot, "", x, 1008, cellW, 66, () => OnClickQuickHeroBadge(heroId), BattlePalette.Card, 16, false);
                btn.Rect.name = "快捷将牌_" + heroId;
                BattleTypography.Flat(btn.Background);
                ui.Border(btn.Background, BattlePalette.Copper, 1.5f);

                Image portrait = UiSkin.PortraitBox(ui, btn.Rect, UiFactory.PortraitPath(heroId), 3, 6, 46, 54);
                Text nameTxt = ui.Label(btn.Rect, hero.Name, 51, 6, cellW - 53, 26, 15, BattlePalette.Ink, TextAnchor.MiddleLeft);
                BattleTypography.Display(nameTxt, 15);
                Text rankTxt = ui.Label(btn.Rect, "1阶", 51, 34, cellW - 53, 24, 14, BattlePalette.Muted, TextAnchor.MiddleLeft);
                rankTxt.gameObject.name = "快捷阶标";

                Image upDot = ui.Box(btn.Rect, "快捷可升", cellW - 24, 4, 20, 20, BattlePalette.Jade, false);
                Text upLbl = ui.Label(upDot.transform, "升", 0, 0, 20, 20, 13, BattlePalette.Silk, TextAnchor.MiddleCenter);
                upLbl.raycastTarget = false;
                upDot.gameObject.SetActive(false);

                quickBadges.Add(new QuickHeroBadge(hero, btn, rankTxt, upDot.gameObject, portrait));
            }

            // 2. 构建选中武将时的就地操作气泡（挂载在 root 屏层，自动贴靠武将上方或下方且防出屏）
            heroPopupRoot = ui.Rect(root, "武将就地气泡", 760, 420, 368, 106);
            Image bg = ui.Box(heroPopupRoot, "气泡底板", 0, 0, 368, 106, new Color(BattlePalette.Silk.r, BattlePalette.Silk.g, BattlePalette.Silk.b, .98f), false);
            bg.raycastTarget = true;
            UiSkin.DoubleFrame(ui, heroPopupRoot, BattlePalette.Jade, BattlePalette.CopperInner, false, 3);
            ui.Box(heroPopupRoot, "气泡顶玉条", 0, 0, 368, 4, BattlePalette.Jade, false);

            heroPopupTitle = ui.Label(heroPopupRoot, "", 12, 8, 184, 30, 22, BattlePalette.Ink, TextAnchor.MiddleLeft);
            BattleTypography.Display(heroPopupTitle, 22);
            heroPopupTitle.gameObject.name = "气泡将名";

            heroPopupSub = ui.Label(heroPopupRoot, "", 12, 36, 210, 22, 15, BattlePalette.Muted, TextAnchor.MiddleLeft);
            heroPopupSub.gameObject.name = "气泡副文";

            heroPopupDetailBtn = ui.Button(heroPopupRoot, "详情", 232, 10, 68, 36, () =>
            {
                GameAudio.Button();
                ShowHeroDetails();
            }, BattlePalette.Mist, 17, false);
            heroPopupDetailBtn.Rect.name = "气泡详情";
            BattleTypography.Flat(heroPopupDetailBtn.Background);
            UiSkin.ButtonRim(ui, heroPopupDetailBtn, false);
            heroPopupDetailBtn.Label.color = BattlePalette.Jade;

            UiButton closeBtn = ui.Button(heroPopupRoot, "×", 308, 10, 48, 36, () =>
            {
                GameAudio.Button();
                ClearHeroSelection();
            }, BattlePalette.Mist, 22, false);
            closeBtn.Rect.name = "气泡关闭";
            BattleTypography.Flat(closeBtn.Background);
            UiSkin.ButtonRim(ui, closeBtn, false);
            closeBtn.Label.color = BattlePalette.Muted;

            heroPopupUpgradeBtn = ui.Button(heroPopupRoot, "升阶", 12, 60, 240, 38, () =>
            {
                if (selectedSlot < 0) return;
                string err = Session.TryUpgrade(selectedSlot);
                if (err != null) { GameAudio.Reject(); SetNotice(err, true); }
                else { GameAudio.Button(); SyncUnits(); HandleEvents(); }
                RefreshCards();
                RefreshHud();
            }, BattlePalette.Jade, 19, false);
            heroPopupUpgradeBtn.Rect.name = "气泡升阶";
            BattleTypography.Flat(heroPopupUpgradeBtn.Background);
            UiSkin.ButtonRim(ui, heroPopupUpgradeBtn, true);
            heroPopupUpgradeBtn.Label.color = BattlePalette.Silk;

            heroPopupRecallBtn = ui.Button(heroPopupRoot, "撤回", 260, 60, 96, 38, () =>
            {
                if (selectedSlot < 0) return;
                string err = Session.TryRecallHero(selectedSlot);
                if (err != null) { GameAudio.Reject(); SetNotice(err, true); }
                else
                {
                    GameAudio.Button();
                    selectedSlot = -1;
                    previewSlot = -1;
                    SyncUnits();
                    HandleEvents();
                    BuildCards();
                    RefreshHud();
                }
            }, BattlePalette.Mist, 18, false);
            heroPopupRecallBtn.Rect.name = "气泡撤回";
            BattleTypography.Flat(heroPopupRecallBtn.Background);
            UiSkin.ButtonRim(ui, heroPopupRecallBtn, false);
            heroPopupRecallBtn.Label.color = BattlePalette.Danger;

            heroPopupRoot.gameObject.SetActive(false);
        }

        private void OnClickQuickHeroBadge(string heroId)
        {
            if (ended || detailOverlay != null || Session.State == BattleState.Paused) return;
            HeroUnit deployed = Session.Heroes.Find(h => h.Definition.Id == heroId);
            if (deployed != null)
            {
                GameAudio.Button();
                if (selectedSlot == deployed.SlotId)
                {
                    ClearHeroSelection();
                    return;
                }
                selectedSlot = deployed.SlotId;
                selectedHero = null;
                rangeUntil = Session.Time + 9999f;
                UnitView uv;
                if (heroViews.TryGetValue(deployed.SlotId, out uv)) uv.SetSelected(true, uiClock);
                RefreshCards();
                RefreshHud();
                return;
            }
            // 未出阵则切为选将待部署态
            GameAudio.Button();
            selectedSlot = -1;
            selectedHero = heroId;
            previewSlot = FindPreviewSlot(database.FindHero(heroId));
            rangeUntil = Session.Time + 9999f;
            RefreshCards();
            RefreshHud();
        }

        private void ClearHeroSelection()
        {
            selectedSlot = -1;
            selectedHero = null;
            previewSlot = -1;
            rangeUntil = 0f;
            RefreshCards();
            RefreshHud();
        }

        private void RefreshQuickRosterBadges()
        {
            if (!reliefMode || quickBadges.Count == 0) return;
            HeroUnit selected = Session.Heroes.Find(h => h.SlotId == selectedSlot);
            foreach (QuickHeroBadge badge in quickBadges)
            {
                HeroUnit deployed = Session.Heroes.Find(h => h.Definition.Id == badge.Definition.Id);
                bool active = (selected != null && selected.Definition.Id == badge.Definition.Id) || selectedHero == badge.Definition.Id;
                Color fColor = BattlePalette.FactionColor(badge.Definition.Faction);
                if (deployed != null)
                {
                    int cost = Session.GetUpgradeCost(deployed.SlotId);
                    bool canUp = !ended && deployed.Level < BattleSession.MaxHeroLevel && Session.CanAffordTransaction(cost);
                    badge.RankLabel.text = deployed.Level >= BattleSession.MaxHeroLevel ? "满阶" : (canUp ? "可升 " + cost : deployed.Level + "阶");
                    badge.RankLabel.color = deployed.Level >= BattleSession.MaxHeroLevel ? BattlePalette.Copper : (canUp ? BattlePalette.Jade : BattlePalette.Muted);
                    badge.UpgradeDot.SetActive(canUp);
                    badge.Button.Background.color = active ? new Color(.88f, .96f, .86f, 1f) : BattlePalette.Card;
                    badge.Border.effectColor = active ? UiFactory.Gold : (canUp ? BattlePalette.Jade : fColor);
                    badge.Border.effectDistance = active ? new Vector2(2.6f, -2.6f) : new Vector2(1.5f, -1.5f);
                }
                else
                {
                    int recruitCost = Session.GetRecruitCost(badge.Definition);
                    badge.RankLabel.text = recruitCost == 0 ? "待布阵" : "饷 " + recruitCost;
                    badge.RankLabel.color = BattlePalette.Muted;
                    badge.UpgradeDot.SetActive(false);
                    badge.Button.Background.color = active ? new Color(.88f, .96f, .86f, 1f) : BattlePalette.Mist;
                    badge.Border.effectColor = active ? BattlePalette.Jade : BattlePalette.Line;
                    badge.Border.effectDistance = active ? new Vector2(2.2f, -2.2f) : new Vector2(1.2f, -1.2f);
                }
            }
        }

        private void RefreshHeroPopup()
        {
            if (!reliefMode) return;
            foreach (KeyValuePair<int, UnitView> pair in heroViews)
            {
                pair.Value.SetSelected(pair.Key == selectedSlot, uiClock);
            }
            if (heroPopupRoot == null) return;
            HeroUnit selected = Session.Heroes.Find(h => h.SlotId == selectedSlot);
            bool visible = selected != null && !ended && detailOverlay == null && !Session.StratagemAiming && Session.State != BattleState.Paused;
            heroPopupRoot.gameObject.SetActive(visible);
            if (!visible) { lastPopupSelectedSlot = -1; return; }

            if (lastPopupSelectedSlot != selectedSlot)
            {
                lastPopupSelectedSlot = selectedSlot;
                heroPopupRoot.SetAsLastSibling();
            }

            float screenX = selected.Position.X;
            float screenY = BattleLayout.ReliefGroundOffset + selected.Position.Y * BattleLayout.ReliefGroundScale;
            float popupX = Mathf.Clamp(screenX - 184f, 36f, 1920f - 404f);
            float popupY = screenY - 208f;
            if (popupY < 96f) popupY = Mathf.Min(screenY + 34f, 882f);
            UiFactory.Move(heroPopupRoot, popupX, popupY);

            bool max = selected.Level >= BattleSession.MaxHeroLevel;
            bool prep = Session.State == BattleState.Preparation;
            int cost = Session.GetUpgradeCost(selected.SlotId);
            bool affordable = !max && Session.CanAffordTransaction(cost);

            heroPopupTitle.text = selected.Definition.Name + " · " + selected.Level + "阶";
            float curRange = BattleSession.GetMaximumRange(selected.Definition, selected.Level);
            heroPopupSub.text = FactionName(selected.Definition.Faction) + " · " + selected.Definition.Role + " · 射界" + Mathf.RoundToInt(curRange);
            heroPopupSub.color = BattlePalette.FactionColor(selected.Definition.Faction);

            heroPopupRecallBtn.Rect.gameObject.SetActive(prep);
            float upgradeW = prep ? 240f : 344f;
            heroPopupUpgradeBtn.Rect.sizeDelta = new Vector2(upgradeW, 38f);
            heroPopupUpgradeBtn.Label.rectTransform.sizeDelta = new Vector2(upgradeW, 38f);
            heroPopupUpgradeBtn.Label.text = max ? "三阶圆满" : (affordable ? "升阶 " + (selected.Level + 1) + "阶 · 饷 " + cost : "升阶需 " + cost + "（差 " + Session.GetTransactionShortfall(cost) + "）");
            heroPopupUpgradeBtn.Button.interactable = affordable;
            heroPopupUpgradeBtn.Background.color = affordable ? BattlePalette.Jade : BattlePalette.Mist;
            heroPopupUpgradeBtn.Label.color = affordable ? BattlePalette.Silk : BattlePalette.Muted;
        }
    }
}

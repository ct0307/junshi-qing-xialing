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

            // 名签、阶位和升阶角标分区，横向热区之间留出空隙。
            quickBadges.Clear();
            int count = Mathf.Min(10, roster.Count);
            const float cellW = 106f, step = 116f;
            float startX = 960f - (count * step - 10) * .5f;
            for (int i = 0; i < count; i++)
            {
                HeroDefinition hero = database.FindHero(roster[i]);
                if (hero == null) continue;
                string heroId = hero.Id;
                UiButton btn = ui.Button(collapsedDockRoot, "", startX + i * step, 954, cellW, 118,
                    () => OnClickQuickHeroBadge(heroId), InkWash.Ink, 18, false);
                btn.Rect.name = "快捷将牌_" + heroId;
                BattleTypography.Flat(btn.Background);
                ui.Border(btn.Background, InkWash.Gold, 1.5f);
                UiFactory.ExpandHitArea(btn.Background, 3, 5, 3, 5);
                if (gridGround != null) btn.Rect.gameObject.AddComponent<CardDeploymentDrag>().Configure(gridGround, this, heroId);
                Image portrait = ui.Picture(btn.Rect, UiFactory.PortraitPath(heroId), 3, 1, 100, 100);
                InkWash.Fade(ui, btn.Rect, "名签墨色", 60, cellW, 40, false, false);
                ui.Box(btn.Rect, "将名底", 0, 100, cellW, 18, InkWash.Ink, false);
                Text nameTxt = ui.Label(btn.Rect, hero.Name, 0, 82, cellW, 35, 22, InkWash.Silk, TextAnchor.MiddleCenter);
                BattleTypography.Display(nameTxt, 22);
                Image rank = ui.Box(btn.Rect, "阶位底", 0, 0, 42, 29, InkWash.Glass, false);
                Text rankTxt = ui.Label(rank.transform, "", 0, 0, 42, 29, 18, InkWash.Gold, TextAnchor.MiddleCenter);
                rankTxt.gameObject.name = "快捷阶标";

                Image upDot = ui.Box(btn.Rect, "快捷可升", cellW - 30, 0, 30, 30, BattlePalette.Jade, false);
                Text upLbl = ui.Label(upDot.transform, "升", 0, 0, 30, 30, 19, InkWash.Silk, TextAnchor.MiddleCenter);
                upLbl.raycastTarget = false;
                upDot.gameObject.SetActive(false);

                quickBadges.Add(new QuickHeroBadge(hero, btn, rankTxt, upDot.gameObject, portrait));
            }

            // 2. 构建选中武将时的就地操作气泡（挂载在 root 屏层，自动贴靠武将上方或下方且防出屏）
            heroPopupRoot = ui.Rect(root, "武将就地气泡", 760, 420, 368, 132);
            Image bg = ui.Box(heroPopupRoot, "气泡底板", 0, 0, 368, 132, InkWash.Ink, false);
            bg.raycastTarget = true;
            UiSkin.DoubleFrame(ui, heroPopupRoot, InkWash.Gold, BattlePalette.CopperInner, false, 3);
            ui.Box(heroPopupRoot, "气泡顶玉条", 0, 0, 368, 4, BattlePalette.Jade, false);

            heroPopupTitle = ui.Label(heroPopupRoot, "", 12, 8, 184, 30, 22, InkWash.Silk, TextAnchor.MiddleLeft);
            BattleTypography.Display(heroPopupTitle, 22);
            heroPopupTitle.gameObject.name = "气泡将名";

            heroPopupSub = ui.Label(heroPopupRoot, "", 12, 36, 220, 27, 17, InkWash.Gold, TextAnchor.MiddleLeft);
            heroPopupSub.gameObject.name = "气泡副文";

            heroPopupDetailBtn = ui.Button(heroPopupRoot, "详情", 232, 10, 68, 44, () =>
            {
                GameAudio.Button();
                ShowHeroDetails();
            }, BattlePalette.Mist, 17, false);
            heroPopupDetailBtn.Rect.name = "气泡详情";
            BattleTypography.Flat(heroPopupDetailBtn.Background);
            UiSkin.ButtonRim(ui, heroPopupDetailBtn, false);
            UiFactory.ExpandHitArea(heroPopupDetailBtn.Background, 8, 8, 4, 12);
            heroPopupDetailBtn.Label.color = BattlePalette.Jade;

            UiButton closeBtn = ui.Button(heroPopupRoot, "×", 308, 10, 48, 44, () =>
            {
                GameAudio.Button();
                ClearHeroSelection();
            }, BattlePalette.Mist, 22, false);
            closeBtn.Rect.name = "气泡关闭";
            BattleTypography.Flat(closeBtn.Background);
            UiSkin.ButtonRim(ui, closeBtn, false);
            UiFactory.ExpandHitArea(closeBtn.Background, 4, 8, 12, 12);
            closeBtn.Label.color = BattlePalette.Muted;

            heroPopupUpgradeBtn = ui.Button(heroPopupRoot, "升阶", 12, 69, 240, 54, () =>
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
            UiFactory.ExpandHitArea(heroPopupUpgradeBtn.Background, 8, 7, 4, 6);
            heroPopupUpgradeBtn.Label.color = BattlePalette.Silk;

            heroPopupRecallBtn = ui.Button(heroPopupRoot, "撤回", 260, 69, 96, 54, () =>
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
            UiFactory.ExpandHitArea(heroPopupRecallBtn.Background, 4, 7, 10, 6);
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
            selectedHero = selectedHero == heroId ? null : heroId;
            previewSlot = selectedHero == null ? -1 : FindPreviewSlot(database.FindHero(heroId));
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
                int price = Session.GetRecruitCost(badge.Definition);
                bool canUp = !ended && deployed != null && deployed.Level < BattleSession.MaxHeroLevel
                    && Session.CanAffordTransaction(Session.GetUpgradeCost(deployed.SlotId));
                badge.RankLabel.text = deployed != null ? deployed.Level + "阶" : price == 0 ? "待" : price.ToString();
                badge.RankLabel.color = deployed != null ? InkWash.Gold : price > 0 && !Session.CanAffordTransaction(price) ? InkWash.Alert : InkWash.Jade;
                badge.UpgradeDot.SetActive(canUp);
                badge.Button.Background.color = active ? BattlePalette.Jade : InkWash.Ink;
                badge.Border.effectColor = active ? InkWash.Silk : canUp ? InkWash.Jade : InkWash.Gold;
                badge.Border.effectDistance = active ? new Vector2(3, -3) : new Vector2(1.5f, -1.5f);
                badge.Portrait.color = deployed != null || active || price == 0 || Session.CanAffordTransaction(price)
                    ? Color.white : new Color(.65f, .65f, .65f);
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
            float popupY = screenY - 238f;
            if (popupY < 96f) popupY = Mathf.Min(screenY + 34f, 882f);
            UiFactory.Move(heroPopupRoot, popupX, popupY);

            bool max = selected.Level >= BattleSession.MaxHeroLevel;
            bool prep = Session.State == BattleState.Preparation;
            int cost = Session.GetUpgradeCost(selected.SlotId);
            bool affordable = !max && Session.CanAffordTransaction(cost);

            heroPopupTitle.text = selected.Definition.Name + " · " + selected.Level + "阶";
            float curRange = BattleSession.GetMaximumRange(selected.Definition, selected.Level);
            heroPopupSub.text = FactionName(selected.Definition.Faction) + " · " + selected.Definition.Role + " · 射界" + Mathf.RoundToInt(curRange);
            heroPopupSub.color = InkWash.Gold;

            heroPopupRecallBtn.Rect.gameObject.SetActive(prep);
            float upgradeW = prep ? 240f : 344f;
            heroPopupUpgradeBtn.Rect.sizeDelta = new Vector2(upgradeW, 54f);
            heroPopupUpgradeBtn.Label.rectTransform.sizeDelta = new Vector2(upgradeW, 54f);
            heroPopupUpgradeBtn.Label.text = max ? "三阶圆满" : (affordable ? "升阶 " + (selected.Level + 1) + "阶 · 饷 " + cost : "升阶需 " + cost + "（差 " + Session.GetTransactionShortfall(cost) + "）");
            heroPopupUpgradeBtn.Button.interactable = affordable;
            heroPopupUpgradeBtn.Background.color = affordable ? BattlePalette.Jade : BattlePalette.Mist;
            heroPopupUpgradeBtn.Label.color = affordable ? BattlePalette.Silk : BattlePalette.Muted;
        }
    }
}

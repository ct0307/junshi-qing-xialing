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
            public readonly Image TileFrame;
            public readonly Text RankLabel;
            public readonly GameObject UpgradeDot;
            public readonly Image Portrait;

            public QuickHeroBadge(HeroDefinition definition, UiButton button, Image tileFrame, Text rankLabel, GameObject upgradeDot, Image portrait)
            {
                Definition = definition;
                Button = button;
                TileFrame = tileFrame;
                RankLabel = rankLabel;
                UpgradeDot = upgradeDot;
                Portrait = portrait;
            }
        }

        private readonly List<QuickHeroBadge> quickBadges = new List<QuickHeroBadge>();
        private Sprite heroTileNormalSprite;
        private Sprite heroTileActiveSprite;
        private RectTransform heroPopupRoot;
        private Text heroPopupTitle;
        private Text heroPopupSub;
        private UiButton heroPopupUpgradeBtn;
        private UiButton heroPopupRecallBtn;
        private UiButton heroPopupDetailBtn;
        private int lastPopupSelectedSlot = -1;

        private UiButton rosterPage;
        private int pageIndex;
        private int displayedRosterSize;

        private void UpdateRosterPage()
        {
            if (game == null || !game.Meta.MetaEnabled) return;
            bool visible = Session.State == BattleState.Preparation || Session.Heroes.Count < roster.Count;
            if (visible && rosterPage != null && Session.Heroes.Count == roster.Count - 1 && Session.State == BattleState.Preparation)
            {
                // 撤回瞬间定位到对应将牌，后续仍由玩家控制翻页。
                if (displayedRosterSize == roster.Count)
                    pageIndex = roster.FindIndex(id => !Session.Heroes.Exists(h => h.Definition.Id == id)) / 5;
            }
            displayedRosterSize = Session.Heroes.Count;
            if (rosterPage != null)
            {
                rosterPage.Rect.gameObject.SetActive(visible);
                rosterPage.Label.text = (pageIndex + 1) + " / 2　›";
            }
            for (int i = 0; i < quickBadges.Count; i++)
                quickBadges[i].Button.Rect.gameObject.SetActive(visible && i / 5 == pageIndex);
        }

        private void BuildReliefQuickRosterAndPopup()
        {
            if (!reliefMode) return;

            // 八角切角古铜金将牌：自带玉墨径向光底、底部渐隐名衬与罗马阶位，微浮于底部柔墨晕之上。
            quickBadges.Clear();
            heroTileNormalSprite = ui.LoadSprite(UiSkin.HeroTileBgPath);
            heroTileActiveSprite = ui.LoadSprite(UiSkin.HeroTileActivePath);
            Sprite nameFadeSprite = ui.LoadSprite(UiSkin.HeroTileNameFadePath);
            int count = Mathf.Min(10, roster.Count);
            bool mobile = game != null && game.Meta.MetaEnabled;
            float cellW = mobile ? 144f : 104f, cellH = mobile ? 126f : 118f, step = mobile ? 168f : 115f;
            if (mobile && count > 5)
            {
                rosterPage = ui.Button(collapsedDockRoot, "", 426, 942, 148, 126,
                    () => { pageIndex = 1 - pageIndex; UpdateRosterPage(); }, InkWash.Glass, 30);
                rosterPage.Rect.name = "将牌翻页";
                rosterPage.Label.color = InkWash.Gold;
            }
            float startX = 960f - (count * step - (step - cellW)) * .5f;
            for (int i = 0; i < count; i++)
            {
                HeroDefinition hero = database.FindHero(roster[i]);
                if (hero == null) continue;
                string heroId = hero.Id;
                UiButton btn = ui.Button(collapsedDockRoot, "", mobile ? 600 + (i % 5) * step : startX + i * step, mobile ? 942 : 950, cellW, cellH,
                    () => OnClickQuickHeroBadge(heroId), Color.white, 18, false);
                btn.Rect.name = "快捷将牌_" + heroId;
                if (heroTileNormalSprite != null)
                {
                    btn.Background.sprite = heroTileNormalSprite;
                    btn.Background.preserveAspect = false;
                }
                else
                {
                    btn.Background.color = InkWash.Ink;
                    ui.Border(btn.Background, InkWash.Gold, 1.5f);
                }
                UiFactory.ExpandHitArea(btn.Background, 4, 6, 4, 6);
                if (gridGround != null) btn.Rect.gameObject.AddComponent<CardDeploymentDrag>().Configure(gridGround, this, heroId);

                Image portrait = ui.Picture(btn.Rect, UiFactory.PortraitPath(heroId), 5, 4, cellW - 10f, 94f);
                Image nameFade = ui.Box(btn.Rect, "名签墨色", 4, 64, cellW - 8f, 48f, Color.white, false);
                if (nameFadeSprite != null) { nameFade.sprite = nameFadeSprite; nameFade.preserveAspect = false; }
                else nameFade.color = InkWash.Glass;

                Text nameTxt = ui.Label(btn.Rect, hero.Name, 2, 79, cellW - 4f, 36, 24, InkWash.Silk, TextAnchor.MiddleCenter);
                nameTxt.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, .85f);
                BattleTypography.Display(nameTxt, 24);

                Image rank = ui.Box(btn.Rect, "阶位底", 5, 5, 39, 29, new Color(.065f, .15f, .15f, .90f), false);
                Text rankTxt = ui.Label(rank.transform, "", 0, 0, 39, 29, 18, InkWash.Gold, TextAnchor.MiddleCenter);
                rankTxt.fontStyle = FontStyle.Bold;
                rankTxt.gameObject.name = "快捷阶标";

                // 可升阶用青玉箭头，金框仅表示当前选中。
                Image upDot = ui.Circle(btn.Rect, "快捷可升", cellW - 33, 5, 28, 28, InkWash.Jade);
                ui.Border(upDot, InkWash.Ink, 1.5f);
                ui.Line(upDot.transform, new Vector2(6, 17), new Vector2(14, 9), InkWash.Ink, 4);
                ui.Line(upDot.transform, new Vector2(14, 9), new Vector2(22, 17), InkWash.Ink, 4);
                upDot.gameObject.SetActive(false);

                quickBadges.Add(new QuickHeroBadge(hero, btn, btn.Background, rankTxt, upDot.gameObject, portrait));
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

            heroPopupSub = ui.Label(heroPopupRoot, "", 12, 34, 220, 24, 17, InkWash.Gold, TextAnchor.MiddleLeft);
            heroPopupSub.gameObject.name = "气泡副文";

            heroPopupDetailBtn = ui.Button(heroPopupRoot, "详情", 232, 10, 68, 44, () =>
            {
                GameAudio.Button();
                ShowHeroDetails();
            }, InkWash.Glass, 17, false);
            heroPopupDetailBtn.Rect.name = "气泡详情";
            BattleTypography.Flat(heroPopupDetailBtn.Background);
            UiSkin.ButtonRim(ui, heroPopupDetailBtn, false);
            UiFactory.ExpandHitArea(heroPopupDetailBtn.Background, 8, 8, 4, 12);
            heroPopupDetailBtn.Label.color = InkWash.Gold;

            UiButton closeBtn = ui.Button(heroPopupRoot, "×", 308, 10, 48, 44, () =>
            {
                GameAudio.Button();
                ClearHeroSelection();
            }, InkWash.Glass, 22, false);
            closeBtn.Rect.name = "气泡关闭";
            BattleTypography.Flat(closeBtn.Background);
            UiSkin.ButtonRim(ui, closeBtn, false);
            UiFactory.ExpandHitArea(closeBtn.Background, 4, 8, 12, 12);
            closeBtn.Label.color = InkWash.Silk;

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
            }, InkWash.Glass, 18, false);
            heroPopupRecallBtn.Rect.name = "气泡撤回";
            BattleTypography.Flat(heroPopupRecallBtn.Background);
            UiSkin.ButtonRim(ui, heroPopupRecallBtn, false);
            UiFactory.ExpandHitArea(heroPopupRecallBtn.Background, 4, 7, 10, 6);
            heroPopupRecallBtn.Label.color = InkWash.Alert;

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
                string roman = deployed == null ? (price == 0 ? "待" : price.ToString())
                    : deployed.Level == 1 ? "Ⅰ" : deployed.Level == 2 ? "Ⅱ" : "Ⅲ";
                badge.RankLabel.text = roman;
                badge.RankLabel.color = deployed != null ? InkWash.Gold : price > 0 && !Session.CanAffordTransaction(price) ? InkWash.Alert : InkWash.Jade;
                badge.UpgradeDot.SetActive(canUp);
                if (badge.TileFrame != null && heroTileNormalSprite != null)
                {
                    badge.TileFrame.sprite = active && heroTileActiveSprite != null ? heroTileActiveSprite : heroTileNormalSprite;
                    badge.TileFrame.color = Color.white;
                }
                else
                {
                    badge.Button.Background.color = active ? BattlePalette.Jade : InkWash.Ink;
                }
                // 选中将牌轻微上浮 6px，贴合示意图微浮手势反馈。
                bool mobile = game != null && game.Meta.MetaEnabled;
                float baseY = mobile ? -942f : -950f;
                Vector2 pos = badge.Button.Rect.anchoredPosition;
                badge.Button.Rect.anchoredPosition = new Vector2(pos.x, active ? baseY + 6f : baseY);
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
            // 全员上阵后：上半区守将就近显示在头顶避开中路；下半区借用底栏避免遮挡道路和军令。
            if (!IsDrill && Session.State == BattleState.Running && Session.Heroes.Count == roster.Count)
            {
                if (screenY < 420f)
                {
                    popupX = Mathf.Clamp(screenX - 184f, 36f, 1500f);
                    popupY = Mathf.Clamp(screenY - 178f, 96f, 260f);
                }
                else
                {
                    popupX = Mathf.Clamp(popupX, 425f, 1120f);
                    popupY = 934f;
                }
            }
            UiFactory.Move(heroPopupRoot, popupX, popupY);

            bool max = selected.Level >= BattleSession.MaxHeroLevel;
            bool prep = Session.State == BattleState.Preparation;
            int cost = Session.GetUpgradeCost(selected.SlotId);
            bool affordable = !max && Session.CanAffordTransaction(cost);

            heroPopupTitle.text = selected.Definition.Name + " · " + selected.Level + "阶";
            float curRange = Session.GetHeroEffectiveRange(selected);
            heroPopupSub.text = FactionName(selected.Definition.Faction) + " · " + selected.Definition.Role + " · 射界" + Mathf.RoundToInt(curRange);
            heroPopupSub.color = InkWash.Gold;

            heroPopupRecallBtn.Rect.gameObject.SetActive(prep);
            float upgradeW = prep ? 240f : 344f;
            heroPopupUpgradeBtn.Rect.sizeDelta = new Vector2(upgradeW, 54f);
            heroPopupUpgradeBtn.Label.rectTransform.sizeDelta = new Vector2(upgradeW, 54f);
            heroPopupUpgradeBtn.Label.text = max ? "三阶圆满" : (affordable ? "升阶 " + (selected.Level + 1) + "阶 · 饷 " + cost : "升阶需 " + cost + "（差 " + Session.GetTransactionShortfall(cost) + "）");
            heroPopupUpgradeBtn.Button.interactable = affordable;
            heroPopupUpgradeBtn.Background.color = affordable ? BattlePalette.Jade : InkWash.Ink;
            heroPopupUpgradeBtn.Label.color = affordable ? BattlePalette.Silk : InkWash.Gold;
        }
    }
}

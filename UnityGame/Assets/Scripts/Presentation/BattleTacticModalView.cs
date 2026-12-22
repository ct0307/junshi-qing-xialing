using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 绘卷风波间「军策三选一」玉简弹窗与已选军策只读浮窗，兼容 1920×1080 与 2400×1080 全面屏安全区。
    public sealed class BattleTacticModalView : IDisposable
    {
        public const float InputGuardSeconds = 0.35f;

        public RectTransform Root { get { return overlay; } }
        public bool IsGuardActive { get { return inputGuardRemaining > 0.001f; } }
        public bool IsRequestingReward { get { return requestingReward; } }

        private readonly UiFactory ui;
        private readonly BattleSession session;
        private readonly IRewardProvider rewardProvider;
        private readonly Action onChanged;
        private readonly RectTransform overlay;
        private readonly RectTransform cardsContainer;
        private readonly Text headerTitle;
        private readonly Text headerSub;
        private readonly Text feedbackText;
        private readonly UiButton freeRerollButton;
        private readonly UiButton rewardRerollButton;
        private readonly UiButton rewardTakeAllButton;
        private readonly List<GameObject> cardObjects = new List<GameObject>();
        private float inputGuardRemaining;
        private bool requestingReward;
        private bool rewardRerollUnavailable;
        private bool rewardTakeAllUnavailable;
        private int activeRewardRequestId;
        private bool disposed;

        public BattleTacticModalView(UiFactory ui, RectTransform parent, BattleSession session, IRewardProvider rewardProvider, Action onChanged)
        {
            this.ui = ui;
            this.session = session;
            this.rewardProvider = rewardProvider ?? DisabledRewardProvider.Instance;
            this.onChanged = onChanged;
            inputGuardRemaining = InputGuardSeconds;

            overlay = ui.Rect(parent, "波间军策弹窗遮罩", 0, 0, 1920, 1080);
            Image shade = AppTheme.Box(ui, overlay, "军策背景遮罩", 0, 0, 1920, 1080, new Color(.02f, .06f, .05f, .76f), false);
            shade.raycastTarget = true;
            StageBleed.Attach(shade, true);

            Image shadow = AppTheme.Box(ui, overlay, "军策面板阴影", 150, 96, 1640, 904, new Color(.01f, .03f, .02f, .46f), false);
            shadow.raycastTarget = false;
            Image panel = AppTheme.Box(ui, overlay, "军策面板", 140, 84, 1640, 904, BattlePalette.Silk);
            UiSkin.DoubleFrame(ui, panel.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 6);
            RectTransform content = panel.rectTransform;

            Image topWash = ui.Box(content, "军策顶墨", 2, 2, 1636, 152, Color.white, false);
            Sprite washSprite = ui.LoadSprite(UiSkin.MenuHeaderWashPath);
            if (washSprite != null) { topWash.sprite = washSprite; topWash.preserveAspect = false; }
            else topWash.color = InkWash.Ink;
            ui.Box(content, "军策顶分隔", 48, 150, 1544, 1.5f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .62f), false);

            UiSkin.SealBadge(ui, content, "军策印章", "策", 52, 34, 62, 66, BattlePalette.Danger, 34);
            headerTitle = AppTheme.Label(ui, content, "军师议策", 134, 24, 1372, 62, 42, InkWash.Silk, TextAnchor.MiddleCenter);
            headerTitle.gameObject.name = "军策标题";
            BattleTypography.Display(headerTitle, 42);
            headerSub = AppTheme.Label(ui, content, "择一军策以定乾坤 · 当前已停表不计入竞速", 134, 92, 1372, 42, 22, InkWash.Gold, TextAnchor.MiddleCenter);
            headerSub.gameObject.name = "军策副标题";

            cardsContainer = ui.Rect(content, "军策候选区", 48, 174, 1544, 560);

            feedbackText = AppTheme.Label(ui, content, "", 48, 742, 1544, 42, 21, BattlePalette.Danger, TextAnchor.MiddleCenter);
            feedbackText.gameObject.name = "军策状态提示";

            // 底部左侧：免费重策；右侧：受 IRewardProvider 门控的激励重策 / 全策尽收（离线版自动隐藏）。
            freeRerollButton = AppTheme.Button(ui, content, "重策（免费 1/1）", 48, 796, 330, 74, HandleFreeReroll, BattlePalette.Mist, 25);
            freeRerollButton.Rect.gameObject.name = "免费重策按钮";
            freeRerollButton.Label.color = BattlePalette.Ink;
            UiFactory.ExpandHitArea(freeRerollButton.Background, 8);

            rewardRerollButton = AppTheme.Button(ui, content, "激励重策", 1044, 796, 260, 74, HandleRewardReroll, BattlePalette.Jade, 24);
            rewardRerollButton.Rect.gameObject.name = "激励重策按钮";
            rewardRerollButton.Label.color = BattlePalette.Silk;
            UiFactory.ExpandHitArea(rewardRerollButton.Background, 8);

            rewardTakeAllButton = AppTheme.Button(ui, content, "全策尽收（全拿）", 1322, 796, 270, 74, HandleRewardTakeAll, BattlePalette.Danger, 24);
            rewardTakeAllButton.Rect.gameObject.name = "全策尽收按钮";
            rewardTakeAllButton.Label.color = BattlePalette.Silk;
            UiFactory.ExpandHitArea(rewardTakeAllButton.Background, 8);

            Refresh();
        }

        public void Tick(float realDeltaTime)
        {
            if (disposed) return;
            if (inputGuardRemaining > 0f)
                inputGuardRemaining = Mathf.Max(0f, inputGuardRemaining - Mathf.Max(0f, realDeltaTime));
        }

        public void Refresh()
        {
            if (disposed) return;
            TacticDraftState draft = session.PendingTacticDraft;
            if (draft == null) return;

            headerTitle.text = "军师议策 · 第 " + draft.WaveCompleted + " 波告捷（第 " + draft.RoundIndex + "/" + Math.Max(1, draft.TotalRounds) + " 策）";
            headerSub.text = "三选一立即生效 · 停表期间不计入竞速用时";

            ClearCards();
            int count = draft.Options == null ? 0 : draft.Options.Count;
            float cardW = 488f;
            float gap = 40f;
            float totalW = count > 0 ? count * cardW + (count - 1) * gap : 0f;
            float startX = (1544f - totalW) * 0.5f;

            for (int i = 0; i < count; i++)
            {
                TacticCardDefinition card = draft.Options[i];
                if (card == null) continue;
                CreateCardTile(card, i, startX + i * (cardW + gap), cardW, 550f);
            }

            freeRerollButton.Label.text = draft.FreeRerollsRemaining > 0
                ? "重策（免费 " + draft.FreeRerollsRemaining + " 次）"
                : "免费重策已用尽";
            freeRerollButton.Button.interactable = !requestingReward && draft.FreeRerollsRemaining > 0;

            bool showRewardReroll = !rewardRerollUnavailable && rewardProvider.IsAvailable(RewardPlacement.TacticReroll) && draft.RewardRerollsRemaining > 0;
            rewardRerollButton.Rect.gameObject.SetActive(showRewardReroll);
            rewardRerollButton.Button.interactable = !requestingReward && showRewardReroll;

            bool showTakeAll = !rewardTakeAllUnavailable && rewardProvider.IsAvailable(RewardPlacement.TacticTakeAll) && draft.RewardTakeAllRemaining > 0;
            rewardTakeAllButton.Rect.gameObject.SetActive(showTakeAll);
            rewardTakeAllButton.Button.interactable = !requestingReward && showTakeAll;
        }

        private void CreateCardTile(TacticCardDefinition card, int index, float x, float width, float height)
        {
            Color borderColor = GetRarityColor(card.Rarity);
            Color tintBg = card.Rarity == "epic"
                ? new Color(.99f, .95f, .90f, 1f)
                : (card.Rarity == "rare" ? new Color(.98f, .96f, .88f, 1f) : BattlePalette.Card);

            Image box = AppTheme.Box(ui, cardsContainer, "军策卡_" + (index + 1), x, 4f, width, height, tintBg);
            UiSkin.DoubleFrame(ui, box.rectTransform, borderColor, BattlePalette.CopperInner, false, 6);
            RectTransform rt = box.rectTransform;
            cardObjects.Add(box.gameObject);
            UiStaggerReveal.Attach(box.gameObject, index * 0.07f, 26f, 0.22f);

            ui.Box(rt, "墨底", 5, 5, width - 10, height - 10, UiFactory.Hex("102B29"), false);
            if (card.Rarity == "epic" || card.Rarity == "rare")
            {
                Color glowTint = card.Rarity == "epic" ? new Color(1f, .42f, .28f, .24f) : new Color(1f, .82f, .34f, .22f);
                UiSkin.Icon(ui, rt, UiSkin.HeroAuraGlow, (width - 260f) * .5f, -30f, 260f, glowTint, "稀有背光");
            }
            RawImage painting = ui.Rect(rt, "军策绘卷", 6, 6, width - 12, 248).gameObject.AddComponent<RawImage>();
            Texture2D dedicatedArt = Resources.Load<Texture2D>(ResolveTacticArtPath(card.Id));
            if (dedicatedArt != null)
            {
                painting.texture = dedicatedArt;
                painting.uvRect = new Rect(0f, 0f, 1f, 1f);
            }
            else
            {
                int art = card.Archetype == "single" ? 1 : (card.Archetype == "aoe" || card.Archetype == "stratagem" ? 2 : 0);
                painting.texture = Resources.Load<Texture2D>("Game/MobileB2/cards");
                painting.uvRect = new Rect(art / 3f + .005f, .42f, .323f, .52f);
            }
            painting.raycastTarget = false;
            // 底部深松墨羽化渐变条，无缝衔接下方深松墨卡身
            Image feather = ui.Box(rt, "绘卷羽化底", 6, 174, width - 12, 82, UiFactory.Hex("102B29"), false);
            feather.sprite = UiVisualEffects.GetLinearFadeSprite(1);
            feather.preserveAspect = false;
            feather.raycastTarget = false;
            ui.Box(rt, "流派底", 6, 198, width - 12, 46, new Color(.015f, .06f, .06f, .62f), false);
            Image badge = AppTheme.Box(ui, rt, "品质标", 24, 28, 102, 42, borderColor, false);
            UiSkin.DrawRectBorder(ui, badge.rectTransform, "品质标金边", 0, 0, 102, 42, 1.2f, InkWash.Gold);
            AppTheme.Label(ui, badge.rectTransform, GetRarityLabel(card.Rarity), 0, 0, 102, 42, 22, BattlePalette.Silk, TextAnchor.MiddleCenter);

            string archIconPath = UiSkin.TacticArchetypeIconPath(card.Archetype);
            Sprite archIcon = ui.LoadSprite(archIconPath);
            float archTextX = 24f;
            if (archIcon != null)
            {
                Image ic = ui.Box(rt, "流派微标", 20, 208, 24, 24, Color.white, false);
                ic.sprite = archIcon;
                ic.preserveAspect = true;
                ic.raycastTarget = false;
                archTextX = 50f;
            }
            AppTheme.Label(ui, rt, GetArchetypeLabel(card.Archetype), archTextX, 200, 200, 40, 21, InkWash.Silk, TextAnchor.MiddleLeft);

            int ownedStacks = GetOwnedStacks(card.Id);
            string stackLabel = card.MaxStacks > 1
                ? (ownedStacks > 0 ? "叠层 " + ownedStacks + "/" + card.MaxStacks + " → " + (ownedStacks + 1) : "可叠 " + card.MaxStacks + " 层")
                : "唯一奇效";
            AppTheme.Label(ui, rt, stackLabel, width - 168, 200, 144, 40, 19, InkWash.Gold, TextAnchor.MiddleRight);

            Text title = AppTheme.Label(ui, rt, card.Name, 24, 248, width - 48, 66, 34, Color.white, TextAnchor.MiddleCenter);
            title.gameObject.name = "军策名_" + (index + 1);
            BattleTypography.HeroTitle(title, 34, true);
            UiTextGradient.ApplyGold(title, true);

            ui.Box(rt, "卡内分隔", 36, 316, width - 72, 1.5f, new Color(borderColor.r, borderColor.g, borderColor.b, .55f), false);

            // 直接在深松墨卡身上呈现高对比暖宣纸白正文 + 亮鎏金数字，彻底消灭丑灰底框
            Text summary = AppTheme.Label(ui, rt, HighlightCardNumbers(card.Summary), 36, 328, width - 72, 114, 25, UiFactory.Hex("F5EEDB"), TextAnchor.MiddleCenter);
            summary.supportRichText = true;
            summary.gameObject.name = "军策效果_" + (index + 1);

            string cardId = card.Id;
            box.raycastTarget = true;
            box.gameObject.AddComponent<Button>().onClick.AddListener(() => HandlePickCard(cardId));
            UiCardHover.Attach(box.gameObject, 12f, 1.035f);
            string btnSkin = card.Rarity == "epic" ? UiSkin.BtnCrimson9Slice : UiSkin.BtnJade9Slice;
            UiButton pickBtn = AppTheme.Button(ui, rt, "采用此策", 36, height - 96, width - 72, 72, () => HandlePickCard(cardId),
                card.Rarity == "epic" ? BattlePalette.Danger : BattlePalette.Jade, 27);
            pickBtn.Rect.gameObject.name = "采用军策按钮_" + (index + 1);
            UiSkin.ApplyButtonSkin(ui, pickBtn, btnSkin, 1.2f);
            if (card.Rarity == "rare")
                UiSkin.DrawRectBorder(ui, pickBtn.Rect, "良策金边", 0, 0, width - 72, 72, 2f, InkWash.Gold);
            pickBtn.Label.color = InkWash.Silk;
            if (card.Rarity == "rare" || card.Rarity == "epic")
            {
                UiVisualEffects.ApplySheen(painting);
                UiVisualEffects.ApplySheen(pickBtn);
            }
            UiFactory.ExpandHitArea(pickBtn.Background, 8);
        }

        private static string ResolveTacticArtPath(string cardId)
        {
            switch (cardId)
            {
                case "tactic_rapid_edict":
                case "tactic_mountain_command":
                case "tactic_swift_burst":
                    return UiSkin.TacticsArtRoot + "tactic_art_01";
                case "tactic_thunder_edict":
                case "tactic_heaven_mandate":
                    return UiSkin.TacticsArtRoot + "tactic_art_02";
                case "tactic_shu_unity":
                case "tactic_sworn_distance":
                    return UiSkin.TacticsArtRoot + "tactic_art_03";
                case "tactic_wei_tiger":
                case "tactic_chain_formation":
                    return UiSkin.TacticsArtRoot + "tactic_art_04";
                case "tactic_wu_inferno":
                case "tactic_wind_fire":
                case "tactic_flame_chain":
                    return UiSkin.TacticsArtRoot + "tactic_art_05";
                case "tactic_qun_warlord":
                case "tactic_all_hearts":
                    return UiSkin.TacticsArtRoot + "tactic_art_06";
                case "tactic_aoe_mastery":
                case "tactic_gale_tempo":
                case "tactic_far_sight":
                    return UiSkin.TacticsArtRoot + "tactic_art_07";
                case "tactic_execute_weak":
                case "tactic_death_shatter":
                    return UiSkin.TacticsArtRoot + "tactic_art_08";
                case "tactic_pierce_arrow":
                case "tactic_slayer_banner":
                    return UiSkin.TacticsArtRoot + "tactic_art_09";
                case "tactic_capture_king":
                case "tactic_lone_apex":
                case "tactic_peerless_blade":
                    return UiSkin.TacticsArtRoot + "tactic_art_10";
                case "tactic_economy_plan":
                case "tactic_iron_fortress":
                    return UiSkin.TacticsArtRoot + "tactic_art_11";
                case "tactic_field_marshal":
                case "tactic_peerless_talent":
                    return UiSkin.TacticsArtRoot + "tactic_art_12";
                default:
                    return UiSkin.TacticsArtRoot + "tactic_art_01";
            }
        }

        private static string HighlightCardNumbers(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return System.Text.RegularExpressions.Regex.Replace(
                text,
                @"([+×]\d+(?:\.\d+)?%?)",
                "<color=#FFE07D><b>$1</b></color>");
        }

        private void HandlePickCard(string cardId)
        {
            if (disposed || requestingReward || IsGuardActive) return;
            GameAudio.Button();
            string err = session.TryPickTactic(cardId);
            if (err != null) { feedbackText.text = err; return; }
            if (onChanged != null) onChanged();
        }

        private void HandleFreeReroll()
        {
            if (disposed || requestingReward || IsGuardActive) return;
            GameAudio.Button();
            string err = session.TryFreeRerollTactics();
            if (err != null) { feedbackText.text = err; return; }
            feedbackText.text = "已重新拟定三策";
            inputGuardRemaining = 0.20f;
            Refresh();
        }

        private void HandleRewardReroll()
        {
            if (disposed || requestingReward || IsGuardActive || rewardRerollUnavailable) return;
            GameAudio.Button();
            requestingReward = true;
            int reqId = ++activeRewardRequestId;
            bool handled = false;
            feedbackText.text = "正在调取军师秘策...";
            Refresh();
            try
            {
                rewardProvider.RequestReward(RewardPlacement.TacticReroll, result =>
                {
                    if (disposed || handled || reqId != activeRewardRequestId) return;
                    handled = true;
                    requestingReward = false;
                    if (result == RewardResult.Granted)
                    {
                        string err = session.TryRewardRerollTactics();
                        feedbackText.text = err ?? "激励重策成功，已刷新三策";
                        inputGuardRemaining = 0.20f;
                    }
                    else if (result == RewardResult.Cancelled)
                    {
                        feedbackText.text = "未完成激励，可继续从当前三策中选择";
                    }
                    else
                    {
                        rewardRerollUnavailable = true;
                        feedbackText.text = "激励重策暂不可用，请直接择策";
                    }
                    Refresh();
                });
            }
            catch (Exception)
            {
                if (!disposed && reqId == activeRewardRequestId && !handled)
                {
                    handled = true;
                    requestingReward = false;
                    rewardRerollUnavailable = true;
                    feedbackText.text = "激励调用异常，请直接择策";
                    Refresh();
                }
            }
        }

        private void HandleRewardTakeAll()
        {
            if (disposed || requestingReward || IsGuardActive || rewardTakeAllUnavailable) return;
            GameAudio.Button();
            requestingReward = true;
            int reqId = ++activeRewardRequestId;
            bool handled = false;
            feedbackText.text = "正在请示全策尽收...";
            Refresh();
            try
            {
                rewardProvider.RequestReward(RewardPlacement.TacticTakeAll, result =>
                {
                    if (disposed || handled || reqId != activeRewardRequestId) return;
                    handled = true;
                    requestingReward = false;
                    if (result == RewardResult.Granted)
                    {
                        string err = session.TryRewardTakeAllTactics();
                        if (err != null) { feedbackText.text = err; Refresh(); return; }
                        if (onChanged != null) onChanged();
                    }
                    else if (result == RewardResult.Cancelled)
                    {
                        feedbackText.text = "未完成激励，可继续从当前三策中选择";
                        Refresh();
                    }
                    else
                    {
                        rewardTakeAllUnavailable = true;
                        feedbackText.text = "全策尽收暂不可用，请直接择策";
                        Refresh();
                    }
                });
            }
            catch (Exception)
            {
                if (!disposed && reqId == activeRewardRequestId && !handled)
                {
                    handled = true;
                    requestingReward = false;
                    rewardTakeAllUnavailable = true;
                    feedbackText.text = "激励调用异常，请直接择策";
                    Refresh();
                }
            }
        }

        private int GetOwnedStacks(string cardId)
        {
            for (int i = 0; i < session.PickedTactics.Count; i++)
                if (session.PickedTactics[i].CardId == cardId) return session.PickedTactics[i].Stacks;
            return 0;
        }

        private void ClearCards()
        {
            for (int i = 0; i < cardObjects.Count; i++)
            {
                GameObject go = cardObjects[i];
                if (go == null) continue;
                go.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(go);
                else UnityEngine.Object.DestroyImmediate(go);
            }
            cardObjects.Clear();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ClearCards();
            if (overlay != null)
            {
                overlay.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(overlay.gameObject);
                else UnityEngine.Object.DestroyImmediate(overlay.gameObject);
            }
        }

        public static RectTransform CreateOverviewOverlay(UiFactory ui, RectTransform parent, BattleSession session, Action onClose,
            Func<string, string> findEpigraph = null)
        {
            RectTransform overlay = ui.Rect(parent, "已选军策浮窗", 0, 0, 1920, 1080);
            Image shade = AppTheme.Box(ui, overlay, "军策总览遮罩", 0, 0, 1920, 1080, new Color(.02f, .06f, .05f, .58f), false);
            shade.raycastTarget = true;
            StageBleed.Attach(shade, true);
            Button closeBg = shade.gameObject.AddComponent<Button>();
            closeBg.transition = Selectable.Transition.None;
            closeBg.onClick.AddListener(() => { if (onClose != null) onClose(); });

            Image panel = AppTheme.Box(ui, overlay, "军策总览面板", 440, 140, 1040, 780, BattlePalette.Silk);
            UiSkin.DoubleFrame(ui, panel.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 6);
            RectTransform content = panel.rectTransform;
            // 可选宣纸右下角水墨暗纹（缺失图静默跳过）
            Sprite tacticWm = ui.LoadSprite(UiSkin.ParchmentWatermarkTactics);
            if (tacticWm != null)
            {
                Image wm = ui.Box(content, "军策宣纸暗纹", 1040 - 440, 780 - 308, 430, 300, new Color(1f, 1f, 1f, 0.15f), false);
                wm.sprite = tacticWm;
                wm.preserveAspect = true;
                wm.raycastTarget = false;
            }

            AppTheme.Label(ui, content, "本局已选军策（" + session.PickedTactics.Count + " 项）", 40, 26, 820, 56, 34, BattlePalette.Ink);
            UiButton closeBtn = AppTheme.Button(ui, content, "关闭", 880, 22, 120, 58, onClose, BattlePalette.Mist, 24);
            closeBtn.Rect.gameObject.name = "关闭军策总览";
            closeBtn.Label.color = BattlePalette.Ink;
            UiFactory.ExpandHitArea(closeBtn.Background, 8);

            ui.Box(content, "总览分隔", 40, 92, 960, 1.5f, BattlePalette.CopperInner, false);

            // 汇总生效词条摘要
            CombatModifiers m = session.Modifiers;
            var terms = new List<string>();
            Action<string, float> add = (label, amount) =>
            {
                int percent = Mathf.RoundToInt(amount * 100f);
                if (percent != 0) terms.Add(label + " +" + percent + "%");
            };
            add("伤害", m.GlobalDamageAdd);
            add("攻速", m.GlobalAttackSpeedAdd);
            add("射程", m.GlobalRangeAdd);
            add("破甲", m.GetArmorPierce());
            add("减费", 1f - m.GetUpgradeCostMultiplier());
            add("充能", m.StratagemChargeAdd);
            add("军令范围", m.StratagemRadiusAdd);
            add("合击伤害", m.GlobalFactionComboDamageAdd);
            add("合击冷却缩减", m.FactionComboCooldownReduce);
            add("对敌将", m.BossDamageAdd);
            string modSummary = terms.Count == 0 ? "触发条件与受益武将见各策说明" : string.Join("　", terms.ToArray());
            Image modBar = AppTheme.Box(ui, content, "词条汇总底", 40, 108, 960, 56, BattlePalette.Mist, false);
            AppTheme.Label(ui, modBar.rectTransform, modSummary, 16, 4, 928, 48, 19, BattlePalette.Jade, TextAnchor.MiddleCenter);

            if (session.PickedTactics.Count == 0)
            {
                AppTheme.Label(ui, content, "尚未采用波间军策。完成指定波次后将自动开启「军师议策」三选一。", 48, 280, 944, 100, 26, BattlePalette.Muted, TextAnchor.MiddleCenter);
            }
            else
            {
                float y = 184f;
                for (int i = 0; i < session.PickedTactics.Count && i < 6; i++)
                {
                    PickedTacticEntry entry = session.PickedTactics[i];
                    Color accent = GetRarityColor(entry.Rarity);
                    Image row = AppTheme.Box(ui, content, "已选军策行_" + (i + 1), 40, y, 960, 86, BattlePalette.Card, false);
                    ui.Box(row.rectTransform, "品质竖条", 0, 0, 10, 86, accent, false);
                    // V2 军策 16:9 缩略画框
                    string artPath = ResolveTacticArtPath(entry.CardId);
                    Image thumbFrame = AppTheme.Box(ui, row.rectTransform, "军策缩略框", 20, 16, 96, 54, InkWash.Ink, false);
                    Sprite thumbSprite = ui.LoadSprite(artPath);
                    if (thumbSprite != null)
                    {
                        Image thumb = ui.Box(thumbFrame.transform, "军策缩略图", 1, 1, 94, 52, Color.white, false);
                        thumb.sprite = thumbSprite;
                        thumb.preserveAspect = false;
                        thumb.raycastTarget = false;
                    }
                    UiSkin.DrawRectBorder(ui, thumbFrame.rectTransform, "缩略框边", 0, 0, 96, 54, 1f, BattlePalette.Copper);
                    string stackText = entry.Stacks > 1 ? " ×" + entry.Stacks : "";
                    AppTheme.Label(ui, row.rectTransform, "[" + GetRarityLabel(entry.Rarity) + "] " + entry.Name + stackText, 132, 8, 300, 34, 22, accent);
                    // 流派微标 + 标签
                    string archIconPath = UiSkin.TacticArchetypeIconPath(entry.Archetype);
                    float archLabelX = 438f;
                    Sprite archSprite = ui.LoadSprite(archIconPath);
                    if (archSprite != null)
                    {
                        Image archBg = ui.Box(row.rectTransform, "流派微标底", 438, 13, 22, 22, new Color(.08f, .19f, .19f, .90f), false);
                        Image archIcon = ui.Box(archBg.transform, "流派微标", 2, 2, 18, 18, Color.white, false);
                        archIcon.sprite = archSprite;
                        archIcon.preserveAspect = true;
                        archIcon.raycastTarget = false;
                        archLabelX = 466f;
                    }
                    AppTheme.Label(ui, row.rectTransform, GetArchetypeLabel(entry.Archetype), archLabelX, 8, 150, 34, 18, BattlePalette.Muted);
                    AppTheme.Label(ui, row.rectTransform, entry.Summary, 132, 44, 810, 36, 19, BattlePalette.Ink);
                    string epigraph = findEpigraph == null ? "" : findEpigraph(entry.CardId);
                    if (!string.IsNullOrWhiteSpace(epigraph))
                    {
                        const float width = 316f;
                        Text note = AppTheme.Label(ui, row.rectTransform, "题记 · " + epigraph, 626, 8,
                            width, 34, 17, BattlePalette.Copper, TextAnchor.MiddleRight);
                        note.gameObject.name = "StoryTacticNote_" + entry.CardId;
                        // 长题记放不下就退回原总览，不移动或截断原数值。
                        if (note.preferredWidth > width || note.preferredHeight > 34f)
                            note.gameObject.SetActive(false);
                    }
                    y += 96f;
                }
            }
            return overlay;
        }

        public static string BuildResultSummaryLine(BattleSession session)
        {
            if (session == null || session.PickedTactics == null || session.PickedTactics.Count == 0) return "";
            var parts = new List<string>();
            for (int i = 0; i < session.PickedTactics.Count; i++)
            {
                PickedTacticEntry e = session.PickedTactics[i];
                parts.Add(e.Stacks > 1 ? e.Name + "×" + e.Stacks : e.Name);
            }
            return "本局军策：" + string.Join(" · ", parts.ToArray());
        }

        public static Color GetRarityColor(string rarity)
        {
            if (rarity == "epic") return BattlePalette.Danger;
            if (rarity == "rare") return new Color(.74f, .53f, .16f, 1f);
            return BattlePalette.Jade;
        }

        public static string GetRarityLabel(string rarity)
        {
            if (rarity == "epic") return "奇谋";
            if (rarity == "rare") return "良策";
            return "常策";
        }

        public static string GetArchetypeLabel(string archetype)
        {
            if (archetype == "stratagem") return "军令永动";
            if (archetype == "faction") return "阵营合击";
            if (archetype == "aoe") return "割草清屏";
            if (archetype == "single") return "单点斩将";
            if (archetype == "snowball") return "滚雪球 · 铁壁";
            return "军策";
        }
    }
}

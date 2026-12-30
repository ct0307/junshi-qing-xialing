using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 无尽演武下一阶段（修订 13）：计策入口与预览弹层、三段预警提示、渡口来报、战约角标、演练重演与战报对比。
    public sealed partial class EndlessStage
    {
        private static readonly Dictionary<string, string> DrillCheckpointCache = new Dictionary<string, string>();
        private bool orderDrillMode, rev13FullTrial;
        private string activeDrillPresetId = "";
        private EndlessContractKind activeDrillContract = EndlessContractKind.None;
        private EndlessCheckpoint activePersonalSnapshot, trialLastDefeatSnapshot;
        private int drillBaselineClearedWave, drillBaselineW27Leaks;
        private bool drillHasBaseline;
        private EndlessDrillRecords drillRecords;
        private EndlessStorage persistentStorage; // 演练/修订13试玩时仍保留正式引用，绝不写入正式 slot0/slot1/records。
        private bool orderMenuOpen, orderMenuPriorPaused, orderMenuLastBusy;
        private int orderMenuPriorSpeedStep, lastStandPriorSpeedStep, fordEventPriorSpeedStep;
        private EndlessOrderKind orderHoveredKind = EndlessOrderKind.Volley;
        private RectTransform orderMenuPanel;
        private Image orderGateShieldBadge;
        private Text orderButtonLabel, orderButtonSub, orderFocusMini, orderGateShieldText;
        private UiButton orderMenuButton;
        private RectTransform contractBadgeRoot, fordEventRoot, lastStandPauseRoot;
        private Text contractBadgeText, tacticPromptText;
        private float tacticPromptUntil;
        private bool fordEventPaused, lastStandPromptPaused;

        private bool HasOrdersUI { get { return Session != null && Session.HasOrderSystem; } }

        private void EnsureDrillRecords()
        {
            if (persistentStorage == null) persistentStorage = storage;
            if (drillRecords == null) drillRecords = persistentStorage.LoadDrillRecords();
        }

        private void BuildOrderHudControls(RectTransform host)
        {
            orderMenuButton = null;
            orderButtonLabel = null;
            orderButtonSub = null;
            orderFocusMini = null;
            orderGateShieldBadge = null;
            orderGateShieldText = null;
            contractBadgeRoot = null;
            contractBadgeText = null;
            fordEventRoot = null;
            tacticPromptText = null;
            orderMenuPanel = null;
            orderMenuOpen = false;
            if (!HasOrdersUI) return;

            // 保留原「军令」印章负责 3 秒集火与撤令；在印章下沿放置紧凑余时签，避开上方播报文字。
            orderFocusMini = Type(host, "", 1005, 1010, 162, 32, 20, gold);
            orderFocusMini.name = "集火余时小签";
            orderFocusMini.raycastTarget = false;
            InkShadow(orderFocusMini);

            // 相邻空位（原被动状态签位置 x=1175..1323）升级为「计策」入口，热区 148×108 > 48dp。
            orderMenuButton = Button(host, "", 1175, 946, 148, 108, ToggleOrderMenu, true, 24);
            orderMenuButton.Rect.name = "计策入口";
            orderButtonLabel = Type(orderMenuButton.Rect, "计策", 0, 12, 148, 42, 26, silk);
            orderButtonSub = Type(orderMenuButton.Rect, "40/100", 0, 56, 148, 36, 21, gold);
            orderButtonLabel.raycastTarget = false;
            orderButtonSub.raycastTarget = false;

            // 城门固守徽标（不遮主路与预警）。
            orderGateShieldBadge = ui.Box(host, "固守城门徽标", 1592, 74, 290, 44, new Color(0.06f, 0.22f, 0.19f, 0.90f), false);
            orderGateShieldBadge.raycastTarget = false;
            UiSkin.DrawRectBorder(ui, orderGateShieldBadge.rectTransform, "固守边", 0, 0, 290, 44, 1.5f, gold);
            orderGateShieldText = Type(orderGateShieldBadge.transform, "", 0, 0, 290, 44, 21, PaleJade);
            orderGateShieldText.raycastTarget = false;
            orderGateShieldBadge.gameObject.SetActive(false);

            // 战约角标（仅演练且选定战约时显示）。
            contractBadgeRoot = ui.Box(host, "战约角标", 24, 74, 420, 44, new Color(0.05f, 0.16f, 0.18f, 0.88f), false).rectTransform;
            UiSkin.DrawRectBorder(ui, contractBadgeRoot, "战约边", 0, 0, 420, 44, 1.5f, PaleJade);
            contractBadgeText = Type(contractBadgeRoot, "", 10, 0, 400, 44, 20, silk, TextAnchor.MiddleLeft);
            contractBadgeRoot.gameObject.SetActive(false);

            // 三段提示单槽（同一位置不叠加三条）。
            tacticPromptText = Type(host, "", 480, 816, 960, 46, 25, UiFactory.Hex("FFD37A"));
            tacticPromptText.name = "战局提示";
            tacticPromptText.raycastTarget = false;
            InkShadow(tacticPromptText);
            tacticPromptText.enabled = false;
        }

        private void ToggleOrderMenu()
        {
            if (!HasOrdersUI || mode != 0) return;
            if (orderMenuOpen) { CloseOrderMenu(false); return; }
            if (Session.State != BattleState.Running || !Session.IsWaveActive || Session.Endless.Pending >= 0)
            {
                Announce("仅战斗进行中可开启计策");
                GameAudio.Reject();
                return;
            }
            orderMenuPriorPaused = false;
            orderMenuPriorSpeedStep = v2SpeedStep;
            orderMenuOpen = true;
            Session.SetPaused(true);
            BuildOrderMenuPanel();
        }

        private void CloseOrderMenu(bool executed)
        {
            if (!orderMenuOpen) return;
            orderMenuOpen = false;
            Remove(orderMenuPanel);
            orderMenuPanel = null;
            v2SpeedStep = orderMenuPriorSpeedStep;
            if (speedLabel != null) speedLabel.text = IsGuijin ? (V2SpeedFactor.ToString("0.#") + "×") : ("同步 " + V2SpeedFactor.ToString("0.#") + "×");
            if (mode == 0 && !appSuspended) Session.SetPaused(orderMenuPriorPaused);
            if (!executed) RefreshHud();
        }

        private string VolleySummary(EndlessOrderPreview pv)
        {
            string line = "覆盖 " + pv.CoveredCount + " 人";
            if (pv.PredictedKills > 0) line += "　预计击破 " + pv.PredictedKills + " 人";
            else if (pv.PredictedDamage > 0f) line += "　预计削血 " + pv.PredictedDamage.ToString("N0");
            if (pv.PredictedShieldDamage > 0f)
                return line + "\n预计削盾 " + pv.PredictedShieldDamage.ToString("N0")
                    + (pv.PredictedShieldBreaks > 0 ? "　破盾 " + pv.PredictedShieldBreaks + " 人" : "");
            return line + string.Format("\n普兵 {0:0}%　精锐及支援兵 {1:0}%",
                Session != null ? Session.ActiveVolleyNormalPct * 100f : 38f,
                Session != null ? Session.ActiveVolleySpecialPct * 100f : 18f);
        }

        // 从战场换算到预览层，准星随弹层一起移除，且不拦截点外取消。
        private void DrawVolleyTarget(EndlessOrderPreview pv)
        {
            Vector3 center = field.TransformPoint(new Vector3(pv.CenterPos.X, -pv.CenterPos.Y, 0));
            float r = pv.Radius * field.lossyScale.x / orderMenuPanel.lossyScale.x;
            var target = ui.Rect(orderMenuPanel, "计策预览圈", 0, 0, r * 2, r * 2);
            Pivot(target);
            target.position = center;
            Color ink = new Color(.11f, .055f, .02f, .92f);
            Color light = UiFactory.Hex("FFDF76");
            ui.Circle(target, "暗边", -3, -3, 2 * r + 6, 2 * r + 6, ink, true);
            ui.Circle(target, "内边", 3, 3, 2 * r - 6, 2 * r - 6, ink, true);
            for (int offset = -1; offset <= 1; offset++)
                ui.Circle(target, "范围", offset, offset, 2 * (r - offset), 2 * (r - offset), light, true);
            ui.Circle(target, "落点准星", r - 20, r - 20, 40, 40, light, true);
            ui.Box(target, "横衬", r - 34, r - 4, 68, 8, ink, false);
            ui.Box(target, "竖衬", r - 4, r - 34, 8, 68, ink, false);
            ui.Box(target, "横线", r - 32, r - 2, 64, 4, light, false);
            ui.Box(target, "竖线", r - 2, r - 32, 4, 64, light, false);
        }

        private void BuildOrderMenuPanel()
        {
            Remove(orderMenuPanel);
            if (!orderMenuOpen || !HasOrdersUI || hud == null) return;
            // 外侧点击透明遮罩（不遮城门、顶部预警与底栏查看；点击外侧直接取消且不扣次数）。
            orderMenuPanel = ui.Rect(hud, "计策预览层", 0, 0, 1920, 1080);
            var backdrop = ui.Button(orderMenuPanel, "", 0, 0, 1920, 1080, () => CloseOrderMenu(false), new Color(0.01f, 0.03f, 0.04f, 0.24f));
            backdrop.Rect.name = "计策取消外侧";
            backdrop.Label.enabled = false;

            var pv = Session.QueryOrder(EndlessOrderKind.Volley, 0, true);
            var pg = Session.QueryOrder(EndlessOrderKind.GuardGate, 0, true);
            if (orderHoveredKind == EndlessOrderKind.Volley && pv.Available) DrawVolleyTarget(pv);

            // 居中略偏左下方，绝不遮挡城门（右侧 x>1600）与顶栏敌将预警。
            var backdropImg = backdrop.Background;
            if (backdropImg != null) StageBleed.Attach(backdropImg, true);
            var tray = ui.Box(orderMenuPanel, "计策面板", 540, 682, 840, 224, new Color(0.02f, 0.07f, 0.11f, 0.96f), false).rectTransform;
            UiSkin.DrawRectBorder(ui, tray, "计策边", 0, 0, 840, 224, 2f, gold);
            string resTxt = Session.IsOrderDrill ? ("演练次数 " + Session.OrderCharges + "/1") : ("当前令值 " + Session.OrderPoints + "/" + Session.ActiveOrderMaxPoints + "（每次耗 " + Session.ActiveOrderCost + "）");
            Type(tray, "计 策 预 览   ·   " + resTxt + "   ·   点外侧取消", 20, 8, 800, 34, 20, gold);

            DrawOrderCard(tray, 24, 48, 384, 158, EndlessOrderKind.Volley, "万箭齐发", pv,
                pv.Available ? VolleySummary(pv) : pv.Reason);
            DrawOrderCard(tray, 432, 48, 384, 158, EndlessOrderKind.GuardGate, "固守城门", pg,
                pg.Available ? string.Format("未来 {0:0} 战斗秒抵消 {1} 点非首领扣城\n不杀敌、不挡首领、背水保护中禁用", pg.GuardSeconds, pg.GuardBlocks)
                             : pg.Reason);
        }

        private void DrawOrderCard(RectTransform tray, float x, float y, float w, float h,
            EndlessOrderKind kind, string title, EndlessOrderPreview prev, string desc)
        {
            var card = ui.Button(tray, "", x, y, w, h, () =>
            {
                if (!orderMenuOpen || orderMenuLastBusy) return;
                if (!prev.Available) { GameAudio.Reject(); return; }
                orderMenuLastBusy = true;
                try
                {
                    Session.SetPaused(false);
                    if (Session.TryUseOrder(kind, kind == EndlessOrderKind.Volley ? prev.CenterEnemyId : 0))
                    {
                        CloseOrderMenu(true);
                        RefreshHud();
                    }
                    else
                    {
                        Session.SetPaused(true);
                        GameAudio.Reject();
                        BuildOrderMenuPanel();
                    }
                }
                finally { orderMenuLastBusy = false; }
            }, Color.clear);
            card.Rect.name = "计策卡_" + (kind == EndlessOrderKind.Volley ? "万箭齐发" : "固守城门");
            Lacquer(card, prev.Available ? UiSkin.BtnJade9Slice : UiSkin.BtnInk9Slice);
            card.Button.interactable = prev.Available;
            Color headCol = prev.Available ? gold : Mist;
            BattleTypography.Display(Type(card.Rect, title, 16, 12, w - 32, 42, 30, headCol, TextAnchor.MiddleLeft), 30);
            Type(card.Rect, prev.Available ? "点击施放" : "不可用", w - 132, 16, 114, 34, 20, prev.Available ? PaleJade : UiFactory.Hex("FF9B82"), TextAnchor.MiddleRight);
            Text cardDesc = Type(card.Rect, desc, 16, 58, w - 32, 88, 21, prev.Available ? silk : Mist, TextAnchor.MiddleLeft);
            cardDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            cardDesc.verticalOverflow = VerticalWrapMode.Overflow;
            cardDesc.lineSpacing = 1.15f;
        }

        private void UpdateOrderHud()
        {
            if (!HasOrdersUI || orderMenuButton == null) return;
            bool canAfford = Session.CanAffordCurrentOrder() && !Session.OrderUsedThisWave && Session.IsWaveActive && Session.State == BattleState.Running;
            orderButtonLabel.text = Session.OrderUsedThisWave ? "已用" : "计策";
            orderButtonSub.text = Session.IsOrderDrill ? ("余 " + Session.OrderCharges + " 次") : (Session.OrderPoints + "/" + Session.ActiveOrderMaxPoints);
            orderButtonLabel.color = canAfford ? gold : Mist;
            orderButtonSub.color = canAfford ? PaleJade : Mist;

            if (orderFocusMini != null)
            {
                float left = Session.Rc7FocusRemaining;
                orderFocusMini.text = guijinQueued ? "待选集火" : left > 0f ? ("集火 " + left.ToString("0.0") + "s") : "集火 3 秒";
                orderFocusMini.color = left > 0f ? PaleJade : new Color(gold.r, gold.g, gold.b, 0.78f);
            }

            if (orderGateShieldBadge != null)
            {
                bool guardOn = Session.GuardRemaining > 0 && Session.GuardRemainingSeconds > 0f;
                orderGateShieldBadge.gameObject.SetActive(guardOn && mode == 0);
                if (guardOn)
                    orderGateShieldText.text = string.Format("固守城门 · 余 {0} 点 / {1:0.0}秒", Session.GuardRemaining, Session.GuardRemainingSeconds);
            }

            if (contractBadgeRoot != null)
            {
                var st = Session.GetContractStatus();
                contractBadgeRoot.gameObject.SetActive(st != null && mode == 0);
                if (st != null)
                {
                    contractBadgeText.text = "战约 · " + st.Name + "：" + st.ProgressText;
                    contractBadgeText.color = st.Completed ? (st.Passed ? PaleJade : UiFactory.Hex("FF9B82")) : gold;
                }
            }

            if (tacticPromptText != null)
            {
                bool showPrompt = mode == 0 && playTime < tacticPromptUntil && !string.IsNullOrEmpty(tacticPromptText.text);
                tacticPromptText.enabled = showPrompt;
            }

            UpdateFordEventUi();

            // 背水清波后提供真正的可关闭整军停顿，恢复时还原原倍速。
            if (mode == 0 && !Session.IsWaveActive && Session.LastStandPausePending && !orderMenuOpen && !fordEventPaused)
            {
                Session.ConsumeLastStandPause();
                lastStandPriorSpeedStep = v2SpeedStep;
                lastStandPromptPaused = true;
                Session.SetPaused(true);
                ShowLastStandPauseBar();
            }
            if (lastStandPromptPaused && (mode != 0 || Session.IsWaveActive))
            {
                if (mode != 0) { Remove(lastStandPauseRoot); lastStandPauseRoot = null; }
                else DismissLastStandPause();
            }
        }

        private void ShowLastStandPauseBar()
        {
            Remove(lastStandPauseRoot);
            if (hud == null) return;
            lastStandPauseRoot = ui.Box(hud, "背水整军停顿", 480, 624, 960, 128, new Color(0.03f, 0.08f, 0.11f, 0.96f), false).rectTransform;
            UiSkin.DrawRectBorder(ui, lastStandPauseRoot, "整军边", 0, 0, 960, 128, 2f, UiFactory.Hex("FF9B82"));
            Type(lastStandPauseRoot, string.Format("背水已用 · 当前城防 {0}（已暂停，可先研习整军或留令守门）", Session.CastleHealth),
                20, 12, 920, 42, 22, gold);
            Button(lastStandPauseRoot, "打开研习", 180, 60, 260, 54, () => { DismissLastStandPause(); if (draft.Pending < 0) Show(2); }, true, 22).Rect.name = "背水研习";
            Button(lastStandPauseRoot, "整军完毕 · 继续守关", 500, 60, 280, 54, () => { DismissLastStandPause(); GameAudio.Button(); }, true, 22).Rect.name = "背水继续";
        }

        private void DismissLastStandPause()
        {
            if (!lastStandPromptPaused) return;
            lastStandPromptPaused = false;
            Remove(lastStandPauseRoot);
            lastStandPauseRoot = null;
            v2SpeedStep = lastStandPriorSpeedStep;
            if (speedLabel != null) speedLabel.text = IsGuijin ? (V2SpeedFactor.ToString("0.#") + "×") : ("同步 " + V2SpeedFactor.ToString("0.#") + "×");
            if (mode == 0 && !appSuspended && !orderMenuOpen && !fordEventPaused && !Session.DrillCompleted)
                Session.SetPaused(false);
        }

        private void ResolveFordChoice(EndlessFordEventChoice choice)
        {
            Session.ChooseFordEvent(choice);
            GameAudio.Button();
            Remove(fordEventRoot);
            fordEventRoot = null;
            if (fordEventPaused)
            {
                fordEventPaused = false;
                v2SpeedStep = fordEventPriorSpeedStep;
                if (speedLabel != null) speedLabel.text = IsGuijin ? (V2SpeedFactor.ToString("0.#") + "×") : ("同步 " + V2SpeedFactor.ToString("0.#") + "×");
                if (mode == 0 && !appSuspended && !orderMenuOpen && !lastStandPromptPaused && !Session.DrillCompleted)
                    Session.SetPaused(false);
            }
            RefreshHud();
        }

        private void UpdateFordEventUi()
        {
            bool show = HasOrdersUI && Session.IsOrderDrill && Session.FordEventPending && !Session.IsWaveActive && mode == 0;
            if (!show)
            {
                if (fordEventRoot != null) { Remove(fordEventRoot); fordEventRoot = null; }
                if (fordEventPaused && !Session.FordEventPending)
                {
                    fordEventPaused = false;
                    v2SpeedStep = fordEventPriorSpeedStep;
                    if (mode == 0 && !appSuspended && !orderMenuOpen && !lastStandPromptPaused && !Session.DrillCompleted)
                        Session.SetPaused(false);
                }
                return;
            }
            if (!fordEventPaused)
            {
                fordEventPriorSpeedStep = v2SpeedStep;
                fordEventPaused = true;
                Session.SetPaused(true);
            }
            if (fordEventRoot != null) return;
            // 渡口来报置于提示条上方（y=616..766），自动暂停并展开，杜绝 2 倍速下窗口瞬逝。
            fordEventRoot = ui.Rect(hud, "渡口来报", 520, 616, 880, 150);
            var box = ui.Box(fordEventRoot, "渡口来报面板", 0, 0, 880, 146, new Color(0.03f, 0.09f, 0.12f, 0.96f), false).rectTransform;
            UiSkin.DrawRectBorder(ui, box, "来报边", 0, 0, 880, 146, 2f, gold);
            Type(box, "渡口来报（已暂停）：替换第 27 波计策补给，机会仍上限 1 次", 16, 8, 848, 34, 21, gold);
            Button(box, "设伏（提前至第25波）", 20, 54, 270, 74, () => ResolveFordChoice(EndlessFordEventChoice.Ambush), true, 21).Rect.name = "渡口设伏";
            Button(box, "坚守（推至28波·固守+1）", 306, 54, 290, 74, () => ResolveFordChoice(EndlessFordEventChoice.StandFirm), true, 21).Rect.name = "渡口坚守";
            Button(box, "跳过（沿用27波）", 612, 54, 248, 74, () => ResolveFordChoice(EndlessFordEventChoice.None), false, 21).Rect.name = "渡口跳过";
        }

        private void HandleRc11Event(BattleEvent ev)
        {
            if (ev == null) return;
            if (ev.Kind == "rc11_danger_alert" || ev.Kind == "rc11_first_leak_prompt" || ev.Kind == "rc11_last_stand_prompt")
            {
                if (tacticPromptText != null)
                {
                    tacticPromptText.text = ev.CalloutText ?? ev.Text;
                    tacticPromptText.color = ev.Kind == "rc11_last_stand_prompt" ? UiFactory.Hex("FF9B82") : UiFactory.Hex("FFD37A");
                    tacticPromptText.enabled = true;
                    tacticPromptUntil = playTime + 4.5f;
                }
                return;
            }
            if (ev.Kind == "rc11_guard_block" || ev.Kind == "rc11_order_guard" || ev.Kind == "rc11_order_volley")
            {
                Announce(ev.CalloutText ?? ev.Text);
                if (ev.Kind == "rc11_order_volley" && !ReduceFlash && air != null)
                {
                    Vector2 dst = Spot(ev.Target);
                    for (int k = 0; k < 6; k++)
                    {
                        Vector2 at = dst + new Vector2(((k % 3) - 1) * 44f, ((k / 3) - 0.5f) * 32f);
                        SpawnV2SpriteFx("vfx_arrow_gold", null, at + new Vector2(140f, -260f), at, 88f, 24f, 0.22f,
                            new Color(1f, 0.90f, 0.56f, 0.90f), 1f, 1f, 0f, 0f, true, false, 0f, k * 0.035f);
                    }
                }
            }
        }

        // 第二段 UI 清晰度辅助：研习重抽机会成本、聚焦说明、觉醒取舍、军议数据回顾。
        private string BuildRc11RerollText(EndlessV2Economy v2, int funds)
        {
            if (v2.TotalFreeRefreshes > 0) return "免费重抽 (余 " + v2.TotalFreeRefreshes + " 次)";
            int cost = v2.NextRefreshCost;
            int rem = funds - cost;
            int price = v2.StudyPrice;
            if (rem >= price) return "重抽 " + cost + " · 抽后可研习";
            return "重抽 " + cost + " · 抽后差 " + (price - rem);
        }

        private string BuildRc11AwakenDecisionHint(int hero, int routeIndex)
        {
            // 第一批三将六路：一句话解释擅长与机会损失，并标出当前队友对应能力。
            bool hasClear = false, hasBoss = false;
            for (int i = 0; i < draft.Roster.Count; i++)
            {
                int mate = draft.Roster[i];
                if (mate == hero) continue;
                var sp = EndlessV2Defs.HeroSpecialty[mate];
                if (sp == V2HeroSpecialty.WaveClear) hasClear = true;
                if (sp == V2HeroSpecialty.BossKiller) hasBoss = true;
            }
            if (hero == 0)
                return routeIndex == 0
                    ? ("擅长清前排密集兵；遇敌将需队友补伤" + (hasBoss ? "（队内已有破将手）" : "（队内暂缺破将手）"))
                    : ("擅长单刀压制敌将；兵潮收尾交队友" + (hasClear ? "（队内已有清兵手）" : "（队内暂缺清兵手）"));
            if (hero == 5)
                return routeIndex == 0
                    ? ("穿透直列强敌；队尾散兵交给队友收" + (hasClear ? "（队内已有清兵手）" : "（队内暂缺清兵手）"))
                    : ("覆盖多名残兵；敌将破盾交队友处理" + (hasBoss ? "（队内已有破将手）" : "（队内暂缺破将手）"));
            if (hero == 2)
                return routeIndex == 0
                    ? ("沿路火带减速控场；爆发斩将靠后排" + (hasBoss ? "（队内已有破将手）" : "（队内暂缺破将手）"))
                    : ("聚火场爆发清场；分散快骑需控场补" + (hasClear ? "（队内已有清兵手）" : "（队内暂缺清兵手）"));
            return "";
        }

        private string BuildRc11CouncilSummary(int wave)
        {
            if (!HasOrdersUI) return "";
            if (wave == 18)
            {
                var awake = draft.Roster.FindAll(h => draft.Awaken[h] > 0);
                var teach = draft.Roster.FindAll(Session.Rc7CanTeach);
                return "当前已觉醒 " + awake.Count + " 人可深修　｜　合练可授 " + Math.Min(2, teach.Count) + " 人（空位补免费重抽）";
            }
            var recent = Session.GetRecentSixWaveSummary(wave);
            string baseText = string.Format("近六波实绩：举盾 {0} · 破盾 {1} · 受控命中 {2} · 漏兵 {3}",
                recent.ShieldsAppeared, recent.ShieldsBroken, recent.ControlledHits, recent.Leaks);
            if (wave >= 48 && Session.Rc7Tactic > 0)
                baseText += " · 当前战术触发 " + recent.TacticTriggers + " 次";
            return baseText + "　｜　下段预告：" + EndlessThemes.DefForWave(wave + 1).Name;
        }

        private static EndlessCheckpoint CloneCheckpoint(EndlessCheckpoint cp)
        {
            return cp == null ? null : JsonUtility.FromJson<EndlessCheckpoint>(JsonUtility.ToJson(cp));
        }

        // 修订 13 完整独立试玩入口：从第 1 波开局，隔离存储，绝不写正式存档与战绩，支持败局后重演个人首漏前快照。
        public void StartRev13FullTrial()
        {
            EnsureDrillRecords();
            if (persistentStorage == null) persistentStorage = storage;
            storage = new EndlessStorage((k, f) => f, (k, v) => { }, () => { });
            records = storage.LoadRecords();
            telemetry = new TelemetryTracker(NullTelemetrySink.Instance);
            rev13FullTrial = true;
            orderDrillMode = false;
            guijinTrial = true;
            diexiaTrial = false;
            awakeningTrial = false;
            activeDrillPresetId = "";
            activeDrillContract = EndlessContractKind.None;
            activePersonalSnapshot = null;
            StartNewRun(NewSeed());
            Announce("修订 13 整局试玩 · 不写入正式存档与战绩");
        }

        // 第三段：独立险局演练入口（固定起点 W26/W23，或个人败局首漏前快照；不写普通存档与战绩）。
        public void StartOrderDrill(string presetId, EndlessContractKind contract = EndlessContractKind.None)
        {
            EnsureDrillRecords();
            if (persistentStorage == null) persistentStorage = storage;
            var baseRecords = persistentStorage.LoadRecords();
            EndlessCheckpoint targetCp = null;
            string notice = "";
            bool isPersonalRequest = presetId == "personal_last" || (presetId != null && presetId.StartsWith("personal_"));
            if (isPersonalRequest)
            {
                EndlessCheckpoint snap = null;
                if (activePersonalSnapshot != null && presetId == activeDrillPresetId)
                    snap = CloneCheckpoint(activePersonalSnapshot);
                else if (trialLastDefeatSnapshot != null)
                    snap = CloneCheckpoint(trialLastDefeatSnapshot);
                else
                    snap = persistentStorage.LoadLastDefeatSnapshot();
                if (snap != null && snap.CombatRevision == EndlessDraft.V2CombatRevisionRc11 && snap.Wave >= 1 && snap.Wave < 29)
                {
                    targetCp = snap;
                    activePersonalSnapshot = CloneCheckpoint(snap);
                }
                else
                {
                    notice = "暂无可用的同版败局断点，已切换至叠峡第 26 波末险局演练。";
                    presetId = "diexia_w26";
                    activePersonalSnapshot = null;
                }
            }
            else
            {
                activePersonalSnapshot = null;
            }

            int startW = presetId == "diexia_w23" ? 23 : 26;
            bool builtInDrill = targetCp == null && (presetId == "diexia_w26" || presetId == "diexia_w23");
            if (targetCp == null)
                targetCp = BuildDeterministicDrillCheckpoint(1, startW, presetId);
            if (targetCp == null) { Announce("演练起点准备失败，已保留当前进度"); return; }

            int endW = Math.Max(29, targetCp.Wave + 3);
            if (targetCp.Wave >= 29) endW = targetCp.Wave + 3;
            string nextPresetId = activePersonalSnapshot != null
                ? string.Format("personal_v{0}_s{1}_w{2}", targetCp.CombatRevision, targetCp.Seed, targetCp.Wave)
                : presetId;
            EndlessContractKind safeContract = contract;
            if (safeContract == EndlessContractKind.BreakIronWall && targetCp.Wave >= 24) safeContract = EndlessContractKind.None;
            if (safeContract == EndlessContractKind.HoldFord && targetCp.Wave >= 27) safeContract = EndlessContractKind.None;

            // 先完成临时会话恢复与校验，成功后才提交全部界面与模式状态（失败不污染原会话）。
            var resumed = BattleSession.ContinueEndlessWithFactory(db, CloneLevel, targetCp, null);
            if (resumed == null && builtInDrill)
            {
                // 不同运行时的预制回放可能偏离原断点。只为内置演练重建同波起点，仍须通过完整回放校验。
                var local = BuildDeterministicDrillCheckpoint(1, startW);
                if (local != null)
                {
                    resumed = BattleSession.ContinueEndlessWithFactory(db, CloneLevel, local, null);
                    if (resumed != null)
                    {
                        targetCp = local;
                        Debug.Log("使用本机重建的内置演练断点 " + presetId);
                    }
                }
            }
            if (resumed == null)
            {
                Debug.LogWarning("StartOrderDrill replay failed: preset=" + presetId + " wave=" + targetCp.Wave + " rev=" + targetCp.CombatRevision + " rc7Len=" + (targetCp.Rc7State != null ? targetCp.Rc7State.Length : -1) + " ordLen=" + (targetCp.OrderState != null ? targetCp.OrderState.Length : -1));
                Announce("演练回放失败，已保留当前进度");
                return;
            }
            resumed.EnableOrderDrill(nextPresetId, targetCp.Wave, endW, safeContract);

            activeDrillPresetId = nextPresetId;
            activeDrillContract = safeContract;
            orderDrillMode = true;
            rev13FullTrial = false;
            guijinTrial = true;
            diexiaTrial = true;
            awakeningTrial = false;
            lastStandPromptPaused = false;
            fordEventPaused = false;
            var prevBest = drillRecords.GetPreset(activeDrillPresetId, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc11);
            drillHasBaseline = prevBest != null;
            drillBaselineClearedWave = prevBest != null ? prevBest.LastClearedWave : 0;
            drillBaselineW27Leaks = prevBest != null ? prevBest.LastW27Leaks : 0;

            Session = resumed;
            records = baseRecords;
            seed = targetCp.Seed;
            starting = false; finishedHandled = false; confirmNew = false; confirmRestart = false; confirmExit = false;
            selectedSeat = -1; v2SpeedStep = 0; savedSerial = resumed.CheckpointSerial;
            BuildPageShell();
            for (int i = 0; i < draft.Roster.Count; i++) SpawnHero(draft.Roster[i]);
            hud.gameObject.SetActive(true);
            RefreshHud();
            GameAudio.BeginBattle("huangjin");
            Show(0);
            if (!string.IsNullOrEmpty(notice)) Announce(notice);
            else Announce(presetId == "diexia_w23" ? "险局演练：第 24 波许褚 · 计策可用 1 次（先破铁壁）" : "险局演练：第 " + (targetCp.Wave + 1) + "–" + endW + " 波 · 计策可用 1 次");
        }

        private EndlessCheckpoint BuildDeterministicDrillCheckpoint(int seedVal, int targetWave, string presetId = null)
        {
            if (!string.IsNullOrEmpty(presetId))
            {
                TextAsset baked = Resources.Load<TextAsset>("Game/EndlessDrills/" + presetId);
                if (baked != null && !string.IsNullOrEmpty(baked.text))
                {
                    var bakedCp = JsonUtility.FromJson<EndlessCheckpoint>(baked.text);
                    if (bakedCp != null && bakedCp.CombatRevision == EndlessDraft.V2CombatRevisionRc11 && bakedCp.Wave == targetWave)
                        return bakedCp;
                }
            }
            string cacheKey = seedVal + ":" + targetWave + ":" + EndlessDraft.V2CombatRevisionRc11;
            string cachedJson;
            if (DrillCheckpointCache.TryGetValue(cacheKey, out cachedJson) && !string.IsNullOrEmpty(cachedJson))
                return JsonUtility.FromJson<EndlessCheckpoint>(cachedJson);

            var s = BattleSession.CreateDiexiaRc11(db, CloneLevel(), seedVal);
            s.Start();
            s.HireEndlessOpening(s.Endless.Opening[0]);
            for (int i = 0; i < 60000 && s.State == BattleState.Running; i++)
            {
                var d = s.Endless;
                if (d.Pending >= 0) s.EndlessAwaken(1);
                else if (s.Rc7DecisionWave > 0)
                {
                    var aw = d.Roster.FindAll(h => d.Awaken[h] > 0);
                    if (s.Rc7DecisionWave == 18) s.ChooseRc7Upgrade(1, aw.Count > 0 ? aw[0] : -1);
                    else if (s.Rc7DecisionWave == 42) s.ChooseRc7Upgrade(aw.Count > 0 ? 1 : 3, aw.Count > 0 ? aw[0] : -1);
                    else s.ChooseRc7Upgrade(1);
                }
                else if (s.Rc7PendingDeepStudy && d.Roster.Exists(h => d.Awaken[h] > 0))
                    s.ChooseRc7Upgrade(1, d.Roster.Find(h => d.Awaken[h] > 0));
                else if (s.Rc7TeachingCount > 0 && d.Roster.Exists(h => h != s.Rc7CaptainHero && s.Rc7CanTeach(h)))
                    s.ClaimRc7Teaching(d.Roster.Find(h => h != s.Rc7CaptainHero && s.Rc7CanTeach(h)));
                else if (d.Roster.Count < 5 && d.Opening.Count > 0 && d.Funds >= d.Price &&
                    (d.Roster.Count == 1 || d.V2.TotalBuys >= d.Roster.Count))
                    s.HireEndlessChoice(d.Opening[0], d.Roster.Count);
                else if (d.V2.OfferCount > 0 && d.Funds >= d.V2.StudyPrice)
                {
                    if (s.Rc7CaptainHero < 0) s.SetRc7Captain(d.Roster[0]);
                    int slot = Array.FindIndex(d.V2.Offers, x => x != null && x.IsBasicSkill);
                    s.BuyEndlessV2Offer(slot >= 0 ? slot : 0);
                }
                s.Tick(1f / 30f);
                s.DrainEvents();
                if (s.LastCheckpoint != null && s.LastCheckpoint.Wave == targetWave)
                {
                    string json = JsonUtility.ToJson(s.LastCheckpoint);
                    DrillCheckpointCache[cacheKey] = json;
                    return JsonUtility.FromJson<EndlessCheckpoint>(json);
                }
                if (s.LastCheckpoint != null && s.LastCheckpoint.Wave > targetWave) break;
            }
            // 未精准抵达目标波次则明确返回 null，严禁将更早断点伪装为固定起点。
            return null;
        }

        private void RecordDrillOutcome()
        {
            if (!orderDrillMode || Session == null) return;
            EnsureDrillRecords();
            int cleared = Session.LastCheckpoint != null ? Session.LastCheckpoint.Wave : Session.DrillStartWave;
            drillRecords.RecordPresetRun(activeDrillPresetId, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc11,
                cleared, Session.CastleHealth, Session.WaveLeaksHistory);
            var st = Session.GetContractStatus();
            if (st != null && st.Completed && st.Passed && !st.Unrated)
                drillRecords.RecordBadge(st.Kind == EndlessContractKind.BreakIronWall ? "iron_wall" : "hold_ford",
                    EndlessDraft.V2CombatRevisionRc11, cleared, st.Reason);
            persistentStorage.SaveDrillRecords(drillRecords);
        }

        private void DrawRc11ReportExtras(RectTransform sheet, bool lost)
        {
            if (!HasOrdersUI) return;
            string breach = Session.BuildBreachSummaryLine();
            string review = lost ? Session.BuildReviewSuggestion() : "";
            string orderLine = string.Format("计策统计：箭雨 {0} 次（击破 {1} / 破盾 {2} / 实伤 {3:N0}）· 固守 {4} 次（挡下 {5} 点）",
                Session.VolleyUses, Session.VolleyTotalKills, Session.VolleyTotalShieldBroken, Session.VolleyTotalDamage,
                Session.GuardUses, Session.GuardTotalBlocked);
            if (orderDrillMode && drillHasBaseline)
            {
                int curClear = Session.LastCheckpoint != null ? Session.LastCheckpoint.Wave : Session.DrillStartWave;
                bool bothEnteredW27 = Session.CurrentWave >= 27 && drillBaselineW27Leaks > 0;
                int w27Delta = bothEnteredW27 ? (drillBaselineW27Leaks - Session.WaveLeaksHistory[27]) : 0;
                orderLine += string.Format("　｜　上次守至 {0} 波，本次守至 {1} 波{2}",
                    drillBaselineClearedWave, curClear,
                    bothEnteredW27 && w27Delta > 0 ? ("，第 27 波少漏 " + w27Delta + " 人") : "");
            }
            var st = Session.GetContractStatus();
            if (st != null)
                orderLine += "　｜　战约「" + st.Name + "」：" + st.ProgressText;
            // 严格分层留白，避免与底部按钮（y=850..942）和历史最佳（y=986..1020）重叠。
            Type(popup, breach, 0, 814, 1920, 30, 20, gold).name = "战报突破摘要";
            Type(popup, orderLine, 0, 948, 1920, 32, 17, PaleJade).name = "战报计策对比";
            if (!string.IsNullOrEmpty(review))
                Type(popup, review, 0, 1026, 1920, 34, 18, UiFactory.Hex("FFD37A")).name = "战报复盘建议";
        }

        // 战报与帅帐增加「重演险局」按钮，不改正式重开确认逻辑。
        private void DrawOrderDrillLobbyKeys()
        {
            if (Session == null || confirmNew) return;
            EnsureDrillRecords();
            bool hasIron = drillRecords.HasBadge("iron_wall", EndlessDraft.V2CombatRevisionRc11);
            bool hasFord = drillRecords.HasBadge("hold_ford", EndlessDraft.V2CombatRevisionRc11);
            var drillKey = Button(popup, "重演险局", 650, 496, 360, 84, () => StartOrderDrill("diexia_w26", EndlessContractKind.HoldFord), true, 30);
            drillKey.Rect.name = "重演险局";
            var xuChuKey = Button(popup, "许褚铁壁", 1120, 496, 360, 84, () => StartOrderDrill("diexia_w23", EndlessContractKind.BreakIronWall), true, 30);
            xuChuKey.Rect.name = "许褚铁壁";
            Type(popup, "第 27–29 波　" + (hasFord ? "★" : "☆") + "守住渡口", 630, 586, 400, 44, 23, hasFord ? gold : PaleJade);
            Type(popup, "第 24 波　" + (hasIron ? "★" : "☆") + "先破铁壁", 1100, 586, 400, 44, 23, hasIron ? gold : PaleJade);
        }
    }
}

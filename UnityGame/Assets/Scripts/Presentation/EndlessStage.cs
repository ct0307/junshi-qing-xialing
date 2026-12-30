using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 无尽演武 V1.2 舞台：十五将、五席、自选招募、强化三选一、安全断点续守。
    public sealed partial class EndlessStage : IDisposable
    {
        // 新开局使用规则 8 的默认战斗修订，旧局使用断点指定的修订。
        public const int NewRunRules = EndlessDraft.V2RulesVersion;
        public bool IsV2 { get { return Session != null && Session.V2Rules; } }
        public bool IsEndlessV2 { get { return IsV2; } }
        private readonly int startRules;
        private readonly bool[] originalLook = new bool[EndlessRoster.MaxPool];
        private int detailHero;
        private float revealLeft, rankGlowUntil;
        private int glowHero = -1;
        private readonly bool[] pendingSkills = new bool[EndlessRoster.StandardCount];
        private bool maxAnnounced;
        private readonly UiFactory ui;
        private readonly GameDatabase db;
        private readonly RectTransform root;
        private EndlessStorage storage;
        private TelemetryTracker telemetry;
        private int telemetryManualFocusCount, telemetryLastClearedWave;
        private bool telemetryResumed;
        private readonly Action onExit;
        private RectTransform page, board, view, stable, popup, field, army, troopLayer, heroLayer, air, hud;
        private BattleBossBanner bossBanner;
        private UiVignetteFlash vignette;
        private Text purse, report, guidance, hireLabel, speedLabel, trainLabel, combo;
        private Image reportWash, guidanceWash;
        private UiButton hireButton, trainButton, speedButton;
        private readonly Text[] badges = new Text[5];
        private readonly Button[] seatButtons = new Button[5];
        private readonly Color silk = UiFactory.Hex("FFF0CB"), gold = UiFactory.Hex("F1C775");
        private static readonly Color[] Tone = { UiFactory.Hex("164A3D"), UiFactory.Hex("254458"), UiFactory.Hex("663028"), UiFactory.Hex("4A3B24"), UiFactory.Hex("1F3B4D") };
        private EndlessRecords records;
        private int speed = 1, mode, seed, runId, savedSerial = -1, selectedSeat = -1;
        private bool starting = true, finishedHandled, confirmNew, confirmRestart, confirmExit, appSuspended;
        private string resumeError;
        private float recoveryNoticeUntil;
        private static int NewSeed() { return BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0) & int.MaxValue; }
        private bool focusHeld;
        private int touchFinger = -1;
        private EndlessDraft draft { get { return Session != null ? Session.Endless : null; } }
        public BattleSession Session { get; private set; }
        public bool InLobby { get { return mode == 6; } }
        public bool HasCheckpointPrompt { get { return confirmNew || confirmRestart; } }
        public int Mode { get { return mode; } }
        public int SelectedSeat { get { return selectedSeat; } }
        public int InputFrames { get; private set; }
        public int TickCalls { get; private set; }
        public bool FeedbackEnabled = true;

        public EndlessStage(UiFactory ui, RectTransform root, GameDatabase db, EndlessStorage storage = null, Action onExit = null, bool autoStart = false, int seed = 0, int startRules = NewRunRules)
        {
            this.startRules = startRules;
            this.ui = ui; this.root = root; this.db = db; this.storage = storage ?? EndlessStorage.PlayerPrefsStore(); this.onExit = onExit;
            this.telemetry = new TelemetryTracker(Application.isPlaying ? (ITelemetrySink)FileTelemetrySink.Shared : NullTelemetrySink.Instance);
            this.seed = seed != 0 ? seed : NewSeed();
            InitInk();
            records = this.storage.LoadRecords();
            if (autoStart) { StartNewRun(this.seed); return; }
            Session = NewSession();
            BuildPageShell();
            hud.gameObject.SetActive(false);
            Show(6);
        }
        private LevelDefinition CloneLevel() { return JsonUtility.FromJson<LevelDefinition>(JsonUtility.ToJson(db.FindLevel("huangjin"))); }
        private BattleSession NewSession()
        {
            var level = CloneLevel();
            if (rev13FullTrial) return BattleSession.CreateDiexiaRc11(db, level, seed);
            if (diexiaTrial) return BattleSession.CreateDiexiaTrial(db, level, seed);
            if (!guijinTrial && startRules == EndlessDraft.V2RulesVersion)
                return BattleSession.CreateDiexia(db, level, seed);
            return BattleSession.CreateEndless(db, level, seed, 15, startRules);
        }
        private static void Remove(RectTransform rt)
        {
            if (!rt) return;
            rt.gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(rt.gameObject); else UnityEngine.Object.DestroyImmediate(rt.gameObject);
        }
        private Text Type(Transform rt, string value, float x, float y, float w, float h, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        { return ui.Label(rt, value, x, y, w, h, size, color, align); }
        private UiButton Button(Transform par, string label, float x, float y, float w, float h, Action act, bool red = false, int size = 30)
        {
            var b = ui.Button(par, label, x, y, w, h, act, Color.clear, size);
            Image face = UiSkin.ApplyButtonSkin(ui, b, red ? UiSkin.BtnJade9Slice : UiSkin.BtnInk9Slice, 1.45f);
            if (face != null) b.Button.targetGraphic = face;
            if (Application.isPlaying && !ReduceFlash && !string.IsNullOrEmpty(label)) b.Rect.gameObject.AddComponent<UiButtonJuice>();
            b.Label.color = silk;
            if (size >= 26) BattleTypography.Display(b.Label, size);
            return b;
        }
        private void BuildPageShell()
        {
            Array.Clear(originalLook, 0, originalLook.Length);
            revealLeft = 0; maxAnnounced = false; glowHero = -1;
            Array.Clear(pendingSkills, 0, pendingSkills.Length);
            ResetEffects();
            Remove(page);
            rc7Readouts = null;
            rc7AlertUntil = rc7LinksUntil = rc8CastleUntil = 0;
            rc8Pointer = -1;
            rc7LastLink = null;
            rc7ConfirmCaptain = rc7DecisionPick = rc7PracticeFirst = -1;
            page = ui.Rect(root, "无尽演武", 0, 0, 1920, 1080);
            var bg = ui.Box(page, "墨底", -1920, -1080, 5760, 3240, UiFactory.Hex("101F1E"), false);
            StageBleed.Attach(bg, true);
            board = ui.Rect(page, IsGuijin ? "归津夜战" : "黄巾古道", 0, 0, 1920, 1080);
            // 镜头位移只作用于独立视觉层；board 保持稳定，触摸换算不再漂移。
            view = ui.Rect(board, "战场视觉", 0, 0, 1920, 1080);
            string mapPath = Session.IsDiexia ? "Game/Guijin/Diexia" : IsGuijin ? "Game/Guijin/Night" : db.FindLevel("huangjin").MapResource;
            // 只延伸画幅外的山水。逻辑地图、阵位和触摸坐标仍为 1920 × 1080。
            var ground = ui.LoadSprite(mapPath);
            if (ground != null)
            {
                for (int edge = 0; edge < 2; edge++)
                {
                    var band = ui.Rect(view, edge == 0 ? "演武上沿延伸" : "演武下沿延伸",
                        0, edge == 0 ? -300 : 1080, 1920, 300).gameObject.AddComponent<RawImage>();
                    band.texture = ground.texture;
                    band.uvRect = new Rect(0, edge == 0 ? 1 : 300f / 1080, 1, -300f / 1080);
                    band.color = new Color(.35f, .42f, .40f);
                    band.raycastTarget = false;
                }
            }
            var map = ui.Picture(view, mapPath, Session.IsDiexia ? -240 : 0, 0, Session.IsDiexia ? 2400 : 1920, 1080);
            map.preserveAspect = false;
            map.color = IsGuijin ? Color.white : new Color(.80f, .81f, .78f);
            var wideSprite = ui.LoadSprite(mapPath + "_wide");
            if (wideSprite != null)
            {
                var sideFrame = ui.Rect(view, "无尽边翼占位", 0, 0, 0, 0).gameObject;
                sideFrame.SetActive(false);
                BattleWideStage.Create(ui, view, wideSprite.texture, 0f, 1080f, sideFrame);
                var wings = view.Find("沙盘两侧展开");
                if (wings != null)
                    foreach (var wingImg in wings.GetComponentsInChildren<RawImage>(true))
                    {
                        wingImg.color = map.color;
                        wingImg.rectTransform.sizeDelta = new Vector2(wingImg.rectTransform.sizeDelta.x, 1080f);
                        bool isLeftWing = wingImg.gameObject.name.Contains("左翼");
                        bool isRightWing = wingImg.gameObject.name.Contains("右翼");
                        if (isLeftWing || isRightWing)
                        {
                            var feather = wingImg.gameObject.GetComponent<UiEdgeFeather>() ?? wingImg.gameObject.AddComponent<UiEdgeFeather>();
                            feather.FeatherRight = isLeftWing;
                            feather.FeatherWidth = 32f;
                        }
                    }
            }
            field = ui.Rect(view, "地面", 0, 0, 1920, 1080);
            if (IsGuijin) BuildGuijinField(ground);
            army = ui.Rect(view, "兵将", 0, 0, 1920, 1080);
            troopLayer = ui.Rect(army, "敌军层", 0, 0, 1920, 1080);
            heroLayer = ui.Rect(army, "武将层", 0, 0, 1920, 1080);
            frontTroops = IsV2 ? ui.Rect(army, "阵前兵线", 0, 0, 1920, 1080) : null;
            air = ui.Rect(view, "锋芒", 0, 0, 1920, 1080);
            stable = ui.Rect(board, "稳定图层", 0, 0, 1920, 1080);
            BuildReadouts();
            hud = ui.Rect(page, "战场指挥", 0, 0, 1920, 1080);
            BuildControls(hud);
            bossBanner = BattleBossBanner.Attach(ui, page);
            vignette = UiVignetteFlash.Attach(ui, page);
        }
        private void BuildControls(RectTransform page)
        {
            if (IsGuijin) BuildGuijinHud(page); else BuildInkHud(page);
            guidanceWash = reportWash = null;
            if (IsGuijin)
            {
                guidanceWash = GuijinTheme.Plate(ui, page, "军功提示衬墨", 5, 891, 1, 44, GuijinTheme.Finish.Wash);
                reportWash = GuijinTheme.Plate(ui, page, "出阵消息衬墨", 0, 835, 1, 60, GuijinTheme.Finish.Wash);
                reportWash.enabled = guidanceWash.enabled = false;
            }
            guidance = IsGuijin
                ? Type(page, "", 38, 893, 920, 40, 25, UiFactory.Hex("F7DFAC"), TextAnchor.MiddleLeft)
                : Type(page, "", 28, 896, 1850, 45, 22, UiFactory.Hex("F7DFAC"), TextAnchor.MiddleLeft);
            InkShadow(guidance);
            report = Type(page, "", 300, IsGuijin ? 836 : 846, 1320, 58, 34, silk);
            report.gameObject.AddComponent<Shadow>().effectColor = new Color(.06f, .04f, .01f, .95f);
            report.raycastTarget = false;
            combo = Type(page, "", 24, 760, 560, 68, 42, Color.white, TextAnchor.MiddleLeft);
            combo.raycastTarget = false;
            BattleTypography.HeroTitle(combo, 42, true);
            UiTextGradient.ApplyGold(combo, true);
            RefreshHud();
        }

        private void SelectSeat(int seat)
        {
            if (draft == null || seat < 0 || seat >= EndlessRoster.MaxSeats) return;
            int h = draft.V13Rules ? draft.HeroAtSeat(seat) : (seat < draft.Roster.Count ? draft.Roster[seat] : -1);
            if (h < 0) return;
            if (IsV2)
            {
                ToggleV2FocusSeat(seat);
                return;
            }
            if (Session.AutoEndless)
            {
                if (mode == 0) { detailHero = h; Show(8); }
                return;
            }
            selectedSeat = selectedSeat == seat ? -1 : seat;
            Announce(selectedSeat < 0 ? "恢复全队集火" : "已选 " + EndlessRoster.Get(h).Name + "　按住战场令其集火");
            RefreshHud();
        }
        private void RefreshHud()
        {
            var d = draft;
            if (d == null || waveText == null) return;
            if (vignette != null && Application.isPlaying)
            {
                int maxHp = Mathf.Max(1, Session.EffectiveCastleMaxHealth);
                vignette.SetLowHealth(Session.CastleHealth > 0 && (float)Session.CastleHealth / maxHp <= 0.30f);
            }
            string priorHint = guidance.text;
            UpdateInkHud(d);
            bool canHire = d.Roster.Count > 0 && d.Roster.Count < V2MaxSeats && d.Guests.Count > 0;
            bool hireAfford = canHire && d.Pending < 0 && d.Funds >= d.Price;
            hireButton.Rect.gameObject.SetActive(canHire);
            if (canHire) { hireLabel.text = "召集  " + d.Price; hireButton.Button.interactable = hireAfford; }
            bool hasCard = IsV2 ? (d.Pending < 0 && d.Roster.Count > 0) : (d.Pending < 0 && d.Offers.Exists(d.IsLegal));
            bool trainAfford = hasCard && d.Funds >= d.StudyPrice;
            bool allMax = !IsV2 && d.Roster.Count == EndlessRoster.MaxSeats;
            foreach (int h in d.Roster) if (!IsV2 && d.HeroTotal(h) < d.RankLimit) allMax = false;
            hireLabel.color = hireAfford ? silk : Mist;
            if (Session.V13Rules && allMax && Session.EndlessChallenge != null)
            {
                // 满阶时在原研习位置展示只读挑战进度，并改名避免与旧满阶“无活跃强化按钮”断言冲突。
                trainButton.Rect.name = "挑战进度";
                trainButton.Rect.gameObject.SetActive(true);
                trainButton.Button.interactable = false;
                trainLabel.resizeTextForBestFit = true;
                trainLabel.resizeTextMinSize = 15;
                trainLabel.resizeTextMaxSize = 21;
                trainLabel.text = Session.EndlessChallenge.ActiveBarText(Math.Max(1, Session.CurrentWave));
                trainLabel.color = PaleJade;
            }
            else
            {
                trainButton.Rect.name = "强化";
                trainLabel.resizeTextForBestFit = false;
                trainLabel.fontSize = 29;
                trainLabel.text = "研习  " + d.StudyPrice;
                trainButton.Button.interactable = trainAfford;
                trainLabel.color = trainAfford ? gold : Mist;
                trainButton.Rect.gameObject.SetActive(hasCard);
            }
            if (IsGuijin)
            {
                RefreshGuijin(hireAfford);
                guidance.text = GuijinFundsHint(canHire, hasCard);
            }
            else
            {
                if (canHire) hireButton.Rect.anchoredPosition = new Vector2(hasCard ? 1162 : 1411, -954);
                string hint = Session.AutoEndless ? "" : "按住战场集火，松开自动攻击";
                if (allMax)
                {
                    hint = "";
                    if (!maxAnnounced && mode == 0)
                    {
                        maxAnnounced = true;
                        Announce("五将已满阶，继续自动守城");
                    }
                }
                else if (Session.V13Rules && mode == 0)
                {
                    int cw = Math.Max(1, Session.CurrentWave);
                    var td = EndlessThemes.DefForWave(cw);
                    hint = "当前：" + td.Name + " · " + td.GoalTitle;
                }
                else if (hasCard && !trainAfford && !hireAfford) hint = "研习还需 " + (d.StudyPrice - d.Funds) + " 军功";
                else if (!hasCard && d.Pending < 0 && canHire) hint = "当前武将已学满，可招募新将";
                else if (!ui.TouchHints)
                {
                    if (trainAfford) hint = "E 研习　　 " + hint;
                    if (hireAfford) hint = "Q 召集　　 " + hint;
                }
                guidance.text = hint + (Session.AutoEndless && playTime < 20 ? "　长按武将或将印查看武技，松开收起" : "");
                if (IsV2 && playTime < 20) guidance.text += "　点敌将或支援兵集火 3 秒";
            }
            if (playTime < recoveryNoticeUntil) guidance.text = "已从同局上一份安全断点继续守关，第 " + recoveryWave + " 波已清除。";
            if (priorHint != guidance.text) GuijinTheme.FitWash(guidanceWash, guidance);
        }
        private void StartNewRun(int newSeed)
        {
            resumeError = null;
            recoveryNoticeUntil = 0;
            seed = guijinTrial ? GuijinSeed : newSeed; focusHeld = false; touchFinger = -1; finishedHandled = false; confirmNew = false; confirmRestart = false; confirmExit = false; selectedSeat = -1; savedSerial = -1; speed = 1;
            telemetryManualFocusCount = 0; telemetryLastClearedWave = 0; telemetryResumed = false;
            captainHintSeen = false;
            maxAnnounced = false;
            lastBriefWaveShown = 0; lastSegmentStartAnnounced = 0; challengeBriefUntil = 0; challengeBriefText = null;
            synergyLineUntil = 0; synergyGlowA = -1; synergyGlowB = -1; synergyLineText = null;
            if (synergyLinkImg != null) synergyLinkImg.gameObject.SetActive(false);
            if (synergyBannerTxt != null) synergyBannerTxt.gameObject.SetActive(false);
            Remove(popup); popup = null;
            Session = NewSession();
            telemetry.RecordSessionStart("endless", Session.Endless.ConfigVersion ?? "", Session.Endless.RulesVersion, Session.Endless.CombatRevision, seed, EndlessStorage.RunId(seed));
            BuildPageShell();
            Session.SetPaused(false);
            hud.gameObject.SetActive(true);
            if (awakeningTrial)
            {
                // 只替换独立试玩候选，正式守关的招募随机序列保持原样。
                draft.Opening.Clear();
                draft.Opening.AddRange(TrialGroups[0]);
            }
            else if (guijinTrial && !rev13FullTrial && PrepareGuijin()) return;
            starting = true; speed = 1; v2SpeedStep = 0; if (speedLabel != null) speedLabel.text = IsGuijin ? "1×" : "同步 1×";
            GameAudio.ShowMenu();
            Show(1);
        }
        private int recoveryWave;
        private BattleSession Replay(EndlessCheckpoint cp, EndlessCheckpoint previous = null)
        {
            if (cp == null || cp.Ended) return null;
            try
            {
                var result = BattleSession.ContinueEndlessWithFactory(db, CloneLevel, cp, previous);
                if (result != null && result.EndlessCombatRevisionAmbiguous)
                    Debug.LogWarning("无尽旧档两版均匹配，上一槽无法区分，按 RC3 续守。清波 " + cp.Wave);
                return result;
            }
            catch (Exception ex) { Debug.LogWarning("无尽断点回放失败 " + ex.GetType().Name); return null; }
        }
        private void ResumeRun()
        {
            if (!InLobby || confirmNew || trialsOpen) return;
            string status;
            EndlessCheckpoint previous;
            var cp = storage.LoadCheckpoint(out status, out previous);
            var resumed = Replay(cp, previous);
            if (resumed == null && previous != null)
            {
                cp = previous;
                resumed = Replay(cp);
                if (resumed != null) storage.MarkLatestSlotUnplayable();
                status = "fallback";
            }
            if (resumed == null)
            {
                resumeError = status == "unsupported" ? "存档版本不受支持，已保留原档。请使用对应版本续守。" :
                    "续守失败，未找到可恢复的断点。原存档已保留，可重试或新开一局。";
                GameAudio.Reject();
                Show(6);
                return;
            }
            resumeError = null;
            Session = resumed; seed = cp.Seed; focusHeld = false; touchFinger = -1; confirmNew = false; confirmRestart = false; confirmExit = false; selectedSeat = -1;
            savedSerial = cp.Serial > 0 ? cp.Serial : 0;
            finishedHandled = false;
            telemetryManualFocusCount = 0;
            telemetryLastClearedWave = cp.Wave;
            telemetryResumed = true;
            bool alreadyAwakened = draft.Roster.Exists(h => draft.Awaken[h] > 0);
            telemetry.RecordSessionResume("endless", draft.ConfigVersion ?? "", draft.RulesVersion, draft.CombatRevision, cp.Seed, EndlessStorage.RunId(cp.Seed), cp.Wave, alreadyAwakened);
            Remove(popup); popup = null;
            BuildPageShell();
            for (int i = 0; i < draft.Roster.Count; i++) SpawnHero(draft.Roster[i]);
            hud.gameObject.SetActive(true);
            recoveryNoticeUntil = status == "fallback" ? playTime + 6 : 0;
            recoveryWave = cp.Wave;
            starting = false; speed = 1; if (speedLabel != null) speedLabel.text = IsGuijin ? "1×" : "同步 1×";
            RefreshHud();
            GameAudio.BeginBattle("huangjin"); GameAudio.SyncBattle(Session);
            if (draft.Pending >= 0) Show(3); else Show(0);
        }
        private void RequestNewRun()
        {
            EndlessCheckpoint existing = null; string status;
            existing = storage.LoadCheckpoint(out status);
            if ((existing != null && !existing.Ended) || status == "corrupt")
            {
                confirmNew = true; Show(6); return;
            }
            BeginNewWithoutConfirm();
        }
        private void BeginNewWithoutConfirm()
        {
            storage.ClearCheckpoint();
            StartNewRun(seed);
        }
        private void Exit()
        {
            if (Session != null) Session.ClearEndlessFocus(false);
            if (persistentStorage != null) storage = persistentStorage;
            rev13FullTrial = false;
            orderDrillMode = false;
            lastStandPromptPaused = false;
            fordEventPaused = false;
            GameAudio.ShowMenu();
            if (onExit != null) onExit();
        }
        public void Back()
        {
            if (orderMenuOpen) { CloseOrderMenu(false); return; }
            if (mode == Rc7CaptainMode || mode == Rc7TeachingMode) { Show(2); return; }
            if (mode == Rc7DecisionMode)
            {
                if (Session.Rc7DecisionWave == 0) { rc7DecisionPick = -1; Show(2); }
                else if (rc7DecisionPick >= 0) ResetRc7Decision();
                return;
            }
            if (mode == 6)
            {
                if (confirmNew || trialsOpen) { confirmNew = trialsOpen = false; Show(6); }
                else Exit();
                return;
            }
            if (starting && mode == 1) { Exit(); return; }
            if (mode == 0) { Show(4); return; }
            if (mode == 10) { Show(1); return; }
            if (mode == 8 || mode == 9) { Show(0); return; }
            if (mode == 1 || mode == 2) { Show(0); return; }
            if (mode == 4)
            {
                if (confirmRestart || confirmExit) { confirmRestart = false; confirmExit = false; Show(4); } else Show(0);
                return;
            }
            if (mode == 5) { if (Session.State == BattleState.Defeat || (orderDrillMode && Session.DrillCompleted)) Exit(); else Show(0); return; }
        }
        public void SetAppSuspended(bool suspended)
        {
            appSuspended = suspended;
            if (suspended) { if (orderMenuOpen) CloseOrderMenu(false); Suspend(); }
        }
        public void Suspend()
        {
            if (mode == 0) Show(4);
            else if (mode == 9) { revealLeft = 0; Show(4); }
        }
        private void Show(int which) { Show(which, false); }
        private void Show(int which, bool preserveFocus)
        {
            if (Session == null) return;
            if (which == 0 && orderDrillMode && Session.DrillCompleted) which = 5;
            if (which == 0 && IsV2)
            {
                if (draft.Pending >= 0) which = 3;
                else if (Session.Rc7DecisionWave > 0) which = Rc7DecisionMode;
            }
            if (which != 4) { confirmRestart = false; confirmExit = false; }
            if (which != 6) { confirmNew = false; trialsOpen = false; }
            if (which != 0)
            {
                if (orderMenuOpen) CloseOrderMenu(false);
                rc8Pointer = -1;
                EndInspect();
                ClearDamageLabels();
                HideSynergyVisual();
                if (!preserveFocus)
                {
                    Session.ClearEndlessFocus(false);
                    focusHeld = false; touchFinger = -1; selectedSeat = -1;
                }
                ResetTransient();
            }
            if (which == 0 && !ReduceFlash && (mode == 4 || mode == 5)) UiMotion.Dismiss(popup);
            else Remove(popup);
            popup = null;
            mode = which;
            hud.gameObject.SetActive(which == 0);
            if (which == 6) { Session.SetPaused(true); }
            else
            {
                Session.SetPaused(which != 0);
                GameAudio.SetBattlePaused(which != 0 && !starting);
            }
            RefreshHud();
            if (which == 0) return;
            popup = ui.Rect(page, "军帐", 0, 0, 1920, 1080);
            bool useLobbyBackdrop = which == 6 || (which == 1 && starting);
            Sprite lobbyBgSprite = IsGuijin ? ui.LoadSprite(GuijinTheme.Pavilion)
                : useLobbyBackdrop ? ui.LoadSprite(UiSkin.EndlessLobbyBg) : null;
            if (lobbyBgSprite != null)
            {
                Image lobbyBg = ui.Box(popup, "演武点将台全景", 0, 0, 1920, 1080, Color.white, false);
                lobbyBg.sprite = lobbyBgSprite;
                lobbyBg.preserveAspect = false;
                lobbyBg.raycastTarget = false;
                StageBleed.Attach(lobbyBg, true);
            }
            float shade = IsGuijin ? (which == 6 ? .12f : .28f) : which == 10 ? .26f : lobbyBgSprite != null ? .36f : (which == 5 ? .56f : which == 6 ? .88f : starting ? .84f : .78f);
            var shadeBox = ui.Box(popup, "遮罩", 0, 0, 1920, 1080, IsGuijin ? new Color(.02f,.055f,.12f,shade) : new Color(.021f, .065f, .061f, shade), false);
            shadeBox.raycastTarget = true;
            StageBleed.Attach(shadeBox, true);
            if (!ReduceFlash && (which == 4 || which == 5 || which == 6)) UiPanelReveal.Attach(popup.gameObject, 1f, .16f);
            if (which == 6) { LobbyPanel(); return; }
            if (which == 10) { RecruitPreviewPanel(); return; }
            if (which == 4) { PausePanel(); return; }
            if (which == 5) { ReportPanel(); return; }
            if (which == 3) { AwakenPanel(); return; }
            if (which == Rc7CaptainMode) { Rc7CaptainPanel(); return; }
            if (which == Rc7DecisionMode) { Rc7DecisionPanel(); return; }
            if (which == Rc7TeachingMode) { Rc7TeachingPanel(); return; }
            if (which == 8 || which == 9) { HeroPanel(which == 9); return; }
            if (which == 1 && Session.AutoEndless) { ChoicePanel(); return; }
            if (which == 1 && starting && draft.Roster.Count == 0) { OpeningPanel(); return; }
            if (which == 1) { RecruitPanel(); return; }
            if (IsV2) { V2UpgradePanel(); return; }
            UpgradePanel();
        }
        private void CardBase(UiButton card, int hero, int awaken, bool lit, bool portrait = false, float window = .5f)
        {
            float w = card.Rect.sizeDelta.x;
            var frame = card.Background; frame.sprite = ui.LoadSprite(UiSkin.FrameDark9Slice);
            frame.type = Image.Type.Sliced; frame.pixelsPerUnitMultiplier = 2.25f; frame.color = lit ? new Color(1f, .92f, .72f) : Color.white;
            if (IsGuijin) GuijinTheme.LinePanel(ui, frame, GuijinTheme.Ink);
            if (IsGuijin && portrait)
            {
                GuijinTheme.LakeWindow(ui, card.Rect, 23, 36, w - 46, 229, window);
                GuijinTheme.Light(ui, card.Rect, "台上灯影", w * .5f - 155, 42, 310, 225, new Color(1, .78f, .43f, .38f));
                UiSkin.DrawRectBorder(ui, card.Rect, "临水金框", 23, 36, w - 46, 229, 1.5f, Bronze);
                Portrait(card.Rect, hero, awaken, w * .5f - 99, 56, 198, true);
                return;
            }
            var backdrop = ui.Picture(card.Rect, IsGuijin ? "Game/Guijin/Lakeside" : "Game/UiSkin/cover_mountain_wash", 46, 46, w - 92, 220);
            backdrop.preserveAspect = false; backdrop.color = IsGuijin ? Color.white : Tone[hero % Tone.Length];
            if (IsGuijin)
            {
                UiSkin.DrawRectBorder(ui, card.Rect, "临水金框", 46, 46, w-92, 220, 1.5f, Bronze);
                ui.Circle(card.Rect, "台影", w / 2 - 76, 238, 152, 23, new Color(.01f,.04f,.08f,.7f));
            }
            // 插图区中心 (w/2, 156)；RawImage 沿用父卡左上锚点、中心轴心，必须按卡宽定中心，
            // 否则图集格会落在卡左沿并跨入相邻卡。图集格为 3:2，宽高按此比例，不拉变形。
            if (Session.AutoEndless && (portrait || awaken > 0))
            {
                if (IsGuijin) Portrait(card.Rect, hero, awaken, w * .5f - 100, 57, 200);
                else Portrait(card.Rect, hero, awaken, w * .5f - 115, 40, 230);
                return;
            }
            float centerY = 46f + 220f * .5f;
            float artW = Mathf.Min(w - 92f, 220f * 1.5f), artH = artW / 1.5f;
            var art = NewInk(card.Rect, hero);
            art.uvRect = HeroCellForCard(hero, awaken);
            art.rectTransform.anchoredPosition = new Vector2(w * .5f, -centerY);
            art.rectTransform.sizeDelta = new Vector2(artW, artH);
            art.color = Color.white;
            // 光晕与图案同心；光晕素材为方形，preserveAspect 后仍取同一圆心。
            ui.Picture(card.Rect, UiSkin.HeroAuraGlow, w * .5f - artW * .5f, centerY - artH * .5f, artW, artH);
        }
        private void OpeningPanel()
        {
            Text openTitle = Type(popup, "无 尽 演 武", 0, 56, 1920, 96, 64, silk);
            BattleTypography.HeroTitle(openTitle, 64, false);
            Type(popup, "十五名将 · 五席守城　　开局三选一，主将 100 军功，余下 100 可召集或研习", 0, 154, 1920, 54, 28, gold);
            for (int j = 0; j < draft.Opening.Count && j < 3; j++)
            {
                int h = draft.Opening[j]; var def = EndlessRoster.Get(h);
                float x = 196 + j * 520;
                var card = ui.Button(popup, "", x, 232, 488, 602, () => PickOpening(h), Color.clear);
                card.Rect.name = "招募_" + h;
                if (!ReduceFlash) UiCardHover.Attach(card.Rect.gameObject);
                CardBase(card, h, 0, true);
                // 说明各留两行，避开两侧花纹与卡底内框。
                BattleTypography.Display(Type(card.Rect, def.Name + "　" + def.Role, 24, 270, 440, 52, 36, silk), 36);
                Type(card.Rect, def.Intro, 26, 322, 436, 40, 23, UiFactory.Hex("E2DBBF"));
                Type(card.Rect, "觉醒一　" + def.Ultimates[0] + "：" + def.Legends[0], 50, 362, 388, 72, 21, gold, TextAnchor.MiddleLeft);
                Type(card.Rect, "觉醒二　" + def.Ultimates[1] + "：" + def.Legends[1], 50, 434, 388, 72, 21, gold, TextAnchor.MiddleLeft);
                Type(card.Rect, "择为主将　100 军功", 24, 510, 440, 36, 25, silk);
            }
            Button(popup, "返回帅帐", 804, 892, 312, 104, Exit, false, 30).Rect.name = "返回帅帐";
        }
        private void PickOpening(int h)
        {
            if (!Session.HireEndlessOpening(h)) { GameAudio.Reject(); return; }
            SpawnHero(h); starting = false; Session.Start(); GameAudio.BeginBattle("huangjin");
            if (awakeningTrial && Session.PrepareAwakeningPractice(h))
            {
                Show(3);
                return;
            }
            Show(0);
            Announce(EndlessRoster.Get(h).Name + (IsV2
                ? " 出阵  ·  习得" + EndlessV2Defs.BasicSkills[h][0].Name
                : " 出阵　军功余 " + draft.Funds));
            GameAudio.PlayHeroVoicePreview(EndlessRoster.Get(h).Id);
        }
        private string EndlessFactionId(int h)
        {
            string id = EndlessRoster.Get(h).Id;
            if (db != null)
            {
                HeroDefinition hd = db.FindHero(id);
                if (hd != null && !string.IsNullOrEmpty(hd.Faction)) return hd.Faction;
            }
            if (id == "guan_yu" || id == "zhao_yun" || id == "zhang_fei" || id == "ma_chao" || id == "huang_zhong") return "shu";
            if (id == "zhang_liao" || id == "dian_wei" || id == "xiahou_dun" || id == "sima_yi" || id == "guo_jia") return "wei";
            if (id == "zhou_yu" || id == "sun_ce" || id == "lu_xun" || id == "gan_ning" || id == "sun_shangxiang") return "wu";
            return "qun";
        }

        private static Color FactionAccentColor(string faction)
        {
            if (faction == "shu") return UiFactory.Hex("2F9E6E");
            if (faction == "wei") return UiFactory.Hex("4B86C5");
            if (faction == "wu") return UiFactory.Hex("C84B31");
            return UiFactory.Hex("B8933C");
        }

        private static string FactionGlyph(string faction)
        {
            if (faction == "shu") return "蜀";
            if (faction == "wei") return "魏";
            if (faction == "wu") return "吴";
            return "群";
        }

        private void RecruitPanel()
        {
            var d = draft;
            InkHeading("召 集 名 将", 48);
            bool can = d.Roster.Count > 0 && d.Roster.Count < 5 && d.Guests.Count > 0;
            Type(popup, can ? "从余下未上阵武将中等概率召集一人　　下次费用 " + d.Price + " 军功　　当前军功 " + d.Funds
                : (d.Roster.Count >= 5 ? "五席已满" : "已无可召集武将"), 0, 152, 1920, 54, 28, gold);
            if (can)
            {
                var pool = new List<int>(d.Guests); pool.Sort();
                for (int i = 0; i < pool.Count && i < 15; i++)
                {
                    int heroIdx = pool[i];
                    var def = EndlessRoster.Get(heroIdx);
                    string faction = EndlessFactionId(heroIdx);
                    Color fColor = FactionAccentColor(faction);
                    float x = 160 + (i % 5) * 324, y = 248 + (i / 5) * 166;
                    var plate = ui.Button(popup, "", x, y, 304, 144, null, Color.clear);
                    UiSkin.ApplyButtonSkin(ui, plate, UiSkin.BtnJade9Slice, 1.3f);
                    plate.Button.interactable = false;
                    // 阵营色竖饰条与小型徽字块
                    ui.Box(plate.Rect, "阵营竖条", 10, 18, 5, 108, fColor, false);
                    Image fBadge = ui.Box(plate.Rect, "阵营徽底", 22, 26, 26, 26, new Color(fColor.r, fColor.g, fColor.b, .88f), false);
                    UiSkin.DrawRectBorder(ui, fBadge.rectTransform, "阵营徽边", 0, 0, 26, 26, 1f, new Color(gold.r, gold.g, gold.b, .55f));
                    Type(fBadge.transform, FactionGlyph(faction), 0, 0, 26, 26, 16, silk, TextAnchor.MiddleCenter);
                    var art = NewInk(plate.Rect, heroIdx); art.uvRect = HeroCellForCard(heroIdx, 0);
                    // 名牌宽 304：图案落在自身牌右侧，不落在左上锚点外的邻牌。
                    art.rectTransform.anchoredPosition = new Vector2(304 - 72, -72); art.rectTransform.sizeDelta = new Vector2(140, 130);
                    Type(plate.Rect, def.Name, 54, 18, 178, 48, 30, silk, TextAnchor.MiddleLeft);
                    Type(plate.Rect, def.Role, 24, 68, 198, 40, 21, gold, TextAnchor.MiddleLeft);
                }
                var draw = Button(popup, "随机召集  " + d.Price, 750, 884, 420, 108, RecruitNext, true, 34);
                draw.Rect.name = "随机招募  " + d.Price; draw.Button.interactable = d.Funds >= d.Price && d.Pending < 0;
            }
            Button(popup, "返回战场", 300, 884, 320, 108, () => Show(0), false, 30).Rect.name = "返回战场";
        }
        private void RecruitNext()
        {
            if (!Session.HireEndlessNext()) { GameAudio.Reject(); Show(1); return; }
            int h = draft.Roster[draft.Roster.Count - 1];
            SpawnHero(h); Show(0); Announce(EndlessRoster.Get(h).Name + " 入阵　军功余 " + draft.Funds);
            GameAudio.PlayHeroVoicePreview(EndlessRoster.Get(h).Id);
        }
        private void UpgradePanel()
        {
            var d = draft;
            InkHeading("研 习 武 技", 44);
            Type(popup, "每次 " + d.StudyPrice + " 军功　　选择一项武技　　当前军功 " + d.Funds, 0, 150, 1920, 52, 28, gold);
            if (Session.V13Rules)
            {
                var threatBar = Type(popup, BuildThreatForecastLine(Math.Max(1, Session.CurrentWave)), 0, 194, 1920, 32, 19, PaleJade);
                threatBar.raycastTarget = false;
            }
            var offers = new List<int>(d.Offers);
            if (offers.Count == 0) Type(popup, "在场武将的强化均已学满", 0, 440, 1920, 100, 44, silk);
            int offerSerial = d.OfferSerial;
            for (int j = 0; j < offers.Count && j < 3; j++)
            {
                int id = offers[j]; int h = id / 9, k = id % 9; var hero = EndlessRoster.Get(h);
                bool legal = d.IsLegal(id), afford = d.Funds >= d.StudyPrice;
                float x = 716 + (j - (offers.Count - 1) * .5f) * 520;
                var card = ui.Button(popup, "", x, 228, 488, 600, () => BuyUpgrade(id, offerSerial), Color.clear);
                card.Rect.name = "强化_" + id; card.Button.interactable = legal && afford;
                if (!ReduceFlash) UiCardHover.Attach(card.Rect.gameObject);
                if (Session.AutoEndless)
                {
                    SkillCard(card, h, k, id, legal, afford);
                    continue;
                }
                bool willWake = d.HeroTotal(h) + 1 == d.WakeRank;
                Sprite legacySkillArt = ui.LoadSprite(UiSkin.EndlessSkillArtPath(hero.Cards[k], EndlessCardPreview.Benefit(d, id), k, willWake));
                if (legacySkillArt != null)
                {
                    float cardW = card.Rect.sizeDelta.x;
                    Image backdrop = ui.Picture(card.Rect, "Game/UiSkin/cover_mountain_wash", 46, 46, cardW - 92, 220);
                    backdrop.preserveAspect = false;
                    backdrop.color = Tone[h % Tone.Length];
                    Image frame = card.Background;
                    frame.sprite = ui.LoadSprite(UiSkin.FrameDark9Slice);
                    frame.type = Image.Type.Sliced;
                    frame.pixelsPerUnitMultiplier = 2.25f;
                    frame.color = k >= 3 ? new Color(1f, .92f, .72f) : Color.white;
                    float artW = Mathf.Min(cardW - 92f, 220f * 1.5f), artH = artW / 1.5f;
                    Image emblem = ui.Box(card.Rect, "武技意象图", cardW * .5f - artW * .5f, 46f + 110f - artH * .5f, artW, artH, Color.white, false);
                    emblem.sprite = legacySkillArt;
                    emblem.preserveAspect = true;
                    emblem.raycastTarget = false;
                    BustPortrait(card.Rect, h, d.Awaken[h], cardW - 98f, 198f, 48f);
                }
                else
                {
                    CardBase(card, h, d.Awaken[h], k >= 3);
                }
                string tag = k < 3 ? "精进  " + (d.CardLevel(h, k)) + "/3" : "新招";
                if (EndlessRoster.OverlapWithAwaken(d, h, k)) tag += " · 觉醒已含动作";
                Type(card.Rect, hero.Name + "　" + hero.Cards[k], 22, 284, 444, 60, 34, silk);
                Type(card.Rect, tag, 48, 348, 392, 40, 23, gold);
                Type(card.Rect, EndlessRoster.CardDetail(d, id), 48, 392, 392, 82, 23, UiFactory.Hex("E2DBBF"));
                Type(card.Rect, !legal ? "前置未满足" : afford ? "研习  100 军功" : "军功不足  100", 24, 492, 440, 48, 27, gold);
            }
            Button(popup, "返回战场", 420, 892, 312, 104, () => Show(0), false, 30).Rect.name = "返回战场";
            var panel = popup;
            var roll = Button(popup, "重抽  20", 1188, 892, 312, 104, () =>
            {
                // 弹层重建后，旧按钮不能再次消费新一批候选。
                if (mode != 2 || panel != popup || draft != d || d.OfferSerial != offerSerial) return;
                if (Session.EndlessRefresh()) { GameAudio.Button(); Show(2); }
                else GameAudio.Reject();
            }, false, 30);
            roll.Rect.name = "重抽  20";
            roll.Button.interactable = d.CanRefresh;
            if (!roll.Button.interactable)
            {
                Lacquer(roll, UiSkin.BtnInk9Slice);
                roll.Label.color = UiFactory.Hex("B7BFB9");
                roll.Label.fontSize = 23;
                roll.Label.text = d.ShortTrack && d.Funds < d.StudyPrice + EndlessRoster.RefreshCost
                    ? "重抽 20　需留 " + d.StudyPrice : "暂无可替换武技";
            }
        }
        private void BuyUpgrade(int id, int offerSerial)
        {
            if (mode != 2) return;
            if (!Session.EndlessBuy(id, offerSerial)) { GameAudio.Reject(); Show(2); return; }
            glowHero = id / 9;
            if (id % 9 >= 3) pendingSkills[id] = true;
            rankGlowUntil = playTime + .34f;
            if (draft.Pending >= 0) { Show(3); return; }
            string name = EndlessRoster.Get(id / 9).Cards[id % 9];
            Show(0); if (!maxAnnounced) Announce("研习 " + name + "　军功余 " + draft.Funds); GameAudio.Event(new BattleEvent { Kind = "upgrade" });
        }
        private void AwakenPanel()
        {
            var d = draft; if (d.Pending < 0) { Show(0); return; }
            int h = d.Pending; var def = EndlessRoster.Get(h);
            InkHeading(def.Name + "　" + (IsV2 ? "三招觉醒" : (d.ShortTrack ? "四" : "六") + "阶觉醒"), 63);
            Type(popup, awakeningTrial ? "本次试招可直接觉醒　·　暂停后重新试玩可换将换路" : Session.AutoEndless ? "选择本局打法　　免费觉醒，选定后不可改选" : "同一武将累计六阶，免费二选一，本局互斥且仅触发一次", 0, 172, 1920, 52, 28, gold);
            for (int i = 0; i < 2; i++)
            {
                int choice = i + 1; float x = 360 + i * 620;
                var card = ui.Button(popup, "", x, 250, 580, 580, () => { ChooseRoute(h, choice); }, Color.clear);
                card.Rect.name = "觉醒_" + choice;
                if (!ReduceFlash) UiCardHover.Attach(card.Rect.gameObject);
                if (!ReduceFlash) UiStaggerReveal.Attach(card.Rect.gameObject, i * .05f, 16, .18f);
                CardBase(card, h, choice, true);
                BattleTypography.Display(Type(card.Rect, def.Ultimates[i], 24, 265, 532, 64, 40, gold), 40);
                int art = AwakeningIndex(h, choice);
                string focusText = art >= 0 ? RouteFocusLabels[art] : IsV2 ? EndlessV2Defs.V2AwakenFocus[h, i] : RouteFocus[h, i];
                Color focusCol = IsV2 && focusText.Contains("破将") ? UiFactory.Hex("FF8A75") : PaleJade;
                Type(card.Rect, focusText, 50, 330, 480, 46, 27, focusCol);
                if (IsGuijin) GuijinTheme.Plate(ui, card.Rect, "选路签", 110, 480, 360, 68, GuijinTheme.Finish.Jade, 1.4f);
                else Line(card.Rect, 110, 462, 360, 1, Bronze);
                string routeDesc = IsV2
                    ? HighlightV2Numbers(AwakenText(h, i))
                    : (h == 0 && i == 0 && d.ShortTrack ? "三破续刀，六破龙震\n命中三人积一格，满三格续刀" : def.Legends[i]);
                if (!IsV2 && Session.V13Rules) routeDesc += "\n" + EndlessRouteBuffs.AwakenKeyCardLine(d, h, choice);
                Text routeDescTxt = Type(card.Rect, routeDesc, 24, 374, 532, IsGuijin ? 100 : 82, IsGuijin ? 23 : IsV2 ? 20 : 21, silk);
                routeDescTxt.supportRichText = IsV2;
                if (HasOrdersUI)
                {
                    string decisionHint = BuildRc11AwakenDecisionHint(h, i);
                    if (!string.IsNullOrEmpty(decisionHint))
                        Type(card.Rect, decisionHint, 24, 446, 532, 34, 17, PaleJade);
                }
                Type(card.Rect, "选择此路", 24, IsGuijin ? 490 : 470, 532, 48, 28, silk);
            }
        }
        private string AwakenText(int hero, int routeIndex)
        {
            int index = AwakeningIndex(hero, routeIndex + 1);
            if (index >= 0) return RouteDetails[index];
            if (IsV2 && hero == 14)
                return routeIndex == 0 ? "每3击范围散射，半径115，最多5人（150%威力）" : "每3击集中重炮，半径88，最多3人（205%威力）";
            string text = EndlessV2Defs.V2AwakenDesc[hero, routeIndex];
            return IsV2 ? text.Replace("碎伤1.5%", "碎伤1.2%") : text;
        }

        private RectTransform InkBoard(string name, float x, float y, float width, float height)
        {
            Image panel = ui.Box(popup, name, x, y, width, height, Color.white, false);
            panel.sprite = ui.LoadSprite(UiSkin.FrameDark9Slice);
            if (panel.sprite != null)
            {
                panel.type = Image.Type.Sliced;
                GuijinTheme.LinePanel(ui, panel, GuijinTheme.Ink);
            }
            else panel.color = Pine;
            return panel.rectTransform;
        }

        // 暂停与战报共用同一排动作。继续居中，重开和离场留在两侧。
        private void BattleActions(bool lost, bool report)
        {
            bool terminal = lost || (orderDrillMode && Session.DrillCompleted);
            string replay = orderDrillMode ? "再演本段" : (rev13FullTrial ? "重开试玩" : (guijinTrial ? "重新试玩" : "重新选将"));
            bool showDrillRetry = terminal && report && HasOrdersUI;
            float btnY = report && HasOrdersUI ? 850f : 847f;
            float btnH = report && HasOrdersUI ? 92f : 104f;
            Button(popup, "返回帅帐", showDrillRetry ? 340 : (terminal ? 580 : 400), btnY, 310, btnH, Exit, false, 30).Rect.name = "返回帅帐";
            if (!terminal)
            {
                var resume = Button(popup, "继续守关", 770, btnY, 380, btnH, () => Show(0), true, 34);
                resume.Rect.name = "继续守关";
                Lacquer(resume, UiSkin.BtnCrimson9Slice);
            }
            if (showDrillRetry)
            {
                string retryPreset = orderDrillMode ? activeDrillPresetId : "personal_last";
                EndlessContractKind retryContract = orderDrillMode ? activeDrillContract : EndlessContractKind.HoldFord;
                var retryDrill = Button(popup, orderDrillMode ? "再演本段" : "重演险局", 790, btnY, 340, btnH,
                    () => StartOrderDrill(retryPreset, retryContract),
                    true, 32);
                retryDrill.Rect.name = "战报重演险局";
                Lacquer(retryDrill, UiSkin.BtnJade9Slice);
            }
            var restart = Button(popup, showDrillRetry && orderDrillMode ? "新开修订13" : replay, showDrillRetry ? 1270 : (terminal ? 1030 : 1210), btnY, 310, btnH, () =>
            {
                if (terminal && report)
                {
                    if (orderDrillMode) StartRev13FullTrial();
                    else if (rev13FullTrial) StartRev13FullTrial();
                    else { storage.ClearCheckpoint(); StartNewRun(NewSeed()); }
                }
                else { confirmRestart = true; Show(4); }
            }, terminal, 30);
            restart.Rect.name = "重新选将";
            if (terminal) Lacquer(restart, UiSkin.BtnCrimson9Slice);
        }

        private void PausePanel()
        {
            bool lost = Session.State == BattleState.Defeat;
            InkHeading(lost ? "城 破" : "暂 歇", 38);
            Type(popup, waveText.text + "　　" + wallText.text + "　　" + killText.text + "　　" + clockText.text, 0, 148, 1920, 54, 30, gold);
            float boardHeight = 136 + 80 * draft.Roster.Count;
            RectTransform boardPanel = InkBoard("暂歇战况底板", 136, 224 + (536 - boardHeight) * .5f, 1648, boardHeight);
            Type(boardPanel, "武将与觉醒", 132, 30, 370, 42, 25, PaleJade, TextAnchor.MiddleLeft);
            Type(boardPanel, "本局战绩", 560, 30, 400, 42, 25, PaleJade, TextAnchor.MiddleLeft);
            Type(boardPanel, "已习武技", 992, 30, 580, 42, 25, PaleJade, TextAnchor.MiddleLeft);
            Line(boardPanel, 48, 76, 1552, 1, Bronze);
            int row = 0;
            foreach (int h in draft.Roster)
            {
                var def = EndlessRoster.Get(h);
                float ry = 88 + row * 80;
                Color stripe = row % 2 == 0 ? new Color(.17f, .31f, .41f, .38f) : GuijinTheme.Night;
                ui.Box(boardPanel, "战况行底_" + h, 48, ry, 1552, 72, stripe, false);
                BustPortrait(boardPanel, h, originalLook[h] ? 0 : draft.Awaken[h], 60, ry + 6, 60);
                Text heroLbl = Type(boardPanel, def.Name, 132, ry + 9, 120, 54, 30, silk, TextAnchor.MiddleLeft);
                BattleTypography.Display(heroLbl, 30);
                string rankText = IsV2 && draft.V2 != null ? V2HeroRankLabel(h) : (draft.HeroTotal(h) + "阶");
                Type(boardPanel, rankText + " · " + (draft.Awaken[h] > 0 ? def.Ultimates[draft.Awaken[h] - 1] : "未觉醒"), 256, ry + 11, 290, 50, 22, draft.Awaken[h] > 0 ? gold : Mist, TextAnchor.MiddleLeft);
                Text statLbl = Type(boardPanel, "击破 " + Session.EndlessKills[h] + "　 伤害 " + Session.EndlessDamage[h].ToString("N0"), 560, ry + 9, 416, 54, 26, gold, TextAnchor.MiddleLeft);
                BattleTypography.Numeric(statLbl, 26, gold);
                Type(boardPanel, CardsOf(h), 992, ry + 2, 592, 68, 22, UiFactory.Hex("E2DBBF"), TextAnchor.MiddleLeft);
                row++;
            }
            if (!confirmRestart && !confirmExit)
            {
                BattleActions(lost, false);
                Button(popup, ReduceFlash ? "减闪：开" : "减闪：关", 1516, 48, 268, 82, () => { ReduceFlash = !ReduceFlash; Show(4, true); }, false, 26).Rect.name = "减闪";
                Button(popup, showDamage ? "伤害数字：开" : "伤害数字：关", 136, 48, 268, 82, () => { showDamage = !showDamage; Show(4, true); }, false, 26).Rect.name = "伤害数字";
                string pauseNote = "本局进度仅在清波后写入安全断点。中途退出将回到上一安全断点。";
                if (guijinTrial || IsGuijin)
                {
                    pauseNote = guijinTrial ? "独立试玩 · 不保存进度" : "清波后自动保存，退出回到上一断点";
                    pauseNote += ui.TouchHints ? "　　点右上角暂停　点军令集火 3 秒" : "　　Q 召集　E 研习　R 军令　空格 暂停或继续";
                }
                Type(popup, pauseNote, 0, 973, 1920, 52, 25, Mist).name = "暂停说明";
            }
            else if (confirmExit)
            {
                Type(popup, guijinTrial ? "确认结束试玩并返回帅帐？" : "确认返回帅帐？本波未清波进度将回退到上一安全断点。", 0, 776, 1920, 50, 26, gold);
                var dangerExit = Button(popup, "确认返回", 585, 852, 340, 104, Exit, false, 30);
                dangerExit.Rect.name = "确认返回";
                Lacquer(dangerExit, UiSkin.BtnCrimson9Slice);
                Button(popup, "继续守关", 995, 852, 340, 104, () => Show(0), true, 30).Rect.name = "继续守关";
            }
            else
            {
                Type(popup, orderDrillMode ? "确认再演本段险局？将回到本段起点波次重新开始。" : rev13FullTrial ? "确认重开修订13整局试玩？将从第 1 波开始，不写正式存档。" : awakeningTrial ? "重新试招？可重新选择武将与觉醒路线。" : diexiaTrial ? "重新演练叠峡回澜？将从第六波接手五将。" : guijinTrial ? "确认重新体验归津夜战？将从第六波开始。" : "确认重新选将？新局将在其首个安全断点替换旧断点；取消不改动。", 0, 776, 1920, 50, 26, gold);
                var dangerRestart = Button(popup, "确认重开", 585, 852, 340, 104, () =>
                {
                    if (orderDrillMode) StartOrderDrill(activeDrillPresetId, activeDrillContract);
                    else if (rev13FullTrial) StartRev13FullTrial();
                    else StartNewRun(NewSeed());
                }, false, 30);
                dangerRestart.Rect.name = "确认重开";
                Lacquer(dangerRestart, UiSkin.BtnCrimson9Slice);
                Button(popup, "取消重开", 995, 852, 340, 104, () => { confirmRestart = false; Show(4); }, true, 30).Rect.name = "取消重开";
            }
        }
        private string CardsOf(int h)
        {
            if (IsV2 && draft != null && draft.V2 != null) return V2CardsSummaryOf(h);
            var names = new List<string>();
            for (int k = 0; k < 9; k++) { int lv = draft.CardLevel(h, k); if (lv > 0) names.Add(EndlessRoster.Get(h).Cards[k] + (k < 3 && !draft.ShortTrack ? lv.ToString() : "")); }
            return names.Count == 0 ? "初阵" : string.Join(" ", names.ToArray());
        }
        private void ReportPanel()
        {
            bool lost = Session.State == BattleState.Defeat;
            DrawBattleReport(lost);
            BattleActions(lost, true);
        }
        // 正式守关只高亮一个入口，演练与记录分区呈现。
        private void MainLobbyAction(UiButton key)
        {
            if (!IsGuijin || UiSkin.ApplyPlaqueSkin(ui, key, UiSkin.PlaqueCampaignCrimson, 50, 12) == null)
                Lacquer(key, UiSkin.BtnCrimson9Slice);
            else
            {
                BattleTypography.HeroTitle(key.Label, 36, false);
                key.Label.color = silk;
            }
        }

        private void TrialKey(UiButton key, string emblem, string fallback)
        {
            Lacquer(key, UiSkin.BtnJade9Slice);
            GuijinTheme.Artifact(ui, key.Rect, emblem, fallback, 49, 15, 73, "演武器物");
            UiFactory.Move(key.Label.rectTransform, 120, 0);
            UiFactory.FillWidth(key.Label.rectTransform, 172);
        }

        private bool trialsOpen;

        private void TrialsPanel()
        {
            InkHeading("演 练 试 招", 50);
            Button(popup, "‹  返回大厅", 68, 58, 238, 82, Back, false, 28).Rect.name = "返回大厅";
            Type(popup, "独立演练　·　不影响守关进度和正式战绩", 0, 150, 1920, 54, 27, Mist);
            InkBoard("演练册", 306, 234, 1308, 674);
            GuijinTheme.Rule(ui, popup, 392, 446, 1136);
            GuijinTheme.Rule(ui, popup, 392, 672, 1136);
            Type(popup, "试 招", 376, 308, 204, 72, 34, gold);
            Type(popup, "残 局", 376, 512, 204, 72, 34, gold);
            Type(popup, "场 景", 376, 736, 204, 72, 34, gold);

            var practice = Button(popup, "觉醒试招", 650, 302, 360, 84, () => StartGuijin(true), true, 30);
            practice.Rect.name = "觉醒试招";
            TrialKey(practice, "crossed_swords", UiSkin.EmblemDockDoctrine);
            Type(popup, "十五名将 · 三十条觉醒路线", 650, 390, 360, 42, 23, silk);
            var fullRev13 = Button(popup, "计策试玩", 1120, 302, 360, 84, StartRev13FullTrial, true, 28);
            fullRev13.Rect.name = "修订13整局试玩";
            TrialKey(fullRev13, "war_drum", UiSkin.EmblemDockRoster);
            Type(popup, "从第一波体验计策与渡口事件", 1120, 390, 360, 42, 23, PaleJade);
            DrawOrderDrillLobbyKeys();

            var preview = Button(popup, "归津夜战", 650, 724, 360, 84, () => StartGuijin(false), true, 30);
            preview.Rect.name = "归津夜战";
            TrialKey(preview, "lantern", UiSkin.EmblemDockRoster);
            var valley = Button(popup, "五将演练", 1120, 724, 360, 84, () => StartGuijin(false, true), true, 30);
            valley.Rect.name = "叠峡回澜";
            TrialKey(valley, "war_drum", UiSkin.EmblemDockAchievements);
            Type(popup, "第六波接手三将", 650, 812, 360, 44, 23, silk);
            Type(popup, "第六波接手五将", 1120, 812, 360, 44, 23, silk);
        }

        private void LobbyPanel()
        {
            if (trialsOpen) { TrialsPanel(); return; }
            InkHeading("无 尽 演 武", 50);
            if (!confirmNew) Button(popup, "‹  返回帅帐", 68, 58, 238, 82, Exit, false, 28).Rect.name = "返回帅帐";
            Type(popup, IsV2 ? "十五名将　·　五席自选　·　首将赠招　·　三招觉醒" : "十五名将　五席自选　自动迎敌　" + (startRules >= 6 ? "四" : "六") + "阶觉醒", 0, 150, 1920, 54, 27, Mist);
            var ledger = InkBoard("演武战绩册", 322, 226, 1276, 164);
            string[] headings = { "最佳波次", "最长生存", "最多击破", "已战局数" };
            string[] symbols = { "formation_flags", "hourglass", "crossed_swords", "doctrine_book" };
            string[] values = { records.BestWave + " 波", ((int)records.BestTime / 60).ToString("00") + ":" +
                ((int)records.BestTime % 60).ToString("00"), records.BestKills.ToString("N0"), records.Runs + " 局" };
            for (int col = 0; col < headings.Length; col++)
            {
                if (col != 0) Line(ledger, 38 + 300 * col, 46, 1, 72, Bronze);
                float left = 38 + 300 * col;
                if (IsGuijin) GuijinTheme.Artifact(ui, ledger, symbols[col], UiSkin.EmblemDockAchievements, left + 51, 28, 48, "战绩器物");
                Type(ledger, headings[col], left + (IsGuijin ? 26 : 0), 31, 300, 42, 26, Mist);
                var value = Type(ledger, values[col], left, 74, 300, 57, 36, gold);
                BattleTypography.Display(value, 36);
                if (IsGuijin) UiTextGradient.ApplyGold(value, false);
            }
            string status; var cp = storage.LoadCheckpoint(out status);
            bool canContinue = cp != null && !cp.Ended;
            if (canContinue)
            {
                string roster = "";
                if (cp.Roster != null) { var names = new List<string>(); foreach (int h in cp.Roster) if (h >= 0 && h < 15) names.Add(EndlessRoster.Get(h).Name); roster = string.Join("、", names.ToArray()); }
                Type(popup, "上次守至 第 " + cp.Wave + " 波 · 城防 " + cp.Castle + " · 军功 " + cp.Funds + " · 阵容：" + (roster.Length == 0 ? "未知" : roster), 0, 422, 1920, 56, 30, gold);
                Type(popup, resumeError ?? "继续守关将回到最近安全断点，断点后的收入与消费一并回退。", 0, 482, 1920, 48, 24, resumeError == null ? UiFactory.Hex("E2DBBF") : gold);
                if (!confirmNew)
                {
                    var resume = Button(popup, "继续守关", 518, 560, 432, 112, ResumeRun, true, 34);
                    resume.Rect.name = "继续守关";
                    if (IsGuijin) MainLobbyAction(resume);
                }
            }
            else if (status == "corrupt")
            {
                Type(popup, "存档校验失败：已保留原始数据，可另开新局。", 0, 446, 1920, 54, 28, gold);
            }
            else Type(popup, startRules == EndlessDraft.V2RulesVersion ? "叠峡回澜　·　首将出阵即学一招，再学两招即可免费觉醒。" : "尚无进行中的守关记录",
                0, 446, 1920, 62, 30, silk);
            if (confirmNew)
            {
                Type(popup, "确认新开一局？将替换上一次未结束的安全断点；取消不改动。", 0, 640, 1920, 54, 28, gold);
                Button(popup, "确认新开", 520, 720, 360, 104, BeginNewWithoutConfirm, true, 32).Rect.name = "确认新开";
                Button(popup, "取消", 1040, 720, 360, 104, () => { confirmNew = false; Show(6); }, false, 32).Rect.name = "取消";
            }
            else
            {
                var start = Button(popup, canContinue ? "新开一局" : "开 始 守 关",
                    canContinue ? 1050 : 726, 560, canContinue ? 352 : 468, 112, RequestNewRun, false, canContinue ? 30 : 36);
                start.Rect.name = "新开一局";
                if (!canContinue) MainLobbyAction(start);
            }
            if (IsV2 && !confirmNew)
            {
                var trials = Button(popup, "演练试招", 780, 772, 360, 84, () => { trialsOpen = true; Show(6); }, false, 30);
                trials.Rect.name = "演练试招";
                TrialKey(trials, "crossed_swords", UiSkin.EmblemDockDoctrine);
                Type(popup, "觉醒试招　·　挑战残局　·　场景演练", 540, 866, 840, 46, 24, silk);
            }
            Type(popup, IsV2 ? "守关每波结束自动保存　·　演练不写入存档和战绩" : "守关每波结束自动保存", 0, 984, 1920, 48, 24, Mist);
        }
        // 鼠标、触屏与自动验收共用同一条集火输入路径。
        public bool UpdateBattleFocus(Point2? position, bool released)
        {
            if (mode != 0 || Session == null || Session.AutoEndless) return false;
            if (position.HasValue)
            {
                bool valid = Session.SetEndlessFocus(position.Value, selectedSeat);
                if (valid) focusHeld = true;
                return valid;
            }
            if (!focusHeld) return false;
            Session.ClearEndlessFocus(released);
            if (released) selectedSeat = -1;
            focusHeld = false;
            // 松开/取消后镜头残差立即归零，避免松手后仍漂移。
            shake = 0f; viewShake = Vector2.zero;
            if (view) view.anchoredPosition = Vector2.zero;
            RefreshHud();
            return true;
        }

        private bool TryScreenFocus(Vector2 screen, out Point2 position)
        {
            Vector2 at;
            Canvas canvas = board.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            bool converted = RectTransformUtility.ScreenPointToLocalPointInRectangle(board, screen, camera, out at);
            position = new Point2(at.x, -at.y);
            return converted && at.x > 0 && at.x < 1920 && -at.y > 118 && -at.y < 900;
        }

        private bool TryShortcut(KeyCode key)
        {
            if (mode != 0 || Session.State != BattleState.Running) return false;
            var button = key == KeyCode.Q ? hireButton : trainButton;
            if (!button.Button.isActiveAndEnabled || !button.Button.interactable) return false;
            Show(key == KeyCode.Q ? 1 : 2);
            return true;
        }
        public void UpdatePlayer()
        {
            if (appSuspended) return;
            TickRecruitHold();
            if (Input.GetKeyDown(KeyCode.Space)) { if ((!IsV2 || IsGuijin) && (mode == 0 || mode == 4)) Back(); }
            else if (mode == 0)
            {
                // Q/E 与提示、按钮共用 RefreshHud 计算出的实际可执行条件；弹层下不进入该分支。
                if (Input.GetKeyDown(KeyCode.Q)) TryShortcut(KeyCode.Q);
                else if (Input.GetKeyDown(KeyCode.E)) TryShortcut(KeyCode.E);
                else if (IsGuijin && Input.GetKeyDown(KeyCode.R)) ToggleGuijinOrder();
                else if (IsV2) ReadRc8Tap();
                else if (!Session.AutoEndless && Input.touchCount > 0)
                {
                    bool found = false;
                    for (int i = 0; i < Input.touchCount; i++)
                    {
                        Touch touch = Input.GetTouch(i);
                        Point2 at;
                        if (touchFinger < 0 && touch.phase == TouchPhase.Began && TryScreenFocus(touch.position, out at))
                            touchFinger = touch.fingerId;
                        if (touch.fingerId != touchFinger) continue;
                        found = true;
                        if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                        {
                            UpdateBattleFocus(null, touch.phase == TouchPhase.Ended);
                            touchFinger = -1;
                        }
                        else if (TryScreenFocus(touch.position, out at)) UpdateBattleFocus(at, false);
                        else { UpdateBattleFocus(null, false); touchFinger = -1; }
                        break;
                    }
                    if (!found && touchFinger >= 0) { UpdateBattleFocus(null, false); touchFinger = -1; }
                }
                else if (!Session.AutoEndless)
                {
                    if (touchFinger >= 0) { UpdateBattleFocus(null, false); touchFinger = -1; }
                    Point2 at;
                    if (Input.GetMouseButton(0) && TryScreenFocus(Input.mousePosition, out at)) UpdateBattleFocus(at, false);
                    else UpdateBattleFocus(null, Input.GetMouseButtonUp(0));
                }
            }
            Step(Mathf.Min(.075f, Time.unscaledDeltaTime));
        }
        public void Step(float dt)
        {
            if (mode == 9)
            {
                revealLeft -= dt;
                if (revealLeft <= 0) Show(0);
                return;
            }
            if (mode != 0 || Session == null) return;
            InputFrames++;
            int funds = draft.Funds;
            AdvanceView(dt, speed);
            if (draft.Funds != funds || Session.CheckpointSerial != savedSerial) RefreshHud();
            PersistCheckpoint();
            if (Session.State == BattleState.Defeat && !finishedHandled) OnDefeat();
            else if (orderDrillMode && Session.DrillCompleted && !finishedHandled)
            {
                finishedHandled = true;
                RecordDrillOutcome();
                Show(5);
            }
            else if (IsV2 && (draft.Pending >= 0 || Session.Rc7DecisionWave > 0)) Show(0);
        }
        private void PersistCheckpoint()
        {
            if (guijinTrial || rev13FullTrial || orderDrillMode) { savedSerial = Session.CheckpointSerial; return; }
            if (Session.CheckpointSerial != savedSerial && Session.LastCheckpoint != null)
            {
                if (storage.SaveCheckpoint(Session.LastCheckpoint))
                {
                    savedSerial = Session.CheckpointSerial;
                    if (Session.LastCheckpoint.Wave > telemetryLastClearedWave)
                    {
                        telemetryLastClearedWave = Session.LastCheckpoint.Wave;
                        telemetry.RecordWaveClear("endless", Session.LastCheckpoint.Wave, Session.CastleHealth,
                            Session.Time, Session.Endless.Roster.Count, Session.Endless.Funds);
                    }
                }
            }
        }
        private void OnDefeat()
        {
            finishedHandled = true;
            if (orderDrillMode)
            {
                RecordDrillOutcome();
                GameAudio.SyncBattle(Session);
                Show(5);
                return;
            }
            if (rev13FullTrial)
            {
                // 隔离整局试玩：不写入正式存档与战绩，仅在内存保留本局首漏前快照供立即重演。
                if (Session.PreLeakSnapshot != null) trialLastDefeatSnapshot = CloneCheckpoint(Session.PreLeakSnapshot);
                GameAudio.SyncBattle(Session);
                Show(5);
                return;
            }
            runId = EndlessStorage.RunId(seed);
            if (HasOrdersUI && Session.PreLeakSnapshot != null)
            {
                EnsureDrillRecords();
                persistentStorage.SaveLastDefeatSnapshot(Session.PreLeakSnapshot);
            }
            records.ApplyVersioned(runId, Session.Endless.RulesVersion, Session.Endless.CombatRevision,
                Session.CurrentWave, Session.Time, Session.DefeatedCount,
                Session.EndlessChallenge, Session.Endless.Roster.ToArray(), Session.Endless.Awaken);
            storage.SaveRecords(records);
            var cp = Session.LastCheckpoint;
            var finish = new EndlessCheckpoint
            {
                Version = 1, Seed = Session.Endless.Seed, PoolSize = Session.Endless.PoolSize, Wave = Session.CurrentWave, Time = Session.Time,
                DraftRules = Session.Endless.RulesVersion, CombatRevision = Session.Endless.CombatRevision,
                ConfigVersion = Session.Endless.ConfigVersion,
                SeatOrder = Session.Endless.V13Rules ? (int[])Session.Endless.SeatOrder.Clone() : null,
                SeatSwapUsed = Session.Endless.V13Rules && Session.Endless.SeatSwapUsed,
                RecruitSerial = Session.Endless.V13Rules ? Session.Endless.RecruitSerial : 0,
                Castle = 0, Funds = Session.Endless.Funds, Kills = Session.DefeatedCount, Ended = true,
                Roster = Session.Endless.Roster.ToArray(), Offers = Session.Endless.Offers.ToArray(), Commands = new EndlessCommand[0],
                Serial = cp != null ? cp.Serial : 0,
                V2ShopTier = IsV2 && Session.Endless.V2 != null ? Session.Endless.V2.ShopTier : 0,
                V2FreeRefreshes = IsV2 && Session.Endless.V2 != null ? Session.Endless.V2.FreeRefreshes : 0,
                V2FocusHero = IsV2 && Session.Endless.V2 != null ? Session.Endless.V2.FocusHero : 0,
                V2LockedSlot = IsV2 && Session.Endless.V2 != null ? Session.Endless.V2.LockedSlot : 0,
                V2PityGold = IsV2 && Session.Endless.V2 != null ? Session.Endless.V2.PityGold : 0,
                V2PityRed = IsV2 && Session.Endless.V2 != null ? Session.Endless.V2.PityRed : 0,
                V2TotalBuys = IsV2 && Session.Endless.V2 != null ? Session.Endless.V2.TotalBuys : 0
            };
            storage.MarkFinished(finish);
            telemetry.RecordRunEnd("endless", "defeat", Session.CurrentWave, 0, Session.Time,
                Session.DefeatedCount, telemetryManualFocusCount, Session.Rc8LastStandWave, telemetryResumed);
            GameAudio.SyncBattle(Session);
            Show(5);
        }
        public void Dispose()
        {
            Remove(popup); Remove(page); ReleaseInk(); ReleaseGuijin();
        }
    }
}

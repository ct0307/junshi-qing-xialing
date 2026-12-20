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
        // 新开局用规则 6，续守始终按断点版本。旧版验收单独指定规则 4。
        public const int NewRunRules = 6;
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
        private readonly EndlessStorage storage;
        private readonly Action onExit;
        private RectTransform page, board, view, stable, popup, field, army, air, hud;
        private Text purse, report, guidance, hireLabel, speedLabel, trainLabel, combo;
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
            this.seed = seed != 0 ? seed : NewSeed();
            InitInk();
            records = this.storage.LoadRecords();
            if (autoStart) { StartNewRun(this.seed); return; }
            Session = BattleSession.CreateEndless(db, CloneLevel(), this.seed, 15, startRules);
            BuildPageShell();
            hud.gameObject.SetActive(false);
            Show(6);
        }
        private LevelDefinition CloneLevel() { return JsonUtility.FromJson<LevelDefinition>(JsonUtility.ToJson(db.FindLevel("huangjin"))); }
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
            UiSkin.ApplyButtonSkin(ui, b, red ? UiSkin.BtnJade9Slice : UiSkin.BtnInk9Slice, 1.45f);
            b.Label.color = silk; return b;
        }
        private void BuildPageShell()
        {
            Array.Clear(originalLook, 0, originalLook.Length);
            revealLeft = 0; maxAnnounced = false; glowHero = -1;
            Array.Clear(pendingSkills, 0, pendingSkills.Length);
            ResetEffects();
            Remove(page);
            page = ui.Rect(root, "无尽演武", 0, 0, 1920, 1080);
            var bg = ui.Box(page, "墨底", -1920, -1080, 5760, 3240, UiFactory.Hex("101F1E"), false);
            StageBleed.Attach(bg, true);
            board = ui.Rect(page, "黄巾古道", 0, 0, 1920, 1080);
            // 镜头位移只作用于独立视觉层；board 保持稳定，触摸换算不再漂移。
            view = ui.Rect(board, "战场视觉", 0, 0, 1920, 1080);
            string mapPath = db.FindLevel("huangjin").MapResource;
            var wideSprite = ui.LoadSprite(mapPath + "_wide");
            if (wideSprite != null)
            {
                var sideFrame = ui.Rect(view, "无尽边翼占位", 0, 0, 0, 0).gameObject;
                sideFrame.SetActive(false);
                BattleWideStage.Create(ui, view, wideSprite.texture, 0f, 1080f, sideFrame);
                var wings = view.Find("沙盘两侧展开");
                if (wings != null)
                    foreach (var wingImg in wings.GetComponentsInChildren<RawImage>(true))
                        wingImg.color = new Color(.80f, .81f, .78f);
            }
            var map = ui.Picture(view, mapPath, 0, 0, 1920, 1080);
            map.color = new Color(.80f, .81f, .78f);
            field = ui.Rect(view, "地面", 0, 0, 1920, 1080);
            army = ui.Rect(view, "兵将", 0, 0, 1920, 1080);
            air = ui.Rect(view, "锋芒", 0, 0, 1920, 1080);
            stable = ui.Rect(board, "稳定图层", 0, 0, 1920, 1080);
            BuildReadouts();
            hud = ui.Rect(page, "战场指挥", 0, 0, 1920, 1080);
            BuildControls(hud);
        }
        private void BuildControls(RectTransform page)
        {
            BuildInkHud(page);
            guidance = Type(page, "", 28, 896, 1850, 45, 22, UiFactory.Hex("F7DFAC"), TextAnchor.MiddleLeft);
            InkShadow(guidance);
            report = Type(page, "", 300, 846, 1320, 58, 34, silk);
            report.gameObject.AddComponent<Shadow>().effectColor = new Color(.06f, .04f, .01f, .95f);
            report.raycastTarget = false;
            combo = Type(page, "", 24, 760, 560, 68, 40, gold, TextAnchor.MiddleLeft);
            combo.raycastTarget = false;
            var inkShade = combo.gameObject.AddComponent<Shadow>(); inkShade.effectDistance = new Vector2(3, -3); inkShade.effectColor = UiFactory.Hex("1A1208");
            var rim = combo.gameObject.AddComponent<Outline>(); rim.effectDistance = new Vector2(1.5f, -1.5f); rim.effectColor = new Color(.08f, .06f, .03f, .95f);
            RefreshHud();
        }
        private void SelectSeat(int seat)
        {
            if (draft == null || seat < 0 || seat >= draft.Roster.Count) return;
            if (Session.AutoEndless)
            {
                if (mode == 0) { detailHero = draft.Roster[seat]; Show(8); }
                return;
            }
            selectedSeat = selectedSeat == seat ? -1 : seat;
            Announce(selectedSeat < 0 ? "恢复全队集火" : "已选 " + EndlessRoster.Get(draft.Roster[seat]).Name + "　按住战场令其集火");
            RefreshHud();
        }
        private void RefreshHud()
        {
            var d = draft;
            if (d == null || waveText == null) return;
            UpdateInkHud(d);
            bool canHire = d.Roster.Count > 0 && d.Roster.Count < 5 && d.Guests.Count > 0;
            bool hireAfford = canHire && d.Pending < 0 && d.Funds >= d.Price;
            hireButton.Rect.gameObject.SetActive(canHire);
            if (canHire) { hireLabel.text = "召集  " + d.Price; hireButton.Button.interactable = hireAfford; }
            bool hasCard = d.Pending < 0 && d.Offers.Exists(d.IsLegal);
            bool trainAfford = hasCard && d.Funds >= d.StudyPrice;
            trainLabel.text = "研习  " + d.StudyPrice;
            trainButton.Button.interactable = trainAfford;
            hireLabel.color = hireAfford ? silk : Mist;
            trainLabel.color = trainAfford ? gold : Mist;
            trainButton.Rect.gameObject.SetActive(hasCard);
            if (canHire) hireButton.Rect.anchoredPosition = new Vector2(hasCard ? 1162 : 1411, -954);
            bool allMax = d.Roster.Count == EndlessRoster.MaxSeats;
            foreach (int h in d.Roster) if (d.HeroTotal(h) < d.RankLimit) allMax = false;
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
            else if (hasCard && !trainAfford && !hireAfford) hint = "研习还需 " + (d.StudyPrice - d.Funds) + " 军功";
            else if (!hasCard && d.Pending < 0 && canHire) hint = "当前武将已学满，可招募新将";
            else if (!Application.isMobilePlatform)
            {
                if (trainAfford) hint = "E 研习　　 " + hint;
                if (hireAfford) hint = "Q 召集　　 " + hint;
            }
            guidance.text = hint + (Session.AutoEndless && playTime < 20 ? "　长按武将或将印查看武技，松开收起" : "");
            if (playTime < recoveryNoticeUntil) guidance.text = "最新断点不可用，已从同局上一份安全断点继续守关。";
        }
        private void StartNewRun(int newSeed)
        {
            resumeError = null;
            recoveryNoticeUntil = 0;
            seed = newSeed; focusHeld = false; touchFinger = -1; finishedHandled = false; confirmNew = false; confirmRestart = false; confirmExit = false; selectedSeat = -1; savedSerial = -1; speed = 1;
            Remove(popup); popup = null;
            Session = BattleSession.CreateEndless(db, CloneLevel(), seed, 15, startRules);
            BuildPageShell();
            Session.SetPaused(false);
            hud.gameObject.SetActive(true);
            starting = true; speed = 1; if (speedLabel != null) speedLabel.text = "同步 1×";
            GameAudio.ShowMenu();
            Show(1);
        }
        private BattleSession Replay(EndlessCheckpoint cp)
        {
            if (cp == null || cp.Ended) return null;
            try { return BattleSession.ContinueEndless(db, CloneLevel(), cp); }
            catch (Exception ex) { Debug.LogWarning("无尽断点回放失败 " + ex.GetType().Name); return null; }
        }
        private void ResumeRun()
        {
            if (!InLobby || confirmNew) return;
            string status;
            EndlessCheckpoint previous;
            var cp = storage.LoadCheckpoint(out status, out previous);
            var resumed = Replay(cp);
            if (resumed == null && previous != null)
            {
                cp = previous;
                resumed = Replay(cp);
                if (resumed != null) storage.MarkLatestSlotUnplayable();
                status = "fallback";
            }
            if (resumed == null)
            {
                resumeError = "续守失败，未找到可恢复的断点。原存档已保留，可重试或新开一局。";
                GameAudio.Reject();
                Show(6);
                return;
            }
            resumeError = null;
            Session = resumed; seed = cp.Seed; focusHeld = false; touchFinger = -1; confirmNew = false; confirmRestart = false; confirmExit = false; selectedSeat = -1;
            savedSerial = cp.Serial > 0 ? cp.Serial : 0;
            finishedHandled = false;
            Remove(popup); popup = null;
            BuildPageShell();
            for (int i = 0; i < draft.Roster.Count; i++) SpawnHero(draft.Roster[i]);
            hud.gameObject.SetActive(true);
            recoveryNoticeUntil = status == "fallback" ? playTime + 6 : 0;
            starting = false; speed = 1; if (speedLabel != null) speedLabel.text = "同步 1×";
            RefreshHud();
            GameAudio.BeginBattle("huangjin"); GameAudio.SyncBattle(Session);
            if (draft.Pending >= 0) Show(3); else Show(0);
        }
        private void RequestNewRun()
        {
            EndlessCheckpoint existing = null; string status;
            existing = storage.LoadCheckpoint(out status);
            if (existing != null && !existing.Ended)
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
            GameAudio.ShowMenu();
            if (onExit != null) onExit();
        }
        public void Back()
        {
            if (mode == 6) { if (confirmNew) { confirmNew = false; Show(6); } else Exit(); return; }
            if (starting && mode == 1) { Exit(); return; }
            if (mode == 0) { Show(4); return; }
            if (mode == 8 || mode == 9) { Show(0); return; }
            if (mode == 1 || mode == 2) { Show(0); return; }
            if (mode == 4)
            {
                if (confirmRestart || confirmExit) { confirmRestart = false; confirmExit = false; Show(4); } else Show(0);
                return;
            }
            if (mode == 5) { if (Session.State == BattleState.Defeat) Exit(); else Show(0); return; }
        }
        public void SetAppSuspended(bool suspended)
        {
            appSuspended = suspended;
            if (suspended) Suspend();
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
            if (which != 4) { confirmRestart = false; confirmExit = false; }
            if (which != 6) confirmNew = false;
            if (which != 0)
            {
                EndInspect();
                ClearDamageLabels();
                if (!preserveFocus)
                {
                    Session.ClearEndlessFocus(false);
                    focusHeld = false; touchFinger = -1; selectedSeat = -1;
                }
                ResetTransient();
            }
            Remove(popup); popup = null; mode = which;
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
            float shade = which == 5 ? .56f : which == 6 ? .88f : starting ? .84f : .78f;
            var shadeBox = ui.Box(popup, "遮罩", 0, 0, 1920, 1080, new Color(.021f, .065f, .061f, shade), false);
            shadeBox.raycastTarget = true;
            StageBleed.Attach(shadeBox, true);
            if (which == 6) { LobbyPanel(); return; }
            if (which == 4) { PausePanel(); return; }
            if (which == 5) { ReportPanel(); return; }
            if (which == 3) { AwakenPanel(); return; }
            if (which == 8 || which == 9) { HeroPanel(which == 9); return; }
            if (which == 1 && Session.AutoEndless) { ChoicePanel(); return; }
            if (which == 1 && starting && draft.Roster.Count == 0) { OpeningPanel(); return; }
            if (which == 1) { RecruitPanel(); return; }
            UpgradePanel();
        }
        private void CardBase(UiButton card, int hero, int awaken, bool lit, bool portrait = false)
        {
            float w = card.Rect.sizeDelta.x;
            var frame = card.Background; frame.sprite = ui.LoadSprite(UiSkin.FrameDark9Slice);
            frame.type = Image.Type.Sliced; frame.pixelsPerUnitMultiplier = 2.25f; frame.color = lit ? new Color(1f, .92f, .72f) : Color.white;
            var backdrop = ui.Picture(card.Rect, "Game/UiSkin/cover_mountain_wash", 46, 46, w - 92, 220);
            backdrop.preserveAspect = false; backdrop.color = Tone[hero % Tone.Length];
            // 插图区中心 (w/2, 156)；RawImage 沿用父卡左上锚点、中心轴心，必须按卡宽定中心，
            // 否则图集格会落在卡左沿并跨入相邻卡。图集格为 3:2，宽高按此比例，不拉变形。
            if (Session.AutoEndless && (portrait || awaken > 0))
            {
                Portrait(card.Rect, hero, awaken, w * .5f - 115, 40, 230);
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
            Type(popup, "无 尽 演 武", 0, 56, 1920, 96, 64, silk);
            Type(popup, "十五名将 · 五席守城　　开局三选一，主将 100 军功，余下 100 可召集或研习", 0, 154, 1920, 54, 28, gold);
            for (int j = 0; j < draft.Opening.Count && j < 3; j++)
            {
                int h = draft.Opening[j]; var def = EndlessRoster.Get(h);
                float x = 196 + j * 520;
                var card = ui.Button(popup, "", x, 232, 488, 602, () => PickOpening(h), Color.clear);
                card.Rect.name = "招募_" + h;
                CardBase(card, h, 0, true);
                // 说明各留两行，避开两侧花纹与卡底内框。
                Type(card.Rect, def.Name + "　" + def.Role, 24, 270, 440, 52, 36, silk);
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
            Show(0); Announce(EndlessRoster.Get(h).Name + " 出阵　军功余 " + draft.Funds);
            GameAudio.PlayHeroVoicePreview(EndlessRoster.Get(h).Id);
        }
        private void RecruitPanel()
        {
            var d = draft;
            Type(popup, "召 集 名 将", 0, 64, 1920, 100, 64, silk);
            bool can = d.Roster.Count > 0 && d.Roster.Count < 5 && d.Guests.Count > 0;
            Type(popup, can ? "从余下未上阵武将中等概率召集一人　　下次费用 " + d.Price + " 军功　　当前军功 " + d.Funds
                : (d.Roster.Count >= 5 ? "五席已满" : "已无可召集武将"), 0, 166, 1920, 54, 28, gold);
            if (can)
            {
                var pool = new List<int>(d.Guests); pool.Sort();
                for (int i = 0; i < pool.Count && i < 15; i++)
                {
                    var def = EndlessRoster.Get(pool[i]);
                    float x = 160 + (i % 5) * 324, y = 250 + (i / 5) * 166;
                    var plate = ui.Button(popup, "", x, y, 304, 144, null, Color.clear);
                    UiSkin.ApplyButtonSkin(ui, plate, UiSkin.BtnJade9Slice, 1.3f);
                    plate.Button.interactable = false;
                    var art = NewInk(plate.Rect, pool[i]); art.uvRect = HeroCellForCard(pool[i], 0);
                    // 名牌宽 304：图案落在自身牌右侧，不落在左上锚点外的邻牌。
                    art.rectTransform.anchoredPosition = new Vector2(304 - 72, -72); art.rectTransform.sizeDelta = new Vector2(140, 130);
                    Type(plate.Rect, def.Name, 60, 18, 220, 48, 30, silk, TextAnchor.MiddleLeft);
                    Type(plate.Rect, def.Role, 60, 66, 220, 40, 21, gold, TextAnchor.MiddleLeft);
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
            Type(popup, "研 习 武 技", 0, 56, 1920, 96, 64, silk);
            Type(popup, "每次 " + d.StudyPrice + " 军功　　选择一项武技　　当前军功 " + d.Funds, 0, 154, 1920, 52, 28, gold);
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
                if (Session.AutoEndless)
                {
                    SkillCard(card, h, k, id, legal, afford);
                    continue;
                }
                CardBase(card, h, d.Awaken[h], k >= 3);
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
            InkHeading(def.Name + "　" + (d.ShortTrack ? "四" : "六") + "阶觉醒", 63);
            Type(popup, Session.AutoEndless ? "选择本局打法　　免费觉醒，选定后不可改选" : "同一武将累计六阶，免费二选一，本局互斥且仅触发一次", 0, 172, 1920, 52, 28, gold);
            for (int i = 0; i < 2; i++)
            {
                int choice = i + 1; float x = 360 + i * 620;
                var card = ui.Button(popup, "", x, 250, 580, 580, () => { ChooseRoute(h, choice); }, Color.clear);
                card.Rect.name = "觉醒_" + choice;
                CardBase(card, h, choice, true);
                Type(card.Rect, def.Ultimates[i], 24, 265, 532, 64, 40, gold);
                Type(card.Rect, RouteFocus[h, i], 50, 330, 480, 46, 27, PaleJade);
                Line(card.Rect, 110, 462, 360, 1, Bronze);
                Type(card.Rect, h == 0 && i == 0 && d.ShortTrack ? "三破续刀，六破龙震\n命中三人积一格，满三格续刀" : def.Legends[i], 48, 377, 484, 81, 26, silk);
                Type(card.Rect, "选择此路", 24, 470, 532, 48, 28, UiFactory.Hex("E2DBBF"));
            }
        }
        private void PausePanel()
        {
            bool lost = Session.State == BattleState.Defeat;
            Type(popup, lost ? "城 破" : "暂 歇", 0, 70, 1920, 100, 64, silk);
            Type(popup, waveText.text + "　　" + wallText.text + "　　" + killText.text + "　　" + clockText.text, 0, 178, 1920, 58, 32, gold);
            int row = 0;
            foreach (int h in draft.Roster)
            {
                var def = EndlessRoster.Get(h);
                Type(popup, def.Name + "　" + draft.HeroTotal(h) + "阶　" + (draft.Awaken[h] > 0 ? def.Ultimates[draft.Awaken[h] - 1] : "未觉醒"), 200, 250 + row * 92, 460, 54, 29, silk, TextAnchor.MiddleLeft);
                Type(popup, "击破 " + Session.EndlessKills[h] + "　 伤害 " + Session.EndlessDamage[h].ToString("N0"), 660, 250 + row * 92, 480, 54, 25, gold, TextAnchor.MiddleLeft);
                Type(popup, CardsOf(h), 1120, 250 + row * 92, 620, 54, 21, UiFactory.Hex("E2DBBF"), TextAnchor.MiddleLeft);
                row++;
            }
            if (!confirmRestart && !confirmExit)
            {
                if (!lost)
                {
                    Button(popup, "继续守关", 360, 828, 330, 104, () => Show(0), true, 30).Rect.name = "继续守关";
                }
                Button(popup, "重新选将", 726, 828, 330, 104, () => { confirmRestart = true; Show(4); }, false, 30).Rect.name = "重新选将";
                Button(popup, "返回帅帐", 1092, 828, 330, 104, Exit, false, 30).Rect.name = "返回帅帐";
                Button(popup, ReduceFlash ? "减闪：开" : "减闪：关", 1458, 836, 250, 88, () => { ReduceFlash = !ReduceFlash; Show(4, true); }, false, 26).Rect.name = "减闪";
                Button(popup, showDamage ? "伤害数字：开" : "伤害数字：关", 92, 836, 250, 88, () => { showDamage = !showDamage; Show(4, true); }, false, 26).Rect.name = "伤害数字";
                Type(popup, "本局进度仅在清波后写入安全断点；中途退出将回到上一安全断点。", 0, 956, 1920, 52, 24, silk);
            }
            else if (confirmExit)
            {
                Type(popup, "确认返回帅帐？本波未清波进度将回退到上一安全断点。", 0, 776, 1920, 50, 26, gold);
                Button(popup, "确认返回", 585, 852, 340, 104, Exit, true, 30).Rect.name = "确认返回";
                Button(popup, "继续守关", 995, 852, 340, 104, () => Show(0), false, 30).Rect.name = "继续守关";
            }
            else
            {
                Type(popup, "确认重新选将？新局将在其首个安全断点替换旧断点；取消不改动。", 0, 776, 1920, 50, 26, gold);
                Button(popup, "确认重开", 585, 852, 340, 104, () => { StartNewRun(NewSeed()); }, true, 30).Rect.name = "确认重开";
                Button(popup, "取消重开", 995, 852, 340, 104, () => { confirmRestart = false; Show(4); }, false, 30).Rect.name = "取消重开";
            }
        }
        private string CardsOf(int h)
        {
            var names = new List<string>();
            for (int k = 0; k < 9; k++) { int lv = draft.CardLevel(h, k); if (lv > 0) names.Add(EndlessRoster.Get(h).Cards[k] + (k < 3 && !draft.ShortTrack ? lv.ToString() : "")); }
            return names.Count == 0 ? "初阵" : string.Join(" ", names.ToArray());
        }
        private void ReportPanel()
        {
            bool lost = Session.State == BattleState.Defeat;
            DrawBattleReport(lost);
            if (!lost)
            {
                Button(popup, "继续守关", 451, 847, 310, 104, () => Show(0), true, 30).Rect.name = "继续守关";
                Button(popup, "重新选将", 805, 847, 310, 104, () => { confirmRestart = true; Show(4); }, false, 30).Rect.name = "重新选将";
                Button(popup, "返回帅帐", 1159, 847, 310, 104, Exit, false, 30).Rect.name = "返回帅帐";
            }
            else
            {
                Button(popup, "重新选将", 586, 847, 330, 104, () => { storage.ClearCheckpoint(); StartNewRun(NewSeed()); }, true, 30).Rect.name = "重新选将";
                Button(popup, "返回帅帐", 1004, 847, 330, 104, Exit, false, 30).Rect.name = "返回帅帐";
            }
        }
        private void LobbyPanel()
        {
            Type(popup, "无 尽 演 武", 0, 70, 1920, 100, 72, silk);
            Type(popup, "十五名将　五席自选　自动迎敌　" + (startRules >= 6 ? "四" : "六") + "阶觉醒", 0, 182, 1920, 54, 29, gold);
            Type(popup, "最佳波次  " + records.BestWave + "　　最长生存  " + ((int)records.BestTime) + " 秒　　最多击破  " + records.BestKills + "　　已战 " + records.Runs + " 局", 0, 280, 1920, 60, 32, silk);
            string status; var cp = storage.LoadCheckpoint(out status);
            bool canContinue = cp != null && !cp.Ended;
            if (canContinue)
            {
                string roster = "";
                if (cp.Roster != null) { var names = new List<string>(); foreach (int h in cp.Roster) if (h >= 0 && h < 15) names.Add(EndlessRoster.Get(h).Name); roster = string.Join("、", names.ToArray()); }
                Type(popup, "上次守至 第 " + cp.Wave + " 波 · 城防 " + cp.Castle + " · 军功 " + cp.Funds + " · 阵容：" + (roster.Length == 0 ? "未知" : roster), 0, 396, 1920, 56, 28, gold);
                Type(popup, resumeError ?? "继续守关将回到最近安全断点，断点后的收入与消费一并回退。", 0, 456, 1920, 48, 24, resumeError == null ? UiFactory.Hex("E2DBBF") : gold);
                if (!confirmNew) Button(popup, "继续守关", 520, 560, 360, 112, ResumeRun, true, 34).Rect.name = "继续守关";
            }
            else if (status == "corrupt")
            {
                Type(popup, "存档校验失败：已保留原始数据，可另开新局。", 0, 410, 1920, 54, 28, gold);
            }
            else Type(popup, "尚无进行中的守关记录", 0, 410, 1920, 54, 28, UiFactory.Hex("E2DBBF"));
            if (confirmNew)
            {
                Type(popup, "确认新开一局？将替换上一次未结束的安全断点；取消不改动。", 0, 640, 1920, 54, 28, gold);
                Button(popup, "确认新开", 520, 720, 360, 104, BeginNewWithoutConfirm, true, 32).Rect.name = "确认新开";
                Button(popup, "取消", 1040, 720, 360, 104, () => { confirmNew = false; Show(6); }, false, 32).Rect.name = "取消";
            }
            else
            {
                Button(popup, canContinue ? "新开一局" : "开 始 守 关", 520, 680, 360, 112, RequestNewRun, canContinue, 34).Rect.name = "新开一局";
                Button(popup, "返回帅帐", 1040, 680, 360, 112, Exit, false, 32).Rect.name = "返回帅帐";
            }
            Type(popup, "保留原战役、旧三将演武与黄巾无尽旧档入口；本模式使用独立演武断点与纪录。", 0, 986, 1920, 44, 22, silk);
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
            if (Input.GetKeyDown(KeyCode.Space)) { if (mode == 0 || mode == 4) Back(); }
            else if (mode == 0)
            {
                // Q/E 与提示、按钮共用 RefreshHud 计算出的实际可执行条件；弹层下不进入该分支。
                if (Input.GetKeyDown(KeyCode.Q)) TryShortcut(KeyCode.Q);
                else if (Input.GetKeyDown(KeyCode.E)) TryShortcut(KeyCode.E);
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
        }
        private void PersistCheckpoint()
        {
            if (Session.CheckpointSerial != savedSerial && Session.LastCheckpoint != null)
            {
                if (storage.SaveCheckpoint(Session.LastCheckpoint))
                    savedSerial = Session.CheckpointSerial;
            }
        }
        private void OnDefeat()
        {
            finishedHandled = true;
            runId = EndlessStorage.RunId(seed);
            records.Apply(runId, Session.CurrentWave, Session.Time, Session.DefeatedCount);
            storage.SaveRecords(records);
            var cp = Session.LastCheckpoint;
            var finish = new EndlessCheckpoint
            {
                Version = 1, Seed = Session.Endless.Seed, PoolSize = Session.Endless.PoolSize, Wave = Session.CurrentWave, Time = Session.Time,
                Castle = 0, Funds = Session.Endless.Funds, Kills = Session.DefeatedCount, Ended = true,
                Roster = Session.Endless.Roster.ToArray(), Offers = Session.Endless.Offers.ToArray(), Commands = new EndlessCommand[0],
                Serial = cp != null ? cp.Serial : 0
            };
            storage.MarkFinished(finish);
            GameAudio.SyncBattle(Session);
            Show(5);
        }
        public void Dispose()
        {
            Remove(popup); Remove(page); ReleaseInk();
        }
    }
}

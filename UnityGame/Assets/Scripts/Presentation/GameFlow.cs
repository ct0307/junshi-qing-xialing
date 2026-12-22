using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 页面与会话的生命周期独立于系统输入，以真实流程接受自动检查。
    public sealed partial class GameFlow : IDisposable
    {
        public GameProgress Progress { get; private set; }
        public MetaProfileService Meta { get; private set; }
        public IList<LevelDefinition> CampaignLevels { get; private set; }
        public string PageKind { get; private set; }
        public event Action<string> PageChanged;
        public BattleSession CurrentSession { get { return battle == null ? null : battle.Session; } }
        public LevelDefinition CurrentLevel { get { return currentLevel; } }
        public IRewardProvider RewardProvider { get { return rewardProvider; } }
        public bool IsPauseModalOpen { get { return modal != null && modalKind == "Pause"; } }
        private IRewardProvider rewardProvider = DisabledRewardProvider.Instance;
        public void SetRewardProvider(IRewardProvider provider) { rewardProvider = provider ?? DisabledRewardProvider.Instance; }
        private readonly UiFactory ui;
        private readonly RectTransform root;
        private readonly GameDatabase database;
        private readonly MenuViews menus;
        private RectTransform page;
        private RectTransform modal;
        private RectTransform audioSettings;
        private string modalKind;
        private BattleView battle;
        private BattleSession completedSession;
        private LevelDefinition currentLevel;
        private List<string> currentRoster = new List<string>();
        private string lastBattleLevelId;
        private List<KeyValuePair<string, int>> lastBattlePlacements = new List<KeyValuePair<string, int>>();
        private bool resumeAfterMarchRules;
        private bool marchRulesInterrupted;
        private bool markMarchRulesRead;
        private bool applicationPaused;
        private bool applicationFocused = true;
        private MarchSpeedControls pauseMarchControls;
        private bool AcceptsApplicationInput { get { return !applicationPaused && applicationFocused; } }

        public GameFlow(UiFactory ui, RectTransform root, GameDatabase database, GameProgress progress)
            : this(ui, root, database, progress, null)
        {
        }

        public GameFlow(UiFactory ui, RectTransform root, GameDatabase database, GameProgress progress, MetaProfileService meta)
        {
            if (ui == null || root == null || database == null || progress == null)
                throw new ArgumentNullException("界面、内容与记录不能为空");
            this.ui = ui; this.root = root; this.database = database; Progress = progress;
            Meta = meta ?? new MetaProfileService(new InMemoryMetaStorage(), database, progress);
            var orderedLevels = new List<LevelDefinition>();
            LevelDefinition firstBattle = database.FindLevel("huangjin");
            if (firstBattle != null) orderedLevels.Add(firstBattle);
            foreach (LevelDefinition level in database.Levels)
                if (level != firstBattle) orderedLevels.Add(level);
            CampaignLevels = orderedLevels.AsReadOnly();
            menus = new MenuViews(this, ui, database);
            if (database.Meta != null && database.Meta.Enabled && Meta != null) ShowTitle();
            else ShowMainMenu();
        }

        private RectTransform NewPage(string kind)
        {
            CloseStory();
            CloseModal();
            if (kind != "Battle") InDrill = false;
            if (battle != null) { battle.Dispose(); battle = null; }
            Remove(page);
            GameAudio.ShowMenu();
            PageKind = kind;
            page = ui.Rect(root, "页面", 0, 0, 1920, 1080);
            if (PageChanged != null) PageChanged(kind);
            return page;
        }

        public void ShowTitle() { menus.Title(NewPage("Title")); }
        // V1.0 无尽的正式入口：由平台层打开独立演武舞台；旧 B3 黄巾无尽仍走 ShowDrill。
        public Action OnOpenEndless;
        public void ShowEndlessV1()
        {
            if (OnOpenEndless == null || PageKind != "Main") return;
            // 先退出帅帐，避免战场空白处把点击传给名将录等底层按钮。
            NewPage("Endless");
            OnOpenEndless();
        }

        public void ShowMainMenu()
        {
            if (database.Meta != null && database.Meta.Enabled && Meta != null)
                MetaHubView.Build(NewPage("Main"), this, ui, database, Meta);
            else
                menus.Main(NewPage("Main"));
        }
        public void ShowLevels() { menus.Levels(NewPage("Levels")); }
        public void ShowMetaRoster() { MetaRosterView.Build(NewPage("MetaRoster"), this, ui, database, Meta); }
        public void ShowMetaAchievements() { MetaAchievementsView.Build(NewPage("MetaAchievements"), this, ui, database, Meta); }
        public void ShowMetaDoctrine() { MetaDoctrineView.Build(NewPage("MetaDoctrine"), this, ui, database, Meta); }
        public bool IsMetaBonusActiveForBattle() { return Meta != null && Meta.IsMetaBonusActiveForBattle(); }
        public void ShowIntel(LevelDefinition level) { currentLevel = level; menus.Intel(NewPage("Intel"), level); }
        public void ShowRoster(LevelDefinition level) { currentLevel = level; menus.Roster(NewPage("Roster"), level); }
        public void AdjustRoster()
        {
            if (currentLevel == null) return;
            var legal = new List<string>();
            foreach (string id in currentRoster)
                if (legal.Count < 10 && !legal.Contains(id) && database.FindHero(id) != null && !currentLevel.BossHeroIds.Contains(id)) legal.Add(id);
            menus.Roster(NewPage("Roster"), currentLevel, legal);
        }

        public void BeginBattle(LevelDefinition level, List<string> roster)
        {
            currentLevel = level;
            currentRoster = new List<string>(roster);
            completedSession = null;
            RectTransform content = NewPage("Battle");
            GameAudio.BeginBattle(level.Id);
            battle = new BattleView(this, ui, content, database, level, currentRoster);
            GameAudio.SyncBattle(battle.Session);
        }

        public void BeginRecommended(LevelDefinition level)
        {
            BeginRosterBattle(level, new List<string>(level.RecommendedRoster));
        }

        public void BeginRosterBattle(LevelDefinition level, List<string> selected)
        {
            BeginRosterBattle(level, selected, true);
        }

        public void BeginRosterBattle(LevelDefinition level, List<string> selected, bool allowStoryPrep)
        {
            BeginBattle(level, selected);
            if (Meta.MetaEnabled && battle.Session.IsFreePrepDeployment) battle.AutoDeployRemainingRoster(true);
            // 委托只在自动布阵完成后尝试出现；重试等入口显式抑制。
            if (allowStoryPrep) TryShowStoryPrepForCurrentBattle();
        }

        public void RetryBattle() { BeginRosterBattle(currentLevel, currentRoster, false); }
        public void RetrySameFormation()
        {
            bool matchLevel = currentLevel != null && lastBattleLevelId == currentLevel.Id;
            var saved = matchLevel ? new List<KeyValuePair<string, int>>(lastBattlePlacements) : new List<KeyValuePair<string, int>>();
            BeginBattle(currentLevel, currentRoster);
            if (battle != null && saved.Count > 0) battle.ApplyFormation(saved);
        }
        public void Tick(float realDeltaTime)
        {
            if (battle == null || !AcceptsApplicationInput) return;
            battle.Tick(realDeltaTime);
            GameAudio.SyncBattle(battle.Session, IsPauseModalOpen || battle.IsOverlayPaused);
        }

        public void HandleBack()
        {
            if (!AcceptsApplicationInput) return;
            if (storyOverlay != null) { CloseStory(); return; }
            if (audioSettings != null) { CloseAudioSettings(); return; }
            if (modalKind == "MarchRules") { CloseMarchSpeedRules(false); return; }
            if (battle != null && battle.CloseTacticOverview()) return;
            if (battle != null && battle.CloseDetails(true)) return;
            if (battle != null && battle.CancelStratagemAiming()) return;
            if (battle != null)
            {
                if (battle.IsRequestingTacticReward) return;
                if (modalKind == "BattleExit") { ReturnToPause(); return; }
                if (modalKind == "PreparationExit") { CloseModal(); return; }
                if (InDrill && modalKind == "Result") { ShowMainMenu(); return; }
                if (modalKind == "Pause") { ResumeBattle(); return; }
                BattleState state = battle.Session.State;
                if (state == BattleState.Preparation) ShowPreparationExit();
                else if (state == BattleState.Running || state == BattleState.TacticDraft) PauseBattle();
                else if (state == BattleState.Paused) ResumeBattle();
                else if (InDrill) ShowMainMenu();
                else ShowLevels();
                return;
            }
            if (PageKind == "Drill") ShowMainMenu();
            else if (PageKind == "Roster") ShowIntel(currentLevel);
            else if (PageKind == "Intel") ShowLevels();
            else if (PageKind == "Levels" || PageKind == "MetaRoster" || PageKind == "MetaAchievements" || PageKind == "MetaDoctrine") ShowMainMenu();
            else if (PageKind == "Main" && Meta != null && Meta.MetaEnabled) ShowTitle();
        }

        private void ShowPreparationExit()
        {
            if (modal != null) return;
            RectTransform content = ShowModal("离开布阵", "继续布阵将保留部署；重新选将或返回关卡将结束本次布阵。", "PreparationExit");
            UiFactory.ExpandHitArea(AppTheme.Button(ui, content, "继续布阵", 80, 235, 640, 76, CloseModal).Background, 8);
            UiFactory.ExpandHitArea(AppTheme.Button(ui, content, "重新选将", 80, 335, 305, 68, AdjustRoster, BattlePalette.Mist, 26).Background, 8);
            UiFactory.ExpandHitArea(AppTheme.Button(ui, content, "返回关卡", 415, 335, 305, 68, ShowLevels, BattlePalette.Mist, 26).Background, 8);
        }

        public void PauseBattle()
        {
            if (battle == null || battle.IsRequestingTacticReward) return;
            battle.HideStoryPrep();
            battle.CloseDetails(false);
            battle.CancelGridDrag();
            if (battle.Session.StratagemAiming) battle.Session.CancelStratagemAim();
            battle.Session.FocusPoint = null;
            BattleSession session = battle.Session;
            if (session.State != BattleState.Running && session.State != BattleState.Paused && session.State != BattleState.TacticDraft) return;
            if (session.State == BattleState.Running) session.SetPaused(true);
            GameAudio.SetBattlePaused(true);
            if (modal != null) return;
            if (InDrill) { PauseDrill(session); return; }
            FastestRecord fastest = Progress.GetFastestRecord(currentLevel.Id, session.RuleVersion);
            string best = fastest == null ? "—" : BattleResultView.FormatRecordTime(fastest.ElapsedMilliseconds / 1000.0) + " · " + fastest.SpeedSummary;
            RaceRecord race = Progress.GetRaceRecord(currentLevel.Id, session.RuleVersion);
            string raceBest = race == null ? "—（全部敌将击退后建立）" : BattleResultView.FormatRecordTime(race.ElapsedMilliseconds / 1000.0);
            RectTransform content = ShowModal("推演暂停", "战斗、军饷收入与所有战场动画已暂停。\n竞速最快 " + raceBest + "\n本关个人最佳（历史参考） " + best, "Pause", 745);
            UiFactory.ExpandHitArea(AppTheme.Button(ui, content, "继续守关", 80, 235, 640, 76, ResumeBattle).Background, 8);
            UiFactory.ExpandHitArea(AppTheme.Button(ui, content, "重新推演", 80, 335, 305, 68, () => ConfirmBattleExit("重新推演", RetryBattle), BattlePalette.Mist, 26).Background, 8);
            UiFactory.ExpandHitArea(AppTheme.Button(ui, content, "返回关卡", 415, 335, 305, 68, () => ConfirmBattleExit("返回关卡", ShowLevels), BattlePalette.Mist, 26).Background, 8);
            UiFactory.ExpandHitArea(AppTheme.Button(ui, content, "声音设置", 80, 435, 640, 66, ShowAudioSettings, BattlePalette.Mist, 26).Background, 8);
            UiFactory.ExpandHitArea(AppTheme.Button(ui, content, "倍率与竞速规则", 80, 525, 305, 66, () => ShowMarchSpeedRules(false), BattlePalette.Mist, 24).Background, 8);
            UiFactory.ExpandHitArea(AppTheme.Button(ui, content, "调整阵容", 415, 525, 305, 66, () => ConfirmBattleExit("调整阵容", AdjustRoster), BattlePalette.Mist, 24).Background, 8);
            AppTheme.Label(ui, content, "进军", 80, 625, 68, 80, 26, BattlePalette.Muted);
            pauseMarchControls = new MarchSpeedControls(ui, content, 168, 625, "暂停进军倍率", ChangeMarchSpeedFromPause);
            pauseMarchControls.Refresh((int)session.Speed, AcceptsApplicationInput);
            AppTheme.Label(ui, content, "选档后仍暂停", 425, 625, 295, 80, 24, BattlePalette.Muted);
            battle.RefreshRaceHud();
        }

        private void ReturnToPause()
        {
            if (modalKind != "BattleExit") return;
            CloseModal();
            PauseBattle();
        }

        private void ConfirmBattleExit(string action, Action leave)
        {
            if (modalKind != "Pause" || battle == null || !AcceptsApplicationInput) return;
            var content = ShowModal("确认" + action + "？", "当前战斗将结束，波次、军饷和升阶进度不会保留。\n取消后仍可继续守关。", "BattleExit");
            var confirmation = modal;
            AppTheme.Button(ui, content, "取消", 80, 270, 305, 78, ReturnToPause, BattlePalette.Jade, 28);
            AppTheme.Button(ui, content, "确认" + action, 415, 270, 305, 78, () =>
            {
                if (modalKind == "BattleExit" && modal == confirmation && AcceptsApplicationInput) leave();
            }, BattlePalette.Danger, 28);
        }

        public void ShowAudioSettings()
        {
            if (audioSettings != null) return;
            if (battle != null) battle.HideStoryPrep();
            if (battle != null && battle.Session.State == BattleState.Running) PauseBattle();
            audioSettings = AudioSettingsView.Create(ui, root, CloseAudioSettings);
        }

        private void CloseAudioSettings()
        {
            Remove(audioSettings);
            audioSettings = null;
            RefreshMarchControls();
        }

        public void PauseForSystem()
        {
            if (battle == null) return;
            if (modalKind == "MarchRules")
            {
                marchRulesInterrupted = true;
                resumeAfterMarchRules = false;
                if (battle.Session.State == BattleState.Running) battle.Session.SetPaused(true);
                GameAudio.SetBattlePaused(true);
                return;
            }
            bool reading = battle.CloseDetails(false);
            battle.CloseTacticOverview();
            if (battle.Session.State == BattleState.TacticDraft)
            {
                GameAudio.SetBattlePaused(true);
                return;
            }
            if (battle.Session.State == BattleState.Running || reading && battle.Session.State == BattleState.Paused) PauseBattle();
        }

        public void SetApplicationPaused(bool paused)
        {
            applicationPaused = paused;
            if (paused) PauseForSystem();
            else if (battle != null && battle.Session.State == BattleState.TacticDraft && modal == null) GameAudio.SetBattlePaused(false);
            RefreshMarchControls();
        }
        public void SetApplicationFocused(bool focused)
        {
            applicationFocused = focused;
            if (!focused) PauseForSystem();
            else if (battle != null && battle.Session.State == BattleState.TacticDraft && modal == null) GameAudio.SetBattlePaused(false);
            RefreshMarchControls();
        }

        private void RefreshMarchControls()
        {
            if (battle == null) return;
            if (pauseMarchControls != null) pauseMarchControls.Refresh((int)battle.Session.Speed, AcceptsApplicationInput && audioSettings == null);
            battle.RefreshRaceHud();
        }

        private void ResumeBattle()
        {
            if (battle == null || !AcceptsApplicationInput) return;
            BattleState state = battle.Session.State;
            if (state != BattleState.Paused && state != BattleState.TacticDraft && !(modalKind == "Pause" && state == BattleState.Running)) return;
            CloseModal();
            if (state == BattleState.Paused) battle.Session.SetPaused(false);
            GameAudio.SetBattlePaused(false);
            GameAudio.SyncBattle(battle.Session);
        }

        public void CompleteBattle(BattleSession session)
        {
            if (battle == null || session != battle.Session || session == completedSession ||
                (session.State != BattleState.Victory && session.State != BattleState.Defeat)) return;
            completedSession = session;
            battle.HideStoryPrep();
            if (session.IsDrill) { FinishDrill(session); return; }
            lastBattleLevelId = currentLevel == null ? null : currentLevel.Id;
            lastBattlePlacements = new List<KeyValuePair<string, int>>();
            foreach (HeroUnit unit in session.Heroes)
                if (unit != null && unit.Definition != null)
                    lastBattlePlacements.Add(new KeyValuePair<string, int>(unit.Definition.Id, unit.SlotId));
            battle.CloseDetails(false);
            bool won = session.State == BattleState.Victory;
            // 战报前态在任何普通、竞速与 Meta 写入前冻结，之后回调不得再用可变会话推断历史。
            string storyLevelId = currentLevel == null ? null : currentLevel.Id;
            StorySnapshot storyBefore = CaptureStoryResultBefore(storyLevelId);
            bool ordinaryWriteFailed = false;
            string ordinaryRecordIssue = "";
            if (won)
            {
                try { Progress.RecordVersionedVictory(currentLevel.Id, session.CastleHealth,
                    session.RaceElapsedSeconds, session.SpeedMask, session.LeakedCount, session.BossBreachCount, session.RuleVersion); }
                catch (Exception) { ordinaryWriteFailed = true; ordinaryRecordIssue = "普通通关结果保存失败，请重试。"; }
            }
            RaceRecordResult raceResult = Progress.RecordRaceVictory(session.GetRaceSnapshot());
            BattleMetaSummary metaSummary = null;
            bool metaSettled = false;
            if (Meta != null)
            {
                try { metaSummary = Meta.SettleBattle(session, currentLevel); metaSettled = metaSummary != null; }
                catch (Exception ex) { Debug.LogWarning("局外军功结算异常：" + ex.Message); }
            }
            FastestRecord historicalBest = null;
            try { historicalBest = Progress.GetFastestRecord(currentLevel.Id, session.RuleVersion); }
            catch (Exception) { if (ordinaryRecordIssue.Length == 0) ordinaryRecordIssue = "普通通关历史读取失败。"; }
            StoryResultData storyResult = null;
            try
            {
                StoryDestination storyDestination;
                TryBuildStoryResult(storyLevelId, storyBefore, won, ordinaryWriteFailed, metaSettled,
                    out storyResult, out storyDestination);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("归津志战报落点异常：" + ex.Message);
                storyResult = null;
            }
            int next = CampaignLevels.IndexOf(currentLevel) + 1;
            Action continueBattle = won && next > 0 && next < CampaignLevels.Count ?
                (Action)(() => { if (Meta.MetaEnabled) BeginRecommended(CampaignLevels[next]); else ShowIntel(CampaignLevels[next]); }) : null;
            CloseModal();
            modalKind = "Result";
            Action sameFormation = !won && lastBattlePlacements.Count > 0 ? (Action)RetrySameFormation : null;
            modal = RaceResultView.Create(ui, root, database, currentLevel, session, RetryBattle,
                AdjustRoster, continueBattle, ShowLevels, raceResult, historicalBest, ordinaryRecordIssue,
                sameFormation, metaSummary, Meta, storyResult);
        }

        public void ChangeMarchSpeed(int targetSpeed)
        { ChangeMarchSpeed(targetSpeed, false); }

        private void ChangeMarchSpeedFromPause(int targetSpeed)
        { ChangeMarchSpeed(targetSpeed, true); }

        private void ChangeMarchSpeed(int targetSpeed, bool fromPause)
        {
            if (battle == null || !AcceptsApplicationInput || audioSettings != null || battle.HasDetailsOpen ||
                targetSpeed < 1 || targetSpeed > 3 || (fromPause ? modalKind != "Pause" : modal != null)) return;
            BattleSession session = battle.Session;
            if (session.State != BattleState.Preparation && session.State != BattleState.Running && session.State != BattleState.Paused) return;
            if (session.Speed == targetSpeed) return;
            session.SetSpeed(targetSpeed);
            battle.ShowMarchSpeedNotice();
            battle.RefreshRaceHud();
            if (pauseMarchControls != null) pauseMarchControls.Refresh(targetSpeed, AcceptsApplicationInput);
            if (targetSpeed > 1 && !Progress.HasReadMarchSpeedIntro) ShowMarchSpeedRules(true);
        }

        public void ShowMarchSpeedRules(bool firstRead = false)
        {
            if (battle == null || modalKind == "MarchRules") return;
            battle.HideStoryPrep();
            battle.CloseDetails(false);
            battle.CancelGridDrag();
            if (battle.Session.StratagemAiming) battle.Session.CancelStratagemAim();
            battle.Session.FocusPoint = null;
            BattleSession session = battle.Session;
            resumeAfterMarchRules = session.State == BattleState.Running;
            marchRulesInterrupted = false;
            markMarchRulesRead = firstRead;
            if (resumeAfterMarchRules) session.SetPaused(true);
            GameAudio.SetBattlePaused(session.State == BattleState.Paused);
            CloseModal(); modalKind = "MarchRules";
            modal = ui.Rect(root, "倍率规则遮罩", 0, 0, 1920, 1080);
            Image shade = AppTheme.Box(ui, modal, "遮罩", 0, 0, 1920, 1080, new Color(.02f, .09f, .07f, .72f), false); shade.raycastTarget = true; StageBleed.Attach(shade, true);
            Image rulesShadow = AppTheme.Box(ui, modal, "倍率规则投影", 468, 140, 1000, 820, new Color(0f, 0f, 0f, .42f), false);
            rulesShadow.raycastTarget = false;
            RectTransform panel = UiSkin.OrnatePanel(ui, modal, "倍率规则纸面", 460, 130, 1000, 820, true, 2.45f, true);
            Sprite rulesGrain = ui.LoadSprite("Game/UiSkin/paper_grain");
            if (rulesGrain != null)
            {
                Image grain = ui.Box(panel, "倍率宣纸肌理", 8, 8, 984, 804, new Color(1f, 1f, 1f, .14f), false);
                grain.sprite = rulesGrain; grain.preserveAspect = false; grain.raycastTarget = false;
            }
            UiPanelReveal.Attach(panel.gameObject, 0.94f, 0.16f);
            Image rulesTop = ui.Box(panel, "规则墨顶", 6, 6, 988, 110, Color.white, false);
            Sprite rulesWash = ui.LoadSprite(UiSkin.MenuHeaderWashPath);
            if (rulesWash != null) { rulesTop.sprite = rulesWash; rulesTop.preserveAspect = false; }
            else rulesTop.color = InkWash.Ink;
            ui.Box(panel, "规则顶玉条", 48, 106, 904, 1.5f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .55f), false);
            Text rulesTitle = AppTheme.Title(ui, panel, "进军倍率 · 以压力换时间", 55, 18, 890, 75, 40, InkWash.Silk);
            BattleTypography.HeroTitle(rulesTitle, 40, false);
            AppTheme.Label(ui, panel, "当前选择 " + session.Speed.ToString("0") + "× · 同关同规则共用一个竞速榜。", 55, 125, 890, 65, 27);
            AppTheme.Label(ui, panel, "提速会加快敌军移动、出兵、波间等待与计时军饷。\n我方攻击与技能速度不变，来敌更密，守关压力更高。", 55, 205, 890, 112, 28);
            AppTheme.Label(ui, panel, "竞速资格", 55, 344, 890, 50, 30, BattlePalette.Jade);
            AppTheme.Label(ui, panel, "守关成功，且全部敌将击退；普通漏兵允许。\n任意敌将突破后，仍可普通通关，本局不计竞速最快。\n只比较有效运行实秒；严格更快才刷新，倍率本身不加分。", 55, 406, 890, 160, 27);
            AppTheme.Label(ui, panel, "备战、暂停、阅读与后台不计时、不发放计时军饷。\n系统中断后需明确继续；确认说明不会替你开战。", 55, 590, 890, 90, 25, BattlePalette.Muted);
            UiButton confirm = AppTheme.Button(ui, panel, firstRead ? "明白了，继续" : "返回战场", 55, 707, 890, 76, () => CloseMarchSpeedRules(true));
            UiFactory.ExpandHitArea(confirm.Background, 10);
            confirm.Rect.name = "倍率说明确认";
            battle.RefreshRaceHud();
        }

        private void CloseMarchSpeedRules(bool confirmed)
        {
            if (modalKind != "MarchRules" || battle == null || !AcceptsApplicationInput) return;
            bool resume = resumeAfterMarchRules && !marchRulesInterrupted && AcceptsApplicationInput;
            bool interrupted = marchRulesInterrupted;
            bool saveFailed = confirmed && markMarchRulesRead && !Progress.MarkMarchSpeedIntroRead();
            resumeAfterMarchRules = false; marchRulesInterrupted = false; markMarchRulesRead = false;
            CloseModal();
            if (resume && battle.Session.State == BattleState.Paused)
            { battle.Session.SetPaused(false); GameAudio.SetBattlePaused(false); }
            else if (interrupted || battle.Session.State == BattleState.Paused) PauseBattle();
            if (saveFailed) battle.ShowMarchSpeedSaveFailure();
            battle.RefreshRaceHud();
        }

        private RectTransform ShowModal(string title, string message, string kind, float height = 470)
        {
            if (battle != null) battle.HideStoryPrep();
            CloseModal();
            modalKind = kind;
            modal = ui.Rect(root, "弹窗遮罩", 0, 0, 1920, 1080);
            Image shade = AppTheme.Box(ui, modal, "遮罩", 0, 0, 1920, 1080, new Color(.02f, .09f, .07f, .64f), false);
            shade.raycastTarget = true; StageBleed.Attach(shade, true);
            float py = height > 470 ? 210 : 290;
            Image modalShadow = AppTheme.Box(ui, modal, "弹窗投影", 568, py + 10, 800, height, new Color(0f, 0f, 0f, .42f), false);
            modalShadow.raycastTarget = false;
            RectTransform box = UiSkin.OrnatePanel(ui, modal, "弹窗", 560, py, 800, height, true, 2.45f, true);
            Sprite modalGrain = ui.LoadSprite("Game/UiSkin/paper_grain");
            if (modalGrain != null)
            {
                Image grain = ui.Box(box, "弹窗宣纸肌理", 8, 8, 784, height - 16, new Color(1f, 1f, 1f, .16f), false);
                grain.sprite = modalGrain; grain.preserveAspect = false; grain.raycastTarget = false;
            }
            UiPanelReveal.Attach(box.gameObject, 0.94f, 0.16f);
            Image modalTop = ui.Box(box, "弹窗墨顶", 6, 6, 788, 108, Color.white, false);
            Sprite modalWash = ui.LoadSprite(UiSkin.MenuHeaderWashPath);
            if (modalWash != null) { modalTop.sprite = modalWash; modalTop.preserveAspect = false; }
            else modalTop.color = InkWash.Ink;
            ui.Box(box, "弹窗顶玉条", 48, 104, 704, 1.5f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .55f), false);
            for (int side = -1; side <= 1; side += 2)
            {
                float dx = 400 + side * 195;
                ui.Box(box, "弹窗菱饰", dx - 4, 50, 8, 8, InkWash.Gold, false).rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
                ui.Box(box, "弹窗金线", side < 0 ? dx - 92 : dx + 10, 53, 82, 1.5f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .65f), false);
            }
            Text modalTitle = AppTheme.Title(ui, box, title, 60, 16, 680, 76, 44, InkWash.Silk, TextAnchor.MiddleCenter);
            BattleTypography.HeroTitle(modalTitle, 44, false);
            AppTheme.Label(ui, box, message, 60, 118, 680, 108, 25, BattlePalette.Ink, TextAnchor.MiddleCenter);
            return box;
        }

        private void CloseModal() { CloseAudioSettings(); Remove(modal); modal = null; modalKind = null; pauseMarchControls = null; }

        private static void Remove(RectTransform target)
        {
            if (target == null) return;
            target.gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(target.gameObject);
            else UnityEngine.Object.DestroyImmediate(target.gameObject);
        }

        public void Dispose()
        {
            CloseStory();
            CloseModal();
            InDrill = false;
            if (battle != null) { battle.Dispose(); battle = null; }
            Remove(page); page = null;
            PageKind = "Closed";
            GameAudio.SetBattlePaused(true);
        }
    }
}

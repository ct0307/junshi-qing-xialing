using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 平台入口只负责屏幕、资源与系统事件；页面和会话交给 GameFlow。
    public sealed class YanyiGame : MonoBehaviour
    {
        private UiFactory ui;
        private RectTransform logicalRoot;
        private RectTransform errorPage;
        private Image bleedPaper;
        private Image bleedMountains;
        private Image bleedHubTent;
        private UiSceneCurtain sceneCurtain;
        private GameFlow flow;
        private TrioStage trio;
        private EndlessStage endless;
        private PvpStage pvp;
        private GameDatabase activeDatabase;
        private bool endlessAppPaused, endlessAppUnfocused;
        private Rect lastSafeArea;
        private int lastWidth;
        private int lastHeight;

#if YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR && !YANYI_TRIO
        // 只有显式请求包内检查的无界面进程使用内存档，正常启动仍走原迁移和存储路径。
        private bool checkStoryPreview;
        private bool checkEndlessRc1;
        private EndlessStorage checkEndlessStorage;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
#if UNITY_EDITOR
            // 自动播放检查使用隔离服务，避免创建真实玩家流程和偏好存储。
            if (UnityEditor.SessionState.GetBool("yanyi.audio.playback.active", false)) return;
#endif
            if (UnityEngine.Object.FindAnyObjectByType<YanyiGame>() != null) return;
            new GameObject("演义沙盘").AddComponent<YanyiGame>();
        }

        private void Awake()
        {
#if YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR && !YANYI_TRIO
            checkStoryPreview = Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-checkStoryPreview") >= 0;
            checkEndlessRc1 = Application.isBatchMode && (Array.IndexOf(Environment.GetCommandLineArgs(), "-checkEndlessRC1") >= 0 ||
                Array.IndexOf(Environment.GetCommandLineArgs(), "-checkReleaseRC1") >= 0 ||
                Array.IndexOf(Environment.GetCommandLineArgs(), "-checkReleaseRC8") >= 0 ||
                Array.IndexOf(Environment.GetCommandLineArgs(), "-checkReleaseLatest") >= 0);
            if (checkEndlessRc1)
            {
                var scratch = new Dictionary<string, string>();
                checkEndlessStorage = new EndlessStorage((key, fallback) =>
                {
                    string value;
                    return scratch.TryGetValue(key, out value) ? value : fallback;
                }, (key, value) => scratch[key] = value, () => { });
                BattleView.SuppressStratagemHintPersistence = true;
                BattleView.SuppressOnboardingPersistence = true;
            }
            if (!checkStoryPreview && !checkEndlessRc1) LegacyPreferences.Migrate();
#elif !YANYI_TRIO
            LegacyPreferences.Migrate();
#endif
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
#if YANYI_TRIO
            GameAudio.Initialize(gameObject, new AudioPreferences(PlayerPrefs.GetInt, (key, value) => { }, () => { }));
#elif YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (checkStoryPreview || checkEndlessRc1)
                GameAudio.Initialize(gameObject, new AudioPreferences((key, fallback) => fallback, (key, value) => { }, () => { }));
            else GameAudio.Initialize(gameObject);
#else
            GameAudio.Initialize(gameObject);
#endif
            ui = new UiFactory();
            Canvas canvas = new GameObject("界面画布", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            Image background = ui.Box(canvas.transform, "安全区背景", 0, 0, 1, 1, BattlePalette.Silk, false);
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            background.rectTransform.offsetMin = background.rectTransform.offsetMax = Vector2.zero;
            bleedPaper = CreateEnvelopeBleed(background.transform, "出血宣纸肌理", "Game/UiSkin/paper_grain", Color.white);
            bleedMountains = CreateEnvelopeBleed(background.transform, "出血远山淡墨", UiSkin.MainCoverArtPath, Color.white)
                ?? CreateEnvelopeBleed(background.transform, "出血远山淡墨", "Game/UiSkin/cover_mountain_wash", new Color(1, 1, 1, .92f));
            if (bleedMountains != null) bleedMountains.gameObject.SetActive(false);
            bleedHubTent = CreateEnvelopeBleed(background.transform, "出血帅帐全景", UiSkin.HubCommandTentBg, Color.white);
            if (bleedHubTent != null) bleedHubTent.gameObject.SetActive(false);
            logicalRoot = ui.Rect(canvas.transform, "1920逻辑画布", 0, 0, 1920, 1080);
            sceneCurtain = UiSceneCurtain.Attach(ui, canvas.transform);
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
                new GameObject("触控事件", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform);
            FitSafeArea();
            LoadContent();
        }

        private void LoadContent()
        {
            if (flow != null) { flow.Dispose(); flow = null; }
            if (errorPage != null)
            {
                errorPage.gameObject.SetActive(false);
                Destroy(errorPage.gameObject);
                errorPage = null;
            }
            try
            {
                TextAsset json = Resources.Load<TextAsset>("Game/database-meta")
                    ?? Resources.Load<TextAsset>("Game/database-roguelite")
                    ?? Resources.Load<TextAsset>("Game/database-expansion")
                    ?? Resources.Load<TextAsset>("Game/database-relief")
                    ?? Resources.Load<TextAsset>("Game/database-topology");
                if (json == null) throw new InvalidOperationException("未找到新版配置，请先运行内容生成。");
                GameDatabase database = JsonUtility.FromJson<GameDatabase>(json.text);
                if (database == null) throw new InvalidOperationException("关卡配置读取失败。");
                activeDatabase = database;
                List<string> issues = CatalogValidator.Validate(database);
                if (issues.Count > 0) throw new InvalidOperationException(string.Join("\n", issues.ToArray()));
#if YANYI_TRIO
                trio = new TrioStage(ui, logicalRoot, database);
                Debug.Log("TrioB7 开局就绪");
#else
                GameProgress progress = new GameProgress(
                    (key, fallback) => PlayerPrefs.GetInt(key, fallback),
                    (key, value) => PlayerPrefs.SetInt(key, value), PlayerPrefs.Save);
                IMetaStorage storage = new PlayerPrefsMetaStorage();
#if YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR
                if (checkStoryPreview || checkEndlessRc1)
                {
                    progress = new GameProgress((key, fallback) => fallback, (key, value) => { }, () => { });
                    storage = new InMemoryMetaStorage();
                }
#endif
                MetaProfileService metaService = new MetaProfileService(storage, database, progress);
                flow = new GameFlow(ui, logicalRoot, database, progress, metaService);
                flow.OnOpenEndless = OpenEndlessV1;
                flow.OnOpenPvp = OpenPvpStage;
                Debug.Log("EndlessV1 与 PvpBowang 入口已就绪");
#if YANYI_STORY_V1 && !YANYI_TRIO
                // 归津志只在独立剧情标记下尝试接入；任何内容或解析异常都在局部关闭，不触发启动错误页。
                try
                {
                    if (flow.Meta != null && flow.Meta.MetaEnabled)
                        flow.InitializeStory(StoryCatalog.Load(database));
                }
                catch (Exception storyException)
                {
                    Debug.LogWarning("归津志初始化未启用：" + storyException.Message);
                }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                if (checkStoryPreview)
                {
                    flow.ShowMainMenu();
                    bool ok = flow.StoryEnabled && flow.StoryContent.PreviewOnly && flow.StoryContent.ChapterCount == 5
                        && flow.OpenStoryFromHub() && flow.StoryPageId == "prologue";
                    flow.CloseStory();
                    ok = ok && flow.TryOpenStory("huangjin", false);
                    flow.CloseStory();
                    foreach (string hidden in new[] { "hulao", "guandu", "chibi", "finale", "ending", "extra" })
                        ok = ok && !flow.TryOpenStory(hidden, false);
                    Debug.Log(ok ? "StoryV1 preview OK: memory, prologue, huangjin, 6 hidden" : "StoryV1 preview FAILED");
                    Application.Quit(ok ? 0 : 1);
                    return;
                }
#endif
#endif
                flow.PageChanged += HandlePageChanged;
                SyncBleedBackdrop(flow.PageKind);
#if YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR
                if (checkEndlessRc1) RunEndlessSmoke();
#endif
#endif
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
#if YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR && !YANYI_TRIO
                if (checkStoryPreview || checkEndlessRc1) { Application.Quit(1); return; }
#endif
                SyncBleedBackdrop("Error");
                errorPage = ContentErrorView.Create(ui, logicalRoot, exception.Message, LoadContent);
            }
        }

        private Image CreateEnvelopeBleed(Transform parent, string name, string resourcePath, Color tint)
        {
            Sprite sprite = ui.LoadSprite(resourcePath);
            if (sprite == null) return null;
            Image image = ui.Box(parent, name, 0, 0, 1, 1, tint, false);
            image.sprite = sprite;
            image.preserveAspect = false;
            RectTransform rt = image.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            AspectRatioFitter fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = sprite.rect.height > 0 ? sprite.rect.width / sprite.rect.height : 16f / 9f;
            return image;
        }

        private void HandlePageChanged(string pageKind)
        {
            SyncBleedBackdrop(pageKind);
            if (sceneCurtain != null) sceneCurtain.Trigger();
        }

        private void SyncBleedBackdrop(string pageKind)
        {
            if (bleedPaper != null) bleedPaper.gameObject.SetActive(true);
            bool metaHubActive = pageKind == "Main" && flow != null && flow.Meta != null && flow.Meta.MetaEnabled && bleedHubTent != null;
            if (bleedHubTent != null) bleedHubTent.gameObject.SetActive(metaHubActive);
            if (bleedMountains != null) bleedMountains.gameObject.SetActive(pageKind == "Title" || (pageKind == "Main" && !metaHubActive));
        }

        private void FitSafeArea()
        {
            SafeAreaLayout.Apply(logicalRoot, Screen.width, Screen.height, Screen.safeArea);
            lastSafeArea = Screen.safeArea;
            lastWidth = Screen.width;
            lastHeight = Screen.height;
        }

#if YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR && !YANYI_TRIO
        private void RunEndlessSmoke()
        {
            PressSmokeButton("启动进入大厅");
            string[] args = Environment.GetCommandLineArgs();
            bool rc8 = Array.IndexOf(args, "-checkReleaseRC8") >= 0;
            bool latest = Array.IndexOf(args, "-checkReleaseLatest") >= 0;
            if (rc8 || latest || Array.IndexOf(args, "-checkReleaseRC1") >= 0)
            {
                if (Application.version != "1.0.0" || !flow.StoryEnabled || flow.StoryContent.PreviewOnly ||
                    flow.StoryContent.ChapterCount != 5 || flow.CampaignLevels.Count != 5 ||
                    activeDatabase.Heroes.Count != 44 || activeDatabase.TacticCards.Count != 28)
                    throw new InvalidOperationException("整合版版本或全量内容不符");
                PressSmokeButton("StoryHub");
                if (!flow.StoryOpen || flow.StoryPageId != "prologue") throw new InvalidOperationException("归津志序章未开启");
                flow.HandleBack();
                if (flow.StoryOpen) throw new InvalidOperationException("归津志未关闭");
                CheckHubPage("大厅山河舆图", "Levels");
                CheckHubPage("主菜单军功簿", "MetaAchievements");
                CheckHubPage("主菜单军略", "MetaDoctrine");
                Debug.Log("整合实包通过：1.0.0、归津志整卷、五关、44 将、28 军策、军功簿、军略阵图");
            }
            PressSmokeButton("无尽演武");
            if (endless == null || !endless.InLobby || !flow.StoryEnabled) throw new InvalidOperationException("正式版入口或剧情加载失败");
            PressSmokeButton("新开一局");
            if (endless.Session.Endless.PoolSize != 15 || endless.Session.Endless.Opening.Count != 3)
                throw new InvalidOperationException("包内名册或三选一失败");
            PressSmokeButton("招募_" + endless.Session.Endless.Opening[0]);
            for (int i = 0; i < 120; i++) endless.Step(1f / 30);
            if (endless.Session.State != BattleState.Running || endless.Session.Endless.Roster.Count != 1)
                throw new InvalidOperationException("开局失败");
            if (flow.PageKind != "Endless" || Array.Exists(logicalRoot.GetComponentsInChildren<Button>(),
                button => button.name == "主菜单名将录" || button.name == "大厅出征"))
                throw new InvalidOperationException("战场仍有可点击的帅帐按钮");
            var session = endless.Session;
            var draft = session.Endless;
            if (rc8 || latest)
            {
                int expectedRev = EndlessDraft.V2CombatRevision;
                string expectedVer = EndlessDraft.V2ConfigVersionRc10;
                string tag = latest ? "RC10/Latest" : "RC8";
                if (!session.AutoEndless || draft.RulesVersion != 8 || draft.CombatRevision != expectedRev ||
                    draft.ConfigVersion != expectedVer || endless.V2LoadedSignatureSpriteCount != 45)
                    throw new InvalidOperationException("实包未启用 " + tag + "（期望 rev" + expectedRev + "/" + expectedVer + "，实际 rev" + draft.CombatRevision + "/" + draft.ConfigVersion + "）或武将特效不完整");
                PressSmokeButton("同步");
                if (endless.V2SpeedFactor != 1.5f) throw new InvalidOperationException("倍速切换失败");
                PressSmokeButton("暂停");
                PressSmokeButton("继续守关");
                PressSmokeButton("暂停");
                PressSmokeButton("重新选将");
                PressSmokeButton("确认重开");
                if (endless.Mode != 1 || endless.Session.Endless.Funds != 140) throw new InvalidOperationException("实包重开失败");
                PressSmokeButton("返回帅帐");
                if (endless != null || flow.PageKind != "Main") throw new InvalidOperationException("实包返回失败");
                CheckHubPage("主菜单名将录", "MetaRoster");
                PressSmokeButton("无尽演武");
                if (endless == null || !endless.InLobby) throw new InvalidOperationException("实包无法再进无尽");
                if (latest)
                {
                    PressSmokeButton("演练试招");
                    PressSmokeButton("归津夜战");
                    var night = endless.Session;
                    if (night.CurrentWave != 6 || night.Endless.Roster.Count != 3 || night.CastleHealth != 30)
                        throw new InvalidOperationException("归津试玩未能从第六波接手");
                    PressSmokeButton("军令");
                    for (int i = 0; i < 450 && night.Rc7FocusEnemyId == 0; i++) endless.Step(1f / 30);
                    if (night.Rc7FocusEnemyId == 0) throw new InvalidOperationException("归津军令未集火");
                    PressSmokeButton("军令");
                    if (night.Rc7FocusEnemyId != 0) throw new InvalidOperationException("归津军令未撤销");
                    PressSmokeButton("暂停");
                    PressSmokeButton("重新选将");
                    PressSmokeButton("确认重开");
                    if (endless.Session == night || endless.Session.CurrentWave != 6)
                        throw new InvalidOperationException("归津重开失败");
                    PressSmokeButton("暂停");
                    Debug.Log("归津夜战实包通过：三将、集火、撤令、暂停、重开");
                PressSmokeButton("返回帅帐");
                PressSmokeButton("无尽演武");
                PressSmokeButton("演练试招");
                PressSmokeButton("觉醒试招");
                foreach (int id in new[] { 0,1,5,7, 3,4,6,8, 2,9,10,12, 11,13,14 })
                for (int route = 1; route <= 2; route++)
                {
                    int tab = id==3 || id==4 || id==6 || id==8 ? 1 :
                        id==2 || id==9 || id==10 || id==12 ? 2 : id==11 || id==13 || id==14 ? 3 : 0;
                    if (tab>0) PressSmokeButton("试招分组_"+tab);
                    PressSmokeButton("招募_" + id);
                    PressSmokeButton("觉醒_" + route);
                    for (int step = 0; step < 60; step++)
                    {
                        endless.Step(1f / 30f);
                        if (latest && tab>0 && step==16)
                        {
                            var batch = logicalRoot.GetComponentsInChildren<Image>();
                            if (!Array.Exists(batch, x=>x.name=="守将_"+id && x.enabled && x.sprite && x.sprite.texture.name=="Step"+id)
                                || !Array.Exists(batch,x=>x.name=="归津魂纹" && x.enabled && x.sprite && x.sprite.texture.name=="BranchArts"))
                                throw new InvalidOperationException("新将试招造型缺失 "+id+"/"+route);
                        }
                        if (latest && id == 0 && step == 16)
                        {
                            var images = logicalRoot.GetComponentsInChildren<Image>();
                            if (!Array.Exists(images,x => x.name == "守将_0" && x.sprite && x.sprite.texture.name == "GuanAscended") ||
                                !Array.Exists(images,x => x.name == "归津魂纹" && x.enabled && x.sprite &&
                                    x.sprite.texture.name == "GuanDragon" && (x.sprite.rect.width > x.sprite.rect.height*2) == (route == 1)))
                                throw new InvalidOperationException("关羽龙魂实包验证失败 " + route);
                            Debug.Log("关羽觉醒实包通过 " + route);
                        }
                        if (!latest || id != 1 || route != 2 || (step != 5 && step != 19 && step != 38)) continue;
                        bool casting = step == 19;
                        var visible = logicalRoot.GetComponentsInChildren<Image>();
                        if (!Array.Exists(visible, x => x.name == "白马虚影" && x.enabled && x.sprite &&
                            x.sprite.texture.name == "WhiteSteed" && x.sprite.rect.width > x.sprite.rect.height &&
                            !x.raycastTarget && x.color.a > .3f && x.color.a < .9f &&
                            (casting ? x.color.a >= .54f : x.color.a <= .51f)))
                            throw new InvalidOperationException("赵云白马虚影实包验证失败 " + step);
                        if (step == 38) Debug.Log("白马虚影实包通过，待机、七进七出显形、回淡");
                    }
                    if (endless.Session.CurrentWave != 6 || endless.Session.Endless.Awaken[id] != route ||
                        endless.Session.EndlessCasts[id] < 1) throw new InvalidOperationException("觉醒试招实包验证失败");
                    PressSmokeButton("暂停");
                    if (id == 14 && route == 2) break;
                    PressSmokeButton("重新选将");
                    PressSmokeButton("确认重开");
                }
                Debug.Log("觉醒试招实包通过，十五将三十路选将、觉醒、攻击和重开");
                }
                PressSmokeButton("返回帅帐");
                if (endless != null || flow.PageKind != "Main") throw new InvalidOperationException("实包退出失败");
                Debug.Log("Release " + tag + " player OK: story5, campaign5, roster44, tactics28, rules8 rev" + expectedRev + ", vfx45, battle, pause, restart, return");
                Application.Quit(0);
                return;
            }
            if (!session.AutoEndless || draft.RulesVersion != 6) throw new InvalidOperationException("实包未启用新规则");
            PressSmokeButton("同步");
            int steps = session.SimulationSteps;
            for (int i = 0; i < 30; i++) endless.Step(1f / 30);
            if (session.SimulationSteps - steps != 45) throw new InvalidOperationException("实包二倍速异常");
            for (int i = 0; i < draft.WakeRank; i++)
            {
                for (int frame = 0; frame < 3000 && draft.Funds < draft.StudyPrice && session.State == BattleState.Running; frame++)
                    endless.Step(1f / 30);
                PressSmokeButton("强化");
                PressSmokeButton("强化_" + draft.Offers.Find(draft.IsLegal));
            }
            PressSmokeButton("觉醒_2");
            if (endless.Mode != 9 || draft.Awaken[draft.Roster[0]] != 2) throw new InvalidOperationException("实包觉醒失败");
            PressSmokeButton("返回战场");
            Debug.Log("Endless V1.2 player OK: rules6, 2x, 4 upgrades, awaken B");
            PressSmokeButton("暂停");
            PressSmokeButton("重新选将");
            PressSmokeButton("确认重开");
            if (endless.Mode != 1 || endless.Session.Endless.Funds != 200) throw new InvalidOperationException("实包重开失败");
            PressSmokeButton("返回帅帐");
            if (endless != null || flow.PageKind != "Main") throw new InvalidOperationException("实包未返回普通帅帐");
            PressSmokeButton("主菜单名将录");
            PressSmokeButton("名将录返回");
            PressSmokeButton("无尽演武");
            if (endless == null || !endless.InLobby) throw new InvalidOperationException("名将录返回后无法再进无尽演武");
            PressSmokeButton("返回帅帐");
            Debug.Log("无尽战场隔离、名将录返回和再次进入通过");
            Debug.Log("Endless RC1 player OK: title, hub, roster15, opening, battle, pause, restart, return, story preserved");
            Application.Quit(0);
        }
        private void CheckHubPage(string button, string page)
        {
            PressSmokeButton(button);
            if (flow.PageKind != page) throw new InvalidOperationException("未进入指定页面 " + page);
            flow.HandleBack();
            if (flow.PageKind != "Main") throw new InvalidOperationException("未返回帅帐 " + page);
        }
        private void PressSmokeButton(string id)
        {
            var buttons = logicalRoot.GetComponentsInChildren<Button>(true);
            for (int i = buttons.Length - 1; i >= 0; i--)
                if (buttons[i].name == id && buttons[i].gameObject.activeInHierarchy && buttons[i].interactable)
                { buttons[i].onClick.Invoke(); return; }
            throw new InvalidOperationException("实包未找到入口：" + id);
        }
#endif

        private void OpenEndlessV1()
        {
            if (endless != null || activeDatabase == null) return;
            EndlessStorage storage = null;
#if YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR && !YANYI_TRIO
            storage = checkEndlessStorage;
#endif
            // 仅内存自检固定种子，玩家仍由舞台随机开局。
            int seed = storage != null ? 680 : 0;
            endless = new EndlessStage(ui, logicalRoot, activeDatabase, storage ?? EndlessStorage.PlayerPrefsStore(), CloseEndlessV1, false, seed);
            if (sceneCurtain != null) sceneCurtain.Trigger();
        }
        private void CloseEndlessV1()
        {
            if (endless != null) { endless.Dispose(); endless = null; }
            if (flow != null) flow.ShowMainMenu();
            if (sceneCurtain != null) sceneCurtain.Trigger();
        }
        private void OpenPvpStage()
        {
            if (pvp != null || activeDatabase == null) return;
            pvp = new PvpStage(ui, logicalRoot, activeDatabase, ClosePvpStage, 101, flow != null ? flow.Meta : null);
            if (sceneCurtain != null) sceneCurtain.Trigger();
        }
        private void ClosePvpStage()
        {
            if (pvp != null) { pvp.Dispose(); pvp = null; }
            if (flow != null) flow.ShowMainMenu();
            if (sceneCurtain != null) sceneCurtain.Trigger();
        }
        private void Update()
        {
            if (lastWidth != Screen.width || lastHeight != Screen.height || lastSafeArea != Screen.safeArea) FitSafeArea();
            if (flow != null) flow.Tick(Mathf.Min(0.1f, Mathf.Max(0f, Time.unscaledDeltaTime)));
            if (trio != null) trio.UpdatePlayer();
            if (endless != null) endless.UpdatePlayer();
            if (pvp != null) pvp.UpdatePlayer();
            if (Input.GetKeyDown(KeyCode.Escape)) HandleBack();
        }

        public void HandleBack() { if (trio != null) trio.Back(); else if (endless != null) endless.Back(); else if (pvp != null) pvp.Back(); else if (flow != null) flow.HandleBack(); }
        public void HandleApplicationPause(bool paused)
        {
            endlessAppPaused = paused;
            if (paused && trio != null) trio.Suspend();
            if (endless != null) endless.SetAppSuspended(endlessAppPaused || endlessAppUnfocused);
            if (flow != null) flow.SetApplicationPaused(paused);
            GameAudio.SetApplicationPaused(paused);
        }
        public void HandleApplicationFocus(bool focused)
        {
            endlessAppUnfocused = !focused;
            if (!focused && trio != null) trio.Suspend();
            if (endless != null && !endless.IsEndlessV2) endless.SetAppSuspended(endlessAppPaused || endlessAppUnfocused);
            if (flow != null) flow.SetApplicationFocused(focused);
            GameAudio.SetApplicationFocused(focused);
        }
        private void OnApplicationPause(bool paused) { HandleApplicationPause(paused); }
        private void OnApplicationFocus(bool focused) { HandleApplicationFocus(focused); }
        private void OnDestroy() { if (trio != null) trio.Dispose(); if (endless != null) endless.Dispose(); if (pvp != null) pvp.Dispose(); if (flow != null) { flow.Dispose(); flow = null; } if (ui != null) ui.ReleaseArt(); }
    }
}

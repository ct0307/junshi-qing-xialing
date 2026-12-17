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
        private GameFlow flow;
        private TrioStage trio;
        private Rect lastSafeArea;
        private int lastWidth;
        private int lastHeight;

#if YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR && !YANYI_TRIO
        // 只有显式请求包内检查的无界面进程使用内存档，正常启动仍走原迁移和存储路径。
        private bool checkStoryPreview;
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
            if (!checkStoryPreview) LegacyPreferences.Migrate();
#elif !YANYI_TRIO
            LegacyPreferences.Migrate();
#endif
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
#if YANYI_TRIO
            GameAudio.Initialize(gameObject, new AudioPreferences(PlayerPrefs.GetInt, (key, value) => { }, () => { }));
#elif YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (checkStoryPreview)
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
                if (checkStoryPreview)
                {
                    progress = new GameProgress((key, fallback) => fallback, (key, value) => { }, () => { });
                    storage = new InMemoryMetaStorage();
                }
#endif
                MetaProfileService metaService = new MetaProfileService(storage, database, progress);
                flow = new GameFlow(ui, logicalRoot, database, progress, metaService);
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
                flow.PageChanged += SyncBleedBackdrop;
                SyncBleedBackdrop(flow.PageKind);
#endif
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
#if YANYI_STORY_V1 && UNITY_STANDALONE_WIN && !UNITY_EDITOR && !YANYI_TRIO
                if (checkStoryPreview) { Application.Quit(1); return; }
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

        private void Update()
        {
            if (lastWidth != Screen.width || lastHeight != Screen.height || lastSafeArea != Screen.safeArea) FitSafeArea();
            if (flow != null) flow.Tick(Time.unscaledDeltaTime);
            if (trio != null) trio.UpdatePlayer();
            if (Input.GetKeyDown(KeyCode.Escape)) HandleBack();
        }

        public void HandleBack() { if (trio != null) trio.Back(); else if (flow != null) flow.HandleBack(); }
        public void HandleApplicationPause(bool paused)
        {
            if (paused && trio != null) trio.Suspend();
            if (flow != null) flow.SetApplicationPaused(paused);
            GameAudio.SetApplicationPaused(paused);
        }
        public void HandleApplicationFocus(bool focused)
        {
            if (!focused && trio != null) trio.Suspend();
            if (flow != null) flow.SetApplicationFocused(focused);
            GameAudio.SetApplicationFocused(focused);
        }
        private void OnApplicationPause(bool paused) { HandleApplicationPause(paused); }
        private void OnApplicationFocus(bool focused) { HandleApplicationFocus(focused); }
        private void OnDestroy() { if (trio != null) trio.Dispose(); if (flow != null) { flow.Dispose(); flow = null; } }
    }
}

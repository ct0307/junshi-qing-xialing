using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

public static class YanyiBuild
{
    private const string ScenePath = "Assets/Scenes/Bootstrap.unity";

    [InitializeOnLoadMethod]
    private static void ScheduleSetup()
    {
        if (!File.Exists(ScenePath)) EditorApplication.delayCall += PrepareProject;
    }

    [MenuItem("军师请下令/准备工程")]
    public static void PrepareProject()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += PrepareProject;
            return;
        }
        Directory.CreateDirectory("Assets/Scenes");
        if (!File.Exists(ScenePath))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = BattlePalette.Silk;
            camera.orthographic = true;
            cameraObject.AddComponent<AudioListener>();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.companyName = "演义沙盘课程项目";
        PlayerSettings.productName = "军师请下令";
        AppIconSetup.Apply();
        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.Android.bundleVersionCode = 10000;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.course.yanyisandpan");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
        PlayerSettings.colorSpace = ColorSpace.Gamma;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
        // JsonUtility读取纯字段配置；此阶段保守保留规则程序集。
        AssetDatabase.SaveAssets();
        Debug.Log("军师请下令工程设置完成");
    }

    [MenuItem("军师请下令/验证配置")]
    public static void VerifyProject()
    {
        PrepareProject();
        LegacyPreferencesChecks.Verify();
        UiAudioChecks.Verify();
        var source = Resources.Load<TextAsset>("Game/database");
        if (source == null) throw new InvalidOperationException("未找到Game/database.json，请先生成内容");
        var database = JsonUtility.FromJson<GameDatabase>(source.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count != 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        if (Resources.Load<Font>("Game/Fonts/Chinese") == null)
            throw new InvalidOperationException("未找到可分发的中文字体");
        foreach (var hero in database.Heroes)
            if (Resources.Load<Texture2D>(hero.SpriteId) == null)
                throw new InvalidOperationException("人物素材缺失：" + hero.Id);
        foreach (var level in database.Levels)
            if (Resources.Load<Texture2D>(level.MapResource) == null)
                throw new InvalidOperationException("地图素材缺失：" + level.Id);
        UiTypographyChecks.Verify(database);
        UiBattleLayoutChecks.Verify(database);
        UiBattleFeedbackChecks.Verify();
        UiBattlePlacementChecks.Verify();
        UiSafeAreaChecks.Verify();
        var recordChecks = new GameObject("最快记录流程验证", typeof(RectTransform), typeof(Canvas));
        try
        {
            RectTransform checkRoot = (RectTransform)recordChecks.transform;
            checkRoot.pivot = new Vector2(0, 1); checkRoot.sizeDelta = new Vector2(1920, 1080);
            UiFastestRecordChecks.Run(new UiFactory(), checkRoot, database);
        }
        finally { UnityEngine.Object.DestroyImmediate(recordChecks); }
        Debug.Log("配置验证通过：" + database.Heroes.Count + "位人物，" + database.Levels.Count + "张地图");
    }

    [MenuItem("军师请下令/构建Android APK")]
    public static void BuildAndroid()
    { BuildAndroidTo("Builds/Android"); }

    public static void BuildAndroidFactionArmy()
    { BuildAndroidTo("Builds/FactionArmy-20261112/Android"); }

    public static void BuildAndroidRace()
    { BuildAndroidTo("Builds/Race-20261119/Android"); }

    public static void BuildAndroidSensation()
    { BuildAndroidTo("Builds/Sensation-20261119/Android"); }

    public static void BuildAndroidRelief()
    {
        var reliefAsset = Resources.Load<TextAsset>("Game/database-relief");
        if (reliefAsset == null) throw new InvalidOperationException("未找到 Game/database-relief.json");
        var reliefDb = JsonUtility.FromJson<GameDatabase>(reliefAsset.text);
        var errors = CatalogValidator.Validate(reliefDb);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        BuildAndroidTo("Builds/Relief-20261202/Android");
    }

    private static void BuildAndroidTo(string output, bool reviewBuild = false, bool story = false, int versionCode = 10000)
    {
        VerifyProject();
        GameAssetImporter.VerifyAndReimportAndroid();
        var androidRoot = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/AndroidPlayer");
        var sdk = Path.Combine(androidRoot, "SDK");
        var ndk = Path.Combine(androidRoot, "NDK");
        var jdk = Path.Combine(androidRoot, "OpenJDK");
        if (!reviewBuild)
        {
            if (Directory.Exists(sdk)) EditorPrefs.SetString("AndroidSdkRoot", sdk);
            if (Directory.Exists(ndk)) EditorPrefs.SetString("AndroidNdkRootR16b", ndk);
            if (Directory.Exists(jdk)) EditorPrefs.SetString("JdkPath", jdk);
        }
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        Directory.CreateDirectory(output);
        bool previousStrip = PlayerSettings.stripEngineCode;
        int previousCode = PlayerSettings.Android.bundleVersionCode;
        try
        {
            PlayerSettings.Android.bundleVersionCode = versionCode;
            // 本版运行时动态创建 uGUI 组件，裁剪会在 Android 上触发大量 class ID 115 报错。
            if (reviewBuild) PlayerSettings.stripEngineCode = false;
            BuildAndCheck(Path.Combine(output, "YanyiSandpan.apk"), BuildTarget.Android, story: story);
        }
        finally
        {
            PlayerSettings.Android.bundleVersionCode = previousCode;
            if (reviewBuild) PlayerSettings.stripEngineCode = previousStrip;
        }
    }

    [MenuItem("军师请下令/构建Windows试玩版")]
    public static void BuildWindows()
    {
        VerifyProject();
        Directory.CreateDirectory("Builds/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsJade()
    {
        VerifyProject();
        Directory.CreateDirectory("Builds/JadeApp-20261112/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/JadeApp-20261112/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsExperience()
    {
        VerifyProject();
        Directory.CreateDirectory("Builds/CombatExperience-20261112/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/CombatExperience-20261112/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    private static void BuildAndCheck(string output, BuildTarget target, bool trio = false, bool story = false)
    {
        if (trio && story) throw new InvalidOperationException("三将与剧情编译标记不能同时启用");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath }, locationPathName = output,
            target = target, options = BuildOptions.None
        };
        if (trio) options.extraScriptingDefines = new[] { "YANYI_TRIO" };
        if (story) options.extraScriptingDefines = new[] { "YANYI_STORY_V1" };
        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("构建失败：" + report.summary.result + "，错误" + report.summary.totalErrors);
        Debug.Log("构建成功：" + Path.GetFullPath(output) + "，大小" + report.summary.totalSize);
    }

    public static void BuildWindowsFactionArmy()
    {
        VerifyProject();
        Directory.CreateDirectory("Builds/FactionArmy-20261112/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/FactionArmy-20261112/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsRace()
    {
        VerifyProject();
        Directory.CreateDirectory("Builds/Race-20261119/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/Race-20261119/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsSensation()
    {
        VerifyProject();
        Directory.CreateDirectory("Builds/Sensation-20261119/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/Sensation-20261119/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsMapTopology()
    {
        VerifyProject();
        var database = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-topology").text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        Directory.CreateDirectory("Builds/MapTopology-20261126/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/MapTopology-20261126/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsUiRedesign()
    {
        VerifyProject();
        var database = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-topology").text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        Directory.CreateDirectory("Builds/UiRedesign-20261201/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/UiRedesign-20261201/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsRelief()
    {
        VerifyProject();
        var reliefAsset = Resources.Load<TextAsset>("Game/database-relief");
        if (reliefAsset == null) throw new InvalidOperationException("未找到 Game/database-relief.json");
        var database = JsonUtility.FromJson<GameDatabase>(reliefAsset.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        Directory.CreateDirectory("Builds/Relief-20261202/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/Relief-20261202/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsMobileUpgrade()
    {
        VerifyProject();
        var reliefAsset = Resources.Load<TextAsset>("Game/database-relief");
        if (reliefAsset == null) throw new InvalidOperationException("未找到 Game/database-relief.json");
        var database = JsonUtility.FromJson<GameDatabase>(reliefAsset.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        Directory.CreateDirectory("Builds/MobileUpgrade-20261208/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/MobileUpgrade-20261208/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildAndroidMobileUpgrade()
    {
        var reliefAsset = Resources.Load<TextAsset>("Game/database-relief");
        if (reliefAsset == null) throw new InvalidOperationException("未找到 Game/database-relief.json");
        var reliefDb = JsonUtility.FromJson<GameDatabase>(reliefAsset.text);
        var errors = CatalogValidator.Validate(reliefDb);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        BuildAndroidTo("Builds/MobileUpgrade-20261208/Android");
    }

    public static void BuildAndroidScrollUI()
    {
        BuildScrollUI("Builds/ScrollUI-20261213/Android", false);
    }

    public static void BuildAndroidScrollUIReview()
    {
        BuildScrollUI("Builds/ScrollUI-20261214/Review", true);
    }

    private static void BuildScrollUI(string output, bool reviewBuild)
    {
        var reliefAsset = Resources.Load<TextAsset>("Game/database-relief");
        if (reliefAsset == null) throw new InvalidOperationException("未找到 Game/database-relief.json");
        var reliefDb = JsonUtility.FromJson<GameDatabase>(reliefAsset.text);
        var errors = CatalogValidator.Validate(reliefDb);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        BuildAndroidTo(output, reviewBuild);
    }

    public static void BuildWindowsExpansion()
    {
        VerifyProject();
        var expAsset = Resources.Load<TextAsset>("Game/database-expansion");
        if (expAsset == null) throw new InvalidOperationException("未找到 Game/database-expansion.json");
        var database = JsonUtility.FromJson<GameDatabase>(expAsset.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        Directory.CreateDirectory("Builds/Expansion-20261214/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/Expansion-20261214/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildAndroidExpansion()
    {
        var expAsset = Resources.Load<TextAsset>("Game/database-expansion");
        if (expAsset == null) throw new InvalidOperationException("未找到 Game/database-expansion.json");
        var database = JsonUtility.FromJson<GameDatabase>(expAsset.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        BuildAndroidTo("Builds/Expansion-20261214/Android", true);
    }

    public static void BuildWindowsAudioRemaster()
    {
        VerifyProject();
        var expAsset = Resources.Load<TextAsset>("Game/database-expansion");
        if (expAsset == null) throw new InvalidOperationException("未找到 Game/database-expansion.json");
        var database = JsonUtility.FromJson<GameDatabase>(expAsset.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        Directory.CreateDirectory("Builds/AudioRemaster-20261214/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/AudioRemaster-20261214/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsRoguelite()
    { BuildWindowsRogueliteTo("Builds/Roguelite-20261214/Windows"); }

    public static void BuildWindowsMusicV3()
    { BuildWindowsRogueliteTo("Builds/MusicV3-20261215/Windows"); }

    public static void BuildWindowsMetaB1()
    {
        VerifyProject();
        var asset = Resources.Load<TextAsset>("Game/database-meta");
        if (asset == null) throw new InvalidOperationException("未找到 Game/database-meta.json");
        var database = JsonUtility.FromJson<GameDatabase>(asset.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        Directory.CreateDirectory("Builds/MetaB1-20261215/Windows");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck("Builds/MetaB1-20261215/Windows/YanyiSandpan.exe", BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsMobileB2() { BuildMobileWindows("Builds/MobileB2-20261217/Windows"); }
    public static void BuildWindowsMobileB3() { BuildMobileWindows("Builds/MobileB3-20261217/Windows"); }
    public static void BuildWindowsRosterBio() { BuildMobileWindows("Builds/RosterCareer-20261217/Windows"); }

    public static void BuildWindowsTrio()
    {
        VerifyProject();
        ValidateMobileContent();
        const string folder = "Builds/TrioB7-20261217/Windows";
        if (Directory.Exists(folder)) throw new IOException("请为新构建指定独立目录 " + folder);
        Directory.CreateDirectory(folder);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck(Path.Combine(folder, "YanyiSandpan.exe"), BuildTarget.StandaloneWindows64, true);
    }

    public static void BuildWindowsEndlessV1()
    {
        VerifyProject();
        ValidateMobileContent();
        const string folder = "Builds/EndlessV1-20261217/Windows";
        if (Directory.Exists(folder) || File.Exists(folder)) throw new IOException("请为新构建指定独立目录 " + folder);
        Directory.CreateDirectory(folder);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck(Path.Combine(folder, "YanyiSandpan.exe"), BuildTarget.StandaloneWindows64);
    }

    public static void BuildWindowsReleaseRC1() { BuildRelease(BuildTarget.StandaloneWindows64, "RC1"); }
    public static void BuildAndroidReleaseRC1() { BuildRelease(BuildTarget.Android, "RC1"); }

    public static void BuildWindowsReleaseRC2() { BuildRelease(BuildTarget.StandaloneWindows64, "RC2"); }
    public static void BuildAndroidReleaseRC2() { BuildRelease(BuildTarget.Android, "RC2"); }

    public static void BuildWindowsReleaseRC3() { BuildRelease(BuildTarget.StandaloneWindows64, "RC3"); }
    public static void BuildAndroidReleaseRC3() { BuildRelease(BuildTarget.Android, "RC3"); }

    public static void BuildWindowsReleaseRC8() { BuildRelease(BuildTarget.StandaloneWindows64, "RC8"); }
    public static void BuildAndroidReleaseRC8() { BuildRelease(BuildTarget.Android, "RC8"); }

    public static void BuildWindowsEndlessV13() { BuildRelease(BuildTarget.StandaloneWindows64, "V13"); }
    public static void BuildAndroidEndlessV13() { BuildRelease(BuildTarget.Android, "V13"); }

    public static void BuildWindowsEndlessV2() { BuildEndlessV2(BuildTarget.StandaloneWindows64); }
    public static void BuildAndroidEndlessV2() { BuildEndlessV2(BuildTarget.Android); }

    public static void BuildWindowsLatest() { BuildLatest(BuildTarget.StandaloneWindows64); }
    public static void BuildAndroidLatest() { BuildLatest(BuildTarget.Android); }

    private static string ResolveLatestBase(bool android)
    {
        string envOut = Environment.GetEnvironmentVariable("YANYI_BUILD_OUT_ROOT");
        string outRoot = !string.IsNullOrEmpty(envOut)
            ? Path.GetFullPath(envOut)
            : (Directory.Exists(@"F:\Development") ? @"F:\Development\JunshiBuilds" : Path.GetFullPath("Builds"));
        string leaf = android ? "Android" : "Windows";
        string folder = Path.GetFullPath(Path.Combine(outRoot, "Latest", leaf));
        if (folder.IndexOf("Baseline-RC8", StringComparison.OrdinalIgnoreCase) >= 0)
            throw new InvalidOperationException("安全守卫：禁止写入受保护的 Baseline-RC8 归档路径 " + folder);
        string parentName = Path.GetFileName(Path.GetDirectoryName(folder));
        if (!string.Equals(parentName, "Latest", StringComparison.OrdinalIgnoreCase) ||
            (!string.Equals(Path.GetFileName(folder), "Android", StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(Path.GetFileName(folder), "Windows", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("安全守卫：非法的 Latest 滚动输出目录 " + folder);
        return folder;
    }

    private static void SwapLatestStaging(string stagingDir, string targetDir)
    {
        string backupDir = targetDir + "._prev";
        if (Directory.Exists(backupDir)) Directory.Delete(backupDir, true);
        if (Directory.Exists(targetDir)) Directory.Move(targetDir, backupDir);
        try
        {
            Directory.Move(stagingDir, targetDir);
            if (Directory.Exists(backupDir)) Directory.Delete(backupDir, true);
        }
        catch
        {
            if (!Directory.Exists(targetDir) && Directory.Exists(backupDir))
                Directory.Move(backupDir, targetDir);
            throw;
        }
    }

    private static void BuildLatest(BuildTarget target)
    {
        GameDatabase database = ValidateMobileContent();
        ValidateStoryContent();
        StoryCatalog catalog = StoryCatalog.Load(database);
        if (!catalog.Enabled || catalog.PreviewOnly || catalog.SchemaVersion != StoryCatalog.SupportedSchemaVersion ||
            catalog.ChapterCount != 5 || database.Levels.Count != 5 || database.Heroes.Count != 44 ||
            database.TacticCards.Count != 28 || EndlessRoster.Heroes.Length != 15)
            throw new InvalidOperationException("Latest 滚动构建要求完整五章、五关、44 将、28 军策及无尽十五将。");
        var draft = new EndlessDraft(1, EndlessRoster.MaxPool, EndlessStage.NewRunRules);
        if (draft.RulesVersion != 8 || draft.CombatRevision != EndlessDraft.V2CombatRevisionRc10 || draft.ConfigVersion != EndlessDraft.V2ConfigVersionRc10)
            throw new InvalidOperationException("Latest 无尽新局须使用规则 8 修订 12，配置 v2.0-rc10。");
        bool android = target == BuildTarget.Android;
        string finalDir = ResolveLatestBase(android);
        string stagingDir = finalDir + "._staging";
        if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, true);
        Directory.CreateDirectory(stagingDir);
        Debug.Log("Latest 滚动构建临时目录：" + stagingDir + " -> 成功后替换 " + finalDir);
        if (android)
        {
            int versionCode = 10007;
            string rawCode = Environment.GetEnvironmentVariable("YANYI_ANDROID_VERSION_CODE");
            int parsed;
            if (!string.IsNullOrEmpty(rawCode) && int.TryParse(rawCode, out parsed) && parsed > 0)
                versionCode = parsed;
            BuildAndroidTo(stagingDir, reviewBuild: true, story: true, versionCode: versionCode);
            string apk = Path.Combine(stagingDir, "YanyiSandpan.apk");
            if (!File.Exists(apk) || new FileInfo(apk).Length <= 0)
                throw new InvalidOperationException("APK 产物缺失或为空，保留上一份可用 Latest 包。");
            SwapLatestStaging(stagingDir, finalDir);
            Debug.Log("Latest Android 原子替换完成：" + finalDir);
            return;
        }
        VerifyProject();
        var previous = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
        bool automatic = PlayerSettings.GetUseDefaultGraphicsAPIs(target);
        var graphics = PlayerSettings.GetGraphicsAPIs(target);
        try
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            string exe = Path.Combine(stagingDir, "YanyiSandpan.exe");
            BuildAndCheck(exe, target, story: true);
            if (!File.Exists(exe) || new FileInfo(exe).Length <= 0)
                throw new InvalidOperationException("Windows exe 产物缺失或为空，保留上一份可用 Latest 包。");
            SwapLatestStaging(stagingDir, finalDir);
            Debug.Log("Latest Windows 原子替换完成：" + finalDir);
        }
        finally
        {
            PlayerSettings.SetGraphicsAPIs(target, graphics);
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, automatic);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, previous);
        }
    }

    private static void BuildEndlessV2(BuildTarget target)
    {
        GameDatabase database = ValidateMobileContent();
        ValidateStoryContent();
        bool android = target == BuildTarget.Android;
        string batch = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        string folder = Path.Combine("Builds/EndlessV2", batch, android ? "Android" : "Windows");
        if (Directory.Exists(folder) || File.Exists(folder)) throw new IOException("拒绝覆盖历史包 " + folder);
        Debug.Log("无尽演武 V2 独立构建开始：" + folder);
        if (android)
        {
            BuildAndroidTo(folder, true, true, 10005);
        }
        else
        {
            VerifyProject();
            Directory.CreateDirectory(folder);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            BuildAndCheck(Path.Combine(folder, "YanyiSandpan.exe"), BuildTarget.StandaloneWindows64);
        }
    }

    private static void BuildRelease(BuildTarget target, string candidate)
    {
        GameDatabase database = ValidateMobileContent();
        ValidateStoryContent();
        StoryCatalog catalog = StoryCatalog.Load(database);
        if (!catalog.Enabled || catalog.PreviewOnly || catalog.SchemaVersion != StoryCatalog.SupportedSchemaVersion ||
            catalog.ChapterCount != 5 || database.Levels.Count != 5 || database.Heroes.Count != 44 ||
            database.TacticCards.Count != 28 || EndlessRoster.Heroes.Length != 15)
            throw new InvalidOperationException(candidate + " 要求完整五章、五关、44 将、28 军策及无尽十五将。");
        if (candidate == "RC8")
            throw new InvalidOperationException("RC8 已冻结归档（F:\\Development\\JunshiBuilds\\Baseline-RC8），请使用 WindowsLatest / AndroidLatest 构建当前 rev" + EndlessDraft.V2CombatRevision + " 版本。");
        bool android = target == BuildTarget.Android;
        string batch = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        string folder = Path.Combine(candidate == "V13" ? "Builds/EndlessV13" : "Builds/ReleaseV1" + candidate, batch, android ? "Android" : "Windows");
        if (Directory.Exists(folder) || File.Exists(folder)) throw new IOException("拒绝覆盖候选包 " + folder);
        Debug.Log("V1.0 " + candidate + " 全量校验通过，普通帅帐、完整归津志、无尽演武。");
        if (android)
        {
            // 沿用动态 uGUI 的裁剪保护，不写全局 SDK 路径。
            int versionCode = candidate == "RC8" ? 10006 : candidate == "V13" ? 10004 : candidate == "RC3" ? 10002 : candidate == "RC2" ? 10001 : 10000;
            BuildAndroidTo(folder, reviewBuild: true, story: true, versionCode: versionCode);
            return;
        }
        VerifyProject();
        Directory.CreateDirectory(folder);
        var previous = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
        bool automatic = PlayerSettings.GetUseDefaultGraphicsAPIs(target);
        var graphics = PlayerSettings.GetGraphicsAPIs(target);
        try
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            // 仅 Windows 候选包使用 D3D11，避开退出时 D3D12 着色器缓存写入失败。
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            BuildAndCheck(Path.Combine(folder, "YanyiSandpan.exe"), target, story: true);
        }
        finally
        {
            PlayerSettings.SetGraphicsAPIs(target, graphics);
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, automatic);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, previous);
        }
    }

    public static void BuildWindowsEndlessRC1()
    {
        VerifyProject();
        ValidateMobileContent();
        ValidateStoryContent();
        string batch = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        string folder = Path.Combine("Builds/EndlessV1RC1", batch, "Windows");
        if (Directory.Exists(folder) || File.Exists(folder)) throw new IOException("请为新构建指定独立目录 " + folder);
        Directory.CreateDirectory(folder);
        var previous = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
        try
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            BuildAndCheck(Path.Combine(folder, "YanyiSandpan.exe"), BuildTarget.StandaloneWindows64, story: true);
        }
        finally { PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, previous); }
    }

    public static void BuildAndroidEndlessV1()
    {
        const string folder = "Builds/EndlessV1-20261217/Android";
        if (Directory.Exists(folder) || File.Exists(folder)) throw new IOException("请为新构建指定独立目录 " + folder);
        BuildAndroidTo(folder, true);
    }

    public static void BuildWindowsStoryV1()
    {
        VerifyProject();
        GameDatabase database = ValidateMobileContent();
        ValidateStoryContent();
        StoryCatalog catalog = StoryCatalog.Load(database);
        if (!catalog.Enabled || catalog.SchemaVersion != StoryCatalog.SupportedSchemaVersion ||
            catalog.ChapterCount != StoryProgress.LevelIds.Count)
            throw new InvalidOperationException("归津志未启用、版本不符或章节缺失，停止构建。");
        string batch = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        string folder = Path.Combine("Builds/StoryV1", batch, catalog.PreviewOnly ? "preview" : "full", "Windows");
        if (Directory.Exists(folder) || File.Exists(folder))
            throw new IOException("构建目录已存在，请使用新的批次目录 " + folder);
        Directory.CreateDirectory(folder);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck(Path.Combine(folder, "YanyiSandpan.exe"), BuildTarget.StandaloneWindows64, false, true);
    }

    public static void BuildAndroidStoryV1()
    {
        GameDatabase database = ValidateMobileContent();
        ValidateStoryContent();
        StoryCatalog catalog = StoryCatalog.Load(database);
        if (!catalog.Enabled || catalog.PreviewOnly || catalog.SchemaVersion != StoryCatalog.SupportedSchemaVersion ||
            catalog.ChapterCount != StoryProgress.LevelIds.Count)
            throw new InvalidOperationException("安卓整卷要求启用完整归津志，且五章齐全。");
        string batch = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        string folder = Path.Combine("Builds/StoryV1", batch, "full", "Android");
        if (Directory.Exists(folder) || File.Exists(folder))
            throw new IOException("构建目录已存在，请使用新的批次目录 " + folder);
        // 用复核模式避免写 SDK 的全局 EditorPrefs，沿用动态 uGUI 的裁剪保护与恢复。
        BuildAndroidTo(folder, reviewBuild: true, story: true);
    }

    private static void ValidateStoryContent()
    {
        string resources = Path.Combine(Application.dataPath, "Resources/Game");
        string checker = Environment.GetEnvironmentVariable("YANYI_STORY_CHECKER");
        if (string.IsNullOrEmpty(checker))
            checker = Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName, "tools/check_story_content.py");
        if (!File.Exists(checker)) throw new FileNotFoundException("剧情校验器缺失", checker);
        // 逐项检查目标工程的原始字段，拒绝可被运行时容错逻辑掩盖的坏数据。
        var start = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "python",
            Arguments = "\"" + Path.GetFullPath(checker) + "\" --game-dir \"" + resources + "\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
        start.StandardOutputEncoding = System.Text.Encoding.UTF8;
        start.StandardErrorEncoding = System.Text.Encoding.UTF8;
        using (var process = System.Diagnostics.Process.Start(start))
        {
            var errors = process.StandardError.ReadToEndAsync();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
                throw new InvalidOperationException("剧情严格校验失败：\n" + output + "\n" + errors.Result);
            Debug.Log(output.Trim());
        }
    }

    private static void BuildMobileWindows(string output)
    {
        VerifyProject();
        ValidateMobileContent();
        Directory.CreateDirectory(output);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck(Path.Combine(output, "YanyiSandpan.exe"), BuildTarget.StandaloneWindows64);
    }

    public static void BuildAndroidMetaB1()
    {
        var asset = Resources.Load<TextAsset>("Game/database-meta");
        if (asset == null) throw new InvalidOperationException("未找到 Game/database-meta.json");
        var database = JsonUtility.FromJson<GameDatabase>(asset.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        BuildAndroidTo("Builds/MetaB1-20261215/Android", true);
    }

    public static void BuildAndroidMobileB3()
    {
        ValidateMobileContent();
        BuildAndroidTo("Builds/MobileB3-20261217/Android", true);
    }

    public static void BuildAndroidMobileB2()
    {
        ValidateMobileContent();
        BuildAndroidTo("Builds/MobileB2-20261217/Android", true);
    }

    private static GameDatabase ValidateMobileContent()
    {
        var asset = Resources.Load<TextAsset>("Game/database-meta");
        if (asset == null) throw new InvalidOperationException("未找到 Game/database-meta.json");
        var database = JsonUtility.FromJson<GameDatabase>(asset.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        return database;
    }

    private static void BuildWindowsRogueliteTo(string output)
    {
        VerifyProject();
        var asset = Resources.Load<TextAsset>("Game/database-roguelite");
        if (asset == null) throw new InvalidOperationException("未找到 Game/database-roguelite.json");
        var database = JsonUtility.FromJson<GameDatabase>(asset.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        Directory.CreateDirectory(output);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        BuildAndCheck(Path.Combine(output, "YanyiSandpan.exe"), BuildTarget.StandaloneWindows64);
    }

    public static void BuildAndroidRoguelite()
    { BuildAndroidRogueliteTo("Builds/Roguelite-20261214/Android"); }

    public static void BuildAndroidMusicV3()
    { BuildAndroidRogueliteTo("Builds/MusicV3-20261215/Android"); }

    private static void BuildAndroidRogueliteTo(string output)
    {
        var asset = Resources.Load<TextAsset>("Game/database-roguelite");
        if (asset == null) throw new InvalidOperationException("未找到 Game/database-roguelite.json");
        var database = JsonUtility.FromJson<GameDatabase>(asset.text);
        var errors = CatalogValidator.Validate(database);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors.ToArray()));
        BuildAndroidTo(output, true);
    }
}

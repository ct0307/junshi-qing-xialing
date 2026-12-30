using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 全面屏专项验收，覆盖五关、单侧挖孔、超宽屏与回切。
// 断言：玩法区坐标不动、两侧无留白、通栏贴满屏幕、HUD 在安全区内且不进入沙盘带；并输出截图。
public static class UiWideScreenChecks
{
    private struct Case
    {
        public string Name; public int Width, Height; public Rect Safe;
        public Case(string name, int width, int height, Rect safe) { Name = name; Width = width; Height = height; Safe = safe; }
    }

    public static void Run()
    {
        string output = UiCheckOutput.Prepare("widescreen");
        TextAsset json = Resources.Load<TextAsset>("Game/database-relief");
        if (json == null) throw new InvalidOperationException("缺少 Game/database-relief.json");
        GameDatabase db = JsonUtility.FromJson<GameDatabase>(json.text);
        var cases = new[]
        {
            new Case("16x9-1920", 1920, 1080, new Rect(0, 0, 1920, 1080)),
            new Case("20x9-2400", 2400, 1080, new Rect(0, 0, 2400, 1080)),
            new Case("21x9-2520", 2520, 1080, new Rect(0, 0, 2520, 1080)),
            new Case("21x9-2520-notch", 2520, 1080, new Rect(132, 0, 2256, 1080)),
            new Case("2376-left", 2376, 1080, new Rect(116, 0, 2260, 1080)),
            new Case("2376-right", 2376, 1080, new Rect(0, 0, 2260, 1080)),
            new Case("2640", 2640, 1080, new Rect(0, 0, 2640, 1080)),
            new Case("ultra", 3240, 1080, new Rect(132, 0, 3108, 1080))
        };
        var dummyObject = new GameObject("安全区占位", typeof(RectTransform));
        BattleView.SuppressStratagemHintPersistence = true;
        BattleView.SuppressOnboardingPersistence = true;
        try
        {
            RectTransform dummy = (RectTransform)dummyObject.transform;
            foreach (LevelDefinition level in db.Levels)
            {
                ApplyCase(dummy, cases[0]);
                using (var scene = new UiRefinementChecks.Scene(db))
                {
                    scene.Camera.backgroundColor = BattlePalette.Silk;
                    scene.Flow.BeginBattle(level, new List<string>(level.RecommendedRoster));
                    scene.Flow.Tick(0);
                    RectTransform ground = scene.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "战场坐标层");
                    Rect baseline = RootRect(scene.Root, ground);
                    foreach (Case c in cases)
                    {
                        ApplyCase(dummy, c);
                        Refresh(scene.Root);
                        Canvas.ForceUpdateCanvases();
                        Rect now = RootRect(scene.Root, ground);
                        Require(Near(now.x, baseline.x) && Near(now.y, baseline.y) && Near(now.width, baseline.width) && Near(now.height, baseline.height),
                            c.Name + "：玩法区 ground 坐标发生偏移 " + now + " vs " + baseline);
                        VerifyBleed(scene.Root, c);
                        VerifyHud(scene.Root, c);
                        if (level.Id == "huangjin" || c.Name == "2376-left" || c.Name == "2640")
                            Capture(scene, c, output, level.Id + "-prep");
                        Debug.Log("全面屏验收通过：" + c.Name + " 屏幕逻辑范围 [" + SafeAreaLayout.ScreenLeft.ToString("F1") + "," + SafeAreaLayout.ScreenRight.ToString("F1") +
                            "] 安全区 [" + SafeAreaLayout.SafeLeft.ToString("F1") + "," + SafeAreaLayout.SafeRight.ToString("F1") + "]");
                    }
                    ApplyCase(dummy, cases[0]);
                    Refresh(scene.Root);
                    VerifyBleed(scene.Root, cases[0]);
                    Case phone = cases.First(c => c.Name == "2376-left");
                    ApplyCase(dummy, phone);
                    Refresh(scene.Root);
                    scene.Flow.Tick(0);
                    Button deploy = scene.Root.GetComponentsInChildren<Button>(true)
                        .First(b => b.GetComponentsInChildren<Text>(true).Any(t => t.text.Contains("一键布阵")));
                    deploy.onClick.Invoke();
                    scene.Flow.Tick(0);
                    Require(scene.Flow.CurrentSession.Heroes.Count == level.RecommendedRoster.Count, level.Id + "：布阵失败");
                    Button start = scene.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "战场主操作");
                    Require(start != null && start.interactable, level.Id + "：无法开战");
                    start.onClick.Invoke();
                    for (int i = 0; i < 90; i++) scene.Flow.Tick(1f / 30f);
                    Require(scene.Flow.CurrentSession.State == BattleState.Running, level.Id + "：未进入战斗");
                    Refresh(scene.Root);
                    Canvas.ForceUpdateCanvases();
                    VerifyBleed(scene.Root, phone);
                    VerifyHud(scene.Root, phone);
                    Capture(scene, phone, output, level.Id + "-running");
                }
            }
            VerifyCampaignControls(dummy, cases, output);
            Debug.Log("全面屏专项验收全部通过，截图目录：" + output);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(dummyObject);
            BattleView.SuppressStratagemHintPersistence = false;
            BattleView.SuppressOnboardingPersistence = false;
            ApplyCase(null, cases[0]);
        }
    }

    // 旧沙盘与归津全景使用不同地图层。对现行战役单独核对两侧操作区和将牌衬底。
    private static void VerifyCampaignControls(RectTransform dummy, Case[] cases, string output)
    {
        var campaign = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        int samples = 0;
        foreach (var level in campaign.Levels)
        {
            ApplyCase(dummy, cases[0]);
            using (var scene = new UiRefinementChecks.Scene(campaign))
            {
                scene.Flow.BeginBattle(level, new List<string>(level.RecommendedRoster));
                var backdrop = scene.Root.GetComponentsInChildren<RectTransform>(true).Single(r => r.name == "将牌衬景");
                for (int step = 0; step < 2; step++)
                {
                    if (step == 1)
                    {
                        var buttons = scene.Root.GetComponentsInChildren<Button>();
                        buttons.First(b => b.GetComponentsInChildren<Text>().Any(t => t.text.Contains("一键布阵"))).onClick.Invoke();
                        scene.Flow.Tick(0);
                        buttons.Single(b => b.name == "战场主操作").onClick.Invoke();
                        scene.Flow.Tick(.1f);
                        Require(scene.Flow.CurrentSession.State == BattleState.Running, level.Id + " 归津战役开战失败");
                    }
                    foreach (Case c in cases)
                    {
                        ApplyCase(dummy, c);
                        Refresh(scene.Root);
                        Canvas.ForceUpdateCanvases();
                        VerifyHud(scene.Root, c);
                        Require(backdrop.gameObject.activeInHierarchy == (step == 0), level.Id + " 衬景未随将牌显隐");
                        if (level.Id == "huangjin" && (c.Name == "2376-left" || c.Name == "2376-right" || c.Name == "ultra"))
                            Capture(scene, c, output, "guijin-" + (step == 0 ? "prep" : "running"));
                        samples++;
                    }
                    ApplyCase(dummy, cases[0]);
                    Refresh(scene.Root);
                }
            }
        }
        Debug.Log("归津战役备战与开战全面屏验收通过，共 " + samples + " 组");
    }

    private static void ApplyCase(RectTransform dummy, Case c)
    {
        if (dummy == null) { var temp = new GameObject("tmp", typeof(RectTransform)); SafeAreaLayout.Apply((RectTransform)temp.transform, c.Width, c.Height, c.Safe); UnityEngine.Object.DestroyImmediate(temp); return; }
        SafeAreaLayout.Apply(dummy, c.Width, c.Height, c.Safe);
    }

    private static void Refresh(RectTransform root)
    {
        foreach (StageBleed b in root.GetComponentsInChildren<StageBleed>(true)) b.Refresh();
        foreach (StageShift s in root.GetComponentsInChildren<StageShift>(true)) s.Refresh();
        foreach (BattleWideStage w in root.GetComponentsInChildren<BattleWideStage>(true)) w.Refresh();
        foreach (CampaignPanorama p in root.GetComponentsInChildren<CampaignPanorama>(true)) p.Refresh();
    }

    // 以逻辑画布左上为原点、y 向下的矩形。
    private static Rect RootRect(RectTransform root, RectTransform target)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
        foreach (Vector3 corner in corners)
        {
            Vector3 p = root.InverseTransformPoint(corner);
            xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
            yMin = Mathf.Min(yMin, -p.y); yMax = Mathf.Max(yMax, -p.y);
        }
        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    private static void VerifyBleed(RectTransform root, Case c)
    {
        float left = SafeAreaLayout.ScreenLeft, right = SafeAreaLayout.ScreenRight;
        foreach (string name in new[] { "上方信息栏", "窄条背景" })
        {
            RectTransform bar = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == name);
            if (bar == null) continue;
            Rect rect = RootRect(root, bar);
            Require(rect.xMin <= left + .5f && rect.xMax >= right - .5f, c.Name + "：" + name + " 未通栏铺满屏幕 " + rect + " 需覆盖 [" + left + "," + right + "]");
        }
        bool wide = left < -1f || right > 1921f;
        BattleWideStage stage = root.GetComponentInChildren<BattleWideStage>(true);
        Require(stage != null, c.Name + "：缺少沙盘两侧展开层");
        RectTransform lw = stage.transform.Find("左翼边缘延展") as RectTransform, rw = stage.transform.Find("右翼边缘延展") as RectTransform;
        Require(lw != null && rw != null, "缺少扩绘图层");
        if (!wide)
        {
            Require(!lw.gameObject.activeSelf && !rw.gameObject.activeSelf, "标准比例下仍显示两翼");
            return;
        }
        Require(lw.gameObject.activeSelf && rw.gameObject.activeSelf, c.Name + "：宽屏下两侧展开层未启用");
        Rect l = RootRect(root, lw), r = RootRect(root, rw);
        var map = root.GetComponentsInChildren<RawImage>().First(t => t.name == "地图内侧");
        foreach (var wing in new[] { lw, rw })
        {
            var art = wing.GetComponent<RawImage>();
            Require(art.texture != null && art.texture != map.texture && art.uvRect.width > 0 && !art.raycastTarget,
                c.Name + "：" + wing.name + " 应使用独立正向扩绘纹理，禁止反向拉伸原图");
            float sourceWidth = art.uvRect.width * art.texture.width;
            Require(Near(wing == lw ? art.uvRect.xMax : art.uvRect.xMin, wing == lw ? 1 : 0), "扩绘取景方向错误");
            Require(sourceWidth >= 392 && Near(sourceWidth, wing.rect.width) && art.texture.height == 1080,
                c.Name + "：两翼画幅不足或拉伸 " + sourceWidth + " / " + wing.rect.width);
        }
        Require(Near(l.xMax, BattleWideStage.MapLeft) && Near(r.xMin, BattleWideStage.MapRight), "扩绘接缝错位");
        Require(l.xMin <= left + .5f && l.xMax >= BattleWideStage.MapLeft - .5f, c.Name + "：左侧展开未覆盖到屏幕左缘 " + l);
        Require(r.xMax >= right - .5f && r.xMin <= BattleWideStage.MapRight + .5f, c.Name + "：右侧展开未覆盖到屏幕右缘 " + r);
        Require(!root.GetComponentsInChildren<RectTransform>(true).Any(t => t.name == "独立沙盘边框" && t.gameObject.activeSelf), c.Name + "：宽屏不应再显示居中沙盘边框");
    }

    private static void VerifyHud(RectTransform root, Case c)
    {
        float safeLeft = SafeAreaLayout.SafeLeft - .5f, safeRight = SafeAreaLayout.SafeRight + .5f;
        float maxLeftCluster = float.MinValue, minRightCluster = float.MaxValue;
        int checkedCount = 0;
        foreach (RectTransform hud in root.GetComponentsInChildren<RectTransform>(true).Where(r => r.name.StartsWith("HUD_") && r.name != "HUD_SafeArea"))
        {
            bool header = hud.name == "HUD_左上" || hud.name == "HUD_右上";
            foreach (Graphic g in hud.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.isActiveAndEnabled || g.color.a < .05f) continue;
                Rect rect = RootRect(root, g.rectTransform);
                if (rect.width < 1f || rect.height < 1f) continue;
                checkedCount++;
                Require(rect.xMin >= safeLeft && rect.xMax <= safeRight, c.Name + "：" + hud.name + "/" + g.name + " 超出安全区 " + rect);
                if (header) Require(rect.yMax <= 94.5f, c.Name + "：顶部 HUD " + g.name + " 进入沙盘带 " + rect);
                else Require(rect.yMin >= 987f, c.Name + "：底部 HUD " + g.name + " 进入沙盘带 " + rect);
                if (hud.name == "HUD_左上") maxLeftCluster = Mathf.Max(maxLeftCluster, rect.xMax);
                if (hud.name == "HUD_右上") minRightCluster = Mathf.Min(minRightCluster, rect.xMin);
            }
        }
        Require(checkedCount > 20, c.Name + "：HUD 控件采样过少（" + checkedCount + "）");
        Require(maxLeftCluster < minRightCluster, c.Name + "：左右 HUD 簇重叠");
        // 顶部中间组（用时/波次/敌情）不得与左右簇重叠。
        foreach (string name in new[] { "实际用时", "波次进度" })
        {
            Text t = root.GetComponentsInChildren<Text>(true).FirstOrDefault(x => x.name == name);
            if (t == null) continue;
            Rect rect = RootRect(root, t.rectTransform);
            Require(rect.xMin >= maxLeftCluster - .5f && rect.xMax <= minRightCluster + .5f, c.Name + "：" + name + " 与左右 HUD 簇重叠 " + rect);
        }
    }

    private static void Capture(UiRefinementChecks.Scene scene, Case c, string output, string name)
    {
        RenderTexture target = RenderTexture.GetTemporary(c.Width, c.Height, 24);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousCamera = scene.Camera.targetTexture;
        float previousAspect = scene.Camera.aspect;
        Vector3 previousPosition = scene.Camera.transform.position;
        float previousSize = scene.Camera.orthographicSize;
        Texture2D pixels = null;
        try
        {
            scene.Camera.targetTexture = target;
            scene.Camera.aspect = (float)c.Width / c.Height;
            // 真实屏幕中心相对安全区中心有偏移，单侧挖孔时不能沿用 960。
            scene.Camera.transform.position = new Vector3((SafeAreaLayout.ScreenLeft + SafeAreaLayout.ScreenRight) / 2,
                -(SafeAreaLayout.ScreenTop + SafeAreaLayout.ScreenBottom) / 2, previousPosition.z);
            scene.Camera.orthographicSize = (SafeAreaLayout.ScreenBottom - SafeAreaLayout.ScreenTop) / 2;
            Canvas.ForceUpdateCanvases();
            scene.Camera.Render();
            RenderTexture.active = target;
            pixels = new Texture2D(c.Width, c.Height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, c.Width, c.Height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(output, name + "-" + c.Name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
            RenderTexture.active = previous;
            scene.Camera.targetTexture = previousCamera;
            scene.Camera.aspect = previousAspect;
            scene.Camera.transform.position = previousPosition;
            scene.Camera.orthographicSize = previousSize;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    private static bool Near(float a, float b) { return Mathf.Abs(a - b) < .01f; }

    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}

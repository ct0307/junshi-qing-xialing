using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

public static class UiMobileChecks
{
    public static void Run() { Verify("runtime-mobile-b2-20261217"); }
    public static void RunB3() { Verify("runtime-mobile-b3-20261217"); }

    private static void Verify(string directory)
    {
        string output = Path.GetFullPath("../docs/ui/" + directory);
        Directory.CreateDirectory(output);
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            Require(scene.Flow.PageKind == "Title", "封面未显示");
            Capture(scene, 1920, 1080, Path.Combine(output, "cover.png"));
            Capture(scene, 2400, 1080, Path.Combine(output, "cover-wide.png"));
            Capture(scene, 1920, 1200, Path.Combine(output, "cover-tall.png"));
            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            var tent = scene.Root.GetComponentsInChildren<Image>().Single(t => t.name == "帅帐全景图");
            var portrait = scene.Root.GetComponentsInChildren<Image>().Single(t => t.name == "看板名将立绘");
            var seen = new HashSet<Sprite>();
            for (int i = 0; i < 44; i++)
            {
                Require(tent.isActiveAndEnabled && portrait.isActiveAndEnabled && portrait.sprite != null
                    && seen.Add(portrait.sprite) && portrait.rectTransform.sizeDelta.x > 0, "看板异常 " + i);
                if (scene.Flow.Meta.AssistantHeroId == "diao_chan" || scene.Flow.Meta.AssistantHeroId == "lv_bu")
                {
                    Require(portrait.material.shader.name == "Yanyi/HubRibbon", "飘带遮罩未生效");
                    Capture(scene, 1920, 1080, Path.Combine(output, scene.Flow.Meta.AssistantHeroId + ".png"));
                }
                if (i == 1 || i == 28)
                    Capture(scene, 1920, 1080, Path.Combine(output, "hero-" + i + ".png"));
                FindButton(scene.Root, "切换看板下将").onClick.Invoke();
            }
            Require(scene.Flow.Meta.AssistantHeroId == "zhuge_liang", "看板轮换异常");
            Capture(scene, 1920, 1200, Path.Combine(output, "hub-tall.png"));
            Capture(scene, 1920, 1080, Path.Combine(output, "hub.png"));
            Capture(scene, 2400, 1080, Path.Combine(output, "wide.png"));
            FindButton(scene.Root, "大厅山河舆图").onClick.Invoke();
            Capture(scene, 2400, 1080, Path.Combine(output, "atlas.png"));
            FindButton(scene.Root, "关山_huangjin").onClick.Invoke();
            scene.Flow.AdjustRoster();
            FindButton(scene.Root, "选将定位").onClick.Invoke();
            Capture(scene, 1920, 1080, Path.Combine(output, "team.png"));
            scene.Flow.ShowMainMenu();
            FindButton(scene.Root, "大厅出征").onClick.Invoke();
            FindButton(scene.Root, "将牌翻页").onClick.Invoke();
            Require(scene.Root.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("快捷将牌_")) == 5, "将牌分页失败");
            Require(scene.Flow.CurrentSession.Heroes.Count == 10, "十将布阵失败");
            var campaign = scene.Flow.CurrentSession;
            for (int i = 0; i < 10; i++)
            {
                var hero = campaign.Heroes[0];
                int gold = campaign.Gold;
                Require(campaign.TryRecallHero(hero.SlotId) == null, "撤回失败");
                scene.Flow.Tick(.05f);
                Require(campaign.TryRecruit(hero.Definition.Id, hero.SlotId) == null, "重上失败");
                scene.Flow.Tick(.05f);
                Require(campaign.Gold == gold && scene.Root.GetComponentsInChildren<RectTransform>().Count(t => t.name == "守将") == 10,
                    "重上可见性或军饷错误");
            }
            Require(scene.Root.GetComponentsInChildren<Text>().Any(t => t.text == "换将"), "满阵后换将入口未恢复");
            Capture(scene, 2400, 1080, Path.Combine(output, "prep.png"));
            FindButton(scene.Root, "战场主操作").onClick.Invoke();
            Require(scene.Flow.CurrentSession.State == BattleState.Running, "开战失败");
            FindButton(scene.Root, "已选军策胶囊").onClick.Invoke();
            float time = campaign.Time;
            int money = campaign.Gold;
            for (int i = 0; i < 100; i++) scene.Flow.Tick(.1f);
            Require(campaign.Time == time && campaign.Gold == money, "总览未停表");
            FindButton(scene.Root, "关闭军策总览").onClick.Invoke();
            scene.Flow.ShowDrill();
            Capture(scene, 2400, 1080, Path.Combine(output, "entry.png"));
            FindButton(scene.Root, "开始演武").onClick.Invoke();
            var session = scene.Flow.CurrentSession;
            scene.Flow.PauseForSystem();
            Require(session.State == BattleState.Paused, "后台未暂停");
            scene.Flow.HandleBack();
            Require(session.State == BattleState.Running, "恢复失败");
            FindButton(scene.Root, "演武同步").onClick.Invoke();
            scene.Flow.Tick(.1f);
            Require(session.Time > .15f && session.Speed == 1, "演武同步加速污染进军倍率");
            FindButton(scene.Root, "演武同步").onClick.Invoke();
            FindButton(scene.Root, "修习2").onClick.Invoke();
            for (int i = 0; i < 1200 && session.CurrentWave < 8; i++)
            {
                scene.Flow.Tick(.1f);
                Require(session.State == BattleState.Running, "自动作战中断");
                if (i == 173) Capture(scene, 2400, 1080, Path.Combine(output, "drill.png"));
            }
            Require(session.CurrentWave == 8 && session.DrillRank(2) >= 5 && session.ChiefDamage > 0 && session.PickedTactics.Count == 1, "跨波成长失败");
            for (int j = 0; j < 33; j++) scene.Flow.Tick(.1f);
            Capture(scene, 1920, 1080, Path.Combine(output, "growth.png"));
            scene.Flow.PauseForSystem();
            FindButton(scene.Root, "保存退出").onClick.Invoke();
            scene.Flow.ShowDrill();
            FindButton(scene.Root, "开始演武").onClick.Invoke();
            var resumed = scene.Flow.CurrentSession;
            Require(resumed.CurrentWave == 7 && resumed.DefeatedCount == session.Checkpoint.Kills && resumed.DrillRank(2) >= 5, "续守失败");
            scene.Flow.Tick(.1f);
            scene.Flow.PauseForSystem();
            FindButton(scene.Root, "收兵结算").onClick.Invoke();
            Capture(scene, 1920, 1080, Path.Combine(output, "result.png"));
            FindButton(scene.Root, "再战一局").onClick.Invoke();
            Require(scene.Flow.CurrentSession.DefeatedCount == 0 && db.FindLevel("huangjin").Waves.Count == 10, "再战隔离失败");
        }
    }

    private static Button FindButton(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);
    }

    internal static void Capture(UiRefinementChecks.Scene scene, int width, int height, string file, Action inspect = null)
    {
        RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousCamera = scene.Camera.targetTexture;
        float previousAspect = scene.Camera.aspect;
        float previousSize = scene.Camera.orthographicSize;
        Texture2D pixels = null;
        try
        {
            var dummy = new GameObject("安全区", typeof(RectTransform));
            SafeAreaLayout.Apply((RectTransform)dummy.transform, width, height, new Rect(0, 0, width, height));
            UnityEngine.Object.DestroyImmediate(dummy);
            foreach (var item in scene.Root.GetComponentsInChildren<StageBleed>()) item.Refresh();
            foreach (var item in scene.Root.GetComponentsInChildren<StageShift>()) item.Refresh();
            foreach (var item in scene.Root.GetComponentsInChildren<BattleWideStage>()) item.Refresh();
            foreach (var layout in scene.Root.GetComponentsInChildren<HubLayout>())
            {
                layout.Refresh();
                float factor = Mathf.Max(width / 1920f, height / 1080f);
                Vector2 origin = ((RectTransform)layout.transform).anchoredPosition;
                Require(Mathf.Abs(layout.transform.localScale.x - factor) < .001f, "舞台与原画缩放不一致");
                Require(Mathf.Abs(-origin.y + 853 * factor - SafeAreaLayout.ScreenTop - .79f * height) < 1, "武将落脚点偏移");
                Require(Mathf.Abs(origin.x + 543 * factor - SafeAreaLayout.ScreenLeft - (width / 2f - 417 * factor)) < 1, "武将站位偏移");
            }
            scene.Camera.targetTexture = target;
            scene.Camera.aspect = (float)width / height;
            scene.Camera.orthographicSize = (SafeAreaLayout.ScreenBottom - SafeAreaLayout.ScreenTop) / 2;
            Canvas.ForceUpdateCanvases();
            scene.Camera.Render();
            if (inspect != null) inspect();
            RenderTexture.active = target;
            pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(file, pixels.EncodeToPNG());
        }
        finally
        {
            scene.Camera.targetTexture = previousCamera;
            scene.Camera.aspect = previousAspect;
            scene.Camera.orthographicSize = previousSize;
            RenderTexture.active = previous;
            if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
            RenderTexture.ReleaseTemporary(target);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

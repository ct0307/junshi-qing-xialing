using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 使用内存档浏览正式菜单，镜头取自实机界面。定点特效在独立场景中逐项验证。
public static class UiReleaseRc8Checks
{
    private static void Shot(UiRefinementChecks.Scene scene, string dir, string name)
    {
        UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(dir, name + ".png"));
    }

    private static void Press(RectTransform root, string name)
    {
        var button = root.GetComponentsInChildren<Button>().Last(b => b.name == name && b.interactable);
        button.onClick.Invoke();
    }

    public static void Run()
    {
        string dir = Path.GetFullPath("../.planning/endless-v2/release-ui-" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
        Directory.CreateDirectory(dir);
        Debug.Log("RC8 survey: " + dir);
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        var issues = new System.Collections.Generic.List<string>();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            var flow = scene.Flow;
            flow.InitializeStory(StoryCatalog.Load(db));
            Shot(scene, dir, "01-title");
            Press(scene.Root, "启动进入大厅");
            Shot(scene, dir, "02-hub");
            flow.ShowLevels(); Shot(scene, dir, "03-levels");
            flow.ShowIntel(db.FindLevel("hulao")); Shot(scene, dir, "04-intel");
            flow.ShowRoster(db.FindLevel("huangjin")); Shot(scene, dir, "05-roster");
            foreach (string key in new[] { "筛选阵营_all", "筛选阵营_shu", "清空阵容", "推荐阵容", "选将成长1", "选将成长3" })
            {
                var button = scene.Root.GetComponentsInChildren<Button>().First(x => x.name.StartsWith(key, StringComparison.Ordinal));
                var skin = button.transform.Find("器物漆金面").GetComponent<Image>();
                if (skin.sprite == Resources.Load<Sprite>(UiSkin.BtnMist9Slice) && button.GetComponentInChildren<Text>().color.grayscale > .55f)
                    issues.Add("选将浅底浅字 " + key);
            }
            Press(scene.Root, "筛选阵营_shu");
            Press(scene.Root, "选将成长3");
            Shot(scene, dir, "05b-filter");
            flow.ShowMetaRoster(); Shot(scene, dir, "06-gallery");
            flow.ShowMetaAchievements(); Shot(scene, dir, "07-achievements");
            flow.ShowMetaDoctrine(); Shot(scene, dir, "08-doctrine");
            flow.ShowMainMenu();
            flow.OnOpenEndless = () => { };
            Press(scene.Root, "无尽演武");
            var storage = new EndlessStorage((k, fallback) => fallback, (k, v) => { }, () => { });
            using (var stage = new EndlessStage(new UiFactory(), scene.Root, db, storage, null, false, 101))
            {
                Shot(scene, dir, "09-lobby");
                if (!scene.Root.GetComponentsInChildren<Image>().Any(i => i.name == "演武战绩册")) issues.Add("大厅缺战绩册");
                Press(scene.Root, "新开一局");
                Press(scene.Root, "招募_" + stage.Session.Endless.Opening[0]);
                for (int i = 0; i < 54; i++) stage.Step(1f/30f);
                Shot(scene, dir, "10-combat");
                var aw = typeof(EndlessStage).GetMethod("AwakenText", BindingFlags.NonPublic | BindingFlags.Instance);
                if (aw == null || !((string)aw.Invoke(stage, new object[] { 0, 1 })).Contains("碎伤1.2%")) issues.Add("碎伤说明");
                if (!scene.Root.GetComponentsInChildren<RawImage>(true).Any(x => x.name == "左翼边缘延展" && x.rectTransform.sizeDelta.y == 1080f))
                    issues.Add("两翼与主图高度不同");
                if (!scene.Root.GetComponentsInChildren<RawImage>().Any(x => x.name == "演武上沿延伸" && !x.raycastTarget))
                    issues.Add("上下缺少画面延伸");
                Press(scene.Root, "暂停");
                Shot(scene, dir, "11-pause");
                if (!scene.Root.GetComponentsInChildren<Image>().Any(i => i.name == "暂歇战况底板" && i.sprite == Resources.Load<Sprite>(UiSkin.FrameDark9Slice))) issues.Add("暂停页缺战况框");
                Press(scene.Root, "继续守关");
                CheckEffects(stage, scene, dir);
                var handler = typeof(EndlessStage).GetMethod("HandleV2Event", BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (string key in new[] { "echo", "volley", "pursuit" })
                {
                    int active = stage.V2ActiveSpriteFxCount;
                    handler.Invoke(stage, new object[] { new BattleEvent { Kind = "hit", ActualDamage = 100, Target = new Point2(930, 385),
                        HeroId = EndlessRoster.Get(stage.Session.Endless.Roster[0]).Id, ActionKey = "v2.rc7." + key } });
                    if (active == stage.V2ActiveSpriteFxCount) issues.Add("军议追击无独立动效 " + key);
                }
            }
        }
        if (issues.Count > 0) throw new Exception(string.Join(" / ", issues.ToArray()));
        Debug.Log("RC8 survey passed");
    }

    private static void CheckEffects(EndlessStage stage, UiRefinementChecks.Scene scene, string dir)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var handle = typeof(EndlessStage).GetMethod("HandleV2Event", flags);
        var advance = typeof(EndlessStage).GetMethod("UpdateV2SpriteFx", flags);
        var clock = typeof(EndlessStage).GetField("playTime", flags);
        int count = 0;
        for (int h = 0; h < 15; h++)
        {
            float now = (float)clock.GetValue(stage) + 1;
            clock.SetValue(stage, now);
            advance.Invoke(stage, null);
            var ev = new BattleEvent { HeroId = EndlessRoster.Get(h).Id, Kind = "v2_attack",
                ActionKey = "v2.test", Position = new Point2(640, 490), Target = new Point2(1040, 490), SkillRange = 140 };
            handle.Invoke(stage, new object[] { ev });
            ev.Target = new Point2(1300, 490);
            ev.Kind = "v2_effect";
            ev.ActionKey = "v2.test.ult_a";
            handle.Invoke(stage, new object[] { ev });
            for (int glyph = 0; glyph < 3; glyph++)
            {
                clock.SetValue(stage, now + (glyph == 0 ? .10f : .21f));
                advance.Invoke(stage, null);
                var expected = stage.LoadV2SignatureSprite(h, glyph);
                if (expected == null || !scene.Root.GetComponentsInChildren<Image>().Any(img =>
                    img.isActiveAndEnabled && img.sprite == expected && img.color.a > .05f && !img.raycastTarget))
                    throw new Exception("武将特效未显示 " + h + "/" + glyph);
                count++;
            }
            Shot(scene, dir, "fx-" + h.ToString("00"));
        }
        Debug.Log("RC8 visible signature effects: " + count);
    }
}


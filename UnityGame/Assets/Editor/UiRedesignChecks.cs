using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 新中式兵棋 UI 皮肤与战斗减负专项验收：只写独立输出目录，不覆盖历史证据。
public static class UiRedesignChecks
{
    public static void Run()
    {
        string output = Path.GetFullPath("../docs/ui/runtime-ui-redesign-20261201");
        Directory.CreateDirectory(output);
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-topology").text);
        if (CatalogValidator.Validate(db).Count > 0) throw new InvalidOperationException("拓扑数据库校验失败");

        // 1. 校验 25 位新版精修头像/立绘、8 位 Boss、6 种无底座敌兵与 4 张 UI 皮肤纹理全部加载
        foreach (HeroDefinition hero in db.Heroes)
        {
            if (Resources.Load<Texture2D>("Game/PortraitsRefined/" + hero.Id) == null)
                throw new InvalidOperationException("缺失新版精修头像：" + hero.Id);
            if (Resources.Load<Texture2D>("Game/CharactersRefined/" + hero.Id) == null)
                throw new InvalidOperationException("缺失新版精修武将立绘：" + hero.Id);
        }
        foreach (string enemyId in new[] { "infantry", "shield", "cavalry", "archer", "elite", "healer" })
        {
            if (Resources.Load<Texture2D>("Game/EnemiesRefined/" + enemyId) == null)
                throw new InvalidOperationException("缺失新版无底座敌兵：" + enemyId);
        }
        foreach (EnemyDefinition enemy in db.Enemies)
        {
            if (enemy.IsBoss && Resources.Load<Texture2D>("Game/BossesRefined/" + enemy.CharacterId) == null)
                throw new InvalidOperationException("缺失新版精修Boss立绘：" + enemy.CharacterId);
        }
        foreach (string skin in new[] { "paper_grain", "cover_mountain_wash", "stamp_seal_solid", "stamp_forbidden_frame" })
        {
            if (Resources.Load<Texture2D>("Game/UiSkin/" + skin) == null)
                throw new InvalidOperationException("缺失UI皮肤资源：" + skin);
        }

        // 2. 运行核心排版、战场布局、顶栏两行间隙、菜单交互与安全区校验
        YanyiBuild.VerifyProject();
        UiBattleLayoutChecks.Verify(db);
        UiBattleHeaderChecks.Verify(db);
        UiRefinementMenuChecks.Verify(db);
        UiAppStyleChecks.Verify(db, output);

        // 3. 额外采集黄巾备战/布阵/战斗中与赤壁选将/战斗截图（1920x1080）供目视验收
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            LevelDefinition chibi = db.FindLevel("chibi");
            scene.Flow.ShowRoster(chibi);
            CaptureSingle(scene, Path.Combine(output, "roster-chibi-1920.png"));

            LevelDefinition hj = db.FindLevel("huangjin");
            scene.Flow.BeginBattle(hj, new List<string>(hj.RecommendedRoster));
            var battle = scene.Flow.CurrentSession;
            // 招募前 5 位武将并模拟开战
            for (int i = 0; i < 5 && i < hj.RecommendedRoster.Count; i++)
            {
                string id = hj.RecommendedRoster[i];
                SlotDefinition slot = hj.Slots.FirstOrDefault(s => DeploymentRules.IsAvailable(hj, s.Position, battle.Heroes, -1));
                if (slot != null && battle.CanAffordTransaction(db.FindHero(id).Cost))
                    battle.TryRecruit(id, slot.Id);
            }
            scene.Flow.Tick(0);
            CaptureSingle(scene, Path.Combine(output, "battle-huangjin-prep-1920.png"));
            battle.Start();
            for (int step = 0; step < 300; step++) { battle.Tick(1f / 30); scene.Flow.Tick(0); }
            CaptureSingle(scene, Path.Combine(output, "battle-huangjin-running-1920.png"));

            // 虎牢关东向西来敌：验证敌军朝向自动翻转与多兵种同屏表现
            LevelDefinition hulao = db.FindLevel("hulao");
            scene.Flow.BeginBattle(hulao, new List<string>(hulao.RecommendedRoster));
            var hBattle = scene.Flow.CurrentSession;
            for (int i = 0; i < 4 && i < hulao.RecommendedRoster.Count; i++)
            {
                string id = hulao.RecommendedRoster[i];
                SlotDefinition slot = hulao.Slots.FirstOrDefault(s => DeploymentRules.IsAvailable(hulao, s.Position, hBattle.Heroes, -1));
                if (slot != null && hBattle.CanAffordTransaction(db.FindHero(id).Cost))
                    hBattle.TryRecruit(id, slot.Id);
            }
            hBattle.Start();
            for (int step = 0; step < 360; step++) { hBattle.Tick(1f / 30); scene.Flow.Tick(0); }
            CaptureSingle(scene, Path.Combine(output, "battle-hulao-running-1920.png"));
        }

        File.WriteAllText(Path.Combine(output, "verification.json"),
            "{\"Status\":\"Passed\",\"Target\":\"UiRedesign-20261201\"}");
        Debug.Log("UI重塑专项验收全部通过，截图已输出至：" + output);
    }

    private static void CaptureSingle(UiRefinementChecks.Scene scene, string file)
    {
        RenderTexture target = RenderTexture.GetTemporary(1920, 1080, 24);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousCamera = scene.Camera.targetTexture;
        float previousAspect = scene.Camera.aspect;
        Texture2D pixels = null;
        try
        {
            scene.Camera.targetTexture = target;
            scene.Camera.aspect = 1920f / 1080f;
            Canvas.ForceUpdateCanvases();
            scene.Camera.Render();
            RenderTexture.active = target;
            pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(file, pixels.EncodeToPNG());
        }
        finally
        {
            scene.Camera.targetTexture = previousCamera;
            scene.Camera.aspect = previousAspect;
            RenderTexture.active = previous;
            if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
            RenderTexture.ReleaseTemporary(target);
        }
    }
}

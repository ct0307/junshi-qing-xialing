using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 子项目 0（44 名武将扩容）独立自动化验收：只输出至独立截图目录，不覆盖 Relief 历史证据。
public static class UiExpansionChecks
{
    private static readonly string[] NewHeroIds = {
        "liu_bei", "wei_yan", "fa_zheng",
        "dian_wei", "xu_huang", "yu_jin", "zhang_he", "xiahou_dun",
        "sun_quan", "sun_ce", "gan_ning", "zhou_tai", "lu_kang",
        "gao_shun", "chen_gong", "jia_xu", "ju_yi", "yan_liang", "gongsun_zan"
    };

    private static readonly string[] NewVfxNames = {
        "vfx_poison_mist", "vfx_shield_wall", "vfx_shockwave_gold"
    };

    public static void Run()
    {
        string output = Path.GetFullPath("../docs/ui/runtime-expansion-20261214");
        Directory.CreateDirectory(output);

        TextAsset json = Resources.Load<TextAsset>("Game/database-expansion");
        if (json == null) throw new InvalidOperationException("缺少 Game/database-expansion.json");
        GameDatabase db = JsonUtility.FromJson<GameDatabase>(json.text);
        List<string> errors = CatalogValidator.Validate(db);
        if (errors.Count > 0) throw new InvalidOperationException("扩容版配置校验失败：" + string.Join("; ", errors.ToArray()));
        if (db.Heroes.Count != 44) throw new InvalidOperationException("预期 44 名武将，实际：" + db.Heroes.Count);

        var uiCheck = new UiFactory();
        var missingSprites = new List<string>();
        foreach (HeroDefinition hero in db.Heroes)
        {
            if (uiCheck.LoadSprite(hero.SpriteId) == null) missingSprites.Add("立绘:" + hero.Id);
            if (uiCheck.LoadSprite(UiFactory.PortraitPath(hero.Id)) == null) missingSprites.Add("头像:" + hero.Id);
        }
        foreach (string vfx in NewVfxNames)
        {
            if (uiCheck.LoadSprite("Game/EffectsRelief/" + vfx) == null) missingSprites.Add("特效:" + vfx);
        }
        if (missingSprites.Count > 0)
            throw new InvalidOperationException("以下素材缺失：" + string.Join(", ", missingSprites.ToArray()));

        BattleView.SuppressStratagemHintPersistence = true;
        BattleView.SuppressOnboardingPersistence = true;
        try
        {
            using (var scene = new UiRefinementChecks.Scene(db))
            {
                // 1. 主菜单校验：动态显示「四十四名将」
                scene.Flow.ShowMainMenu();
                Require(scene.Root.GetComponentsInChildren<Text>(true).Any(t => t.text == "四十四名将"),
                    "主菜单应动态显示「四十四名将」徽章");
                Capture1920(scene, Path.Combine(output, "01-main-menu-44.png"));

                // 2. 选将页校验：四阵营筛选各显示 11 人，可切换三阶详情
                LevelDefinition hj = db.FindLevel("huangjin");
                MenuViews.SuppressFirstPlayAutoFill = false;
                scene.Flow.ShowRoster(hj);
                Capture1920(scene, Path.Combine(output, "02-roster-all-44.png"));

                string[] factions = { "shu", "wei", "wu", "qun" };
                for (int i = 0; i < factions.Length; i++)
                {
                    string f = factions[i];
                    Button filterBtn = scene.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "筛选阵营_" + f);
                    Require(filterBtn != null, "缺少阵营筛选按钮：" + f);
                    filterBtn.onClick.Invoke();
                    int activeCards = scene.Root.GetComponentsInChildren<Button>(false).Count(b => b.name.StartsWith("选将卡_"));
                    Require(activeCards == 11, "阵营 " + f + " 筛选后应显示 11 张将卡，实际：" + activeCards);
                    Capture1920(scene, Path.Combine(output, "03-roster-" + f + "-11.png"));
                }

                // 抽查新将三阶详情（高顺）
                Button gaoShunCard = scene.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "选将卡_gao_shun");
                Require(gaoShunCard != null, "缺少选将卡_gao_shun");
                gaoShunCard.onClick.Invoke();
                Button tier3Btn = scene.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "选将成长3");
                if (tier3Btn != null) tier3Btn.onClick.Invoke();
                Capture1920(scene, Path.Combine(output, "04-roster-inspect-gao-shun.png"));

                // 3. 战局实测批次 A（前 10 名新将：蜀 3 + 魏 5 + 吴 2）
                var rosterA = new List<string>(NewHeroIds.Take(10));
                RunBattleShowcase(scene, hj, rosterA, output, "05-battle-new-heroes-batchA");

                // 4. 战局实测批次 B（后 9 名新将 + 刘备，覆盖全部 19 新将）
                var rosterB = new List<string>(NewHeroIds.Skip(10));
                rosterB.Add("liu_bei");
                LevelDefinition chibi = db.FindLevel("chibi");
                RunBattleShowcase(scene, chibi, rosterB, output, "06-battle-new-heroes-batchB");
            }
        }
        finally
        {
            BattleView.SuppressStratagemHintPersistence = false;
            BattleView.SuppressOnboardingPersistence = false;
        }
        Debug.Log("UiExpansionChecks 全部通过：44 名武将立绘/头像/3套特效与两批全员战局渲染正常。输出：" + output);
    }

    private static void RunBattleShowcase(UiRefinementChecks.Scene scene, LevelDefinition level, List<string> roster, string output, string prefix)
    {
        scene.Flow.BeginBattle(level, roster);
        BattleSession session = scene.Flow.CurrentSession;
        Button autoDeploy = scene.Root.GetComponentsInChildren<Button>(true)
            .FirstOrDefault(b => b.GetComponentInChildren<Text>(true) != null && b.GetComponentInChildren<Text>(true).text.Contains("一键布阵"));
        if (autoDeploy != null && autoDeploy.interactable) autoDeploy.onClick.Invoke();
        scene.Flow.Tick(0f);
        Require(session.Heroes.Count == roster.Count, level.Id + " 一键布阵后应全员出阵，实际=" + session.Heroes.Count);
        Capture1920(scene, Path.Combine(output, prefix + "-prep.png"));

        Button mainOp = scene.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "战场主操作");
        Require(mainOp != null, "缺少战场主操作开战按钮");
        mainOp.onClick.Invoke();
        for (int step = 0; step < 180; step++)
        {
            scene.Flow.Tick(0.1f);
            if (session.State != BattleState.Running) break;
        }
        Capture1920(scene, Path.Combine(output, prefix + "-combat.png"));
    }

    private static void Capture1920(UiRefinementChecks.Scene scene, string file)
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

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

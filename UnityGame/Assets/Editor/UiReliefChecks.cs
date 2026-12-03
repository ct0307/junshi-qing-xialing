using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 解压玩法 M1 黄巾样板专项自动化验收：只输出至独立目录，不覆盖历史证据。
public static class UiReliefChecks
{
    public static void Run()
    {
        string output = Path.GetFullPath("../docs/ui/runtime-relief-20261202");
        Directory.CreateDirectory(output);

        TextAsset json = Resources.Load<TextAsset>("Game/database-relief");
        if (json == null) throw new InvalidOperationException("缺少 Game/database-relief.json");
        var db = JsonUtility.FromJson<GameDatabase>(json.text);
        List<string> errors = CatalogValidator.Validate(db);
        if (errors.Count > 0) throw new InvalidOperationException("解压版配置校验失败：" + string.Join("; ", errors.ToArray()));

        if (Resources.Load<Texture2D>("Game/UiSkin/stratagem_seal") == null)
            throw new InvalidOperationException("缺少 Game/UiSkin/stratagem_seal");
        if (Resources.Load<Texture2D>("Game/UiSkin/stratagem_rolling_stone") == null)
            throw new InvalidOperationException("缺少 Game/UiSkin/stratagem_rolling_stone");

        // 0. 同步校验选将界面 25 将四段特点说明、动态阶位数值、首屏可见与热区
        UiRefinementMenuChecks.Verify(db);

        BattleView.SuppressStratagemHintPersistence = true;
        try
        {
            using (var scene = new UiRefinementChecks.Scene(db))
            {
                LevelDefinition hj = db.FindLevel("huangjin");
                scene.Flow.ShowRoster(hj);
                scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "选将卡_huang_zhong").onClick.Invoke();
                scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "选将成长2").onClick.Invoke();
                CaptureThree(scene, output, "huangjin-roster-traits");

                scene.Flow.BeginBattle(hj, new List<string>(hj.RecommendedRoster));
                BattleSession battle = scene.Flow.CurrentSession;

                // 1. 备战期间部署关羽+张飞触发蜀合击连线，验证单行顶栏与合击预览
                RecruitNearStart(db, hj, battle, "guan_yu");
                RecruitNearStart(db, hj, battle, "zhang_fei");
                RecruitNearStart(db, hj, battle, "huang_zhong");
                RecruitNearStart(db, hj, battle, "zhou_yu");
                scene.Flow.Tick(0);

                VerifySingleRowHeader(scene.Root, "黄巾备战");
                VerifyViewportRatio(scene.Root, 0.78f);
                Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "下方展开将册" && r.gameObject.activeInHierarchy),
                    "备战期应默认展开将册");
                CaptureThree(scene, output, "huangjin-prep");

                // 2. 点击开战按钮：将册自动收起，沙盘释放约80%视野
                Button mainOp = scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "战场主操作");
                mainOp.onClick.Invoke();
                scene.Flow.Tick(0.1f);
                Require(!scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "下方展开将册" && r.gameObject.activeInHierarchy),
                    "开战后将册应自动收起为窄条");
                Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "下方收起窄条" && r.gameObject.activeInHierarchy),
                    "开战后窄条应可见");
                VerifySingleRowHeader(scene.Root, "黄巾开战");

                // 手动展开再收起
                scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "展开将册").onClick.Invoke();
                Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "下方展开将册" && r.gameObject.activeInHierarchy),
                    "点击展开将册应恢复展开面板");
                scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "收起将册").onClick.Invoke();
                Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "下方收起窄条" && r.gameObject.activeInHierarchy),
                    "点击收起将册应回到窄条");

                // 3. 推进黄巾进入中后段密集人海，直到攒满军令且敌兵聚集（继续补将保证过波与清兵）
                int step = 0;
                while (step < 5000 && battle.State == BattleState.Running && (!battle.StratagemReady || battle.Enemies.Count < 8))
                {
                    foreach (string id in hj.RecommendedRoster)
                    {
                        if (!battle.IsRecruited(id) && battle.Gold >= db.FindHero(id).Cost)
                            RecruitNearStart(db, hj, battle, id);
                    }
                    scene.Flow.Tick(1f / 30f);
                    step++;
                }
                Require(battle.StratagemReady, "推进黄巾后应能攒满军令");
                CaptureThree(scene, output, "huangjin-running-ready");

                // 4. 点击“军师下令”进入瞄准态，再向最密敌群施放滚石
                Button stratagemBtn = scene.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "军师下令");
                Require(stratagemBtn.interactable, "军令蓄满且交战中下令按钮必须可点击");
                stratagemBtn.onClick.Invoke();
                scene.Flow.Tick(1f / 30f);
                Require(battle.StratagemAiming, "点击下令按钮应进入瞄准状态");
                CaptureThree(scene, output, "huangjin-stratagem-aim");

                Point2 target = battle.FindDensestEnemyPosition();
                string err = battle.TryCastStratagem(target);
                Require(err == null, "滚石施放失败：" + err);
                scene.Flow.Tick(1f / 30f);
                CaptureThree(scene, output, "huangjin-stratagem-cast");

                VerifySingleRowHeader(scene.Root, "黄巾下令后");
            }
        }
        finally
        {
            BattleView.SuppressStratagemHintPersistence = false;
        }

        File.WriteAllText(Path.Combine(output, "verification.json"),
            "{\"Status\":\"Passed\",\"Target\":\"Relief-20261202-M1\",\"Level\":\"huangjin\"}");
        Debug.Log("解压玩法 M1 自动化 UI 验收全部通过，截图输出至：" + output);
    }

    private static void RecruitNearStart(GameDatabase db, LevelDefinition lv, BattleSession session, string heroId)
    {
        if (session.IsRecruited(heroId)) return;
        HeroDefinition hero = db.FindHero(heroId);
        if (hero == null || !session.CanAffordTransaction(hero.Cost)) return;
        SlotDefinition best = null;
        float bestDist = float.MaxValue;
        Point2 anchor = lv.Routes[0].Points[Math.Min(4, lv.Routes[0].Points.Count - 1)];
        foreach (SlotDefinition s in lv.Slots)
        {
            if (!DeploymentRules.IsAvailable(lv, s.Position, session.Heroes, -1)) continue;
            float d = Point2.Distance(s.Position, anchor);
            if (d < bestDist) { bestDist = d; best = s; }
        }
        if (best != null) session.TryRecruit(heroId, best.Id);
    }

    private static void VerifyViewportRatio(RectTransform root, float minRatio)
    {
        RectTransform viewport = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "沙盘视口");
        Require(viewport != null, "缺少沙盘视口");
        float ratio = (viewport.rect.width * viewport.rect.height) / (1920f * 1080f);
        Require(ratio >= minRatio, "沙盘占屏不足：" + (ratio * 100f).ToString("0.0") + "% < " + (minRatio * 100f).ToString("0.0") + "%");
    }

    private static void VerifySingleRowHeader(RectTransform root, string context)
    {
        Canvas.ForceUpdateCanvases();
        Text title = root.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "关卡标题");
        Require(title != null, context + "缺少关卡标题");
        Transform battleRoot = title.transform.parent;
        var rects = new List<Rect>();
        var descs = new List<string>();

        foreach (Transform branch in battleRoot)
        {
            if (branch.GetComponent<Text>() == null && branch.GetComponent<Button>() == null && branch.name != "战况情报") continue;
            foreach (Text label in branch.GetComponentsInChildren<Text>())
            {
                if (!label.isActiveAndEnabled || string.IsNullOrWhiteSpace(label.text) || label.color.a <= .01f) continue;
                Rect b = BoundsInRoot(label.rectTransform, root);
                if (b.yMin >= BattleLayout.ReliefHeaderBottom || b.yMax <= 0) continue;
                string desc = context + "：" + label.transform.parent.name + "/" + label.name + "「" + label.text + "」";
                Require(b.xMin >= -.5f && b.xMax <= 1920.5f && b.yMin >= -.5f && b.yMax <= BattleLayout.ReliefHeaderBottom + .5f,
                    desc + "超出单行顶栏边界");
                Require(!label.text.Contains("\n") && !label.text.Contains("\r"), desc + "不应换行");
                UiTypographyChecks.Check(label, desc, true);
                Require(label.cachedTextGenerator.lineCount <= 1, desc + "实际生成多行");
                rects.Add(b);
                descs.Add(desc);
            }
        }
        Require(rects.Count > 0, context + "无顶栏文字");
        for (int i = 0; i < rects.Count; i++)
        {
            for (int j = i + 1; j < rects.Count; j++)
            {
                Rect a = rects[i], b = rects[j];
                float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                float oy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                Require(ox <= .5f || oy <= .5f, descs[i] + " 与 " + descs[j] + " 文本框交叉重叠");
            }
        }
    }

    private static Rect BoundsInRoot(RectTransform target, RectTransform root)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        Vector3 first = root.InverseTransformPoint(corners[0]);
        float minX = first.x, maxX = first.x, minY = -first.y, maxY = -first.y;
        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 p = root.InverseTransformPoint(corners[i]);
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minY = Mathf.Min(minY, -p.y); maxY = Mathf.Max(maxY, -p.y);
        }
        return Rect.MinMaxRect(minX, minY, maxX, maxY);
    }

    private static void CaptureThree(UiRefinementChecks.Scene scene, string output, string name)
    {
        foreach (Vector2Int size in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2400, 1080) })
        {
            RenderTexture target = RenderTexture.GetTemporary(size.x, size.y, 24);
            RenderTexture previous = RenderTexture.active;
            RenderTexture previousCamera = scene.Camera.targetTexture;
            float previousAspect = scene.Camera.aspect;
            Texture2D pixels = null;
            try
            {
                scene.Camera.targetTexture = target;
                scene.Camera.aspect = (float)size.x / size.y;
                Canvas.ForceUpdateCanvases();
                scene.Camera.Render();
                RenderTexture.active = target;
                pixels = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(output, name + "-" + size.x + ".png"), pixels.EncodeToPNG());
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

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

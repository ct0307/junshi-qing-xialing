using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 移动端横屏适配与 UI 体验升级专项验收：独立输出至 docs/ui/runtime-mobile-20261208/，不覆盖历史证据。
public static class UiMobileUpgradeChecks
{
    public static void Run()
    {
        string output = Path.GetFullPath("../docs/ui/runtime-mobile-20261208");
        Directory.CreateDirectory(output);

        // 1. 校验核心贴图与 9-Slice 边界
        Sprite nineSlice = Resources.Load<Sprite>(UiSkin.PanelNineSlicePath);
        Require(nineSlice != null, "缺少 9-Slice 宣纸底框：" + UiSkin.PanelNineSlicePath);
        Require(nineSlice.border.x >= 20f && nineSlice.border.y >= 20f && nineSlice.border.z >= 20f && nineSlice.border.w >= 20f,
            "9-Slice 宣纸底框缺少 Sprite Border，实际：" + nineSlice.border);

        foreach (string path in new[]
        {
            UiSkin.SlotJadeAtlasPath,
            UiSkin.IconGoldPath,
            UiSkin.IconCastlePath,
            UiSkin.IconAudioPath,
            UiSkin.IconPausePath,
            UiSkin.IconBackPath
        })
        {
            Require(Resources.Load<Sprite>(path) != null, "缺少 Phase 2 UI 资源：" + path);
        }

        // 2. 校验安全区算法 22 项回归
        UiSafeAreaChecks.Verify();

        // 3. 校验触屏防遮挡判定逻辑（鼠标严格不偏移，触屏上偏 92px）
        BattleView.ForceTouchOffsetForTest = false;
        var mouseEvent = new PointerEventData(null) { pointerId = -1 };
        var touchEvent = new PointerEventData(null) { pointerId = 0 };
        Require(!BattleView.IsTouchPointer(mouseEvent), "Windows 鼠标拖拽不应触发触屏偏移");
        Require(BattleView.IsTouchPointer(touchEvent), "移动端触屏拖拽应触发防遮挡偏移");
        Require(BattleView.TouchDragOffsetY >= 80f && BattleView.TouchDragOffsetY <= 100f,
            "触屏拖拽偏移应在 80~100px 范围内，实际：" + BattleView.TouchDragOffsetY);

        // 4. 加载正式 Relief 数据库并走完四页菜单 + 战斗备战/开战全流程
        TextAsset json = Resources.Load<TextAsset>("Game/database-relief");
        Require(json != null, "缺少 Game/database-relief.json");
        GameDatabase db = JsonUtility.FromJson<GameDatabase>(json.text);
        List<string> errors = CatalogValidator.Validate(db);
        Require(errors.Count == 0, "数据库校验失败：" + string.Join("; ", errors.ToArray()));

        BattleView.SuppressStratagemHintPersistence = true;
        BattleView.SuppressOnboardingPersistence = true;
        MenuViews.SuppressFirstPlayAutoFill = false;

        using (var scene = new UiRefinementChecks.Scene(db))
        {
            // 同步模拟 YanyiGame 20:9 全屏宣纸出血底色，核实真实宽屏无深色黑边。
            scene.Camera.backgroundColor = BattlePalette.Silk;
            // 4.1 主界面：无名将白底铭牌与标语底牌，右上角声音设置图标可打开面板
            Require(!scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name.StartsWith("主菜单名将铭牌_") || r.name == "宣传语底牌"),
                "主界面不应再保留压在立绘上的白底铭牌或标语底框");
            Button audioBtn = scene.Root.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "声音设置");
            Require(audioBtn != null, "主界面缺少右上角声音设置图标按钮");
            Require(audioBtn.GetComponent<Image>().raycastPadding.x < 0f, "声音设置按钮应设置负值 raycastPadding 扩大热区");
            CaptureDual(scene, output, "01-main");
            audioBtn.onClick.Invoke();
            Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "声音设置面板"), "点击音量图标未能打开声音设置面板");
            Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "音量进度"), "声音设置面板缺少青玉音量进度条");
            CaptureDual(scene, output, "01b-audio-settings");
            scene.Flow.HandleBack();

            // 4.2 选择战役：五关同屏预览 + 精简战绩 + 已通关右上朱砂印章
            scene.Flow.Progress.RecordVictory("huangjin", 30);
            scene.Flow.ShowLevels();
            foreach (LevelDefinition level in scene.Flow.CampaignLevels)
            {
                Button node = scene.Root.GetComponentsInChildren<Button>().Single(b => b.name == "战役卡_" + level.Id);
                node.onClick.Invoke();
                Require(scene.Root.GetComponentsInChildren<Text>().Any(t => t.text == level.Name && t.transform.parent.name == "战役预览"),
                    "战役预览未切换到 " + level.Name);
                scene.Root.GetComponentsInChildren<Button>().Single(b => b.name == "战役查看敌情").onClick.Invoke();
                Require(scene.Flow.PageKind == "Intel" && scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.StartsWith(level.Name)),
                    "战役跳转错误 " + level.Name);
                if (level.BossHeroIds.Count == 3) CaptureDual(scene, output, "03-intel-final");
                scene.Flow.ShowLevels();
            }
            scene.Root.GetComponentsInChildren<Button>().Single(b => b.name == "战役卡_huangjin").onClick.Invoke();
            Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "已通关印章"), "已通关战役缺少地图右上角朱砂印章");
            Require(!scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("旧版历史")), "选择战役页不应再展示冗余旧版历史行");
            CaptureDual(scene, output, "02-levels");

            // 4.3 敌将情报：地图战术标注 + 属性胶囊 + 本关军备卡
            LevelDefinition hj = db.FindLevel("huangjin");
            scene.Flow.ShowIntel(hj);
            Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "战术路线标注"), "敌将情报页缺少地图战术路线标注图层");
            Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "本关军备卡"), "敌将情报页缺少本关军备小卡片");
            Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "属性胶囊"), "敌将情报页缺少敌将属性胶囊");
            Require(scene.Root.GetComponentsInChildren<Text>(true).Any(t => t.text.Contains("第10波") && t.text.Contains("12300")),
                "黄巾敌将情报应按波次系数显示第10波实际生命 12300");
            CaptureDual(scene, output, "03-intel-huangjin");

            // 4.4 战前选将：纵向 ScrollRect + 卡高>=150 + 默认选中首位可用武将 + 阵营筛选
            scene.Flow.ShowRoster(hj);
            ScrollRect rosterScroll = scene.Root.GetComponentsInChildren<ScrollRect>().FirstOrDefault(s => s.name == "选将滑动视口");
            Require(rosterScroll != null && rosterScroll.vertical && !rosterScroll.horizontal, "战前选将页缺少纵向 ScrollRect");
            Button sampleCard = scene.Root.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name.StartsWith("选将卡_"));
            Require(sampleCard != null && ((RectTransform)sampleCard.transform).rect.height >= 150f, "选将单卡高度应 >= 150px");
            Text detailTitle = scene.Root.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "选将详情");
            Require(detailTitle != null && !string.IsNullOrWhiteSpace(detailTitle.text) && !detailTitle.text.Contains("点击武将查看"),
                "进入选将页应默认选中首位可用武将，消除右侧详情空白");
            CaptureDual(scene, output, "04-roster-all");

            Func<string, Button> find = id => scene.Root.GetComponentsInChildren<Button>().Single(b => b.name == id);
            RectTransform detailContent = scene.Root.GetComponentsInChildren<RectTransform>().Single(t => t.name == "选将详情内容");
            foreach (HeroDefinition hero in db.Heroes)
            {
                find("选将卡_" + hero.Id).onClick.Invoke();
                for (int tier = 1; tier <= 3; tier++)
                {
                    find("选将成长" + tier).onClick.Invoke();
                    Require(detailTitle.text.Contains(hero.Name) && detailTitle.text.Contains(tier + "阶"), "详情未同步 " + hero.Name);
                    float bottom = 0;
                    foreach (Text paragraph in detailContent.GetComponentsInChildren<Text>())
                    {
                        UiTypographyChecks.Check(paragraph, hero.Name + tier + "阶/" + paragraph.name);
                        float y = -paragraph.rectTransform.anchoredPosition.y;
                        Require(y >= bottom, "武将详情段落重叠 " + hero.Name);
                        bottom = y + paragraph.rectTransform.rect.height;
                    }
                    Require(bottom <= detailContent.rect.height, "成长说明不能滑到末尾 " + hero.Name);
                }
            }
            Debug.Log("选将详情通过 " + db.Heroes.Count * 3 + " 组阶位检查");
            find("选将卡_" + hj.RecommendedRoster[0]).onClick.Invoke();
            find("推荐阵容").onClick.Invoke();
            Require(scene.Root.GetComponentsInChildren<Image>().Count(t => t.name == "已选头像" && t.enabled) == 10, "推荐阵容应填满十个席位");
            CaptureDual(scene, output, "04b-roster-full");
            find("清空阵容").onClick.Invoke();
            find("选择_" + hj.BossHeroIds[0]).onClick.Invoke();
            Require(!find("进入沙盘  ›").interactable, "清空后不得通过选择本关敌将进入战斗");
            find("选择_" + hj.RecommendedRoster[0]).onClick.Invoke();
            Require(find("进入沙盘  ›").interactable, "选择首名守将后应能出阵");
            Button shuFilter = scene.Root.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "筛选阵营_shu");
            Require(shuFilter != null, "战前选将页缺少蜀阵营筛选按钮");
            shuFilter.onClick.Invoke();
            Require(scene.Root.GetComponentsInChildren<Image>().Count(t => t.name == "已选头像" && t.enabled) == 1, "切换阵营不应清空队列");
            int shuVisible = scene.Root.GetComponentsInChildren<Button>(false).Count(b => b.name.StartsWith("选将卡_"));
            Require(shuVisible > 0 && shuVisible < db.Heroes.Count, "阵营筛选未能过滤武将列表");
            scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "筛选阵营_all").onClick.Invoke();

            // 4.5 战斗沙盘（备战期）：玉石阵台图集 + 备战/开战共用十将底部快捷条 + 朱砂开战按钮 + 空阵确认
            scene.Flow.BeginBattle(hj, new List<string>(hj.RecommendedRoster));
            JadePedestalGraphic pedestals = scene.Root.GetComponentsInChildren<JadePedestalGraphic>(true).FirstOrDefault();
            Require(pedestals != null && pedestals.HasAtlas && pedestals.gameObject.activeInHierarchy, "战斗沙盘未激活高清玉石阵台图集渲染器");
            Require(scene.Root.GetComponentsInChildren<Button>(false).Count(b => b.name.StartsWith("快捷将牌_")) == hj.RecommendedRoster.Count,
                "备战期应使用与开战统一的单行 10 将底部将牌");
            Require(!scene.Root.GetComponentsInChildren<Button>(true).Any(b => b.name == "将册分页"), "备战期将册不应再保留 1/2 翻页按钮");
            Require(!scene.Root.GetComponentsInChildren<Text>(true).Any(t => t.text == "免费出阵"), "备战武将卡不应再同时出现重复的免费出阵标签");
            Button startBtn = scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "战场主操作");
            Require(startBtn.GetComponent<Image>().color == BattlePalette.Danger, "备战期开战按钮应采用朱砂红高亮");
            Require(startBtn.GetComponent<Image>().raycastPadding.x < 0f, "主操作按钮应设置负值 raycastPadding 扩大热区");
            CaptureDual(scene, output, "05-battle-prep");

            // 验证零人出阵点开战会弹出确认框，不直接吞掉免费部署机会
            startBtn.onClick.Invoke();
            Require(scene.Flow.CurrentSession.State == BattleState.Preparation, "零人出阵点开战应先弹确认框而非直接开战");
            Button cancelEmptyStart = scene.Root.GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == "空阵返回布阵");
            Require(cancelEmptyStart != null, "空阵开战确认框缺少返回布阵按钮");
            Image blocker = scene.Root.GetComponentsInChildren<Image>().Single(t => t.name == "空阵确认遮罩");
            Require(blocker.raycastTarget && blocker.GetComponent<StageBleed>() != null, "空阵确认必须拦截全屏输入");
            RectTransform dialog = scene.Root.GetComponentsInChildren<RectTransform>().Single(t => t.name == "空阵确认底");
            CaptureDual(scene, output, "05b-empty-confirm");
            Vector3 center = scene.Root.InverseTransformPoint(dialog.TransformPoint(dialog.rect.center));
            Require(Mathf.Abs(center.x - 960f) < 1 && Mathf.Abs(center.y + 540f) < 1, "宽屏空阵弹窗中心偏移 " + center);
            cancelEmptyStart.onClick.Invoke();

            // 4.6 一键布阵 + 开战（切换底部单行 10 将条 + 选中武将就地气泡）
            Button autoBtn = scene.Root.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.GetComponentInChildren<Text>(true) != null && b.GetComponentInChildren<Text>(true).text.Contains("一键布阵"));
            Require(autoBtn != null, "备战期缺少一键布阵按钮");
            autoBtn.onClick.Invoke();
            scene.Flow.Tick(0f);
            startBtn.onClick.Invoke();
            scene.Flow.Tick(0.25f);
            Require(scene.Root.GetComponentsInChildren<Button>(false).Count(b => b.name.StartsWith("快捷将牌_")) == hj.RecommendedRoster.Count,
                "开战后应保留底部单行 10 将快捷指挥条");
            // 点击首位快捷将牌触发就地气泡
            scene.Root.GetComponentsInChildren<Button>(false).First(b => b.name.StartsWith("快捷将牌_")).onClick.Invoke();
            scene.Flow.Tick(0f);
            Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "武将就地气泡" && r.gameObject.activeInHierarchy),
                "点击快捷将牌应弹出武将就地操作气泡");
            CaptureDual(scene, output, "06-battle-running");

            // 4.7 暂停弹窗（验证 9-Slice 回纹框与热区）
            scene.Flow.PauseBattle();
            CaptureDual(scene, output, "07-pause-modal");
            scene.Flow.HandleBack();

            // 4.8 第二关虎牢合战（验证重绘 2K 地图画风统一与玉石阵台坐标贴合）
            LevelDefinition hulao = db.FindLevel("hulao");
            scene.Flow.BeginBattle(hulao, new List<string>(hulao.RecommendedRoster));
            CaptureDual(scene, output, "08-hulao-prep");

            // 在实际战场坐标层上逐关摆放最北端敌将，核对脚底位置和生命条上边缘。
            UiFactory probeUi = new UiFactory();
            foreach (LevelDefinition level in db.Levels)
            {
                scene.Flow.BeginBattle(level, new List<string>(level.RecommendedRoster));
                RectTransform ground = scene.Root.GetComponentsInChildren<RectTransform>().Single(t => t.name == "战场坐标层");
                Point2 north = level.Routes.SelectMany(r => r.Points).OrderBy(p => p.Y).First();
                EnemyDefinition boss = db.Enemies.First(e => e.IsBoss && e.CharacterId == level.BossHeroIds.Last());
                RectTransform marks = probeUi.Rect(ground, "北侧血条测试", 0, 0, 1920, 1080);
                UnitView unit = new UnitView(probeUi, ground, true, BattleLayout.ReliefGroundScale, marks, true);
                unit.SetDefinition(boss.SpriteId, boss.Name, 195, true);
                unit.Place(north, 0, .7f, false, false, 1);
                unit.SetHealthLane(0);
                unit.Animate(1);
                Canvas.ForceUpdateCanvases();
                RectTransform bar = marks.GetComponentsInChildren<RectTransform>().First(t => t.name == "生命底");
                Vector3 top = scene.Root.InverseTransformPoint(bar.TransformPoint(new Vector3(0, bar.rect.yMax)));
                Require(-top.y >= BattleLayout.ReliefHeaderBottom, level.Id + " 敌将血条被顶栏遮挡 " + top);
                Require(Vector2.Distance(unit.Root.anchoredPosition, new Vector2(north.X, -north.Y)) < .1f, level.Id + " 敌将脚底偏移");
                if (level.Id == "chibi") CaptureDual(scene, output, "09-chibi-north");
                unit.SetDefinition(boss.SpriteId, "", 112, false);
                Require(Mathf.Approximately(unit.Root.localScale.x, 1), "对象池复用后残留缩放");
            }
            Debug.Log("五关最北路径敌将血条、落脚及复用通过");

            // 用真实漏兵结算验证失守摘要与详情切换。
            scene.Flow.BeginBattle(hj, new List<string>(hj.RecommendedRoster));
            BattleSession failed = scene.Flow.CurrentSession;
            failed.Start();
            failed.SetSpeed(3);
            for (int i = 0; i < 500 && failed.State == BattleState.Running; i++) failed.Tick(1);
            Require(failed.State == BattleState.Defeat, "空阵样本未失守");
            scene.Flow.Tick(0);
            Require(scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("再战建议")), "失守页缺少建议");
            CaptureDual(scene, output, "10-defeat");
            find("竞速详情开关").onClick.Invoke();
            CaptureDual(scene, output, "11-details");

            scene.Flow.BeginBattle(hj, new List<string>(hj.RecommendedRoster));
            BattleSession win = scene.Flow.CurrentSession;
            foreach (var slot in win.SuggestPrepFormation(hj.RecommendedRoster))
                Require(win.TryRecruit(slot.Key, slot.Value) == null, "黄巾推荐阵容布阵失败");
            win.Start();
            for (int i = 0; i < 600 && win.State == BattleState.Running; i++)
            {
                foreach (HeroUnit hero in win.Heroes)
                    if (hero.Level < BattleSession.MaxHeroLevel && win.CanAffordTransaction(win.GetUpgradeCost(hero.SlotId)))
                        win.TryUpgrade(hero.SlotId);
                scene.Flow.Tick(1f);
            }
            Require(win.State == BattleState.Victory, "黄巾常速样本未取得胜利");
            Require(scene.Root.GetComponentsInChildren<Text>().Any(t => t.text == "守关大捷"), "胜利页未显示");
            CaptureDual(scene, output, "12-victory");
            Debug.Log("黄巾胜负双向结算通过");
        }

        Debug.Log("移动端横屏适配与UI升级专项验收通过！截图已输出至：" + output);
    }

    private static void CaptureDual(UiRefinementChecks.Scene scene, string output, string name)
    {
        // 同时验证 16:9 (1920x1080) 与 20:9 (2400x1080) 两个核心视口下的字体无截断与布局无错位。
        foreach (Vector2Int size in new[] { new Vector2Int(1920, 1080), new Vector2Int(2400, 1080) })
        {
            var dummy = new GameObject("CaptureSafeArea", typeof(RectTransform));
            SafeAreaLayout.Apply((RectTransform)dummy.transform, size.x, size.y, new Rect(0, 0, size.x, size.y));
            UnityEngine.Object.DestroyImmediate(dummy);
            foreach (StageBleed b in scene.Root.GetComponentsInChildren<StageBleed>(true)) b.Refresh();
            foreach (StageShift s in scene.Root.GetComponentsInChildren<StageShift>(true)) s.Refresh();
            foreach (BattleWideStage w in scene.Root.GetComponentsInChildren<BattleWideStage>(true)) w.Refresh();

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
                foreach (Text label in scene.Root.GetComponentsInChildren<Text>())
                {
                    if (!label.isActiveAndEnabled || string.IsNullOrWhiteSpace(label.text)) continue;
                    // 跳过被 RectMask2D 裁出视口的未滚动项文字，仅校验可见节点。
                    UiTypographyChecks.Check(label, name + "/" + label.name + ":" + label.text);
                }
                scene.Camera.Render();
                RenderTexture.active = target;
                pixels = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(output, name + "-" + size.x + "x" + size.y + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
                RenderTexture.active = previous;
                scene.Camera.targetTexture = previousCamera;
                scene.Camera.aspect = previousAspect;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

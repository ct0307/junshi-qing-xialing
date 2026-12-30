using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 「沙盘会战 · 军师对弈」双分辨率（1920x1080 & 2400x1080）全流程自动化交互与截图验收。
public static class UiPvpChecks
{
    private static int passed;

    private static void Check(bool cond, string msg)
    {
        if (!cond) throw new InvalidOperationException("PVP CAMPAIGN UI CHECK FAIL: " + msg);
        passed++;
    }

    private static string ScreenText(RectTransform root)
    {
        return string.Join("\n", root.GetComponentsInChildren<Text>().Where(t => t.enabled).Select(t => t.text).ToArray());
    }

    private static void CheckTouchText(RectTransform root, string page)
    {
        string text = ScreenText(root);
        Check(!System.Text.RegularExpressions.Regex.IsMatch(text, @"Space|ESC|空格|快捷键|\b[QREXBV]\b|MapHash|pvp-campaign-v1|tools/|\.py\b"),
            page + " 在触屏界面显示键盘提示或协议标识");
    }

    private static void SetResolutionAndFit(UiRefinementChecks.Scene scene, int w, int h)
    {
        ((RectTransform)scene.Root.parent).sizeDelta = new Vector2(w, h);
        scene.Camera.transform.position = new Vector3(w * 0.5f, -h * 0.5f, -100f);
        SafeAreaLayout.Apply(scene.Root, w, h, new Rect(0, 0, w, h));
        Canvas.ForceUpdateCanvases();
    }

    private static void Capture(UiRefinementChecks.Scene scene, string dir, string name)
    {
        Vector2 size = ((RectTransform)scene.Root.parent).sizeDelta;
        UiMobileChecks.Capture(scene, (int)size.x, (int)size.y, Path.Combine(dir, name + ".png"),
            () => Check(Mathf.Abs(scene.Camera.aspect - size.x / size.y) < 0.001f
                && scene.Root.sizeDelta == new Vector2(1920, 1080), name + " 画布比例异常"));
    }

    private static Button FindBtn(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<Button>(true)
            .LastOrDefault(b => b.name == name && b.gameObject.activeInHierarchy);
    }

    private static void Click(RectTransform root, string name)
    {
        Button btn = FindBtn(root, name);
        Check(btn != null && btn.interactable, "按钮缺失或不可点击：" + name);
        btn.onClick.Invoke();
        Canvas.ForceUpdateCanvases();
    }

    private static void CheckLineup(RectTransform root, int count)
    {
        var portraits = root.GetComponentsInChildren<Image>().Where(i => i.name.StartsWith("合影_")).ToArray();
        var choices = root.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("PvP_全池将_")).ToArray();
        Check(portraits.Length == count && choices.Length == count, "已选武将和临水合影人数不符");
        for (int i = 0; i < count; i++)
        {
            string id = choices[i].name.Substring("PvP_全池将_".Length);
            var portrait = portraits[i];
            Check(portrait.name == "合影_" + id && portrait.sprite != null && choices[i].interactable &&
                choices[i].image.sprite == GuijinTheme.Face(GuijinTheme.Finish.SelectedPortrait), "合影与将牌不同步 " + id);
            Check(!portrait.raycastTarget && !RectsOverlap(portrait.rectTransform, choices[i].GetComponent<RectTransform>())
                && (i == 0 || !RectsOverlap(portrait.rectTransform, portraits[i - 1].rectTransform)), "合影压到将牌或相邻武将 " + id);
        }
        var deck = portraits[0].transform.parent;
        Check(deck.GetComponentsInChildren<Graphic>().All(x => !x.raycastTarget), "合影挡住编阵操作");
    }

    private static bool RectsOverlap(RectTransform a, RectTransform b)
    {
        Vector3[] ca = new Vector3[4];
        Vector3[] cb = new Vector3[4];
        a.GetWorldCorners(ca);
        b.GetWorldCorners(cb);
        Rect ra = new Rect(ca[0].x, ca[0].y, ca[2].x - ca[0].x, ca[2].y - ca[0].y);
        Rect rb = new Rect(cb[0].x, cb[0].y, cb[2].x - cb[0].x, cb[2].y - cb[0].y);
        return ra.Overlaps(rb);
    }

    public static void Run()
    {
        passed = 0;
        TextAsset dbAsset = Resources.Load<TextAsset>("Game/database-meta");
        Check(dbAsset != null, "缺少 database-meta.json");
        GameDatabase db = JsonUtility.FromJson<GameDatabase>(dbAsset.text);
        TextAsset catAsset = Resources.Load<TextAsset>("Game/pvp-campaign-catalog");
        Check(catAsset != null, "缺少 pvp-campaign-catalog.json");
        PvpCampaignCatalog catalog = JsonUtility.FromJson<PvpCampaignCatalog>(catAsset.text);
        Check(catalog != null && catalog.ProtocolVersion == "pvp-campaign-v1" && catalog.Maps.Count == 3,
            "pvp-campaign-catalog.json 协议或战图数量异常");

        string[] mapRes = { "Game/MapsPvp/pvp_bowang", "Game/MapsPvp/pvp_chibi", "Game/MapsPvp/pvp_dingjun" };
        for (int i = 0; i < mapRes.Length; i++)
            Check(Resources.Load<Sprite>(mapRes[i]) != null || Resources.Load<Texture2D>(mapRes[i]) != null, "缺少底图 " + mapRes[i]);

        string outDir = UiCheckOutput.Prepare("pvp-campaign");
        PvpGuideOverlay.SuppressPersistence = true;
        PvpGuideOverlay.ResetSessionGuideFlags();
        PvpFeelDirector.SuppressPersistence = true;
        PvpFeelDirector.ReducedFlash = false;

        using (var scene = new UiRefinementChecks.Scene(db))
        {
            // 1. 帅帐入口文案与 4 联 Dock 零重叠
            SetResolutionAndFit(scene, 1920, 1080);
            Click(scene.Root, "启动进入大厅");
            Button pvpEntry = FindBtn(scene.Root, "沙盘演武");
            Button dockMap = FindBtn(scene.Root, "大厅山河舆图");
            Button dockRoster = FindBtn(scene.Root, "主菜单名将录");
            Button endlessBtn = FindBtn(scene.Root, "无尽演武");
            Check(pvpEntry != null && dockMap != null && dockRoster != null && endlessBtn != null, "帅帐核心入口缺失");
            Text entryTxt = pvpEntry.GetComponentInChildren<Text>(true);
            Check(entryTxt != null && entryTxt.text.Contains("沙盘会战 · 军师对弈"), "帅帐入口文案应为「沙盘会战 · 军师对弈」");
            Check(!RectsOverlap(pvpEntry.GetComponent<RectTransform>(), dockMap.GetComponent<RectTransform>()), "沙盘演武与底部山河舆图重叠");
            Check(!RectsOverlap(pvpEntry.GetComponent<RectTransform>(), dockRoster.GetComponent<RectTransform>()), "沙盘演武与底部名将录重叠");
            Check(!RectsOverlap(pvpEntry.GetComponent<RectTransform>(), endlessBtn.GetComponent<RectTransform>()), "沙盘演武与无尽演武重叠");
            Capture(scene, outDir, "00-hub-pvp-campaign-1920x1080");

            var testMetaStorage = new InMemoryMetaStorage();
            var testMeta = new MetaProfileService(testMetaStorage, db);
            int meritBefore = testMeta.MeritBalance;
            var testPvpStorage = new InMemoryMetaStorage();

            var desktopUi = new UiFactory(false);
            using (var desktop = new PvpStage(desktopUi, scene.Root, db, () => { }, 202, testMeta, testPvpStorage))
            {
                Check(ScreenText(scene.Root).Contains("Space"), "桌面大厅应保留暂停快捷键");
                Click(scene.Root, "PvP_演武指南");
                Check(ScreenText(scene.Root).Contains("Q 瞄准") && ScreenText(scene.Root).Contains("V 伏兵"), "桌面指南缺少快捷键");
            }
            desktopUi.ReleaseArt();
            using (var stage = new PvpStage(new UiFactory(true), scene.Root, db, () => { }, 202, testMeta, testPvpStorage))
            {
                Check(stage.InLobby, "打开 PvpStage 后应处于大厅");
                CheckTouchText(scene.Root, "对战大厅");
                Check(ScreenText(scene.Root).Contains("点右上角暂停") && ScreenText(scene.Root).Contains("双方需使用相同版本和地图"),
                    "对战大厅缺少暂停或联机说明");
                Check(stage.GuijinArt != null && stage.GuijinArt.HeroFace44Count == 44 && stage.GuijinArt.HeroBody44Count == 44,
                    "应完整加载 44 将归津头像与立绘");
                Capture(scene, outDir, "01-lobby-1920x1080");
                SetResolutionAndFit(scene, 2400, 1080);
                Capture(scene, outDir, "01b-lobby-2400x1080");
                SetResolutionAndFit(scene, 1920, 1080);

                Check(FindBtn(scene.Root, "PvP_战图_pvp_chibi") == null && FindBtn(scene.Root, "PvP_难度_2") == null
                    && FindBtn(scene.Root, "PvP_开始单人会战") == null, "模式选择页提前露出单人设置");
                SetResolutionAndFit(scene, 844, 390);
                Capture(scene, outDir, "01c-lobby-844x390");
                Click(scene.Root, "PvP_单人备战");
                Check(FindBtn(scene.Root, "PvP_进入联机房") == null && FindBtn(scene.Root, "PvP_博望演练") == null,
                    "单人备战不应混入联机和演练入口");
                CheckTouchText(scene.Root, "单人备战");
                Capture(scene, outDir, "01d-solo-844x390");
                SetResolutionAndFit(scene, 1920, 1080);
                Capture(scene, outDir, "01e-solo-1920x1080");

                // 2. 三图切换 + 三档名帅切换
                Click(scene.Root, "PvP_战图_pvp_chibi");
                Check(stage.SelectedMapId == "pvp_chibi", "应切换至赤壁连环岸");
                Click(scene.Root, "PvP_战图_pvp_dingjun");
                Check(stage.SelectedMapId == "pvp_dingjun", "应切换至定军山险道");
                Click(scene.Root, "PvP_战图_pvp_bowang");
                Click(scene.Root, "PvP_难度_2");
                Check(stage.SelectedAiTier == PvpAiTier.Master, "应切换至毒士·司马懿");
                Click(scene.Root, "PvP_阵营_1");
                stage.Back();
                Check(FindBtn(scene.Root, "PvP_单人备战") != null && FindBtn(scene.Root, "PvP_开始单人会战") == null,
                    "系统返回应回到模式选择");
                Click(scene.Root, "PvP_单人备战");
                Check(stage.SelectedAiTier == PvpAiTier.Master && stage.SelectedSideOption == 1
                    && stage.SelectedMapId == "pvp_bowang", "切换页面丢失单人设置");
                Click(scene.Root, "PvP_阵营_0");
                Click(scene.Root, "PvP_难度_1");

                // 3. 6 将整军编阵 + 44 将筛选 + 3 绝计切换 + 战绩簿
                Click(scene.Root, "PvP_整军编阵");
                Check(stage.IsLoadoutOpen, "整军编阵弹窗应打开");
                Click(scene.Root, "PvP_阵营筛_talents");
                var talents = scene.Root.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("PvP_全池详_")).ToList();
                Check(talents.Count == 12 && ScreenText(scene.Root).Contains("仅限本地演练"), "博望十二将与范围说明");
                Capture(scene, outDir, "talents-01-roster");
                foreach (var inspect in talents)
                {
                    string id = inspect.name.Substring("PvP_全池详_".Length);
                    Click(scene.Root, inspect.name);
                    var special = BowangTalent.Find(id);
                    Check(special != null && ScreenText(scene.Root).Contains(special.Rule), "绝活规则缺失 " + id);
                    if (id == "lv_meng") Capture(scene, outDir, "talents-02-detail");
                    Click(scene.Root, "PvP_详情关闭");
                }
                Click(scene.Root, "PvP_阵营筛_shu");
                Click(scene.Root, "PvP_阵营筛_selected");
                CheckLineup(scene.Root, 6);
                var last = scene.Root.GetComponentsInChildren<Button>().Last(b => b.name.StartsWith("PvP_全池将_")).name;
                Click(scene.Root, last);
                CheckLineup(scene.Root, 5);
                Click(scene.Root, "PvP_阵营筛_all");
                Check(!scene.Root.GetComponentsInChildren<Image>().Any(i => i.name.StartsWith("合影_")), "全池筛选残留合影");
                for (int page = 1; page < 4 && FindBtn(scene.Root, last) == null; page++)
                    Click(scene.Root, "PvP_编阵下页");
                Click(scene.Root, last);
                Click(scene.Root, "PvP_阵营筛_selected");
                CheckLineup(scene.Root, 6);
                Click(scene.Root, "PvP_选军策_camp_eight_mist");
                Click(scene.Root, "PvP_选军策_camp_fire_chain");
                Capture(scene, outDir, "02-loadout-6hero-1920x1080");
                Click(scene.Root, "PvP_编阵保存");
                Check(!stage.IsLoadoutOpen, "保存后编阵弹窗应关闭");

                Click(scene.Root, "PvP_段位战绩");
                Check(stage.IsCareerOpen, "战绩簿应打开");
                Capture(scene, outDir, "03-career-1920x1080");
                Click(scene.Root, "PvP_战绩关闭");

                // 4. 军师指南
                Click(scene.Root, "PvP_演武指南");
                Check(stage.IsGuideManualOpen, "军师指南应打开");
                CheckTouchText(scene.Root, "军师指南");
                Click(scene.Root, "PvP_指南关闭");

                Click(scene.Root, "PvP_返回选模式");
                CheckBowangDrill(scene, stage, outDir);
                Check(stage.InLobby && testMeta.MeritBalance == meritBefore, "演练退出后不可入账");

                // 5. 进入单人沙盘会战：20s 密筹 -> 首局引导 -> 派兵 -> 立即开战
                Click(scene.Root, "PvP_单人备战");
                Click(scene.Root, "PvP_开始单人会战");
                Check(!stage.InLobby && stage.Phase == CampaignPhase.OpeningPrep, "应进入 20s 密筹阶段");
                Check(stage.IsPrepGuideVisible, "首局应展示 3 步非阻塞引导");
                Capture(scene, outDir, "04-prep-1920x1080");
                for (int step = 1; step <= 3; step++)
                {
                    CheckTouchText(scene.Root, "首局引导" + step);
                    if (step < 3) Click(scene.Root, "PvP_引导下一步");
                }
                Click(scene.Root, "PvP_引导跳过");
                Check(!stage.IsPrepGuideVisible, "跳过引导应隐藏");

                // 两步操作：点第一名名将兵牌 -> 点中军要隘出征
                string hero0 = stage.ProfileService.ActiveLoadout.HeroIds[0];
                string hero1 = stage.ProfileService.ActiveLoadout.HeroIds[1];
                Click(scene.Root, "PvP_兵牌_" + hero0);
                Click(scene.Root, "PvP_节点_pass_center");
                Click(scene.Root, "PvP_锁定开战");
                Check(stage.Phase == CampaignPhase.Battle, "锁定密筹后应立即开战");

                // 派第二名名将前往北路林隘设伏 + 派斥候与疑兵
                Click(scene.Root, "PvP_兵牌_" + hero1);
                Click(scene.Root, "PvP_伏点_amb_nw");
                Click(scene.Root, "PvP_支援路_0");
                Click(scene.Root, "PvP_支援_aux_scout");
                Click(scene.Root, "PvP_支援路_2");
                Click(scene.Root, "PvP_支援_aux_decoy");

                // 验证 Space 战术暂停下令
                Click(scene.Root, "PvP_暂停开关");
                Check(stage.IsSinglePlayerPaused, "应进入战术暂停态");
                Click(scene.Root, "PvP_兵牌_" + hero0);
                Click(scene.Root, "PvP_浮控_劫粮");
                Click(scene.Root, "PvP_暂停开关");
                Check(!stage.IsSinglePlayerPaused, "再次点击应恢复推演");

                // 推进实战并检验核心控件零重叠 + 绝计瞄准释放
                for (int i = 0; i < 45; i++)
                {
                    stage.Match.Session.Tick(0.25f);
                    stage.UpdatePlayer();
                }
                Button pauseBtn = FindBtn(scene.Root, "PvP_暂停开关");
                Button orbBtn = FindBtn(scene.Root, "PvP_绝计球");
                Button scoutBtn = FindBtn(scene.Root, "PvP_支援_aux_scout");
                Check(pauseBtn != null && orbBtn != null && scoutBtn != null, "战斗核心控件缺失");
                Check(!RectsOverlap(orbBtn.GetComponent<RectTransform>(), scoutBtn.GetComponent<RectTransform>()), "绝计球与支援兵按钮重叠");
                Capture(scene, outDir, "05-battle-1920x1080");
                SetResolutionAndFit(scene, 2400, 1080);
                Capture(scene, outDir, "05b-battle-2400x1080");
                SetResolutionAndFit(scene, 1920, 1080);

                // 蓄满绝计并开启瞄准态校验 + 施放
                stage.Match.Session.InternalState.WestStratagemCharge = 100f;
                stage.UpdatePlayer();
                Click(scene.Root, "PvP_绝计球");
                Check(stage.IsStratagemAiming, "点击满充能绝计球应进入瞄准态");
                CheckTouchText(scene.Root, "绝计瞄准");
                Click(scene.Root, "PvP_绝计球");
                Check(!stage.IsStratagemAiming && stage.LatestLocalSnapshot.OwnStratagemCharge >= 99.9f, "取消瞄准不得消耗充能");
                Click(scene.Root, "PvP_绝计球");
                Check(stage.IsStratagemAiming, "取消后应能再次瞄准");
                stage.Match.Session.Execute(new CampaignCommand
                {
                    Side = CampaignSide.West,
                    Kind = CampaignCommandKind.CastStratagem,
                    StratagemId = "camp_fire_chain",
                    TargetPoint = new Point2(960f, 465f)
                });
                stage.Back(); // 退出瞄准
                stage.UpdatePlayer();

                // 6. 终局战报与主线军功入账校验
                stage.Match.Session.InternalState.EastCampHealth = 0f;
                stage.Match.Session.Tick(0.2f);
                stage.UpdatePlayer();
                Check(stage.Phase == CampaignPhase.MatchResult, "东营归零应进入终局战报");
                Check(stage.LastMatchSettlement != null && testMeta.MeritBalance > meritBefore, "终局结算应向主线入账军功");
                var mvp = scene.Root.GetComponentsInChildren<Image>().Single(i => i.name == "MVP立绘");
                var title = scene.Root.GetComponentsInChildren<Text>().Single(t => t.text == "本局柱石");
                Check(mvp.sprite != null && !mvp.raycastTarget && !RectsOverlap(mvp.rectTransform, title.rectTransform)
                    && title.transform.parent.GetComponent<Image>().sprite == GuijinTheme.Face(GuijinTheme.Finish.Ink),
                    "战报题签需要暗底，主将应保持完整");
                Capture(scene, outDir, "06-result-1920x1080");

                // 7. 返回大厅并校验 LAN/Relay 联机房界面与真实 TCP 握手进局
                Click(scene.Root, "PvP_终局返回");
                Check(stage.InLobby, "返回应回到大厅");
                Click(scene.Root, "PvP_进入联机房");
                Check(stage.InLanPanel, "应进入联机房界面");
                CheckTouchText(scene.Root, "好友联机房");
                foreach (string mapId in new[] { "pvp_chibi", "pvp_dingjun", "pvp_bowang" })
                {
                    Click(scene.Root, "PvP_联机切图");
                    Check(stage.SelectedMapId == mapId && ScreenText(scene.Root).Contains(catalog.FindMap(mapId).Name),
                        "联机房战图选择未同步 " + mapId);
                }
                Click(scene.Root, "PvP_连接诊断");
                string info = ScreenText(scene.Root);
                Check(info.Contains(catalog.ProtocolVersion) && info.Contains(catalog.MapHash), "连接诊断应取当前版本和地图校验值");
                Capture(scene, outDir, "07a-lan-info-1920x1080");
                Click(scene.Root, "PvP_连接诊断");
                CheckTouchText(scene.Root, "收起诊断");
                Capture(scene, outDir, "07-lan-1920x1080");
                Click(scene.Root, "PvP_切至Relay");
                Check(stage.InRelayTab, "应切换至 6 位房码中继页签");
                CheckTouchText(scene.Root, "跨网联机房");
                Check(ScreenText(scene.Root).Contains("和房主相同的中继地址"), "应向客军说明先填写中继地址");
                foreach (var tip in scene.Root.GetComponentsInChildren<Text>().Where(t => t.text.Contains("中继") && t.text.Contains("房码")))
                    UiTypographyChecks.Check(tip, "中继房间说明");
                Capture(scene, outDir, "07b-relay-1920x1080");
                Click(scene.Root, "PvP_切至LAN");
                Click(scene.Root, "PvP_LAN建房");
                Check(stage.IsLanHost && stage.HostedLanTcpPort > 0, "LAN 房主应成功监听 TCP 端口");

                // 模拟客机完成真实 TCP 握手进局
                using (var cliTransport = new LanPvpTransport(0, 0))
                {
                    var codec = new TestJsonCodec();
                    var cli = new PvpCampaignClientSession(cliTransport, codec, catalog.ProtocolVersion, catalog.MapHash, "验收客军", catalog.FindMap("pvp_bowang").RecommendedRoster, "camp_eight_mist");
                    cli.ConnectAndHandshake("127.0.0.1:" + stage.HostedLanTcpPort);
                    for (int i = 0; i < 40 && stage.InLanPanel; i++)
                    {
                        Thread.Sleep(25);
                        cli.Update(0.03f);
                        stage.UpdatePlayer();
                    }
                    Check(!stage.InLanPanel && stage.Phase == CampaignPhase.OpeningPrep, "TCP 握手成功后房主应自动进入密筹");
                }
            }
        }
        Debug.Log("UiPvpChecks PASS (" + passed + " checks) -> " + outDir);
    }

    private static void CheckBowangDrill(UiRefinementChecks.Scene scene, PvpStage stage, string dir)
    {
        Click(scene.Root, "PvP_博望演练");
        Check(stage.DrillActive && stage.ActiveMap.Theme == PvpBowangDrill.Theme, "进入独立演练");
        Check(stage.Catalog.FindMap("pvp_bowang").Theme != stage.ActiveMap.Theme, "正式地图隔离");
        string hero = stage.LatestLocalSnapshot.OwnSquads[0].HeroId;
        string other = stage.LatestLocalSnapshot.OwnSquads[1].HeroId;
        float food = stage.LatestLocalSnapshot.OwnFood;
        Click(scene.Root, "PvP_兵牌_" + hero);
        Check(ScreenText(scene.Root).Contains(BowangTalent.Find(hero).Rule), "出征前展示绝活条件");
        Capture(scene, dir, "talents-03-prep");
        Click(scene.Root, "PvP_节点_pass_center");
        Check(ScreenText(scene.Root).Contains("1800") && stage.LatestLocalSnapshot.OwnFood == food, "预览路长或粮草异常");
        Canvas.ForceUpdateCanvases();
        scene.Camera.Render();
        foreach (var spot in stage.ActiveMap.AmbushSpots) CheckDrillHit(scene, "PvP_伏点_" + spot.Id);
        foreach (var node in stage.ActiveMap.Nodes) CheckDrillHit(scene, "PvP_节点_" + node.Id);
        CheckDrillHit(scene, "博望_确认军令");
        Capture(scene, dir, "drill-01-overview");
        Click(scene.Root, "博望_取消");
        Check(stage.LatestLocalSnapshot.OwnFood == food, "撤销不得扣粮");
        Click(scene.Root, "PvP_节点_pass_center");
        Click(scene.Root, "博望_确认军令");
        Check(stage.LatestLocalSnapshot.OwnFood < food, "确认后应出营");
        Click(scene.Root, "PvP_兵牌_" + other);
        Click(scene.Root, "PvP_伏点_amb_sw");
        Check(ScreenText(scene.Root).Contains("另需设伏"), "应独立显示准备时间");
        Click(scene.Root, "博望_确认军令");
        Click(scene.Root, "PvP_锁定开战");
        stage.Match.Session.Tick(8f);
        stage.UpdatePlayer();
        Click(scene.Root, "博望_定位");
        var world = scene.Root.GetComponentsInChildren<EventTrigger>().Single(x => x.name == "会战地形");
        var mini = scene.Root.GetComponentsInChildren<EventTrigger>().Single(x => x.name == "博望_小地图");
        Vector3 before = world.transform.localPosition;
        var pointer = new PointerEventData(null) { position = new Vector2(900, 540), delta = new Vector2(-150, 0),
            pointerPressRaycast = new RaycastResult { module = scene.Raycaster } };
        ExecuteEvents.Execute(world.gameObject, pointer, ExecuteEvents.dragHandler);
        Check(world.transform.localPosition.x < before.x - 140, "拖动地图应移动视野");
        pointer.position = scene.Camera.WorldToScreenPoint(mini.transform.TransformPoint(245,-90,0));
        ExecuteEvents.Execute(mini.gameObject, pointer, ExecuteEvents.pointerDownHandler);
        Check(world.transform.localPosition.x < -2000, "小地图应可跳到东侧");
        Click(scene.Root, "博望_定位");
        Click(scene.Root, "PvP_兵牌_" + other);
        Capture(scene, dir, "drill-02-march");
        Click(scene.Root, "博望_全图");
        Click(scene.Root, "PvP_兵牌_" + hero);
        Click(scene.Root, "PvP_节点_pass_north");
        Click(scene.Root, "博望_确认军令");
        Check(stage.LatestLocalSnapshot.OwnSquads[0].TargetNodeId == "pass_north", "错路改令");
        stage.Match.Session.Tick(16f);
        stage.UpdatePlayer();
        Click(scene.Root, "PvP_兵牌_" + other);
        Click(scene.Root, "博望_交锋");
        Click(scene.Root, "博望_定位");
        stage.UpdatePlayer();
        Check(stage.LatestLocalSnapshot.OwnSquads[1].State == SquadState.AmbushHidden, "南道伏兵应进入隐匿");
        Click(scene.Root, "PvP_兵牌_" + other);
        Check(ScreenText(scene.Root).Contains("实到"), "行军预计与实到耗时必须可核对");
        CheckTouchText(scene.Root, "博望演练");
        SetResolutionAndFit(scene, 2400, 1080);
        Capture(scene, dir, "drill-03-hidden");
        SetResolutionAndFit(scene, 1920, 1080);
        stage.Match.Session.InternalState.EastCampHealth = 0;
        stage.Match.Session.Tick(.2f);
        stage.UpdatePlayer();
        Check(stage.LastMatchSettlement == null && ScreenText(scene.Root).Contains("本局不计"), "演练不得结算");
        Click(scene.Root, "PvP_再来一局");
        Check(stage.DrillActive && stage.Phase == CampaignPhase.OpeningPrep, "再战仍应为演练");
        stage.Back();
        Click(scene.Root, "PvP_确认退出");
        foreach (bool scout in new[] { false, true })
        {
            Click(scene.Root, scout ? "博望_探伏" : "博望_追兵");
            Click(scene.Root, "PvP_兵牌_zhang_fei");
            Click(scene.Root, "PvP_伏点_amb_sw");
            Click(scene.Root, "博望_确认军令");
            Click(scene.Root, "PvP_锁定开战");
            var session = stage.Match.Session;
            bool warned = false, ready = false;
            for (int i = 0; i < 190; i++)
            {
                session.Tick(session.InternalState.MatchTime < 24 ? 1f : .12f);
                stage.UpdatePlayer();
                if (scout && !warned && ScreenText(scene.Root).Contains("斥候接近"))
                {
                    warned = true;
                    Check(!FindBtn(scene.Root, "PvP_浮控_暴起").interactable, "圈外不能误触暴起");
                }
                if (scout && !ready && ScreenText(scene.Root).Contains("入圈 · 可暴起"))
                {
                    ready = true;
                    Check(FindBtn(scene.Root, "PvP_浮控_暴起").interactable, "入圈立即可暴起");
                    Click(scene.Root, "博望_定位");
                    stage.UpdatePlayer();
                    Capture(scene, dir, "drill-06-warning");
                }
                if (session.InternalState.WestStats.AmbushTriggers + session.InternalState.EastStats.ScoutsSpottedAmbushes > 0) break;
            }
            Check(scout ? session.InternalState.EastStats.ScoutsSpottedAmbushes == 1 :
                session.InternalState.WestStats.AmbushTriggers == 1, "南道专项未触发 " + scout);
            Click(scene.Root, "博望_定位");
            stage.UpdatePlayer();
            Capture(scene, dir, scout ? "drill-05-scout" : "drill-04-ambush");
            if (!scout)
            {
                Check(session.InternalState.Squads.Exists(x => x.Profile.HeroId == "zhang_fei" &&
                    x.Side == CampaignSide.West && x.DrillTalent.Count > 0) &&
                    ScreenText(scene.Root).Contains("断喝！"), "张飞斗将时兵牌亮起绝活");
                Capture(scene, dir, "talents-04-roar");
                Click(scene.Root, "PvP_浮控_详情");
                Check(ScreenText(scene.Root).Contains(BowangTalent.Find("zhang_fei").Rule), "战斗中可查绝活");
                Click(scene.Root, "PvP_详情关闭");
            }
            if (scout)
            {
                Check(warned && ready, "探伏两阶段提示");
                Check(!ScreenText(scene.Root).Contains("立即暴起") &&
                    !FindBtn(scene.Root, "PvP_浮控_暴起").interactable, "照破当帧应撤销提示与暴起操作");
            }
            else
            {
                Click(scene.Root, "博望_交锋");
                Click(scene.Root, "PvP_暂停开关");
                bool clash = false;
                for (int step = 0; step < 200; step++)
                {
                    session.Tick(.06f);
                    stage.UpdatePlayer();
                    if (!clash && scene.Root.GetComponentsInChildren<Image>().Any(x => x.name == "交锋刀光" && x.enabled))
                    {
                        clash = true;
                        Capture(scene, dir, "drill-07-clash");
                    }
                    if (scene.Root.GetComponentsInChildren<CanvasGroup>().Any(g => g.name == "败退残兵")) break;
                }
                Check(clash, "交锋未见命中特效");
                Check(scene.Root.GetComponentsInChildren<CanvasGroup>().Any(g => g.name == "败退残兵"), "未见败退");
                session.Tick(1.1f);
                stage.UpdatePlayer();
                Check(!scene.Root.GetComponentsInChildren<CanvasGroup>().Any(g => g.name == "败退残兵"), "残兵未退场");
            }
            stage.Back();
            Click(scene.Root, "PvP_确认退出");
        }
        Click(scene.Root, "博望_探伏");
        Click(scene.Root, "PvP_兵牌_lv_meng");
        Click(scene.Root, "PvP_伏点_amb_sw");
        Click(scene.Root, "博望_确认军令");
        Click(scene.Root, "PvP_锁定开战");
        var trap = stage.Match.Session;
        var meng = trap.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "lv_meng");
        for (int i = 0; i < 130 && !meng.ScoutAlertNearby; i++)
        {
            trap.Tick(trap.InternalState.MatchTime < 24 ? 1f : .1f);
            stage.UpdatePlayer();
        }
        Check(meng.ScoutAlertNearby, "吕蒙应先于斥候完成设伏");
        Click(scene.Root, "博望_定位");
        Click(scene.Root, "PvP_浮控_暴起");
        Check(meng.State == SquadState.AmbushHidden && ScreenText(scene.Root).Contains("白衣渡江！"),
            "击杀斥候后保留伏位并点亮绝活");
        Capture(scene, dir, "talents-05-ambush");
        for (int i = 0; i < 160 && trap.InternalState.WestStats.AmbushTriggers < 2; i++)
        {
            trap.Tick(.1f);
            stage.UpdatePlayer();
        }
        Check(trap.InternalState.WestStats.AmbushTriggers == 2 && meng.DrillTalent.Count == 1 &&
            meng.State != SquadState.AmbushHidden, "原伏位自动再截追兵");
        stage.Back();
        Click(scene.Root, "PvP_确认退出");
        Click(scene.Root, "博望_追兵");
        Click(scene.Root, "PvP_兵牌_zhuge_liang");
        Click(scene.Root, "PvP_节点_pass_south");
        Click(scene.Root, "博望_确认军令");
        Click(scene.Root, "PvP_锁定开战");
        var duel = stage.Match.Session;
        stage.UpdatePlayer();
        Click(scene.Root, "PvP_暂停开关");
        var heroSq = duel.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "zhuge_liang");
        for (int n = 0; n < 400 && heroSq.DrillStrike.At == 0; n++) duel.Tick(.1f);
        Check(heroSq.DrillStrike.At > 0, "南道未发生远射");
        stage.UpdatePlayer();
        Click(scene.Root, "博望_交锋");
        Click(scene.Root, "博望_定位");
        stage.UpdatePlayer();
        var troop = scene.Root.GetComponentsInChildren<RectTransform>().Single(x => x.name == "部曲_zhuge_liang");
        Check(troop.GetComponentsInChildren<Image>().Count(x => x.name == "随行") == 6, "满兵六人");
        heroSq.Health = heroSq.Profile.MaxHealth * .5f;
        duel.Tick(.16f);
        stage.UpdatePlayer();
        Check(troop.GetComponentsInChildren<Image>().Count(x => x.name == "随行") == 3, "半兵三人");
        var bolt = troop.GetComponentsInChildren<Image>().Single(x => x.name == "阵前弹道");
        Check(bolt.enabled && !bolt.raycastTarget, "弹道应显示且不拦截下令");
        var pos = bolt.rectTransform.anchoredPosition;
        stage.UpdatePlayer();
        Check(pos == bolt.rectTransform.anchoredPosition, "暂停时冻结弹道");
        duel.Tick(.08f);
        stage.UpdatePlayer();
        Check(pos != bolt.rectTransform.anchoredPosition, "推进战斗时钟后弹道应移动");
        Capture(scene, dir, "drill-08-bolt");
        // 以己方正常快照检查南道来车、点营回防和预警消失，不依赖 AI 随机选路。
        var field = duel.InternalState;
        var approach = field.Graph.GetEdge("e_w_s");
        float ramT = field.Graph.SampleEdgeProgressForNode(approach, "camp_west", 190f / approach.TravelLength);
        var ram = new CampaignAuxRuntime {
            Side = CampaignSide.East, Definition = field.Catalog.FindAux("aux_siege"), RuntimeId = 9102,
            CurrentEdgeId = approach.Id, EdgeFromNodeId = "pass_south", EdgeProgress = ramT,
            Position = field.Graph.SampleEdgePosition(approach, ramT), Alive = true, Health = 520
        };
        field.AuxUnits.Add(ram);
        field.WestFood = 500;
        duel.Tick(.1f);
        stage.UpdatePlayer();
        Check(ScreenText(scene.Root).Contains("南道冲车"), "辨认南道敌车");
        Click(scene.Root, "PvP_兵牌_zhang_fei");
        Click(scene.Root, "PvP_节点_camp_west");
        Check(ScreenText(scene.Root).Contains("确认守营") && ScreenText(scene.Root).Contains("驻守营门"), "点己营提示守门反制");
        Click(scene.Root, "博望_定位");
        Capture(scene, dir, "drill-09-guard");
        Click(scene.Root, "博望_确认军令");
        Check(field.Squads.Exists(x => x.Side == CampaignSide.West && x.Profile.HeroId == "zhang_fei" &&
            x.State == SquadState.Garrisoned && x.CurrentNodeId == "camp_west"), "确认守营后实际驻营");
        ram.Alive = false;
        duel.Tick(.1f);
        stage.UpdatePlayer();
        Check(!ScreenText(scene.Root).Contains("南道冲车"), "敌车消失后撤下提示");
        stage.Back();
        Click(scene.Root, "PvP_确认退出");
        Check(!stage.DrillActive && stage.ActiveMap.Theme != PvpBowangDrill.Theme, "退出后恢复正常地图");
    }

    private static void CheckDrillHit(UiRefinementChecks.Scene scene, string name)
    {
        Button btn = FindBtn(scene.Root, name);
        var rt = (RectTransform)btn.transform;
        var pointer = new PointerEventData(null) { position = scene.Camera.WorldToScreenPoint(rt.TransformPoint(rt.rect.center)) };
        var hits = new List<RaycastResult>();
        scene.Raycaster.Raycast(pointer, hits);
        Check(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == btn, "热区被遮挡 " + name + " " + pointer.position + " " + string.Join(",", hits.Select(x => x.gameObject.name).ToArray()));
    }

    private sealed class TestJsonCodec : IPvpJsonCodec
    {
        public string Serialize<T>(T value) { return JsonUtility.ToJson(value); }
        public T Deserialize<T>(string json) { return JsonUtility.FromJson<T>(json); }
    }
}

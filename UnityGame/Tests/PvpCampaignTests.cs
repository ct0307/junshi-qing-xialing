using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class PvpCampaignTests
{
    private sealed class WebJsonCodec : IPvpJsonCodec
    {
        private readonly JavaScriptSerializer ser = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        public string Serialize<T>(T value) { return ser.Serialize(value); }
        public T Deserialize<T>(string json) { return ser.Deserialize<T>(json); }
    }

    private static string rootDir;
    private static GameDatabase baseDb;
    private static PvpCampaignCatalog catalog;
    private static readonly List<string> failures = new List<string>();
    private static int passed;

    private static int Main(string[] args)
    {
        rootDir = args.Length > 0 ? Path.GetFullPath(args[0]) : Directory.GetCurrentDirectory();
        var ser = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        string dbPath = Path.Combine(rootDir, "UnityGame/Assets/Resources/Game/database-meta.json");
        string catPath = Path.Combine(rootDir, "UnityGame/Assets/Resources/Game/pvp-campaign-catalog.json");
        baseDb = ser.Deserialize<GameDatabase>(File.ReadAllText(dbPath, Encoding.UTF8));
        catalog = ser.Deserialize<PvpCampaignCatalog>(File.ReadAllText(catPath, Encoding.UTF8));

        Run("TestBowangDrill", TestBowangDrill);
        Run("TestBowangSight", TestBowangSight);
        Run("TestBowangCharge", TestBowangCharge);
        Run("TestBowangScoutTiming", TestBowangScoutTiming);
        Run("TestRamDefense", TestRamDefense);
        Run("TestRamDispatch", TestRamDispatch);
        Run("TestReliefAndRaid", TestReliefAndRaid);
        Run("TestMountedOpening", TestMountedOpening);
        Run("TestBowangClash", TestBowangClash);
        Run("TestTalentDuelAndRetreat", TestTalentDuelAndRetreat);
        Run("TestTalentCaptureAndSupport", TestTalentCaptureAndSupport);
        Run("TestTalentRaidsAndSnipe", TestTalentRaidsAndSnipe);
        Run("TestTalentWhiteRobe", TestTalentWhiteRobe);
        Run("TestDrillCounterplay", TestDrillCounterplay);
        Run("TestDrillVisibilityAndOrders", TestDrillVisibilityAndOrders);
        Run("TestHeroCatalog44AndFactionSynergy", TestHeroCatalog44AndFactionSynergy);
        Run("TestMapGraphSymmetryPathingAndSupplyBfs", TestMapGraphSymmetryPathingAndSupplyBfs);
        Run("TestVisionFogDecoyAndAmbushDualTriggers", TestVisionFogDecoyAndAmbushDualTriggers);
        Run("TestSessionDuelFlankSupplyCutConvoyAndVictory", TestSessionDuelFlankSupplyCutConvoyAndVictory);
        Run("TestCampaignBotFairVisionAndPersonas", TestCampaignBotFairVisionAndPersonas);
        Run("TestCampaignControllerLoopbackAndLanReconnect", TestCampaignControllerLoopbackAndLanReconnect);
        Run("TestCampaignRelayPairing", TestCampaignRelayPairing);
        Run("TestProgressionSixHeroMigrationAndRankCaps", TestProgressionSixHeroMigrationAndRankCaps);
        Run("TestSupplyDirectionalAndAmbushReorder", TestSupplyDirectionalAndAmbushReorder);
        Run("TestOutpostGarrisonMitigationInCombatAndQunDefense", TestOutpostGarrisonMitigationInCombatAndQunDefense);
        Run("TestDecoyMaskingAndEmptyManualAmbushFilter", TestDecoyMaskingAndEmptyManualAmbushFilter);
        Run("TestLoadoutRefundMistDispelFireBogAndRematchCache", TestLoadoutRefundMistDispelFireBogAndRematchCache);

        if (failures.Count > 0)
        {
            Console.WriteLine("FAILED " + failures.Count + " / PASSED " + passed);
            for (int i = 0; i < failures.Count; i++)
                Console.WriteLine("  - " + failures[i]);
            return 1;
        }
        Console.WriteLine("ALL TESTS PASSED: " + passed);
        return 0;
    }

    private static PvpCampaignSession Drill(PvpCampaignCatalog drill)
    {
        string[] roster = { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo" };
        var s = new PvpCampaignSession(baseDb, drill, "pvp_bowang", roster, roster,
            "camp_fire_chain", "camp_eight_mist", 42u);
        s.ForceStartBattle();
        return s;
    }

    private static CampaignCommand March(CampaignSide side, string hero, string node, string spot)
    {
        return new CampaignCommand { Side = side, HeroId = hero, TargetNodeId = node, TargetAmbushId = spot,
            Kind = CampaignCommandKind.IssueSquadOrder,
            OrderKind = spot == "" ? CampaignOrderKind.Advance : CampaignOrderKind.SetAmbush };
    }

    private static PvpCampaignSession TalentGame(bool regular = false, bool guardWest = false)
    {
        var map = regular ? catalog : PvpBowangDrill.CreateCatalog(catalog, new WebJsonCodec());
        string[] west = { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo" };
        string[] east = { "cao_cao", "huang_zhong", "xu_chu", "lv_bu", "zhang_liao", "zhou_yu" };
        if (guardWest) { west[1] = "xu_chu"; east[2] = "zhang_fei"; }
        var session = new PvpCampaignSession(baseDb, map, "pvp_bowang", west, east, "camp_fire_chain", "camp_eight_mist", 117u);
        session.ForceStartBattle();
        return session;
    }

    private static CampaignSquadRuntime Post(PvpCampaignSession game, string id, string node = "pass_center")
    {
        var s = game.InternalState.Squads.Find(x => x.Profile.HeroId == id);
        s.State = SquadState.Garrisoned;
        s.CurrentNodeId = node;
        s.Position = game.InternalState.Graph.GetNode(node).Position;
        s.AttackCooldown = 10;
        return s;
    }

    private static CampaignCommand Recall(CampaignSquadRuntime sq)
    {
        var cmd = March(sq.Side, sq.Profile.HeroId, "", "");
        cmd.OrderKind = CampaignOrderKind.Retreat;
        return cmd;
    }

    private static void TestTalentDuelAndRetreat()
    {
        var official = TalentGame(true);
        Assert(official.InternalState.Squads.TrueForAll(x => x.DrillTalent == null), "正式地图不得挂载绝活");
        var normal = Post(official, "lv_bu");
        normal.Flanked = true;
        Assert(!official.Execute(Recall(normal)).Ok, "旧图仍有锁退");
        var s = TalentGame();
        var names = new HashSet<string>();
        foreach (var unit in s.InternalState.Squads)
            Assert(unit.DrillTalent != null && names.Add(unit.DrillTalent.Talent.Name), "十二将各有独立绝活");
        Assert(names.Count == 12 && BowangTalent.Find("lu_su") == null, "绝活名单");
        var guan = Post(s, "guan_yu");
        var bu = Post(s, "lv_bu");
        bu.Health = 1;
        guan.Health *= .5f;
        guan.AttackCooldown = 0;
        s.Tick(.04f);
        Assert(guan.DrillTalent.Count == 1 && guan.SkillCooldown == 0 && bu.State == SquadState.Recovering, "斩将刷新战法");
        AssertNear(guan.Health / guan.Profile.MaxHealth, .62f, .002f, "斩将回血");
        s = TalentGame();
        var fei = Post(s, "zhang_fei");
        bu = Post(s, "lv_bu");
        fei.AttackCooldown = bu.AttackCooldown = 0;
        bu.FlankAmbushUntil = 6;
        s.Tick(.04f);
        Assert(fei.DrillTalent.Count == 1 && bu.DrillStrike.At > 0 && bu.AttackCooldown > bu.Profile.AttackInterval + .8f,
            "断喝不抢同帧行动");
        fei.Flanked = true;
        Assert(!s.Execute(Recall(fei)).Ok && bu.Flanked && bu.DrillTalent.Count == 1 && s.Execute(Recall(bu)).Ok,
            "夹击锁退仅无双可破");
        var yun = Post(s, "zhao_yun");
        yun.State = SquadState.Engaged;
        yun.SlowUntil = 12;
        Assert(s.Execute(Recall(yun)).Ok && yun.SlowUntil == 0 && yun.DrillTalent.Count == 1, "七进七出解除减速");
        s.Tick(.1f);
        var edge = s.InternalState.Graph.GetEdge(yun.CurrentEdgeId);
        float moved = (edge.NodeA == yun.EdgeFromNodeId ? yun.EdgeProgress : 1 - yun.EdgeProgress) * edge.TravelLength;
        AssertNear(moved, yun.Profile.MoveSpeed * 1.45f * .1f, .1f, "撤退疾行");
        yun.State = SquadState.Engaged;
        yun.SlowUntil = 12;
        Assert(s.Execute(Recall(yun)).Ok && yun.SlowUntil == 12 && yun.DrillTalent.Count == 1, "冷却期不得重复解控");
    }

    private static void TestTalentCaptureAndSupport()
    {
        var s = TalentGame();
        var liang = Post(s, "zhuge_liang");
        s.Tick(.5f);
        var st = s.InternalState.Outposts["pass_center"];
        AssertNear(st.CaptureProgress, -14, .1f, "独占中立据点");
        var cao = Post(s, "cao_cao");
        s.Tick(.5f);
        Assert(st.UnderContest && liang.DrillTalent.Count == 1, "敌军到达终止布阵");
        AssertNear(st.CaptureProgress, -14, .1f, "争夺中不得偷占");
        liang.State = SquadState.InCamp;
        st.CaptureProgress = 99.9f;
        float food = s.InternalState.EastFood;
        s.Tick(.04f);
        Assert(cao.DrillTalent.Count == 1 && s.InternalState.EastFood - food >= 35 &&
            s.InternalState.EastFood - food < 36, "屯田只在夺点时发粮");
        s = TalentGame();
        var medic = Post(s, "hua_tuo");
        var first = Post(s, "zhao_yun");
        var second = Post(s, "guan_yu");
        first.Health *= .21f;
        second.Health *= .12f;
        s.Tick(.04f);
        Assert(medic.DrillTalent.Count == 1, "急救只触发一次");
        AssertNear(first.Health / first.Profile.MaxHealth, .255f, .001f, "普通治疗");
        AssertNear(second.Health / second.Profile.MaxHealth, .315f, .001f, "额外治疗最危急友军");
        s = TalentGame();
        // 护卫在目标身后，避免二人同点时攻击直接落在护卫本人身上。
        var guard = Post(s, "xu_chu");
        var target = Post(s, "cao_cao");
        guard.CurrentNodeId = "";
        guard.Position = new Point2(target.Position.X + 100, target.Position.Y);
        var attacker = Post(s, "guan_yu");
        attacker.AttackCooldown = 0;
        s.Tick(.04f);
        Assert(guard.DrillTalent.Count == 1, "护主未触发");
        AssertNear(guard.Profile.MaxHealth - guard.Health, attacker.DamageDealt * .4f, .01f, "护主分摊");
        AssertNear(target.Profile.MaxHealth - target.Health, attacker.DamageDealt * .6f, .01f, "主将承伤");
    }

    private static void TestTalentRaidsAndSnipe()
    {
        var s = TalentGame();
        var yu = Post(s, "zhou_yu");
        var victim = Post(s, "zhao_yun");
        var wagon = new CampaignConvoyRuntime { Side = victim.Side, Position = victim.Position, Health = 35, MaxHealth = 100, Alive = true };
        s.InternalState.Convoys.Add(wagon);
        yu.AttackCooldown = 0;
        s.Tick(.04f);
        Assert(yu.DrillTalent.Count == 1 && !wagon.Alive && s.InternalState.EastStats.ConvoysRaided == 1, "引燃劫车");
        s.Tick(.2f);
        Assert(s.InternalState.EastStats.ConvoysRaided == 1, "粮车不得重复结算");
        s = TalentGame();
        var liao = Post(s, "zhang_liao", "camp_west");
        liao.AttackCooldown = 0;
        liao.SkillCooldown = 10;
        float camp = s.InternalState.WestCampHealth;
        s.Tick(.04f);
        float first = camp - s.InternalState.WestCampHealth;
        liao.AttackCooldown = 0;
        s.Tick(.04f);
        Assert(liao.DrillTalent.Count == 1 && first > 0, "突袭冷却");
        AssertNear(first * 1.5f, camp - s.InternalState.WestCampHealth, .01f, "突袭首击双倍");
        s = TalentGame();
        var huang = Post(s, "huang_zhong");
        var weak = Post(s, "guan_yu");
        weak.Health *= .25f;
        var other = Post(s, "zhang_fei");
        other.Health *= .35f;
        var hidden = Post(s, "lv_meng");
        hidden.Health = 1;
        hidden.State = SquadState.AmbushHidden;
        hidden.AmbushSpotId = "amb_sw";
        huang.AttackCooldown = 0;
        s.Tick(.04f);
        Assert(huang.DrillStrike.TargetSquad == weak.RuntimeId && huang.DrillTalent.Count == 1, "穿杨选中明处残兵");
    }

    private static void TestTalentWhiteRobe()
    {
        var s = TalentGame();
        var st = s.InternalState;
        var meng = Post(s, "lv_meng");
        meng.State = SquadState.AmbushHidden;
        meng.AmbushSpotId = "amb_sw";
        meng.Position = st.Graph.GetAmbushSpot("amb_sw").Position;
        var cmd = new CampaignCommand { Kind = CampaignCommandKind.ManualAmbushStrike, Side = meng.Side, HeroId = "lv_meng" };
        for (int i = 0; i < 2; i++)
        {
            st.AuxUnits.Add(new CampaignAuxRuntime { Side = CampaignSide.East, RuntimeId = 80 + i, Alive = true,
                Definition = st.Catalog.FindAux("aux_scout"), Position = meng.Position, Health = 100 });
            Assert(s.Execute(cmd).Ok && !st.AuxUnits[i].Alive, "截杀斥候");
            if (i == 0)
            {
                Assert(meng.State == SquadState.AmbushHidden && meng.AmbushSpotId == "amb_sw" &&
                    s.BuildSnapshot(CampaignSide.East, false).VisibleEnemySquads.Count == 0, "白衣渡江保留伏位");
                Assert(!s.DrainViewEvents(CampaignSide.East, false).Exists(x => x.HeroId == "lv_meng"), "不得泄露留伏位置");
            }
        }
        Assert(meng.DrillTalent.Count == 1 && meng.State == SquadState.Engaged, "冷却期暴起正常显形");
    }

    private static float SplashLoss(bool mainHungry, bool secondHungry)
    {
        var game = TalentGame();
        var fire = Post(game, "zhou_yu");
        var main = Post(game, "guan_yu");
        var second = Post(game, "zhang_fei");
        second.CurrentNodeId = "";
        second.Position = new Point2(main.Position.X + 70, main.Position.Y);
        main.OutOfSupplyElapsed = mainHungry ? 9 : 0;
        second.OutOfSupplyElapsed = secondHungry ? 9 : 0;
        fire.AttackCooldown = 0;
        game.Tick(.04f);
        Assert(fire.DrillStrike.TargetSquad == main.RuntimeId && second.Health < second.Profile.MaxHealth, "命中主目标并溅射");
        return second.Profile.MaxHealth - second.Health;
    }

    private static float GuardHit(string opponent, bool form, bool incoming)
    {
        var game = TalentGame();
        var guard = Post(game, "xu_chu");
        var target = Post(game, opponent);
        var support = Post(game, "huang_zhong");
        support.CurrentNodeId = "";
        support.Position = new Point2(guard.Position.X + (form ? 190 : 260), guard.Position.Y);
        var attacker = incoming ? target : guard;
        attacker.AttackCooldown = 0;
        attacker.SkillCooldown = 10;
        game.Tick(.04f);
        Assert(attacker.DamageDealt > 0, "应有一次普通攻击");
        return attacker.DamageDealt;
    }

    private static void TestDrillCounterplay()
    {
        AssertNear(GuardHit("guan_yu", true, true), GuardHit("guan_yu", false, true) * .4f, .01f, "结阵减免骑兵攻击");
        AssertNear(GuardHit("guan_yu", true, false), GuardHit("guan_yu", false, false) * 1.4f, .01f, "结阵斗将反制骑兵");
        AssertNear(GuardHit("zhang_fei", true, false), GuardHit("zhang_fei", false, false), .01f, "对步兵斗将不增伤");
        AssertNear(GuardHit("zhuge_liang", true, true), GuardHit("zhuge_liang", false, true), .01f, "谋士远攻穿阵");
        var intercept = TalentGame();
        var archer = Post(intercept, "huang_zhong");
        var ram = new CampaignAuxRuntime { RuntimeId = 91, Alive = true, Side = CampaignSide.West,
            Definition = intercept.InternalState.Catalog.FindAux("aux_siege"), Position = archer.Position, Health = 520 };
        intercept.InternalState.AuxUnits.Add(ram);
        archer.AttackCooldown = 0;
        intercept.Tick(.04f);
        float full = 520 - ram.Health;
        AssertNear(full, archer.Profile.AttackDamage * 1.25f, .01f, "拦截冲车增伤");
        archer.OutOfSupplyElapsed = 8;
        archer.AttackCooldown = 0;
        intercept.Tick(.04f);
        AssertNear(520 - full - ram.Health, full * .75f, .01f, "断粮满八秒削弱出手");
        archer.CurrentNodeId = "camp_east";
        archer.Position = intercept.InternalState.Graph.GetNode("camp_east").Position;
        intercept.Tick(.04f);
        Assert(!archer.OutOfSupply && archer.OutOfSupplyElapsed == 0, "回营恢复补给");
        var game = TalentGame();
        var guard = Post(game, "xu_chu");
        var ally = Post(game, "huang_zhong");
        Assert(game.HasShieldLine(guard) && game.HasShieldLine(ally), "许褚与友军互相掩护");
        guard.Flanked = true;
        Assert(!game.HasShieldLine(ally), "夹击破阵");
        guard.Flanked = false;
        ally.OutOfSupplyElapsed = 8;
        Assert(!game.HasShieldLine(guard), "持续断粮破阵");
        ally.OutOfSupplyElapsed = 0;
        ally.State = SquadState.AmbushHidden;
        Assert(!game.HasShieldLine(guard), "伏兵不能隔空结阵");
        var normal = TalentGame(true);
        Post(normal, "xu_chu");
        Assert(!normal.HasShieldLine(Post(normal, "huang_zhong")), "正式地图禁止结阵加成");

        var supportGame = TalentGame(false, true);
        Post(supportGame, "hua_tuo");
        var patient = Post(supportGame, "guan_yu");
        Post(supportGame, "xu_chu");
        patient.Health *= .2f;
        patient.Morale = 40;
        supportGame.Tick(.04f);
        AssertNear(patient.Morale, 61f, .4f, "结阵急救应额外恢复 15 士气");
        for (int order = 0; order < 2; order++)
        {
            var edgeGame = TalentGame(false, true);
            Post(edgeGame, "hua_tuo");
            var injured = Post(edgeGame, "guan_yu");
            var shield = Post(edgeGame, "xu_chu");
            injured.Health *= .2f;
            injured.Morale = 50;
            injured.OutOfSupplyElapsed = shield.OutOfSupplyElapsed = 7.99f;
            if (order != 0) edgeGame.InternalState.Squads.Reverse();
            edgeGame.Tick(.04f);
            Assert(injured.OutOfSupplyElapsed >= 8 && !injured.DrillAidPending, "跨过断粮阈值后应完成本帧急救");
            AssertNear(injured.Morale, 56f, .4f, "急救与破阵同帧不得因武将排列获得结阵奖励");
        }

        game = TalentGame();
        var unit = Post(game, "lv_meng");
        unit.State = SquadState.AmbushPrep;
        unit.AmbushSpotId = "amb_sw";
        unit.OutOfSupplyElapsed = 9;
        game.Tick(.04f);
        Assert(unit.OutOfSupplyElapsed >= 9, "不能用准备设伏刷新断粮宽限");
        float plain = SplashLoss(false, false);
        AssertNear(SplashLoss(true, false), plain, .01f, "主目标断粮不能影响其他人");
        AssertNear(SplashLoss(false, true), plain * 1.15f, .01f, "只按溅射受击者的断粮状态计算");
        game = TalentGame();
        var liang = Post(game, "zhuge_liang", "pass_east_mid");
        game.Tick(.5f);
        Assert(liang.DrillTalent.Count == 1, "诸葛亮单夺无人防守的敌方据点也能布阵");
    }

    private static void TestDrillVisibilityAndOrders()
    {
        var game = TalentGame();
        var snap = game.BuildSnapshot(CampaignSide.West, false);
        var bot = new PvpCampaignBot(game.InternalState.Catalog, CampaignSide.West, PvpAiTier.Master);
        var home = game.InternalState.Graph.GetNode("camp_west").Position;
        var graph = game.InternalState.Graph;
        snap.VisibleAuxUnits.Add(new CampaignAuxDto { Side = CampaignSide.West, Kind = "siege", Position = home });
        snap.VisibleAuxUnits.Add(new CampaignAuxDto { Side = CampaignSide.East, Kind = "squad_mask", Position = home });
        Assert(BowangRamWarning.Observe(snap, graph).Count == 0, "己车和未识别行军柱不得触发预警");
        snap.VisibleAuxUnits.Add(new CampaignAuxDto { Side = CampaignSide.East, Kind = "siege", Position = home });
        var threat = BowangRamWarning.Observe(snap, graph);
        Assert(threat.Count == 1 && threat.Remaining < 1f, "只提示视野内确认的敌方冲车");
        snap.Act = CampaignAct.Act2Standoff;
        snap.OwnFood = 2000;
        snap.MatchTimeSeconds = 110;
        var lane = snap.Outposts.Find(x => x.NodeId == "pass_south");
        lane.Owner = CampaignSide.West;
        Assert(bot.Decide(snap).Exists(x => x.AuxUnitId == "aux_siege" && x.TargetNodeId == lane.NodeId), "中路未占，走已占侧路");
        lane.UnderContest = true;
        snap.MatchTimeSeconds += 2;
        Assert(bot.Decide(snap).Exists(x => x.AuxUnitId == "aux_siege" && x.TargetNodeId == "camp_east"), "被争夺的侧路不能当作通路");
        var meng = snap.OwnSquads.Find(x => x.HeroId == "lv_meng");
        meng.State = SquadState.AmbushHidden;
        meng.ScoutAlertNearby = true;
        snap.MatchTimeSeconds += 2;
        bot.Decide(snap);
        snap.MatchTimeSeconds += 1;
        Assert(bot.Decide(snap).Exists(x => x.Kind == CampaignCommandKind.ManualAmbushStrike), "连续预警应触发反斥候");
        meng.ScoutAlertNearby = false;
        snap.MatchTimeSeconds += 2;
        Assert(!bot.Decide(snap).Exists(x => x.HeroId == "lv_meng"), "斩斥候后继续留伏");
        snap.MatchTimeSeconds += 26;
        snap.VisibleEnemySquads.Add(new CampaignSquadDto { Position = meng.Position, Side = CampaignSide.East });
        Assert(!bot.Decide(snap).Exists(x => x.HeroId == "lv_meng"), "敌将已近时不能放弃伏位");
        snap.VisibleEnemySquads.Clear();
        snap.MatchTimeSeconds += 2;
        Assert(bot.Decide(snap).Exists(x => x.HeroId == "lv_meng" && x.OrderKind == CampaignOrderKind.Advance), "久候无敌情应转场");
    }

    private static CampaignAuxRuntime AddRam(CampaignRuntimeState st, CampaignSide defender, string approach, float distance)
    {
        var home = PvpCampaignMapGraph.CampNodeId(defender);
        var edge = st.Graph.FindEdgeBetween(home, approach);
        float t = st.Graph.SampleEdgeProgressForNode(edge, home, distance / edge.TravelLength);
        var ram = new CampaignAuxRuntime {
            RuntimeId = 900 + st.AuxUnits.Count, Side = PvpCampaignMapGraph.OppositeSide(defender),
            Definition = st.Catalog.FindAux("aux_siege"), CurrentEdgeId = edge.Id, EdgeFromNodeId = approach,
            TargetNodeId = home, Position = st.Graph.SampleEdgePosition(edge, t), EdgeProgress = t,
            Alive = true, Health = 520
        };
        st.AuxUnits.Add(ram);
        return ram;
    }

    private static void TestRamDefense()
    {
        foreach (CampaignSide side in new[] { CampaignSide.West, CampaignSide.East })
        foreach (string road in new[] { "pass_north", "pass_south" })
        {
            var game = TalentGame();
            var st = game.InternalState;
            var gate = Post(game, side == CampaignSide.West ? "zhang_fei" : "xu_chu",
                PvpCampaignMapGraph.CampNodeId(side));
            gate.AttackCooldown = 0;
            var ram = AddRam(st, side, road, 130);
            st.Zones.Add(new CampaignZoneRuntime { Owner = ram.Side, Center = ram.Position, Radius = 220,
                Definition = st.Catalog.FindStratagem("camp_eight_mist"), RemainingSeconds = 8 });
            game.Tick(.1f);
            Assert(gate.DamageDealt == 0 && BowangRamWarning.Observe(game.BuildSnapshot(side, false), st.Graph).Count == 0,
                "未破迷雾不得锁车或提示");
            st.AuxUnits.Add(new CampaignAuxRuntime { RuntimeId = 920, Side = side,
                Definition = st.Catalog.FindAux("aux_scout"), Position = ram.Position, Alive = true, Health = 100 });
            game.Tick(.1f);
            Assert(gate.DamageDealt > 0 && ram.DrillBlockedUntil == 0, "斥候破雾后驻营守军可迎击，不能在营内堵路");
        }
        foreach (string hero in new[] { "zhang_fei", "zhao_yun", "zhuge_liang" })
        {
            var game = TalentGame();
            var st = game.InternalState;
            var guard = Post(game, hero, "pass_south");
            guard.AttackCooldown = 0;
            var ram = AddRam(st, CampaignSide.West, "pass_south", st.Graph.GetEdge("e_w_s").TravelLength - 50);
            game.Tick(.1f);
            Assert(guard.DamageDealt > 0 && (hero == "zhuge_liang" ? ram.DrillBlockedUntil == 0 :
                ram.DrillBlockedUntil < guard.Profile.AttackInterval && ram.DrillBlockedUntil > 0), "追车不能持续截停");
        }
        var s = TalentGame();
        var blocker = Post(s, "zhang_fei", "pass_south");
        blocker.AttackCooldown = 0;
        var cart = AddRam(s.InternalState, CampaignSide.West, "pass_south", 1200);
        var edge = s.InternalState.Graph.GetEdge(cart.CurrentEdgeId);
        blocker.CurrentNodeId = "";
        blocker.CurrentEdgeId = edge.Id;
        blocker.EdgeProgress = s.InternalState.Graph.SampleEdgeProgressForNode(edge, "camp_west", 1160f / edge.TravelLength);
        blocker.Position = s.InternalState.Graph.SampleEdgePosition(edge, blocker.EdgeProgress);
        s.Tick(.1f);
        var at = cart.Position;
        s.Tick(2f);
        Assert(cart.Health < 520 && Point2.Distance(at, cart.Position) < .01f, "正面重盾应连续拦车");
        blocker.State = SquadState.InCamp;
        s.Tick(2f);
        Assert(Point2.Distance(at, cart.Position) > 1f, "撤走守军后冲车应恢复推进");
    }

    private static void TestRamDispatch()
    {
        foreach (var side in new[] { CampaignSide.West, CampaignSide.East })
        {
            var game = TalentGame();
            var st = game.InternalState;
            var bot = new PvpCampaignBot(st.Catalog, side, PvpAiTier.Master);
            var home = PvpCampaignMapGraph.CampNodeId(side);
            var snap = game.BuildSnapshot(side, false);
            snap.Act = CampaignAct.Act2Standoff;
            snap.OwnFood = 500;
            snap.MatchTimeSeconds = 110;
            var flank = AddRam(st, side, "pass_south", 300);
            var main = AddRam(st, side, side == CampaignSide.West ? "pass_west_mid" : "pass_east_mid", 135);
            snap.FogContacts.Add(new CampaignFogContactDto { Position = flank.Position, EstimatedScale = "Heavy" });
            Assert(!bot.Decide(snap).Exists(x => x.TargetNodeId == home), "不得根据尘烟认车");
            snap.MatchTimeSeconds += 2;
            foreach (var ram in st.AuxUnits)
                snap.VisibleAuxUnits.Add(new CampaignAuxDto { Kind = "siege", Position = ram.Position, Side = ram.Side });
            var warning = BowangRamWarning.Observe(snap, st.Graph);
            Assert(warning.Inbound == 2 && warning.Flank && Math.Abs(warning.Remaining - 135) < .02f,
                "最近的中路车不得掩盖侧路军情");
            var orders = bot.Decide(snap);
            var defense = orders.FindAll(x => x.TargetNodeId == home);
            Assert(defense.Count == 1 && defense[0].OrderKind == CampaignOrderKind.Garrison &&
                orders.FindAll(x => x.HeroId == defense[0].HeroId).Count == 1, "只派一队守营，不能重复下令");
            Assert(game.Execute(defense[0]).Ok, "回援军令可执行");
            var guard = snap.OwnSquads.Find(x => x.HeroId == defense[0].HeroId);
            guard.State = SquadState.Garrisoned;
            guard.TargetNodeId = home;
            snap.MatchTimeSeconds += 2;
            Assert(!bot.Decide(snap).Exists(x => x.TargetNodeId == home || x.HeroId == guard.HeroId),
                "守军就位后不重复增援或调走");
            snap.VisibleAuxUnits.Clear();
            snap.MatchTimeSeconds += 2;
            var pass = snap.Outposts.Find(x => x.NodeId == "pass_north");
            pass.Owner = side;
            pass.SupplyConnected = true;
            var escort = snap.OwnSquads.Find(x => x.Class == SquadClass.Vanguard);
            escort.State = SquadState.Garrisoned;
            escort.TargetNodeId = pass.NodeId;
            escort.Position = st.Graph.GetNode(pass.NodeId).Position;
            snap.VisibleAuxUnits.Add(new CampaignAuxDto { Side = side, Position = escort.Position, Kind = "siege" });
            Assert(bot.Decide(snap).Exists(x => x.HeroId == escort.HeroId &&
                x.TargetNodeId == PvpCampaignMapGraph.CampNodeId(main.Side)), "侧隘守将应接应己车");
        }
    }

    private static void TestReliefAndRaid()
    {
        var game = TalentGame();
        var st = game.InternalState;
        var bot = new PvpCampaignBot(st.Catalog, CampaignSide.West, PvpAiTier.Master);
        var snap = game.BuildSnapshot(CampaignSide.West, false);
        snap.Act = CampaignAct.Act2Standoff;
        snap.MatchTimeSeconds = 150;
        snap.OwnFood = 0;
        snap.WestCampHealth = 250;
        var edge = st.Graph.GetEdge("e_w_mid");
        var point = st.Graph.SampleEdgePosition(edge, st.Graph.SampleEdgeProgressForNode(edge, "camp_west", .5f));
        foreach (var sq in snap.OwnSquads)
        {
            sq.State = sq.Class == SquadClass.Cavalry ? SquadState.Marching : SquadState.Engaged;
            sq.Position = point;
            sq.OrderKind = CampaignOrderKind.Advance;
            sq.TargetNodeId = "pass_center";
        }
        var threat = AddRam(st, CampaignSide.West, "pass_north", 135);
        var contact = new CampaignAuxDto { Side = threat.Side, Kind = "siege", Position = threat.Position, Health = 40 };
        snap.VisibleAuxUnits.Add(contact);
        Assert(!bot.Decide(snap).Exists(x => x.TargetNodeId == "camp_west"), "残车将毁，回援赶不上就不调头");
        snap.MatchTimeSeconds += 2;
        contact.Health = threat.Health;
        snap.VisibleConvoys.Add(new CampaignConvoyDto { Side = threat.Side, TargetNodeId = "pass_north", Position = point });
        var orders = bot.Decide(snap);
        Assert(orders.FindAll(x => x.TargetNodeId == "camp_west").Count == 1 &&
            orders.FindAll(x => x.OrderKind == CampaignOrderKind.RaidSupply).Count == 1, "分兵回援和劫粮");
        snap.VisibleAuxUnits.Clear();
        snap.MatchTimeSeconds += 2;
        Assert(bot.Decide(snap).FindAll(x => x.OrderKind == CampaignOrderKind.RaidSupply).Count == 1,
            "同一辆粮车只派一骑");
    }

    private static void TestMountedOpening()
    {
        var drill = PvpBowangDrill.CreateCatalog(catalog, new WebJsonCodec());
        string[] team = { "zhang_liao", "zhao_yun", "lv_meng", "zhou_yu", "cao_cao", "zhuge_liang" };
        foreach (var map in new[] { catalog, drill })
        {
            var game = new PvpCampaignSession(baseDb, map, "pvp_bowang", team, team,
                "camp_fire_chain", "camp_eight_mist", 42u);
            var bot = new PvpCampaignBot(map, CampaignSide.West, PvpAiTier.Master);
            var orders = bot.Decide(game.BuildSnapshot(CampaignSide.West, false));
            if (map == catalog)
            {
                Assert(orders[0].TargetNodeId == "pass_center", "正式战图开局不变");
                continue;
            }
            Assert(orders.Exists(c => c.TargetNodeId == "pass_north") &&
                orders.Exists(c => c.TargetNodeId == "pass_south"), "双骑分走两翼");
            foreach (var order in orders) Assert(game.Execute(order).Ok, "开局军令可执行");
            game.ForceStartBattle();
            var st = game.InternalState;
            st.WestFood = 500;
            var snap = game.BuildSnapshot(CampaignSide.West, false);
            Assert(bot.Decide(snap).Exists(c => c.HeroId == "lv_meng" && c.TargetNodeId == "pass_center"),
                "第三队补中路");
            snap.MatchTimeSeconds = 30;
            for (int i = 0; i < 2; i++)
            {
                var rider = snap.OwnSquads[i];
                rider.State = SquadState.Garrisoned;
                rider.Position = st.Graph.GetNode(rider.TargetNodeId).Position;
            }
            Assert(!bot.Decide(snap).Exists(c => c.HeroId == team[0] || c.HeroId == team[1]),
                "占领前不离开侧隘");
            foreach (var post in snap.Outposts)
                if (post.NodeId == "pass_north" || post.NodeId == "pass_south") post.Owner = CampaignSide.West;
            snap.MatchTimeSeconds += 2;
            orders = bot.Decide(snap);
            Assert(orders.Exists(c => c.HeroId == team[0] && c.TargetNodeId == "camp_east") &&
                orders.Exists(c => c.HeroId == team[1] && c.TargetNodeId == "pass_east_mid"),
                "占稳两翼后分兵袭营、断粮");
        }
    }

    private static void TestBowangSight()
    {
        var game = TalentGame();
        var st = game.InternalState;
        const float u = PvpBowangDrill.Width / 1280f;
        Assert(PvpCampaignVision.IsPointInClearVision(CampaignSide.West, new Point2(307*u, 376*u), st) &&
            PvpCampaignVision.IsPointInClearVision(CampaignSide.East, new Point2(1033*u, 253*u), st),
            "两营通向前哨的第一段中路应可见");
        var north = st.Graph.GetNode("pass_north");
        // 等距登岗。不能用手绘图上的高度线让某侧提前获得远望。
        foreach (string id in new[] { "e_w_n", "e_e_n", "e_x_nc" })
        foreach (int distance in new[] { 120, 240 })
        {
            var probe = TalentGame();
            var state = probe.InternalState;
            var edge = state.Graph.GetEdge(id);
            var observer = Post(probe, "zhao_yun");
            observer.CurrentNodeId = "";
            observer.CurrentEdgeId = id;
            float t = distance / (float)edge.TravelLength;
            observer.EdgeProgress = edge.NodeA == north.Id ? t : 1 - t;
            observer.Position = state.Graph.SampleEdgePosition(edge, observer.EdgeProgress);
            var point = new Point2(observer.Position.X, observer.Position.Y + observer.Profile.VisionRadius + 40);
            Assert(PvpCampaignVision.IsPointInClearVision(observer.Side, point, state) == (distance == 120),
                "等距登岗应有相同的远望范围 " + id + " " + distance);
        }
        var far = new Point2(north.Position.X + north.VisionRadius + 40, north.Position.Y);
        Assert(!PvpCampaignVision.IsPointInClearVision(CampaignSide.West, far, st), "未占领北岗不可借高望远");
        st.Outposts[north.Id].Owner = CampaignSide.West;
        Assert(PvpCampaignVision.IsPointInClearVision(CampaignSide.West, far, st), "占领北岗扩大观察范围");

        var shooter = Post(game, "zhuge_liang");
        var target = Post(game, "zhang_liao");
        shooter.CurrentNodeId = target.CurrentNodeId = "";
        shooter.Position = new Point2(550*u, 459*u);
        target.Position = new Point2(590*u, 455*u);
        shooter.AttackCooldown = 0;
        Assert(!PvpCampaignVision.IsPointInClearVision(CampaignSide.West, target.Position, st) &&
            !BowangTerrain.ClearSight(shooter.Position, target.Position, 340, true), "两军隔林弯，斥候也不可透视");
        game.Tick(.1f);
        Assert(shooter.DrillStrike.At == 0 && game.BuildSnapshot(CampaignSide.West, false).VisibleEnemySquads.Count == 0,
            "隔弯不可直射或暴露敌将");
        target.Position = new Point2(578*u, 453*u);
        game.Tick(.1f);
        Assert(shooter.DrillStrike.At > 0 && shooter.DrillStrike.TargetSquad == target.RuntimeId,
            "接近后可见并交战");
        var a = new Point2(800*u, 460*u);
        var b = new Point2(860*u, 460*u);
        Assert(!BowangTerrain.ClearSight(a, b, 285, false) && BowangTerrain.ClearSight(a, b, 340, true),
            "直林路上斥候比普通部队看得远");
    }

    private static void TestBowangCharge()
    {
        var drill = PvpBowangDrill.CreateCatalog(catalog, new WebJsonCodec());
        foreach (string node in new[] { "pass_center", "pass_north", "pass_south" })
        {
            var game = Drill(drill);
            var rider = game.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "zhao_yun");
            foreach (var side in new[] { CampaignSide.West, CampaignSide.East })
                Assert(game.Execute(March(side, "zhao_yun", node, "")).Ok, "骑兵出发");
            for (int i = 0; i < 400 && rider.DrillStrike.At == 0; i++) game.Tick(.1f);
            float first = rider.DrillStrike.At;
            Assert(first > 0 && rider.DrillStrike.Charge == (node != "pass_south"), "骑兵首击 " + node);
            for (int i = 0; i < 125; i++)
            {
                game.Tick(.1f);
                Assert(rider.DrillStrike.At == first || !rider.DrillStrike.Charge, "缠斗不能原地反复冲锋");
            }
        }
        var s = TalentGame();
        var horse = Post(s, "zhao_yun");
        var foe = Post(s, "zhang_liao");
        Assert(BowangTerrain.ChargeBonus(horse, foe) == 0, "驻军没有助跑");
        horse.DrillRunUp = BowangTerrain.RunUp;
        Assert(BowangTerrain.ChargeBonus(horse, foe) == .45f, "平道冲锋");
        foe.CurrentNodeId = "pass_north";
        Assert(BowangTerrain.ChargeBonus(horse, foe) == .25f, "坡道冲锋减弱");
        horse.Flanked = true;
        Assert(BowangTerrain.ChargeBonus(horse, foe) == 0, "受夹击不能冲锋");
    }

    // 两队均从大营出发，追击令固定在第 32 秒，只改变派出斥候的时刻。
    private static void TestBowangScoutTiming()
    {
        var drill = PvpBowangDrill.CreateCatalog(catalog, new WebJsonCodec());
        foreach (CampaignSide defender in new[] { CampaignSide.West, CampaignSide.East })
        foreach (int dispatch in new[] { -1, 7, 13, 17 })
        {
            var game = Drill(drill);
            var st = game.InternalState;
            var attacker = PvpCampaignMapGraph.OppositeSide(defender);
            var attackStats = attacker == CampaignSide.West ? st.WestStats : st.EastStats;
            var defenseStats = defender == CampaignSide.West ? st.WestStats : st.EastStats;
            string spot = defender == CampaignSide.West ? "amb_sw" : "amb_se";
            Assert(game.Execute(March(defender, "zhang_fei", "", spot)).Ok &&
                game.Execute(March(attacker, "zhao_yun", "pass_south", "")).Ok, "南林设伏与进军");
            bool sent = false, chasing = false;
            while (st.MatchTime < 50 && defenseStats.AmbushTriggers + attackStats.ScoutsSpottedAmbushes == 0)
            {
                if (!sent && dispatch >= 0 && st.MatchTime >= dispatch)
                {
                    Assert(game.Execute(new CampaignCommand { Side = attacker, Kind = CampaignCommandKind.DispatchAuxUnit,
                        AuxUnitId = "aux_scout", TargetNodeId = "pass_south" }).Ok, "南道斥候出发");
                    sent = true;
                }
                if (!chasing && st.MatchTime >= 32)
                {
                    Assert(game.Execute(March(attacker, "zhao_yun", PvpCampaignMapGraph.CampNodeId(defender), "")).Ok,
                        "沿南道继续追击");
                    chasing = true;
                }
                game.Tick(PvpCampaignSession.FixedStep);
            }
            bool exposed = attackStats.ScoutsSpottedAmbushes == 1;
            Console.WriteLine("{0} 斥候 {1}s，{2} {3:F2}s", spot, dispatch, exposed ? "照破" : "中伏", st.MatchTime);
            Assert(exposed == (dispatch == 7 || dispatch == 13) && defenseStats.AmbushTriggers == (exposed ? 0 : 1),
                "南道探伏时机 " + spot + " " + dispatch);
        }
    }

    private static void TestBowangClash()
    {
        var drill = PvpBowangDrill.CreateCatalog(catalog, new WebJsonCodec());
        Assert(drill.Balance.Act2StartSeconds == 105 && drill.Balance.Act3StartSeconds == 270 &&
            drill.Balance.MaxMatchSeconds == 600 && catalog.Balance.Act3StartSeconds == 450, "演练节奏隔离");
        foreach (var id in new[] { "guan_yu", "zhao_yun", "zhang_fei" })
        {
            var s = Drill(drill);
            var st = s.InternalState;
            var w = st.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == id);
            var east = st.Squads.Find(x => x.Side == CampaignSide.East && x.Profile.HeroId == id);
            foreach (var side in new[] { CampaignSide.West, CampaignSide.East })
                Assert(s.Execute(March(side, id, "pass_center", "")).Ok, "对攻");
            for (int i = 0; i < 400 && w.DrillStrike.At == 0; i++) s.Tick(.1f);
            float first = w.DrillStrike.At;
            Assert(first > 0 && east.Health < east.Profile.MaxHealth, "首次交锋");
            for (int i = 0; i < 600 && w.State != SquadState.Recovering && east.State != SquadState.Recovering; i++) s.Tick(.1f);
            Console.WriteLine("{0} 首击至击溃 {1:F1}s", id, st.MatchTime - first);
            Assert(w.State == SquadState.Recovering || east.State == SquadState.Recovering, "交锋未决");
        }
        foreach (string target in new[] { "pass_center", "pass_south", "pass_north" })
        {
            var s = Drill(drill);
            var st = s.InternalState;
            for (int i = 0; i < 106; i++) s.Tick(1f);
            float hp = st.EastCampHealth;
            Assert(s.Execute(new CampaignCommand { Side = CampaignSide.West, Kind = CampaignCommandKind.DispatchAuxUnit,
                AuxUnitId = "aux_siege", TargetNodeId = target }).Ok, "冲车出征");
            var ram = st.AuxUnits.Find(x => x.Definition.Kind == "siege");
            Assert(ram.TargetNodeId == "camp_east" && ram.PlannedNodePath.Contains(target), "冲车经由选定路线");
            for (int i = 0; i < 180 && st.EastCampHealth == hp; i++) s.Tick(1f);
            Assert(st.EastCampHealth < hp, "冲车未攻营 " + target);
        }
        var game = Drill(drill);
        var state = game.InternalState;
        var zhang = state.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "zhang_fei");
        Assert(game.Execute(March(CampaignSide.West, "zhang_fei", "", "amb_sw")).Ok, "西林设伏");
        for (int i = 0; i < 24; i++) game.Tick(1f);
        Assert(game.Execute(new CampaignCommand { Side = CampaignSide.East, Kind = CampaignCommandKind.DispatchAuxUnit,
            AuxUnitId = "aux_scout", TargetNodeId = "pass_south" }).Ok, "派出斥候");
        var burst = new CampaignCommand { Side = CampaignSide.West, Kind = CampaignCommandKind.ManualAmbushStrike, HeroId = "zhang_fei" };
        for (int i = 0; i < 500 && !zhang.DrillScoutApproaching; i++) game.Tick(.1f);
        Assert(zhang.DrillScoutApproaching && !zhang.ScoutAlertNearby && !game.Execute(burst).Ok &&
            zhang.State == SquadState.AmbushHidden, "圈外预警保护");
        for (int i = 0; i < 60 && zhang.DrillSearchElapsed < .5f; i++) game.Tick(.1f);
        Assert(zhang.ScoutAlertNearby && zhang.DrillSearchElapsed >= .5f, "持续搜索");
        var scout = state.AuxUnits.Find(x => x.Definition.Kind == "scout");
        var saved = scout.Position;
        scout.Position = state.Graph.GetNode("camp_east").Position;
        PvpCampaignVision.AdvanceAmbushAndDecoyArbitration(state, .1f);
        Assert(zhang.DrillSearchElapsed == 0 && !zhang.ScoutAlertNearby, "离圈搜索归零");
        scout.Position = saved;
        PvpCampaignVision.AdvanceAmbushAndDecoyArbitration(state, .1f);
        Assert(zhang.ScoutAlertNearby && zhang.DrillSearchElapsed <= .11f && game.Execute(burst).Ok, "入圈抢先暴起");
        game.Tick(.2f);
        Assert(state.EastStats.ScoutsSpottedAmbushes == 0 &&
            game.DrainViewEvents(CampaignSide.West, false).FindAll(x => x.Kind == "ambush_manual").Count == 1, "暴起事件只播一次");
    }

    private static void TestBowangDrill()
    {
        var drill = PvpBowangDrill.CreateCatalog(catalog, new WebJsonCodec());
        var graph = new PvpCampaignMapGraph(drill.FindMap("pvp_bowang"));
        Assert(catalog.FindMap("pvp_bowang").Edges[0].TravelLength == 360 && drill.MapHash != catalog.MapHash, "不能污染正式战图");
        Assert(graph.Map.Nodes.Count == 7 && graph.Map.Edges.Count == 10 && graph.Map.AmbushSpots.Count == 6, "拓扑");
        Assert(BowangTerrain.TransportScale("e_w_s", "camp_west", "convoy") == .80f &&
            BowangTerrain.TransportScale("e_e_n", "pass_north", "convoy") == .85f &&
            BowangTerrain.TransportScale("e_w_s", "camp_west", "siege") == 1f,
            "粮车过林下坡需控速，冲车保留原节奏");
        foreach (var spot in graph.Map.AmbushSpots)
            Assert(Point2.Distance(spot.Position, graph.SampleEdgePosition(graph.GetEdge(spot.EdgeId), spot.EdgeT)) < .01f, "伏点偏移");
        foreach (CampaignSide side in new[] { CampaignSide.West, CampaignSide.East })
        foreach (string target in new[] { "pass_center", "pass_north", "pass_south" })
        {
            var session = Drill(drill);
            var cmd = March(side, "zhao_yun", target, "");
            var sq = session.InternalState.Squads.Find(x => x.Side == side && x.Profile.HeroId == cmd.HeroId);
            CampaignSquadRuntime plan;
            Assert(session.PreviewDrillOrder(cmd, out plan).Ok && sq.State == SquadState.InCamp, "预览不得发令");
            float seconds;
            float length = PvpBowangDrill.Measure(graph, plan, null, out seconds);
            Assert(length == (target == "pass_center" ? 1800 : target == "pass_north" ? 2180 : 2050), "预览路长");
            float scale = target == "pass_center" ? 1f : target == "pass_north" ? .9f : .78f;
            AssertNear(seconds, length / (sq.Profile.MoveSpeed * scale), .01f, "路线地形计时");
            Assert(session.Execute(cmd).Ok, "出营失败");
            int ticks = 0;
            while (sq.CurrentNodeId != target && ticks < 1500) { session.Tick(PvpCampaignSession.FixedStep); ticks++; }
            Console.WriteLine("{0} {1} {2:F2}s v={3}", side, target, ticks / 30f, sq.Profile.MoveSpeed);
            Assert(sq.CurrentNodeId == target && Math.Abs(ticks / 30f - seconds) < .08f, "行军误差");
            var record = session.DrillMarch(sq.RuntimeId);
            Assert(record.Arrived && Math.Abs(record.Elapsed - ticks / 30f) < .01f &&
                Math.Abs(record.Estimate - seconds) < .01f, "行军计时");
            if (target == "pass_north")
            {
                var aid = March(side, cmd.HeroId, "pass_center", "");
                Assert(session.PreviewDrillOrder(aid, out plan).Ok, "下坡驰援预览");
                PvpBowangDrill.Measure(graph, plan, null, out seconds);
                AssertNear(seconds, 700f / sq.Profile.MoveSpeed, .01f, "下坡恢复常速");
                Assert(session.Execute(aid).Ok, "下坡驰援");
                ticks = 0;
                while (sq.CurrentNodeId != "pass_center" && ticks < 360) { session.Tick(PvpCampaignSession.FixedStep); ticks++; }
                Assert(Math.Abs(ticks / 30f - seconds) < .08f, "下坡实到");
            }
            if (target != "pass_center") continue;
            Assert(session.Execute(March(side, cmd.HeroId, "pass_south", "")).Ok, "南下");
            for (int i = 0; i < 60; i++) session.Tick(PvpCampaignSession.FixedStep);
            Point2 old = sq.Position;
            var reroute = March(side, cmd.HeroId, "", "amb_xn");
            Assert(session.PreviewDrillOrder(reroute, out plan).Ok, "改令预览");
            float expected;
            PvpBowangDrill.Measure(graph, plan, null, out expected);
            Assert(session.Execute(reroute).Ok && Point2.Distance(sq.Position, old) < .01f, "途中改令瞬移");
            ticks = 0;
            while (sq.State != SquadState.AmbushPrep && ticks < 600) { session.Tick(PvpCampaignSession.FixedStep); ticks++; }
            Assert(Math.Abs(ticks / 30f - expected) < .08f && sq.State == SquadState.AmbushPrep, "改令到伏位");
        }

        var limit = Drill(drill);
        limit.InternalState.WestFood = 500;
        Assert(limit.Execute(March(CampaignSide.West, "guan_yu", "", "amb_sw")).Ok &&
            limit.Execute(March(CampaignSide.West, "zhang_fei", "", "amb_nw")).Ok, "两队可同时前往设伏");
        var third = March(CampaignSide.West, "zhao_yun", "", "amb_xs");
        float stock = limit.InternalState.WestFood;
        Assert(!limit.Execute(third).Ok && limit.InternalState.WestFood == stock &&
            limit.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == third.HeroId).State == SquadState.InCamp,
            "伏兵超限应拒绝，不可转攻中路或扣粮");

        foreach (bool scout in new[] { false, true })
        {
            var s = Drill(drill);
            var st = s.InternalState;
            Assert(s.Execute(March(CampaignSide.West, "zhang_fei", "", "amb_sw")).Ok, "设伏");
            var sq = st.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "zhang_fei");
            for (int i = 0; i < 300 && sq.State != SquadState.AmbushHidden; i++) s.Tick(.1f);
            Assert(sq.State == SquadState.AmbushHidden && s.BuildSnapshot(CampaignSide.East, false).VisibleEnemySquads.Count == 0, "隐蔽失败");
            var travel = s.DrillMarch(sq.RuntimeId);
            Assert(travel.Arrived && Math.Abs(st.MatchTime - travel.Elapsed - 1.9f) <= .11f, "南林准备不可算入行军");
            Console.WriteLine("South ambush hidden {0:F2}s", st.MatchTime);
            var response = scout ? new CampaignCommand { Side = CampaignSide.East, Kind = CampaignCommandKind.DispatchAuxUnit,
                AuxUnitId = "aux_scout", TargetNodeId = "pass_south" } : March(CampaignSide.East, "zhao_yun", "pass_south", "");

            Assert(s.Execute(response).Ok, "敌方出征");
            if (scout)
            {
                for (int i = 0; i < 500 && st.EastStats.ScoutsSpottedAmbushes == 0; i++) s.Tick(.1f);
                Console.WriteLine("Scout arrived {0:F2}s", st.MatchTime);
                Assert(st.EastStats.ScoutsSpottedAmbushes == 1 && st.WestStats.AmbushTriggers == 0, "斥候反制");
            }
            else
            {
                var rider = st.Squads.Find(x => x.Side == CampaignSide.East && x.Profile.HeroId == "zhao_yun");
                for (int i = 0; i < 340 && rider.CurrentNodeId != "pass_south"; i++) s.Tick(.1f);
                Assert(rider.CurrentNodeId == "pass_south", "追兵先到南弯");
                Assert(st.WestStats.AmbushTriggers == 0, "不能隔边触发");
                Assert(s.Execute(March(CampaignSide.East, "zhao_yun", "camp_west", "")).Ok, "追击");
                for (int i = 0; i < 140 && st.WestStats.AmbushTriggers == 0; i++) s.Tick(.1f);
                Assert(st.WestStats.AmbushTriggers == 1, "追入南道应触发自动伏击");
            }
        }
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            passed++;
            Console.WriteLine("[PASS] " + name);
        }
        catch (Exception ex)
        {
            failures.Add(name + ": " + ex.Message);
            Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
        }
    }

    private static void Assert(bool cond, string msg)
    {
        if (!cond) throw new Exception(msg);
    }

    private static void AssertNear(float actual, float expected, float eps, string msg)
    {
        if (Math.Abs(actual - expected) > eps)
            throw new Exception(msg + " (actual=" + actual + ", expected=" + expected + ")");
    }

    private static void TestHeroCatalog44AndFactionSynergy()
    {
        Assert(baseDb != null && baseDb.Heroes != null && baseDb.Heroes.Count == 44, "database-meta.json 应包含 44 名武将");

        var classCounts = new Dictionary<SquadClass, int>();
        for (int i = 0; i < baseDb.Heroes.Count; i++)
        {
            HeroDefinition h = baseDb.Heroes[i];
            CampaignHeroProfile p = PvpCampaignHeroCatalog.BuildProfile(h);
            Assert(p.MaxHealth >= 620f, h.Id + " 兵力过低: " + p.MaxHealth);
            Assert(p.MoveSpeed >= 60f, h.Id + " 移速过低: " + p.MoveSpeed);
            Assert(p.DeployCost >= 80 && p.DeployCost <= 125, h.Id + " 出征粮草越界: " + p.DeployCost);
            Assert(p.SkillCooldown >= 5.5f && p.SkillCooldown <= 7.5f, h.Id + " 战法冷却越界: " + p.SkillCooldown);
            if (!classCounts.ContainsKey(p.Class)) classCounts[p.Class] = 0;
            classCounts[p.Class]++;
        }

        Assert(classCounts.ContainsKey(SquadClass.Vanguard) && classCounts[SquadClass.Vanguard] >= 8, "重盾人数不足");
        Assert(classCounts.ContainsKey(SquadClass.Cavalry) && classCounts[SquadClass.Cavalry] >= 8, "铁骑人数不足");
        Assert(classCounts.ContainsKey(SquadClass.Archer) && classCounts[SquadClass.Archer] >= 4, "强弓人数不足");
        Assert(classCounts.ContainsKey(SquadClass.Strategist) && classCounts[SquadClass.Strategist] >= 10, "谋士人数不足");
        Assert(classCounts.ContainsKey(SquadClass.Specialist) && classCounts[SquadClass.Specialist] >= 4, "奇兵后勤人数不足");

        Assert(PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("hua_tuo")).IsLogistics, "华佗应为后勤");
        Assert(PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("lu_su")).IsLogistics, "鲁肃应为后勤");
        Assert(PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("liu_bei")).IsLogistics, "刘备应为后勤");
        Assert(PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("lv_meng")).IsAmbushSpecialist, "吕蒙应为奇兵");
        Assert(PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("lu_kang")).IsAmbushSpecialist, "陆抗应为奇兵");
        Assert(PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("zhuge_liang")).CanExposeDecoy, "诸葛亮应能识破疑兵");
        Assert(PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("zhou_yu")).CanExposeDecoy, "周瑜应能识破疑兵");
        Assert(PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("sima_yi")).CanExposeDecoy, "司马懿应能识破疑兵");

        // 职阶克制断言
        AssertNear(PvpCampaignHeroCatalog.GetClassCounterMultiplier(SquadClass.Cavalry, SquadClass.Archer, false), 1.22f, 0.001f, "铁骑克强弓");
        AssertNear(PvpCampaignHeroCatalog.GetClassCounterMultiplier(SquadClass.Cavalry, SquadClass.Vanguard, false), 0.70f, 0.001f, "重盾克铁骑");
        AssertNear(PvpCampaignHeroCatalog.GetClassCounterMultiplier(SquadClass.Archer, SquadClass.Vanguard, false), 1.25f, 0.001f, "强弓破重盾");
        AssertNear(PvpCampaignHeroCatalog.GetClassCounterMultiplier(SquadClass.Strategist, SquadClass.Vanguard, false), 1.18f, 0.001f, "谋士克重盾");
        AssertNear(PvpCampaignHeroCatalog.GetClassCounterMultiplier(SquadClass.Cavalry, SquadClass.Vanguard, true), 0.56f, 0.001f, "固守重盾再减伤20%");

        // 2 / 4 阵营羁绊断言
        string[] shu4 = { "guan_yu", "zhang_fei", "zhao_yun", "huang_zhong" };
        var sqShu = new List<CampaignSquadRuntime>();
        for (int i = 0; i < 2; i++)
            sqShu.Add(new CampaignSquadRuntime { Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero(shu4[i])), State = SquadState.Marching });
        FactionSynergySnapshot synShu2 = PvpCampaignHeroCatalog.EvaluateSynergy(sqShu);
        AssertNear(synShu2.GetDuelAndSiegeBonus("shu"), 0.08f, 0.001f, "2蜀羁绊应+8%");
        AssertNear(synShu2.GetDuelAndSiegeBonus("wei"), 0f, 0.001f, "非蜀不应享蜀羁绊");
        for (int i = 2; i < 4; i++)
            sqShu.Add(new CampaignSquadRuntime { Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero(shu4[i])), State = SquadState.Engaged });
        // 在营将不计入在场羁绊
        sqShu.Add(new CampaignSquadRuntime { Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("cao_cao")), State = SquadState.InCamp });
        sqShu.Add(new CampaignSquadRuntime { Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("xu_chu")), State = SquadState.Recovering });
        FactionSynergySnapshot synShu4 = PvpCampaignHeroCatalog.EvaluateSynergy(sqShu);
        AssertNear(synShu4.GetDuelAndSiegeBonus("shu"), 0.16f, 0.001f, "4蜀羁绊应+16%");
        Assert(synShu4.WeiCount == 0, "在营/休整将不应计入羁绊");

        string[] wei4 = { "cao_cao", "xu_chu", "zhang_liao", "guo_jia" };
        var sqWei = new List<CampaignSquadRuntime>();
        for (int i = 0; i < 2; i++)
            sqWei.Add(new CampaignSquadRuntime { Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero(wei4[i])), State = SquadState.Marching });
        AssertNear(PvpCampaignHeroCatalog.EvaluateSynergy(sqWei).GetBasicBonus("wei"), 0.08f, 0.001f, "2魏普攻+8%");
        AssertNear(PvpCampaignHeroCatalog.EvaluateSynergy(sqWei).GetMoraleLossScale("shu"), 0.88f, 0.001f, "2魏全军士气损-12%");
        for (int i = 2; i < 4; i++)
            sqWei.Add(new CampaignSquadRuntime { Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero(wei4[i])), State = SquadState.Garrisoned });
        AssertNear(PvpCampaignHeroCatalog.EvaluateSynergy(sqWei).GetBasicBonus("wei"), 0.16f, 0.001f, "4魏普攻+16%");
        AssertNear(PvpCampaignHeroCatalog.EvaluateSynergy(sqWei).GetMoraleLossScale("wu"), 0.78f, 0.001f, "4魏全军士气损-22%");

        string[] wu4 = { "zhou_yu", "lu_xun", "lv_meng", "sun_ce" };
        var sqWu = new List<CampaignSquadRuntime>();
        for (int i = 0; i < 2; i++)
            sqWu.Add(new CampaignSquadRuntime { Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero(wu4[i])), State = SquadState.AmbushHidden });
        AssertNear(PvpCampaignHeroCatalog.EvaluateSynergy(sqWu).GetSkillAndAmbushBonus("wu"), 0.08f, 0.001f, "2吴战法伏击+8%");
        for (int i = 2; i < 4; i++)
            sqWu.Add(new CampaignSquadRuntime { Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero(wu4[i])), State = SquadState.Marching });
        AssertNear(PvpCampaignHeroCatalog.EvaluateSynergy(sqWu).GetSkillAndAmbushBonus("wu"), 0.16f, 0.001f, "4吴战法伏击+16%");

        string[] qun4 = { "lv_bu", "diao_chan", "jia_xu", "gao_shun" };
        var sqQun = new List<CampaignSquadRuntime>();
        for (int i = 0; i < 2; i++)
            sqQun.Add(new CampaignSquadRuntime { Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero(qun4[i])), State = SquadState.Marching });
        AssertNear(PvpCampaignHeroCatalog.EvaluateSynergy(sqQun).GetQunSoloBonus(true), 0.10f, 0.001f, "2群孤军+10%");
        AssertNear(PvpCampaignHeroCatalog.EvaluateSynergy(sqQun).GetQunSoloBonus(false), 0f, 0.001f, "非孤军不应享群羁绊");
        for (int i = 2; i < 4; i++)
            sqQun.Add(new CampaignSquadRuntime { Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero(qun4[i])), State = SquadState.Marching });
        AssertNear(PvpCampaignHeroCatalog.EvaluateSynergy(sqQun).GetQunSoloBonus(true), 0.20f, 0.001f, "4群孤军+20%");
    }

    private static void TestMapGraphSymmetryPathingAndSupplyBfs()
    {
        Assert(catalog != null && catalog.Maps != null && catalog.Maps.Count == 3, "应包含 3 张战图");
        string[] midNodes = { "pass_north", "pass_center", "pass_south" };

        for (int m = 0; m < catalog.Maps.Count; m++)
        {
            var graph = new PvpCampaignMapGraph(catalog.Maps[m]);
            for (int n = 0; n < midNodes.Length; n++)
            {
                List<string> westPath = graph.FindNodePath("camp_west", midNodes[n], false, null, null);
                List<string> eastPath = graph.FindNodePath("camp_east", midNodes[n], false, null, null);
                Assert(westPath.Count >= 2 && eastPath.Count >= 2, "应找到可达主道");
                AssertNear(graph.GetPathLength(westPath), graph.GetPathLength(eastPath), 0.01f,
                    catalog.Maps[m].Id + " 东西到 " + midNodes[n] + " 主道必须等长");
            }

            // 验证跨路小道仅允许 allowShortcuts=true 使用
            List<string> shortcutPath = graph.FindNodePath("pass_north", "pass_center", true, null, null);
            Assert(shortcutPath.Count == 2 && shortcutPath[0] == "pass_north" && shortcutPath[1] == "pass_center",
                catalog.Maps[m].Id + " 奇兵应直走跨路小道 e_x_nc");
            List<string> convoyPath = graph.FindNodePath("pass_north", "pass_center", false, null, null);
            Assert(convoyPath.Count > 2, catalog.Maps[m].Id + " 运粮车禁止走跨路小道");

            // 验证伏点弧长采样接近其坐标
            for (int a = 0; a < catalog.Maps[m].AmbushSpots.Count; a++)
            {
                CampaignAmbushSpotDef spot = catalog.Maps[m].AmbushSpots[a];
                CampaignEdgeDef edge = graph.GetEdge(spot.EdgeId);
                Point2 sampled = graph.SampleEdgePosition(edge, spot.EdgeT);
                Assert(Point2.Distance(sampled, spot.Position) < 8f,
                    catalog.Maps[m].Id + " " + spot.Id + " 采样坐标偏离伏点过多");
            }
        }

        // 验证实时粮道 BFS 断供与恢复
        var bw = new PvpCampaignMapGraph(catalog.FindMap("pvp_bowang"));
        var owners = new Dictionary<string, CampaignSide>(StringComparer.Ordinal);
        owners["camp_west"] = CampaignSide.West;
        owners["camp_east"] = CampaignSide.East;
        owners["pass_west_mid"] = CampaignSide.West;
        owners["pass_center"] = CampaignSide.West;
        owners["pass_east_mid"] = CampaignSide.West;
        owners["pass_north"] = CampaignSide.Neutral;
        owners["pass_south"] = CampaignSide.Neutral;

        SupplyNetworkResult intact = bw.ComputeSupplyNetwork(CampaignSide.West, owners, null, null);
        Assert(intact.ConnectedNodes.Contains("pass_west_mid"), "西前哨应连通");
        Assert(intact.ConnectedNodes.Contains("pass_center"), "中军要隘应连通");
        Assert(intact.ConnectedNodes.Contains("pass_east_mid"), "东前哨应连通");
        Assert(intact.SuppliedEdgeIds.Contains("e_wm_c"), "e_wm_c 应畅通");

        var blocked = new HashSet<string>(StringComparer.Ordinal) { "e_wm_c" };
        SupplyNetworkResult cut = bw.ComputeSupplyNetwork(CampaignSide.West, owners, null, blocked);
        Assert(cut.ConnectedNodes.Contains("pass_west_mid"), "西前哨仍应连通");
        Assert(!cut.ConnectedNodes.Contains("pass_center"), "e_wm_c 被封锁后中隘应断粮");
        Assert(!cut.ConnectedNodes.Contains("pass_east_mid"), "e_wm_c 被封锁后东前哨应断粮");
        Assert(cut.CutEdgeIds.Contains("e_wm_c"), "e_wm_c 应标记为断粮线");

        // 打通北路后，北粮仓独立连通
        owners["pass_north"] = CampaignSide.West;
        SupplyNetworkResult northLinked = bw.ComputeSupplyNetwork(CampaignSide.West, owners, null, blocked);
        Assert(northLinked.ConnectedNodes.Contains("pass_north"), "北粮仓经主道 e_w_n 应保持连通");
        Assert(!northLinked.ConnectedNodes.Contains("pass_east_mid"), "小道不传粮车，东前哨仍应待解封");

        // 争夺中节点切断后续补给
        var contested = new HashSet<string>(StringComparer.Ordinal) { "pass_center" };
        SupplyNetworkResult contestedCut = bw.ComputeSupplyNetwork(CampaignSide.West, owners, contested, null);
        Assert(!contestedCut.ConnectedNodes.Contains("pass_center"), "争夺中要隘不计入连通");
        Assert(!contestedCut.ConnectedNodes.Contains("pass_east_mid"), "经过争夺要隘的后续节点应断粮");
    }

    private static CampaignRuntimeState MakeVisionTestState(string mapId)
    {
        CampaignMapDef map = catalog.FindMap(mapId);
        var state = new CampaignRuntimeState
        {
            Catalog = catalog,
            Map = map,
            Graph = new PvpCampaignMapGraph(map),
            Phase = CampaignPhase.Battle,
            Act = CampaignAct.Act1Vanguard,
            MatchTime = 30f,
            WestCampHealth = 1000f,
            EastCampHealth = 1000f,
            WestMomentum = 1000f,
            EastMomentum = 1000f,
            WestFood = 188f,
            EastFood = 777f,
            WestStratagemCharge = 42f,
            EastStratagemCharge = 99f,
            WestStratagemId = "camp_fire_chain",
            EastStratagemId = "camp_eight_mist"
        };
        for (int i = 0; i < map.Nodes.Count; i++)
        {
            CampaignNodeDef n = map.Nodes[i];
            if (!n.IsCamp)
                state.Outposts[n.Id] = new CampaignOutpostStateDto { NodeId = n.Id, Owner = n.InitialOwner, Level = 1 };
        }
        return state;
    }

    private static void TestVisionFogDecoyAndAmbushDualTriggers()
    {
        // 1. 三态视野与防窥裁剪
        CampaignRuntimeState s1 = MakeVisionTestState("pvp_bowang");
        var westHero = new CampaignSquadRuntime
        {
            RuntimeId = 1,
            Side = CampaignSide.West,
            Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("zhang_fei")),
            State = SquadState.Marching,
            Position = new Point2(600f, 500f),
            Health = 1000f,
            Morale = 100f
        };
        var eastFar = new CampaignSquadRuntime
        {
            RuntimeId = 2,
            Side = CampaignSide.East,
            Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("zhang_liao")),
            State = SquadState.Marching,
            Position = new Point2(1200f, 500f), // 距西将 600px，纯迷雾
            Health = 900f,
            Morale = 100f
        };
        s1.Squads.Add(westHero);
        s1.Squads.Add(eastFar);

        CampaignSnapshot snapFar = PvpCampaignVision.BuildFilteredSnapshot(s1, CampaignSide.West, false, 1);
        Assert(snapFar.VisibleEnemySquads.Count == 0 && snapFar.FogContacts.Count == 0, "纯迷雾敌军不应可见");
        AssertNear(snapFar.OwnFood, 188f, 0.01f, "应返回己方粮草");
        AssertNear(snapFar.OwnStratagemCharge, 42f, 0.01f, "应返回己方绝计充能");
        Assert(snapFar.OwnStratagemId == "camp_fire_chain", "绝计 ID 不应泄漏敌方");

        eastFar.Position = new Point2(950f, 500f); // 距西将 350px，中距侦知带
        CampaignSnapshot snapFog = PvpCampaignVision.BuildFilteredSnapshot(s1, CampaignSide.West, false, 2);
        Assert(snapFog.VisibleEnemySquads.Count == 0 && snapFog.FogContacts.Count == 1, "中距带应只出尘烟");
        Assert(snapFog.FogContacts[0].EstimatedScale == "Heavy", "中距真主力尘烟应为 Heavy");

        // 2. 疑兵伪装与识破
        var eastDecoy = new CampaignAuxRuntime
        {
            RuntimeId = 3,
            Side = CampaignSide.East,
            Definition = catalog.FindAux("aux_decoy"),
            Position = new Point2(950f, 500f),
            Health = 1f,
            Alive = true
        };
        s1.Squads.Remove(eastFar);
        s1.AuxUnits.Add(eastDecoy);
        CampaignSnapshot snapDecoyFog = PvpCampaignVision.BuildFilteredSnapshot(s1, CampaignSide.West, false, 3);
        Assert(snapDecoyFog.FogContacts.Count == 1 && snapDecoyFog.FogContacts[0].EstimatedScale == "Heavy",
            "疑兵在中距带必须伪装为与主力完全相同的 Heavy 尘烟");
        Assert(snapDecoyFog.VisibleAuxUnits.Count == 0, "中距疑兵不应暴露真身");

        var westStrategist = new CampaignSquadRuntime
        {
            RuntimeId = 4,
            Side = CampaignSide.West,
            Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("zhuge_liang")),
            State = SquadState.Marching,
            Position = new Point2(780f, 500f), // 距疑兵 170px < 220px
            Health = 700f,
            Morale = 100f
        };
        s1.Squads.Add(westStrategist);
        s1.StepEvents.Clear();
        PvpCampaignVision.AdvanceAmbushAndDecoyArbitration(s1, 0.1f);
        Assert(!eastDecoy.Alive, "谋士 220px 内应自动识破销毁疑兵");
        Assert(s1.StepEvents.Exists(e => e.Kind == "decoy_exposed"), "应生成 decoy_exposed 事件");

        // 3. 伏兵跨路不误触 + 绑定边自动断后 1.75x -25 士气
        CampaignRuntimeState s2 = MakeVisionTestState("pvp_bowang");
        CampaignAmbushSpotDef ambNw = s2.Graph.GetAmbushSpot("amb_nw"); // 绑定 e_w_n
        var ambusher = new CampaignSquadRuntime
        {
            RuntimeId = 10,
            Side = CampaignSide.West,
            Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("guan_yu")),
            State = SquadState.AmbushHidden,
            AmbushSpotId = "amb_nw",
            Position = ambNw.Position,
            Health = 900f,
            Morale = 100f
        };
        var wrongEdgeEnemy = new CampaignSquadRuntime
        {
            RuntimeId = 11,
            Side = CampaignSide.East,
            Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("xu_chu")),
            State = SquadState.Marching,
            CurrentEdgeId = "e_wm_c", // 错误路段！即便靠近坐标也不得误触
            Position = new Point2(ambNw.Position.X + 40f, ambNw.Position.Y + 40f),
            Health = 1000f,
            Morale = 100f
        };
        s2.Squads.Add(ambusher);
        s2.Squads.Add(wrongEdgeEnemy);
        PvpCampaignVision.AdvanceAmbushAndDecoyArbitration(s2, 0.1f);
        Assert(ambusher.State == SquadState.AmbushHidden, "非绑定边敌军不得误触伏兵");

        wrongEdgeEnemy.CurrentEdgeId = "e_w_n";
        wrongEdgeEnemy.EdgeFromNodeId = "pass_north";
        wrongEdgeEnemy.EdgeProgress = ambNw.EdgeT;
        wrongEdgeEnemy.Position = new Point2(ambNw.Position.X + 90f, ambNw.Position.Y);
        float hpBefore = wrongEdgeEnemy.Health;
        s2.StepEvents.Clear();
        PvpCampaignVision.AdvanceAmbushAndDecoyArbitration(s2, 0.1f);
        Assert(ambusher.State == SquadState.Engaged, "绑定边 150px 内应自动触发伏兵");
        AssertNear(hpBefore - wrongEdgeEnemy.Health, ambusher.Profile.AttackDamage * 1.75f, 0.5f, "自动断后应打出 1.75x 伤害");
        AssertNear(wrongEdgeEnemy.Morale, 75f, 0.5f, "自动断后应扣 25 士气");
        Assert(wrongEdgeEnemy.Flanked, "伏兵断后应触发夹击标记");

        // 4. 主动先手暴起（反杀 220px 斥候）
        CampaignRuntimeState s3 = MakeVisionTestState("pvp_bowang");
        CampaignAmbushSpotDef spot3 = s3.Graph.GetAmbushSpot("amb_nw");
        var amb3 = new CampaignSquadRuntime
        {
            RuntimeId = 20,
            Side = CampaignSide.West,
            Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("zhao_yun")),
            State = SquadState.AmbushHidden,
            AmbushSpotId = "amb_nw",
            Position = spot3.Position,
            Health = 900f,
            Morale = 100f
        };
        var scout = new CampaignAuxRuntime
        {
            RuntimeId = 21,
            Side = CampaignSide.East,
            Definition = catalog.FindAux("aux_scout"),
            Position = new Point2(spot3.Position.X + 220f, spot3.Position.Y), // >185 未照破，<240 在暴起圈
            Health = 140f,
            Alive = true
        };
        var nearSquad = new CampaignSquadRuntime
        {
            RuntimeId = 22,
            Side = CampaignSide.East,
            Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("zhang_liao")),
            State = SquadState.Marching,
            Position = new Point2(spot3.Position.X + 200f, spot3.Position.Y),
            Health = 900f,
            Morale = 100f
        };
        s3.Squads.Add(amb3);
        s3.Squads.Add(nearSquad);
        s3.AuxUnits.Add(scout);
        PvpCampaignVision.AdvanceAmbushAndDecoyArbitration(s3, 0.05f);
        Assert(amb3.State == SquadState.AmbushHidden && amb3.ScoutAlertNearby, "220px 斥候应点亮预警但不照破伏兵");
        PvpCommandResult strikeRes = PvpCampaignVision.ExecuteManualAmbushStrike(s3, amb3);
        Assert(strikeRes.Ok, "先手暴起应成功");
        Assert(!scout.Alive && scout.Health <= 0f, "先手暴起应直接击杀 240px 内斥候");
        AssertNear(900f - nearSquad.Health, amb3.Profile.AttackDamage * 1.35f, 0.5f, "主动暴起应对先头部队打出 1.35x 伤害");
        AssertNear(nearSquad.Morale, 85f, 0.5f, "主动暴起应扣 15 士气");

        // 5. 斥候抢先照破（博望 185px / 赤壁南湾 155px）
        CampaignRuntimeState s4 = MakeVisionTestState("pvp_chibi");
        CampaignAmbushSpotDef spotSw = s4.Graph.GetAmbushSpot("amb_sw");
        var amb4 = new CampaignSquadRuntime
        {
            RuntimeId = 30,
            Side = CampaignSide.West,
            Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("guan_yu")),
            State = SquadState.AmbushHidden,
            AmbushSpotId = "amb_sw",
            Position = spotSw.Position,
            Health = 900f,
            Morale = 100f
        };
        var scout4 = new CampaignAuxRuntime
        {
            RuntimeId = 31,
            Side = CampaignSide.East,
            Definition = catalog.FindAux("aux_scout"),
            Position = new Point2(spotSw.Position.X + 170f, spotSw.Position.Y), // 赤壁南湾探伏 155px，170px 尚不照破
            Health = 140f,
            Alive = true
        };
        s4.Squads.Add(amb4);
        s4.AuxUnits.Add(scout4);
        PvpCampaignVision.AdvanceAmbushAndDecoyArbitration(s4, 0.05f);
        Assert(amb4.State == SquadState.AmbushHidden, "赤壁南湾 170px 不应照破伏兵");
        scout4.Position = new Point2(spotSw.Position.X + 150f, spotSw.Position.Y);
        s4.StepEvents.Clear();
        PvpCampaignVision.AdvanceAmbushAndDecoyArbitration(s4, 0.05f);
        Assert(amb4.State != SquadState.AmbushHidden, "进入 155px 应强行照破伏兵");
        AssertNear(amb4.Morale, 90f, 0.5f, "被照破应扣 10 士气");
        Assert(s4.StepEvents.Exists(e => e.Kind == "ambush_spotted"), "应生成 ambush_spotted 事件");
    }

    private static void TestSessionDuelFlankSupplyCutConvoyAndVictory()
    {
        string[] westRoster = { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo" };
        string[] eastRoster = { "lv_bu", "zhang_liao", "xu_chu", "sima_yi", "diao_chan", "cao_cao" };

        // 1. 路上拦阻与阵前斗将
        var session = new PvpCampaignSession(baseDb, catalog, "pvp_bowang", westRoster, eastRoster, "camp_fire_chain", "camp_eight_mist", 42u);
        session.ForceStartBattle();
        Assert(session.Execute(new CampaignCommand { Side = CampaignSide.West, Kind = CampaignCommandKind.DeploySquad, HeroId = "guan_yu", TargetNodeId = "pass_center" }).Ok, "关羽出征应成功");
        Assert(session.Execute(new CampaignCommand { Side = CampaignSide.East, Kind = CampaignCommandKind.DeploySquad, HeroId = "zhang_liao", TargetNodeId = "pass_center" }).Ok, "张辽出征应成功");

        bool sawDuel = false;
        bool sawDuelWin = false;
        for (int i = 0; i < 600; i++)
        {
            session.Tick(0.1f);
            List<CampaignEventDto> evs = session.DrainViewEvents(CampaignSide.West, true);
            for (int e = 0; e < evs.Count; e++)
            {
                if (evs[e].Kind == "duel_start") sawDuel = true;
                if (evs[e].Kind == "duel_win") sawDuelWin = true;
            }
            if (sawDuelWin) break;
        }
        Assert(sawDuel, "关羽与张辽在中路迎面应触发阵前斗将");
        Assert(sawDuelWin, "阵前斗将应分出胜负");
        Assert(session.InternalState.WestMomentum < 1000f || session.InternalState.EastMomentum < 1000f, "败方军心应扣除 45");

        // 2. 腹背受敌封锁鸣金 + 八阵迷雾解夹击脱困
        var s2 = new PvpCampaignSession(baseDb, catalog, "pvp_bowang", westRoster, eastRoster, "camp_fire_chain", "camp_eight_mist", 77u);
        s2.ForceStartBattle();
        CampaignSquadRuntime lvBu = s2.InternalState.Squads.Find(x => x.Side == CampaignSide.East && x.Profile.HeroId == "lv_bu");
        CampaignSquadRuntime zhangFei = s2.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "zhang_fei");
        CampaignSquadRuntime lvMeng = s2.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "lv_meng");
        lvBu.State = SquadState.Engaged;
        lvBu.Position = new Point2(960f, 465f);
        lvBu.CurrentNodeId = "pass_center";
        zhangFei.State = SquadState.Engaged;
        zhangFei.Position = new Point2(890f, 465f); // 左侧
        lvMeng.State = SquadState.Engaged;
        lvMeng.Position = new Point2(1030f, 465f); // 右侧夹击
        s2.Tick(1.2f);
        Assert(lvBu.Flanked, "两侧受击应触发腹背受敌");
        PvpCommandResult retreatBlocked = s2.Execute(new CampaignCommand
        {
            Side = CampaignSide.East,
            Kind = CampaignCommandKind.IssueSquadOrder,
            HeroId = "lv_bu",
            OrderKind = CampaignOrderKind.Retreat
        });
        Assert(!retreatBlocked.Ok, "腹背受敌必须封锁鸣金收兵");

        // 东军施放八阵迷雾解除夹击并允许鸣金
        s2.InternalState.EastStratagemCharge = 100f;
        PvpCommandResult mistRes = s2.Execute(new CampaignCommand
        {
            Side = CampaignSide.East,
            Kind = CampaignCommandKind.CastStratagem,
            StratagemId = "camp_eight_mist",
            TargetPoint = lvBu.Position
        });
        Assert(mistRes.Ok, "八阵迷雾应施放成功");
        Assert(!lvBu.Flanked, "八阵迷雾应立即解除腹背受敌");
        Assert(s2.Execute(new CampaignCommand
        {
            Side = CampaignSide.East,
            Kind = CampaignCommandKind.IssueSquadOrder,
            HeroId = "lv_bu",
            OrderKind = CampaignOrderKind.Retreat
        }).Ok, "解除夹击后应允许鸣金撤退");

        // 3. 粮道切断掉士气 + 火烧连营封路 + 疾行鼓舞 + 运粮车劫杀
        var s3 = new PvpCampaignSession(baseDb, catalog, "pvp_chibi", westRoster, eastRoster, "camp_fire_chain", "camp_forced_rally", 99u);
        s3.ForceStartBattle();
        s3.InternalState.Outposts["pass_west_mid"].Owner = CampaignSide.West;
        s3.InternalState.Outposts["pass_center"].Owner = CampaignSide.West;
        s3.InternalState.Outposts["pass_east_mid"].Owner = CampaignSide.West;
        CampaignSquadRuntime zhao = s3.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "zhao_yun");
        zhao.State = SquadState.Garrisoned;
        zhao.CurrentNodeId = "pass_east_mid";
        zhao.Position = s3.InternalState.Graph.GetNode("pass_east_mid").Position;
        zhao.Morale = 100f;

        // 西军放火烧连营于 e_wm_c，应同时封锁粮道并造成灼烧
        s3.InternalState.WestStratagemCharge = 100f;
        Point2 midWmC = s3.InternalState.Graph.SampleEdgePosition(s3.InternalState.Graph.GetEdge("e_wm_c"), 0.5f);
        Assert(s3.Execute(new CampaignCommand
        {
            Side = CampaignSide.West,
            Kind = CampaignCommandKind.CastStratagem,
            StratagemId = "camp_fire_chain",
            TargetPoint = midWmC
        }).Ok, "火烧连营应施放成功");
        s3.Tick(1.2f);
        Assert(!s3.InternalState.Outposts["pass_east_mid"].SupplyConnected, "火烧连营封路应切断东前哨补给");
        Assert(zhao.OutOfSupply && zhao.Morale < 98f, "断粮前线应每秒掉士气");

        // 疾行鼓舞提升士气与移速
        s3.InternalState.EastStratagemCharge = 100f;
        CampaignSquadRuntime sima = s3.InternalState.Squads.Find(x => x.Side == CampaignSide.East && x.Profile.HeroId == "sima_yi");
        sima.State = SquadState.Marching;
        sima.Morale = 60f;
        sima.Position = new Point2(1500f, 465f);
        Assert(s3.Execute(new CampaignCommand
        {
            Side = CampaignSide.East,
            Kind = CampaignCommandKind.CastStratagem,
            StratagemId = "camp_forced_rally",
            TargetPoint = sima.Position
        }).Ok, "疾行鼓舞应施放成功");
        AssertNear(sima.Morale, 85f, 0.5f, "疾行鼓舞应立即 +25 士气");

        // 运粮车生成与劫杀
        var s4 = new PvpCampaignSession(baseDb, catalog, "pvp_bowang", westRoster, eastRoster, "camp_fire_chain", "camp_eight_mist", 123u);
        s4.ForceStartBattle();
        s4.Tick(122f); // 跨过 120s 触发双方运粮车发车
        CampaignConvoyRuntime eastConvoy = s4.InternalState.Convoys.Find(c => c.Side == CampaignSide.East && c.Alive);
        Assert(eastConvoy != null, "t>=120s 应生成东军运粮车");
        CampaignSquadRuntime raider = s4.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "zhao_yun");
        raider.State = SquadState.Marching;
        raider.Position = eastConvoy.Position;
        raider.AttackCooldown = 0f;
        float foodBefore = s4.InternalState.WestFood;
        float eastMomBefore = s4.InternalState.EastMomentum;
        bool convoyRaided = false;
        for (int i = 0; i < 80; i++)
        {
            s4.Tick(0.1f);
            List<CampaignEventDto> evs = s4.DrainViewEvents(CampaignSide.West, true);
            if (evs.Exists(e => e.Kind == "convoy_raided")) { convoyRaided = true; break; }
        }
        Assert(convoyRaided, "拦截运粮车应触发 convoy_raided");
        Assert(s4.InternalState.WestFood >= foodBefore + 60f, "劫粮方应获 +65 粮草");
        Assert(s4.InternalState.EastMomentum <= eastMomBefore - 24f, "被劫方军心应扣 -25");

        // 4. 双重决胜（营防归零 / 军心归零 / 12:00 超时裁决）
        var sCamp = new PvpCampaignSession(baseDb, catalog, "pvp_bowang", westRoster, eastRoster, "camp_fire_chain", "camp_eight_mist", 1u);
        sCamp.ForceStartBattle();
        sCamp.InternalState.EastCampHealth = 0f;
        sCamp.Tick(0.1f);
        Assert(sCamp.Phase == CampaignPhase.MatchResult && sCamp.Result.Winner == PvpMatchWinner.Host, "东营归零应判西军胜");

        var sMom = new PvpCampaignSession(baseDb, catalog, "pvp_bowang", westRoster, eastRoster, "camp_fire_chain", "camp_eight_mist", 2u);
        sMom.ForceStartBattle();
        sMom.InternalState.WestMomentum = 0f;
        sMom.Tick(0.1f);
        Assert(sMom.Phase == CampaignPhase.MatchResult && sMom.Result.Winner == PvpMatchWinner.Client, "西军军心归零应判东军胜");

        var sTime = new PvpCampaignSession(baseDb, catalog, "pvp_bowang", westRoster, eastRoster, "camp_fire_chain", "camp_eight_mist", 3u);
        sTime.ForceStartBattle();
        sTime.InternalState.WestMomentum = 640f;
        sTime.InternalState.EastMomentum = 520f;
        sTime.InternalState.MatchTime = 719.95f;
        sTime.Tick(0.2f);
        Assert(sTime.Phase == CampaignPhase.MatchResult && sTime.Result.Winner == PvpMatchWinner.Host, "12:00 超时应按剩余军心裁决");
    }

    private static void TestCampaignBotFairVisionAndPersonas()
    {
        string[] westRoster = { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo" };
        string[] eastRoster = { "lv_bu", "zhang_liao", "xu_chu", "sima_yi", "diao_chan", "cao_cao" };

        PvpAiTier[] tiers = { PvpAiTier.Novice, PvpAiTier.Standard, PvpAiTier.Master };
        for (int t = 0; t < tiers.Length; t++)
        {
            var session = new PvpCampaignSession(baseDb, catalog, "pvp_bowang", westRoster, eastRoster, "camp_fire_chain", "camp_eight_mist", (uint)(500 + t));
            var westBot = new PvpCampaignBot(catalog, CampaignSide.West, tiers[t], (uint)(11 + t));
            var eastBot = new PvpCampaignBot(catalog, CampaignSide.East, tiers[t], (uint)(21 + t));

            for (int step = 0; step < 3000 && session.Phase != CampaignPhase.MatchResult; step++)
            {
                CampaignSnapshot ws = session.BuildSnapshot(CampaignSide.West, false, step);
                List<CampaignCommand> wCmds = westBot.Decide(ws);
                for (int i = 0; i < wCmds.Count; i++) session.Execute(wCmds[i]);

                CampaignSnapshot es = session.BuildSnapshot(CampaignSide.East, false, step);
                List<CampaignCommand> eCmds = eastBot.Decide(es);
                for (int i = 0; i < eCmds.Count; i++) session.Execute(eCmds[i]);

                session.Tick(0.3f);
            }
            Assert(session.Phase == CampaignPhase.MatchResult, tiers[t] + " AI 应能完整打完一局至终局");
            Assert(session.Result != null, tiers[t] + " 应产出有效 CampaignMatchResult");
        }

        // 毒士司马懿检测到斥候预警时必须立即触发先手暴起，并会派疑兵
        var masterBot = new PvpCampaignBot(catalog, CampaignSide.East, PvpAiTier.Master, 777u);
        var alertSnap = new CampaignSnapshot
        {
            Phase = CampaignPhase.Battle,
            Act = CampaignAct.Act2Standoff,
            MatchTimeSeconds = 60f,
            ViewerSide = CampaignSide.East,
            OwnFood = 200f,
            OwnStratagemCharge = 20f,
            OwnStratagemMaxCharge = 100f
        };
        alertSnap.OwnSquads.Add(new CampaignSquadDto
        {
            RuntimeId = 1,
            Side = CampaignSide.East,
            HeroId = "sima_yi",
            Class = SquadClass.Strategist,
            State = SquadState.AmbushHidden,
            AmbushSpotId = "amb_ne",
            Health = 700f,
            MaxHealth = 700f,
            Morale = 100f,
            ScoutAlertNearby = true
        });
        List<CampaignCommand> alertCmds = masterBot.Decide(alertSnap);
        Assert(alertCmds.Exists(c => c.Kind == CampaignCommandKind.ManualAmbushStrike && c.HeroId == "sima_yi"),
            "毒士 AI 见斥候预警必须立即主动暴起");
        Assert(alertCmds.Exists(c => c.Kind == CampaignCommandKind.DispatchAuxUnit && c.AuxUnitId == "aux_decoy"),
            "毒士 AI 应主动派出疑兵虚旗");
    }

    private static void TestCampaignControllerLoopbackAndLanReconnect()
    {
        var codec = new WebJsonCodec();
        string[] westRoster = { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo" };
        string[] eastRoster = { "lv_bu", "zhang_liao", "xu_chu", "sima_yi", "diao_chan", "cao_cao" };

        // 1. Loopback 握手、密筹同步、指令下达、防窥、战吼、断线 15s 重连与再战
        LoopbackPvpTransport.Pair pair = LoopbackPvpTransport.CreatePair();
        var host = new PvpCampaignMatchController(baseDb, catalog, codec, "pvp_chibi", westRoster, "camp_fire_chain", 808u);
        host.AttachHostTransport(pair.Host);
        pair.Host.StartHost(new PvpRoomInfo
        {
            RoomName = "赤壁沙盘",
            HostName = "主将西",
            MapId = "pvp_chibi",
            ProtocolVersion = catalog.ProtocolVersion,
            MapHash = catalog.MapHash
        });

        var client = new PvpCampaignClientSession(pair.Client, codec, catalog.ProtocolVersion, catalog.MapHash, "客军东", eastRoster, "camp_eight_mist");
        client.ConnectAndHandshake("loopback");
        for (int i = 0; i < 6; i++)
        {
            host.Update(0.05f);
            client.Update(0.05f);
        }
        Assert(host.HandshakeAccepted && client.HandshakeAccepted, "Loopback 握手应成功");
        Assert(client.ActiveMapId == "pvp_chibi", "客机应同步 MapId");
        Assert(client.LatestSnapshot != null && client.LatestSnapshot.Phase == CampaignPhase.OpeningPrep, "应进入 20s 密筹阶段");

        // 防窥断言：房主秘密修改西军粮草不应泄漏到客机快照
        host.Session.InternalState.WestFood = 654f;
        host.Session.InternalState.EastFood = 210f;
        host.SubmitHostCommand(new CampaignCommand { Side = CampaignSide.West, Kind = CampaignCommandKind.LockPrepReady });
        client.SendCommand(new CampaignCommand { Side = CampaignSide.East, Kind = CampaignCommandKind.LockPrepReady });
        for (int i = 0; i < 12; i++)
        {
            host.Update(0.05f);
            client.Update(0.05f);
        }
        Assert(host.Phase == CampaignPhase.Battle, "双方就绪应立即开战");
        Assert(client.LatestSnapshot != null && client.LatestSnapshot.OwnFood < 300f, "客机快照绝不得泄漏房主私密粮草");

        // 越权命令拦截
        client.SendCommand(new CampaignCommand { Side = CampaignSide.West, Kind = CampaignCommandKind.DeploySquad, HeroId = "guan_yu" });
        // ClientSession 强制覆写 Side = East，房主收到也无权操控西军
        host.Update(0.1f);
        client.Update(0.1f);
        Assert(host.Session.InternalState.Squads.Find(s => s.Side == CampaignSide.West && s.Profile.HeroId == "guan_yu").State == SquadState.InCamp,
            "客机严禁越权操控西军");
        string rej1 = client.ConsumeRejectReason();
        string rej2 = client.ConsumeRejectReason();
        Assert(!string.IsNullOrEmpty(rej1), "客机越权命令应收到拒单原因");
        Assert(string.IsNullOrEmpty(rej2), "ConsumeRejectReason 读取后应清空 LastRejectReason");

        // 战吼双向互通
        host.SendEmote(2, "西军");
        client.SendEmote(3);
        host.Update(0.05f);
        client.Update(0.05f);
        Assert(host.DrainEmotes().Count == 1 && client.DrainEmotes().Count == 1, "双方应收到战吼");

        // 断线 15s 挂起与超时锁死
        pair.Client.Disconnect();
        host.Update(1.0f);
        client.Update(1.0f);
        Assert(host.WaitingForReconnect && client.WaitingForReconnect, "断线应进入 15s 重连挂起");
        // 宽限期内重连成功
        Assert(client.TryReconnectOnce(), "宽限期内重连连接应成功");
        for (int i = 0; i < 5; i++) { host.Update(0.05f); client.Update(0.05f); }
        Assert(!host.WaitingForReconnect && client.HandshakeAccepted, "重连重握手后应恢复对局");

        // 模拟终局双方再战
        host.Session.InternalState.EastCampHealth = 0f;
        for (int i = 0; i < 5; i++) { host.Update(0.1f); client.Update(0.1f); }
        Assert(host.Phase == CampaignPhase.MatchResult && client.LatestSnapshot.HasResult, "终局应同步至客机");
        host.SubmitHostCommand(new CampaignCommand { Side = CampaignSide.West, Kind = CampaignCommandKind.RequestRematch });
        client.SendCommand(new CampaignCommand { Side = CampaignSide.East, Kind = CampaignCommandKind.RequestRematch });
        for (int i = 0; i < 6; i++) { host.Update(0.05f); client.Update(0.05f); }
        Assert(host.Phase == CampaignPhase.OpeningPrep, "双方再战应原地重置进入密筹");

        // 超时锁死拒绝再握手
        pair.Client.Disconnect();
        for (int i = 0; i < 17; i++) { host.Update(1.0f); client.Update(1.0f); }
        Assert(host.PeerDisconnectedPermanently && client.ConnectionLostPermanently, "超过 15s 应永久锁死");
        Assert(!client.TryReconnectOnce(), "超时锁死后客机不应再发起重连");

        // 2. 真实 LAN TCP 回环握手验证
        using (var lanHost = new LanPvpTransport(0, 0))
        using (var lanClient = new LanPvpTransport(0, 0))
        {
            var lanCtrl = new PvpCampaignMatchController(baseDb, catalog, codec, "pvp_dingjun", westRoster, "camp_forced_rally", 909u);
            lanCtrl.AttachHostTransport(lanHost);
            lanHost.StartHost(new PvpRoomInfo
            {
                RoomName = "定军LAN",
                HostName = "主将",
                MapId = "pvp_dingjun",
                ProtocolVersion = catalog.ProtocolVersion,
                MapHash = catalog.MapHash
            });
            Assert(lanHost.BoundTcpPort > 0, "LAN TCP 应绑定有效端口");

            var lanCli = new PvpCampaignClientSession(lanClient, codec, catalog.ProtocolVersion, catalog.MapHash, "客军", eastRoster, "camp_fire_chain");
            lanCli.ConnectAndHandshake("127.0.0.1:" + lanHost.BoundTcpPort);
            for (int i = 0; i < 40 && !(lanCtrl.HandshakeAccepted && lanCli.HandshakeAccepted); i++)
            {
                Thread.Sleep(25);
                lanCtrl.Update(0.03f);
                lanCli.Update(0.03f);
            }
            Assert(lanCtrl.HandshakeAccepted && lanCli.HandshakeAccepted, "LAN TCP 握手应成功");
            Assert(lanCli.ActiveMapId == "pvp_dingjun", "LAN 客机应同步 MapId");
        }
    }

    private static void TestCampaignRelayPairing()
    {
        var codec = new WebJsonCodec();
        string[] westRoster = { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo" };
        string[] eastRoster = { "lv_bu", "zhang_liao", "xu_chu", "sima_yi", "diao_chan", "cao_cao" };

        using (var hub = new LocalRelayHub(0))
        using (var hostRelay = new RelayPvpTransport("127.0.0.1:" + hub.BoundPort))
        using (var clientRelay = new RelayPvpTransport("127.0.0.1:" + hub.BoundPort))
        {
            var ctrl = new PvpCampaignMatchController(baseDb, catalog, codec, "pvp_bowang", westRoster, "camp_fire_chain", 303u);
            ctrl.AttachHostTransport(hostRelay);
            hostRelay.StartHost(new PvpRoomInfo
            {
                RoomName = "博望中继",
                HostName = "西军",
                MapId = "pvp_bowang",
                ProtocolVersion = catalog.ProtocolVersion,
                MapHash = catalog.MapHash
            });
            Assert(!string.IsNullOrEmpty(hostRelay.RoomCode) && hostRelay.RoomCode.Length == 6,
                "中继应分配 6 位房间码: " + hostRelay.LastError);

            var cli = new PvpCampaignClientSession(clientRelay, codec, catalog.ProtocolVersion, catalog.MapHash, "东军", eastRoster, "camp_eight_mist");
            cli.ConnectAndHandshake(hostRelay.RoomCode);
            for (int i = 0; i < 60 && !(ctrl.HandshakeAccepted && cli.HandshakeAccepted); i++)
            {
                Thread.Sleep(25);
                ctrl.Update(0.03f);
                cli.Update(0.03f);
            }
            Assert(ctrl.HandshakeAccepted && cli.HandshakeAccepted, "6 位房码中继配对握手应成功");
        }
    }

    private static void TestProgressionSixHeroMigrationAndRankCaps()
    {
        // 1. 旧档 10 将 + 旧军策平滑迁移为 6 将 + 新军策
        var legacy = new PvpProfileData
        {
            RankPoints = 190,
            Loadouts = new List<PvpLoadoutSlot>
            {
                new PvpLoadoutSlot
                {
                    Name = "旧十将阵",
                    HeroIds = new List<string> { "guan_yu", "zhang_fei", "zhao_yun", "huang_zhong", "zhuge_liang", "ma_chao", "liu_bei", "wei_yan", "fa_zheng", "hua_tuo" },
                    BossCardIds = new List<string> { "card_boss_lv_bu", "card_boss_sima_yi" },
                    StratagemId = "bowang_mist_array"
                }
            }
        };
        PvpProgressionEngine.EnsureCampaignLists(legacy, baseDb, catalog);
        Assert(legacy.Loadouts.Count == 3, "应补齐 3 套军阵槽");
        Assert(legacy.Loadouts[0].HeroIds.Count == 6, "旧 10 将应平滑截断为 6 将");
        Assert(legacy.Loadouts[0].HeroIds[0] == "guan_yu" && legacy.Loadouts[0].HeroIds[5] == "ma_chao", "应保留前 6 将顺序");
        Assert(legacy.Loadouts[0].StratagemId == "camp_eight_mist", "旧军策应平滑映射为新军策");

        // 2. 初阵 AI 封顶 200（中郎将），军功照常全额发放，MatchId 幂等
        var res1 = new CampaignMatchResult
        {
            MatchId = "m_novice_1",
            MapId = "pvp_bowang",
            Winner = PvpMatchWinner.Host,
            WestStats = new CampaignSideStats { RemainingMomentum = 800f, RemainingCampHealth = 1000f, DuelWins = 2, SupplyCutsCaused = 1, ConvoysRaided = 1 },
            EastStats = new CampaignSideStats { RemainingMomentum = 0f, RemainingCampHealth = 900f }
        };
        PvpMatchSettlement st1 = PvpProgressionEngine.SettleCampaignMatch(legacy, res1, true, false, PvpAiTier.Novice, "初阵·曹仁");
        Assert(st1 != null && legacy.RankPoints == 200 && st1.HitRankCap, "战胜初阵 AI 应封顶 200 分");
        Assert(st1.TotalMeritEarned > 0, "达到排位上限时主线军功仍应全额发放");
        Assert(PvpProgressionEngine.SettleCampaignMatch(legacy, res1, true, false, PvpAiTier.Novice, "初阵·曹仁") == null, "同 MatchId 必须幂等去重");

        var res2 = new CampaignMatchResult { MatchId = "m_novice_2", MapId = "pvp_bowang", Winner = PvpMatchWinner.Host, WestStats = new CampaignSideStats(), EastStats = new CampaignSideStats() };
        PvpMatchSettlement st2 = PvpProgressionEngine.SettleCampaignMatch(legacy, res2, true, false, PvpAiTier.Novice, "初阵·曹仁");
        Assert(st2.PointsDelta == 0 && st2.HitRankCap && st2.BaseMerit >= 30, "已达初阵上限后加分 0 但军功全额");

        // 3. 老练 AI 封顶 750（征虏将军）
        legacy.RankPoints = 740;
        var res3 = new CampaignMatchResult { MatchId = "m_std_1", MapId = "pvp_chibi", Winner = PvpMatchWinner.Host, WestStats = new CampaignSideStats(), EastStats = new CampaignSideStats() };
        PvpMatchSettlement st3 = PvpProgressionEngine.SettleCampaignMatch(legacy, res3, true, false, PvpAiTier.Standard, "老练·张郃");
        Assert(legacy.RankPoints == 750 && st3.HitRankCap && st3.BaseMerit == 45, "老练 AI 应封顶 750 分且军功全额");

        // 4. 毒士 AI 与联机无上限可突破 1500+（军师祭酒）
        legacy.RankPoints = 1490;
        var res4 = new CampaignMatchResult { MatchId = "m_master_1", MapId = "pvp_dingjun", Winner = PvpMatchWinner.Host, WestStats = new CampaignSideStats(), EastStats = new CampaignSideStats() };
        PvpMatchSettlement st4 = PvpProgressionEngine.SettleCampaignMatch(legacy, res4, true, false, PvpAiTier.Master, "毒士·司马懿");
        Assert(legacy.RankPoints >= 1520 && !st4.HitRankCap && st4.RankAfter.Title == "军师祭酒", "毒士 AI 应可突破 1500 晋升军师祭酒");
        Assert(legacy.TotalSupplyCuts == 1 && legacy.TotalConvoysRaided == 1 && legacy.TotalDuelWins == 2, "生涯累计指标应正确入账");
    }

    private static void TestSupplyDirectionalAndAmbushReorder()
    {
        string[] westRoster = { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo" };
        string[] eastRoster = { "lv_bu", "zhang_liao", "xu_chu", "sima_yi", "diao_chan", "cao_cao" };

        // 1. 方向粮道判定：双方同边正面交锋，背后连通均不断粮；绕后截断才断粮
        var s = new PvpCampaignSession(baseDb, catalog, "pvp_bowang", westRoster, eastRoster, "camp_fire_chain", "camp_eight_mist", 501u);
        s.ForceStartBattle();
        s.InternalState.Outposts["pass_center"].Owner = CampaignSide.East;
        s.InternalState.Outposts["pass_east_mid"].Owner = CampaignSide.East;
        s.InternalState.WestConnectedNodes.Add("pass_west_mid");
        s.InternalState.EastConnectedNodes.Add("pass_center");
        s.InternalState.EastConnectedNodes.Add("pass_east_mid");

        CampaignSquadRuntime wFront = s.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "guan_yu");
        CampaignSquadRuntime eFront = s.InternalState.Squads.Find(x => x.Side == CampaignSide.East && x.Profile.HeroId == "zhang_liao");
        wFront.State = SquadState.Engaged;
        wFront.CurrentNodeId = "";
        wFront.CurrentEdgeId = "e_wm_c";
        wFront.EdgeFromNodeId = "pass_west_mid";
        wFront.EdgeProgress = 0.45f;
        wFront.Position = s.InternalState.Graph.SampleEdgePosition(s.InternalState.Graph.GetEdge("e_wm_c"), 0.45f);

        eFront.State = SquadState.Engaged;
        eFront.CurrentNodeId = "";
        eFront.CurrentEdgeId = "e_wm_c";
        eFront.EdgeFromNodeId = "pass_center";
        eFront.EdgeProgress = 0.55f;
        eFront.Position = s.InternalState.Graph.SampleEdgePosition(s.InternalState.Graph.GetEdge("e_wm_c"), 0.55f);

        s.Tick(0.6f);
        Assert(!wFront.OutOfSupply, "正面接战且西后方 pass_west_mid 连通时，西军不得误判为断粮");
        Assert(!eFront.OutOfSupply, "正面接战且东后方 pass_center 连通时，东军不得误判为断粮");

        // 东军奇兵切入西军身后 (t=0.22 < 0.45) -> 西军断粮，东军仍不断粮
        CampaignSquadRuntime eBack = s.InternalState.Squads.Find(x => x.Side == CampaignSide.East && x.Profile.HeroId == "lv_bu");
        eBack.State = SquadState.Marching;
        eBack.CurrentNodeId = "";
        eBack.CurrentEdgeId = "e_wm_c";
        eBack.EdgeFromNodeId = "pass_west_mid";
        eBack.EdgeProgress = 0.22f;
        eBack.Position = s.InternalState.Graph.SampleEdgePosition(s.InternalState.Graph.GetEdge("e_wm_c"), 0.22f);
        s.Tick(0.6f);
        Assert(wFront.OutOfSupply, "敌军切入身后截断补给方向后，西军必须判定为断粮");
        Assert(!eFront.OutOfSupply, "东军后方仍畅通，不得断粮");

        // 2. 同边改令设伏（位于 EdgeT 后方，严禁瞬移）
        var sAmb = new PvpCampaignSession(baseDb, catalog, "pvp_bowang", westRoster, eastRoster, "camp_fire_chain", "camp_eight_mist", 502u);
        sAmb.ForceStartBattle();
        CampaignAmbushSpotDef ambNw = sAmb.InternalState.Graph.GetAmbushSpot("amb_nw"); // edge=e_w_n
        CampaignSquadRuntime q1 = sAmb.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "lv_meng");
        q1.State = SquadState.Marching;
        q1.CurrentNodeId = "";
        q1.CurrentEdgeId = "e_w_n";
        q1.EdgeFromNodeId = "camp_west";
        q1.EdgeProgress = Math.Min(0.88f, ambNw.EdgeT + 0.16f);
        q1.Position = sAmb.InternalState.Graph.SampleEdgePosition(sAmb.InternalState.Graph.GetEdge("e_w_n"), q1.EdgeProgress);
        float startT = q1.EdgeProgress;
        Assert(sAmb.Execute(new CampaignCommand
        {
            Side = CampaignSide.West,
            Kind = CampaignCommandKind.IssueSquadOrder,
            HeroId = "lv_meng",
            OrderKind = CampaignOrderKind.SetAmbush,
            TargetAmbushId = "amb_nw"
        }).Ok, "同边改令设伏应成功");
        sAmb.Tick(0.2f);
        Assert(q1.State == SquadState.Marching && q1.EdgeProgress < startT && q1.EdgeProgress > ambNw.EdgeT,
            "同边后撤设伏必须平滑反向移动而非瞬移 (startT=" + startT + ", cur=" + q1.EdgeProgress + ", spot=" + ambNw.EdgeT + ")");

        // 3. 跨边途中改令设伏（e_w_mid t=0.35 改令去 amb_nw，不应停死）
        CampaignSquadRuntime q2 = sAmb.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "zhao_yun");
        q2.State = SquadState.Marching;
        q2.CurrentNodeId = "";
        q2.CurrentEdgeId = "e_w_mid";
        q2.EdgeFromNodeId = "camp_west";
        q2.EdgeProgress = 0.35f;
        q2.Position = sAmb.InternalState.Graph.SampleEdgePosition(sAmb.InternalState.Graph.GetEdge("e_w_mid"), 0.35f);
        Assert(sAmb.Execute(new CampaignCommand
        {
            Side = CampaignSide.West,
            Kind = CampaignCommandKind.IssueSquadOrder,
            HeroId = "zhao_yun",
            OrderKind = CampaignOrderKind.SetAmbush,
            TargetAmbushId = "amb_nw"
        }).Ok, "跨边改令设伏应成功");
        for (int i = 0; i < 160 && q2.State != SquadState.AmbushPrep && q2.State != SquadState.AmbushHidden; i++)
            sAmb.Tick(0.1f);
        Assert(q2.State == SquadState.AmbushPrep || q2.State == SquadState.AmbushHidden,
            "跨边途中改令设伏应无缝折返并抵达伏点 (state=" + q2.State + ", edge=" + q2.CurrentEdgeId + ")");
    }

    private static void TestOutpostGarrisonMitigationInCombatAndQunDefense()
    {
        string[] westRoster = { "zhang_fei", "zhao_yun", "guan_yu", "zhuge_liang", "lv_meng", "hua_tuo" };
        string[] eastRoster = { "xu_chu", "zhang_liao", "lv_bu", "diao_chan", "jia_xu", "gao_shun" };

        // 1. 重盾（张飞）固守己方要隘时，进入 Engaged 交战仍享 -20% 固守减伤
        float dmgOpenVanguard = MeasureSingleHitDamage(westRoster, eastRoster, "zhang_fei", "xu_chu", false, 1, false);
        float dmgGarVanguard = MeasureSingleHitDamage(westRoster, eastRoster, "zhang_fei", "xu_chu", true, 1, false);
        Assert(dmgGarVanguard < dmgOpenVanguard * 0.82f,
            "重盾交战态固守己方要隘必须保留 -20% 减伤 (open=" + dmgOpenVanguard + ", gar=" + dmgGarVanguard + ")");

        // 2. 非重盾（赵云）固守己方 Lv1/Lv2 要隘享 -15% / -22% 减伤
        float dmgOpenCav = MeasureSingleHitDamage(westRoster, eastRoster, "zhao_yun", "xu_chu", false, 1, false);
        float dmgLv1Cav = MeasureSingleHitDamage(westRoster, eastRoster, "zhao_yun", "xu_chu", true, 1, false);
        float dmgLv2Cav = MeasureSingleHitDamage(westRoster, eastRoster, "zhao_yun", "xu_chu", true, 2, false);
        Assert(dmgLv1Cav < dmgOpenCav * 0.87f, "Lv1 要隘非重盾应享 -15% 减伤");
        Assert(dmgLv2Cav < dmgLv1Cav * 0.94f, "Lv2 要隘非重盾减伤应优于 Lv1 (-22%)");

        // 3. 群雄 2 孤军守方减伤 -10%
        float dmgQunSolo = MeasureSingleHitDamage(westRoster, eastRoster, "lv_bu", "zhang_fei", false, 1, true);
        float dmgQunGrouped = MeasureSingleHitDamage(westRoster, eastRoster, "lv_bu", "zhang_fei", false, 1, false, true);
        Assert(dmgQunSolo < dmgQunGrouped * 0.92f,
            "群雄 2 将孤军防守应触发减伤 -10% (solo=" + dmgQunSolo + ", grouped=" + dmgQunGrouped + ")");
    }

    private static float MeasureSingleHitDamage(
        string[] westRoster,
        string[] eastRoster,
        string defenderId,
        string attackerId,
        bool onOwnedOutpost,
        int outpostLevel,
        bool defenderIsEastQunSolo,
        bool defenderIsEastQunGrouped = false)
    {
        var s = new PvpCampaignSession(baseDb, catalog, "pvp_bowang", westRoster, eastRoster, "camp_fire_chain", "camp_eight_mist", 600u);
        s.ForceStartBattle();
        CampaignSide defSide = (defenderIsEastQunSolo || defenderIsEastQunGrouped) ? CampaignSide.East : CampaignSide.West;
        CampaignSide atkSide = PvpCampaignMapGraph.OppositeSide(defSide);

        CampaignSquadRuntime def = s.InternalState.Squads.Find(x => x.Side == defSide && x.Profile.HeroId == defenderId);
        CampaignSquadRuntime atk = s.InternalState.Squads.Find(x => x.Side == atkSide && x.Profile.HeroId == attackerId);
        Point2 pos = s.InternalState.Graph.GetNode("pass_center").Position;
        if (onOwnedOutpost)
        {
            s.InternalState.Outposts["pass_center"].Owner = defSide;
            s.InternalState.Outposts["pass_center"].Level = outpostLevel;
            def.CurrentNodeId = "pass_center";
        }
        else
        {
            s.InternalState.Outposts["pass_center"].Owner = CampaignSide.Neutral;
            def.CurrentNodeId = "";
            def.CurrentEdgeId = "e_wm_c";
            def.EdgeProgress = 0.5f;
        }
        def.State = SquadState.Engaged;
        def.Position = pos;
        def.AttackCooldown = 99f;
        def.SkillCooldown = 99f;
        def.Health = def.Profile.MaxHealth;

        atk.State = SquadState.Engaged;
        atk.Position = pos;
        atk.CurrentNodeId = onOwnedOutpost ? "pass_center" : "";
        atk.CurrentEdgeId = onOwnedOutpost ? "" : "e_wm_c";
        atk.EdgeProgress = onOwnedOutpost ? 0f : 0.5f;
        atk.AttackCooldown = 0f;
        atk.SkillCooldown = 99f;
        atk.ChargeReadyAt = 99f; // 关闭铁骑首击避免干扰对比

        if (defenderIsEastQunSolo || defenderIsEastQunGrouped)
        {
            CampaignSquadRuntime qunAlly = s.InternalState.Squads.Find(x => x.Side == CampaignSide.East && x.Profile.HeroId == "diao_chan");
            qunAlly.State = SquadState.Marching;
            qunAlly.AttackCooldown = 99f;
            qunAlly.SkillCooldown = 99f;
            // 孤军：放在 500px 外；非孤军：放在 100px 内（均不影响主攻手攻击）
            qunAlly.Position = defenderIsEastQunSolo ? new Point2(1500f, 700f) : new Point2(pos.X + 80f, pos.Y);
        }

        float before = def.Health;
        s.Tick(PvpCampaignSession.FixedStep * 2f);
        return before - def.Health;
    }

    private static void TestDecoyMaskingAndEmptyManualAmbushFilter()
    {
        CampaignRuntimeState s = MakeVisionTestState("pvp_bowang");
        var westVanguard = new CampaignSquadRuntime
        {
            RuntimeId = 1,
            Side = CampaignSide.West,
            Profile = PvpCampaignHeroCatalog.BuildProfile(baseDb.FindHero("zhang_fei")), // 非谋士，不能自动识破疑兵
            State = SquadState.Marching,
            Position = new Point2(700f, 500f),
            Health = 1000f,
            Morale = 100f
        };
        var eastDecoy = new CampaignAuxRuntime
        {
            RuntimeId = 2,
            Side = CampaignSide.East,
            Definition = catalog.FindAux("aux_decoy"),
            Position = new Point2(800f, 500f), // 100px 明视野内
            Health = 1f,
            Alive = true
        };
        s.Squads.Add(westVanguard);
        s.AuxUnits.Add(eastDecoy);

        CampaignSnapshot snap = PvpCampaignVision.BuildFilteredSnapshot(s, CampaignSide.West, false, 1);
        Assert(snap.VisibleAuxUnits.Count == 1, "明视野内疑兵应渲染为脱敏行军单位");
        CampaignAuxDto dto = snap.VisibleAuxUnits[0];
        Assert(!dto.IsDecoy && dto.UnitId != "aux_decoy" && dto.Kind != "decoy",
            "严禁向对手泄漏 aux_decoy / decoy 标识: " + dto.UnitId + "/" + dto.Kind);
        Assert(dto.Health >= 500f && dto.MaxHealth >= 500f, "严禁向对手泄漏疑兵 1HP 特征");

        // 敌方迷雾中 Amount <= 0 的空暴起事件必须过滤，不泄漏伏兵坐标
        var events = new List<CampaignEventDto>
        {
            new CampaignEventDto { Kind = "ambush_manual", Side = CampaignSide.East, Amount = 0f, Position = new Point2(1500f, 200f), Text = "周边无敌，已转明阵" },
            new CampaignEventDto { Kind = "ambush_manual", Side = CampaignSide.East, Amount = 60f, Position = new Point2(1500f, 200f), Text = "暴起突袭" }
        };
        List<CampaignEventDto> filtered = PvpCampaignVision.FilterEventsForViewer(events, s, CampaignSide.West, false);
        Assert(filtered.Count == 1 && filtered[0].Amount > 0f, "敌方迷雾空暴起事件必须过滤");
    }

    private static void TestLoadoutRefundMistDispelFireBogAndRematchCache()
    {
        var codec = new WebJsonCodec();
        string[] westInit = { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo" };
        string[] westNew = { "zhou_yu", "lu_xun", "sun_ce", "taishi_ci", "lv_meng", "lu_su" };
        string[] eastInit = { "lv_bu", "zhang_liao", "xu_chu", "sima_yi", "diao_chan", "cao_cao" };

        var ctrl = new PvpCampaignMatchController(baseDb, catalog, codec, "pvp_bowang", westInit, "camp_fire_chain", 701u);
        ctrl.SetClientLoadoutForLocal(eastInit, "camp_eight_mist");
        ctrl.StartLocalMatch();

        // 密筹期花粮派斥候，再换阵 -> 全额退粮并清除斥候与冷却
        Assert(ctrl.SubmitHostCommand(new CampaignCommand { Side = CampaignSide.West, Kind = CampaignCommandKind.DispatchAuxUnit, AuxUnitId = "aux_scout", TargetNodeId = "pass_center" }).Ok, "密筹期应可派斥候");
        Assert(ctrl.Session.InternalState.WestFood < catalog.Balance.InitialFood, "派斥候应扣粮草");
        Assert(ctrl.SubmitHostCommand(new CampaignCommand { Side = CampaignSide.West, Kind = CampaignCommandKind.SubmitLoadout, HeroIds = new List<string>(westNew), StratagemId = "camp_forced_rally" }).Ok, "密筹期换阵应成功");
        AssertNear(ctrl.Session.InternalState.WestFood, catalog.Balance.InitialFood, 0.1f, "密筹换阵应退还全部已扣粮草");
        Assert(ctrl.Session.InternalState.AuxUnits.Count == 0, "密筹换阵应撤回预派支援兵");

        // 终局双方再战应保留换阵后的 westNew 与 camp_forced_rally
        ctrl.Session.ForceStartBattle();
        ctrl.Session.InternalState.EastCampHealth = 0f;
        ctrl.Update(0.2f);
        ctrl.SubmitHostCommand(new CampaignCommand { Side = CampaignSide.West, Kind = CampaignCommandKind.RequestRematch });
        ctrl.SubmitBotOrClientCommand(new CampaignCommand { Side = CampaignSide.East, Kind = CampaignCommandKind.RequestRematch });
        Assert(ctrl.Session.InternalState.WestRoster[0] == "zhou_yu" && ctrl.Session.InternalState.WestStratagemId == "camp_forced_rally",
            "再战应保持密筹更新后的新军阵与新绝计");

        // 八阵迷雾驱散敌方疾行鼓舞与斩将扬威；火烧连营阻滞通行
        ctrl.Session.ForceStartBattle();
        CampaignSquadRuntime eHero = ctrl.Session.InternalState.Squads.Find(x => x.Side == CampaignSide.East && x.Profile.HeroId == "zhang_liao");
        eHero.State = SquadState.Marching;
        eHero.Position = new Point2(960f, 465f);
        eHero.RallyBuffUntil = ctrl.Session.InternalState.MatchTime + 8f;
        eHero.DuelBannerUntil = ctrl.Session.InternalState.MatchTime + 6f;
        ctrl.Session.InternalState.WestStratagemCharge = 100f;
        Assert(ctrl.Session.Execute(new CampaignCommand
        {
            Side = CampaignSide.West,
            Kind = CampaignCommandKind.CastStratagem,
            StratagemId = "camp_eight_mist",
            TargetPoint = eHero.Position
        }).Ok, "施放八阵迷雾应成功");
        Assert(eHero.RallyBuffUntil == 0f && eHero.DuelBannerUntil == 0f, "八阵迷雾必须驱散敌方疾行鼓舞与斩将扬威");

        // 火烧连营阻滞敌军移动速度
        CampaignSquadRuntime wMover = ctrl.Session.InternalState.Squads.Find(x => x.Side == CampaignSide.West && x.Profile.HeroId == "zhou_yu");
        wMover.State = SquadState.Marching;
        wMover.CurrentNodeId = "";
        wMover.CurrentEdgeId = "e_wm_c";
        wMover.EdgeFromNodeId = "pass_west_mid";
        wMover.EdgeProgress = 0.5f;
        wMover.PlannedNodePath = new List<string> { "pass_west_mid", "pass_center" };
        wMover.Position = ctrl.Session.InternalState.Graph.SampleEdgePosition(ctrl.Session.InternalState.Graph.GetEdge("e_wm_c"), 0.5f);
        ctrl.Session.InternalState.EastStratagemCharge = 100f;
        ctrl.Session.Execute(new CampaignCommand
        {
            Side = CampaignSide.East,
            Kind = CampaignCommandKind.CastStratagem,
            StratagemId = "camp_fire_chain",
            TargetPoint = wMover.Position
        });
        float progBefore = wMover.EdgeProgress;
        ctrl.Session.Tick(1.0f);
        float normalDelta = wMover.Profile.MoveSpeed / 400f;
        float actualDelta = wMover.EdgeProgress - progBefore;
        Assert(actualDelta < normalDelta * 0.40f, "火烧连营火带必须显著阻滞通行 (actual=" + actualDelta + ", normal=" + normalDelta + ")");
    }
}

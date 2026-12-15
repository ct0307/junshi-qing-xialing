using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class RogueliteDomainTests
{
    private static int passed;
    private static int failed;

    private static int Main(string[] args)
    {
        bool simulate = false;
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "--simulate") simulate = true;

        GameDatabase db = LoadDatabase();
        Run("目录校验与 28 张军策完整加载", delegate { TestCatalogValidation(db); });
        Run("确定性 Seed 同局一致且防死卡过滤", delegate { TestDeterminismAndFiltering(db); });
        Run("TacticDraft 停表冻结竞速与禁止操作", delegate { TestTacticDraftFreezeAndGuards(db); });
        Run("免费重策去重、激励重策与全策尽收配额", delegate { TestRerollAndTakeAll(db); });
        Run("流派一：军令永动 5 张卡全效（含连破充能与天命返还）", delegate { TestStratagemArchetype(db); });
        Run("流派二：阵营合击 7 张卡全效（含天下归心重置普攻）", delegate { TestFactionArchetype(db); });
        Run("流派三：割草清屏 7 张卡全效（含毒瘴/必报联动与防递归爆裂）", delegate { TestAoeArchetype(db); });
        Run("流派四：单点斩将 5 张卡全效（含 Boss 步进军饷与无双剑气）", delegate { TestSingleTargetArchetype(db); });
        Run("流派五：滚雪球铁壁 4 张卡全效（含零漏兵回防与国士无双满阶回退）", delegate { TestSnowballArchetype(db); });
        Run("安全上限封顶校验（攻速/合击冷却/折扣/破甲）", delegate { TestModifierCaps(db); });
        Run("只读快照防篡改与早切波次精准零漏兵判定", delegate { TestSnapshotImmutabilityAndPerWaveCleanHeal(db); });

        if (simulate)
        {
            Run("五关推荐阵容与四大纯阵营国家队 1x 自动选策全胜模拟", delegate { TestFiveLevelSimulation(db); });
        }

        Console.WriteLine("Roguelite领域测试：通过 " + passed + "，失败 " + failed);
        return failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action body)
    {
        try
        {
            body();
            passed++;
            Console.WriteLine("通过：" + name);
        }
        catch (Exception ex)
        {
            failed++;
            Console.WriteLine("失败：" + name + " -> " + ex.Message);
        }
    }

    private static void Assert(bool cond, string msg)
    {
        if (!cond) throw new Exception(msg);
    }

    private static GameDatabase LoadDatabase()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../Assets/Resources/Game/database-roguelite.json");
        if (!File.Exists(path))
            path = Path.Combine(Directory.GetCurrentDirectory(), "UnityGame/Assets/Resources/Game/database-roguelite.json");
        Assert(File.Exists(path), "未找到 database-roguelite.json：" + path);
        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        return serializer.Deserialize<GameDatabase>(File.ReadAllText(path));
    }

    private static LevelDefinition CreateSandboxLevel(GameDatabase db, List<WaveDefinition> waves, int castleHealth = 20, bool enableDraft = true)
    {
        var level = new LevelDefinition
        {
            Id = "sandbox_roguelite",
            Name = "沙盘演武",
            CombatRuleVersion = "roguelite-a-20261214-v1",
            InitialGold = 600,
            IncomePerSecond = 0f,
            CastleMaxHealth = castleHealth,
            FreePrepDeployment = true,
            Stratagem = new StratagemDefinition
            {
                Enabled = true,
                Id = "arrow_volley",
                Name = "万箭齐发",
                MaxCharge = 100,
                ChargePerFodder = 10,
                ChargePerShield = 15,
                ChargePerElite = 20,
                ChargeBossTenPercent = 10,
                FinalWaveChargeMultiplier = 1f,
                AutoDelaySeconds = 3f,
                AimSlowScale = 0.3f,
                Radius = 220f,
                EliteCurrentHealthRatio = 0.50f,
                BossMaxHealthRatio = 0.08f,
                BossStunSeconds = 1.0f
            },
            FactionCombo = new FactionComboDefinition
            {
                Enabled = true,
                ProximityDistance = 260f,
                TwoHeroCooldown = 6f,
                FourHeroCooldown = 4f,
                TwoHeroScale = 1f,
                FourHeroScale = 1.5f
            },
            TacticDraft = new TacticDraftConfig
            {
                Enabled = enableDraft,
                TriggerWaves = new List<int>(new[] { 1 }),
                FreeRerollsPerBattle = 1,
                MaxRewardRerollsPerDraft = 1,
                MaxRewardTakeAllPerBattle = 1
            },
            Routes = new List<RouteDefinition>
            {
                new RouteDefinition
                {
                    Id = "r1",
                    Points = new List<Point2> { new Point2(100, 500), new Point2(500, 500), new Point2(900, 500) }
                }
            },
            Slots = new List<SlotDefinition>
            {
                new SlotDefinition { Id = 1, Position = new Point2(350, 420), TerrainTag = "vantage" },
                new SlotDefinition { Id = 2, Position = new Point2(480, 420), TerrainTag = "vantage" },
                new SlotDefinition { Id = 3, Position = new Point2(610, 420), TerrainTag = "flank" },
                new SlotDefinition { Id = 4, Position = new Point2(840, 420), TerrainTag = "lone" },
                new SlotDefinition { Id = 5, Position = new Point2(150, 620), TerrainTag = "lone" }
            },
            Waves = waves
        };
        return level;
    }

    private static void TestCatalogValidation(GameDatabase db)
    {
        List<string> errors = CatalogValidator.Validate(db);
        Assert(errors.Count == 0, "目录校验失败：" + string.Join("; ", errors.ToArray()));
        Assert(db.Heroes.Count == 44, "应为 44 名武将");
        Assert(db.TacticCards.Count == 28, "应为 28 张军策卡");
    }

    private static void TestDeterminismAndFiltering(GameDatabase db)
    {
        // 全蜀阵容，且无「群体清场」定位（选 4 名非群体清场蜀将）
        var shuNonAoe = new List<HeroDefinition>();
        foreach (HeroDefinition h in db.Heroes)
            if (h.Faction == "shu" && h.Role != "群体清场" && shuNonAoe.Count < 4) shuNonAoe.Add(h);
        Assert(shuNonAoe.Count >= 3, "蜀非清场将不足");

        var e1 = new TacticDraftEngine(123456u);
        var e2 = new TacticDraftEngine(123456u);
        var e3 = new TacticDraftEngine(654321u);
        var picked = new Dictionary<string, int>();

        for (int round = 1; round <= 3; round++)
        {
            List<TacticCardDefinition> o1 = e1.RollOptions(db.TacticCards, shuNonAoe, picked, round, null);
            List<TacticCardDefinition> o2 = e2.RollOptions(db.TacticCards, shuNonAoe, picked, round, null);
            Assert(o1.Count == 3 && o2.Count == 3, "每轮应提供 3 张候选");
            for (int i = 0; i < 3; i++)
                Assert(o1[i].Id == o2[i].Id, "同 Seed 抽卡结果不一致");
            if (round == 3)
            {
                bool hasEpic = o1.Exists(x => x.Rarity == "epic");
                bool hasRare = o1.Exists(x => x.Rarity == "rare");
                Assert(hasEpic && hasRare, "第 3 轮应保底 >=1 奇谋与 >=1 良策");
            }
        }

        // 严格防死卡校验：100 次抽卡绝不出现魏/吴/群阵营卡与群体清场卡
        for (int t = 0; t < 100; t++)
        {
            List<TacticCardDefinition> opts = e3.RollOptions(db.TacticCards, shuNonAoe, picked, (t % 3) + 1, null);
            var ids = new HashSet<string>();
            foreach (TacticCardDefinition c in opts)
            {
                Assert(ids.Add(c.Id), "单轮出现重复卡");
                Assert(c.Id != "tactic_wei_tiger" && c.Id != "tactic_wu_inferno" && c.Id != "tactic_qun_warlord", "全蜀阵容不应抽到异阵营卡：" + c.Id);
                Assert(c.Id != "tactic_aoe_mastery", "无群体清场武将不应抽到破阵强攻");
            }
        }
    }

    private static void TestTacticDraftFreezeAndGuards(GameDatabase db)
    {
        var waves = new List<WaveDefinition>
        {
            new WaveDefinition
            {
                Name = "第一波",
                StartDelay = 0f,
                Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 1, Interval = 0.2f, Delay = 0f, HealthScale = 0.2f, SpeedScale = 1f } }
            },
            new WaveDefinition
            {
                Name = "第二波",
                StartDelay = 1f,
                Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 2, Interval = 0.5f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f } }
            }
        };
        LevelDefinition lv = CreateSandboxLevel(db, waves);
        var session = new BattleSession(db, lv, new[] { "guan_yu", "zhao_yun", "liu_bei" }, true, 777u);
        Assert(session.TryRecruit("guan_yu", 1) == null, "招募关羽失败");
        session.Start();

        for (int i = 0; i < 600 && session.State == BattleState.Running; i++) session.Tick(0.1f);
        Assert(session.State == BattleState.TacticDraft, "第 1 波结束应进入 TacticDraft，实际：" + session.State);
        Assert(session.PendingTacticDraft != null && session.PendingTacticDraft.Options.Count == 3, "应生成 3 张候选军策");

        double elapsedBefore = session.ElapsedSeconds;
        float timeBefore = session.Time;
        float marchBefore = session.MarchTime;
        session.Tick(10.0f);
        Assert(Math.Abs(session.ElapsedSeconds - elapsedBefore) < 0.0001, "TacticDraft 期间 ElapsedSeconds 必须绝对冻结");
        Assert(Math.Abs(session.Time - timeBefore) < 0.0001f, "TacticDraft 期间 Time 必须冻结");
        Assert(Math.Abs(session.MarchTime - marchBefore) < 0.0001f, "TacticDraft 期间 MarchTime 必须冻结");
        Assert(session.TryRecruit("zhao_yun", 2) != null, "TacticDraft 期间禁止招募");
        Assert(session.TryUpgrade(1) != null, "TacticDraft 期间禁止升阶");
        Assert(session.TryArmStratagem() != null, "TacticDraft 期间禁止下令");

        string chosenId = session.PendingTacticDraft.Options[0].Id;
        Assert(session.TryPickTactic(chosenId) == null, "正常选策应成功");
        Assert(session.State == BattleState.Running, "选策后应恢复 Running");
        Assert(session.PickedTactics.Count == 1 && session.PickedTactics[0].CardId == chosenId, "已选列表应记录所选军策");
    }

    private static void TestRerollAndTakeAll(GameDatabase db)
    {
        var waves = new List<WaveDefinition>
        {
            new WaveDefinition
            {
                Name = "第一波",
                StartDelay = 0f,
                Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 1, Interval = 0.2f, Delay = 0f, HealthScale = 0.1f, SpeedScale = 1f } }
            },
            new WaveDefinition
            {
                Name = "第二波",
                StartDelay = 1f,
                Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 1, Interval = 0.2f, Delay = 0f, HealthScale = 0.1f, SpeedScale = 1f } }
            },
            new WaveDefinition
            {
                Name = "第三波",
                StartDelay = 1f,
                Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 1, Interval = 0.2f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f } }
            }
        };
        LevelDefinition lv = CreateSandboxLevel(db, waves);
        lv.TacticDraft.TriggerWaves = new List<int>(new[] { 1, 2 });
        var session = new BattleSession(db, lv, new[] { "guan_yu", "zhao_yun", "zhang_fei", "zhou_yu" }, true, 999u);
        Assert(session.TryRecruit("guan_yu", 1) == null, "招募失败");
        session.Start();

        for (int i = 0; i < 600 && session.State == BattleState.Running; i++) session.Tick(0.1f);
        Assert(session.State == BattleState.TacticDraft, "未触发第 1 次选策");

        var firstRoundIds = new HashSet<string>();
        foreach (TacticCardDefinition c in session.PendingTacticDraft.Options) firstRoundIds.Add(c.Id);

        // 免费重策去重
        Assert(session.TryFreeRerollTactics() == null, "免费重策应成功");
        Assert(session.FreeRerollsRemaining == 0, "免费重策次数应归零");
        Assert(session.TryFreeRerollTactics() != null, "耗尽后再次免费重策应拒绝");
        foreach (TacticCardDefinition c in session.PendingTacticDraft.Options)
            Assert(!firstRoundIds.Contains(c.Id), "重策后不应包含原 3 张卡：" + c.Id);

        // 激励重策（每轮 1 次）
        Assert(session.TryRewardRerollTactics() == null, "激励重策应成功");
        Assert(session.TryRewardRerollTactics() != null, "单轮激励重策超过 1 次应拒绝");

        // 全策尽收（每局 1 次，直接拿走全部 3 张卡）
        Assert(session.TryRewardTakeAllTactics() == null, "全策尽收应成功");
        Assert(session.State == BattleState.Running, "全策尽收后应恢复 Running");
        Assert(session.PickedTactics.Count == 3, "全策尽收应直接获得 3 张卡");
        Assert(session.RewardTakeAllRemaining == 0, "全策尽收次数应归零");

        // 推进至第 2 次弹卡，验证全策尽收不可再用
        for (int i = 0; i < 600 && session.State == BattleState.Running; i++) session.Tick(0.1f);
        Assert(session.State == BattleState.TacticDraft, "应触发第 2 次选策");
        Assert(session.TryRewardTakeAllTactics() != null, "每局全策尽收限 1 次");
    }

    private static void TestStratagemArchetype(GameDatabase db)
    {
        var waves = new List<WaveDefinition>
        {
            new WaveDefinition
            {
                Name = "测试波",
                StartDelay = 0f,
                Groups = new List<SpawnGroup>
                {
                    new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 16, Interval = 0.02f, Delay = 0f, HealthScale = 0.1f, SpeedScale = 0.5f },
                    new SpawnGroup { EnemyId = "elite", RouteId = "r1", Count = 1, Interval = 0.1f, Delay = 0.5f, HealthScale = 2f, SpeedScale = 0.3f },
                    new SpawnGroup { EnemyId = "boss_zhang_liao", RouteId = "r1", Count = 1, Interval = 0.1f, Delay = 0.5f, HealthScale = 1f, SpeedScale = 0.2f }
                }
            }
        };
        LevelDefinition lv = CreateSandboxLevel(db, waves, 20, false);
        var session = new BattleSession(db, lv, new[] { "lv_bu", "guan_yu" }, true, 111u);
        Assert(session.TryRecruit("lv_bu", 1) == null, "招募失败");

        float baseRadius = session.GetStratagemRadius();
        Assert(session.DebugGrantTactic("tactic_rapid_edict") == null, "① 授予失败");
        Assert(session.DebugGrantTactic("tactic_thunder_edict") == null, "② 授予失败");
        Assert(session.DebugGrantTactic("tactic_mountain_command") == null, "③ 授予失败");
        Assert(session.DebugGrantTactic("tactic_swift_burst") == null, "④ 授予失败");
        Assert(session.DebugGrantTactic("tactic_heaven_mandate") == null, "⑤ 授予失败");

        Assert(session.GetStratagemRadius() > baseRadius * 1.24f, "② 雷厉风行应放大军令半径 +25%");

        session.Start();
        // 推进 0.8s 让全部敌军落场，再拉满充能检验下令
        for (int i = 0; i < 40; i++) session.Tick(0.05f);
        // 击退 16 杂兵必然触发 15 连破充能且迅速蓄满
        bool castOk = false;
        for (int i = 0; i < 80; i++)
        {
            if (session.StratagemReady && session.Enemies.Exists(e => e.Definition.IsBoss))
            {
                EnemyUnit boss = session.Enemies.Find(e => e.Definition.IsBoss);
                float bossHpBefore = boss.Health;
                float speedBefore = session.Modifiers.GetAttackSpeedMultiplier(session.Heroes[0], session.Time);
                Assert(session.TryCastStratagem(boss.Position) == null, "释放军令失败");
                float bossLost = bossHpBefore - boss.Health;
                // 原 8% 最大生命 + ⑤ 12% 当前生命破甲伤
                Assert(bossLost > boss.MaxHealth * 0.14f, "⑤ 天命军令应对 Boss 追加 12% 当前生命伤，实际损血：" + bossLost);
                Assert(boss.StunUntil - session.Time >= 1.55f, "② 雷厉风行应延长 Boss 定身至 1.6s");
                Assert(session.StratagemCharge >= 35, "⑤ 天命军令应立即返还 35% 军令充能，实际：" + session.StratagemCharge);
                float speedAfter = session.Modifiers.GetAttackSpeedMultiplier(session.Heroes[0], session.Time);
                Assert(speedAfter >= speedBefore + 0.29f, "③ 令出如山应提供 6s +30% 攻速");
                castOk = true;
                break;
            }
            session.Tick(0.1f);
        }
        Assert(castOk, "未能在测试中触发军令验证");
    }

    private static void TestFactionArchetype(GameDatabase db)
    {
        var waves = new List<WaveDefinition>
        {
            new WaveDefinition
            {
                Name = "合击测试",
                StartDelay = 0f,
                Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "elite", RouteId = "r1", Count = 3, Interval = 0.2f, Delay = 0f, HealthScale = 5f, SpeedScale = 0.2f } }
            }
        };
        LevelDefinition lv = CreateSandboxLevel(db, waves, 20, false);
        lv.FactionCombo.ProximityDistance = 200f;
        var session = new BattleSession(db, lv, new[] { "guan_yu", "zhao_yun", "xu_huang", "zhou_yu", "lv_bu" }, true, 222u);
        // 1 号位 (350,420) 与 3 号位 (610,420) 距离 260 > 200；260 <= 200*1.25? 250，改为 220 基准距离测 ⑪ 义气相投！
        lv.FactionCombo.ProximityDistance = 220f;
        Assert(session.TryRecruit("guan_yu", 1) == null, "招募关羽失败");
        Assert(session.TryRecruit("zhao_yun", 3) == null, "招募赵云失败");
        Assert(session.GetFactionComboTier("shu") == 0, "未选义气相投前 260 距离不应连携");

        Assert(session.DebugGrantTactic("tactic_shu_unity") == null, "⑥ 授予失败");
        Assert(session.DebugGrantTactic("tactic_wei_tiger") == null, "⑦ 授予失败");
        Assert(session.DebugGrantTactic("tactic_wu_inferno") == null, "⑧ 授予失败");
        Assert(session.DebugGrantTactic("tactic_qun_warlord") == null, "⑨ 授予失败");
        Assert(session.DebugGrantTactic("tactic_chain_formation") == null, "⑩ 授予失败");
        Assert(session.DebugGrantTactic("tactic_sworn_distance") == null, "⑪ 授予失败");
        Assert(session.DebugGrantTactic("tactic_all_hearts") == null, "⑫ 授予失败");

        Assert(session.GetFactionComboTier("shu") >= 2, "⑪ 义气相投应将连携距离扩大至 275 并点亮 2 人合击");
        Assert(Math.Abs(session.Modifiers.GetFactionComboCooldownMultiplier() - 0.75f) < 0.001f, "⑩ 阵势连环应使合击冷却变为 0.75x");
        Assert(session.Modifiers.GetFactionComboDamageMultiplier("shu") > 1.34f, "⑥ 蜀汉齐心应提升蜀合击伤害");
        Assert(session.Modifiers.GetFactionComboDamageMultiplier("qun") > 1.39f, "⑨ 群雄割据应提升群合击伤害");
        Assert(session.Modifiers.FactionComboWeiRadiusAdd > 0.29f, "⑦ 魏武虎贲应提升魏合击宽度");
        Assert(session.Modifiers.BurnDurationAdd > 0.34f, "⑧ 江东烈焰应延长灼烧时长");

        session.Start();
        bool comboFired = false;
        for (int i = 0; i < 120; i++)
        {
            session.Tick(0.1f);
            List<BattleEvent> evts = session.DrainEvents();
            if (evts.Exists(e => e.Kind == "faction_combo"))
            {
                Assert(session.StratagemCharge >= 10, "⑫ 天下归心触发合击应充能 10 点军令");
                comboFired = true;
                break;
            }
        }
        Assert(comboFired, "未观测到阵营合击触发");
    }

    private static void TestAoeArchetype(GameDatabase db)
    {
        var waves = new List<WaveDefinition>
        {
            new WaveDefinition
            {
                Name = "清屏测试",
                StartDelay = 0f,
                Groups = new List<SpawnGroup>
                {
                    new SpawnGroup { EnemyId = "shield", RouteId = "r1", Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 0.15f, SpeedScale = 0.2f },
                    new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 12, Interval = 0.05f, Delay = 0.05f, HealthScale = 0.25f, SpeedScale = 0.2f }
                }
            }
        };
        LevelDefinition lv = CreateSandboxLevel(db, waves, 20, false);
        var session = new BattleSession(db, lv, new[] { "zhou_yu", "jia_xu", "fa_zheng" }, true, 333u);
        Assert(session.TryRecruit("zhou_yu", 1) == null, "招募失败");

        Assert(session.DebugGrantTactic("tactic_aoe_mastery") == null, "⑬ 授予失败");
        Assert(session.DebugGrantTactic("tactic_gale_tempo") == null, "⑭ 授予失败");
        Assert(session.DebugGrantTactic("tactic_far_sight") == null, "⑮ 授予失败");
        Assert(session.DebugGrantTactic("tactic_wind_fire") == null, "⑯ 授予失败");
        Assert(session.DebugGrantTactic("tactic_execute_weak") == null, "⑰ 授予失败");
        Assert(session.DebugGrantTactic("tactic_death_shatter") == null, "⑱ 授予失败");
        Assert(session.DebugGrantTactic("tactic_flame_chain") == null, "⑲ 授予失败");

        // 验证 ⑯ 联动 44 将毒瘴与必报印，⑰ 残血增伤
        var dummyPoison = new EnemyUnit { Definition = db.FindEnemy("infantry"), MaxHealth = 100f, Health = 30f, PoisonUntil = 10f };
        var dummyVendetta = new EnemyUnit { Definition = db.FindEnemy("infantry"), MaxHealth = 100f, Health = 90f, VendettaUntil = 10f };
        float multPoisonLow = session.Modifiers.GetDamageMultiplier(session.Heroes[0], dummyPoison, 0, 1f);
        float multVendetta = session.Modifiers.GetDamageMultiplier(session.Heroes[0], dummyVendetta, 0, 1f);
        Assert(multPoisonLow > 1.22f * 1.56f, "⑬+⑯+⑰ 应对中毒残血目标叠加生效，实际：" + multPoisonLow);
        Assert(multVendetta > 1.22f * 1.21f, "⑯ 应识别 44 将必报印增伤，实际：" + multVendetta);
        Assert(session.Modifiers.GetRangeMultiplier(session.Heroes[0]) > 1.13f, "⑮ 千里追魂应提升射程");
        Assert(session.Modifiers.GetAttackSpeedMultiplier(session.Heroes[0], 0f) > 1.14f, "⑭ 疾风骤雨应提升攻速");

        // 跑完波次确认 ⑱/⑲ 触发 tactic_nova 且不无限递归卡死
        session.Start();
        bool sawNova = false;
        for (int i = 0; i < 300 && session.State == BattleState.Running; i++)
        {
            session.Tick(0.1f);
            foreach (BattleEvent ev in session.DrainEvents())
                if (ev.Kind == "tactic_nova") sawNova = true;
        }
        Assert(sawNova, "⑱ 死战余威或 ⑲ 烈焰连营应触发 tactic_nova");
        Assert(session.State == BattleState.Victory, "清屏测试波应正常胜利");
    }

    private static void TestSingleTargetArchetype(GameDatabase db)
    {
        var waves = new List<WaveDefinition>
        {
            new WaveDefinition
            {
                Name = "斩将测试",
                StartDelay = 0f,
                Groups = new List<SpawnGroup>
                {
                    new SpawnGroup { EnemyId = "boss_zhang_liao", RouteId = "r1", Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 0.5f, SpeedScale = 0.1f }
                }
            }
        };
        LevelDefinition lv = CreateSandboxLevel(db, waves, 20, false);
        var session = new BattleSession(db, lv, new[] { "guan_yu", "huang_zhong" }, true, 444u);
        Assert(session.TryRecruit("guan_yu", 1) == null, "招募失败");
        Assert(session.TryUpgrade(1) == null && session.TryUpgrade(1) == null, "关羽升 3 阶失败");

        Assert(session.DebugGrantTactic("tactic_slayer_banner") == null, "⑳ 授予失败");
        Assert(session.DebugGrantTactic("tactic_pierce_arrow") == null, "㉑ 授予失败");
        Assert(session.DebugGrantTactic("tactic_capture_king") == null, "㉒ 授予失败");
        Assert(session.DebugGrantTactic("tactic_lone_apex") == null, "㉓ 授予失败");
        Assert(session.DebugGrantTactic("tactic_peerless_blade") == null, "㉔ 授予失败");

        Assert(session.Modifiers.GetArmorPierce() >= 0.39f, "㉑ 破甲重矢应提供 40% 破甲");
        var bossDummy = new EnemyUnit { Definition = db.FindEnemy("boss_zhang_liao"), MaxHealth = 1000f, Health = 1000f };
        float mult = session.Modifiers.GetDamageMultiplier(session.Heroes[0], bossDummy, 1, 0f);
        // ⑳ (+0.25) + ㉓ (+0.28) = 1.53 攻方；㉒ Boss (+0.30) = 1.30 受击 -> 1.989x
        Assert(mult > 1.95f, "⑳+㉒+㉓ 乘区聚合异常：" + mult);

        int goldBefore = session.Gold;
        session.Start();
        bool sawPierce = false;
        for (int i = 0; i < 400 && session.State == BattleState.Running; i++)
        {
            session.Tick(0.1f);
            foreach (BattleEvent ev in session.DrainEvents())
                if (ev.Kind == "tactic_pierce") sawPierce = true;
        }
        Assert(sawPierce, "㉔ 无双破军应在施放主动技能时触发 tactic_pierce");
        Assert(session.Gold > goldBefore + 100, "㉒ 擒贼擒王应在 Boss 掉血台阶发放军饷");
    }

    private static void TestSnowballArchetype(GameDatabase db)
    {
        var waves = new List<WaveDefinition>
        {
            new WaveDefinition
            {
                Name = "铁壁波1",
                StartDelay = 0f,
                Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 0.2f, SpeedScale = 0.5f } }
            },
            new WaveDefinition
            {
                Name = "铁壁波2",
                StartDelay = 1f,
                Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 0.2f, SpeedScale = 0.5f } }
            }
        };
        LevelDefinition lv = CreateSandboxLevel(db, waves, 20, false);
        var session = new BattleSession(db, lv, new[] { "guan_yu", "zhao_yun" }, true, 555u);
        Assert(session.TryRecruit("guan_yu", 1) == null && session.TryRecruit("zhao_yun", 2) == null, "招募失败");

        int upgradeBefore = session.GetUpgradeCost(1);
        int goldBefore = session.Gold;
        Assert(session.DebugGrantTactic("tactic_economy_plan") == null, "㉕ 授予失败");
        Assert(session.Gold == goldBefore + 80, "㉕ 开源节流应立即 +80 军饷");
        Assert(session.GetUpgradeCost(1) < upgradeBefore, "㉕ 开源节流应降低升阶费 15%");

        // ㉘ 国士无双：先令 2 名未满阶免费升 1 阶
        Assert(session.DebugGrantTactic("tactic_peerless_talent") == null, "㉘ 授予失败");
        Assert(session.Heroes[0].Level == 2 && session.Heroes[1].Level == 2, "㉘ 应免费令 2 名未满阶武将升至 2 阶");

        // 满阶后再测另一局验证 fallback（260 军饷 + 18% 全军伤）
        var sessionFull = new BattleSession(db, lv, new[] { "guan_yu" }, true, 556u);
        Assert(sessionFull.TryRecruit("guan_yu", 1) == null, "招募失败");
        Assert(sessionFull.TryUpgrade(1) == null && sessionFull.TryUpgrade(1) == null, "升满阶失败");
        int g0 = sessionFull.Gold;
        Assert(sessionFull.DebugGrantTactic("tactic_peerless_talent") == null, "满阶授予 ㉘ 失败");
        Assert(sessionFull.Gold == g0 + 260, "满阶 ㉘ 应回退发放 260 军饷");
        Assert(sessionFull.Modifiers.FallbackDamageAdd >= 0.179f, "满阶 ㉘ 应回退提供 +18% 全军伤");

        // ㉗ 临阵督战
        Assert(sessionFull.DebugGrantTactic("tactic_field_marshal") == null, "㉗ 授予失败");
        float marshalAdd = sessionFull.Modifiers.GetOffenseDamageAdd(sessionFull.Heroes[0], 10);
        Assert(marshalAdd >= 0.579f, "㉗ 临阵督战 10 名三阶应加满 +40%（叠加回退 18% = 58%）");

        // ㉖ 固若金汤：零漏兵波末额外回城防
        Assert(session.DebugGrantTactic("tactic_iron_fortress") == null, "㉖ 授予失败");
        Assert(session.Modifiers.CleanWaveCastleHeal == 1, "㉖ 应设置零漏兵回城防 1 点");
    }

    private static void TestModifierCaps(GameDatabase db)
    {
        var mods = new CombatModifiers();
        var picked = new List<PickedTacticEntry>
        {
            new PickedTacticEntry { CardId = "tactic_gale_tempo", Stacks = 10 },
            new PickedTacticEntry { CardId = "tactic_chain_formation", Stacks = 5 },
            new PickedTacticEntry { CardId = "tactic_economy_plan", Stacks = 5 },
            new PickedTacticEntry { CardId = "tactic_pierce_arrow", Stacks = 5 },
            new PickedTacticEntry { CardId = "tactic_heaven_mandate", Stacks = 3 }
        };
        mods.Rebuild(db.TacticCards, picked, 0f);
        Assert(mods.GetAttackSpeedMultiplier(null, 0f) <= CombatModifiers.MaxAttackSpeedMultiplier + 0.0001f, "攻速倍率未封顶");
        Assert(mods.GetFactionComboCooldownMultiplier() >= 1f - CombatModifiers.MaxFactionComboCooldownReduce - 0.0001f, "合击 CD 缩减未封顶");
        Assert(mods.GetUpgradeCostMultiplier() >= 1f - CombatModifiers.MaxUpgradeCostDiscount - 0.0001f, "升阶折扣未封顶");
        Assert(mods.GetArmorPierce() <= CombatModifiers.MaxArmorPierce + 0.0001f, "破甲穿透未封顶");
        Assert(mods.GetStratagemRefundRatio() <= CombatModifiers.MaxStratagemRefundRatio + 0.0001f, "军令返还未封顶");
    }

    private static void TestSnapshotImmutabilityAndPerWaveCleanHeal(GameDatabase db)
    {
        // 1. 只读快照防篡改：外部改写 PendingTacticDraft 不影响领域真实候选与配额
        var waves = new List<WaveDefinition>
        {
            new WaveDefinition { Name = "第1波", StartDelay = 0f, Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 0.1f, SpeedScale = 1f } } },
            new WaveDefinition { Name = "第2波", StartDelay = 1f, Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 0.1f, SpeedScale = 1f } } }
        };
        LevelDefinition lv = CreateSandboxLevel(db, waves, 20, true);
        var session = new BattleSession(db, lv, new[] { "guan_yu", "zhao_yun" }, true, 888u);
        Assert(session.TryRecruit("guan_yu", 1) == null, "招募失败");
        session.Start();
        for (int i = 0; i < 600 && session.State == BattleState.Running; i++) session.Tick(0.1f);
        Assert(session.State == BattleState.TacticDraft, "应进入 TacticDraft");

        TacticDraftState snap = session.PendingTacticDraft;
        string realFirstId = snap.Options[0].Id;
        snap.RewardRerollsRemaining = 99;
        snap.Options.Clear();
        Assert(session.PendingTacticDraft.RewardRerollsRemaining == 1, "篡改快照配额不应影响领域真实配额");
        Assert(session.PendingTacticDraft.Options.Count == 3 && session.PendingTacticDraft.Options[0].Id == realFirstId, "清空快照 Options 不应影响领域真实候选");

        // 2. earlyPacing 提前切波时，第 1 波残敌在倒计时期间漏兵不得触发「固若金汤」回防
        var leakWaves = new List<WaveDefinition>
        {
            new WaveDefinition { Name = "漏兵波1", StartDelay = 0f, Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 50f, SpeedScale = 3f } } },
            new WaveDefinition { Name = "清场波2", StartDelay = 5f, Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = "infantry", RouteId = "r1", Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 0.1f, SpeedScale = 0.5f } } }
        };
        LevelDefinition leakLv = CreateSandboxLevel(db, leakWaves, 20, false);
        leakLv.WavePacing = new WavePacingDefinition { Enabled = true, EarlyCountdownThreshold = 3, CountdownSeconds = 2f };
        var leakSession = new BattleSession(db, leakLv, new[] { "guan_yu" }, true, 889u);
        Assert(leakSession.DebugGrantTactic("tactic_iron_fortress") == null, "授予固若金汤失败");
        leakSession.Start();
        // 第 1 波不部署武将，放任残敌在 earlyPacing 后漏掉（扣 1 城防变成 19），绝不可回血回 20
        for (int i = 0; i < 200 && leakSession.LeakedCount == 0; i++) leakSession.Tick(0.1f);
        Assert(leakSession.LeakedCount == 1 && leakSession.CastleHealth == 19, "第 1 波残敌漏兵后城防应为 19 且不得误领零漏兵回血，实际=" + leakSession.CastleHealth);
        // 第 2 波再部署关羽清场零漏兵，城防应精准从 19 回至 20
        Assert(leakSession.TryRecruit("guan_yu", 1) == null, "补招关羽失败");
        for (int i = 0; i < 400 && leakSession.State == BattleState.Running; i++) leakSession.Tick(0.1f);
        Assert(leakSession.State == BattleState.Victory && leakSession.CastleHealth == 20, "第 2 波零漏兵应精准触发回城防至 20，实际=" + leakSession.CastleHealth);
    }

    private static void TestFiveLevelSimulation(GameDatabase db)
    {
        string[] factions = { "recommended", "shu", "wei", "wu", "qun" };
        int runs = 0;
        foreach (LevelDefinition lv in db.Levels)
        {
            for (int f = 0; f < factions.Length; f++)
            {
                List<string> roster = BuildRosterForLevel(db, lv, factions[f]);
                uint seed = (uint)(1000 + runs * 37);
                var session = new BattleSession(db, lv, roster, true, seed);
                var plan = session.SuggestPrepFormation(roster);
                for (int i = 0; i < plan.Count; i++) session.TryRecruit(plan[i].Key, plan[i].Value);
                session.Start();

                int guard = 0;
                while (session.State != BattleState.Victory && session.State != BattleState.Defeat && guard++ < 18000)
                {
                    if (session.State == BattleState.TacticDraft)
                    {
                        // 优先选更高品质卡（奇谋 > 良策 > 常策）
                        TacticCardDefinition best = session.PendingTacticDraft.Options[0];
                        for (int k = 1; k < session.PendingTacticDraft.Options.Count; k++)
                        {
                            TacticCardDefinition c = session.PendingTacticDraft.Options[k];
                            if (RarityRank(c.Rarity) > RarityRank(best.Rarity)) best = c;
                        }
                        Assert(session.TryPickTactic(best.Id) == null, "自动选策失败");
                        continue;
                    }
                    if (session.StratagemReady) session.TryCastStratagem(session.FindDensestEnemyPosition());
                    for (int h = 0; h < session.Heroes.Count; h++)
                    {
                        int slotId = session.Heroes[h].SlotId;
                        int cost = session.GetUpgradeCost(slotId);
                        if (cost > 0 && session.CanAffordTransaction(cost)) session.TryUpgrade(slotId);
                    }
                    session.Tick(0.1f);
                }
                Assert(session.State == BattleState.Victory, lv.Id + "/" + factions[f] + " 未获胜：" + session.State + " 城防=" + session.CastleHealth);
                Assert(session.TacticDraftTriggeredCount == 3, lv.Id + "/" + factions[f] + " 应精准触发 3 次选策，实际：" + session.TacticDraftTriggeredCount);
                Assert(session.PickedTactics.Count > 0, lv.Id + "/" + factions[f] + " 应有已选军策");
                runs++;
            }
        }
        Console.WriteLine("  模拟汇总：五关 × 5 套阵容共 " + runs + " 局全胜，每局稳定 3 次波间军策构筑");
    }

    private static int RarityRank(string r)
    {
        if (r == "epic") return 3;
        if (r == "rare") return 2;
        return 1;
    }

    private static List<string> BuildRosterForLevel(GameDatabase db, LevelDefinition lv, string mode)
    {
        if (mode == "recommended") return new List<string>(lv.RecommendedRoster);
        var list = new List<string>();
        foreach (HeroDefinition h in db.Heroes)
        {
            if (h.Faction == mode && !lv.BossHeroIds.Contains(h.Id) && list.Count < 10)
                list.Add(h.Id);
        }
        return list;
    }
}

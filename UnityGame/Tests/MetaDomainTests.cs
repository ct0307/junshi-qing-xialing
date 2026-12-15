using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class MetaDomainTests
{
    private static int passed;
    private static int failed;
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };

    public static int Main(string[] args)
    {
        bool simulate = false;
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "--simulate") simulate = true;

        GameDatabase db = LoadDatabase();
        Run("目录校验与 12 军略 / 20 成就完整加载", () => TestCatalog(db));
        Run("校验和确定性与存档双键热备容错模拟", () => TestChecksumAndBackup(db));
        Run("旧档 GameProgress 迁移与幂等性", () => TestLegacyMigration(db));
        Run("12 节点军略升级、满级拦截、余额不足与免费洗点守恒", () => TestDoctrineUpgradeAndReset(db));
        Run("净阵开关归零加成并隔离纯阵规则版本", () => TestPureModeAndRuleVersion(db));
        Run("CombatModifiers 合并局外军略与局内军策严格封顶", () => TestModifiersMergeAndCaps(db));
        Run("胜利/首通/完美/全Boss/败北保底军功结算与名将生涯统计", () => TestBattleSettlementAndCareer(db));
        Run("20 项军功簿成就评估、单领与一键全领去重", () => TestAchievementsAndClaimAll(db));
        Run("实战开局叠加初始军饷/城防上限/免费重策与回血封顶", () => TestSessionMetaStartup(db));

        if (simulate)
            Run("五关带满级军略与净阵全胜模拟", () => TestFiveLevelSimulation(db));

        Console.WriteLine("MetaB1领域测试：通过 " + passed + "，失败 " + failed);
        return failed == 0 ? 0 : 1;
    }

    private static GameDatabase LoadDatabase()
    {
        string path = Path.GetFullPath("UnityGame/Assets/Resources/Game/database-meta.json");
        if (!File.Exists(path)) path = Path.GetFullPath("../Assets/Resources/Game/database-meta.json");
        if (!File.Exists(path)) throw new FileNotFoundException("未找到 database-meta.json");
        return Json.Deserialize<GameDatabase>(File.ReadAllText(path));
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

    private static void Require(bool cond, string msg)
    {
        if (!cond) throw new InvalidOperationException(msg);
    }

    private static void TestCatalog(GameDatabase db)
    {
        List<string> errors = CatalogValidator.Validate(db);
        Require(errors.Count == 0, "目录校验失败：" + string.Join("; ", errors.ToArray()));
        Require(db.Heroes.Count == 44, "预期 44 将");
        Require(db.Levels.Count == 5, "预期 5 关");
        Require(db.TacticCards.Count == 28, "预期 28 军策");
        Require(db.Meta != null && db.Meta.Enabled, "Meta 配置未启用");
        Require(db.Meta.Doctrines.Count == 12, "预期 12 军略");
        Require(db.Meta.Achievements.Count == 20, "预期 20 成就");
        Require(db.Meta.LevelRewards.Count == 5, "预期 5 关奖励表");
    }

    private static void TestChecksumAndBackup(GameDatabase db)
    {
        MetaProfileData profile = MetaProgressionEngine.CreateDefaultProfile();
        profile.MeritBalance = 320;
        profile.TotalMeritEarned = 320;
        string payload = Json.Serialize(profile);
        uint c1 = MetaProgressionEngine.ComputeChecksum(payload);
        uint c2 = MetaProgressionEngine.ComputeChecksum(payload);
        Require(c1 == c2 && c1 != 0u, "校验和应确定性一致");
        uint tampered = MetaProgressionEngine.ComputeChecksum(payload.Replace("320", "999"));
        Require(tampered != c1, "篡改载荷后校验和必须变化");

        var env = new MetaSaveEnvelope { EnvelopeVersion = 1, Checksum = c1, PayloadJson = payload };
        string raw = Json.Serialize(env);
        MetaSaveEnvelope decoded = Json.Deserialize<MetaSaveEnvelope>(raw);
        Require(decoded != null && decoded.Checksum == MetaProgressionEngine.ComputeChecksum(decoded.PayloadJson), "信封往返校验失败");
        MetaProfileData restored = Json.Deserialize<MetaProfileData>(decoded.PayloadJson);
        Require(restored.MeritBalance == 320 && restored.SchemaVersion == MetaProfileData.CurrentSchemaVersion, "存档字段往返不一致");
    }

    private static void TestLegacyMigration(GameDatabase db)
    {
        MetaProfileData profile = MetaProgressionEngine.CreateDefaultProfile();
        int granted1 = MetaProgressionEngine.MigrateFromLegacy(profile, db,
            id => id == "huangjin" || id == "hulao",
            id => id == "huangjin" ? 30 : 22);
        Require(profile.LegacyMigrated, "迁移后应标记 LegacyMigrated");
        Require(granted1 == 140, "黄巾+虎牢首通补发应为 60+80=140，实际=" + granted1);
        Require(profile.MeritBalance == 140 && profile.TotalMeritEarned == 140, "军功余额同步错误");
        Require(profile.ClearedLevelIds.Count == 2 && profile.PerfectLevelIds.Count == 1 && profile.PerfectLevelIds[0] == "huangjin", "旧满城防通关未同步");

        int granted2 = MetaProgressionEngine.MigrateFromLegacy(profile, db, id => true, id => 30);
        Require(granted2 == 0 && profile.MeritBalance == 140, "重复迁移不应重复补发军功");
    }

    private static void TestDoctrineUpgradeAndReset(GameDatabase db)
    {
        MetaProfileData profile = MetaProgressionEngine.CreateDefaultProfile();
        profile.MeritBalance = 500;
        profile.TotalMeritEarned = 500;

        string err;
        // 锋刃淬火 5 级成本：30 + 50 + 80 + 120 + 170 = 450
        for (int lv = 1; lv <= 5; lv++)
        {
            Require(MetaProgressionEngine.TryUpgradeDoctrine(profile, db.Meta, "doc_off_damage", out err), "第 " + lv + " 级升级应成功：" + err);
            Require(MetaProgressionEngine.GetDoctrineLevel(profile, "doc_off_damage") == lv, "升级后等级不匹配");
        }
        Require(profile.MeritBalance == 50, "升满 5 级后余款应为 50，实际=" + profile.MeritBalance);
        Require(!MetaProgressionEngine.TryUpgradeDoctrine(profile, db.Meta, "doc_off_damage", out err), "满级后应拒绝继续升级");
        Require(!MetaProgressionEngine.TryUpgradeDoctrine(profile, db.Meta, "doc_str_reroll", out err), "余额不足 80 应拒绝升级");
        Require(MetaProgressionEngine.GetInvestedMerit(profile, db.Meta) == 450, "已投入军功统计错误");

        int refund = MetaProgressionEngine.ResetAllDoctrines(profile, db.Meta);
        Require(refund == 450, "一键重置应全额退还 450，实际=" + refund);
        Require(profile.MeritBalance == 500 && MetaProgressionEngine.GetTotalDoctrineLevel(profile, db.Meta) == 0, "洗点后守恒失败");
    }

    private static void TestPureModeAndRuleVersion(GameDatabase db)
    {
        MetaProfileData profile = MetaProgressionEngine.CreateDefaultProfile();
        profile.MeritBalance = 200;
        profile.TotalMeritEarned = 200;
        string err;
        Require(MetaProgressionEngine.TryUpgradeDoctrine(profile, db.Meta, "doc_off_damage", out err), "升级失败");
        Require(MetaProgressionEngine.TryUpgradeDoctrine(profile, db.Meta, "doc_eco_gold", out err), "升级失败");

        MetaBattleBonus enabledBonus = MetaProgressionEngine.BuildBattleBonus(profile, db.Meta);
        Require(enabledBonus.IsActive && enabledBonus.BonusInitialGold == 25 && Math.Abs(enabledBonus.GlobalDamageAdd - 0.03f) < 0.0001f, "启用态军略计算异常");

        profile.DoctrineEnabled = false;
        MetaBattleBonus pureBonus = MetaProgressionEngine.BuildBattleBonus(profile, db.Meta);
        Require(!pureBonus.IsActive && pureBonus.BonusInitialGold == 0 && pureBonus.GlobalDamageAdd == 0f, "净阵态应完全归零加成");

        LevelDefinition hj = db.FindLevel("huangjin");
        var metaSession = new BattleSession(db, hj, hj.RecommendedRoster, true, 123u, enabledBonus);
        var pureSession = new BattleSession(db, hj, hj.RecommendedRoster, true, 123u, pureBonus);
        Require(metaSession.RuleVersion == "meta-b1-20261215-v1-army", "军略态规则版本错误：" + metaSession.RuleVersion);
        Require(pureSession.RuleVersion == "meta-b1-20261215-pure-v1-army", "净阵态规则版本错误：" + pureSession.RuleVersion);
        Require(metaSession.RuleVersion != pureSession.RuleVersion, "军略与净阵必须分榜隔离");
    }

    private static void TestModifiersMergeAndCaps(GameDatabase db)
    {
        var extremeBonus = new MetaBattleBonus
        {
            IsActive = true,
            GlobalDamageAdd = 0.15f,
            ArmorPierceAdd = 0.80f,
            UpgradeCostDiscount = 0.35f,
            FactionComboCooldownReduce = 0.50f,
            GlobalFactionComboDamageAdd = 0.25f,
            StatusTargetDamageAdd = 0.16f
        };
        var picked = new List<PickedTacticEntry>
        {
            new PickedTacticEntry { CardId = "tactic_armor_sunder", Stacks = 2 },
            new PickedTacticEntry { CardId = "tactic_thrift", Stacks = 2 },
            new PickedTacticEntry { CardId = "tactic_united_front", Stacks = 2 },
            new PickedTacticEntry { CardId = "tactic_shu_unity", Stacks = 1 }
        };
        var mods = new CombatModifiers();
        mods.Rebuild(db.TacticCards, picked, 0f, extremeBonus);
        Require(mods.GetArmorPierce() <= CombatModifiers.MaxArmorPierce + 0.0001f, "破甲超出封顶");
        Require(mods.GetUpgradeCostMultiplier() >= 1f - CombatModifiers.MaxUpgradeCostDiscount - 0.0001f, "升阶折扣超出封顶");
        Require(mods.GetFactionComboCooldownMultiplier() >= 1f - CombatModifiers.MaxFactionComboCooldownReduce - 0.0001f, "合击冷却缩减超出封顶");
        Require(Math.Abs(mods.GetFactionComboDamageMultiplier("wei") - 1.25f) < 0.001f, "魏国合击全局增伤未生效");
        Require(Math.Abs(mods.GetFactionComboDamageMultiplier("shu") - 1.60f) < 0.001f, "蜀国合击应叠全局+阵营增伤");
    }

    private static void TestBattleSettlementAndCareer(GameDatabase db)
    {
        MetaProfileData profile = MetaProgressionEngine.CreateDefaultProfile();

        // 1. 败北第 5/10 波：应发保底军功
        var defeatInput = new BattleMetaInput
        {
            LevelId = "huangjin",
            Victory = false,
            CurrentWave = 5,
            TotalWaves = 10,
            CastleHealth = 0,
            EffectiveCastleMaxHealth = 30,
            LeakedCount = 12,
            DefeatedEnemies = 60,
            HighestBurstTier = 15,
            PickedTacticsCount = 1
        };
        defeatInput.DeployedHeroes.Add(new HeroBattleParticipation { HeroId = "guan_yu", Faction = "shu", ReachedTier3 = false });
        BattleMetaSummary defeatSum = MetaProgressionEngine.SettleBattle(profile, db, defeatInput);
        Require(!defeatSum.Victory && defeatSum.TotalMeritEarned >= 15, "败北应给至少 15 保底军功");
        Require(profile.ClearedLevelIds.Count == 0 && profile.TotalBattles == 1 && profile.TotalVictories == 0, "败北不应记通关");

        // 2. 黄巾首通 + 满城防零漏兵 + 全 Boss + 4 蜀将
        var winInput = new BattleMetaInput
        {
            LevelId = "huangjin",
            Victory = true,
            CurrentWave = 10,
            TotalWaves = 10,
            CastleHealth = 33,
            EffectiveCastleMaxHealth = 33,
            LeakedCount = 0,
            DefeatedEnemies = 160,
            ExpectedBossCount = 1,
            DefeatedBossCount = 1,
            BossBreachCount = 0,
            HighestBurstTier = 30,
            PickedTacticsCount = 3
        };
        string[] shu = { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang" };
        for (int i = 0; i < shu.Length; i++)
            winInput.DeployedHeroes.Add(new HeroBattleParticipation { HeroId = shu[i], Faction = "shu", ReachedTier3 = i < 2 });

        BattleMetaSummary winSum = MetaProgressionEngine.SettleBattle(profile, db, winInput);
        Require(winSum.IsFirstClear && winSum.IsPerfectClear && winSum.AllBossDefeated, "首通/完美/全Boss 判定异常");
        Require(winSum.TotalMeritEarned == 60 + 60 + 20 + 15, "黄巾首通全满军功应为 155，实际=" + winSum.TotalMeritEarned);
        Require(winSum.NewlyClaimableAchievements >= 4, "至少应新达成初登/黄巾/完美/蜀汉/30连破等成就");

        HeroCareerStat gy = MetaProgressionEngine.GetHeroStat(profile, "guan_yu");
        Require(gy != null && gy.DeployCount == 2 && gy.VictoryCount == 1 && gy.Tier3Count == 1, "关羽生涯战绩统计错误");

        // 3. 第二次通关黄巾：不再重复发首通奖
        BattleMetaSummary win2 = MetaProgressionEngine.SettleBattle(profile, db, winInput);
        Require(!win2.IsFirstClear && win2.FirstClearBonus == 0 && win2.TotalMeritEarned == 60 + 20 + 15, "二次通关不应重复发首通奖");
    }

    private static void TestAchievementsAndClaimAll(GameDatabase db)
    {
        MetaProfileData profile = MetaProgressionEngine.CreateDefaultProfile();
        var winInput = new BattleMetaInput
        {
            LevelId = "huangjin",
            Victory = true,
            CurrentWave = 10,
            TotalWaves = 10,
            CastleHealth = 30,
            EffectiveCastleMaxHealth = 30,
            LeakedCount = 0,
            DefeatedEnemies = 520,
            ExpectedBossCount = 1,
            DefeatedBossCount = 1,
            HighestBurstTier = 30,
            PickedTacticsCount = 9
        };
        winInput.DeployedHeroes.Add(new HeroBattleParticipation { HeroId = "guan_yu", Faction = "shu", ReachedTier3 = true });
        MetaProgressionEngine.SettleBattle(profile, db, winInput);

        int claimable = MetaProgressionEngine.CountClaimableAchievements(profile, db);
        int expectedMerit = MetaProgressionEngine.SumClaimableAchievementMerit(profile, db);
        Require(claimable >= 5 && expectedMerit > 0, "应有多项可领成就");

        int single = MetaProgressionEngine.TryClaimAchievement(profile, db, "ach_first_battle");
        Require(single == 40, "单领初登沙盘应得 40 军功");
        Require(MetaProgressionEngine.TryClaimAchievement(profile, db, "ach_first_battle") == 0, "重复领取同一成就必须返回 0");

        int beforeBal = profile.MeritBalance;
        int rest = MetaProgressionEngine.ClaimAllAchievements(profile, db);
        Require(rest == expectedMerit - 40 && profile.MeritBalance == beforeBal + rest, "一键领取全部剩余成就金额不符");
        Require(MetaProgressionEngine.CountClaimableAchievements(profile, db) == 0, "一键领取后不应残留可领成就");
    }

    private static void TestSessionMetaStartup(GameDatabase db)
    {
        MetaProfileData profile = MetaProgressionEngine.CreateDefaultProfile();
        profile.MeritBalance = 1000;
        profile.TotalMeritEarned = 1000;
        string err;
        Require(MetaProgressionEngine.TryUpgradeDoctrine(profile, db.Meta, "doc_eco_gold", out err), err);
        Require(MetaProgressionEngine.TryUpgradeDoctrine(profile, db.Meta, "doc_eco_castle", out err), err);
        Require(MetaProgressionEngine.TryUpgradeDoctrine(profile, db.Meta, "doc_str_reroll", out err), err);

        MetaBattleBonus bonus = MetaProgressionEngine.BuildBattleBonus(profile, db.Meta);
        LevelDefinition hj = db.FindLevel("huangjin");
        var session = new BattleSession(db, hj, hj.RecommendedRoster, true, 777u, bonus);
        Require(session.Gold == hj.InitialGold + 25, "初始军饷未叠加军略");
        Require(session.EffectiveCastleMaxHealth == hj.CastleMaxHealth + 3 && session.CastleHealth == hj.CastleMaxHealth + 3, "城防上限与初始城防未叠加军略");
        Require(session.FreeRerollsRemaining == hj.TacticDraft.FreeRerollsPerBattle + 1, "免费重策次数未叠加军略");
    }

    private static void TestFiveLevelSimulation(GameDatabase db)
    {
        MetaProfileData profile = MetaProgressionEngine.CreateDefaultProfile();
        profile.MeritBalance = 99999;
        profile.TotalMeritEarned = 99999;
        for (int i = 0; i < db.Meta.Doctrines.Count; i++)
        {
            MetaDoctrineDefinition d = db.Meta.Doctrines[i];
            for (int lv = 0; lv < d.MaxLevel; lv++)
            {
                string err;
                Require(MetaProgressionEngine.TryUpgradeDoctrine(profile, db.Meta, d.Id, out err), "满级模拟升点失败：" + err);
            }
        }
        MetaBattleBonus maxBonus = MetaProgressionEngine.BuildBattleBonus(profile, db.Meta);
        for (int i = 0; i < db.Levels.Count; i++)
        {
            LevelDefinition lv = db.Levels[i];
            var session = new BattleSession(db, lv, lv.RecommendedRoster, true, 1000u + (uint)i, maxBonus);
            foreach (KeyValuePair<string, int> pair in session.SuggestPrepFormation(lv.RecommendedRoster))
                Require(session.TryRecruit(pair.Key, pair.Value) == null, "模拟布阵失败：" + lv.Id);
            session.Start();
            int ticks = 0;
            while (session.State != BattleState.Victory && session.State != BattleState.Defeat && ticks < 40000)
            {
                if (session.State == BattleState.TacticDraft)
                {
                    TacticDraftState draft = session.PendingTacticDraft;
                    Require(draft != null && draft.Options.Count > 0, "军策草稿为空");
                    Require(session.TryPickTactic(draft.Options[0].Id) == null, "选卡失败");
                }
                if (session.StratagemReady)
                {
                    Point2 target = session.Enemies.Count > 0 ? session.Enemies[0].Position : lv.Routes[0].Points[1];
                    session.TryCastStratagem(target);
                }
                for (int h = 0; h < session.Heroes.Count; h++)
                {
                    if (session.Heroes[h].Level < BattleSession.MaxHeroLevel && session.CanAffordTransaction(session.GetUpgradeCost(session.Heroes[h].SlotId)))
                        session.TryUpgrade(session.Heroes[h].SlotId);
                }
                session.Tick(0.1f);
                ticks++;
            }
            Require(session.State == BattleState.Victory, "满级军略模拟未胜：" + lv.Id + " state=" + session.State);
            BattleMetaInput input = MetaProgressionEngine.BuildInputFromSession(session, lv);
            BattleMetaSummary sum = MetaProgressionEngine.SettleBattle(profile, db, input);
            Require(sum.Victory && sum.TotalMeritEarned > 0, "模拟结算军功异常：" + lv.Id);
        }
        Require(profile.ClearedLevelIds.Count == 5, "五关模拟后应记满 5 关通关");
    }
}

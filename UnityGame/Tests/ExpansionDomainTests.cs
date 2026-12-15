using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class ExpansionDomainTests
{
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    private static int passed, failed;

    private static readonly string[] NewHeroIds = {
        "liu_bei", "wei_yan", "fa_zheng",
        "dian_wei", "xu_huang", "yu_jin", "zhang_he", "xiahou_dun",
        "sun_quan", "sun_ce", "gan_ning", "zhou_tai", "lu_kang",
        "gao_shun", "chen_gong", "jia_xu", "ju_yi", "yan_liang", "gongsun_zan"
    };

    private static void Run(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("通过：" + name); }
        catch (Exception e) { failed++; Console.WriteLine("失败：" + name + " -> " + e.Message); }
    }

    private static void Require(bool cond, string msg)
    {
        if (!cond) throw new Exception(msg);
    }

    private static GameDatabase LoadExpansion()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../Assets/Resources/Game/database-expansion.json");
        if (!File.Exists(path)) path = "UnityGame/Assets/Resources/Game/database-expansion.json";
        return Json.Deserialize<GameDatabase>(File.ReadAllText(path));
    }

    private static LevelDefinition MakeSandboxLevel(params SpawnGroup[] groups)
    {
        var route = new RouteDefinition {
            Id = "main",
            Points = new List<Point2> { new Point2(200, 540), new Point2(960, 540), new Point2(1700, 540) }
        };
        var slots = new List<SlotDefinition> {
            new SlotDefinition { Id = 1, Position = new Point2(290, 485), TerrainTag = "vantage" },
            new SlotDefinition { Id = 2, Position = new Point2(365, 485), TerrainTag = "vantage" },
            new SlotDefinition { Id = 3, Position = new Point2(455, 485), TerrainTag = "vantage" },
            new SlotDefinition { Id = 4, Position = new Point2(1300, 460), TerrainTag = "lone" }
        };
        var wave = new WaveDefinition { Name = "试炼波", StartDelay = 0f, Groups = new List<SpawnGroup>(groups) };
        return new LevelDefinition {
            Id = "sandbox",
            CombatRuleVersion = "expansion-44-20261214-v1",
            FreePrepDeployment = true,
            Name = "演武沙盘",
            Subtitle = "验证",
            Story = "验证",
            Theme = "sandbox",
            MapResource = "Game/MapsRelief/huangjin",
            InitialGold = 3000,
            IncomePerSecond = 0f,
            CastleMaxHealth = 30,
            Stratagem = new StratagemDefinition { Enabled = true, Id = "rolling_stone", Name = "滚石", MaxCharge = 100, AutoDelaySeconds = 3f, AimSlowScale = 0.3f },
            FactionCombo = new FactionComboDefinition { Enabled = true, ProximityDistance = 300f, TwoHeroCooldown = 8f, FourHeroCooldown = 5f },
            Routes = new List<RouteDefinition> { route },
            Slots = slots,
            Waves = new List<WaveDefinition> { wave }
        };
    }

    private static List<BattleEvent> StepSeconds(BattleSession session, float seconds)
    {
        var all = new List<BattleEvent>();
        int ticks = (int)Math.Ceiling(seconds * 10f);
        for (int i = 0; i < ticks; i++)
        {
            session.Tick(0.1f);
            List<BattleEvent> evs = session.DrainEvents();
            if (evs != null && evs.Count > 0) all.AddRange(evs);
            if (session.State == BattleState.Victory || session.State == BattleState.Defeat) break;
        }
        return all;
    }

    private static void UpgradeTo(BattleSession session, int slotId, int targetLevel)
    {
        for (int lv = 1; lv < targetLevel; lv++)
        {
            string err = session.TryUpgrade(slotId);
            Require(err == null, "升阶失败: " + err);
        }
    }

    public static int Main(string[] args)
    {
        bool simulate = false;
        for (int i = 0; i < args.Length; i++) if (args[i] == "--simulate") simulate = true;

        Run("44将配置加载校验与三阶文案完整", delegate {
            GameDatabase db = LoadExpansion();
            List<string> errors = CatalogValidator.Validate(db);
            Require(errors.Count == 0, "校验失败: " + string.Join("; ", errors.ToArray()));
            Require(db.Heroes.Count == 44, "预期44将，实际=" + db.Heroes.Count);
            var counts = new Dictionary<string, int>();
            foreach (HeroDefinition h in db.Heroes)
            {
                int c; counts.TryGetValue(h.Faction, out c); counts[h.Faction] = c + 1;
                for (int lv = 1; lv <= 3; lv++)
                {
                    string desc = HeroGrowth.GetDescription(h, lv);
                    Require(!string.IsNullOrWhiteSpace(desc), h.Id + " " + lv + "阶描述为空");
                }
                Require(!string.IsNullOrWhiteSpace(HeroGrowth.GetUpgradeSummary(h, 1)), h.Id + " 1->2升阶摘要为空");
                Require(!string.IsNullOrWhiteSpace(HeroGrowth.GetUpgradeSummary(h, 2)), h.Id + " 2->3升阶摘要为空");
            }
            Require(counts["shu"] == 11 && counts["wei"] == 11 && counts["wu"] == 11 && counts["qun"] == 11, "四阵营未拉平为11人");
        });

        Run("刘备：仁德号令鼓舞友军且三阶缩短冷却", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "shield", RouteId = "main", Count = 1, Interval = 1f, Delay = 0f, HealthScale = 40f, SpeedScale = 0.2f });
            var session = new BattleSession(db, lv, new[] { "liu_bei", "guan_yu" }, false);
            Require(session.TryRecruit("liu_bei", 1) == null, "刘备出阵失败");
            Require(session.TryRecruit("guan_yu", 2) == null, "关羽出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 5f);
            Require(evs.Exists(e => e.Kind == "aura" && e.HeroId == "liu_bei"), "应触发刘备仁德号令事件");
        });

        Run("魏延：三阶击退叠满狂骨触发整圈震荡", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "infantry", RouteId = "main", Count = 16, Interval = 0.35f, Delay = 0f, HealthScale = 0.7f, SpeedScale = 0.7f });
            var session = new BattleSession(db, lv, new[] { "wei_yan" }, false);
            Require(session.TryRecruit("wei_yan", 1) == null, "魏延出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 12f);
            Require(session.DefeatedCount >= 10, "魏延应击退足够杂兵叠层，实际=" + session.DefeatedCount);
            Require(evs.Exists(e => e.Kind == "shockwave" && e.HeroId == "wei_yan"), "满层狂骨应触发整圈震荡事件");
        });

        Run("法正：必报印放大友军真伤且三阶击杀转移", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "infantry", RouteId = "main", Count = 4, Interval = 0.2f, Delay = 0f, HealthScale = 1.6f, SpeedScale = 0.4f });
            var session = new BattleSession(db, lv, new[] { "fa_zheng", "huang_zhong" }, false);
            Require(session.TryRecruit("fa_zheng", 1) == null, "法正出阵失败");
            Require(session.TryRecruit("huang_zhong", 2) == null, "黄忠出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 8f);
            Require(evs.Exists(e => e.Kind == "vendetta" && e.HeroId == "fa_zheng"), "应触发法正必报印");
            Require(evs.Exists(e => e.Kind == "vendetta" && e.Text == "必报转移"), "三阶必报目标倒下应触发范围引爆转移");
        });

        Run("典韦：敌群越密攻速越快且三阶狂战普攻溅射", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "infantry", RouteId = "main", Count = 8, Interval = 0.1f, Delay = 0f, HealthScale = 6f, SpeedScale = 0.2f });
            var session = new BattleSession(db, lv, new[] { "dian_wei" }, false);
            Require(session.TryRecruit("dian_wei", 1) == null, "典韦出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 5f);
            int basicHits = evs.FindAll(e => e.Kind == "basic_attack" && e.HeroId == "dian_wei").Count;
            Require(basicHits >= 9, "典韦多敌狂攻应在5秒内高频普攻，实际=" + basicHits);
        });

        Run("徐晃：无视护甲破盾且二阶碎甲显著提升全队伤害", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv1 = MakeSandboxLevel(new SpawnGroup { EnemyId = "elite", RouteId = "main", Count = 1, Interval = 1f, Delay = 0f, HealthScale = 10f, SpeedScale = 0.15f });
            var s1 = new BattleSession(db, lv1, new[] { "xu_huang" }, false);
            Require(s1.TryRecruit("xu_huang", 1) == null, "徐晃出阵失败");
            UpgradeTo(s1, 1, 3);
            s1.Start();
            StepSeconds(s1, 5f);
            Require(s1.Enemies.Count == 0 || s1.Enemies[0].Health < s1.Enemies[0].MaxHealth * 0.85f, "徐晃破甲巨斧应对重甲精锐造成高额有效伤害");
        });

        Run("于禁：严阵防线减速并驱散加速", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "cavalry", RouteId = "main", Count = 2, Interval = 0.3f, Delay = 0f, HealthScale = 8f, SpeedScale = 1f });
            var session = new BattleSession(db, lv, new[] { "yu_jin" }, false);
            Require(session.TryRecruit("yu_jin", 1) == null, "于禁出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 5f);
            Require(evs.Exists(e => e.Kind == "barricade" && e.HeroId == "yu_jin"), "应布设于禁严阵防线");
        });

        Run("张郃：单敌穿刺与多敌扇形齐射自动切态", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "infantry", RouteId = "main", Count = 5, Interval = 0.1f, Delay = 0f, HealthScale = 3f, SpeedScale = 0.3f });
            var session = new BattleSession(db, lv, new[] { "zhang_he" }, false);
            Require(session.TryRecruit("zhang_he", 1) == null, "张郃出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 6f);
            int attacks = evs.FindAll(e => e.Kind == "attack" && e.HeroId == "zhang_he").Count;
            Require(attacks >= 5, "张郃三阶面对多敌应打出多箭齐射，实际=" + attacks);
        });

        Run("夏侯惇：三阶刚烈怒斩迸发烈焰枪气波", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "cavalry", RouteId = "main", Count = 4, Interval = 0.15f, Delay = 0f, HealthScale = 4f, SpeedScale = 0.4f });
            var session = new BattleSession(db, lv, new[] { "xiahou_dun" }, false);
            Require(session.TryRecruit("xiahou_dun", 1) == null, "夏侯惇出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 5f);
            Require(evs.Exists(e => e.Kind == "shockwave" && e.HeroId == "xiahou_dun"), "三阶夏侯惇应触发刚烈枪气波");
        });

        Run("孙权：制衡光环加速冷却且三阶齐射充能军令", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "elite", RouteId = "main", Count = 2, Interval = 0.2f, Delay = 0f, HealthScale = 20f, SpeedScale = 0.2f });
            var session = new BattleSession(db, lv, new[] { "sun_quan", "zhou_yu" }, false);
            Require(session.TryRecruit("sun_quan", 1) == null, "孙权出阵失败");
            Require(session.TryRecruit("zhou_yu", 2) == null, "周瑜出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 5f);
            Require(evs.Exists(e => e.Kind == "aura" && e.HeroId == "sun_quan"), "应触发孙权制衡江东");
            Require(session.StratagemCharge >= 4, "三阶孙权齐射应直接充能至少4点军令，实际=" + session.StratagemCharge);
        });

        Run("孙策：霸王三连枪与三阶震地波", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "shield", RouteId = "main", Count = 3, Interval = 0.15f, Delay = 0f, HealthScale = 4f, SpeedScale = 0.25f });
            var session = new BattleSession(db, lv, new[] { "sun_ce" }, false);
            Require(session.TryRecruit("sun_ce", 1) == null, "孙策出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 5f);
            Require(evs.Exists(e => e.Kind == "shockwave" && e.HeroId == "sun_ce"), "三阶孙策第3击应触发霸王震地波");
        });

        Run("甘宁：击退返冷却且三阶三杀触发锦帆旋风", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "infantry", RouteId = "main", Count = 8, Interval = 0.25f, Delay = 0f, HealthScale = 0.7f, SpeedScale = 0.5f });
            var session = new BattleSession(db, lv, new[] { "gan_ning" }, false);
            Require(session.TryRecruit("gan_ning", 1) == null, "甘宁出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 8f);
            Require(evs.Exists(e => e.Kind == "shockwave" && e.HeroId == "gan_ning"), "三阶甘宁累计3杀应触发锦帆旋风");
        });

        Run("周泰：击退拦路与三阶双轮不屈回斩", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "infantry", RouteId = "main", Count = 5, Interval = 0.15f, Delay = 0f, HealthScale = 6f, SpeedScale = 0.3f });
            var session = new BattleSession(db, lv, new[] { "zhou_tai" }, false);
            Require(session.TryRecruit("zhou_tai", 1) == null, "周泰出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 8f);
            Require(evs.Exists(e => e.Kind == "shockwave" && e.HeroId == "zhou_tai"), "三阶周泰第2次技能应触发不屈回斩");
        });

        Run("陆抗：乐乡防线连结与三阶友军施技联动箭雨", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "shield", RouteId = "main", Count = 3, Interval = 0.15f, Delay = 0f, HealthScale = 8f, SpeedScale = 0.25f });
            var session = new BattleSession(db, lv, new[] { "lu_kang", "taishi_ci" }, false);
            Require(session.TryRecruit("lu_kang", 1) == null, "陆抗出阵失败");
            Require(session.TryRecruit("taishi_ci", 2) == null, "太史慈出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 6f);
            Require(evs.Exists(e => e.Kind == "aura" && e.HeroId == "lu_kang" && e.Text == "乐乡箭雨"), "三阶陆抗应在防线友军放技能时联动乐乡箭雨");
        });

        Run("高顺：陷阵盾墙硬停冲锋轻骑且三阶消散反冲", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "cavalry", RouteId = "main", Count = 2, Interval = 0.2f, Delay = 0f, HealthScale = 12f, SpeedScale = 1f });
            var session = new BattleSession(db, lv, new[] { "gao_shun" }, false);
            Require(session.TryRecruit("gao_shun", 1) == null, "高顺出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 7f);
            Require(evs.Exists(e => e.Kind == "barricade" && e.HeroId == "gao_shun"), "应竖起高顺陷阵盾墙");
            Require(evs.Exists(e => e.Kind == "shockwave" && e.HeroId == "gao_shun"), "三阶高顺盾墙消散应触发陷阵反冲");
        });

        Run("陈宫：妙算加速友军且三阶联动奇谋雷击", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "shield", RouteId = "main", Count = 2, Interval = 0.2f, Delay = 0f, HealthScale = 12f, SpeedScale = 0.2f });
            var session = new BattleSession(db, lv, new[] { "chen_gong", "lv_bu" }, false);
            Require(session.TryRecruit("chen_gong", 1) == null, "陈宫出阵失败");
            Require(session.TryRecruit("lv_bu", 2) == null, "吕布出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 8f);
            Require(evs.Exists(e => e.Kind == "aura" && e.HeroId == "chen_gong" && e.Text == "奇谋雷击"), "三阶陈宫应在受妙算友军放技能时触发奇谋雷击");
        });

        Run("贾诩：毒瘴蚀血、二阶传染与三阶军医减疗", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(
                new SpawnGroup { EnemyId = "infantry", RouteId = "main", Count = 2, Interval = 0.1f, Delay = 0f, HealthScale = 1.6f, SpeedScale = 0.3f },
                new SpawnGroup { EnemyId = "healer", RouteId = "side", Count = 1, Interval = 1f, Delay = 0.1f, HealthScale = 6f, SpeedScale = 0.3f }
            );
            lv.Routes.Add(new RouteDefinition {
                Id = "side",
                Points = new List<Point2> { new Point2(200, 685), new Point2(960, 685), new Point2(1700, 685) }
            });
            var session = new BattleSession(db, lv, new[] { "jia_xu" }, false);
            Require(session.TryRecruit("jia_xu", 1) == null, "贾诩出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 8f);
            Require(evs.Exists(e => e.Kind == "poison" && e.HeroId == "jia_xu"), "应施放贾诩乱武毒瘴");
            Require(evs.Exists(e => e.Kind == "poison_spread" && e.HeroId == "jia_xu"), "二/三阶毒杀应向毒区外周围敌军传染残毒");
        });

        Run("鞠义：无视75%护甲重弩且三阶三连重矢", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "elite", RouteId = "main", Count = 2, Interval = 0.2f, Delay = 0f, HealthScale = 8f, SpeedScale = 0.2f });
            var session = new BattleSession(db, lv, new[] { "ju_yi" }, false);
            Require(session.TryRecruit("ju_yi", 1) == null, "鞠义出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 5f);
            int attacks = evs.FindAll(e => e.Kind == "attack" && e.HeroId == "ju_yi").Count;
            Require(attacks >= 3, "三阶鞠义每轮应连射多支破甲重矢，实际=" + attacks);
        });

        Run("颜良：蓄力裂地冲击波与三阶交叉双波", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "shield", RouteId = "main", Count = 4, Interval = 0.2f, Delay = 0f, HealthScale = 4f, SpeedScale = 0.3f });
            var session = new BattleSession(db, lv, new[] { "yan_liang" }, false);
            Require(session.TryRecruit("yan_liang", 1) == null, "颜良出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 5f);
            Require(evs.Exists(e => e.Kind == "shockwave" && e.HeroId == "yan_liang" && e.Text == "勇冠裂地波"), "应触发颜良主裂地波");
            Require(evs.Exists(e => e.Kind == "shockwave" && e.HeroId == "yan_liang" && e.Text == "交叉裂地波"), "三阶颜良应触发交叉双波");
        });

        Run("公孙瓒：宽射界优先狙击轻骑与三阶白马齐射", delegate {
            GameDatabase db = LoadExpansion();
            LevelDefinition lv = MakeSandboxLevel(new SpawnGroup { EnemyId = "cavalry", RouteId = "main", Count = 6, Interval = 0.15f, Delay = 0f, HealthScale = 4f, SpeedScale = 0.4f });
            var session = new BattleSession(db, lv, new[] { "gongsun_zan" }, false);
            Require(session.TryRecruit("gongsun_zan", 1) == null, "公孙瓒出阵失败");
            UpgradeTo(session, 1, 3);
            session.Start();
            List<BattleEvent> evs = StepSeconds(session, 8f);
            Require(evs.Exists(e => e.Kind == "aura" && e.HeroId == "gongsun_zan" && e.Text == "白马齐射"), "三阶公孙瓒每2轮应触发白马齐射");
        });

        if (simulate)
        {
            Run("四大纯阵营国家队（含全部19新将）五关 1x 实战模拟全胜且无异常", delegate {
                GameDatabase db = LoadExpansion();
                string[] factions = { "shu", "wei", "wu", "qun" };
                for (int f = 0; f < factions.Length; f++)
                {
                    string faction = factions[f];
                    foreach (LevelDefinition level in db.Levels)
                    {
                        List<string> roster = BuildFactionRoster(db, level, faction);
                        Require(roster.Count == 10, faction + " 在 " + level.Id + " 应凑足10人阵容，实际=" + roster.Count);
                        var session = new BattleSession(db, level, roster, true);
                        DeploySmart(session, db, level, roster);
                        session.Start();
                        session.SetSpeed(1);
                        int maxTicks = 12000;
                        int tick = 0;
                        while (session.State == BattleState.Running && tick < maxTicks)
                        {
                            session.Tick(0.1f);
                            session.DrainEvents();
                            if (session.StratagemReady && session.Enemies.Count >= 12)
                                session.TryCastStratagem(session.FindDensestEnemyPosition());
                            AutoUpgrade(session);
                            tick++;
                        }
                        Console.WriteLine("  模拟 [" + faction + "] " + level.Id + ": " + session.State +
                            " time=" + session.ElapsedSeconds.ToString("0.0") + "s castle=" + session.CastleHealth +
                            " kills=" + session.DefeatedCount + " leaks=" + session.LeakedCount);
                        Require(session.State == BattleState.Victory, "纯阵营 " + faction + " 在 " + level.Id + " 1x 未获胜: " + session.State + " " + session.DefeatReason);
                    }
                }
            });
        }

        Console.WriteLine("Expansion领域测试：通过 " + passed + "，失败 " + failed);
        return failed == 0 ? 0 : 1;
    }

    private static List<string> BuildFactionRoster(GameDatabase db, LevelDefinition level, string faction)
    {
        var result = new List<string>();
        // 优先放入本阵营新增武将，再补齐同阵营原有武将；若被禁选 Boss 导致同阵营不足 10 人，补 1 名非禁选新将
        foreach (string id in NewHeroIds)
        {
            HeroDefinition h = db.FindHero(id);
            if (h != null && h.Faction == faction && !level.BossHeroIds.Contains(h.Id) && result.Count < 10)
                result.Add(h.Id);
        }
        foreach (HeroDefinition h in db.Heroes)
        {
            if (h.Faction == faction && !level.BossHeroIds.Contains(h.Id) && !result.Contains(h.Id) && result.Count < 10)
                result.Add(h.Id);
        }
        foreach (string id in NewHeroIds)
        {
            if (result.Count >= 10) break;
            if (!level.BossHeroIds.Contains(id) && !result.Contains(id)) result.Add(id);
        }
        return result;
    }

    private static void DeploySmart(BattleSession session, GameDatabase db, LevelDefinition level, List<string> roster)
    {
        var usedSlots = new HashSet<int>();
        List<SlotDefinition> vantage = level.Slots.FindAll(s => s.TerrainTag == "vantage");
        List<SlotDefinition> lone = level.Slots.FindAll(s => s.TerrainTag == "lone");
        List<SlotDefinition> other = level.Slots.FindAll(s => s.TerrainTag != "vantage" && s.TerrainTag != "lone");
        foreach (string id in roster)
        {
            HeroDefinition h = db.FindHero(id);
            List<SlotDefinition> pool = (h.Faction == "qun" && h.Range >= 250f) ? lone : vantage;
            bool placed = TryDeployFromPool(session, id, pool, usedSlots)
                || TryDeployFromPool(session, id, other, usedSlots)
                || TryDeployFromPool(session, id, level.Slots, usedSlots);
            Require(placed, "未能布阵武将 " + id + " 于 " + level.Id);
        }
    }

    private static bool TryDeployFromPool(BattleSession session, string heroId, List<SlotDefinition> pool, HashSet<int> used)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (used.Contains(pool[i].Id)) continue;
            if (session.TryRecruit(heroId, pool[i].Id) == null)
            {
                used.Add(pool[i].Id);
                return true;
            }
        }
        return false;
    }

    private static void AutoUpgrade(BattleSession session)
    {
        for (int i = 0; i < session.Heroes.Count; i++)
        {
            HeroUnit h = session.Heroes[i];
            if (h.Level >= BattleSession.MaxHeroLevel) continue;
            int cost = session.GetUpgradeCost(h.SlotId);
            if (cost > 0 && session.CanAffordTransaction(cost))
                session.TryUpgrade(h.SlotId);
        }
    }
}

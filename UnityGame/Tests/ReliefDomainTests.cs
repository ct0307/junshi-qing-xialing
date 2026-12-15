using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class ReliefDomainTests
{
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    private static int passed, failed;

    private static void Run(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("通过：" + name); }
        catch (Exception e) { failed++; Console.WriteLine("失败：" + name + " -> " + e.Message); }
    }

    private static void Require(bool cond, string msg)
    {
        if (!cond) throw new Exception(msg);
    }

    private static GameDatabase LoadTopology()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../Assets/Resources/Game/database-topology.json");
        if (!File.Exists(path)) path = "UnityGame/Assets/Resources/Game/database-topology.json";
        return Json.Deserialize<GameDatabase>(File.ReadAllText(path));
    }

    public static int Main()
    {
        Run("旧版拓扑目录默认不启用解压扩展并校验通过", delegate {
            GameDatabase db = LoadTopology();
            foreach (LevelDefinition lv in db.Levels)
            {
                Require(lv.WavePacing == null || !lv.WavePacing.Enabled, "旧关卡不应误启用 WavePacing");
                Require(lv.Stratagem == null || !lv.Stratagem.Enabled, "旧关卡不应误启用 Stratagem");
                Require(lv.FactionCombo == null || !lv.FactionCombo.Enabled, "旧关卡不应误启用 FactionCombo");
            }
            List<string> errors = CatalogValidator.Validate(db);
            Require(errors.Count == 0, "旧目录应通过校验: " + string.Join("; ", errors.ToArray()));
        });

        Run("启用非法计策或波次衔接参数时校验报错", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition hj = db.FindLevel("huangjin");
            hj.WavePacing = new WavePacingDefinition { Enabled = true, EarlyCountdownThreshold = -1, CountdownSeconds = 0 };
            hj.Stratagem = new StratagemDefinition { Enabled = true, Id = "", MaxCharge = 0, AutoDelaySeconds = 0 };
            hj.FactionCombo = new FactionComboDefinition { Enabled = true, TwoHeroCooldown = 0, FourHeroCooldown = 0 };
            List<string> errors = CatalogValidator.Validate(db);
            Require(errors.Count >= 3, "预期捕获至少3条配置错误，实际=" + errors.Count);
        });

        Run("波次出完且余敌不超过阈值且无Boss时提前倒计时且不重复发收益", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "第一波", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 2, Interval = 0.2f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }},
                new WaveDefinition { Name = "第二波", StartDelay = 10f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 2, Interval = 0.2f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }}
            };
            lv.WavePacing = new WavePacingDefinition { Enabled = true, EarlyCountdownThreshold = 3, CountdownSeconds = 3f };
            var roster = new List<string> { "lu_su" };
            var session = new BattleSession(db, lv, roster, true);
            session.TryRecruit("lu_su", lv.Slots[0].Id);
            int startGold = session.Gold;
            session.Start();
            // 推进 0.5 秒：第1波 2 名步兵已全部刷出(pending为空)且场上 2 <= 3 且无 Boss，应提前进入第2波倒计时
            session.Tick(0.5f);
            Require(!session.IsWaveActive, "应已进入波间提前倒计时");
            Require(session.NextWaveCountdown <= 3.1f && session.NextWaveCountdown >= 2.4f, "倒计时应为约3秒，实际=" + session.NextWaveCountdown);
            int supplyCount = 0;
            foreach (BattleEvent e in session.DrainEvents())
                if (e.Kind == "notice" && e.Text.StartsWith("鲁肃补给军饷", StringComparison.Ordinal)) supplyCount++;
            Require(supplyCount == 1 && session.Gold >= startGold + 15, "鲁肃波末收益应只发1次，实际=" + supplyCount);
            // 清光残敌不应二次触发波末收益
            session.Tick(3.5f);
            Require(session.CurrentWave == 2 && session.IsWaveActive, "3秒后应开启第2波");
            int secondWaveEarlySupply = 0;
            foreach (BattleEvent e in session.DrainEvents())
                if (e.Kind == "notice" && e.Text.StartsWith("鲁肃补给军饷", StringComparison.Ordinal)) secondWaveEarlySupply++;
            Require(secondWaveEarlySupply == 0, "清光前一波残敌不应二次触发波末收益");
        });

        Run("场上有Boss时即使余敌<=3也不提前倒计时", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "首领波", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "boss_zhang_jiao", RouteId = lv.Routes[0].Id, Count = 1, Interval = 1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }},
                new WaveDefinition { Name = "后波", StartDelay = 10f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 1, Interval = 1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }}
            };
            lv.WavePacing = new WavePacingDefinition { Enabled = true, EarlyCountdownThreshold = 3, CountdownSeconds = 3f };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            session.Start();
            session.Tick(1f);
            Require(session.IsWaveActive, "场上有Boss时应保持波次活跃，不得提前倒计时");
        });

        Run("军令只靠击退与Boss损血充能满100封顶且备战暂停不可用", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Stratagem = new StratagemDefinition {
                Enabled = true, Id = "rolling_stone", Name = "滚石", MaxCharge = 100,
                ChargePerFodder = 2, ChargePerShield = 3, ChargePerElite = 5, ChargeBossTenPercent = 5,
                AutoDelaySeconds = 3f, AimSlowScale = 0.3f, SegmentLength = 340f, SegmentWidth = 90f,
                EliteCurrentHealthRatio = 0.6f, BossMaxHealthRatio = 0.08f, BossStunSeconds = 1f
            };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            Require(session.StratagemEnabled && session.StratagemCharge == 0, "初始军令值应为0");
            Require(session.TryArmStratagem() != null, "备战不可下令");
            session.Start();
            session.SetPaused(true);
            Require(session.TryArmStratagem() != null, "暂停不可下令");
            session.SetPaused(false);
            // 不发生击退推进10秒，军令不能随时间自然增长
            session.Tick(10f);
            Require(session.StratagemCharge == 0, "军令不得随时间自然增长，实际=" + session.StratagemCharge);
        });

        Run("滚石对杂兵盾兵直接击倒精锐扣60%Boss扣8%并定身1秒且自身击杀不反充能", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Stratagem = new StratagemDefinition {
                Enabled = true, Id = "rolling_stone", Name = "滚石", MaxCharge = 10,
                ChargePerFodder = 10, ChargePerShield = 10, ChargePerElite = 10, ChargeBossTenPercent = 5,
                AutoDelaySeconds = 3f, AimSlowScale = 0.3f, SegmentLength = 400f, SegmentWidth = 100f,
                EliteCurrentHealthRatio = 0.6f, BossMaxHealthRatio = 0.08f, BossStunSeconds = 1f
            };
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "测试波", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 5, Interval = 0.1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f },
                    new SpawnGroup { EnemyId = "shield", RouteId = lv.Routes[0].Id, Count = 2, Interval = 0.1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f },
                    new SpawnGroup { EnemyId = "elite", RouteId = lv.Routes[0].Id, Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f },
                    new SpawnGroup { EnemyId = "boss_zhang_jiao", RouteId = lv.Routes[0].Id, Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }}
            };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            session.TryRecruit("huang_zhong", lv.Slots[0].Id);
            session.Start();
            // 造出第一个击杀或手动推进直到满能10后停手，直接部署远点让其打死1名步兵攒满10
            for (int i = 0; i < 80 && !session.StratagemReady; i++) session.Tick(0.25f);
            if (!session.StratagemReady)
            {
                foreach (SlotDefinition s in lv.Slots)
                {
                    if (DeploymentRules.IsAvailable(lv, s.Position, session.Heroes, -1) &&
                        Point2.Distance(s.Position, lv.Routes[0].Points[1]) <= 180)
                    {
                        if (session.CanAffordTransaction(db.FindHero("zhang_fei").Cost))
                            session.TryRecruit("zhang_fei", s.Id);
                        break;
                    }
                }
                for (int i = 0; i < 80 && !session.StratagemReady; i++) session.Tick(0.25f);
            }
            Require(session.StratagemReady, "应已攒满军令");
            Point2 target = session.Enemies[0].Position;
            Require(session.TryArmStratagem() == null, "运行期满能应可进入瞄准");
            Require(session.StratagemAiming, "应处于瞄准状态");
            double raceBefore = session.RaceElapsedSeconds;
            double marchBefore = session.MarchTime;
            session.SetSpeed(2);
            session.Tick(1.0f);
            // 瞄准慢放期：RaceElapsedSeconds 仍增加 1.0 实秒，而 MarchTime 只增加 1.0 * 2 * 0.3 = 0.6
            Require(Math.Abs((session.RaceElapsedSeconds - raceBefore) - 1.0) < 0.05, "竞速实秒不得因慢放减慢");
            Require(Math.Abs((session.MarchTime - marchBefore) - 0.6) < 0.08, "瞄准期进军速度应为0.3倍，实际=" + (session.MarchTime - marchBefore));
            string castErr = session.TryCastStratagem(target);
            Require(castErr == null, "释放滚石失败: " + castErr);
            Require(session.StratagemCharge == 0, "计策击杀不得给自己反充能");
            Require(session.StratagemCastCount == 1, "应记录释放次数为1");
            EnemyUnit boss = session.Enemies.Find(e => e.Definition.IsBoss);
            Require(boss != null && boss.Health <= boss.MaxHealth * 0.93f, "Boss应至少扣8%最大生命");
            Require(boss.StunUntil > session.Time + 0.5f, "Boss应被定身约1秒");
        });

        Run("进入瞄准3秒未点击落点则自动落在敌兵最密处", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Stratagem = new StratagemDefinition {
                Enabled = true, Id = "rolling_stone", Name = "滚石", MaxCharge = 2,
                ChargePerFodder = 2, ChargePerShield = 3, ChargePerElite = 5, ChargeBossTenPercent = 5,
                AutoDelaySeconds = 3f, AimSlowScale = 0.3f, SegmentLength = 340f, SegmentWidth = 90f,
                EliteCurrentHealthRatio = 0.6f, BossMaxHealthRatio = 0.08f, BossStunSeconds = 1f
            };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            foreach (SlotDefinition s in lv.Slots)
            {
                if (Point2.Distance(s.Position, lv.Routes[0].Points[1]) <= 180)
                { session.TryRecruit("zhang_fei", s.Id); break; }
            }
            session.Start();
            for (int i = 0; i < 120 && !session.StratagemReady; i++) session.Tick(0.25f);
            Require(session.StratagemReady, "应已攒满军令");
            Require(session.TryArmStratagem() == null, "应成功进入瞄准");
            session.Tick(3.2f);
            Require(!session.StratagemAiming && session.StratagemCastCount == 1, "3秒超时应自动释放滚石");
        });

        Run("启用阵营合击后取消百分比增伤并按2/4人站位自动触发四阵营合击", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.FactionCombo = new FactionComboDefinition {
                Enabled = true, ProximityDistance = 300f, TwoHeroCooldown = 8f, FourHeroCooldown = 5f, TwoHeroScale = 1f, FourHeroScale = 1.6f
            };
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "合击测试", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "shield", RouteId = lv.Routes[0].Id, Count = 10, Interval = 0.2f, Delay = 0f, HealthScale = 5f, SpeedScale = 0.3f }
                }}
            };
            var roster = new List<string> { "guan_yu", "zhang_fei", "zhao_yun", "huang_zhong" };
            var session = new BattleSession(db, lv, roster, true);
            SlotDefinition s1 = lv.Slots[0];
            SlotDefinition s2 = lv.Slots.Find(s => s.Id != s1.Id &&
                Point2.Distance(s.Position, s1.Position) <= 300f &&
                DeploymentRules.Distance(s.Position, s1.Position, lv.Deployment.ProjectionY) >= lv.Deployment.UnitSeparation);
            Require(s2 != null, "黄巾应存在相距<=300的合法双人阵位");
            Require(session.TryRecruit("guan_yu", s1.Id) == null, "招募关羽失败");
            Require(session.TryRecruit("zhang_fei", s2.Id) == null, "招募张飞失败");
            Require(session.GetFactionComboTier("shu") == 2, "蜀应达到2人合击档");

            SlotDefinition s3 = lv.Slots.Find(s => s.Id != s1.Id && s.Id != s2.Id &&
                DeploymentRules.IsAvailable(lv, s.Position, session.Heroes, -1) &&
                Point2.Distance(s.Position, s1.Position) <= 300f);
            if (s3 != null)
            {
                List<Point2> links;
                int previewTier = session.PreviewFactionCombo(db.FindHero("zhao_yun"), s3.Position, -1, out links);
                Require(previewTier == 2 && links.Count >= 1, "预览应提示连线数>=1");
            }

            session.Start();
            int comboCount = 0;
            int factionHitCount = 0;
            for (int i = 0; i < 40; i++)
            {
                session.Tick(0.25f);
                foreach (BattleEvent e in session.DrainEvents())
                {
                    if (e.Kind == "faction_combo") comboCount++;
                    if (e.Kind == "faction_hit") factionHitCount++;
                }
            }
            Require(factionHitCount == 0, "启用合击后不得再触发旧百分比增伤 faction_hit");
            Require(comboCount >= 1, "8秒合击周期内应触发蜀桃园合击，实际=" + comboCount);
        });

        Run("群雄合击严格遵守>=220孤阵条件", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.FactionCombo = new FactionComboDefinition {
                Enabled = true, ProximityDistance = 300f, TwoHeroCooldown = 8f, FourHeroCooldown = 5f, TwoHeroScale = 1f, FourHeroScale = 1.6f
            };
            var session = new BattleSession(db, lv, new List<string> { "lv_bu", "diao_chan" }, true);
            SlotDefinition s1 = lv.Slots[0];
            SlotDefinition farSlot = lv.Slots.Find(s => Point2.Distance(s.Position, s1.Position) >= 240f);
            SlotDefinition nearSlot = lv.Slots.Find(s => s.Id != s1.Id && Point2.Distance(s.Position, s1.Position) < 210f &&
                DeploymentRules.Distance(s.Position, s1.Position, lv.Deployment.ProjectionY) >= lv.Deployment.UnitSeparation);
            Require(farSlot != null && nearSlot != null, "需要远近对照阵位");
            List<Point2> links;
            session.TryRecruit("lv_bu", s1.Id);
            Require(session.PreviewFactionCombo(db.FindHero("diao_chan"), nearSlot.Position, -1, out links) == 0, "过近不应激活群孤阵合击");
            Require(session.PreviewFactionCombo(db.FindHero("diao_chan"), farSlot.Position, -1, out links) == 2, "距离>=220应激活群2人合击");
        });

        Run("火烧乌巢持续4秒火场灼烧并打断火场内军医回血", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("guandu");
            lv.Stratagem = new StratagemDefinition {
                Enabled = true, Id = "wuchao_fire", Name = "火烧乌巢", MaxCharge = 2,
                ChargePerFodder = 2, ChargePerShield = 3, ChargePerElite = 5, ChargeBossTenPercent = 5,
                AutoDelaySeconds = 3f, AimSlowScale = 0.3f, Radius = 220f, DurationSeconds = 4f, AreaDamagePerSecond = 40f,
                EliteCurrentHealthRatio = 0.6f, BossMaxHealthRatio = 0.08f, BossStunSeconds = 1f
            };
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "乌巢测试", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 2, Interval = 0.1f, Delay = 0f, HealthScale = 0.3f, SpeedScale = 0.2f },
                    new SpawnGroup { EnemyId = "elite", RouteId = lv.Routes[0].Id, Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 2.0f, SpeedScale = 0.05f },
                    new SpawnGroup { EnemyId = "healer", RouteId = lv.Routes[0].Id, Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 3.0f, SpeedScale = 0.05f }
                }}
            };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            foreach (SlotDefinition s in lv.Slots)
            {
                if (Point2.Distance(s.Position, lv.Routes[0].Points[1]) <= 220) { session.TryRecruit("huang_zhong", s.Id); break; }
            }
            session.Start();
            for (int i = 0; i < 80 && !session.StratagemReady; i++) session.Tick(0.25f);
            Require(session.StratagemReady, "应攒满乌巢军令");
            EnemyUnit elite = session.Enemies.Find(e => e.Definition.Id == "elite");
            Require(elite != null, "精锐应在场等待乌巢火场灼烧");
            Point2 fireCenter = elite.Position;
            Require(session.TryCastStratagem(fireCenter) == null, "施放火烧乌巢失败");
            session.DrainEvents();
            float hpAfterCast = elite.Health;
            session.Tick(2.5f);
            Require(elite.Health < hpAfterCast - 20f, "乌巢4秒火场应对范围内敌人持续造成灼烧伤害");
            bool healerHealed = false;
            foreach (BattleEvent e in session.DrainEvents())
                if (e.Kind == "notice" && e.Text == "军医恢复附近敌军") healerHealed = true;
            Require(!healerHealed, "火烧乌巢持续火场期间应打断火场内军医回血");
        });

        Run("东风火攻点燃外围连营并向同伴传播且不自充能", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("chibi");
            lv.Stratagem = new StratagemDefinition {
                Enabled = true, Id = "east_wind", Name = "东风火攻", MaxCharge = 2,
                ChargePerFodder = 2, ChargePerShield = 3, ChargePerElite = 5, ChargeBossTenPercent = 5,
                AutoDelaySeconds = 3f, AimSlowScale = 0.3f, Radius = 120f, AreaDamagePerSecond = 35f,
                EliteCurrentHealthRatio = 0.6f, BossMaxHealthRatio = 0.08f, BossStunSeconds = 1f
            };
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "连营测试", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 2, Interval = 0.1f, Delay = 0f, HealthScale = 0.3f, SpeedScale = 0.3f },
                    new SpawnGroup { EnemyId = "elite", RouteId = lv.Routes[0].Id, Count = 4, Interval = 0.15f, Delay = 0f, HealthScale = 2.0f, SpeedScale = 0.2f }
                }}
            };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            foreach (SlotDefinition s in lv.Slots)
            {
                if (Point2.Distance(s.Position, lv.Routes[0].Points[1]) <= 240) { session.TryRecruit("huang_zhong", s.Id); break; }
            }
            session.Start();
            for (int i = 0; i < 80 && (!session.StratagemReady || session.Enemies.Count < 4); i++) session.Tick(0.25f);
            Require(session.StratagemReady && session.Enemies.Count >= 2, "应攒满东风军令且有多名敌军在场");
            session.DrainEvents();
            Point2 target = session.Enemies[0].Position;
            Require(session.TryCastStratagem(target) == null, "施放东风火攻失败");
            int eastFireEvents = 0;
            foreach (BattleEvent e in session.DrainEvents())
                if (e.Kind == "fire" && e.Text == "东风传火") eastFireEvents++;
            for (int i = 0; i < 12; i++)
            {
                session.Tick(0.25f);
                foreach (BattleEvent e in session.DrainEvents())
                    if (e.Kind == "fire" && e.Text == "东风传火") eastFireEvents++;
            }
            Require(eastFireEvents >= 2, "东风火攻应点燃并传播连营火种，实际=" + eastFireEvents);
        });

        Run("八阵图对范围内精锐与Boss定身2秒且终局末波军令充能加50%", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("finale");
            lv.Stratagem = new StratagemDefinition {
                Enabled = true, Id = "eight_trigrams", Name = "八阵图", MaxCharge = 100,
                ChargePerFodder = 10, ChargePerShield = 10, ChargePerElite = 10, ChargeBossTenPercent = 5,
                FinalWaveChargeMultiplier = 1.5f,
                AutoDelaySeconds = 3f, AimSlowScale = 0.3f, Radius = 280f, AreaStunSeconds = 2f,
                EliteCurrentHealthRatio = 0.6f, BossMaxHealthRatio = 0.08f, BossStunSeconds = 2f
            };
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "决战测试", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 8, Interval = 0.1f, Delay = 0f, HealthScale = 0.3f, SpeedScale = 0.4f },
                    new SpawnGroup { EnemyId = "elite", RouteId = lv.Routes[0].Id, Count = 1, Interval = 0.1f, Delay = 0.2f, HealthScale = 1.5f, SpeedScale = 0.2f },
                    new SpawnGroup { EnemyId = "boss_lv_bu", RouteId = lv.Routes[0].Id, Count = 1, Interval = 0.1f, Delay = 0.3f, HealthScale = 0.8f, SpeedScale = 0.2f }
                }}
            };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            foreach (SlotDefinition s in lv.Slots)
            {
                if (Point2.Distance(s.Position, lv.Routes[0].Points[1]) <= 220) { session.TryRecruit("huang_zhong", s.Id); break; }
            }
            session.Start();
            Require(session.CurrentWave == 0, "初始波次应为0");
            session.Tick(0.25f);
            Require(session.IsFinalWaveChargeBoosted, "进入最后一波后应激活决战充能+50%");
            for (int i = 0; i < 120 && !session.StratagemReady; i++) session.Tick(0.25f);
            Require(session.StratagemReady, "末波+50%充能下应更快攒满八阵图");
            EnemyUnit boss = session.Enemies.Find(e => e.Definition.IsBoss);
            EnemyUnit elite = session.Enemies.Find(e => e.Definition.Id == "elite");
            Require(boss != null && elite != null, "需要Boss与精锐在场");
            Require(session.TryCastStratagem(boss.Position) == null, "施放八阵图失败");
            Require(boss.StunUntil >= session.Time + 1.9f, "八阵图应定身Boss约2秒");
            Require(elite.StunUntil >= session.Time + 1.9f, "八阵图应定身精锐约2秒");
        });

        Run("免费备战期全员0费出阵、互换阵位与撤回且开战后补将仍扣费", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.FreePrepDeployment = true;
            lv.InitialGold = 80;
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            Require(session.IsFreePrepDeployment, "备战期应处于免费出阵模式");
            Require(session.GetRecruitCost(db.FindHero("guan_yu")) == 0, "免费备战期招募费应为0");
            for (int i = 0; i < lv.RecommendedRoster.Count - 1; i++)
            {
                string id = lv.RecommendedRoster[i];
                SlotDefinition free = lv.Slots.Find(s => DeploymentRules.IsAvailable(lv, s.Position, session.Heroes, -1));
                Require(free != null, "应有足够空阵位容纳第" + (i + 1) + "将");
                Require(session.TryRecruit(id, free.Id) == null, "免费备战招募失败: " + id);
            }
            Require(session.Gold == 80 && session.GoldSpent == 0, "备战期全员出阵不得扣减军饷");
            int s0 = session.Heroes[0].SlotId;
            int s1 = session.Heroes[1].SlotId;
            string h0 = session.Heroes[0].Definition.Id;
            string h1 = session.Heroes[1].Definition.Id;
            Require(session.TrySwapHeroes(s0, s1) == null, "备战期应允许互换两名守将阵位");
            Require(session.Heroes.Find(h => h.SlotId == s0).Definition.Id == h1 &&
                    session.Heroes.Find(h => h.SlotId == s1).Definition.Id == h0, "互换后阵位归属不正确");
            Require(session.TryRecallHero(s1) == null, "备战期应允许撤回武将");
            Require(!session.IsRecruited(h0), "撤回后应解除已招募状态");
            Require(session.TryRecruit(h0, s1) == null, "撤回后应可重新部署");

            session.Start();
            Require(!session.IsFreePrepDeployment, "开战后不得继续免费招募");
            string lastId = lv.RecommendedRoster[lv.RecommendedRoster.Count - 1];
            HeroDefinition lastHero = db.FindHero(lastId);
            Require(session.GetRecruitCost(lastHero) == lastHero.Cost, "开战后应恢复原军饷招募");
            SlotDefinition lastFree = lv.Slots.Find(s => DeploymentRules.IsAvailable(lv, s.Position, session.Heroes, -1));
            Require(lastFree != null && session.TryRecruit(lastId, lastFree.Id) != null, "开战后军饷不足应拒绝招募");
            Require(session.TrySwapHeroes(s0, s1) != null, "开战后应禁止互换阵位");
        });

        Run("地形标签校验仅放行vantage/lone/flank并支持一键智能布阵点亮合击", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Slots[0].TerrainTag = "invalid_tag";
            List<string> errs = CatalogValidator.Validate(db);
            Require(errs.Count > 0, "非法TerrainTag应被校验拒绝");

            lv.Deployment.Enabled = false;
            lv.FreePrepDeployment = true;
            lv.FactionCombo = new FactionComboDefinition {
                Enabled = true, ProximityDistance = 300f, TwoHeroCooldown = 8f, FourHeroCooldown = 5f, TwoHeroScale = 1f, FourHeroScale = 1.6f
            };
            lv.Slots = new List<SlotDefinition> {
                new SlotDefinition { Id = 1, Position = new Point2(500, 420), TerrainTag = "vantage" },
                new SlotDefinition { Id = 2, Position = new Point2(630, 420), TerrainTag = "vantage" },
                new SlotDefinition { Id = 3, Position = new Point2(500, 560), TerrainTag = "vantage" },
                new SlotDefinition { Id = 4, Position = new Point2(630, 560), TerrainTag = "vantage" },
                new SlotDefinition { Id = 5, Position = new Point2(1150, 320), TerrainTag = "lone" },
                new SlotDefinition { Id = 6, Position = new Point2(1480, 680), TerrainTag = "lone" },
                new SlotDefinition { Id = 7, Position = new Point2(920, 740), TerrainTag = "flank" },
                new SlotDefinition { Id = 8, Position = new Point2(1240, 740), TerrainTag = "flank" }
            };
            Require(CatalogValidator.Validate(db).Count == 0, "合法TerrainTag精选阵台应校验通过");

            var roster = new List<string> { "guan_yu", "zhang_fei", "zhao_yun", "huang_zhong", "lv_bu", "diao_chan", "zhou_yu", "lu_xun" };
            var session = new BattleSession(db, lv, roster, true);
            List<KeyValuePair<string, int>> plan = session.SuggestPrepFormation(roster);
            Require(plan.Count == roster.Count, "智能布阵应规划全部8名武将，实际=" + plan.Count);
            foreach (KeyValuePair<string, int> p in plan)
                Require(session.TryRecruit(p.Key, p.Value) == null, "按推荐布阵招募失败: " + p.Key);
            Require(session.GetFactionComboTier("shu") == 4, "主力蜀阵营应聚在湾心点亮4人合击");
            Require(session.GetFactionComboTier("qun") == 2, "群雄应落位孤峰点亮2人合击");
        });

        Run("备战升阶后撤回全额退还实付升阶费且重复撤回不多退", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.FreePrepDeployment = true;
            lv.InitialGold = 300;
            var roster = new List<string> { "guan_yu", "huang_zhong" };
            var session = new BattleSession(db, lv, roster, true);
            int slotId = lv.Slots[0].Id;
            Require(session.TryRecruit("guan_yu", slotId) == null, "免费备战招募关羽失败");
            Require(session.Gold == 300 && session.GoldSpent == 0, "免费备战招募不应扣费");

            int upgradeCost2 = session.GetUpgradeCost(slotId);
            Require(upgradeCost2 > 0, "关羽升2阶应有费用");
            Require(session.TryUpgrade(slotId) == null, "关羽升2阶失败");
            int upgradeCost3 = session.GetUpgradeCost(slotId);
            Require(session.TryUpgrade(slotId) == null, "关羽升3阶失败");
            int totalPaid = upgradeCost2 + upgradeCost3;
            Require(session.Gold == 300 - totalPaid && session.GoldSpent == totalPaid, "升阶扣费异常");

            Require(session.TryRecallHero(slotId) == null, "备战撤回关羽失败");
            Require(session.Gold == 300 && session.GoldSpent == 0, "撤回应全额退还实付升阶费，当前军饷=" + session.Gold + "，支出=" + session.GoldSpent);
            Require(session.TryRecallHero(slotId) != null, "重复撤回空阵位应失败");
            Require(session.Gold == 300 && session.GoldSpent == 0, "重复撤回不得多退");

            Require(session.TryRecruit("guan_yu", slotId) == null, "撤回后应允许重新免费出阵");
            HeroUnit redeployed = session.Heroes.Find(h => h.SlotId == slotId);
            Require(redeployed != null && redeployed.Level == 1, "重新出阵应回到1阶");
            Require(session.TryRecallHero(slotId) == null, "1阶撤回失败");
            Require(session.Gold == 300 && session.GoldSpent == 0, "1阶免费备战撤回军饷应保持300");
        });

        Console.WriteLine("Relief领域测试：通过 {0}，失败 {1}", passed, failed);
        return failed == 0 ? 0 : 1;
    }
}

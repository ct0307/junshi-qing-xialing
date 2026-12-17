using System;

namespace YanyiSandpan.Domain
{
    [Serializable]
    public sealed class DrillSave
    {
        public int Wave, Kills, Leaks, Chain, Gold, Castle, Charge, Casts, Upgrades, Path;
        public float Time, Damage, Fallback;
        public int[] Levels, Ranks;
        public string[] Cards;

        public bool Valid(int heroes)
        {
            return Wave >= 0 && Castle > 0 && Time >= 0 && Path >= 0 && Path < 3 &&
                Levels != null && Levels.Length == heroes && Array.TrueForAll(Levels, x => x >= 1 && x <= BattleSession.MaxHeroLevel) &&
                Ranks != null && Ranks.Length == 3 && Array.TrueForAll(Ranks, x => x >= 0 && x <= 10000) &&
                Cards != null && Cards.Length <= 3;
        }
    }

    public sealed partial class BattleSession
    {
        public bool IsDrill { get; private set; }
        public int PeakChain { get; private set; }
        public float ChiefDamage { get; private set; }
        public Point2? FocusPoint;
        public DrillSave Checkpoint { get; private set; }
        private int drillUpgrades;
        private float readyAt = -1;
        private static readonly string[] bossesDrill = { "boss_zhang_jiao", "boss_zhang_liao", "boss_yuan_shao", "boss_xu_chu", "boss_lv_bu", "boss_cao_cao" };
        public static readonly string[] DrillNames = { "青龙连斩", "万箭齐发", "火烧连营" };
        private readonly int[] ranks = new int[3];
        private readonly float[] nextCast = new float[3];
        public int DrillPath { get; private set; }
        public int DrillRank(int path) { return ranks[path]; }
        public int DrillLevel { get { return ranks[0] + ranks[1] + ranks[2]; } }
        public static int DrillGoal(int levelIndex) { return levelIndex < 5 ? 10 + 18 * levelIndex + 4 * levelIndex * levelIndex : 200 + 85 * (levelIndex - 5); }
        public void PreferDrillPath(int path)
        {
            if (IsDrill && State == BattleState.Running && path >= 0 && path < 3) DrillPath = path;
        }

        public static void BuildDrill(LevelDefinition copy)
        {
            if (copy.Id != "huangjin") throw new ArgumentException("演武仅使用黄巾副本");
            copy.Waves.Clear();
            copy.Waves.Add(DrillWave(1));
            copy.WavePacing.Enabled = true;
            copy.WavePacing.CountdownSeconds = .32f;
            copy.WavePacing.EarlyCountdownThreshold = 0;
            copy.TacticDraft.TriggerWaves.Clear();
            copy.TacticDraft.TriggerWaves.AddRange(new int[] { 3, 9, 15 });
        }

        // 波表按需生成，后期提高精兵占比和强度，避免无限堆叠同屏单位。
        public static WaveDefinition DrillWave(int number)
        {
            int n = number - 1, count = Math.Min(76, 30 + n * 3);
            float hp = 1.4f + .13f * n + .0018f * n * n;
            float speed = 2.7f + Math.Min(2f, n * .05f);
            bool boss = number % 6 == 0;
            var wave = new WaveDefinition { StartDelay = .55f, Name = boss ? "敌将压阵" : n % 3 == 2 ? "铁骑突袭" : "黄巾潮涌" };
            wave.Groups.Add(new SpawnGroup { EnemyId = n % 2 == 1 ? "infantry" : "archer", RouteId = "u_road",
                Count = count, Interval = 5.2f / count, HealthScale = hp, SpeedScale = speed });
            wave.Groups.Add(new SpawnGroup { EnemyId = n % 3 == 2 ? "cavalry" : "shield", RouteId = "u_road",
                Count = Math.Min(19, 5 + n), Interval = .23f, Delay = .8f, HealthScale = hp, SpeedScale = speed });
            if (n >= 12) wave.Groups.Add(new SpawnGroup { EnemyId = "elite", RouteId = "u_road",
                Count = Math.Min(10, n / 6), Interval = .45f, Delay = .6f, HealthScale = hp + .007f * n * n, SpeedScale = speed + .018f * n });
            if (boss) wave.Groups.Add(new SpawnGroup { EnemyId = bossesDrill[(n / 6) % bossesDrill.Length], RouteId = "u_road",
                Count = 1, Interval = 1, Delay = 1.7f, HealthScale = 1.4f + .1f * n + .0011f * n * n, SpeedScale = speed + .012f * n });
            return wave;
        }

        public void StartDrill(DrillSave saved = null)
        {
            if (State != BattleState.Preparation || level.Waves.Count != 1 || level.Id != "huangjin")
                throw new InvalidOperationException("演武波表或状态有误");
            IsDrill = true;
            Start();
            if (saved != null && saved.Valid(Heroes.Count))
            {
                foreach (string id in saved.Cards) ApplyPickedCard(database.FindTacticCard(id));
                foreach (int wave in level.TacticDraft.TriggerWaves) if (wave <= saved.Wave) triggeredDraftWaves.Add(wave);
                extraFallbackDamageAdd = saved.Fallback;
                RebuildTacticModifiers();
                CurrentWave = waveBenefitsPaidForWave = saved.Wave;
                Gold = saved.Gold;
                CastleHealth = saved.Castle;
                ElapsedSeconds = clock = marchClock = Time = MarchTime = saved.Time;
                nextWaveAt = MarchTime + .32f;
                ChiefDamage = saved.Damage;
                PeakChain = saved.Chain;
                DefeatedCount = saved.Kills;
                LeakedCount = saved.Leaks;
                StratagemCharge = saved.Charge;
                StratagemCastCount = saved.Casts;
                drillUpgrades = saved.Upgrades;
                DrillPath = saved.Path;
                saved.Ranks.CopyTo(ranks, 0);
                for (int i = 0; i < Heroes.Count; i++) Heroes[i].Level = saved.Levels[i];
            }
            SaveDrillWave();
        }

        private void SaveDrillWave()
        {
            waveLiveCounts.Clear();
            waveLeakCounts.Clear();
            waveCleanRewardResolved.Clear();
            var cards = new System.Collections.Generic.List<string>();
            foreach (var entry in pickedTactics)
                for (int i = 0; i < entry.Stacks; i++) cards.Add(entry.CardId);
            Checkpoint = new DrillSave { Wave = CurrentWave, Kills = DefeatedCount, Leaks = LeakedCount, Chain = PeakChain,
                Gold = Gold, Castle = CastleHealth, Charge = StratagemCharge, Casts = StratagemCastCount, Upgrades = drillUpgrades,
                Path = DrillPath, Time = Time, Damage = ChiefDamage, Fallback = extraFallbackDamageAdd, Levels = Heroes.ConvertAll(h => h.Level).ToArray(),
                Ranks = (int[])ranks.Clone(), Cards = cards.ToArray() };
        }

        private static readonly string[][] traits = {
            new [] { "横扫", "扩刃", "回斩", "疾风", "斩将" },
            new [] { "齐射", "增箭", "连射", "速射", "追击" },
            new [] { "点燃", "烈焰", "蔓延", "余烬", "爆燃" }
        };
        public string NextTrait(int i) { return ranks[i] < 5 ? traits[i][ranks[i]] : "精通"; }
        private Point2 burning;
        private int embers;
        private float burnAt, returnAt, volleyAt;
        private Point2 returnPoint;

        private void AdvanceBuild()
        {
            if (DefeatedCount >= DrillGoal(DrillLevel))
            {
                int path = DrillPath;
                string trait = NextTrait(path);
                ranks[path]++;
                nextCast[path] = Time;
                Emit("tactic_buff", null, new Point2(), new Point2(), ranks[path], DrillNames[path] + " · " + trait + "  " + ranks[path] + "阶");
                if (ranks[path] == 5)
                {
                    for (int j = 1; j <= 2; j++)
                        if (ranks[(path + j) % 3] < 5) { DrillPath = (path + j) % 3; break; }
                }
            }
            if (Enemies.Count == 0) { embers = 0; returnAt = volleyAt = 0; return; }
            if (!FocusPoint.HasValue && Enemies.Count < 21 && !Enemies.Exists(e => e.Travelled >= 510)) return;
            if (returnAt > 0 && Time >= returnAt) { Sweep(returnPoint, true); returnAt = 0; }
            if (volleyAt > 0 && Time >= volleyAt) { Volley(); volleyAt = 0; }
            if (embers > 0 && Time >= burnAt)
            {
                embers--;
                burnAt = Time + .45f;
                if (ranks[2] >= 3 && Enemies.Count > 0 && embers % 2 == 0) burning = FocusPoint ?? FindDensestEnemyPosition();
                bool burst = embers == 0 && ranks[2] >= 5;
                Area("drill_fire", burning, burst ? 210 : 115 + Math.Min(5, ranks[2]) * 10, (14 + 6 * ranks[2]) * (burst ? 4 : 1));
            }
            for (int i = 0; i < 3 && Enemies.Count > 0; i++)
            {
                int r = ranks[i];
                if (r == 0 || Time < nextCast[i]) continue;
                Point2 p = FocusPoint ?? FindDensestEnemyPosition();
                nextCast[i] = Time + (i == 2 ? 3.6f : r >= 4 ? 1.65f : 2.5f);
                if (i == 0)
                {
                    Sweep(p, false);
                    if (r >= 3) { returnPoint = p; returnAt = Time + .32f; }
                }
                else if (i == 1)
                {
                    Volley();
                    if (r >= 3) volleyAt = Time + .28f;
                }
                else { burning = p; embers = r >= 4 ? 7 : 5; burnAt = Time; }
            }
        }

        private void Sweep(Point2 p, bool reverse)
        {
            int r = ranks[0];
            Area(reverse ? "drill_return" : "drill_slash", p, r >= 2 ? 220 : 150, 48 + 24 * r);
        }

        private void Area(string kind, Point2 p, float radius, float power)
        {
            Emit(kind, null, p, p, radius, "");
            foreach (EnemyUnit e in Enemies.ToArray())
                if (e.Health > 0 && Point2.Distance(e.Position, p) <= radius)
                    Damage(null, e, power * (kind != "drill_fire" && ranks[0] >= 5 && e.Definition.IsBoss ? 3 : 1), false);
        }

        private void Volley()
        {
            int r = ranks[1];
            var targets = Enemies.ToArray();
            if (targets.Length == 0) return;
            if (FocusPoint.HasValue) Array.Sort(targets, (a,b) => Point2.Distance(a.Position, FocusPoint.Value).CompareTo(Point2.Distance(b.Position, FocusPoint.Value)));
            else Array.Sort(targets, (a,b) => b.Travelled.CompareTo(a.Travelled));
            int arrows = Math.Min(r >= 2 ? 9 : 5, targets.Length * (r >= 5 ? 4 : 2));
            for (int i = 0; i < arrows; i++)
            {
                var e = targets[i % targets.Length];
                if (e.Health <= 0) continue;
                var p = e.Position;
                Emit("drill_arrow", null, new Point2(p.X - 96 + 16 * i, p.Y - 195), p, 1, "");
                Damage(null, e, (36 + 14 * r) * (r >= 5 && e.Definition.IsBoss ? 1.5f : 1), false);
            }
        }

        private void AdvanceDrill()
        {
            AdvanceBuild();
            if (DefeatedCount >= (drillUpgrades + 1) * 20 && drillUpgrades < 20)
            {
                HeroUnit best = null;
                foreach (var hero in Heroes)
                    if (hero.Level < MaxHeroLevel && (best == null || hero.Level < best.Level)
                        && CanAffordTransaction(GetUpgradeCost(hero.SlotId))) best = hero;
                if (best != null && TryUpgrade(best.SlotId) == null) drillUpgrades++;
            }
            if (!StratagemReady) { readyAt = -1; return; }
            if (readyAt < 0) readyAt = Time;
            if (!StratagemAiming && Enemies.Count > 0 && (Enemies.Count >= 15 || Time - readyAt >= 3))
                if (TryCastStratagem(FindDensestEnemyPosition()) == null) readyAt = -1;
        }
    }
}

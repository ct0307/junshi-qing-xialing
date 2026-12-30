using System;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        public bool IsDrill { get; private set; }
        public int PeakChain { get; private set; }
        public float ChiefDamage { get; private set; }
        public Point2? FocusPoint;
        private static readonly string[] bossesDrill = { "boss_zhang_jiao", "boss_zhang_liao", "boss_yuan_shao", "boss_xu_chu", "boss_lv_bu", "boss_cao_cao" };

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
    }
}

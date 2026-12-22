using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public enum EndlessThemeKind { Opening = 0, Cavalry = 1, Armor = 2, Shield = 3, Strong = 4, Swarm = 5 }

    public sealed class EndlessThemeDef
    {
        public readonly EndlessThemeKind Kind;
        public readonly string Name, ShortTag, GoalTitle, BossHint, CounterHint;
        public EndlessThemeDef(EndlessThemeKind kind, string name, string shortTag, string goalTitle, string bossHint, string counterHint)
        {
            Kind = kind; Name = name; ShortTag = shortTag; GoalTitle = goalTitle;
            BossHint = bossHint; CounterHint = counterHint;
        }
    }

    [Serializable]
    public sealed class EndlessSegmentResult
    {
        public int SegmentIndex, StartWave, EndWave, ThemeId;
        public bool Completed, Passed, Unrated;
        public int Progress, Target;
        public string Summary;
    }

    public static class EndlessThemes
    {
        public static readonly EndlessThemeDef[] All = {
            new EndlessThemeDef(EndlessThemeKind.Opening, "黄巾潮涌", "开局", "守住前六波稳固防线", "张角", "先招人补火力，或先练主将抢觉醒"),
            new EndlessThemeDef(EndlessThemeKind.Cavalry, "铁骑穿阵", "铁骑", "骑兵零抵城", "张辽", "冰控延缓队首，或长枪重箭清理直道"),
            new EndlessThemeDef(EndlessThemeKind.Armor, "铁甲压境", "铁甲", "击破至少 90% 精锐", "袁绍", "破甲与标记集火，或火场持续消耗"),
            new EndlessThemeDef(EndlessThemeKind.Shield, "盾阵护将", "盾阵", "至少四波无城防损失", "许褚", "聚兵后范围打击，或穿刺回卷打后列"),
            new EndlessThemeDef(EndlessThemeKind.Strong, "强敌突围", "强敌", "段末击破敌将且未抵城", "吕布", "挂旗与双斩破强敌，或清随从后集火"),
            new EndlessThemeDef(EndlessThemeKind.Swarm, "连营兵海", "兵海", "连续三波无漏兵", "曹操", "传火爆破清密兵，或逆冲群吼控队形")
        };

        // 显示波号 1..6 = Opening；7..12 = Cavalry ... 31..36 = Swarm；37+ 每六波轮转五个主题。
        public static EndlessThemeKind ThemeForWave(int displayWave)
        {
            if (displayWave <= 6) return EndlessThemeKind.Opening;
            int seg = (displayWave - 7) / 6; // 0..4 -> 1..5, then cycle
            return (EndlessThemeKind)(1 + (seg % 5));
        }

        public static EndlessThemeDef DefForWave(int displayWave)
        {
            return All[(int)ThemeForWave(displayWave)];
        }

        public static int SegmentStartWave(int displayWave)
        {
            if (displayWave <= 6) return 1;
            return 7 + ((displayWave - 7) / 6) * 6;
        }

        public static int SegmentEndWave(int displayWave)
        {
            return SegmentStartWave(displayWave) + 5;
        }

        public static int SegmentIndexOf(int displayWave)
        {
            if (displayWave <= 6) return 0;
            return 1 + (displayWave - 7) / 6;
        }

        // 按本段末尾波号动态计算 37+ 波轮转后的真实敌将名（6波一轮，6将循环）。
        public static string BossNameForWave(int displayWave)
        {
            int segEnd = SegmentEndWave(Math.Max(1, displayWave));
            int bossIdx = ((segEnd - 1) / 6) % 6;
            return All[bossIdx].BossHint;
        }

        // 第 37 波起敌将波专属进攻方式（42/54 前后夹击，48/66 骑兵先行，60/72 精锐护阵，78+ 复用）。
        public static string KeyBossTimingOf(int displayWave)
        {
            if (displayWave < 37 || displayWave % 6 != 0) return null;
            int bossIdx = ((displayWave - 1) / 6) % 6; // 0:张角 1:张辽 2:袁绍 3:许褚 4:吕布 5:曹操
            if (bossIdx == 0 || bossIdx == 2) return "前后夹击";
            if (bossIdx == 1 || bossIdx == 4) return "骑兵先行";
            return "精锐护阵";
        }

        // 对无尽专用波表副本应用主题与专属时序，绝不修改共享 DrillWave 或战役数据。
        public static void ApplyToWaveCopy(WaveDefinition wave, int displayWave, EndlessV13Config cfg)
        {
            if (wave == null || cfg == null || !cfg.EnableWaveThemes || displayWave <= 6) return;
            bool isBossWave = displayWave % 6 == 0;
            string keyTiming = cfg.EnableKeyBossTiming ? KeyBossTimingOf(displayWave) : null;
            if (isBossWave && keyTiming != null)
            {
                ApplyKeyBossTiming(wave, keyTiming, cfg);
                return;
            }
            var theme = ThemeForWave(displayWave);
            int swapCap = Math.Max(0, cfg.ThemeSwapCap);
            if (theme == EndlessThemeKind.Cavalry && !isBossWave && wave.Groups.Count >= 2)
            {
                var g2 = wave.Groups[1];
                if (g2.EnemyId == "shield" && swapCap > 0)
                {
                    int move = Math.Min(swapCap, g2.Count);
                    if (move == g2.Count) g2.EnemyId = "cavalry";
                    else if (move > 0)
                    {
                        g2.Count -= move;
                        wave.Groups.Add(new SpawnGroup
                        {
                            EnemyId = "cavalry", RouteId = g2.RouteId, Count = move,
                            Interval = g2.Interval, Delay = g2.Delay,
                            HealthScale = g2.HealthScale, SpeedScale = g2.SpeedScale
                        });
                    }
                }
            }
            else if (theme == EndlessThemeKind.Armor)
            {
                var elite = wave.Groups.Find(g => g.EnemyId == "elite");
                if (elite != null && elite.Count >= 2)
                {
                    elite.Count -= 2;
                    float baseDelay = elite.Delay;
                    if (elite.Count == 0) wave.Groups.Remove(elite);
                    wave.Groups.Add(new SpawnGroup
                    {
                        EnemyId = "elite", RouteId = elite.RouteId, Count = 2,
                        Interval = 0.8f, Delay = baseDelay,
                        HealthScale = elite.HealthScale, SpeedScale = elite.SpeedScale
                    });
                }
            }
            else if (theme == EndlessThemeKind.Shield && !isBossWave && wave.Groups.Count >= 2)
            {
                var g2 = wave.Groups[1];
                if (g2.EnemyId == "cavalry" && swapCap > 0)
                {
                    int move = Math.Min(swapCap, g2.Count);
                    if (move == g2.Count) g2.EnemyId = "shield";
                    else if (move > 0)
                    {
                        g2.Count -= move;
                        g2 = new SpawnGroup
                        {
                            EnemyId = "shield", RouteId = g2.RouteId, Count = move,
                            Interval = g2.Interval, Delay = g2.Delay,
                            HealthScale = g2.HealthScale, SpeedScale = g2.SpeedScale
                        };
                        wave.Groups.Add(g2);
                    }
                    if (g2.Count >= 2)
                    {
                        int firstHalf = g2.Count / 2;
                        int secondHalf = g2.Count - firstHalf;
                        g2.Count = firstHalf;
                        wave.Groups.Add(new SpawnGroup
                        {
                            EnemyId = "shield", RouteId = g2.RouteId, Count = secondHalf,
                            Interval = g2.Interval, Delay = g2.Delay + firstHalf * g2.Interval + 1.2f,
                            HealthScale = g2.HealthScale, SpeedScale = g2.SpeedScale
                        });
                    }
                }
            }
            else if (theme == EndlessThemeKind.Strong)
            {
                var elite = wave.Groups.Find(g => g.EnemyId == "elite");
                if (elite != null && elite.Count >= 2)
                {
                    int origCount = elite.Count;
                    elite.Count -= 2;
                    if (elite.Count == 0) wave.Groups.Remove(elite);
                    float delay = isBossWave ? 1.7f :
                        (cfg.ExactWaveTiming ? elite.Delay + (origCount - 2) * elite.Interval + 1.5f : elite.Delay + 1.5f);
                    wave.Groups.Add(new SpawnGroup
                    {
                        EnemyId = "elite", RouteId = elite.RouteId, Count = 2,
                        Interval = elite.Interval, Delay = delay,
                        HealthScale = elite.HealthScale, SpeedScale = elite.SpeedScale
                    });
                }
            }
            else if (theme == EndlessThemeKind.Swarm && wave.Groups.Count >= 1)
            {
                wave.Groups[0].Interval *= 0.85f;
            }
        }

        private static void ApplyKeyBossTiming(WaveDefinition wave, string kind, EndlessV13Config cfg)
        {
            if (kind == "前后夹击" && wave.Groups.Count >= 1)
            {
                var g0 = wave.Groups[0];
                int take = Math.Min(12, g0.Count);
                if (take > 0)
                {
                    g0.Count -= take;
                    wave.Groups.Add(new SpawnGroup
                    {
                        EnemyId = g0.EnemyId, RouteId = g0.RouteId, Count = take,
                        Interval = 0.12f, Delay = 1.7f + 4.0f,
                        HealthScale = g0.HealthScale, SpeedScale = g0.SpeedScale
                    });
                }
            }
            else if (kind == "骑兵先行")
            {
                var cav = wave.Groups.Find(g => g.EnemyId == "cavalry");
                if (cav != null && cav.Count > 0)
                {
                    int take = Math.Min(6, cav.Count);
                    cav.Count -= take;
                    if (cav.Count == 0) wave.Groups.Remove(cav);
                    else if (cfg != null && cfg.ExactWaveTiming) cav.Delay += take * cav.Interval;
                    wave.Groups.Add(new SpawnGroup
                    {
                        EnemyId = "cavalry", RouteId = cav.RouteId, Count = take,
                        Interval = 0.15f, Delay = 0.1f,
                        HealthScale = cav.HealthScale, SpeedScale = cav.SpeedScale
                    });
                }
            }
            else if (kind == "精锐护阵")
            {
                var elite = wave.Groups.Find(g => g.EnemyId == "elite");
                if (elite != null && elite.Count > 0)
                {
                    int take = Math.Min(3, elite.Count);
                    elite.Count -= take;
                    if (elite.Count == 0) wave.Groups.Remove(elite);
                    float[] delays = { 1.7f - 0.45f, 1.7f, 1.7f + 0.45f };
                    for (int i = 0; i < take; i++)
                    {
                        wave.Groups.Add(new SpawnGroup
                        {
                            EnemyId = "elite", RouteId = elite.RouteId, Count = 1,
                            Interval = 0.1f, Delay = delays[i],
                            HealthScale = elite.HealthScale, SpeedScale = elite.SpeedScale
                        });
                    }
                }
            }
        }
    }
}

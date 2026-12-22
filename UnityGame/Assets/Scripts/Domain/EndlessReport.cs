using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    [Serializable]
    public sealed class EndlessDamageLossEntry
    {
        public string EnemyId, EnemyName;
        public bool IsBoss;
        public int Leaks, CastleDamage;
    }

    [Serializable]
    public sealed class EndlessChallengeBadge
    {
        public int RulesVersion, ThemeId, FirstWave, BestWave;
        public int[] Roster, Awaken;
    }

    [Serializable]
    public sealed class EndlessVersionBest
    {
        public int RulesVersion, CombatRevision, BestWave, BestKills, Runs;
        public float BestTime;
    }

    public sealed class EndlessChallengeTracker
    {
        public int CurrentSegment = -1;
        public int CurrentThemeId;
        public int StartWave, EndWave;
        public int CavalryLeaks, EliteSpawned, EliteKilled, CleanWaves, BossSpawned, BossKilled, BossLeaked;
        public int CurrentNoLeakStreak, RunNoLeakStreak, SegNoLeakStreak, BestNoLeakStreakInSeg, MaxNoLeakStreakRun;
        public bool WaveTookDamage, WaveHadLeak, UseRev2Rules;
        public int CompletedSegments, PassedSegments;
        public readonly List<EndlessSegmentResult> History = new List<EndlessSegmentResult>();
        public readonly List<int> FirstPassedThemes = new List<int>();
        public string LastBrief;
        public int LastBriefWave;

        public void BeginWave(int wave)
        {
            WaveTookDamage = false;
            WaveHadLeak = false;
            int seg = EndlessThemes.SegmentIndexOf(wave);
            if (seg == CurrentSegment) return;
            CurrentSegment = seg;
            CurrentThemeId = (int)EndlessThemes.ThemeForWave(wave);
            StartWave = EndlessThemes.SegmentStartWave(wave);
            EndWave = EndlessThemes.SegmentEndWave(wave);
            CavalryLeaks = 0; EliteSpawned = 0; EliteKilled = 0;
            CleanWaves = 0; BossSpawned = 0; BossKilled = 0; BossLeaked = 0;
            SegNoLeakStreak = 0; BestNoLeakStreakInSeg = 0;
            if (!UseRev2Rules) CurrentNoLeakStreak = 0;
        }

        public void OnEnemySpawned(string enemyId, bool isBoss)
        {
            if (enemyId == "elite") EliteSpawned++;
            if (isBoss) BossSpawned++;
        }

        public void OnEnemyKilled(string enemyId, bool isBoss)
        {
            if (enemyId == "elite") EliteKilled++;
            if (isBoss) BossKilled++;
        }

        public void OnEnemyLeaked(string enemyId, bool isBoss, int castleDamage)
        {
            WaveHadLeak = true;
            if (castleDamage > 0) WaveTookDamage = true;
            if (enemyId == "cavalry") CavalryLeaks++;
            if (isBoss) BossLeaked++;
        }

        public void OnWaveCleared(int wave)
        {
            if (!WaveTookDamage) CleanWaves++;
            if (!WaveHadLeak)
            {
                if (UseRev2Rules)
                {
                    RunNoLeakStreak++;
                    SegNoLeakStreak++;
                    CurrentNoLeakStreak = RunNoLeakStreak;
                    if (SegNoLeakStreak > BestNoLeakStreakInSeg) BestNoLeakStreakInSeg = SegNoLeakStreak;
                    if (RunNoLeakStreak > MaxNoLeakStreakRun) MaxNoLeakStreakRun = RunNoLeakStreak;
                }
                else
                {
                    CurrentNoLeakStreak++;
                    if (CurrentNoLeakStreak > BestNoLeakStreakInSeg) BestNoLeakStreakInSeg = CurrentNoLeakStreak;
                    if (CurrentNoLeakStreak > MaxNoLeakStreakRun) MaxNoLeakStreakRun = CurrentNoLeakStreak;
                }
            }
            else
            {
                CurrentNoLeakStreak = 0;
                RunNoLeakStreak = 0;
                SegNoLeakStreak = 0;
            }

            if (CurrentSegment <= 0 || wave < EndWave) return;
            int prog, target;
            bool passed = EvaluateSegment(out prog, out target, true);
            bool unrated = UseRev2Rules && (EndlessThemeKind)CurrentThemeId == EndlessThemeKind.Armor && EliteSpawned == 0;
            if (!unrated)
            {
                CompletedSegments++;
                if (passed)
                {
                    PassedSegments++;
                    if (!FirstPassedThemes.Contains(CurrentThemeId)) FirstPassedThemes.Add(CurrentThemeId);
                }
            }
            var def = EndlessThemes.All[CurrentThemeId];
            string summary = def.Name + "　" + FormatProgress(prog, target) + (unrated ? "，不评" : (passed ? "，达成" : "，未达成"));
            LastBrief = summary;
            LastBriefWave = wave;
            History.Add(new EndlessSegmentResult
            {
                SegmentIndex = CurrentSegment, StartWave = StartWave, EndWave = EndWave,
                ThemeId = CurrentThemeId, Completed = true, Passed = !unrated && passed, Unrated = unrated,
                Progress = prog, Target = target, Summary = summary
            });
        }

        public void FinalizeUnfinishedSegment()
        {
            if (CurrentSegment <= 0) return;
            foreach (var r in History) if (r.SegmentIndex == CurrentSegment) return;
            int prog, target;
            EvaluateSegment(out prog, out target, false);
            var def = EndlessThemes.All[CurrentThemeId];
            History.Add(new EndlessSegmentResult
            {
                SegmentIndex = CurrentSegment, StartWave = StartWave, EndWave = EndWave,
                ThemeId = CurrentThemeId, Completed = false, Passed = false,
                Progress = prog, Target = target,
                Summary = def.Name + "　未守完"
            });
        }

        public bool EvaluateSegment(out int progress, out int target, bool isEndOfSegment)
        {
            progress = 0; target = 1;
            switch ((EndlessThemeKind)CurrentThemeId)
            {
                case EndlessThemeKind.Cavalry:
                    progress = CavalryLeaks == 0 ? 1 : 0; target = 0;
                    return isEndOfSegment && CavalryLeaks == 0;
                case EndlessThemeKind.Armor:
                    progress = EliteKilled; target = EliteSpawned;
                    if (EliteSpawned == 0) return false; // 分母为零不评
                    return EliteKilled * 10 >= EliteSpawned * 9;
                case EndlessThemeKind.Shield:
                    progress = CleanWaves; target = 4;
                    return CleanWaves >= 4;
                case EndlessThemeKind.Strong:
                    progress = (BossSpawned > 0 && BossKilled >= BossSpawned && BossLeaked == 0) ? 1 : 0; target = 1;
                    return isEndOfSegment && BossSpawned > 0 && BossKilled >= BossSpawned && BossLeaked == 0;
                case EndlessThemeKind.Swarm:
                    progress = BestNoLeakStreakInSeg; target = 3;
                    return BestNoLeakStreakInSeg >= 3;
                default:
                    return false;
            }
        }

        private string FormatProgress(int prog, int target)
        {
            switch ((EndlessThemeKind)CurrentThemeId)
            {
                case EndlessThemeKind.Cavalry: return CavalryLeaks == 0 ? "骑兵零抵城" : "骑兵抵城 " + CavalryLeaks;
                case EndlessThemeKind.Armor: return target == 0 ? "本段无精锐" : "击破精锐 " + prog + "/" + target;
                case EndlessThemeKind.Shield: return "无损守城 " + prog + "/4 波";
                case EndlessThemeKind.Strong: return BossLeaked > 0 ? "敌将突破" : BossKilled > 0 ? "成功拦截敌将" : "未击破敌将";
                case EndlessThemeKind.Swarm: return "最高连续无漏 " + prog + "/3 波";
                default: return "";
            }
        }

        public string ActiveBarText(int currentWave)
        {
            if (currentWave <= 6 || CurrentSegment <= 0) return "挑战：第 7 波起";
            int prog, target;
            EvaluateSegment(out prog, out target, false);
            var def = EndlessThemes.All[CurrentThemeId];
            switch ((EndlessThemeKind)CurrentThemeId)
            {
                case EndlessThemeKind.Cavalry:
                    int done = Math.Max(0, currentWave - StartWave);
                    return def.ShortTag + " " + (CavalryLeaks == 0 ? "零抵城 " + done + "/6波" : "已漏骑 " + CavalryLeaks);
                case EndlessThemeKind.Armor:
                    return target == 0 ? def.ShortTag + " 无精锐" : def.ShortTag + " 精锐 " + prog + "/" + target;
                case EndlessThemeKind.Shield:
                    return def.ShortTag + " 无损 " + prog + "/4";
                case EndlessThemeKind.Strong:
                    string bossName = UseRev2Rules ? EndlessThemes.BossNameForWave(currentWave) : def.BossHint;
                    return def.ShortTag + " 待拦" + bossName;
                case EndlessThemeKind.Swarm:
                    return def.ShortTag + " 连守 " + BestNoLeakStreakInSeg + "/3";
                default: return def.ShortTag;
            }
        }
    }

    public static class EndlessReportHelper
    {
        // 根据真实扣城防最多的兵种给出下一步建议；并列全列；缺数据不推断。
        public static string BuildAdvice(List<EndlessDamageLossEntry> losses)
        {
            if (losses == null || losses.Count == 0) return "";
            int maxDmg = 0;
            foreach (var l in losses) if (l.CastleDamage > maxDmg) maxDmg = l.CastleDamage;
            if (maxDmg <= 0) return "";
            bool hasBoss = false, hasElite = false, hasCav = false, hasOther = false;
            var tied = new List<string>();
            foreach (var l in losses)
            {
                if (l.CastleDamage != maxDmg) continue;
                tied.Add(l.EnemyName + "(-" + l.CastleDamage + ")");
                if (l.IsBoss) hasBoss = true;
                else if (l.EnemyId == "elite") hasElite = true;
                else if (l.EnemyId == "cavalry") hasCav = true;
                else hasOther = true;
            }
            var tips = new List<string>();
            if (hasBoss) tips.Add("破将路线");
            if (hasElite) tips.Add("破甲或集火路线");
            if (hasCav) tips.Add("冰控或直道穿刺");
            if (hasOther) tips.Add("群攻清场路线");
            return "主要损失：" + string.Join("、", tied.ToArray()) + "。下一局可优先尝试：" + string.Join("、", tips.ToArray()) + "。";
        }
    }
}

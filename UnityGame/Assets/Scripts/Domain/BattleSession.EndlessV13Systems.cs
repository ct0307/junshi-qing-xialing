using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 无尽演武 V1.3 阶段 D（八组双将联动）与阶段 E（主题波次、挑战、战报归因）领域结算分部。
    public sealed partial class BattleSession
    {
        // ---------- 阶段 D：八组双将联动 ----------
        private int v13SimStep;
        private bool inSynergyResolve;
        private readonly EndlessSynergyState[] synergyStates = CreateSynergyStates();
        public readonly List<EndlessSynergyRecord> SynergyLog = new List<EndlessSynergyRecord>();
        public readonly int[] SynergyTriggeredTotal = new int[EndlessSynergies.GroupCount];
        public readonly double[] SynergyDamageTotal = new double[EndlessSynergies.GroupCount];
        public readonly int[] SynergyAssistsTotal = new int[EndlessSynergies.GroupCount];
        public int SynergyLogCap = 256;

        // 防止同一原动作同时触发多组联动
        private readonly HashSet<int> synergyConsumedRootActions = new HashSet<int>();
        // 本局各联动组合同场且已解锁的波次计数（用于 D 验收 70% 触发率统计）
        public readonly int[] SynergyActiveWaves = new int[EndlessSynergies.GroupCount];

        // 阶段 E：挑战追踪与分类城防损失
        public EndlessChallengeTracker EndlessChallenge { get; private set; }
        public readonly List<EndlessDamageLossEntry> EndlessLossByType = new List<EndlessDamageLossEntry>();
        public readonly List<int> EndlessActiveThemeWaves = new List<int>();
        public float TotalHardControlSeconds { get; private set; }
        private readonly Dictionary<int, float> hardControlLastEnd = new Dictionary<int, float>();
        private bool v13SystemsInitialized;

        private static EndlessSynergyState[] CreateSynergyStates()
        {
            var arr = new EndlessSynergyState[EndlessSynergies.GroupCount];
            for (int i = 0; i < arr.Length; i++) arr[i] = new EndlessSynergyState { GroupIndex = i };
            return arr;
        }

        private void EnsureV13Systems()
        {
            if (v13SystemsInitialized) return;
            v13SystemsInitialized = true;
            if (EndlessChallenge == null) EndlessChallenge = new EndlessChallengeTracker();
            EndlessChallenge.UseRev2Rules = V13Rev2;
        }

        private bool V13SynergyEnabled(int groupIndex)
        {
            if (!V13Rules || V13Config == null || !V13Config.EnableSynergies) return false;
            if (groupIndex < 0 || groupIndex >= Math.Min(EndlessSynergies.GroupCount, V13Config.SynergyGroupsEnabled)) return false;
            if (inSynergyResolve) return false;
            return EndlessSynergies.IsUnlocked(Endless, groupIndex);
        }

        public EndlessSynergyState GetSynergyState(int groupIndex)
        {
            if (groupIndex < 0 || groupIndex >= synergyStates.Length) return null;
            return synergyStates[groupIndex];
        }

        // 模拟步推进：每 Tick 恰好 +1；暂停不进 Tick，倍速不影响步骤。
        private void V13AdvanceStep()
        {
            EnsureV13Systems();
            v13SimStep++;
            for (int i = 0; i < synergyStates.Length; i++)
            {
                var st = synergyStates[i];
                // 结束步不包含在窗口内 (StartStep <= step < EndStep)
                if (st.Window.Active && v13SimStep >= st.Window.EndStep) st.ClearWindow();
            }
            // 记录硬控合并区间总时长（防强控拖长监测）
            if (V13Rules)
            {
                for (int i = 0; i < Enemies.Count; i++)
                {
                    var e = Enemies[i];
                    if (e.Health <= 0 || Time >= e.StunUntil) continue;
                    float prev;
                    hardControlLastEnd.TryGetValue(e.Id, out prev);
                    float segStart = Math.Max(Time, prev);
                    float segEnd = Math.Min(Time + 1f / 30f, e.StunUntil);
                    if (segEnd > segStart)
                    {
                        TotalHardControlSeconds += segEnd - segStart;
                        hardControlLastEnd[e.Id] = segEnd;
                    }
                }
            }
        }

        // 每组仅保留最早有效窗口，绝不用后续动作刷新。
        private void OpenSynergyWindow(int groupIndex, int sourceActionSeq, HashSet<int> targets, int primaryEnemyId, Point2 center, int zoneId = 0)
        {
            if (!V13SynergyEnabled(groupIndex)) return;
            var def = EndlessSynergies.Get(groupIndex);
            var st = synergyStates[groupIndex];
            if (st.Window.Active) return; // 保留最早有效窗口
            if (v13SimStep < st.CooldownReadyStep) return; // 冷却中不开窗
            st.Window.Active = true;
            st.Window.GroupIndex = groupIndex;
            st.Window.StartStep = v13SimStep;
            st.Window.EndStep = def.WindowSteps > 0 ? v13SimStep + def.WindowSteps : v13SimStep + 1;
            st.Window.SourceActionSeq = sourceActionSeq;
            st.Window.TargetIds = targets != null ? new HashSet<int>(targets) : null;
            st.Window.PrimaryEnemyId = primaryEnemyId;
            st.Window.Center = center;
            st.Window.ZoneId = zoneId;
        }

        // 统一联动派生结算：走正常扣血与击破，禁止再次开窗、印记、返怒、派生击破技能。
        private bool ExecuteSynergy(int groupIndex, int responderHero, int assistHero, int rootActionSeq, List<EnemyUnit> targets, float rawPower, string tag)
        {
            if (inSynergyResolve || targets == null || targets.Count == 0 || rawPower <= 0f) return false;
            var st = synergyStates[groupIndex];
            var def = EndlessSynergies.Get(groupIndex);
            if (v13SimStep < st.CooldownReadyStep) return false;
            if (rootActionSeq > 0 && synergyConsumedRootActions.Contains(rootActionSeq)) return false;

            // 先过滤有效活体目标，按距离优先、同距按 Id 升序去重
            var unique = new HashSet<int>();
            var valid = new List<EnemyUnit>();
            for (int i = 0; i < targets.Count; i++)
            {
                var e = targets[i];
                if (e != null && e.Health > 0 && unique.Add(e.Id)) valid.Add(e);
            }
            if (valid.Count == 0) return false;
            if (valid.Count > def.MaxTargets) valid.RemoveRange(def.MaxTargets, valid.Count - def.MaxTargets);

            inSynergyResolve = true;
            int hits = 0, kills = 0;
            double actualDmg = 0;
            try
            {
                for (int i = 0; i < valid.Count; i++)
                {
                    var e = valid[i];
                    if (e.Health <= 0) continue;
                    float before = e.Health;
                    EndlessHit(responderHero, e, rawPower, false, tag);
                    float dealt = before - e.Health;
                    if (dealt > 0f)
                    {
                        hits++;
                        actualDmg += dealt;
                        if (e.Health <= 0) kills++;
                    }
                }
            }
            finally
            {
                inSynergyResolve = false;
            }

            // 只有实际命中才进入冷却、记录助攻与明细。
            if (hits == 0) return false;
            if (rootActionSeq > 0) synergyConsumedRootActions.Add(rootActionSeq);
            st.ClearWindow();
            st.CooldownReadyStep = v13SimStep + def.CooldownSteps;
            st.Triggers++;
            st.Assists++;
            SynergyTriggeredTotal[groupIndex]++;
            SynergyAssistsTotal[groupIndex]++;
            SynergyDamageTotal[groupIndex] += actualDmg;
            st.ActualDamage += actualDmg;
            if (SynergyLog.Count < SynergyLogCap)
            {
                SynergyLog.Add(new EndlessSynergyRecord
                {
                    GroupIndex = groupIndex, SourceHero = assistHero, ResponderHero = responderHero,
                    RootActionSeq = rootActionSeq, Step = v13SimStep, Hits = hits, Kills = kills, ActualDamage = actualDmg
                });
            }
            bool first = !st.FirstAnnounced;
            st.FirstAnnounced = true;
            var ev = Emit("endless_synergy", EndlessRoster.Get(responderHero).Id,
                valid[0].Position, valid[0].Position, (float)actualDmg,
                first ? def.TriggerText : def.Name, valid[0].Id);
            ev.ActionKey = "synergy." + def.Id;
            ev.RootSequence = rootActionSeq;
            ev.Segment = groupIndex;
            ev.Phase = first ? "first" : "repeat";
            return true;
        }

        private List<EnemyUnit> SortEnemiesNear(Point2 center, float range, int maxCount, int excludeId = -1)
        {
            var list = new List<EnemyUnit>();
            foreach (var e in Enemies)
            {
                if (e.Health <= 0 || e.Id == excludeId) continue;
                if (Point2.Distance(e.Position, center) <= range) list.Add(e);
            }
            list.Sort((a, b) =>
            {
                int c = Point2.Distance(a.Position, center).CompareTo(Point2.Distance(b.Position, center));
                return c != 0 ? c : a.Id.CompareTo(b.Id);
            });
            if (list.Count > maxCount) list.RemoveRange(maxCount, list.Count - maxCount);
            return list;
        }

        // ---- 各联动钩子 ----
        // 0 长坂合击：张飞怒吼实际拉动 >= 3 人开窗；关羽主刀命中其中一人触发
        private void V13OnZhangFeiPull(int seq, HashSet<int> pulledIds, Point2 center)
        {
            if (pulledIds != null && pulledIds.Count >= 3)
                OpenSynergyWindow(0, seq, pulledIds, 0, center);
        }

        // 1 火借东风：陆逊火种跳入周瑜主火场时立即触发一次
        private void V13OnLuXunSeedJump(EnemyUnit landed, int seedSeq)
        {
            if (!V13SynergyEnabled(1) || landed == null || landed.Health <= 0) return;
            var st = synergyStates[1];
            if (v13SimStep < st.CooldownReadyStep) return;
            bool inFire = false;
            for (int i = 0; i < endlessFires.Count; i++)
            {
                var f = endlessFires[i];
                if (Time < f.End && Point2.Distance(landed.Position, f.At) <= f.Radius) { inFire = true; break; }
            }
            if (!inFire) return;
            var neighbors = SortEnemiesNear(landed.Position, 160f, 1, landed.Id);
            if (neighbors.Count == 0) return;
            ExecuteSynergy(1, 12, 2, seedSeq, neighbors, BasePower(12) * 0.60f, "synergy");
        }

        // 2 冰河破阵：赵云主枪命中正在冻结的目标
        private void V13OnZhaoYunMainHit(int rootSeq, EnemyUnit hit)
        {
            if (!V13SynergyEnabled(2) || hit == null) return;
            EndlessFrost frost;
            if (!endlessFrost.TryGetValue(hit.Id, out frost) || !frost.Frozen || Time >= frost.FreezeEnd) return;
            var neighbors = SortEnemiesNear(hit.Position, 130f, 3, hit.Id);
            if (neighbors.Count == 0) return;
            ExecuteSynergy(2, 1, 10, rootSeq, neighbors, BasePower(1) * 0.35f, "synergy");
        }

        // 3 霸王鸣炮：Rev 1 携兵 >= 2；Rev 2 携兵 >= 2 或 (携兵 >= 1 且落点有守兵 >= 1)，孙尚香判定半径 160 -> 210。
        private void V13OnSunCeCarried(int seq, int carriedCount, int guardCount, Point2 landPos)
        {
            bool trigger = V13Rev2 ? (carriedCount >= 2 || (carriedCount >= 1 && guardCount >= 1)) : (carriedCount >= 2);
            if (trigger)
                OpenSynergyWindow(3, seq, null, 0, landPos);
        }
        private void V13OnSunShangxiangMainBomb(int rootSeq, Point2 bombAt)
        {
            if (!V13SynergyEnabled(3)) return;
            var st = synergyStates[3];
            if (!st.Window.Active || v13SimStep >= st.Window.EndStep) return;
            float maxDist = V13Rev2 ? 210f : 160f;
            if (Point2.Distance(bombAt, st.Window.Center) > maxDist) return;
            var targets = SortEnemiesNear(st.Window.Center, 145f, 5);
            ExecuteSynergy(3, 14, 11, rootSeq, targets, BasePower(14) * 0.35f, "synergy");
        }

        // 4 虎卫应援：敌人越过夏侯惇警戒线后开窗，在 1.5s 内迎击窗主；Rev 2 若窗主未在外圈则迎击最近一名已越线且位于典韦外圈的活敌。
        private void V13OnXiahouCross(EnemyUnit crossed)
        {
            if (!V13SynergyEnabled(4) || crossed == null || crossed.Health <= 0) return;
            var st = synergyStates[4];
            if (v13SimStep < st.CooldownReadyStep) return;
            var targets = new HashSet<int> { crossed.Id };
            OpenSynergyWindow(4, ++endlessSeq, targets, crossed.Id, crossed.Position);
            V13TryTriggerTigerAssist();
        }
        private void V13TryTriggerTigerAssist()
        {
            if (!V13SynergyEnabled(4)) return;
            var st = synergyStates[4];
            if (v13SimStep < st.CooldownReadyStep) return;
            HeroUnit dw = EndlessUnit(7);
            if (dw == null) return;
            float r = DianWeiRadius();
            bool winOpen = st.Window.Active && v13SimStep < st.Window.EndStep;
            if (!winOpen && !V13Rev2) return;
            if (winOpen)
            {
                var primary = Enemies.Find(x => x.Id == st.Window.PrimaryEnemyId && x.Health > 0);
                if (primary != null)
                {
                    float d = Point2.Distance(primary.Position, dw.Position);
                    if (d > r && d <= r + 90f)
                    {
                        ExecuteSynergy(4, 7, 8, st.Window.SourceActionSeq, new List<EnemyUnit> { primary }, BasePower(7) * 0.90f, "synergy");
                        return;
                    }
                }
                else if (!V13Rev2)
                {
                    st.ClearWindow();
                    return;
                }
            }
            if (!V13Rev2) return;
            // Rev 2：无论窗主是否已离远/阵亡，凡已越过夏侯惇警戒线且进入典韦 (r, r+90] 外圈的活敌，
            // 均在 6s 冷却外触发一次单目标 90% 威力迎击（兼顾典韦在席位 2/3/4 远离 370 警戒线的真实情况）。
            EnemyUnit fallback = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Enemies.Count; i++)
            {
                var cand = Enemies[i];
                if (cand.Health <= 0 || !xiahouSeen.Contains(cand.Id)) continue;
                float d = Point2.Distance(cand.Position, dw.Position);
                if (d <= r || d > r + 90f) continue;
                if (d < bestDist || (d == bestDist && (fallback == null || cand.Id < fallback.Id)))
                {
                    bestDist = d;
                    fallback = cand;
                }
            }
            if (fallback != null)
            {
                int seq = winOpen ? st.Window.SourceActionSeq : ++endlessSeq;
                ExecuteSynergy(4, 7, 8, seq, new List<EnemyUnit> { fallback }, BasePower(7) * 0.90f, "synergy");
            }
        }

        // 5 飞矢夺旗：张辽挂旗开窗；黄忠主箭命中旗主触发
        private void V13OnZhangLiaoFlag(int seq, int targetId, Point2 at)
        {
            OpenSynergyWindow(5, seq, null, targetId, at);
        }
        private void V13OnHuangZhongMainArrow(int rootSeq, EnemyUnit hit)
        {
            if (!V13SynergyEnabled(5) || hit == null || hit.Health <= 0) return;
            var st = synergyStates[5];
            if (!st.Window.Active || v13SimStep >= st.Window.EndStep || st.Window.PrimaryEnemyId != hit.Id) return;
            ExecuteSynergy(5, 5, 6, rootSeq, new List<EnemyUnit> { hit }, BasePower(5) * 0.85f, "synergy");
        }

        // 6 轻骑截道：马超主骑命中开窗；甘宁跳至同一目标触发
        private void V13OnMaChaoMainHit(int rootSeq, HashSet<int> hitIds, Point2 at)
        {
            if (hitIds != null && hitIds.Count > 0)
                OpenSynergyWindow(6, rootSeq, hitIds, 0, at);
        }
        private void V13OnGanNingLeapHit(int rootSeq, EnemyUnit hit)
        {
            if (!V13SynergyEnabled(6) || hit == null || hit.Health <= 0) return;
            var st = synergyStates[6];
            if (!st.Window.Active || v13SimStep >= st.Window.EndStep || st.Window.TargetIds == null || !st.Window.TargetIds.Contains(hit.Id)) return;
            ExecuteSynergy(6, 13, 4, rootSeq, new List<EnemyUnit> { hit }, BasePower(13) * 0.70f, "synergy");
        }

        // 7 伏谋断后：关羽主刀命中司马懿主印宿主开窗；2s 内该印自然结算时宿主仍在触发
        private void V13OnGuanYuMainHit(int rootSeq, EnemyUnit hit)
        {
            if (hit == null) return;
            // 0 长坂合击
            if (V13SynergyEnabled(0))
            {
                var st0 = synergyStates[0];
                if (st0.Window.Active && v13SimStep < st0.Window.EndStep && st0.Window.TargetIds != null && st0.Window.TargetIds.Contains(hit.Id))
                {
                    var targets = SortEnemiesNear(hit.Position, 120f, 4);
                    ExecuteSynergy(0, 0, 3, rootSeq, targets, BasePower(0) * 0.40f, "synergy");
                }
            }
            // 7 伏谋断后
            if (V13SynergyEnabled(7))
            {
                for (int i = 0; i < endlessShadows.Count; i++)
                {
                    var sh = endlessShadows[i];
                    if (!sh.Sub && sh.EnemyId == hit.Id && sh.End > Time)
                    {
                        OpenSynergyWindow(7, rootSeq, null, hit.Id, hit.Position);
                        break;
                    }
                }
            }
        }
        private void V13OnSimaShadowExpire(EndlessShadow sh, EnemyUnit host)
        {
            if (!V13SynergyEnabled(7) || sh == null || sh.Sub || host == null || host.Health <= 0) return;
            var st = synergyStates[7];
            if (!st.Window.Active || v13SimStep >= st.Window.EndStep || st.Window.PrimaryEnemyId != host.Id) return;
            ExecuteSynergy(7, 9, 0, st.Window.SourceActionSeq, new List<EnemyUnit> { host }, BasePower(9) * 0.65f, "synergy");
        }

        // ---------- 阶段 E：显示波号修正、六波主题、挑战追踪、损失归因 ----------
        private void V13OnBeginWave(WaveDefinition wave, int displayWave)
        {
            EnsureV13Systems();
            if (V13Config != null && V13Config.EnableWaveThemes)
            {
                EndlessThemes.ApplyToWaveCopy(wave, displayWave, V13Config);
                if (displayWave >= 49)
                {
                    if (V13Config.EliteHpMul49 > 0f && V13Config.EliteHpMul49 != 1f)
                    {
                        foreach (var g in wave.Groups)
                            if (g.EnemyId == "elite") g.HealthScale *= V13Config.EliteHpMul49;
                    }
                    if (V13Rev2)
                    {
                        float allMul = V13Config.LateHpScale49 > 0f ? V13Config.LateHpScale49 : 1f;
                        float bossMul = V13Config.LateBossHpScale49 > 0f ? V13Config.LateBossHpScale49 : 1f;
                        if (allMul != 1f || bossMul != 1f)
                        {
                            foreach (var g in wave.Groups)
                            {
                                var ed = database.Enemies.Find(x => x.Id == g.EnemyId);
                                bool isBoss = ed != null && ed.IsBoss;
                                if (isBoss) g.HealthScale *= bossMul;
                                else g.HealthScale *= allMul;
                            }
                        }
                    }
                }
            }
            EndlessChallenge.BeginWave(displayWave);
            for (int i = 0; i < EndlessSynergies.GroupCount; i++)
                if (V13SynergyEnabled(i)) SynergyActiveWaves[i]++;
        }

        private void V13OnEnemySpawned(EnemyDefinition def)
        {
            EnsureV13Systems();
            EndlessChallenge.OnEnemySpawned(def.Id, def.IsBoss);
        }

        private void V13OnEnemyKilled(EnemyDefinition def)
        {
            EnsureV13Systems();
            EndlessChallenge.OnEnemyKilled(def.Id, def.IsBoss);
        }

        private void V13OnEnemyLeaked(EnemyUnit enemy, int actualLoss)
        {
            EnsureV13Systems();
            int loss = V13Rev2 ? Math.Max(0, actualLoss) : enemy.Definition.CastleDamage;
            EndlessChallenge.OnEnemyLeaked(enemy.Definition.Id, enemy.Definition.IsBoss, loss);
            EndlessDamageLossEntry entry = null;
            for (int i = 0; i < EndlessLossByType.Count; i++)
                if (EndlessLossByType[i].EnemyId == enemy.Definition.Id) { entry = EndlessLossByType[i]; break; }
            if (entry == null)
            {
                entry = new EndlessDamageLossEntry
                {
                    EnemyId = enemy.Definition.Id,
                    EnemyName = enemy.Definition.Name,
                    IsBoss = enemy.Definition.IsBoss
                };
                EndlessLossByType.Add(entry);
            }
            entry.Leaks++;
            entry.CastleDamage += loss;
        }

        private void V13OnWaveCleared(int displayWave)
        {
            EnsureV13Systems();
            EndlessChallenge.OnWaveCleared(displayWave);
            // 清波清联动窗口，保留冷却
            for (int i = 0; i < synergyStates.Length; i++) synergyStates[i].ClearWindow();
            synergyConsumedRootActions.Clear();
            hardControlLastEnd.Clear();
        }

        private void V13OnDefeat()
        {
            EnsureV13Systems();
            EndlessChallenge.FinalizeUnfinishedSegment();
        }

        public bool EndlessAllMaxV13()
        {
            if (Endless == null || Endless.Roster.Count < EndlessRoster.MaxSeats) return false;
            int limit = Endless.RankLimit;
            for (int i = 0; i < Endless.Roster.Count; i++)
                if (Endless.HeroTotal(Endless.Roster[i]) < limit) return false;
            return true;
        }

        public string EndlessActiveSynergySummary(int hero)
        {
            if (Endless == null) return "";
            var rel = EndlessSynergies.RelatedTo(Endless, hero);
            if (rel.Count == 0) return "";
            var d = rel[0];
            bool unlocked = V13Rev2 ? EndlessSynergies.IsUnlockedIfHired(Endless, d.Index, hero) : EndlessSynergies.IsUnlocked(Endless, d.Index);
            string suffix = "";
            if (!unlocked)
            {
                string missing = V13Rev2 ? EndlessSynergies.MissingPrereqText(Endless, d.Index, hero) : "待觉醒";
                suffix = string.IsNullOrEmpty(missing) ? "（待觉醒）" : "（" + missing + "）";
            }
            string first = d.Name + suffix;
            return rel.Count == 1 ? first : first + " 另有 " + (rel.Count - 1) + " 组";
        }
    }
}

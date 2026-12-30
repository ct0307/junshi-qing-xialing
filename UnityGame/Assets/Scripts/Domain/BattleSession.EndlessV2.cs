using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        public bool V2Rules { get { return Endless != null && Endless.V2Rules; } }

        private int v2NextLaneIndex;
        private int v2WaveLeakedCount;
        private int v2WeakKillCounter;
        private int v2MedKillCounter;
        public readonly double[] EndlessBossDamage = new double[EndlessRoster.MaxPool];
        public readonly int[] EndlessV2Crits = new int[EndlessRoster.MaxPool];
        private bool IsV2Rc4 { get { return Endless != null && Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc4; } }
        private bool IsV2Rc6 { get { return V2Rules && Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc6; } }
        private bool IsV2Rc5 { get { return Endless != null && Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc5; } }
        private readonly Dictionary<long, float> v2ShatterNextAt = new Dictionary<long, float>();
        private readonly Dictionary<int, float> v2ActiveWavePeak = new Dictionary<int, float>();
        private readonly Dictionary<int, float> v2WaveAvgPeakProgress = new Dictionary<int, float>();
        private int v2PeakTrackedWave;
        private float v2Rc2Growth1 = 1.145f;
        private float v2Rc2Growth2 = 1.195f;
        private float v2Rc2Growth3 = 1.215f;

        public float V2AvgEnemyPeakProgress
        {
            get { return GetV2EnemyPeakAverageInRange(1, 999); }
        }

        public float GetV2WaveAvgPeakProgress(int wave)
        {
            float val;
            return v2WaveAvgPeakProgress.TryGetValue(wave, out val) ? val : -1f;
        }

        public float GetV2EnemyPeakAverageInRange(int minWave, int maxWave)
        {
            float sum = 0f;
            int cnt = 0;
            foreach (var kv in v2WaveAvgPeakProgress)
            {
                if (kv.Key >= minWave && kv.Key <= maxWave)
                {
                    sum += kv.Value;
                    cnt++;
                }
            }
            return cnt > 0 ? sum / cnt : 0f;
        }

        public void SetV2Rc2Curves(float g1, float g2, float g3)
        {
            v2Rc2Growth1 = g1;
            v2Rc2Growth2 = g2;
            v2Rc2Growth3 = g3;
        }

        private void RecordV2EnemyPeaks()
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyUnit e = Enemies[i];
                if (e == null) continue;
                float prev;
                if (!v2ActiveWavePeak.TryGetValue(e.Id, out prev) || e.Progress > prev)
                    v2ActiveWavePeak[e.Id] = e.Progress;
            }
        }

        private void FinalizeV2WavePeaks(int wave)
        {
            if (wave <= 0 || v2ActiveWavePeak.Count == 0) return;
            float sum = 0f;
            foreach (var kv in v2ActiveWavePeak) sum += kv.Value;
            v2WaveAvgPeakProgress[wave] = sum / v2ActiveWavePeak.Count;
            v2ActiveWavePeak.Clear();
        }
        private EndlessRng v2CombatRng;
        private int v2ProcDepth;
        private EnemyUnit v2MainTarget;
        private readonly List<V2FireZone> v2FireZones = new List<V2FireZone>();
        private readonly Dictionary<int, float> v2DragonSlayerNextAt = new Dictionary<int, float>();
        private readonly List<V2DelayedHit> v2Delayed = new List<V2DelayedHit>();
        private float v2ZhangRage;
        private int v2ZhangLiaoFlagId;
        private float v2DianRage;
        private int v2XiahouCharges;
        private readonly HashSet<int> v2XiahouCrossed = new HashSet<int>();
        private readonly Dictionary<int, float> v2GanBells = new Dictionary<int, float>();
        private readonly Dictionary<int, V2SimaMark> v2SimaMarks = new Dictionary<int, V2SimaMark>();
        private readonly Dictionary<int, V2FrostState> v2Frost = new Dictionary<int, V2FrostState>();
        private readonly Dictionary<int, float> v2LuXunFlares = new Dictionary<int, float>();
        private float v2LuXunTick;
        public const float V2XiahouGuardProgress = 0.28f;
        private readonly float[] v2SynergyReadyAt = new float[EndlessSynergies.GroupCount];
        private readonly float[] v2SynergyWindowUntil = new float[EndlessSynergies.GroupCount];
        private readonly Point2[] v2SynergyWindowPos = new Point2[EndlessSynergies.GroupCount];
        private readonly int[] v2SynergyTriggers = new int[EndlessSynergies.GroupCount];

        public int GetV2SynergyTriggerCount(int groupIndex)
        {
            if (groupIndex < 0 || groupIndex >= v2SynergyTriggers.Length) return 0;
            return v2SynergyTriggers[groupIndex];
        }

        public bool GetV2XiahouGuardPosition(out Point2 guardPos)
        {
            guardPos = new Point2(580f, 360f);
            if (!V2Rules || Endless == null || !Endless.Roster.Contains(8)) return false;
            var route = FindV2MainRoute();
            if (route != null && route.Points != null && route.Points.Count >= 2)
            {
                float targetDist = RouteLen(route) * V2XiahouGuardProgress;
                float walked = 0f;
                for (int i = 0; i < route.Points.Count - 1; i++)
                {
                    Point2 a = route.Points[i], b = route.Points[i + 1];
                    float seg = Point2.Distance(a, b);
                    if (walked + seg >= targetDist && seg > 0.01f)
                    {
                        float t = (targetDist - walked) / seg;
                        guardPos = new Point2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                        return true;
                    }
                    walked += seg;
                }
            }
            return true;
        }

        private RouteDefinition FindV2MainRoute()
        {
            if (Enemies != null && Enemies.Count > 0 && Enemies[0].Route != null) return Enemies[0].Route;
            return null;
        }

        private static float RouteLen(RouteDefinition r)
        {
            float sum = 0f;
            if (r == null || r.Points == null) return 0f;
            for (int i = 0; i < r.Points.Count - 1; i++)
                sum += Point2.Distance(r.Points[i], r.Points[i + 1]);
            return sum;
        }

        private sealed class V2DelayedHit
        {
            public int HeroId, Seat;
            public Point2 From, At;
            public float FireAt, Radius, Coef;
            public string ActionKey, Label;
            public bool PushBack, AllowProc;
        }

        private sealed class V2SimaMark
        {
            public int HeroId, Seat, EnemyId;
            public Point2 LastPos;
            public float End, NextSword;
            public bool HasSword, HasStun, HasExpand, HasJump;
            public bool Rc7Secondary;
            public float Recorded;
        }

        private sealed class V2FrostState
        {
            public int Stacks;
            public float FreezeEnd;
            public float ImmuneUntil;
            public bool Frozen;
        }

        private sealed class V2FireZone
        {
            public int HeroId, Seat;
            public Point2 At;
            public float Radius, End, NextTick, NextWave;
            public bool HasWave, HasBurnout;
            public string Kind; // null/"fire", "rift", "fog", "line"
        }

        private void AdvanceEndlessV2()
        {
            if (Endless == null || Endless.V2 == null) return;
            RecordV2EnemyPeaks();
            AdvanceV2FireZones();
            AdvanceV2Delayed();
            AdvanceV2PersistentStates();
            if (IsV2Rc7) AdvanceRc7Aftereffects();
            if (HasOrderSystem) AdvanceOrderTick();

            for (int i = 0; i < Endless.Roster.Count; i++)
            {
                int h = Endless.Roster[i];
                // 张飞前线蓄怒：敌群越密攒越快，满怒自动释放震吼
                if (h == 3 && Enemies.Count > 0 && (!IsV2Rc7 || Enemies.Count >= 3))
                {
                    int near = Math.Min(6, Enemies.Count);
                    v2ZhangRage += (0.5f + near * 0.25f) * (1f / 30f);
                }
                if (Time < readyEndless[h]) continue;
                if (Enemies.Count == 0) continue;
                if (CastEndlessV2(h, i))
                {
                    EndlessCasts[h]++;
                    readyEndless[h] = Time + (IsV2Rc7 ? Rc7NextAttackDelay(h) : ComputeV2AttackInterval(h));
                }
            }
        }

        private void AdvanceV2Delayed()
        {
            for (int i = v2Delayed.Count - 1; i >= 0; i--)
            {
                V2DelayedHit d = v2Delayed[i];
                if (Time < d.FireAt) continue;
                v2Delayed.RemoveAt(i);
                EmitV2Effect(d.ActionKey, d.HeroId, d.Seat, d.From, d.At, d.Radius, d.Label);
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0) continue;
                    if (Point2.Distance(e.Position, d.At) <= d.Radius)
                    {
                        if (d.PushBack) ShiftEnemy(e, -28f);
                        ApplyV2Hit(d.HeroId, d.Seat, e, d.Coef, d.ActionKey, d.AllowProc, false);
                    }
                }
            }
        }

        private void AdvanceV2PersistentStates()
        {
            // 甘宁铜铃齐响爆炸 (2s 到期)
            if (v2GanBells.Count > 0)
            {
                var fired = new List<int>();
                foreach (var kv in v2GanBells) if (Time >= kv.Value) fired.Add(kv.Key);
                for (int i = 0; i < fired.Count; i++)
                {
                    int eid = fired[i];
                    v2GanBells.Remove(eid);
                    var host = Enemies.Find(x => x.Id == eid);
                    if (host != null && host.Health > 0f && Endless.Roster.Contains(13))
                    {
                        int seat = Endless.Roster.IndexOf(13);
                        float r = 115f * ComputeV2AreaScale(13);
                        EmitV2Effect("v2.gan.bell", 13, seat, host.Position, host.Position, r, "铜铃爆裂");
                        foreach (EnemyUnit e in Enemies.ToArray())
                            if (e.Health > 0 && Point2.Distance(e.Position, host.Position) <= r)
                                ApplyV2Hit(13, seat, e, 0.90f, "v2.gan.bell", false, false);
                    }
                }
            }

            // 司马懿紫金法印：幽影落剑 + 2.5s 到期引爆 / 亡魂迁印
            if (v2SimaMarks.Count > 0)
            {
                var done = new List<int>();
                foreach (var kv in v2SimaMarks)
                {
                    V2SimaMark m = kv.Value;
                    EnemyUnit host = Enemies.Find(x => x.Id == m.EnemyId);
                    bool alive = host != null && host.Health > 0f;
                    if (alive) m.LastPos = host.Position;

                    if (alive && m.HasSword && Time >= m.NextSword)
                    {
                        m.NextSword = Time + 0.80f;
                        EmitV2Effect("v2.sima.sword", m.HeroId, m.Seat, m.LastPos, m.LastPos, 72f, "幽影落剑");
                        ApplyV2Hit(m.HeroId, m.Seat, host, 0.65f, "v2.sima.sword", false, false);
                    }
                    if (!alive || Time >= m.End)
                    {
                        done.Add(kv.Key);
                        bool rc4Mark = IsV2Rc4;
                        float r = rc4Mark
                            ? ((m.HasExpand ? 108f : 82f) * ComputeV2AreaScale(m.HeroId))
                            : ((m.HasExpand ? 165f : 115f) * ComputeV2AreaScale(m.HeroId));
                        EmitV2Effect(m.HasExpand ? "v2.sima.expand" : "v2.sima.pop", m.HeroId, m.Seat, m.LastPos, m.LastPos, r, "鬼谋印爆");
                        if (m.HasStun) EmitV2Effect("v2.sima.stun", m.HeroId, m.Seat, m.LastPos, m.LastPos, r, "阴雷定身");
                        float bonus = m.Recorded * (Endless.Awaken[m.HeroId] == 1 ? 0.45f : 0.25f);
                        float coef = 1.15f + Math.Min(1.5f, bonus / 100f);
                        if (IsV2Rc7 && !alive)
                        {
                            EnemyUnit next = FindV2NearestTargets(m.LastPos, float.MaxValue, 1, null).Find(x => x.Health > 0);
                            Rc7ExtraDamage(m.HeroId, m.Seat, next, Math.Min(Rc7BaseDamage(m.HeroId), m.Recorded * .40f), "transfer_seal");
                        }
                        else if (rc4Mark)
                        {
                            var targets = FindV2NearestTargets(m.LastPos, r, m.HasExpand ? 5 : 3, host);
                            for (int ti = 0; ti < targets.Count; ti++)
                            {
                                EnemyUnit e = targets[ti];
                                if (m.HasStun) EndlessSlow(e, 1.0f, 0.25f);
                                ApplyV2Hit(m.HeroId, m.Seat, e, coef, m.HasExpand ? "v2.sima.expand" : "v2.sima.pop", false, false);
                            }
                        }
                        else
                        {
                            foreach (EnemyUnit e in Enemies.ToArray())
                            {
                                if (e.Health <= 0 || Point2.Distance(e.Position, m.LastPos) > r) continue;
                                if (m.HasStun) EndlessSlow(e, 1.0f, 0.25f);
                                ApplyV2Hit(m.HeroId, m.Seat, e, coef, m.HasExpand ? "v2.sima.expand" : "v2.sima.pop", false, false);
                            }
                        }
                        if (IsV2Rc7 && alive && Rc7DeepStudyHero == m.HeroId)
                        {
                            if (Endless.Awaken[m.HeroId] == 1 && !m.Rc7Secondary)
                            {
                                var next = Rc7First(host, false, false, x => x != host && IsRc7Strong(x) && !v2SimaMarks.ContainsKey(x.Id));
                                if (next != null) rc7NewMarks.Add(new V2SimaMark { HeroId = m.HeroId, Seat = m.Seat, EnemyId = next.Id,
                                    LastPos = next.Position, End = Time + 1.25f, NextSword = Time + .8f, Rc7Secondary = true });
                            }
                            else if (Endless.Awaken[m.HeroId] == 2)
                                Rc7Sweep(m.HeroId, m.Seat, host, 3, Math.Min(.5f, coef * .2f), "seal_spread", false, x => x != host);
                        }
                        if (!IsV2Rc7 && !alive && m.HasJump)
                        {
                            EnemyUnit next = FindV2FrontlineTarget(true, false);
                            EmitV2Effect("v2.sima.jump", m.HeroId, m.Seat, m.LastPos, next != null ? next.Position : m.LastPos, 95f, "亡魂迁印");
                            if (next != null) ApplyV2Hit(m.HeroId, m.Seat, next, 0.85f, "v2.sima.jump", false, false);
                        }
                    }
                }
                for (int i = 0; i < done.Count; i++) v2SimaMarks.Remove(done[i]);
                if (IsV2Rc7)
                {
                    foreach (V2SimaMark mark in rc7NewMarks) v2SimaMarks[mark.EnemyId] = mark;
                    rc7NewMarks.Clear();
                }
            }

            // 郭嘉冰冻解冻 + 二次凝霜/冰锥
            if (v2Frost.Count > 0)
            {
                var thawed = new List<int>();
                foreach (var kv in v2Frost)
                {
                    if (kv.Value.Frozen && Time >= kv.Value.FreezeEnd)
                        thawed.Add(kv.Key);
                }
                for (int i = 0; i < thawed.Count; i++)
                {
                    int eid = thawed[i];
                    V2FrostState fs = v2Frost[eid];
                    fs.Frozen = false;
                    fs.Stacks = 0;
                    if (IsV2Rc4)
                    {
                        fs.ImmuneUntil = Time + 3.0f;
                        var thawedHost = Enemies.Find(x => x.Id == eid && x.Health > 0f);
                        if (thawedHost != null && thawedHost.SlowFactor < 0.70f)
                        {
                            thawedHost.SlowFactor = 1f;
                            thawedHost.SlowUntil = Time;
                        }
                    }
                    if (Endless.Roster.Contains(10) && Endless.V2.Heroes[10].BasicLearned[5])
                    {
                        var host = Enemies.Find(x => x.Id == eid && x.Health > 0f);
                        if (host != null)
                        {
                            int seat = Endless.Roster.IndexOf(10);
                            EmitV2Effect("v2.guo.refreeze", 10, seat, host.Position, host.Position, 120f, "二次凝霜");
                            EndlessSlow(host, 1.4f, 0.55f);
                        }
                    }
                    if (IsV2Rc7 && Rc7DeepStudyHero == 10 && Endless.Awaken[10] == 1)
                        EndlessSlow(Enemies.Find(x => x.Id == eid), 1f, .8f);
                }
            }

            // 陆逊火焰燎身持续喷火星灼烧
            if (v2LuXunFlares.Count > 0 && Time >= v2LuXunTick)
            {
                v2LuXunTick = Time + 0.85f;
                int seat = Endless.Roster.IndexOf(12);
                var expired = new List<int>();
                IEnumerable<KeyValuePair<int, float>> flareEntries = IsV2Rc7 ?
                    new List<KeyValuePair<int, float>>(v2LuXunFlares) : (IEnumerable<KeyValuePair<int, float>>)v2LuXunFlares;
                foreach (var kv in flareEntries)
                {
                    if (Time >= kv.Value) { expired.Add(kv.Key); continue; }
                    if (seat < 0) continue;
                    var host = Enemies.Find(x => x.Id == kv.Key && x.Health > 0f);
                    if (host != null)
                    {
                        EmitV2Effect("v2.luxun.flare", 12, seat, host.Position, host.Position, 65f, "火焰燎身");
                        float flareCoef = IsV2Rc9 ? (Endless.V2.Heroes[12].BasicLearned[5] ? 0.50f : 0.28f) : 0.35f;
                        ApplyV2Hit(12, seat, host, flareCoef, "v2.luxun.flare", false, false);
                    }
                }
                for (int i = 0; i < expired.Count; i++) v2LuXunFlares.Remove(expired[i]);
            }
        }

        private void BurnOut(V2FireZone z, float fraction)
        {
            if (!z.HasBurnout || fraction <= 0f) return;
            float radius = z.Radius * 1.35f;
            EmitV2Effect("v2.zhou.burnout", z.HeroId, z.Seat, z.At, z.At, radius, "熄灭大爆");
            foreach (EnemyUnit enemy in Enemies.ToArray())
                if (enemy.Health > 0 && Point2.Distance(enemy.Position, z.At) <= radius)
                    ApplyV2Hit(z.HeroId, z.Seat, enemy, 0.95f * fraction, "v2.zhou.burnout", false, false);
        }

        // 多名武将共用场地列表，旧火场被挤出时按已燃时间结算一次。
        private void RetireOldestZone()
        {
            var zone = v2FireZones[0];
            v2FireZones.RemoveAt(0);
            if (IsV2Rc10 && zone.HasBurnout)
                BurnOut(zone, Math.Max(0f, Math.Min(1f, 1f - (zone.End - Time) / 4f)));
        }

        private void AdvanceV2FireZones()
        {
            if (IsV2Rc7 && Rc7DeepStudyHero == 2 && Endless.Awaken[2] == 1)
            {
                foreach (EnemyUnit e in Enemies)
                {
                    bool inFire = v2FireZones.Exists(z => z.HeroId == 2 && z.End >= Time && Point2.Distance(z.At, e.Position) <= z.Radius);
                    if (!inFire) rc7FireEntry.Remove(e.Id);
                    else if (rc7FireEntry.Add(e.Id)) EndlessSlow(e, 1.2f, .75f);
                }
            }
            for (int i = v2FireZones.Count - 1; i >= 0; i--)
            {
                V2FireZone z = v2FireZones[i];
                if (Time >= z.NextTick)
                {
                    z.NextTick = Time + 0.75f;
                    foreach (EnemyUnit e in Enemies.ToArray())
                    {
                        if (e.Health <= 0) continue;
                        if (Point2.Distance(e.Position, z.At) <= z.Radius)
                        {
                            if (!IsV2Rc7 || z.HeroId != 2)
                                ApplyV2Hit(z.HeroId, z.Seat, e, 0.38f, "v2.zhou.burn", false, false);
                            else if (!v2FireZones.Exists(other => other.HeroId == 2 && other.End >= Time &&
                                other.Radius > z.Radius && Point2.Distance(other.At, e.Position) <= other.Radius) &&
                                (!rc7LastFireTick.ContainsKey(e.Id) || rc7LastFireTick[e.Id] <= Time))
                            {
                                rc7LastFireTick[e.Id] = Time + .75f;
                                Rc7Extra(z.HeroId, z.Seat, e, .38f, "fire_zone");
                            }
                        }
                    }
                }
                if (z.HasWave && Time >= z.NextWave)
                {
                    z.NextWave = Time + 1.50f;
                    float waveR = z.Radius * 1.45f;
                    EmitV2Effect("v2.zhou.wave", z.HeroId, z.Seat, z.At, z.At, waveR, "封江火浪");
                    foreach (EnemyUnit e in Enemies.ToArray())
                    {
                        if (e.Health <= 0) continue;
                        if (Point2.Distance(e.Position, z.At) <= waveR)
                        {
                            EndlessSlow(e, 1.3f, Endless.V2.Heroes[z.HeroId].RouteSpecialACount > 0 ? 0.45f : 0.65f);
                            ApplyV2Hit(z.HeroId, z.Seat, e, 0.55f, "v2.zhou.wave", false, false);
                        }
                    }
                }
                if (Time >= z.End)
                {
                    BurnOut(z, 1f);
                    v2FireZones.RemoveAt(i);
                }
            }
        }

        private List<EnemyUnit> FindV2NearestTargets(Point2 center, float radius, int maxTargets, EnemyUnit primary)
        {
            var result = new List<EnemyUnit>();
            if (maxTargets <= 0) return result;
            if (primary != null && primary.Health > 0f) result.Add(primary);
            if (result.Count >= maxTargets) return result;
            var candidates = new List<EnemyUnit>();
            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyUnit e = Enemies[i];
                if (e == null || e.Health <= 0f || e == primary) continue;
                if (Point2.Distance(e.Position, center) <= radius) candidates.Add(e);
            }
            candidates.Sort(delegate(EnemyUnit a, EnemyUnit b)
            {
                float da = Point2.Distance(a.Position, center);
                float db = Point2.Distance(b.Position, center);
                int c = da.CompareTo(db);
                return c != 0 ? c : a.Id.CompareTo(b.Id);
            });
            for (int i = 0; i < candidates.Count && result.Count < maxTargets; i++)
                result.Add(candidates[i]);
            return result;
        }

        private EnemyUnit FindV2FrontlineTarget(bool preferElite, bool preferLowHp)
        {
            EnemyUnit best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyUnit e = Enemies[i];
                if (e == null || e.Health <= 0) continue;
                float score = e.Progress * 1000f;
                // 临城时先救险，强敌也在最后一段时仍优先破将。
                if (IsV2Rc6 && preferElite && e.Progress >= .86f) score += 4000f;
                if (preferElite)
                {
                    if (e.Definition.IsBoss) score += 2000f;
                    else if (e.Definition.Id == "elite") score += 1200f;
                }
                if (preferLowHp)
                    score += (1f - (e.Health / Math.Max(1f, e.MaxHealth))) * 600f;
                if (score > bestScore) { bestScore = score; best = e; }
            }
            return best;
        }

        private void EmitV2Effect(string actionKey, int heroId, int seat, Point2 from, Point2 to, float radius, string label, string callout = null)
        {
            BattleEvent ev = Emit("v2_effect", EndlessRoster.Get(heroId).Id, from, to, 0f, label ?? actionKey);
            ev.ActionKey = actionKey;
            ev.FromHeroSeat = seat;
            ev.SkillRange = radius;
            if (!string.IsNullOrEmpty(callout)) ev.CalloutText = callout;
        }

        private void EmitV2Attack(string actionKey, int heroId, int seat, Point2 from, Point2 to, float radius, EnemyUnit target)
        {
            BattleEvent ev = Emit("v2_attack", EndlessRoster.Get(heroId).Id, from, to, 0f, actionKey, target != null ? target.Id : 0);
            ev.ActionKey = actionKey;
            ev.FromHeroSeat = seat;
            ev.SkillRange = radius;
        }

        private void MaybeEmitV2Highlight(int heroId, int seat, HeroV2Stats hs, Point2 pos)
        {
            if (hs.PendingHighlightSkill < 0 || hs.PendingHighlightSkill >= EndlessV2Defs.BasicSkillsPerHero) return;
            V2BasicSkillDef sk = EndlessV2Defs.BasicSkills[heroId][hs.PendingHighlightSkill];
            BattleEvent ev = Emit("v2_skill_highlight", EndlessRoster.Get(heroId).Id, pos, pos, hs.PendingHighlightSkill, "【新招】" + sk.Name + "！");
            ev.ActionKey = sk.Key;
            ev.FromHeroSeat = seat;
            ev.CalloutText = "【新招】" + sk.Name;
            hs.PendingHighlightSkill = -1;
        }

        // 命中点由战斗层决定，包括被护盾完全吸收的攻击。序号只控制画面错峰。
        private void RouteStrike(int hero, int seat, EnemyUnit enemy, float power, string key, bool proc, bool crit, int index)
        {
            if (IsV2Rc10 && enemy != null && enemy.Health > 0f)
            {
                BattleEvent impact = Emit("v2_route_contact", EndlessRoster.Get(hero).Id, EndlessUnit(hero).Position,
                    enemy.Position, index, key, enemy.Id);
                impact.ActionKey = key;
                impact.FromHeroSeat = seat;
            }
            ApplyV2Hit(hero, seat, enemy, power, key, proc, crit);
        }

        private bool ApplyV2Hit(int heroId, int seat, EnemyUnit target, float coef, string actionKey, bool allowProc, bool forceCrit)
        {
            if (target == null || target.Health <= 0) return false;
            HeroV2Stats hs = Endless.V2.Heroes[heroId];
            HeroUnit owner = EndlessUnit(heroId);
            if (IsV2Rc7 && rc7InPrimaryCast && v2ProcDepth == 0) rc7CastHits.Add(target.Id);
            int critTier;
            bool executed;
            float dmg = ComputeV2DamageCore(heroId, coef, target, out critTier, out executed, forceCrit, v2MainTarget == target && v2ProcDepth == 0, actionKey);
            if (dmg <= 0f) return false;

            if (IsV2Rc7)
            {
                float beforeShield = target.V2Shield;
                dmg = AbsorbRc7Shield(target, dmg, Rc7ShieldMultiplier(heroId, target, actionKey));
                Rc7OnShieldImpact(heroId, target, actionKey, beforeShield, ref dmg);
                if (dmg <= 0f)
                {
                    RecordRc7Hit(heroId, target, 0f, rc7InPrimaryCast && v2ProcDepth == 0);
                    return false;
                }
            }
            else if (IsV2Rc6)
            {
                if (target.Definition.Id=="boss_hua_xiong") target.V2RageHits++;
                float absorb=Math.Min(target.V2Shield,dmg);
                target.V2Shield-=absorb;
                dmg-=absorb;
                if (dmg<=0) return false;
            }
            float before = target.Health;
            target.Health = Math.Max(0f, target.Health - dmg);
            float actual = before - target.Health;
            if (IsV2Rc7)
            {
                Rc7OverkillDamage[heroId] += Math.Max(0f, dmg - before);
                RecordRc7Hit(heroId, target, actual, rc7InPrimaryCast && v2ProcDepth == 0);
                if (HasOrderSystem) OrderObserveControlledHit(target);
                if (rc7InPrimaryCast && v2ProcDepth == 0 && target.Health <= 0f && !IsRc7Strong(target))
                {
                    if (rc7FirstKill == null) rc7FirstKill = target;
                    rc7OrdinaryKills++;
                }
            }
            if (actual <= 0f) return false;

            bool isStrong = target.Definition.IsBoss || target.Definition.Id == "elite";
            EndlessDamage[heroId] += actual;
            EndlessHits[heroId]++;
            if (isStrong) EndlessBossDamage[heroId] += actual;
            if (critTier >= 1) EndlessV2Crits[heroId]++;
            if (target.Definition.IsBoss) ChiefDamage += actual;
            V2SimaMark sm;
            if (heroId != 9 && v2SimaMarks.TryGetValue(target.Id, out sm))
                sm.Recorded += actual * (Endless.Awaken[sm.HeroId] == 1 ? 1.5f : 1.0f);

            BattleEvent hitEv = Emit("hit", owner != null ? owner.Definition.Id : EndlessRoster.Get(heroId).Id,
                target.Position, target.Position, actual, executed ? "斩杀" : (critTier >= 1 ? "暴击" : "命中"), target.Id);
            hitEv.ActualDamage = actual;
            hitEv.ActionKey = actionKey;
            hitEv.CritTier = critTier;
            hitEv.FromHeroSeat = seat;
            if (executed) hitEv.CalloutText = "斩杀！";

            bool killed = false;
            if (target.Health <= 0f && !Rc6Revive(target) && endlessKilled.Add(target.Id))
            {
                EndlessKills[heroId]++;
                killed = true;
                Kill(target, owner);
                if (IsV2Rc7 && heroId == 5 && target == v2MainTarget && !IsRc7Strong(target) &&
                    actionKey == "v2.huang.arrow" && rc7HuangArrowCast != rc7AttackSerial)
                {
                    rc7HuangArrowCast = rc7AttackSerial;
                    var next = Rc7First(target, true, true, x => x.Route == target.Route);
                    Rc7ExtraDamage(heroId, seat, next, Math.Min(Rc7BaseDamage(heroId) * .60f, Math.Max(0f, dmg - before) * .35f), "pierce_leftover");
                }
            }

            bool innateBk = IsV2Rc5 && EndlessV2Defs.HasInnateBossKiller(heroId, Endless.Awaken[heroId]);
            // 破将强与乙路双修命中敌将或精锐，碎伤比例 rev7 为 1.5%，rev8 为 1.2%（分将分敌 1.2s 冷却，可与屠龙破军叠加）
            if (allowProc && innateBk && target.Health > 0f && isStrong)
            {
                long sKey = (long)heroId * 1000000L + target.Id;
                float nextShatter;
                if (!v2ShatterNextAt.TryGetValue(sKey, out nextShatter) || Time >= nextShatter)
                {
                    v2ShatterNextAt[sKey] = Time + EndlessV2Defs.BossKillerShatterCooldown;
                    float shatterDmg = target.MaxHealth * (IsV2Rc6 ? .012f : EndlessV2Defs.BossKillerShatterRatio);
                    if (shatterDmg > 0f)
                    {
                        float bs = target.Health;
                        target.Health = Math.Max(0f, target.Health - shatterDmg);
                        float actS = bs - target.Health;
                        if (IsV2Rc7) RecordRc7Hit(heroId, target, actS, false);
                        if (actS > 0f)
                        {
                            EndlessDamage[heroId] += actS;
                            EndlessBossDamage[heroId] += actS;
                            if (target.Definition.IsBoss) ChiefDamage += actS;
                            BattleEvent shEv = Emit("hit", owner != null ? owner.Definition.Id : EndlessRoster.Get(heroId).Id,
                                target.Position, target.Position, actS, "破甲碎伤", target.Id);
                            shEv.ActualDamage = actS;
                            shEv.ActionKey = "v2.bosskiller.shatter";
                            shEv.CritTier = 1;
                            shEv.FromHeroSeat = seat;
                            shEv.CalloutText = "碎甲！";
                            if (target.Health <= 0f && !Rc6Revive(target) && endlessKilled.Add(target.Id))
                            {
                                EndlessKills[heroId]++;
                                killed = true;
                                Kill(target, owner);
                            }
                        }
                    }
                }
            }

            // 绝世红卡：屠龙破军（对 Boss/精锐 3% 最大生命真实伤害，单敌 0.8s 冷却，无视护甲）
            if (allowProc && hs.HasMythicDragonSlayer && target.Health > 0f && isStrong)
            {
                float nextAllowed;
                if (!v2DragonSlayerNextAt.TryGetValue(target.Id, out nextAllowed) || Time >= nextAllowed)
                {
                    v2DragonSlayerNextAt[target.Id] = Time + EndlessV2Defs.DragonSlayerCooldown;
                    float trueDmg = target.MaxHealth * EndlessV2Defs.DragonSlayerMaxHpRatio;
                    if (trueDmg > 0f)
                    {
                        float b2 = target.Health;
                        target.Health = Math.Max(0f, target.Health - trueDmg);
                        float act2 = b2 - target.Health;
                        if (IsV2Rc7) RecordRc7Hit(heroId, target, act2, false);
                        if (act2 > 0f)
                        {
                            EndlessDamage[heroId] += act2;
                            EndlessBossDamage[heroId] += act2;
                            if (target.Definition.IsBoss) ChiefDamage += act2;
                            BattleEvent dsEv = Emit("hit", owner != null ? owner.Definition.Id : EndlessRoster.Get(heroId).Id,
                                target.Position, target.Position, act2, "屠龙真伤", target.Id);
                            dsEv.ActualDamage = act2;
                            dsEv.ActionKey = "v2.mythic.dragon_slayer";
                            dsEv.CritTier = 2;
                            dsEv.FromHeroSeat = seat;
                            dsEv.CalloutText = "屠龙！";
                            if (target.Health <= 0f && !Rc6Revive(target) && endlessKilled.Add(target.Id))
                            {
                                EndlessKills[heroId]++;
                                killed = true;
                                Kill(target, owner);
                            }
                        }
                    }
                }
            }

            // 绝世红卡：天雷震爆（严格防递归）
            if (allowProc && v2ProcDepth == 0 && critTier >= 1 && hs.HasMythicThunder)
            {
                v2ProcDepth++;
                try
                {
                    Point2 strikeAt = target.Position;
                    EmitV2Effect("v2.mythic.thunder", heroId, seat, strikeAt, strikeAt, 130f, "天雷震爆", "天雷！");
                    foreach (EnemyUnit other in Enemies.ToArray())
                    {
                        if (other.Health <= 0) continue;
                        if (Point2.Distance(other.Position, strikeAt) <= 130f)
                            ApplyV2Hit(heroId, seat, other, 1.20f, "v2.mythic.thunder", false, false);
                    }
                }
                finally { v2ProcDepth--; }
            }
            return killed;
        }

        private bool CastEndlessV2(int heroId, int seat)
        {
            HeroUnit unit = EndlessUnit(heroId);
            if (unit == null) return false;
            bool preferStrong = IsV2Rc5 && EndlessV2Defs.HasInnateBossKiller(heroId, Endless.Awaken[heroId]);
            EnemyUnit commandTarget = IsV2Rc7 ? FindRc7CommandTarget(heroId) : null;
            EnemyUnit target = commandTarget ?? (IsV2Rc7 && heroId == 14 ? FindRc7LowestHealth(null) : FindV2FrontlineTarget(preferStrong, false));
            if (target == null) return false;
            HeroV2Stats hs = Endless.V2.Heroes[heroId];
            int highlightSkill = hs.PendingHighlightSkill;
            hs.AttackCounter++;
            MaybeEmitV2Highlight(heroId, seat, hs, unit.Position);

            bool apexA = hs.HasMythicRouteApex && Endless.Awaken[heroId] == 1;
            bool doUlt = Endless.Awaken[heroId] > 0 && (hs.AttackCounter == 1 || (apexA ? (hs.AttackCounter % 2 == 0) : (hs.AttackCounter % 3 == 0)) || (!IsV2Rc7 && hs.HasMythicEchoUlt && hs.AttackCounter % 3 == 0));

            // 首发只借用下一次自然大招，不重置普攻、立招和专精各自的计数。
            if (hs.OpeningUltimate)
            {
                hs.OpeningUltimate = false;
                hs.BorrowedUltimate = !doUlt;
                doUlt = true;
            }
            else if (doUlt && hs.BorrowedUltimate)
            {
                hs.BorrowedUltimate = false;
                doUlt = false;
            }

            if (IsV2Rc6)
                v2MainTarget = heroId == 14 && !IsV2Rc7 ? FindV2FrontlineTarget(true, true) : target;
            if (IsV2Rc7) BeginRc7HeroCast(heroId, target, commandTarget != null);
            if (heroId == 0) CastV2GuanYu(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 1) CastV2ZhaoYun(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 2) CastV2ZhouYu(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 3) CastV2ZhangFei(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 4) CastV2MaChao(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 5) CastV2HuangZhong(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 6) CastV2ZhangLiao(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 7) CastV2DianWei(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 8) CastV2XiahouDun(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 9) CastV2SimaYi(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 10) CastV2GuoJia(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 11) CastV2SunCe(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 12) CastV2LuXun(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 13) CastV2GanNing(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else if (heroId == 14) CastV2SunShangxiang(heroId, seat, unit, hs, target, highlightSkill, doUlt);
            else CastV2Fallback(heroId, seat, unit, target);
            if (IsV2Rc7) FinishRc7HeroCast(heroId, seat, unit, target, doUlt);
            v2MainTarget = null;
            NotifyV2SynergyAction(heroId, seat, unit.Position, target);
            return true;
        }

        private void NotifyV2SynergyAction(int heroId, int seat, Point2 heroPos, EnemyUnit target)
        {
            if (v2ProcDepth > 0 || Endless == null || target == null) return;
            for (int g = 0; g < EndlessSynergies.GroupCount; g++)
            {
                if (!EndlessSynergies.IsUnlocked(Endless, g)) continue;
                var def = EndlessSynergies.Get(g);
                if (def.HeroA == heroId)
                {
                    v2SynergyWindowUntil[g] = Time + 3.50f;
                    v2SynergyWindowPos[g] = target.Position;
                    continue;
                }
                if (def.HeroB != heroId) continue;
                if (Time > v2SynergyWindowUntil[g] || Time < v2SynergyReadyAt[g]) continue;

                float cd = def.CooldownSteps > 0 ? Math.Max(4.0f, Math.Min(6.0f, def.CooldownSteps / 45f)) : 4.5f;
                v2SynergyReadyAt[g] = Time + cd;
                v2SynergyWindowUntil[g] = 0f;
                v2SynergyTriggers[g]++;

                HeroUnit unitA = EndlessUnit(def.HeroA);
                Point2 posA = unitA != null ? unitA.Position : heroPos;
                Point2 hitPos = v2SynergyWindowPos[g].X > 1f ? v2SynergyWindowPos[g] : target.Position;

                BattleEvent synEv = Emit("v2_synergy", EndlessRoster.Get(heroId).Id, posA, heroPos, g, def.Name);
                synEv.ActionKey = def.Id;
                synEv.FromHeroSeat = seat;
                synEv.QualityTier = 3;
                synEv.SkillRange = def.Range > 0f ? def.Range : 130f;
                synEv.CalloutText = def.Name + "！";

                v2ProcDepth++;
                try
                {
                    float r = def.Range > 0f ? def.Range : 130f;
                    int maxT = Math.Max(1, def.MaxTargets);
                    int hitCnt = 0;
                    foreach (EnemyUnit e in Enemies.ToArray())
                    {
                        if (e.Health <= 0 || hitCnt >= maxT) continue;
                        if (maxT == 1 || Point2.Distance(e.Position, hitPos) <= r)
                        {
                            ApplyV2Hit(heroId, seat, e, Math.Max(0.45f, def.PowerMul), "v2.syn." + def.Id, false, false);
                            hitCnt++;
                        }
                    }
                }
                finally { v2ProcDepth--; }
            }
        }

        // 7: 典韦（破将强 · 前线密度叠狂意 + 双戟旋击 + 6招可视化）
        private void CastV2DianWei(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            bool rc4 = IsV2Rc4;
            float area = ComputeV2AreaScale(h);
            // 绝技先落到活目标上。旧版本保持普攻先结算，以兼容历史回放。
            if (IsV2Rc10 && doUlt)
            {
                DianWeiUltimate(h, seat, unit, hs, target, area);
                if (target.Health <= 0f)
                {
                    target = FindV2FrontlineTarget(false, false);
                    if (target == null) return;
                }
            }
            Point2 at = target.Position;
            int frontCount = 0;
            for (int i = 0; i < Enemies.Count; i++)
                if (Enemies[i].Health > 0 && Point2.Distance(Enemies[i].Position, at) <= 240f) frontCount++;
            v2DianRage = Math.Min(6f, v2DianRage + (IsV2Rc7 && IsRc7Strong(target) && frontCount < 3 ? 1f : 0.6f + frontCount * 0.35f));

            if (hs.BasicLearned[5]) // 铁躯砸地
            {
                EmitV2Effect("v2.dian.slam", h, seat, at, at, (rc4 ? 95f : 125f) * area, "铁躯砸地");
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= (rc4 ? 95f : 125f) * area)
                        EndlessSlow(e, 0.7f, 0.35f);
            }

            float hitR = (rc4 ? (hs.BasicLearned[3] ? 86f : 66f) : (hs.BasicLearned[3] ? 155f : 112f)) * area;
            EmitV2Attack("v2.dian.halberd", h, seat, unit.Position, at, hitR, target);
            if (hs.BasicLearned[3]) EmitV2Effect("v2.dian.aura", h, seat, at, at, hitR * 1.15f, "恶风扩刃");

            if (rc4)
            {
                var hits = FindV2NearestTargets(at, hitR, 2, target);
                for (int i = 0; i < hits.Count; i++)
                    ApplyV2Hit(h, seat, hits[i], 1.12f, "v2.dian.halberd", true, false);
            }
            else
            {
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= hitR)
                        ApplyV2Hit(h, seat, e, 0.96f, "v2.dian.halberd", true, false);
            }

            if (hs.BasicLearned[0]) // 双戟连舞
            {
                EmitV2Effect("v2.dian.twin", h, seat, unit.Position, at, hitR, "双戟连舞");
                ApplyV2Hit(h, seat, target, 0.85f, "v2.dian.twin", true, false);
            }
            if ((hs.BasicLearned[1] && (hs.AttackCounter % 4 == 0 || highlight == 1)) || v2DianRage >= 5.0f) // 狂风巨旋
            {
                v2DianRage = 0f;
                float spinR = (rc4 ? 95f : 165f) * area * (hs.RouteSpecialACount > 0 ? 1.3f : 1f);
                EmitV2Effect(hs.BasicLearned[1] ? "v2.dian.spin" : "v2.dian.whirl", h, seat, at, at, spinR, "狂风巨旋");
                if (rc4)
                {
                    var spins = FindV2NearestTargets(at, spinR, 4, target);
                    for (int i = 0; i < spins.Count; i++)
                        ApplyV2Hit(h, seat, spins[i], 1.15f, hs.BasicLearned[1] ? "v2.dian.spin" : "v2.dian.whirl", true, false);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= spinR)
                            ApplyV2Hit(h, seat, e, 1.05f, hs.BasicLearned[1] ? "v2.dian.spin" : "v2.dian.whirl", true, false);
                }
            }
            if (hs.BasicLearned[2]) // 飞戟投掷
            {
                Point2 end = new Point2(Math.Max(80f, at.X - 200f), at.Y);
                EmitV2Effect("v2.dian.throw", h, seat, unit.Position, end, 90f * area, "飞戟投掷");
                if (rc4)
                {
                    var throws = FindV2NearestTargets(at, 180f * area, 3, target);
                    for (int i = 0; i < throws.Count; i++)
                        ApplyV2Hit(h, seat, throws[i], 0.85f, "v2.dian.throw", false, false);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= 180f * area)
                            ApplyV2Hit(h, seat, e, 0.72f, "v2.dian.throw", false, false);
                }
            }
            if (hs.BasicLearned[4]) // 撕裂血爆
            {
                EmitV2Effect("v2.dian.bleed", h, seat, at, at, 115f * area, "撕裂血爆");
                int cnt = 0;
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || cnt >= 3) continue;
                    ApplyV2Hit(h, seat, e, hs.RouteSpecialBCount > 0 ? 0.95f : 0.65f, "v2.dian.bleed", false, false);
                    cnt++;
                }
            }
            if (!IsV2Rc10 && doUlt) DianWeiUltimate(h, seat, unit, hs, target, area);
        }

        private void DianWeiUltimate(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, float area)
        {
            bool rc4 = IsV2Rc4;
            int route = Endless.Awaken[h];
            string ultName = route == 2 ? "独守辕门" : "古之恶来";
            float apexMul = hs.HasMythicRouteApex ? 2.0f : 1.0f;
            float coef = (route == 2 ? 1.65f : 1.45f) * apexMul;
            EnemyUnit strong = Rc7ActualTarget(target, true);
            bool apexCrit = hs.HasMythicRouteApex && route == 2;
            EmitV2Effect(route == 2 ? "v2.dian.ult_b" : "v2.dian.ult_a", h, seat, unit.Position, strong.Position, (rc4 ? 115f : 185f) * area, ultName, ultName + "！");
            if (rc4)
            {
                if (route == 2)
                {
                    for (int s = 0; s < 3; s++)
                    {
                        if (IsV2Rc10 && strong.Health <= 0f)
                        {
                            strong = FindV2FrontlineTarget(true, false);
                            if (strong == null) break;
                        }
                        RouteStrike(h, seat, strong, 0.78f * apexMul, "v2.dian.ult_b", s == 0, apexCrit, s);
                    }
                }
                else
                {
                    var ultHits = FindV2NearestTargets(strong.Position, 130f * area, 5, strong);
                    for (int i = 0; i < ultHits.Count; i++)
                        RouteStrike(h, seat, ultHits[i], coef, "v2.dian.ult_a", true, apexCrit, i);
                }
            }
            else
            {
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, strong.Position) <= 185f * area)
                        ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.dian.ult_b" : "v2.dian.ult_a", true, apexCrit);
            }
        }

        // 8: 夏侯惇（全能双修 · 前线红色盾影警戒带 + 越线反震 + 6招可视化）
        private void CastV2XiahouDun(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            float area = ComputeV2AreaScale(h);
            Point2 at = target.Position;
            EmitV2Attack("v2.xiahou.bash", h, seat, unit.Position, at, 112f * area, target);
            foreach (EnemyUnit e in Enemies.ToArray())
            {
                if (e.Health <= 0) continue;
                if (e.Progress >= V2XiahouGuardProgress && v2XiahouCrossed.Add(e.Id))
                {
                    v2XiahouCharges += 2;
                    if (hs.BasicLearned[4]) // 刚烈地刺
                    {
                        EmitV2Effect("v2.xiahou.spikes", h, seat, e.Position, e.Position, 110f * area, "刚烈地刺");
                        ApplyV2Hit(h, seat, e, 0.85f, "v2.xiahou.spikes", false, false);
                    }
                }
                if (Point2.Distance(e.Position, at) <= 120f * area)
                    ApplyV2Hit(h, seat, e, 0.92f, "v2.xiahou.bash", true, false);
            }
            if (hs.BasicLearned[4] && highlight == 4)
                EmitV2Effect("v2.xiahou.spikes", h, seat, at, at, 110f * area, "刚烈地刺");

            v2XiahouCharges++;
            bool resist = IsV2Rc7 && !Enemies.Exists(e => e.Health > 0f && e.Progress >= V2XiahouGuardProgress);
            bool proactive = resist && v2XiahouCharges < 5 && hs.AttackCounter % 4 == 0;
            bool waveNow = (!resist && v2XiahouCharges >= 5) || highlight >= 0 || doUlt || proactive;
            if (resist && !waveNow) v2XiahouCharges = 0;
            if (waveNow)
            {
                v2XiahouCharges = 0;
                float waveR = (hs.BasicLearned[1] ? 210f : 135f) * area;
                EmitV2Effect(hs.BasicLearned[1] ? "v2.xiahou.longwave" : "v2.xiahou.wave", h, seat, unit.Position, at, waveR, "赤红震波");
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || Point2.Distance(e.Position, at) > waveR) continue;
                    if (hs.BasicLearned[5]) ShiftEnemy(e, -26f); // 烈焰盾冲击退
                    if (IsV2Rc7 && Rc7DeepStudyHero == h && Endless.Awaken[h] == 1 &&
                        (e.Definition.Id == "cavalry" || e.Definition.Id == "armored_cavalry")) EndlessSlow(e, 1f, .75f);
                    if (IsV2Rc7 && Rc7DeepStudyHero == h && Endless.Awaken[h] == 2 && IsRc7Strong(e))
                    {
                        rc7XiahouVulnerability = e.Id;
                        rc7XiahouVulnerableUntil = Time + 2f;
                    }
                    ApplyV2Hit(h, seat, e, proactive ? .525f : 1.05f, hs.BasicLearned[1] ? "v2.xiahou.longwave" : "v2.xiahou.wave", true, false);
                }
                if (hs.BasicLearned[0]) // 巨盾留影
                {
                    EmitV2Effect("v2.xiahou.shield", h, seat, at, at, 125f * area, "巨盾留影");
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= 135f * area)
                            EndlessSlow(e, 1.8f, 0.55f);
                }
                if (hs.BasicLearned[2]) // 双重回潮
                {
                    v2Delayed.Add(new V2DelayedHit
                    {
                        HeroId = h, Seat = seat, From = unit.Position, At = at,
                        FireAt = Time + 0.50f, Radius = waveR, Coef = 0.90f,
                        ActionKey = "v2.xiahou.echo", Label = "双重回潮", PushBack = true
                    });
                }
                if (hs.BasicLearned[5]) EmitV2Effect("v2.xiahou.ram", h, seat, unit.Position, at, 130f * area, "烈焰盾冲");
            }
            if (hs.BasicLearned[3]) // 怒目重锤
            {
                EnemyUnit strong = Rc7ActualTarget(target, true);
                EmitV2Effect("v2.xiahou.hammer", h, seat, unit.Position, strong.Position, 120f * area, "怒目重锤");
                ApplyV2Hit(h, seat, strong, hs.RouteSpecialBCount > 0 ? 1.45f : 1.05f, "v2.xiahou.hammer", true, false);
            }
            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "独眼怒神" : "刚烈回潮";
                float coef = (route == 2 ? 1.65f : 1.38f) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                EmitV2Effect(route == 2 ? "v2.xiahou.ult_b" : "v2.xiahou.ult_a", h, seat, unit.Position, at, 195f * area, ultName, ultName + "！");
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= 195f * area)
                        ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.xiahou.ult_b" : "v2.xiahou.ult_a", true, apexCrit);
            }
        }

        // 11: 孙策（破将强 · 霸王枪 + 裹阵推兵 + 6招可视化）
        private void CastV2SunCe(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            bool rc4 = IsV2Rc4;
            float area = ComputeV2AreaScale(h);
            Point2 at = target.Position;
            EmitV2Attack("v2.sunce.thrust", h, seat, unit.Position, at, (rc4 ? 66f : 95f) * area, target);
            if (rc4)
            {
                var hits = FindV2NearestTargets(at, 66f * area, 2, target);
                for (int i = 0; i < hits.Count; i++)
                    ApplyV2Hit(h, seat, hits[i], 1.12f, "v2.sunce.thrust", true, false);
            }
            else
            {
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= 115f * area)
                        ApplyV2Hit(h, seat, e, 0.96f, "v2.sunce.thrust", true, false);
            }

            bool rush = hs.AttackCounter % 3 == 0 || highlight >= 0 || doUlt;
            if (rush)
            {
                EmitV2Effect("v2.sunce.rush", h, seat, unit.Position, at, (rc4 ? 105f : 145f) * area, "霸王冲阵");
                if (IsV2Rc7)
                {
                    var resist = FindV2NearestTargets(at, 145f * area, Enemies.Count, target).Find(x =>
                        x.Health > 0 && (IsRc7Strong(x) || IsRc7Heavy(x)));
                    Rc7Extra(h, seat, resist, .25f, "impact");
                }
                if (hs.BasicLearned[0]) // 裹阵推兵
                {
                    EmitV2Effect("v2.sunce.push", h, seat, at, new Point2(at.X - 65f, at.Y), (rc4 ? 95f : 130f) * area, "裹阵推兵");
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= (rc4 ? 105f : 145f) * area)
                            ShiftEnemy(e, -36f);
                }
                if (hs.BasicLearned[1]) // 连环撞击
                {
                    float cr = (rc4 ? 92f : 140f) * area;
                    EmitV2Effect("v2.sunce.crash", h, seat, at, at, cr, "连环撞击");
                    if (rc4)
                    {
                        var hits = FindV2NearestTargets(at, cr, 4, target);
                        for (int i = 0; i < hits.Count; i++) ApplyV2Hit(h, seat, hits[i], 0.90f, "v2.sunce.crash", false, false);
                    }
                    else
                    {
                        foreach (EnemyUnit e in Enemies.ToArray())
                            if (e.Health > 0 && Point2.Distance(e.Position, at) <= cr)
                                ApplyV2Hit(h, seat, e, 0.78f, "v2.sunce.crash", false, false);
                    }
                }
                if (hs.BasicLearned[2]) // 急停裂地
                {
                    float sr = (rc4 ? 105f : 175f) * area;
                    EmitV2Effect("v2.sunce.stop", h, seat, at, at, sr, "急停裂地");
                    if (rc4)
                    {
                        var hits = FindV2NearestTargets(at, sr, 4, target);
                        for (int i = 0; i < hits.Count; i++) ApplyV2Hit(h, seat, hits[i], hs.RouteSpecialACount > 0 ? 1.25f : 0.96f, "v2.sunce.stop", false, false);
                    }
                    else
                    {
                        foreach (EnemyUnit e in Enemies.ToArray())
                            if (e.Health > 0 && Point2.Distance(e.Position, at) <= sr)
                                ApplyV2Hit(h, seat, e, hs.RouteSpecialACount > 0 ? 1.15f : 0.85f, "v2.sunce.stop", false, false);
                    }
                }
                if (hs.BasicLearned[3]) // 霸王三刺
                {
                    EnemyUnit strong = Rc7ActualTarget(target, true);
                    EmitV2Effect("v2.sunce.triple", h, seat, unit.Position, strong.Position, 80f, "霸王三刺");
                    for (int t = 0; t < 3; t++) ApplyV2Hit(h, seat, strong, 0.55f, "v2.sunce.triple", t == 0, false);
                }
                if (hs.BasicLearned[4]) // 惊涛江浪
                {
                    float wr = (rc4 ? 102f : 170f) * area;
                    EmitV2Effect("v2.sunce.wave", h, seat, at, at, wr, "惊涛江浪");
                    if (rc4)
                    {
                        var hits = FindV2NearestTargets(at, wr, 4, target);
                        for (int i = 0; i < hits.Count; i++) ApplyV2Hit(h, seat, hits[i], 0.82f, "v2.sunce.wave", false, false);
                    }
                    else
                    {
                        foreach (EnemyUnit e in Enemies.ToArray())
                            if (e.Health > 0 && Point2.Distance(e.Position, at) <= wr)
                                ApplyV2Hit(h, seat, e, 0.70f, "v2.sunce.wave", false, false);
                    }
                }
                if (hs.BasicLearned[5]) // 定鼎破甲
                {
                    EmitV2Effect("v2.sunce.slam", h, seat, unit.Position, at, (rc4 ? 95f : 150f) * area, "定鼎破甲");
                    float oldPen = hs.ArmorPenPct; hs.ArmorPenPct += 0.25f;
                    ApplyV2Hit(h, seat, target, 1.25f, "v2.sunce.slam", true, false);
                    hs.ArmorPenPct = oldPen;
                }
            }
            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "江东小霸王" : "横江破阵";
                float coef = (route == 2 ? (rc4 ? 1.95f : 1.75f) : 1.50f) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                EnemyUnit strong = route == 2 ? (FindV2FrontlineTarget(true, false) ?? target) : target;
                EmitV2Effect(route == 2 ? "v2.sunce.ult_b" : "v2.sunce.ult_a", h, seat, unit.Position, strong.Position, (rc4 ? 120f : 195f) * area, ultName, ultName + "！");
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                if (rc4)
                {
                    var ultHits = FindV2NearestTargets(strong.Position, 130f * area, route == 2 ? 2 : 5, strong);
                    for (int i = 0; i < ultHits.Count; i++)
                        ApplyV2Hit(h, seat, ultHits[i], coef, route == 2 ? "v2.sunce.ult_b" : "v2.sunce.ult_a", true, apexCrit);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= 195f * area)
                            ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.sunce.ult_b" : "v2.sunce.ult_a", true, apexCrit);
                }
            }
        }

        // 13: 甘宁（全能双修 · 水影跳斩 + 铜铃连爆 + 6招可视化）
        private void CastV2GanNing(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            float area = ComputeV2AreaScale(h);
            Point2 at = target.Position;
            EmitV2Attack("v2.gan.slash", h, seat, unit.Position, at, 86f * area, target);
            ApplyV2Hit(h, seat, target, 0.94f, "v2.gan.slash", true, false);

            int hops = (hs.AttackCounter % 3 == 0 || highlight >= 0 ? 2 : 1) + (hs.BasicLearned[0] ? 2 : 0);
            if (hs.BasicLearned[0]) EmitV2Effect("v2.gan.hop", h, seat, unit.Position, at, 100f * area, "飞身多跳");
            int cnt = 0;
            Point2 lastAt = at;
            EnemyUnit[] jumpTargets = Enemies.ToArray();
            if (IsV2Rc7)
            {
                Array.Sort(jumpTargets, (a, b) =>
                {
                    int compare = (a.Health / a.MaxHealth).CompareTo(b.Health / b.MaxHealth);
                    return compare == 0 ? a.Id.CompareTo(b.Id) : compare;
                });
                if (jumpTargets.Length == 1) Rc7Extra(h, seat, target, .36f, "return_slash");
            }
            foreach (EnemyUnit e in jumpTargets)
            {
                if (e.Health <= 0 || cnt >= hops || (IsV2Rc7 && e == target)) continue;
                lastAt = e.Position;
                if (hs.BasicLearned[1]) v2GanBells[e.Id] = Time + 2.0f; // 铜铃索命
                ApplyV2Hit(h, seat, e, hs.BasicLearned[4] ? 0.92f : 0.72f, hs.BasicLearned[4] ? "v2.gan.cross" : "v2.gan.slash", cnt == 0, false);
                cnt++;
            }
            if (hs.BasicLearned[1]) EmitV2Effect("v2.gan.bell", h, seat, lastAt, lastAt, 90f, "铜铃挂标");
            if (hs.BasicLearned[2] && (!IsV2Rc7 || jumpTargets.Length > 1)) // 锦帆返程
            {
                EmitV2Effect("v2.gan.return", h, seat, lastAt, at, 105f * area, "锦帆返程");
                ApplyV2Hit(h, seat, target, 0.80f, "v2.gan.return", false, false);
            }
            if (hs.BasicLearned[3]) // 浪刃横截
            {
                EmitV2Effect("v2.gan.arc", h, seat, lastAt, at, 165f * area, "浪刃横截");
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= 165f * area)
                        ApplyV2Hit(h, seat, e, hs.RouteSpecialBCount > 0 ? 1.05f : 0.72f, "v2.gan.arc", false, false);
            }
            if (hs.BasicLearned[4]) EmitV2Effect("v2.gan.cross", h, seat, at, at, 96f * area, "双刀交叉");
            if (hs.BasicLearned[5]) // 水箭齐射
            {
                EmitV2Effect("v2.gan.arrows", h, seat, at, lastAt, 130f * area, "水箭齐射");
                int ac = 0;
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || ac >= 3) continue;
                    ApplyV2Hit(h, seat, e, 0.50f, "v2.gan.arrows", false, false);
                    ac++;
                }
            }
            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "锦帆夜袭" : "百骑劫营";
                float coef = (route == 2 ? 1.50f : 1.75f) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                EmitV2Effect(route == 2 ? "v2.gan.ult_b" : "v2.gan.ult_a", h, seat, unit.Position, at, 180f * area, ultName, ultName + "！");
                EnemyUnit strong = Rc7ActualTarget(target, true);
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                ApplyV2Hit(h, seat, strong, coef, route == 2 ? "v2.gan.ult_b" : "v2.gan.ult_a", true, hs.RouteSpecialACount > 0 || apexCrit);
            }
        }

        // 9: 司马懿（破将强 · 远策紫冥法球 + 鬼谋法印 + 6招可视化）
        private void CastV2SimaYi(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            bool rc4 = IsV2Rc4;
            float area = ComputeV2AreaScale(h);
            EnemyUnit strong = Rc7ActualTarget(target, true);
            Point2 at = strong.Position;
            EmitV2Attack("v2.sima.orb", h, seat, unit.Position, at, 64f * area, strong);
            ApplyV2Hit(h, seat, strong, rc4 ? 1.12f : 0.96f, "v2.sima.orb", true, false);

            bool applyMark = hs.AttackCounter % 3 == 0 || v2SimaMarks.Count == 0 || highlight >= 0;
            if (applyMark)
            {
                int markCap = hs.BasicLearned[0] ? 2 : 1;
                if (hs.BasicLearned[0]) EmitV2Effect("v2.sima.twin", h, seat, unit.Position, at, 95f, "双印齐落");
                int placed = 0;
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || placed >= markCap) continue;
                    v2SimaMarks[e.Id] = new V2SimaMark
                    {
                        HeroId = h, Seat = seat, EnemyId = e.Id, LastPos = e.Position,
                        End = Time + 2.50f, NextSword = Time + 0.80f,
                        HasSword = hs.BasicLearned[4], HasStun = hs.BasicLearned[5],
                        HasExpand = hs.BasicLearned[2], HasJump = hs.BasicLearned[3]
                    };
                    placed++;
                }
            }
            if (hs.BasicLearned[1]) // 紫电锁链
            {
                EmitV2Effect("v2.sima.chain", h, seat, at, at, 165f * area, "紫电锁链");
                int cc = 0;
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || e == strong || cc >= 2) continue;
                    if (Point2.Distance(e.Position, at) <= 185f * area)
                    {
                        ApplyV2Hit(h, seat, e, 0.65f, "v2.sima.chain", false, false);
                        cc++;
                    }
                }
            }
            if (hs.BasicLearned[2] && highlight == 2) EmitV2Effect("v2.sima.expand", h, seat, at, at, (rc4 ? 108f : 165f) * area, "印爆扩圈");
            if (hs.BasicLearned[3] && highlight == 3) EmitV2Effect("v2.sima.jump", h, seat, at, at, 95f, "亡魂迁印");
            if (hs.BasicLearned[4] && highlight == 4) EmitV2Effect("v2.sima.sword", h, seat, at, at, 72f, "幽影落剑");
            if (hs.BasicLearned[5] && highlight == 5) EmitV2Effect("v2.sima.stun", h, seat, at, at, 120f, "阴雷定身");

            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "十面埋伏" : "鹰顾狼视";
                float coef = (route == 2 ? 1.55f : (rc4 ? 2.10f : 1.90f)) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                EmitV2Effect(route == 2 ? "v2.sima.ult_b" : "v2.sima.ult_a", h, seat, unit.Position, at, (rc4 ? 120f : 195f) * area, ultName, ultName + "！");
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                if (rc4)
                {
                    var ultHits = FindV2NearestTargets(at, 130f * area, route == 2 ? 5 : 2, strong);
                    for (int i = 0; i < ultHits.Count; i++)
                        ApplyV2Hit(h, seat, ultHits[i], coef, route == 2 ? "v2.sima.ult_b" : "v2.sima.ult_a", true, apexCrit);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= 195f * area)
                            ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.sima.ult_b" : "v2.sima.ult_a", true, apexCrit);
                }
            }
        }

        // 10: 郭嘉（清兵强 · 远策寒风叠霜冻结 + 6招可视化）
        private void CastV2GuoJia(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            float area = ComputeV2AreaScale(h);
            Point2 at = target.Position;
            float r = 135f * area;
            EmitV2Attack("v2.guo.frost", h, seat, unit.Position, at, r, target);
            if (hs.BasicLearned[0]) EmitV2Effect("v2.guo.twin", h, seat, unit.Position, new Point2(at.X - 65f, at.Y), r * 1.1f, "双股寒潮");

            foreach (EnemyUnit e in Enemies.ToArray())
            {
                if (e.Health <= 0 || Point2.Distance(e.Position, at) > r) continue;
                EndlessSlow(e, 1.5f, 0.65f);
                ApplyV2Hit(h, seat, e, hs.BasicLearned[0] ? 1.02f : 0.78f, "v2.guo.frost", true, false);
                V2FrostState fs;
                if (!v2Frost.TryGetValue(e.Id, out fs)) { fs = new V2FrostState(); v2Frost[e.Id] = fs; }
                fs.Stacks++;
                if (fs.Stacks >= 3 && !fs.Frozen && (!IsV2Rc4 || Time >= fs.ImmuneUntil))
                {
                    fs.Frozen = true;
                    float fDur = IsV2Rc4 ? 0.85f : 1.20f;
                    float fFac = IsV2Rc4 ? 0.08f : 0.05f;
                    fs.FreezeEnd = Time + fDur;
                    if (IsV2Rc7 && e.Definition.IsBoss)
                    {
                        fs.FreezeEnd = Time + .4f;
                        EndlessSlow(e, .88f, .75f);
                    }
                    else if (IsV2Rc4) V2ApplyFreeze(e, fDur, fFac);
                    else EndlessSlow(e, fDur, fFac);
                    if (hs.BasicLearned[2]) // 冰锥天降
                    {
                        EmitV2Effect("v2.guo.icicle", h, seat, e.Position, e.Position, 95f * area, "冰锥天降");
                        ApplyV2Hit(h, seat, e, 1.05f, "v2.guo.icicle", false, hs.RouteSpecialBCount > 0 && e.Definition.IsBoss);
                    }
                    if (hs.BasicLearned[3]) // 雪崩碎裂
                    {
                        EmitV2Effect("v2.guo.avalanche", h, seat, e.Position, e.Position, 165f * area, "雪崩碎裂");
                        foreach (EnemyUnit o in Enemies.ToArray())
                            if (o.Health > 0 && Point2.Distance(o.Position, e.Position) <= 165f * area)
                                ApplyV2Hit(h, seat, o, 0.78f, "v2.guo.avalanche", false, false);
                    }
                }
            }
            if (hs.BasicLearned[1]) // 寒冰雾阵
            {
                EmitV2Effect("v2.guo.fog", h, seat, at, at, r * 1.15f, "寒冰雾阵");
                if (v2FireZones.Count >= 4) RetireOldestZone();
                v2FireZones.Add(new V2FireZone { HeroId = h, Seat = seat, At = at, Radius = r, End = Time + 3.0f, NextTick = Time + 0.8f, Kind = "fog" });
            }
            if (hs.BasicLearned[2] && highlight == 2) EmitV2Effect("v2.guo.icicle", h, seat, at, at, 95f * area, "冰锥天降");
            if (hs.BasicLearned[3] && highlight == 3) EmitV2Effect("v2.guo.avalanche", h, seat, at, at, 165f * area, "雪崩碎裂");
            if (hs.BasicLearned[4]) // 穿刺霜刃
            {
                EmitV2Effect("v2.guo.blades", h, seat, unit.Position, new Point2(at.X - 180f, at.Y), 95f * area, "穿刺霜刃");
                int bc = 0;
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || bc >= 3) continue;
                    ApplyV2Hit(h, seat, e, 0.68f, "v2.guo.blades", false, false);
                    bc++;
                }
            }
            if (hs.BasicLearned[5] && highlight == 5) EmitV2Effect("v2.guo.refreeze", h, seat, at, at, 120f, "二次凝霜");

            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "碎玉惊雷" : "千里冰封";
                float coef = (route == 2 ? 1.50f : 1.30f) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                EmitV2Effect(route == 2 ? "v2.guo.ult_b" : "v2.guo.ult_a", h, seat, unit.Position, at, 200f * area, ultName, ultName + "！");
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= 200f * area)
                    {
                        EndlessSlow(e, 1.8f, 0.25f);
                        ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.guo.ult_b" : "v2.guo.ult_a", true, apexCrit);
                    }
            }
        }

        // 12: 陆逊（清兵强 · 远策火种弹跳连营 + 6招可视化）
        private void CastV2LuXun(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            float area = ComputeV2AreaScale(h);
            int maxJumps = (IsV2Rc9 ? 4 : 2) + (hs.BasicLearned[0] ? 2 : 0);
            int fires = hs.BasicLearned[1] ? 2 : 1;
            Point2 firstAt = target.Position;
            EmitV2Attack("v2.luxun.fire", h, seat, unit.Position, firstAt, 90f * area, target);
            if (hs.BasicLearned[0]) EmitV2Effect("v2.luxun.hop", h, seat, firstAt, firstAt, 110f * area, "多跳流火");
            if (hs.BasicLearned[1]) EmitV2Effect("v2.luxun.twin", h, seat, unit.Position, new Point2(firstAt.X - 65f, firstAt.Y), 95f * area, "一分二火");

            var visited = IsV2Rc7 ? new HashSet<int>() : null;
            bool shortJump = false;
            for (int f = 0; f < fires; f++)
            {
                Point2 prev = unit.Position;
                Point2 last = firstAt;
                int jumped = 0;
                var candidates = Enemies.ToArray();
                if (IsV2Rc7)
                    Array.Sort(candidates, (a, b) =>
                    {
                        if (rc7ForceTarget && a != b && (a == target || b == target)) return a == target ? -1 : 1;
                        int rank = Rc7HasLuFire(a).CompareTo(Rc7HasLuFire(b));
                        if (rank != 0) return rank;
                        if (IsV2Rc9)
                        {
                            int prog = b.Travelled.CompareTo(a.Travelled);
                            if (prog != 0) return prog;
                        }
                        return a.Id.CompareTo(b.Id);
                    });
                EnemyUnit lastEnemy = null;
                foreach (EnemyUnit e in candidates)
                {
                    if (e.Health <= 0 || jumped >= maxJumps || (IsV2Rc7 && !visited.Add(e.Id))) continue;
                    lastEnemy = e;
                    last = e.Position;
                    ApplyV2Hit(h, seat, e, IsV2Rc9 ? 1.05f : 0.78f, "v2.luxun.fire", jumped == 0 && f == 0, false);
                    if (hs.BasicLearned[2]) // 跳点爆燃
                    {
                        EmitV2Effect("v2.luxun.ring", h, seat, e.Position, e.Position, 110f * area, "跳点爆燃");
                        foreach (EnemyUnit o in Enemies.ToArray())
                            if (o.Health > 0 && Point2.Distance(o.Position, e.Position) <= 110f * area)
                                ApplyV2Hit(h, seat, o, 0.42f, "v2.luxun.ring", false, false);
                    }
                    if (hs.BasicLearned[3] && jumped > 0) // 火线炙路
                        EmitV2Effect("v2.luxun.line", h, seat, prev, e.Position, 55f * area, "火线炙路");
                    if (hs.BasicLearned[5]) // 火焰燎身
                        v2LuXunFlares[e.Id] = Time + (IsV2Rc9 ? 3.5f : 3.0f);
                    else if (IsV2Rc9)
                    {
                        float cur;
                        float baseEnd = Time + 2.0f;
                        if (!v2LuXunFlares.TryGetValue(e.Id, out cur) || cur < baseEnd)
                            v2LuXunFlares[e.Id] = baseEnd;
                    }
                    prev = e.Position;
                    jumped++;
                }
                if (IsV2Rc7 && !shortJump && jumped < maxJumps)
                {
                    shortJump = true;
                    Rc7Extra(h, seat, lastEnemy != null && lastEnemy.Health > 0 ? lastEnemy : Rc7First(target, false, false, null), .35f, "short_jump");
                }
                if (hs.BasicLearned[4]) // 终跳火莲
                {
                    EmitV2Effect("v2.luxun.lotus", h, seat, last, last, 155f * area, "终跳火莲");
                    foreach (EnemyUnit o in Enemies.ToArray())
                        if (o.Health > 0 && Point2.Distance(o.Position, last) <= 155f * area)
                            ApplyV2Hit(h, seat, o, 0.92f, "v2.luxun.lotus", false, false);
                }
            }
            if (hs.BasicLearned[3] && highlight == 3) EmitV2Effect("v2.luxun.line", h, seat, unit.Position, firstAt, 55f * area, "火线炙路");
            if (hs.BasicLearned[5] && highlight == 5) EmitV2Effect("v2.luxun.flare", h, seat, firstAt, firstAt, 70f, "火焰燎身");

            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "夷陵伏火" : "火烧连营";
                float coef = (route == 2 ? 1.55f : 1.40f) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                EmitV2Effect(route == 2 ? "v2.luxun.ult_b" : "v2.luxun.ult_a", h, seat, unit.Position, firstAt, 200f * area, ultName, ultName + "！");
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, firstAt) <= 200f * area)
                        ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.luxun.ult_b" : "v2.luxun.ult_a", true, apexCrit);
            }
        }

        // 14: 孙尚香（破将强 · 远策爆弹 + 残血巨环 + 6招可视化）
        private void CastV2SunShangxiang(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            bool rc4 = IsV2Rc4;
            float area = ComputeV2AreaScale(h);
            EnemyUnit low = IsV2Rc7 ? target : FindV2FrontlineTarget(IsV2Rc5, true) ?? target;
            Point2 at = low.Position;
            bool isLow = (low.Health / Math.Max(1f, low.MaxHealth)) <= (hs.RouteSpecialACount > 0 ? 0.65f : 0.50f);
            float baseR = (rc4 ? (isLow && hs.BasicLearned[3] ? 98f : 66f) : (isLow && hs.BasicLearned[3] ? 190f : 115f)) * area;
            EmitV2Attack("v2.sx.bomb", h, seat, unit.Position, at, baseR, low);

            if (rc4)
            {
                var hits = FindV2NearestTargets(at, baseR, (isLow && hs.BasicLearned[3]) ? 5 : 3, low);
                for (int i = 0; i < hits.Count; i++)
                    ApplyV2Hit(h, seat, hits[i], isLow ? 1.45f : 1.16f, "v2.sx.bomb", true, false);
            }
            else
            {
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= baseR)
                        ApplyV2Hit(h, seat, e, isLow ? 1.25f : 0.96f, "v2.sx.bomb", true, false);
            }

            if (hs.BasicLearned[0]) // 弹跳手雷
            {
                Point2 b2 = new Point2(Math.Max(80f, at.X - 95f), at.Y);
                EmitV2Effect("v2.sx.bounce", h, seat, at, b2, baseR * 0.95f, "弹跳手雷");
                if (rc4)
                {
                    var hits = FindV2NearestTargets(b2, baseR * 0.95f, 3, null);
                    for (int i = 0; i < hits.Count; i++) ApplyV2Hit(h, seat, hits[i], 0.95f, "v2.sx.bounce", false, false);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, b2) <= baseR * 0.95f)
                            ApplyV2Hit(h, seat, e, 0.85f, "v2.sx.bounce", false, false);
                }
            }
            if (hs.BasicLearned[1]) // 子母分裂
            {
                EmitV2Effect("v2.sx.cluster", h, seat, at, at, (rc4 ? 95f : 145f) * area, "子母分裂");
                for (int c = 0; c < 3; c++)
                {
                    Point2 sp = new Point2(at.X + (c - 1) * 55f, at.Y);
                    if (rc4)
                    {
                        var subHits = FindV2NearestTargets(sp, 65f * area, 1, null);
                        if (subHits.Count > 0) ApplyV2Hit(h, seat, subHits[0], 0.55f, "v2.sx.cluster", false, false);
                    }
                    else
                    {
                        foreach (EnemyUnit e in Enemies.ToArray())
                            if (e.Health > 0 && Point2.Distance(e.Position, sp) <= 78f * area)
                                ApplyV2Hit(h, seat, e, 0.42f, "v2.sx.cluster", false, false);
                    }
                }
            }
            if (hs.BasicLearned[2]) // 双炮齐发
            {
                Point2 at2 = new Point2(at.X + 75f, at.Y);
                EmitV2Effect("v2.sx.twin", h, seat, unit.Position, at2, baseR * 0.95f, "双炮齐发");
                if (rc4)
                {
                    var hits = FindV2NearestTargets(at2, baseR * 0.95f, 3, null);
                    for (int i = 0; i < hits.Count; i++) ApplyV2Hit(h, seat, hits[i], 0.98f, "v2.sx.twin", false, false);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at2) <= baseR * 0.95f)
                            ApplyV2Hit(h, seat, e, 0.88f, "v2.sx.twin", false, false);
                }
            }
            if (hs.BasicLearned[3] && (isLow || highlight == 3)) // 残血核爆
                EmitV2Effect("v2.sx.nuke", h, seat, at, at, baseR * 1.25f, "残血核爆");
            if (hs.BasicLearned[4]) // 震荡火环
            {
                float rr = (rc4 ? 105f : 155f) * area;
                EmitV2Effect("v2.sx.ring", h, seat, at, at, rr, "震荡火环");
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= rr)
                        ShiftEnemy(e, -24f);
            }
            if (hs.BasicLearned[5]) // 追踪飞弹
            {
                EmitV2Effect("v2.sx.missiles", h, seat, unit.Position, at, 85f * area, "追踪飞弹");
                int mc = 0;
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || mc >= 2) continue;
                    ApplyV2Hit(h, seat, e, hs.RouteSpecialACount > 0 ? 0.95f : 0.65f, "v2.sx.missiles", false, false);
                    mc++;
                }
            }
            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "一炮定音" : "枭姬连珠";
                float coef = (route == 2 ? (rc4 ? 2.05f : 1.85f) : 1.50f) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                float ur = (rc4 ? (route == 2 ? 88f : 115f) : 220f) * area;
                EmitV2Effect(route == 2 ? "v2.sx.ult_b" : "v2.sx.ult_a", h, seat, unit.Position, at, ur, ultName, ultName + "！");
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                if (rc4)
                {
                    var ultHits = FindV2NearestTargets(at, ur, route == 2 ? 3 : 5, low);
                    for (int i = 0; i < ultHits.Count; i++)
                        ApplyV2Hit(h, seat, ultHits[i], coef, route == 2 ? "v2.sx.ult_b" : "v2.sx.ult_a", true, apexCrit);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= ur)
                            ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.sx.ult_b" : "v2.sx.ult_a", true, apexCrit);
                }
            }
        }

        // 1: 赵云（气劲近战 · 银枪直刺 + 6招可视化 + 甲/乙觉醒）
        private void CastV2ZhaoYun(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            float area = ComputeV2AreaScale(h);
            float scale = hs.VisualEffectScale;
            // 绝技先落到活目标上。旧版本保持普攻先结算，以兼容历史回放。
            if (IsV2Rc10 && doUlt)
            {
                ZhaoYunUltimate(h, seat, unit, hs, target, area);
                if (target.Health <= 0f)
                {
                    target = FindV2FrontlineTarget(false, false);
                    if (target == null) return;
                }
            }
            Point2 at = target.Position;
            EmitV2Attack("v2.zhao.thrust", h, seat, unit.Position, at, 72f * area * scale, target);

            int pierceCount = 0;
            bool hitStrong = false;
            EnemyUnit strongTarget = null;
            foreach (EnemyUnit e in Enemies.ToArray())
            {
                if (e.Health <= 0 || pierceCount >= 2) continue;
                if (Point2.Distance(e.Position, at) <= 135f * area)
                {
                    if (e.Definition.IsBoss || e.Definition.Id == "elite") { hitStrong = true; strongTarget = e; }
                    ApplyV2Hit(h, seat, e, 0.92f, "v2.zhao.thrust", true, false);
                    pierceCount++;
                }
            }
            if (hs.BasicLearned[0]) // 回马一枪
            {
                EmitV2Effect("v2.zhao.return", h, seat, at, unit.Position, 80f * area, "回马一枪");
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= 120f * area)
                        ApplyV2Hit(h, seat, e, hs.RouteSpecialACount > 0 ? 0.92f : 0.72f, "v2.zhao.return", true, false);
            }
            if (hs.BasicLearned[1]) // 残影重枪
            {
                EmitV2Effect("v2.zhao.twin", h, seat, unit.Position, new Point2(at.X, at.Y - 26f), 78f * area, "残影重枪");
                ApplyV2Hit(h, seat, target, 0.78f, "v2.zhao.twin", true, false);
            }
            if (hs.BasicLearned[2]) // 游龙折突
            {
                EnemyUnit second = FindV2FrontlineTarget(false, true) ?? target;
                EmitV2Effect("v2.zhao.turn", h, seat, at, second.Position, 95f * area, "游龙折突");
                ApplyV2Hit(h, seat, second, 0.84f, "v2.zhao.turn", true, false);
            }
            if (hs.BasicLearned[3]) // 旋枪龙卷
            {
                float r = 125f * area;
                EmitV2Effect("v2.zhao.vortex", h, seat, at, at, r, "旋枪龙卷");
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0) continue;
                    if (Point2.Distance(e.Position, at) <= r)
                    {
                        EndlessSlow(e, 1.0f, 0.70f);
                        ApplyV2Hit(h, seat, e, 0.62f, "v2.zhao.vortex", false, false);
                    }
                }
            }
            if (hs.BasicLearned[4] && (hs.AttackCounter % 3 == 0 || highlight == 4)) // 穿心雷枪
            {
                EmitV2Effect("v2.zhao.thunder", h, seat, unit.Position, new Point2(Math.Max(60f, at.X - 240f), at.Y), 90f * area, "穿心雷枪");
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= 210f * area)
                        ApplyV2Hit(h, seat, e, 1.15f, "v2.zhao.thunder", true, false);
            }
            if (hs.BasicLearned[5] && (hitStrong || highlight == 5)) // 破甲亮枪
            {
                EnemyUnit st = strongTarget ?? target;
                EmitV2Effect("v2.zhao.armor", h, seat, st.Position, st.Position, 75f, "破甲亮枪");
                float oldPen = hs.ArmorPenPct;
                hs.ArmorPenPct += 0.25f;
                ApplyV2Hit(h, seat, st, 0.95f, "v2.zhao.armor", true, false);
                hs.ArmorPenPct = oldPen;
            }
            if (!IsV2Rc10 && doUlt) ZhaoYunUltimate(h, seat, unit, hs, target, area);
        }

        private void ZhaoYunUltimate(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, float area)
        {
            Point2 at = target.Position;
            int route = Endless.Awaken[h];
            string ultName = route == 2 ? "七进七出" : "长坂回龙";
            float coef = (route == 2 ? 1.55f : 1.35f) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
            EmitV2Effect(route == 2 ? "v2.zhao.ult_b" : "v2.zhao.ult_a", h, seat, unit.Position, at, 165f * area, ultName, ultName + "！");
            int hits = route == 2 ? 4 + (hs.RouteSpecialBCount > 0 ? 2 : 0) : 3;
            bool apexCrit = hs.HasMythicRouteApex && route == 2;
            if (IsV2Rc7 && route == 2)
            {
                EnemyUnit aim = target;
                bool redirected = false;
                for (int strike = 0; strike < hits; strike++)
                {
                    if (aim.Health <= 0)
                    {
                        if (redirected) break;
                        aim = FindV2NearestTargets(aim.Position, float.MaxValue, 1, null).Find(x => x.Health > 0);
                        if (aim == null) break;
                        redirected = true;
                        Rc7SuccessfulRetargets++;
                    }
                    string key = strike + 1 == hits && Rc7DeepStudyHero == h && aim == target && IsRc7Strong(aim)
                        ? "v2.zhao.last_armor" : "v2.zhao.ult_b";
                    RouteStrike(h, seat, aim, coef * .67f, key, strike == 0, apexCrit && strike == 0, strike);
                }
                return;
            }
            if (IsV2Rc10)
            {
                var line = FindV2NearestTargets(at, float.MaxValue, hits, target);
                for (int i = 0; i < line.Count; i++)
                    RouteStrike(h, seat, line[i], coef, "v2.zhao.ult_a", true, apexCrit, i);
                return;
            }
            int done = 0;
            foreach (EnemyUnit e in Enemies.ToArray())
            {
                if (e.Health <= 0 || done >= hits) continue;
                ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.zhao.ult_b" : "v2.zhao.ult_a", true, apexCrit);
                done++;
            }
        }

        // 3: 张飞（前线化蓄怒 + 怒吼震地 + 6招可视化）
        private void CastV2ZhangFei(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            float area = ComputeV2AreaScale(h);
            float scale = hs.VisualEffectScale;
            Point2 at = target.Position;
            EmitV2Attack("v2.zhang.spear", h, seat, unit.Position, at, 110f * area * scale, target);
            v2ZhangRage += (IsV2Rc7 && Enemies.Count < 3 ? 1f : 1.0f + Math.Min(3f, Enemies.Count * 0.25f));
            foreach (EnemyUnit e in Enemies.ToArray())
                if (e.Health > 0 && Point2.Distance(e.Position, at) <= 110f * area)
                    ApplyV2Hit(h, seat, e, 0.90f, "v2.zhang.spear", true, false);

            bool roarNow = v2ZhangRage >= 6.0f || highlight >= 0 || doUlt;
            if (roarNow)
            {
                v2ZhangRage = 0f;
                float roarR = 160f * area;
                EmitV2Effect("v2.zhang.roar", h, seat, unit.Position, at, roarR, "怒吼震地");
                int pulled = 0;
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || Point2.Distance(e.Position, at) > roarR) continue;
                    if (hs.BasicLearned[0] || (IsV2Rc7 && Rc7DeepStudyHero == h && Endless.Awaken[h] == 1)) // 咆哮聚敌
                    {
                        float pullShift = (at.X - e.Position.X) * 0.35f;
                        if (IsV2Rc7 && Rc7DeepStudyHero == h && Endless.Awaken[h] == 1)
                            ShiftEnemy(e, Math.Max(-50f, Math.Min(50f, (target.Travelled - e.Travelled) * .4375f)));
                        else ShiftEnemy(e, Math.Max(-40f, Math.Min(40f, pullShift)));
                        pulled++;
                    }
                    ApplyV2Hit(h, seat, e, 0.92f, "v2.zhang.roar", true, false);
                }
                if (hs.BasicLearned[0]) EmitV2Effect("v2.zhang.pull", h, seat, at, at, roarR * 1.15f, "咆哮聚敌");
                if (hs.BasicLearned[1] && (pulled > 0 || highlight == 1)) // 猛撞崩飞
                {
                    EmitV2Effect("v2.zhang.collide", h, seat, at, at, roarR * 0.95f, "猛撞崩飞");
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= roarR * 0.95f)
                            ApplyV2Hit(h, seat, e, 0.72f, "v2.zhang.collide", false, false);
                }
                if (hs.BasicLearned[2]) // 踏地双震
                {
                    EmitV2Effect("v2.zhang.stomp", h, seat, at, at, roarR * 1.25f, "踏地双震");
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= roarR * 1.25f)
                            ApplyV2Hit(h, seat, e, 0.78f, "v2.zhang.stomp", false, false);
                }
                if (hs.BasicLearned[3]) // 回声连吼 (延迟0.6s)
                {
                    v2Delayed.Add(new V2DelayedHit
                    {
                        HeroId = h, Seat = seat, From = unit.Position, At = at,
                        FireAt = Time + 0.60f, Radius = roarR * 1.1f, Coef = 0.85f,
                        ActionKey = "v2.zhang.echo", Label = "回声连吼", AllowProc = false
                    });
                }
                if (hs.BasicLearned[4]) // 碎岩震带
                {
                    EmitV2Effect("v2.zhang.rift", h, seat, at, at, 125f * area, "碎岩震带");
                    if (v2FireZones.Count >= 4) RetireOldestZone();
                    v2FireZones.Add(new V2FireZone
                    {
                        HeroId = h, Seat = seat, At = at, Radius = 120f * area,
                        End = Time + 3.2f, NextTick = Time + 0.8f, Kind = "rift"
                    });
                }
                if (hs.BasicLearned[5]) // 狂矛横扫
                {
                    EmitV2Effect("v2.zhang.sweep", h, seat, unit.Position, at, 185f * area, "狂矛横扫");
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= 185f * area)
                            ApplyV2Hit(h, seat, e, 1.02f, "v2.zhang.sweep", true, false);
                }
            }

            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "声震九军" : "长坂当阳";
                float coef = (route == 2 ? 1.40f : 1.55f) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                EmitV2Effect(route == 2 ? "v2.zhang.ult_b" : "v2.zhang.ult_a", h, seat, unit.Position, at, 200f * area, ultName, ultName + "！");
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= 200f * area)
                        ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.zhang.ult_b" : "v2.zhang.ult_a", true, apexCrit);
            }
        }

        // 4: 马超（气劲近战 · 银骑冲阵 + 6招可视化）
        private void CastV2MaChao(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            float area = ComputeV2AreaScale(h);
            Point2 at = target.Position;
            EmitV2Attack("v2.ma.lance_hit", h, seat, unit.Position, at, 90f * area, target);
            bool hitStrong = false;
            EnemyUnit strongTarget = null;
            foreach (EnemyUnit e in Enemies.ToArray())
            {
                if (e.Health <= 0) continue;
                if (Point2.Distance(e.Position, at) <= 135f * area)
                {
                    if (e.Definition.IsBoss || e.Definition.Id == "elite") { hitStrong = true; strongTarget = e; }
                    ApplyV2Hit(h, seat, e, 0.96f, "v2.ma.lance_hit", true, false);
                }
            }

            bool chargeNow = hs.AttackCounter % 3 == 0 || highlight >= 0 || doUlt;
            if (chargeNow)
            {
                if (IsV2Rc7 && !rc7ForceTarget)
                    at = Rc7ChargeCenter(target, 240f).Position;
                Point2 cEnd = IsV2Rc7 ? Rc7RoutePosition(target, target.Travelled - 240f) :
                    new Point2(Math.Max(80f, at.X - 240f), at.Y);
                EmitV2Effect("v2.ma.charge", h, seat, at, cEnd, 110f * area, "西凉冲骑");
                if (hs.BasicLearned[0]) // 双骑并驱
                {
                    EmitV2Effect("v2.ma.twin", h, seat, new Point2(at.X, at.Y - 26f), new Point2(cEnd.X, cEnd.Y - 26f), 115f * area, "双骑并驱");
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= 185f * area)
                            ApplyV2Hit(h, seat, e, 0.78f, "v2.ma.twin", false, false);
                }
                if (hs.BasicLearned[1]) // 铁蹄震地
                {
                    EmitV2Effect("v2.ma.hoof", h, seat, at, at, 145f * area, "铁蹄震地");
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= 145f * area)
                            ApplyV2Hit(h, seat, e, hs.RouteSpecialACount > 0 ? 0.95f : 0.65f, "v2.ma.hoof", false, false);
                }
                if (hs.BasicLearned[2]) // 援骑连冲
                {
                    v2Delayed.Add(new V2DelayedHit
                    {
                        HeroId = h, Seat = seat, From = at, At = cEnd,
                        FireAt = Time + 0.50f, Radius = 155f * area, Coef = 0.85f,
                        ActionKey = "v2.ma.reinforce", Label = "援骑连冲"
                    });
                }
                if (hs.BasicLearned[3]) // 回马折冲
                {
                    EmitV2Effect("v2.ma.turn", h, seat, cEnd, at, 125f * area, "回马折冲");
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= 165f * area)
                            ApplyV2Hit(h, seat, e, hs.RouteSpecialBCount > 0 ? 1.05f : 0.74f, "v2.ma.turn", false, false);
                }
                if (hs.BasicLearned[4] && (hitStrong || highlight == 4)) // 枪挑重甲
                {
                    EnemyUnit st = strongTarget ?? target;
                    EmitV2Effect("v2.ma.lance", h, seat, st.Position, st.Position, 90f, "枪挑重甲");
                    float oldPen = hs.ArmorPenPct; hs.ArmorPenPct += 0.30f;
                    ApplyV2Hit(h, seat, st, 1.15f, "v2.ma.lance", true, false);
                    hs.ArmorPenPct = oldPen;
                }
                if (hs.BasicLearned[5]) // 前后夹击
                {
                    EmitV2Effect("v2.ma.pincer", h, seat, cEnd, at, 155f * area, "前后夹击");
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= 155f * area)
                            ApplyV2Hit(h, seat, e, 0.88f, "v2.ma.pincer", false, false);
                }
            }

            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "铁骑回环" : "西凉铁骑";
                float coef = (route == 2 ? 1.60f : 1.45f) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                EmitV2Effect(route == 2 ? "v2.ma.ult_b" : "v2.ma.ult_a", h, seat, unit.Position, at, 200f * area, ultName, ultName + "！");
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= 210f * area)
                        ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.ma.ult_b" : "v2.ma.ult_a", true, apexCrit);
            }
        }

        // 6: 张辽（破将强 · 插旗锁敌 + 紫刃扇斩 + 6招可视化）
        private void CastV2ZhangLiao(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            bool rc4 = IsV2Rc4;
            float area = ComputeV2AreaScale(h);
            EnemyUnit strong = Rc7ActualTarget(target, true);
            Point2 at = strong.Position;
            bool killedFlag = false;

            if (hs.BasicLearned[5]) // 暗影镖雨（先甩三镖）
            {
                EmitV2Effect("v2.liao.darts", h, seat, unit.Position, at, 80f * area, "暗影镖雨");
                int cnt = 0;
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || cnt >= 3) continue;
                    EndlessSlow(e, 1.4f, 0.65f);
                    ApplyV2Hit(h, seat, e, 0.45f, "v2.liao.darts", false, false);
                    cnt++;
                }
            }
            if (hs.AttackCounter % 3 == 0 || v2ZhangLiaoFlagId == 0 || highlight >= 0)
            {
                v2ZhangLiaoFlagId = strong.Id;
                if (IsV2Rc7) rc7FlagTransferred = false;
                if (hs.BasicLearned[0]) // 落旗伏击
                {
                    EmitV2Effect("v2.liao.flag", h, seat, at, at, 115f * area, "落旗伏击");
                    if (ApplyV2Hit(h, seat, strong, 0.90f, "v2.liao.flag", true, false)) killedFlag = true;
                }
            }
            float slashR = (rc4 ? 64f : 108f) * area;
            EmitV2Attack("v2.liao.slash", h, seat, unit.Position, at, slashR, strong);
            if (rc4)
            {
                var hits = FindV2NearestTargets(at, slashR, 2, strong);
                for (int i = 0; i < hits.Count; i++)
                {
                    EnemyUnit e = hits[i];
                    bool wasFlag = e.Id == v2ZhangLiaoFlagId;
                    float coef = wasFlag ? 1.40f : 1.10f;
                    if (ApplyV2Hit(h, seat, e, coef, "v2.liao.slash", true, false) && wasFlag) killedFlag = true;
                }
            }
            else
            {
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0) continue;
                    if (Point2.Distance(e.Position, at) <= 115f * area)
                    {
                        bool wasFlag = e.Id == v2ZhangLiaoFlagId;
                        float coef = wasFlag ? 1.25f : 0.92f;
                        if (ApplyV2Hit(h, seat, e, coef, "v2.liao.slash", true, false) && wasFlag) killedFlag = true;
                    }
                }
            }
            if (hs.BasicLearned[1] && (strong.Definition.IsBoss || strong.Definition.Id == "elite" || highlight == 1)) // 破鼓震眩
            {
                EmitV2Effect("v2.liao.stun", h, seat, at, at, 95f, "破鼓震眩");
                EndlessSlow(strong, 0.9f, 0.10f);
                ApplyV2Hit(h, seat, strong, 0.95f, "v2.liao.stun", false, false);
            }
            if (hs.BasicLearned[2] && (killedFlag || highlight == 2)) // 连旗追杀
            {
                EnemyUnit next = IsV2Rc7 ? Enemies.Find(x => x.Id == v2ZhangLiaoFlagId && x.Health > 0f) ?? Rc7ActualTarget(target, true)
                    : FindV2FrontlineTarget(true, false) ?? target;
                v2ZhangLiaoFlagId = next.Id;
                EmitV2Effect("v2.liao.relay", h, seat, at, next.Position, 95f, "连旗追杀");
                ApplyV2Hit(h, seat, next, 1.05f, "v2.liao.relay", true, false);
            }
            if (hs.BasicLearned[3]) // 双翼突袭
            {
                float wr = (rc4 ? 80f : 115f) * area;
                EmitV2Effect("v2.liao.wings", h, seat, new Point2(at.X - 50f, at.Y - 30f), new Point2(at.X + 50f, at.Y + 30f), wr, "双翼突袭");
                if (rc4)
                {
                    var hits = FindV2NearestTargets(at, 80f * area, 2, strong);
                    for (int i = 0; i < hits.Count; i++) ApplyV2Hit(h, seat, hits[i], 0.85f, "v2.liao.wings", false, false);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= 125f * area)
                            ApplyV2Hit(h, seat, e, 0.72f, "v2.liao.wings", false, false);
                }
            }
            if (hs.BasicLearned[4]) // 月牙扫尾
            {
                EnemyUnit lead = FindV2FrontlineTarget(false, false) ?? target;
                float swR = (rc4 ? 95f : 165f) * area;
                EmitV2Effect("v2.liao.sweep", h, seat, unit.Position, lead.Position, swR, "月牙扫尾");
                if (rc4)
                {
                    var hits = FindV2NearestTargets(lead.Position, swR, 4, lead);
                    for (int i = 0; i < hits.Count; i++) ApplyV2Hit(h, seat, hits[i], 0.90f, "v2.liao.sweep", false, false);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, lead.Position) <= swR)
                            ApplyV2Hit(h, seat, e, 0.78f, "v2.liao.sweep", false, false);
                }
            }
            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "八百破阵" : "威震逍遥津";
                float coef = (route == 2 ? 1.50f : 1.75f) * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                EmitV2Effect(route == 2 ? "v2.liao.ult_b" : "v2.liao.ult_a", h, seat, unit.Position, at, (rc4 ? 120f : 180f) * area, ultName, ultName + "！");
                int cap = route == 2 ? 3 + (hs.RouteSpecialBCount > 0 ? 1 : 0) : 2 + (hs.RouteSpecialACount > 0 ? 1 : 0);
                int cnt = 0;
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                if (IsV2Rc7 && route == 1 && Rc7DeepStudyHero == h)
                {
                    EnemyUnit flag = Rc7ActualTarget(target, true);
                    ApplyV2Hit(h, seat, flag, coef * .5f, "v2.liao.ult_a", true, false);
                    if (flag.Health > 0f) ApplyV2Hit(h, seat, flag, coef * .5f, "v2.liao.deep_second", false, false);
                    return;
                }
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || cnt >= cap) continue;
                    ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.liao.ult_b" : "v2.liao.ult_a", true, apexCrit);
                    cnt++;
                }
            }
        }

        private void CastV2GuanYu(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            float area = ComputeV2AreaScale(h);
            bool wide = hs.BasicLearned[1];
            float slashRadius = (wide ? 135f : 90f) * area * hs.VisualEffectScale;
            Point2 at = target.Position;
            EmitV2Attack("v2.guan.slash", h, seat, unit.Position, at, slashRadius, target);
            if (wide) EmitV2Effect("v2.guan.wide", h, seat, unit.Position, at, slashRadius, "巨刃横江");

            bool killedAny = false;
            bool hitStrong = false;
            EnemyUnit strongTarget = null;
            foreach (EnemyUnit e in Enemies.ToArray())
            {
                if (e.Health <= 0) continue;
                if (Point2.Distance(e.Position, at) <= slashRadius)
                {
                    if (e.Definition.IsBoss || e.Definition.Id == "elite") { hitStrong = true; strongTarget = e; }
                    if (ApplyV2Hit(h, seat, e, wide ? 1.20f : 1.00f, "v2.guan.slash", true, false))
                        killedAny = true;
                }
            }

            if (hs.BasicLearned[0]) // 回马反劈
            {
                if (IsV2Rc7 && !rc7ForceTarget && killedAny)
                {
                    EnemyUnit front = FindV2FrontlineTarget(false, false);
                    if (front != null) { at = front.Position; Rc7SuccessfulRetargets++; }
                }
                EmitV2Effect("v2.guan.back", h, seat, at, unit.Position, slashRadius * 0.9f, "回马反劈");
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0) continue;
                    if (Point2.Distance(e.Position, at) <= slashRadius * 0.9f)
                        if (ApplyV2Hit(h, seat, e, 0.78f, "v2.guan.back", true, false))
                            killedAny = true;
                }
            }
            if (hs.BasicLearned[2]) // 刀气纵贯
            {
                Point2 waveEnd = new Point2(at.X - 240f, at.Y);
                EmitV2Effect("v2.guan.wave", h, seat, at, waveEnd, 72f * area, "刀气纵贯");
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0) continue;
                    if (Point2.Distance(e.Position, at) <= 220f * area)
                        ApplyV2Hit(h, seat, e, 0.70f, "v2.guan.wave", true, false);
                }
            }
            if (hs.BasicLearned[3]) // 斩地余震
            {
                float qR = 130f * area;
                EmitV2Effect("v2.guan.quake", h, seat, at, at, qR, "斩地余震");
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0) continue;
                    if (Point2.Distance(e.Position, at) <= qR)
                    {
                        ShiftEnemy(e, -32f);
                        ApplyV2Hit(h, seat, e, 0.65f, "v2.guan.quake", true, false);
                    }
                }
            }
            if (hs.BasicLearned[4] && (hitStrong || highlight == 4)) // 破阵青雷
            {
                EnemyUnit st = strongTarget ?? target;
                Point2 sp = st.Position;
                EmitV2Effect("v2.guan.thunder", h, seat, sp, sp, 95f * area, "破阵青雷");
                ApplyV2Hit(h, seat, st, 1.15f, "v2.guan.thunder", true, false);
            }
            if (hs.BasicLearned[5] && (killedAny || highlight == 5)) // 斩杀连刀
            {
                EnemyUnit next = FindV2FrontlineTarget(false, true) ?? target;
                EmitV2Effect("v2.guan.exec_chain", h, seat, at, next.Position, 85f * area, "斩杀连刀");
                ApplyV2Hit(h, seat, next, 1.10f, "v2.guan.exec_chain", true, false);
            }

            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "单刀赴会" : "青龙过关";
                float baseGuanCoef = route == 2 ? 1.80f : (IsV2Rc11 && EnableRc11HeroRoutes ? 1.42f : 1.35f);
                float coef = baseGuanCoef * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                EnemyUnit boss = Rc7ActualTarget(target, true);
                string key = route == 2 ? "v2.guan.ult_b" : "v2.guan.ult_a";
                float radius = (route == 2 ? 120f : 175f) * area;
                EmitV2Effect(key, h, seat, unit.Position, IsV2Rc10 ? boss.Position : at,
                    IsV2Rc10 ? radius : 160f * area, ultName, ultName + "！");
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                bool forceCrit = apexCrit || (route == 2 && hs.RouteSpecialBCount > 0 && boss.Definition.IsBoss);
                if (IsV2Rc7 && route == 2 && Rc7DeepStudyHero == h && IsRc7Strong(boss))
                {
                    for (int strike = 0; strike < 3 && boss.Health > 0f; strike++)
                        RouteStrike(h, seat, boss, coef / 3f * (strike == 2 ? 1.25f : 1f), key, strike == 0, forceCrit, strike);
                    return;
                }
                if (IsV2Rc11 && EnableRc11HeroRoutes && route == 2 && IsRc7Strong(boss))
                {
                    // 乙「单刀赴会」：主目标强敌拆成四成、六成双斩；中途死亡即停，不转劈小兵。
                    RouteStrike(h, seat, boss, coef * 0.40f, key, true, forceCrit, 0);
                    if (boss.Health > 0f)
                        RouteStrike(h, seat, boss, coef * 0.60f, key, false, forceCrit, 1);
                    return;
                }
                var guanTargets = new List<EnemyUnit>();
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0) continue;
                    if (Point2.Distance(e.Position, boss.Position) <= radius)
                        guanTargets.Add(e);
                }
                bool guanBackBlade = IsV2Rc11 && EnableRc11HeroRoutes && route == 1 && guanTargets.Count >= 3;
                float firstCoef = guanBackBlade ? coef * 0.75f : coef;
                for (int gi = 0; gi < guanTargets.Count; gi++)
                {
                    EnemyUnit e = guanTargets[gi];
                    if (e.Health <= 0) continue;
                    // 整片斩击只从主目标发出一条刀光，邻兵沿用各自的真实命中。
                    if (e == boss) RouteStrike(h, seat, e, firstCoef, key, true, forceCrit, 0);
                    else ApplyV2Hit(h, seat, e, firstCoef, key, true, forceCrit);
                }
                if (guanBackBlade)
                {
                    // 甲「青龙过关」：命中至少 3 人时将 25% 原伤害留给回刀，同批存活目标各结算一次余段。
                    EmitV2Effect("v2.guan.ult_a_back", h, seat, boss.Position, unit.Position, radius * 0.9f, "青龙回刀");
                    for (int gi = 0; gi < guanTargets.Count; gi++)
                    {
                        EnemyUnit e = guanTargets[gi];
                        if (e.Health <= 0) continue;
                        ApplyV2Hit(h, seat, e, coef * 0.25f, "v2.guan.ult_a_back", false, forceCrit);
                    }
                }
            }
        }

        private void CastV2HuangZhong(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            bool rc4 = IsV2Rc4;
            float area = ComputeV2AreaScale(h);
            int pierceMax = IsV2Rc9 ? (hs.BasicLearned[0] ? 5 : 2) : (rc4 ? Math.Min(4, 2 + (hs.BasicLearned[0] ? 2 : 0)) : (2 + (hs.BasicLearned[0] ? 2 : 0) + (hs.RouteSpecialACount > 0 ? 3 : 0)));
            // 绝技先落到活目标上。旧版本保持普攻先结算，以兼容历史回放。
            if (IsV2Rc10 && doUlt)
            {
                HuangZhongUltimate(h, seat, unit, hs, target, area);
                if (target.Health <= 0f)
                {
                    target = FindV2FrontlineTarget(false, false);
                    if (target == null) return;
                }
            }
            Point2 at = target.Position;
            EmitV2Attack("v2.huang.arrow", h, seat, unit.Position, at, 26f * area, target);

            if (hs.BasicLearned[0])
                EmitV2Effect("v2.huang.pierce", h, seat, unit.Position, at, 42f * area, "穿杨重矢");

            var hitList = new List<EnemyUnit>();
            hitList.Add(target);
            for (int i = 0; i < Enemies.Count && hitList.Count < pierceMax; i++)
            {
                EnemyUnit e = Enemies[i];
                if (e == target || e.Health <= 0) continue;
                if (Point2.Distance(e.Position, at) <= 180f * area) hitList.Add(e);
            }
            float arrowCoef = IsV2Rc9 ? (hs.BasicLearned[0] ? 1.35f : 1.18f) : (hs.BasicLearned[0] ? 1.15f : 0.95f);
            for (int i = 0; i < hitList.Count; i++)
                ApplyV2Hit(h, seat, hitList[i], arrowCoef, "v2.huang.arrow", true, false);

            if (hs.BasicLearned[1]) // 三箭齐发
            {
                EmitV2Effect("v2.huang.triple", h, seat, unit.Position, at, 60f * area, "三箭齐发");
                int extra = 0;
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || extra >= 2) continue;
                    ApplyV2Hit(h, seat, e, 0.72f, "v2.huang.triple", true, false);
                    extra++;
                }
            }
            if (hs.BasicLearned[2]) // 连珠速射
            {
                EnemyUnit chase = FindV2FrontlineTarget(false, true) ?? target;
                EmitV2Effect("v2.huang.double", h, seat, unit.Position, chase.Position, 30f, "连珠速射");
                ApplyV2Hit(h, seat, chase, IsV2Rc9 ? 1.05f : 0.85f, "v2.huang.double", true, false);
            }
            if (hs.BasicLearned[3]) // 爆裂火箭
            {
                float r = (rc4 ? 72f : 115f) * area;
                EmitV2Effect("v2.huang.firebomb", h, seat, at, at, r, "爆裂火箭");
                if (rc4)
                {
                    var hits = FindV2NearestTargets(at, r, 4, target);
                    for (int i = 0; i < hits.Count; i++) ApplyV2Hit(h, seat, hits[i], 0.85f, "v2.huang.firebomb", true, false);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= r)
                            ApplyV2Hit(h, seat, e, 0.75f, "v2.huang.firebomb", true, false);
                }
            }
            if (hs.BasicLearned[4]) // 折返飞翎
            {
                EnemyUnit lead = FindV2FrontlineTarget(false, false) ?? target;
                EmitV2Effect("v2.huang.boomerang", h, seat, at, lead.Position, 36f, "折返飞翎");
                ApplyV2Hit(h, seat, lead, IsV2Rc9 ? 1.05f : 0.80f, "v2.huang.boomerang", true, false);
            }
            int rainPeriod = IsV2Rc9 ? 2 : 3;
            if (hs.BasicLearned[5] && (hs.AttackCounter % rainPeriod == 0 || highlight == 5)) // 天降箭雨
            {
                float r = (rc4 ? 108f : 145f) * area;
                EmitV2Effect("v2.huang.rain", h, seat, at, at, r, "天降箭雨");
                if (rc4)
                {
                    var hits = FindV2NearestTargets(at, r, 5, target);
                    for (int i = 0; i < hits.Count; i++) ApplyV2Hit(h, seat, hits[i], 0.96f, "v2.huang.rain", true, false);
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (e.Health > 0 && Point2.Distance(e.Position, at) <= r)
                            ApplyV2Hit(h, seat, e, 0.88f, "v2.huang.rain", true, false);
                }
            }

            if (!IsV2Rc10 && doUlt) HuangZhongUltimate(h, seat, unit, hs, target, area);
        }

        private void HuangZhongUltimate(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, float area)
        {
            bool rc4 = IsV2Rc4;
            Point2 at = target.Position;
            int route = Endless.Awaken[h];
            string ultName = route == 2 ? "万箭归心" : "百步穿杨";
            float baseUlt = IsV2Rc9 ? (route == 2 ? 1.45f : 2.15f) : (route == 2 ? 1.25f : (rc4 ? 1.90f : 1.75f));
            float coef = baseUlt * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
            EmitV2Effect(route == 2 ? "v2.huang.ult_b" : "v2.huang.ult_a", h, seat, unit.Position, at, (rc4 ? 120f : 150f) * area, ultName, ultName + "！");
            int cap = route == 2 ? 8 : 5;
            if (IsV2Rc10)
            {
                EnemyUnit leadArrow = route == 1 ? Rc7ActualTarget(target, true) : target;
                List<EnemyUnit> volley;
                if (IsV2Rc11 && EnableRc11HeroRoutes)
                {
                    volley = route == 1
                        ? FindHuangZhongRayTargets(unit.Position, leadArrow, 55f * area, cap)
                        : FindHuangZhongFrontVolleyTargets(cap);
                }
                else
                {
                    volley = FindV2NearestTargets(leadArrow.Position, float.MaxValue, cap, leadArrow);
                }
                for (int i = 0; i < volley.Count; i++)
                {
                    if (IsV2Rc11 && EnableRc11HeroRoutes) rc7CastHits.Add(volley[i].Id);
                    RouteStrike(h, seat, volley[i], coef, route == 2 ? "v2.huang.ult_b" : "v2.huang.ult_a",
                        true, hs.HasMythicRouteApex && route == 2, i);
                }
                return;
            }
            int cnt = 0;
            bool apexCrit = hs.HasMythicRouteApex && route == 2;
            foreach (EnemyUnit e in Enemies.ToArray())
            {
                if (e.Health <= 0 || cnt >= cap) continue;
                ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.huang.ult_b" : "v2.huang.ult_a", true, apexCrit);
                cnt++;
            }
        }

        private void CastV2ZhouYu(int h, int seat, HeroUnit unit, HeroV2Stats hs, EnemyUnit target, int highlight, bool doUlt)
        {
            float area = ComputeV2AreaScale(h);
            float radius = 115f * area * hs.VisualEffectScale;
            Point2 at = target.Position;
            EmitV2Attack("v2.zhou.fireball", h, seat, unit.Position, at, radius, target);

            if (hs.BasicLearned[0]) // 落火炸裂
            {
                EmitV2Effect("v2.zhou.blast", h, seat, at, at, radius * 1.15f, "落火炸裂");
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= radius * 1.15f)
                        ApplyV2Hit(h, seat, e, 0.90f, "v2.zhou.blast", true, false);
            }

            // 落火即造成首次直伤
            foreach (EnemyUnit e in Enemies.ToArray())
                if (e.Health > 0 && Point2.Distance(e.Position, at) <= radius)
                    ApplyV2Hit(h, seat, e, 0.68f, "v2.zhou.fireball", true, false);

            int maxZones = 3 + (hs.RouteSpecialACount > 0 ? 2 : 0);
            if (v2FireZones.Count >= maxZones) RetireOldestZone();
            var z = new V2FireZone
            {
                HeroId = h, Seat = seat, At = at, Radius = radius,
                End = Time + 4.0f, NextTick = Time + 0.75f,
                NextWave = Time + 1.50f, HasWave = hs.BasicLearned[3], HasBurnout = hs.BasicLearned[4]
            };
            v2FireZones.Add(z);

            if (hs.BasicLearned[1]) // 连营火带
            {
                Point2 other = v2FireZones.Count >= 2 ? v2FireZones[v2FireZones.Count - 2].At : new Point2(at.X - 120f, at.Y);
                EmitV2Effect("v2.zhou.link", h, seat, other, at, 60f * area, "连营火带");
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && EndlessDistLine(e.Position, other, at) <= 65f * area)
                        ApplyV2Hit(h, seat, e, 0.55f, "v2.zhou.link", false, false);
            }
            if (hs.BasicLearned[2]) // 双火齐投
            {
                Point2 at2 = new Point2(at.X - 95f, at.Y);
                EmitV2Effect("v2.zhou.twin", h, seat, unit.Position, at2, radius * 0.9f, "双火齐投");
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at2) <= radius * 0.9f)
                        ApplyV2Hit(h, seat, e, 0.60f, "v2.zhou.twin", false, false);
            }
            if (hs.BasicLearned[5]) // 火凤巡江
            {
                Point2 end = new Point2(Math.Max(80f, at.X - 320f), at.Y);
                EmitV2Effect("v2.zhou.phoenix", h, seat, at, end, 95f * area, "火凤巡江");
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, at) <= 280f * area)
                        ApplyV2Hit(h, seat, e, 0.80f, "v2.zhou.phoenix", true, false);
            }

            if (doUlt)
            {
                int route = Endless.Awaken[h];
                string ultName = route == 2 ? "赤壁鏖兵" : "烈火封江";
                float baseZhouCoef = route == 2 ? (IsV2Rc11 && EnableRc11HeroRoutes ? 1.58f : 1.50f) : 1.25f;
                float coef = baseZhouCoef * (hs.HasMythicRouteApex ? 2.0f : 1.0f);
                Point2 ultCenter = (IsV2Rc11 && EnableRc11HeroRoutes && route == 2) ? PickZhouYuDensestFireZone(target) : at;
                EmitV2Effect(route == 2 ? "v2.zhou.ult_b" : "v2.zhou.ult_a", h, seat, unit.Position, ultCenter, 185f * area, ultName, ultName + "！");
                bool apexCrit = hs.HasMythicRouteApex && route == 2;
                if (IsV2Rc11 && EnableRc11HeroRoutes && route == 1)
                {
                    // 甲「烈火封江」：沿目标所在道路前后各 230 单位绘制火带，不误伤平行路。
                    float stripHalf = 230f * area;
                    foreach (EnemyUnit e in Enemies.ToArray())
                    {
                        if (e.Health <= 0 || e.Route != target.Route) continue;
                        if (Math.Abs(e.Travelled - target.Travelled) <= stripHalf)
                        {
                            EndlessSlow(e, 2.0f, 0.50f);
                            ApplyV2Hit(h, seat, e, coef, "v2.zhou.ult_a", true, apexCrit);
                        }
                    }
                }
                else
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                    {
                        if (e.Health <= 0) continue;
                        if (Point2.Distance(e.Position, ultCenter) <= 185f * area)
                        {
                            if (route == 1) EndlessSlow(e, 2.0f, 0.50f);
                            ApplyV2Hit(h, seat, e, coef, route == 2 ? "v2.zhou.ult_b" : "v2.zhou.ult_a", true, apexCrit);
                        }
                    }
                }
            }
        }

        private void CastV2Fallback(int h, int seat, HeroUnit unit, EnemyUnit target)
        {
            EmitV2Attack("v2.basic", h, seat, unit.Position, target.Position, 60f, target);
            ApplyV2Hit(h, seat, target, 0.90f, "v2.basic", true, false);
        }

        private void EnsureV2CombatRng()
        {
            if (v2CombatRng == null)
                v2CombatRng = new EndlessRng(Endless != null ? (uint)(Endless.Seed * 7 + 31) : 0x51F7A3u);
        }

        private void V2OnBeginWave(int displayWave)
        {
            if (v2PeakTrackedWave > 0 && v2PeakTrackedWave != displayWave)
                FinalizeV2WavePeaks(v2PeakTrackedWave);
            v2PeakTrackedWave = displayWave;
            v2WaveLeakedCount = 0;
            v2NextLaneIndex = 0;
            if (Endless != null && Endless.V2 != null && displayWave > Endless.V2.CurrentWave)
                Endless.V2.CurrentWave = displayWave;
        }

        private void V2OnEnemyLeaked()
        {
            v2WaveLeakedCount++;
        }

        private void V2OnWaveCleared(int clearedWave)
        {
            FinalizeV2WavePeaks(clearedWave);
            if (Endless == null || Endless.V2 == null) return;
            bool zeroLeak = v2WaveLeakedCount == 0;
            int reward = Endless.V2.GrantWaveReward(Endless, clearedWave, zeroLeak);
            string text = "第 " + clearedWave + " 波肃清 · 军饷 +" + reward + (zeroLeak ? "(无损)" : "") + " · 免费重抽 +1";
            BattleEvent ev = Emit("v2_wave_clear", null, new Point2(960, 220), new Point2(960, 220), reward, text);
            ev.FromHeroSeat = -1;
            ev.Phase = zeroLeak ? "flawless" : "cleared";
            ev.CalloutText = text;
        }

        public const float DefaultP15WaveHpGrowth = 1.135f;
        public const float DefaultRc1WaveHpGrowth = 1.124f;
        private float V2WaveHpGrowth = 0f;

        public void SetV2WaveHpGrowth(float g) { V2WaveHpGrowth = g; }

        public static float DefaultGrowthForRevision(int combatRevision)
        {
            return combatRevision >= EndlessDraft.V2CombatRevisionRc1 ? DefaultRc1WaveHpGrowth : DefaultP15WaveHpGrowth;
        }

        public void GetV2FireZones(List<EndlessZoneInfo> output)
        {
            if (output == null) return;
            output.Clear();
            for (int i = 0; i < v2FireZones.Count; i++)
            {
                V2FireZone z = v2FireZones[i];
                output.Add(new EndlessZoneInfo
                {
                    Id = i + 1,
                    At = z.At,
                    Radius = z.Radius,
                    Start = 0f,
                    End = z.End,
                    Hero = z.HeroId
                });
            }
        }

        public static WaveDefinition BuildV2Wave(int displayWave)
        {
            return BuildV2Wave(displayWave, EndlessDraft.V2CombatRevisionP1, 1.135f);
        }

        public static WaveDefinition BuildV2Wave(int displayWave, int combatRevision)
        {
            return BuildV2Wave(displayWave, combatRevision, DefaultGrowthForRevision(combatRevision));
        }

        public static WaveDefinition BuildV2Wave(int displayWave, int combatRevision, float p15Growth)
        {
            return BuildV2Wave(displayWave, combatRevision, p15Growth, 1.145f, 1.195f, 1.215f);
        }

        public static WaveDefinition BuildV2Wave(int displayWave, int combatRevision, float p15Growth, float rc2G1, float rc2G2, float rc2G3)
        {
            float effGrowth = p15Growth > 0f ? p15Growth : DefaultGrowthForRevision(combatRevision);
            int w = Math.Max(1, displayWave);
            int n = w - 1;
            bool rc5 = combatRevision >= EndlessDraft.V2CombatRevisionRc5;
            bool rc4 = combatRevision >= EndlessDraft.V2CombatRevisionRc4;
            bool rc3 = combatRevision >= EndlessDraft.V2CombatRevisionRc3;
            bool rc2 = combatRevision >= EndlessDraft.V2CombatRevisionRc2;
            float baseWaveHp;
            if (rc5)
            {
                if (w <= 6)
                    baseWaveHp = 1.30f * (float)Math.Pow(1.168f, w - 1);
                else if (w <= 18)
                    baseWaveHp = 1.30f * (float)Math.Pow(1.168f, 5) * (float)Math.Pow(1.174f, w - 6);
                else if (w <= 30)
                    baseWaveHp = 1.30f * (float)Math.Pow(1.168f, 5) * (float)Math.Pow(1.174f, 12) * (float)Math.Pow(1.148f, w - 18);
                else
                    baseWaveHp = 1.30f * (float)Math.Pow(1.168f, 5) * (float)Math.Pow(1.174f, 12) * (float)Math.Pow(1.148f, 12) * (float)Math.Pow(1.175f, w - 30);
            }
            else if (rc4)
            {
                if (w <= 6)
                    baseWaveHp = 1.28f * (float)Math.Pow(1.170f, w - 1);
                else if (w <= 18)
                    baseWaveHp = 1.28f * (float)Math.Pow(1.170f, 5) * (float)Math.Pow(1.176f, w - 6);
                else if (w <= 30)
                    baseWaveHp = 1.28f * (float)Math.Pow(1.170f, 5) * (float)Math.Pow(1.176f, 12) * (float)Math.Pow(1.152f, w - 18);
                else
                    baseWaveHp = 1.28f * (float)Math.Pow(1.170f, 5) * (float)Math.Pow(1.176f, 12) * (float)Math.Pow(1.152f, 12) * (float)Math.Pow(1.178f, w - 30);
            }
            else if (rc3)
            {
                if (w <= 6)
                    baseWaveHp = 1.25f * (float)Math.Pow(1.155f, w - 1);
                else if (w <= 18)
                    baseWaveHp = 1.25f * (float)Math.Pow(1.155f, 5) * (float)Math.Pow(1.168f, w - 6);
                else if (w <= 30)
                    baseWaveHp = 1.25f * (float)Math.Pow(1.155f, 5) * (float)Math.Pow(1.168f, 12) * (float)Math.Pow(1.142f, w - 18);
                else
                    baseWaveHp = 1.25f * (float)Math.Pow(1.155f, 5) * (float)Math.Pow(1.168f, 12) * (float)Math.Pow(1.142f, 12) * (float)Math.Pow(1.170f, w - 30);
            }
            else if (rc2)
            {
                if (w <= 6)
                    baseWaveHp = 1.12f * (float)Math.Pow(rc2G1, w - 1);
                else if (w <= 18)
                    baseWaveHp = 1.12f * (float)Math.Pow(rc2G1, 5) * (float)Math.Pow(rc2G2, w - 6);
                else
                    baseWaveHp = 1.12f * (float)Math.Pow(rc2G1, 5) * (float)Math.Pow(rc2G2, 12) * (float)Math.Pow(rc2G3, w - 18);
            }
            else if (combatRevision >= EndlessDraft.V2CombatRevisionP15)
            {
                baseWaveHp = 1.12f * (float)Math.Pow(effGrowth, n);
            }
            else
            {
                baseWaveHp = 1.15f + 0.16f * n + 0.0085f * n * n;
                if (w > 30) baseWaveHp *= (float)Math.Pow(1.045, w - 30);
            }
            float speedScale = rc4
                ? (w <= 1 ? 1.04f : w == 2 ? 1.14f : w == 3 ? 1.24f : w == 4 ? 1.32f : w == 5 ? 1.40f : w == 6 ? 1.46f : (1.50f * Math.Min(1.42f, 1.0f + 0.011f * (w - 7))))
                : rc3
                    ? (1.28f * Math.Min(1.42f, 1.0f + 0.010f * n))
                    : rc2
                        ? (1.30f * Math.Min(1.45f, 1.0f + 0.011f * n))
                        : (1.25f * Math.Min(1.35f, 1.0f + 0.009f * n));

            bool rc1 = combatRevision >= EndlessDraft.V2CombatRevisionRc1;
            float eliteMul = rc5
                ? (w <= 30 ? 3.10f : Math.Min(3.80f, 3.10f + (w - 30) * 0.035f))
                : rc4
                    ? (w <= 30 ? 2.65f : Math.Min(3.30f, 2.65f + (w - 30) * 0.0325f))
                    : rc3
                        ? (w <= 30 ? 3.40f : Math.Min(4.20f, 3.40f + (w - 30) * 0.04f))
                        : rc1
                            ? (w <= 30 ? 3.60f : Math.Min(4.40f, 3.60f + (w - 30) * 0.04f))
                            : (w <= 30 ? 4.50f : Math.Min(5.50f, 4.50f + (w - 30) * 0.03f));
            float bossMul;
            if (rc5)
            {
                if (w <= 6) bossMul = 7.2f;
                else if (w <= 18) bossMul = 7.2f + (w - 6) * (1.0f / 12f);
                else if (w <= 30) bossMul = 8.2f + (w - 18) * (0.6f / 12f);
                else bossMul = Math.Min(10.8f, 8.8f + (w - 30) * 0.10f);
            }
            else if (rc4)
            {
                if (w <= 6) bossMul = 5.8f;
                else if (w <= 18) bossMul = 5.8f + (w - 6) * (0.7f / 12f);
                else if (w <= 30) bossMul = 6.5f + (w - 18) * (0.2f / 12f);
                else bossMul = Math.Min(8.2f, 6.7f + (w - 30) * 0.075f);
            }
            else if (rc3)
            {
                if (w <= 6) bossMul = 9.5f;
                else if (w <= 18) bossMul = 9.5f + (w - 6) * (1.8f / 12f);
                else if (w <= 30) bossMul = 11.3f + (w - 18) * (1.2f / 12f);
                else bossMul = Math.Min(15.0f, 12.5f + (w - 30) * 0.14f);
            }
            else if (rc1)
            {
                if (w <= 6) bossMul = 10.0f;
                else if (w <= 12) bossMul = 10.0f + (w - 6) * 0.25f;
                else if (w <= 30) bossMul = 11.5f + (w - 12) * (1.5f / 18f);
                else bossMul = Math.Min(15.0f, 13.0f + (w - 30) * 0.10f);
            }
            else
            {
                bossMul = w <= 30 ? 22.0f : Math.Min(28.0f, 22.0f + (w - 30) * 0.20f);
            }

            bool hasBoss = (w % 6 == 0);
            bool rc6 = combatRevision >= EndlessDraft.V2CombatRevisionRc6;
            int bossCount = rc6 ? EndlessV2Enemies.BossCount(w) : hasBoss ? 1 : 0;

            string[] themes = { "黄巾潮涌", "铁骑突袭", "盾阵推进", "精甲压境", "兵海围城", "敌将压阵" };
            string waveName = hasBoss ? "敌将压阵" : themes[n % 5];
            var wave = new WaveDefinition { StartDelay = 0.8f, Name = waveName };

            if (rc5)
            {
                int total;
                if (w <= 10) total = 56 + (int)Math.Round((w - 1) * 44.0 / 9.0, MidpointRounding.AwayFromZero);
                else if (w <= 20) total = 100 + (int)Math.Round((w - 10) * 40.0 / 10.0, MidpointRounding.AwayFromZero);
                else if (w <= 30) total = 140 + (int)Math.Round((w - 20) * 28.0 / 10.0, MidpointRounding.AwayFromZero);
                else total = Math.Min(176, 168 + (w - 30));

                int elites = 0;
                if (w <= 10) elites = 0;
                else if (w <= 20) elites = Math.Min(6, 2 + (w - 11) / 2);
                else if (w <= 30) elites = Math.Min(8, 6 + (w - 21) / 4);
                else elites = Math.Min(11, 8 + (w - 31) / 3);

                int rest = Math.Max(10, total - elites - bossCount);
                int basePer = rest / 5;
                int rem = rest % 5;
                float interval = Math.Max(0.20f, 0.25f - Math.Min(0.05f, n * 0.002f));
                float[] roundDelays = { 0.00f, 3.20f, 6.40f, 9.60f, 12.80f };

                string idFrontA = (n % 2 == 0) ? "infantry" : "archer";
                string idFrontB = (n % 2 == 0) ? "archer" : "infantry";
                string idRear = (n % 3 == 2) ? "cavalry" : "shield";
                float rearHpMul = idRear == "cavalry" ? 0.92f : 1.60f;
                float rearSpdMul = idRear == "cavalry" ? 1.22f : 1.00f;

                for (int r = 0; r < 5; r++)
                {
                    int rc = basePer + (r < rem ? 1 : 0);
                    int ra = (rc + 1) / 2;
                    int rb = rc - ra;
                    string idA = (r == 0 || r == 3) ? idFrontA : (r == 2 ? idFrontB : idRear);
                    string idB = (r == 0 || r == 3) ? idFrontB : (r == 2 ? idRear : idFrontA);
                    float hpA = (idA == idRear) ? baseWaveHp * rearHpMul : baseWaveHp;
                    float spdA = (idA == idRear) ? speedScale * rearSpdMul : speedScale;
                    float hpB = (idB == idRear) ? baseWaveHp * rearHpMul : baseWaveHp;
                    float spdB = (idB == idRear) ? speedScale * rearSpdMul : speedScale;

                    wave.Groups.Add(new SpawnGroup { EnemyId = idA, RouteId = "u_road", Count = ra, Interval = interval, Delay = roundDelays[r], HealthScale = hpA, SpeedScale = spdA });
                    wave.Groups.Add(new SpawnGroup { EnemyId = idB, RouteId = "u_road", Count = rb, Interval = interval, Delay = roundDelays[r] + 0.14f, HealthScale = hpB, SpeedScale = spdB });
                }

                if (elites > 0)
                {
                    int eBase = elites / 3;
                    int eRem = elites % 3;
                    float[] eDelays = { 3.60f, 8.20f, 12.40f };
                    for (int ei = 0; ei < 3; ei++)
                    {
                        int ec = eBase + (ei < eRem ? 1 : 0);
                        if (ec > 0)
                            wave.Groups.Add(new SpawnGroup { EnemyId = "elite", RouteId = "u_road", Count = ec, Interval = 0.42f, Delay = eDelays[ei], HealthScale = baseWaveHp * eliteMul, SpeedScale = speedScale * 0.94f });
                    }
                }
                if (rc6) EndlessV2Enemies.Arrange(wave,w,baseWaveHp,speedScale,bossMul,combatRevision);
                else if (hasBoss)
                {
                    int bossIdx = ((w / 6) - 1) % bossesDrill.Length;
                    if (bossIdx < 0) bossIdx = 0;
                    wave.Groups.Add(new SpawnGroup
                    {
                        EnemyId = bossesDrill[bossIdx], RouteId = "u_road", Count = 1,
                        Interval = 1.0f, Delay = 6.00f, HealthScale = baseWaveHp * bossMul, SpeedScale = speedScale * 0.92f
                    });
                }
                return wave;
            }

            if (rc4)
            {
                int total;
                if (w <= 10) total = 48 + (int)Math.Round((w - 1) * 40.0 / 9.0, MidpointRounding.AwayFromZero);
                else if (w <= 20) total = 88 + (int)Math.Round((w - 10) * 36.0 / 10.0, MidpointRounding.AwayFromZero);
                else if (w <= 30) total = 124 + (int)Math.Round((w - 20) * 24.0 / 10.0, MidpointRounding.AwayFromZero);
                else total = Math.Min(156, 148 + (w - 30));

                int elites = 0;
                if (w > 10 && w <= 20) elites = Math.Min(5, 2 + (w - 11) / 3);
                else if (w <= 30) elites = Math.Min(7, 5 + (w - 21) / 5);
                else elites = Math.Min(10, 7 + (w - 31) / 4);

                int rest = Math.Max(6, total - elites - bossCount);
                int p1 = rest / 3;
                int p2 = (rest - p1) / 2;
                int p3 = rest - p1 - p2;
                int p1a = (p1 + 1) / 2, p1b = p1 - p1a;
                int p2a = (p2 + 1) / 2, p2b = p2 - p2a;
                int p3a = (p3 + 1) / 2, p3b = p3 - p3a;
                float interval = Math.Max(0.16f, 0.20f - Math.Min(0.04f, n * 0.0016f));

                string idFrontA = (n % 2 == 0) ? "infantry" : "archer";
                string idFrontB = (n % 2 == 0) ? "archer" : "infantry";
                string idRear = (n % 3 == 2) ? "cavalry" : "shield";
                float rearHpMul = idRear == "cavalry" ? 0.92f : 1.60f;
                float rearSpdMul = idRear == "cavalry" ? 1.22f : 1.00f;

                wave.Groups.Add(new SpawnGroup { EnemyId = idFrontA, RouteId = "u_road", Count = p1a, Interval = interval, Delay = 0.00f, HealthScale = baseWaveHp, SpeedScale = speedScale });
                wave.Groups.Add(new SpawnGroup { EnemyId = idFrontB, RouteId = "u_road", Count = p1b, Interval = interval, Delay = 0.12f, HealthScale = baseWaveHp, SpeedScale = speedScale });
                wave.Groups.Add(new SpawnGroup { EnemyId = idRear,   RouteId = "u_road", Count = p2a, Interval = interval, Delay = 2.30f, HealthScale = baseWaveHp * rearHpMul, SpeedScale = speedScale * rearSpdMul });
                wave.Groups.Add(new SpawnGroup { EnemyId = idFrontA, RouteId = "u_road", Count = p2b, Interval = interval, Delay = 2.42f, HealthScale = baseWaveHp, SpeedScale = speedScale });
                wave.Groups.Add(new SpawnGroup { EnemyId = idFrontB, RouteId = "u_road", Count = p3a, Interval = interval, Delay = 4.60f, HealthScale = baseWaveHp, SpeedScale = speedScale });
                wave.Groups.Add(new SpawnGroup { EnemyId = idRear,   RouteId = "u_road", Count = p3b, Interval = interval, Delay = 4.72f, HealthScale = baseWaveHp * rearHpMul, SpeedScale = speedScale * rearSpdMul });

                if (elites > 0)
                {
                    int e1 = (elites + 1) / 2, e2 = elites - e1;
                    wave.Groups.Add(new SpawnGroup { EnemyId = "elite", RouteId = "u_road", Count = e1, Interval = 0.38f, Delay = 1.60f, HealthScale = baseWaveHp * eliteMul, SpeedScale = speedScale * 0.94f });
                    if (e2 > 0)
                        wave.Groups.Add(new SpawnGroup { EnemyId = "elite", RouteId = "u_road", Count = e2, Interval = 0.38f, Delay = 3.90f, HealthScale = baseWaveHp * eliteMul, SpeedScale = speedScale * 0.94f });
                }
                if (hasBoss)
                {
                    int bossIdx = ((w / 6) - 1) % bossesDrill.Length;
                    if (bossIdx < 0) bossIdx = 0;
                    wave.Groups.Add(new SpawnGroup
                    {
                        EnemyId = bossesDrill[bossIdx], RouteId = "u_road", Count = 1,
                        Interval = 1.0f, Delay = 2.50f, HealthScale = baseWaveHp * bossMul, SpeedScale = speedScale * 0.92f
                    });
                }
                return wave;
            }

            if (rc3)
            {
                int total;
                if (w <= 10) total = 36 + (int)Math.Round((w - 1) * 32.0 / 9.0, MidpointRounding.AwayFromZero);
                else if (w <= 20) total = 68 + (int)Math.Round((w - 10) * 28.0 / 10.0, MidpointRounding.AwayFromZero);
                else if (w <= 30) total = 96 + (int)Math.Round((w - 20) * 20.0 / 10.0, MidpointRounding.AwayFromZero);
                else total = Math.Min(124, 116 + (w - 30));

                int elites = 0;
                if (w > 10 && w <= 24) elites = Math.Min(5, 2 + (w - 11) / 5);
                else if (w >= 25) elites = Math.Min(8, 5 + (w - 25) / 6);

                int rest = Math.Max(4, total - elites - bossCount);
                int front = rest / 2;
                int rear = rest - front;
                int fA = (front + 1) / 2, fB = front - fA;
                int rA = (rear + 1) / 2, rB = rear - rA;
                float interval = Math.Max(0.16f, 0.20f - Math.Min(0.04f, n * 0.0016f));

                string idFrontA = (n % 2 == 0) ? "infantry" : "archer";
                string idFrontB = (n % 2 == 0) ? "archer" : "infantry";
                string idRear = (n % 3 == 2) ? "cavalry" : "shield";
                float rearHpMul = idRear == "cavalry" ? 0.92f : 1.65f;
                float rearSpdMul = idRear == "cavalry" ? 1.22f : 1.00f;

                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = idFrontA, RouteId = "u_road", Count = fA,
                    Interval = interval, Delay = 0.0f, HealthScale = baseWaveHp, SpeedScale = speedScale
                });
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = idFrontB, RouteId = "u_road", Count = fB,
                    Interval = interval, Delay = 0.08f, HealthScale = baseWaveHp, SpeedScale = speedScale
                });
                if (elites > 0)
                {
                    wave.Groups.Add(new SpawnGroup
                    {
                        EnemyId = "elite", RouteId = "u_road", Count = elites,
                        Interval = 0.36f, Delay = 1.45f, HealthScale = baseWaveHp * eliteMul, SpeedScale = speedScale * 0.94f
                    });
                }
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = idRear, RouteId = "u_road", Count = rA,
                    Interval = interval, Delay = 2.10f, HealthScale = baseWaveHp * rearHpMul, SpeedScale = speedScale * rearSpdMul
                });
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = idFrontA, RouteId = "u_road", Count = rB,
                    Interval = interval, Delay = 2.18f, HealthScale = baseWaveHp, SpeedScale = speedScale
                });
                if (hasBoss)
                {
                    int bossIdx = ((w / 6) - 1) % bossesDrill.Length;
                    if (bossIdx < 0) bossIdx = 0;
                    wave.Groups.Add(new SpawnGroup
                    {
                        EnemyId = bossesDrill[bossIdx], RouteId = "u_road", Count = 1,
                        Interval = 1.0f, Delay = 2.20f, HealthScale = baseWaveHp * bossMul, SpeedScale = speedScale * 0.92f
                    });
                }
                return wave;
            }

            if (w <= 10)
            {
                int total;
                if (rc1) total = w <= 6 ? 24 + (n * 14) / 5 : Math.Min(42, 38 + (w - 6));
                else total = Math.Min(26, w == 1 ? 18 : 16 + n + 2);
                int g1 = (total * 6) / 10;
                int g2 = total - g1 - bossCount;
                if (g2 < 4) { g1 -= (4 - g2); g2 = 4; }
                float interval = rc1 ? Math.Max(0.24f, 0.30f - n * 0.006f) : Math.Max(0.30f, 0.36f - n * 0.005f);
                string id1 = (n % 2 == 0) ? "infantry" : "archer";
                string id2 = (n % 3 == 2) ? "cavalry" : "shield";
                float mul2 = id2 == "cavalry" ? (rc1 ? 0.92f : 0.90f) : 1.65f;
                float spd2 = id2 == "cavalry" ? speedScale * 1.22f : speedScale;
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = id1, RouteId = "u_road", Count = g1,
                    Interval = interval, Delay = 0f, HealthScale = baseWaveHp, SpeedScale = speedScale
                });
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = id2, RouteId = "u_road", Count = g2,
                    Interval = interval + 0.04f, Delay = 1.60f, HealthScale = baseWaveHp * mul2, SpeedScale = spd2
                });
            }
            else if (w <= 24)
            {
                int total = rc1 ? Math.Min(58, 44 + ((w - 11) * 14) / 13) : Math.Min(38, 28 + ((w - 11) * 10) / 13);
                int elites = rc1 ? Math.Min(4, 2 + (w - 11) / 6) : Math.Min(3, 1 + (w - 11) / 5);
                int rest = total - elites - bossCount;
                int g1 = rest / 2;
                int g2 = Math.Max(4, rest - g1);
                string id1 = (n % 2 == 0) ? "infantry" : "archer";
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = id1, RouteId = "u_road", Count = g1,
                    Interval = rc1 ? 0.25f : 0.30f, Delay = 0f, HealthScale = baseWaveHp, SpeedScale = speedScale
                });
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = "elite", RouteId = "u_road", Count = elites,
                    Interval = 0.52f, Delay = 1.60f, HealthScale = baseWaveHp * eliteMul, SpeedScale = speedScale * 0.94f
                });
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = (n % 2 == 0) ? "cavalry" : "shield", RouteId = "u_road", Count = g2,
                    Interval = rc1 ? 0.26f : 0.32f, Delay = 2.80f,
                    HealthScale = baseWaveHp * ((n % 2 == 0) ? (rc1 ? 0.92f : 0.90f) : 1.65f),
                    SpeedScale = speedScale * ((n % 2 == 0) ? 1.22f : 1.00f)
                });
            }
            else
            {
                int total = rc1 ? Math.Min(65, 60 + (w - 25) / 5) : Math.Min(50, 40 + (w - 25) / 3);
                int elites = rc1 ? Math.Min(6, 4 + (w - 25) / 10) : Math.Min(6, 3 + (w - 25) / 8);
                int rest = total - elites - bossCount;
                int g1 = rest / 2;
                int g3 = Math.Max(6, rest - g1);
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = (n % 2 == 0) ? "infantry" : "archer", RouteId = "u_road", Count = g1,
                    Interval = rc1 ? 0.23f : 0.28f, Delay = 0f, HealthScale = baseWaveHp, SpeedScale = speedScale
                });
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = "elite", RouteId = "u_road", Count = elites,
                    Interval = 0.45f, Delay = 1.60f, HealthScale = baseWaveHp * eliteMul, SpeedScale = speedScale * 0.94f
                });
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = (n % 3 == 2) ? "cavalry" : "shield", RouteId = "u_road", Count = g3,
                    Interval = rc1 ? 0.25f : 0.30f, Delay = 3.00f,
                    HealthScale = baseWaveHp * ((n % 3 == 2) ? (rc1 ? 0.92f : 0.90f) : 1.65f),
                    SpeedScale = speedScale * ((n % 3 == 2) ? 1.22f : 1.00f)
                });
            }

            if (hasBoss)
            {
                int bossIdx = ((w / 6) - 1) % bossesDrill.Length;
                if (bossIdx < 0) bossIdx = 0;
                wave.Groups.Add(new SpawnGroup
                {
                    EnemyId = bossesDrill[bossIdx], RouteId = "u_road", Count = 1,
                    Interval = 1.0f, Delay = 2.40f, HealthScale = baseWaveHp * bossMul, SpeedScale = speedScale * 0.92f
                });
            }

            return wave;
        }

        private void V2ApplyEnemyUnitStats(EnemyUnit enemy, float healthScale, float speedScale)
        {
            if (enemy == null || enemy.Definition == null) return;
            int rev = Endless != null ? Endless.CombatRevision : EndlessDraft.V2CombatRevisionP1;
            float baseHp = rev >= EndlessDraft.V2CombatRevisionRc5 ? 175f : rev >= EndlessDraft.V2CombatRevisionRc4 ? 210f : rev >= EndlessDraft.V2CombatRevisionRc1 ? 132f : rev >= EndlessDraft.V2CombatRevisionP15 ? 110f : 36f;
            // 统一以标准步兵生命为基准（rev1=36, rev2=110, rev3..5=132, rev6=210, rev7..8=175），确保比例稳定无割裂。
            enemy.MaxHealth = baseHp * healthScale;
            enemy.Health = enemy.MaxHealth;
            enemy.MoveSpeed = 53f * speedScale;
            if (enemy.Definition.IsBoss)
                enemy.V2LaneOffset = 0f;
            else
            {
                enemy.V2LaneOffset = EndlessV2Defs.LaneOffsets[v2NextLaneIndex % EndlessV2Defs.LaneOffsets.Length];
                v2NextLaneIndex++;
            }
        }

        public static float V2EnemyArmor(EnemyDefinition def)
        {
            return V2EnemyArmor(def, EndlessDraft.V2CombatRevisionP15);
        }

        public static float V2EnemyArmor(EnemyDefinition def, int combatRevision)
        {
            if (def == null) return 0f;
            if (combatRevision >= EndlessDraft.V2CombatRevisionRc6 && !def.IsBoss && def.Id != "elite" && def.Id != "shield")
                return def.Armor;
            if (combatRevision >= EndlessDraft.V2CombatRevisionRc1)
            {
                if (def.IsBoss) return 0.15f;
                if (def.Id == "elite") return 0.22f;
                if (def.Id == "shield") return 0.22f;
                return 0f;
            }
            if (def.IsBoss) return 0.18f;
            if (def.Id == "elite") return 0.25f;
            if (def.Id == "shield") return 0.22f;
            return 0f;
        }

        public float ComputeV2AttackInterval(int h)
        {
            if (Endless == null || Endless.V2 == null || h < 0 || h >= EndlessRoster.MaxPool) return 1.65f;
            HeroV2Stats hs = Endless.V2.Heroes[h];
            float speedBonus = hs.SpeedPct + Endless.V2.TeamAuraSpeedPct + (IsV2Rc7 && Rc7FinalChoice == 3 ? .08f : 0f);
            // rev>=6 孤军先锋：仅在真实开局前 4 波且在场 1~2 名武将时生效，保持 1→2→3 席战力严格单调递增（无断层），避免单开【破将强】在首波无操作必死。
            if (IsV2Rc4 && CurrentWave >= 1 && CurrentWave <= 4 && Endless.Roster.Count <= 2)
                speedBonus += (Endless.Roster.Count == 1 ? 0.85f : 0.20f);
            return Math.Max(EndlessV2Defs.MinAttackInterval, EndlessV2Defs.BaseInterval[h] / Math.Max(0.25f, 1f + speedBonus));
        }

        public float ComputeV2CooldownMul(int h)
        {
            if (Endless == null || Endless.V2 == null || h < 0 || h >= EndlessRoster.MaxPool) return 1.0f;
            return Math.Max(EndlessV2Defs.MinCooldownMul, 1f - Endless.V2.Heroes[h].CdrPct);
        }

        public float ComputeV2AreaScale(int h)
        {
            if (Endless == null || Endless.V2 == null || h < 0 || h >= EndlessRoster.MaxPool) return 1.0f;
            return Math.Min(EndlessV2Defs.MaxAreaScale, 1f + Endless.V2.Heroes[h].AreaPct);
        }

        public void ComputeV2CritStats(int h, out float effectiveCrit, out float critMult)
        {
            HeroV2Stats hs = (Endless != null && Endless.V2 != null && h >= 0 && h < EndlessRoster.MaxPool) ? Endless.V2.Heroes[h] : new HeroV2Stats();
            float auraCrit = (Endless != null && Endless.V2 != null) ? Endless.V2.TeamAuraCritPct : 0f;
            float rawCrit = EndlessV2Defs.BaseCritRate + hs.CritRatePct + auraCrit;
            effectiveCrit = Math.Min(1.0f, Math.Max(0f, rawCrit));
            float overflow = Math.Max(0f, rawCrit - 1.0f);
            critMult = EndlessV2Defs.BaseCritMultiplier + hs.CritDmgPct + overflow * EndlessV2Defs.CritOverflowToDmgRatio;
        }

        public float ComputeV2Damage(int h, float coef, EnemyUnit target, out int critTier, out bool executed, bool forceCrit = false)
        {
            return ComputeV2DamageCore(h,coef,target,out critTier,out executed,forceCrit,true);
        }

        private float ComputeV2DamageCore(int h, float coef, EnemyUnit target, out int critTier, out bool executed, bool forceCrit, bool primary, string actionKey = null)
        {
            critTier = 0;
            executed = false;
            if (Endless == null || Endless.V2 == null || target == null || h < 0 || h >= EndlessRoster.MaxPool) return 0f;
            EnsureV2CombatRng();
            HeroV2Stats hs = Endless.V2.Heroes[h];
            bool rc5 = Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc5;
            float roleMul = rc5 ? EndlessV2Defs.RolePower(h, Endless.Awaken[h], Endless.CombatRevision,
                primary && !target.Definition.IsBoss && target.Definition.Id != "elite") : 1.0f;
            float rawBase = Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc4 ? 56f : Endless.CombatRevision >= EndlessDraft.V2CombatRevisionP15 ? 52f : 66f;
            float basePower = rawBase * (Endless.Awaken[h] > 0 ? 1.30f : 1.00f) * coef;
            if (IsV2Rc4 && CurrentWave >= 1 && CurrentWave <= 4 && Endless.Roster.Count <= 2)
                basePower *= (Endless.Roster.Count == 1 ? 1.65f : 1.12f);
            float atkMul = 1f + hs.AtkPct + Endless.V2.TeamAuraAtkPct;
            bool isStrong = target.Definition.IsBoss || target.Definition.Id == "elite";
            bool innateBk = Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc1 && EndlessV2Defs.HasInnateBossKiller(h, Endless.Awaken[h]);
            float innateBkMul = (rc5 && isStrong && innateBk) ? (1f + EndlessV2Defs.BossKillerBonusPctRc5) : 1f;
            float bonusPct = isStrong ? hs.BossElitePct + (!rc5 && innateBk ? EndlessV2Defs.BossKillerBonusPct : 0f) : 0f;
            if (hs.HasMythicRouteApex) bonusPct += 0.35f;
            float routeMul = 1f + bonusPct;

            float armor = V2EnemyArmor(target.Definition, Endless.CombatRevision);
            float innatePen = (innateBk && (isStrong || (IsV2Rc6 && target.Definition.Id == "shield"))) ? (rc5 ? EndlessV2Defs.BossKillerArmorPenPctRc5 : EndlessV2Defs.BossKillerArmorPenPct) : 0f;
            float armorPen = Math.Min(1f, Math.Max(0f, hs.ArmorPenPct + innatePen));
            float armorMul = 1f - armor * (1f - armorPen) *
                (IsV2Rc7 && actionKey == "v2.zhao.last_armor" ? .7f : 1f);

            float effCrit, critMult;
            ComputeV2CritStats(h, out effCrit, out critMult);
            bool isCrit = forceCrit || (v2CombatRng.Next(10000) < (int)(effCrit * 10000f));
            float finalCritMul = 1f;
            if (isCrit)
            {
                finalCritMul = critMult;
                critTier = 1;
            }

            float dmg = (basePower * roleMul) * atkMul * routeMul * innateBkMul * armorMul * finalCritMul;
            if (IsV2Rc7)
            {
                dmg *= Rc7DamageMultiplier(target);
                dmg *= Rc7ActiveDamageMultiplier(h, target, actionKey);
                if (target.Definition.Id == "rattan_guard" && (h == 2 || h == 12)) dmg *= 1.65f;
            }
            else if (IsV2Rc6)
            {
                if (target.V2GuardUntil>Time) dmg*=.82f;
                if (target.Definition.Id=="rattan_guard" && (h==2 || h==12)) dmg*=1.65f;
            }
            if (hs.HasMythicExecute)
            {
                if (!target.Definition.IsBoss && (target.Health / Math.Max(1f, target.MaxHealth)) < 0.25f)
                {
                    executed = true;
                    critTier = 2;
                    dmg = Math.Max(dmg, target.Health + 1f);
                }
                else if (target.Definition.IsBoss)
                {
                    dmg *= 1.45f;
                }
            }
            return dmg;
        }

        private int V2ResolveKillGold(EnemyDefinition def)
        {
            int rev = Endless != null ? Endless.CombatRevision : EndlessDraft.V2CombatRevisionP1;
            if (rev < EndlessDraft.V2CombatRevisionRc4) return EndlessV2KillGold(def, rev);
            if (def == null) return 0;
            if (def.IsBoss) return EndlessV2KillGoldForWave(def, CurrentWave, rev);
            if (def.Id == "elite") return 5;
            if (def.Id == "shield" || def.Id == "cavalry")
            {
                v2MedKillCounter++;
                return (v2MedKillCounter % 2 == 0) ? 1 : 0;
            }
            v2WeakKillCounter++;
            return (v2WeakKillCounter % 3 == 0) ? 1 : 0;
        }

        public static int EndlessV2KillGoldForWave(EnemyDefinition def, int displayWave, int combatRevision)
        {
            if (combatRevision >= EndlessDraft.V2CombatRevisionRc4)
            {
                if (def == null) return 0;
                if (def.IsBoss && combatRevision >= EndlessDraft.V2CombatRevisionRc6 && EndlessV2Enemies.IsDeputy(def.Id))
                    return (140 + 5 * Math.Max(1, displayWave)) / 2;
                if (def.IsBoss) return combatRevision >= EndlessDraft.V2CombatRevisionRc5 ? (140 + 5 * Math.Max(1, displayWave)) : (120 + 4 * Math.Max(1, displayWave));
                if (def.Id == "elite") return 5;
                return 0;
            }
            return EndlessV2KillGold(def, combatRevision);
        }

        public static int EndlessV2KillGold(EnemyDefinition def)
        {
            return EndlessV2KillGold(def, EndlessDraft.V2CombatRevisionP1);
        }

        public static int EndlessV2KillGold(EnemyDefinition def, int combatRevision)
        {
            if (def == null) return combatRevision >= EndlessDraft.V2CombatRevisionP15 ? 1 : 2;
            if (combatRevision >= EndlessDraft.V2CombatRevisionRc3)
            {
                if (def.IsBoss) return 70;
                if (def.Id == "elite") return 6;
                return 1;
            }
            if (combatRevision >= EndlessDraft.V2CombatRevisionP15)
            {
                if (def.IsBoss) return 60;
                if (def.Id == "elite") return 6;
                if (def.Id == "shield" || def.Id == "cavalry") return 2;
                return 1;
            }
            if (def.IsBoss) return 100;
            if (def.Id == "elite") return 8;
            if (def.Id == "shield" || def.Id == "cavalry") return 3;
            return 2;
        }

        public bool SetEndlessV2FocusHero(int heroId)
        {
            if (!V2Rules || Endless.V2 == null || State == BattleState.Defeat) return false;
            if (!Endless.V2.SetFocusHero(Endless, heroId)) return false;
            LogEndlessCommand(14, heroId + 1);
            return true;
        }

        public bool ToggleEndlessV2Lock(int slotIndex)
        {
            if (!V2Rules || Endless.V2 == null || State == BattleState.Defeat) return false;
            if (!Endless.V2.ToggleLock(slotIndex)) return false;
            LogEndlessCommand(15, slotIndex);
            return true;
        }

        public bool BuyEndlessV2Offer(int slotIndex)
        {
            if (!V2Rules || Endless.V2 == null || PendingBlock() || State == BattleState.Defeat) return false;
            bool hadDiscount = HasOrderSystem && LastStandDiscountAvailable && !LastStandDiscountUsed && Endless.V2.Rc11LastStandDiscount > 0;
            V2Offer bought;
            if (!Endless.V2.BuyOffer(Endless, slotIndex, out bought)) return false;
            if (hadDiscount) { LastStandDiscountUsed = true; LastStandDiscountAvailable = false; }
            LogEndlessCommand(16, slotIndex);
            if (IsV2Rc7) UpdateRc7Captain();
            if (bought != null)
            {
                HeroUnit unit = EndlessUnit(bought.HeroId);
                Point2 pos = unit != null ? unit.Position : PostPosition(Endless.Roster.IndexOf(bought.HeroId));
                BattleEvent ev = Emit("v2_upgrade_pillar", EndlessRoster.Get(bought.HeroId).Id, pos, pos, (int)bought.Quality, bought.Title);
                ev.QualityTier = (int)bought.Quality;
                ev.FromHeroSeat = Endless.Roster.IndexOf(bought.HeroId);
            }
            return true;
        }

        public bool RefreshEndlessV2Offers()
        {
            if (!V2Rules || Endless.V2 == null || PendingBlock() || State == BattleState.Defeat) return false;
            if (!Endless.V2.RefreshOffers(Endless)) return false;
            LogEndlessCommand(17, 0);
            return true;
        }

        // 独立试招不记录断点；普通守关与回放不会调用该入口。
        public bool PrepareAwakeningPractice(int hero)
        {
            if (!IsV2Rc10 || Time != 0f || Endless.Roster.Count != 1 || Endless.Roster[0] != hero ||
                hero < 0 || hero >= EndlessRoster.MaxPool || Endless.V2.Heroes[hero].BasicCount != 1) return false;
            // 独立试招从第六波开战。敌队进场后再选路，不给前五波战果或奖励。
            CurrentWave = 5;
            readyEndless[hero] = 5.35f;
            for (int frame = 0; frame < 150; frame++) Tick(1f / 30f);
            DrainEvents();
            while (Endless.V2.Heroes[hero].BasicCount < EndlessV2Defs.BasicPickCap)
                Endless.V2.TeachBasic(hero);
            Endless.SetPending(hero);
            return true;
        }

        private void OnV2Awakened(int heroId, int choice)
        {
            if (heroId < 0 || heroId >= EndlessRoster.MaxPool) return;
            HeroUnit unit = EndlessUnit(heroId);
            int seat = Endless.Roster.IndexOf(heroId);
            Point2 pos = unit != null ? unit.Position : PostPosition(Math.Max(0, seat));
            EndlessHeroDef def = EndlessRoster.Get(heroId);
            string ultName = choice == 2 ? def.Ultimates[1] : def.Ultimates[0];
            if (IsV2Rc10) Endless.V2.Heroes[heroId].OpeningUltimate = true;
            BattleEvent ev = Emit("v2_awaken_transform", def.Id, pos, pos, choice, ultName);
            ev.FromHeroSeat = seat;
            ev.QualityTier = (int)EndlessV2Quality.Precious;
            ev.CalloutText = ultName + "！";
        }
    }
}

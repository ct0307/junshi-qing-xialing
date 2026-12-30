using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        private bool rc7InPrimaryCast, rc7ForceTarget;
        private int rc7OrdinaryKills, rc7SingleTargetHits, rc7LastFocusTarget;
        private EnemyUnit rc7FirstKill;
        private readonly HashSet<int> rc7CastHits = new HashSet<int>();
        private readonly int[] rc7UltCounts = new int[EndlessRoster.MaxPool];
        private readonly float[] rc7NextIntervalScale = new float[EndlessRoster.MaxPool];
        private readonly List<int> rc7Volley = new List<int>(3);
        private float rc7PursuitAt, rc7VolleyAt, rc7SunCeBuffUntil;
        private int rc7SunCeBuffCast, rc7HuangTarget, rc7HuangShots, rc7DianTarget, rc7DianHits, rc7XiahouVulnerability, rc7MaShieldCast;
        private float rc7XiahouVulnerableUntil;
        public readonly double[] Rc7OverkillDamage = new double[EndlessRoster.MaxPool];
        public int Rc7SuccessfulRetargets { get; private set; }

        private sealed class Rc7Aftereffect
        {
            public int Hero, Seat, Pulses, Generation;
            public EnemyUnit Target;
            public float Until, Next, Damage, Start, End, TriggerProgress;
            public string Kind;
            public RouteDefinition Route;
            public readonly HashSet<int> Hit = new HashSet<int>();
        }

        private readonly List<Rc7Aftereffect> rc7Aftereffects = new List<Rc7Aftereffect>();
        private readonly List<V2SimaMark> rc7NewMarks = new List<V2SimaMark>();
        private readonly Dictionary<int, float> rc7LastFireTick = new Dictionary<int, float>();
        private readonly HashSet<int> rc7FireEntry = new HashSet<int>();
        private int rc7HuangArrowCast;

        private static bool IsRc7Strong(EnemyUnit e) { return e.Definition.IsBoss || e.Definition.Id == "elite"; }

        private EnemyUnit FindRc7LowestHealth(EnemyUnit excluded)
        {
            EnemyUnit best = null;
            foreach (EnemyUnit e in Enemies)
            {
                if (e == excluded || e.Health <= 0) continue;
                if (best == null || e.Health / e.MaxHealth < best.Health / best.MaxHealth ||
                    (e.Health / e.MaxHealth == best.Health / best.MaxHealth && e.Progress > best.Progress)) best = e;
            }
            return best;
        }

        private void BeginRc7HeroCast(int hero, EnemyUnit target, bool commanded)
        {
            rc7AttackSerial++;
            rc7InPrimaryCast = true;
            rc7ForceTarget = commanded;
            rc7CastHits.Clear();
            rc7OrdinaryKills = 0;
            rc7FirstKill = null;
            rc7SingleTargetHits = 0;
            if (commanded && rc7LastFocusTarget != target.Id)
            {
                rc7LastFocusTarget = target.Id;
                Rc7SuccessfulRetargets++;
            }
            if (hero == 5 && rc7HuangTarget != target.Id) { rc7HuangTarget = target.Id; rc7HuangShots = 0; }
            if (hero == 7 && rc7DianTarget != target.Id) { rc7DianTarget = target.Id; rc7DianHits = 0; }
            if (hero == 11 && rc7SunCeBuffUntil > Time)
            {
                rc7SunCeBuffCast = rc7AttackSerial;
                rc7SunCeBuffUntil = 0;
            }
        }

        private void FinishRc7HeroCast(int hero, int seat, HeroUnit unit, EnemyUnit target, bool naturalUlt)
        {
            HeroV2Stats stats = Endless.V2.Heroes[hero];
            bool echo = stats.HasMythicEchoUlt && stats.AttackCounter % 3 == 0;
            bool finalEcho = naturalUlt && Rc7FinalChoice == 1 && Rc7FinalHero == hero && ++rc7UltCounts[hero] % 2 == 0;
            rc7InPrimaryCast = false;
            rc7ForceTarget = false;
            if (Rc7DeepStudyHero == hero) ApplyRc7DeepStudy(hero, seat, target, naturalUlt);
            if (Rc7CaptainHero == hero)
            {
                if (Rc7Specialized && stats.AttackCounter % 3 == 0) ApplyRc7Specialty(hero, seat, target);
                if (Rc7CaptainHaste && stats.AttackCounter % 4 == 0) ShortenRc7Interval(hero, .8f);
            }
            if (echo || finalEcho)
            {
                EnemyUnit aim = target.Health > 0 ? target : Rc7First(target, false, false, null);
                Rc7Extra(hero, seat, aim, echo && finalEcho ? .55f : .35f, "echo");
            }
            if (Rc7Tactic == 1 && rc7FirstKill != null && Time >= rc7PursuitAt)
            {
                EnemyUnit next = Rc7First(rc7FirstKill, true, false, x => x.Travelled >= rc7FirstKill.Travelled);
                if (next != null)
                {
                    Rc7Extra(hero, seat, next, .60f, "pursuit");
                    rc7PursuitAt = Time + 3f;
                    if (HasOrderSystem) OrderObserveTacticTrigger();
                }
            }
            if (Rc7FinalChoice == 2)
            {
                if (!rc7Volley.Contains(hero) && rc7Volley.Count < 3) rc7Volley.Add(hero);
                if (rc7Volley.Count < 3 || Time < rc7VolleyAt) return;
                var targets = Rc7Targets(target, 3, false, false, null);
                if (targets.Count == 0) return;
                for (int i = 0; i < targets.Count; i++)
                    Rc7Extra(rc7Volley[i], Endless.Roster.IndexOf(rc7Volley[i]), targets[i], .45f, "volley");
                rc7Volley.Clear();
                rc7VolleyAt = Time + 4f;
            }
        }

        private void ShortenRc7Interval(int hero, float multiplier)
        {
            float current = rc7NextIntervalScale[hero] == 0f ? 1f : rc7NextIntervalScale[hero];
            rc7NextIntervalScale[hero] = Math.Min(current, multiplier);
        }

        private float Rc7NextAttackDelay(int hero)
        {
            float scale = rc7NextIntervalScale[hero] == 0f ? 1f : rc7NextIntervalScale[hero];
            rc7NextIntervalScale[hero] = 0f;
            return ComputeV2AttackInterval(hero) * scale;
        }

        private float Rc9FocusDamageMultiplier(EnemyUnit target)
        {
            if (!IsV2Rc9 || target == null || target.Id != Rc7FocusEnemyId) return 1f;
            return IsRc9FocusCounterWindow(target) ? 1.32f : 1.18f;
        }

        private float Rc7ShieldMultiplier(int hero, EnemyUnit target, string action)
        {
            float mul = rc7InPrimaryCast && v2ProcDepth == 0 && Rc7Tactic == 2 ? 1.35f : 1f;
            if (mul > 1f && HasOrderSystem && target != null && target.V2Shield > 0f) OrderObserveTacticTrigger();
            if (hero == 6 && Rc7DeepStudyHero == hero && Endless.Awaken[hero] == 1 &&
                action == "v2.liao.deep_second") mul *= 1.5f;
            if (IsV2Rc9 && target != null && target.Id == Rc7FocusEnemyId) mul *= 1.45f;
            return mul;
        }

        private void Rc7OnShieldImpact(int hero, EnemyUnit target, string action, float before, ref float damage)
        {
            if (before <= 0f || Rc7DeepStudyHero != hero || Endless.Awaken[hero] != 2) return;
            if (hero == 4 && (action == "v2.ma.turn" || action == "v2.ma.ult_b") && rc7MaShieldCast != rc7AttackSerial)
            {
                rc7MaShieldCast = rc7AttackSerial;
                AbsorbRc7Shield(target, Math.Min(target.V2Shield, before * .2f), 1f);
            }
            if (hero == 11 && IsRc7Strong(target) && target.V2Shield <= 0f) rc7SunCeBuffUntil = Time + 2f;
            if (hero == 14 && action == "v2.sx.ult_b" && damage > 0f) damage += Rc7BaseDamage(hero) * .30f;
        }

        private float Rc7ActiveDamageMultiplier(int hero, EnemyUnit target, string action)
        {
            bool controlled = Time < target.SlowUntil && target.SlowFactor < 1f;
            float result = Rc7Tactic == 3 && controlled ? (target.Definition.IsBoss ? 1.06f : 1.12f) : 1f;
            if (result > 1f && HasOrderSystem && rc7InPrimaryCast && v2ProcDepth == 0) OrderObserveTacticTrigger();
            result *= Rc9FocusDamageMultiplier(target);
            if (hero == 8 && target.Id == rc7XiahouVulnerability && Time < rc7XiahouVulnerableUntil) result *= 1.15f;
            if (!rc7InPrimaryCast || v2ProcDepth != 0) return result;
            if (hero == 11 && rc7SunCeBuffCast == rc7AttackSerial)
            {
                rc7SunCeBuffCast = 0;
                result *= 1.35f;
            }
            if (Rc7DeepStudyHero != hero || action == null) return result;
            int route = Endless.Awaken[hero];
            bool main = target == v2MainTarget;
            if (main) rc7SingleTargetHits++;
            if (hero == 5 && route == 1 && action == "v2.huang.arrow" && main && IsRc7Strong(target) && ++rc7HuangShots == 3)
            {
                rc7HuangShots = 0;
                result *= 1.35f;
            }
            if (hero == 7 && route == 2 && main && action == "v2.dian.halberd") rc7DianHits++;
            if (hero == 7 && route == 2 && main && action == "v2.dian.ult_b" && rc7DianHits >= 3) result *= 1.20f;
            if (hero == 10 && route == 2 && action == "v2.guo.ult_b" && IsRc7Strong(target) &&
                v2Frost.ContainsKey(target.Id) && v2Frost[target.Id].Frozen) result *= target.Definition.IsBoss ? 1.15f : 1.3f;
            if (hero == 13 && route == 2 && main && IsRc7Strong(target) && rc7SingleTargetHits == 1 &&
                !Enemies.Exists(x => x != target && x.Health > 0 && Point2.Distance(x.Position, target.Position) <= 95f)) result *= 1.25f;
            return result;
        }

        private float Rc7BaseDamage(int hero)
        {
            var stats = Endless.V2.Heroes[hero];
            float role = EndlessV2Defs.RolePower(hero, Endless.Awaken[hero], Endless.CombatRevision, false);
            return 56f * (Endless.Awaken[hero] > 0 ? 1.3f : 1f) * role * (1f + stats.AtkPct + Endless.V2.TeamAuraAtkPct);
        }

        private bool Rc7Extra(int hero, int seat, EnemyUnit target, float coefficient, string key)
        {
            return Rc7ExtraDamage(hero, seat, target, Rc7BaseDamage(hero) * coefficient, key);
        }

        private bool Rc7ExtraDamage(int hero, int seat, EnemyUnit target, float amount, string key)
        {
            if (target == null || target.Health <= 0 || amount <= 0f) return false;
            float armor = V2EnemyArmor(target.Definition, Endless.CombatRevision);
            float damage = amount * (1f - armor * (1f - Math.Min(1f, Endless.V2.Heroes[hero].ArmorPenPct))) * Rc7DamageMultiplier(target) * Rc9FocusDamageMultiplier(target);
            if (target.Definition.Id == "rattan_guard" && (hero == 2 || hero == 12)) damage *= 1.65f;
            damage = AbsorbRc7Shield(target, damage, IsV2Rc9 && target.Id == Rc7FocusEnemyId ? 1.45f : 1f);
            float actual = Math.Min(target.Health, damage);
            if (actual <= 0f) return false;
            target.Health -= actual;
            Rc7OverkillDamage[hero] += Math.Max(0f, damage - actual);
            RecordRc7Hit(hero, target, actual, false);
            EndlessDamage[hero] += actual;
            EndlessHits[hero]++;
            if (IsRc7Strong(target)) EndlessBossDamage[hero] += actual;
            if (target.Definition.IsBoss) ChiefDamage += actual;
            var owner = EndlessUnit(hero);
            var ev = Emit("hit", owner.Definition.Id, target.Position, target.Position, actual, "命中", target.Id);
            ev.ActualDamage = actual;
            ev.ActionKey = "v2.rc7." + key;
            ev.FromHeroSeat = seat;
            if (target.Health > 0f || Rc7Revive(target) || !endlessKilled.Add(target.Id)) return false;
            EndlessKills[hero]++;
            Kill(target, owner);
            return true;
        }

        private List<EnemyUnit> Rc7Targets(EnemyUnit center, int limit, bool ordinary, bool fresh, Predicate<EnemyUnit> legal)
        {
            var list = new List<EnemyUnit>();
            foreach (EnemyUnit e in Enemies)
                if (e.Health > 0 && (!ordinary || !IsRc7Strong(e)) && (!fresh || !rc7CastHits.Contains(e.Id)) &&
                    (legal == null || legal(e))) list.Add(e);
            list.Sort((a, b) => a.Travelled == b.Travelled ? a.Id.CompareTo(b.Id) : b.Travelled.CompareTo(a.Travelled));
            if (list.Count > limit) list.RemoveRange(limit, list.Count - limit);
            return list;
        }

        private EnemyUnit Rc7First(EnemyUnit center, bool ordinary, bool fresh, Predicate<EnemyUnit> legal)
        {
            var list = Rc7Targets(center, 1, ordinary, fresh, legal);
            return list.Count > 0 ? list[0] : null;
        }

        private void Rc7Sweep(int h, int seat, EnemyUnit center, int count, float damage, string key, bool fresh, Predicate<EnemyUnit> legal)
        {
            foreach (EnemyUnit e in Rc7Targets(center, count, true, fresh, legal)) Rc7Extra(h, seat, e, damage, key);
        }

        private void ApplyRc7Specialty(int h, int seat, EnemyUnit target)
        {
            EmitV2Effect("v2.rc7.specialty", h, seat, EndlessUnit(h).Position, target.Position, 72f, Rc7SpecialtyNames[h]);
            switch (h)
            {
                case 0: Rc7Sweep(h, seat, target, 4, .40f, "dragon_edge", false, x => x.Route == target.Route && x.Travelled <= target.Travelled && x.Travelled >= target.Travelled - 180f); break;
                case 1: Rc7Sweep(h, seat, target, 2, .50f, "dragon_tail", true, null); break;
                case 2:
                    var outside = FindV2NearestTargets(target.Position, float.MaxValue, Enemies.Count, null);
                    int fires = 0;
                    foreach (EnemyUnit e in outside)
                        if (!IsRc7Strong(e) && !v2FireZones.Exists(z => z.End > Time && Point2.Distance(z.At, e.Position) <= z.Radius))
                        {
                            Rc7ScheduleBurn(h, seat, e, .60f, 2, "ember");
                            if (++fires == 2) break;
                        }
                    break;
                case 3:
                    foreach (EnemyUnit e in Rc7Targets(target, 4, false, false, null))
                    {
                        if (IsRc7Strong(e)) EndlessSlow(e, .45f, .85f);
                        else EndlessStun(e, .45f);
                    }
                    break;
                case 4: Rc7Sweep(h, seat, target, 3, .45f, "flank", true, x => x.Route == target.Route && Math.Abs(x.Travelled - target.Travelled) <= 220f); break;
                case 5: Rc7Extra(h, seat, Rc7First(target, true, false, x => x != target), .75f, "pinpoint"); break;
                case 6:
                    EnemyUnit flag = Enemies.Find(x => x.Id == v2ZhangLiaoFlagId && x.Health > 0);
                    Rc7Extra(h, seat, flag ?? Rc7First(target, false, false, null), flag == null ? .90f : .60f, "seize_flag");
                    break;
                case 7: if (Rc7Extra(h, seat, target, .80f, "heavy_cleave")) ShortenRc7Interval(h, .85f); break;
                case 8:
                    foreach (EnemyUnit e in Rc7Targets(target, 3, true, false, null))
                        rc7Aftereffects.Add(new Rc7Aftereffect { Hero = h, Seat = seat, Target = e, Until = Time + 2f,
                            TriggerProgress = e.Progress + .05f, Damage = Rc7BaseDamage(h) * .45f, Kind = "watch" });
                    break;
                case 9:
                    V2SimaMark mark;
                    if (v2SimaMarks.TryGetValue(target.Id, out mark)) mark.Recorded += Rc7BaseDamage(h) * .70f;
                    break;
                case 10: Rc7Sweep(h, seat, target, 3, .40f, "shatter_frost", false, x => v2Frost.ContainsKey(x.Id) && v2Frost[x.Id].Stacks > 0); break;
                case 11: Rc7Sweep(h, seat, target, 3, .45f, "end_shock", false, x => Point2.Distance(x.Position, target.Position) <= 110f); break;
                case 12:
                    foreach (EnemyUnit e in Rc7Targets(target, 2, true, true, x => !Rc7HasLuFire(x)))
                        Rc7ScheduleBurn(h, seat, e, .55f, 2, "seed");
                    break;
                case 13: Rc7Extra(h, seat, Rc7First(target, false, false, null), .75f, "night_attack"); break;
                case 14:
                    EnemyUnit low = Rc7First(target, true, false, x => x.Health / x.MaxHealth <= .5f);
                    if (Rc7Extra(h, seat, low, .70f, "repeat_shot"))
                        Rc7Extra(h, seat, Rc7First(target, true, false, x => x != low), .35f, "repeat_shot");
                    break;
            }
        }

        public static readonly string[] Rc7SpecialtyNames =
        {
            "青龙余威","游龙","引燃","断喝","侧翼骑","穿杨","夺旗","恶来","守关","鹰顾","霜裂","横江","连营","夜袭","连珠"
        };

        private void ApplyRc7DeepStudy(int h, int seat, EnemyUnit target, bool ult)
        {
            bool routeA = Endless.Awaken[h] == 1;
            if (h == 14 && routeA && rc7OrdinaryKills >= 3) ShortenRc7Interval(h, .8f);
            if (!ult) return;
            switch (h)
            {
                case 0:
                    if (routeA) Rc7Sweep(h, seat, target, 3, .25f, "back_blade", false, x => x.Route == target.Route && Math.Abs(x.Travelled - target.Travelled) <= 180f);
                    break;
                case 1:
                    if (routeA) Rc7Sweep(h, seat, target, 2, .35f, "through_spear", true, null);
                    break;
                case 2:
                    if (!routeA)
                    {
                        V2FireZone fire = StrongestRc7FireZone();
                        if (fire != null)
                            Rc7Sweep(h, seat, target, 5, .45f, "fire_burst", false, x => Point2.Distance(x.Position, fire.At) <= fire.Radius);
                    }
                    break;
                case 4:
                    if (routeA) rc7Aftereffects.Add(new Rc7Aftereffect { Hero = h, Seat = seat, Kind = "rider_trail", Until = Time + 1.5f,
                        Start = Math.Max(0, target.Travelled - 180), End = target.Travelled + 55, Route = target.Route, Damage = Rc7BaseDamage(h) * .30f });
                    break;
                case 3:
                    if (!routeA) Rc7Sweep(h, seat, target, 5, .30f, "second_roar", false,
                        x => x.SlowUntil > Time || x.StunUntil > Time);
                    break;
                case 5:
                    if (!routeA) Rc7Sweep(h, seat, target, 2, .35f, "arrow_rain", true, null);
                    break;
                case 6:
                    if (!routeA) Rc7Sweep(h, seat, target, Math.Max(0, 3 - rc7CastHits.Count), .50f, "near_wall", true, x => x.Progress >= .7f);
                    break;
                case 7:
                    if (routeA) Rc7Sweep(h, seat, target, 3, .35f, "last_spin", false, x => Point2.Distance(x.Position, target.Position) <= 180f);
                    break;
                case 11:
                    if (routeA)
                        foreach (EnemyUnit e in Rc7Targets(target, 3, true, true, x => Point2.Distance(x.Position, target.Position) <= 165f))
                            ShiftEnemy(e, e.Travelled < target.Travelled ? 35f : -35f);
                    break;
                case 12:
                    if (!routeA)
                        Rc7Extra(h, seat, Rc7First(target, false, false, x => IsRc7Strong(x) && Rc7HasLuFire(x)), .70f, "ignition");
                    break;
                case 13:
                    if (routeA) Rc7Sweep(h, seat, target, 2, .35f, "extra_jump", true, null);
                    break;
            }
        }

        private V2FireZone StrongestRc7FireZone()
        {
            V2FireZone best = null;
            foreach (V2FireZone z in v2FireZones)
                if (z.HeroId == 2 && z.End > Time && (z.Kind == null || z.Kind == "fire") &&
                    (best == null || z.Radius > best.Radius)) best = z;
            return best;
        }

        private bool Rc7HasLuFire(EnemyUnit e)
        {
            return (v2LuXunFlares.ContainsKey(e.Id) && v2LuXunFlares[e.Id] > Time) ||
                rc7Aftereffects.Exists(x => x.Hero == 12 && x.Kind == "seed" && x.Target == e && x.Until >= Time);
        }

        private void Rc7ScheduleBurn(int hero, int seat, EnemyUnit target, float coefficient, int pulses, string kind)
        {
            rc7Aftereffects.Add(new Rc7Aftereffect { Hero = hero, Seat = seat, Target = target, Until = Time + pulses + .04f,
                Next = Time + 1f, Pulses = pulses, Damage = Rc7BaseDamage(hero) * coefficient / pulses, Kind = kind });
        }

        private void AdvanceRc7Aftereffects()
        {
            for (int i = rc7Aftereffects.Count - 1; i >= 0; i--)
            {
                var effect = rc7Aftereffects[i];
                EnemyUnit target = effect.Target;
                if (Time > effect.Until || (target != null && !Enemies.Contains(target))) { rc7Aftereffects.RemoveAt(i); continue; }
                if (effect.Kind == "rider_trail")
                {
                    foreach (EnemyUnit e in Enemies.ToArray())
                        if (!IsRc7Strong(e) && e.Route == effect.Route && e.Travelled >= effect.Start &&
                            e.Travelled <= effect.End && effect.Hit.Add(e.Id))
                            Rc7ExtraDamage(effect.Hero, effect.Seat, e, effect.Damage, effect.Kind);
                }
                else if (effect.Kind == "watch")
                {
                    if (target.Progress < effect.TriggerProgress) continue;
                    rc7Aftereffects.RemoveAt(i);
                    Rc7ExtraDamage(effect.Hero, effect.Seat, target, effect.Damage, effect.Kind);
                }
                else if (effect.Pulses > 0 && Time >= effect.Next)
                {
                    effect.Pulses--;
                    effect.Next = Time + 1f;
                    Rc7ExtraDamage(effect.Hero, effect.Seat, target, effect.Damage, effect.Kind);
                }
            }
        }

        private void Rc7HeroOnEnemyKilled(EnemyUnit enemy, HeroUnit killer)
        {
            rc7LastFireTick.Remove(enemy.Id);
            rc7FireEntry.Remove(enemy.Id);
            if (enemy.Id == v2ZhangLiaoFlagId && Endless.Roster.Contains(6) && !rc7FlagTransferred)
            {
                var next = FindV2FrontlineTarget(true, false);
                if (next != null) { v2ZhangLiaoFlagId = next.Id; rc7FlagTransferred = true; }
            }
            if (Rc7DeepStudyHero == 12 && Endless.Awaken[12] == 1)
            {
                var fire = rc7Aftereffects.Find(x => x.Kind == "seed" && x.Target == enemy && x.Generation == 0 && x.Until > Time);
                float flareEnd;
                bool flare = fire == null && v2LuXunFlares.TryGetValue(enemy.Id, out flareEnd) && flareEnd > Time && !rc7TransferredFire.Contains(enemy.Id);
                EnemyUnit next = fire == null && !flare ? null : Rc7First(enemy, true, false, x => !Rc7HasLuFire(x));
                if (next != null && flare)
                {
                    v2LuXunFlares[next.Id] = Time + (v2LuXunFlares[enemy.Id] - Time) * .5f;
                    rc7TransferredFire.Add(next.Id);
                    return;
                }
                if (next != null)
                    rc7Aftereffects.Add(new Rc7Aftereffect { Hero = 12, Seat = fire.Seat, Kind = "seed", Target = next,
                        Damage = fire.Damage * .5f, Pulses = 1, Generation = 1, Next = Time + (fire.Until - Time) * .5f,
                        Until = Time + (fire.Until - Time) * .5f + .04f });
            }
        }

        private bool rc7FlagTransferred;
        private readonly HashSet<int> rc7TransferredFire = new HashSet<int>();

        private EnemyUnit Rc7ActualTarget(EnemyUnit target, bool preferStrong)
        {
            if (IsV2Rc7 && rc7ForceTarget && target.Health > 0f) return target;
            return FindV2FrontlineTarget(preferStrong, false) ?? target;
        }

        private EnemyUnit Rc7ChargeCenter(EnemyUnit target, float length)
        {
            EnemyUnit best = target;
            int density = 0;
            foreach (EnemyUnit front in Enemies)
            {
                if (front.Health <= 0 || front.Route != target.Route || front.Travelled < target.Travelled - length * 2f) continue;
                int count = 0;
                foreach (EnemyUnit back in Enemies)
                    if (back.Health > 0 && back.Route == front.Route && back.Travelled <= front.Travelled &&
                        back.Travelled >= front.Travelled - length) count++;
                if (count > density || (count == density && front.Travelled > best.Travelled))
                { density = count; best = front; }
            }
            return best;
        }

        private Point2 Rc7RoutePosition(EnemyUnit reference, float distance)
        {
            var point = new EnemyUnit { Route = reference.Route, RouteLength = reference.RouteLength, Travelled = Math.Max(0f, distance) };
            Place(point);
            return point.Position;
        }
    }
}

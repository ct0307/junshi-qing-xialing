using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        private int rc7CastingEnemy, rc7AttackSerial;
        private float rc7BossReadyAt;
        private readonly float[,] rc7DamageHistory = new float[EndlessRoster.MaxPool, 120];
        private readonly int[,] rc7DamageHistoryStep = new int[EndlessRoster.MaxPool, 120];

        private void PrepareRc7Enemy(EnemyUnit enemy)
        {
            switch (enemy.Definition.Id)
            {
                case "boss_zhang_jiao": enemy.Rc7SkillName = "黄符召援"; break;
                case "boss_zhang_liao": enemy.Rc7SkillName = "逍遥突袭"; break;
                case "boss_yuan_shao": enemy.Rc7SkillName = "四世督军"; break;
                case "boss_xu_chu": enemy.Rc7SkillName = "虎痴铁壁"; break;
                case "boss_lv_bu": enemy.Rc7SkillName = "无双"; break;
                case "boss_cao_cao": enemy.Rc7SkillName = "魏武号令"; break;
                case "boss_meng_huo": enemy.Rc7SkillName = "南蛮再起"; enemy.Rc7LivesRemaining = 2; break;
                case "boss_hua_xiong": enemy.Rc7SkillName = "怒冲"; break;
                case "boss_yan_liang": enemy.Rc7SkillName = "金盾护卫"; break;
                case "boss_wen_chou": enemy.Rc7SkillName = "背水疾进"; break;
                case "boss_gao_shun": enemy.Rc7SkillName = "陷阵营"; break;
                case "boss_dong_zhuo": enemy.Rc7SkillName = "暴敛"; break;
                case "boss_guan_yu": enemy.Rc7SkillName = "青龙冲阵"; break;
                case "boss_sima_yi": enemy.Rc7SkillName = "扰阵"; break;
                default: enemy.Rc7SkillName = enemy.Definition.Name; break;
            }
        }

        private bool Rc7Revive(EnemyUnit enemy)
        {
            if (enemy.Rc7LivesRemaining <= 0) return false;
            enemy.Rc7LivesRemaining--;
            enemy.Health = enemy.MaxHealth * (enemy.Rc7LivesRemaining == 1 ? .23f : .12f);
            if (enemy.Rc7LivesRemaining == 1) Rc7Rush(enemy, 1.4f, 1.5f);
            else Rc7GiveShield(enemy, enemy, .05f, 2f);
            Emit("rc7_stage", null, enemy.Position, enemy.Position, enemy.Rc7LivesRemaining, "孟获再起", enemy.Id);
            return true;
        }

        private void AdvanceRc7Enemy(EnemyUnit e)
        {
            if (e.Rc7ShieldUntil > 0 && Time >= e.Rc7ShieldUntil)
            {
                if (HasOrderSystem) OrderObserveShieldExpired(e, e.Rc7ShieldOwner);
                ClearRc7Shield(e);
            }
            if (e.Rc7LinkOwner != 0 && e.Rc7GuardUntil > Time)
            {
                EnemyUnit source = Enemies.Find(x => x.Id == e.Rc7LinkOwner);
                if (source == null || source.Health <= 0f || (source.Definition.Id == "boss_cao_cao" &&
                    Point2.Distance(source.Position, e.Position) > 210f)) e.Rc7GuardUntil = 0;
            }
            if (!e.Definition.IsBoss) return;
            string id = e.Definition.Id;
            if (id == "boss_lv_bu" && e.Rc7ActiveUntil > 0 && Time >= e.Rc7ActiveUntil)
            {
                e.Rc7ActiveUntil = 0;
                Rc7Recover(e, .7f, 2f);
                e.Rc7VulnerableUntil = Time + 2f;
            }
            if (id == "boss_guan_yu" && e.Rc7ActiveUntil > 0 &&
                (Time >= e.Rc7ActiveUntil || e.Travelled >= e.Rc7RushEnd))
            {
                e.Rc7ActiveUntil = 0;
                Rc7Recover(e, 0f, 1f);
            }
            if (id == "boss_wen_chou" && e.Rc7ActiveUntil > 0 && Time >= e.Rc7ActiveUntil)
            {
                e.Rc7ActiveUntil = 0;
                Rc7Recover(e, .75f, 1f);
            }
            if (id == "boss_gao_shun" && e.Rc7ActiveUntil > Time &&
                e.Rc7Targets != null && Array.FindAll(e.Rc7Targets, x => x.Health <= 0 || !Enemies.Contains(x)).Length >= 2)
                BreakRc7Links(e);

            if (e.WarningUntil > 0f)
            {
                if (Time >= e.WarningUntil) ResolveRc7Skill(e);
                return;
            }
            if (Time < e.NextAbilityAt || id == "boss_meng_huo") return;
            if (e.SpawnWave % 30 == 0 &&
                (rc7CastingEnemy != 0 || Time < rc7BossReadyAt ||
                 (id != "boss_lv_bu" && Enemies.Exists(x => x.Definition.Id == "boss_lv_bu" && Rc7CanUseSkill(x))))) return;
            if (!Rc7CanUseSkill(e)) return;

            e.Rc7Hurt = 0;
            e.Rc7HealStacks = 0;
            e.Rc7ControlHits = 0;
            e.Rc7RageControlled = false;
            e.Rc7Targets = null;
            float warning = 1.2f;
            switch (id)
            {
                case "boss_lv_bu": warning = 1.5f; e.Rc7PhaseBits |= 1; break;
                case "boss_wen_chou":
                    if (e.Health < e.MaxHealth * .3f) e.Rc7PhaseBits |= 3;
                    else e.Rc7PhaseBits |= 1;
                    break;
                case "boss_zhang_liao":
                    e.Rc7Targets = NearestRc7Allies(e, 2, x => x.Definition.Id == "infantry", float.MaxValue);
                    break;
                case "boss_yuan_shao":
                    e.Rc7Targets = NearestRc7Allies(e, 3, x => x.Definition.Id != "elite", float.MaxValue);
                    break;
                case "boss_yan_liang":
                    e.Rc7Targets = NearestRc7Allies(e, 2, x => IsRc7Heavy(x), float.MaxValue);
                    break;
                case "boss_gao_shun":
                    if (DisableGaoShunGuardForDiag) return;
                    e.Rc7Targets = NearestRc7Allies(e, 3, x => x.Definition.Id == "formation_guard", float.MaxValue);
                    if (e.Rc7Targets.Length < 2) return;
                    break;
                case "boss_dong_zhuo": warning = 3f; break;
                case "boss_cao_cao":
                    e.Rc7Targets = NearestRc7Allies(e, 5, x => x.Travelled <= e.Travelled, 210f);
                    break;
                case "boss_sima_yi":
                    e.Rc7TargetHero = Rc7HighestOutput(e.Rc7PreviousHero);
                    if (e.Rc7TargetHero < 0) return;
                    e.Rc7PreviousHero = e.Rc7TargetHero;
                    break;
            }
            e.WarningUntil = Time + warning;
            if (e.SpawnWave % 30 == 0) rc7CastingEnemy = e.Id;
            EmitRc7Threat("rc7_warning", e, warning, e.Rc7Targets);
        }

        private bool Rc7CanUseSkill(EnemyUnit e)
        {
            if (e.Health <= 0f || Time < e.NextAbilityAt) return false;
            switch (e.Definition.Id)
            {
                case "boss_zhang_jiao": case "boss_xu_chu": case "boss_dong_zhuo": return e.Rc7Casts < 2;
                case "boss_zhang_liao": return e.Progress < .88f;
                case "boss_lv_bu": return e.Rc7PhaseBits == 0 && e.Health <= e.MaxHealth * .5f;
                case "boss_hua_xiong": return e.V2RageHits >= 5;
                case "boss_wen_chou": return ((e.Rc7PhaseBits & 1) == 0 && e.Health < e.MaxHealth * .6f) ||
                    ((e.Rc7PhaseBits & 2) == 0 && e.Health < e.MaxHealth * .3f);
                default: return true;
            }
        }

        private EnemyUnit[] NearestRc7Allies(EnemyUnit e, int max, Predicate<EnemyUnit> legal, float range)
        {
            var allies = FindV2NearestTargets(e.Position, range, Enemies.Count, null).FindAll(x => x != e && !x.Definition.IsBoss && legal(x));
            if (allies.Count > max) allies.RemoveRange(max, allies.Count - max);
            return allies.ToArray();
        }

        private static bool IsRc7Heavy(EnemyUnit e)
        {
            return e.Definition.Id == "elite" || e.Definition.Id == "formation_guard" || e.Definition.Id == "shield" ||
                e.Definition.Id == "armored_cavalry" || e.Definition.Id == "rattan_guard";
        }

        private void ResolveRc7Skill(EnemyUnit e)
        {
            EndRc7Windup(e);
            EnemyUnit[] survivors = Array.FindAll(e.Rc7Targets ?? new EnemyUnit[0], x => x.Health > 0 && Enemies.Contains(x));
            switch (e.Definition.Id)
            {
                case "boss_zhang_jiao":
                    bool adept = Enemies.Exists(x => x.Definition.Id == "talisman_adept" && x.Health > 0 && Point2.Distance(x.Position, e.Position) <= 160f);
                    WaveDefinition wave = BuildV2Wave(e.SpawnWave, Endless.CombatRevision);
                    for (int i = 1; i <= 2; i++)
                    {
                        EnemyUnit ally = Spawn(EndlessV2Enemies.Get("infantry"), e.Route, wave.Groups[0].HealthScale, wave.Groups[0].SpeedScale,
                            Math.Max(0f, e.Travelled - 45f * i), e.SpawnWave);
                        ally.Rc7Summoned = true;
                        if (adept) Rc7GiveShield(ally, e, .1f, 0f);
                    }
                    break;
                case "boss_zhang_liao":
                    foreach (EnemyUnit ally in survivors) Rc7Rush(ally, 1.45f, 2f);
                    Rc7Rush(e, 1.45f, 2f);
                    e.Rc7RecoverUntil = Time + 3.5f;
                    e.Rc7RecoverMove = .75f;
                    break;
                case "boss_yuan_shao":
                    foreach (EnemyUnit ally in survivors) { Rc7GiveShield(ally, e, .15f, 3f); Rc7Rush(ally, 1.15f, 3f); }
                    if (survivors.Length == 0) Rc7Recover(e, 0f, 1f);
                    break;
                case "boss_xu_chu": Rc7GiveShield(e, e, .16f, 4f); break;
                case "boss_lv_bu":
                    Rc7Rush(e, 1.4f, 3f);
                    Emit("rc7_stage", null, e.Position, e.Position, 3f, "吕布无双", e.Id);
                    break;
                case "boss_cao_cao":
                    foreach (EnemyUnit ally in survivors)
                        if (Point2.Distance(e.Position, ally.Position) <= 210f) GiveRc7Guard(e, ally, .20f, 4f);
                    e.Rc7ActiveUntil = Time + 4f;
                    e.Rc7Hurt = 0;
                    break;
                case "boss_hua_xiong":
                    e.V2RageHits = 0;
                    Rc7Rush(e, 1.45f, e.Rc7RageControlled ? .8f : 1.6f);
                    break;
                case "boss_yan_liang":
                    Rc7GiveShield(e, e, .12f, 3f);
                    foreach (EnemyUnit ally in survivors) Rc7GiveShield(ally, e, .12f, 3f);
                    break;
                case "boss_wen_chou": Rc7Rush(e, 1.35f, 1.5f); break;
                case "boss_gao_shun":
                    if (survivors.Length < 2) break;
                    foreach (EnemyUnit ally in survivors) GiveRc7Guard(e, ally, .18f, 4f);
                    e.Rc7ActiveUntil = Time + 4f;
                    break;
                case "boss_dong_zhuo":
                    e.Health = Math.Min(e.MaxHealth, e.Health + e.MaxHealth * (.02f * e.Rc7HealStacks));
                    break;
                case "boss_guan_yu":
                    e.Rc7RushEnd = e.Travelled + (e.Rc7ControlHits >= 2 ? 90f : 180f);
                    Rc7Rush(e, 1.5f, 2f);
                    break;
                case "boss_sima_yi":
                    int h = e.Rc7TargetHero;
                    if (h >= 0) readyEndless[h] = Math.Max(Time, readyEndless[h]) + (Endless.Roster.Count == 1 ? .3f : .6f);
                    break;
            }
            EmitRc7Threat("rc7_cast", e, e.Rc7HealStacks, survivors);
        }

        private void EndRc7Windup(EnemyUnit e)
        {
            e.WarningUntil = 0f;
            e.NextAbilityAt = Time + 8f;
            e.Rc7Casts++;
            if (rc7CastingEnemy == e.Id)
            {
                rc7CastingEnemy = 0;
                rc7BossReadyAt = Time + 1.5f;
            }
        }

        private void EmitRc7Threat(string kind, EnemyUnit source, float value, EnemyUnit[] targets)
        {
            var ev = Emit(kind, null, source.Position, source.Position, value, source.Rc7SkillName, source.Id);
            ev.SourceEnemyId = source.Id;
            if (targets != null && targets.Length > 0)
            {
                ev.RelatedEnemyIds = Array.ConvertAll(targets, x => x.Id);
                ev.RelatedPositions = Array.ConvertAll(targets, x => x.Position);
            }
        }

        private void Rc7Rush(EnemyUnit e, float factor, float duration)
        {
            e.Rc7MoveMultiplier = factor;
            e.Rc7ActiveUntil = Time + duration;
        }

        private void Rc7Recover(EnemyUnit e, float factor, float duration)
        {
            e.Rc7RecoverMove = factor;
            e.Rc7RecoverUntil = Time + duration;
        }

        private float Rc7EnemyMove(EnemyUnit e)
        {
            if (e.Definition.Id == "boss_xu_chu" && e.Rc7ShortShield > 0) return .65f;
            if (e.Rc7ActiveUntil > Time) return e.Rc7MoveMultiplier;
            return e.Rc7RecoverUntil > Time ? e.Rc7RecoverMove : 1f;
        }

        private void Rc7GiveShield(EnemyUnit e, EnemyUnit owner, float ratio, float duration)
        {
            if (duration <= 0f) { e.V2Shield = Math.Max(e.V2Shield, e.MaxHealth * ratio); return; }
            ClearRc7Shield(e);
            e.Rc7ShortShield = e.MaxHealth * ratio;
            e.V2Shield += e.Rc7ShortShield;
            e.Rc7ShieldUntil = Time + duration;
            e.Rc7ShieldOwner = owner.Id;
            if (HasOrderSystem) OrderObserveShieldApplied(e, owner);
        }

        private static void ClearRc7Shield(EnemyUnit e)
        {
            e.V2Shield = Math.Max(0f, e.V2Shield - e.Rc7ShortShield);
            e.Rc7ShortShield = 0;
            e.Rc7ShieldOwner = 0;
            e.Rc7ShieldUntil = 0;
        }

        private float AbsorbRc7Shield(EnemyUnit e, float damage, float multiplier)
        {
            if (e.V2Shield <= 0f) return damage;
            int owner = e.Rc7ShieldOwner;
            float absorbed = Math.Min(e.V2Shield, damage * multiplier);
            e.V2Shield -= absorbed;
            e.Rc7ShortShield = Math.Max(0f, e.Rc7ShortShield - absorbed);
            if (e.V2Shield <= 0f)
            {
                ClearRc7Shield(e);
                if (HasOrderSystem) OrderObserveShieldBroken(e, owner);
                EmitRc7Threat("rc7_shield_break", e, absorbed, null);
                if (owner == e.Id && e.Definition.Id == "boss_xu_chu")
                {
                    e.StunUntil = Math.Max(e.StunUntil, Time + 1f);
                    e.Rc7VulnerableUntil = Time + 2f;
                }
                if (owner == e.Id && e.Definition.Id == "boss_yan_liang")
                    foreach (EnemyUnit ally in Enemies)
                        if (ally.Rc7ShieldOwner == owner) ClearRc7Shield(ally);
            }
            return Math.Max(0f, damage - absorbed / multiplier);
        }

        private void GiveRc7Guard(EnemyUnit source, EnemyUnit other, float ratio, float duration)
        {
            other.Rc7LinkOwner = source.Id;
            other.Rc7GuardRatio = ratio;
            other.Rc7GuardUntil = Time + duration;
        }

        private void BreakRc7Links(EnemyUnit e)
        {
            e.Rc7ActiveUntil = 0;
            foreach (EnemyUnit ally in Enemies)
                if (ally.Rc7LinkOwner == e.Id) ally.Rc7GuardUntil = 0;
        }

        private void Rc7EnemyRemoved(EnemyUnit e, bool killed)
        {
            if (e.WarningUntil > 0) EndRc7Windup(e);
            if (e.Definition.IsBoss)
            {
                if (killed && HasOrderSystem) OrderObserveEnemyKilled(e);
                BreakRc7Links(e);
                foreach (EnemyUnit ally in Enemies)
                    if (ally.Rc7ShieldOwner == e.Id && e.Definition.Id == "boss_yan_liang") ClearRc7Shield(ally);
                EmitRc7Threat(killed ? "rc7_boss_kill" : "rc7_boss_leak", e, e.Health, null);
            }
            else if (killed && e.Definition.Id != "elite" && !e.Rc7Summoned)
                foreach (EnemyUnit dong in Enemies)
                    if (dong.Definition.Id == "boss_dong_zhuo" && dong.Health > 0 && dong.WarningUntil > Time &&
                        dong.Rc7HealStacks < 4 && Point2.Distance(dong.Position, e.Position) <= 160f) dong.Rc7HealStacks++;
        }

        private void Rc7ObserveControl(EnemyUnit e, ref float duration)
        {
            if (e.Rc7GuardUntil > Time && e.Rc7GuardRatio == .18f) duration *= .65f;
            if (e.Definition.Id == "boss_lv_bu" && e.Rc7ActiveUntil > Time) duration *= .5f;
            if (e.WarningUntil <= Time) return;
            if (e.Definition.Id == "boss_guan_yu") e.Rc7ControlHits++;
            if (e.Definition.Id == "boss_hua_xiong") e.Rc7RageControlled = true;
        }

        private float Rc7DamageMultiplier(EnemyUnit e)
        {
            float result = e.Rc7GuardUntil > Time ? 1f - e.Rc7GuardRatio : e.V2GuardUntil > Time ? .82f : 1f;
            if (e.Rc7VulnerableUntil > Time) result *= 1.2f;
            return result;
        }

        private void RecordRc7Hit(int hero, EnemyUnit e, float damage, bool active)
        {
            if (damage > 0)
            {
                if (HasOrderSystem && hero >= 0 && hero < HeroHitCountsSinceW26.Length && CurrentWave >= 27)
                    HeroHitCountsSinceW26[hero]++;
                int frame = (int)(Time * 30f), index = frame % 120;
                if (rc7DamageHistoryStep[hero, index] != frame)
                {
                    rc7DamageHistoryStep[hero, index] = frame;
                    rc7DamageHistory[hero, index] = 0;
                }
                rc7DamageHistory[hero, index] += damage;
            }
            bool fresh = active && e.Rc7LastAttackSerial != rc7AttackSerial;
            if (fresh) e.Rc7LastAttackSerial = rc7AttackSerial;
            string id = e.Definition.Id;
            if (fresh && id == "boss_hua_xiong" && e.WarningUntil <= Time && Time >= e.NextAbilityAt &&
                Time >= e.Rc7RageReadyAt)
            {
                e.V2RageHits++;
                e.Rc7RageReadyAt = Time + .4f;
            }
            if (id == "boss_cao_cao" && e.Rc7ActiveUntil > Time)
            {
                e.Rc7Hurt += damage;
                if (e.Rc7Hurt >= e.MaxHealth * .10f) { BreakRc7Links(e); EmitRc7Threat("rc7_interrupt", e, damage, null); }
            }
            if (e.WarningUntil <= Time) return;
            if (id == "boss_dong_zhuo") e.Rc7Hurt += damage;
            if (id == "boss_sima_yi" && fresh) e.Rc7Hurt += (IsV2Rc9 && e.Id == Rc7FocusEnemyId) ? 1.5f : 1f;
            if ((id == "boss_dong_zhuo" && e.Rc7Hurt >= e.MaxHealth * .08f) || (id == "boss_sima_yi" && e.Rc7Hurt >= 3f))
            {
                EndRc7Windup(e);
                EmitRc7Threat("rc7_interrupt", e, damage, null);
            }
        }

        private int Rc7HighestOutput(int previous)
        {
            int best = -1, now = (int)(Time * 30f);
            float score = -1f;
            foreach (int h in Endless.Roster)
            {
                if (h == previous && Endless.Roster.Count > 1) continue;
                float sum = 0f;
                for (int i = 0; i < 120; i++)
                    if (now - rc7DamageHistoryStep[h, i] < 120) sum += rc7DamageHistory[h, i];
                if (sum > score) { score = sum; best = h; }
            }
            return best;
        }

        public void GetRc7Threats(List<EnemyUnit> output)
        {
            output.Clear();
            if (!IsV2Rc7) return;
            EnemyUnit support = null;
            foreach (EnemyUnit e in Enemies)
            {
                if (e.Health <= 0f) continue;
                if (e.Definition.IsBoss) output.Add(e);
                else if (EndlessV2Enemies.IsSupport(e.Definition.Id) && (support == null || e.NextAbilityAt < support.NextAbilityAt)) support = e;
            }
            output.Sort((a, b) => a.Id.CompareTo(b.Id));
            if (output.Count > 2) output.RemoveRange(2, output.Count - 2);
            if (output.Count < 2 && support != null) output.Add(support);
        }

        public float GetRc7ThreatCountdown(EnemyUnit e)
        {
            return Math.Max(0f, (e.WarningUntil > Time ? e.WarningUntil :
                e.Rc7ActiveUntil > Time ? e.Rc7ActiveUntil : e.NextAbilityAt) - Time);
        }

        private EnemyUnit FindRc7CommandTarget(int hero)
        {
            EnemyUnit urgent = null, focus = null, danger = null;
            int focusId = Rc7FocusEnemyId;
            foreach (EnemyUnit e in Enemies)
            {
                if (e.Health <= 0) continue;
                if (e.Progress >= .86f && (urgent == null || e.Progress > urgent.Progress)) urgent = e;
                if (e.Id == focusId) focus = e;
                if (e.WarningUntil > Time && (e.Definition.Id == "boss_dong_zhuo" || e.Definition.Id == "boss_sima_yi" ||
                    e.Definition.Id == "boss_guan_yu" || e.Definition.Id == "boss_hua_xiong") &&
                    (danger == null || e.WarningUntil < danger.WarningUntil)) danger = e;
            }
            if (urgent != null || focus != null || danger == null) return urgent ?? focus;
            int chosen = -1;
            bool chosenStrong = false;
            foreach (int other in Endless.Roster)
            {
                bool strong = EndlessV2Defs.HasInnateBossKiller(other, Endless.Awaken[other]);
                if (chosen < 0 || (strong && !chosenStrong) || (strong == chosenStrong && readyEndless[other] < readyEndless[chosen]))
                {
                    chosen = other;
                    chosenStrong = strong;
                }
            }
            return chosen == hero ? danger : null;
        }
    }
}

using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 第一批新增 19 名武将的 5 个通用战场原语与技能结算，严格 C# 5 与无引擎依赖。
    public sealed partial class BattleSession
    {
        private sealed class PoisonArea
        {
            public int Id;
            public Point2 Position;
            public float Radius, Until, BaseDps, PercentDps;
            public HeroUnit Owner;
            public bool Spreads, AntiHeal;
            public FireSpreadBudget Budget;
        }

        private sealed class BarricadeZone
        {
            public int Id;
            public Point2 Position;
            public RouteDefinition Route;
            public float Travelled, HalfSpan, Until, SlowFactor, Dps, ArmorBreakRatio, CounterDamage;
            public HeroUnit Owner;
            public bool HardBlock, StripHaste, Vulnerable, CounterTriggered;
        }

        private readonly List<PoisonArea> poisonAreas = new List<PoisonArea>();
        private readonly List<BarricadeZone> barricadeZones = new List<BarricadeZone>();
        private bool inGanNingWhirl;
        private bool inFaZhengTransfer;
        private bool inExpandedAllySkillHook;

        private static bool IsExpandedHeroSkill(string skill)
        {
            return HeroGrowthExpanded.IsExpandedSkill(skill);
        }

        private static float ExpandedPrimarySkillDamageMultiplier(string skill)
        {
            switch (skill)
            {
                case "benevolence": return 0.50f;
                case "frenzy": return 0.85f;
                case "vendetta": return 0.55f;
                case "berserk_axe": return 0.90f;
                case "armor_break": return 1.15f;
                case "discipline": return 0.65f;
                case "adapt_net": return 1.00f;
                case "wrath_cleave": return 0.90f;
                case "balance_aura": return 0.55f;
                case "conqueror": return 1.15f;
                case "raid_reset": return 1.05f;
                case "bulwark": return 0.85f;
                case "bastion": return 0.60f;
                case "phalanx": return 0.80f;
                case "cooldown_tactic": return 0.50f;
                case "poison_mist": return 0.60f;
                case "anti_armor": return 1.25f;
                case "shockwave": return 1.05f;
                case "white_horse": return 0.85f;
                default: return 1f;
            }
        }

        private void AdvanceExpandedEffects(float delta)
        {
            if (Heroes.Count == 0 && poisonAreas.Count == 0 && barricadeZones.Count == 0) return;

            // 1. 魏延狂骨脱战衰减（脱战 5 秒衰减 1 层）
            for (int i = 0; i < Heroes.Count; i++)
            {
                HeroUnit h = Heroes[i];
                if (h.FrenzyStacks > 0 && Time - h.LastCombatAt >= 5f)
                {
                    h.FrenzyStacks--;
                    h.LastCombatAt = Time;
                }
            }

            // 2. 结算持续毒瘴区（贾诩）
            for (int i = poisonAreas.Count - 1; i >= 0; i--)
            {
                PoisonArea area = poisonAreas[i];
                if (Time >= area.Until) { poisonAreas.RemoveAt(i); continue; }
                foreach (EnemyUnit enemy in Enemies.ToArray())
                {
                    if (enemy.Health <= 0 || Point2.Distance(enemy.Position, area.Position) > area.Radius) continue;
                    ApplyPoisonStatus(area.Owner, enemy, area.BaseDps, area.PercentDps, 1.2f, area.Spreads, area.AntiHeal, area.Budget, 0);
                    enemy.PoisonArmorBreakUntil = Math.Max(enemy.PoisonArmorBreakUntil, Time + 1.2f);
                }
            }

            // 3. 结算敌人身上的持续毒伤（含残毒传染）
            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0 || Time >= enemy.PoisonUntil) continue;
                float pctDps = enemy.MaxHealth * enemy.PoisonPercentDps;
                if (enemy.Definition.IsBoss) pctDps = Math.Min(pctDps, 22f);
                float tick = (enemy.PoisonDamage + pctDps) * delta;
                if (tick > 0f) Damage(enemy.PoisonOwner, enemy, tick, false);
            }

            // 4. 结算阻停/严阵路线区（高顺陷阵盾墙、于禁严阵防线）
            for (int i = barricadeZones.Count - 1; i >= 0; i--)
            {
                BarricadeZone zone = barricadeZones[i];
                if (Time >= zone.Until)
                {
                    if (!zone.CounterTriggered && zone.CounterDamage > 0f && zone.Owner != null)
                    {
                        zone.CounterTriggered = true;
                        TriggerPhalanxCounter(zone);
                    }
                    barricadeZones.RemoveAt(i);
                    continue;
                }
                foreach (EnemyUnit enemy in Enemies.ToArray())
                {
                    if (enemy.Health <= 0) continue;
                    bool inside = zone.Route != null
                        ? (enemy.Route == zone.Route && Math.Abs(enemy.Travelled - zone.Travelled) <= zone.HalfSpan)
                        : Point2.Distance(enemy.Position, zone.Position) <= zone.HalfSpan;
                    if (!inside) continue;

                    if (zone.HardBlock)
                    {
                        if (!enemy.Definition.IsBoss)
                            enemy.BarricadeBlockedUntil = Math.Max(enemy.BarricadeBlockedUntil, Time + 0.14f);
                        else
                            ApplyZoneSlow(enemy, 0.45f, 0.25f);
                    }
                    else if (zone.SlowFactor < 1f)
                    {
                        ApplyZoneSlow(enemy, zone.SlowFactor, 0.25f);
                    }
                    if (zone.StripHaste && !enemy.Definition.IsBoss && enemy.HasteUntil > Time)
                        enemy.HasteUntil = Time;
                    if (zone.ArmorBreakRatio > 0f)
                        ApplyArmorBreak(enemy, zone.ArmorBreakRatio, 0.35f);
                    if (zone.Vulnerable)
                        enemy.DisciplineVulnUntil = Math.Max(enemy.DisciplineVulnUntil, Time + 0.25f);
                    if (zone.Dps > 0f)
                        Damage(zone.Owner, enemy, zone.Dps * delta, false);
                }
            }
        }

        private void ApplyZoneSlow(EnemyUnit enemy, float factor, float duration)
        {
            enemy.SlowFactor = Time < enemy.SlowUntil ? Math.Min(enemy.SlowFactor, factor) : factor;
            enemy.SlowUntil = Math.Max(enemy.SlowUntil, Time + duration);
        }

        private void ApplyArmorBreak(EnemyUnit enemy, float ratio, float duration)
        {
            if (enemy == null || enemy.Health <= 0 || ratio <= 0f) return;
            if (Time >= enemy.ArmorBreakUntil || ratio >= enemy.ArmorBreakRatio)
            {
                enemy.ArmorBreakRatio = ratio;
                enemy.ArmorBreakUntil = Math.Max(enemy.ArmorBreakUntil, Time + duration);
            }
        }

        private void ApplyPoisonStatus(HeroUnit owner, EnemyUnit enemy, float baseDps, float percentDps,
            float duration, bool spreads, bool antiHeal, FireSpreadBudget budget, int generation)
        {
            if (enemy == null || enemy.Health <= 0) return;
            enemy.PoisonOwner = owner;
            enemy.PoisonDamage = Time < enemy.PoisonUntil ? Math.Max(enemy.PoisonDamage, baseDps) : baseDps;
            enemy.PoisonPercentDps = Time < enemy.PoisonUntil ? Math.Max(enemy.PoisonPercentDps, percentDps) : percentDps;
            enemy.PoisonUntil = Math.Max(enemy.PoisonUntil, Time + duration);
            if (antiHeal) enemy.PoisonAntiHeal = true;
            if (spreads && budget != null && enemy.PoisonBudget == null)
            {
                budget.Visited.Add(enemy.Id);
                enemy.PoisonBudget = budget;
                enemy.PoisonGeneration = generation;
            }
        }

        private void TriggerPhalanxCounter(BarricadeZone zone)
        {
            float radius = zone.HalfSpan + 75f;
            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0) continue;
                bool hit = zone.Route != null
                    ? (enemy.Route == zone.Route && Math.Abs(enemy.Travelled - zone.Travelled) <= radius)
                    : Point2.Distance(enemy.Position, zone.Position) <= radius;
                if (!hit) continue;
                if (!enemy.Definition.IsBoss)
                {
                    enemy.Travelled = Math.Max(0f, enemy.Travelled - 75f);
                    Place(enemy);
                }
                Shot(zone.Owner, enemy, zone.CounterDamage, false);
            }
            Emit("shockwave", zone.Owner.Definition.Id, zone.Position, zone.Position, radius, "陷阵反冲");
        }

        private float GetHeroAttackSpeedScale(HeroUnit hero)
        {
            if (hero == null) return 1f;
            float bonus = 0f;
            if (hero.Definition.Skill == "berserk_axe")
            {
                int nearby = Targets(hero, GetHeroEffectiveRange(hero)).Count;
                bonus += Math.Min(0.48f, nearby * 0.06f);
            }
            if (hero.Definition.Skill == "frenzy" && hero.Level >= 2 && hero.FrenzyStacks > 0)
                bonus += hero.FrenzyStacks * 0.03f;
            if (Time < hero.HasteBuffUntil)
                bonus += 0.15f;
            return (1f + bonus) * modifiers.GetAttackSpeedMultiplier(hero, Time);
        }

        private float GetHeroCooldownScale(HeroUnit hero)
        {
            if (hero == null) return 1f;
            float bonus = 0f;
            for (int i = 0; i < Heroes.Count; i++)
            {
                HeroUnit other = Heroes[i];
                if (other == hero || other.Definition.Skill != "balance_aura") continue;
                if (Point2.Distance(other.Position, hero.Position) <= other.Definition.Range)
                {
                    HeroGrowthProfile g = HeroGrowth.Resolve(other.Definition, other.Level);
                    bonus = Math.Max(bonus, g.CooldownSpeedBonus);
                }
            }
            if (Time < hero.CooldownBuffUntil && hero.CooldownBuffBonus > 0f)
                bonus += hero.CooldownBuffBonus;
            return Math.Min(1.65f, 1f + bonus);
        }

        private float GetExpandedPowerMultiplier(HeroUnit hero)
        {
            if (hero == null) return 1f;
            float mult = 1f;
            if (Time < hero.BenevolenceUntil) mult *= 1.15f;
            for (int i = 0; i < Heroes.Count; i++)
            {
                HeroUnit other = Heroes[i];
                if (other == hero || other.Definition.Skill != "balance_aura" || other.Level < 2) continue;
                if (Point2.Distance(other.Position, hero.Position) <= other.Definition.Range)
                {
                    mult *= 1.12f;
                    break;
                }
            }
            if (hero.Definition.Skill == "frenzy" && hero.FrenzyStacks > 0)
                mult *= (1f + hero.FrenzyStacks * 0.05f);
            if (hero.Definition.Skill == "bulwark")
            {
                int nearby = Targets(hero, hero.Definition.Range).Count;
                mult *= (1f + Math.Min(0.40f, nearby * 0.04f));
                if (hero.Level >= 2 && CastleHealth < 20) mult *= 1.25f;
            }
            return mult;
        }

        private float GetExpandedBasicMultiplier(HeroUnit hero)
        {
            if (hero != null && hero.Definition.Skill == "raid_reset" && Time < hero.RaidBuffUntil)
                return 1.30f;
            return 1f;
        }

        private float GetExpandedRangeMultiplier(HeroUnit hero)
        {
            if (hero == null) return 1f;
            float scale = 1f;
            for (int i = 0; i < Heroes.Count; i++)
            {
                HeroUnit other = Heroes[i];
                if (other.Definition.Skill != "bastion") continue;
                if (other == hero || GetBastionLinks(other).Contains(hero))
                {
                    scale = Math.Max(scale, 1.12f);
                    break;
                }
            }
            return scale * modifiers.GetRangeMultiplier(hero);
        }

        public float GetHeroEffectiveRange(HeroUnit hero)
        {
            return GetMaximumRange(hero.Definition, hero.Level) * GetExpandedRangeMultiplier(hero);
        }

        public float GetHeroEffectiveRange(HeroDefinition hero, int level)
        {
            if (hero == null) return 0f;
            return GetMaximumRange(hero, level) * modifiers.GetRangeMultiplier(new HeroUnit { Definition = hero, Level = level });
        }

        private List<HeroUnit> GetBastionLinks(HeroUnit luKang)
        {
            HeroGrowthProfile g = HeroGrowth.Resolve(luKang.Definition, luKang.Level);
            int limit = Math.Max(1, g.ExtraTargets);
            List<HeroUnit> allies = Heroes.FindAll(x => x != luKang);
            allies.Sort(delegate(HeroUnit a, HeroUnit b)
            {
                return Point2.Distance(luKang.Position, a.Position).CompareTo(Point2.Distance(luKang.Position, b.Position));
            });
            if (allies.Count > limit) allies.RemoveRange(limit, allies.Count - limit);
            return allies;
        }

        private float GetEnemyHealerScale(EnemyUnit enemy)
        {
            if (enemy != null && enemy.PoisonAntiHeal && Time < enemy.PoisonUntil) return 0.30f;
            return 1f;
        }

        private void ApplyExpandedBasicSideEffects(HeroUnit hero, EnemyUnit target)
        {
            if (hero == null || target == null) return;
            // 典韦 3 阶狂战：射界敌军 >=4 时普攻附带小范围横扫溅射
            if (hero.Definition.Skill == "berserk_axe" && hero.Level >= 3)
            {
                List<EnemyUnit> nearby = Targets(hero, GetHeroEffectiveRange(hero));
                if (nearby.Count >= 4)
                {
                    float splashDmg = Power(hero) * BasicScale(hero.Definition) * 0.55f;
                    int extra = 0;
                    foreach (EnemyUnit other in nearby)
                    {
                        if (other.Id == target.Id || other.Health <= 0) continue;
                        if (Point2.Distance(other.Position, target.Position) <= 85f)
                        {
                            Damage(hero, other, splashDmg, false);
                            if (++extra >= 3) break;
                        }
                    }
                }
            }
            // 陈宫妙算：受增益友军普攻附带谋略追伤（2阶可溅射附近1敌）
            if (Time < hero.CooldownBuffUntil && hero.TacticBonusDamage > 0f && target.Health > 0)
            {
                float bonus = hero.TacticBonusDamage;
                Damage(hero, target, bonus, false);
                HeroUnit chenGong = Heroes.Find(x => x.Definition.Skill == "cooldown_tactic" && x.Level >= 2);
                if (chenGong != null)
                {
                    EnemyUnit extra = Enemies.Find(x => x.Id != target.Id && x.Health > 0 && Point2.Distance(x.Position, target.Position) <= 100f);
                    if (extra != null) Damage(chenGong, extra, bonus * 0.7f, false);
                }
            }
        }

        private void OnExpandedKill(HeroUnit killer, EnemyUnit enemy)
        {
            if (enemy == null) return;

            // 1. 魏延狂骨叠层
            if (killer != null && killer.Definition.Skill == "frenzy")
            {
                HeroGrowthProfile g = HeroGrowth.Resolve(killer.Definition, killer.Level);
                killer.FrenzyStacks = Math.Min(g.MaxFrenzyStacks, killer.FrenzyStacks + 1);
                killer.LastCombatAt = Time;
            }

            // 2. 甘宁百骑击退返还冷却 + 2阶普攻增伤 + 3阶每3杀触发锦帆旋风
            if (killer != null && killer.Definition.Skill == "raid_reset")
            {
                HeroGrowthProfile g = HeroGrowth.Resolve(killer.Definition, killer.Level);
                float remain = Math.Max(0f, killer.NextAttackAt - Time);
                if (remain > 0f) killer.NextAttackAt = Time + remain * (1f - g.CooldownSpeedBonus);
                if (killer.Level >= 2) killer.RaidBuffUntil = Time + 3f;
                if (g.FullCircle && !inGanNingWhirl)
                {
                    killer.RaidKillCounter++;
                    if (killer.RaidKillCounter >= 3)
                    {
                        killer.RaidKillCounter = 0;
                        inGanNingWhirl = true;
                        try
                        {
                            float whirlDmg = Power(killer) * SkillScale(killer.Definition) * 0.85f;
                            foreach (EnemyUnit other in Targets(killer, GetHeroEffectiveRange(killer)))
                                Shot(killer, other, whirlDmg, false);
                            Emit("shockwave", killer.Definition.Id, killer.Position, killer.Position, GetHeroEffectiveRange(killer), "锦帆旋风");
                        }
                        finally { inGanNingWhirl = false; }
                    }
                }
            }

            // 3. 法正 3 阶：必报目标倒下时印记转移至最近强敌并引爆范围真伤
            if (Time < enemy.VendettaUntil && enemy.VendettaOwner != null && !enemy.VendettaTransferred && !inFaZhengTransfer)
            {
                HeroUnit faZheng = enemy.VendettaOwner;
                HeroGrowthProfile g = HeroGrowth.Resolve(faZheng.Definition, faZheng.Level);
                if (g.TransferVendetta)
                {
                    enemy.VendettaTransferred = true;
                    inFaZhengTransfer = true;
                    try
                    {
                        float blast = Power(faZheng) * 1.15f;
                        foreach (EnemyUnit other in Enemies.ToArray())
                        {
                            if (other.Health <= 0 || Point2.Distance(other.Position, enemy.Position) > 125f) continue;
                            ShotWithIgnoreArmor(faZheng, other, blast, 1f, false);
                        }
                        Emit("vendetta", faZheng.Definition.Id, enemy.Position, enemy.Position, 125f, "必报转移");
                        EnemyUnit next = FindHighestThreatEnemy(enemy.Position, 260f, enemy.Id);
                        if (next != null)
                        {
                            next.VendettaUntil = Math.Max(next.VendettaUntil, Time + 4.5f);
                            next.VendettaOwner = faZheng;
                            next.VendettaTransferred = true;
                            Emit("vendetta", faZheng.Definition.Id, enemy.Position, next.Position, 4.5f, "睚眦转移", next.Id);
                        }
                    }
                    finally { inFaZhengTransfer = false; }
                }
            }

            // 4. 贾诩 2/3 阶：毒杀传染残毒
            if (Time < enemy.PoisonUntil && enemy.PoisonOwner != null && enemy.PoisonBudget != null)
            {
                FireSpreadBudget budget = enemy.PoisonBudget;
                if (enemy.PoisonGeneration < budget.Generations && budget.Visited.Count < budget.Maximum)
                {
                    int spreadCount = 0;
                    foreach (EnemyUnit other in Enemies.ToArray())
                    {
                        if (other.Health <= 0 || budget.Visited.Count >= budget.Maximum || spreadCount >= 3) break;
                        if (Point2.Distance(other.Position, enemy.Position) > 155f) continue;
                        if (!budget.Visited.Add(other.Id)) continue;
                        ApplyPoisonStatus(enemy.PoisonOwner, other, enemy.PoisonDamage * 0.85f,
                            enemy.PoisonPercentDps, 2.5f, true, enemy.PoisonAntiHeal, budget, enemy.PoisonGeneration + 1);
                        other.PoisonArmorBreakUntil = Math.Max(other.PoisonArmorBreakUntil, Time + 2.5f);
                        Emit("poison_spread", enemy.PoisonOwner.Definition.Id, enemy.Position, other.Position, 2.5f, "乱武传毒", other.Id);
                        spreadCount++;
                    }
                }
            }
        }

        private void OnExpandedAllySkillCast(HeroUnit caster, EnemyUnit target)
        {
            if (caster == null || target == null || inExpandedAllySkillHook) return;
            inExpandedAllySkillHook = true;
            try
            {
                for (int i = 0; i < Heroes.Count; i++)
                {
                    HeroUnit h = Heroes[i];
                    if (h == caster) continue;
                    // 陆抗 3 阶：防线友军放技能时联动 3 目标压制箭雨（2.5s 间隔）
                    if (h.Definition.Skill == "bastion" && h.Level >= 3 && Time >= h.BastionAssistReadyAt)
                    {
                        if (GetBastionLinks(h).Contains(caster))
                        {
                            h.BastionAssistReadyAt = Time + 2.5f;
                            List<EnemyUnit> near = Enemies.FindAll(x => x.Health > 0 && Point2.Distance(x.Position, target.Position) <= 160f);
                            float rainDmg = Power(h) * 0.95f;
                            int shots = 0;
                            foreach (EnemyUnit e in near)
                            {
                                bool debuffed = Time < e.BurnUntil || Time < e.SlowUntil || Time < e.PoisonUntil;
                                Shot(h, e, rainDmg * (debuffed ? 1.25f : 1f), false);
                                if (++shots >= 3) break;
                            }
                            if (shots > 0) Emit("aura", h.Definition.Id, h.Position, target.Position, 0.4f, "乐乡箭雨", target.Id);
                        }
                    }
                    // 陈宫 3 阶：受妙算友军放技能时追加无视护甲奇谋雷击（2s 间隔）
                    if (h.Definition.Skill == "cooldown_tactic" && h.Level >= 3 &&
                        Time < caster.CooldownBuffUntil && Time >= caster.TacticStrikeReadyAt)
                    {
                        EnemyUnit strikeTarget = target.Health > 0 ? target : FirstAlive(Targets(h, GetHeroEffectiveRange(h)), null);
                        if (strikeTarget != null)
                        {
                            caster.TacticStrikeReadyAt = Time + 2.0f;
                            float boltDmg = Power(h) * 1.45f;
                            ShotWithIgnoreArmor(h, strikeTarget, boltDmg, 1f, false);
                            Emit("aura", h.Definition.Id, h.Position, strikeTarget.Position, boltDmg, "奇谋雷击", strikeTarget.Id);
                        }
                    }
                }
            }
            finally { inExpandedAllySkillHook = false; }
        }

        private void ApplyExpandedWaveBenefits()
        {
            for (int i = 0; i < Heroes.Count; i++)
            {
                HeroUnit h = Heroes[i];
                if (h.Definition.Skill == "benevolence" && h.BenefitUsed < 6 && CastleHealth < EffectiveCastleMaxHealth)
                {
                    h.BenefitUsed++;
                    CastleHealth = Math.Min(EffectiveCastleMaxHealth, CastleHealth + 1);
                    Emit("aura", h.Definition.Id, h.Position, h.Position, 1f, "仁德稳固城防 +1");
                }
            }
        }

        private void ShotWithIgnoreArmor(HeroUnit hero, EnemyUnit enemy, float amount, float ignoreArmor, bool triggerAssist)
        {
            Shot(hero, enemy, amount, triggerAssist, ignoreArmor);
        }

        private EnemyUnit FindHighestThreatEnemy(Point2 origin, float maxRange, int excludeId)
        {
            EnemyUnit best = null;
            float bestScore = -1f;
            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyUnit e = Enemies[i];
                if (e.Health <= 0 || e.Id == excludeId) continue;
                if (Point2.Distance(origin, e.Position) > maxRange) continue;
                float score = e.Progress * 100f + (e.Definition.IsBoss ? 1000f : e.Definition.Skill == "armored" || e.Definition.Skill == "healer" ? 250f : 0f);
                if (score > bestScore) { bestScore = score; best = e; }
            }
            return best;
        }

        private bool TryCastExpandedSkill(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, float range)
        {
            string skill = hero.Definition.Skill;
            switch (skill)
            {
                case "benevolence":
                    CastBenevolence(hero, growth, target, damage);
                    return true;
                case "frenzy":
                    CastFrenzy(hero, growth, targets, target, damage, range);
                    return true;
                case "vendetta":
                    CastVendetta(hero, growth, target, damage, range);
                    return true;
                case "berserk_axe":
                    CastBerserkAxe(hero, growth, targets, target, damage, range);
                    return true;
                case "armor_break":
                    CastArmorBreak(hero, growth, targets, target, damage, range);
                    return true;
                case "discipline":
                    CastDiscipline(hero, growth, target, damage);
                    return true;
                case "adapt_net":
                    CastAdaptNet(hero, growth, targets, target, damage, range);
                    return true;
                case "wrath_cleave":
                    CastWrathCleave(hero, growth, targets, target, damage, range);
                    return true;
                case "balance_aura":
                    CastBalanceAura(hero, growth, targets, damage);
                    return true;
                case "conqueror":
                    CastConqueror(hero, growth, target, damage, range);
                    return true;
                case "raid_reset":
                    CastRaidReset(hero, growth, targets, target, damage);
                    return true;
                case "bulwark":
                    CastBulwark(hero, growth, targets, target, damage, range);
                    return true;
                case "bastion":
                    CastBastion(hero, growth, targets, target, damage);
                    return true;
                case "phalanx":
                    CastPhalanx(hero, growth, target, damage);
                    return true;
                case "cooldown_tactic":
                    CastCooldownTactic(hero, growth, target, damage);
                    return true;
                case "poison_mist":
                    CastPoisonMist(hero, growth, targets, target, damage);
                    return true;
                case "anti_armor":
                    CastAntiArmor(hero, growth, targets, target, damage, range);
                    return true;
                case "shockwave":
                    CastShockwave(hero, growth, target, damage);
                    return true;
                case "white_horse":
                    CastWhiteHorse(hero, growth, targets, target, damage, range);
                    return true;
                default:
                    return false;
            }
        }

        private void CastBenevolence(HeroUnit hero, HeroGrowthProfile growth, EnemyUnit target, float damage)
        {
            float auraRange = growth.OuterControlRadius > 0f ? growth.OuterControlRadius : hero.Definition.Range;
            List<HeroUnit> buffed = new List<HeroUnit>();
            for (int i = 0; i < Heroes.Count; i++)
            {
                HeroUnit ally = Heroes[i];
                if (ally == hero) continue;
                if (Point2.Distance(hero.Position, ally.Position) <= auraRange) buffed.Add(ally);
            }
            if (growth.BuffOutside)
            {
                HeroUnit farthestShu = null;
                float farthest = -1f;
                for (int i = 0; i < Heroes.Count; i++)
                {
                    HeroUnit ally = Heroes[i];
                    if (ally == hero || ally.Definition.Faction != "shu" || buffed.Contains(ally)) continue;
                    float dist = Point2.Distance(hero.Position, ally.Position);
                    if (dist > farthest) { farthest = dist; farthestShu = ally; }
                }
                if (farthestShu != null) buffed.Add(farthestShu);
            }
            for (int i = 0; i < buffed.Count; i++)
            {
                HeroUnit ally = buffed[i];
                ally.BenevolenceUntil = Math.Max(ally.BenevolenceUntil, Time + 3.5f);
                if (growth.AuraRefresh && ally.NextAttackAt > Time)
                    ally.NextAttackAt = Time + (ally.NextAttackAt - Time) * 0.75f;
            }
            Shot(hero, target, damage * ExpandedPrimarySkillDamageMultiplier("benevolence"), true);
            Emit("aura", hero.Definition.Id, hero.Position, target.Position, auraRange, "仁德号令");
        }

        private void CastFrenzy(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, float range)
        {
            hero.LastCombatAt = Time;
            bool maxed = growth.FullCircle && hero.FrenzyStacks >= growth.MaxFrenzyStacks;
            float hitDmg = damage * ExpandedPrimarySkillDamageMultiplier("frenzy");
            bool first = true;
            foreach (EnemyUnit enemy in targets)
            {
                if (!maxed && !InCone(hero.Position, target.Position, enemy.Position, 0.15f)) continue;
                Shot(hero, enemy, hitDmg, first);
                first = false;
            }
            if (maxed)
            {
                foreach (EnemyUnit other in Enemies.ToArray())
                    if (other.Health > 0 && Point2.Distance(other.Position, hero.Position) <= range * 1.15f)
                        Damage(hero, other, hitDmg * 0.35f, false);
                Emit("shockwave", hero.Definition.Id, hero.Position, hero.Position, range * 1.15f, "满势狂骨");
            }
        }

        private void CastVendetta(HeroUnit hero, HeroGrowthProfile growth, EnemyUnit fallback, float damage, float range)
        {
            List<EnemyUnit> candidates = Targets(hero, range);
            candidates.Sort(delegate(EnemyUnit a, EnemyUnit b)
            {
                float sa = a.Progress * 100f + (a.Definition.IsBoss ? 1000f : a.Definition.Skill == "armored" || a.Definition.Skill == "healer" ? 250f : 0f);
                float sb = b.Progress * 100f + (b.Definition.IsBoss ? 1000f : b.Definition.Skill == "armored" || b.Definition.Skill == "healer" ? 250f : 0f);
                return sb.CompareTo(sa);
            });
            int marked = 0;
            EnemyUnit primary = fallback;
            for (int i = 0; i < candidates.Count && marked < growth.TargetLimit; i++)
            {
                EnemyUnit e = candidates[i];
                e.VendettaUntil = Math.Max(e.VendettaUntil, Time + 4.5f);
                e.VendettaOwner = hero;
                e.VendettaTransferred = false;
                if (marked == 0) primary = e;
                Emit("vendetta", hero.Definition.Id, hero.Position, e.Position, 4.5f, "睚眦必报", e.Id);
                marked++;
            }
            Shot(hero, primary, damage * ExpandedPrimarySkillDamageMultiplier("vendetta"), true);
        }

        private void CastBerserkAxe(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, float range)
        {
            float hitDmg = damage * ExpandedPrimarySkillDamageMultiplier("berserk_axe");
            bool first = true;
            foreach (EnemyUnit enemy in targets)
            {
                if (Point2.Distance(enemy.Position, hero.Position) > range * 0.95f) continue;
                ApplyControl(enemy, 0.5f);
                Shot(hero, enemy, hitDmg, first);
                first = false;
            }
            if (growth.SecondDirection)
            {
                float throwDmg = hitDmg * 0.72f;
                foreach (EnemyUnit enemy in Targets(hero, range * 1.45f))
                {
                    if (LineDistance(hero.Position, target.Position, enemy.Position) <= 50f && InCone(hero.Position, target.Position, enemy.Position, 0.2f))
                    {
                        ApplyControl(enemy, 0.25f);
                        Shot(hero, enemy, throwDmg, false);
                    }
                }
            }
        }

        private void CastArmorBreak(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, float range)
        {
            float mult = ExpandedPrimarySkillDamageMultiplier("armor_break");
            bool antiHeavy = target.Definition.Skill == "shield" || target.Definition.Skill == "armored";
            float hitDmg = damage * mult * (antiHeavy ? 1.45f : 1f);
            if (growth.ArmorBreakRatio > 0f) ApplyArmorBreak(target, growth.ArmorBreakRatio, 4f);
            ShotWithIgnoreArmor(hero, target, hitDmg, growth.IgnoreArmorRatio, true);
            if (growth.FollowupOnKill && (target.Health <= 0 || antiHeavy))
            {
                float cleaveDmg = damage * mult * 0.78f;
                foreach (EnemyUnit other in Targets(hero, range * 1.15f))
                {
                    if (other.Id == target.Id) continue;
                    if (!InCone(hero.Position, target.Position, other.Position, 0.2f)) continue;
                    if (growth.ArmorBreakRatio > 0f) ApplyArmorBreak(other, growth.ArmorBreakRatio, 4f);
                    ShotWithIgnoreArmor(hero, other, cleaveDmg, growth.IgnoreArmorRatio, false);
                }
                Emit("shockwave", hero.Definition.Id, hero.Position, target.Position, range, "二次破甲劈");
            }
        }

        private void CastDiscipline(HeroUnit hero, HeroGrowthProfile growth, EnemyUnit target, float damage)
        {
            Shot(hero, target, damage * ExpandedPrimarySkillDamageMultiplier("discipline"), true);
            List<BarricadeZone> own = barricadeZones.FindAll(z => z.Owner == hero && !z.HardBlock);
            while (own.Count >= Math.Max(1, growth.SlowAreaCount))
            {
                barricadeZones.Remove(own[0]);
                own.RemoveAt(0);
            }
            barricadeZones.Add(new BarricadeZone
            {
                Id = ++nextEffectId,
                Owner = hero,
                Position = target.Position,
                Route = target.Route,
                Travelled = target.Travelled,
                HalfSpan = growth.AreaRadius > 0f ? growth.AreaRadius : 95f,
                Until = Time + growth.BarrierDuration,
                SlowFactor = 0.58f,
                Dps = damage * 0.28f,
                HardBlock = false,
                StripHaste = hero.Level >= 2,
                Vulnerable = hero.Level >= 3
            });
            Emit("barricade", hero.Definition.Id, target.Position, target.Position, growth.BarrierDuration, "严阵铁律", target.Id);
        }

        private void CastAdaptNet(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, float range)
        {
            bool multi = targets.Count >= 3;
            bool switched = hero.AdaptInitialized && hero.LastAdaptMulti != multi;
            hero.AdaptInitialized = true;
            hero.LastAdaptMulti = multi;
            ExecuteAdaptShot(hero, growth, targets, target, damage, multi, true);
            if (growth.AdaptiveRelay && switched && Time >= hero.AdaptSwitchReadyAt)
            {
                hero.AdaptSwitchReadyAt = Time + 2f;
                List<EnemyUnit> fresh = Targets(hero, range);
                if (fresh.Count > 0) ExecuteAdaptShot(hero, growth, fresh, fresh[0], damage * 0.72f, true, false);
            }
        }

        private void ExecuteAdaptShot(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, bool multi, bool triggerAssist)
        {
            float baseDmg = damage * ExpandedPrimarySkillDamageMultiplier("adapt_net");
            if (!multi)
            {
                ShotWithIgnoreArmor(hero, target, baseDmg * 1.25f, growth.IgnoreArmorRatio, triggerAssist);
                return;
            }
            int limit = Math.Min(growth.TargetLimit, targets.Count);
            for (int i = 0; i < limit; i++)
            {
                EnemyUnit e = targets[i];
                if (e.Health <= 0) continue;
                ApplyZoneSlow(e, 0.75f, 1.5f);
                Shot(hero, e, baseDmg * 0.62f, triggerAssist && i == 0);
            }
        }

        private void CastWrathCleave(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, float range)
        {
            float coneCos = hero.Level >= 2 ? -0.15f : 0.25f;
            float hitDmg = damage * ExpandedPrimarySkillDamageMultiplier("wrath_cleave");
            int hits = 0;
            foreach (EnemyUnit enemy in targets)
            {
                if (!InCone(hero.Position, target.Position, enemy.Position, coneCos)) continue;
                bool cav = enemy.Definition.Id == "cavalry" || enemy.Definition.Skill == "runner";
                ApplyControl(enemy, 0.45f);
                Shot(hero, enemy, hitDmg * (cav ? 1.35f : 1f), hits == 0);
                hits++;
            }
            if (growth.CooldownSpeedBonus > 0f && hits > 0)
            {
                float reduce = Math.Min(1.2f, hits * growth.CooldownSpeedBonus);
                hero.NextAttackAt = Math.Max(Time + 0.4f, hero.NextAttackAt - reduce);
            }
            if (growth.WaveLength > 0f)
            {
                float dx = target.Position.X - hero.Position.X;
                float dy = target.Position.Y - hero.Position.Y;
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len < 0.01f) { dx = 1f; dy = 0f; len = 1f; }
                Point2 end = new Point2(hero.Position.X + dx / len * (range + growth.WaveLength), hero.Position.Y + dy / len * (range + growth.WaveLength));
                foreach (EnemyUnit enemy in Enemies.ToArray())
                {
                    if (enemy.Health <= 0) continue;
                    if (SegmentDistance2D(enemy.Position, hero.Position, end) <= 62f)
                        Shot(hero, enemy, hitDmg * 0.65f, false);
                }
                Emit("shockwave", hero.Definition.Id, hero.Position, end, 62f, "刚烈枪气波");
            }
        }

        private void CastBalanceAura(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, float damage)
        {
            float hitDmg = damage * ExpandedPrimarySkillDamageMultiplier("balance_aura");
            int count = Math.Min(growth.TargetLimit, targets.Count);
            for (int i = 0; i < count; i++)
                Shot(hero, targets[i], hitDmg, i == 0);
            if (growth.AuraRefresh)
            {
                AddStratagemCharge(4);
                HeroUnit bestAlly = null;
                float maxRemain = 0f;
                for (int i = 0; i < Heroes.Count; i++)
                {
                    HeroUnit ally = Heroes[i];
                    if (ally == hero || Point2.Distance(hero.Position, ally.Position) > hero.Definition.Range) continue;
                    float rem = ally.NextAttackAt - Time;
                    if (rem > maxRemain) { maxRemain = rem; bestAlly = ally; }
                }
                if (bestAlly != null)
                    bestAlly.NextAttackAt = Time + (bestAlly.NextAttackAt - Time) * 0.5f;
            }
            Emit("aura", hero.Definition.Id, hero.Position, hero.Position, hero.Definition.Range, "制衡江东");
        }

        private void CastConqueror(HeroUnit hero, HeroGrowthProfile growth, EnemyUnit target, float damage, float range)
        {
            float total = damage * ExpandedPrimarySkillDamageMultiplier("conqueror");
            float[] ratios = { 0.30f, 0.32f, 0.48f };
            EnemyUnit current = target;
            for (int hit = 0; hit < 3 && current != null; hit++)
            {
                if (current.Health <= 0)
                {
                    if (!growth.FollowupOnKill) break;
                    current = FirstAlive(Targets(hero, range), null);
                    if (current == null) break;
                }
                if (hit == 2)
                {
                    ApplyControl(current, 0.5f);
                    ShotWithIgnoreArmor(hero, current, total * ratios[hit], growth.IgnoreArmorRatio, false);
                    if (growth.WaveRadius > 0f)
                    {
                        foreach (EnemyUnit other in Enemies.ToArray())
                            if (other.Id != current.Id && other.Health > 0 && Point2.Distance(other.Position, current.Position) <= growth.WaveRadius)
                                Shot(hero, other, total * 0.42f, false);
                        Emit("shockwave", hero.Definition.Id, current.Position, current.Position, growth.WaveRadius, "霸王震地");
                    }
                }
                else
                {
                    Shot(hero, current, total * ratios[hit], hit == 0);
                }
            }
        }

        private void CastRaidReset(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage)
        {
            float hitDmg = damage * ExpandedPrimarySkillDamageMultiplier("raid_reset");
            Shot(hero, target, hitDmg, true);
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i].Id == target.Id || targets[i].Health <= 0) continue;
                if (Point2.Distance(targets[i].Position, target.Position) <= 115f)
                {
                    Shot(hero, targets[i], hitDmg * 0.72f, false);
                    break;
                }
            }
        }

        private void CastBulwark(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, float range)
        {
            hero.BulwarkCastCount++;
            float hitDmg = damage * ExpandedPrimarySkillDamageMultiplier("bulwark");
            bool doubleSpin = growth.FullCircle && (hero.BulwarkCastCount % 2 == 0);
            int rounds = doubleSpin ? 2 : 1;
            for (int r = 0; r < rounds; r++)
            {
                bool first = r == 0;
                foreach (EnemyUnit enemy in Targets(hero, range))
                {
                    if (r == 0 && !enemy.Definition.IsBoss)
                    {
                        enemy.Travelled = Math.Max(0f, enemy.Travelled - 42f);
                        Place(enemy);
                    }
                    else if (r == 0)
                    {
                        ApplyControl(enemy, 0.25f);
                    }
                    if (growth.SecondDirection) ApplyZoneSlow(enemy, 0.70f, 2f);
                    Shot(hero, enemy, hitDmg * (r == 0 ? 1f : 0.65f), first);
                    first = false;
                }
            }
            if (doubleSpin) Emit("shockwave", hero.Definition.Id, hero.Position, hero.Position, range, "不屈回斩");
        }

        private void CastBastion(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage)
        {
            float hitDmg = damage * ExpandedPrimarySkillDamageMultiplier("bastion");
            bool debuffed = Time < target.BurnUntil || Time < target.SlowUntil || Time < target.PoisonUntil;
            Shot(hero, target, hitDmg * (hero.Level >= 2 && debuffed ? 1.25f : 1f), true);
            List<HeroUnit> links = GetBastionLinks(hero);
            for (int i = 0; i < links.Count; i++)
                Emit("aura", hero.Definition.Id, hero.Position, links[i].Position, 0.5f, "乐乡连防");
            // 1/2阶基础协同补射：防线内最近 1 名友军对同一目标同步补射一轮 50% 威力射击
            if (links.Count > 0 && target.Health > 0)
            {
                HeroUnit helper = links[0];
                float assistDmg = Power(helper) * 0.50f * (hero.Level >= 2 && debuffed ? 1.25f : 1f);
                Shot(helper, target, assistDmg, false);
            }
        }

        private void CastPhalanx(HeroUnit hero, HeroGrowthProfile growth, EnemyUnit target, float damage)
        {
            float hitDmg = damage * ExpandedPrimarySkillDamageMultiplier("phalanx");
            Shot(hero, target, hitDmg, true);
            for (int i = barricadeZones.Count - 1; i >= 0; i--)
            {
                BarricadeZone old = barricadeZones[i];
                if (old.Owner != hero || !old.HardBlock) continue;
                if (!old.CounterTriggered && old.CounterDamage > 0f)
                {
                    old.CounterTriggered = true;
                    TriggerPhalanxCounter(old);
                }
                barricadeZones.RemoveAt(i);
            }
            barricadeZones.Add(new BarricadeZone
            {
                Id = ++nextEffectId,
                Owner = hero,
                Position = target.Position,
                Route = target.Route,
                Travelled = target.Travelled,
                HalfSpan = hero.Level >= 2 ? 78f : 60f,
                Until = Time + growth.BarrierDuration,
                SlowFactor = 0.45f,
                Dps = damage * 0.24f,
                ArmorBreakRatio = growth.ArmorBreakRatio,
                CounterDamage = growth.BarrierCounter ? hitDmg * 1.15f : 0f,
                HardBlock = true,
                StripHaste = true
            });
            Emit("barricade", hero.Definition.Id, target.Position, target.Position, growth.BarrierDuration, "陷阵盾墙", target.Id);
        }

        private void CastCooldownTactic(HeroUnit hero, HeroGrowthProfile growth, EnemyUnit target, float damage)
        {
            Shot(hero, target, damage * ExpandedPrimarySkillDamageMultiplier("cooldown_tactic"), true);
            List<HeroUnit> allies = Heroes.FindAll(x => x != hero && Point2.Distance(hero.Position, x.Position) <= hero.Definition.Range * 1.15f);
            allies.Sort(delegate(HeroUnit a, HeroUnit b) { return b.Definition.Damage.CompareTo(a.Definition.Damage); });
            int limit = Math.Min(Math.Max(1, growth.ExtraTargets), allies.Count);
            float bonusDmg = Power(hero) * 0.35f;
            for (int i = 0; i < limit; i++)
            {
                HeroUnit ally = allies[i];
                if (Time >= ally.CooldownBuffUntil)
                {
                    ally.CooldownBuffBonus = growth.CooldownSpeedBonus;
                    ally.TacticBonusDamage = bonusDmg;
                }
                else
                {
                    ally.CooldownBuffBonus = Math.Max(ally.CooldownBuffBonus, growth.CooldownSpeedBonus);
                    ally.TacticBonusDamage = Math.Max(ally.TacticBonusDamage, bonusDmg);
                }
                ally.CooldownBuffUntil = Math.Max(ally.CooldownBuffUntil, Time + 4f);
                Emit("aura", hero.Definition.Id, hero.Position, ally.Position, 0.5f, "智迟妙算");
            }
        }

        private void CastPoisonMist(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage)
        {
            EnemyUnit center = target;
            int bestCount = -1;
            float radius = growth.PoisonRadius > 0f ? growth.PoisonRadius : 105f;
            for (int i = 0; i < targets.Count; i++)
            {
                int count = 0;
                for (int j = 0; j < targets.Count; j++)
                    if (Point2.Distance(targets[i].Position, targets[j].Position) <= radius) count++;
                if (count > bestCount) { bestCount = count; center = targets[i]; }
            }
            Shot(hero, center, damage * ExpandedPrimarySkillDamageMultiplier("poison_mist"), true);
            FireSpreadBudget sharedBudget = growth.SpreadPoison
                ? new FireSpreadBudget { Maximum = growth.FireBudget, Generations = growth.FireGenerations }
                : null;
            poisonAreas.Add(new PoisonArea
            {
                Id = ++nextEffectId,
                Owner = hero,
                Position = center.Position,
                Radius = radius,
                Until = Time + 4f,
                BaseDps = damage * 0.42f,
                PercentDps = 0.018f,
                Spreads = growth.SpreadPoison,
                AntiHeal = growth.PoisonAntiHeal,
                Budget = sharedBudget
            });
            Emit("poison", hero.Definition.Id, center.Position, center.Position, 4f, "乱武毒瘴", center.Id);
        }

        private static float AntiArmorMultiplier(HeroUnit hero, EnemyUnit unit)
        {
            float mult = 1f;
            if (unit.Definition.Id == "cavalry" || unit.Definition.Skill == "runner" || unit.Definition.Skill == "armored") mult *= 1.55f;
            if (hero.Level >= 2 && unit.Definition.IsBoss) mult *= 1.25f;
            return mult;
        }

        private void CastAntiArmor(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, float range)
        {
            float baseDmg = damage * ExpandedPrimarySkillDamageMultiplier("anti_armor");
            int shots = Math.Max(1, growth.MultiHitCount);
            float perShot = shots == 3 ? baseDmg * 0.52f : baseDmg;
            for (int s = 0; s < shots; s++)
            {
                EnemyUnit aim = s == 0 ? target : PickAntiArmorTarget(Targets(hero, range));
                if (aim == null || aim.Health <= 0) break;
                ShotWithIgnoreArmor(hero, aim, perShot * AntiArmorMultiplier(hero, aim), growth.IgnoreArmorRatio, s == 0);
                if (growth.ExtraTargets > 0)
                {
                    foreach (EnemyUnit behind in Targets(hero, range * 1.1f))
                    {
                        if (behind.Id == aim.Id || behind.Health <= 0) continue;
                        if (LineDistance(hero.Position, aim.Position, behind.Position) <= 44f &&
                            Point2.Distance(hero.Position, behind.Position) >= Point2.Distance(hero.Position, aim.Position) - 10f)
                        {
                            ShotWithIgnoreArmor(hero, behind, perShot * AntiArmorMultiplier(hero, behind) * 0.72f, growth.IgnoreArmorRatio, false);
                            break;
                        }
                    }
                }
            }
        }

        private static EnemyUnit PickAntiArmorTarget(List<EnemyUnit> candidates)
        {
            EnemyUnit best = null;
            int bestRank = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                EnemyUnit e = candidates[i];
                if (e.Health <= 0) continue;
                int rank = e.Definition.IsBoss ? 4 : e.Definition.Skill == "armored" ? 3 : (e.Definition.Id == "cavalry" || e.Definition.Skill == "runner") ? 2 : 1;
                if (rank > bestRank) { bestRank = rank; best = e; }
            }
            return best;
        }

        private void CastShockwave(HeroUnit hero, HeroGrowthProfile growth, EnemyUnit target, float damage)
        {
            float baseDmg = damage * ExpandedPrimarySkillDamageMultiplier("shockwave");
            Point2 dir = FindNearestRouteDirection(target.Position);
            float halfLen = (growth.WaveLength > 0f ? growth.WaveLength : 260f) * 0.5f;
            float halfWidth = growth.LineWidth > 0f ? growth.LineWidth : 58f;
            Point2 a = new Point2(target.Position.X - dir.X * halfLen, target.Position.Y - dir.Y * halfLen);
            Point2 b = new Point2(target.Position.X + dir.X * halfLen, target.Position.Y + dir.Y * halfLen);
            HashSet<int> primaryHit = new HashSet<int>();
            bool first = true;
            foreach (EnemyUnit e in Enemies.ToArray())
            {
                if (e.Health <= 0 || SegmentDistance2D(e.Position, a, b) > halfWidth) continue;
                primaryHit.Add(e.Id);
                bool isShield = hero.Level >= 2 && e.Definition.Skill == "shield";
                Shot(hero, e, baseDmg * (isShield ? 1.35f : 1f), first);
                first = false;
            }
            Emit("shockwave", hero.Definition.Id, a, b, halfWidth, "勇冠裂地波");
            if (growth.DoubleWave)
            {
                Point2 perp = new Point2(-dir.Y, dir.X);
                Point2 c = new Point2(target.Position.X - perp.X * (halfLen * 0.72f), target.Position.Y - perp.Y * (halfLen * 0.72f));
                Point2 d = new Point2(target.Position.X + perp.X * (halfLen * 0.72f), target.Position.Y + perp.Y * (halfLen * 0.72f));
                foreach (EnemyUnit e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || SegmentDistance2D(e.Position, c, d) > halfWidth) continue;
                    float scale = primaryHit.Contains(e.Id) ? 0.40f : 0.85f;
                    Shot(hero, e, baseDmg * scale, false);
                }
                Emit("shockwave", hero.Definition.Id, c, d, halfWidth, "交叉裂地波");
            }
        }

        private void CastWhiteHorse(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, float range)
        {
            hero.WhiteHorseCycle++;
            float hitDmg = damage * ExpandedPrimarySkillDamageMultiplier("white_horse");
            List<EnemyUnit> sorted = new List<EnemyUnit>(targets);
            sorted.Sort(delegate(EnemyUnit a, EnemyUnit b)
            {
                int ca = (a.Definition.Id == "cavalry" || a.Definition.Skill == "runner") ? 1 : 0;
                int cb = (b.Definition.Id == "cavalry" || b.Definition.Skill == "runner") ? 1 : 0;
                if (ca != cb) return cb.CompareTo(ca);
                return b.Progress.CompareTo(a.Progress);
            });
            bool volley = growth.ExtraTargets > 0 && (hero.WhiteHorseCycle % 2 == 0);
            int limit = volley ? Math.Min(growth.ExtraTargets, sorted.Count) : Math.Min(growth.TargetLimit, sorted.Count);
            float shotScale = volley ? 0.80f : 1f;
            for (int i = 0; i < limit; i++)
                Shot(hero, sorted[i], hitDmg * shotScale, i == 0);
            if (volley) Emit("aura", hero.Definition.Id, hero.Position, sorted[0].Position, range, "白马齐射");
        }
    }
}

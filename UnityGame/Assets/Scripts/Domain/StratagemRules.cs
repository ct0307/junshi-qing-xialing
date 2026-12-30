using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        public bool StratagemEnabled { get { return level.Stratagem != null && level.Stratagem.Enabled; } }
        public int StratagemCharge { get; private set; }
        public int StratagemMaxCharge { get { return StratagemEnabled ? level.Stratagem.MaxCharge : 0; } }
        public bool StratagemReady { get { return StratagemEnabled && StratagemCharge >= StratagemMaxCharge; } }
        public bool StratagemAiming { get; private set; }
        public float StratagemAimRemaining { get; private set; }
        public int StratagemCastCount { get; private set; }
        public int StratagemTotalKills { get; private set; }
        public string StratagemId { get { return StratagemEnabled ? (level.Stratagem.Id ?? "") : ""; } }
        public bool IsFinalWaveChargeBoosted { get { return StratagemEnabled && CurrentWave == TotalWaves && level.Stratagem.FinalWaveChargeMultiplier >= 1.49f; } }
        private bool suppressingStratagemCharge;
        private readonly List<StratagemZone> stratagemZones = new List<StratagemZone>();

        private sealed class StratagemZone
        {
            public string Id;
            public Point2 Center;
            public float Radius;
            public float DamagePerSecond;
            public float Until;
            public bool InterruptHealer;
            public float SlowFactor;
        }

        public string GetStratagemDisplayName()
        {
            return StratagemEnabled && !string.IsNullOrEmpty(level.Stratagem.Name) ? level.Stratagem.Name : "下令";
        }

        public float GetStratagemRadius()
        {
            float baseRadius = StratagemEnabled && level.Stratagem.Radius > 0 ? level.Stratagem.Radius : 180f;
            return baseRadius * (1f + modifiers.StratagemRadiusAdd);
        }

        public float GetStratagemAutoDelay()
        {
            return StratagemEnabled && level.Stratagem.AutoDelaySeconds > 0 ? level.Stratagem.AutoDelaySeconds : 3f;
        }

        public string TryArmStratagem()
        {
            if (!StratagemEnabled) return "本关未启用军师下令";
            if (State != BattleState.Running) return "仅交战期间可以下令";
            if (!StratagemReady) return "军令尚未蓄满";
            if (StratagemAiming) return null;
            StratagemAiming = true;
            StratagemAimRemaining = level.Stratagem.AutoDelaySeconds;
            Emit("stratagem_armed", level.Stratagem.Id, new Point2(), new Point2(), StratagemAimRemaining, "选择军令落点");
            return null;
        }

        public void CancelStratagemAim()
        {
            if (!StratagemAiming) return;
            StratagemAiming = false;
            StratagemAimRemaining = 0f;
        }

        public string TryCastStratagem(Point2 target)
        {
            if (!StratagemEnabled) return "本关未启用军师下令";
            if (State != BattleState.Running) return "仅交战期间可以下令";
            if (!StratagemReady) return "军令尚未蓄满";
            if (float.IsNaN(target.X) || float.IsNaN(target.Y) || float.IsInfinity(target.X) || float.IsInfinity(target.Y))
                return "落点无效";

            StratagemDefinition cfg = level.Stratagem;
            StratagemAiming = false;
            StratagemAimRemaining = 0f;
            StratagemCharge = 0;

            int kills = 0;
            Point2 castStart = target;
            Point2 castEnd = target;
            List<Point2> relatedPoints = null;
            suppressingStratagemCharge = true;
            try
            {
                if (cfg.Id == "rolling_stone")
                    kills = ExecuteRollingStone(cfg, target, out castStart, out castEnd);
                else if (cfg.Id == "wuchao_fire")
                    kills = ExecuteWuchaoFire(cfg, target);
                else if (cfg.Id == "bowang_fire_order")
                    kills = ExecuteBowangFire(cfg, target);
                else if (cfg.Id == "bowang_mist_array")
                    kills = ExecuteBowangMist(cfg, target);
                else if (cfg.Id == "bowang_ambush_rally")
                    kills = ExecuteBowangRally(cfg, target);
                else if (cfg.Id == "east_wind")
                    kills = ExecuteEastWind(cfg, target, out relatedPoints);
                else if (cfg.Id == "eight_trigrams")
                    kills = ExecuteEightTrigrams(cfg, target);
                else
                    kills = ExecuteAreaStratagem(cfg, target);
            }
            finally
            {
                suppressingStratagemCharge = false;
            }

            OnTacticStratagemCastAfterSuppress();

            StratagemCastCount++;
            StratagemTotalKills += kills;
            RecordStratagemAction(cfg.Id, kills);

            BattleEvent castEvent = Emit("stratagem_cast", cfg.Id, target, castEnd, kills, "一令破敌 ×" + kills);
            castEvent.SkillRange = GetStratagemRadius();
            if (cfg.DurationSeconds > 0f) castEvent.ExpiresAt = Time + cfg.DurationSeconds;
            if (relatedPoints != null && relatedPoints.Count > 0)
                castEvent.RelatedPositions = relatedPoints.ToArray();
            else
                castEvent.RelatedPositions = new[] { castStart, castEnd };
            return null;
        }

        public Point2 FindDensestEnemyPosition()
        {
            if (Enemies.Count == 0)
            {
                if (level.Routes.Count > 0 && level.Routes[0].Points.Count > 0)
                {
                    List<Point2> pts = level.Routes[0].Points;
                    return pts[pts.Count / 2];
                }
                return new Point2(960f, 540f);
            }
            float radius = StratagemEnabled && level.Stratagem.Radius > 0 ? level.Stratagem.Radius : 180f;
            Point2 bestPoint = Enemies[0].Position;
            int bestCount = -1;
            for (int i = 0; i < Enemies.Count; i++)
            {
                if (Enemies[i].Health <= 0) continue;
                Point2 center = Enemies[i].Position;
                int count = 0;
                for (int j = 0; j < Enemies.Count; j++)
                    if (Enemies[j].Health > 0 && Point2.Distance(center, Enemies[j].Position) <= radius) count++;
                if (count > bestCount) { bestCount = count; bestPoint = center; }
            }
            return bestPoint;
        }

        private void AdvanceStratagemAim(float realStep)
        {
            if (!StratagemAiming) return;
            if (State != BattleState.Running || !StratagemReady) { CancelStratagemAim(); return; }
            StratagemAimRemaining -= realStep;
            if (StratagemAimRemaining <= 0.0001f)
                TryCastStratagem(FindDensestEnemyPosition());
        }

        private void ChargeStratagemOnKill(EnemyUnit enemy)
        {
            if (!StratagemEnabled || suppressingStratagemCharge || StratagemReady || enemy == null || enemy.Definition == null) return;
            StratagemDefinition cfg = level.Stratagem;
            int gain = 0;
            if (!enemy.Definition.IsBoss)
            {
                string id = enemy.Definition.Id;
                if (id == "shield" || id == "pvp_shield") gain = cfg.ChargePerShield;
                else if (id == "elite" || id == "healer" || id == "pvp_healer" || id == "pvp_cavalry") gain = cfg.ChargePerElite;
                else gain = cfg.ChargePerFodder;
            }
            AddStratagemCharge(gain);
        }

        private void ChargeStratagemOnBossDamage(EnemyUnit boss)
        {
            if (!StratagemEnabled || suppressingStratagemCharge || StratagemReady || boss == null || boss.Definition == null || !boss.Definition.IsBoss || boss.MaxHealth <= 0f) return;
            float lostRatio = Math.Max(0f, Math.Min(1f, (boss.MaxHealth - Math.Max(0f, boss.Health)) / boss.MaxHealth));
            int steps = (int)Math.Floor(lostRatio * 10.0 + 0.00001);
            if (steps <= boss.BossChargeStepsAwarded) return;
            int delta = steps - boss.BossChargeStepsAwarded;
            boss.BossChargeStepsAwarded = steps;
            AddStratagemCharge(delta * level.Stratagem.ChargeBossTenPercent);
        }

        private void AddStratagemCharge(int rawAmount)
        {
            if (rawAmount <= 0 || !StratagemEnabled || StratagemReady) return;
            float scale = (CurrentWave == TotalWaves && level.Stratagem.FinalWaveChargeMultiplier > 0f)
                ? level.Stratagem.FinalWaveChargeMultiplier : 1f;
            scale *= (1f + modifiers.StratagemChargeAdd);
            int scaled = Math.Max(1, (int)Math.Round(rawAmount * scale));
            bool wasReady = StratagemReady;
            StratagemCharge = Math.Min(StratagemMaxCharge, StratagemCharge + scaled);
            if (!wasReady && StratagemReady)
                Emit("stratagem_ready", level.Stratagem.Id, new Point2(), new Point2(), StratagemCharge, "军令已满，点击下令");
        }

        private RouteDefinition StoneSpan(StratagemDefinition cfg, Point2 target, out float minT, out float maxT, out float segWidth)
        {
            RouteDefinition bestRoute = level.Routes[0];
            float bestTravelled = 0f;
            float bestDist = float.MaxValue;
            foreach (RouteDefinition route in level.Routes)
            {
                float acc = 0f;
                for (int i = 1; i < route.Points.Count; i++)
                {
                    Point2 a = route.Points[i - 1], b = route.Points[i];
                    float segLen = Point2.Distance(a, b);
                    float dx = b.X - a.X, dy = b.Y - a.Y, sq = dx * dx + dy * dy;
                    float t = sq < 0.0001f ? 0f : Math.Max(0f, Math.Min(1f, ((target.X - a.X) * dx + (target.Y - a.Y) * dy) / sq));
                    Point2 proj = new Point2(a.X + dx * t, a.Y + dy * t);
                    float d = Point2.Distance(target, proj);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestRoute = route;
                        bestTravelled = acc + segLen * t;
                    }
                    acc += segLen;
                }
            }
            float halfLen = Math.Max(120f, cfg.SegmentLength * 0.5f) * (1f + modifiers.StratagemRadiusAdd);
            segWidth = cfg.SegmentWidth * (1f + modifiers.StratagemRadiusAdd);
            minT = Math.Max(0f, bestTravelled - halfLen);
            maxT = bestTravelled + halfLen;
            return bestRoute;
        }

        public float PreviewStone(Point2 target, List<Point2> path)
        {
            path.Clear();
            if (!StratagemEnabled || level.Stratagem.Id != "rolling_stone") return GetStratagemRadius();
            float start, end, width;
            var route = StoneSpan(level.Stratagem, target, out start, out end, out width);
            path.Add(SampleRoutePoint(route, start));
            float distance = 0;
            for (int i = 1; i < route.Points.Count; i++)
            {
                distance += Point2.Distance(route.Points[i - 1], route.Points[i]);
                if (distance > start && distance < end) path.Add(route.Points[i]);
            }
            path.Add(SampleRoutePoint(route, end));
            return width;
        }

        private int ExecuteRollingStone(StratagemDefinition cfg, Point2 target, out Point2 startPos, out Point2 endPos)
        {
            float minT, maxT, segWidth;
            var bestRoute = StoneSpan(cfg, target, out minT, out maxT, out segWidth);
            startPos = SampleRoutePoint(bestRoute, minT);
            endPos = SampleRoutePoint(bestRoute, maxT);

            int kills = 0;
            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0) continue;
                bool hit = (enemy.Route == bestRoute && enemy.Travelled >= minT && enemy.Travelled <= maxT) ||
                           Point2.Distance(enemy.Position, target) <= segWidth;
                if (!hit) continue;
                if (ApplyStratagemHit(cfg, enemy)) kills++;
            }
            return kills;
        }

        private int ExecuteAreaStratagem(StratagemDefinition cfg, Point2 target)
        {
            int kills = 0;
            float radius = GetStratagemRadius();
            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0) continue;
                if (Point2.Distance(enemy.Position, target) > radius) continue;
                if (ApplyStratagemHit(cfg, enemy)) kills++;
            }
            return kills;
        }

        private int ExecuteWuchaoFire(StratagemDefinition cfg, Point2 target)
        {
            int kills = ExecuteAreaStratagem(cfg, target);
            float duration = cfg.DurationSeconds > 0f ? cfg.DurationSeconds : 4f;
            float dps = cfg.AreaDamagePerSecond > 0f ? cfg.AreaDamagePerSecond : 36f;
            float radius = GetStratagemRadius();
            stratagemZones.Add(new StratagemZone
            {
                Id = cfg.Id,
                Center = target,
                Radius = radius,
                DamagePerSecond = dps,
                Until = Time + duration,
                InterruptHealer = true
            });
            Emit("fire", null, target, target, duration, "火烧乌巢持续火场");
            return kills;
        }

        private int ExecuteBowangFire(StratagemDefinition cfg, Point2 target)
        {
            int kills = 0;
            float radius = GetStratagemRadius();
            float burst = cfg.AreaTotalDamage > 0f ? cfg.AreaTotalDamage : 155f;
            float stunSeconds = cfg.AreaStunSeconds > 0f ? cfg.AreaStunSeconds : 0.55f;
            float duration = cfg.DurationSeconds > 0f ? cfg.DurationSeconds : 4f;
            float dps = cfg.AreaDamagePerSecond > 0f ? cfg.AreaDamagePerSecond : 42f;

            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0f) continue;
                if (Point2.Distance(enemy.Position, target) > radius) continue;
                if (enemy.Definition.IsBoss)
                {
                    if (ApplyStratagemHit(cfg, enemy)) kills++;
                }
                else
                {
                    Damage(null, enemy, burst, true);
                    if (enemy.Health <= 0f)
                    {
                        kills++;
                    }
                    else
                    {
                        enemy.StunUntil = Math.Max(enemy.StunUntil, Time + stunSeconds);
                        Emit("stun", null, enemy.Position, enemy.Position, stunSeconds, "博望烈焰震慑", enemy.Id);
                    }
                }
            }

            stratagemZones.Add(new StratagemZone
            {
                Id = cfg.Id,
                Center = target,
                Radius = radius,
                DamagePerSecond = dps,
                Until = Time + duration,
                InterruptHealer = true
            });
            BattleEvent fireEv = Emit("fire", cfg.Id, target, target, duration, "博望火计烈焰火带");
            fireEv.SkillRange = radius;
            fireEv.ExpiresAt = Time + duration;
            return kills;
        }

        private int ExecuteBowangMist(StratagemDefinition cfg, Point2 target)
        {
            int kills = 0;
            float radius = GetStratagemRadius();
            float burst = cfg.AreaTotalDamage > 0f ? cfg.AreaTotalDamage : 70f;
            float stunSeconds = cfg.AreaStunSeconds > 0f ? cfg.AreaStunSeconds : 1.15f;
            float duration = cfg.DurationSeconds > 0f ? cfg.DurationSeconds : 4.5f;
            float dps = cfg.AreaDamagePerSecond > 0f ? cfg.AreaDamagePerSecond : 12f;

            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0f) continue;
                if (Point2.Distance(enemy.Position, target) > radius) continue;

                // 即时驱散攻方强攻号令护盾与急行状态
                enemy.PvpShield = 0f;
                enemy.PvpShieldUntil = 0f;
                enemy.PvpChargeHasteUntil = 0f;
                enemy.PvpChargeHasteFactor = 1f;

                if (enemy.Definition.IsBoss)
                {
                    if (ApplyStratagemHit(cfg, enemy)) kills++;
                }
                else
                {
                    Damage(null, enemy, burst, true);
                    if (enemy.Health <= 0f)
                    {
                        kills++;
                    }
                    else
                    {
                        enemy.StunUntil = Math.Max(enemy.StunUntil, Time + stunSeconds);
                        enemy.SlowFactor = Time < enemy.SlowUntil ? Math.Min(enemy.SlowFactor, 0.55f) : 0.55f;
                        enemy.SlowUntil = Math.Max(enemy.SlowUntil, Time + 1.5f);
                        Emit("stun", cfg.Id, enemy.Position, enemy.Position, stunSeconds, "八阵迷雾定身破盾", enemy.Id);
                    }
                }
            }

            stratagemZones.Add(new StratagemZone
            {
                Id = cfg.Id,
                Center = target,
                Radius = radius,
                DamagePerSecond = dps,
                Until = Time + duration,
                InterruptHealer = false,
                SlowFactor = 0.55f
            });
            BattleEvent mistEv = Emit("slow", cfg.Id, target, target, duration, "八阵迷雾寒阵减速");
            mistEv.SkillRange = radius;
            mistEv.ExpiresAt = Time + duration;
            return kills;
        }

        private int ExecuteBowangRally(StratagemDefinition cfg, Point2 target)
        {
            int kills = 0;
            float buffRadius = GetStratagemRadius();
            float duration = cfg.DurationSeconds > 0f ? cfg.DurationSeconds : 6.0f;
            float shockRadius = 150f;
            float burst = cfg.AreaTotalDamage > 0f ? cfg.AreaTotalDamage : 95f;
            float stunSeconds = cfg.AreaStunSeconds > 0f ? cfg.AreaStunSeconds : 0.45f;

            // 1. 鼓舞范围内全体已部署守将 6 秒攻速、伤害与冷却全面加速
            for (int i = 0; i < Heroes.Count; i++)
            {
                HeroUnit hero = Heroes[i];
                if (Point2.Distance(hero.Position, target) > buffRadius) continue;
                hero.HasteBuffUntil = Math.Max(hero.HasteBuffUntil, Time + duration);
                hero.BenevolenceUntil = Math.Max(hero.BenevolenceUntil, Time + duration);
                hero.CooldownBuffUntil = Math.Max(hero.CooldownBuffUntil, Time + duration);
                hero.CooldownBuffBonus = Math.Max(hero.CooldownBuffBonus, 0.25f);
            }

            // 2. 立即补发 45 军饷，助力临阵补位或升阶
            AddPvpGold(45);

            // 3. 对落点附近 150px 敌军发动破甲震击
            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0f) continue;
                if (Point2.Distance(enemy.Position, target) > shockRadius) continue;
                if (enemy.Definition.IsBoss)
                {
                    if (ApplyStratagemHit(cfg, enemy)) kills++;
                }
                else
                {
                    Damage(null, enemy, burst, true);
                    if (enemy.Health <= 0f) kills++;
                    else enemy.StunUntil = Math.Max(enemy.StunUntil, Time + stunSeconds);
                }
            }
            return kills;
        }

        private int ExecuteEastWind(StratagemDefinition cfg, Point2 target, out List<Point2> ignitedPositions)
        {
            int kills = ExecuteAreaStratagem(cfg, target);
            ignitedPositions = new List<Point2>();
            float spreadRadius = GetStratagemRadius() + 180f;
            float dps = cfg.AreaDamagePerSecond > 0f ? cfg.AreaDamagePerSecond : 34f;
            FireSpreadBudget budget = new FireSpreadBudget { Maximum = 24, Generations = 4 };
            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0) continue;
                if (Point2.Distance(enemy.Position, target) > spreadRadius) continue;
                Ignite(null, enemy, dps, budget, 0);
                if (ignitedPositions.Count < 8) ignitedPositions.Add(enemy.Position);
            }
            return kills;
        }

        private int ExecuteEightTrigrams(StratagemDefinition cfg, Point2 target)
        {
            float radius = GetStratagemRadius();
            float stunSeconds = cfg.AreaStunSeconds > 0f ? cfg.AreaStunSeconds : 2f;
            int kills = 0;
            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0) continue;
                if (Point2.Distance(enemy.Position, target) > radius) continue;
                bool dead = ApplyStratagemHit(cfg, enemy);
                if (dead)
                {
                    kills++;
                }
                else if (enemy.Health > 0)
                {
                    enemy.StunUntil = Math.Max(enemy.StunUntil, Time + stunSeconds);
                    Emit("stun", null, enemy.Position, enemy.Position, stunSeconds, "八阵定身", enemy.Id);
                }
            }
            return kills;
        }

        private void AdvanceStratagemZones(float delta)
        {
            if (stratagemZones.Count == 0 || delta <= 0f) return;
            bool prevSuppress = suppressingStratagemCharge;
            suppressingStratagemCharge = true;
            try
            {
                for (int i = stratagemZones.Count - 1; i >= 0; i--)
                {
                    StratagemZone zone = stratagemZones[i];
                    if (Time >= zone.Until)
                    {
                        stratagemZones.RemoveAt(i);
                        continue;
                    }
                    foreach (EnemyUnit enemy in Enemies.ToArray())
                    {
                        if (enemy.Health <= 0) continue;
                        if (Point2.Distance(enemy.Position, zone.Center) > zone.Radius) continue;
                        if (zone.InterruptHealer && enemy.Definition.Skill == "healer")
                            enemy.NextAbilityAt = Math.Max(enemy.NextAbilityAt, Time + 0.6f);
                        if (zone.SlowFactor > 0f && zone.SlowFactor < 1f)
                        {
                            enemy.SlowFactor = Time < enemy.SlowUntil ? Math.Min(enemy.SlowFactor, zone.SlowFactor) : zone.SlowFactor;
                            enemy.SlowUntil = Math.Max(enemy.SlowUntil, Time + 0.35f);
                        }
                        if (zone.DamagePerSecond > 0f)
                        {
                            float raw = enemy.Definition.IsBoss ? zone.DamagePerSecond * 0.45f * delta : zone.DamagePerSecond * delta;
                            Damage(null, enemy, raw, false);
                        }
                    }
                }
            }
            finally
            {
                suppressingStratagemCharge = prevSuppress;
            }
        }

        private bool ApplyStratagemHit(StratagemDefinition cfg, EnemyUnit enemy)
        {
            if (enemy.Definition.IsBoss)
            {
                float dmg = enemy.MaxHealth * cfg.BossMaxHealthRatio;
                if (modifiers.HasStratagemRefundAndExecute) dmg += enemy.Health * 0.12f;
                float stunDuration = cfg.BossStunSeconds + modifiers.StratagemBossStunAdd;
                enemy.Health = Math.Max(0f, enemy.Health - dmg);
                enemy.StunUntil = Math.Max(enemy.StunUntil, Time + stunDuration);
                OnTacticBossDamaged(enemy);
                Emit("hit", null, enemy.Position, enemy.Position, dmg, "军令重创", enemy.Id);
                Emit("stun", null, enemy.Position, enemy.Position, stunDuration, "军令定身", enemy.Id);
                if (enemy.Health <= 0f) { Kill(enemy); return true; }
                return false;
            }
            if (enemy.Definition.Id == "elite")
            {
                float ratio = cfg.EliteCurrentHealthRatio + (modifiers.HasStratagemRefundAndExecute ? 0.12f : 0f);
                float dmg = enemy.Health * Math.Min(1f, ratio);
                enemy.Health = Math.Max(0f, enemy.Health - dmg);
                Emit("hit", null, enemy.Position, enemy.Position, dmg, "军令破甲", enemy.Id);
                if (enemy.Health <= 0f) { Kill(enemy); return true; }
                return false;
            }
            // 杂兵与盾兵直接击倒（军医同按非精锐非Boss常规兵种处理直接击倒）
            float lethal = enemy.Health;
            enemy.Health = 0f;
            Emit("hit", null, enemy.Position, enemy.Position, lethal, "一令破敌", enemy.Id);
            Kill(enemy);
            return true;
        }

        private static Point2 SampleRoutePoint(RouteDefinition route, float targetDist)
        {
            if (route == null || route.Points.Count == 0) return new Point2();
            float rem = Math.Max(0f, targetDist);
            for (int i = 1; i < route.Points.Count; i++)
            {
                Point2 a = route.Points[i - 1], b = route.Points[i];
                float d = Point2.Distance(a, b);
                if (rem <= d && d > 0.001f)
                {
                    float t = rem / d;
                    return new Point2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                }
                rem -= d;
            }
            return route.Points[route.Points.Count - 1];
        }
    }
}

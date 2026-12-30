using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        public bool IsPvpMode { get; private set; }

        public void EnablePvpMode()
        {
            IsPvpMode = true;
        }

        public string SetPvpHeroAmbush(int slotId, bool ambush)
        {
            if (!IsPvpMode || State != BattleState.Preparation) return "仅 PvP 备战阶段可设置伏兵";
            SlotDefinition slot = level.Slots.Find(x => x.Id == slotId);
            if (slot == null) return "阵位不存在";
            if (ambush && !slot.IsAmbushSpot) return "该阵位不是可设伏林隘点";
            HeroUnit hero = Heroes.Find(x => x.SlotId == slotId);
            if (hero == null) return "该阵位没有守将";
            hero.IsAmbush = ambush;
            hero.IsRevealed = !ambush;
            hero.AmbushStrikeReady = ambush;
            return null;
        }

        public EnemyUnit SpawnPvpEnemy(EnemyDefinition definition, string routeId, float healthScale, float speedScale, int waveNumber)
        {
            if (!IsPvpMode || State != BattleState.Running || definition == null) return null;
            RouteDefinition route = level.Routes.Find(x => x.Id == routeId);
            if (route == null) return null;
            if (waveNumber > CurrentWave) CurrentWave = waveNumber;
            waveActive = true;
            return Spawn(definition, route, healthScale, speedScale, 0f, waveNumber);
        }

        public string TryRelocateHeroInBattle(int fromSlotId, int toSlotId, float maxDistance)
        {
            if (!IsPvpMode || State != BattleState.Running) return "仅 PvP 开战后可执行临阵移防";
            HeroUnit hero = Heroes.Find(x => x.SlotId == fromSlotId);
            if (hero == null) return "来源阵位没有守将";
            if (hero.IsAmbushHidden) return "未现身伏兵不可直接临阵移防";
            SlotDefinition dest = level.Slots.Find(x => x.Id == toSlotId);
            if (dest == null) return "目标阵位不存在";
            if (dest.IsAmbushSpot) return "战中移防仅可调往明面阵位";
            if (Heroes.Exists(x => x.SlotId == toSlotId)) return "目标阵位已有守将";
            if (Point2.Distance(hero.Position, dest.Position) > maxDistance + 0.01f) return "超出临阵移防最大距离";
            Point2 origin = hero.Position;
            hero.SlotId = toSlotId;
            hero.Position = dest.Position;
            Emit("move", hero.Definition.Id, origin, hero.Position, 0f, hero.Definition.Name + "临阵移防");
            return null;
        }

        public void ApplyPvpAmbushBurst(HeroUnit hero, float triggerRadius, float damageMultiplier, float stunSeconds, float bossSlowSeconds)
        {
            if (!IsPvpMode || hero == null) return;
            hero.IsRevealed = true;
            hero.AmbushStrikeReady = false;
            float baseBurst = Power(hero) * Math.Max(1f, damageMultiplier);
            List<EnemyUnit> hitList = Enemies.FindAll(x => x.Health > 0 && !x.Definition.IsScout && Point2.Distance(hero.Position, x.Position) <= triggerRadius);
            for (int i = 0; i < hitList.Count; i++)
            {
                EnemyUnit target = hitList[i];
                Damage(hero, target, baseBurst, false);
                if (target.Health > 0)
                {
                    if (target.Definition.IsBoss)
                    {
                        target.SlowFactor = Time < target.SlowUntil ? Math.Min(target.SlowFactor, 0.55f) : 0.55f;
                        target.SlowUntil = Math.Max(target.SlowUntil, Time + bossSlowSeconds);
                    }
                    else
                    {
                        target.StunUntil = Math.Max(target.StunUntil, Time + stunSeconds);
                    }
                }
            }
            Emit("ambush_triggered", hero.Definition.Id, hero.Position, hero.Position, baseBurst, hero.Definition.Name + "伏兵暴起，中伏破阵");
        }

        public void RevealPvpAmbushWithoutBonus(HeroUnit hero, EnemyUnit scout)
        {
            if (!IsPvpMode || hero == null) return;
            hero.IsRevealed = true;
            hero.AmbushStrikeReady = false;
            Emit("ambush_spotted", hero.Definition.Id, hero.Position, scout != null ? scout.Position : hero.Position, 0f,
                "斥候探出" + hero.Definition.Name + "埋伏，奇袭已破", scout != null ? scout.Id : 0);
        }

        public int ApplyPvpChargeOrder(string routeId, float shieldRatio, float hasteMultiplier, float durationSeconds)
        {
            if (!IsPvpMode || State != BattleState.Running) return 0;
            int affected = 0;
            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyUnit e = Enemies[i];
                if (e.Health <= 0 || e.Route == null || e.Route.Id != routeId) continue;
                float currentShield = Time < e.PvpShieldUntil ? e.PvpShield : 0f;
                e.PvpShield = Math.Max(currentShield, e.MaxHealth * shieldRatio);
                e.PvpShieldUntil = Math.Max(e.PvpShieldUntil, Time + durationSeconds);
                e.PvpChargeHasteUntil = Math.Max(e.PvpChargeHasteUntil, Time + durationSeconds);
                e.PvpChargeHasteFactor = Math.Max(1f, hasteMultiplier);
                affected++;
            }
            Emit("pvp_charge_order", null, new Point2(), new Point2(), affected, "攻方吹响强攻号令");
            return affected;
        }

        public void FinishPvpVictory()
        {
            if (IsPvpMode && State == BattleState.Running) Finish(BattleState.Victory, "守城大捷");
        }

        public bool TrySpendPvpGold(int amount)
        {
            if (!IsPvpMode || amount < 0 || Gold < amount) return false;
            Gold -= amount;
            GoldSpent += amount;
            return true;
        }

        public void AddPvpGold(int amount)
        {
            if (!IsPvpMode || amount <= 0) return;
            Gold += amount;
        }

        public string SetPvpStratagem(StratagemDefinition stratagem)
        {
            if (!IsPvpMode || State != BattleState.Preparation) return "仅 PvP 备战阶段可切换军策";
            if (stratagem == null || !stratagem.Enabled) return "无效的军策配置";
            level.Stratagem = stratagem;
            if (StratagemCharge > StratagemMaxCharge) StratagemCharge = StratagemMaxCharge;
            return null;
        }
    }
}

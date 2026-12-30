using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 只在本地博望演练创建运行时。冷却跟随推演时钟，同名敌我武将各自计时。
    public sealed class BowangTalent
    {
        public readonly string Name;
        public readonly string Tactic;
        public readonly string Rule;
        public readonly float Cooldown;

        private BowangTalent(string name, string tactic, string rule, float cooldown = 0)
        {
            Name = name;
            Tactic = tactic;
            Cooldown = cooldown;
            Rule = rule + (cooldown > 0 ? "　冷却 " + (int)cooldown + " 秒" : "");
        }

        private static readonly Dictionary<string, BowangTalent> entries = new Dictionary<string, BowangTalent>
        {
            { "guan_yu", new BowangTalent("斩将", "斗将胜后再战", "斗将获胜，回复自身 12% 最大兵力，战法立即就绪。") },
            { "zhang_fei", new BowangTalent("断喝", "压制近战出手", "斗将时施展战法，令对手下一次攻击延迟 0.85 秒。", 15) },
            { "zhao_yun", new BowangTalent("七进七出", "解减速后疾退", "交锋中鸣金，解除减速，撤退前 4 秒移速提高 45%。", 15) },
            { "zhuge_liang", new BowangTalent("布阵", "单队速占据点", "独自夺取无人防守的中立或敌方据点时，按两队计算占领速度。") },
            { "hua_tuo", new BowangTalent("急救", "救治濒危友军", "治疗时，为 220 内兵力不足三成的最危急友军额外回复 15% 最大兵力，结阵中再回 15 士气。", 20) },
            { "lv_meng", new BowangTalent("白衣渡江", "斩斥候后留伏", "手动暴起只击中斥候时，斩杀后留在原伏位继续隐匿。", 30) },
            { "zhou_yu", new BowangTalent("引燃", "借敌将烧粮车", "对将战法增伤 25%，并烧掉目标周围 260 范围内最近敌粮车 40% 最大兵力。") },
            { "cao_cao", new BowangTalent("屯田", "夺点补粮", "亲自参与夺下据点，立即为本军补充 35 粮。", 25) },
            { "zhang_liao", new BowangTalent("突袭", "突袭敌营或粮车", "直接攻击敌营或粮车时，打出一次双倍伤害。", 18) },
            { "xu_chu", new BowangTalent("护主", "替友军挡战法", "与 220 内友军结阵，近战损失减 60%，斗将对骑增伤 40%。替 150 内友军分担 40% 战法主伤。", 6) },
            { "lv_bu", new BowangTalent("无双", "受夹击可突围", "受夹击时对敌将伤害提高 15%，仍可鸣金撤退。") },
            { "huang_zhong", new BowangTalent("穿杨", "优先狙击残兵", "战法优先狙击射程内兵力比例最低且不足四成的敌将，伤害提高 20%。") }
        };

        public static BowangTalent Find(string id)
        {
            BowangTalent value;
            return id != null && entries.TryGetValue(id, out value) ? value : null;
        }

        public static bool CanBreakOut(string id) { return id == "lv_bu"; }
    }

    public sealed class BowangTalentState
    {
        public readonly BowangTalent Talent;
        public int Count { get; private set; }
        public float LastAt { get; private set; }
        public float ReadyAt { get; private set; }

        private BowangTalentState(BowangTalent talent) { Talent = talent; }

        public static BowangTalentState Create(string id)
        {
            var talent = BowangTalent.Find(id);
            return talent == null ? null : new BowangTalentState(talent);
        }

        public bool Trigger(float now)
        {
            if (now < ReadyAt) return false;
            Count++;
            LastAt = now;
            ReadyAt = now + Talent.Cooldown;
            return true;
        }
    }

    public sealed partial class PvpCampaignSession
    {
        private static bool HasTalent(CampaignSquadRuntime sq, string hero)
        {
            return sq.DrillTalent != null && sq.Profile.HeroId == hero;
        }

        private static bool CanSupport(CampaignSquadRuntime friend, CampaignSquadRuntime unit, float radius)
        {
            return friend != unit && friend.Side == unit.Side && friend.Health > 0 && friend.Morale > 0 &&
                friend.State != SquadState.InCamp && friend.State != SquadState.Recovering &&
                friend.State != SquadState.AmbushHidden && friend.State != SquadState.AmbushPrep &&
                Point2.Distance(friend.Position, unit.Position) <= radius;
        }

        private void FirstAid(CampaignSquadRuntime healer)
        {
            if (!HasTalent(healer, "hua_tuo") || healer.Health <= 0 || healer.Morale <= 0 ||
                healer.State == SquadState.AmbushPrep || healer.DrillTalent.ReadyAt > state.MatchTime) return;
            CampaignSquadRuntime patient = null;
            float lowest = .3f;
            foreach (var ally in state.Squads)
            {
                if (!CanSupport(ally, healer, 220)) continue;
                float ratio = ally.Health / ally.Profile.MaxHealth;
                if (ratio < lowest) { lowest = ratio; patient = ally; }
            }
            if (patient == null) return;
            healer.DrillTalent.Trigger(state.MatchTime);
            patient.Health += .15f * patient.Profile.MaxHealth;
            patient.DrillAidPending = true;
        }

        // 许褚与友军结阵，抵挡近战。断粮、夹击和远攻都可破阵。
        public bool HasShieldLine(CampaignSquadRuntime defender)
        {
            if (drillMarches == null || defender == null || defender.Flanked || defender.State == SquadState.Retreating ||
                defender.State == SquadState.InCamp || defender.State == SquadState.Recovering ||
                defender.State == SquadState.AmbushHidden || defender.State == SquadState.AmbushPrep ||
                defender.OutOfSupplyElapsed >= PvpBowangDrill.HungryAfter) return false;
            foreach (var ally in state.Squads)
            {
                if (ally.State == SquadState.Retreating || ally.Flanked ||
                    ally.OutOfSupplyElapsed >= PvpBowangDrill.HungryAfter ||
                    !(HasTalent(ally, "xu_chu") || HasTalent(defender, "xu_chu"))) continue;
                if (CanSupport(ally, defender, 220)) return true;
            }
            return false;
        }

        // 只分摊主目标的最终战法伤害，不递归触发，不减少原有范围伤害。
        private void ProtectAlly(CampaignSquadRuntime victim, ref float damage)
        {
            foreach (var guard in state.Squads)
            {
                if (!HasTalent(guard, "xu_chu") || guard.State == SquadState.Retreating ||
                    guard.Health <= 1 || !CanSupport(guard, victim, 150) || !guard.DrillTalent.Trigger(state.MatchTime)) continue;
                float share = Math.Min(guard.Health - 1, damage * .4f);
                guard.Health -= share;
                damage -= share;
                return;
            }
        }

        private void BurnConvoy(CampaignSquadRuntime attacker, CampaignSquadRuntime victim)
        {
            var cart = FindNearestEnemyConvoy(victim, victim.Side, 260);
            if (cart == null || cart.Health <= 0 || cart.MaxHealth <= 0) return;
            attacker.DrillTalent.Trigger(state.MatchTime);
            float loss = Math.Min(cart.Health, cart.MaxHealth * .4f);
            cart.Health -= loss;
            attacker.DamageDealt += loss;
            if (cart.Health > 0) return;
            cart.Alive = false;
            HandleConvoyRaided(attacker.Side, victim.Side, cart.Position);
        }

        private void TalentOnCapture(CampaignNodeDef node, CampaignSide owner)
        {
            foreach (var sq in state.Squads)
            {
                if (sq.Side != owner || !HasTalent(sq, "cao_cao") || !Participates(sq, node) ||
                    !sq.DrillTalent.Trigger(state.MatchTime)) continue;
                if (owner == CampaignSide.West) state.WestFood += 35;
                else state.EastFood += 35;
                break;
            }
        }

        private bool Participates(CampaignSquadRuntime sq, CampaignNodeDef node)
        {
            return sq != null && sq.State != SquadState.InCamp && sq.State != SquadState.Recovering &&
                sq.State != SquadState.AmbushHidden && sq.State != SquadState.Retreating &&
                GetLogicalDistanceToNode(sq.Position, sq.CurrentNodeId, sq.CurrentEdgeId, sq.EdgeFromNodeId,
                    sq.EdgeProgress, node.Id) <= 115f;
        }
    }
}

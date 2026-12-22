using System;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        // 首领先预警再施法，支援兵间歇触发，均使用模拟时钟，不消费抽卡随机流。
        private void PrepareRc6Enemy(EnemyUnit e)
        {
            e.NextAbilityAt = Time + (e.Definition.IsBoss ? .45f : 1.5f + e.Id%5*.22f);
            if (IsV2Rc7) PrepareRc7Enemy(e);
        }

        private bool Rc6Revive(EnemyUnit e)
        {
            if (IsV2Rc7) return Rc7Revive(e);
            if (!IsV2Rc6 || e.Definition.Id!="boss_meng_huo" || e.V2Revived) return false;
            e.V2Revived=true;
            e.Health=e.MaxHealth*.35f;
            e.HasteUntil=Time+1.4f;
            Emit("boss_phase",null,e.Position,e.Position,e.Health,"孟获再起",e.Id);
            return true;
        }

        private float Rc6MarchFactor(EnemyUnit e)
        {
            string id=e.Definition.Id;
            if (id=="boss_wen_chou") return 1f+.48f*(1-e.Health/e.MaxHealth);
            if (id=="boss_lv_bu" && e.Enraged) return 1.16f;
            return 1f;
        }

        private void AdvanceRc6Skill(EnemyUnit e)
        {
            if (IsV2Rc7)
            {
                AdvanceRc7Enemy(e);
                if (e.Definition.IsBoss) return;
            }
            if (Time<e.NextAbilityAt) return;
            string id=e.Definition.Id;
            if (!e.Definition.IsBoss)
            {
                e.NextAbilityAt=Time+5.5f;
                switch (id)
                {
                    case "archer": e.HasteUntil=Time+.38f; break;
                    case "cavalry": e.HasteUntil=Time+.66f; break;
                    case "armored_cavalry": e.HasteUntil=Time+1.15f; break;
                    case "healer": case "war_drummer": case "standard_bearer": case "talisman_adept":
                        SupportRc6(e); break;
                    default: e.NextAbilityAt=float.MaxValue; break;
                }
                return;
            }
            if (id=="boss_meng_huo") { e.NextAbilityAt=float.MaxValue; return; }
            if (e.WarningUntil==0)
            {
                e.NextAbilityAt=e.WarningUntil=Time+1.1f;
                Emit("boss_warning",null,e.Position,e.Position,1.1f,e.Definition.Name+"将施展"+e.Definition.Skill,e.Id);
                return;
            }
            e.WarningUntil=0;
            e.NextAbilityAt=Time+(e.Enraged ? 5.5f : 7f);
            switch (id)
            {
                case "boss_zhang_liao": e.HasteUntil=Time+2.3f; break;
                case "boss_lv_bu": e.HasteUntil=Time+(e.Enraged ? 4f : 2.2f); break;
                case "boss_guan_yu": e.HasteUntil=Time+3.2f; break;
                case "boss_hua_xiong":
                    e.HasteUntil=Time+1f+Math.Min(2.5f,e.V2RageHits*.24f);
                    e.V2RageHits=0;
                    break;
                case "boss_wen_chou": e.HasteUntil=Time+.75f; break;
                case "boss_yan_liang": e.V2Shield=e.MaxHealth*.14f; break;
                case "boss_xu_chu": e.V2Shield=e.MaxHealth*.20f; break;
                case "boss_dong_zhuo": e.Health=Math.Min(e.MaxHealth,e.Health+e.MaxHealth*.11f); break;
                case "boss_zhang_jiao":
                    // 援兵按本波强度生成，避免沿用战役固定血量。
                    for (int i=1;i<=2;i++)
                        Spawn(EndlessV2Enemies.Get("infantry"),e.Route,e.MaxHealth/175f*.078f,
                            e.MoveSpeed/53f,Math.Max(0,e.Travelled-45*i),e.SpawnWave);
                    break;
                case "boss_sima_yi":
                    foreach (int h in Endless.Roster) readyEndless[h]=Math.Max(Time,readyEndless[h])+.55f;
                    break;
                case "boss_gao_shun": case "boss_cao_cao": case "boss_yuan_shao":
                    SupportRc6(e); break;
            }
            Emit("notice",null,e.Position,e.Position,0,e.Definition.Name+"施展"+e.Definition.Skill,e.Id);
        }

        private void SupportRc6(EnemyUnit source)
        {
            string id=source.Definition.Id;
            float radius=source.Definition.IsBoss ? 210f : 135f;
            var affected = IsV2Rc7 ? new System.Collections.Generic.List<EnemyUnit>() : null;
            foreach (EnemyUnit ally in Enemies)
            {
                if (ally==source || ally.Health<=0 || ally.Definition.IsBoss ||
                    Point2.Distance(ally.Position,source.Position)>radius) continue;
                switch(id)
                {
                    case "healer": ally.Health=Math.Min(ally.MaxHealth,ally.Health+ally.MaxHealth*.065f); break;
                    case "war_drummer": case "boss_yuan_shao":
                        ally.HasteUntil=Math.Max(ally.HasteUntil,Time+(id=="war_drummer"?.55f:1.05f)); break;
                    case "talisman_adept": ally.V2Shield=Math.Max(ally.V2Shield,.085f*ally.MaxHealth); break;
                    default: ally.V2GuardUntil=Math.Max(ally.V2GuardUntil,Time+(id=="standard_bearer"?1.7f:3f)); break;
                }
                if (affected != null) affected.Add(ally);
            }
            if (affected != null && affected.Count > 0) EmitRc7Threat("rc7_support", source, 0f, affected.ToArray());
        }

        private static bool Rc6ResistsControl(EnemyUnit e)
        {
            return e.Definition.Id=="formation_guard" || e.Definition.Id=="elite";
        }
    }
}

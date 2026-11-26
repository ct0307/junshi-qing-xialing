using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class MapStrategyTests
{
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    private static double Coverage(RouteDefinition route, Point2 origin, float radius)
    {
        double total=0,covered=0;
        for(int i=1;i<route.Points.Count;i++) {
            Point2 a=route.Points[i-1],b=route.Points[i];
            double dx=b.X-a.X,dy=b.Y-a.Y, square=dx*dx+dy*dy, length=Math.Sqrt(square);
            total+=length;
            if(square<.0001) continue;
            double projection=((origin.X-a.X)*dx+(origin.Y-a.Y)*dy)/square;
            double px=a.X+projection*dx-origin.X,py=a.Y+projection*dy-origin.Y;
            double remaining=radius*radius-px*px-py*py;
            if(remaining<=0) continue;
            double half=Math.Sqrt(remaining/square),from=Math.Max(0,projection-half),to=Math.Min(1,projection+half);
            if(to>from) covered+=(to-from)*length;
        }
        return covered/Math.Max(1,total);
    }
    private static object Simulate(GameDatabase db,LevelDefinition level,int speed,bool early,bool alternative,out bool normalPass)
    {
        var roster=new List<string>(level.RecommendedRoster);
        if(alternative) {
            var forbidden=new HashSet<string>(level.BossHeroIds);
            var ids=new[]{"zhao_yun","zhou_yu","zhuge_liang","huang_zhong","lv_bu","guan_yu","zhang_fei","xun_yu","lu_su","sun_shangxiang","lu_xun","guo_jia","taishi_ci"};
            roster=ids.Where(id=>!forbidden.Contains(id)).Take(10).ToList();
        }
        var battle=new BattleSession(db,level,roster,true);
        battle.SetSpeed(speed);
        var scores=new Dictionary<string,double[][]>();
        foreach(string id in roster) {
            float range=BattleSession.GetMaximumRange(db.FindHero(id),1);
            scores[id]=level.Slots.Select(s=>level.Routes.Select(r=>Coverage(r,s.Position,range)).ToArray()).ToArray();
        }
        var casts=new Dictionary<string,int>();var attacks=new HashSet<string>();
        int rewards=0,supply=0,spent=0;
        for(int step=0;step<6000 && (battle.State==BattleState.Preparation || battle.State==BattleState.Running);step++) {
            foreach(string id in roster) {
                if(early && battle.Heroes.Count==2 && battle.Heroes.Any(h=>h.Level==1)) break;
                HeroDefinition hero=db.FindHero(id);
                if(battle.IsRecruited(id) || battle.Gold<hero.Cost) continue;
                int best=-1;double bestScore=-1;
                double[] defended=level.Routes.Select(r=>battle.Heroes.Sum(h=>Coverage(r,h.Position,BattleSession.GetMaximumRange(h.Definition,h.Level))*.6)).ToArray();
                for(int i=0;i<level.Slots.Count;i++) {
                    SlotDefinition slot=level.Slots[i];
                    if(!DeploymentRules.IsAvailable(level,slot.Position,battle.Heroes,-1)) continue;
                    double score=0;
                    for(int r=0;r<defended.Length;r++) score+=scores[id][i][r]/(.18+defended[r]);
                    if(hero.Skill=="assist" || hero.Skill=="buff")
                        score*=1+battle.Heroes.Count(h=>Point2.Distance(h.Position,slot.Position)<hero.Range)*.3;
                    if(score>bestScore) {bestScore=score;best=i;}
                }
                if(best>=0) {
                    string error=battle.TryRecruit(id,level.Slots[best].Id);
                    if(error!=null) throw new Exception(error);
                    spent+=hero.Cost;
                }
            }
            if(early && battle.Heroes.Count>=2)
                foreach(HeroUnit hero in battle.Heroes.Take(2).OrderBy(h=>h.Level))
                    if(hero.Level==1 && battle.Gold>=battle.GetUpgradeCost(hero.SlotId)) {
                        int cost=battle.GetUpgradeCost(hero.SlotId);if(battle.TryUpgrade(hero.SlotId)!=null)throw new Exception("提前升级失败");spent+=cost;
                    }
            if(battle.Heroes.Count==roster.Count)
                foreach(HeroUnit hero in battle.Heroes.OrderBy(h=>h.Level))
                    if(hero.Level<3 && battle.Gold>=battle.GetUpgradeCost(hero.SlotId)) {
                        int cost=battle.GetUpgradeCost(hero.SlotId);if(battle.TryUpgrade(hero.SlotId)!=null)throw new Exception("升级失败");spent+=cost;
                    }
            if(battle.State==BattleState.Preparation) battle.Start();
            battle.Tick(.25f);
            foreach(BattleEvent e in battle.DrainEvents()) {
                if(e.Kind=="kill") rewards+=(int)e.Amount;
                if(e.Kind=="notice" && e.Text.StartsWith("鲁肃补给军饷",StringComparison.Ordinal)) supply+=(int)e.Amount;
                if(e.Kind=="skill_cast") { if(!casts.ContainsKey(e.HeroId)) casts[e.HeroId]=0;casts[e.HeroId]++; }
                if(e.Kind=="attack" || e.Kind=="basic_attack") attacks.Add(e.HeroId??"");
            }
            // 按实际已消费固定步重建收入，不能用舍入后的float MarchTime在整数边界推断。
            long consumedSteps=(long)Math.Round(battle.RaceElapsedSeconds*30);
            int income=(int)Math.Floor(consumedSteps*(double)(float)((1.0/30.0)*speed)*level.IncomePerSecond+.00001);
            if(level.InitialGold+income+rewards+supply-spent!=battle.Gold) throw new Exception(string.Format("经济账本不守恒：{0} speed={1} alt={2} step={3} march={4:R} income={5} rewards={6} supply={7} spent={8} actual={9}",level.Id,speed,alternative,step,battle.MarchTime,income,rewards,supply,spent,battle.Gold));
        }
        bool eligible=battle.IsRaceEligible;
        normalPass=speed==1 && eligible && battle.State==BattleState.Victory && battle.LeakedCount==0 &&
            battle.CastleHealth==level.CastleMaxHealth && battle.Heroes.Count==roster.Count;
        Console.WriteLine("{0},speed={1},early={2},alternative={3},{4},boss={5}/{6},time={7:F1},castle={8},leaks={9},deployed={10}",
            level.Id,speed,early,alternative,battle.State,battle.DefeatedBossCount,battle.ExpectedBossCount,battle.Time,battle.CastleHealth,battle.LeakedCount,battle.Heroes.Count);
        return new { Level=level.Id,Speed=speed,EarlyUpgrade=early,AlternativeRoster=alternative,State=battle.State.ToString(),
            Eligible=eligible,Time=battle.RaceElapsedSeconds,Castle=battle.CastleHealth,Leaks=battle.LeakedCount,
            Bosses=battle.DefeatedBossCount,ExpectedBosses=battle.ExpectedBossCount,Gold=battle.Gold,Spent=spent,
            Heroes=battle.Heroes.Select(h=>new{Id=h.Definition.Id,h.SlotId,h.Position,h.Level,Fired=attacks.Contains(h.Definition.Id)}).ToArray(),Casts=casts,Actions=battle.GetRaceSnapshot().Actions };
    }
    public static int Main(string[] args)
    {
        try {
            GameDatabase db=Json.Deserialize<GameDatabase>(File.ReadAllText(args[0]));
            var results=new List<object>();
            int normalPassed=0;
            foreach(LevelDefinition level in db.Levels)
                foreach(bool alternative in new[]{false,true})
                    foreach(int speed in new[]{1,2,3}) {
                        bool normalPass;
                        results.Add(Simulate(db,level,speed,false,alternative,out normalPass));
                        if(normalPass) normalPassed++;
                    }
            File.WriteAllText(args[1],Json.Serialize(results));
            if(normalPassed!=db.Levels.Count*2) throw new Exception("各关两套常速阵容必须满编、全Boss击退且无漏兵；实际通过："+normalPassed);
            Console.WriteLine("正常资源30局策略与每步经济对账已完成；胜败明细见JSON。");
            return 0;
        } catch(Exception e) {Console.Error.WriteLine(e);return 1;}
    }
}

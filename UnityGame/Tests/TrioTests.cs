using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class TrioTests
{
    private static void Check(bool ok,string label) {if(!ok){Console.WriteLine("FAIL "+label);throw new Exception(label);}}
    private sealed class TrioWaveRow
    {
        public int Wave, Castle, Funds, Leaks, Tempers; public int[] Levels, Arts; public double[] Damage; public float Time;
    }
    // 自动研习：在可负担的候选中取最便宜的一张，保证不囤积军功、不跳过秘传。
    private static void BuyAffordable(BattleSession s,int choice)
    {
        var d=s.Trio;int pick=-1,best=int.MaxValue;
        foreach(int id in d.Offers)
        {
            int cost=d.Cost(id);
            if(cost<=d.Funds && cost<best){best=cost;pick=id;}
        }
        if(pick<0) return;
        Check(d.Buy(pick),"买牌");
        if(d.Pending>=0) Check(!d.Choose(3) && d.Choose(choice),"觉醒");
    }

    // 长局回归：沿用满编自动策略（尽早随机招满三人，余钱按最便宜可负担候选研习），每 6 波取一次快照。
    private static void RunFullRoster(JavaScriptSerializer js, GameDatabase db, string template, int i)
    {
        int h=i%3, choice=(i/3)%2+1;
        var s=BattleSession.CreateTrio(db,js.Deserialize<LevelDefinition>(template),i+1);
        var d=s.Trio;
        Check(s.HireTrio(h),"长局主将");
        s.Start();
        var rows=new List<TrioWaveRow>();
        double[] lastDamage=new double[3];
        float firstFull=-1, allStd=-1, allArts=-1, firstLeakTime=-1;
        int firstLeak=-1, lastLeaks=0, nextWave=6;
        var artKinds=new HashSet<string>();
        for(int step=0;step<15005 && s.State==BattleState.Running;step++)
        {
            if(d.Guests.Count>0 && d.Funds>=d.Price) Check(s.HireTrio(d.Guests[0]),"长局增援");
            else if(d.Guests.Count==0) BuyAffordable(s,choice);
            s.Tick(.1f);
            foreach(var e in s.DrainEvents())
            {
                if(e.Kind=="trio_crescent" || e.Kind=="trio_wanyue" || e.Kind=="trio_petal" || e.Kind=="trio_cross" || e.Kind=="trio_wave" || e.Kind=="trio_spark" || e.Kind=="trio_chain")
                    artKinds.Add(e.Kind);
            }
            if(firstFull<0 && d.Guests.Count==0) firstFull=s.Time;
            if(allStd<0 && d.Level[0]==15 && d.Level[1]==15 && d.Level[2]==15) allStd=s.Time;
            if(allArts<0 && d.Arts.All(x=>x==2)) allArts=s.Time;
            if(s.LeakedCount>lastLeaks)
            {
                if(firstLeak<0){firstLeak=s.CurrentWave;firstLeakTime=s.Time;}
                lastLeaks=s.LeakedCount;
            }
            if(s.CurrentWave>=nextWave || s.State!=BattleState.Running)
            {
                var row=new TrioWaveRow { Wave=s.CurrentWave, Castle=s.CastleHealth, Funds=d.Funds, Time=s.Time,
                    Levels=(int[])d.Level.Clone(), Arts=(int[])d.Arts.Clone(), Tempers=d.Tempers[0]+d.Tempers[1]+d.Tempers[2],
                    Leaks=s.LeakedCount, Damage=new double[3] };
                for(int k=0;k<3;k++){row.Damage[k]=s.TrioDamage[k]-lastDamage[k];lastDamage[k]=s.TrioDamage[k];}
                rows.Add(row);
                while(nextWave<=s.CurrentWave) nextWave+=6;
                if(s.State!=BattleState.Running) break;
            }
        }
        Console.WriteLine("long run={0} seed={1} wave={2} time={3:F1} castle={4} kills={5} leaks={6} funds={7} std={8} arts={9} tempers={10} firstFull={11:F1} allStd={12:F1} allArts={13:F1} firstLeak={14}@{15:F1} end={16}",
            i,i+1,s.CurrentWave,s.Time,s.CastleHealth,s.DefeatedCount,s.LeakedCount,d.Funds,string.Join(",",d.Level),string.Join("",d.Arts),
            string.Join("/",d.Tempers),firstFull,allStd,allArts,firstLeak,firstLeakTime,s.State);
        Console.WriteLine("  wave  time castle funds levels arts tempers dmgDelta(关/赵/周)  leaks");
        foreach(var r in rows)
            Console.WriteLine("  {0,4} {1,6:F1} {2,3} {3,5} {4,2}/{5,2}/{6,2} {7} T{8,2}  +{9,8:F0}/{10,8:F0}/{11,8:F0}  L{12}",
                r.Wave,r.Time,r.Castle,r.Funds,r.Levels[0],r.Levels[1],r.Levels[2],string.Join("",r.Arts),r.Tempers,r.Damage[0],r.Damage[1],r.Damage[2],r.Leaks);
        Check(firstFull>0 && firstFull<60,"三人满编过慢");
        Check(allStd>0 && allStd<420,"强化满阶过慢");
        Check(allArts>0 && allArts<480,"秘传满阶过慢");
        Check(rows.Where(r=>r.Wave<=18).All(r=>r.Leaks==0 && r.Castle==30),"前18波出现漏怪");
        Check(firstLeak>18 && firstLeak>=60,"后期漏怪拐点过早");
        Check(s.State==BattleState.Defeat && s.CastleHealth==0,"长局未城破");
        Check(s.Time>=950 && s.Time<=1500,"后期城破时长失准");
        Check(s.CurrentWave>=80,"后期城破波次过少");
        Check(d.Funds<800,"军功持续消耗不足");
        Check(d.Level.All(x=>x==15),"满编未强化满阶");
        Check(d.Arts.All(x=>x==2),"秘传未全数觉醒");
        Check(d.Tempers.All(x=>x>=8),"将魂淬炼未持续消耗");
        Check(artKinds.Count==7,"秘传形态未全部触发");
        Check(s.TrioKills.Sum()==s.DefeatedCount && d.Roster.All(x=>s.TrioDamage[x]>0),"长局战绩归属");
    }

    // 秘传两阶对照：满编满阶同种子跑 90 秒，比较初悟与化境的形态事件差异。
    private static Dictionary<string,int> ArtBench(JavaScriptSerializer js, GameDatabase db, string template, int seed, int stage)
    {
        var s=BattleSession.CreateTrio(db,js.Deserialize<LevelDefinition>(template),seed);
        var d=s.Trio; d.Earn(5000);
        while(d.Guests.Count>0) Check(s.HireTrio(d.Guests[0]),"秘传对照招募");
        for(int h=0;h<3;h++)
        {
            d.Level[h]=15;d.Awaken[h]=1;
            for(int k=0;k<9;k++) d.Counts[h*9+k]=k<3?3:1;
            for(int k=0;k<3;k++) d.Arts[h*3+k]=stage;
        }
        var counts=new Dictionary<string,int>();
        s.Start();
        for(int step=0;step<2400 && s.State==BattleState.Running;step++)
        {
            s.Tick(.1f);
            foreach(var e in s.DrainEvents())
            {
                string key=e.Kind=="trio_blast"?"blast:"+e.Text:e.Kind;
                if(key=="trio_crescent" || key=="trio_wanyue" || key=="trio_petal" || key=="trio_cross" || key=="trio_wave" || key=="trio_spark" || key=="trio_chain" || key=="blast:破军" || key=="blast:印爆" || key=="blast:火环")
                {
                    int n; counts.TryGetValue(key,out n); counts[key]=n+1;
                }
            }
        }
        return counts;
    }
    private static int CountOf(Dictionary<string,int> map,string key) { int n; map.TryGetValue(key,out n); return n; }

    public static void Main()
    {
        var js=new JavaScriptSerializer { MaxJsonLength=10000000 };
        var db=js.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
        string src=js.Serialize(db.FindLevel("huangjin"));
        for(int h=0;h<3;h++)
        {
            var recruits=new HashSet<int>();
            for(int seed=0;seed<100;seed++)
            {
                var trial=new TrioDraft(seed);
                Check(trial.Hire(h),"自选首将");
                var action=new[]{new[]{3,6},new[]{12,13,14},new[]{24,25,26}}[h];
                Check(trial.Offers.Intersect(action).Any(),"首轮动作");
                Check(trial.Offers.All(x=>x<TrioDraft.StandardCount),"未觉醒出现秘传");
                int next=trial.Guests[0];
                Check(!trial.Hire(trial.Guests[1]) && trial.Funds==100,"不可指定援将");
                Check(trial.Refresh() && trial.Guests[0]==next && trial.Offers.Intersect(action).Any(),"重抽保留援将与动作");
                Check(!trial.Hire(next) && trial.Funds==80,"军功不足");
                trial.Earn(20);
                Check(trial.Hire(next) && trial.Funds==0 && trial.Price==150,"随机援将");
                recruits.Add(next);
            }
            Check(recruits.Count==2,"随机覆盖两位援将");
            Check(TrioDraft.ArtId(h,0,1)==27+h*6 && TrioDraft.ArtId(h,2,2)==27+h*6+5,"秘传编号");
        }
        Check(TrioDraft.Names.Length==3 && TrioDraft.ArtNames.Length==9 && TrioDraft.ArtDetail.Length==18,"秘传文案数量");
        var card = new TrioDraft(1); card.Hire(0);
        Check(card.Cost(0)==100 && card.Cost(TrioDraft.ArtId(0,0,1))==150 && card.Cost(TrioDraft.ArtId(0,0,2))==230 && card.Cost(TrioDraft.TemperBaseId)==100,"秘传与淬炼定价");
        Check(card.ItemName(0)=="长虹" && card.ItemName(TrioDraft.ArtId(0,0,1))=="秘传·拖刀·偃月" && card.ItemName(TrioDraft.TemperBaseId)=="将魂·关羽","秘传命名");
        // 觉醒后的抽牌必然保留一个秘传/淬炼位。
        for(int seed=0;seed<30;seed++)
        {
            var trial=new TrioDraft(seed);trial.Hire(0);
            for(int guard=0;guard<80 && trial.Awaken[0]==0;guard++)
            {
                if(trial.Pending>=0){Check(trial.Choose(seed%2+1),"开觉醒");break;}
                int pick=-1;
                if(trial.Funds>=100) foreach(int id in trial.Offers) if(trial.Cost(id)<=trial.Funds){pick=id;break;}
                if(pick>=0) Check(trial.Buy(pick),"觉醒前研习");
                trial.Earn(20);
            }
            Check(trial.Awaken[0]>0,"未觉醒");
            trial.Earn(200);
            Check(trial.Refresh() && trial.Offers.Exists(x=>x>=TrioDraft.StandardCount),"觉醒后未保底秘传");
        }
        var refLevel=js.Deserialize<LevelDefinition>(src);
        for(int i=0;i<15;i++)
        {
            int h=i%3;
            var s=BattleSession.CreateTrio(db,js.Deserialize<LevelDefinition>(src),i+1);
            var d=s.Trio;
            Check(s.HireTrio(h) && !s.HireTrio(h) && d.Funds==100 && d.Offers.Count==3 && d.Offers.Distinct().Count()==3,"招募");
            Check(d.Offers.All(x=>x/9==h) && !d.Buy(100) && d.Funds==100,"首抽");
            s.Start();
            s.SetPaused(true);s.Tick(1);Check(s.Time==0,"暂停");s.SetPaused(false);
            var effects=new HashSet<string>();
            var blasts=new HashSet<string>();
            int cleaves=0,dashes=0,surges=0,maxSegment=0,finishes=0,chainFinishes=0;
            for(int j=0;j<4500 && s.State==BattleState.Running;j++)
            {
                if(i>=6 && i<12 && d.Guests.Count>0 && d.Funds>=d.Price) Check(s.HireTrio(d.Guests[0]),"增援");
                if(i<12 && (i<6 || d.Guests.Count==0)) BuyAffordable(s,(i/3)%2+1);
                if(j==70) s.FocusPoint=new Point2(600,255);
                if(j==79) s.FocusPoint=null;
                s.Tick(.1f);
                foreach(var e in s.DrainEvents())
                {
                    effects.Add(e.Kind);
                    if(e.Kind=="trio_blast") blasts.Add(e.Text);
                    if(e.Kind=="trio_cleave"){cleaves++;Check(e.AttackSequenceId>=2 && e.AttackSequenceId<=3,"续刀上限");}
                    if(e.Kind=="trio_dash"){dashes++;Check(e.AttackSequenceId>=2 && e.AttackSequenceId<=7,"连突上限");maxSegment=Math.Max(maxSegment,e.AttackSequenceId);}
                    if(e.Kind=="trio_surge"){surges++;Check(e.HeroId=="zhou_yu" && d.Awaken[2]==1,"火浪归属");}
                    if(e.Kind=="trio_finish"){
                        finishes++;Check(e.Amount>=3,"击破播报");
                        if(e.Text=="cleave" || e.Text=="surge" || e.Text=="dash") chainFinishes++;
                    }
                    if(e.Kind=="hit") Check(TrioDraft.Ids.Contains(e.HeroId),"命中归属");
                }
                Check(s.Fires.Count<=6 && d.Funds>=0,"上限");
            }
            Console.WriteLine("run={0} wave={1} kills={2} leaks={3} time={4:F1} ranks={5} aw={6} arts={7} tempers={8} funds={9} hp={10}",i,s.CurrentWave,s.DefeatedCount,s.LeakedCount,s.Time,string.Join(",",d.Level),string.Join(",",d.Awaken),string.Join("",d.Arts),string.Join("/",d.Tempers),d.Funds,s.CastleHealth);
            Check(effects.Contains("trio_cast") && effects.Contains(new[]{"trio_cut","trio_spear","trio_ember"}[h]),"攻击事件");
            if(i<12) Check(d.Awaken[h]>0,"未达觉醒");
            Check(s.TrioKills.Sum()==s.DefeatedCount && d.Roster.All(x=>s.TrioDamage[x]>0),"战绩归属");
            if(i==0){Check(effects.Contains("trio_cleave"),"青龙续斩");Check(blasts.Contains("龙震"),"青龙三段龙震");}
            if(i==1){Check(effects.Contains("trio_mark"),"回龙枪印");Check(blasts.Contains("枪印溅射"),"回龙枪印溅射");}
            if(i==2){Check(surges>0,"烈火封江");Check(blasts.Contains("落火"),"落火迸发");}
            if(i==3){Check(effects.Contains("trio_back"),"单刀追击");Check(blasts.Contains("刀气"),"单刀刀气外放");}
            if(i==4){Check(maxSegment==7,"七进七出续突");Check(blasts.Contains("七进"),"七进收枪爆裂");}
            if(i==5)Check(blasts.Contains("爆燃"),"赤壁爆燃");
            if(i<6)Console.WriteLine("cleave={0} dash={1} max={2} surge={3} finish={4} chainFinish={5}",cleaves,dashes,maxSegment,surges,finishes,chainFinishes);
            if(i==0 || i==2 || i==4)Check(chainFinishes>0,"觉醒动作击破播报");
        }
        var art1=ArtBench(js,db,src,21,1);
        var art2=ArtBench(js,db,src,21,2);
        Console.WriteLine("art bench stage1: crescent={0} wanyue={1} petal={2} cross={3} wave={4} spark={5} chain={6} pojun={7} yinbao={8} ring={9}",
            CountOf(art1,"trio_crescent"),CountOf(art1,"trio_wanyue"),CountOf(art1,"trio_petal"),CountOf(art1,"trio_cross"),CountOf(art1,"trio_wave"),CountOf(art1,"trio_spark"),CountOf(art1,"trio_chain"),CountOf(art1,"blast:破军"),CountOf(art1,"blast:印爆"),CountOf(art1,"blast:火环"));
        Console.WriteLine("art bench stage2: crescent={0} wanyue={1} petal={2} cross={3} wave={4} spark={5} chain={6} pojun={7} yinbao={8} ring={9}",
            CountOf(art2,"trio_crescent"),CountOf(art2,"trio_wanyue"),CountOf(art2,"trio_petal"),CountOf(art2,"trio_cross"),CountOf(art2,"trio_wave"),CountOf(art2,"trio_spark"),CountOf(art2,"trio_chain"),CountOf(art2,"blast:破军"),CountOf(art2,"blast:印爆"),CountOf(art2,"blast:火环"));
        Check(CountOf(art1,"trio_crescent")>0 && CountOf(art2,"trio_crescent")>CountOf(art1,"trio_crescent"),"拖刀刀罡折返质变");
        Check(CountOf(art1,"trio_wanyue")>0 && CountOf(art2,"trio_wanyue")>CountOf(art1,"trio_wanyue"),"武圣六层质变");
        Check(CountOf(art1,"trio_petal")>0 && CountOf(art2,"trio_petal")>CountOf(art1,"trio_petal"),"游龙四向枪花质变");
        Check(CountOf(art1,"blast:破军")>0 && CountOf(art2,"blast:破军")>CountOf(art1,"blast:破军"),"破军两印质变");
        Check(CountOf(art1,"trio_cross")>0 && CountOf(art2,"trio_cross")>0 && CountOf(art1,"trio_wave")==0 && CountOf(art2,"trio_wave")>0,"断浪双龙质变");
        Check(CountOf(art1,"blast:印爆")>0 && CountOf(art2,"blast:印爆")>0,"回风印爆触发");
        Check(CountOf(art1,"trio_spark")>0 && CountOf(art2,"trio_spark")>CountOf(art1,"trio_spark"),"天火双飞火质变");
        Check(CountOf(art1,"trio_chain")>0 && CountOf(art2,"trio_chain")>0,"连舟火链触发");
        Check(CountOf(art1,"blast:火环")>0 && CountOf(art2,"blast:火环")>CountOf(art1,"blast:火环"),"赤焰火环加速质变");
        for(int i=6;i<12;i++) RunFullRoster(js,db,src,i);
        var finalLevel=db.FindLevel("huangjin");
        // JavaScriptSerializer 属性顺序不保证稳定，逐项核对战役关卡关键字段未被演武改写。
        Check(finalLevel.Id==refLevel.Id && finalLevel.Name==refLevel.Name && finalLevel.CastleMaxHealth==refLevel.CastleMaxHealth &&
            finalLevel.InitialGold==refLevel.InitialGold && finalLevel.IncomePerSecond==refLevel.IncomePerSecond &&
            finalLevel.Waves.Count==refLevel.Waves.Count && finalLevel.Waves[0].Groups.Count==refLevel.Waves[0].Groups.Count &&
            finalLevel.Waves[0].Groups[0].Count==refLevel.Waves[0].Groups[0].Count && finalLevel.Waves[0].Groups[0].HealthScale==refLevel.Waves[0].Groups[0].HealthScale &&
            finalLevel.Slots.Count==refLevel.Slots.Count && finalLevel.Routes.Count==refLevel.Routes.Count &&
            finalLevel.Routes[0].Points.Count==refLevel.Routes[0].Points.Count && finalLevel.BossHeroIds.SequenceEqual(refLevel.BossHeroIds) &&
            finalLevel.WavePacing.CountdownSeconds==refLevel.WavePacing.CountdownSeconds &&
            (refLevel.TacticDraft==null || finalLevel.TacticDraft.TriggerWaves.SequenceEqual(refLevel.TacticDraft.TriggerWaves)),"战役隔离");
    }
}

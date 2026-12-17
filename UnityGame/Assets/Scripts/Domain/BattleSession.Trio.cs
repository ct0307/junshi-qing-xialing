using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        public TrioDraft Trio { get; private set; }
        private static readonly Point2[] trioPosts = {new Point2(734,399),new Point2(1240,405),new Point2(916,655)};
        private readonly float[] readyTrio = new float[3];
        private readonly List<TrioStrike> strikes = new List<TrioStrike>();
        public readonly List<TrioFire> Fires = new List<TrioFire>();
        // 「封江」：被烈火封江的火浪或火链卷中的敌人，短时受到更高的灼烧伤害。
        private readonly Dictionary<int,float> dousedUntil = new Dictionary<int,float>();
        private struct TrioBlastRequest { public Point2 At; public float Radius, Power; public string Label; }
        private readonly List<TrioBlastRequest> pendingBlasts = new List<TrioBlastRequest>();
        private float burnTick;
        public readonly int[] TrioKills = new int[3];
        public readonly double[] TrioDamage = new double[3];
        private readonly HashSet<int> spearMarks = new HashSet<int>();
        private readonly Dictionary<int,int> poJunMarks = new Dictionary<int,int>();
        private int ourStack;
        private void TrioHit(int h, EnemyUnit unit, float power)
        {
            if(unit==null || unit.Health<=0 || power<=0) return;
            float before=unit.Health;
            var owner=Heroes[Trio.Roster.IndexOf(h)];
            Damage(owner,unit,power,false,default(CombatDiagnosticSource),0,false);
            TrioDamage[h]+=before-unit.Health;
            if(unit.Health<=0)
            {
                TrioKills[h]++;
                // 武圣·春秋：关羽每次斩获积一层刀意，满层引动偃月横斩。
                if(h==0) GuanKill(unit.Position,power);
            }
        }
        public sealed class TrioFire { public Point2 At; public float End, Radius, NextPulse; }
        private sealed class TrioStrike
        {
            public Point2 From, To;
            public float Start, End, Power, Root, Width, Last;
            public int Hero, Segment, Kills, ChainKills, PursuitId, Splashes;
            public string Kind;
            public HashSet<int> Hit;
        }

        // 参数为演武专用关卡副本，战役配置不参与修改。
        public static BattleSession CreateTrio(GameDatabase db, LevelDefinition copy, int seed)
        {
            if (copy==db.FindLevel("huangjin")) throw new ArgumentException("需要关卡副本");
            BuildDrill(copy); copy.TacticDraft.Enabled=false;
            var s = new BattleSession(db,copy,TrioDraft.Ids);
            s.Trio=new TrioDraft(seed);
            s.IsDrill=true;
            return s;
        }
        public bool HireTrio(int h)
        {
            if(Trio==null || State==BattleState.Defeat || !Trio.Hire(h)) return false;
            Heroes.Add(new HeroUnit { Definition=database.FindHero(TrioDraft.Ids[h]),Position=trioPosts[Heroes.Count],SlotId=Heroes.Count+1 });
            readyTrio[h]=Time+.18f;
            return true;
        }
        private void TuneTrioWave(WaveDefinition wave)
        {
            // 前 18 波沿用 B5；后段随秘传/淬炼成长同步加码，维持长局压力。
            float growth = .0017f;
            if (CurrentWave > 18) growth = .0035f;
            foreach(var g in wave.Groups)
            {
                float hp = .78f + Math.Min(.72f,CurrentWave*.05f) + growth*CurrentWave*CurrentWave;
                if (CurrentWave > 18 && g.EnemyId.StartsWith("boss_",StringComparison.Ordinal)) hp *= .78f;
                if (CurrentWave > 18 && g.EnemyId == "elite") hp *= .86f;
                g.HealthScale *= hp;
                g.SpeedScale *= .94f;
            }
        }
        private int Card(int h,int k) { return Trio.Counts[h*9+k]; }
        private int Art(int h,int k) { return Trio.ArtLevel(h,k); }
        private float TrioScale(int h) { return 1f + .02f*Trio.TemperLevel(h); }
        private float Haste(int h) { return Math.Min(.4f,.008f*Trio.TemperLevel(h)); }
        private static Point2 Along(Point2 a,Point2 b,float t) {return new Point2(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);}
        private static Point2 ClampBoard(Point2 p)
        {
            return new Point2(Math.Max(10f,Math.Min(1910f,p.X)),Math.Max(110f,Math.Min(910f,p.Y)));
        }
        private static Point2 Rotate(Point2 v,float degrees)
        {
            double rad=degrees*Math.PI/180.0; float c=(float)Math.Cos(rad), s=(float)Math.Sin(rad);
            return new Point2(v.X*c-v.Y*s,v.X*s+v.Y*c);
        }
        private static float DistanceLine(Point2 p,Point2 a,Point2 b)
        {
            float x=b.X-a.X,y=b.Y-a.Y;
            float t=((p.X-a.X)*x+(p.Y-a.Y)*y)/Math.Max(.001f,x*x+y*y);
            return Point2.Distance(p,Along(a,b,Math.Min(1,Math.Max(0,t))));
        }
        private EnemyUnit TrioTarget(int h, HashSet<int> pierced=null)
        {
            EnemyUnit best=null; float score=float.MinValue;
            foreach(var e in Enemies)
            {
                if(e.Health<=0) continue;
                // 前军集结后再自动接战，避免全部技能在出生点重叠。手动瞄准可提前截击。
                if(pierced!=null && pierced.Contains(e.Id)) continue;
                if(pierced==null && !FocusPoint.HasValue && e.Travelled < 776+Trio.Roster.IndexOf(h)*42) continue;
                float v=e.Travelled;
                if (FocusPoint.HasValue) v=-Point2.Distance(e.Position,FocusPoint.Value);
                else if (h==0 && Trio.Awaken[0]==2 && e.Definition.IsBoss) v+=5000;
                if (v>score) {best=e;score=v;}
            }
            return best;
        }
        // 七进七出折向时优先选枪线能串起最多新敌的目标，避免只在空地上折返。
        private EnemyUnit TrioDashTarget(TrioStrike s)
        {
            EnemyUnit best=null; float score=float.MinValue;
            var snapshot=Enemies.ToArray();
            foreach(var e in snapshot)
            {
                if(e.Health<=0 || s.Hit.Contains(e.Id)) continue;
                float value;
                if(FocusPoint.HasValue) value=-Point2.Distance(e.Position,FocusPoint.Value);
                else
                {
                    int crowd=0;
                    foreach(var other in snapshot)
                        if(other.Health>0 && other.Id!=e.Id && DistanceLine(other.Position,s.To,e.Position)<s.Width*1.15f+52) crowd++;
                    value=crowd*320f+e.Travelled*.18f-Point2.Distance(s.To,e.Position)*.06f;
                }
                if(value>score){best=e;score=value;}
            }
            return best;
        }
        private void Strike(int hero,string kind,Point2 from,Point2 to,float delay,float duration,float width,float power,TrioStrike previous=null,int pursuitId=-1)
        {
            strikes.Add(new TrioStrike { Hero=hero,Kind=kind,From=from,To=to,Start=Time+delay,End=Time+delay+duration,
                Last=-1,Width=width,Power=power,Root=previous==null?power:previous.Root,Segment=previous==null?1:previous.Segment+1,
                PursuitId=pursuitId,ChainKills=previous==null?0:previous.ChainKills,Hit=previous==null?new HashSet<int>():previous.Hit });
        }
        // 武圣·春秋：刀意满层后以斩获处为中心横扫，化境追加十字第二斩。
        private void GuanKill(Point2 p,float power)
        {
            if(Art(0,1)<=0) return;
            ourStack++;
            int need=Art(0,1)>=2?6:8;
            if(ourStack<need) return;
            ourStack-=need;
            Point2 a=new Point2(Math.Max(10f,p.X-380f),p.Y), b=new Point2(Math.Min(1910f,p.X+380f),p.Y);
            if(Point2.Distance(a,b)>=80) Strike(0,"wanyue",a,b,.03f,.22f,168f,power*1.35f);
            if(Art(0,1)>=2)
            {
                Point2 c=new Point2(p.X,Math.Max(110f,p.Y-300f)), d=new Point2(p.X,Math.Min(910f,p.Y+300f));
                if(Point2.Distance(c,d)>=80) Strike(0,"wanyue",c,d,.05f,.22f,150f,power*1.05f);
            }
        }
        // 游龙·枪花：枪刺终点炸开斜向枪花，化境变为四向回旋。
        private void ThrowPetals(TrioStrike s)
        {
            float dx=s.To.X-s.From.X, dy=s.To.Y-s.From.Y, len=(float)Math.Sqrt(dx*dx+dy*dy);
            if(len<1) return;
            Point2 dir=new Point2(dx/len,dy/len);
            float reach=Art(1,0)>=2?205f:185f;
            float[] degrees=Art(1,0)>=2?new float[]{38f,-38f,142f,-142f}:new float[]{38f,-38f};
            for(int i=0;i<degrees.Length;i++)
            {
                Point2 d=Rotate(dir,degrees[i]);
                Point2 end=ClampBoard(new Point2(s.To.X+d.X*reach,s.To.Y+d.Y*reach));
                if(Point2.Distance(s.To,end)<40) continue;
                Strike(1,"petal",s.To,end,.02f+i*.018f,.16f,s.Width*.68f,s.Root*.34f);
            }
        }
        // 断浪·双龙：一枪穿两人后终点横扫断浪，化境再分两道平行枪影。
        private void ThrowCross(TrioStrike s)
        {
            float dx=s.To.X-s.From.X, dy=s.To.Y-s.From.Y, len=(float)Math.Sqrt(dx*dx+dy*dy);
            if(len<1) return;
            Point2 dir=new Point2(dx/len,dy/len), perp=new Point2(-dir.Y,dir.X);
            float half=175f;
            Point2 c1=ClampBoard(new Point2(s.To.X-perp.X*half,s.To.Y-perp.Y*half));
            Point2 c2=ClampBoard(new Point2(s.To.X+perp.X*half,s.To.Y+perp.Y*half));
            if(Point2.Distance(c1,c2)>=60) Strike(1,"cross",c1,c2,.04f,.20f,s.Width*.78f,s.Root*.5f);
            if(Art(1,2)>=2)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    float off=76f*side;
                    Point2 a=ClampBoard(new Point2(s.From.X+perp.X*off,s.From.Y+perp.Y*off));
                    Point2 b=ClampBoard(new Point2(s.To.X+perp.X*off,s.To.Y+perp.Y*off));
                    if(Point2.Distance(a,b)>=60) Strike(1,"wave",a,b,.05f,.20f,s.Width*.72f,s.Root*.4f);
                }
            }
        }
        // 天火·燎原：落火时向邻敌补掷飞火，化境同时掷出两道。
        private void ThrowSparks(TrioStrike s,int count)
        {
            var chosen=new List<int>();
            for(int n=0;n<count;n++)
            {
                EnemyUnit pick=null; float best=float.MaxValue;
                var all=Enemies.ToArray();
                foreach(var e in all)
                {
                    if(e.Health<=0 || chosen.Contains(e.Id)) continue;
                    float d=Point2.Distance(e.Position,s.To);
                    if(d<55f) continue;
                    if(d<best){best=d;pick=e;}
                }
                if(pick==null) break;
                chosen.Add(pick.Id);
                Strike(2,"spark",s.To,pick.Position,.14f+n*.10f,.24f,s.Width*.72f,s.Root*.52f);
            }
        }
        // 同一轮贯穿共享命中名单，回马枪、倒卷等独立动作仍可再次命中。
        private bool ContinueStrike(TrioStrike s)
        {
            if(Enemies.Count==0) return false;
            // 青龙过关按累计斩获续刀：首段斩三人续第二刀，累计六人续第三刀，溢出斩获不会浪费。
            if((s.Kind=="dragon" || s.Kind=="cleave") && s.Segment<3 && s.ChainKills>=s.Segment*3)
            {
                float length=Math.Max(1,Point2.Distance(s.From,s.To));
                var end=Along(s.From,s.To,1+340/length);
                end.X=Math.Max(10,Math.Min(1910,end.X));
                end.Y=Math.Max(110,Math.Min(910,end.Y));
                if(Point2.Distance(s.To,end)<30) return false;
                Strike(0,"cleave",s.To,end,.022f,.16f,s.Width,s.Power,s);
                return true;
            }
            if(s.Kind!="spear" && s.Kind!="dash") return false;
            int free=Card(1,5)+Card(1,7);
            bool seven=Trio.Awaken[1]==2;
            // 每穿过两名新敌攒一次续突，密集首击的余势可留到后续折点。
            int earned=seven?s.Hit.Count/2:0;
            if(s.Segment>=7 || s.Segment>free+earned) return false;
            if(Card(1,6)>0) TrioBlast(s.To,165,s.Power*.7f,1,"旋枪");
            var target=seven?TrioDashTarget(s):TrioTarget(1,s.Hit);
            int pursuitId=-1;
            // 余势追击仅对本段指定的强敌放行一次，不产生新的续突次数。
            if(target==null && earned>0 && Enemies.Count>0)
            {
                foreach(var e in Enemies) if(e.Health>0 && (target==null || e.Health>target.Health)) target=e;
                pursuitId=target.Id;
            }
            if(target==null) return false;
            var tip=Along(s.To,target.Position,1+Math.Min(.45f,100/Math.Max(1,Point2.Distance(s.To,target.Position))));
            if(pursuitId>=0 && Point2.Distance(s.To,tip)<160)
                tip=new Point2(target.Position.X+(s.To.X<target.Position.X?150:-150),target.Position.Y);
            // 七进七出每一进枪势递增；长坂回龙沿用回马枪的折返路径。
            float power=seven?s.Root*(.82f+.07f*(s.Segment+1)):s.Power*.91f;
            Strike(1,"dash",s.To,tip,.04f,.14f,s.Width,power,s,pursuitId);
            return true;
        }
        private void AdvanceTrio()
        {
            if(Enemies.Count>0)
            {
                foreach(int h in Trio.Roster)
                {
                    if(Time<readyTrio[h]) continue;
                    int aw=Trio.Awaken[h];
                    var enemy=TrioTarget(h);
                    if(enemy==null)continue;
                    Point2 p=enemy.Position;
                    // 沿道路切线预判，手动集火可以把刀路和火场提前放在空处。
                    var scout=new EnemyUnit {Route=enemy.Route,RouteLength=enemy.RouteLength,Travelled=enemy.Travelled+70};
                    Place(scout);
                    var tip=scout.Position;
                    float len=Math.Max(1,Point2.Distance(p,tip));
                    Point2 aim=FocusPoint??Along(p,tip,Math.Min(1,enemy.MoveSpeed*.24f/len));
                    var post=Heroes[Trio.Roster.IndexOf(h)].Position;
                    float scale=1+.115f*Trio.Level[h];
                    if(h==0)
                    {
                        float reach=300+Card(h,0)*72+(aw==1?120:0);
                        float dx=(tip.X-p.X)/len, dy=(tip.Y-p.Y)/len;
                        var a=new Point2(aim.X+dx*90,aim.Y+dy*90);
                        Point2 b=new Point2(aim.X-dx*reach,aim.Y-dy*reach);
                        if (a.X<b.X ? b.X>1910 : b.X<10)
                        {
                            var inset=Math.Max(10,Math.Min(1910,b.X))-b.X;
                            b.X+=inset; a.X+=inset;
                        }
                        float width=101+Card(h,1)*25, power=102*scale*(1+.3f*Card(h,2))*TrioScale(0);
                        Strike(h,aw==1?"dragon":"cut",a,b,.2f,.23f,width,power);
                        if(aw==2)
                        {
                            var follow=Along(aim,tip,.85f);
                            Strike(h,"back",new Point2(follow.X-90,follow.Y+96),new Point2(follow.X+90,follow.Y-96),.30f,.15f,width*.86f,power*.92f);
                        }
                        if(Card(h,3)>0) Strike(h,"back",b,a,.50f,.21f,width,power*.7f);
                        readyTrio[h]=Time+Math.Max(1.14f,1.72f-Haste(0));
                    }
                    else if(h==1)
                    {
                        float reach=375+Card(h,0)*90;
                        Point2 a=new Point2(aim.X+(tip.X-p.X)*86/len,aim.Y+(tip.Y-p.Y)*86/len);
                        Point2 b=new Point2(aim.X-(tip.X-p.X)*reach/len,aim.Y-(tip.Y-p.Y)*reach/len);
                        float width=76+Card(h,1)*19, power=79*scale*TrioScale(1);
                        spearMarks.Clear();
                        Strike(h,"spear",a,b,.1f,.22f,width,power);
                        if(aw==1 || Card(h,3)>0) Strike(h,"return",b,a,.37f,.19f,width,power*(aw==1?1.4f+.6f*Card(h,3):.67f));
                        if(Card(h,4)>0) Strike(h,"echo",a,b,.59f,.19f,width,power*.6f);
                        readyTrio[h]=Time+Math.Max(.68f,1.25f-.13f*Card(h,2)-Haste(1));
                    }
                    else
                    {
                        if(!FocusPoint.HasValue && !enemy.Definition.IsBoss && enemy.Progress<.76f)
                        {
                            // 在阵前预铺火场，避免瞄向尚未出营的后排。
                            float best=-1;
                            foreach(var centre in Enemies)
                            {
                                if(centre.Travelled<745) continue;
                                float score=centre.Progress*4;
                                foreach(var unit in Enemies)
                                    if(Point2.Distance(centre.Position,unit.Position)<143)score++;
                                if(score>best){best=score;aim=centre.Position;}
                            }
                        }
                        Strike(h,"ember",post,aim,.06f,.28f,145+Card(2,0)*22,57*scale*TrioScale(2));
                        readyTrio[h]=Time+Math.Max(1.18f,2.05f-Haste(2));
                    }
                    Emit("trio_cast",TrioDraft.Ids[h],post,aim,aw,"");
                }
            }
            for(int i=strikes.Count-1;i>=0;i--)
            {
                var s=strikes[i];
                if(Time<s.Start) continue;
                if(s.Last<0)
                {
                    var ev=Emit("trio_"+s.Kind,TrioDraft.Ids[s.Hero],s.From,s.To,s.End-s.Start,"");
                    ev.SkillRange=s.Width; ev.AttackSequenceId=s.Segment;
                    s.Last=0;
                }
                float t=Math.Min(1,(Time-s.Start)/(s.End-s.Start));
                if(s.Kind!="ember")
                {
                    var a=Along(s.From,s.To,s.Last);var b=Along(s.From,s.To,t);
                    var targets=Enemies.ToArray();
                    for(int j=targets.Length-1;j>=0;j--)
                    {
                        var e=targets[j];
                        if(e.Health<=0) continue;
                        if(DistanceLine(e.Position,a,b)>s.Width) continue;
                        if(e.Id==s.PursuitId) s.PursuitId=-1;
                        else if(!s.Hit.Add(e.Id)) continue;
                        float power=s.Power;
                        if(s.Hero==0)
                        {
                            if(Card(0,5)>0 && (e.Definition.Armor>0||e.Definition.IsBoss)) power*=1.55f;
                            if(Card(0,7)>0 && e.Health<.3f*e.MaxHealth) power*=2;
                            if(s.Hit.Count==1 && Card(0,8)>0) power*=1.8f;
                            if(Trio.Awaken[0]==2 && (e.Definition.IsBoss || s.Hit.Count==1)) power*=3;
                            if(Trio.Awaken[0]==1 && e.Definition.IsBoss) power*=1.8f;
                            if(s.Kind=="cleave") power*=1.12f;
                        }
                        // 火浪卷过的目标附加「封江」，随后灼烧更痛。
                        if(s.Hero==2 && s.Kind=="surge") dousedUntil[e.Id]=Time+2.8f;
                        if(s.Hero==1 && Trio.Awaken[1]==1 && e.Definition.IsBoss) power*=1.5f;
                        if(s.Hero==2 && Trio.Awaken[2]==1 && e.Definition.IsBoss && s.Kind=="surge") power*=1.5f;
                        if(s.Kind=="spear" && (Trio.Awaken[1]==1 || Card(1,8)>0 || Art(1,1)>=1)) spearMarks.Add(e.Id);
                        bool marked=false;
                        if(s.Kind=="return" && spearMarks.Remove(e.Id))
                        {
                            power*=Card(1,8)>0?1.9f:1.5f;
                            marked=true;
                            Emit("trio_mark",TrioDraft.Ids[1],e.Position,e.Position,1,"");
                        }
                        if(e.Definition.IsBoss) power*=s.Hero==0?3.4f:3;
                        TrioHit(s.Hero,e,power);
                        if(e.Health<=0) {s.Kills++;s.ChainKills++;}
                        // 长坂回龙：回程击穿枪印时向四周溅开枪劲。
                        if(marked && s.Splashes<3)
                        {
                            s.Splashes++;
                            TrioBlast(e.Position,108f,power*.45f,1,"枪印溅射");
                        }
                        if(s.Hero==0 && Art(0,2)>=1 && (e.Definition.IsBoss || e.Definition.Id=="elite" || e.Definition.Armor>=.15f))
                        {
                            // 破军·镇岳：重甲/敌将叠印，满印震爆；化境两印即爆并震慑周围。
                            int had; poJunMarks.TryGetValue(e.Id,out had); had++;
                            int need=Art(0,2)>=2?2:3;
                            if(had>=need)
                            {
                                poJunMarks.Remove(e.Id);
                                float radius=Art(0,2)>=2?190f:160f;
                                TrioBlast(e.Position,radius,power*.85f,0,"破军");
                                if(Art(0,2)>=2)
                                {
                                    var all=Enemies.ToArray();
                                    for(int k=0;k<all.Length;k++)
                                        if(!all[k].Definition.IsBoss && all[k].Health>0 && Point2.Distance(e.Position,all[k].Position)<=radius)
                                            all[k].StunUntil=Math.Max(all[k].StunUntil,Time+.35f);
                                }
                            }
                            else if(e.Health>0) poJunMarks[e.Id]=had;
                        }
                        if(s.Hero==1 && e.Health<=0 && Art(1,1)>=1 && spearMarks.Remove(e.Id))
                        {
                            // 回风·枪印：带印敌军倒下炸出印爆；化境把枪印传给邻近新敌。
                            TrioBlast(e.Position,Art(1,1)>=2?132f:104f,power*.55f,1,"印爆");
                            if(Art(1,1)>=2)
                            {
                                EnemyUnit next=null; float best=float.MaxValue;
                                var all=Enemies.ToArray();
                                for(int k=0;k<all.Length;k++)
                                {
                                    var other=all[k];
                                    if(other.Health<=0 || other.Id==e.Id || spearMarks.Contains(other.Id)) continue;
                                    float d=Point2.Distance(other.Position,e.Position);
                                    if(d<=175f && d<best){best=d;next=other;}
                                }
                                if(next!=null) spearMarks.Add(next.Id);
                            }
                        }
                    }
                }
                s.Last=t;
                if(t<1) continue;
                strikes.RemoveAt(i);
                if(s.Kind=="ember")
                {
                    LayFire(s.To,s.Width,s.Power);
                    if(Card(2,8)>0) LayFire(new Point2(s.To.X+185,s.To.Y),s.Width*.8f,s.Power*.6f);
                    if(Trio.Awaken[2]==1)
                    {
                        int n=Fires.Count-1;
                        float width=100+50*Card(2,3);
                        // 烈火封江沿最近火场反卷，依次扫过至多三处旧火。
                        for(int k=0;k<3 && n-k-1>=0;k++)
                            Strike(2,"surge",Fires[n-k].At,Fires[n-k-1].At,.04f+k*.22f,.22f,width,s.Power*1.55f);
                    }
                    int sparks=Art(2,0)>=2?2:Art(2,0)>=1?1:0;
                    if(sparks>0) ThrowSparks(s,sparks);
                    continue;
                }
                if(s.Kind=="spark")
                {
                    LayFire(s.To,s.Width,s.Power);
                    continue;
                }
                if(s.Hero==0)
                {
                    if((s.Kind=="cut" || s.Kind=="dragon") && Art(0,0)>=1)
                    {
                        // 拖刀·偃月：出刀后飞出刀罡；化境刀罡飞尽折返再斩。
                        float len=Math.Max(1,Point2.Distance(s.From,s.To));
                        float ext=Art(0,0)>=2?430f:360f;
                        Point2 start=Along(s.From,s.To,1f);
                        Point2 end=ClampBoard(Along(s.From,s.To,1f+ext/len));
                        if(Point2.Distance(start,end)>=36)
                        {
                            Strike(0,"crescent",start,end,.04f,.24f,s.Width*.86f,s.Root*.42f);
                            if(Art(0,0)>=2) Strike(0,"crescent",end,start,.34f,.22f,s.Width*.72f,s.Root*.28f);
                        }
                    }
                    if(s.Kind!="crescent" && s.Kind!="wanyue")
                    {
                        if(Card(0,6)>0) TrioBlast(s.To,160,s.Power*.7f,0,"余威");
                        if(s.Kills>=3 && Card(0,4)>0) readyTrio[0]=Math.Max(Time+.15f,readyTrio[0]-.42f);
                        if(Trio.Awaken[0]==1)
                        {
                            // 青龙过关：斩获越多下一刀越快；三连段收势时引动青龙震波。
                            float haste=Math.Min(.36f,.06f*s.Kills);
                            if(haste>0) readyTrio[0]=Math.Max(Time+.15f,readyTrio[0]-haste);
                            if(s.Segment>=3 && s.ChainKills>=6) TrioBlast(s.To,185,s.Root*1.05f,0,"龙震");
                        }
                        else if(Trio.Awaken[0]==2 && s.Kills>0)
                        {
                            // 单刀赴会：斩敌后刀气外放，并缩短下一刀。
                            TrioBlast(s.To,140,s.Root*.55f,0,"刀气");
                            readyTrio[0]=Math.Max(Time+.15f,readyTrio[0]-Math.Min(.45f,.15f*s.Kills));
                        }
                    }
                }
                if(s.Hero==1)
                {
                    if(s.Kind=="spear")
                    {
                        if(Art(1,0)>=1) ThrowPetals(s);
                        if(Art(1,2)>=1 && s.Hit.Count>=2) ThrowCross(s);
                    }
                    if(Trio.Awaken[1]==2)
                    {
                        // 七进七出收枪爆裂，连突中的斩获回补枪势。
                        if(s.Segment>=7) TrioBlast(s.To,165,s.Root*1.1f,1,"七进");
                        if(s.Kills>=2) readyTrio[1]=Math.Max(Time+.1f,readyTrio[1]-Math.Min(.4f,.06f*s.Kills));
                    }
                }
                if(!ContinueStrike(s) && s.ChainKills>=3)
                    Emit("trio_finish",TrioDraft.Ids[s.Hero],s.To,s.To,s.ChainKills,s.Kind).AttackSequenceId=s.Segment;
            }
            AdvanceFires();
        }
        private void TrioBlast(Point2 p,float r,float damage,int h,string label="")
        {
            Emit("trio_blast",TrioDraft.Ids[h],p,p,r,label);
            var targets=Enemies.ToArray();
            for(int i=targets.Length-1;i>=0;--i)
                if(targets[i].Health>0 && Point2.Distance(p,targets[i].Position)<=r) TrioHit(h,targets[i],damage);
        }
        private void LayFire(Point2 p,float radius,float power)
        {
            if(Fires.Count>=6) Fires.RemoveAt(0);
            Fires.Add(new TrioFire { At=p, Radius=radius,End=Time+3.6f+Card(2,1), NextPulse=Time+(Art(2,2)>=2?.9f:1.1f) });
            TrioBlast(p,radius,power*(Card(2,6)>0?2.4f:1),2,"落火");
        }
        private void AdvanceFires()
        {
            for(int i=Fires.Count-1;i>=0;i--)
                if(Time>=Fires[i].End)
                {
                    if(Card(2,7)>0) TrioBlast(Fires[i].At,Fires[i].Radius,96,2,"余烬");
                    Fires.RemoveAt(i);
                }
            // 赤焰·火环：常驻火场定时向外迸发火环；化境更快并在火中附封江。
            int ring=Art(2,2);
            if(ring>=1)
            {
                for(int i=0;i<Fires.Count;i++)
                {
                    var f=Fires[i];
                    if(Time<f.NextPulse) continue;
                    f.NextPulse=Time+(ring>=2?1.8f:2.5f);
                    float radius=f.Radius*1.12f;
                    var all=Enemies.ToArray();
                    bool any=false;
                    for(int j=0;j<all.Length;j++) if(all[j].Health>0 && Point2.Distance(all[j].Position,f.At)<=radius){any=true;break;}
                    if(!any) continue;
                    float pulse=46f*(1+.11f*Trio.Level[2])*(1+.3f*Card(2,2))*TrioScale(2);
                    TrioBlast(f.At,radius,pulse,2,"火环");
                    if(ring>=2)
                        for(int j=0;j<all.Length;j++) if(all[j].Health>0 && Point2.Distance(all[j].Position,f.At)<=radius) dousedUntil[all[j].Id]=Time+2.6f;
                }
            }
            if(Time<burnTick || Fires.Count==0) return;
            burnTick=Time+(Card(2,5)>0?.25f:.39f);
            int aw=Trio.Awaken[2];
            bool chainFire=Art(2,1)>=1;
            int chainLinks=Art(2,1)>=2?2:1;
            int chainBudget=chainFire?(Art(2,1)>=2?10:6):0, chainFx=4;
            HashSet<int> chainHit=chainFire?new HashSet<int>():null;
            pendingBlasts.Clear();
            var snapshot=Enemies.ToArray();
            for(int i=snapshot.Length-1;i>=0;i--)
            {
                EnemyUnit e=snapshot[i];
                if(e.Health<=0) continue;
                int layers=0;
                for(int j=0;j<Fires.Count;j++)
                {
                    if(Point2.Distance(e.Position,Fires[j].At)<=Fires[j].Radius) layers++;
                    else if(j>0 && (aw==1 || Card(2,3)>0) && DistanceLine(e.Position,Fires[j-1].At,Fires[j].At)<72) layers++;
                }
                if(layers==0) continue;
                if(Card(2,4)>0 && !e.Definition.IsBoss){e.SlowUntil=Time+.48f;e.SlowFactor=.63f;}
                float damage=39*(1+.3f*Card(2,2))*(1+.11f*Trio.Level[2])*TrioScale(2);
                if(aw==2){damage*=layers>=2?2.5f:1.4f;}
                if(aw==1) damage*=1.25f;
                float douse;
                if(dousedUntil.TryGetValue(e.Id,out douse) && douse>Time) damage*=1.45f;
                TrioHit(2,e,damage*(e.Definition.IsBoss?3.1f:1));
                // 赤壁鏖兵：被灼烧击杀的敌军在火中爆燃，引燃周围兵群。
                if(aw==2 && e.Health<=0 && pendingBlasts.Count<12)
                    pendingBlasts.Add(new TrioBlastRequest { At=e.Position, Radius=105+9*Math.Min(3,layers), Power=damage*(e.Definition.IsBoss?3.1f:1)*.85f, Label="爆燃" });
                // 连舟·火链：灼烧时向邻近敌军弹射焰链；化境双链并附封江。
                if(chainFire && chainBudget>0)
                {
                    for(int n=0;n<chainLinks && chainBudget>0;n++)
                    {
                        EnemyUnit near=null; float best=float.MaxValue;
                        for(int j=0;j<snapshot.Length;j++)
                        {
                            var other=snapshot[j];
                            if(other.Health<=0 || other.Id==e.Id || chainHit.Contains(other.Id)) continue;
                            float d=Point2.Distance(other.Position,e.Position);
                            if(d<=195f && d<best){best=d;near=other;}
                        }
                        if(near==null) break;
                        chainHit.Add(near.Id); chainBudget--;
                        float linkDamage=damage*(near.Definition.IsBoss?3.1f:1)*.45f;
                        TrioHit(2,near,linkDamage);
                        if(chainLinks>=2) dousedUntil[near.Id]=Time+2.8f;
                        if(chainFx>0){chainFx--;Emit("trio_chain","zhou_yu",e.Position,near.Position,linkDamage,"火链");}
                    }
                }
            }
            for(int i=0;i<pendingBlasts.Count;i++) TrioBlast(pendingBlasts[i].At,pendingBlasts[i].Radius,pendingBlasts[i].Power,2,pendingBlasts[i].Label);
            if(dousedUntil.Count>64)
            {
                var expired=new List<int>();
                foreach(var pair in dousedUntil) if(pair.Value<=Time) expired.Add(pair.Key);
                foreach(int id in expired) dousedUntil.Remove(id);
            }
        }
    }
}

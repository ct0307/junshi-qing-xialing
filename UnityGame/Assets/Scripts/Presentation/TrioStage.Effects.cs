using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class TrioStage
    {
        private Texture2D inkAtlas;
        private Material ink, flash;
        private readonly Image[] officers=new Image[3], officerAura=new Image[3];
        private readonly float[] castAt=new float[3],face=new float[3];
        private readonly List<Stroke> strokes=new List<Stroke>();
        private readonly Stack<RawImage> spare=new Stack<RawImage>();
        private readonly List<RawImage> ground=new List<RawImage>();
        private readonly Dictionary<int,Troop> troops=new Dictionary<int,Troop>();
        private readonly Stack<Troop> freeTroops=new Stack<Troop>();
        private readonly List<int> retired=new List<int>();
        private readonly Dictionary<int,int> killerOf=new Dictionary<int,int>();
        private Image flashOverlay;
        private float freeze,shake,flashPower,quietUntil,wordEnd,refreshAt,lastHit,lastKill,hitFreezeAt;
        private int streak,streakTier;
        private RawImage focusMark;
        public int ActiveStrokes {get{return strokes.Count;}}
#if UNITY_EDITOR
        public string LastChain {get;private set;}
        public string LastArt {get;private set;}
        public string ComboText {get{return combo!=null?combo.text:"";}}
        public int ArtEventCount {get;private set;}
        public int PeakCombo {get;private set;}
        public int BlastEvents {get;private set;}
#endif
        private sealed class Troop
        {
            public RectTransform Root;
            public Image Figure,Bar;
            public Text Warn;
            public float LastX,Dir,Red,Out,Scale;
            public EnemyUnit Unit;
        }
        private sealed class Stroke
        {
            public RawImage Pic;
            public Vector2 A,B;
            public float Start,Life,W,H,Angle,Turn,Opacity;
            public int Kind;
            public Color Hue;
        }
        private static Vector2 Spot(Point2 p){return new Vector2(p.X,p.Y);}
        private static void Pivot(RectTransform rt,float x=.5f,float y=.5f)
        {rt.pivot=new Vector2(x,y);}
        private static void Position(RectTransform rt,Vector2 p){rt.anchoredPosition=new Vector2(p.x,-p.y);}
        private static float Angle(Vector2 a,Vector2 b){return -Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg;}
        private static readonly Color JadeInk=new Color(.74f,1f,.82f),IceInk=new Color(.78f,.94f,1f),FireInk=new Color(1f,.78f,.42f),GoldInk=new Color(1f,.9f,.58f);
        private static Color HeroInk(int h){return h==0?JadeInk:h==1?IceInk:FireInk;}
        private void InitInk()
        {
            inkAtlas=Resources.Load<Texture2D>("Game/Trio/TrioInk");
            ink=new Material(Resources.Load<Shader>("Game/Trio/InkEdge"));
            flash=new Material(Resources.Load<Shader>("Game/Trio/TrioFlash"));
            if(!inkAtlas || !ink.shader.isSupported || !flash.shader.isSupported)throw new InvalidOperationException("三将特效资源未能加载");
        }
        private void ReleaseInk()
        {
            if(Application.isPlaying){UnityEngine.Object.Destroy(ink);UnityEngine.Object.Destroy(flash);}
            else {UnityEngine.Object.DestroyImmediate(ink);UnityEngine.Object.DestroyImmediate(flash);}
        }
        private void ResetEffects()
        {
            strokes.Clear();spare.Clear();ground.Clear();troops.Clear();freeTroops.Clear();killerOf.Clear();
            Array.Clear(officers,0,3);Array.Clear(officerAura,0,3);focusMark=null;flashOverlay=null;
            freeze=shake=flashPower=quietUntil=wordEnd=refreshAt=lastHit=lastKill=hitFreezeAt=0;streak=streakTier=0;
#if UNITY_EDITOR
            LastChain=null;LastArt=null;ArtEventCount=PeakCombo=BlastEvents=0;
#endif
        }
        private RawImage NewInk(Transform parent)
        {
            var v=ui.Rect(parent,"墨迹",0,0,1,1).gameObject.AddComponent<RawImage>();
            Pivot(v.rectTransform);v.material=ink;v.texture=inkAtlas;v.raycastTarget=false;return v;
        }
        private static Rect Cell(int k){return new Rect(k%2*.5f,(2-k/2)/3f,.5f,1/3f);}
        private void StrokeAt(int cell,Vector2 a,Vector2 b,float width,float height,float life,float angle,float turn=0,float opacity=1,int kind=0,float delay=0,Color? hue=null)
        {
            if(strokes.Count>=96 && kind==2)return;
            if(strokes.Count>=120)return;
            var pic=spare.Count>0?spare.Pop():NewInk(air);
            var uv=Cell(cell);
            if(cell<=2 && Mathf.Abs(angle)>90 && Mathf.Abs(angle)<270){uv.y+=uv.height;uv.height=-uv.height;}
            pic.uvRect=uv;pic.gameObject.SetActive(true);pic.rectTransform.SetAsLastSibling();
            strokes.Add(new Stroke { Pic=pic, A=a,B=b,Start=Session.Time+delay,Life=life,W=width,H=height,
                Angle=angle,Turn=turn,Opacity=opacity,Kind=kind,Hue=hue??Color.white });
        }
        private void Paint(float now)
        {
            for(int i=strokes.Count-1;i>=0;i--)
            {
                Stroke s=strokes[i];float t=(now-s.Start)/s.Life;var img=s.Pic;
                if(t>=1){img.gameObject.SetActive(false);spare.Push(img);strokes.RemoveAt(i);continue;}
                if(t<0){img.color=Color.clear;continue;}
                float a=Mathf.Clamp01((1-t)*(s.Kind==1?5:1.65f));
                float u=s.Kind==1?t:1-(1-t)*(1-t);
                float k=s.Kind==1?1:s.Kind==2?1-.6f*t:.48f+.65f*Mathf.Sqrt(t);
                img.color=new Color(s.Hue.r,s.Hue.g,s.Hue.b,a*s.Opacity);
                var rt=img.rectTransform;
                Position(rt,Vector2.Lerp(s.A,s.B,u));
                rt.sizeDelta=new Vector2(s.W*k,s.H*k);
                rt.localRotation=Quaternion.Euler(0,0,s.Angle+s.Turn*u);
            }
        }
        private void Ground(int i,int cell,Vector2 c,float w,float h,float a,float angle=0,Color? hue=null)
        {
            if(i==ground.Count)ground.Add(NewInk(field));
            var pic=ground[i];pic.gameObject.SetActive(true);pic.uvRect=Cell(cell);
            Color tint=hue??Color.white;
            pic.color=new Color(tint.r,tint.g,tint.b,a);
            Position(pic.rectTransform,c);pic.rectTransform.sizeDelta=new Vector2(w,h);
            pic.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
        }
        private void Flames(float now)
        {
            int n=0;Vector2 last=Vector2.zero;
            foreach(var f in Session.Fires)
            {
                float a=Mathf.Clamp01((f.End-now)*2);
                Vector2 p=Spot(f.At);
                float pulse=Mathf.Sin(now*13+p.x*.1f);
                if(n>0 && (draft.Counts[21]>0||draft.Awaken[2]==1))
                {
                    int count=Mathf.Min(10,(int)(Vector2.Distance(last,p)/95));
                    for(int j=1;j<=count;j++)
                        Ground(n++,4,Vector2.Lerp(last,p,j/(count+1f)),214,133,.84f*a,Angle(last,p));
                }
                // 常驻火场：焦痕地纹 + 呼吸火环 + 立体火舌，与一闪而过的火浪区分。
                Ground(n++,4,p+Vector2.down*14,f.Radius*2.38f,205+10*pulse,a);
                Ground(n++,3,p+Vector2.down*8,f.Radius*1.46f,f.Radius*1.26f,.28f*a,now*10+p.x*.11f,FireInk);
                for(int j=-1;j<=1;j++)
                {
                    float flicker=Mathf.Sin(17*now+1.3f*j+p.x)+Mathf.Cos(11*now+4*j);
                    float height=(draft.Awaken[2]==2 && j==0?233:123)+18*flicker;
                    Ground(n++,5,p+new Vector2(f.Radius*.53f*j+flicker*5,-height*.35f),height*.93f,height,a*.9f,flicker*4);
                }
                last=p;
            }
            for(;n<ground.Count;n++)ground[n].gameObject.SetActive(false);
        }
        private void SpawnHero(int h)
        {
            var p=Spot(Session.Heroes[Session.Heroes.Count-1].Position);
            for(int i=0;i<4;i++)ui.Circle(army,"脚下暗影",p.x-63+i*6,p.y-10+i*2,126-i*12,28-i*4,new Color(.09f,.059f,.02f,.16f));
            var aura=ui.Picture(army,UiSkin.HeroAuraGlow,0,0,320,276);
            Pivot(aura.rectTransform,.5f,.5f);
            aura.color=new Color(1,1,1,0);officerAura[h]=aura;
            var figure=ui.Picture(army,"Game/Characters/"+TrioDraft.Ids[h],0,0,226,226);
            Pivot(figure.rectTransform,h==1?.56f:h==2?.44f:.48f,.14f);
            Position(figure.rectTransform,p);
            officers[h]=figure;castAt[h]=-10;face[h]=1;
        }
        private void HeroesView(float now)
        {
            for(int i=0;i<Session.Heroes.Count;i++)
            {
                int h=draft.Roster[i];var rt=officers[h].rectTransform;float t=now-castAt[h];
                var p=Spot(Session.Heroes[i].Position);
                float wind=h==0?.20f:h==1?.10f:.12f;
                float pull=Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/wind));
                float press=Mathf.Sin(Mathf.PI*Mathf.Pow(Mathf.Clamp01((t-wind)/.35f),.58f));
                float force=press*(h==1?26:h==0?17:7)-pull*6;
                rt.localScale=new Vector3(face[h],1,1);
                rt.localRotation=Quaternion.Euler(0,0,face[h]*(pull*6-press*(h==0?11:6)));
                Position(rt,p+new Vector2(force*face[h],1.2f*Mathf.Sin(now*2+h)-press*3));
                var aura=officerAura[h];
                if(aura)
                {
                    // 觉醒后脚下亮起本色气势环；未觉醒仅保留极淡轮廓。
                    int aw=draft.Awaken[h];Color tint=HeroInk(h);
                    float alpha=aw>0?.30f+.09f*Mathf.Sin(now*3.1f+h):0f;
                    if(t>=0f && t<.45f)alpha=Mathf.Max(alpha,Mathf.Clamp01(1f-t/.45f)*.42f);
                    aura.color=new Color(tint.r,tint.g,tint.b,alpha);
                    Position(aura.rectTransform,p+new Vector2(0,-86));
                    aura.rectTransform.localScale=Vector3.one*(1f+.05f*Mathf.Sin(now*2.7f+h));
                }
            }
        }
        private Troop GetSoldier(EnemyUnit e)
        {
            Troop s;
            if(troops.TryGetValue(e.Id,out s))return s;
            if(freeTroops.Count>0)s=freeTroops.Pop();
            else
            {
                s=new Troop();s.Root=ui.Rect(army,"敌军",0,0,1,1);
                ui.Circle(s.Root,"足影",-29,-7,58,16,new Color(.1f,.065f,.02f,.43f));
                s.Figure=ui.Box(s.Root,"兵",0,0,100,100,Color.white,false);
                s.Figure.preserveAspect=true;Pivot(s.Figure.rectTransform,.5f,.09f);
                s.Bar=ui.Box(s.Root,"剩余",-21,-82,42,4,UiFactory.Hex("D44327"),false);
                s.Warn=Type(s.Root,"",-128,-176,256,44,23,silk);
                s.Warn.gameObject.AddComponent<Shadow>().effectColor=Color.black;
            }
            s.Root.gameObject.SetActive(true);s.Root.SetAsLastSibling();s.Unit=e;
            s.Scale=e.Definition.IsBoss?178:e.Definition.Id=="elite"?116:92;
            s.Figure.rectTransform.sizeDelta=Vector2.one*s.Scale;
            s.Figure.sprite=ui.LoadSprite(e.Definition.SpriteId);
            s.Figure.color=Color.white;s.Red=s.Out=0;s.LastX=e.Position.X;s.Dir=1;
            s.Warn.gameObject.SetActive(e.Definition.IsBoss);
            troops.Add(e.Id,s);return s;
        }
        private void Soldiers(float now)
        {
            foreach(var e in Session.Enemies)GetSoldier(e);
            retired.Clear();
            foreach(var pair in troops)
            {
                Troop s=pair.Value;EnemyUnit e=s.Unit;bool boss=e.Definition.IsBoss;
                bool done=e.Health<=0||e.Progress>=1;
                if(done && s.Out==0)s.Out=now;
                float death=done?(now-s.Out)/.24f:0;
                if(death>=1){retired.Add(pair.Key);continue;}
                Vector2 pos=Spot(e.Position);
                if(Mathf.Abs(pos.x-s.LastX)>.1f) s.Dir=Mathf.Sign(pos.x-s.LastX);
                s.LastX=pos.x;
                if(!boss)pos.y+=(e.Id%5-2)*8.5f;
                float hit=Mathf.Clamp01((s.Red-now)*9);
                Position(s.Root,pos);
                var rt=s.Figure.rectTransform;
                rt.anchoredPosition=new Vector2(-s.Dir*(6*hit+21*death),Mathf.Abs(Mathf.Sin(now*13+e.Id))*3+death*6);
                rt.localScale=new Vector3(s.Dir,1,1);
                rt.localRotation=Quaternion.Euler(0,0,s.Dir*(hit*8+death*36+Mathf.Sin(now*12+e.Id)*2));
                s.Figure.material=hit>.52f?flash:null;
                s.Figure.color=new Color(1,1-hit*.36f,1-hit*.5f,1-death);
                s.Bar.enabled=!done && (boss || e.Health<e.MaxHealth);
                float w=boss?124:42;
                s.Bar.rectTransform.anchoredPosition=new Vector2(-w*.5f,s.Scale*.82f);
                s.Bar.rectTransform.sizeDelta=new Vector2(w*e.Health/e.MaxHealth,boss?7:4);
                if(boss)s.Warn.text=e.Definition.Name+(e.WarningUntil>now?"  蓄势！":"");
            }
            foreach(int id in retired){var s=troops[id];troops.Remove(id);s.Root.gameObject.SetActive(false);freeTroops.Push(s);}
        }
        private void Announce(string msg){report.text=msg;wordEnd=Session.Time+1.42f;}
        private static int ComboTier(int count){return count>=60?4:count>=40?3:count>=25?2:count>=12?1:0;}
        private static string ComboTitle(int tier){return tier>=4?"万人莫敌":tier==3?"势不可挡":tier==2?"所向披靡":tier==1?"横扫千军":"连破";}
        private void KillBurst(Vector2 p,int hero)
        {
            if(strokes.Count>=96)return;
            Color hue=HeroInk(hero);
            float tilt=(p.x+p.y*3f)%140f-70f;
            StrokeAt(hero==2?5:hero==0?0:2,p,p+new Vector2(0,-4),hero==2?90:76,hero==2?80:64,.27f,tilt,52,.9f,0,0,hue);
            for(int i=0;i<3 && strokes.Count<112;i++)
            {
                float r=i*2.17f+p.x*.013f;
                var v=new Vector2(Mathf.Cos(r)*54,Mathf.Sin(r)*40-20);
                StrokeAt(2,p,p+v,27,9,.22f+i*.025f,Angle(Vector2.zero,v),0,.9f,2,0,i==0?GoldInk:hue);
            }
        }
        private void OnEvent(BattleEvent e)
        {
            GameAudio.Event(e);
#if UNITY_EDITOR
            if(e.Kind=="trio_cleave" || e.Kind=="trio_surge" || (e.Kind=="trio_dash" && draft.Awaken[1]==2)) LastChain=e.Kind;
            if(e.Kind=="trio_crescent" || e.Kind=="trio_wanyue" || e.Kind=="trio_petal" || e.Kind=="trio_cross" || e.Kind=="trio_wave" || e.Kind=="trio_spark" || e.Kind=="trio_chain"){ LastArt=e.Kind;ArtEventCount++; }
#endif
            Vector2 a=Spot(e.Position),b=Spot(e.Target),up=new Vector2(0,-29);
            float angle=Angle(a,b);
            int h=e.HeroId=="guan_yu"?0:e.HeroId=="zhao_yun"?1:2;
            if(e.Kind=="trio_cast")
            {
                face[h]=b.x<a.x?-1:1;castAt[h]=Session.Time;
                a+=new Vector2(face[h]*52,-64);
                StrokeAt(h==0?0:h==1?2:5,a,a,148,105,.33f,face[h]<0?175:5,face[h]*-45,.9f);
                if(h!=2)StrokeAt(h==1?2:0,a,b+up,148,72,h==0?.20f:.1f,Angle(a,b),0,.72f,1);
                if(draft.Awaken[h]>0)
                {
                    StrokeAt(3,a+new Vector2(0,-14),a+new Vector2(0,-14),112,90,.3f,0,64,.55f,0,0,HeroInk(h));
                    flashPower=Mathf.Max(flashPower,.1f);
                }
            }
            else if(e.Kind=="trio_finish")
            {
                if(Session.Time>=wordEnd || report.text.StartsWith("连破",StringComparison.Ordinal))
                {
                    string name=h==0?(e.Text=="cleave"?"青龙续斩":"横斩"):h==1?(e.Text=="dash"?e.AttackSequenceId+" 段连突":"穿阵"):"火浪";
                    Announce(name+"　破 "+(int)e.Amount+" 人");
                }
                float r=170+Mathf.Min(120,(int)e.Amount*9);
                StrokeAt(3,b,b,r,r*.78f,.32f,28,96,.92f,0,0,GoldInk);
                StrokeAt(h==2?5:h==0?0:2,b,b,r*.86f,r*.7f,.3f,-22,-60,.82f,0,0,HeroInk(h));
                shake=Mathf.Max(shake,.13f);flashPower=Mathf.Max(flashPower,.28f);
            }
            else if(e.Kind=="trio_surge")
            {
                // 火浪：沿火带急速推进的亮焰锋线，与原地常燃火场区分。
                float line=Vector2.Distance(a,b);
                StrokeAt(4,(a+b)*.5f,(a+b)*.5f,line+152,e.SkillRange*1.24f,.34f,angle,0,.82f,0,0,new Color(1,.62f,.26f));
                StrokeAt(5,a+up,b+up,e.SkillRange*1.68f,186,e.Amount,0,0,.96f,1,0,new Color(1,.82f,.48f));
                StrokeAt(0,(a+b)*.5f+up,(a+b)*.5f+up,line+96,e.SkillRange*.62f,e.Amount+.1f,angle,0,.6f,0,0,FireInk);
                StrokeAt(3,b+up,b+up,e.SkillRange*1.9f,e.SkillRange*1.55f,.26f,32,70,.95f,0,0,GoldInk);
                flashPower=Mathf.Max(flashPower,.14f);
            }
            else if(e.Kind=="trio_mark")
            {
                StrokeAt(3,a+up,a+up,176,146,.25f,22,70,.97f,0,0,IceInk);
                StrokeAt(2,a+up,a+up,118,58,.2f,-16,30,.8f,0,0,Color.white);
            }
            else if(e.Kind=="trio_ember")StrokeAt(5,a+new Vector2(42*face[2],-79),b,112,102,e.Amount,angle+90,0,1,1,0,FireInk);
            else if(e.Kind=="trio_blast")
            {
#if UNITY_EDITOR
                BlastEvents++;
#endif
                float r=Mathf.Max(74,e.Amount);
                if(h==2)
                {
                    StrokeAt(5,b,b+up,r*1.85f,r*1.62f,.42f,0,0,.98f,0,0,FireInk);
                    StrokeAt(4,b,b,r*1.38f,r*1.18f,.36f,0,0,.7f,0,0,new Color(1,.62f,.26f));
                }
                else if(h==1)
                {
                    StrokeAt(3,b,b,r*1.72f,r*1.4f,.28f,25,82,.95f,0,0,IceInk);
                    StrokeAt(2,b,b+up,r*1.22f,r*.56f,.24f,-18,0,.72f,0,0,Color.white);
                }
                else
                {
                    StrokeAt(0,b,b,r*1.62f,r*1.3f,.3f,-25,72,.95f,0,0,JadeInk);
                    StrokeAt(3,b,b,r*1.22f,r*.98f,.26f,0,64,.76f,0,0,GoldInk);
                }
            }
            else if(e.Kind=="trio_crescent")
            {
                var dir=(b-a).normalized;
                StrokeAt(0,a-dir*46,b+dir*46,e.SkillRange*1.95f,112,e.Amount+.26f,angle,0,.96f,1,0,JadeInk);
                StrokeAt(3,b,b,e.SkillRange*1.9f,e.SkillRange*1.6f,.22f,0,72,.78f,0,0,GoldInk);
                flashPower=Mathf.Max(flashPower,.08f);
            }
            else if(e.Kind=="trio_wanyue")
            {
                var dir=(b-a).normalized;
                StrokeAt(0,a-dir*70,b+dir*70,e.SkillRange*2.1f,154,e.Amount+.24f,angle,0,.98f,0,0,JadeInk);
                StrokeAt(1,a-dir*46,b+dir*46,e.SkillRange*1.8f,196,e.Amount+.18f,angle,0,.56f,0,0,new Color(.9f,1f,.84f));
                StrokeAt(3,b,b,e.SkillRange*2.2f,e.SkillRange*1.8f,.26f,28,86,.9f,0,0,GoldInk);
                shake=Mathf.Max(shake,.13f);flashPower=Mathf.Max(flashPower,.22f);
            }
            else if(e.Kind=="trio_petal")
            {
                var dir=(b-a).normalized;
                StrokeAt(2,a-dir*26,b+dir*32,e.SkillRange*2.2f,104,e.Amount+.16f,angle,0,.92f,1,0,IceInk);
                StrokeAt(3,b,b,e.SkillRange*1.5f,e.SkillRange*1.25f,.16f,20,64,.6f,0,0,Color.white);
            }
            else if(e.Kind=="trio_cross")
            {
                var dir=(b-a).normalized;
                StrokeAt(3,a,a,e.SkillRange*2.0f,e.SkillRange*1.8f,e.Amount+.2f,angle+45,70,.9f,0,0,new Color(.78f,.94f,1f));
                StrokeAt(2,a-dir*52,b+dir*52,e.SkillRange*1.85f,124,e.Amount+.18f,angle,0,.88f,0,0,IceInk);
            }
            else if(e.Kind=="trio_wave")
            {
                var dir=(b-a).normalized;
                StrokeAt(2,a-dir*32,b+dir*32,e.SkillRange*1.95f,114,e.Amount+.16f,angle,0,.9f,1,0,new Color(.8f,.95f,1f));
            }
            else if(e.Kind=="trio_spark")
            {
                StrokeAt(5,a+up,b,e.SkillRange*1.45f,116,e.Amount,angle+90,0,.96f,1,0,FireInk);
                StrokeAt(3,b,b,e.SkillRange*1.9f,e.SkillRange*1.6f,.2f,0,64,.86f,0,0,GoldInk);
            }
            else if(e.Kind=="trio_chain")
            {
                StrokeAt(5,a+up,b+up,126,74,e.Amount+.16f,angle,0,.78f,1,0,new Color(1,.7f,.34f));
                StrokeAt(3,b,b,66,54,.15f,0,50,.58f,0,0,GoldInk);
            }
            else if(e.Kind.StartsWith("trio_",StringComparison.Ordinal))
            {
                a+=up;b+=up;
                bool dragon=e.Kind=="trio_dragon" || e.Kind=="trio_cleave";
                bool dash=e.Kind=="trio_dash";
                var dir=(b-a).normalized;
                if(dash)
                {
                    // 连突残影：拉长的枪纹与偏移枪影让高速折返看得清。
                    StrokeAt(2,a-dir*66,b-dir*18,214,64,e.Amount+.22f,angle,0,.66f,0,0,IceInk);
                    StrokeAt(2,a-dir*30+new Vector2(0,-22),b-dir*30+new Vector2(0,-22),166,38,e.Amount+.16f,angle,0,.5f,0,0,new Color(.84f,.95f,1f));
                    StrokeAt(2,a-dir*30+new Vector2(0,22),b-dir*30+new Vector2(0,22),166,38,e.Amount+.16f,angle,0,.5f,0,0,new Color(.84f,.95f,1f));
                    StrokeAt(3,b,b,118,98,e.Amount+.12f,28,72,.92f,0,0,IceInk);
                }
                if(e.Kind=="trio_cleave" || dash)
                    StrokeAt(3,a,a+up,dragon?204:135,dragon?152:96,.23f,angle,45,1,0,0,dash?IceInk:JadeInk);
                float w=h==0?335:308;
                if(dragon)StrokeAt(1,a-dir*138,b-dir*116,545,297,e.Amount+.16f,angle,0,1,0,0,new Color(.86f,1f,.9f));
                StrokeAt(h==0?0:2,a-dir*68,b-dir*68,w+e.SkillRange*.8f,e.SkillRange*(h==0?2:1.28f),e.Amount,angle+(h==0?47:0),h==0?-66:0,1,0,0,h==0?new Color(.94f,1f,.94f):Color.white);
                StrokeAt(h==0?0:2,(a+b)/2,(a+b)/2+up*.45f,Vector2.Distance(a,b)*1.1f,112,.32f,angle,0,.62f,0,e.Amount*.45f,h==0?JadeInk:Color.white);
            }
            else if(e.Kind=="hit")
            {
                killerOf[e.TargetEnemyId]=h;
                Troop s;
                if(troops.TryGetValue(e.TargetEnemyId,out s))s.Red=Session.Time+.12f;
                if(Session.Time>lastHit)
                {
                    lastHit=Session.Time+.042f;
                    a+=up;
                    Color spark=h==0?GoldInk:h==1?IceInk:new Color(1,.4f,.1f);
                    float strength=Mathf.Clamp(e.Amount/190f,.35f,1.45f);
                    if(Session.Time>=hitFreezeAt && shake<=0)
                    {
                        freeze=h==0?.03f:.019f;
                        shake=Mathf.Max(shake,h==0?.1f:.062f);
                        hitFreezeAt=Session.Time+.22f;
                    }
                    StrokeAt(h==2?5:3,a,a+up*.5f,(h==0?138:94)*(.82f+strength*.32f),(h==2?105:76)*(.82f+strength*.28f),.18f,h==2?0:e.TargetEnemyId*31,0,.97f,0,0,spark);
                    for(int i=0;i<5 && strokes.Count<104;i++)
                    {
                        float r=i*1.69f+e.TargetEnemyId;
                        var v=new Vector2(Mathf.Cos(r)*69,Mathf.Sin(r)*46-27)*(.72f+strength*.48f);
                        StrokeAt(2,a,a+v,33,10,.24f+i*.025f,Angle(Vector2.zero,v),0,.94f,2,0,i==0?Color.white:spark);
                    }
                }
            }
            else if(e.Kind=="kill")
            {
                int kh=2;
                if(killerOf.TryGetValue(e.TargetEnemyId,out kh))killerOf.Remove(e.TargetEnemyId);
                KillBurst(Spot(e.Position),kh);
                if(Session.Time-lastKill>.52f){streak=0;streakTier=0;}
                lastKill=Session.Time;streak++;
#if UNITY_EDITOR
                if(streak>PeakCombo)PeakCombo=streak;
#endif
                int tier=ComboTier(streak);
                if(tier>streakTier && Session.Time>=quietUntil)
                {
                    streakTier=tier;
                    freeze=Mathf.Min(.085f,.022f+streak*.0014f);
                    shake=Mathf.Min(.32f,.09f+streak*.0046f);
                    flashPower=Mathf.Max(flashPower,.24f+Mathf.Min(.45f,streak*.012f));
                    quietUntil=Session.Time+.72f;
                    if(wordEnd<Session.Time)Announce(ComboTitle(tier)+"  "+streak+" 人");
                }
            }
            else if(e.Kind=="wave"){streak=0;streakTier=0;if(Session.CurrentWave%6==0)Announce("敌将压阵");}
            else if(e.Kind=="leak")Announce("城防  −"+(int)e.Amount);
        }
        private void AdvanceView(float dt,int factor)
        {
            float delta=dt*factor;
            if(freeze>0){freeze-=dt;return;}
            Session.Tick(delta);
            float now=Session.Time;
            foreach(var e in Session.DrainEvents())OnEvent(e);
            if(shake>0)shake=Mathf.Max(0,shake-dt);
            if(flashPower>0)flashPower=Mathf.Max(0,flashPower-dt*2.3f);
            if(streak>0 && now-lastKill>.55f){streak=0;streakTier=0;}
            board.anchoredPosition=new Vector2(Mathf.Sin(109*now)*31*shake,Mathf.Sin(67*now)*18*shake);
            if(!flashOverlay)flashOverlay=ui.Box(air,"战意闪白",0,0,1920,1080,new Color(1,.93f,.72f,0),false);
            flashOverlay.color=new Color(1,.92f,.7f,Mathf.Clamp01(flashPower)*.26f);
            flashOverlay.rectTransform.SetAsLastSibling();
            Soldiers(now);HeroesView(now);Flames(now);Paint(now);
            if(Session.FocusPoint.HasValue)
            {
                if(!focusMark){focusMark=NewInk(air);focusMark.uvRect=Cell(3);}
                focusMark.gameObject.SetActive(true);Position(focusMark.rectTransform,Spot(Session.FocusPoint.Value));
                focusMark.rectTransform.sizeDelta=Vector2.one*(102+Mathf.Sin(now*9)*14);
                focusMark.color=HeroInk(0);
            }
            else if(focusMark)focusMark.gameObject.SetActive(false);
            report.color=new Color(1,.88f,.57f,Mathf.Clamp01((wordEnd-now)*3));
            if(combo)
            {
                if(streak>=2 && Session.State==BattleState.Running && mode==0)
                {
                    int tier=ComboTier(streak);
                    float weight=Mathf.Clamp01(streak/40f);
                    combo.text=(tier>0?ComboTitle(tier):"连破")+" ×"+streak;
                    combo.color=Color.Lerp(UiFactory.Hex("F7DFAC"),UiFactory.Hex("FFD166"),weight);
                    combo.rectTransform.localScale=Vector3.one*(1f+.06f*weight+.025f*Mathf.Sin(now*17f));
                }
                else {combo.text="";combo.rectTransform.localScale=Vector3.one;}
            }
            if(now>=refreshAt){RefreshHud();GameAudio.SyncBattle(Session);refreshAt=now+.1f;}
        }
    }
}

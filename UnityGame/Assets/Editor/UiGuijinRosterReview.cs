using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 本地取证专用，独立试招、内存档。阵位、施法和伤害由实际游戏计算。
public static class UiGuijinRosterReview
{
    const BindingFlags P = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
    static object Field(object o, string key) { return o.GetType().GetField(key,P).GetValue(o); }
    static object Call(object o, string key, params object[] args) {return o.GetType().GetMethod(key,P).Invoke(o,args);}
    static string dir;
    static UiRefinementChecks.Scene scene;
    static List<string> table = new List<string>{"sample,units,fx,numbers,reference,hiddenByHeroes,hiddenTotal"};
    static void Save(string name) {UiMobileChecks.Capture(scene,1920,1080,Path.Combine(dir,name+".png"));}
    static int Delta(Color32 a,Color32 b) {return Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);}
    static Color32[] Shot(){
        var rt=RenderTexture.GetTemporary(960,540,24);
        var camera=scene.Camera;
        var prev=RenderTexture.active;
        camera.targetTexture=rt;
        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture.active=rt;
        var pixels=new Texture2D(960,540,TextureFormat.RGB24,false);
        pixels.ReadPixels(new Rect(0,0,960,540),0,0); pixels.Apply();
        var data=pixels.GetPixels32();
        UnityEngine.Object.DestroyImmediate(pixels);
        camera.targetTexture=null; RenderTexture.active=prev; RenderTexture.ReleaseTemporary(rt);
        return data;
    }
    static CanvasGroup Layer(EndlessStage s,string n){
        var g=((RectTransform)Field(s,n)).gameObject;
        var layer = g.GetComponent<CanvasGroup>();return layer ? layer : g.AddComponent<CanvasGroup>();
    }
    static void Measure(EndlessStage s,string key){
        var front=Layer(s,"frontTroops");var units=Layer(s,"troopLayer"); var heroes=Layer(s,"heroLayer");var fx=Layer(s,"air");
        Func<int[]> signal=()=>{
            var a=Shot();front.alpha=units.alpha=0;var b=Shot();front.alpha=units.alpha=1;
            var diff=new int[a.Length];
            for(int j=0;j<a.Length;j++)diff[j]=Delta(a[j],b[j]);
            return diff;
        };
        var real=signal();fx.alpha=0;var body=signal();heroes.alpha=0;var control=signal();
        heroes.alpha=1;fx.alpha=1;Canvas.ForceUpdateCanvases();
        int total=0,byBody=0,all=0;
        for(int j=0;j<control.Length;j++){
            if(control[j]<60)continue;
            total++;
            if(body[j]*2<control[j])byBody++;
            if(real[j]*2<control[j])all++;
        }
        int effects=((RectTransform)Field(s,"air")).GetComponentsInChildren<Image>().Count(x=>x.enabled && x.sprite && x.name.StartsWith("V2Fx_") && x.color.a>.1f);
        string row=string.Join(",",new object[]{key,s.Session.Enemies.Count,effects,s.V2ActiveDamageNumbers,total,byBody,all});
        Debug.Log("SAMPLE "+row);table.Add(row);
        if(total==0)throw new Exception("空敌军层");
        File.WriteAllLines(Path.Combine(dir,"review.csv"),table);
    }
    static void PositionLine(BattleSession sim){
        int index=0;
        foreach(var e in sim.Enemies.ToArray()){
            var route=(RouteDefinition)Field(e,"Route");

            // 将敌军放到实际行军路线最靠近各阵位的路段。提高耐久，避免最后几人被首击清空。
            var dest=sim.PostPosition(index%5);
            float len=0,best=100000,at=0;
            for(int j=1;j<route.Points.Count;j++){
                var a=route.Points[j-1];var b=route.Points[j];float l=Point2.Distance(a,b);
                for(int k=0;k<=100;k++){
                    var v=new Point2(a.X+(b.X-a.X)*k/100,a.Y+(b.Y-a.Y)*k/100);
                    var d=Point2.Distance(v,dest);
                    if(d<best){best=d;at=len+l*k/100;}
                }
                len+=l;
            }
            int group=index/5;
            float offset=group==0?-16:((group%2==1)?-1:1)*((group+1)/2)*70-16;
            typeof(EnemyUnit).GetField("Travelled",P).SetValue(e,Mathf.Clamp(at+offset,1,len-1));
            typeof(BattleSession).GetMethod("Place",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{e});
            e.MaxHealth=e.Health=50000;
            index++;
        }
    }
    static void Trial(GameDatabase db,int[] ids,int route,string mode,int n){
        var store=new EndlessStorage((k,f)=>f,(k,v)=>{},()=>{});
        using(var s=new EndlessStage(new UiFactory(),scene.Root,db,store)){
            Action<string> button=name=>scene.Root.GetComponentsInChildren<Button>().First(b=>b.name==name && b.interactable).onClick.Invoke();
            button("演练试招");
            button("觉醒试招");
            var sim=s.Session;var d=sim.Endless;
            d.Opening.Clear(); d.Opening.Add(ids[0]);Call(s,"PickOpening",ids[0]);button("觉醒_"+route);
            typeof(EndlessDraft).GetProperty("Funds").GetSetMethod(true).Invoke(d,new object[]{5000});
            foreach(int h in ids.Skip(1)){
                if(!d.Opening.Contains(h))d.Opening[0]=h;
                if(!sim.HireEndlessChoice(h,d.Roster.Count))throw new Exception("招募失败 "+h+" "+d.Roster.Count+" "+d.Guests.Count);
                Call(s,"SpawnHero",h);
                for(int k=0;k<3 && d.V2.Heroes[h].BasicCount<3;k++)Call(d.V2,"TeachBasic",h);
                Call(d,"SetPending",h);
                if(!sim.EndlessAwaken(route))throw new Exception("无法觉醒");
            }
            if(mode!="gate" && mode!="flow")PositionLine(sim);
            s.ReduceFlash=mode=="dim";
            var ready=(float[])Field(sim,"readyEndless");
            if(mode!="flow")for(int k=0;k<5;k++)ready[ids[k]]=sim.Time+.35f+(mode=="offset"?.12f*k:0);
            s.ObserveFrames=true;
            int maxFx=0, maxPush=0;
            var troops=(System.Collections.IDictionary)Field(s,"troops");
            var label=mode+"-"+n+"-"+route;
            int limit=mode=="flow"?360:mode=="offset"?110:36; int peak=0;var frames=new List<string>{"frame,mode,time,enemies,fx,damage"};
            for(int t=0;t<limit;t++){
                s.Step(1f/30f);
                maxFx=Math.Max(maxFx,s.V2ActiveSpriteFxCount);
                if (mode=="line" && t==8) {
                    var front=(RectTransform)Field(s,"frontTroops");
                    var back=(RectTransform)Field(s,"troopLayer");
                    var heroes=(RectTransform)Field(s,"heroLayer");
                    if (front.childCount==0 || back.childCount==0 || front.GetSiblingIndex()<=heroes.GetSiblingIndex() ||
                        heroes.GetSiblingIndex()<=back.GetSiblingIndex()) throw new Exception("阵前分层异常 "+label);
                }
                if(t<35)
                    foreach(object unit in troops.Values) {
                        int push=Mathf.RoundToInt((float)Field(unit,"HitPush"));
                        if (s.ReduceFlash && push>0) throw new Exception("减闪模式受击位移 "+label);
                        maxPush=Math.Max(push,maxPush);
                    }
                if(mode=="flow"){
                    int fx=s.V2ActiveSpriteFxCount;
                    frames.Add(t+","+s.Mode+","+sim.Time.ToString("F2")+","+sim.Enemies.Count+","+fx+","+s.V2ActiveDamageNumbers);
                    if((t==8||t==18||t==21||t==58||t==114||t==179||t==225||t==319 || (t>40 && fx>peak && fx>45))){
                       Save(label+"-"+t);
                       if(t==18||t==21)Measure(s,label+"-"+t);
                    }
                    if(t>40)peak=Math.Max(fx,peak);
                    if(s.Mode!=0){Debug.Log("stop at "+t+" mode "+s.Mode);break;}
                    continue;
                }
                if(mode=="offset" ? (t==19||t==27||t==35||t==54||t==81||t==102) :
                    (t==8||t==15||t==19||t==22||t==26||t==31)){
                    string key=label+"-"+t;
                    Save(key);
                    if(t==8||t==19||t==22||t==26||mode=="offset")Measure(s,key);
                }
            }
            if(mode=="flow")File.WriteAllLines(Path.Combine(dir,label+".csv"),frames);
            var acts=s.FrameObservations.Where(o=>o.Event.Kind=="v2_effect" && (o.Event.ActionKey??"").Contains("ult_"));
            if (maxFx>=96)throw new Exception("特效池占满 "+label);
            if (acts.Select(x=>x.Event.HeroId).Distinct().Count()!=5)throw new Exception("未触发全部五人绝技 "+label);
            if (mode=="line" && n==2 && route==2 && maxPush<10)throw new Exception("未观测到重击反馈");
            Debug.Log("FRONTLINE "+label+" peak="+maxFx+" push="+maxPush);
            string summary=label+" "+string.Join(",",acts.Select(x=>x.DisplayFrame+"="+x.Event.ActionKey));
            Debug.Log("CAST "+summary);File.AppendAllText(Path.Combine(dir,"casts.txt"),summary+"\n");
        }
    }
    public static void CheckAll(){ Run(); table.RemoveRange(1,table.Count-1); Flow(); }
    public static void Flow(){
        var db=JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        dir=UiCheckOutput.Prepare("guijin-frontline-flow");
        using(scene=new UiRefinementChecks.Scene(db)){
            SafeAreaLayout.Apply(scene.Root,1920,1080,new Rect(0,0,1920,1080));
            int[][] teams={new[]{0,1,4,3,7},new[]{2,9,10,12,5},new[]{11,13,14,8,6}};
            for(int n=0;n<3;n++)for(int route=1;route<=2;route++)Trial(db,teams[n],route,"flow",n);
        }
        Debug.Log("FLOW DONE");
    }
    public static void Run(){
        var db=JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        dir=UiCheckOutput.Prepare("guijin-frontline-review");
        using(scene=new UiRefinementChecks.Scene(db)){
            SafeAreaLayout.Apply(scene.Root,1920,1080,new Rect(0,0,1920,1080));
            int[][] teams={new[]{0,1,4,3,7},new[]{2,9,10,12,5},new[]{11,13,14,8,6}};
            for(int n=0;n<3;n++)for(int route=1;route<=2;route++)Trial(db,teams[n],route,"line",n);
            for(int n=0;n<3;n++)Trial(db,teams[n],n==1?1:2,"gate",n);
            Trial(db,teams[1],1,"dim",1);
            Trial(db,teams[1],1,"offset",1);
        }
        Debug.Log("REVIEW DONE");
    }
}


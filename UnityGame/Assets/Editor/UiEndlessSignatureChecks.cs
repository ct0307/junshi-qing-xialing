using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

public static partial class UiEndlessChecks
{
    private static EndlessStage SignatureStage(UiRefinementChecks.Scene scene, GameDatabase db, int lead)
    {
        int seed = 1;
        while (!new EndlessDraft(seed).Opening.Contains(lead)) seed++;
        var stage = new EndlessStage(new UiFactory(), scene.Root, db,
            new EndlessStorage((k,f)=>f, (k,v)=>{}, ()=>{}), null, true, seed);
        Press(scene.Root, "招募_" + lead);
        F1StopWaves(stage.Session);
        stage.Session.DrainEvents();
        return stage;
    }

    private static RawImage[] ActiveEffects(EndlessStage stage)
    {
        return ((RectTransform)GetPrv(stage, "air")).GetComponentsInChildren<RawImage>()
            .Where(i=>i.color.a > .01f && i.texture == (Texture2D)GetPrv(stage,"signature")).ToArray();
    }

    private static void CheckSignatureCells(UiRefinementChecks.Scene scene, GameDatabase db, string output)
    {
        string[] primary = "cut pierce fire roar charge arrow fan spin counter shadow frost rush seed leap bomb".Split(' ');
        string[] finisher = "dragon return chibi echo charge arrow fan whirl counter shadowburst shatter_ring overlord_land blast blast blast".Split(' ');
        string[] labels = "续刀 返刺 赤壁 传声1 回环 归心 破阵 古之恶来 独眼 影印结算 碎玉惊雷 江东小霸王 夷陵伏火 百骑劫营 一炮定音".Split(' ');
        var unique = new HashSet<Rect>();
        for (int h=0;h<15;h++)
        using (var stage=SignatureStage(scene,db,h))
        {
            var s=stage.Session;
            var tex=(Texture2D)GetPrv(stage,"signature");
            if (!tex) throw new Exception("缺少攻击图集");
            var ready=(float[])GetPrv(s,"readyEndless");
            for (int i=0;i<ready.Length;i++) ready[i]=1000000;
            for (int phase=0;phase<3;phase++)
            {
                if (phase==2) s.Endless.Awaken[h]=h==0||h==1||h==7||h==9||h==13 ? 1 : 2;
                string kind=phase==0?primary[h]:finisher[h];
                string key=phase==2 && h<3 ? new[]{"guan.chain","zhao.return","zhou.chibi"}[h] : kind;
                var ev=new BattleEvent { Kind=phase==1 ? "hit" : "endless_"+kind,
                    HeroId=EndlessRoster.Get(h).Id, Text=phase==2?labels[h]:"测试",
                    ActionKey=key,AttackSequenceId=101+phase,Phase=h==14 && phase==0?"launch":"cast",
                    ActualDamage=100,TargetEnemyId=1,SkillRange=126,OccurredAt=s.Time,
                    Position=new Point2(750,530),Target=new Point2(1120,530),ImpactAt=s.Time+.06f };
                F1Inject(s,ev);
                stage.Step(.04f);stage.Step(.04f);
                var pics=ActiveEffects(stage);
                int ix=h*3+phase;
                if (pics.Length!=1 || Mathf.RoundToInt(pics[0].uvRect.xMin*8)!=ix%8 ||
                    Mathf.RoundToInt(pics[0].uvRect.yMin*6)!=5-ix/8 || !unique.Add(pics[0].uvRect))
                    throw new Exception("图格错误 "+h+" "+phase+" 数量 "+pics.Length);
                if (phase==2 && (h==1 || h==2 || h==10))
                {
                    stage.Step(.06f);Shot(scene,output,"finish-"+h);
                }
                for (int t=0;t<12;t++) stage.Step(.05f);
                if (ActiveEffects(stage).Length!=0) throw new Exception("特效残留");
            }
            if (h==1)
            {
                F1Inject(s,new BattleEvent{Kind="endless_zhao_mark_expire",HeroId="zhao_yun",TargetEnemyId=1});
                stage.Step(.05f);
                if (ActiveEffects(stage).Length!=0) throw new Exception("枪印过期发光");
                SetPrv(stage,"signature",null);
                F1Inject(s,new BattleEvent{Kind="endless_pierce",ActionKey="zhao.pierce",HeroId="zhao_yun",
                    Position=new Point2(630,520),Target=new Point2(1060,520),SkillRange=52});
                stage.Step(.04f);
                if (!((RectTransform)GetPrv(stage,"air")).GetComponentsInChildren<RawImage>().Any(x=>x.texture && x.color.a>0 && x.material.shader.name=="Yanyi/InkEdge"))
                    throw new Exception("旧图集回退失败");
            }
        }
        Debug.Log("VFX cells="+unique.Count+" expire/fallback OK");
    }

    private static string SignatureBattle(UiRefinementChecks.Scene scene, GameDatabase db, string output, int speed, bool reduce, bool enabled)
    {
        using (var stage=SignatureStage(scene,db,1))
        {
            var s=stage.Session;
            int[] lineup={1,2,10,7,4};
            var posts=(Point2[])typeof(BattleSession).GetField("endlessPosts",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            for(int i=0;i<5;i++)
            {
                int h=lineup[i];s.Endless.Awaken[h]=h==10?2:1;
                for(int k=0;k<9;k++) s.Endless.Levels[h*9+k]=k<3?3:1;
                if(i>0)
                {
                    s.Endless.Roster.Add(h);
                    s.Heroes.Add(new HeroUnit{Definition=db.FindHero(EndlessRoster.Get(h).Id),Position=posts[i],SlotId=i+1});
                    CallPrv(stage,"SpawnHero",h);
                }
                else ((Image[])GetPrv(stage,"officers"))[h].sprite=new UiFactory().LoadSprite("Game/Endless/AwakenV11/zhao_yun_a");
            }
            for(int i=0;i<44;i++) F1Spawn(s,db,i==30?"boss_zhang_jiao":"infantry",i%4==0?600:50000,i<29 ? 680+35*i : 2850+26*(i-29));
            stage.ReduceFlash=reduce;stage.FeedbackEnabled=enabled;
            if(speed==2) Press(scene.Root,"同步");
            int peak=0,frames=0;
            for(int i=0;i<720/speed;i++)
            {
                stage.Step(1f/60);
                if (enabled && !reduce && i % 5 == 0 && i < 180)
                    Shot(scene,output,"frame-"+speed+"-"+(i/5).ToString("D2"),960,540);
                var pics=ActiveEffects(stage);
                peak=Math.Max(peak,pics.Length);
                if(reduce && ((Image)GetPrv(stage,"flashOverlay")).color.a>0)throw new Exception("减闪未生效");
                if(enabled && frames==0 && pics.Length>=4)
                {
                    Shot(scene,output,"battle-"+speed+(reduce?"-reduce":""));
                    frames++;
                }
            }
            foreach(int h in lineup) if(s.EndlessDamage[h]<=0)throw new Exception("未接敌 "+h);
            if(enabled && frames==0) throw new Exception("同屏样本不足 "+peak);
            stage.Suspend();
            if(ActiveEffects(stage).Length!=0)throw new Exception("暂停未清空");
            Debug.Log("VFX battle "+speed+"x reduce="+reduce+" feedback="+enabled+" peak="+peak+" hits="+stage.HitCount+" kills="+s.DefeatedCount);
            return s.Time+"|"+s.CastleHealth+"|"+s.DefeatedCount+"|"+string.Join(",",s.EndlessDamage)+"|"+string.Join(",",s.EndlessKills);
        }
    }

    public static void RunSignature()
    {
        string output=Environment.GetEnvironmentVariable("YANYI_SIGNATURE_OUTPUT");
        if(string.IsNullOrEmpty(output)||Directory.Exists(output))throw new IOException("请使用新的取证目录");
        Directory.CreateDirectory(output);
        var db=JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        using(var scene=new UiRefinementChecks.Scene(db))
        {
            CheckSignatureCells(scene,db,output);
            string reference=SignatureBattle(scene,db,output,1,false,false);
            if(SignatureBattle(scene,db,output,1,false,true)!=reference ||
               SignatureBattle(scene,db,output,2,false,true)!=reference ||
               SignatureBattle(scene,db,output,2,true,true)!=reference)throw new Exception("特效影响结算");
            Debug.Log("VFX PASS "+reference);
        }
    }
}

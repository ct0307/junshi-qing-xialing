using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

public static class UiTrioChecks
{
    private static void CheckRecruitCards(RectTransform root)
    {
        foreach (var button in root.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("招募_") || b.name.StartsWith("候选_")))
        {
            var art = (RectTransform)button.transform.Find("招募立绘");
            var strip = (RectTransform)button.transform.Find("招式墨底");
            if (art == null || strip == null || art.anchoredPosition.y - art.rect.height <= strip.anchoredPosition.y)
                throw new Exception("招募立绘侵入名签 " + button.name);
            var lines = button.GetComponentsInChildren<Text>().Where(t => !string.IsNullOrEmpty(t.text)).ToArray();
            if (lines.Length != 3) throw new Exception("招募卡缺少姓名招式、说明或费用 " + button.name);
            float bottom = strip.anchoredPosition.y;
            foreach (Text line in lines)
            {
                UiTypographyChecks.Check(line, button.name + line.text, true);
                if (line.rectTransform.anchoredPosition.y > bottom) throw new Exception("招募卡图文重叠 " + button.name);
                bottom = line.rectTransform.anchoredPosition.y - line.rectTransform.rect.height;
            }
        }
    }
    private static void Press(RectTransform root,string name)
    {
        var b=root.GetComponentsInChildren<Button>().FirstOrDefault(x=>x.name==name);
        if(!b || !b.interactable)throw new Exception("按钮不可用 "+name);
        b.onClick.Invoke();
    }
    private static void StepUntilFunds(TrioStage stage,int funds)
    {
        int guard=0;
        while(stage.Session.Trio.Funds<funds && guard++<12000) stage.Step(.05f);
        if(stage.Session.Trio.Funds<funds) throw new Exception("军功积累失败 "+funds);
    }
    private static void GuaranteeOffer(TrioStage stage,RectTransform r,int targetId)
    {
        var d=stage.Session.Trio;
        for(int tries=0;tries<60;tries++)
        {
            int need=d.Cost(targetId)+(d.Offers.Contains(targetId)?0:20);
            StepUntilFunds(stage,need);
            if(d.Offers.Contains(targetId)) return;
            Press(r,"强化");
            if(!d.CanRefresh) throw new Exception("无法重抽寻找 "+targetId);
            Press(r,"重抽  20");
            Press(r,"返回战场");
        }
        throw new Exception("未抽到目标牌 "+targetId);
    }
    private static void BuyCard(TrioStage stage,RectTransform r,int targetId,string captureName,Action<string> capture)
    {
        var d=stage.Session.Trio;
        GuaranteeOffer(stage,r,targetId);
        Press(r,"强化");
        if(captureName!=null) capture(captureName);
        Press(r,"强化_"+targetId);
        if(d.Pending>=0) throw new Exception("秘传意外触发觉醒");
    }
    private static void WaitArt(TrioStage stage,string captureName,Action<string> capture,string label)
    {
        int before=stage.ArtEventCount,guard=0;
        while(guard++<4000)
        {
            stage.Step(1f/30);
            if(stage.ArtEventCount>before && stage.ActiveStrokes>0) break;
        }
        if(stage.ArtEventCount<=before) throw new Exception("未触发秘传表现 "+label);
        stage.Step(1f/30);stage.Step(1f/30);
        if(captureName!=null) capture(captureName);
    }
    public static void Run()
    {
        var db=JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        string output = UiCheckOutput.Prepare("trio");
        using(var scene=new UiRefinementChecks.Scene(db))
        {
            Action<string> capture=file=>UiMobileChecks.Capture(scene,1920,1080,Path.Combine(output,file+".png"));
            using(var stage=new TrioStage(new UiFactory(true),scene.Root,db))
            {
                var r=scene.Root;
                CheckRecruitCards(r);
                capture("draft");
                for(int h=0;h<3;h++)
                {
                    Press(r,"招募_"+h);
                    if(!r.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("点研习")))throw new Exception("缺少触屏研习提示");
                    var s=stage.Session;var d=s.Trio;
                    Press(r,"强化");
                    if(h==0)capture("offer");
                    Press(r,"强化_"+d.Offers[0]);
                    if(d.Funds!=0)throw new Exception("开局消费失败");
                    for(int i=0;i<160;i++)stage.Step(1f/30);
                    capture("first-"+h);
                    int guard=0;
                    while(d.Awaken[h]==0 && ++guard<3200)
                    {
                        stage.Step(.05f);
                        int pick=-1,best=int.MaxValue;
                        foreach(int id in d.Offers){int c=d.Cost(id);if(c<=d.Funds && c<best){best=c;pick=id;}}
                        if(pick>=0)
                        {
                            Press(r,"强化");
                            Press(r,"强化_"+pick);
                            if(d.Pending>=0){if(h==0)capture("awaken");Press(r,"觉醒_"+(h==1?1:0));}
                        }
                    }
                    if(d.Awaken[h]==0 || s.CurrentWave<2)throw new Exception("觉醒失败 "+h);
                    string wanted=new[]{"trio_cleave","trio_dash","trio_surge"}[h];
                    for(int k=0;k<1500;k++)
                    {
                        stage.Step(1f/30);
                        if(stage.LastChain==wanted && stage.ActiveStrokes>0)break;
                    }
                    if(stage.LastChain!=wanted)throw new Exception("未触发 "+wanted);
                    stage.Step(1f/30);stage.Step(1f/30);
                    capture("skill-"+h);
                    // B7：觉醒后秘传武技与化境二次质变。
                    int art1=TrioDraft.ArtId(h,0,1);
                    BuyCard(stage,r,art1,h==0?"art-offer":null,capture);
                    WaitArt(stage,"art-skill-"+h,capture,"初悟"+h);
                    if(d.ArtLevel(h,0)!=1)throw new Exception("秘传初悟未记录 "+h);
                    if(h==0)
                    {
                        int art2=TrioDraft.ArtId(0,0,2);
                        BuyCard(stage,r,art2,null,capture);
                        WaitArt(stage,"art2-skill",capture,"化境0");
                        if(d.ArtLevel(0,0)!=2)throw new Exception("秘传化境未记录");
                        // 集齐三式初悟后解锁「将魂淬炼」，验证军功持续消耗入口。
                        BuyCard(stage,r,TrioDraft.ArtId(0,1,1),null,capture);
                        BuyCard(stage,r,TrioDraft.ArtId(0,2,1),null,capture);
                        BuyCard(stage,r,TrioDraft.TemperBaseId,"temper-offer",capture);
                        if(d.TemperLevel(0)<1)throw new Exception("将魂淬炼未生效");
                    }
                    stage.Suspend();float t=s.Time;stage.Step(.1f);
                    if(s.Time!=t || s.State!=BattleState.Paused)throw new Exception("暂停失败");
                    Press(r,"重新选将");
                }
                Press(r,"招募_0");Press(r,"招募");
                int next=stage.Session.Trio.Guests[0];
                CheckRecruitCards(r);
                capture("recruit");
                Press(r,"返回战场");Press(r,"招募");Press(r,"随机招募  100");
                if(stage.Session.Trio.Roster[1]!=next || stage.Session.Trio.Funds!=0)throw new Exception("随机增援失败");
                for(int i=0;i<900 && stage.Session.Trio.Funds<stage.Session.Trio.Price;i++)stage.Step(.04f);
                Press(r,"招募");Press(r,"招募_"+stage.Session.Trio.Guests[0]);
                Press(r,"同步 1×");
                for(int i=0;i<160;i++)stage.Step(.02f);
                capture("squad");
                // 等一次真实群战连破，记录割草爽感画面。
                int mow=0;
                while(mow<3000 && (stage.PeakCombo<8 || stage.ActiveStrokes<8 || string.IsNullOrEmpty(stage.ComboText))){stage.Step(.025f);mow++;}
                capture("mow");
                if(stage.PeakCombo<5)throw new Exception("未出现群战连破");
                Press(r,"战绩");capture("report");Press(r,"继续守关");
                if(stage.Session.Heroes.Count!=3 || stage.Session.State!=BattleState.Running)throw new Exception("混编失败");
                Press(r,"暂停");Press(r,"重新选将");Press(r,"招募_1");
                Press(r,"强化");Press(r,"重抽  20");
                if(stage.Session.Trio.Funds!=80)throw new Exception("重抽扣费失败");
                Press(r,"返回战场");
                for(int i=0;i<4600 && stage.Session.State==BattleState.Running;i++)stage.Step(.1f);
                if(stage.Session.State!=BattleState.Defeat)throw new Exception("城破结算失败");
                capture("defeat");Press(r,"重新选将");
                if(stage.Session.Trio.Funds!=200 || stage.Session.Heroes.Count!=0)throw new Exception("重开重置失败");
                Debug.Log("TrioB7 UI验收通过 "+output+" peakCombo="+stage.PeakCombo);
            }
        }
    }
}

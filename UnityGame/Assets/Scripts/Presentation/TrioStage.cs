using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 独立试玩入口。只由带 YANYI_TRIO 标记的构建和专项验收创建。
    public sealed partial class TrioStage : IDisposable
    {
        private readonly UiFactory ui;
        private readonly GameDatabase db;
        private readonly RectTransform root;
        private RectTransform page, board, popup, field, army, air, hud;
        private Text stats, purse, report, guidance, hireLabel, speedLabel, trainLabel, combo;
        private readonly Text[] badges=new Text[3];
        private readonly Color silk=UiFactory.Hex("FFF0CB"), gold=UiFactory.Hex("F1C775");
        private readonly string[] role={"刀势重斩","银枪穿阵","连营火攻"};
        private readonly string[] intro={"蓄势横扫，一刀劈开整列敌军","直刺队尾，枪影折返连破数阵","提前布火，在路口截住援兵"};
        private readonly string[] tone={"164A3D","254458","663028"};
        private int speed=1, mode, seed=Environment.TickCount;
        private bool starting=true;
        private TrioDraft draft { get { return Session.Trio; } }
        public BattleSession Session { get; private set; }

        public TrioStage(UiFactory ui,RectTransform root,GameDatabase db)
        {
            this.ui=ui;this.root=root;this.db=db;
            InitInk();
            Restart();
        }
        private void Restart()
        {
            Remove(page); ResetEffects(); starting=true;speed=1;
            Session=BattleSession.CreateTrio(db,JsonUtility.FromJson<LevelDefinition>(JsonUtility.ToJson(db.FindLevel("huangjin"))),++seed);
            GameAudio.ShowMenu();
            page=ui.Rect(root,"三将演武",0,0,1920,1080);
            ui.Box(page,"墨底",-1920,-1080,5760,3240,UiFactory.Hex("101F1E"),false);
            board=ui.Rect(page,"黄巾古道",0,0,1920,1080);
            var map=ui.Picture(board,db.FindLevel("huangjin").MapResource,0,0,1920,1080);
            map.color=new Color(.80f,.81f,.78f);
            field=ui.Rect(board,"地面",0,0,1920,1080);
            army=ui.Rect(board,"兵将",0,0,1920,1080);
            air=ui.Rect(board,"锋芒",0,0,1920,1080);
            MakeHud();
            Show(1);
        }
        private static void Remove(RectTransform rt)
        {
            if(!rt) return;
            rt.gameObject.SetActive(false);
            if(Application.isPlaying) UnityEngine.Object.Destroy(rt.gameObject);
            else UnityEngine.Object.DestroyImmediate(rt.gameObject);
        }
        private Text Type(Transform rt,string value,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter)
        { return ui.Label(rt,value,x,y,w,h,size,color,align); }
        private UiButton Button(Transform par,string label,float x,float y,float w,float h,Action act,bool red=false,int size=30)
        {
            var b=ui.Button(par,label,x,y,w,h,act,Color.clear,size);
            UiSkin.ApplyButtonSkin(ui,b,red?UiSkin.BtnCrimson9Slice:UiSkin.BtnJade9Slice,1.45f);
            b.Label.color=silk;
            return b;
        }
        private void MakeHud()
        {
            hud=ui.Rect(page,"战场指挥",0,0,1920,1080);
            BuildControls(hud);
        }
        private void BuildControls(RectTransform page)
        {
            GuijinTheme.HudHaze(ui, page, "演武顶栏", true, 0, 185, 100);
            GuijinTheme.HudHaze(ui, page, "演武底栏", false, 813, 267, 176);
            Type(page,"黄巾古道",36,20,172,58,35,silk);
            stats=Type(page,"",230,20,780,60,29,silk,TextAnchor.MiddleLeft);
            ui.Picture(page,"Game/UiSkin/icon_gold",1050,20,58,58);
            purse=Type(page,"",1120,18,290,62,32,gold,TextAnchor.MiddleLeft);
            speedLabel=Button(page,"同步 1×",1440,10,216,82,()=>{speed=3-speed;speedLabel.text="同步 "+speed+"×";}).Label;
            Button(page,"暂停",1674,10,196,82,()=>Show(4),true);
            for(int h=0;h<3;h++) badges[h]=Type(page,"",32+h*283,951,280,85,25,silk);
            hireLabel=Button(page,"招募",924,942,290,108,()=>Show(1),false,32).Label;
            trainLabel=Button(page,"强化",1232,942,330,108,()=>Show(2),true,32).Label;
            Button(page,"战绩",1580,942,270,108,()=>Show(5));
            guidance=Type(page,"按住战场集火　松开自动攻击",28,905,860,47,23,UiFactory.Hex("F7DFAC"));
            report=Type(page,"",390,846,1140,60,35,silk);
            report.gameObject.AddComponent<Shadow>().effectColor=new Color(.06f,.04f,.01f,.95f);
            report.raycastTarget=false;
            var shade=report.gameObject.AddComponent<Shadow>();shade.effectDistance=new Vector2(2,-2);shade.effectColor=Color.black;
            combo=Type(page,"",24,772,520,70,41,gold,TextAnchor.MiddleLeft);
            combo.raycastTarget=false;
            var inkShade=combo.gameObject.AddComponent<Shadow>();inkShade.effectDistance=new Vector2(3,-3);inkShade.effectColor=UiFactory.Hex("1A1208");
            var rim=combo.gameObject.AddComponent<Outline>();rim.effectDistance=new Vector2(1.5f,-1.5f);rim.effectColor=new Color(.08f,.06f,.03f,.95f);
            RefreshHud();
        }
        private void RefreshHud()
        {
            int t=(int)Session.Time;
            stats.text=string.Format("第 {0} 波　 城防 {1} / {2}　 击破 {3}　 {4:00}:{5:00}",Math.Max(1,Session.CurrentWave),Session.CastleHealth,
                Session.EffectiveCastleMaxHealth,Session.DefeatedCount,t/60,t%60);
            purse.text="军功  "+draft.Funds;
            hireLabel.text=draft.Guests.Count==0?"全员出阵":(draft.Guests.Count==1?"招募  ":"随机招募  ")+draft.Price;
            int leastCost=int.MaxValue;
            for(int i=0;i<draft.Offers.Count;i++) leastCost=Math.Min(leastCost,draft.Cost(draft.Offers[i]));
            trainLabel.text=draft.Offers.Count==0?"研习已满":"研习  "+leastCost;
            for(int h=0;h<3;h++)
            {
                badges[h].text=TrioDraft.Names[h]+" "+draft.Level[h]+"阶 秘"+draft.ArtCount(h)+"/6\n"+(draft.Roster.Contains(h)?(draft.Awaken[h]==0?"距觉醒 "+(6-draft.Level[h])+" 阶":TrioDraft.Ultimate[h*2+draft.Awaken[h]-1]):"待招募");
                badges[h].color=draft.Roster.Contains(h)?(draft.Awaken[h]>0?gold:silk):UiFactory.Muted;
            }
            bool affordable=false;
            for(int i=0;i<draft.Offers.Count;i++) if(draft.Cost(draft.Offers[i])<=draft.Funds){affordable=true;break;}
            if(ui.TouchHints)
                guidance.text=affordable?"军功足够　点研习选牌":"按住战场集火　松开自动攻击　点右上角暂停";
            else
                guidance.text=affordable?"军功足够研习　按 E 选牌　按 Q 招募":"按住战场集火　松开自动攻击　空格暂停";
        }
        private void Show(int which)
        {
            Remove(popup);popup=null;mode=which;Session.FocusPoint=null;
            hud.gameObject.SetActive(which==0);
            Session.SetPaused(which!=0);
            GameAudio.SetBattlePaused(which!=0 && !starting);
            RefreshHud();
            if(which==0) return;
            popup=ui.Rect(page,"军帐",0,0,1920,1080);
            ui.Box(popup,"遮罩",0,0,1920,1080,new Color(.021f,.065f,.061f,starting?.84f:.76f),false).raycastTarget=true;
            if(which>=4) {PausePanel(which);return;}
            bool hire=which==1,aw=which==3;
            string title=starting?"三 将 演 武":aw?TrioDraft.Names[draft.Pending]+" 觉醒":hire?"招 募 名 将":"研 习 武 技";
            Type(popup,title,160,52,1600,105,66,silk);
            bool random=hire && !starting && draft.Guests.Count>1;
            string note=starting?"黄巾古道　　自选主将，余下军功可强化或随机招募":aw?"本局只能选择一项　　无需军功":
                random?"从以下两将中随机招募一人　　各有五成机会":hire?"战斗已暂停":"六阶觉醒开启秘传　　再悟化境二次质变　　返回保留候选";
            Type(popup,note+"　　 军功  "+draft.Funds,40,157,1840,54,28,gold);
            int count=aw?2:hire?draft.Guests.Count:draft.Offers.Count;
            if(count==0) Type(popup,hire?"三将已全部出阵":"已上阵武将的强化均已学满",0,440,1920,100,44,silk);
            // 招募池按固定顺序展示，不泄露抽取结果。
            var pool=new List<int>(draft.Guests);
            pool.Sort();
            for(int j=0;j<count;j++)
            {
                int index=aw?j:hire?pool[j]:draft.Offers[j];
                bool art=!aw && !hire && draft.IsArt(index), temper=!aw && !hire && draft.IsTemper(index);
                int h=aw?draft.Pending:hire?index:draft.HeroOf(index);
                int cost=aw?0:hire?draft.Price:draft.Cost(index);
                var card=ui.Button(popup,"",960-count*254+16+508*j,253,476,573,()=>Pick(index),Color.clear);
                card.Rect.name=(random?"候选_":hire?"招募_":aw?"觉醒_":"强化_")+index;
                card.Button.interactable=!random && cost<=draft.Funds;
                if(random)card.Button.transition=UnityEngine.UI.Selectable.Transition.None;
                var frame=card.Background;frame.sprite=ui.LoadSprite(UiSkin.FrameDark9Slice);
                frame.type=Image.Type.Sliced;frame.pixelsPerUnitMultiplier=2.25f;frame.color=art?(draft.ArtStageOf(index)>=2?new Color(1f,.86f,.55f):new Color(1f,.95f,.78f)):temper?new Color(1f,.86f,.55f):Color.white;
                var backdrop=ui.Picture(card.Rect,"Game/UiSkin/cover_mountain_wash",36,44,404,268);
                backdrop.preserveAspect=false;backdrop.color=UiFactory.Hex(tone[h]);
                ui.Picture(card.Rect,UiSkin.HeroAuraGlow,53,38,370,290);
                if(hire)
                {
                    // 立绘等比居中，脚底线固定在 326，底下另留墨色名签。
                    GuijinTheme.Light(ui, card.Rect, "将台落影", 58, 278, 360, 52, new Color(.018f,.026f,.023f,.92f));
                    var hero=ui.Picture(card.Rect,"Game/Characters/"+TrioDraft.Ids[h],0,0,408,364);
                    hero.name="招募立绘";
                    hero.rectTransform.pivot=new Vector2(.5f,1f);
                    hero.rectTransform.anchoredPosition=new Vector2(238,38);
                    ui.Box(card.Rect,"招式墨底",24,334,428,74,UiFactory.Hex("0B1B24"),false);
                    ui.Box(card.Rect,"名签金线",40,334,396,2,GuijinTheme.Bronze,false);
                    GuijinTheme.Rule(ui,card.Rect,132,467,212);
                }
                else
                {
                    int k=aw?index:(art||temper?0:index%9);
                    int cell=temper?(h==0?1:h==1?3:5):art?(h==0?(draft.ArtStageOf(index)>=2?1:0):h==1?(draft.ArtStageOf(index)>=2?3:2):(draft.ArtStageOf(index)>=2?5:4)):h==0?(aw && k==0?1:0):h==1?2:k%2==0?4:5;
                    var artPic=NewInk(card.Rect);
                    artPic.uvRect=Cell(cell);
                    Position(artPic.rectTransform,new Vector2(238,182));
                    artPic.rectTransform.sizeDelta=new Vector2(397,251);
                    artPic.rectTransform.localRotation=Quaternion.Euler(0,0,h==2?0:aw?10:10+k%3*8);
                    if(aw || k>=3 || (art && draft.ArtStageOf(index)>=2) || temper)
                    {
                        var accent=NewInk(card.Rect);
                        accent.uvRect=Cell(temper?3:art?3:h==2?5:h==1 && k%2==1?2:3);
                        accent.rectTransform.sizeDelta=new Vector2(185,150);
                        Position(accent.rectTransform,new Vector2(h==2?218:338,h==2?129:114));
                        accent.rectTransform.localRotation=Quaternion.Euler(0,0,h==1?160:0);
                    }
                    if(!aw)
                    {
                        string tag=art?"秘传·"+(draft.ArtStageOf(index)==1?"初悟":"化境"):temper?"将魂 "+draft.TemperLevel(h)+" 层":k<3?"精进  "+(draft.Counts[index]+1)+"/3":"新招";
                        Type(card.Rect,tag,56,264,364,50,24,art||temper?gold:silk);
                    }
                }
                string name=hire?TrioDraft.Names[h]+"　"+role[h]:aw?TrioDraft.Ultimate[h*2+index]:art||temper?TrioDraft.Names[h]+"　"+(art?draft.ArtNameOf(index):"将魂淬炼"):TrioDraft.Names[h]+"　"+TrioDraft.Titles[index];
                Type(card.Rect,name,15,hire?338:334,446,66,38,silk);
                string detail=hire?intro[h]:aw?TrioDraft.Legend[h*2+index]:art?draft.Description(index):temper?"每层威力+2%、回气略快，军功递增":draft.Description(index);
                Type(card.Rect,detail,24,hire?411:395,428,hire?53:61,hire||aw?25:22,UiFactory.Hex("E2DBBF"));
                Type(card.Rect,random?"候选援将":aw?"选择此道":cost>draft.Funds?"军功不足　"+cost:(hire?"招募":"研习")+"　"+cost+" 军功",24,hire?472:462,428,55,28,gold);
            }
            if(starting) {Button(popup,"退出游戏",803,890,314,103,()=>Application.Quit());return;}
            if(aw)return;
            Button(popup,"返回战场",804,891,312,106,()=>Show(0),!random);
            Button(popup,hire?"查看强化":"查看招募",448,891,312,106,()=>Show(hire?2:1));
            if(random)
            {
                var draw=Button(popup,draft.Funds>=draft.Price?"随机招募  "+draft.Price:"军功不足  "+draft.Price,
                    1160,891,312,106,()=>Pick(draft.Guests[0]),true);
                draw.Button.interactable=draft.Funds>=draft.Price;
            }
            if(!hire)
            {
                var roll=Button(popup,"重抽  20",1160,891,312,106,()=>{if(draft.Refresh()) Show(2);else GameAudio.Reject();});
                roll.Button.interactable=draft.CanRefresh;
            }
        }
        private void Pick(int id)
        {
            int h=mode==1?id:mode==3?draft.Pending:draft.HeroOf(id);
            if(mode==1)
            {
                if(!Session.HireTrio(h))return;
                SpawnHero(h);
                if(starting){starting=false;Session.Start();GameAudio.BeginBattle("huangjin");}
            }
            else if(mode==2){if(!draft.Buy(id))return;}
            else if(mode!=3 || !draft.Choose(id+1)) return;
            string notice=mode==1?TrioDraft.Names[h]+" 出阵":mode==3?TrioDraft.Ultimate[h*2+id]:draft.ItemName(id);
            bool call=mode!=2;
            Show(draft.Pending>=0?3:0);
            if(mode==0)
            {
                Announce(notice);
                GameAudio.SyncBattle(Session);
                GameAudio.Event(new BattleEvent {Kind="upgrade"});
                if(call)GameAudio.PlayHeroVoicePreview(TrioDraft.Ids[h]);
            }
        }
        private void PausePanel(int which)
        {
            bool lost=Session.State==BattleState.Defeat;
            Type(popup,lost?"城 破":which==5?"演 武 战 绩":"暂 歇",0,140,1920,122,64,silk);
            Type(popup,stats.text,0,280,1920,64,34,gold);
            int row=0;
            foreach(int h in draft.Roster)
            {
                var names=new List<string>();
                for(int k=h*9;k<h*9+9;k++) if(draft.Counts[k]>0)names.Add(TrioDraft.Titles[k]+(draft.Counts[k]>1?"×"+draft.Counts[k]:""));
                for(int a=0;a<3;a++) if(draft.ArtLevel(h,a)>0)names.Add(TrioDraft.ArtNames[h*3+a]+(draft.ArtLevel(h,a)>=2?"Ⅱ":""));
                if(draft.TemperLevel(h)>0)names.Add("将魂×"+draft.TemperLevel(h));
                Type(popup,badges[h].text.Replace("\n","　"),215,360+row*126,560,62,31,silk,TextAnchor.MiddleLeft);
                Type(popup,"击破 "+Session.TrioKills[h]+"　 伤害 "+Session.TrioDamage[h].ToString("N0"),215,416+row*126,545,46,25,gold,TextAnchor.MiddleLeft);
                Type(popup,names.Count==0?"初阵":string.Join("　",names.ToArray()),765,380+row*126,974,90,25,GuijinTheme.Mist,TextAnchor.MiddleLeft);
                row++;
            }
            if(!lost) Button(popup,"继续守关",770,814,380,107,()=>Show(0),true,34);
            Button(popup,"重新选将",lost?998:1208,814,326,107,Restart,lost);
            Button(popup,"退出游戏",lost?596:386,814,326,107,()=>Application.Quit());
            Type(popup,"本场为独立演武，重新选将或退出将结束本局。",0,955,1920,60,24,silk);
        }
        public void Back()
        {
            if(starting || mode==3 || Session.State==BattleState.Defeat)return;
            Show(mode==0?4:0);
        }
        public void Suspend(){if(mode==0)Show(4);}
        public void UpdatePlayer()
        {
            if(Input.GetKeyDown(KeyCode.Space)) Back();
            else if(mode==0)
            {
                if(Input.GetKeyDown(KeyCode.Q)) Show(1);
                else if(Input.GetKeyDown(KeyCode.E)) Show(2);
                Vector2 at;
                if(mode==0 && Input.GetMouseButton(0) && RectTransformUtility.ScreenPointToLocalPointInRectangle(board,Input.mousePosition,null,out at)
                    && at.x>0 && at.x<1920 && -at.y>118 && -at.y<900)Session.FocusPoint=new Point2(at.x,-at.y);
                else Session.FocusPoint=null;
            }
            Step(Mathf.Min(.075f,Time.unscaledDeltaTime));
        }
        public void Step(float dt)
        {
            if(mode!=0)return;
            AdvanceView(dt,speed);
            if(Session.State==BattleState.Defeat) Show(5);
        }
        public void Dispose(){Remove(page);ReleaseInk();}
    }
}

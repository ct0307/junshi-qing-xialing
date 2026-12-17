using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 试玩仅有三位武将。局内军功与战役数据分离，买牌才改变候选。
    public sealed class TrioDraft
    {
        public static readonly string[] Ids = { "guan_yu", "zhao_yun", "zhou_yu" };
        public static readonly string[] Names = { "关羽", "赵云", "周瑜" };
        public const int StandardCount = 27, ArtBaseId = 27, ArtItemCount = 18, TemperBaseId = 45;
        public static readonly string[] Titles = {
            "长虹","横江","磨锋","倒卷","过关","开山","余威","斩旗","不移",
            "银胆","展翼","疾风","回马枪","留影","探路","游龙","破围","逆鳞",
            "东风","余温","添薪","连营","封江","炉心","赤壁","燎原","引炬"
        };
        public static readonly string[] Detail = {
            "刀锋向前多走一段","拓宽横斩的刀路","重斩威力提高三成","沿原路再斩一刀","一刀三破，下一刀提前","重甲与敌将受伤加深","刀锋尽头再震一圈","对三成血以下敌人伤害翻倍","首个命中的敌人多受八成伤害",
            "延长枪影穿行距离","拓宽穿刺范围","缩短出枪间隔","回程再刺一遍","残影沿原线补刺","折向另一个兵群","折点留下旋枪震荡","追加第二次转向","返程击穿枪印再爆发",
            "火场半径增加","火场多燃一秒","灼烧威力提高三成","相邻火场连成火带","火中敌兵移动减缓","缩短灼烧间隔","落火时迸发烈焰","熄灭时再度爆燃","开辟第二处火种"
        };
        public static readonly string[] Ultimate = {"青龙过关","单刀赴会","长坂回龙","七进七出","烈火封江","赤壁鏖兵"};
        public static readonly string[] Legend = {"斩三续刀，六破龙震","锁敌双斩，刀气外放","返刺留印，击印溅射","穿两敌续突，七进爆裂","火浪回卷，封江增伤","重叠增伤，焚尽爆燃"};
        // 觉醒后秘传武技：每将三式，各分「初悟」「化境」两阶，二阶为技能形态二次质变。
        public static readonly string[] ArtNames = {
            "拖刀·偃月","武圣·春秋","破军·镇岳",
            "游龙·枪花","回风·枪印","断浪·双龙",
            "天火·燎原","连舟·火链","赤焰·火环"
        };
        public static readonly string[] ArtDetail = {
            "出刀后飞出一道偃月刀罡，直斩前方新敌","刀罡飞尽折返，回旋再斩一程",
            "刀斩积刀意，满八层化为偃月横斩","六层即发，并追加一道十字第二斩",
            "大刀刻下破军印，三印震爆重甲与敌将","两印即爆，震爆并震慑周围敌军",
            "枪刺终点炸开两道斜向枪花","枪花化作四向回旋枪气，环扫四周",
            "枪势留印，带印敌人倒下时炸出印爆","印爆将枪印跳向邻近新敌，连锁传递",
            "一枪穿透两人后，终点横扫一道断浪","再分两道平行枪影夹击，拓宽枪线",
            "落火时向邻近敌军再掷一道飞火","同时掷出两道飞火，铺开火线",
            "灼烧时向邻近一敌弹射焰链","焰链可弹射两敌，并附封江增伤",
            "火场定时向外迸发火环席卷周围","火环更快更烈，并在火中附封江"
        };
        private static readonly int[][] openers = {new[]{3,6},new[]{12,13,14},new[]{24,25,26}};
        public string Description(int id)
        {
            if(id>=StandardCount) return ArtDetail[id-ArtBaseId];
            if(id==12 && Awaken[1]==1) return "回龙返刺伤害再增五成";
            if(id==14 && Awaken[1]==2) return "首段无需命中即可续突";
            if(id==16 && Awaken[1]==2) return "额外获得一次免费续突";
            if(id==21 && Awaken[2]==1) return "封江火浪宽度增加五成";
            return Detail[id];
        }
        private readonly Random rng;
        public readonly int[] Counts = new int[27], Level = new int[3], Awaken = new int[3];
        public readonly int[] Arts = new int[9], Tempers = new int[3];
        public readonly List<int> Roster = new List<int>(), Offers = new List<int>(), Guests = new List<int>{0,1,2};
        public int Pending { get; private set; }
        public int Funds { get; private set; }
        public int Price { get { return Roster.Count < 2 ? 100 : 150; } }
        public bool CanRefresh { get { return Pending<0 && Funds>=20 && Offers.Count==3 && Candidates().Count>3; } }
        public TrioDraft(int seed)
        {
            rng = new Random(seed); Funds = 200; Pending = -1;
            for(int i=2;i>0;--i) {int j=rng.Next(i+1), x=Guests[i]; Guests[i]=Guests[j]; Guests[j]=x;}
        }
        internal void Earn(int money) { Funds += money; }
        internal bool Hire(int hero)
        {
            // 洗牌只发生在开局，不能通过反复开关军帐改变下一名援将。
            if (Pending>=0 || Funds<Price || Guests.Count==0 ||
                (Roster.Count>0 && hero!=Guests[0]) || !Guests.Remove(hero)) return false;
            Funds-=Price; Roster.Add(hero);
            if (Offers.Count==0) Draw();
            return true;
        }
        public static int ArtId(int hero,int slot,int stage) { return ArtBaseId + hero*6 + slot*2 + stage-1; }
        public bool IsArt(int id) { return id>=ArtBaseId && id<ArtBaseId+ArtItemCount; }
        public bool IsTemper(int id) { return id>=TemperBaseId && id<TemperBaseId+3; }
        public int HeroOf(int id) { return id<StandardCount ? id/9 : IsTemper(id) ? id-TemperBaseId : (id-ArtBaseId)/6; }
        public int ArtSlotOf(int id) { return (id-ArtBaseId)%6/2; }
        public int ArtStageOf(int id) { return (id-ArtBaseId)%2+1; }
        public string ArtNameOf(int id) { return ArtNames[(id-ArtBaseId)/2]; }
        public int ArtLevel(int h,int slot) { return Arts[h*3+slot]; }
        public int ArtCount(int h) { return Arts[h*3]+Arts[h*3+1]+Arts[h*3+2]; }
        public int TemperLevel(int h) { return Tempers[h]; }
        public int TemperCost(int h) { return 100 + 20*Tempers[h]; }
        public bool AllArtsLearned(int h) { return Arts[h*3]>=1 && Arts[h*3+1]>=1 && Arts[h*3+2]>=1; }
        public int Cost(int id)
        {
            if(id<StandardCount) return 100;
            if(IsArt(id)) return ArtStageOf(id)==1 ? 150 : 230;
            return TemperCost(id-TemperBaseId);
        }
        public string ItemName(int id)
        {
            if(id<StandardCount) return Titles[id];
            if(IsArt(id)) return "秘传·"+ArtNameOf(id);
            return "将魂·"+Names[id-TemperBaseId];
        }
        private List<int> Candidates()
        {
            var allowed = new List<int>();
            foreach(int h in Roster)
            {
                for(int k=0;k<9;++k)
                {
                    int id=h*9+k;
                    if (Counts[id]>=(k<3 ? 3 : 1)) continue;
                    if(h==1 && ((k==8 && Counts[12]==0 && Awaken[h]!=1) ||
                        ((k==6 || k==7) && Counts[14]==0 && Awaken[h]!=2))) continue;
                    allowed.Add(id);
                }
                // 觉醒后开放秘传武技；三式初悟齐备后开放「将魂淬炼」作为持续军功消耗。
                if(Awaken[h]>0)
                {
                    for(int k=0;k<3;k++)
                    {
                        int stage=Arts[h*3+k];
                        if(stage<2) allowed.Add(ArtId(h,k,stage+1));
                    }
                    if(AllArtsLearned(h)) allowed.Add(TemperBaseId+h);
                }
            }
            return allowed;
        }
        private void Draw()
        {
            Offers.Clear();
            var allowed=Candidates();
            if(Roster.Count==1 && Level[Roster[0]]==0)
            {
                var pool=openers[Roster[0]];
                int first=pool[rng.Next(pool.Length)];
                Offers.Add(first);allowed.Remove(first);
            }
            else
            {
                // 觉醒后每轮保留一个秘传/淬炼位，余下两席随机，保证肉鸽抉择与流派分支。
                var advanced=allowed.FindAll(x=>x>=StandardCount);
                if(advanced.Count>0)
                {
                    int pick=advanced[rng.Next(advanced.Count)];
                    Offers.Add(pick);allowed.Remove(pick);
                }
            }
            while(Offers.Count<3 && allowed.Count>0)
            {
                int index=rng.Next(allowed.Count);
                Offers.Add(allowed[index]);allowed.RemoveAt(index);
            }
            if(Offers.Count==3)
            {
                int j=rng.Next(3), first=Offers[0]; Offers[0]=Offers[j]; Offers[j]=first;
            }
        }
        public bool Buy(int id)
        {
            if(Pending>=0 || !Offers.Contains(id)) return false;
            int cost=Cost(id);
            if(Funds<cost) return false;
            Funds-=cost;
            if(id<StandardCount)
            {
                Counts[id]++;
                int h=id/9;
                if(++Level[h]==6) Pending=h;
            }
            else if(IsArt(id)) Arts[(id-ArtBaseId)/2]=ArtStageOf(id);
            else Tempers[id-TemperBaseId]++;
            Draw(); return true;
        }
        public bool Refresh()
        {
            if(!CanRefresh) return false;
            var before=new List<int>(Offers);
            for(int i=0;i<8;++i) {Draw(); if(Offers.Exists(x=>!before.Contains(x))) {Funds-=20;return true;}}
            var other=Candidates().FindAll(x=>!before.Contains(x));
            int replace=0;
            if(Roster.Count==1 && Level[Roster[0]]==0 && Array.IndexOf(openers[Roster[0]],Offers[0])>=0) replace=1;
            Offers[replace]=other[rng.Next(other.Count)];Funds-=20;return true;
        }
        public bool Choose(int choice)
        {
            if(Pending<0 || choice<1 || choice>2) return false;
            Awaken[Pending]=choice; Pending=-1;
            // 觉醒落定后立刻重抽，让秘传武技与淬炼入口即时进入候选。
            Draw(); return true;
        }
    }
}

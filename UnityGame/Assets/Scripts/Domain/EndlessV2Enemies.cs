using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 规则 8 修订 8 的独立出兵表。不向共用战役数据库追加或回写敌军。
    public static class EndlessV2Enemies
    {
        private const string Art = "Game/Endless/V2Enemies/";
        private const string Relief = "Game/CharactersRelief/";
        private const string Base = "Game/Endless/V2Base/";
        private static readonly Dictionary<string,EnemyDefinition> Units = new Dictionary<string,EnemyDefinition>();
        private static readonly string[] Chiefs = { "zhang_jiao", "zhang_liao", "yuan_shao", "xu_chu", "lv_bu", "cao_cao", "meng_huo" };
        private static readonly string[] Deputies = { "hua_xiong", "yan_liang", "wen_chou", "gao_shun", "dong_zhuo", "guan_yu", "sima_yi" };
        private static readonly string[] Troops = { "twin_blade", "rattan_guard", "formation_guard", "armored_cavalry", "siege_mauler" };
        private static readonly string[] Support = { "war_drummer", "standard_bearer", "healer", "talisman_adept" };

        static EndlessV2Enemies()
        {
            Soldier("infantry","执矛步兵",1,1f,1f,0);
            Soldier("archer","弓手",1,.89f,1f,0);
            Soldier("shield","持盾甲兵",1,1.6f,1f,.22f);
            Soldier("cavalry","轻骑先锋",2,.92f,1.16f,0);
            Soldier("elite","重甲精锐",2,1f,.94f,.22f);
            Soldier("healer","军医",1,.98f,.96f,0);
            Soldier("twin_blade","双刀死士",1,.69f,1.27f,0);
            Soldier("rattan_guard","藤甲兵",1,1.15f,.98f,.24f);
            Soldier("formation_guard","陷阵重步兵",2,1.68f,.91f,.19f);
            Soldier("armored_cavalry","西凉重骑兵",2,1.25f,1.04f,.14f);
            Soldier("siege_mauler","攻城锤兵",4,1.85f,.79f,.08f);
            Soldier("war_drummer","军鼓兵",1,.87f,.96f,0);
            Soldier("standard_bearer","旌旗兵",1,1.08f,.96f,.08f);
            Soldier("talisman_adept","黄巾术士",1,.96f,.94f,0);
            Boss("zhang_jiao","张角","召援",null);
            Boss("zhang_liao","张辽","突袭",Base);
            Boss("yuan_shao","袁绍","督军",null);
            Boss("xu_chu","许褚","铁壁",null);
            Boss("lv_bu","吕布","狂袭",Relief);
            Boss("cao_cao","曹操","护军",Relief);
            Boss("meng_huo","孟获","再起",null);
            Boss("hua_xiong","华雄","怒冲",null);
            Boss("yan_liang","颜良","金盾",Relief);
            Boss("wen_chou","文丑","疾进",null);
            Boss("gao_shun","高顺","陷阵",Relief);
            Boss("dong_zhuo","董卓","回春",null);
            Boss("guan_yu","关羽","冲阵",Base);
            Boss("sima_yi","司马懿","扰阵",Base);
        }

        // MaxHealth、Speed 在这张表内表示相对于标准步兵的倍率。
        private static void Soldier(string id,string name,int loss,float hp,float speed,float armor)
        {
            Units.Add(id,new EnemyDefinition { Id=id, Name=name, SpriteId=Art+id, CharacterId="",
                CastleDamage=loss, MaxHealth=hp, Speed=speed, Armor=armor, Skill=id });
        }

        private static void Boss(string id,string name,string skill,string folder)
        {
            string key="boss_"+id;
            Units.Add(key,new EnemyDefinition { Id=key, Name=name, IsBoss=true, CharacterId=id,
                SpriteId=folder==null ? Art+key : folder+id, Skill=skill, Armor=.15f,
                CastleDamage=Array.IndexOf(Deputies,id)>=0 ? 7 : 15, MaxHealth=1f, Speed=.92f });
        }

        public static EnemyDefinition Get(string id) { return Units[id]; }
        public static bool IsDeputy(string id)
        {
            EnemyDefinition def;
            return Units.TryGetValue(id,out def) && def.IsBoss && Array.IndexOf(Deputies,def.CharacterId)>=0;
        }

        public static int BossCount(int w) { return w<6 || w%3!=0 ? 0 : w%30==0 ? 2 : 1; }
        public static bool IsSupport(string id) { return Array.IndexOf(Support, id) >= 0; }

        private static void Replace(SpawnGroup group,string id,float hp,float speed)
        {
            EnemyDefinition def=Get(id);
            group.EnemyId=id;
            group.HealthScale=hp*def.MaxHealth;
            group.SpeedScale=speed*def.Speed;
        }

        public static void Arrange(WaveDefinition wave,int w,float hp,float speed,float bossMul,int revision)
        {
            // 复用五轮双排的编组。特种兵替换其中一排，支援兵从第二、四轮各抽一人。
            var groups=wave.Groups;
            // 在第 5 到 25 波逐步减轻杂兵压力，精锐与敌将沿用各自独立的血量曲线。
            float soldierHp=hp*(1f-.024f*Math.Min(20,Math.Max(0,w-5)));
            for (int i=0;i<10;i++) Replace(groups[i],groups[i].EnemyId,soldierHp,speed);
            bool major=w%6==0 && w>=6;
            bool deputy=BossCount(w)>(major?1:0);
            string minorId=deputy ? "boss_"+Deputies[((w-9)/6+w/30)%Deputies.Length] : null;
            if (w>=5)
            {
                string special=deputy && minorId=="boss_gao_shun" ? "formation_guard" : Troops[(w-5)%Troops.Length];
                if (special=="siege_mauler" && groups[5].Count>4)
                {
                    var escort=new SpawnGroup { Count=groups[5].Count-4, Interval=groups[5].Interval,
                        Delay=groups[5].Delay+4*groups[5].Interval, RouteId=groups[5].RouteId };
                    Replace(escort,"infantry",soldierHp,speed);
                    groups[5].Count=4;
                    groups.Add(escort);
                }
                Replace(groups[5],special,soldierHp,speed);
                wave.Name=Get(special).Name+"出阵";
            }
            if (w>=8)
            {
                string aid=Support[(w-8)%Support.Length];
                for (int i=2;i<=6;i+=4)
                {
                    groups[i].Count--;
                    var unit=new SpawnGroup { Count=1, Interval=.4f, Delay=groups[i].Delay+.35f, RouteId="u_road" };
                    Replace(unit,aid,soldierHp,speed);
                    groups.Add(unit);
                }
                wave.Name=Get(aid).Name+"随军";
            }
            if (major)
            {
                string id="boss_"+Chiefs[(w/6-1)%Chiefs.Length];
                wave.Name=Get(id).Name+"压阵";
                groups.Add(new SpawnGroup { EnemyId=id, Count=1, Interval=1, RouteId="u_road",
                    Delay=6, HealthScale=hp*bossMul*1.20f, SpeedScale=speed*.92f });
            }
            if (deputy)
            {
                wave.Name=major ? "双将压阵" : Get(minorId).Name+"突袭";
                groups.Add(new SpawnGroup { EnemyId=minorId, Count=1, Interval=1, RouteId="u_road",
                    Delay=major ? 10.6f : 6f, HealthScale=hp*bossMul*1.20f*.55f*
                        (minorId=="boss_dong_zhuo" && revision < EndlessDraft.V2CombatRevisionRc7 ? 1.25f : 1f), SpeedScale=speed });
            }
        }
    }
}

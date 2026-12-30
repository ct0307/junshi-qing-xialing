using System;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        // 前八个索引保留上一批图集顺序。新图集按名册排列，每将先甲后乙。
        private const int FirstBranch = 8;
        private static readonly int[] BranchSlot = { -1,-1,0,1,2,-1,3,-1,4,5,6,7,8,9,10 };
        private static readonly string[] BranchKeys = { "", "", "v2.zhou.", "v2.zhang.", "v2.ma.", "",
            "v2.liao.", "", "v2.xiahou.", "v2.sima.", "v2.guo.", "v2.sunce.", "v2.luxun.", "v2.gan.", "v2.sx." };
        private static int BranchIndex(int h, int route)
        {
            if (h < 0 || h >= BranchSlot.Length || BranchSlot[h] < 0 || route < 1 || route > 2) return -1;
            return FirstBranch + 2*BranchSlot[h] + route-1;
        }
        private static bool HasBranch(int h)
        {
            return h >= 0 && h < BranchSlot.Length && BranchSlot[h] >= 0;
        }
        private Sprite branchRing,branchArc;
        private void LoadBranchArt()
        {
            Sprite atlas = ui.LoadSprite("Game/Guijin/BranchArts");
            for (int n=0;n<24;n++)
            {
                var s = NightSlice(atlas,1536,1024,n%6*256+4,n/6*256+4,248,248);
                if (n == 22) branchRing=s;
                else if (n == 23) branchArc=s;
                else veils[FirstBranch+n]=s;
            }
            VisitSequenceRects(LoadSequence);
        }

        // 每一帧依次为左、顶、宽、高、相对脚点。每排首帧另给头像方框。
        private void LoadSequence(int h, int[] coords)
        {
            Sprite sheet = ui.LoadSprite("Game/Guijin/Step"+h);
            int pos = 0;
            for (int k=0;k<12;k++)
            {
                int width = coords[pos+2];
                poses[h,k] = NightSlice(sheet,1280,720,coords[pos],coords[pos+1],width,coords[pos+3]);
                sole[h,k] = coords[pos+4]/(float)width;
                pos += 5;
                if (k%4 != 0) continue;
                Sprite head = NightSlice(sheet,1280,720,coords[pos],coords[pos+1],coords[pos+2],coords[pos+2]);
                pos += 3;
                if (k == 0) baseFace[h] = head;
                else
                {
                    int i = BranchIndex(h,k/4);
                    ascended[i]=poses[h,k];
                    ascendedFace[i]=head;
                }
            }
        }

        private static void PlaceBranchVeil(Image image,int index,Rect frame,float dir,float pulse,float wave,bool quiet)
        {
            int n=index-FirstBranch;
            // 小型符印从空肩一侧露出。阵图、焰浪和水涡借用完整背宽，留出兵器与脸。
            bool seal = n==2 || n==3 || n==4 || n==6 || n==8 || n==9 || n==10 ||
                        n==12 || n==15 || n==17 || n==18 || n==19 || n==21;
            bool low = n==0 || n==5 || n==14 || n==16;
            float side = Mathf.Min(frame.width,frame.height);
            float w = side*(seal ? .57f+.105f*pulse : 1.02f+.12f*pulse);
            Vector2 center = frame.center + new Vector2(seal ? -dir*frame.width*.295f : 0,
                frame.height*(low ? .15f : seal ? -.255f : -.075f) + wave*side*.016f);
            image.preserveAspect=true;
            FitSpirit(image.rectTransform,frame,center,new Vector2(w,w),-dir);
            image.color = new Color(1,1,1,quiet ? .38f : .48f+.34f*pulse+.025f*wave);
        }

        // 首次灼烧、印记等可在下一逻辑帧触发。只合并尚未抵达的同将出手，后续持续伤害照常播放。
        private bool BeforeBranchImpact(int h,string key)
        {
            if (key != "v2.luxun.flare" && key != "v2.sima.sword" && key != "v2.gan.bell" && key != "v2.zhou.burn") return false;
            for (int j = contacts.Count-1; j >= 0; --j)
                if (contacts[j].Hero == h && contacts[j].Main && contacts[j].Land > playTime) return true;
            return false;
        }

#if UNITY_EDITOR
        public bool TrialProjectileVisible(int h,int route)
        {
            foreach (Contact c in contacts)
                if (c.Hero == h && c.Route == route && c.Main && c.Trail != null &&
                    c.Trail.Active && c.Trail.StartTime == c.TrailTime && c.Trail.Pic.enabled && c.Trail.Pic.sprite) return true;
            return false;
        }
#endif

        private static float BranchWindup(int h)
        {
            if (h==13 || h==6 || h==4) return .094f;
            if (h==3 || h==8 || h==14) return .165f;
            return .13f;
        }

        private static bool SeparateTargets(int h, int route)
        {
            // 连珠逐人分射，重炮与横江则只出手一次。
            return h == 6 || h == 9 || h == 13 || (h == 14 && route == 1);
        }

        private static bool JiangdongWeapon(int h)
        {
            return h == 11 || h == 13 || h == 14;
        }

        // 按新图集出手帧标记相对脚点的枪尖、刀刃、铜铃和弩口。跟随面向和原貌开关。
        private Vector2 WeaponTip(Contact c, int form)
        {
            Vector2 tip;
            if (c.Hero == 11)
                tip = form == 1 ? new Vector2(146,-20) : form == 2 ? new Vector2(168,-83) : new Vector2(151,-81);
            else if (c.Hero == 13)
                tip = form == 1 ? new Vector2(131,-22) : form == 2 ? new Vector2(134,-68) : new Vector2(129,-94);
            else
                tip = form == 1 ? new Vector2(91,-99) : form == 2 ? new Vector2(92,-114) : new Vector2(98,-92);
            tip.x *= c.Direction;
            return c.Home + tip * (form == 0 ? .945f : 1);
        }

        // 只派发表现，实际命中、伤害和顺序均来自同一帧内的战斗事件。
        private bool ScheduleBranchHit(int h,BattleEvent hit)
        {
            int route=special[h];
            if (route==0) return false;
            Contact lead=null;
            int count=0;
            for (int j=contacts.Count-1;j>=0;j--)
            {
                var c=contacts[j];
                if (c.Hero!=h || c.Route!=route || !c.Main || c.Fire<fireAt[h]) continue;
                lead=c;
                count++;
                if (c.Order==0) break;
            }
            if (lead==null) return false;
            if (SeparateTargets(h,route) || (JiangdongWeapon(h) && lead.Damage == null))
            {
                if (lead.Damage==null)
                {
                    lead.Target=Spot(hit.Target);
                    lead.Enemy=hit.TargetEnemyId;
                    lead.Damage=hit;
                    if (lead.Target.x!=lead.Home.x) lead.Direction=face[h]=Mathf.Sign(lead.Target.x-lead.Home.x);
                }
                else QueueContact(h,hit,route,true,count);
            }
            else
            {
                // 同一片范围招式只发出一道主光，其余敌人各自承接受击、血条与跳字。
                QueueContact(h,hit,route,false,0);
                Contact splash=contacts[contacts.Count-1];
                splash.Land=lead.Land;
                // 范围中心首个敌人承受完整冲击，弹道仍按地面中心播放。
                if (lead.CenterEnemy == 0 && (Spot(hit.Target)-lead.Target).sqrMagnitude < 32*32)
                {
                    lead.CenterEnemy=hit.TargetEnemyId;
                    splash.CenterEnemy=hit.TargetEnemyId;
                }
            }
            return true;
        }

        private void ReleaseBranch(Contact c,Vector2 at)
        {
            int h=c.Hero,route=c.Route;
            float dir=c.Direction;
            bool b=route==2, ult=route>0;
            int i=BranchIndex(h,route);
            if (ult && c.Order==0) PulseAwakening(h,route,false);
            Vector2 from=c.Home+new Vector2(dir*72,-90);
            float size=ult ? 132 : 85, arc=0, spin=0;
            Sprite shot=LoadV2SignatureSprite(h,0);
            bool align=true;
            if (JiangdongWeapon(h))
            {
                int form = originalLook[h] ? 0 : draft.Awaken[h];
                from = WeaponTip(c,form);
                if (h == 14 && form != 2) shot = weapons[1];
                if (h == 11 && form == 2) shot = LoadV2SignatureSprite(8,0);
                if (h == 13 && form == 2) { shot = veils[BranchIndex(h,2)]; align = false; }
            }
            if (ult)
            {
                switch(h)
                {
                    case 2: // 火扇压江与火凤俯冲
                        shot=veils[i]; align=false; arc=b ? 72 : 7; size=b ? 139 : 123; break;
                    case 3:
                        from=c.Home+new Vector2(dir*(b ? 37 : 111),b ? -63 : -68);
                        shot=b ? branchRing : LoadV2SignatureSprite(h,0); align=!b; size=b ? 95 : 144;
                        break;
                    case 4:
                        from=c.Home+new Vector2(dir*116,-70);
                        if(b){shot=veils[i];align=false;spin=760;}
                        break;
                    case 6:
                        size=b ? 121 : 152; arc=b ? 20*c.Order : 0; break;
                    case 8:
                        from=b ? at+new Vector2(-dir*43,-153) : from;
                        shot=b ? LoadV2SignatureSprite(h,0) : veils[i];align=b;size=b ? 170 : 115; break;
                    case 9:
                        shot=b ? veils[i] : shot;align=!b;spin=b ? 164 : 0;size=c.Order==0 ? 112 : 70; break;
                    case 10:
                        if (b){from=at+new Vector2(-95,-173); shot=veils[i];align=false;}
                        break;
                    case 11:
                        // 浪刃贴地推开，霸王枪沿直线贯出。
                        size=b ? 151 : 139;
                        if (b) shot=LoadV2SignatureSprite(8,0);
                        break;
                    case 12:
                        if (b){from=at+new Vector2(0,-128);shot=veils[i];align=false;size=98;}
                        else arc=28;
                        break;
                    case 13:
                        shot=b ? veils[i] : branchArc;
                        align=false;arc=b ? 33 : 0;spin=dir*(b ? 285 : 630);size=b ? 84 : 135;
                        break;
                    case 14:
                        if(!b)
                        {
                            shot=weapons[1];size=102;
                            arc=(c.Order%2==0 ? 1 : -1)*(5+3*c.Order);
                        }
                        else
                        {
                            size=109;arc=25;
                            if (!ReduceFlash)
                                SpawnV2DirectSpriteFx(LoadV2SignatureSprite(5,1),from,from+new Vector2(dir*14,0),
                                    75,55,.105f,Color.white,.45f,1);
                        }
                        break;
                }
            }
            Color tint=ult ? Color.Lerp(Color.white,RouteLight[i],.28f) : Color.white;
            tint.a=ReduceFlash ? .55f : c.Order==0 ? .97f : .78f;
            c.Trail=SpawnV2DirectSpriteFx(shot,from,at,size,size,Mathf.Max(.05f,c.Land-playTime),
                tint,.53f,1,spin,arc,align);
            if(c.Trail!=null)c.TrailTime=c.Trail.StartTime;
        }

        private void BranchImpact(Contact c,int i,Vector2 at)
        {
            int h=c.Hero;
            bool b=c.Route==2;
            Color tint=RouteLight[i];tint.a=ReduceFlash ? .45f : .87f;
            bool heavy=(b && (h==8 || h==11 || h==12 || h==14)) || (h==13 && !b);
            bool area=!SeparateTargets(h,c.Route);
            bool compact = CoordinatedBattle;
            float size=compact ? (heavy ? 94 : area ? 105 : 76) : heavy ? 156 : area ? 143 : 109;
            if(c.Order>0)size*=.64f;
            float spin=h==4 && b ? 480 : h==9 && b ? -110 : 0;
            Vector2 end=at+new Vector2(0,heavy ? 16 : -21);
            // 组队时虎魂、卷轴、兵符与重炮保留在肩侧，落点以方向和武器色辨招。
            bool spark = compact && (h==11 && b || h==12 || h==14 || h==9 || h==13 && !b);
            Sprite mark = spark ? LoadV2SignatureSprite(h,1) : veils[i];
            Color ink = spark ? Color.Lerp(Color.white,tint,.48f) : Color.white;
            ink.a = ReduceFlash ? .38f : compact ? .73f : .90f;
            SpawnV2DirectSpriteFx(mark,at,end,size,size,compact ? .16f : .275f,
                ink,.49f,1.08f,spin,0,false,0,0,true);
            if(ReduceFlash || c.Order>0)return;
            if(heavy || h==3 || h==8)shake=Mathf.Max(shake,heavy ? .102f : .06f);
            Vector2 floor=at+new Vector2(0,31);
            if(area || heavy)SpawnV2GroundRing(floor,heavy ? 153 : 216,56,.29f,tint,.25f,1.1f,true);
            if (compact)
            {
                if (h==13 && b)
                    SpawnV2DirectSpriteFx(veils[i],at,Vector2.MoveTowards(at,c.Home,64),57,57,.125f,tint,.7f,.12f,-c.Direction*270,10);
                return;
            }
            if(h==3 && b || h==9 && b || h==10 && !b)
            {
                // 鼓声、伏阵、寒潮各自从命中点向外传播，余波不产生额外伤害。
                int count=h==3 ? 3 : 2;
                for(int j=0;j<count;j++)
                    SpawnV2DirectSpriteFx(branchRing,at,at,154+32*j,154+32*j,.25f,tint,.31f,1,0,0,false,0,j*.065f);
            }
            else if (h==13 && b)
            {
                // 铃响后以短弧收回，回程不再触发伤害。
                Vector2 pull=Vector2.MoveTowards(at,c.Home+new Vector2(0,-75),78);
                SpawnV2DirectSpriteFx(branchRing,at,at,101,101,.18f,tint,.28f,1.15f);
                SpawnV2DirectSpriteFx(veils[i],at,pull,72,72,.15f,tint,.76f,.22f,-c.Direction*285,18);
            }
            else if(h==4 && b || h==13 || h==11 || h==2 && !b)
            {
                Vector2 edge=h==13 ? at+new Vector2(c.Direction*28,46) :
                    at+new Vector2(c.Direction*(h==4 ? -80 : 61),-9);
                SpawnV2DirectSpriteFx(branchArc,at,edge,153,109,.21f,tint,.5f,1,130,0,false,c.Direction*33);
            }
        }

        internal static void VisitSequenceRects(System.Action<int, int[]> load)
        {
            load(2, new int[] { 91,18,138,219,58,102,31,95,397,20,166,217,79,681,47,237,190,135,1043,19,153,218,71,
                69,256,181,221,93,99,268,93,377,256,206,221,100,664,291,272,186,164,1037,256,166,221,78,
                77,489,166,228,88,111,507,95,369,490,221,227,107,660,522,279,195,162,1037,489,166,228,76 });
            load(3, new int[] { 74,15,171,222,82,102,33,104,397,23,166,214,83,664,68,272,169,177,1029,22,181,215,88,
                73,258,173,219,80,99,268,109,391,258,178,219,91,660,298,280,179,173,1023,259,193,218,97,
                76,492,168,225,77,101,505,104,374,491,212,226,107,674,524,252,193,155,1022,492,195,225,91 });
            load(4, new int[] { 80,15,159,222,91,102,32,108,386,34,187,203,104,660,55,279,182,171,1025,29,190,208,106,
                68,254,184,223,98,98,269,108,371,269,218,208,118,660,291,280,186,162,1015,262,210,215,116,
                73,490,173,227,96,101,505,108,382,494,195,223,99,654,531,291,186,182,1015,502,210,215,115 });
            load(6, new int[] { 93,27,133,210,54,99,39,96,406,27,148,210,78,667,73,265,164,165,1037,47,165,190,89,
                88,271,143,206,60,100,279,96,402,262,156,215,85,665,308,269,169,168,1033,287,173,190,84,
                79,496,161,221,59,90,512,96,384,495,192,222,100,661,546,277,171,176,1024,520,191,197,86 });
            load(8, new int[] { 78,14,164,223,71,101,24,97,394,12,171,225,79,685,41,230,196,124,1022,24,196,213,85,
                64,254,192,223,87,104,268,97,376,256,208,221,108,691,272,217,205,117,1013,260,214,217,99,
                59,491,201,226,77,86,501,97,377,486,206,231,112,686,514,227,203,120,1017,502,205,215,97 });
            load(9, new int[] { 84,15,152,222,69,98,25,100,389,19,181,218,96,675,27,249,210,155,1043,18,153,219,62,
                78,255,164,222,81,104,265,100,391,258,177,219,98,693,264,213,213,125,1036,255,168,222,75,
                84,492,152,225,74,103,505,100,386,495,187,222,98,691,504,218,213,129,1034,492,171,225,75 });
            load(10, new int[] { 79,15,162,222,72,94,34,98,391,15,177,222,94,677,33,245,204,146,1037,18,165,219,76,
                74,251,171,226,77,93,277,98,382,250,195,227,90,665,272,270,205,157,1029,250,181,227,88,
                73,486,173,231,77,93,510,98,380,485,199,232,95,660,509,280,208,162,1033,487,173,230,83 });
            load(12, new int[] { 88,10,143,227,63,97,31,92,393,12,174,225,70,689,18,221,219,68,1045,14,149,223,60,
                77,246,166,231,66,91,271,92,380,247,200,230,71,681,250,237,227,77,1030,249,179,228,68,
                82,486,155,231,64,94,515,92,368,487,223,230,95,664,500,271,217,156,1026,486,188,231,85 });
            load(11, new int[] { 88,38,143,199,65,107,52,88,393,59,173,178,68,671,79,257,158,161,1030,56,179,181,81,
                85,282,149,195,61,98,295,89,385,292,189,185,82,670,320,260,157,157,1025,292,190,185,83,
                83,499,153,218,67,100,521,90,397,506,165,211,74,654,548,292,169,181,1021,529,197,188,79 });
            load(13, new int[] { 93,34,133,203,63,109,47,89,402,38,155,199,73,685,60,230,177,140,1040,51,160,186,77,
                87,272,146,205,67,105,285,89,390,262,180,215,93,672,299,255,178,142,1034,287,172,190,86,
                82,512,156,205,85,120,521,89,396,516,167,201,79,670,527,259,190,161,1043,521,154,196,80 });
            load(14, new int[] { 78,38,163,199,64,99,49,85,391,43,178,194,72,692,55,215,182,107,1042,36,156,201,66,
                76,278,168,199,70,97,285,86,383,282,194,195,86,693,295,214,182,99,1027,278,185,199,80,
                72,516,175,201,79,100,521,86,386,520,187,197,78,691,528,217,189,107,1030,515,180,202,75 });
        }
    }
}

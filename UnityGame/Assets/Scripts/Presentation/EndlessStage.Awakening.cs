using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        // 图集按甲乙两排，列分别为赵云、黄忠、典韦。头像另取脸部，避免武器压缩面部。
        private readonly Sprite[] ascended = new Sprite[EndlessRoster.MaxPool*2], ascendedFace = new Sprite[EndlessRoster.MaxPool*2], veils = new Sprite[EndlessRoster.MaxPool*2], weapons = new Sprite[EndlessRoster.MaxPool*2];
        private const int ZhaoPursuit = 3, GuanSweep = 6, GuanDuel = 7;
        private Sprite pursuitGlint;
        private readonly float[] veilPulse = new float[EndlessRoster.MaxPool];
        private readonly float[] nextEmber = new float[EndlessRoster.MaxPool];
        private static readonly string[] RouteFocusLabels = {
            "穿阵  ·  三处枪芒", "重箭  ·  优先强敌", "双戟  ·  横扫近敌",
            "连刺  ·  击倒追敌", "箭雨  ·  八处落点", "重击  ·  三戟连砸",
            "横扫  ·  大范围清兵", "重斩  ·  集中破将",
            "火障 · 减速拦军", "焚江 · 爆发清场",
            "虎啸 · 压阵横扫", "战鼓 · 群体震伤",
            "铁骑 · 踏破长阵", "回锋 · 冲击破阵",
            "鹰击 · 深研追斩", "奇袭 · 分击多敌",
            "盾震 · 拦截兵潮", "重劈 · 刚烈破将",
            "鹰顾 · 集中收网", "伏阵 · 多点引爆",
            "霜风 · 大范围减速", "碎玉 · 冰雷重击",
            "横江 · 破开兵群", "霸王 · 优先破将",
            "连营 · 蔓延清兵", "伏火 · 集中爆燃",
            "劫营 · 一刀破敌", "夜袭 · 铃索破将",
            "连珠 · 分射残兵", "重炮 · 集中轰击"
        };
        private static readonly string[] RouteDetails = {
            "银枪贯阵，命中目标及邻敌，最多3人。\n适合截住成群步兵。",
            "金翎重箭优先锁定强敌，最多5人。\n每箭215%威力，适合迎击敌将。",
            "双戟围绕强敌横扫，最多5人。\n适合清理敌将身边的护卫。",
            "集中4突，击倒后可转火1次。\n专精后追加2突，适合追击敌将。",
            "青羽箭雨覆盖最多8人。\n每箭145%威力，适合密集兵潮。",
            "锁定强敌连砸3戟，击倒后转火。\n适合拦截重甲与孤将。",
            "青龙横扫，基础威力135%。\n斩击范围更广，适合密集兵线。",
            "单刀重斩，基础威力180%。\n深研后锁定强敌时，改为三段连斩。",
            "火浪覆盖敌群，基础威力125%。\n减速50%，持续2秒。", "火凤在火场上爆燃，基础威力150%。\n适合在路口集中清兵。",
            "蛇矛横推，虎啸覆盖敌群。\n基础威力155%，适合正面清兵。", "击鼓震荡，基础威力140%。\n声浪扫过聚集的敌人。",
            "铁骑冲开宽幅兵线。\n基础威力145%，适合扫荡步兵。", "月刃回旋，基础威力160%。\n适合迎击密集盾阵。",
            "基础威力175%，通常最多2人。\n深研后锁定强敌，存活则再斩。", "金旗引路，基础威力150%。\n最多袭击3人，专精后可多攻1人。",
            "盾面反震，覆盖警戒线前的敌人。\n基础威力138%。", "怒刃重劈，转为破将。\n基础威力165%，适合迎击重甲。",
            "鹰眼收网，基础威力210%。\n最多命中2人，适合集火。", "八卦阵展开，基础威力155%。\n最多命中5人，适合密集敌群。",
            "寒潮席卷，基础威力130%。\n减速75%，持续1.8秒。", "落下冰雷，基础威力150%。\n兼顾寒潮减速与爆发伤害。",
            "水浪横扫，基础威力150%。\n最多震击5人。", "优先锁定强敌，基础威力195%。\n最多命中2人。",
            "展开火卷，笼罩相邻敌军。\n基础威力140%，适合清兵。", "兵符落下，伏火爆燃。\n基础威力155%，适合迎击精锐。",
            "锁定强敌，锦帆重刀直取一人。\n基础威力175%。", "飞铃追袭，转为破将。\n基础威力150%，适合对付敌将。",
            "双弩追击低血量敌人及其邻兵。\n基础威力150%，最多5人。", "重炮轰击小范围目标。\n基础威力205%，最多3人。"
        };
        private static readonly Color[] RouteLight = {
            new Color(.65f,.92f,1f), new Color(1f,.8f,.35f), new Color(1f,.61f,.22f),
            new Color(.24f,1f,.9f), new Color(.41f,1f,.91f), new Color(1f,.28f,.13f),
            new Color(.36f,1f,.76f), new Color(1f,.73f,.23f),
            UiFactory.Hex("FFAF55"), UiFactory.Hex("FF583C"),
            UiFactory.Hex("FFC056"), UiFactory.Hex("57DCE6"),
            UiFactory.Hex("FF8950"), UiFactory.Hex("58B9FF"),
            UiFactory.Hex("BEA4FF"), UiFactory.Hex("FFDA6C"),
            UiFactory.Hex("C4A2FB"), UiFactory.Hex("FF4C3C"),
            UiFactory.Hex("C598FF"), UiFactory.Hex("5FE1AF"),
            UiFactory.Hex("99F9FF"), UiFactory.Hex("898EFF"),
            UiFactory.Hex("4FE5DE"), UiFactory.Hex("FF8946"),
            UiFactory.Hex("FFAC48"), UiFactory.Hex("FF4C25"),
            UiFactory.Hex("FFD858"), UiFactory.Hex("51DFFF"),
            UiFactory.Hex("FFA5BF"), UiFactory.Hex("FF863C")
        };
        private int AwakeningIndex(int h, int route)
        {
            if (!IsGuijin || !IsV2 || route < 1 || route > 2) return -1;
            if (h == 0) return route == 1 ? GuanSweep : GuanDuel;
            int col = h == 1 ? 0 : h == 5 ? 1 : h == 7 ? 2 : -1;
            return col < 0 ? BranchIndex(h,route) : col + 3 * (route - 1);
        }

        private void LoadAwakeningArt()
        {
            Sprite light = ui.LoadSprite("Game/Guijin/AwakenCrests");
            Sprite arms = ui.LoadSprite("Game/Guijin/AwakenArms");
            int[] startRow = { 4, 308, 557 }, rowHeight = { 292, 241, 328 };
            for (int i = 0; i < 6; i++)
            {
                if (i == ZhaoPursuit) continue;
                int col = i % 3;
                weapons[i] = NightSlice(arms,1774,887,i < 3 ? 4 : 887,startRow[col],866,rowHeight[col]);
                veils[i] = NightSlice(light,1536,1024,col * 512 + 2,i < 3 ? 1 : 502,508,495);
            }
            if (!IsV2) return;
            LoadBranchArt();
            LoadGuanArt();
            VisitPoseRows(LoadPoses);
            LoadZhaoPursuit();
        }

        internal static void VisitPoseRows(System.Action<int, string, int[], int[], int[], int, int, int> load)
        {
            load(1, "StepZhao", new[] { 2,338, 350,652, 660,1110, 1136,1447 },
                new[] { 183,535,932,1300 }, new[] { 3,356, 360,715 }, 96,37,155);
            load(5, "StepHuang", new[] { 2,331, 338,707, 727,1067, 1075,1447 },
                new[] { 181,544,912,1275 }, new[] { 1,350, 356,709, 717,1076 }, 95,46,161);
            load(7, "StepDian", new[] { 2,375, 383,683, 693,1074, 1080,1447 },
                new[] { 180,529,911,1285 }, new[] { 4,348, 356,710, 718,1078 }, 69,63,150);
        }

        // 各路各四格，赵云乙路单独取图。每一格单独标脚底，立姿、蓄势、出手、收势不拉伸。
        private readonly Sprite[,] poses = new Sprite[EndlessRoster.MaxPool,12];
        private readonly Sprite[] baseFace = new Sprite[EndlessRoster.MaxPool];
        private readonly float[,] sole = new float[EndlessRoster.MaxPool,12];
        private void LoadPoses(int h, string name, int[] x, int[] foot, int[] y, int fx, int fy, int side)
        {
            Sprite sheet = ui.LoadSprite("Game/Guijin/" + name);
            for (int row = 0; row < y.Length/2; row++)
            {
                int top = y[row * 2];
                for (int k = 0; k < 4; k++)
                {
                    int left = x[2*k], width = x[2*k+1] - left;
                    int start = top + (h == 7 && k == 0 ? 58 : 0);
                    poses[h,row * 4 + k] = NightSlice(sheet,1448,1086,left,start,width,y[2*row+1]-start);
                    sole[h,row*4+k] = (foot[k]-left)/(float)width;
                }
                Sprite head = NightSlice(sheet,1448,1086,fx,top+fy,side,side);
                if (row == 0) baseFace[h] = head;
                else
                {
                    int i = AwakeningIndex(h,row);
                    ascended[i] = poses[h,row * 4];
                    ascendedFace[i] = head;
                }
            }
        }

        // 七进七出用横向披帛和白缨窄枪。四个姿势以两脚之间的阵位为轴。
        private void LoadZhaoPursuit()
        {
            steedSpirit = ui.LoadSprite("Game/Guijin/WhiteSteed");
            Sprite sheet = ui.LoadSprite("Game/Guijin/ZhaoWhiteRobe");
            int[,] rects = {
                {12,6,744,506,415}, {769,63,752,435,1150},
                {7,546,764,430,472}, {806,516,721,499,1162}
            };
            for (int k = 0; k < 4; k++)
            {
                poses[1,8+k] = NightSlice(sheet,1536,1024,rects[k,0],rects[k,1],rects[k,2],rects[k,3]);
                sole[1,8+k] = (rects[k,4]-rects[k,0])/(float)rects[k,2];
            }
            ascended[ZhaoPursuit] = poses[1,8];
            ascendedFace[ZhaoPursuit] = NightSlice(sheet,1536,1024,301,23,184,184);
            Sprite sheetFx = ui.LoadSprite("Game/Guijin/ZhaoPursuitFX");
            weapons[ZhaoPursuit] = NightSlice(sheetFx,1536,1024,2,63,1532,260);
            veils[ZhaoPursuit] = NightSlice(sheetFx,1536,1024,2,365,1532,307);
            pursuitGlint = NightSlice(sheetFx,1536,1024,180,693,1176,300);
        }

        private Sprite AwakeningSprite(int h, int route, bool head)
        {
            int i = AwakeningIndex(h, route);
            return i < 0 ? null : (head ? ascendedFace[i] : ascended[i]);
        }

        // 战场为左上原点。换姿时脚点不动，但枪、披风和双戟两侧的留量会变。
        private static Rect PoseFrame(RectTransform body, Vector2 foot)
        {
            Vector2 offset = Vector2.Scale(body.rect.center,body.localScale);
            return new Rect(foot.x+offset.x-body.rect.width*.5f,
                foot.y-offset.y-body.rect.height*.5f,body.rect.width,body.rect.height);
        }

        // 选路卡与战场统一按当前人物含武器的外框定位。尾迹和马影也受同一边界约束。
        private static void FitSpirit(RectTransform rt, Rect frame, Vector2 center, Vector2 size, float dir)
        {
            float margin = frame.width*.095f;
            size.x = Mathf.Min(size.x,frame.width+2*margin);
            size.y = Mathf.Min(size.y,frame.height+margin);
            center.x = Mathf.Clamp(center.x,frame.xMin-margin+size.x*.5f,frame.xMax+margin-size.x*.5f);
            center.y = Mathf.Clamp(center.y,frame.yMin-margin+size.y*.5f,frame.yMax-size.y*.5f);
            Pivot(rt);
            rt.sizeDelta = size;
            rt.localScale = new Vector3(-dir,1,1);
            Position(rt,center);
        }

        private static void PlaceVeil(Image crest, int i, Rect frame, float dir, float pulse, float wave, bool quiet)
        {
            float w = frame.width, h = frame.height;
            Vector2 center = frame.center;
            Vector2 size;
            float alpha;
            if (i >= FirstBranch)
            {
                PlaceBranchVeil(crest,i,frame,dir,pulse,wave,quiet);
                return;
            }
            if (i == ZhaoPursuit)
            {
                // 披帛后只留一线风痕，把亮度留给前方枪锋。
                center += new Vector2(-dir*w*.16f, h*(.04f+.014f*wave));
                size = new Vector2(w*(.66f+.12f*pulse),h*.25f);
                alpha = .4f+.29f*pulse;
            }
            else
            {
                bool axes = i == 2 || i == 5;
                bool arrows = i == 4;
                float width = Mathf.Min(w*(1.06f+.105f*pulse),h*(axes ? 1.34f : 1.16f));
                float height = Mathf.Min(width*.98f,h*(.97f+.09f*pulse));
                // 银翼、金翎托住肩甲，青箭随弓背抬起，虎焰与赤链压低贴住双戟。
                center.y -= h*((axes ? .008f : arrows ? .063f : .035f)+.012f*wave);
                if (arrows) center.x += dir*w*.034f;
                size = new Vector2(width,height);
                alpha = (axes ? .60f : .55f)+.025f*wave+.285f*pulse;
            }
            FitSpirit(crest.rectTransform,frame,center,size,dir);
            crest.color = new Color(1,1,1,quiet ? .4f : alpha);
        }

        private void AnimateVeil(int h, int route, Vector2 home, Image crest, Image aura)
        {
            int i = AwakeningIndex(h, route);
            if (i < 0)
            {
                ApplyNightCrest(crest, route);
                return;
            }
            if (h == 0) { DrawGuanDragon(i,home,crest,aura); return; }
            Rect frame = PoseFrame(officers[h].rectTransform,home);
            // 典韦举戟与俯劈共用图格高度。劈下时上部是透明区，火焰落回肩头。
            if (h == 7 && officers[h].sprite == poses[h,route*4+2])
                frame.yMin += frame.height*.24f;
            float wave = ReduceFlash ? 0 : Mathf.Sin(playTime*2.8f+h);
            float pulse = ReduceFlash ? 0 : Mathf.SmoothStep(0,1,(veilPulse[h]-playTime)*3);
            if (!ReduceFlash && officers[h].sprite == poses[h,route*4+1]) pulse = Mathf.Max(pulse,.68f);
            float dir = face[h] < 0 ? -1 : 1;
            crest.enabled = true;
            crest.sprite = veils[i];
            crest.preserveAspect = i == ZhaoPursuit || i >= FirstBranch;
            PlaceVeil(crest,i,frame,dir,pulse,wave,ReduceFlash);

            Color c = RouteLight[i];
            float diameter = Mathf.Min(frame.width,175f)*(.91f+.08f*pulse);
            if (aura)
            {
                float scale = diameter/aura.rectTransform.sizeDelta.x;
                aura.rectTransform.localScale = new Vector3(scale,scale*.56f,1);
                aura.color = new Color(c.r,c.g,c.b,.17f+.18f*pulse);
            }
            var ring = v2OuterAuraPivot[h];
            if (ring)
            {
                float scale = diameter/ring.sizeDelta.x;
                ring.localScale = new Vector3(scale,scale*.45f,1);
            }
            if (ReduceFlash || playTime < nextEmber[h] || officers[h].sprite != ascended[i]) return;
            if (i >= FirstBranch) return;
            nextEmber[h] = playTime + (i == ZhaoPursuit ? .86f : .67f);
            if (i == ZhaoPursuit)
            {
                Vector2 point = home + new Vector2(dir*130,-23);
                SpawnV2DirectSpriteFx(pursuitGlint,point,point,53,15,.23f,Color.white,.42f,1,0,0,false,dir*38,0,true);
                return;
            }
            Vector2 tip = h == 1 ? new Vector2(73,-122) : h == 5 ? new Vector2(69,-135) : new Vector2(76,-19);
            tip.x *= h == 7 && wave < 0 ? -dir : dir;
            Vector2 from = home + tip;
            SpawnV2DirectSpriteFx(LoadV2SignatureSprite(h,1),from,from+new Vector2(-dir*6,-13),
                30,30,.32f,Color.Lerp(Color.white,c,.6f),.82f,.16f,60);
        }

        private void PulseAwakening(int h, int route, bool first)
        {
            int i = AwakeningIndex(h, route);
            if (i < 0 || !officers[h] || ReduceFlash) return;
            veilPulse[h] = Mathf.Max(veilPulse[h], playTime + (first ? .95f : .45f));
            Vector2 coord = officers[h].rectTransform.anchoredPosition;
            Vector2 foot = new Vector2(coord.x, -coord.y);
            Color tint = RouteLight[i];
            tint.a = first ? .85f : .52f;
            if (h == 0)
            {
                SpawnV2GroundRing(foot, route == 1 ? 170 : 145, 58, first ? .44f : .26f, tint, .36f, 1.05f);
                return;
            }
            // 显形只提亮原有魂纹，避免再叠一层脱离人物的放大图。
            SpawnV2GroundRing(foot,h == 7 ? 172 : i >= FirstBranch ? 124 : 155,54,first ? .44f : .26f,tint,.36f,1.04f,true);
        }

    }
}

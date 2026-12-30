using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        private void LoadGuanArt()
        {
            Sprite body = ui.LoadSprite("Game/Guijin/GuanAscended");
            ascended[GuanSweep] = NightSlice(body,1600,1024,36,150,798,842);
            ascended[GuanDuel] = NightSlice(body,1600,1024,860,8,641,984);
            ascendedFace[GuanSweep] = NightSlice(body,1600,1024,250,211,282,282);
            ascendedFace[GuanDuel] = NightSlice(body,1600,1024,990,211,282,282);
            Sprite fx = ui.LoadSprite("Game/Guijin/GuanDragon");
            veils[GuanSweep] = NightSlice(fx,1536,1080,2,2,1532,408);
            veils[GuanDuel] = NightSlice(fx,1536,1080,8,432,600,596);
            weapons[GuanSweep] = NightSlice(fx,1536,1080,618,426,914,323);
            weapons[GuanDuel] = NightSlice(fx,1536,1080,618,760,914,298);
        }

        // 预览与实战共用脚点坐标。发招主要靠鳞光提亮，盘龙从左肩探头，避开右侧立刀。
        private static void PlaceGuanDragon(RectTransform rt, bool sweep, Vector2 foot, float scale, float surge, float breath)
        {
            float width = sweep ? 178 + 20*surge : 116 + 14*surge;
            Vector2 center = sweep ? new Vector2(9,-153-5*surge) : new Vector2(-16,-143-5*surge);
            Pivot(rt);
            rt.localScale = new Vector3(sweep ? 1 : -1,1,1);
            rt.sizeDelta = new Vector2(width,sweep ? width*.27f : width)*scale;
            Position(rt,foot + (center + Vector2.up*breath)*scale);
        }

        private void GuanPortrait(RectTransform parent, int route, float x, float y, float size)
        {
            int i = AwakeningIndex(0,route);
            bool sweep = i == GuanSweep;
            float scale = size/224f;
            Vector2 foot = new Vector2(x+size*.48f,y+size*.97f);
            var back = ui.Box(parent,"龙魂预览",0,0,0,0,new Color(1,1,1,.87f),false);
            back.sprite = veils[i];
            back.preserveAspect = true;
            PlaceGuanDragon(back.rectTransform,sweep,foot,scale,1,0);
            var body = ui.Box(parent,"武将造型",0,0,0,0,Color.white,false);
            body.sprite = ascended[i];
            body.preserveAspect = true;
            PlaceGuanBody(body.rectTransform,sweep,foot,scale);
            if (size < 160) return;
            var blade = ui.Box(parent,"刀气预览",0,0,0,0,new Color(1,1,1,.87f),false);
            blade.sprite = weapons[i];
            blade.preserveAspect = true;
            Pivot(blade.rectTransform);
            blade.rectTransform.sizeDelta = new Vector2(sweep ? 86 : 74,30)*scale;
            Position(blade.rectTransform,foot+(sweep ? new Vector2(69,-11) : new Vector2(51,-174))*scale);
            if (!sweep) blade.rectTransform.localRotation = Quaternion.Euler(0,0,-89);
        }

        private static void PlaceGuanBody(RectTransform body, bool sweep, Vector2 foot, float scale)
        {
            // 两幅画的双足、眉眼同高。乙路上方多出的刀尖不计入人物身高。
            body.sizeDelta = (sweep ? new Vector2(180,190) : new Vector2(145,222))*scale;
            Pivot(body,sweep ? .45f : .48f,.026f);
            Position(body,foot);
        }

        private void DrawGuanDragon(int i, Vector2 home, Image dragon, Image aura)
        {
            bool sweep = i == GuanSweep;
            RectTransform body = officers[0].rectTransform;
            officers[0].sprite = ascended[i];
            PlaceGuanBody(body,sweep,home,1);
            float breath = ReduceFlash ? 0 : Mathf.Sin(playTime*2.5f);
            float surge = ReduceFlash ? 0 : Mathf.SmoothStep(0,1,(veilPulse[0]-playTime)*3.2f);
            dragon.enabled = true;
            dragon.sprite = veils[i];
            PlaceGuanDragon(dragon.rectTransform,sweep,home,1,surge,breath);
            dragon.color = new Color(1,1,1,ReduceFlash ? .42f : .54f+.31f*surge+.025f*breath);
            if (aura)
            {
                float radius = .51f + .045f*surge;
                aura.rectTransform.localScale = new Vector3(radius,radius*.56f,1);
                aura.color = new Color(RouteLight[i].r,RouteLight[i].g,RouteLight[i].b,.17f+.19f*surge);
            }
        }

        private static Vector2 GuanEdge(Contact c, Vector2 at)
        {
            return c.Home + new Vector2(at.x < c.Home.x ? -64 : 66,-19);
        }

        private void ReleaseGuanBasic(Contact c, Vector2 at)
        {
            int i = AwakeningIndex(0,draft.Awaken[0]);
            bool sweep = i == GuanSweep;
            Vector2 from = GuanEdge(c,at);
            c.Trail = SpawnV2DirectSpriteFx(weapons[i],from,at,87,31,Mathf.Max(.05f,c.Land-playTime),
                new Color(1,1,1,ReduceFlash ? .4f : .77f),.56f,1,0,0,false,sweep ? 0 : -69);
            if (c.Trail != null) c.TrailTime = c.Trail.StartTime;
        }

        private void ReleaseGuan(Contact c, int i, Vector2 at)
        {
            bool sweep = i == GuanSweep;
            if (c.Order == 0)
            {
                PulseAwakening(0,c.Route,false);
                if (!ReduceFlash && !originalLook[0])
                {
                    Vector2 edge = c.Home + (sweep ? new Vector2(61,-14) : new Vector2(50,-174));
                    SpawnV2DirectSpriteFx(weapons[i],edge,edge+new Vector2(sweep ? 9 : 0,sweep ? -5 : 45),
                        sweep ? 86 : 78,31,.22f,Color.white,.56f,1,0,0,false,sweep ? 0 : -89);
                }
            }
            // 按目标侧送出刀气，向左迎敌时不让光刃折返穿过正脸。
            // 横斩沿水面推出，重斩自目标上方切入。连斩只响应实际发出的段数。
            Vector2 from = sweep ? GuanEdge(c,at) : at+new Vector2(c.Order == 1 ? 40 : -42,-142);
            float width = sweep ? 184 : c.Order == 2 ? 184 : 146;
            c.Trail = SpawnV2DirectSpriteFx(weapons[i],from,at,width,width*.35f,
                Mathf.Max(.05f,c.Land-playTime),new Color(1,1,1,ReduceFlash ? .55f : 1),
                .38f,1.06f,0,sweep ? 12 : 0,false,sweep ? -6 : c.Order == 1 ? -125 : -78);
            if (c.Trail != null) c.TrailTime = c.Trail.StartTime;
        }

        private void GuanImpact(Contact c, int i, Vector2 at)
        {
            bool sweep = i == GuanSweep;
            float length = sweep ? 328 : c.Order == 2 ? 235 : 183;
            Vector2 end = at + (sweep ? new Vector2(36,-7) : new Vector2(0,24));
            SpawnV2DirectSpriteFx(weapons[i],at,end,length,length*.35f,.24f,
                new Color(1,1,1,ReduceFlash ? .51f : .97f),.55f,1.1f,0,0,false,
                sweep ? -9 : c.Order == 1 ? 51 : -72);
            if (ReduceFlash) return;
            if (!sweep) shake = Mathf.Max(shake,c.Last ? .105f : .05f);
            SpawnV2GroundRing(at+new Vector2(0,34),sweep ? 324 : 134,52,.25f,RouteLight[i],.26f,1.1f);
        }
    }
}

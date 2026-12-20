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
    // 单独验证造型，无需跑长局，不触碰玩家存档。
    public static void RunLooks()
    {
        string output = Environment.GetEnvironmentVariable("YANYI_LOOK_OUTPUT");
        if (string.IsNullOrEmpty(output) || Directory.Exists(output)) throw new IOException("请选择新截图目录");
        Directory.CreateDirectory(output);
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            var r = scene.Root;
            var ui = new UiFactory();
            var sprites = new HashSet<Sprite>();
            for (int h = 0; h < 15; h++)
            foreach (string branch in new[]{"a","b"})
            {
                var key = "Game/Endless/AwakenV11/" + EndlessRoster.Get(h).Id + "_" + branch;
                var sprite = ui.LoadSprite(key);
                if (!sprite || !sprites.Add(sprite) || sprite.texture.width != 432) throw new Exception(key);
            }
            int seed = 1;
            while (!new EndlessDraft(seed).Opening.Contains(1)) seed++;
            foreach (int choice in new[]{1, 2})
            using (var stage = new EndlessStage(ui, r, db, new EndlessStorage((k,f)=>f,(k,v)=>{},()=>{}), null, true, seed))
            {
                Press(r, "招募_1");
                var s = stage.Session;
                var d = s.Endless;
                var figures = (Image[])typeof(EndlessStage).GetField("officers", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(stage);
                var original = figures[1].sprite;
                for (int i=0; i<6; i++)
                {
                    StepUntilFunds(stage, 100);
                    Press(r, "强化");
                    Press(r, "强化_" + d.Offers.First(d.IsLegal));
                }
                if (stage.Mode != 3) throw new Exception("未进入觉醒");
                if (choice == 1) Shot(scene,output,"routes");
                Press(r,"觉醒_" + choice);
                var look = figures[1].sprite;
                float now = s.Time;
                stage.Step(.2f);
                if (s.Time != now || stage.Mode != 9 || look == original || !sprites.Contains(look) || d.Awaken[1] != choice) throw new Exception("换装或暂停异常");
                Shot(scene,output,"reveal-" + choice);
                if (choice == 1) Press(r,"返回战场"); else stage.Step(.7f);
                Press(r,"将印_0");
                Press(r,"切换外观");
                if (figures[1].sprite != original) throw new Exception("原貌未恢复");
                Press(r,"切换外观");
                if (figures[1].sprite != look || d.Awaken[1]!=choice || s.Time!=now) throw new Exception("外观影响了对局");
                Press(r,"返回战场");
                // 其余四席直接注入，仅用于同屏构图检查。
                var posts = (Point2[])typeof(BattleSession).GetField("endlessPosts", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                foreach (int h in new[]{4,0,12,11})
                {
                    int seat=d.Roster.Count;
                    d.Roster.Add(h); d.Awaken[h]=choice;
                    d.Levels[h*9]=3; d.Levels[h*9+1]=3;
                    s.Heroes.Add(new HeroUnit {Definition=db.FindHero(EndlessRoster.Get(h).Id),Position=posts[seat],SlotId=seat+1});
                    CallPrv(stage,"SpawnHero",h);
                }
                Press(r,"同步");
                for(int i=0;i<20;i++) stage.Step(1f/60);
                Shot(scene,output,"five-" + choice);
                Press(r,"将印_1");
                Shot(scene,output,"horse-" + choice);
            }
            Debug.Log("V11 LOOK PASS 30 sprites / 2 routes / original / five");
        }
    }
}

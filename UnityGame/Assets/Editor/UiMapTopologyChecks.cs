using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 本轮地图入口只写新目录，不运行会覆盖历史画面的旧入口。
public static class UiMapTopologyChecks
{
    private static int assertions, screenshots;
    private static string output;
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool value, string message) { assertions++; if (!value) throw new InvalidOperationException(message); }
    public static void Run()
    {
        output = Path.GetFullPath("../docs/ui/runtime-map-topology-20261126");
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output,"verification.json"), "{\"Status\":\"Running\"}");
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-topology").text);
        Check(CatalogValidator.Validate(db).Count == 0,"新版目录校验失败");
        // JsonUtility 对旧缺失字段的默认对象不能激活网格功能。
        var old = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database").text);
        Check(old.Levels.All(l => !DeploymentRules.Active(l)),"旧配置被错误启用部署区");
        foreach (LevelDefinition level in db.Levels)
            using (var scene = new UiRefinementChecks.Scene(db))
            {
                Check(Resources.Load<Texture2D>(level.MapResource) != null, "新版地图图片缺失");
                scene.Flow.BeginBattle(level,new List<string>(level.RecommendedRoster));
                var input = scene.Root.GetComponentInChildren<GridPlacementInput>();
                Check(input != null && scene.Root.GetComponentsInChildren<SlotHitArea>().Length == 0,"新版仍创建固定槽按钮");
                var view = (BattleView)typeof(GameFlow).GetFields(Flags).First(f=>f.FieldType==typeof(BattleView)).GetValue(scene.Flow);
                var battle = scene.Flow.CurrentSession;
                Capture(scene,level.Id+"-empty");
                SlotDefinition first = level.Slots.OrderBy(s=>s.Position.Y).ThenBy(s=>s.Position.X).First();
                string heroId = level.RecommendedRoster[0];
                // 经真实输入组件提交点击与卡片拖放，不直接调用领域招募。
                var card = scene.Root.GetComponentsInChildren<CardDeploymentDrag>().First();
                var e = Data(scene,first.Position);
                card.OnBeginDrag(e); card.OnDrag(e); card.OnEndDrag(e);
                Check(!e.eligibleForClick,"拖放释放可能再次触发卡片点击");
                Check(battle.Heroes.Count == 1 && battle.Heroes[0].Definition.Id==heroId && battle.Heroes[0].SlotId==first.Id,"卡片拖放未招募");
                int gold=battle.Gold;
                HeroUnit hero=battle.Heroes[0];
                SlotDefinition destination=level.Slots.First(s=>s.Id!=first.Id && DeploymentRules.Distance(s.Position,first.Position,.67f)>160);
                e=Data(scene,new Point2(first.Position.X,first.Position.Y-50)); e.pressPosition=e.position;
                input.OnBeginDrag(e);
                e=Data(scene,destination.Position); input.OnDrag(e); input.OnEndDrag(e);
                Check(hero.SlotId==destination.Id && battle.Gold==gold && battle.Heroes.Count==1,"拖放调位改变资源或未更新位置");
                // 道路落点不改变部署和军饷。
                Point2 road=level.Routes[0].Points[level.Routes[0].Points.Count/3];
                Check(view.BeginHeroDrag(level.RecommendedRoster[1]),"第二张卡无法拖放");
                view.EndGridDrag(road,true);
                Check(battle.Heroes.Count==1 && battle.Gold==gold,"非法路面落将扣费");
                var grid = scene.Root.GetComponentInChildren<DeploymentGridGraphic>();
                view.HoverGrid(new Point2(-100, -100), true);
                Check((bool)typeof(DeploymentGridGraphic).GetField("pointer", Flags).GetValue(grid), "无效落点应显示拒绝光标");
                view.HoverGrid(new Point2(-100, -100), false);
                Check(!(bool)typeof(DeploymentGridGraphic).GetField("pointer", Flags).GetValue(grid), "移出无效落点后光标残留");
                view.HoverGrid(destination.Position,true);
                Capture(scene,level.Id+"-placement");
                // 正常经济招募其余能支付的将，检查实际间距。
                for(int i=1;i<level.RecommendedRoster.Count;i++) {
                    string id=level.RecommendedRoster[i];
                    SlotDefinition s=level.Slots.FirstOrDefault(p=>DeploymentRules.IsAvailable(level,p.Position,battle.Heroes,-1));
                    if(s!=null && battle.CanAffordTransaction(db.FindHero(id).Cost)) Check(battle.TryRecruit(id,s.Id)==null,"合法落将失败");
                }
                view.Tick(0);
                battle.Start();
                for(int i=0;i<600;i++) { battle.Tick(1f/30); view.Tick(0); }
                Check(!view.BeginHeroDrag(heroId),"战中允许卡片搬将");
                Capture(scene,level.Id+"-running");
                battle.SetPaused(true); view.Tick(0);
                Capture(scene,level.Id+"-paused");
                // 真实射线需命中整个战场输入层，且单位的展示层不拦截。
                Canvas.ForceUpdateCanvases();scene.Camera.Render();
                e=Data(scene,destination.Position);
                var hits=new List<RaycastResult>();scene.Raycaster.Raycast(e,hits);
                Check(hits.Any(h=>h.gameObject.GetComponent<GridPlacementInput>()!=null),"网格中心无输入射线");
            }
        foreach (LevelDefinition level in db.Levels) CaptureNormalArmy(db, level);
        File.WriteAllText(Path.Combine(output,"verification.json"),JsonUtility.ToJson(new Report{Status="Passed",Assertions=assertions,Screenshots=screenshots},true));
        Debug.Log("地图专项通过："+assertions+"项断言，"+screenshots+"张截图");
    }
    private static PointerEventData Data(UiRefinementChecks.Scene scene,Point2 p)
    {
        RectTransform ground=scene.Root.GetComponentsInChildren<RectTransform>().First(t=>t.name=="战场坐标层");
        Vector2 screen=RectTransformUtility.WorldToScreenPoint(scene.Camera,ground.TransformPoint(new Vector3(p.X,-p.Y,0)));
        var e=new PointerEventData(EventSystem.current){position=screen,pressPosition=screen};
        var hit=new RaycastResult{module=scene.Raycaster,gameObject=ground.gameObject};
        e.pointerPressRaycast=hit;e.pointerCurrentRaycast=hit;
        return e;
    }
    private static void CaptureNormalArmy(GameDatabase db, LevelDefinition level)
    {
        string json=File.ReadAllText(Path.GetFullPath("../docs/ui/map-topology-20261126/strategy-results.json"));
        Strategy row=JsonUtility.FromJson<Strategies>("{\"Rows\":"+json+"}").Rows.First(r=>r.Level==level.Id && r.Speed==1 && !r.AlternativeRoster);
        using(var scene=new UiRefinementChecks.Scene(db)) {
            scene.Flow.BeginBattle(level,new List<string>(level.RecommendedRoster));
            var b=scene.Flow.CurrentSession;int index=0;bool full=false;
            for(int step=0;step<4000 && b.State!=BattleState.Victory && b.State!=BattleState.Defeat;step++) {
                while(index<row.Actions.Length && row.Actions[index].ElapsedSeconds<=b.RaceElapsedSeconds+.00001) {
                    Operation action=row.Actions[index++];string error=null;
                    if(action.Kind=="recruit") error=b.TryRecruit(action.HeroId,action.SlotId);
                    if(action.Kind=="upgrade") error=b.TryUpgrade(action.SlotId);
                    Check(error==null,"正常资源操作复现失败："+error);
                }
                if(b.State==BattleState.Preparation) b.Start();scene.Flow.Tick(.25f);
                if(b.Heroes.Count==10 && !full) {full=true;Capture(scene,level.Id+"-ten-generals");}
                if(full && index==row.Actions.Length && b.RemainingEnemies>=10) {Capture(scene,level.Id+"-dense");break;}
            }
            Check(full,"未复现合法十将画面");
            foreach(HeroUnit a in b.Heroes) foreach(HeroUnit other in b.Heroes)
                if(a!=other) Check(DeploymentRules.Distance(a.Position,other.Position,.67f)>=125.99f,"满编间距不足");
        }
    }
    [Serializable] private sealed class Strategies { public Strategy[] Rows; }
    [Serializable] private sealed class Strategy { public string Level; public int Speed; public bool AlternativeRoster; public Operation[] Actions; }
    [Serializable] private sealed class Operation { public string Kind,HeroId; public int SlotId; public double ElapsedSeconds; }
    private static void Capture(UiRefinementChecks.Scene scene,string name)
    {
        foreach(Vector2Int size in new[]{new Vector2Int(1280,720),new Vector2Int(1920,1080),new Vector2Int(2400,1080)}) {
            RenderTexture target=RenderTexture.GetTemporary(size.x,size.y,24);
            RenderTexture old=scene.Camera.targetTexture,active=RenderTexture.active;
            Texture2D pixels=null;
            try {
                scene.Camera.targetTexture=target;scene.Camera.aspect=(float)size.x/size.y;
                Canvas.ForceUpdateCanvases();
                foreach(Text label in scene.Root.GetComponentsInChildren<Text>())
                    if(!string.IsNullOrWhiteSpace(label.text)) UiTypographyChecks.Check(label,"地图/"+label.name);
                scene.Camera.Render();RenderTexture.active=target;
                pixels=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);
                pixels.ReadPixels(new Rect(0,0,size.x,size.y),0,0);pixels.Apply();
                File.WriteAllBytes(Path.Combine(output,name+"-"+size.x+".png"),pixels.EncodeToPNG());screenshots++;
            } finally {
                scene.Camera.targetTexture=old;RenderTexture.active=active;
                if(pixels!=null) UnityEngine.Object.DestroyImmediate(pixels);
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
    [Serializable] private sealed class Report
    { public string Status; public int Assertions,Screenshots; public bool RealDeviceChecked=false, HumanFunChecked=false; }
}

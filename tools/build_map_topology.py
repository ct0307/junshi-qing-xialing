"""生成独立五关军图与稳定部署网格，旧数据库、旧地图和源美术保持不变。"""
from __future__ import annotations
import argparse
import copy
import hashlib
import json
import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
GAME = ROOT / "UnityGame/Assets/Resources/Game"
OUTPUT = GAME / "MapsTopology"
REPORT = ROOT / "docs/ui/map-topology-20261126"
VERSION = "map-grid-20261126-v1"

# 控制点由同一算法采样后同时供敌军移动、美术道路与部署避让使用。
LAYOUTS = {
    "huangjin": ("郊野回阵 · 小弯交错", [
        [(80,240),(340,260),(560,225),(800,285),(1030,235),(1250,270),(1500,250),(1740,300),(1800,390),
         (1730,480),(1500,500),(1260,470),(1030,520),(810,485),(560,510),(300,490),(200,575),
         (270,680),(520,715),(760,680),(1010,745),(1250,710),(1500,750),(1790,780)]
    ]),
    "hulao": ("双路攻关 · 反向守隘", [
        [(1840,225),(1590,275),(1420,225),(1240,330),(1030,310),(870,430),(790,520),(620,540),(430,650),(150,720)],
        [(1840,795),(1630,720),(1430,760),(1240,665),(1060,700),(920,605),(790,520),(620,540),(430,650),(150,720)]
    ]),
    "guandu": ("分流会师 · 粮道设伏", [
        [(85,790),(300,690),(440,625),(450,430),(620,280),(850,250),(1090,305),(1290,250),(1480,335),(1510,500),(1640,430),(1800,240)],
        [(85,790),(300,690),(440,625),(650,725),(900,695),(1110,760),(1370,700),(1510,500),(1640,430),(1800,240)]
    ]),
    "chibi": ("两岸曲渡 · 西向守寨", [
        [(1830,230),(1600,295),(1370,235),(1140,310),(900,265),(700,315),(460,280),(300,390),(170,500)],
        [(1830,790),(1580,715),(1360,765),(1130,695),(900,750),(680,700),(460,755),(300,610),(170,500)]
    ]),
    "finale": ("三面合围 · 内外协防", [
        [(220,200),(460,270),(650,225),(830,305),(1010,275),(1160,390),(1030,470),(850,440),(650,500)],
        [(1830,260),(1630,335),(1450,295),(1300,410),(1160,390),(1030,470),(850,440),(650,500)],
        [(1820,800),(1580,735),(1390,785),(1170,700),(960,735),(800,630),(650,500)]
    ])
}

def smooth(points):
    # 每个折角用二次曲线圆角化；保留足够直段服务穿透技能。
    result = [points[0]]
    for index in range(1, len(points)-1):
        a,b,c = points[index-1],points[index],points[index+1]
        la,lc = math.dist(a,b),math.dist(b,c)
        radius = min(85, la*.28, lc*.28)
        p = (b[0]+(a[0]-b[0])*radius/la,b[1]+(a[1]-b[1])*radius/la)
        q = (b[0]+(c[0]-b[0])*radius/lc,b[1]+(c[1]-b[1])*radius/lc)
        result.append(p)
        for step in range(1,13):
            t=step/12
            result.append(((1-t)**2*p[0]+2*(1-t)*t*b[0]+t*t*q[0], (1-t)**2*p[1]+2*(1-t)*t*b[1]+t*t*q[1]))
    result.append(points[-1])
    return [{"X":round(x,3),"Y":round(y,3)} for x,y in result]

def distance(p,a,b,scale=.67):
    dx,dy=b["X"]-a["X"],(b["Y"]-a["Y"])*scale
    px,py=p[0]-a["X"],(p[1]-a["Y"])*scale
    t=max(0,min(1,(px*dx+py*dy)/(dx*dx+dy*dy))) if dx*dx+dy*dy else 0
    return math.hypot(px-dx*t,py-dy*t)

def road_distance(p,routes):
    return min(distance(p,a,b) for route in routes for a,b in zip(route["Points"],route["Points"][1:]))

def build(base):
    db=copy.deepcopy(base)
    for level in db["Levels"]:
        subtitle,paths=LAYOUTS[level["Id"]]
        level["Routes"]=[{"Id":old["Id"],"Points":smooth(points)} for old,points in zip(level["Routes"],paths)]
        level["Subtitle"]=subtitle
        level["Story"]="顺地势布阵，借弯道拦截；按射程与技能配合自由调位，守住本关城寨。"
        level["CombatRuleVersion"]=VERSION
        level["MapResource"]="Game/MapsTopology/"+level["Id"]
        level["Deployment"]={"Enabled":True,"Minimum":{"X":110,"Y":190},"Maximum":{"X":1810,"Y":830},
                             "Step":40,"RoadClearance":62,"UnitSeparation":126,"ProjectionY":.67,
                             "BlockedAreas":([{"Minimum":{"X":370,"Y":410},"Maximum":{"X":1570,"Y":620}}] if level["Id"]=="chibi" else [])}
        end=level["Routes"][0]["Points"][-1]
        slots=[]
        for row,y in enumerate(range(190,831,40)):
            for col,x in enumerate(range(110,1811,40)):
                near=road_distance((x,y),level["Routes"])
                terminal=math.hypot(x-end["X"],(y-end["Y"])*.67)
                # 仅将有实际射程价值且避开城寨的开阔地纳入部署网格。
                blocked=any(b["Minimum"]["X"]<=x<=b["Maximum"]["X"] and b["Minimum"]["Y"]<=y<=b["Maximum"]["Y"] for b in level["Deployment"]["BlockedAreas"])
                if near>=62 and near<=205 and terminal>=120 and not blocked:
                    slots.append({"Id":10000+row*100+col,"Position":{"X":x,"Y":y}})
        level["Slots"]=slots
    return db

def draw_map(level):
    scale=2
    image=Image.new("RGB",(1920*scale,1080*scale),"#94A47B")
    d=ImageDraw.Draw(image)
    def line(points,fill,width): d.line([(int(x*scale),int(y*scale)) for x,y in points], fill, int(width*scale),joint="curve")
    def ellipse(box,fill): d.ellipse(tuple(int(v*scale) for v in box),fill=fill)
    def polygon(points,fill): d.polygon([(int(x*scale),int(y*scale)) for x,y in points],fill)
    rng=random.Random(261126+sum(map(ord,level["Id"])))
    # 低对比纸面颗粒和等高线只用于环境，不绘制伪阵位。
    for i in range(8500):
        x,y=rng.randrange(1920),rng.randrange(1080)
        d.point((x*scale,y*scale),fill=rng.choice(["#90A078","#99A780","#8F9F77"]))
    for center in [(100,100),(500,140),(1000,60),(1500,110),(1800,870)]:
        for offset in (0,17,34):
            points=[(center[0]+j*24,center[1]+offset+math.sin(j*.45)*18) for j in range(12)]
            line(points,"#859975",2)
    # 赤壁水色与船阵、官渡田垄都避开真实道路及合法部署点。
    if level["Id"]=="chibi":
        river=[(460,490),(740,445),(1020,465),(1330,440),(1530,495),(1470,565),(1160,585),(850,560),(580,585),(400,540)]
        polygon(river,"#709C90");line(river+[river[0]],"#A5BD9E",3)
        for x,y in [(650,500),(1150,520),(1410,525)]:
            polygon([(x-35,y),(x-20,y+19),(x+28,y+18),(x+40,y-2)],"#8E8056")
            line([(x,y),(x,y-42)],"#C4B37D",3)
            polygon([(x+3,y-41),(x+30,y-15),(x+3,y-10)],"#D5C690")
    for route in level["Routes"]:
        points=[(p["X"],p["Y"]) for p in route["Points"]]
        for width,color in [(85,"#A29D70"),(77,"#D6C496"),(67,"#E0CFA7")]:
            line(points,color,width)
            for x,y in points: ellipse((x-width/2,y-width/2,x+width/2,y+width/2),color)
        # 朱砂细行军线不抢敌兵的识别。
        length=0
        for a,b in zip(points,points[1:]):
            span=math.dist(a,b)
            steps=max(1,int(span/5))
            for j in range(steps):
                t=j/steps
                if int((length+t*span)/14)%2==0:
                    x=a[0]+(b[0]-a[0])*t;y=a[1]+(b[1]-a[1])*t
                    ellipse((x-1,y-1,x+1,y+1),"#AF7B5A")
            length+=span
        # 入口旗与方向箭头均取实际路径。
        x,y=points[0]
        line([(x,y-28),(x,y-100)],"#887955",3)
        polygon([(x+3,y-99),(x+51,y-90),(x+44,y-62),(x+3,y-67)],"#BAA163" if level["Id"]=="huangjin" else "#A86D54")
        for index in range(2,len(points)-1):
            if index%40: continue
            a,b=points[index-1],points[index]
            length=math.dist(a,b)
            if length<.001: continue
            ux,uy=(b[0]-a[0])/length,(b[1]-a[1])/length
            x,y=b;polygon([(x+ux*9,y+uy*9),(x-ux*7-uy*5,y-uy*7+ux*5),(x-ux*7+uy*5,y-uy*7-ux*5)],"#B29862")
    # 城寨与终点同坐标，屋顶保持三国关隘剪影。
    end=level["Routes"][0]["Points"][-1];x,y=end["X"],end["Y"]
    ellipse((x-69,y-12,x+70,y+22),"#6A815F")
    polygon([(x-54,y),(x-54,y-65),(x+54,y-65),(x+54,y)],"#90A07B")
    polygon([(x-70,y-64),(x-30,y-97),(x+40,y-94),(x+72,y-62),(x+30,y-52)],"#3D7563")
    line([(x-70,y-64),(x-30,y-97),(x+40,y-94),(x+72,y-62)],"#C2B57E",3)
    d.rounded_rectangle(((x-17)*scale,(y-31)*scale,(x+17)*scale,(y+2)*scale),radius=12*scale,fill="#315B4D")
    return image.resize((1920,1080),Image.Resampling.LANCZOS)

def verify(db,base):
    assert db["Heroes"]==base["Heroes"] and db["Enemies"]==base["Enemies"]
    for level,old in zip(db["Levels"],base["Levels"]):
        for key in ("Waves","InitialGold","IncomePerSecond","CastleMaxHealth","BossHeroIds","RecommendedRoster"):
            assert level[key]==old[key],(level["Id"],key)
        assert len(level["Routes"])==len(old["Routes"])
        assert len(level["Slots"])>100
        assert len(set(s["Id"] for s in level["Slots"]))==len(level["Slots"])
        assert all(road_distance((s["Position"]["X"],s["Position"]["Y"]),level["Routes"])>=61.99 for s in level["Slots"])
        assert level["CombatRuleVersion"]==VERSION

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--verify-only",action="store_true")
    parser.add_argument("--data-only",action="store_true")
    options=parser.parse_args()
    base=json.loads((GAME/"database.json").read_text("utf-8-sig"))
    db=build(base);verify(db,base)
    target=GAME/"database-topology.json"
    if options.verify_only:
        assert json.loads(target.read_text("utf-8-sig"))==db,"生成数据与源配置不一致"
        for level in db["Levels"]:
            with Image.open(OUTPUT/(level["Id"]+".png")) as image: assert image.size==(1920,1080)
    elif options.data_only:
        target.write_text(json.dumps(db,ensure_ascii=False,indent=2)+"\n","utf-8")
        for level in db["Levels"]:
            with Image.open(OUTPUT/(level["Id"]+".png")) as image: assert image.size==(1920,1080)
    else:
        OUTPUT.mkdir(parents=True,exist_ok=True);REPORT.mkdir(parents=True,exist_ok=True)
        target.write_text(json.dumps(db,ensure_ascii=False,indent=2)+"\n","utf-8")
        for level in db["Levels"]: draw_map(level).save(OUTPUT/(level["Id"]+".png"))
        report={"Version":VERSION,"BaselineSha256":hashlib.sha256((GAME/"database.json").read_bytes()).hexdigest(),
                "Levels":[{"Id":l["Id"],"GridCandidates":len(l["Slots"]),"Routes":len(l["Routes"])} for l in db["Levels"]]}
        (REPORT/"content-verification.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n","utf-8")
    print("五关军图验证通过："+", ".join(l["Id"]+" "+str(len(l["Slots"]))+"个可选网格" for l in db["Levels"]))

if __name__=="__main__": main()

"""读取原立绘透明通道，输出帅帐布局参数，不改动图片。"""
import json
from pathlib import Path
from PIL import Image

game = Path(__file__).resolve().parents[1] / "UnityGame/Assets/Resources/Game"
heroes = json.loads((game / "database-meta.json").read_text(encoding="utf-8-sig"))["Heroes"]
bounds = []
for hero in heroes:
    with Image.open(game / "CharactersRelief" / (hero["Id"] + ".png")) as image:
        alpha = image.getchannel("A").point(lambda x: 255 if x >= 24 else 0)
        left, top, right, bottom = alpha.getbbox()
        assert image.width == image.height
        size = image.width * min(820 / (right - left), 680 / (bottom - top))
        bounds.append(dict(id=hero["Id"], size=round(size, 2),
                           x=round(420 - size * (left + right) / (2 * image.width), 2),
                           y=round(700 - size * bottom / image.height, 2)))
(game / "hub-bounds.json").write_text(json.dumps({"items": bounds}, indent=2) + "\n", encoding="utf-8")

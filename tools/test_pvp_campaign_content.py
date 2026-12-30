"""校验沙盘会战三图对称拓扑配置与底图资源。"""
from __future__ import annotations

import json
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
GAME = ROOT / "UnityGame/Assets/Resources/Game"
CATALOG = GAME / "pvp-campaign-catalog.json"
META_DB = GAME / "database-meta.json"


def main() -> None:
    assert CATALOG.is_file(), f"缺少 {CATALOG}"
    data = json.loads(CATALOG.read_text(encoding="utf-8"))
    assert data["ProtocolVersion"] == "pvp-campaign-v1"
    assert len(data["MapHash"]) == 16

    maps = data["Maps"]
    assert [m["Id"] for m in maps] == ["pvp_bowang", "pvp_chibi", "pvp_dingjun"]

    for m in maps:
        png = ROOT / "UnityGame/Assets/Resources" / (m["MapResource"] + ".png")
        assert png.is_file(), f"缺少底图 {png}"
        with Image.open(png) as img:
            assert img.size == (1920, 1080), f"{m['Id']} 底图尺寸异常: {img.size}"

        nodes = {n["Id"]: n for n in m["Nodes"]}
        assert set(nodes.keys()) == {
            "camp_west", "camp_east",
            "pass_west_mid", "pass_east_mid",
            "pass_center", "pass_north", "pass_south",
        }, f"{m['Id']} 节点集合不符合 7 节点规范"

        for n in nodes.values():
            x, y = n["Position"]["X"], n["Position"]["Y"]
            assert 180 <= x <= 1820 and 140 <= y <= 820, f"{m['Id']} 节点越界: {n['Id']}"

        edges = {e["Id"]: e for e in m["Edges"]}
        assert len(edges) == 10, f"{m['Id']} 应为 10 条边"
        # 严格校验东西逻辑路长对称
        assert edges["e_w_mid"]["TravelLength"] == edges["e_e_mid"]["TravelLength"]
        assert edges["e_wm_c"]["TravelLength"] == edges["e_em_c"]["TravelLength"]
        assert edges["e_w_n"]["TravelLength"] == edges["e_e_n"]["TravelLength"]
        assert edges["e_w_s"]["TravelLength"] == edges["e_e_s"]["TravelLength"]
        assert edges["e_x_nc"]["IsShortcut"] is True
        assert edges["e_x_sc"]["IsShortcut"] is True

        for e in edges.values():
            assert e["NodeA"] in nodes and e["NodeB"] in nodes
            assert len(e["Waypoints"]) >= 2

        ambushes = m["AmbushSpots"]
        assert len(ambushes) == 6, f"{m['Id']} 应为 6 处伏点"
        for a in ambushes:
            assert a["EdgeId"] in edges, f"{m['Id']} 伏点绑定了未知边: {a}"
            assert 0.15 <= a["EdgeT"] <= 0.85

    strats = {s["Id"]: s for s in data["Stratagems"]}
    assert set(strats.keys()) == {"camp_fire_chain", "camp_eight_mist", "camp_forced_rally"}
    aux = {u["Id"]: u for u in data["AuxUnits"]}
    assert set(aux.keys()) == {"aux_scout", "aux_decoy", "aux_siege"}
    assert META_DB.is_file()
    meta = json.loads(META_DB.read_text(encoding="utf-8-sig"))
    meta_heroes = {h["Id"] for h in meta["Heroes"]}
    for m in maps:
        for hid in m["RecommendedRoster"]:
            assert hid in meta_heroes, f"{m['Id']} 未知推荐武将: {hid}"
    print("test_pvp_campaign_content PASS")


if __name__ == "__main__":
    main()

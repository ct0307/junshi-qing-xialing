# 军师请下令 — PvP 非对称「攻守演武」Phase 1（纯 C# 内核 +《博望古道》内容管线）实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在零破坏既有五关战役、无尽演武 V2 与旧存档的前提下，落地《博望古道》正式地图配置生成管线与纯 C# 5 PvP 领域内核（含盲布阵、伏兵 vs 斥候仲裁、有限临阵微调、房主权威防窥视野过滤、上下半场攻守互换裁判与 `LoopbackPvpTransport`），并通过完整自动化单元测试与既有全量领域回归。

**Architecture:** 遵循 `UnityGame/Assets/Scripts/Domain/` 现有扁平目录约定（确保 `Run-Tests.ps1` 与 `Run-MetaDomainTests.ps1` 无需改动通配符即可编译），仅向 `Definitions.cs` / `RuntimeTypes.cs` / `CombatSystem.cs` / `BattleSession.cs` 注入极小且默认关闭的 PvP 兼容钩子；新增 `PvpTypes.cs`、`LoopbackPvpTransport.cs`、`AmbushVisionEngine.cs`、`PvpBattleSession.cs`、`PvpViewFilter.cs`、`PvpMatchController.cs` 与 `BattleSession.PvpHooks.cs`，并通过 `TargetBoardIndex` / `IncomeBonusPerSecond` / `Boards[]` 原生预留二期方案 B（镜像双线互攻）扩展位。

**Tech Stack:** C# 5（`C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /langversion:5 /warnaserror+`）、Python 3 + Pillow（`tools/build_pvp_content.py`）、PowerShell 5.1。

**Scope Boundary:** 本计划严格聚焦总规格书 [2026-12-26-pvp-bowang-asymmetric-design.md](../specs/2026-12-26-pvp-bowang-asymmetric-design.md) 的 **Phase 1**（纯 C# 内核 + 地图配置管线 + 全量单测）；Phase 2（Unity 横屏双 HUD 与人机陪练）、Phase 3（`LanSocketTransport` 局域网联机）与 Phase 4（云中继与方案 B）将在 Phase 1 验收通过后分别立项编写实施计划。

---

## 文件结构总览

| 动作 | 路径 | 职责 |
| :--- | :--- | :--- |
| Create | `tools/build_pvp_content.py` | 读取 `bowang_topology.json`、`bowang_concept_night.png` 与 `database-meta.json`（只读），确定性生成 `pvp-catalog.json` 与 `MapsPvp/pvp_bowang.png`，提供 `--verify-only` 校验 |
| Create | `tools/test_pvp_content.py` | 校验 `pvp-catalog.json` 字段完整、24 阵位净空、三路弧长梯度、`MapHash` 与 `database-meta.json` 零改动 |
| Output | `UnityGame/Assets/Resources/Game/pvp-catalog.json` | 独立 PvP 规则、地图与攻方出兵卡池配置 |
| Output | `UnityGame/Assets/Resources/Game/MapsPvp/pvp_bowang.png` | 《博望古道》`1920×1080` 运行时底图资源 |
| Modify | `UnityGame/Assets/Scripts/Domain/Definitions.cs` | 仅追加 3 个默认安全的向后兼容字段：`SlotDefinition.IsAmbushSpot`、`EnemyDefinition.IsScout`、`EnemyDefinition.RevealRadius` |
| Modify | `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs` | 为 `HeroUnit` 追加伏兵字段及 `IsAmbushHidden`，为 `EnemyUnit` 追加 `PvpShield` / `PvpShieldUntil` / `PvpChargeHasteUntil` |
| Modify | `UnityGame/Assets/Scripts/Domain/CombatSystem.cs` | 3 处极小守卫：隐匿伏兵不普攻/不协射、`PvpShield` 吸伤 |
| Modify | `UnityGame/Assets/Scripts/Domain/BattleSession.cs` | 2 处极小守卫：`PvpChargeHasteUntil` 1.22× 急行、PvP 模式下由 `PvpBattleSession` 托管波次结束判定 |
| Create | `UnityGame/Assets/Scripts/Domain/BattleSession.PvpHooks.cs` | `partial class BattleSession` 内部钩子：开 PvP 态、动态刷兵、战中限距移防、奇袭破阵爆发、强攻号令、伏兵标记 |
| Create | `UnityGame/Assets/Scripts/Domain/PvpTypes.cs` | 全部平铺 `[Serializable]` DTO、指令集、过滤快照、`IPvpTransport` 与 `PvpCatalog` 模型 |
| Create | `UnityGame/Assets/Scripts/Domain/LoopbackPvpTransport.cs` | 零网络内存直连双端 `IPvpTransport` 实现（单测与单机调试用） |
| Create | `UnityGame/Assets/Scripts/Domain/AmbushVisionEngine.cs` | 每步视野仲裁：斥候反隐破伏优先 → 主力踩雷奇袭 → 明阵渐明 |
| Create | `UnityGame/Assets/Scripts/Domain/PvpBattleSession.cs` | 单半场攻防引擎：守方 420 军饷/3 伏兵/3 军令 + 攻方 480 兵粮/3 梯队/斥候/改道/奇兵/强攻 |
| Create | `UnityGame/Assets/Scripts/Domain/PvpViewFilter.cs` | 房主权威防窥视野裁剪器（按 `PvpSide` 剥离秘密数据 + 半场上帝视角全图揭秘） |
| Create | `UnityGame/Assets/Scripts/Domain/PvpMatchController.cs` | 上下半场状态机、40s 备战自动兜底、指令校验、10Hz 快照广播与四级平局裁决 |
| Create | `UnityGame/Tests/PvpDomainTests.cs` | Phase 1 全量纯 C# 领域测试（防窥、斥候破伏、微调限额、上下半场裁决、Loopback 端到端） |
| Create | `UnityGame/Tests/Run-PvpDomainTests.ps1` | C# 5 `/langversion:5 /warnaserror+` 编译运行脚本 |

> **Git 提交提醒**：当前工作区存在其他视觉改版未提交改动；每完成一个 Task 时若需提交，**仅精准 `git add` 本 Task 列表中的文件**，禁止执行 `git add -A`。

---

## Task 1: 生成《博望古道》运行时配置与校验脚本

**Files:**
- Create: `tools/build_pvp_content.py`
- Create: `tools/test_pvp_content.py`
- Output: `UnityGame/Assets/Resources/Game/pvp-catalog.json`
- Output: `UnityGame/Assets/Resources/Game/MapsPvp/pvp_bowang.png`

- [ ] **Step 1: 编写失败的内容校验测试 `tools/test_pvp_content.py`**

```python
"""Verify generated PvP Bowang catalog and runtime map assets."""
from __future__ import annotations
import hashlib
import json
import math
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
GAME = ROOT / "UnityGame/Assets/Resources/Game"
CATALOG = GAME / "pvp-catalog.json"
MAP_PNG = GAME / "MapsPvp/pvp_bowang.png"
META_DB = GAME / "database-meta.json"


def seg_dist(p: tuple[float, float], a: dict, b: dict) -> float:
    dx, dy = b["X"] - a["X"], b["Y"] - a["Y"]
    px, py = p[0] - a["X"], p[1] - a["Y"]
    denom = dx * dx + dy * dy
    t = max(0.0, min(1.0, (px * dx + py * dy) / denom)) if denom else 0.0
    return math.hypot(px - dx * t, py - dy * t)


def main() -> None:
    assert CATALOG.exists(), f"Missing {CATALOG}"
    assert MAP_PNG.exists(), f"Missing {MAP_PNG}"

    with Image.open(MAP_PNG) as img:
        assert img.size == (1920, 1080), f"Expected 1920x1080, got {img.size}"

    data = json.loads(CATALOG.read_text(encoding="utf-8"))
    meta = json.loads(META_DB.read_text(encoding="utf-8-sig"))
    assert data["ProtocolVersion"] == "pvp-bowang-v1"
    assert len(data["MapHash"]) == 16

    level = data["Map"]
    assert level["Id"] == "pvp_bowang"
    assert level["MapResource"] == "Game/MapsPvp/pvp_bowang"
    assert level["CastleMaxHealth"] == 30
    assert len(level["Routes"]) == 3
    assert len(level["Slots"]) == 24

    ambush_slots = [s for s in level["Slots"] if s.get("IsAmbushSpot")]
    open_slots = [s for s in level["Slots"] if not s.get("IsAmbushSpot")]
    assert len(ambush_slots) == 8, f"Expected 8 ambush spots, got {len(ambush_slots)}"
    assert len(open_slots) == 16, f"Expected 16 open spots, got {len(open_slots)}"

    # Verify clearance & pairwise distance
    for s in level["Slots"]:
        p = (s["Position"]["X"], s["Position"]["Y"])
        assert 30 <= p[0] <= 1890 and 133 <= p[1] <= 849, f"Out of safe area: {s['Id']}"
        rd = min(
            seg_dist(p, a, b)
            for r in level["Routes"]
            for a, b in zip(r["Points"], r["Points"][1:])
        )
        assert 54.0 <= rd <= 165.0, f"Slot {s['Id']} road clearance {rd:.1f} out of range"

    # Verify scout & attacker unit cards
    enemies = {e["Id"]: e for e in data["PvpEnemies"]}
    assert "scout_cavalry" in enemies
    scout = enemies["scout_cavalry"]
    assert scout["IsScout"] is True
    assert scout["RevealRadius"] == 145.0
    assert scout["CastleDamage"] == 1

    cards = {c["Id"]: c for c in data["AttackerUnitCards"]}
    assert "card_scout" in cards and cards["card_scout"]["SupplyCost"] == 15
    boss_cards = [c for c in data["AttackerUnitCards"] if c["IsBossCard"]]
    assert len(boss_cards) >= 4, "Need at least 4 selectable PvP Boss commanders"

    # Verify all referenced enemies exist in PvpEnemies or database-meta.json
    meta_enemies = {e["Id"] for e in meta["Enemies"]}
    for c in data["AttackerUnitCards"]:
        assert c["EnemyId"] in enemies or c["EnemyId"] in meta_enemies, f"Unknown enemy {c['EnemyId']}"
        assert c["IncomeBonusPerSecond"] == 0.0, "Phase 1 Mode A keeps IncomeBonusPerSecond = 0"

    bal = data["Balance"]
    assert bal["PrepSeconds"] == 40
    assert bal["DefenderInitialGold"] == 420
    assert bal["AttackerInitialSupply"] == 480
    assert bal["MaxAmbushCount"] == 3
    assert bal["DefenderOrderLimit"] == 3
    assert bal["AttackerOrderLimit"] == 3
    assert bal["AmbushDamageMultiplier"] == 1.85
    print("PvP 内容配置校验全部通过：", CATALOG.name, "MapHash=", data["MapHash"])


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: 运行测试确认当前失败（文件尚不存在）**

Run: `python tools/test_pvp_content.py`
Expected: `AssertionError: Missing ...pvp-catalog.json`

- [ ] **Step 3: 编写确定性内容生成脚本 `tools/build_pvp_content.py`**

```python
"""Build deterministic PvP catalog (pvp-catalog.json) and Bowang map asset."""
from __future__ import annotations
import argparse
import hashlib
import json
import shutil
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SPEC_ASSETS = ROOT / "docs/superpowers/specs/assets/pvp-bowang"
GAME = ROOT / "UnityGame/Assets/Resources/Game"
OUT_CATALOG = GAME / "pvp-catalog.json"
OUT_MAP = GAME / "MapsPvp/pvp_bowang.png"
PROTOCOL_VERSION = "pvp-bowang-v1"


def build_catalog() -> dict:
    topo = json.loads((SPEC_ASSETS / "bowang_topology.json").read_text(encoding="utf-8"))
    slots = [
        {
            "Id": s["Id"],
            "Position": s["Position"],
            "TerrainTag": s["TerrainTag"],
            "IsAmbushSpot": bool(s["IsAmbushSpot"]),
        }
        for s in topo["Slots"]
    ]

    level = {
        "Id": "pvp_bowang",
        "CombatRuleVersion": PROTOCOL_VERSION,
        "Name": "博望古道",
        "Subtitle": "月夜林隘 · 三路设伏演武图",
        "Story": "北路密林捷径藏伏，中路官道明灯对垒，南路三桥河湾迂回。军师密筹阵势，临阵急令定胜负。",
        "Theme": "bowang_night",
        "MapResource": "Game/MapsPvp/pvp_bowang",
        "InitialGold": 420,
        "IncomePerSecond": 2.5,
        "CastleMaxHealth": 30,
        "FreePrepDeployment": False,
        "Stratagem": {
            "Enabled": True,
            "Id": "bowang_fire_order",
            "Name": "博望火计",
            "Description": "在指定路段点起伏火，灼烧并短暂震慑踏入火线的敌军。",
            "MaxCharge": 100,
            "ChargePerFodder": 3,
            "ChargePerShield": 4,
            "ChargePerElite": 6,
            "ChargeBossTenPercent": 6,
            "FinalWaveChargeMultiplier": 1.25,
            "AutoDelaySeconds": 0.0,
            "AimSlowScale": 1.0,
            "Radius": 175.0,
            "SegmentLength": 300.0,
            "SegmentWidth": 88.0,
            "DurationSeconds": 4.0,
            "EliteCurrentHealthRatio": 0.25,
            "BossMaxHealthRatio": 0.06,
            "BossStunSeconds": 0.6,
            "AreaStunSeconds": 0.5,
            "AreaTotalDamage": 180.0,
            "AreaDamagePerSecond": 45.0,
        },
        "BossHeroIds": [],
        "RecommendedRoster": [
            "guan_yu", "zhuge_liang", "zhou_yu", "zhao_yun", "zhang_fei",
            "lv_meng", "huang_zhong", "diao_chan", "cao_cao", "hua_tuo"
        ],
        "Routes": topo["Routes"],
        "Slots": slots,
        "Waves": [],
    }

    pvp_enemies = [
        {
            "Id": "scout_cavalry",
            "Name": "轻骑斥候",
            "CharacterId": "",
            "SpriteId": "cavalry",
            "Skill": "scout",
            "MaxHealth": 85.0,
            "Speed": 115.0,
            "Armor": 0.05,
            "CastleDamage": 1,
            "GoldReward": 6,
            "IsBoss": False,
            "IsScout": True,
            "RevealRadius": 145.0,
        },
        {
            "Id": "pvp_infantry",
            "Name": "先锋步卒",
            "CharacterId": "",
            "SpriteId": "infantry",
            "Skill": "",
            "MaxHealth": 220.0,
            "Speed": 59.0,
            "Armor": 0.10,
            "CastleDamage": 1,
            "GoldReward": 8,
            "IsBoss": False,
            "IsScout": False,
            "RevealRadius": 0.0,
        },
        {
            "Id": "pvp_shield",
            "Name": "陷阵盾卫",
            "CharacterId": "",
            "SpriteId": "shield",
            "Skill": "shield",
            "MaxHealth": 460.0,
            "Speed": 47.0,
            "Armor": 0.38,
            "CastleDamage": 2,
            "GoldReward": 14,
            "IsBoss": False,
            "IsScout": False,
            "RevealRadius": 0.0,
        },
        {
            "Id": "pvp_cavalry",
            "Name": "铁骑突击",
            "CharacterId": "",
            "SpriteId": "cavalry",
            "Skill": "",
            "MaxHealth": 310.0,
            "Speed": 82.0,
            "Armor": 0.16,
            "CastleDamage": 2,
            "GoldReward": 14,
            "IsBoss": False,
            "IsScout": False,
            "RevealRadius": 0.0,
        },
        {
            "Id": "pvp_healer",
            "Name": "随军医官",
            "CharacterId": "",
            "SpriteId": "healer",
            "Skill": "healer",
            "MaxHealth": 240.0,
            "Speed": 56.0,
            "Armor": 0.10,
            "CastleDamage": 1,
            "GoldReward": 15,
            "IsBoss": False,
            "IsScout": False,
            "RevealRadius": 0.0,
        },
        {
            "Id": "pvp_boss_lv_bu",
            "Name": "无双吕布",
            "CharacterId": "lv_bu",
            "SpriteId": "lv_bu",
            "Skill": "rage",
            "MaxHealth": 2650.0,
            "Speed": 54.0,
            "Armor": 0.28,
            "CastleDamage": 12,
            "GoldReward": 65,
            "IsBoss": True,
            "IsScout": False,
            "RevealRadius": 0.0,
        },
        {
            "Id": "pvp_boss_zhang_liao",
            "Name": "突袭张辽",
            "CharacterId": "zhang_liao",
            "SpriteId": "zhang_liao",
            "Skill": "charge",
            "MaxHealth": 2250.0,
            "Speed": 62.0,
            "Armor": 0.24,
            "CastleDamage": 12,
            "GoldReward": 60,
            "IsBoss": True,
            "IsScout": False,
            "RevealRadius": 0.0,
        },
        {
            "Id": "pvp_boss_sima_yi",
            "Name": "冢虎司马懿",
            "CharacterId": "sima_yi",
            "SpriteId": "sima_yi",
            "Skill": "disrupt",
            "MaxHealth": 2300.0,
            "Speed": 50.0,
            "Armor": 0.26,
            "CastleDamage": 12,
            "GoldReward": 60,
            "IsBoss": True,
            "IsScout": False,
            "RevealRadius": 0.0,
        },
        {
            "Id": "pvp_boss_zhang_jiao",
            "Name": "天公张角",
            "CharacterId": "zhang_jiao",
            "SpriteId": "zhang_jiao",
            "Skill": "summon",
            "MaxHealth": 2400.0,
            "Speed": 48.0,
            "Armor": 0.22,
            "CastleDamage": 12,
            "GoldReward": 60,
            "IsBoss": True,
            "IsScout": False,
            "RevealRadius": 0.0,
        },
    ]

    attacker_cards = [
        {"Id": "card_scout", "Name": "轻骑斥候", "EnemyId": "scout_cavalry", "Count": 1, "Interval": 0.5, "SupplyCost": 15, "CooldownSeconds": 8.0, "IsScoutCard": True, "IsBossCard": False, "AllowInPrep": False, "AllowAsReinforcement": False, "IncomeBonusPerSecond": 0.0},
        {"Id": "card_infantry", "Name": "步卒营", "EnemyId": "pvp_infantry", "Count": 5, "Interval": 0.85, "SupplyCost": 35, "CooldownSeconds": 10.0, "IsScoutCard": False, "IsBossCard": False, "AllowInPrep": True, "AllowAsReinforcement": True, "IncomeBonusPerSecond": 0.0},
        {"Id": "card_shield", "Name": "陷阵盾卫", "EnemyId": "pvp_shield", "Count": 3, "Interval": 1.15, "SupplyCost": 55, "CooldownSeconds": 10.0, "IsScoutCard": False, "IsBossCard": False, "AllowInPrep": True, "AllowAsReinforcement": True, "IncomeBonusPerSecond": 0.0},
        {"Id": "card_cavalry", "Name": "铁骑突击队", "EnemyId": "pvp_cavalry", "Count": 3, "Interval": 0.75, "SupplyCost": 50, "CooldownSeconds": 10.0, "IsScoutCard": False, "IsBossCard": False, "AllowInPrep": True, "AllowAsReinforcement": True, "IncomeBonusPerSecond": 0.0},
        {"Id": "card_healer", "Name": "军医随行", "EnemyId": "pvp_healer", "Count": 2, "Interval": 1.2, "SupplyCost": 45, "CooldownSeconds": 10.0, "IsScoutCard": False, "IsBossCard": False, "AllowInPrep": True, "AllowAsReinforcement": True, "IncomeBonusPerSecond": 0.0},
        {"Id": "card_boss_lv_bu", "Name": "主将·吕布", "EnemyId": "pvp_boss_lv_bu", "Count": 1, "Interval": 1.0, "SupplyCost": 110, "CooldownSeconds": 0.0, "IsScoutCard": False, "IsBossCard": True, "AllowInPrep": True, "AllowAsReinforcement": False, "IncomeBonusPerSecond": 0.0},
        {"Id": "card_boss_zhang_liao", "Name": "主将·张辽", "EnemyId": "pvp_boss_zhang_liao", "Count": 1, "Interval": 1.0, "SupplyCost": 100, "CooldownSeconds": 0.0, "IsScoutCard": False, "IsBossCard": True, "AllowInPrep": True, "AllowAsReinforcement": False, "IncomeBonusPerSecond": 0.0},
        {"Id": "card_boss_sima_yi", "Name": "主将·司马懿", "EnemyId": "pvp_boss_sima_yi", "Count": 1, "Interval": 1.0, "SupplyCost": 100, "CooldownSeconds": 0.0, "IsScoutCard": False, "IsBossCard": True, "AllowInPrep": True, "AllowAsReinforcement": False, "IncomeBonusPerSecond": 0.0},
        {"Id": "card_boss_zhang_jiao", "Name": "主将·张角", "EnemyId": "pvp_boss_zhang_jiao", "Count": 1, "Interval": 1.0, "SupplyCost": 100, "CooldownSeconds": 0.0, "IsScoutCard": False, "IsBossCard": True, "AllowInPrep": True, "AllowAsReinforcement": False, "IncomeBonusPerSecond": 0.0},
    ]

    map_hash_input = json.dumps({"Routes": level["Routes"], "Slots": level["Slots"]}, sort_keys=True, separators=(",", ":")).encode("utf-8")
    map_hash = hashlib.sha256(map_hash_input).hexdigest()[:16]

    return {
        "SchemaVersion": 1,
        "ProtocolVersion": PROTOCOL_VERSION,
        "MapHash": map_hash,
        "Map": level,
        "PvpEnemies": pvp_enemies,
        "AttackerUnitCards": attacker_cards,
        "Balance": {
            "RosterSelectSeconds": 15,
            "PrepSeconds": 40,
            "HalfRevealSeconds": 12,
            "DefenderInitialGold": 420,
            "AttackerInitialSupply": 480,
            "AttackerSupplyPerSecond": 0.5,
            "MaxAmbushCount": 3,
            "MaxBossesPerHalf": 2,
            "MaxBossesInFirstWave": 1,
            "WaveCount": 3,
            "WaveIntervalSeconds": 22.0,
            "DefenderOrderLimit": 3,
            "AttackerOrderLimit": 3,
            "RelocateCooldownSeconds": 12.0,
            "RelocateMaxDistance": 380.0,
            "ScoutRouteCooldownSeconds": 8.0,
            "ScoutGlobalCooldownSeconds": 4.0,
            "ReinforcementCooldownSeconds": 10.0,
            "ChargeOrderCooldownSeconds": 15.0,
            "ChargeOrderDurationSeconds": 3.5,
            "ChargeOrderShieldRatio": 0.25,
            "ChargeOrderHasteMultiplier": 1.22,
            "AmbushTriggerMaxRadius": 135.0,
            "AmbushDamageMultiplier": 1.85,
            "AmbushStunSeconds": 0.85,
            "AmbushBossSlowSeconds": 0.45,
            "OpenHeroRevealRadius": 260.0,
            "SnapshotIntervalSteps": 3,
        },
    }


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--verify-only", action="store_true")
    args = parser.parse_args()

    catalog = build_catalog()
    serialized = json.dumps(catalog, ensure_ascii=False, indent=2) + "\n"
    src_png = SPEC_ASSETS / "bowang_concept_night.png"
    assert src_png.exists(), f"Missing concept art {src_png}"

    if args.verify_only:
        assert OUT_CATALOG.exists() and OUT_CATALOG.read_text(encoding="utf-8") == serialized, "pvp-catalog.json 与源拓扑不一致"
        assert OUT_MAP.exists(), "缺少 MapsPvp/pvp_bowang.png"
        with Image.open(OUT_MAP) as img:
            assert img.size == (1920, 1080)
        print("PvP 配置与地图验证通过：", catalog["ProtocolVersion"], catalog["MapHash"])
        return

    OUT_MAP.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src_png, OUT_MAP)
    OUT_CATALOG.write_text(serialized, encoding="utf-8")
    print("已生成 PvP 配置与地图：", OUT_CATALOG, "MapHash=", catalog["MapHash"])


if __name__ == "__main__":
    main()
```

- [ ] **Step 4: 生成资产并跑通校验与测试**

Run: `python tools/build_pvp_content.py; if ($?) { python tools/build_pvp_content.py --verify-only }; if ($?) { python tools/test_pvp_content.py }`
Expected: 三条命令全部退出 0，输出 `MapHash=` 与 `PvP 内容配置校验全部通过`。

---

## Task 2: 现有 Domain 最小化兼容扩展与 `BattleSession.PvpHooks.cs`

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/Definitions.cs:54-68`
- Modify: `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs:19-92`
- Modify: `UnityGame/Assets/Scripts/Domain/CombatSystem.cs:169-174,515-525,565-578`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.cs:402-432,516-532`
- Create: `UnityGame/Assets/Scripts/Domain/BattleSession.PvpHooks.cs`
- Create: `UnityGame/Tests/PvpDomainTests.cs`
- Create: `UnityGame/Tests/Run-PvpDomainTests.ps1`

- [ ] **Step 1: 创建初始测试脚手架 `UnityGame/Tests/Run-PvpDomainTests.ps1` 与 `UnityGame/Tests/PvpDomainTests.cs`（先写失败的钩子测试）**

`UnityGame/Tests/Run-PvpDomainTests.ps1`:
```powershell
$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'PvpDomainTests.cs'
$binary = Join-Path $PSScriptRoot 'bin/PvpDomainTests.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw 'PvpDomainTests 编译失败' }
& $binary
if ($LASTEXITCODE -ne 0) { throw 'PvpDomainTests 执行失败' }
```

`UnityGame/Tests/PvpDomainTests.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class PvpDomainTests
{
    private static int passed;
    private static int failed;
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };

    public static int Main()
    {
        GameDatabase db = LoadBaseDatabase();
        Run("PvP 钩子：隐匿伏兵静默不提前开火、护盾吸伤与战中限距移防", () => TestBattleSessionPvpHooks(db));
        Console.WriteLine("PvP领域测试：通过 " + passed + "，失败 " + failed);
        return failed == 0 ? 0 : 1;
    }

    private static GameDatabase LoadBaseDatabase()
    {
        string path = Path.GetFullPath("UnityGame/Assets/Resources/Game/database-meta.json");
        if (!File.Exists(path)) path = Path.GetFullPath("../Assets/Resources/Game/database-meta.json");
        return Json.Deserialize<GameDatabase>(File.ReadAllText(path));
    }

    private static void Run(string name, Action body)
    {
        try { body(); passed++; Console.WriteLine("通过：" + name); }
        catch (Exception ex) { failed++; Console.WriteLine("失败：" + name + " -> " + ex.Message); }
    }

    private static void Require(bool cond, string msg)
    {
        if (!cond) throw new InvalidOperationException(msg);
    }

    private static void TestBattleSessionPvpHooks(GameDatabase db)
    {
        LevelDefinition lv = db.FindLevel("hulao");
        lv.Slots[0].IsAmbushSpot = true;
        var session = new BattleSession(db, lv, new[] { "guan_yu", "xun_yu" }, false, 1u);
        session.EnablePvpMode();
        Require(session.TryRecruit("guan_yu", lv.Slots[0].Id) == null, "招募关羽失败");
        Require(session.SetPvpHeroAmbush(lv.Slots[0].Id, true) == null, "设置伏兵失败");
        Require(session.Heroes[0].IsAmbushHidden, "关羽应处于隐匿伏兵态");
        session.Start();
        EnemyDefinition soldier = db.Enemies.Find(e => !e.IsBoss);
        EnemyUnit spawned = session.SpawnPvpEnemy(soldier, lv.Routes[0].Id, 1f, 1f, 1);
        Require(spawned != null, "PvP 动态刷兵失败");
        float beforeHp = spawned.Health;
        session.Tick(1.5f);
        Require(Math.Abs(spawned.Health - beforeHp) < 0.001f, "隐匿伏兵不应提前普攻开火");
        Require(session.TryRelocateHeroInBattle(lv.Slots[0].Id, lv.Slots[1].Id, 2000f) == null, "战中合法移防失败");
        Require(session.Heroes[0].SlotId == lv.Slots[1].Id, "阵位未更新");
    }
}
```

- [ ] **Step 2: 运行脚本确认编译失败（钩子方法尚未定义）**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1`
Expected: 编译报错 `IsAmbushSpot` / `EnablePvpMode` 不存在。

- [ ] **Step 3: 最小化修改 `Definitions.cs`、`RuntimeTypes.cs`、`CombatSystem.cs`、`BattleSession.cs` 并新增 `BattleSession.PvpHooks.cs`**

1. `UnityGame/Assets/Scripts/Domain/Definitions.cs`:
   - `EnemyDefinition` 末尾追加：`public bool IsScout;` 与 `public float RevealRadius;`
   - `SlotDefinition` 末尾追加：`public bool IsAmbushSpot;`
2. `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs`:
   - `HeroUnit` 追加：
     ```csharp
     public bool IsAmbush;
     public bool IsRevealed;
     public bool AmbushStrikeReady;
     public bool IsAmbushHidden { get { return IsAmbush && !IsRevealed; } }
     ```
   - `EnemyUnit` 追加：
     ```csharp
     public float PvpShield;
     public float PvpShieldUntil;
     public float PvpChargeHasteUntil;
     public float PvpChargeHasteFactor;
     ```
3. `UnityGame/Assets/Scripts/Domain/CombatSystem.cs`:
   - `AdvanceCombat` 的 `foreach (HeroUnit hero in Heroes)` 首行加：`if (hero.IsAmbushHidden) continue;`
   - `AssistShot` 的 `foreach (HeroUnit assist in Heroes)` 首行加：`if (assist.IsAmbushHidden) continue;`
   - `Damage` 扣血前（`float healthBefore = enemy.Health;` 之前）加：
     ```csharp
     if (enemy.PvpShield > 0f && Time < enemy.PvpShieldUntil)
     {
         float absorbed = Math.Min(enemy.PvpShield, amount);
         enemy.PvpShield -= absorbed;
         amount -= absorbed;
     }
     ```
4. `UnityGame/Assets/Scripts/Domain/BattleSession.cs`:
   - `Advance` 中静态波次调度与清波终局 3 处均加 `!IsPvpMode &&` 守卫（防止空 `level.Waves` 触发越界或提前判胜）：
     - `if (!IsPvpMode && !waveActive && CurrentWave < TotalWaves && MarchTime + 0.0001f >= nextWaveAt) BeginWave();`
     - `if (!IsPvpMode && waveActive && pending.Count == 0 && (Enemies.Count == 0 || canEndWaveEarly))`
     - `if (!IsPvpMode && CurrentWave == TotalWaves && !waveActive && Enemies.Count == 0) Finish(BattleState.Victory);`
   - `AdvanceEnemies` 中加：`if (Time < enemy.PvpChargeHasteUntil && enemy.PvpChargeHasteFactor > 1f) factor *= enemy.PvpChargeHasteFactor;`
5. 新建 `UnityGame/Assets/Scripts/Domain/BattleSession.PvpHooks.cs`:

```csharp
using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        public bool IsPvpMode { get; private set; }

        public void EnablePvpMode()
        {
            IsPvpMode = true;
        }

        public string SetPvpHeroAmbush(int slotId, bool ambush)
        {
            if (!IsPvpMode || State != BattleState.Preparation) return "仅 PvP 备战阶段可设置伏兵";
            SlotDefinition slot = level.Slots.Find(x => x.Id == slotId);
            if (slot == null) return "阵位不存在";
            if (ambush && !slot.IsAmbushSpot) return "该阵位不是可设伏林隘点";
            HeroUnit hero = Heroes.Find(x => x.SlotId == slotId);
            if (hero == null) return "该阵位没有守将";
            hero.IsAmbush = ambush;
            hero.IsRevealed = !ambush;
            hero.AmbushStrikeReady = ambush;
            return null;
        }

        public EnemyUnit SpawnPvpEnemy(EnemyDefinition definition, string routeId, float healthScale, float speedScale, int waveNumber)
        {
            if (!IsPvpMode || State != BattleState.Running || definition == null) return null;
            RouteDefinition route = level.Routes.Find(x => x.Id == routeId);
            if (route == null) return null;
            if (waveNumber > CurrentWave) CurrentWave = waveNumber;
            waveActive = true;
            return Spawn(definition, route, healthScale, speedScale, 0f, waveNumber);
        }

        public string TryRelocateHeroInBattle(int fromSlotId, int toSlotId, float maxDistance)
        {
            if (!IsPvpMode || State != BattleState.Running) return "仅 PvP 开战后可执行临阵移防";
            HeroUnit hero = Heroes.Find(x => x.SlotId == fromSlotId);
            if (hero == null) return "来源阵位没有守将";
            if (hero.IsAmbushHidden) return "未现身伏兵不可直接临阵移防";
            SlotDefinition dest = level.Slots.Find(x => x.Id == toSlotId);
            if (dest == null) return "目标阵位不存在";
            if (dest.IsAmbushSpot) return "战中移防仅可调往明面阵位";
            if (Heroes.Exists(x => x.SlotId == toSlotId)) return "目标阵位已有守将";
            if (Point2.Distance(hero.Position, dest.Position) > maxDistance + 0.01f) return "超出临阵移防最大距离";
            Point2 origin = hero.Position;
            hero.SlotId = toSlotId;
            hero.Position = dest.Position;
            Emit("move", hero.Definition.Id, origin, hero.Position, 0f, hero.Definition.Name + "临阵移防");
            return null;
        }

        public void ApplyPvpAmbushBurst(HeroUnit hero, float triggerRadius, float damageMultiplier, float stunSeconds, float bossSlowSeconds)
        {
            if (!IsPvpMode || hero == null) return;
            hero.IsRevealed = true;
            hero.AmbushStrikeReady = false;
            float baseBurst = Power(hero) * Math.Max(1f, damageMultiplier);
            List<EnemyUnit> hitList = Enemies.FindAll(x => x.Health > 0 && !x.Definition.IsScout && Point2.Distance(hero.Position, x.Position) <= triggerRadius);
            for (int i = 0; i < hitList.Count; i++)
            {
                EnemyUnit target = hitList[i];
                Damage(hero, target, baseBurst, false);
                if (target.Health > 0)
                {
                    if (target.Definition.IsBoss)
                    {
                        target.SlowFactor = Math.Min(target.SlowFactor, 0.55f);
                        target.SlowUntil = Math.Max(target.SlowUntil, Time + bossSlowSeconds);
                    }
                    else
                    {
                        target.StunUntil = Math.Max(target.StunUntil, Time + stunSeconds);
                    }
                }
            }
            Emit("ambush_triggered", hero.Definition.Id, hero.Position, hero.Position, baseBurst, hero.Definition.Name + "伏兵暴起，中伏破阵");
        }

        public void RevealPvpAmbushWithoutBonus(HeroUnit hero, EnemyUnit scout)
        {
            if (!IsPvpMode || hero == null) return;
            hero.IsRevealed = true;
            hero.AmbushStrikeReady = false;
            Emit("ambush_spotted", hero.Definition.Id, hero.Position, scout != null ? scout.Position : hero.Position, 0f,
                "斥候探出" + hero.Definition.Name + "埋伏，奇袭已破", scout != null ? scout.Id : 0);
        }

        public int ApplyPvpChargeOrder(string routeId, float shieldRatio, float hasteMultiplier, float durationSeconds)
        {
            if (!IsPvpMode || State != BattleState.Running) return 0;
            int affected = 0;
            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyUnit e = Enemies[i];
                if (e.Health <= 0 || e.Route == null || e.Route.Id != routeId) continue;
                e.PvpShield = Math.Max(e.PvpShield, e.MaxHealth * shieldRatio);
                e.PvpShieldUntil = Math.Max(e.PvpShieldUntil, Time + durationSeconds);
                e.PvpChargeHasteUntil = Math.Max(e.PvpChargeHasteUntil, Time + durationSeconds);
                e.PvpChargeHasteFactor = Math.Max(1f, hasteMultiplier);
                affected++;
            }
            Emit("pvp_charge_order", null, new Point2(), new Point2(), affected, "攻方吹响强攻号令");
            return affected;
        }

        public void FinishPvpVictory()
        {
            if (IsPvpMode && State == BattleState.Running) Finish(BattleState.Victory, "守城大捷");
        }
    }
}
```

- [ ] **Step 4: 运行 PvP 测试并全量回归既有规则测试**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1; if ($?) { ./UnityGame/Tests/Run-Tests.ps1 }; if ($?) { ./UnityGame/Tests/Run-MetaDomainTests.ps1 }`
Expected: 全部编译通过且 0 失败。

---

## Task 3: PvP 数据契约、配置模型与 `LoopbackPvpTransport`

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpTypes.cs`
- Create: `UnityGame/Assets/Scripts/Domain/LoopbackPvpTransport.cs`
- Modify: `UnityGame/Tests/PvpDomainTests.cs`（补充 `pvp-catalog.json` 加载与 `LoopbackPvpTransport` 双向收发单测）

- [ ] **Step 1: 在 `PvpDomainTests.cs` 中先新增失败的 `TestCatalogAndLoopbackTransport` 测试**

```csharp
private static void TestCatalogAndLoopbackTransport()
{
    string path = Path.GetFullPath("UnityGame/Assets/Resources/Game/pvp-catalog.json");
    if (!File.Exists(path)) path = Path.GetFullPath("../Assets/Resources/Game/pvp-catalog.json");
    PvpCatalog catalog = Json.Deserialize<PvpCatalog>(File.ReadAllText(path));
    Require(catalog.ProtocolVersion == "pvp-bowang-v1", "协议版本错误");
    Require(catalog.Map.Slots.Count == 24 && catalog.Map.Routes.Count == 3, "地图结构不完整");

    var pair = LoopbackPvpTransport.CreatePair();
    pair.Host.StartHost(new PvpRoomInfo { RoomName = "博望演武房", ProtocolVersion = catalog.ProtocolVersion, MapHash = catalog.MapHash });
    pair.Client.Connect("loopback");
    Require(pair.Host.IsConnected && pair.Client.IsConnected, "Loopback 连接失败");

    pair.Client.Send(new PvpPacket { Kind = PvpPacketKind.Command, Sequence = 1, PayloadJson = "{\"Kind\":1}" });
    var inbox = new List<PvpPacket>();
    pair.Host.Poll(inbox);
    Require(inbox.Count == 1 && inbox[0].Sequence == 1, "房主未收到客机指令包");
}
```

- [ ] **Step 2: 运行测试确认失败（`PvpCatalog` 与 `LoopbackPvpTransport` 尚未定义）**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1`
Expected: 编译失败。

- [ ] **Step 3: 编写 `UnityGame/Assets/Scripts/Domain/PvpTypes.cs` 与 `UnityGame/Assets/Scripts/Domain/LoopbackPvpTransport.cs`**

`PvpTypes.cs` 包含以下完整平铺 `[Serializable]` 类型（全部兼容 C# 5 与 `UnityEngine.JsonUtility`）：
- 枚举：`PvpSide { Defender = 0, Attacker = 1 }`、`PvpPhase { Lobby, RosterSelect, Half1Prep, Half1Battle, Half1Reveal, Half2Prep, Half2Battle, MatchResult }`、`PvpCommandKind { SubmitDefenderRoster, SubmitAttackerBosses, RecruitHero, RecallHero, MovePrepHero, SetAmbush, PlanWaveGroup, ClearWaveGroup, LockPrepReady, RecruitReserve, UpgradeHero, RelocateHero, RevealAmbushManual, CastStratagem, DispatchScout, RerouteWave, DeployReinforcement, IssueChargeOrder, ConfirmHalfReveal }`、`PvpPacketKind { Handshake, HandshakeAck, Command, CommandReject, Snapshot, Events, Heartbeat, FullSync }`。
- 配置类：`PvpCatalog`、`AttackerUnitCard`（含预留字段 `public float IncomeBonusPerSecond;`）、`PvpRuleBalance`。
- 指令与结果类：`PvpCommand`（含 `public PvpSide Side;`、`public PvpCommandKind Kind;`、`public int TargetBoardIndex;`、`public string HeroId;`、`public string CardId;`、`public string RouteId;`、`public int SlotId;`、`public int TargetSlotId;`、`public int WaveIndex;`、`public bool Flag;`、`public Point2 TargetPoint;`）、`PvpCommandResult`。
- 过滤快照与结算类：`PvpHeroSnapshot`、`PvpEnemySnapshot`、`PvpPlannedWaveSummary`、`PvpBoardSnapshot`、`PvpFilteredSnapshot`（顶层采用 `public List<PvpBoardSnapshot> Boards = new List<PvpBoardSnapshot>();`，兼容二期双战场）、`PvpAmbushRevealEntry`、`PvpHalfSummary`、`PvpMatchResult`。
- 传输层契约：`PvpRoomInfo`、`PvpPacket`、`IPvpTransport`。

`LoopbackPvpTransport.cs`:
```csharp
using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed class LoopbackPvpTransport : IPvpTransport
    {
        public sealed class Pair
        {
            public LoopbackPvpTransport Host;
            public LoopbackPvpTransport Client;
        }

        private readonly Queue<PvpPacket> inbox = new Queue<PvpPacket>();
        private LoopbackPvpTransport peer;
        private PvpRoomInfo hostedRoom;

        public bool IsHost { get; private set; }
        public bool IsConnected { get; private set; }

        public static Pair CreatePair()
        {
            var host = new LoopbackPvpTransport { IsHost = true };
            var client = new LoopbackPvpTransport { IsHost = false };
            host.peer = client;
            client.peer = host;
            return new Pair { Host = host, Client = client };
        }

        public void StartHost(PvpRoomInfo roomInfo) { hostedRoom = roomInfo; }
        public void StartDiscovery(Action<PvpRoomInfo> onRoomFound) { if (peer != null && peer.hostedRoom != null && onRoomFound != null) onRoomFound(peer.hostedRoom); }
        public void StopDiscovery() { }
        public void Connect(string endpoint) { IsConnected = true; if (peer != null) peer.IsConnected = true; }
        public void Send(PvpPacket packet) { if (IsConnected && peer != null && packet != null) peer.inbox.Enqueue(packet); }
        public void Poll(List<PvpPacket> received) { if (received == null) return; while (inbox.Count > 0) received.Add(inbox.Dequeue()); }
        public void Disconnect() { IsConnected = false; if (peer != null) peer.IsConnected = false; }
    }
}
```

- [ ] **Step 4: 运行测试验证通过**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1`
Expected: PASS（2 项通过，0 失败）。

---

## Task 4: 伏兵与斥候视野仲裁引擎（`AmbushVisionEngine.cs`）

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/AmbushVisionEngine.cs`
- Modify: `UnityGame/Tests/PvpDomainTests.cs`（新增 3 项视野仲裁测试）

- [ ] **Step 1: 在 `PvpDomainTests.cs` 先写 3 项失败测试**

```csharp
private static void TestScoutRevealsAmbushBeforeTrigger(GameDatabase db, PvpCatalog catalog)
{
    BattleSession core = CreateBowangCore(db, catalog, new[] { "guan_yu" });
    SlotDefinition ambushSlot = catalog.Map.Slots.Find(s => s.Id == 2); // 北伏2·松坳
    Require(core.TryRecruit("guan_yu", ambushSlot.Id) == null, "招募关羽失败");
    Require(core.SetPvpHeroAmbush(ambushSlot.Id, true) == null, "设伏失败");
    core.Start();

    EnemyDefinition scoutDef = catalog.PvpEnemies.Find(e => e.Id == "scout_cavalry");
    EnemyDefinition infDef = catalog.PvpEnemies.Find(e => e.Id == "pvp_infantry");
    EnemyUnit scout = core.SpawnPvpEnemy(scoutDef, "route_north", 1f, 1f, 1);
    EnemyUnit inf = core.SpawnPvpEnemy(infDef, "route_north", 1f, 1f, 1);
    var vision = new AmbushVisionEngine();

    bool spotted = false;
    bool triggered = false;
    for (int i = 0; i < 300; i++)
    {
        core.Tick(1f / 30f);
        List<BattleEvent> evs = core.DrainEvents();
        vision.Advance(core, catalog.Balance, evs);
        List<BattleEvent> postEvs = core.DrainEvents();
        evs.AddRange(postEvs);
        for (int k = 0; k < evs.Count; k++)
        {
            if (evs[k].Kind == "ambush_spotted") spotted = true;
            if (evs[k].Kind == "ambush_triggered") triggered = true;
        }
        if (spotted || triggered) break;
    }
    Require(spotted && !triggered, "斥候应先于步兵探出伏兵并废除奇袭");
    Require(core.Heroes[0].IsRevealed && !core.Heroes[0].AmbushStrikeReady, "伏兵状态应为已暴露且无奇袭");
}

private static void TestEnemyTriggersAmbushBurstWithoutScout(GameDatabase db, PvpCatalog catalog)
{
    BattleSession core = CreateBowangCore(db, catalog, new[] { "guan_yu" });
    SlotDefinition ambushSlot = catalog.Map.Slots.Find(s => s.Id == 2);
    core.TryRecruit("guan_yu", ambushSlot.Id);
    core.SetPvpHeroAmbush(ambushSlot.Id, true);
    core.Start();

    EnemyDefinition infDef = catalog.PvpEnemies.Find(e => e.Id == "pvp_infantry");
    EnemyUnit inf = core.SpawnPvpEnemy(infDef, "route_north", 1f, 1f, 1);
    var vision = new AmbushVisionEngine();
    bool triggered = false;
    for (int i = 0; i < 420; i++)
    {
        core.Tick(1f / 30f);
        List<BattleEvent> evs = core.DrainEvents();
        vision.Advance(core, catalog.Balance, evs);
        evs.AddRange(core.DrainEvents());
        if (evs.Exists(e => e.Kind == "ambush_triggered")) { triggered = true; break; }
    }
    Require(triggered, "无斥候时普通敌军踏入埋伏圈应触发奇袭破阵");
    Require(inf.Health < inf.MaxHealth || inf.StunUntil > core.Time, "敌军应受到奇袭爆发或震慑");
}

private static void TestOpenHeroGradualReveal(GameDatabase db, PvpCatalog catalog)
{
    BattleSession core = CreateBowangCore(db, catalog, new[] { "huang_zhong" });
    SlotDefinition openSlot = catalog.Map.Slots.Find(s => s.Id == 13);
    core.TryRecruit("huang_zhong", openSlot.Id);
    core.Start();
    var vision = new AmbushVisionEngine();
    Require(!vision.IsSlotVisibleToAttacker(core.Heroes[0]), "开战初未交火明阵应暂不可见");
    EnemyDefinition infDef = catalog.PvpEnemies.Find(e => e.Id == "pvp_infantry");
    core.SpawnPvpEnemy(infDef, "route_mid", 1f, 1f, 1);
    for (int i = 0; i < 300 && !vision.IsSlotVisibleToAttacker(core.Heroes[0]); i++)
    {
        core.Tick(1f / 30f);
        vision.Advance(core, catalog.Balance, core.DrainEvents());
    }
    Require(vision.IsSlotVisibleToAttacker(core.Heroes[0]), "交火或敌军进入 260px 后明阵应永久显现");
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1`
Expected: 编译失败（`AmbushVisionEngine` 未定义）。

- [ ] **Step 3: 实现 `UnityGame/Assets/Scripts/Domain/AmbushVisionEngine.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed class AmbushVisionEngine
    {
        private readonly HashSet<int> revealedOpenSlots = new HashSet<int>();
        private readonly List<PvpAmbushRevealEntry> ambushLog = new List<PvpAmbushRevealEntry>();

        public bool IsSlotVisibleToAttacker(HeroUnit hero)
        {
            if (hero == null) return false;
            if (hero.IsAmbush) return hero.IsRevealed;
            return revealedOpenSlots.Contains(hero.SlotId);
        }

        public void MarkSlotVisible(int slotId) { revealedOpenSlots.Add(slotId); }
        public IList<PvpAmbushRevealEntry> GetAmbushLog() { return ambushLog.AsReadOnly(); }

        public void Advance(BattleSession session, PvpRuleBalance balance, IList<BattleEvent> recentEvents)
        {
            if (session == null || balance == null) return;

            // 1. 斥候反隐破伏（最高优先级）
            for (int h = 0; h < session.Heroes.Count; h++)
            {
                HeroUnit hero = session.Heroes[h];
                if (!hero.IsAmbushHidden) continue;
                EnemyUnit spotter = FindClosestScoutInRange(session.Enemies, hero.Position);
                if (spotter != null)
                {
                    session.RevealPvpAmbushWithoutBonus(hero, spotter);
                    ambushLog.Add(new PvpAmbushRevealEntry { SlotId = hero.SlotId, HeroId = hero.Definition.Id, Outcome = "spotted", OccurredAt = session.Time });
                }
            }

            // 2. 非斥候敌军踩雷触发奇袭破阵
            for (int h = 0; h < session.Heroes.Count; h++)
            {
                HeroUnit hero = session.Heroes[h];
                if (!hero.IsAmbushHidden) continue;
                float triggerRadius = Math.Min(BattleSession.GetMaximumRange(hero.Definition, hero.Level), balance.AmbushTriggerMaxRadius);
                bool triggered = false;
                for (int e = 0; e < session.Enemies.Count; e++)
                {
                    EnemyUnit enemy = session.Enemies[e];
                    if (enemy.Health <= 0 || enemy.Definition.IsScout) continue;
                    if (Point2.Distance(hero.Position, enemy.Position) <= triggerRadius) { triggered = true; break; }
                }
                if (triggered)
                {
                    session.ApplyPvpAmbushBurst(hero, triggerRadius, balance.AmbushDamageMultiplier, balance.AmbushStunSeconds, balance.AmbushBossSlowSeconds);
                    ambushLog.Add(new PvpAmbushRevealEntry { SlotId = hero.SlotId, HeroId = hero.Definition.Id, Outcome = "triggered", OccurredAt = session.Time });
                }
            }

            // 3. 明面守将渐明（敌近 260px 或开火即永久显现）
            if (recentEvents != null)
            {
                for (int i = 0; i < recentEvents.Count; i++)
                {
                    BattleEvent ev = recentEvents[i];
                    if (string.IsNullOrEmpty(ev.HeroId)) continue;
                    if (ev.Kind == "basic_attack" || ev.Kind == "attack" || ev.Kind == "skill_cast")
                    {
                        HeroUnit shooter = session.Heroes.Find(x => x.Definition.Id == ev.HeroId);
                        if (shooter != null && !shooter.IsAmbush) revealedOpenSlots.Add(shooter.SlotId);
                    }
                }
            }
            for (int h = 0; h < session.Heroes.Count; h++)
            {
                HeroUnit hero = session.Heroes[h];
                if (hero.IsAmbush || revealedOpenSlots.Contains(hero.SlotId)) continue;
                for (int e = 0; e < session.Enemies.Count; e++)
                {
                    EnemyUnit enemy = session.Enemies[e];
                    if (enemy.Health > 0 && Point2.Distance(hero.Position, enemy.Position) <= balance.OpenHeroRevealRadius)
                    {
                        revealedOpenSlots.Add(hero.SlotId);
                        break;
                    }
                }
            }
        }

        private static EnemyUnit FindClosestScoutInRange(List<EnemyUnit> enemies, Point2 heroPos)
        {
            EnemyUnit best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyUnit e = enemies[i];
                if (e.Health <= 0 || !e.Definition.IsScout || e.Definition.RevealRadius <= 0f) continue;
                float d = Point2.Distance(heroPos, e.Position);
                if (d <= e.Definition.RevealRadius && d < bestDist) { bestDist = d; best = e; }
            }
            return best;
        }
    }
}
```

- [ ] **Step 4: 运行测试验证通过**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1`
Expected: PASS（5 项通过，0 失败）。

---

## Task 5: 单半场攻防模拟引擎（`PvpBattleSession.cs`）

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpBattleSession.cs`
- Modify: `UnityGame/Tests/PvpDomainTests.cs`（新增攻防备战配额、3 枚急令限额、改道仅限未出发梯队、斥候冷却、半场结算测试）

- [ ] **Step 1: 在 `PvpDomainTests.cs` 先写 4 项失败测试**
  1. `TestPrepQuotasAndAmbushLimit`：守方在非伏点设伏被拒绝、超 3 个伏兵被拒绝；攻方第 1 梯队编 2 名 Boss 被拒绝、超 480 兵粮被拒绝；
  2. `TestDefenderInBattleAdjustments`：开战后不可撤回旧将、不可新设伏兵；临阵移防受 3 枚军令、12 秒冷却与 `<= 380px` 距离限制；预备将补明阵与升阶正常扣费；
  3. `TestAttackerInBattleAdjustments`：派斥候扣 15 兵粮且遵守单路 8s / 全局 4s 冷却；后队改道对已出发梯队报错、对未出发梯队成功改路并扣 1 令；强攻号令给指定路线敌军加 25% 护盾与 3.5s 急行并扣 1 令；总急令耗尽至 0 后再下令被拒；
  4. `TestHalfSettlementSummary`：3 批梯队全部刷完并清空后半场结束，正确产出 `PvpHalfSummary`（剩余城防、击退 Boss 数、未暴露/识破/中伏明细与路线轨迹）。

- [ ] **Step 2: 运行测试确认失败**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1`
Expected: 编译失败（`PvpBattleSession` 未定义）。

- [ ] **Step 3: 实现 `UnityGame/Assets/Scripts/Domain/PvpBattleSession.cs`**

核心状态与方法契约：
- 内部组合：
  - `public BattleSession Core { get; private set; }`（已调 `EnablePvpMode()`，并用合并了 `database.Enemies` + `catalog.PvpEnemies` 的独立只读 `GameDatabase` 视图构造，零污染原数据库）；
  - `public AmbushVisionEngine Vision { get; private set; }`；
  - `public int AttackerSupply { get; private set; }`、`public int DefenderOrdersRemaining { get; private set; }`、`public int AttackerOrdersRemaining { get; private set; }`；
  - `public List<PvpPlannedWave> PlannedWaves { get; private set; }`（长度 3，每批含 `WaveIndex`、`ScheduledAt`、`Dispatched`、`List<PvpPlannedGroup> Groups`）；
  - 冷却计时器：`relocateReadyAt`、`globalScoutReadyAt`、`Dictionary<string, float> routeScoutReadyAt`、`reinforcementReadyAt`、`chargeOrderReadyAt`、`double supplyAccum`。
- 指令入口 `public PvpCommandResult Execute(PvpCommand cmd)`：
  - 严格按 `cmd.Side` + `Core.State` 鉴权（例如守方发 `DispatchScout` 立刻返回失败 `"无权执行攻方指令"`）；
  - `LockPrepReady` 分别标记 `DefenderReady` / `AttackerReady`，双方就绪或外部调用 `ForceStartBattleWithDefaults()` 时锁定双方布阵并调 `Core.Start()`；
  - `Tick(float deltaSeconds)`：每步按 `1/30s` 推进 `Core`、累加攻方兵粮恢复（`0.5/s`）、按 `ScheduledAt` 调度尚未出发的 3 批梯队与已触发波次的逐只刷兵队列、执行 `Vision.Advance(Core, Balance, stepEvents)`，并在全部 3 批梯队刷完且 `Core.Enemies.Count == 0` 时调用 `Core.FinishPvpVictory()`。
- 半场结算导出 `public PvpHalfSummary BuildHalfSummary()`：完整输出剩余城防、总城防伤害、击退 Boss 数、已破城 Boss 数、耗时实秒、所有伏兵最终揭秘列表（含从未被触发的 `unrevealed` 伏兵）及 3 批梯队原定/改道后路线记录。

- [ ] **Step 4: 运行测试验证通过**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1`
Expected: PASS（9 项通过，0 失败）。

---

## Task 6: 房主权威防窥视野过滤器（`PvpViewFilter.cs`）

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpViewFilter.cs`
- Modify: `UnityGame/Tests/PvpDomainTests.cs`（新增防窥零泄漏安全测试）

- [ ] **Step 1: 在 `PvpDomainTests.cs` 先写防窥安全断言测试 `TestViewFilterPreventsInformationLeaks`**

```csharp
private static void TestViewFilterPreventsInformationLeaks(GameDatabase db, PvpCatalog catalog)
{
    var half = CreateSampleHalfSession(db, catalog);
    // 备战态：守方设 1 明阵 + 1 伏兵，攻方排第 2 梯队走南路并编入吕布
    // ...
    PvpFilteredSnapshot attackerPrepSnap = PvpViewFilter.BuildSnapshot(half, PvpSide.Attacker, false);
    Require(attackerPrepSnap.Boards[0].VisibleHeroes.Count == 0, "备战期攻方快照严禁包含任何守方武将");
    Require(attackerPrepSnap.Boards[0].DefenderReserveCount == -1, "备战期攻方严禁窥见守方预备详情");

    PvpFilteredSnapshot defenderPrepSnap = PvpViewFilter.BuildSnapshot(half, PvpSide.Defender, false);
    Require(defenderPrepSnap.Boards[0].PlannedWaves.Count == 0, "备战期守方快照严禁包含攻方梯队路线与 Boss");

    half.ForceStartBattleWithDefaults();
    half.Tick(0.2f);
    PvpFilteredSnapshot attackerBattleSnap = PvpViewFilter.BuildSnapshot(half, PvpSide.Attacker, false);
    Require(!attackerBattleSnap.Boards[0].VisibleHeroes.Exists(h => h.IsAmbush && !h.IsRevealed), "战中攻方快照严禁泄漏未暴露伏兵");

    PvpFilteredSnapshot fullRevealSnap = PvpViewFilter.BuildSnapshot(half, PvpSide.Attacker, true);
    Require(fullRevealSnap.Boards[0].VisibleHeroes.Exists(h => h.IsAmbush), "半场全图揭秘应展示全部伏兵");
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1`
Expected: 编译失败（`PvpViewFilter` 未定义）。

- [ ] **Step 3: 实现 `UnityGame/Assets/Scripts/Domain/PvpViewFilter.cs`**

- `BuildSnapshot(PvpBattleSession session, PvpSide viewer, bool fullReveal)`:
  - 构造 `PvpFilteredSnapshot`（`Boards` 含 1 个 `PvpBoardSnapshot`，`BoardIndex = 0`）；
  - 当 `viewer == PvpSide.Attacker && !fullReveal`：仅拷贝 `session.Vision.IsSlotVisibleToAttacker(hero)` 为真的守将（备战期一律为空），`DefenderGold = -1`、`DefenderReserveCount = -1`，完整保留攻方自己的 `AttackerSupply`、`AttackerOrdersRemaining` 与 `PlannedWaves`；
  - 当 `viewer == PvpSide.Defender && !fullReveal`：完整拷贝守方自己的全部守将（含伏兵标记）、`DefenderGold`、`DefenderOrdersRemaining` 与场上已入阵敌军，清空 `PlannedWaves`（仅提供 `RemainingWaveCount` 标量）且 `AttackerSupply = -1`；
  - 当 `fullReveal == true`：双方皆可见完整守军（含未触发伏兵）、完整梯队原定与改道轨迹以及伏兵日志。
- `FilterEvents(IList<BattleEvent> events, PvpBattleSession session, PvpSide viewer)`:
  - 对攻方过滤掉涉及未暴露伏兵的 `recruit` / `move` / `upgrade` 等私密事件；
  - 始终放行 `ambush_spotted`、`ambush_triggered`、`boss_spawn`、`leak`、`victory`、`defeat`、`pvp_charge_order` 等公开战场事件。

- [ ] **Step 4: 运行测试验证通过**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1`
Expected: PASS（10 项通过，0 失败）。

---

## Task 7: 上下半场主控裁判（`PvpMatchController.cs`）与端到端联机回归

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpMatchController.cs`
- Modify: `UnityGame/Tests/PvpDomainTests.cs`（新增上下半场完整攻守互换 + 40s 超时自动锁定 + 四级胜负裁决 + `LoopbackPvpTransport` 端到端测试）

- [ ] **Step 1: 在 `PvpDomainTests.cs` 先写上下半场端到端与裁判测试**
  1. `TestMatchTieBreakerRules`：逐级验证剩余城防优先 → 同城防比击退 Boss 数 → 同 Boss 比攻方破城耗时/总伤 → 完全一致判平局；
  2. `TestPrepTimeoutAutoLock`：40 秒备战超时后自动锁定空草稿并补默认基础布阵/梯队，绝不卡死；
  3. `TestFullTwoHalfMatchOverLoopback`：通过 `LoopbackPvpTransport.CreatePair()` 跑通「握手校验 → 选将 → 上半场盲布阵 → 派斥候破伏 + 踩雷 + 后队改道 → 上半场全图揭秘 → 攻守互换下半场 → 终局 `PvpMatchResult`」，同时断言客机全程收到的 10Hz 快照包从未泄漏未暴露伏兵。

- [ ] **Step 2: 运行测试确认失败**

Run: `./UnityGame/Tests/Run-PvpDomainTests.ps1`
Expected: 编译失败（`PvpMatchController` 未定义）。

- [ ] **Step 3: 实现 `UnityGame/Assets/Scripts/Domain/PvpMatchController.cs`**

核心能力：
- 维护 `PvpPhase Phase`、`int HalfNumber (1/2)`、`float PhaseTimerSeconds`、`PvpSide HostSide`（上半场 `Defender`，下半场自动切换 `Attacker`）；
- `AttachHostTransport(IPvpTransport transport)`：处理首包 `Handshake`（校验 `ProtocolVersion` 与 `MapHash`，不一致立刻回传拒绝原因）、消费客机发来的 `PvpCommand` 包、执行 `ActiveHalf.Execute(cmd)`、非法指令回传 `CommandReject`；
- `Tick(float deltaSeconds)`：按阶段推进倒计时（40s 备战自动兜底、12s 揭秘自动进下半场）、推进 `ActiveHalf.Tick`、即时下发经 `PvpViewFilter.FilterEvents` 过滤的事件包，每 3 个逻辑步（10Hz）向客机下发经 `PvpViewFilter.BuildSnapshot` 裁剪的权威快照；
- `ResolveMatchResult(PvpHalfSummary half1, PvpHalfSummary half2)`：严格按四级胜负口径输出不可变 `PvpMatchResult`（`Winner`：`Host` / `Client` / `Draw`、`Reason` 与上下半场完整统计）。

- [ ] **Step 4: 运行 Phase 1 完整验证与既有仓库全量回归**

Run:
```powershell
python tools/build_pvp_content.py --verify-only
if ($?) { python tools/test_pvp_content.py }
if ($?) { ./UnityGame/Tests/Run-PvpDomainTests.ps1 }
if ($?) { ./UnityGame/Tests/Run-Tests.ps1 }
if ($?) { ./UnityGame/Tests/Run-MetaDomainTests.ps1 }
if ($?) { python tools/build_meta_content.py --verify-only }
```
Expected: 全部 6 条校验与测试命令退出码为 `0`，既有单机/无尽/外循环回归零失败。

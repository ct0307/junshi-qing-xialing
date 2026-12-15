# 子项目 0：武将池第一批扩容（25 → 44 名）实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在严格保留原有 25 将与历史产物（`database-relief.json`、`Builds/Relief-20261202`）的前提下，按设计规格书 [2026-12-14-hero-roster-expansion-44-design.md](../../specs/2026-12-14-hero-roster-expansion-44-design.md) 落地第一批 +19 名三国硬核名将（总计 44 名，魏蜀吴群各 11 人）、19 套独立三阶机制、3 套新透明特效与 19 将专属视觉签名、6 组新武器音频路由预埋、Google Flow 立绘与头像自动化去背管线以及独立构建/回归验证体系。

**Architecture:** 领域层通过新建 `HeroGrowthExpanded.cs` 与 `ExpandedSkills.cs`（`BattleSession` partial）承接 19 个新技能及 5 个通用战场原语（毒瘴区、盾墙/严阵阻停区、冷却加速光环、必报集火印、共享破甲），在 `CombatSystem.cs` / `BattleSession.cs` 仅做最小侵入挂钩，严守 C# 5 语法与 `/warnaserror+` 编译要求；表现层通过 `BattleEffectsExpanded.cs` 分派 19 将专属特效并预埋 `GameAudio.cs` 新武器音频族；数据层以 `database-relief.json` 为只读基底生成独立 `database-expansion.json`（规则版本 `expansion-44-20261214-v1`）。

**Tech Stack:** Unity 6.3 LTS (`6000.3.28f1`)、C# 5（纯 C# Domain 经 `.NET Framework 4 csc.exe /langversion:5 /warnaserror+` 独立编译）、uGUI、Python 3 + Pillow + NumPy、Windows PowerShell 5.1、Google Flow（浏览器生图）。

---

## 文件结构总览

| 文件路径 | 操作 | 职责 |
| --- | --- | --- |
| `tools/build_expansion_content.py` | Create | 读取 `database-relief.json` 基底，追加 19 名新武将完整数据，生成 `database-expansion.json`，支持 `--verify-only` 校验 |
| `tools/test_expansion_content.py` | Create | Python 自动化校验脚本：核验 44 将阵营平衡（11×4）、定位无空白、四项选将情报齐全、旧 25 将零变化 |
| `UnityGame/Assets/Resources/Game/database-expansion.json` | Generate | 44 将正式配置（规则版本 `expansion-44-20261214-v1`） |
| `UnityGame/Assets/Scripts/Domain/CatalogValidator.cs` | Modify | 注册 19 个新技能 ID 至 `HeroSkills` 白名单 |
| `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs` | Modify | 为 `HeroUnit` 与 `EnemyUnit` 增加新原语状态字段（C# 5 纯字段） |
| `UnityGame/Assets/Scripts/Domain/HeroGrowthExpanded.cs` | Create | 19 个新技能的三阶 `HeroGrowthProfile` 解析与中文化成长/升阶文案 |
| `UnityGame/Assets/Scripts/Domain/HeroGrowth.cs` | Modify | 扩展 `HeroGrowthProfile` 属性并将新技能委托至 `HeroGrowthExpanded` |
| `UnityGame/Assets/Scripts/Domain/ExpandedSkills.cs` | Create | `BattleSession` partial：5 个通用原语（`PoisonArea`、`BarricadeZone`、冷却光环、必报/碎甲、狂骨/连击）与 19 个新技能结算 |
| `UnityGame/Assets/Scripts/Domain/CombatSystem.cs` | Modify | 在 `Damage`、`Kill`、`Power`、`AdvanceCombat`、技能分派、`PrimarySkillDamageMultiplier`、`GetAttackCharge` 做最小挂钩 |
| `UnityGame/Assets/Scripts/Domain/BattleSession.cs` | Modify | 在 `AdvanceEnemies`（盾墙阻停/严阵驱散加速）、`AdvanceEnemySkill`（毒瘴减疗）和波末结算（刘备城防回复）做最小挂钩 |
| `UnityGame/Tests/ExpansionDomainTests.cs` | Create | 19 个新技能 × 1/2/3 阶边界断言 + 四大纯阵营（纯魏/纯蜀/纯吴/纯群）五关自动模拟 |
| `UnityGame/Tests/Run-ExpansionDomainTests.ps1` | Create | `csc.exe /langversion:5 /warnaserror+` 编译运行 `ExpansionDomainTests.cs` |
| `tools/build_expansion_vfx.py` | Create | 生成 3 套高燃透明发光国风特效贴图：`vfx_poison_mist.png`、`vfx_shield_wall.png`、`vfx_shockwave_gold.png` |
| `UnityGame/Assets/Scripts/Presentation/BattleEffectsExpanded.cs` | Create | `BattleEffects` partial：19 名新武将普攻弹道、技能演出、毒云/盾墙/严阵区与光环连线视觉 |
| `UnityGame/Assets/Scripts/Presentation/BattleEffects.cs` | Modify | 委托新技能与新事件（`poison`/`barricade`/`aura`/`shockwave`/`vendetta`）至 `BattleEffectsExpanded` |
| `UnityGame/Assets/Scripts/Presentation/GameAudio.cs` | Modify | 预埋 6 个新武器音频族路由与 6 名招牌新将 `skill.<heroId>` 优先查找及平滑回退 |
| `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs` | Modify | 按 `database-expansion` → `database-relief` → `database-topology` 顺序加载 |
| `UnityGame/Assets/Scripts/Presentation/MenuViews.cs` | Modify | 主菜单「廿五名将」改为动态读取 `database.Heroes.Count` |
| `tools/expansion_art_prompts.json` | Create | 19 名新武将 Google Flow 统一风格提示词与阵营色盘清单 |
| `tools/process_expansion_portraits.py` | Create | 将 `tools/expansion_art_raw/<id>.png` 一键去背标准化至 `CharactersRelief/` 并自动裁切头像至 `PortraitsRefined/` |
| `UnityGame/Assets/Editor/UiExpansionChecks.cs` | Create | 独立 Unity 验收脚本：校验 44 将加载、选将 4 阵营筛选滚动、19 新将局内出场特效渲染与截图留档 |
| `UnityGame/Assets/Editor/YanyiBuild.cs` | Modify | 增加 `BuildWindowsExpansion` / `BuildAndroidExpansion`（独立输出至 `Builds/Expansion-20261214/`） |
| `tools/Build-Game.ps1` | Modify | 增加 `Expansion` / `WindowsExpansion` / `AndroidExpansion` 目标 |

---

### Task 1: 内容生成脚本与 44 将正式配置（`database-expansion.json`）

**Files:**
- Create: `tools/test_expansion_content.py`
- Create: `tools/build_expansion_content.py`
- Generate: `UnityGame/Assets/Resources/Game/database-expansion.json`

- [ ] **Step 1: 编写失败的 Python 内容校验测试 `tools/test_expansion_content.py`**

```python
"""校验 database-expansion.json（44 名武将、四阵营各 11 人、零破坏旧配置）。"""
from __future__ import annotations

import collections
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"
RELIEF_DB = GAME_DIR / "database-relief.json"
EXPANSION_DB = GAME_DIR / "database-expansion.json"

EXPECTED_NEW_IDS = {
    "liu_bei", "wei_yan", "fa_zheng",
    "dian_wei", "xu_huang", "yu_jin", "zhang_he", "xiahou_dun",
    "sun_quan", "sun_ce", "gan_ning", "zhou_tai", "lu_kang",
    "gao_shun", "chen_gong", "jia_xu", "ju_yi", "yan_liang", "gongsun_zan",
}


def main() -> None:
    assert EXPANSION_DB.exists(), f"缺少 {EXPANSION_DB}"
    relief = json.loads(RELIEF_DB.read_text(encoding="utf-8"))
    exp = json.loads(EXPANSION_DB.read_text(encoding="utf-8"))

    assert len(exp["Heroes"]) == 44, f"预期 44 名武将，实际 {len(exp['Heroes'])}"
    relief_map = {h["Id"]: h for h in relief["Heroes"]}
    exp_map = {h["Id"]: h for h in exp["Heroes"]}
    assert len(exp_map) == 44, "存在重复武将 Id"

    # 旧 25 将必须完全一致
    for hid, old_hero in relief_map.items():
        assert exp_map.get(hid) == old_hero, f"旧武将 {hid} 字段被意外改动"

    # 新增 19 将完整存在
    new_ids = set(exp_map) - set(relief_map)
    assert new_ids == EXPECTED_NEW_IDS, f"新增武将集合不符: {new_ids ^ EXPECTED_NEW_IDS}"

    # 四阵营各 11 人，五定位均 >= 8
    factions = collections.Counter(h["Faction"] for h in exp["Heroes"])
    assert dict(factions) == {"shu": 11, "wei": 11, "wu": 11, "qun": 11}, f"阵营失衡: {dict(factions)}"
    roles = collections.Counter(h["Role"] for h in exp["Heroes"])
    for role in ("定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位"):
        assert roles[role] >= 8, f"定位 {role} 数量不足: {roles[role]}"

    # 四项选将情报与属性正数校验
    for hid in EXPECTED_NEW_IDS:
        h = exp_map[hid]
        for field in ("Name", "Title", "Description", "SelectionFeature", "SelectionStrength", "SelectionLimitation", "SelectionUseCase", "Skill", "SpriteId", "Accent"):
            assert h.get(field) and str(h[field]).strip(), f"{hid} 缺少 {field}"
        assert h["SpriteId"] == f"Game/Characters/{hid}", f"{hid} SpriteId 命名不规范"
        for num in ("Cost", "Range", "Damage", "AttackInterval", "BasicAttackInterval", "BasicDamageScale", "SkillCooldown", "SkillDamageScale"):
            assert h[num] > 0, f"{hid}.{num} 必须大于 0"

    # 规则版本隔离校验
    for lv in exp["Levels"]:
        assert lv["CombatRuleVersion"] == "expansion-44-20261214-v1", f"关卡 {lv['Id']} 规则版本未隔离"

    print("OK: database-expansion.json 44 将结构与隔离校验全部通过")


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: 运行测试确认初始失败**

Run: `python tools/test_expansion_content.py`
Expected: FAIL with `AssertionError: 缺少 ...database-expansion.json`

- [ ] **Step 3: 实现 `tools/build_expansion_content.py` 并生成 `database-expansion.json`**

按规格书第 3 节全部 19 名武将的完整数值（`Cost`, `Range`, `Damage`, `AttackInterval = round(BasicAttackInterval * 2.0, 2)`, `BasicAttackInterval`, `BasicDamageScale`, `SkillCooldown`, `SkillDamageScale`, `Accent`, `Title`, `Description`, 四项选将情报）编写 `tools/build_expansion_content.py`：
- 读取 `UnityGame/Assets/Resources/Game/database-relief.json`（只读深拷贝，绝不修改原文件）；
- 追加 19 条新武将条目；
- 将 `Levels[*].CombatRuleVersion` 设为 `"expansion-44-20261214-v1"`；
- 支持 `--verify-only`：对比当前磁盘 `database-expansion.json` 与内存中期望输出是否字节级一致，并校验 44 将完整约束。

Run: `python tools/build_expansion_content.py`
Expected: 输出 `Generated UnityGame/Assets/Resources/Game/database-expansion.json (44 heroes, 5 levels, version=expansion-44-20261214-v1)`

- [ ] **Step 4: 运行校验脚本与 `--verify-only`**

Run: `python tools/build_expansion_content.py --verify-only; python tools/test_expansion_content.py`
Expected: 两条命令均退出码 0，输出校验通过。

---

### Task 2: 领域白名单、状态字段与三阶成长扩展

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/CatalogValidator.cs:8`
- Modify: `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs:19-65`
- Modify: `UnityGame/Assets/Scripts/Domain/HeroGrowth.cs:7-159`
- Create: `UnityGame/Assets/Scripts/Domain/HeroGrowthExpanded.cs`

- [ ] **Step 1: 在 `CatalogValidator.cs` 注册 19 个新技能 ID**

在 `CatalogValidator.HeroSkills` 中追加：
```csharp
"benevolence", "frenzy", "vendetta",
"berserk_axe", "armor_break", "discipline", "adapt_net", "wrath_cleave",
"balance_aura", "conqueror", "raid_reset", "bulwark", "bastion",
"phalanx", "cooldown_tactic", "poison_mist", "anti_armor", "shockwave", "white_horse"
```

- [ ] **Step 2: 在 `RuntimeTypes.cs` 为 `HeroUnit` 与 `EnemyUnit` 增加新原语纯字段**

向 `HeroUnit` 添加：
```csharp
internal int FrenzyStacks, RaidKillCounter, BulwarkCastCount, WhiteHorseCycle;
internal float LastCombatAt, RaidBuffUntil, AdaptSwitchReadyAt, BastionAssistReadyAt, TacticStrikeReadyAt;
internal float BenevolenceUntil, HasteBuffUntil, CooldownBuffUntil, CooldownBuffBonus, TacticBonusDamage;
internal bool LastAdaptMulti;
```
向 `EnemyUnit` 添加：
```csharp
internal float PoisonUntil, PoisonDamage, PoisonPercentDps;
internal HeroUnit PoisonOwner;
internal FireSpreadBudget PoisonBudget;
internal int PoisonGeneration;
internal float ArmorBreakUntil, ArmorBreakRatio;
internal float VendettaUntil;
internal HeroUnit VendettaOwner;
internal bool VendettaTransferred;
internal float BarricadeBlockedUntil;
```

- [ ] **Step 3: 扩展 `HeroGrowthProfile` 并新建 `HeroGrowthExpanded.cs`**

在 `HeroGrowth.cs` 的 `HeroGrowthProfile` 中补充 19 新技能所需的成长参数字段（C# 5 纯字段，避免 `get =>`）：
```csharp
public float IgnoreArmorRatio, ArmorBreakRatio, CooldownSpeedBonus, BarrierDuration, PoisonRadius, WaveRadius, WaveLength;
public int MaxFrenzyStacks, ExtraTargets, MultiHitCount;
public bool SpreadPoison, PoisonAntiHeal, TransferVendetta, DoubleWave, BarrierCounter, AuraRefresh, KillCooldownReset;
```
新建 `UnityGame/Assets/Scripts/Domain/HeroGrowthExpanded.cs`（`public static class HeroGrowthExpanded`）：
- `public static bool IsExpandedSkill(string skill)`：判断 19 个新技能 ID；
- `public static void Apply(HeroDefinition definition, int stage, HeroGrowthProfile profile)`：严格按规格书第 3 节填充每个技能 1/2/3 阶参数（如 `xu_huang` `IgnoreArmorRatio=0.6f`, `ArmorBreakRatio=second?0.5f:0f`；`wei_yan` `MaxFrenzyStacks=second?10:6`；`gao_shun` `BarrierDuration=second?3.5f:2.5f`, `BarrierCounter=third`；`jia_xu` `PoisonRadius=second?136.5f:105f`, `SpreadPoison=second`, `PoisonAntiHeal=third` 等）；
- `public static string GetDescription(HeroDefinition definition, HeroGrowthProfile value)`：返回 19 名武将准确的 1/2/3 阶中文成长描述；
- `public static string GetUpgradeSummary(HeroDefinition definition, int currentLevel)`：返回精确的 `1阶→2阶` 与 `2阶→3阶` 升阶变化摘要。

在 `HeroGrowth.cs` 的 `Resolve`、`GetDescription`、`GetUpgradeSummary` 中优先调用 `HeroGrowthExpanded`。

- [ ] **Step 4: 用现有测试编译验证 C# 5 语法零警告、旧回归全绿**

Run: `./UnityGame/Tests/Run-Tests.ps1; ./UnityGame/Tests/Run-ReliefDomainTests.ps1`
Expected: 编译 0 错误 0 警告（`/langversion:5 /warnaserror+`），旧测试全绿。

---

### Task 3: 领域层 5 大通用战场原语与 19 个新技能实现

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/ExpandedSkills.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/CombatSystem.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.cs`

- [ ] **Step 1: 创建 `UnityGame/Assets/Scripts/Domain/ExpandedSkills.cs`（`BattleSession` partial）**

实现以下清晰分离的内部模块（严格 C# 5）：
1. **区域集合与每步更新**：
   - `private sealed class PoisonArea { public int Id; public Point2 Position; public float Radius, Until, BaseDps, PercentDps; public HeroUnit Owner; public bool Spreads, AntiHeal; }`
   - `private sealed class BarricadeZone { public int Id; public Point2 Position; public RouteDefinition Route; public float Travelled, HalfSpan, Until, SlowFactor, Dps, ArmorBreakRatio, CounterDamage; public HeroUnit Owner; public bool HardBlock, StripHaste, Vulnerable, CounterTriggered; }`
   - `private void AdvanceExpandedEffects(float delta)`：
     - 维护狂骨脱战衰减（`wei_yan` 脱战 5s 衰减 1 层）；
     - 结算 `poisonAreas`（刷新敌人 `PoisonUntil/PoisonDamage/PoisonPercentDps` 与 `ArmorBreakRatio=0.35f`，并结算持续毒伤，对 Boss 百分比每秒封顶 22 点）；
     - 结算 `barricadeZones`（于禁严阵减速/驱散 `HasteUntil`/易伤/压制伤；高顺盾墙对普通兵与轻骑设置 `BarricadeBlockedUntil = Time + 0.12f`、对 Boss 施加 `0.45f` 减速、2 阶降甲 40%、3 阶消散时触发 `陷阵反冲` 震击波）；
     - 维护常驻光环：孙权 `balance_aura`（半径 `Range`，冷却加速 18%/28%，2 阶 +12% 伤害）与陆抗 `bastion`（链接最近 2/3 名友军共享 +12% 射程）。
2. **共享辅助查询钩子**（供 `CombatSystem.cs` / `BattleSession.cs` 调用）：
   - `private float GetHeroAttackSpeedScale(HeroUnit hero)`：整合典韦敌数狂攻（+6%/敌，上限 +48%）、魏延 2 阶狂骨攻速（+3%/层）、法正 2 阶必报提速（+15%）；
   - `private float GetHeroCooldownScale(HeroUnit hero)`：整合孙权常驻制衡光环与陈宫 `CooldownBuffBonus`（上限封顶 1.65x 防止零冷却溢出）；
   - `private float GetExpandedPowerMultiplier(HeroUnit hero)`：整合刘备仁德 +15%、孙权 2 阶 +12%、魏延狂骨 +5%/层、周泰敌数 +4%/敌与残城防 +25%、甘宁 2 阶击杀后普攻 +30%；
   - `private float GetExpandedRangeBonus(HeroUnit hero)`：陆抗乐乡防线 +12% 射程、公孙瓒 2 阶 +12% 射程；
   - `private float GetEnemyHealerScale(EnemyUnit target)`：处于 3 阶贾诩毒瘴区或残毒中时返回 `0.3f`（减疗 70%）；
   - `private float GetExpandedIgnoreArmor(HeroUnit owner)`：徐晃 0.60、鞠义 0.75、孙策第 3 击/张郃单敌 2 阶按上下文传入（使用临时 `float activeIgnoreArmor` 字段在单次 `Shot` 中生效后复位）；
   - `private void OnExpandedKill(HeroUnit killer, EnemyUnit enemy)`：
     - 魏延叠加 `FrenzyStacks`；
     - 甘宁按阶返还 40%/65% 当前剩余技能冷却、2 阶续 `RaidBuffUntil = Time + 3f`、3 阶每 3 杀触发「锦帆旋风」360° 斩击；
     - 法正 3 阶必报目标倒下时转移印记至最近强敌并引爆范围真伤；
     - 贾诩 2/3 阶毒杀传染残毒（受 `FireSpreadBudget` 代数与人数上限保护，绝不递归死循环）；
   - `private void OnExpandedAllySkillCast(HeroUnit caster, EnemyUnit target)`：
     - 陆抗 3 阶（防线友军放技能，间隔 ≥2.5s）向目标落点倾泻 3 目标压制箭雨；
     - 陈宫 3 阶（受妙算友军放技能，间隔 ≥2s）向目标劈下无视护甲奇谋雷击；
   - `private void ApplyExpandedWaveBenefits()`：波末处理刘备仁德回城防（城防未满回 1 点，单局 `BenefitUsed < 6`）。
3. **19 个新技能完整分派 `TryCastExpandedSkill(HeroUnit hero, HeroGrowthProfile growth, List<EnemyUnit> targets, EnemyUnit target, float damage, float range)`**：
   - 逐一精确实现规格书第 3 节全部 19 个技能的 1/2/3 阶逻辑，并规范发射 `BattleEvent`（`attack`、`poison`、`barricade`、`aura`、`shockwave`、`vendetta`、`notice`）。

- [ ] **Step 2: 在 `CombatSystem.cs` 与 `BattleSession.cs` 接入最小挂钩**

1. `CombatSystem.cs`：
   - `GetAttackCharge`：为 `yan_liang` (`shockwave`) 增加 `0.4f` 蓄力；
   - `PrimarySkillDamageMultiplier`：为 19 个新技能补充与 `database-expansion.json` 匹配的精准系数；
   - `AdvanceCombat` 开头调用 `AdvanceExpandedEffects(delta)`；
   - 普攻与技能冷却分别除以 `GetHeroAttackSpeedScale(hero)` 和 `GetHeroCooldownScale(hero)`；
   - 典韦 3 阶狂战普攻（射界 ≥4 敌）触发小范围横扫溅射；陈宫妙算友军普攻附加 `TacticBonusDamage`；
   - `Power(hero)` 乘以 `GetExpandedPowerMultiplier(hero)`；
   - `Damage(...)` 中叠加 `enemy.ArmorBreakRatio`（`Time < enemy.ArmorBreakUntil`）和 `activeIgnoreArmor`，并在命中 `Time < enemy.VendettaUntil` 目标时附加 22% 无视护甲真伤 + 2 阶友军 2s 攻速加成；
   - `Kill(...)` 中调用 `OnExpandedKill(lastDamageOwner, enemy)`；
   - `switch (skill)` 的 `default` 中调用 `if (!TryCastExpandedSkill(hero, growth, targets, target, damage, range)) Shot(hero, target, damage, true);`，并在任意技能施放后调用 `OnExpandedAllySkillCast(hero, target)`。
2. `BattleSession.cs`：
   - `GetMaximumRange` 叠加 `GetExpandedRangeBonus`；
   - `AdvanceEnemies` 中检查 `Time < enemy.BarricadeBlockedUntil`（阻停普通兵与轻骑前进，Boss 照常受减速推进）；
   - `AdvanceEnemySkill` 的 `healer` 治疗量乘以 `GetEnemyHealerScale(other)`；
   - 波末奖励发放处调用 `ApplyExpandedWaveBenefits()`。

- [ ] **Step 3: 编译并验证旧测试零回归**

Run: `./UnityGame/Tests/Run-Tests.ps1; ./UnityGame/Tests/Run-ReliefDomainTests.ps1`
Expected: 编译 0 错误 0 警告，旧 139+ 规则测试与 14/14 Relief 领域测试全部 PASS。

---

### Task 4: 19 新技能全覆盖单元测试与四大纯阵营实战模拟

**Files:**
- Create: `UnityGame/Tests/ExpansionDomainTests.cs`
- Create: `UnityGame/Tests/Run-ExpansionDomainTests.ps1`

- [ ] **Step 1: 编写 `UnityGame/Tests/ExpansionDomainTests.cs`**

包含三大类自动化验证：
1. **目录与配置完整性测试**：加载 `database-expansion.json`，通过 `CatalogValidator.Validate`（0 错误），验证 44 将、4 阵营各 11 人、19 新将 1/2/3 阶成长描述与升阶摘要非空。
2. **19 个新技能逐一行为断言（覆盖 1/2/3 阶关键机制）**：
   - `liu_bei`：友军增伤 + 波末回城防且不超过全局上限 6 + 3 阶缩减冷却；
   - `wei_yan`：击退叠狂骨（1 阶上限 6、2 阶上限 10）+ 3 阶整圈溅射；
   - `fa_zheng`：挂必报印后友军命中附加真伤 + 3 阶击杀转移印记；
   - `dian_wei`：敌数越多攻速越快 + 2 阶直线掷戟 + 3 阶狂战普攻溅射；
   - `xu_huang`：无视 60% 护甲且对盾兵增伤 + 2 阶全队共享碎甲 + 3 阶击杀二次重劈；
   - `yu_jin`：严阵区减速 + 2 阶驱散敌方疾驰 + 3 阶最多 2 区且带易伤；
   - `zhang_he`：单敌穿刺 vs 3 敌扇形齐射切换 + 3 阶切态零冷却追射；
   - `xiahou_dun`：对骑兵特攻 + 2 阶命中减冷却 + 3 阶烈焰枪气波；
   - `sun_quan`：常驻光环加速友军技能冷却 + 3 阶齐射充能军令；
   - `sun_ce`：三连枪击 + 2 阶击退转火 + 3 阶霸王震地波；
   - `gan_ning`：击退返还 40%/65% 冷却 + 3 阶每 3 杀触发锦帆旋风；
   - `zhou_tai`：击退普通兵 + 2 阶残城防增伤 + 3 阶每 2 次技能全周回斩；
   - `lu_kang`：防线友军射程 +12% + 3 阶友军施技联动压制箭雨；
   - `gao_shun`：陷阵盾墙硬停冲锋轻骑、不硬停 Boss + 3 阶消散反冲；
   - `chen_gong`：缩短 2/3 友军冷却 + 3 阶友军施技触发奇谋雷击；
   - `jia_xu`：毒瘴百分比蚀血降甲 + 2 阶毒杀传染 + 3 阶军医减疗 70%；
   - `ju_yi`：无视 75% 护甲对重甲/骑兵特攻 + 2 阶贯穿 + 3 阶三连重矢；
   - `yan_liang`：蓄力裂地冲击波 + 2 阶加长破盾 + 3 阶双道交叉波；
   - `gongsun_zan`：优先锁定高速轻骑 + 3 阶每 2 轮触发 6 目标白马齐射。
3. **四大纯阵营国家队实战模拟（`-Simulate` 开关）**：
   - 纯蜀 10 将（含刘备、魏延、法正）、纯魏 10 将（含典韦、徐晃、于禁、张郃、夏侯惇）、纯吴 10 将（含孙权、孙策、甘宁、周泰、陆抗）、纯群 10 将（含高顺、陈宫、贾诩、鞠义、颜良、公孙瓒，自动跳过本关禁选 Boss 补齐）分别跑通五关 1× 与 2× 模拟，校验零异常、1× 全胜，并输出 DPS 分布摘要以验证数值无超模/废卡。

- [ ] **Step 2: 创建 `UnityGame/Tests/Run-ExpansionDomainTests.ps1`**

```powershell
param([switch]$Simulate)
$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'ExpansionDomainTests.cs'
$binary = Join-Path $PSScriptRoot 'bin/ExpansionDomainTests.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw 'ExpansionDomainTests 编译失败' }
if ($Simulate) { & $binary '--simulate' } else { & $binary }
if ($LASTEXITCODE -ne 0) { throw 'ExpansionDomainTests 执行失败' }
```

- [ ] **Step 3: 执行专项测试与全阵营实战模拟**

Run: `./UnityGame/Tests/Run-ExpansionDomainTests.ps1 -Simulate`
Expected: 20+/20+ 单元测试全部通过，四大纯阵营五关 1× 模拟全胜、无异常，打印伤害分布摘要。如发现个别新将伤害偏低或偏高，微调 `tools/build_expansion_content.py` 中的 `Damage` / `SkillDamageScale` 后重新生成并复跑至完全均衡。

---

### Task 5: 3 套新透明特效素材合成与 19 将专属视觉签名

**Files:**
- Create: `tools/build_expansion_vfx.py`
- Generate: `UnityGame/Assets/Resources/Game/EffectsRelief/vfx_poison_mist.png`
- Generate: `UnityGame/Assets/Resources/Game/EffectsRelief/vfx_shield_wall.png`
- Generate: `UnityGame/Assets/Resources/Game/EffectsRelief/vfx_shockwave_gold.png`
- Create: `UnityGame/Assets/Scripts/Presentation/BattleEffectsExpanded.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleEffects.cs`

- [ ] **Step 1: 编写 `tools/build_expansion_vfx.py` 生成 3 套透明发光特效**

使用 Pillow + NumPy（与现有 `Game/EffectsRelief/` 同规格 512×512 透明 RGBA PNG）：
- `vfx_poison_mist.png`：多层旋涡幽碧毒云（核心亮翠 `#78F2A8` → 中层幽绿 `#2D8A5A` → 边缘透明烟雾粒子）；
- `vfx_shield_wall.png`：玄铁重盾弧形结界光栅（金属冷蓝 `#96B8D4` + 鎏金阵纹 `#F2C96B` 竖向能量柱）；
- `vfx_shockwave_gold.png`：金红裂地扇形/长轨冲击波（炽金核心 `#FFF1B8` → 朱红焰边 `#E85634` 拖尾）。

Run: `python tools/build_expansion_vfx.py`
Expected: 产出 3 个透明 PNG 文件，且校验尺寸为 512×512、Alpha 通道分布正常。

- [ ] **Step 2: 编写 `BattleEffectsExpanded.cs` 并挂钩到 `BattleEffects.cs`**

在 `BattleEffectsExpanded.cs`（`public sealed partial class BattleEffects`）中实现：
- `TryEmitExpandedEvent(BattleEvent item, HeroDefinition hero)`：处理新事件 `poison`（持续旋转 `vfx_poison_mist` 毒云 + 传染碧绿连线）、`barricade`（高顺玄铁 `vfx_shield_wall` / 于禁湛蓝严阵框）、`aura`（刘备翠玉环/孙权碧金环/陆抗青铜连线/陈宫紫金连线）、`shockwave`（颜良/孙策 `vfx_shockwave_gold` 沿路推进）、`vendetta`（法正朱红必报锁定准星）；
- `TryExpandedBasicAttack(BattleEvent item, HeroDefinition hero)`：按 19 名新武将各自武器和主色盘发射专属普攻刀光/枪影/重弩/毒针/策谋光弹；
- `TryExpandedAttackCue(BattleEvent item, HeroDefinition hero)`：逐一实现规格书第 2.2 节中 19 名新武将的专属技能视觉演出（双戟交叉斩、破盾白金劈、巧变多箭齐射、白马六矢银雨、锦帆赤金旋风等）。

在 `BattleEffects.cs` 的 `EmitCore`、`BasicAttackCue`、`AttackCue` 委托调用 `BattleEffectsExpanded`。

---

### Task 6: 音频路由预埋、运行时配置切换与主菜单动态名将数

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/GameAudio.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/MenuViews.cs`

- [ ] **Step 1: 在 `GameAudio.cs` 预埋 6 个新武器音频族与 6 名招牌新将主声路由**

1. 扩展 `IsRepresentativeId(string id)`（或新增 `HasHeroSignatureSound`）：对 `gao_shun`, `jia_xu`, `dian_wei`, `sun_ce`, `ju_yi`, `liu_bei`, `sun_quan` 在播放技能时优先查询 `skill.<heroId>`，若 `catalog.HasSound(...)` 为 false 则平滑落到新武器族 `attack.<group>`，再不存在则自动回退到现有 `attack.melee / bow / control / tactic / support`；
2. 扩展 `AttackGroup(string id)` 与回退映射 `FallbackAttackGroup(string group)`：
   - `heavy_axe`（徐晃、颜良、魏延）→ 暂回退 `melee`
   - `twin_blade`（典韦、甘宁、周泰、孙策、夏侯惇）→ 暂回退 `melee`
   - `heavy_crossbow`（鞠义、张郃、公孙瓒）→ 暂回退 `bow`
   - `poison`（贾诩）→ 暂回退 `fire`
   - `phalanx`（高顺、于禁）→ 暂回退 `control`
   - `command`（刘备、孙权、法正、陆抗、陈宫）→ 暂回退 `tactic`
3. 处理新事件 `poison`、`barricade`、`shockwave`、`vendetta` 的合理冷却发声，防止同屏刷屏爆音。

- [ ] **Step 2: 更新 `YanyiGame.cs` 加载优先级与 `MenuViews.cs` 动态文案**

1. `YanyiGame.cs:73`：
```csharp
TextAsset json = Resources.Load<TextAsset>("Game/database-expansion")
    ?? Resources.Load<TextAsset>("Game/database-relief")
    ?? Resources.Load<TextAsset>("Game/database-topology");
```
2. `MenuViews.cs:76`：
```csharp
string heroCountBadge = database.Heroes.Count == 44 ? "四十四名将" : database.Heroes.Count == 25 ? "廿五名将" : database.Heroes.Count + "名将";
DrawAttributePill(left, heroCountBadge, 256, 584, 152, 44, InkWash.Glass, InkWash.Jade);
```
并微调右侧第三个胶囊「离线单机」的 X 坐标（`424`）避免与「四十四名将」重叠。

---

### Task 7: Google Flow 19 将立绘生图清单与自动去背/头像裁切管线

**Files:**
- Create: `tools/expansion_art_prompts.json`
- Create: `tools/process_expansion_portraits.py`
- Generate (via Google Flow + script): `UnityGame/Assets/Resources/Game/CharactersRelief/<19 hero ids>.png`
- Generate (via script): `UnityGame/Assets/Resources/Game/PortraitsRefined/<19 hero ids>.png`

- [ ] **Step 1: 编写 `tools/expansion_art_prompts.json`**

为全部 19 名新武将写入精确英文 + 中文对照的 Google Flow 动感厚涂提示词（明确人物辨识特征、武器动作、盔甲阵营色调、无木底座、纯白底 `#FFFFFF` 方便精准抠图）。

- [ ] **Step 2: 编写 `tools/process_expansion_portraits.py`**

实现以下 CLI 能力：
- 默认模式：扫描 `tools/expansion_art_raw/<hero_id>.png`（同时支持 `.jpg`/`.webp`）：
  1. 边缘连通域洪泛去背（对纯白/浅灰背景按亮度与色差羽化过渡，保留人物盔甲亮高光不误抠）；
  2. 计算主体非透明包围盒，按现有 `CharactersRelief/guan_yu.png` 等标准画布尺寸与脚底基线缩放居中，输出至 `UnityGame/Assets/Resources/Game/CharactersRelief/<hero_id>.png`；
  3. 取主体包围盒顶部 48% 居中正方形裁切头肩半身像，输出至 `UnityGame/Assets/Resources/Game/PortraitsRefined/<hero_id>.png`；
- `--check-assets` 模式：校验全部 19 名新将的立绘、头像及 3 套新特效 PNG 均已就位、分辨率合规且包含透明背景（四角透明像素占比 > 80%）。

- [ ] **Step 3: 打开浏览器使用 Google Flow 批量生成 19 名新武将立绘并落盘导入**

- 使用 `browser` subagent（或与用户协同）在 Google Flow 逐批按 `tools/expansion_art_prompts.json` 生成 19 张高燃国风厚涂立绘，下载至 `tools/expansion_art_raw/<hero_id>.png`；
- 运行：`python tools/process_expansion_portraits.py; python tools/process_expansion_portraits.py --check-assets`
- Expected: 19 张透明立绘与 19 张头像全部生成且检查 0 缺口、0 白边告警。

---

### Task 8: 独立构建入口、Unity 全画面自动化验收与跨模型审查

**Files:**
- Create: `UnityGame/Assets/Editor/UiExpansionChecks.cs`
- Modify: `UnityGame/Assets/Editor/YanyiBuild.cs`
- Modify: `tools/Build-Game.ps1`

- [ ] **Step 1: 创建 `UnityGame/Assets/Editor/UiExpansionChecks.cs` 并在 `YanyiBuild.cs` & `Build-Game.ps1` 注册独立入口**

1. `UiExpansionChecks.Run`：
   - 加载 `Game/database-expansion.json` 并运行 `CatalogValidator.Validate`；
   - 校验 44 名武将的 `CharactersRelief` 立绘、`PortraitsRefined` 头像及 3 套新特效贴图全部可由 `UiFactory.LoadSprite` 正常加载（零 null）；
   - 打开主菜单（断言动态徽章「四十四名将」）、选将页（逐一切换全部/魏/蜀/吴/群筛选按钮，断言每阵营显示 11 张卡片且滚动视口无越界），保存截图至 `docs/ui/runtime-expansion-20261214/`；
   - 分别用含 19 名新武将的 2 套满编阵容进入黄巾与赤壁战局，推进战斗触发全部 19 个新技能与专属特效，断言无异常并保存战局特效截图留档。
2. `YanyiBuild.cs` 增加 `BuildWindowsExpansion`（输出 `Builds/Expansion-20261214/Windows`）与 `BuildAndroidExpansion`（输出 `Builds/Expansion-20261214/Android`），绝不触碰 `Relief-20261202`。
3. `tools/Build-Game.ps1` 的 `ValidateSet` 与分发分支增加 `Expansion`、`WindowsExpansion`、`AndroidExpansion`。

- [ ] **Step 2: 运行全套回归验证与 Unity 自动化验收**

Run:
1. `python tools/build_expansion_content.py --verify-only`
2. `python tools/test_expansion_content.py`
3. `python tools/process_expansion_portraits.py --check-assets`
4. `./UnityGame/Tests/Run-ExpansionDomainTests.ps1 -Simulate`
5. `./UnityGame/Tests/Run-ReliefDomainTests.ps1`
6. `./UnityGame/Tests/Run-Tests.ps1`
7. `./tools/Build-Game.ps1 -Target Expansion`
8. `./tools/Build-Game.ps1 -Target WindowsExpansion`

Expected: 所有脚本、测试与构建全部退出码 0，截图目录 `docs/ui/runtime-expansion-20261214/` 生成完毕并通过人工/视觉复检。

- [ ] **Step 3: 跨模型代码审查（遵循全局 `dual-agent-flow` 规范）**

合并或收尾前，通过 `$HOME\.gemini\config\skills\dual-agent-flow\scripts\invoke-codex.ps1 -Action review` 对本次新增与改动文件做一次只读跨模型交叉审查，逐条核实并修复任何合理缺陷后，再复跑全量验证并更新 `AGENTS.md`。

---

## Self-Review 检查结论

- **Spec 覆盖度**：19 名新武将配置（Task 1）、白名单与三阶成长（Task 2）、5 个通用原语与 19 技能结算（Task 3）、单测+4 阵营实战模拟（Task 4）、3 套新特效+19 将视觉签名（Task 5）、音频族路由+动态文案（Task 6）、Google Flow 提示词+去背/裁头像管线（Task 7）、独立构建+Unity 截图验收（Task 8）——100% 对应规格书全部章节，零遗漏。
- **占位符扫描**：无 `TBD`、`TODO` 或模糊步骤。
- **类型与命名一致性**：`HeroGrowthExpanded`、`ExpandedSkills`、`PoisonArea`、`BarricadeZone`、`vfx_poison_mist`、`vfx_shield_wall`、`vfx_shockwave_gold`、`database-expansion.json`、`expansion-44-20261214-v1` 在全部 Task 中严格一致；所有 Domain 代码均遵循 C# 5 与 `/langversion:5 /warnaserror+` 规范。

# 选将武将特点摘要实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在战前选将页的现有右侧详情中，为全部25名武将显示简明特点、优点、局限、适用情形和与真实规则一致的关键数值。

**Architecture:** 选将文案作为独立配置字段，由内容生成器写入运行时数据库；数值显示复用战斗域的成长、冷却和伤害系数，避免第二套手填公式。UI保留五列卡片、原选择按钮和加入热区，仅扩展已存在的右侧详情面板，并在详情溢出时让说明区滚动。

**Tech Stack:** Unity 6.3 LTS、C# 5、uGUI、Python 3、Pillow、系统自带.NET Framework C#编译器。

---

## 文件与职责

- 修改 `tools/build_game_content.py`：在25名武将正式内容表中维护特点、优点、局限、适合情形四段选将文案；生成器仍是运行时内容的唯一来源。
- 修改 `UnityGame/Assets/Scripts/Domain/Definitions.cs`：在`HeroDefinition`增加四个字符串字段，名称依次为`SelectionFeature`、`SelectionStrength`、`SelectionLimitation`、`SelectionUseCase`。
- 修改 `UnityGame/Assets/Resources/Game/database.json`：由内容生成器产出25人的新文案字段；不手改生成结果。
- 修改 `UnityGame/Assets/Scripts/Domain/CatalogValidator.cs`：正式武将四字段为空时返回可定位到武将ID的错误。
- 修改 `UnityGame/Assets/Scripts/Domain/CombatSystem.cs`：增加只读预览接口，基础单击原始伤害复用`BasicScale`；特色技能原始伤害使用运行时共享的首个直接目标系数。将系数提取为共享常量供实际战斗和预览共同读取，避免两个分离实现；不得改变战斗结果。
- 修改 `UnityGame/Assets/Scripts/Presentation/MenuViews.cs`：重排选将右侧详情，显示特点、费用与动态数值、优点、局限、适合，并保留完整出手节奏和三阶成长说明。
- 修改 `UnityGame/Assets/Editor/UiRefinementMenuChecks.cs`：验证所有武将内容、阶位数值刷新、查看与入队相互独立、同关Boss说明可读，以及文本在选将面板内无溢出。
- 修改 `tools/test_hero_growth_content.py`：验证四类文案覆盖25人、非空、长度合适、生成数据库与正式运行时数据相等，并确认原有玩法身份和数值字段未变化。

## Task 1：建立武将内容字段与数据校验

**Files:**
- Modify: `tools/build_game_content.py`
- Modify: `UnityGame/Assets/Scripts/Domain/Definitions.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/CatalogValidator.cs`
- Modify: `tools/test_hero_growth_content.py`
- Modify: `UnityGame/Assets/Resources/Game/database.json`（仅由生成器改写）
- Test: `UnityGame/Tests/DomainTests.cs`

- [ ] **Step 1: 先写内容测试，确保新字段当前失败**

在`HeroGrowthContentTests`加入覆盖检查：

```python
SELECTION_FIELDS = {
    "SelectionFeature", "SelectionStrength", "SelectionLimitation", "SelectionUseCase"
}

def test_all_heroes_have_concise_selection_traits(self):
    self.assertEqual(25, len(self.database["Heroes"]))
    for hero in self.database["Heroes"]:
        with self.subTest(hero=hero["Id"]):
            self.assertTrue(SELECTION_FIELDS <= set(hero))
            for field in SELECTION_FIELDS:
                self.assertTrue(hero[field].strip(), field)
                self.assertLessEqual(len(hero[field]), 32, field)
```

运行`python tools/test_hero_growth_content.py`，确认该新测试因字段缺失失败，原测试结果如实记录。

- [ ] **Step 2: 为25名武将撰写简短、条件准确的四段文案**

将当前`HERO_ROWS`由11列扩为15列，在每一行末尾依次添加特点、优点、局限、适合情形；`make_database()`解包这四列并映射到`SelectionFeature`、`SelectionStrength`、`SelectionLimitation`、`SelectionUseCase`。保留原有`Description`用途不变。每段用简体中文书写，长度不超过32字；描述实际触发条件，例如追射须击退、伏击按敌军进出区域触发、群伤依赖目标位置、辅助效果需要队友或特定敌军。不得写综合战力判断。

文案行结构示例（文本仅示范字段顺序，最终内容须对应真实机制）：

```python
("huang_zhong", "黄忠", "定军神射", "定点破阵", "sniper", 110, 330, 30, 1.35,
 "#AC9568", "超远程点射，优先攻击最接近城门的敌人。",
 "射界远；击退目标后能追射一次。", "主要打单体；追射须先击退目标。",
 "远路守点，优先处理逼近城门的敌军。"),
```

- [ ] **Step 3: 将四字段写入生成的英雄字典**

在`make_database()`构造`heroes`的映射中追加四个同名JSON字段；在`HeroDefinition`追加对应的四个`public string`字段。保持schema既有兼容方式，不更改版本号，不修改旧`Description`。

- [ ] **Step 4: 对新字段加入目录结构验证**

在`CatalogValidator.Validate`处理每个正式英雄时，分别检查四个选将文案字段非空；错误包含字段和英雄ID。既有Domain夹具可以继续留空，因此只对`database.Heroes.Count == 25`的正式内容集合实施必填检查，避免破坏轻量单元夹具与旧配置兼容。

- [ ] **Step 5: 运行生成器与内容验证**

运行`python tools/build_game_content.py`更新生成配置，再运行：

```powershell
python tools/test_hero_growth_content.py
python tools/build_game_content.py --verify-only
./UnityGame/Tests/Run-Tests.ps1
```

预期：Python文案覆盖、生成一致、内容manifest及现有领域回归全部通过；武将数仍为25，战斗数值和其它配置不变。

## Task 2：使用真实战斗公式提供选将数值

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/CombatSystem.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/HeroGrowth.cs`
- Modify: `UnityGame/Tests/DomainTests.cs`

- [ ] **Step 1: 为数值预览编写会失败的领域断言**

在Domain测试中基于正式黄忠配置校验各阶射程与冷却，及原始攻击伤害的阶位倍率：一阶基础单击约12；二、三阶基础单击分别是该基值的1.12和1.24倍。首个狙击目标特色伤害为`Damage × SkillDamageScale × DamageMultiplier × 1.3`；一阶应约80.73，二/三阶随倍率升至约90.42/100.11。结果仅是未计护甲、军势、易伤和增益的原始伤害。

测试调用的公开预览接口形状为：

```csharp
BattleSession.GetBasicDamagePreview(HeroDefinition definition, int heroLevel)
BattleSession.GetPrimarySkillDamagePreview(HeroDefinition definition, int heroLevel)
```

当技能的特色命中系数依赖目标血量、连击层数或目标数量时，接口返回首个直接目标的基础段，不将追击、持续区域、多目标或击杀链合计成固定值；对应条件由四段文案说明。

运行`./UnityGame/Tests/Run-Tests.ps1`，确认新增接口未实现时编译或断言失败。

- [ ] **Step 2: 增加只读预览模型或查询方法**

在`BattleSession`实现`GetBasicDamagePreview`和`GetPrimarySkillDamagePreview`两个C#5兼容静态只读方法。基础伤害方法使用`HeroGrowth.Resolve(definition, heroLevel).DamageMultiplier`与`BasicScale(definition)`；技能方法使用相同阶位倍率、`SkillScale(definition)`与运行时共享的该技能首个直接目标系数。实际技能与预览共同读取命名系数，禁止维护重复魔数。费用、冷却和射界由配置及既有`GetMaximumRange`读取；非伤害价值由对应短文给出真实效果范围/条件，UI不生成总评分。

- [ ] **Step 3: 验证预览值和规则来源一致**

运行`./UnityGame/Tests/Run-Tests.ps1`。预期：新增一、二、三阶数值断言和旧Domain测试均通过，实际战斗规则没有变化。

## Task 3：重排选将右侧详情并覆盖交互与布局

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/MenuViews.cs`
- Modify: `UnityGame/Assets/Editor/UiRefinementMenuChecks.cs`

- [ ] **Step 1: 扩展菜单验收检查**

检查页面中现有`选将详情`对象显示特点、优点、局限、适合及数值口径提示；依次查看25人，确保字段完整；逐个切换1/2/3阶，确认射界、原始伤害和等级信息刷新，费用不变；点击加号前后确认名单与当前查看焦点职责独立；从敌将名单中选择一个角色，验证Boss也可查看说明。

运行现有Unity入口`./tools/Build-Game.ps1 -Target Experience`验证前，UI断言应因缺少字段呈现或层级失败。该入口使用独立Experience产物，不能改用历史App/WindowsJade输出。

- [ ] **Step 2: 实现详情层级与滚动内容区**

保留现有五列卡片和独立88×88加入按钮。右侧选将详情由单一长Label改为有固定可见区的纵向内容区：顶部始终显示身份/阶位、特点、关键数值、优点、局限、适合；既有出手节奏和成长说明排在下方并可滚动。行高、字体沿用当前青绿/纸色样式，长句使用换行而不与三阶按钮或底部军势预览重叠。滚动区不拦截卡片和阵容控制按钮。

- [ ] **Step 3: 显示真实动态数值并标注伤害口径**

右侧固定可见区显示费用、射界、普攻原始单次伤害/间隔、特色攻击首个直接目标原始伤害/冷却。数值命名明确为“普攻单击”“特色首段”以免误读为全技能总伤害；在两组数字下方显示“原始伤害估值，不含护甲、军势、易伤与友军增益”。阶位切换后只重算受阶位影响的射界与伤害，费用、配置冷却保持不变。群攻的多目标上限和追击条件由特点/优点/局限文案描述；辅助将显示实际增伤、控制、治疗、补给或触发数值，不用伤害替代其价值。

- [ ] **Step 4: 完成全部阶位、全角色及安全区UI验收**

运行`./tools/Build-Game.ps1 -Target Experience`。预期Unity Editor验证退出0，报告25名详情、三阶数值刷新、选择交互隔离、长文滚动和现有多尺寸/SafeArea布局检查通过。人工试玩时再核对玩家能否在不滚动的首屏找到优点、局限和适用情形。

## Task 4：集成回归与交付证据

**Files:**
- Verify only: `UnityGame/Assets/Resources/Game/database.json`

- [ ] **Step 1: 运行全部相关只读内容与规则验证**

```powershell
python tools/test_hero_growth_content.py
python tools/build_game_content.py --verify-only
./UnityGame/Tests/Run-Tests.ps1
./UnityGame/Tests/Run-FactionTests.ps1
./tools/Build-Game.ps1 -Target Experience
```

预期以上命令退出码均为0；构建输入只包含文案字段、UI代码和所需测试；战斗伤害、费用、技能、军势和波次配置不发生差异。

- [ ] **Step 2: 对生成数据库和差异做最终核验**

确认25名角色各有四类短文；生成器可复现数据库；正式费用、Damage、AttackInterval、BasicAttackInterval、技能预算、成长、Boss排除名单、关卡与波次均保持基线值；`git diff --check`无空白错误。最后列出Unity UI报告、Python结果和领域回归结果。

## 自审与覆盖

- 已覆盖设计稿的选将右侧信息层级、保持卡片及加入热区、25人文案、动态阶位数值、伤害修正口径、非伤害型技能表达、Boss可查看、滚动和SafeArea验证。
- 未引入新依赖、战力评分、战斗规则或经济平衡调整。
- 文案测试针对生成器与运行库双向一致；领域测试验证动态公式；Unity检查验证真实展示及交互，三层证据各自对应其责任。

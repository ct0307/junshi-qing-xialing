# 军师请下令 — 子项目 0.5：音频重塑专项设计规格书

- **日期**：2026-12-14
- **状态**：已确认并实施
- **目标**：彻底替换原程序拼接的西洋乐器合成音效与平淡 BGM，打造对标商业三国割草塔防（《三国志战略版》《王国保卫战》《向僵尸开炮》）的**新国风交响民乐动态配乐 + 真实质感 Foley 12 武器族拟音 + 15 条古风三国短语音 + 12 声部侧链动态混音引擎**，同时将打包音频体积压降 >85% 以适配微信/抖音小游戏。

---

## 1. 混音与声部架构（11 → 12 声部）

| 混音组 | 声道数 | 职责 | 动态行为 |
| --- | --- | --- | --- |
| `Music` | 2 | 双源无缝交叉淡入淡出 | 支持 `music.menu` / `music.prep`（备战静谧） / `music.battle.*`（五关专属） / `music.boss`（唢呐战鼓燃爆） / `music.victory` & `music.defeat` Stinger |
| `Voice`（新增） | 1 | 独占语音池（5 军令喊话 + 10 招牌武将战吼） | 独立声道绝不被刀剑杂音抢占；触发时自动对 BGM 施加 **瞬态侧链压低（0.10s 下潜 -6dB，0.45s 平滑回弹）**；设置页独立「武将语音」开关 |
| `Critical` | 2 | 军令大锣巨响、Boss 预警/二阶段、5/15/30/50 连破升调、城防受击、升级/招募 | 高优先级保护，满载时连破不抢预警与军令 |
| `Battle` | 6 | 全部 **12 大武器音频族 × 3 变体 Round-Robin** + 击杀清脆爆裂 + **赏金铜钱五声上行音阶（`reward.gold`）** | 严格并发预算与冷却限频，同屏 40 敌不炸耳 |
| `UI` | 1 | 温润玉石/竹简按钮点击与拒绝音 | 始终响应，不受战斗暂停影响 |

---

## 2. 10 首新国风交响民乐 BGM 投喂规格（`tools/audio_remaster_raw/bgm/`）

由用户通过 Suno / 商用免版税民乐库提供原曲（支持 `.mp3/.wav/.ogg/.flac`），详见 [SUNO_PROMPTS.md](../../../tools/audio_remaster_raw/bgm/SUNO_PROMPTS.md)；未投喂的曲目自动保留现有回退曲以确保工程随时可编译试玩。自动化脚本统一执行：
- `-16 LUFS` 响度归一、`-1.0 dBTP` 峰值防削峰；
- 静音裁剪与循环曲末尾交叉平滑（Zero-Crossing Crossfade Loop）；
- 导出至 `UnityGame/Assets/Resources/Audio/Music/`，由 `AudioAssetImporter` 配置为 `Streaming + Vorbis (quality=0.65)`。

---

## 3. 15 条三国灵魂短语音清单（多角色神经网络配音 + 战场激励母带）

使用 `edge-tts` 多角色中文声线生成原始语音，经 `tools/build_audio_remaster.py` 统一执行：去首尾静音 → 动态压缩（提升战场穿透力）→ 80Hz 高通滤除闷声 → 轻度中高频激励（2.5–4kHz）→ 短板战场空间混响 → `-11 LUFS` 响度归一。

| Cue ID | 角色 / 场景 | 台词（1～1.5s） | 声线设定 |
| --- | --- | --- | --- |
| `voice.stratagem.rolling_stone` | 军师下令 · 滚石 | “滚石压阵！” | `zh-CN-YunyangNeural` 沉稳果断 |
| `voice.stratagem.arrow_volley` | 军师下令 · 万箭 | “万箭齐发！” | `zh-CN-YunjianNeural` 霸气昂扬 |
| `voice.stratagem.wuchao_fire` | 军师下令 · 火烧乌巢 | “火烧乌巢！” | `zh-CN-YunjianNeural` 刚烈激昂 |
| `voice.stratagem.east_wind` | 军师下令 · 东风火攻 | “借东风，火攻！” | `zh-CN-YunyangNeural` 智谋清朗 |
| `voice.stratagem.eight_trigrams` | 军师下令 · 八阵图 | “布八阵图！” | `zh-CN-YunyangNeural` 沉着悠远 |
| `voice.hero.guan_yu` | 关羽 | “青龙偃月，斩！” | `zh-CN-YunjianNeural` 低沉威严 |
| `voice.hero.zhang_fei` | 张飞 | “燕人张翼德在此！” | `zh-CN-YunjianNeural` 粗犷暴喝 |
| `voice.hero.zhuge_liang` | 诸葛亮 | “八阵已成，破敌！” | `zh-CN-YunyangNeural` 儒雅从容 |
| `voice.hero.lv_bu` | 吕布 | “谁敢与我一战！” | `zh-CN-YunjianNeural` 狂傲高亢 |
| `voice.hero.zhou_yu` | 周瑜 | “谈笑间，灰飞烟灭！” | `zh-CN-YunxiNeural` 英气潇洒 |
| `voice.hero.cao_cao` | 曹操 | “宁教我负天下人！” | `zh-CN-YunyangNeural` 枭雄威压 |
| `voice.hero.liu_bei` | 刘备 | “仁德聚义，守我河山！” | `zh-CN-YunyangNeural` 仁厚庄重 |
| `voice.hero.sun_quan` | 孙权 | “江东子弟，听令！” | `zh-CN-YunxiNeural` 君主锐气 |
| `voice.hero.gao_shun` | 高顺 | “陷阵之志，有死无生！” | `zh-CN-YunjianNeural` 铁血冷峻 |
| `voice.hero.jia_xu` | 贾诩 | “乱武毒计，寸草不生！” | `zh-CN-YunxiaNeural` / 低沉语速 阴鸷诡谲 |

---

## 4. 商业级 Foley 拟音重塑（全部 12 武器族 + 赏金铜钱 + 击杀 + 连破）

彻底摒弃旧版“西洋乐器单音硬拼”，在 `tools/build_audio_remaster.py` 中建立**物理层叠 Foley 合成 + 外部采样覆写机制**（支持随时将 CC0 真实拟音放入 `tools/audio_remaster_raw/sfx/<filename>.wav` 覆盖）：
1. **12 武器族 × 3 变体**：
   - `attack.melee`（刀枪破风呼啸 + 锐利冷兵金属瞬态）
   - `attack.bow`（绷紧弓弦弹响 + 尖锐箭羽破空）
   - `attack.fire`（爆燃低频点火 + 高频噼啪火浪）
   - `attack.control`（厚重战鼓震荡 + 气浪扩散）
   - `attack.tactic`（清越古筝/玉符滑音 + 能量释放）
   - `attack.support`（温润玉磬共鸣 + 舒展气声）
   - `attack.heavy_axe`（徐晃/颜良/魏延：低频劈空重响 + 碎甲铁裂）
   - `attack.twin_blade`（典韦/甘宁/周泰/孙策/夏侯惇：高速双连金属脆斩）
   - `attack.heavy_crossbow`（鞠义/张郃/公孙瓒：强弩机括崩响 + 高速穿甲尖啸）
   - `attack.poison`（贾诩：带通酸性腐蚀嘶鸣 + 幽暗低频气泡）
   - `attack.phalanx`（高顺/于禁：重盾砸地闷震 + 玄铁锁阵共鸣）
   - `attack.command`（刘备/孙权/法正/陆抗/陈宫：清越金石五声号令 + 兵符脆响）
2. **解压多巴胺回馈层**：
   - `combat.hit`（干脆锐利命中瞬态，短尾 <0.12s 不糊声）
   - `enemy.defeat`（清脆击倒爆裂，区别于普通命中）
   - `reward.gold`（4 档清脆古铜钱五声上行音阶，连续击杀时自动按连破抬升听觉愉悦感）
   - `burst.5 / 15 / 30 / 50`（中国战鼓 + 逐级升调大锣/编钟高潮）
   - `stratagem.cast`（厚重朱印砸下 + 震撼大锣 + 气浪爆裂）
3. **11 位招牌武将专属技能主声**（原有 5 位 + 新增 6 位：`gao_shun`, `jia_xu`, `dian_wei`, `sun_ce`, `ju_yi`, `liu_bei` / `sun_quan`），各配 2 个变体确保相邻施放不重复。

---

## 5. 包体与验收标准
1. `AudioAssetImporter.cs` 将短音效编码从无压缩 `PCM` 升级为 `Vorbis (quality=0.65)`（仍保持 `DecompressOnLoad` + `forceToMono`），构建音频体量压降至原 137MB 的 15% 以内。
2. `UiAudioChecks.cs` 全面升级验证：12 声部路由（含 `Voice` 组）、`VoiceEnabled` 偏好迁移、12 武器族与 15 条语音资源加载、侧链 Ducking 门控、赏金铜钱音阶与连破防抢占全部自动化通过。
3. 独立构建产物输出至 `UnityGame/Builds/AudioRemaster-20261214/`，绝不覆盖 `Relief-20261202` 与 `Expansion-20261214`。

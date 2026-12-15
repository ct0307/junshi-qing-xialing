# 新国风交响民乐 BGM 生成清单（Suno / Udio 商用提示词）

## 投喂方式（零手工剪辑）
1. 在 Suno（推荐开启 **Instrumental 纯音乐**，生成 1.5～2.5 分钟完整段落；胜负短句 10～15 秒即可）按下方 10 条风格提示词生成最燃、最耐听的版本。
2. 下载后按指定文件名（支持 `.mp3` / `.wav` / `.ogg` / `.flac` 任意格式）放入本目录 `tools/audio_remaster_raw/bgm/`。
3. 放好任意几首（哪怕先放 2 首试听）后运行：
   ```powershell
   python tools/build_audio_remaster.py
   ```
   脚本会自动完成：**无损解码 → 裁剪首尾静音 → 自动零交叉无缝循环淡接（Loop Crossfade）→ `-16 LUFS` 广播级响度归一 → 写入 `UnityGame/Assets/Resources/Audio/Music/`**。

---

### 1. 主菜单 → 保存为 `music_menu.mp3`（或 `.wav`）
- **定位**：苍茫宏阔、三国绘卷开篇气势，百听不厌（循环，约 90–120s）
- **Suno Style Prompt**：
```text
Epic Chinese traditional orchestral hybrid soundtrack, Three Kingdoms grand strategy main menu theme, majestic guzheng arpeggios, soulful dizi bamboo flute melody, deep resonant Chinese war drums (dagu) slow pulse, sweeping warm cinematic strings, noble heroic atmosphere, clean mix, loopable, instrumental only, no vocals
```

### 2. 战前备战静谧轨 → 保存为 `music_prep.mp3`
- **定位**：运筹帷幄、留白沉静，和开战后的激昂形成强烈反差（循环，约 60–90s）
- **Suno Style Prompt**：
```text
Calm atmospheric Chinese traditional strategy planning music, ancient guqin plucks, subtle melancholic xun flute, sparse zhongruan bass pulse, quiet wooden percussion ticks, tactical tension and peaceful ancient map ambiance, minimal sparse arrangement, clean studio mix, loopable, instrumental only, no vocals
```

### 3. 黄巾演武（首战人海） → 保存为 `music_battle_huangjin.mp3`
- **定位**：明快有力、解压割草节奏感强（BPM 128，循环，约 90–120s）
- **Suno Style Prompt**：
```text
Energetic Chinese folk hybrid battle music, upbeat tower defense action theme, 128 BPM, crisp Chinese tanggu drums and bangu percussion, fast rhythmic pipa strumming riffs, bright bangdi flute lead, heroic uplifting momentum, satisfying rhythmic drive, modern game soundtrack mix, loopable, instrumental only, no vocals
```

### 4. 虎牢合战（两路铁骑） → 保存为 `music_battle_hulao.mp3`
- **定位**：万马奔腾、铁骑冲锋、紧迫激昂（BPM 138，循环，约 90–120s）
- **Suno Style Prompt**：
```text
Intense Chinese cavalry charge battle soundtrack, 138 BPM, galloping Chinese war drums and sharp wooden clappers, aggressive tremolo pipa and sharp erhu battle theme, heroic brass stabs and driving orchestral ostinato, high adrenaline siege warfare, modern mobile game audio mix, loopable, instrumental only, no vocals
```

### 5. 官渡沙盘（坚阵拉锯） → 保存为 `music_battle_guandu.mp3`
- **定位**：厚重沉稳、大军压境与破阵智斗张力（BPM 118，循环，约 90–120s）
- **Suno Style Prompt**：
```text
Heavy tactical Chinese orchestral war music, 118 BPM, massive thunderous Chinese taiko and dagu war drums, low brass and cello march, tense plucked guzheng and pipa counter-melody, disciplined fortress siege atmosphere, dark heroic gravitas, clean cinematic mix, loopable, instrumental only, no vocals
```

### 6. 赤壁两岸（水战连营火攻） → 保存为 `music_battle_chibi.mp3`
- **定位**：大江东去、烈火连营、激越豪迈（BPM 132，循环，约 90–120s）
- **Suno Style Prompt**：
```text
Blazing epic Chinese river warfare soundtrack, Battle of Red Cliffs theme, 132 BPM, fiery rapid pipa strumming, soaring erhu and high dizi melodies, sweeping orchestral waves, roaring war drums and bronze gong accents, passionate fiery heroic climax, modern game soundtrack, loopable, instrumental only, no vocals
```

### 7. 群雄终局（三路合围决战） → 保存为 `music_battle_finale.mp3`
- **定位**：史诗决战、全编交响民乐拉满（BPM 140，循环，约 90–120s）
- **Suno Style Prompt**：
```text
Grand finale Chinese orchestral hybrid war anthem, 140 BPM, full symphony orchestra blended with virtuosic pipa, guzheng, soaring erhu, heroic horns and relentless Chinese war drums, climactic Three Kingdoms final battle energy, massive epic scale, polished game mix, loopable, instrumental only, no vocals
```

### 8. Boss 敌将燃爆段 → 保存为 `music_boss.mp3`
- **定位**：吕布/曹操/司马懿登场瞬间切换，**唢呐高音穿云 + 急风骤雨中国战鼓 + 京剧锣鼓点**（BPM 146，循环，约 60–90s）
- **Suno Style Prompt**：
```text
Adrenaline-pumping Chinese boss battle theme, 146 BPM, piercing heroic suona horn lead melody, furious Peking opera gongs cymbals and rapid Chinese war drum barrage, aggressive fast pipa shredding, heavy epic orchestral brass hits, unstoppable warrior showdown, punchy loud game mix, loopable, instrumental only, no vocals
```

### 9. 守关大捷短句 → 保存为 `music_victory.mp3`
- **定位**：高亢痛快、瞬间引爆胜利成就感（**不循环**，8–14 秒收尾）
- **Suno Style Prompt**：
```text
Triumphant short Chinese orchestral victory fanfare stinger, 10 seconds, glorious brass and bright suona celebration melody, festive Chinese big drum rolls and crisp bronze gong crash, bright major pentatonic resolution, heroic win screen jingle, clean ending, instrumental only, no vocals
```

### 10. 城池失守短句 → 保存为 `music_defeat.mp3`
- **定位**：苍凉悲壮、迅速收束不拖沓（**不循环**，8–12 秒收尾）
- **Suno Style Prompt**：
```text
Solemn melancholic short Chinese defeat stinger, 10 seconds, lone sorrowful xun flute and deep fading guqin notes, muted low gong tail, subdued minor pentatonic cadence, dignified Three Kingdoms defeat screen jingle, clean fade out, instrumental only, no vocals
```

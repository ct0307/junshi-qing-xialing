#!/usr/bin/env python3
"""《军师请下令》归津志首卷运行时内容检查。

只读校验 UnityGame/Assets/Resources/Game/Story/guijin-v1.json 与
UnityGame/Assets/Resources/Game/database-meta.json。标准库实现，不依赖 Unity。
--self-test 在内存副本上逐项造错，验证负例会被拒绝，不改写正式 JSON。
"""

import argparse
import copy
import json
import sys
import unicodedata
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CONTENT_PATH = ROOT / "UnityGame" / "Assets" / "Resources" / "Game" / "Story" / "guijin-v1.json"
DATABASE_PATH = ROOT / "UnityGame" / "Assets" / "Resources" / "Game" / "database-meta.json"

SCHEMA_VERSION = 1
FIXED_ORDER = ["huangjin", "hulao", "guandu", "chibi", "finale"]

# 判定表：固定顺序、说话人、物件、名字与引语敌将。
CHAPTER_EXPECTATIONS = [
    {"LevelId": "huangjin", "Speaker": "阿禾", "ObjectId": "bowl", "ObjectName": "陶碗", "BossId": "zhang_jiao"},
    {"LevelId": "hulao", "Speaker": "石七", "ObjectId": "token", "ObjectName": "车牌", "BossId": "lv_bu"},
    {"LevelId": "guandu", "Speaker": "田穗", "ObjectId": "measure", "ObjectName": "量斗", "BossId": "yuan_shao"},
    {"LevelId": "chibi", "Speaker": "闻舟", "ObjectId": "nail", "ObjectName": "船钉", "BossId": "cao_cao"},
    {"LevelId": "finale", "Speaker": "裴简", "ObjectId": "map", "ObjectName": "军图", "BossId": "sima_yi"},
]
EXPECTED_BY_LEVEL = {item["LevelId"]: item for item in CHAPTER_EXPECTATIONS}

ROOT_TEXT_FIELDS = ["Prologue", "Interim", "Ending", "Extra"]
SECTION_FIELDS = ["Title", "Body"]
HUB_FIELDS = ["NewGame", "Partial", "Waiting", "Complete"]
CHAPTER_FIELDS = [
    "LevelId", "Speaker", "ObjectId", "ObjectName", "Title", "Prep",
    "Before", "Win", "After", "Perfect", "Loss", "BossId", "BossLine",
]
# 仅正文类字段允许换行；Prep、Win、Loss、Perfect 等单行展示字段禁止换行。
MULTILINE_CHAPTER_FIELDS = {"Before", "After"}
TOKEN_OBJECT_IDS = {"bowl", "token", "measure", "nail"}
MAP_OBJECT_ID = "map"
MAX_PREP_LENGTH = 28


def content_label(path=CONTENT_PATH):
    try:
        return path.relative_to(ROOT).as_posix()
    except ValueError:
        return str(path)


def load_json(path, label, errors):
    try:
        raw = path.read_text(encoding="utf-8")
    except OSError as exc:
        errors.append(f"{label}: 无法读取文件：{exc}")
        return None
    try:
        return json.loads(raw)
    except (ValueError, UnicodeError) as exc:
        errors.append(f"{label}: JSON 解析失败：{exc}")
        return None


def load_database(path=DATABASE_PATH):
    """读取 database-meta.json，返回 (关卡表, 错误列表)。关卡表为 LevelId -> BossHeroIds。"""
    errors = []
    label = path.relative_to(ROOT).as_posix() if path.is_relative_to(ROOT) else str(path)
    data = load_json(path, label, errors)
    if data is None:
        return None, errors
    levels = {}
    raw_levels = data.get("Levels") if isinstance(data, dict) else None
    if not isinstance(raw_levels, list):
        errors.append(f"{label}: Levels: 必须为数组")
        return None, errors
    for index, level in enumerate(raw_levels):
        if not isinstance(level, dict):
            errors.append(f"{label}: Levels[{index}]: 必须为对象")
            continue
        level_id = level.get("Id")
        boss_ids = level.get("BossHeroIds")
        if not isinstance(level_id, str) or not level_id:
            errors.append(f"{label}: Levels[{index}].Id: 必须为非空字符串")
            continue
        if not isinstance(boss_ids, list) or not all(isinstance(x, str) for x in boss_ids):
            errors.append(f"{label}: Levels[{level_id}].BossHeroIds: 必须为字符串数组")
            continue
        levels[level_id] = set(boss_ids)
    for level_id in FIXED_ORDER:
        if level_id not in levels:
            errors.append(f"{label}: Levels: 缺少固定关卡 {level_id}")
    return levels, errors


def check_text(value, location, errors, multiline=False):
    if not isinstance(value, str):
        errors.append(f"{location}: 必须为字符串")
        return
    if not value.strip():
        errors.append(f"{location}: 不能为空文本")
        return
    for char in value:
        if char == "\n":
            if not multiline:
                errors.append(f"{location}: 不允许换行")
                return
            continue
        if char in "\r\t\u0085\u2028\u2029" or unicodedata.category(char).startswith("C"):
            errors.append(f"{location}: 包含控制字符 U+{ord(char):04X}")
            return


def validate(data, levels, source_label=None):
    """校验已解析的内容对象，返回错误文本列表。"""
    label = source_label or content_label()
    errors = []

    def fail(location, message):
        errors.append(f"{label}: {location}: {message}")

    if not isinstance(data, dict):
        fail("根节点", "必须为 JSON 对象")
        return errors

    if "SchemaVersion" not in data:
        fail("SchemaVersion", "缺少字段")
    elif isinstance(data["SchemaVersion"], bool) or not isinstance(data["SchemaVersion"], int):
        fail("SchemaVersion", "必须为整数")
    elif data["SchemaVersion"] != SCHEMA_VERSION:
        fail("SchemaVersion", f"仅支持版本 {SCHEMA_VERSION}（实际 {data['SchemaVersion']}）")

    for name in ("Enabled", "PreviewOnly"):
        if name not in data:
            fail(name, "缺少字段")
        elif not isinstance(data[name], bool):
            fail(name, "必须为布尔值")

    for section in ROOT_TEXT_FIELDS:
        if section not in data:
            fail(section, "缺少字段")
            continue
        obj = data[section]
        if not isinstance(obj, dict):
            fail(section, "必须为对象")
            continue
        for field in SECTION_FIELDS:
            if field not in obj:
                fail(f"{section}.{field}", "缺少字段")
                continue
            check_text(obj[field], f"{label}: {section}.{field}", errors, multiline=(field == "Body"))

    if "Hub" not in data:
        fail("Hub", "缺少字段")
    elif not isinstance(data["Hub"], dict):
        fail("Hub", "必须为对象")
    else:
        hub = data["Hub"]
        for field in HUB_FIELDS:
            if field not in hub:
                fail(f"Hub.{field}", "缺少字段")
                continue
            check_text(hub[field], f"{label}: Hub.{field}", errors, multiline=False)

    chapters = data.get("Chapters")
    if "Chapters" not in data:
        fail("Chapters", "缺少字段")
        return errors
    if not isinstance(chapters, list):
        fail("Chapters", "必须为数组")
        return errors

    seen_counts = {}
    encountered_order = []
    objects = []
    quotes = 0

    for index, chapter in enumerate(chapters):
        if not isinstance(chapter, dict):
            fail(f"Chapters[{index}]", "必须为对象")
            continue
        raw_level = chapter.get("LevelId")
        level_key = raw_level if isinstance(raw_level, str) and raw_level else f"[{index}]"
        prefix = f"Chapters[{level_key}]"

        if "LevelId" not in chapter:
            fail(f"{prefix}.LevelId", "缺少字段")
            continue
        if not isinstance(raw_level, str) or not raw_level.strip():
            fail(f"{prefix}.LevelId", "必须为非空字符串")
            continue
        if raw_level not in EXPECTED_BY_LEVEL:
            fail(f"{prefix}.LevelId", f"未知关卡 ID：{raw_level}")
            continue
        seen_counts[raw_level] = seen_counts.get(raw_level, 0) + 1

        expected = EXPECTED_BY_LEVEL[raw_level]
        for field, expected_value in (
            ("Speaker", expected["Speaker"]),
            ("ObjectId", expected["ObjectId"]),
            ("ObjectName", expected["ObjectName"]),
            ("BossId", expected["BossId"]),
        ):
            if field not in chapter:
                fail(f"{prefix}.{field}", "缺少字段")
                continue
            if chapter[field] != expected_value:
                fail(f"{prefix}.{field}", f"应为 {expected_value}（实际 {chapter[field]!r}）")

        for field in CHAPTER_FIELDS:
            if field in ("LevelId", "Speaker", "ObjectId", "ObjectName", "BossId"):
                continue
            if field not in chapter:
                fail(f"{prefix}.{field}", "缺少字段")
                continue
            check_text(
                chapter[field],
                f"{label}: {prefix}.{field}",
                errors,
                multiline=(field in MULTILINE_CHAPTER_FIELDS),
            )

        speaker = chapter.get("Speaker")
        prep = chapter.get("Prep")
        if isinstance(speaker, str) and isinstance(prep, str) and prep.strip():
            if len(prep) > MAX_PREP_LENGTH:
                fail(f"{prefix}.Prep", f"单行委派不能超过 {MAX_PREP_LENGTH} 字（实际 {len(prep)}）")
            if len(speaker) + 1 + len(prep) > MAX_PREP_LENGTH:
                fail(f"{prefix}.Prep", f"含署名与一格不能超过 {MAX_PREP_LENGTH} 字（实际 {len(speaker) + 1 + len(prep)}）")

        boss_id = chapter.get("BossId")
        if isinstance(boss_id, str) and isinstance(levels, dict):
            level_bosses = levels.get(raw_level)
            if level_bosses is not None and boss_id not in level_bosses:
                fail(f"{prefix}.BossId", f"敌将 {boss_id} 不属于关卡 {raw_level} 的 BossHeroIds")
        elif isinstance(boss_id, str) and raw_level in EXPECTED_BY_LEVEL:
            fail(f"{prefix}.BossId", f"关卡 {raw_level} 不存在于 database-meta.json")

        object_id = chapter.get("ObjectId")
        if isinstance(object_id, str) and object_id:
            objects.append(object_id)
        boss_line = chapter.get("BossLine")
        if isinstance(boss_line, str) and boss_line.strip():
            quotes += 1
        encountered_order.append(raw_level)

    for level_id in FIXED_ORDER:
        count = seen_counts.get(level_id, 0)
        if count == 0:
            fail(f"Chapters[{level_id}]", f"缺少章节 {level_id}")
        elif count > 1:
            fail(f"Chapters[{level_id}]", f"重复章节 {level_id}（共 {count} 条）")

    if len(encountered_order) == len(FIXED_ORDER) and sorted(encountered_order) == sorted(FIXED_ORDER):
        if encountered_order != FIXED_ORDER:
            fail(
                "Chapters",
                "顺序应为 " + "、".join(FIXED_ORDER) + "（实际 " + "、".join(encountered_order) + "）",
            )

    if not errors:
        unique_objects = set(objects)
        token_objects = [x for x in unique_objects if x in TOKEN_OBJECT_IDS]
        map_objects = [x for x in unique_objects if x == MAP_OBJECT_ID]
        if len(chapters) != 5:
            fail("Chapters", f"应为 5 章（实际 {len(chapters)}）")
        if len(token_objects) != 4:
            fail("Chapters", f"应有 4 件信物（实际 {len(token_objects)}）")
        if len(map_objects) != 1:
            fail("Chapters", f"应有 1 张军图（实际 {len(map_objects)}）")
        if quotes != 5:
            fail("Chapters", f"应有 5 处引语（实际 {quotes}）")

    return errors


def summarize(data):
    chapters = data["Chapters"]
    objects = {c.get("ObjectId") for c in chapters if isinstance(c, dict)}
    token_count = len([x for x in objects if x in TOKEN_OBJECT_IDS])
    map_count = len([x for x in objects if x == MAP_OBJECT_ID])
    quotes = len([c for c in chapters if isinstance(c, dict) and isinstance(c.get("BossLine"), str) and c["BossLine"].strip()])
    return len(chapters), token_count, map_count, quotes


def build_self_test_cases():
    """返回 (名称, 修改函数, 期望错误包含的片段)。修改只作用于内存副本。"""
    def chapter(data, level_id):
        for item in data["Chapters"]:
            if isinstance(item, dict) and item.get("LevelId") == level_id:
                return item
        raise KeyError(level_id)

    cases = []

    def add(name, mutate, expected):
        cases.append((name, mutate, expected))

    add("缺少 SchemaVersion", lambda d: d.pop("SchemaVersion"), "SchemaVersion")
    add("SchemaVersion 非整数", lambda d: d.__setitem__("SchemaVersion", "1"), "SchemaVersion")
    add("SchemaVersion 不支持", lambda d: d.__setitem__("SchemaVersion", 2), "SchemaVersion")
    add("Enabled 非布尔", lambda d: d.__setitem__("Enabled", "true"), "Enabled")
    add("PreviewOnly 非布尔", lambda d: d.__setitem__("PreviewOnly", 1), "PreviewOnly")
    add("缺少 Prologue", lambda d: d.pop("Prologue"), "Prologue")
    add("Prologue 标题为空", lambda d: d["Prologue"].__setitem__("Title", "  "), "Prologue.Title")
    add("Prologue 缺少正文", lambda d: d["Prologue"].pop("Body"), "Prologue.Body")
    add("Prologue 正文含控制字符", lambda d: d["Prologue"].__setitem__("Body", "正文\u0007"), "控制字符")
    add("Hub 缺少字段", lambda d: d["Hub"].pop("Waiting"), "Hub.Waiting")
    add("Hub 文本为空", lambda d: d["Hub"].__setitem__("Complete", ""), "Hub.Complete")
    add("Chapters 非数组", lambda d: d.__setitem__("Chapters", {}), "Chapters")
    add("缺少 Chapters", lambda d: d.pop("Chapters"), "Chapters")
    add("章节非对象", lambda d: d["Chapters"].__setitem__(0, "huangjin"), "Chapters[0]")
    add("缺少章节", lambda d: d["Chapters"].pop(2), "缺少章节 guandu")
    add("重复章节", lambda d: d["Chapters"].append(copy.deepcopy(d["Chapters"][0])), "重复章节 huangjin")
    add("未知关卡", lambda d: chapter(d, "huangjin").__setitem__("LevelId", "unknown"), "未知关卡")
    add("Speaking 错配", lambda d: chapter(d, "huangjin").__setitem__("Speaker", "石七"), "Speaker")
    add("ObjectId 错配", lambda d: chapter(d, "huangjin").__setitem__("ObjectId", "token"), "ObjectId")
    add("ObjectName 错配", lambda d: chapter(d, "huangjin").__setitem__("ObjectName", "车牌"), "ObjectName")
    add("BossId 错配", lambda d: chapter(d, "chibi").__setitem__("BossId", "lv_bu"), "BossId")
    add("BossId 非本关 Boss", lambda d: chapter(d, "hulao").__setitem__("BossId", "cao_cao"), "BossHeroIds")
    add("章节缺字段", lambda d: chapter(d, "hulao").pop("Before"), "Chapters[hulao].Before")
    add("章节空文本", lambda d: chapter(d, "guandu").__setitem__("After", ""), "Chapters[guandu].After")
    add("Prep 含换行", lambda d: chapter(d, "huangjin").__setitem__("Prep", "第一行\n第二行"), "Chapters[huangjin].Prep")
    add("Win 含换行", lambda d: chapter(d, "huangjin").__setitem__("Win", "第一行\n第二行"), "Chapters[huangjin].Win")
    add("Loss 含换行", lambda d: chapter(d, "chibi").__setitem__("Loss", "第一行\n第二行"), "Chapters[chibi].Loss")
    add("Perfect 含换行", lambda d: chapter(d, "finale").__setitem__("Perfect", "第一行\n第二行"), "Chapters[finale].Perfect")
    add("Prep 过长", lambda d: chapter(d, "huangjin").__setitem__("Prep", "字" * 29), "Chapters[huangjin].Prep")
    add("Prep 含署名和一格过长", lambda d: chapter(d, "huangjin").__setitem__("Prep", "字" * 26), "Chapters[huangjin].Prep")
    add("正文含控制字符", lambda d: chapter(d, "huangjin").__setitem__("Before", "正文\u0000"), "控制字符")
    add("标题含控制字符", lambda d: chapter(d, "huangjin").__setitem__("Title", "题\u2028名"), "控制字符")
    add("BossLine 含换行", lambda d: chapter(d, "finale").__setitem__("BossLine", "上\n下"), "Chapters[finale].BossLine")
    add(
        "章节顺序错误",
        lambda d: d.__setitem__("Chapters", [copy.deepcopy(d["Chapters"][i]) for i in (1, 0, 2, 3, 4)]),
        "顺序应为",
    )
    return cases


def run_self_test(data, levels, label):
    before_bytes = CONTENT_PATH.read_bytes() if CONTENT_PATH.exists() else None
    formal_errors = validate(data, levels, label)
    if formal_errors:
        print("self-test 失败：正式内容未通过校验")
        for error in formal_errors:
            print("  " + error)
        return 1
    cases = build_self_test_cases()
    failures = []
    root_errors = validate([], levels, label)
    if not root_errors or "根节点" not in root_errors[0]:
        failures.append("根节点非对象: 本应被拒绝，实际通过")
    for name, mutate, expected in cases:
        candidate = copy.deepcopy(data)
        try:
            mutate(candidate)
        except Exception as exc:  # 自测自身修改函数出错也按失败处理
            failures.append(f"{name}: 造错失败：{exc}")
            continue
        errors = validate(candidate, levels, label)
        if not errors:
            failures.append(f"{name}: 本应被拒绝，实际通过")
        elif not any(expected in error for error in errors):
            failures.append(f"{name}: 拒绝原因未包含 {expected!r}，实际：{errors[0]}")
    after_bytes = CONTENT_PATH.read_bytes() if CONTENT_PATH.exists() else None
    if before_bytes != after_bytes:
        failures.append("self-test 不应改写正式 JSON 文件")
    if failures:
        print(f"self-test 失败：{len(failures)} 项")
        for item in failures:
            print("  " + item)
        return 1
    print(f"self-test OK：正式内容通过，{len(cases)} 个负例均被拒绝，正式 JSON 未改写")
    return 0


COLLECTION_PILOT = ("liu_bei", "guan_yu", "cao_cao", "xun_yu", "lu_su", "sun_shangxiang", "lv_bu", "zhang_jiao")
HERO_BATCHES = {"G18a": "shu", "G18b": "wei", "G18c": "wu", "G18d": "qun"}
CARD_BATCHES = {"G18e1": (0, 8), "G18e2": (8, 16), "G18e3": (16, 23)}


def validate_batches(data, database, label):
    batches = data.get("Batches", [])
    if not isinstance(batches, list):
        return [label + ": Batches 必须为数组"]
    errors = []
    order = list(HERO_BATCHES) + list(CARD_BATCHES)
    last = -1
    if not batches:
        return []
    if not all(key in data for key in ("PilotCardIds", "Epigraphs", "Pairs", "NightNotes")):
        return [label + " 缺少首批收藏数据"]
    for key in ("TacticCards", "Heroes"):
        table = database.get(key)
        if (not isinstance(table, list)
                or not all(isinstance(row, dict) and isinstance(row.get("Id"), str) for row in table)
                or len({row["Id"] for row in table}) != len(table)):
            return [label + " 数据库 ID 缺失或重复 " + key]
    cards = [card["Id"] for card in database["TacticCards"] if card["Id"] not in data["PilotCardIds"]]
    for index, batch in enumerate(batches):
        where = f"{label} Batches[{index}]"
        if not isinstance(batch, dict) or batch.get("Task") not in order:
            errors.append(where + " 未知批次")
            continue
        task = batch["Task"]
        if order.index(task) <= last:
            errors.append(where + " 批次重复或顺序错误")
        last = order.index(task)
        if type(batch.get("Enabled")) is not bool:
            errors.append(where + " Enabled 必须为布尔值")
        # 关闭的批次仍检查原稿，防止下次启用时才发现错配。
        if task in CARD_BATCHES:
            start, end = CARD_BATCHES[task]
            rows = batch.get("Epigraphs")
            if (set(batch) != {"Task", "Enabled", "Epigraphs"} or not isinstance(rows, list)
                    or len(rows) != end - start or not all(isinstance(r, dict) for r in rows)
                    or [r.get("CardId") for r in rows] != cards[start:end]):
                errors.append(where + " 军策数量、ID 或顺序错误")
                continue
            for row in rows:
                line = row.get("Line")
                check_text(line, where + "." + row["CardId"], errors)
                if isinstance(line, str) and len(line) > 28:
                    errors.append(where + " 题记超过 28 字")
            continue
        expected = {h["Id"] for h in database["Heroes"] if h.get("Faction") == HERO_BATCHES[task]
                    and h["Id"] not in COLLECTION_PILOT}
        rows, notes = batch.get("Anecdotes"), batch.get("NightNotes")
        if (set(batch) != {"Task", "Enabled", "Anecdotes", "NightNotes"}
                or not all(isinstance(group, list) and len(group) == 9 and
                           all(isinstance(r, dict) and isinstance(r.get("HeroId"), str) for r in group)
                           for group in (rows, notes))):
            errors.append(where + " 每批必须有九组逸闻与夜话")
            continue
        ids = [r["HeroId"] for r in rows]
        if len(set(ids)) != 9 or set(ids) != expected or ids != [n["HeroId"] for n in notes]:
            errors.append(where + " 阵营、唯一性或夜话对应错误")
        for row, note in zip(rows, notes):
            prefix = where + "." + row["HeroId"]
            for key in ("Title", "Source", "Body"):
                check_text(row.get(key), prefix + "." + key, errors, multiline=key == "Body")
            for key in ("Motive", "Line"):
                check_text(note.get(key), prefix + "." + key, errors)
            source = row.get("Source")
            tag = "演义｜《三国演义》" if row["HeroId"] == "diao_chan" else "史料｜《"
            if not isinstance(source, str) or not source.startswith(tag) or "》" not in source:
                errors.append(prefix + " 来源分类或书名错误")
    return errors


def check_batch_examples(data, database, label):
    batches = data.get("Batches", [])
    count = 0
    for index, batch in enumerate(batches):
        trial = copy.deepcopy(data)
        current = trial["Batches"][index]
        current["Enabled"] = not batch["Enabled"]
        if validate_collections(trial, database, label):
            return [batch["Task"] + " 独立开关未通过"]
        key = "Epigraphs" if "Epigraphs" in batch else "NightNotes"
        ident = "CardId" if key == "Epigraphs" else "HeroId"
        current[key][0][ident] = current[key][1][ident]
        if not validate_collections(trial, database, label):
            return [batch["Task"] + " 未能拒绝重复 ID"]
        count += 1
    if count:
        print(f"收藏自测 OK（{count} 批开关、{count} 个重复 ID 负例）")
    return []


def validate_collections(data, database, label):
    errors = []
    if not isinstance(data, dict) or type(data.get("SchemaVersion")) is not int or data["SchemaVersion"] != 1:
        return [label + ": SchemaVersion 必须为整数 1"]
    if data.get("PilotHeroIds") != list(COLLECTION_PILOT):
        errors.append(label + ": 八位试点 ID 和顺序必须与交接计划一致")
    raw_heroes = database.get("Heroes", []) if isinstance(database, dict) else []
    hero_ids = {item.get("Id") for item in raw_heroes if isinstance(item, dict) and isinstance(item.get("Id"), str)}
    rows = data.get("Anecdotes")
    if not isinstance(rows, list):
        return errors + [label + ": Anecdotes 必须为数组"]
    if len(rows) != len(COLLECTION_PILOT):
        errors.append(label + ": 首批只发布八则逸闻")
    seen = set()
    for i, row in enumerate(rows):
        where = f"{label} Anecdotes[{i}]"
        if not isinstance(row, dict):
            errors.append(where + " 必须为对象")
            continue
        ident = row.get("HeroId")
        if not isinstance(ident, str) or ident not in hero_ids or ident not in COLLECTION_PILOT:
            errors.append(where + " HeroId 必须是正式数据库中的试点人物")
        elif ident in seen:
            errors.append(where + " HeroId 重复：" + ident)
        else:
            seen.add(ident)
        check_text(row.get("Title"), where + ".Title", errors)
        check_text(row.get("Source"), where + ".Source", errors)
        check_text(row.get("Body"), where + ".Body", errors, multiline=True)
        source = row.get("Source")
        if not isinstance(source, str) or not source.startswith(("史料｜", "演义｜")) or "《" not in source:
            errors.append(where + " 须标明史料/演义和具体出处")
    if seen != set(COLLECTION_PILOT):
        errors.append(label + ": 逸闻缺少试点人物")
    if "NightNotes" in data or "Pairs" in data:
        notes = data.get("NightNotes")
        pairs = data.get("Pairs")
        if not isinstance(notes, list) or len(notes) != len(COLLECTION_PILOT):
            errors.append(label + ": 八位试点各需一则夜话")
        else:
            note_ids = [n.get("HeroId") for n in notes if isinstance(n, dict)]
            if len(note_ids) != len(COLLECTION_PILOT) or sorted(map(str, note_ids)) != sorted(COLLECTION_PILOT):
                errors.append(label + ": 夜话 ID 缺失、重复或超出名单")
            for i, n in enumerate(notes):
                if not isinstance(n, dict):
                    continue
                for k in ("Motive", "Line"):
                    check_text(n.get(k), f"{label}.NightNotes[{i}].{k}", errors)
        expected = {"huangjin": ("liu_bei", "guan_yu"), "guandu": ("cao_cao", "xun_yu"),
                    "chibi": ("lu_su", "sun_shangxiang"), "hulao": ("lv_bu", "zhang_jiao")}
        if not isinstance(pairs, list) or len(pairs) != len(expected):
            errors.append(label + ": 双人故事必须四组")
        else:
            visited = set()
            for i, pair in enumerate(pairs):
                where = f"{label}.Pairs[{i}]"
                if not isinstance(pair, dict):
                    errors.append(where + " 必须为对象")
                    continue
                level = pair.get("LevelId")
                if not isinstance(level, str) or level in visited or expected.get(level) != (pair.get("FirstHeroId"), pair.get("SecondHeroId")):
                    errors.append(where + " 人物、关卡或重复项不符")
                if isinstance(level, str):
                    visited.add(level)
                for k in ("Title", "Before", "After"):
                    check_text(pair.get(k), where + "." + k, errors, multiline=k != "Title")
    if "Epigraphs" in data or "PilotCardIds" in data:
        pilot_cards = ["tactic_rapid_edict", "tactic_sworn_distance", "tactic_wind_fire",
                       "tactic_slayer_banner", "tactic_iron_fortress"]
        cards = {card.get("Id") for card in database.get("TacticCards", []) if isinstance(card, dict)
                 and isinstance(card.get("Id"), str)} if isinstance(database, dict) else set()
        if data.get("PilotCardIds") != pilot_cards:
            errors.append(label + ": 军策试点 ID 或顺序不符")
        notes = data.get("Epigraphs")
        seen_cards = set()
        if not isinstance(notes, list) or len(notes) != len(pilot_cards):
            errors.append(label + ": 军策题记首批必须五条")
        else:
            for i, note in enumerate(notes):
                where = f"{label}.Epigraphs[{i}]"
                if not isinstance(note, dict):
                    errors.append(where + " 必须为对象")
                    continue
                ident = note.get("CardId")
                if not isinstance(ident, str) or ident in seen_cards or ident not in cards or ident not in pilot_cards:
                    errors.append(where + " 未知、重复或非试点军策")
                else:
                    seen_cards.add(ident)
                line = note.get("Line")
                check_text(line, where + ".Line", errors)
                if isinstance(line, str) and len(line) > 28:
                    errors.append(where + " 超过 28 字")
    if not errors and "Batches" in data:
        errors.extend(validate_batches(data, database, label))
    return errors


def main(argv=None):
    parser = argparse.ArgumentParser(description="校验归津志首卷运行时内容")
    parser.add_argument("--self-test", action="store_true", help="在内存副本上运行正反例自测")
    parser.add_argument("--game-dir", type=Path, default=DATABASE_PATH.parent, help="目标工程的 Resources/Game 目录")
    args = parser.parse_args(argv)

    game_dir = args.game_dir.resolve()
    story_path = game_dir / "Story" / "guijin-v1.json"
    label = content_label(story_path)
    errors = []
    data = load_json(story_path, label, errors)
    levels, database_errors = load_database(game_dir / "database-meta.json")
    errors.extend(database_errors)
    if data is not None and not errors:
        errors.extend(validate(data, levels, label))
    collections_path = game_dir / "Story" / "collections-v1.json"
    if collections_path.is_file():
        collections_label = content_label(collections_path)
        collections = load_json(collections_path, collections_label, errors)
        database = load_json(game_dir / "database-meta.json", "database-meta.json", errors)
        if collections is not None and database is not None:
            collection_errors = validate_collections(collections, database, collections_label)
            errors.extend(collection_errors)
            if not collection_errors:
                groups = [collections] + [b for b in collections.get("Batches", []) if b["Enabled"]]
                counts = [sum(len(group.get(k, [])) for group in groups)
                          for k in ("Anecdotes", "NightNotes", "Pairs", "Epigraphs")]
                print(f"{collections_label}: OK（{counts[0]} 逸闻、{counts[1]} 夜话、{counts[2]} 双人故事、{counts[3]} 题记）")
                if args.self_test:
                    errors.extend(check_batch_examples(collections, database, collections_label))
    if errors:
        print(f"{label}: 校验失败（{len(errors)} 项）")
        for error in errors:
            print("  " + error)
        return 1
    if args.self_test:
        return run_self_test(data, levels, label)
    chapters, tokens, maps, quotes = summarize(data)
    print(
        f"{label}: OK（{chapters} 章、{tokens} 物、{maps} 图、{quotes} 处引语，"
        f"Enabled={str(data['Enabled']).lower()}，PreviewOnly={str(data['PreviewOnly']).lower()}）"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())

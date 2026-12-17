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

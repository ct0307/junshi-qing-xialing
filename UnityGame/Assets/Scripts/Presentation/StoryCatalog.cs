using System;
using System.Collections.Generic;
using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 运行时剧情 JSON 的与 G01 校验字段逐字对应的 DTO。JsonUtility 只读公共字段。
    [Serializable]
    public sealed class StoryText
    {
        public string Title;
        public string Body;
    }

    [Serializable]
    public sealed class StoryHubText
    {
        public string NewGame;
        public string Partial;
        public string Waiting;
        public string Complete;
    }

    [Serializable]
    public sealed class StoryChapterData
    {
        public string LevelId;
        public string Speaker;
        public string ObjectId;
        public string ObjectName;
        public string Title;
        public string Prep;
        public string Before;
        public string Win;
        public string After;
        public string Perfect;
        public string Loss;
        public string BossId;
        public string BossLine;
    }

    [Serializable]
    public sealed class StoryFileData
    {
        public int SchemaVersion;
        public bool Enabled;
        public bool PreviewOnly;
        public StoryText Prologue;
        public StoryText Interim;
        public StoryText Ending;
        public StoryText Extra;
        public StoryHubText Hub;
        public StoryChapterData[] Chapters;
    }

    // 归津志运行时目录：容错解析、单章隔离，失败时返回 Enabled=false 的完整空目录。
    public sealed class StoryCatalog
    {
        public const int SupportedSchemaVersion = 1;
        public const string ResourcePath = "Game/Story/guijin-v1";
        public const string MissingPageText = "此页暂缺";

        private readonly Dictionary<string, StoryChapterData> chapters =
            new Dictionary<string, StoryChapterData>(StringComparer.Ordinal);
        private readonly List<StoryChapterData> orderedChapters = new List<StoryChapterData>();

        public bool Enabled { get; private set; }
        public bool PreviewOnly { get; private set; }
        public int SchemaVersion { get; private set; }
        public StoryText Prologue { get; private set; }
        public StoryText Interim { get; private set; }
        public StoryText Ending { get; private set; }
        public StoryText Extra { get; private set; }
        public StoryHubText Hub { get; private set; }
        public int ChapterCount { get { return orderedChapters.Count; } }
        public IList<StoryChapterData> Chapters { get { return orderedChapters.AsReadOnly(); } }

        public StoryCatalog()
        {
            Prologue = new StoryText();
            Interim = new StoryText();
            Ending = new StoryText();
            Extra = new StoryText();
            Hub = new StoryHubText();
        }

        public bool HasChapter(string levelId)
        {
            return !string.IsNullOrEmpty(levelId) && chapters.ContainsKey(levelId);
        }

        public StoryChapterData FindChapter(string levelId)
        {
            StoryChapterData chapter;
            if (string.IsNullOrEmpty(levelId) || !chapters.TryGetValue(levelId, out chapter)) return null;
            return chapter;
        }

        public static StoryCatalog Disabled()
        {
            return new StoryCatalog();
        }

        public static StoryCatalog Load(GameDatabase database)
        {
            try
            {
                TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
                if (asset == null) return Disabled();
                return Parse(asset.text, database);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("归津志内容读取失败，按关闭处理：" + exception.Message);
                return Disabled();
            }
        }

        public static StoryCatalog Parse(string text, GameDatabase database)
        {
            if (string.IsNullOrEmpty(text)) return Disabled();
            StoryFileData data;
            try
            {
                data = JsonUtility.FromJson<StoryFileData>(text);
            }
            catch (Exception)
            {
                return Disabled();
            }
            if (data == null) return Disabled();
            if (data.SchemaVersion != SupportedSchemaVersion) return Disabled();
            if (!data.Enabled) return Disabled();
            if (data.Prologue == null || data.Interim == null || data.Ending == null || data.Extra == null || data.Hub == null)
                return Disabled();
            if (data.Chapters == null) return Disabled();

            var catalog = new StoryCatalog();
            catalog.Enabled = true;
            catalog.PreviewOnly = data.PreviewOnly;
            catalog.SchemaVersion = data.SchemaVersion;
            catalog.Prologue = CleanText(data.Prologue);
            catalog.Interim = CleanText(data.Interim);
            catalog.Ending = CleanText(data.Ending);
            catalog.Extra = CleanText(data.Extra);
            catalog.Hub = CleanHub(data.Hub);

            // 同一关卡出现多条时把该 ID 的全部条目隔离，不按最后一条覆盖。
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var first = new Dictionary<string, StoryChapterData>(StringComparer.Ordinal);
            if (data.Chapters != null)
            {
                for (int i = 0; i < data.Chapters.Length; i++)
                {
                    StoryChapterData raw = data.Chapters[i];
                    if (raw == null || !StoryProgress.IsCampaignLevel(raw.LevelId)) continue;
                    int count;
                    counts.TryGetValue(raw.LevelId, out count);
                    counts[raw.LevelId] = count + 1;
                    if (count == 0) first[raw.LevelId] = raw;
                    else first.Remove(raw.LevelId);
                }
            }
            foreach (string levelId in StoryProgress.LevelIds)
            {
                int count;
                if (!counts.TryGetValue(levelId, out count) || count != 1) continue;
                StoryChapterData raw;
                if (!first.TryGetValue(levelId, out raw)) continue;
                StoryChapterData cleaned = CleanChapter(raw, database);
                catalog.chapters[levelId] = cleaned;
                catalog.orderedChapters.Add(cleaned);
            }
            return catalog;
        }

        private static StoryText CleanText(StoryText raw)
        {
            var text = new StoryText();
            text.Title = Required(raw == null ? null : raw.Title);
            text.Body = Required(raw == null ? null : raw.Body);
            return text;
        }

        private static StoryHubText CleanHub(StoryHubText raw)
        {
            var hub = new StoryHubText();
            if (raw == null) return hub;
            hub.NewGame = raw.NewGame ?? "";
            hub.Partial = raw.Partial ?? "";
            hub.Waiting = raw.Waiting ?? "";
            hub.Complete = raw.Complete ?? "";
            return hub;
        }

        private static string Required(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? MissingPageText : value;
        }

        private static StoryChapterData CleanChapter(StoryChapterData raw, GameDatabase database)
        {
            var chapter = new StoryChapterData();
            chapter.LevelId = raw.LevelId ?? "";
            chapter.Speaker = Required(raw.Speaker);
            chapter.ObjectId = raw.ObjectId ?? "";
            chapter.ObjectName = Required(raw.ObjectName);
            chapter.Title = Required(raw.Title);
            chapter.Prep = Required(raw.Prep);
            chapter.Before = Required(raw.Before);
            chapter.Win = Required(raw.Win);
            chapter.After = Required(raw.After);
            // 缺加笔省略，不显示占位正文。
            chapter.Perfect = raw.Perfect ?? "";
            chapter.Loss = Required(raw.Loss);
            chapter.BossId = raw.BossId ?? "";
            chapter.BossLine = raw.BossLine ?? "";

            bool bossValid = false;
            if (database != null && StoryProgress.IsCampaignLevel(chapter.LevelId))
            {
                LevelDefinition level = database.FindLevel(chapter.LevelId);
                if (level != null && !string.IsNullOrEmpty(chapter.BossId) && level.BossHeroIds != null)
                {
                    for (int i = 0; i < level.BossHeroIds.Count; i++)
                    {
                        if (string.Equals(level.BossHeroIds[i], chapter.BossId, StringComparison.Ordinal))
                        {
                            bossValid = true;
                            break;
                        }
                    }
                }
            }
            // 非法敌将只去掉引语，不阻断该章其他内容。
            if (!bossValid || string.IsNullOrWhiteSpace(chapter.BossLine))
            {
                chapter.BossId = "";
                chapter.BossLine = "";
            }
            return chapter;
        }
    }
}

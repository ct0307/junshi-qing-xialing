using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    [Serializable]
    public sealed class StoryAnecdote
    {
        public string HeroId;
        public string Title;
        public string Source;
        public string Body;
    }

    [Serializable]
    internal sealed class StoryNightNote
    {
        public string HeroId;
        public string Motive;
        public string Line;
    }

    [Serializable]
    internal sealed class StoryNightPair
    {
        public string FirstHeroId;
        public string SecondHeroId;
        public string LevelId;
        public string Title;
        public string Before;
        public string After;
    }

    [Serializable]
    internal sealed class StoryEpigraph
    {
        public string CardId;
        public string Line;
    }

    [Serializable]
    internal sealed class StoryCollectionBatch
    {
        public string Task;
        public bool Enabled;
        public StoryAnecdote[] Anecdotes;
        public StoryNightNote[] NightNotes;
        public StoryEpigraph[] Epigraphs;
    }

    [Serializable]
    internal sealed class StoryCollectionData
    {
        public int SchemaVersion;
        public string[] PilotHeroIds;
        public StoryAnecdote[] Anecdotes;
        public StoryNightNote[] NightNotes;
        public StoryNightPair[] Pairs;
        public string[] PilotCardIds;
        public StoryEpigraph[] Epigraphs;
        public StoryCollectionBatch[] Batches;
    }

    public sealed class StoryCollectionCatalog
    {
        private readonly ReadOnlyCollection<StoryAnecdote> entries;
        private readonly Dictionary<string, StoryNightNote> notes = new Dictionary<string, StoryNightNote>(StringComparer.Ordinal);
        private readonly Dictionary<string, StoryNightPair> pairs = new Dictionary<string, StoryNightPair>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> epigraphs = new Dictionary<string, string>(StringComparer.Ordinal);

        private StoryCollectionCatalog(List<StoryAnecdote> items) { entries = items.AsReadOnly(); }
        public IList<StoryAnecdote> Entries { get { return entries; } }

        public static StoryCollectionCatalog Load(GameDatabase database)
        {
            TextAsset asset = Resources.Load<TextAsset>("Game/Story/collections-v1");
            return Parse(asset == null ? null : asset.text, database);
        }

        public static StoryCollectionCatalog Parse(string json, GameDatabase database)
        {
            var items = new List<StoryAnecdote>();
            if (string.IsNullOrEmpty(json) || database == null) return new StoryCollectionCatalog(items);
            StoryCollectionData data;
            try { data = JsonUtility.FromJson<StoryCollectionData>(json); }
            catch (ArgumentException) { return new StoryCollectionCatalog(items); }
            if (data == null || data.SchemaVersion != 1 || data.Anecdotes == null)
                return new StoryCollectionCatalog(items);
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (StoryAnecdote item in data.Anecdotes)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.HeroId)) continue;
                int count;
                counts.TryGetValue(item.HeroId, out count);
                counts[item.HeroId] = count + 1;
            }
            foreach (StoryAnecdote item in data.Anecdotes)
            {
                if (!ValidAnecdote(item) || counts[item.HeroId] != 1 || database.FindHero(item.HeroId) == null) continue;
                items.Add(item);
            }
            var catalog = new StoryCollectionCatalog(items);
            var published = new HashSet<string>(StringComparer.Ordinal);
            foreach (StoryAnecdote item in items) published.Add(item.HeroId);
            if (data.NightNotes != null)
                foreach (StoryNightNote note in data.NightNotes)
                    if (note != null && published.Contains(note.HeroId) && !catalog.notes.ContainsKey(note.HeroId)
                        && !string.IsNullOrWhiteSpace(note.Motive) && !string.IsNullOrWhiteSpace(note.Line))
                        catalog.notes.Add(note.HeroId, note);
            if (data.Pairs != null)
                foreach (StoryNightPair pair in data.Pairs)
                    if (pair != null && pair.FirstHeroId != pair.SecondHeroId && published.Contains(pair.FirstHeroId)
                        && published.Contains(pair.SecondHeroId) && !catalog.pairs.ContainsKey(pair.FirstHeroId)
                        && !catalog.pairs.ContainsKey(pair.SecondHeroId) && StoryProgress.IsCampaignLevel(pair.LevelId)
                        && !string.IsNullOrWhiteSpace(pair.Title) && !string.IsNullOrWhiteSpace(pair.Before)
                        && !string.IsNullOrWhiteSpace(pair.After))
                    {
                        catalog.pairs.Add(pair.FirstHeroId, pair);
                        catalog.pairs.Add(pair.SecondHeroId, pair);
                    }
            if (data.Epigraphs != null && database.TacticCards != null)
            {
                var cardIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var card in database.TacticCards)
                    if (card != null && !string.IsNullOrEmpty(card.Id)) cardIds.Add(card.Id);
                var used = new HashSet<string>(StringComparer.Ordinal);
                foreach (StoryEpigraph entry in data.Epigraphs)
                {
                    if (!ValidEpigraph(entry) || !cardIds.Contains(entry.CardId)) continue;
                    if (!used.Add(entry.CardId)) { catalog.epigraphs.Remove(entry.CardId); continue; }
                    catalog.epigraphs.Add(entry.CardId, entry.Line);
                }
            }
            // 先验证整批再加入目录。试点仍按旧格式读取，后续批次可分别停用。
            if (data.Batches != null)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var batch in data.Batches)
                {
                    if (batch == null || !batch.Enabled || !seen.Add(batch.Task)) continue;
                    switch (batch.Task)
                    {
                        case "G18a": catalog.AddHeroes(batch, database, items, published, "shu"); break;
                        case "G18b": catalog.AddHeroes(batch, database, items, published, "wei"); break;
                        case "G18c": catalog.AddHeroes(batch, database, items, published, "wu"); break;
                        case "G18d": catalog.AddHeroes(batch, database, items, published, "qun"); break;
                        case "G18e1": catalog.AddCards(batch, database, data.PilotCardIds, 0, 8); break;
                        case "G18e2": catalog.AddCards(batch, database, data.PilotCardIds, 8, 8); break;
                        case "G18e3": catalog.AddCards(batch, database, data.PilotCardIds, 16, 7); break;
                    }
                }
            }
            return catalog;
        }

        private static bool ValidAnecdote(StoryAnecdote item)
        {
            return item != null && !string.IsNullOrWhiteSpace(item.HeroId) && !string.IsNullOrWhiteSpace(item.Title)
                && !string.IsNullOrWhiteSpace(item.Body) && !string.IsNullOrWhiteSpace(item.Source)
                && (item.Source.StartsWith("史料｜", StringComparison.Ordinal)
                    || item.Source.StartsWith("演义｜", StringComparison.Ordinal));
        }

        private static bool ValidEpigraph(StoryEpigraph entry)
        {
            return entry != null && !string.IsNullOrWhiteSpace(entry.CardId) && !string.IsNullOrWhiteSpace(entry.Line)
                && entry.Line.Length <= 28 && entry.Line.IndexOf('\r') < 0 && entry.Line.IndexOf('\n') < 0;
        }

        private void AddHeroes(StoryCollectionBatch batch, GameDatabase database, List<StoryAnecdote> items,
            HashSet<string> published, string faction)
        {
            if (batch.Anecdotes == null || batch.Anecdotes.Length != 9 || batch.NightNotes == null
                || batch.NightNotes.Length != batch.Anecdotes.Length) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < batch.Anecdotes.Length; i++)
            {
                var item = batch.Anecdotes[i];
                var note = batch.NightNotes[i];
                if (!ValidAnecdote(item) || published.Contains(item.HeroId) || !ids.Add(item.HeroId)
                    || note == null || note.HeroId != item.HeroId || string.IsNullOrWhiteSpace(note.Motive)
                    || string.IsNullOrWhiteSpace(note.Line)) return;
                var hero = database.FindHero(item.HeroId);
                if (hero == null || hero.Faction != faction
                    || (item.HeroId == "diao_chan") != item.Source.StartsWith("演义｜", StringComparison.Ordinal)) return;
            }
            items.AddRange(batch.Anecdotes);
            published.UnionWith(ids);
            foreach (var note in batch.NightNotes) notes.Add(note.HeroId, note);
        }

        private void AddCards(StoryCollectionBatch batch, GameDatabase database, string[] pilot, int start, int count)
        {
            if (database.TacticCards == null || pilot == null || batch.Epigraphs == null
                || batch.Epigraphs.Length != count) return;
            // 只跳过原有五张试点卡，关闭前一批不会改变后一批的起点。
            int index = 0;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var card in database.TacticCards)
            {
                if (card == null || Array.IndexOf(pilot, card.Id) >= 0) continue;
                if (index >= start)
                {
                    var row = batch.Epigraphs[index - start];
                    if (!ValidEpigraph(row) || row.CardId != card.Id || !ids.Add(row.CardId)
                        || epigraphs.ContainsKey(row.CardId)) return;
                }
                if (++index == start + count) break;
            }
            if (index != start + count) return;
            foreach (var row in batch.Epigraphs) epigraphs.Add(row.CardId, row.Line);
        }

        public string ReadEpigraph(string cardId)
        {
            string line;
            return !string.IsNullOrEmpty(cardId) && epigraphs.TryGetValue(cardId, out line) ? line : "";
        }

        internal string ReadNight(string heroId, StorySnapshot snapshot)
        {
            var paragraphs = new List<string>();
            StoryNightNote note;
            if (notes.TryGetValue(heroId, out note))
                paragraphs.Add(note.Motive + "\n" + note.Line);
            StoryNightPair pair;
            if (pairs.TryGetValue(heroId, out pair))
            {
                paragraphs.Add(pair.Title + "\n" + pair.Before);
                if (snapshot != null && snapshot.HasClear(pair.LevelId)) paragraphs.Add("归来后\n" + pair.After);
            }
            return string.Join("\n\n", paragraphs.ToArray());
        }
    }
}

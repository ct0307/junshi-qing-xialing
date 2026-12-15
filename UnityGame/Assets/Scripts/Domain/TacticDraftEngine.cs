using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 确定性波间军策抽卡引擎（纯值类型 XorShift32，不依赖 System.Random 跨平台实现）。
    public sealed class TacticDraftEngine
    {
        private uint state;

        public uint InitialSeed { get; private set; }

        public TacticDraftEngine(uint seed)
        {
            InitialSeed = seed == 0u ? 0x9E3779B9u : seed;
            state = InitialSeed;
        }

        public uint NextUInt()
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            if (x == 0u) x = 0x9E3779B9u;
            state = x;
            return x;
        }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            return (int)(NextUInt() % (uint)maxExclusive);
        }

        public float NextFloat01()
        {
            return (NextUInt() & 0x00FFFFFFu) / 16777216f;
        }

        public List<TacticCardDefinition> RollOptions(
            IList<TacticCardDefinition> catalog,
            IList<HeroDefinition> validRoster,
            Dictionary<string, int> pickedStacks,
            int roundIndex,
            IList<string> excludeIds)
        {
            var result = new List<TacticCardDefinition>();
            if (catalog == null || catalog.Count == 0) return result;

            var eligible = FilterEligible(catalog, validRoster, pickedStacks);
            if (eligible.Count == 0) return result;

            var excludeSet = new HashSet<string>();
            if (excludeIds != null)
            {
                for (int i = 0; i < excludeIds.Count; i++)
                    if (!string.IsNullOrEmpty(excludeIds[i])) excludeSet.Add(excludeIds[i]);
            }

            // 优先排除上一轮刚展示的 3 张卡，若不足 3 张再按确定性顺序补足。
            var primary = new List<TacticCardDefinition>();
            var fallback = new List<TacticCardDefinition>();
            for (int i = 0; i < eligible.Count; i++)
            {
                if (excludeSet.Contains(eligible[i].Id)) fallback.Add(eligible[i]);
                else primary.Add(eligible[i]);
            }

            var chosenIds = new HashSet<string>();
            string[] targetRarities = BuildSlotRarities(roundIndex);

            // 若未展示新卡不足 3 张，先保底纳入全部新卡，再仅从旧候选中补齐空位（绝不白白抽回原 3 卡）。
            if (primary.Count < 3)
            {
                for (int i = 0; i < primary.Count && result.Count < 3; i++)
                {
                    if (chosenIds.Add(primary[i].Id)) result.Add(primary[i]);
                }
                for (int slot = result.Count; slot < targetRarities.Length && result.Count < 3; slot++)
                {
                    TacticCardDefinition picked = PickByRarityWithFallback(fallback, chosenIds, targetRarities[slot]);
                    if (picked == null) break;
                    chosenIds.Add(picked.Id);
                    result.Add(picked);
                }
            }
            else
            {
                for (int slot = 0; slot < targetRarities.Length && result.Count < 3; slot++)
                {
                    TacticCardDefinition picked = PickByRarityWithFallback(primary, chosenIds, targetRarities[slot]);
                    if (picked == null) break;
                    chosenIds.Add(picked.Id);
                    result.Add(picked);
                }
            }

            // 确定性 Fisher-Yates 洗牌展示顺序，避免奇谋永远固定在第 1 格。
            for (int i = result.Count - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                TacticCardDefinition tmp = result[i];
                result[i] = result[j];
                result[j] = tmp;
            }
            return result;
        }

        public static List<TacticCardDefinition> FilterEligible(
            IList<TacticCardDefinition> catalog,
            IList<HeroDefinition> validRoster,
            Dictionary<string, int> pickedStacks)
        {
            var factionCounts = new Dictionary<string, int>();
            var roleCounts = new Dictionary<string, int>();
            if (validRoster != null)
            {
                for (int i = 0; i < validRoster.Count; i++)
                {
                    HeroDefinition hero = validRoster[i];
                    if (hero == null) continue;
                    if (!string.IsNullOrEmpty(hero.Faction))
                    {
                        int c; factionCounts.TryGetValue(hero.Faction, out c); factionCounts[hero.Faction] = c + 1;
                    }
                    if (!string.IsNullOrEmpty(hero.Role))
                    {
                        int c; roleCounts.TryGetValue(hero.Role, out c); roleCounts[hero.Role] = c + 1;
                    }
                }
            }

            var eligible = new List<TacticCardDefinition>();
            for (int i = 0; i < catalog.Count; i++)
            {
                TacticCardDefinition card = catalog[i];
                if (card == null || string.IsNullOrEmpty(card.Id)) continue;
                int stacks = 0;
                if (pickedStacks != null) pickedStacks.TryGetValue(card.Id, out stacks);
                int maxStacks = card.MaxStacks > 0 ? card.MaxStacks : 1;
                if (stacks >= maxStacks) continue;

                if (!string.IsNullOrEmpty(card.RequireFaction))
                {
                    int need = card.RequireFactionMinCount > 0 ? card.RequireFactionMinCount : 2;
                    int have; factionCounts.TryGetValue(card.RequireFaction, out have);
                    if (have < need) continue;
                }
                if (!string.IsNullOrEmpty(card.RequireRole))
                {
                    int need = card.RequireRoleMinCount > 0 ? card.RequireRoleMinCount : 2;
                    int have; roleCounts.TryGetValue(card.RequireRole, out have);
                    if (have < need) continue;
                }
                eligible.Add(card);
            }
            return eligible;
        }

        private string[] BuildSlotRarities(int roundIndex)
        {
            if (roundIndex <= 1)
            {
                return new[]
                {
                    RollWeightedRarity(0.65f, 0.25f),
                    RollWeightedRarity(0.65f, 0.25f),
                    RollWeightedRarity(0.65f, 0.25f)
                };
            }
            if (roundIndex == 2)
            {
                return new[]
                {
                    "rare",
                    RollWeightedRarity(0.40f, 0.30f),
                    RollWeightedRarity(0.40f, 0.30f)
                };
            }
            return new[]
            {
                "epic",
                "rare",
                RollWeightedRarity(0.30f, 0.45f)
            };
        }

        private string RollWeightedRarity(float commonWeight, float rareWeight)
        {
            float roll = NextFloat01();
            if (roll < commonWeight) return "common";
            if (roll < commonWeight + rareWeight) return "rare";
            return "epic";
        }

        private TacticCardDefinition PickByRarityWithFallback(List<TacticCardDefinition> pool, HashSet<string> chosenIds, string desiredRarity)
        {
            string[] order;
            if (desiredRarity == "epic") order = new[] { "epic", "rare", "common" };
            else if (desiredRarity == "rare") order = new[] { "rare", "common", "epic" };
            else order = new[] { "common", "rare", "epic" };

            for (int r = 0; r < order.Length; r++)
            {
                var bucket = new List<TacticCardDefinition>();
                for (int i = 0; i < pool.Count; i++)
                {
                    TacticCardDefinition card = pool[i];
                    if (!chosenIds.Contains(card.Id) && card.Rarity == order[r])
                        bucket.Add(card);
                }
                if (bucket.Count > 0)
                    return bucket[NextInt(bucket.Count)];
            }
            return null;
        }

        public static uint DeriveDeterministicSeed(string levelId, IEnumerable<string> roster)
        {
            unchecked
            {
                uint hash = 2166136261u;
                hash = HashString(hash, levelId ?? "");
                var sorted = new List<string>();
                if (roster != null)
                {
                    foreach (string id in roster)
                        if (!string.IsNullOrEmpty(id)) sorted.Add(id);
                }
                sorted.Sort(StringComparer.Ordinal);
                for (int i = 0; i < sorted.Count; i++)
                    hash = HashString(hash, sorted[i]);
                return hash == 0u ? 0x9E3779B9u : hash;
            }
        }

        private static uint HashString(uint hash, string text)
        {
            unchecked
            {
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619u;
                }
                hash ^= 0xFFu;
                hash *= 16777619u;
                return hash;
            }
        }
    }
}

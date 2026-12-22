using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public enum Rc7WaveKind { Normal, Cavalry, ShieldWall, MedicAndDrum, Rattan, NightRaid, Siege }

    public sealed partial class BattleSession
    {
        private readonly Rc7WaveKind[] rc7WaveDeck = new Rc7WaveKind[6];
        private EndlessRng rc7WaveRng;
        private int rc7WaveCursor = 6, rc7StartCastle, rc7ForecastWave;
        private Rc7WaveKind rc7LastDraw, rc7Forecast;
        public Rc7WaveKind LastRc7WaveKind { get; private set; }
        public bool Rc7SpecialWavesEnabled { get; private set; }
        public bool Rc7ForecastReduced { get; private set; }

        internal void SetRc7SpecialWavesEnabledForAudit(bool enabled)
        {
            if (!IsV2Rc7 || CurrentWave != 0 || Endless.Roster.Count > 0)
                throw new InvalidOperationException("军情对照须在开局前设置");
            Rc7SpecialWavesEnabled = enabled;
        }

        public Rc7WaveKind GetRc7Forecast(out bool estimated)
        {
            estimated = IsV2Rc7 && IsWaveActive && rc7ForecastWave == CurrentWave + 1;
            return IsV2Rc7 && rc7ForecastWave == CurrentWave + 1 ? rc7Forecast : Rc7WaveKind.Normal;
        }

        private void Rc7OnBeginWave(WaveDefinition wave, int nextWave)
        {
            if (rc7NextTactic >= 0)
            {
                Rc7Tactic = rc7NextTactic;
                rc7NextTactic = -1;
            }
            LastRc7WaveKind = rc7ForecastWave == nextWave ? rc7Forecast : Rc7WaveKind.Normal;
            if (LastRc7WaveKind != Rc7WaveKind.Normal && !Rc7SpecialWave.Apply(wave, LastRc7WaveKind))
                throw new InvalidOperationException("军情预告与出兵编组不一致");
            rc7StartCastle = CastleHealth;
            rc7Forecast = Rc7WaveKind.Normal;
            rc7ForecastWave = 0;
            Rc7ForecastReduced = false;
            if (!Rc7SpecialWavesEnabled || nextWave < 7 || nextWave % 6 != 1) return;

            int targetWave = nextWave + 1;
            WaveDefinition preview = BuildV2Wave(targetWave, Endless.CombatRevision, V2WaveHpGrowth, v2Rc2Growth1, v2Rc2Growth2, v2Rc2Growth3);
            if (rc7WaveRng == null) rc7WaveRng = new EndlessRng(unchecked((uint)Endless.Seed ^ 0x85EBCA6Bu));
            if (rc7WaveCursor == rc7WaveDeck.Length)
            {
                for (int i = 0; i < rc7WaveDeck.Length; i++) rc7WaveDeck[i] = (Rc7WaveKind)(i + 1);
                for (int i = rc7WaveDeck.Length - 1; i > 0; i--) SwapRc7WaveKinds(i, rc7WaveRng.Next(i + 1));
                if (rc7WaveDeck[0] == rc7LastDraw) SwapRc7WaveKinds(0, 1 + rc7WaveRng.Next(rc7WaveDeck.Length - 1));
                rc7WaveCursor = 0;
            }
            rc7ForecastWave = targetWave;
            for (int i = rc7WaveCursor; i < rc7WaveDeck.Length; i++)
            {
                Rc7WaveKind kind = rc7WaveDeck[i];
                if (kind == rc7LastDraw) continue;
                if (targetWave == 8 && kind != Rc7WaveKind.Cavalry && kind != Rc7WaveKind.Rattan && kind != Rc7WaveKind.NightRaid) continue;
                if (!Rc7SpecialWave.Apply(preview, kind)) continue;
                SwapRc7WaveKinds(i, rc7WaveCursor);
                rc7Forecast = kind;
                break;
            }
            rc7LastDraw = rc7WaveDeck[rc7WaveCursor++];
        }

        private void SwapRc7WaveKinds(int a, int b)
        {
            Rc7WaveKind kind = rc7WaveDeck[a];
            rc7WaveDeck[a] = rc7WaveDeck[b];
            rc7WaveDeck[b] = kind;
        }

        private void ResolveRc7Forecast(int nextWave)
        {
            if (rc7ForecastWave != nextWave || rc7Forecast == Rc7WaveKind.Normal || rc7StartCastle - CastleHealth < 8) return;
            rc7Forecast = Rc7WaveKind.Normal;
            Rc7ForecastReduced = true;
        }

        private void CaptureRc7Forecast(List<int> state)
        {
            state.Add(rc7ForecastWave);
            state.Add((int)rc7Forecast);
            state.Add(Rc7ForecastReduced ? 1 : 0);
            state.Add((int)LastRc7WaveKind);
            state.Add(rc7WaveCursor);
            state.Add((int)rc7LastDraw);
            state.Add(unchecked((int)(rc7WaveRng == null ? 0u : rc7WaveRng.State)));
            foreach (Rc7WaveKind kind in rc7WaveDeck) state.Add((int)kind);
        }
    }

    internal static class Rc7SpecialWave
    {
        internal static bool Apply(WaveDefinition wave, Rc7WaveKind kind)
        {
            // 将可替换组临时展开，尾部回滚按原先的独立入场时间重建。
            var edits = new List<Edit>();
            var groups = wave.Groups;
            float originalHealth = 0f;
            int siegeCount = 0, supportGroup = -1;
            float supportAt = float.MaxValue;
            for (int i = 0; i < groups.Count; i++)
            {
                SpawnGroup group = groups[i];
                if (group.EnemyId == "siege_mauler") siegeCount += group.Count;
                if (EndlessV2Enemies.IsSupport(group.EnemyId) && group.Delay < supportAt)
                {
                    supportAt = group.Delay;
                    supportGroup = group.Delay < 6.4f ? 2 : 6;
                }
                if (!EndlessV2Enemies.Get(group.EnemyId).IsBoss && group.EnemyId != "elite")
                    originalHealth += group.Count * group.HealthScale;
            }

            switch (kind)
            {
                case Rc7WaveKind.Cavalry:
                    Pick(groups, edits, "cavalry", 4, 3, 10, false);
                    for (int i = 0; i < edits.Count && i < 2; i++) edits[i].Delay = Math.Max(0f, edits[i].Delay - .6f);
                    break;
                case Rc7WaveKind.ShieldWall:
                    if (supportGroup < 0) return false;
                    // 临近支援位已有盾兵先纳入护送编队，其他轮次的原编组不动。
                    for (int i = supportGroup; i < supportGroup + 2; i++)
                        if (groups[i].EnemyId == "shield")
                            for (int n = 0; n < groups[i].Count && edits.Count < 4; n++) edits.Add(Change(groups, i, n, "shield"));
                    Pick(groups, edits, "shield", 4, 0, 10, true);
                    edits.Sort((a, b) => a.Group == b.Group ? a.Index.CompareTo(b.Index) : a.Group.CompareTo(b.Group));
                    foreach (Edit edit in edits) edit.Delay = Math.Max(0f, supportAt - .5f);
                    break;
                case Rc7WaveKind.MedicAndDrum:
                    for (int i = 0; i < groups.Count; i++)
                    {
                        if (!EndlessV2Enemies.IsSupport(groups[i].EnemyId)) continue;
                        edits.Add(Change(groups, i, 0, edits.Count == 0 ? "healer" : "war_drummer"));
                    }
                    if (edits.Count != 2) return false;
                    break;
                case Rc7WaveKind.Rattan:
                    Pick(groups, edits, "rattan_guard", 6, 4, 6, false);
                    break;
                case Rc7WaveKind.NightRaid:
                    Pick(groups, edits, "twin_blade", 4, 8, 10, false);
                    if (edits.Count > 0)
                    {
                        float at = edits[0].Delay + 1f;
                        float interval = groups[edits[0].Group].Interval * .8f;
                        for (int i = 0; i < edits.Count; i++) edits[i].Delay = at + interval * i;
                    }
                    break;
                case Rc7WaveKind.Siege:
                    if (siegeCount < 2) Pick(groups, edits, "siege_mauler", 2 - siegeCount, 4, 6, false);
                    else
                    {
                        for (int i = 0; i < groups.Count; i++)
                            if (groups[i].EnemyId == "siege_mauler")
                                for (int n = 0; n < groups[i].Count; n++)
                                    edits.Add(Change(groups, i, n, "siege_mauler"));
                        for (int i = 0; i < edits.Count; i++)
                            if (i >= (edits.Count + 1) / 2) edits[i].Delay += .8f;
                    }
                    break;
            }

            float delta = 0f;
            foreach (Edit edit in edits) delta += edit.Health - groups[edit.Group].HealthScale;
            while (edits.Count > 0 && Math.Abs(delta) > originalHealth * .08f)
            {
                Edit removed = edits[edits.Count - 1];
                delta -= removed.Health - groups[removed.Group].HealthScale;
                edits.RemoveAt(edits.Count - 1);
            }
            if (edits.Count == 0 || (kind == Rc7WaveKind.MedicAndDrum && edits.Count != 2)) return false;
            var rebuilt = new List<SpawnGroup>();
            for (int i = 0; i < groups.Count; i++)
            {
                int groupIndex = i;
                var changed = edits.FindAll(e => e.Group == groupIndex);
                SpawnGroup g = groups[i];
                if (changed.Count == 0) { rebuilt.Add(g); continue; }
                int start = 0;
                foreach (Edit e in changed)
                {
                    if (e.Index > start) rebuilt.Add(Copy(g, start, e.Index - start));
                    rebuilt.Add(new SpawnGroup { EnemyId = e.Id, Count = 1, RouteId = g.RouteId, Delay = e.Delay,
                        Interval = g.Interval, HealthScale = e.Health, SpeedScale = e.Speed });
                    start = e.Index + 1;
                }
                if (start < g.Count) rebuilt.Add(Copy(g, start, g.Count - start));
            }
            wave.Groups = rebuilt;
            return true;
        }

        private static void Pick(List<SpawnGroup> groups, List<Edit> edits, string id, int count, int from, int to, bool infantryOnly)
        {
            for (int i = from; i < to && i < groups.Count && edits.Count < count; i++)
            {
                SpawnGroup group = groups[i];
                if (group.EnemyId != "infantry" && (infantryOnly || group.EnemyId != "archer")) continue;
                for (int n = 0; n < group.Count && edits.Count < count; n++)
                    edits.Add(Change(groups, i, n, id));
            }
        }

        private static SpawnGroup Copy(SpawnGroup g, int start, int count)
        {
            return new SpawnGroup { EnemyId = g.EnemyId, RouteId = g.RouteId, Count = count, Interval = g.Interval,
                Delay = g.Delay + start * g.Interval, HealthScale = g.HealthScale, SpeedScale = g.SpeedScale };
        }

        private static Edit Change(List<SpawnGroup> groups, int group, int index, string id)
        {
            SpawnGroup g = groups[group];
            EnemyDefinition a = EndlessV2Enemies.Get(g.EnemyId), b = EndlessV2Enemies.Get(id);
            return new Edit { Group = group, Index = index, Id = id, Delay = g.Delay + index * g.Interval,
                Health = g.HealthScale / a.MaxHealth * b.MaxHealth, Speed = g.SpeedScale / a.Speed * b.Speed };
        }

        private sealed class Edit
        {
            public int Group, Index;
            public string Id;
            public float Delay, Health, Speed;
        }
    }
}

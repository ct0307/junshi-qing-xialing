using System;
using System.Collections.Generic;
using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 无尽演武独立存储：双槽轮写 + FNV-1a 校验，损坏槽保留原始字节到备份键。
    // 使用独立前缀，不读写 B3 DrillKey 或战役军功。
    public sealed class EndlessStorage
    {
        public const string Prefix = "Yanyi.EndlessV1.";
        private readonly Func<string, string, string> read;
        private readonly Action<string, string> write;
        private readonly Action save;
        private int lastLoadedLatestSlot = -1, preferredOverwriteSlot = -1;
        [Serializable] private sealed class Envelope { public string Payload; public int Checksum; public int Stamp; }
        [Serializable] private sealed class RecordEnvelope { public string Payload; public int Checksum; }

        public EndlessStorage(Func<string, string, string> read, Action<string, string> write, Action save)
        { this.read = read; this.write = write; this.save = save; }
        public static EndlessStorage PlayerPrefsStore()
        {
            return new EndlessStorage((k, f) => PlayerPrefs.GetString(k, f), (k, v) => PlayerPrefs.SetString(k, v), PlayerPrefs.Save);
        }
        public static int Checksum(string value)
        {
            unchecked
            {
                uint h = 2166136261u;
                if (value != null) for (int i = 0; i < value.Length; i++) { h ^= value[i]; h *= 16777619u; }
                return (int)h;
            }
        }
        private Envelope ReadSlot(int index, out bool corrupt)
        {
            corrupt = false;
            string raw = read(Prefix + "slot" + index, "");
            if (string.IsNullOrEmpty(raw)) return null;
            try
            {
                Envelope env = JsonUtility.FromJson<Envelope>(raw);
                if (env == null || string.IsNullOrEmpty(env.Payload) || CheckSumOf(env.Payload) != env.Checksum) { corrupt = true; return null; }
                EndlessCheckpoint cp = JsonUtility.FromJson<EndlessCheckpoint>(env.Payload);
                if (cp == null || cp.Version < 1) { corrupt = true; return null; }
                return env;
            }
            catch { corrupt = true; return null; }
        }
        private static int CheckSumOf(string payload) { return Checksum(payload); }
        private void BackupCorrupt(int index, string raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            string key = Prefix + "corrupt" + index;
            if (read(key, "") == raw) return;
            write(key, raw);
        }
        public EndlessCheckpoint LoadCheckpoint(out string status)
        {
            EndlessCheckpoint previous;
            return LoadCheckpoint(out status, out previous);
        }
        public static int RunId(int seed) { return seed ^ unchecked((int)0xB8E1C401); }

        // 仅同局同规则的上一槽可用于回放失败后的恢复。战绩兼作旧版结算标记。
        public EndlessCheckpoint LoadCheckpoint(out string status, out EndlessCheckpoint previous)
        {
            previous = null;
            lastLoadedLatestSlot = -1;
            bool c0, c1;
            Envelope a = ReadSlot(0, out c0), b = ReadSlot(1, out c1);
            string raw0 = read(Prefix + "slot0", ""), raw1 = read(Prefix + "slot1", "");
            if (c0) BackupCorrupt(0, raw0);
            if (c1) BackupCorrupt(1, raw1);
            Envelope pick = null;
            if (a != null && b != null) pick = a.Stamp >= b.Stamp ? a : b;
            else if (a != null) pick = a;
            else if (b != null) pick = b;
            if (pick == null)
            {
                status = (raw0.Length > 0 || raw1.Length > 0) ? "corrupt" : "empty";
                return null;
            }
            status = (c0 || c1) ? "fallback" : "ok";
            lastLoadedLatestSlot = pick == a ? 0 : 1;
            var current = JsonUtility.FromJson<EndlessCheckpoint>(pick.Payload);
            // 完整但无法解释的版本不能当坏槽跳过，否则会用旧局覆盖未来版本。
            if (current.Version > 1 || current.DraftRules > EndlessDraft.V2RulesVersion ||
                (current.CombatRevision != 0 && !EndlessDraft.IsValidCombatRevision(current.DraftRules, current.CombatRevision)) ||
                (current.DraftRules == EndlessDraft.V13RulesVersion && (!EndlessDraft.IsValidCombatRevision(EndlessDraft.V13RulesVersion, current.CombatRevision) ||
                (!string.IsNullOrEmpty(current.ConfigVersion) && current.ConfigVersion != EndlessDraft.ConfigVersionFor(EndlessDraft.V13RulesVersion, current.CombatRevision)))) ||
                (current.DraftRules == EndlessDraft.V2RulesVersion && (!EndlessDraft.IsValidCombatRevision(EndlessDraft.V2RulesVersion, current.CombatRevision) ||
                (!string.IsNullOrEmpty(current.ConfigVersion) && current.ConfigVersion != EndlessDraft.ConfigVersionFor(EndlessDraft.V2RulesVersion, current.CombatRevision)))))
            {
                status = "unsupported";
                return current;
            }
            if (current.Ended) return current;
            var records = LoadRecords();
            if (records.HasRun && records.LastRunId == RunId(current.Seed))
            {
                current.Ended = true;
                return current;
            }
            var other = pick == a ? b : a;
            if (other != null && other.Stamp < pick.Stamp)
            {
                var candidate = JsonUtility.FromJson<EndlessCheckpoint>(other.Payload);
                if (!candidate.Ended && candidate.Version == current.Version &&
                    (current.CombatRevision == 0 || candidate.CombatRevision == 0 || candidate.CombatRevision == current.CombatRevision) &&
                    candidate.Seed == current.Seed && candidate.PoolSize == current.PoolSize &&
                    candidate.DraftRules == current.DraftRules && candidate.Serial <= current.Serial)
                {
                    // 仅在反序列化的副本上沿用本局已确认的版本，原始槽保留到清波后。
                    if (candidate.CombatRevision == 0) candidate.CombatRevision = current.CombatRevision;
                    previous = candidate;
                }
            }
            return current;
        }
        public bool SaveCheckpoint(EndlessCheckpoint cp)
        {
            if (cp == null) return false;
            cp.Version = 1;
            bool c0, c1;
            Envelope a = ReadSlot(0, out c0), b = ReadSlot(1, out c1);
            if (c0) BackupCorrupt(0, read(Prefix + "slot0", ""));
            if (c1) BackupCorrupt(1, read(Prefix + "slot1", ""));
            int stamp = Math.Max(a != null ? a.Stamp : 0, b != null ? b.Stamp : 0) + 1;
            int target = 0;
            if (preferredOverwriteSlot == 0 || preferredOverwriteSlot == 1) target = preferredOverwriteSlot;
            else if (a != null && b == null) target = 1;
            else if (a != null && b != null) target = a.Stamp >= b.Stamp ? 1 : 0;
            else if (a == null && b != null) target = 0;
            else { int active = 0; int.TryParse(read(Prefix + "active", "1"), out active); target = active == 0 ? 1 : 0; }
            string payload = JsonUtility.ToJson(cp);
            Envelope env = new Envelope { Payload = payload, Checksum = CheckSumOf(payload), Stamp = stamp };
            string targetKey = Prefix + "slot" + target, encoded = JsonUtility.ToJson(env);
            write(targetKey, encoded);
            if (read(targetKey, "") != encoded) return false; // 未能回读，则不提交有效槽。
            preferredOverwriteSlot = -1;
            write(Prefix + "active", target.ToString());
            save();
            return true;
        }
        public void MarkLatestSlotUnplayable()
        {
            if (lastLoadedLatestSlot != 0 && lastLoadedLatestSlot != 1) return;
            BackupCorrupt(lastLoadedLatestSlot, read(Prefix + "slot" + lastLoadedLatestSlot, ""));
            preferredOverwriteSlot = lastLoadedLatestSlot;
        }
        public void MarkFinished(EndlessCheckpoint cp)
        {
            if (cp == null) return;
            cp.Ended = true; cp.Commands = new EndlessCommand[0];
            // 两槽均写终局，单槽损坏也不能恢复已经城破的战斗。
            SaveCheckpoint(cp);
            SaveCheckpoint(cp);
        }
        public void ClearCheckpoint()
        {
            // 确认新开后才清除旧断点；取消不调用。
            preferredOverwriteSlot = -1;
            lastLoadedLatestSlot = -1;
            write(Prefix + "slot0", ""); write(Prefix + "slot1", ""); write(Prefix + "active", "1"); save();
        }
        public EndlessRecords LoadRecords()
        {
            string raw = read(Prefix + "records", "");
            if (string.IsNullOrEmpty(raw)) return new EndlessRecords();
            try
            {
                RecordEnvelope env = JsonUtility.FromJson<RecordEnvelope>(raw);
                if (env == null || string.IsNullOrEmpty(env.Payload) || Checksum(env.Payload) != env.Checksum) return new EndlessRecords();
                EndlessRecords r = JsonUtility.FromJson<EndlessRecords>(env.Payload);
                return r != null && r.Version == 1 ? r : new EndlessRecords();
            }
            catch { return new EndlessRecords(); }
        }
        public void SaveRecords(EndlessRecords records)
        {
            if (records == null) return;
            records.Version = 1;
            string payload = JsonUtility.ToJson(records);
            write(Prefix + "records", JsonUtility.ToJson(new RecordEnvelope { Payload = payload, Checksum = Checksum(payload) }));
            save();
        }
        // 演练战约印记与重演最佳：独立键存储，绝不污染正式战绩与断点。
        public EndlessDrillRecords LoadDrillRecords()
        {
            string raw = read(Prefix + "drill_records", "");
            if (string.IsNullOrEmpty(raw)) return new EndlessDrillRecords();
            try
            {
                RecordEnvelope env = JsonUtility.FromJson<RecordEnvelope>(raw);
                if (env == null || string.IsNullOrEmpty(env.Payload) || Checksum(env.Payload) != env.Checksum) return new EndlessDrillRecords();
                EndlessDrillRecords r = JsonUtility.FromJson<EndlessDrillRecords>(env.Payload);
                return r != null && r.Version == 1 ? r : new EndlessDrillRecords();
            }
            catch { return new EndlessDrillRecords(); }
        }
        public void SaveDrillRecords(EndlessDrillRecords records)
        {
            if (records == null) return;
            records.Version = 1;
            string payload = JsonUtility.ToJson(records);
            write(Prefix + "drill_records", JsonUtility.ToJson(new RecordEnvelope { Payload = payload, Checksum = Checksum(payload) }));
            save();
        }
        // 最近一次正式败局的首漏前断点只读副本（仅用于“重演险局”）。
        public EndlessCheckpoint LoadLastDefeatSnapshot()
        {
            string raw = read(Prefix + "last_defeat_snap", "");
            if (string.IsNullOrEmpty(raw)) return null;
            try
            {
                RecordEnvelope env = JsonUtility.FromJson<RecordEnvelope>(raw);
                if (env == null || string.IsNullOrEmpty(env.Payload) || Checksum(env.Payload) != env.Checksum) return null;
                EndlessCheckpoint cp = JsonUtility.FromJson<EndlessCheckpoint>(env.Payload);
                if (cp == null || cp.Version != 1 || cp.DraftRules != EndlessDraft.V2RulesVersion ||
                    !EndlessDraft.IsValidCombatRevision(cp.DraftRules, cp.CombatRevision)) return null;
                return cp;
            }
            catch { return null; }
        }
        public void SaveLastDefeatSnapshot(EndlessCheckpoint cp)
        {
            if (cp == null) return;
            string payload = JsonUtility.ToJson(cp);
            write(Prefix + "last_defeat_snap", JsonUtility.ToJson(new RecordEnvelope { Payload = payload, Checksum = Checksum(payload) }));
            save();
        }
    }
}

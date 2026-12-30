using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace YanyiSandpan.Domain
{
    public interface ITelemetrySink
    {
        void AppendLine(string jsonLine);
    }

    public sealed class NullTelemetrySink : ITelemetrySink
    {
        public static readonly NullTelemetrySink Instance = new NullTelemetrySink();
        public void AppendLine(string jsonLine) { }
    }

    public sealed class MemoryTelemetrySink : ITelemetrySink
    {
        public readonly List<string> Lines = new List<string>();
        public void AppendLine(string jsonLine) { Lines.Add(jsonLine); }
    }

    // 轻量离线 JSONL 体验埋点追踪器（纯 C# 5，无反射、无网络请求）。
    public sealed class TelemetryTracker
    {
        private readonly ITelemetrySink sink;
        private readonly Func<double> clockSeconds;
        private double lastDefeatAtSec = -1.0;
        private bool firstAwakenLogged;
        private int currentRunId;

        public TelemetryTracker(ITelemetrySink sink, Func<double> clockSeconds = null)
        {
            this.sink = sink ?? NullTelemetrySink.Instance;
            this.clockSeconds = clockSeconds ?? DefaultClockSeconds;
        }

        private static double DefaultClockSeconds()
        {
            DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return (DateTime.UtcNow - epoch).TotalSeconds;
        }

        public void RecordSessionStart(string mode, string levelOrConfig, int rulesVersion, int combatRevision, int seed, int runId = 0)
        {
            double now = clockSeconds();
            firstAwakenLogged = false;
            currentRunId = runId;
            var sb = new StringBuilder(176);
            sb.Append("{\"ev\":\"session_start\",\"ts\":").Append(FormatDouble(now));
            sb.Append(",\"runId\":").Append(currentRunId.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"mode\":\"").Append(EscapeJson(mode)).Append("\"");
            sb.Append(",\"config\":\"").Append(EscapeJson(levelOrConfig)).Append("\"");
            sb.Append(",\"rules\":").Append(rulesVersion.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"rev\":").Append(combatRevision.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"seed\":").Append(seed.ToString(CultureInfo.InvariantCulture)).Append("}");
            sink.AppendLine(sb.ToString());

            if (lastDefeatAtSec >= 0.0)
            {
                double delta = now - lastDefeatAtSec;
                lastDefeatAtSec = -1.0;
                if (delta >= 0.0 && delta <= 60.0)
                {
                    var rs = new StringBuilder(144);
                    rs.Append("{\"ev\":\"quick_restart\",\"ts\":").Append(FormatDouble(now));
                    rs.Append(",\"runId\":").Append(currentRunId.ToString(CultureInfo.InvariantCulture));
                    rs.Append(",\"mode\":\"").Append(EscapeJson(mode)).Append("\"");
                    rs.Append(",\"secondsSinceDefeat\":").Append(FormatDouble(delta)).Append("}");
                    sink.AppendLine(rs.ToString());
                }
            }
        }

        public void RecordSessionResume(string mode, string levelOrConfig, int rulesVersion, int combatRevision, int seed, int runId, int wave, bool alreadyAwakened)
        {
            double now = clockSeconds();
            currentRunId = runId;
            firstAwakenLogged = alreadyAwakened;
            var sb = new StringBuilder(192);
            sb.Append("{\"ev\":\"session_resume\",\"ts\":").Append(FormatDouble(now));
            sb.Append(",\"runId\":").Append(currentRunId.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"mode\":\"").Append(EscapeJson(mode)).Append("\"");
            sb.Append(",\"config\":\"").Append(EscapeJson(levelOrConfig)).Append("\"");
            sb.Append(",\"rules\":").Append(rulesVersion.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"rev\":").Append(combatRevision.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"seed\":").Append(seed.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"wave\":").Append(wave.ToString(CultureInfo.InvariantCulture)).Append("}");
            sink.AppendLine(sb.ToString());
        }

        public void RecordWaveClear(string mode, int wave, int castleHealth, float elapsedSec, int rosterCount, int funds)
        {
            double now = clockSeconds();
            var sb = new StringBuilder(176);
            sb.Append("{\"ev\":\"wave_clear\",\"ts\":").Append(FormatDouble(now));
            sb.Append(",\"runId\":").Append(currentRunId.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"mode\":\"").Append(EscapeJson(mode)).Append("\"");
            sb.Append(",\"wave\":").Append(wave.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"castle\":").Append(castleHealth.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"elapsed\":").Append(FormatDouble(elapsedSec));
            sb.Append(",\"roster\":").Append(rosterCount.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"funds\":").Append(funds.ToString(CultureInfo.InvariantCulture)).Append("}");
            sink.AppendLine(sb.ToString());
        }

        public void RecordFirstAwaken(string heroId, int route, int wave, float elapsedSec)
        {
            if (firstAwakenLogged) return;
            firstAwakenLogged = true;
            double now = clockSeconds();
            var sb = new StringBuilder(160);
            sb.Append("{\"ev\":\"first_awaken\",\"ts\":").Append(FormatDouble(now));
            sb.Append(",\"runId\":").Append(currentRunId.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"hero\":\"").Append(EscapeJson(heroId)).Append("\"");
            sb.Append(",\"route\":").Append(route.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"wave\":").Append(wave.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"elapsed\":").Append(FormatDouble(elapsedSec)).Append("}");
            sink.AppendLine(sb.ToString());
        }

        public void RecordRunEnd(string mode, string outcome, int wave, int castleHealth, float elapsedSec,
            int kills, int manualFocusCount, int lastStandWave, bool resumedSegment = false)
        {
            double now = clockSeconds();
            var sb = new StringBuilder(224);
            sb.Append("{\"ev\":\"run_end\",\"ts\":").Append(FormatDouble(now));
            sb.Append(",\"runId\":").Append(currentRunId.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"mode\":\"").Append(EscapeJson(mode)).Append("\"");
            sb.Append(",\"outcome\":\"").Append(EscapeJson(outcome)).Append("\"");
            sb.Append(",\"wave\":").Append(wave.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"castle\":").Append(castleHealth.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"elapsed\":").Append(FormatDouble(elapsedSec));
            sb.Append(",\"kills\":").Append(kills.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"manualFocus\":").Append(manualFocusCount.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"manualFocusScope\":\"").Append(resumedSegment ? "segment" : "full").Append("\"");
            sb.Append(",\"lastStandWave\":").Append(lastStandWave.ToString(CultureInfo.InvariantCulture)).Append("}");
            sink.AppendLine(sb.ToString());

            if (string.Equals(outcome, "defeat", StringComparison.Ordinal))
                lastDefeatAtSec = now;
        }

        private static string FormatDouble(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string EscapeJson(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            var sb = new StringBuilder(input.Length + 8);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                switch (c)
                {
                    case '\"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}

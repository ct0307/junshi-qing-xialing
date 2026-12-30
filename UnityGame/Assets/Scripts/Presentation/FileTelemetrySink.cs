using System;
using System.IO;
using System.Text;
using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 有容量上限的离线 JSONL 埋点落盘：单文件上限 512 KB，轮转保留 1 份备份，总占用 <= 1 MB。
    public sealed class FileTelemetrySink : ITelemetrySink
    {
        public const long MaxBytes = 512 * 1024;
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        public static readonly FileTelemetrySink Shared = new FileTelemetrySink();

        private readonly object gate = new object();

        public string ActivePath
        {
            get { return Path.Combine(Application.persistentDataPath, "telemetry-v1.jsonl"); }
        }

        public string BackupPath
        {
            get { return Path.Combine(Application.persistentDataPath, "telemetry-v1.prev.jsonl"); }
        }

        public void AppendLine(string jsonLine)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(jsonLine)) return;
            string payload = jsonLine + "\n";
            int lineBytes = Utf8NoBom.GetByteCount(payload);
            if (lineBytes > MaxBytes) return;
            lock (gate)
            {
                try
                {
                    string path = ActivePath;
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);
                    long currentBytes = File.Exists(path) ? new FileInfo(path).Length : 0L;
                    if (currentBytes > 0L && currentBytes + lineBytes > MaxBytes)
                    {
                        string backup = BackupPath;
                        if (File.Exists(backup)) File.Delete(backup);
                        File.Move(path, backup);
                    }
                    File.AppendAllText(path, payload, Utf8NoBom);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("离线埋点写入失败：" + ex.Message);
                }
            }
        }
    }
}

using System;
using System.IO;
using UnityEngine;

// 统一将 UI 自动化验收截图写入可滚动覆写的临时目录，避免持续向 docs/ui/ 堆积未跟踪 PNG 或覆盖历史基线。
public static class UiCheckOutput
{
    public static string Prepare(string suite)
    {
        if (string.IsNullOrEmpty(suite))
            throw new ArgumentException("验收套件名不能为空", "suite");
        string trimmed = suite.Trim();
        if (trimmed.Length == 0 || trimmed == "." || trimmed == ".." ||
            trimmed.Contains("/") || trimmed.Contains("\\") || trimmed.Contains(".."))
            throw new ArgumentException("验收套件名必须为单级目录名：" + suite, "suite");

        string env = Environment.GetEnvironmentVariable("YANYI_UI_CHECK_ROOT");
        string root = string.IsNullOrEmpty(env)
            ? Path.GetFullPath(Path.Combine(Application.dataPath, "../../.planning/latest-ui"))
            : Path.GetFullPath(env);
        Directory.CreateDirectory(root);

        string dir = Path.GetFullPath(Path.Combine(root, trimmed));
        string normalizedRoot = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string parent = Path.GetDirectoryName(dir);
        string normalizedParent = string.IsNullOrEmpty(parent)
            ? string.Empty
            : parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!string.Equals(normalizedParent, normalizedRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("安全守卫：拒绝清空根目录之外的目录 " + dir);

        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        return dir;
    }
}

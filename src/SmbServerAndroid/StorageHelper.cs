using Android.Content;
using Android.OS;
using System.Text;

namespace SmbServerAndroid;

/// <summary>存储路径解析、可用卷枚举与可访问性诊断。</summary>
public static class StorageHelper
{
    public sealed class Volume
    {
        public string Label = "";
        public string Path = "";
        public override string ToString() => $"{Label}  ({Path})";
    }

    /// <summary>
    /// 把 SAF 返回的 content:// 树 URI 转成真实文件系统路径。
    /// 支持 primary / home 及任意可移动卷 ID（如 FC77-447F）。
    /// </summary>
    public static string UriToPath(Android.Net.Uri? uri)
    {
        if (uri == null) return "";
        var s = uri.ToString() ?? "";
        if (!s.StartsWith("content://", StringComparison.OrdinalIgnoreCase)) return s;

        // 形如 .../tree/primary%3AEst%2FShare 或 .../document/FC77-447F%3ADir
        foreach (var marker in new[] { "/tree/", "/document/" })
        {
            var idx = s.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) continue;

            var seg = Uri.UnescapeDataString(s.Substring(idx + marker.Length));
            // 去掉可能的尾部子文档（/document/ 形式里可能有两级）
            var colon = seg.IndexOf(':');
            if (colon < 0) colon = seg.IndexOf('：');
            if (colon < 0) continue;

            var volume = seg.Substring(0, colon);
            var rel = seg.Substring(colon + 1).Trim('/');

            var root = VolumeRoot(volume);
            if (root.Length == 0) continue;
            return rel.Length == 0 ? root : Path.Combine(root, rel);
        }
        return s; // 无法解析则原样返回，由诊断给出提示
    }

    /// <summary>卷 ID → 卷根路径。</summary>
    public static string VolumeRoot(string volumeId)
    {
        if (volumeId.Equals("primary", StringComparison.OrdinalIgnoreCase))
            return "/storage/emulated/0";
        if (volumeId.Equals("home", StringComparison.OrdinalIgnoreCase))
            return "/storage/emulated/0/Documents";
        if (volumeId.Length == 0) return "";
        return "/storage/" + volumeId;
    }

    /// <summary>枚举本机所有可用的存储卷（内部存储、SD 卡、U 盘等）。</summary>
    public static List<Volume> ListVolumes(Context ctx)
    {
        var list = new List<Volume>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string label, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            var norm = path.TrimEnd('/');
            if (norm.Length == 0) return;
            if (!seen.Add(norm)) return;
            list.Add(new Volume { Label = label, Path = norm });
        }

        Add("内部存储", "/storage/emulated/0");
        Add("内部存储(旧路径)", "/sdcard");

        // 通过应用外部目录反推所有物理卷根：/storage/XXXX/Android/data/<pkg>/files
        try
        {
            var dirs = ctx.GetExternalFilesDirs(null) ?? Array.Empty<Java.IO.File?>();
            foreach (var d in dirs)
            {
                var p = d?.AbsolutePath;
                if (string.IsNullOrEmpty(p)) continue;
                var i = p.IndexOf("/Android/data/", StringComparison.OrdinalIgnoreCase);
                var volRoot = i > 0 ? p.Substring(0, i) : p;
                if (volRoot.StartsWith("/storage/emulated", StringComparison.OrdinalIgnoreCase)) continue;
                var name = volRoot.StartsWith("/storage/", StringComparison.OrdinalIgnoreCase)
                    ? "外部存储 " + volRoot.Substring("/storage/".Length)
                    : "外部存储";
                Add(name, volRoot);
            }
        }
        catch { }

        // 兜底：直接扫描 /storage 下的卷目录
        try
        {
            if (Directory.Exists("/storage"))
            {
                foreach (var d in Directory.GetDirectories("/storage"))
                {
                    var leaf = Path.GetFileName(d);
                    if (leaf.Equals("emulated", StringComparison.OrdinalIgnoreCase)) continue;
                    if (leaf.Equals("self", StringComparison.OrdinalIgnoreCase)) continue;
                    Add("外部存储 " + leaf, d);
                }
            }
        }
        catch { }

        return list;
    }

    /// <summary>诊断一个路径是否可作为共享根目录，返回 null 表示可用。</summary>
    public static string? Diagnose(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "尚未选择共享目录";

        if (path.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            return "该系统选择器返回的是 content:// 地址，无法直接当目录使用。请改用下方“存储位置”列表选择，或点“通过系统选择器选目录”后由本应用自动转换。";

        if (!Directory.Exists(path))
        {
            if (File.Exists(path)) return "所选路径是文件而不是文件夹";
            var parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                return $"目录不存在：{path}\n（父目录存在，请检查是否已卸载存储或被删除）";
            return $"目录不存在：{path}";
        }

        // 可读性探测
        try
        {
            using var e = Directory.EnumerateFileSystemEntries(path).GetEnumerator();
            e.MoveNext();  // 触发一次实际访问，暴露权限问题
        }
        catch (UnauthorizedAccessException)
        {
            return $"没有访问权限：{path}\n请在系统设置中给予“所有文件访问”权限，或改用其它目录。";
        }
        catch (IOException ex)
        {
            return $"无法读取目录：{path}\n{ex.Message}";
        }
        catch (Exception ex)
        {
            return $"无法读取目录：{path}\n{ex.Message}";
        }
        return null;
    }

    /// <summary>是否具备“所有文件访问”（Android 11+）。</summary>
    public static bool HasAllFilesAccess()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.R) return false;
        try { return Android.OS.Environment.IsExternalStorageManager; }
        catch { return false; }
    }

    /// <summary>测试目录是否可写（会创建并删除一个临时文件）。</summary>
    public static bool ProbeWritable(string path)
    {
        try
        {
            if (!Directory.Exists(path)) return false;
            var probe = Path.Combine(path, ".smb_write_probe.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }
}

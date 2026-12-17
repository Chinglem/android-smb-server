using System.Diagnostics;
using System.Text;

namespace SmbServerAndroid;

/// <summary>
/// root 权限管理：检测 su、申请授权，并通过 iptables 把 445 端口流量
/// 重定向到应用实际监听的高位端口（非 root 应用无法直接绑定 &lt;1024）。
/// </summary>
public static class RootHelper
{
    private static bool? _hasRoot;

    /// <summary>su 是否可用（不弹窗，仅探测）。</summary>
    public static bool IsRootAvailable()
    {
        if (_hasRoot.HasValue) return _hasRoot.Value;
        _hasRoot = FindSu() != null;
        return _hasRoot.Value;
    }

    private static string? FindSu()
    {
        foreach (var p in new[]
                 {
                     "su", "/system/bin/su", "/system/xbin/su", "/sbin/su",
                     "/su/bin/su", "/debug_ramdisk/su", "/data/local/xbin/su",
                     "/data/local/bin/su", "/magisk/.core/bin/su"
                 })
        {
            try
            {
                if (p == "su")
                {
                    var r = Run("which su", 3000);
                    if (r.exit == 0 && r.output.Trim().Length > 0) return r.output.Trim();
                }
                else if (File.Exists(p))
                {
                    return p;
                }
            }
            catch { }
        }
        return null;
    }

    /// <summary>申请 root（会触发 Magisk/SuperSU 授权弹窗）。</summary>
    public static bool RequestRoot(out string message)
    {
        var su = FindSu();
        if (su == null)
        {
            message = "未检测到 root（找不到 su）。设备需要已 root 并授予本应用权限。";
            _hasRoot = false;
            return false;
        }

        var r = Run($"{su} -c id", 30000);
        var ok = r.exit == 0 && r.output.Contains("uid=0");
        _hasRoot = ok;
        message = ok
            ? "已获得 root 权限"
            : "未获得 root 权限：" + (string.IsNullOrWhiteSpace(r.output) ? r.error : r.output).Trim();
        return ok;
    }

    /// <summary>
    /// 开启 445 端口支持：把 445 的入站流量重定向到 appPort。
    /// </summary>
    public static bool EnablePort445(int appPort, out string message)
    {
        if (!IsRootAvailable() || !RequestRoot(out _))
        {
            message = "需要 root 权限才能使用 445 端口";
            return false;
        }

        // 先清理旧规则，避免重复/冲突
        ClearAll445Rules();

        var cmds = new List<string>();
        foreach (var chain in new[] { "PREROUTING", "OUTPUT" })
        {
            // iptables（legacy）与 iptables-nft 都兼容该语法
            cmds.Add($"iptables -t nat -A {chain} -p tcp --dport 445 -j REDIRECT --to-ports {appPort}");
        }

        var sb = new StringBuilder();
        bool allOk = true;
        foreach (var c in cmds)
        {
            var r = Run($"su -c \"{c}\"", 15000);
            sb.AppendLine($"{c} -> exit={r.exit} {r.output.Trim()} {r.error.Trim()}");
            if (r.exit != 0) allOk = false;
        }

        Android.Util.Log.Info("SmbServer", "[ROOT445] " + sb);

        message = allOk
            ? $"445 端口已开启（转发到 {appPort}）"
            : "445 端口转发失败，请确认设备支持 iptables：\n" + sb.ToString().Trim();
        return allOk;
    }

    /// <summary>关闭 445 端口转发。</summary>
    public static bool DisablePort445(out string message)
    {
        if (!IsRootAvailable())
        {
            message = "未获得 root 权限";
            return false;
        }
        ClearAll445Rules();
        message = "已关闭 445 端口转发";
        return true;
    }

    /// <summary>
    /// 删除所有 445 重定向规则。
    /// 注意：iptables -D 要求规则完全匹配（含 --to-ports），
    /// 因此改用 --line-numbers 定位行号后按编号删除，可清理任意历史残留。
    /// </summary>
    public static void ClearAll445Rules()
    {
        if (!IsRootAvailable()) return;

        foreach (var chain in new[] { "PREROUTING", "OUTPUT" })
        {
            for (int i = 0; i < 8; i++)
            {
                var list = Run($"su -c \"iptables -t nat -L {chain} -n --line-numbers\"", 8000);
                if (list.exit != 0) break;

                string? target = list.output
                    .Split('\n')
                    .FirstOrDefault(l => l.Contains("dpt:445"));
                if (target == null) break;

                var numText = target.TrimStart().Split(' ').FirstOrDefault() ?? "";
                if (!int.TryParse(numText, out var num)) break;

                var del = Run($"su -c \"iptables -t nat -D {chain} {num}\"", 8000);
                Android.Util.Log.Info("SmbServer", $"[ROOT445] delete {chain} #{num} -> exit={del.exit}");
                if (del.exit != 0) break;
            }
        }
    }

    /// <summary>检查 445 规则是否已生效。</summary>
    public static bool IsPort445Active(out string detail)
    {
        detail = "";
        if (!IsRootAvailable()) return false;
        var r = Run("su -c \"iptables -t nat -L PREROUTING -n\"", 10000);
        detail = r.output;
        return r.exit == 0 && r.output.Contains("dpt:445");
    }

    private static (int exit, string output, string error) Run(string cmd, int timeoutMs)
    {
        try
        {
            var psi = new ProcessStartInfo("/system/bin/sh", new[] { "-c", cmd })
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var p = Process.Start(psi)!;
            var output = p.StandardOutput.ReadToEnd();
            var error = p.StandardError.ReadToEnd();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(); } catch { }
                return (-1, output, error + " (timeout)");
            }
            return (p.ExitCode, output, error);
        }
        catch (Exception ex)
        {
            return (-1, "", ex.Message);
        }
    }
}

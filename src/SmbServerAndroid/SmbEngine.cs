using System.Net;
using System.Reflection;
using SMBLibrary;
using SMBLibrary.Authentication.GSSAPI;
using SMBLibrary.Authentication.NTLM;
using SMBLibrary.Server;

namespace SmbServerAndroid;

/// <summary>SMB 服务配置（与 Windows 版字段一致）。</summary>
public sealed class SmbConfig
{
    /// <summary>应用实际监听的端口（非 root 无法绑定 &lt;1024）。</summary>
    public int Port { get; set; } = 1445;
    /// <summary>对外使用 445：由 root 将 445 流量转发到 Port。</summary>
    public bool UsePort445 { get; set; }
    public string Username { get; set; } = "smbuser";
    public string Password { get; set; } = "smbpass";
    public string SharePath { get; set; } = "";
    public string ShareName { get; set; } = "share";
    public bool EnableSmb1 { get; set; } = false;
    public bool EnableSmb2 { get; set; } = true;
    public bool EnableSmb3 { get; set; } = true;

    /// <summary>客户端应连接的端口。</summary>
    public int PublicPort => UsePort445 ? 445 : Port;
}

/// <summary>管理 SMBLibrary 服务器的启动/停止。</summary>
public sealed class SmbEngine
{
    private SMBLibrary.Server.SMBServer? _server;
    private readonly object _lock = new();
    public bool IsRunning { get; private set; }
    public string LastError { get; private set; } = "";
    public SmbConfig? ActiveConfig { get; private set; }
    /// <summary>共享目录是否只读（系统限制写入时自动降级）。</summary>
    public bool IsReadOnly { get; private set; }
    /// <summary>445 端口转发是否已生效。</summary>
    public bool Port445Active { get; private set; }
    public string Port445Detail { get; private set; } = "";

    public bool Start(SmbConfig cfg)
    {
        lock (_lock)
        {
            StopNoLock();
            LastError = "";
            try
            {
                if (string.IsNullOrWhiteSpace(cfg.SharePath))
                {
                    // 未选择时回退到应用私有共享目录，开箱即用
                    var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "share");
                    Directory.CreateDirectory(fallback);
                    cfg.SharePath = fallback;
                }
                // 兼容误填入的 SAF URI
                if (cfg.SharePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
                    cfg.SharePath = StorageHelper.UriToPath(Android.Net.Uri.Parse(cfg.SharePath)!);

                var diag = StorageHelper.Diagnose(cfg.SharePath);
                if (diag != null)
                    throw new DirectoryNotFoundException(diag);
                if (cfg.Port < 1 || cfg.Port > 65535)
                    throw new ArgumentOutOfRangeException(nameof(cfg.Port), "端口须在 1-65535");

                // 445 不能由普通应用直接绑定：改为监听高位端口 + root 转发
                if (cfg.Port == 445)
                {
                    if (!cfg.UsePort445)
                        throw new ArgumentException("445 端口需要开启 root 转发（勾选“使用 445 端口”）");
                    cfg.Port = 1445;
                }

                // 直接以委托实现账号密码校验（大小写不敏感用户名）
                string GetUserPassword(string accountName)
                    => string.Equals(accountName, cfg.Username, StringComparison.OrdinalIgnoreCase)
                        ? cfg.Password : null!;
                var auth = new IndependentNTLMAuthenticationProvider(GetUserPassword);
                var security = new GSSProvider(auth);

                var shares = new SMBShareCollection();
                // 先探测可写性，只读时以降级模式构造文件系统
                bool writable = ProbeWritable(cfg.SharePath);
                var store = new AndroidFileStore(cfg.SharePath, readOnly: !writable);
                var share = new FileSystemShare(cfg.ShareName, store);
                shares.Add(share);

                var server = new SMBLibrary.Server.SMBServer(shares, security);
                server.LogEntryAdded += (_, e) =>
                {
                    try { Android.Util.Log.Debug("SmbServer", $"[SMB] {e.Message}"); } catch { }
                };

                // 自定义端口：反射调用 protected internal Start(IPAddress, transport, int port, ...)
                var method = typeof(SMBLibrary.Server.SMBServer).GetMethod("Start",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(IPAddress), typeof(SMBTransportType), typeof(int), typeof(bool), typeof(bool), typeof(bool), typeof(TimeSpan?) },
                    null);
                if (method == null)
                    throw new InvalidOperationException("当前 SMBLibrary 版本不支持自定义端口");

                method.Invoke(server, new object?[]
                {
                    IPAddress.Any, SMBTransportType.DirectTCPTransport, cfg.Port,
                    cfg.EnableSmb1, cfg.EnableSmb2, cfg.EnableSmb3, null
                });

                _server = server;
                ActiveConfig = cfg;
                IsRunning = true;
                IsReadOnly = !writable;

                // root 可用时建立 445 → 实际端口的转发
                if (cfg.UsePort445)
                {
                    Port445Active = RootHelper.EnablePort445(cfg.Port, out var msg445);
                    Port445Detail = msg445;
                    Android.Util.Log.Info("SmbServer", "[ROOT445] " + msg445);
                }
                else
                {
                    Port445Active = false;
                    Port445Detail = "";
                }
                return true;
            }
            catch (Exception ex)
            {
                LastError = Unwrap(ex);
                IsRunning = false;
                _server = null;
                return false;
            }
        }
    }

    public void Stop()
    {
        lock (_lock) StopNoLock();
    }

    private void StopNoLock()
    {
        if (_server != null)
        {
            try { _server.Stop(); } catch { }
            _server = null;
        }
        // 停止时清掉 445 转发，避免残留规则
        if (Port445Active || (ActiveConfig?.UsePort445 ?? false))
        {
            try { RootHelper.ClearAll445Rules(); } catch { }
        }
        Port445Active = false;
        Port445Detail = "";
        IsRunning = false;
    }

    private static string Unwrap(Exception ex)
    {
        if (ex is TargetInvocationException tie && tie.InnerException != null) return tie.InnerException.Message;
        return ex.Message;
    }

    /// <summary>探测共享目录是否可写；同时把可读内容写入日志便于排查。</summary>
    private static bool ProbeWritable(string root)
    {
        try
        {
            var names = Directory.GetFileSystemEntries(root)
                .Select(Path.GetFileName)
                .Take(10)
                .ToList();
            Android.Util.Log.Info("SmbServer",
                $"[SELFTEST] read OK, {names.Count} entries: {string.Join(", ", names)}");
        }
        catch (Exception ex)
        {
            Android.Util.Log.Warn("SmbServer", "[SELFTEST] read FAILED: " + ex.GetType().Name + " " + ex.Message);
            return false;
        }

        try
        {
            var probe = Path.Combine(root, ".smb_selftest.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            Android.Util.Log.Info("SmbServer", "[SELFTEST] write OK (读写共享)");
            return true;
        }
        catch (Exception ex)
        {
            Android.Util.Log.Warn("SmbServer",
                "[SELFTEST] write FAILED, 降级为只读共享: " + ex.GetType().Name + " " + ex.Message);
            return false;
        }
    }
}

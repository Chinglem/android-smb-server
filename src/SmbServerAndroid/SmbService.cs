using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.App;

namespace SmbServerAndroid;

/// <summary>前台服务：在后台维持 SMB 服务器运行。</summary>
[Service(Exported = false, ForegroundServiceType = Android.Content.PM.ForegroundService.TypeDataSync)]
public sealed class SmbService : Service
{
    public const string ActionStart = "com.fanbianyi.smbserver.START";
    public const string ActionStop = "com.fanbianyi.smbserver.STOP";
    public const string ActionState = "com.fanbianyi.smbserver.STATE";
    private const string ActionBoot = "com.fanbianyi.smbserver.BOOT";
    private const int MaxRetries = 12;
    private readonly Handler _handler = new(Looper.MainLooper!);
    private Action? _retry;
    private static SmbService? _waiting;

    public const string ChannelId = "smb_server_channel";
    private const int NotifyId = 1001;

    private static SmbEngine? _engine;
    public static SmbEngine Engine => _engine ??= new SmbEngine();

    public override IBinder? OnBind(Intent? intent) => null;

    public static bool RequestStart(Context context, bool fromBoot)
    {
        var intent = new Intent(context, typeof(SmbService));
        intent.SetAction(fromBoot ? ActionBoot : ActionStart);
        try
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
                context.StartForegroundService(intent);
            else
                context.StartService(intent);
            return true;
        }
        catch (Exception ex)
        {
            new ConfigStore(context).StartupError = ex.Message;
            Android.Util.Log.Error("SmbServer", $"Cannot request service start: {ex.Message}");
            return false;
        }
    }

    // All commands and retry callbacks run on the main looper.
    public static void CancelPendingBoot() => _waiting?.StopCurrent();

    private void CancelRetry()
    {
        if (_retry != null) _handler.RemoveCallbacks(_retry);
        _retry = null;
        if (_waiting == this) _waiting = null;
    }

    private void StopCurrent()
    {
        CancelRetry();
        if (Engine.IsRunning) Engine.Stop();
        if (Build.VERSION.SdkInt >= BuildVersionCodes.N)
            StopForeground(StopForegroundFlags.Remove);
        else
            StopForeground(true);
        StopSelf();
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        Loc.Load(this);
        var action = intent?.Action;
        if (action == ActionStop)
        {
            StopCurrent();
            return StartCommandResult.NotSticky;
        }
        if (action == ActionBoot && Engine.IsRunning) return StartCommandResult.Sticky;
        CancelRetry();
        if (action != ActionStart && action != ActionBoot && intent != null)
        {
            if (!Engine.IsRunning) StopSelf();
            return StartCommandResult.NotSticky;
        }

        // Promote first, before any storage probes or root operations.
        try
        {
            StartAsForeground(Loc.T("starting"));
        }
        catch (Exception ex)
        {
            ReportFailure(ex.Message);
            return StartCommandResult.NotSticky;
        }

        // A null intent is Android restoring a previously running sticky service.
        StartSaved(action == ActionBoot, 0);
        return Engine.IsRunning ? StartCommandResult.Sticky : StartCommandResult.NotSticky;
    }

    private void StartSaved(bool fromBoot, int attempt)
    {
        CancelRetry();
        var store = new ConfigStore(this);
        var cfg = store.Load();
        if (fromBoot)
        {
            if (!store.AutoStartOnBoot)
            {
                StopCurrent();
                return;
            }
            if (string.IsNullOrWhiteSpace(cfg.SharePath))
            {
                ReportFailure(Loc.T("boot_missing"));
                return;
            }
            // Removable storage can mount later than the first user unlock.
            if (attempt < MaxRetries && StorageHelper.Diagnose(cfg.SharePath) != null)
            {
                StartAsForeground(Loc.T("boot_wait"));
                _waiting = this;
                _retry = () => StartSaved(true, attempt + 1);
                _handler.PostDelayed(_retry, 5000);
                return;
            }
        }

        if (!Engine.Start(cfg))
        {
            ReportFailure(Engine.LastError);
            return;
        }
        // The engine may have resolved the private fallback directory on manual start.
        if (!fromBoot) store.Save(cfg);
        store.StartupError = "";
        StartAsForeground();
        if (!cfg.UsePort445) RootHelper.ClearAll445Rules();
        if (fromBoot) Android.Util.Log.Info("SmbBoot", "SMB server started after boot");
    }

    private void ReportFailure(string message)
    {
        new ConfigStore(this).StartupError = message;
        Android.Util.Log.Error("SmbServer", $"Service startup failed: {message}");
        StopCurrent();
    }

    public override void OnDestroy()
    {
        CancelRetry();
        try
        {
            Engine.Stop();
            RootHelper.ClearAll445Rules();
        }
        catch { }
        base.OnDestroy();
    }

    private void StartAsForeground(string? pending = null)
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
        {
            var channel = new NotificationChannel(ChannelId, Loc.T("app_title"), NotificationImportance.Low)
            {
                Description = Loc.IsZh ? "SMB 服务器运行状态" : "SMB server status"
            };
            var nm = (NotificationManager?)GetSystemService(NotificationService);
            nm?.CreateNotificationChannel(channel);
        }

        var portText = Engine.ActiveConfig?.PublicPort ?? 0;
        var builder = new NotificationCompat.Builder(this, ChannelId)
            .SetSmallIcon(Android.Resource.Drawable.IcDialogInfo)
            .SetContentTitle(pending != null ? Loc.T("app_title") :
                (Loc.IsZh ? "SMB 服务器运行中" : "SMB Server Running"))
            .SetContentText(pending ?? Loc.T("ip_port", portText))
            .SetOngoing(true)
            .SetPriority(NotificationCompat.PriorityLow);

        if (Build.VERSION.SdkInt >= BuildVersionCodes.UpsideDownCake) // API 34
            StartForeground(NotifyId, builder.Build(), Android.Content.PM.ForegroundService.TypeDataSync);
        else
            StartForeground(NotifyId, builder.Build());
    }
}

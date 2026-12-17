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
    public const string ExtraPort = "port";
    public const string ExtraUsername = "username";
    public const string ExtraPassword = "password";
    public const string ExtraSharePath = "sharePath";
    public const string ExtraShareName = "shareName";
    public const string ExtraSmb1 = "smb1";
    public const string ExtraSmb2 = "smb2";
    public const string ExtraSmb3 = "smb3";
    public const string ExtraUse445 = "use445";

    public const string ChannelId = "smb_server_channel";
    private const int NotifyId = 1001;

    private static SmbEngine? _engine;
    public static SmbEngine Engine => _engine ??= new SmbEngine();

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        Loc.Load(this);
        var action = intent?.Action;
        switch (action)
        {
            case ActionStart:
                var cfg = new SmbConfig
                {
                    Port = intent!.GetIntExtra(ExtraPort, 1445),
                    UsePort445 = intent.GetBooleanExtra(ExtraUse445, false),
                    Username = intent.GetStringExtra(ExtraUsername) ?? "smbuser",
                    Password = intent.GetStringExtra(ExtraPassword) ?? "smbpass",
                    SharePath = intent.GetStringExtra(ExtraSharePath) ?? "",
                    ShareName = intent.GetStringExtra(ExtraShareName) ?? "share",
                    EnableSmb1 = intent.GetBooleanExtra(ExtraSmb1, false),
                    EnableSmb2 = intent.GetBooleanExtra(ExtraSmb2, true),
                    EnableSmb3 = intent.GetBooleanExtra(ExtraSmb3, true),
                };
                Engine.Start(cfg);
                new ConfigStore(this).Save(cfg);
                StartAsForeground();
                // 未启用 445 时，清掉可能残留的历史转发规则
                if (!cfg.UsePort445) RootHelper.ClearAll445Rules();
                break;
            case ActionStop:
                Engine.Stop();
                StopForeground(StopForegroundFlags.Remove);
                StopSelf();
                break;
        }
        return StartCommandResult.Sticky;
    }

    public override void OnDestroy()
    {
        try
        {
            Engine.Stop();
            RootHelper.ClearAll445Rules();
        }
        catch { }
        base.OnDestroy();
    }

    private void StartAsForeground()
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
            .SetContentTitle(Loc.IsZh ? "SMB 服务器运行中" : "SMB Server Running")
            .SetContentText(Engine.IsRunning
                ? (Loc.IsZh ? $"端口 {portText}" : $"Port {portText}")
                : (Loc.IsZh ? "启动中" : "Starting"))
            .SetOngoing(true)
            .SetPriority(NotificationCompat.PriorityLow);

        if (Build.VERSION.SdkInt >= BuildVersionCodes.UpsideDownCake) // API 34
            StartForeground(NotifyId, builder.Build(), Android.Content.PM.ForegroundService.TypeDataSync);
        else
            StartForeground(NotifyId, builder.Build());
    }
}

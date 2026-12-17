using Android.App;
using Android.Content;
using Android.OS;

namespace SmbServerAndroid;

/// <summary>开机自启：用户已启动过一次且配置了自启时，开机后恢复 SMB 服务。</summary>
[BroadcastReceiver(Enabled = true, Exported = true, Permission = Android.Manifest.Permission.ReceiveBootCompleted)]
[IntentFilter(new[] { Intent.ActionBootCompleted, "android.intent.action.LOCKED_BOOT_COMPLETED" })]
public sealed class BootReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null) return;
        var action = intent?.Action;
        if (action != Intent.ActionBootCompleted && action != "android.intent.action.LOCKED_BOOT_COMPLETED")
            return;

        try
        {
            var cfg = new ConfigStore(context).Load();
            if (string.IsNullOrWhiteSpace(cfg.SharePath)) return; // 未配置过则不自动启动

            var svcIntent = new Intent(context, typeof(SmbService));
            svcIntent.SetAction(SmbService.ActionStart);
            svcIntent.PutExtra(SmbService.ExtraPort, cfg.Port);
            svcIntent.PutExtra(SmbService.ExtraUsername, cfg.Username);
            svcIntent.PutExtra(SmbService.ExtraPassword, cfg.Password);
            svcIntent.PutExtra(SmbService.ExtraSharePath, cfg.SharePath);
            svcIntent.PutExtra(SmbService.ExtraShareName, cfg.ShareName);
            svcIntent.PutExtra(SmbService.ExtraSmb1, cfg.EnableSmb1);
            svcIntent.PutExtra(SmbService.ExtraSmb2, cfg.EnableSmb2);
            svcIntent.PutExtra(SmbService.ExtraSmb3, cfg.EnableSmb3);

            if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
                context.StartForegroundService(svcIntent);
            else
                context.StartService(svcIntent);
        }
        catch { }
    }
}

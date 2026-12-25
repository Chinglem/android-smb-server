using Android.App;
using Android.Content;

namespace SmbServerAndroid;

// BOOT_COMPLETED arrives after unlock, when credentials and shared storage are available.
[BroadcastReceiver(Enabled = true, Exported = false)]
[IntentFilter(new[] { Intent.ActionBootCompleted })]
public sealed class BootReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null || intent?.Action != Intent.ActionBootCompleted) return;

        var store = new ConfigStore(context);
        if (!store.AutoStartOnBoot) return;
        if (string.IsNullOrWhiteSpace(store.Load().SharePath))
        {
            Loc.Load(context);
            store.StartupError = Loc.T("boot_missing");
            Android.Util.Log.Warn("SmbBoot", store.StartupError);
            return;
        }
        SmbService.RequestStart(context, true);
    }
}

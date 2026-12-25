using Android.Content;

namespace SmbServerAndroid;

/// <summary>用 SharedPreferences 持久化配置。</summary>
public sealed class ConfigStore
{
    private const string PREF = "smb_config";
    private readonly Context _ctx;

    public ConfigStore(Context ctx) => _ctx = ctx;

    private ISharedPreferences Prefs =>
        _ctx.GetSharedPreferences(PREF, FileCreationMode.Private)!;

    // Keep this preference separate so saving a running configuration never resets it.
    public bool AutoStartOnBoot
    {
        get => Prefs.GetBoolean("autoStartOnBoot", false);
        set => Prefs.Edit()!.PutBoolean("autoStartOnBoot", value)!.Apply();
    }

    public string StartupError
    {
        get => Prefs.GetString("startupError", "") ?? "";
        set => Prefs.Edit()!.PutString("startupError", value)!.Apply();
    }

    public SmbConfig Load()
    {
        var p = Prefs;
        return new SmbConfig
        {
            Port = p.GetInt("port", 1445),
            UsePort445 = p.GetBoolean("use445", false),
            Username = p.GetString("username", "smbuser") ?? "smbuser",
            Password = p.GetString("password", "smbpass") ?? "smbpass",
            SharePath = p.GetString("sharePath", "") ?? "",
            ShareName = p.GetString("shareName", "share") ?? "share",
            EnableSmb1 = p.GetBoolean("smb1", false),
            EnableSmb2 = p.GetBoolean("smb2", true),
            EnableSmb3 = p.GetBoolean("smb3", true),
        };
    }

    public void Save(SmbConfig cfg)
    {
        Prefs.Edit()
            .PutInt("port", cfg.Port)
            .PutBoolean("use445", cfg.UsePort445)
            .PutString("username", cfg.Username)
            .PutString("password", cfg.Password)
            .PutString("sharePath", cfg.SharePath)
            .PutString("shareName", cfg.ShareName)
            .PutBoolean("smb1", cfg.EnableSmb1)
            .PutBoolean("smb2", cfg.EnableSmb2)
            .PutBoolean("smb3", cfg.EnableSmb3)
            .Apply();
    }
}

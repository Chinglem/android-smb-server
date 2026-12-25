using Android.Content;

namespace SmbServerAndroid;

/// <summary>界面本地化：中文 / 英文切换，语言选择持久化到 SharedPreferences。</summary>
public static class Loc
{
    public const string Zh = "zh";
    public const string En = "en";

    private const string Pref = "smb_ui";
    private const string KeyLang = "lang";

    public static string Lang { get; private set; } = Zh;

    public static void Load(Context ctx)
    {
        var p = ctx.GetSharedPreferences(Pref, FileCreationMode.Private);
        Lang = p?.GetString(KeyLang, Zh) ?? Zh;
    }

    public static void Set(Context ctx, string lang)
    {
        Lang = lang == En ? En : Zh;
        var p = ctx.GetSharedPreferences(Pref, FileCreationMode.Private);
        // 用 Commit 同步落盘，确保 Recreate() 后的新 Activity 能立刻读到
        p?.Edit()?.PutString(KeyLang, Lang)?.Commit();
    }

    public static void Toggle(Context ctx) => Set(ctx, Lang == Zh ? En : Zh);

    public static bool IsZh => Lang == Zh;

    private static readonly Dictionary<string, (string zh, string en)> S = new()
    {
        // 通用
        ["app_title"] = ("SMB 服务器", "SMB Server"),
        ["author"] = ("作者：bdzdq", "Author: bdzdq"),
        ["lang_btn"] = ("EN", "中文"),
        ["ok"] = ("知道了", "OK"),
        ["cancel"] = ("取消", "Cancel"),

        // IP 卡片
        ["ip_caption"] = ("本机 IP 地址", "Device IP Address"),
        ["ip_getting"] = ("获取中…", "Detecting…"),
        ["ip_none"] = ("未连接网络", "No Network"),
        ["ip_none_hint"] = ("请先连接 WiFi 或开启热点", "Connect to WiFi or start a hotspot"),
        ["copy_addr"] = ("复制地址", "Copy Address"),
        ["refresh"] = ("刷新", "Refresh"),
        ["ip_port"] = ("端口 {0}", "Port {0}"),
        ["ip_others"] = ("其它地址：", "Other addresses:"),
        ["no_addr"] = ("当前没有可用地址", "No address available"),
        ["copied"] = ("已复制：{0}", "Copied: {0}"),

        // 状态
        ["status_stopped"] = ("状态：已停止 ⏹", "Status: Stopped ⏹"),
        ["status_running"] = ("状态：运行中 ✅", "Status: Running ✅"),
        ["status_running_ro"] = ("状态：运行中（只读共享）🔒", "Status: Running (read-only) 🔒"),
        ["detail_running"] = ("用户 {0} · 目录 {1}", "User {0} · Folder {1}"),
        ["detail_ro_note"] = ("只读共享：Android 系统限制了对可移动存储（SD 卡/U 盘）的写入。\n客户端可下载文件，但不能上传或删除。",
                              "Read-only: Android restricts writes to removable storage (SD card / USB).\nClients can download but cannot upload or delete."),
        ["last_error"] = ("上次错误：{0}", "Last error: {0}"),
        ["detail_445"] = ("445 端口已转发 → {0}", "Port 445 forwarded → {0}"),

        // 控制
        ["btn_start"] = ("▶ 启动服务器", "▶ Start Server"),
        ["btn_stop"] = ("⏹ 停止服务器", "⏹ Stop Server"),
        ["boot_start"] = ("开机自动启动 SMB 服务器", "Start SMB server on boot"),
        ["boot_hint"] = ("开关立即生效。设备重启并首次解锁后，使用已保存的配置启动。请允许系统自启动和后台运行。",
                         "The switch saves immediately. After reboot and first unlock, the server uses saved settings. Allow auto-start and background activity in system settings."),
        ["boot_save_hint"] = ("请先设置密码和共享目录，保存配置或启动一次服务器。", "Set a password and shared folder, then save settings or start the server once."),
        ["boot_wait"] = ("正在等待共享目录就绪…", "Waiting for the shared folder…"),
        ["boot_missing"] = ("开机自启需要已保存的共享目录。", "Save a shared folder for startup on boot."),
        ["starting"] = ("正在启动…", "Starting…"),
        ["stopped_toast"] = ("已停止", "Stopped"),

        // 配置
        ["sec_config"] = ("服务器配置", "Server Settings"),
        ["lbl_port"] = ("监听端口", "Port"),
        ["lbl_user"] = ("用户名", "Username"),
        ["lbl_pass"] = ("密码", "Password"),
        ["lbl_share_name"] = ("共享名", "Share Name"),
        ["btn_save"] = ("保存配置", "Save Settings"),
        ["saved"] = ("配置已保存", "Settings saved"),

        // 共享文件夹
        ["sec_share"] = ("共享文件夹", "Shared Folder"),
        ["share_hint"] = ("如 /storage/emulated/0/Download", "e.g. /storage/emulated/0/Download"),
        ["btn_saf"] = ("系统选择器", "System Picker"),
        ["btn_all_files"] = ("所有文件访问", "All Files Access"),
        ["vol_caption"] = ("存储位置（点击直接选用）：", "Storage (tap to select):"),
        ["vol_none"] = ("未发现可用存储卷", "No storage volume found"),
        ["vol_ok"] = ("已选用（可读写）：{0}", "Selected (read-write): {0}"),
        ["vol_ro"] = ("已选用（只读）：{0}\nAndroid 系统限制对可移动存储的写入，客户端只能下载不能上传。",
                      "Selected (read-only): {0}\nAndroid restricts writes to removable storage; clients can only download."),

        // 445 / root
        ["sec_root"] = ("445 端口（需要 root）", "Port 445 (requires root)"),
        ["chk_445"] = ("使用 445 端口（客户端兼容性最好）", "Use port 445 (best client compatibility)"),
        ["chk_445_hint"] = ("Android 不允许普通应用绑定 445。开启后由 root 把 445 流量转发到本应用端口。",
                            "Android forbids binding 445 for normal apps. With root, 445 traffic is redirected to this app."),
        ["btn_root"] = ("申请 root 权限", "Request Root"),
        ["root_checking"] = ("正在检测…", "Checking…"),
        ["root_none"] = ("未检测到 root", "No root detected"),
        ["root_ok"] = ("已获得 root 权限 ✅", "Root granted ✅"),
        ["root_fail"] = ("未获得 root 权限", "Root not granted"),
        ["root_required"] = ("需要 root 权限", "Root required"),
        ["root_need_msg"] = ("使用 445 端口需要 root 权限。\n\n请确保设备已 root（如 Magisk），然后点“申请 root 权限”并在弹窗中允许。",
                             "Port 445 requires root.\n\nMake sure the device is rooted (e.g. Magisk), then tap \"Request Root\" and allow the prompt."),
        ["root_ok_toast"] = ("已获得 root 权限", "Root granted"),
        ["root_fail_toast"] = ("未获得 root 权限：{0}", "Root not granted: {0}"),
        ["port445_on"] = ("445 端口已开启（转发到 {0}）", "Port 445 enabled (forwarding to {0})"),
        ["port445_off"] = ("445 端口转发已关闭", "Port 445 forwarding disabled"),
        ["port445_fail"] = ("445 端口转发失败：\n{0}", "Port 445 forwarding failed:\n{0}"),
        ["port445_active"] = ("445 已启用 → {0}", "445 active → {0}"),
        ["port445_inactive"] = ("445 未启用", "445 not enabled"),

        // 错误与权限
        ["err_share_unavailable"] = ("共享目录不可用", "Shared folder unavailable"),
        ["err_cannot_start"] = ("无法启动：{0}", "Cannot start: {0}"),
        ["perm_storage_title"] = ("需要存储访问权限", "Storage Permission Required"),
        ["perm_storage_msg"] = ("读取 SD 卡 / 内部存储目录需要“所有文件访问”权限。\n\n点击“去授权”后，在系统设置中为本应用打开该开关，返回即可自动启动。",
                                "Reading SD card / internal storage requires \"All files access\".\n\nTap \"Grant\" and enable it in system settings; the server will start automatically when you return."),
        ["perm_grant"] = ("去授权", "Grant"),
        ["perm_storage_ok"] = ("存储权限已授予", "Storage permission granted"),
        ["perm_storage_denied_title"] = ("未获得存储权限", "Storage Permission Denied"),
        ["perm_storage_denied_msg"] = ("没有存储权限无法读取 SD 卡或内部存储中的文件。\n可在“设置 → 应用 → SMB 服务器 → 权限”中手动开启。",
                                       "Without storage permission the app cannot read files on SD card or internal storage.\nEnable it in Settings → Apps → SMB Server → Permissions."),
        ["perm_all_files_ok"] = ("已拥有所有文件访问权限", "All files access already granted"),
        ["perm_low_version"] = ("当前系统版本较低，直接点下方“存储位置”选择目录即可。",
                                "This Android version is old; just pick a folder under \"Storage\" below."),
        ["saf_selected"] = ("已选用：{0}", "Selected: {0}"),
        ["saf_unavailable_title"] = ("该目录暂不可直接访问", "This folder is not directly accessible"),
        ["saf_unavailable_msg"] = ("{0}\n\n原始地址：{1}", "{0}\n\nOriginal URI: {1}"),

        // 网络类型
        ["kind_wifi"] = ("WiFi", "WiFi"),
        ["kind_eth"] = ("以太网", "Ethernet"),
        ["kind_hotspot"] = ("热点", "Hotspot"),
        ["kind_usb"] = ("USB 网络共享", "USB Tethering"),
        ["kind_vpn"] = ("VPN", "VPN"),
        ["kind_cell"] = ("移动数据", "Mobile Data"),
        ["kind_bt"] = ("蓝牙网络", "Bluetooth"),
        ["kind_other"] = ("其它", "Other"),
    };

    public static string T(string key)
    {
        if (!S.TryGetValue(key, out var v)) return key;
        return IsZh ? v.zh : v.en;
    }

    public static string T(string key, params object[] args)
    {
        var fmt = T(key);
        try { return string.Format(fmt, args); } catch { return fmt; }
    }
}

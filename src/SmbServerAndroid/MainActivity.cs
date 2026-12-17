using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Provider;
using Android.Text;
using Android.Views;
using Android.Widget;

namespace SmbServerAndroid;

[Activity(Label = "SMB Server", MainLauncher = true, Exported = true)]
public sealed class MainActivity : Activity
{
    private const int ReqOpenTree = 1001;
    private const int ReqNotif = 1002;
    private const int ReqManageStorage = 1003;
    private const int ReqStoragePerm = 1004;

    private bool _pendingStart;
    private bool _suppress445Event;

    private EditText _port = null!, _user = null!, _pass = null!, _shareName = null!, _sharePath = null!;
    private CheckBox _smb1 = null!, _smb2 = null!, _smb3 = null!, _use445 = null!;
    private TextView _status = null!, _detail = null!;
    private TextView _ipBig = null!, _ipMeta = null!, _ipOthers = null!, _unc = null!;
    private TextView _rootStatus = null!, _port445Hint = null!;
    private LinearLayout _volumes = null!;
    private ConfigStore _cfg = null!;

    private static string T(string k) => Loc.T(k);
    private static string T(string k, params object[] a) => Loc.T(k, a);

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Loc.Load(this);
        Title = Loc.T("app_title");
        _cfg = new ConfigStore(this);

        var scroll = new ScrollView(this);
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(24, 24, 24, 24);
        scroll.AddView(root);
        SetContentView(scroll);

        // ─── 标题行（含语言切换）───
        var titleRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        titleRow.SetGravity(GravityFlags.CenterVertical);
        var title = new TextView(this)
        {
            Text = T("app_title"), TextSize = 24, Typeface = Typeface.DefaultBold
        };
        titleRow.AddView(title, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        var langBtn = new Button(this) { Text = T("lang_btn") };
        langBtn.SetTextSize(Android.Util.ComplexUnitType.Sp, 12);
        titleRow.AddView(langBtn);
        root.AddView(titleRow);

        // ─── IP 卡片 ───
        var ipCard = new LinearLayout(this) { Orientation = Orientation.Vertical };
        ipCard.SetBackgroundColor(Color.ParseColor("#0D47A1"));
        ipCard.SetPadding(20, 18, 20, 18);
        root.AddView(ipCard, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        var ipCaption = new TextView(this) { Text = T("ip_caption"), TextSize = 13 };
        ipCaption.SetTextColor(Color.ParseColor("#90CAF9"));
        ipCard.AddView(ipCaption);

        _ipBig = new TextView(this) { Text = T("ip_getting"), TextSize = 34, Typeface = Typeface.DefaultBold };
        _ipBig.SetTextColor(Color.White);
        ipCard.AddView(_ipBig);

        _ipMeta = new TextView(this) { Text = "", TextSize = 13 };
        _ipMeta.SetTextColor(Color.ParseColor("#BBDEFB"));
        ipCard.AddView(_ipMeta);

        _unc = new TextView(this) { Text = "", TextSize = 15 };
        _unc.SetTextColor(Color.ParseColor("#FFEB3B"));
        _unc.SetPadding(0, 10, 0, 6);
        ipCard.AddView(_unc);

        _ipOthers = new TextView(this) { Text = "", TextSize = 12 };
        _ipOthers.SetTextColor(Color.ParseColor("#E3F2FD"));
        ipCard.AddView(_ipOthers);

        var ipBtnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var copyBtn = new Button(this) { Text = T("copy_addr") };
        var refreshBtn = new Button(this) { Text = T("refresh") };
        ipBtnRow.AddView(copyBtn, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        ipBtnRow.AddView(refreshBtn, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        ipCard.AddView(ipBtnRow);

        // ─── 状态 ───
        _status = new TextView(this) { TextSize = 19, Text = T("status_stopped") };
        root.AddView(_status);
        _detail = new TextView(this) { TextSize = 12 };
        root.AddView(_detail);

        var ctl = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var startBtn = new Button(this) { Text = T("btn_start") };
        var stopBtn = new Button(this) { Text = T("btn_stop") };
        ctl.AddView(startBtn, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        ctl.AddView(stopBtn, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        root.AddView(ctl);

        // ─── 配置 ───
        root.AddView(Section(T("sec_config")));
        _port = Field(root, T("lbl_port"), "1445", InputTypes.ClassNumber);
        _user = Field(root, T("lbl_user"), "smbuser");
        _pass = Field(root, T("lbl_pass"), "smbpass", InputTypes.ClassText | InputTypes.TextVariationPassword);
        _shareName = Field(root, T("lbl_share_name"), "share");

        // ─── 445 端口 / root ───
        root.AddView(Section(T("sec_root")));
        _use445 = new CheckBox(this) { Text = T("chk_445") };
        root.AddView(_use445);
        _port445Hint = new TextView(this) { TextSize = 12 };
        _port445Hint.SetTextColor(Color.ParseColor("#78909C"));
        _port445Hint.Text = T("chk_445_hint");
        root.AddView(_port445Hint);

        var rootRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        rootRow.SetGravity(GravityFlags.CenterVertical);
        var rootBtn = new Button(this) { Text = T("btn_root") };
        rootRow.AddView(rootBtn, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        _rootStatus = new TextView(this) { TextSize = 12 };
        _rootStatus.SetPadding(12, 0, 0, 0);
        rootRow.AddView(_rootStatus, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        root.AddView(rootRow);

        // ─── 共享文件夹 ───
        root.AddView(Section(T("sec_share")));
        _sharePath = new EditText(this) { Hint = T("share_hint") };
        root.AddView(_sharePath);

        var pathBtns = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var pickSafBtn = new Button(this) { Text = T("btn_saf") };
        var grantBtn = new Button(this) { Text = T("btn_all_files") };
        pathBtns.AddView(pickSafBtn, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        pathBtns.AddView(grantBtn, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        root.AddView(pathBtns);

        var volCaption = new TextView(this) { Text = T("vol_caption"), TextSize = 13 };
        volCaption.SetPadding(0, 12, 0, 4);
        root.AddView(volCaption);
        _volumes = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.AddView(_volumes);

        // ─── 协议 ───
        var protoRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _smb1 = new CheckBox(this) { Text = "SMB1" };
        _smb2 = new CheckBox(this) { Text = "SMB2" };
        _smb3 = new CheckBox(this) { Text = "SMB3" };
        protoRow.AddView(_smb1); protoRow.AddView(_smb2); protoRow.AddView(_smb3);
        root.AddView(protoRow);

        var saveBtn = new Button(this) { Text = T("btn_save") };
        root.AddView(saveBtn);

        // ─── 作者署名（底部灰色小字）───
        var author = new TextView(this)
        {
            Text = T("author"),
            TextSize = 12,
            Gravity = GravityFlags.Center,
        };
        author.SetTextColor(Color.ParseColor("#9E9E9E"));
        author.SetPadding(0, 24, 0, 8);
        root.AddView(author);

        // ─── 事件 ───
        startBtn.Click += (_, _) => StartServer();
        stopBtn.Click += (_, _) => StopServer();
        saveBtn.Click += (_, _) => { SaveConfig(); Toast.MakeText(this, T("saved"), ToastLength.Short)?.Show(); };
        grantBtn.Click += (_, _) => RequestManageStorage();
        pickSafBtn.Click += (_, _) => OpenTree();
        refreshBtn.Click += (_, _) => RefreshNetworkInfo();
        copyBtn.Click += (_, _) => CopyAddress();

        langBtn.Click += (_, _) =>
        {
            Loc.Toggle(this);
            Recreate();
        };

        rootBtn.Click += (_, _) => DoRequestRoot();

        _use445.CheckedChange += (_, e) =>
        {
            if (_suppress445Event) return;

            if (e.IsChecked)
            {
                if (!RootHelper.IsRootAvailable() && !RootHelper.RequestRoot(out var m))
                {
                    _suppress445Event = true;
                    _use445.Checked = false;
                    _suppress445Event = false;
                    ShowRootRequired(m);
                    return;
                }
                _port.Text = "445";
                _port.Enabled = false;
                UpdateRootStatus();
            }
            else
            {
                _port.Enabled = true;
                if (_port.Text == "445") _port.Text = "1445";
            }
            RefreshNetworkInfo();
        };

        _port.TextChanged += (_, _) => RefreshNetworkInfo();
        _shareName.TextChanged += (_, _) => RefreshNetworkInfo();

        LoadConfig();
        BuildVolumeButtons();
        UpdateRootStatus();
        RefreshNetworkInfo();
        RefreshStatus();
    }

    private TextView Section(string text)
    {
        var tv = new TextView(this) { Text = text, TextSize = 17 };
        tv.SetPadding(0, 18, 0, 4);
        return tv;
    }

    private EditText Field(LinearLayout root, string label, string hint, InputTypes? inputType = null)
    {
        root.AddView(new TextView(this) { Text = label, TextSize = 13 });
        var et = new EditText(this) { Hint = hint };
        if (inputType != null) et.InputType = inputType.Value;
        root.AddView(et);
        return et;
    }

    // ───────────────── root / 445 ─────────────────

    private void UpdateRootStatus()
    {
        if (RootHelper.IsRootAvailable())
        {
            _rootStatus.Text = T("root_ok");
            _rootStatus.SetTextColor(Color.ParseColor("#2E7D32"));
        }
        else
        {
            _rootStatus.Text = T("root_none");
            _rootStatus.SetTextColor(Color.ParseColor("#C62828"));
        }
    }

    private void DoRequestRoot()
    {
        _rootStatus.Text = T("root_checking");
        var ok = RootHelper.RequestRoot(out var msg);
        UpdateRootStatus();
        if (ok)
        {
            Toast.MakeText(this, T("root_ok"), ToastLength.Short)?.Show();
        }
        else
        {
            new AlertDialog.Builder(this)
                .SetTitle(T("root_required"))
                .SetMessage(T("root_need_msg") + "\n\n" + msg)
                .SetPositiveButton(T("ok"), (_, _) => { })
                .Show();
        }
    }

    private void ShowRootRequired(string detail)
    {
        new AlertDialog.Builder(this)
            .SetTitle(T("root_required"))
            .SetMessage(T("root_need_msg") + (string.IsNullOrWhiteSpace(detail) ? "" : "\n\n" + detail))
            .SetPositiveButton(T("ok"), (_, _) => { })
            .Show();
    }

    // ───────────────── 网络信息 ─────────────────

    private List<NetHelper.Addr> _addrs = new();

    /// <summary>对外端口：勾选 445 时为 445，否则取输入框。</summary>
    private int PublicPort()
    {
        if (_use445.Checked) return 445;
        return int.TryParse(_port.Text, out var p) ? p : 1445;
    }

    private void RefreshNetworkInfo()
    {
        _addrs = NetHelper.GetAddresses();
        int port = PublicPort();
        var share = string.IsNullOrWhiteSpace(_shareName.Text) ? "share" : _shareName.Text!.Trim();

        if (_addrs.Count == 0)
        {
            _ipBig.Text = T("ip_none");
            _ipMeta.Text = T("ip_none_hint");
            _unc.Text = "";
            _ipOthers.Text = "";
            return;
        }

        var primary = _addrs[0];
        _ipBig.Text = primary.Ip;
        _ipMeta.Text = $"{primary.Kind} · {T("ip_port", port)}";
        _unc.Text = NetHelper.UncPath(primary.Ip, port, share);

        var others = _addrs.Skip(1)
            .Select(a => $"{a.Ip}  ({a.Kind})")
            .ToList();
        _ipOthers.Text = others.Count > 0 ? T("ip_others") + "\n" + string.Join("\n", others) : "";
    }

    private void CopyAddress()
    {
        if (_addrs.Count == 0)
        {
            Toast.MakeText(this, T("no_addr"), ToastLength.Short)?.Show();
            return;
        }
        int port = PublicPort();
        var share = string.IsNullOrWhiteSpace(_shareName.Text) ? "share" : _shareName.Text!.Trim();
        var text = string.Join("\n", _addrs.Select(a => NetHelper.UncPath(a.Ip, port, share)));

        var cm = GetSystemService(ClipboardService) as Android.Content.ClipboardManager;
        if (cm != null) cm.Text = text;
        Toast.MakeText(this, T("copied", text.Split('\n')[0]), ToastLength.Short)?.Show();
    }

    // ───────────────── 存储位置 ─────────────────

    private void BuildVolumeButtons()
    {
        _volumes.RemoveAllViews();
        var vols = StorageHelper.ListVolumes(this);
        foreach (var v in vols)
        {
            var b = new Button(this) { Text = v.ToString() };
            b.SetTextSize(Android.Util.ComplexUnitType.Sp, 12);
            b.Gravity = GravityFlags.Left | GravityFlags.CenterVertical;
            b.Click += (_, _) =>
            {
                _sharePath.Text = v.Path;
                var diag = StorageHelper.Diagnose(v.Path);
                string msg;
                if (diag != null) msg = diag;
                else if (StorageHelper.ProbeWritable(v.Path)) msg = T("vol_ok", v.Path);
                else msg = T("vol_ro", v.Path);
                Toast.MakeText(this, msg, ToastLength.Long)?.Show();
            };
            _volumes.AddView(b, new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        }
        if (vols.Count == 0)
        {
            _volumes.AddView(new TextView(this) { Text = T("vol_none"), TextSize = 12 });
        }
    }

    // ───────────────── 配置 ─────────────────

    private SmbConfig ReadConfig()
    {
        bool use445 = _use445.Checked;
        int listenPort = 1445;
        if (!use445 && int.TryParse(_port.Text, out var p)) listenPort = p;

        return new SmbConfig
        {
            Port = listenPort,
            UsePort445 = use445,
            Username = _user.Text ?? "smbuser",
            Password = _pass.Text ?? "smbpass",
            ShareName = string.IsNullOrWhiteSpace(_shareName.Text) ? "share" : _shareName.Text!.Trim(),
            SharePath = _sharePath.Text ?? "",
            EnableSmb1 = _smb1.Checked,
            EnableSmb2 = _smb2.Checked,
            EnableSmb3 = _smb3.Checked,
        };
    }

    private void LoadConfig()
    {
        var c = _cfg.Load();

        _user.Text = c.Username;
        _pass.Text = c.Password;
        _shareName.Text = c.ShareName;

        _suppress445Event = true;
        if (c.UsePort445)
        {
            _use445.Checked = true;
            _port.Text = "445";
            _port.Enabled = false;
        }
        else
        {
            _use445.Checked = false;
            _port.Enabled = true;
            _port.Text = (c.Port is > 0 and < 1024 ? 1445 : c.Port).ToString();
        }
        _suppress445Event = false;

        var path = c.SharePath ?? "";
        if (path.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            try { path = StorageHelper.UriToPath(Android.Net.Uri.Parse(path)!); } catch { }
        }
        _sharePath.Text = path;

        _smb1.Checked = c.EnableSmb1;
        _smb2.Checked = c.EnableSmb2;
        _smb3.Checked = c.EnableSmb3;
    }

    private void SaveConfig() => _cfg.Save(ReadConfig());

    private void RefreshStatus()
    {
        var e = SmbService.Engine;
        if (e.IsRunning)
        {
            var c = e.ActiveConfig!;
            _status.Text = e.IsReadOnly ? T("status_running_ro") : T("status_running");
            var text = T("detail_running", c.Username, c.SharePath);
            if (c.UsePort445)
                text += "\n" + (e.Port445Active
                    ? T("detail_445", c.Port)
                    : T("port445_inactive") + "：" + e.Port445Detail);
            if (e.IsReadOnly) text += "\n" + T("detail_ro_note");
            _detail.Text = text;
        }
        else
        {
            _status.Text = T("status_stopped");
            _detail.Text = string.IsNullOrEmpty(e.LastError) ? "" : T("last_error", e.LastError);
        }
    }

    // ───────────────── 启动 / 停止 ─────────────────

    private void StartServer()
    {
        if (!HasStoragePermission())
        {
            _pendingStart = true;
            RequestStoragePermission();
            return;
        }

        var cfg = ReadConfig();

        // 445 需要 root
        if (cfg.UsePort445 && !RootHelper.IsRootAvailable())
        {
            if (!RootHelper.RequestRoot(out var m))
            {
                ShowRootRequired(m);
                return;
            }
        }

        var diag = StorageHelper.Diagnose(cfg.SharePath);
        if (diag != null && !string.IsNullOrWhiteSpace(cfg.SharePath))
        {
            _detail.Text = T("err_cannot_start", diag);
            new AlertDialog.Builder(this)
                .SetTitle(T("err_share_unavailable"))
                .SetMessage(diag)
                .SetPositiveButton(T("ok"), (_, _) => { })
                .Show();
            return;
        }

        _cfg.Save(cfg);
        RequestNotificationsIfNeeded();

        var intent = new Intent(this, typeof(SmbService));
        intent.SetAction(SmbService.ActionStart);
        intent.PutExtra(SmbService.ExtraPort, cfg.Port);
        intent.PutExtra(SmbService.ExtraUse445, cfg.UsePort445);
        intent.PutExtra(SmbService.ExtraUsername, cfg.Username);
        intent.PutExtra(SmbService.ExtraPassword, cfg.Password);
        intent.PutExtra(SmbService.ExtraSharePath, cfg.SharePath);
        intent.PutExtra(SmbService.ExtraShareName, cfg.ShareName);
        intent.PutExtra(SmbService.ExtraSmb1, cfg.EnableSmb1);
        intent.PutExtra(SmbService.ExtraSmb2, cfg.EnableSmb2);
        intent.PutExtra(SmbService.ExtraSmb3, cfg.EnableSmb3);

        if (Build.VERSION.SdkInt >= BuildVersionCodes.O) StartForegroundService(intent);
        else StartService(intent);

        Toast.MakeText(this, T("starting"), ToastLength.Short)?.Show();
        new Handler(Looper.MainLooper!).PostDelayed(() =>
        {
            RefreshStatus();
            RefreshNetworkInfo();
        }, 1200);
    }

    private void StopServer()
    {
        var intent = new Intent(this, typeof(SmbService));
        intent.SetAction(SmbService.ActionStop);
        StartService(intent);
        Toast.MakeText(this, T("stopped_toast"), ToastLength.Short)?.Show();
        new Handler(Looper.MainLooper!).PostDelayed(RefreshStatus, 500);
    }

    // ───────────────── 权限与选择器 ─────────────────

    private bool HasStoragePermission()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
        {
            if (StorageHelper.HasAllFilesAccess()) return true;
        }
        if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
        {
            return CheckSelfPermission(Android.Manifest.Permission.WriteExternalStorage) == Permission.Granted
                || CheckSelfPermission(Android.Manifest.Permission.ReadExternalStorage) == Permission.Granted;
        }
        return true;
    }

    private void RequestStoragePermission()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.M &&
            Build.VERSION.SdkInt <= BuildVersionCodes.Q)
        {
            RequestPermissions(new[]
            {
                Android.Manifest.Permission.ReadExternalStorage,
                Android.Manifest.Permission.WriteExternalStorage
            }, ReqStoragePerm);
            return;
        }

        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
        {
            ShowAllFilesAccessDialog();
            return;
        }

        _pendingStart = false;
    }

    private void ShowAllFilesAccessDialog()
    {
        _pendingStart = true;
        new AlertDialog.Builder(this)
            .SetTitle(T("perm_storage_title"))
            .SetMessage(T("perm_storage_msg"))
            .SetPositiveButton(T("perm_grant"), (_, _) =>
            {
                var i = new Intent(Settings.ActionManageAppAllFilesAccessPermission);
                i.SetData(Android.Net.Uri.Parse("package:" + PackageName));
                StartActivityForResult(i, ReqManageStorage);
            })
            .SetNegativeButton(T("cancel"), (_, _) => _pendingStart = false)
            .Show();
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);

        if (requestCode == ReqStoragePerm)
        {
            bool ok = grantResults.Length > 0 && grantResults.Any(g => g == Permission.Granted);
            if (ok)
            {
                Toast.MakeText(this, T("perm_storage_ok"), ToastLength.Short)?.Show();
                if (_pendingStart) { _pendingStart = false; StartServer(); }
            }
            else
            {
                _pendingStart = false;
                new AlertDialog.Builder(this)
                    .SetTitle(T("perm_storage_denied_title"))
                    .SetMessage(T("perm_storage_denied_msg"))
                    .SetPositiveButton(T("ok"), (_, _) => { })
                    .Show();
            }
        }
    }

    private void RequestNotificationsIfNeeded()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu &&
            CheckSelfPermission(Android.Manifest.Permission.PostNotifications) != Permission.Granted)
        {
            RequestPermissions(new[] { Android.Manifest.Permission.PostNotifications }, ReqNotif);
        }
    }

    private void RequestManageStorage()
    {
        if (StorageHelper.HasAllFilesAccess())
        {
            Toast.MakeText(this, T("perm_all_files_ok"), ToastLength.Short)?.Show();
            return;
        }
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
        {
            var intent = new Intent(Settings.ActionManageAppAllFilesAccessPermission);
            intent.SetData(Android.Net.Uri.Parse("package:" + PackageName));
            StartActivityForResult(intent, ReqManageStorage);
        }
        else
        {
            Toast.MakeText(this, T("perm_low_version"), ToastLength.Long)?.Show();
        }
    }

    private void OpenTree()
    {
        var intent = new Intent(Intent.ActionOpenDocumentTree);
        intent.AddFlags(ActivityFlags.GrantPersistableUriPermission |
                        ActivityFlags.GrantReadUriPermission |
                        ActivityFlags.GrantWriteUriPermission);
        StartActivityForResult(intent, ReqOpenTree);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);

        if (requestCode == ReqManageStorage)
        {
            if (_pendingStart)
            {
                _pendingStart = false;
                StartServer();
            }
            return;
        }

        if (requestCode == ReqOpenTree && resultCode == Result.Ok && data?.Data != null)
        {
            var uri = data.Data;
            try
            {
                ContentResolver.TakePersistableUriPermission(uri,
                    ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
            }
            catch { }

            var path = StorageHelper.UriToPath(uri);
            _sharePath.Text = path;

            var diag = StorageHelper.Diagnose(path);
            if (diag == null)
            {
                Toast.MakeText(this, T("saf_selected", path), ToastLength.Long)?.Show();
            }
            else
            {
                new AlertDialog.Builder(this)
                    .SetTitle(T("saf_unavailable_title"))
                    .SetMessage(T("saf_unavailable_msg", diag, uri))
                    .SetPositiveButton(T("ok"), (_, _) => { })
                    .Show();
            }
        }
    }

    protected override void OnResume()
    {
        base.OnResume();
        RefreshNetworkInfo();
        RefreshStatus();
        UpdateRootStatus();
    }
}

# SMB Server for Android

一个轻量的 Android SMB / CIFS 文件共享服务器：把手机构成局域网共享盘，电脑、电视盒子、NAS 客户端都能直接访问。

> **作者：bdzdq**

中文 | [English](#english)

---

## 功能

- **一键开关** SMB 服务器，前台服务保活，切后台不掉线
- **自定义端口**：默认 1445；可选 **445**（需 root，兼容性最好）
- **自定义用户名 / 密码**
- **自由选择共享文件夹**：内置存储、SD 卡、U 盘自动枚举，也可手动填路径
- **醒目显示本机 IP**：大字展示 IPv4、网络类型（WiFi / 热点 / USB 共享 / 以太网 / VPN）与完整 UNC 地址，一键复制
- **中 / 英文界面**切换
- SMB1 / SMB2 / SMB3 协议开关
- 开机自启、配置持久化
- 只读自动降级：系统禁止写入的目录自动以只读方式共享并提示

## 快速开始

### 安装

从 [Releases](../../releases) 下载 `com.fanbianyi.smbserver-Signed.apk`，或者：

```bash
adb install -r com.fanbianyi.smbserver-Signed.apk
```

### 使用

1. 打开应用，授予「所有文件访问」权限（Android 11+），Android 6~10 授予存储权限。
2. 在「存储位置」里点选要共享的目录（内部存储可读写，SD 卡通常只读）。
3. 填写端口、用户名、密码、共享名。
4. 点「启动服务器」。
5. 电脑访问：
   - 高位端口：`\\192.168.1.10@1445\share`
   - 445 模式：`\\192.168.1.10\share`

> 默认账号 `smbuser / smbpass` 仅用于开箱测试，**请务必修改为你自己的密码**。

### 开机自动启动

1. 打开应用并授权，选择共享目录，修改默认密码，配置端口和共享名。点「启动服务器」并确认能访问共享。
2. 在「启动服务器」和「停止服务器」下方勾选「开机自动启动 SMB 服务器」。开关默认关闭，勾选后立即保存。修改其他配置后请点「保存配置」或重新启动服务器。
3. 如果系统有自启动或后台运行管理，请允许本应用运行。重启并首次解锁设备，无需打开应用，直接从另一台设备访问共享。

开机时会读取已保存的账号、端口、445 转发选项、目录和协议。共享存储未就绪时每 5 秒重试一次，最多等待 60 秒。等待期间取消勾选或点「停止服务器」会取消本次等待。手动停止已运行的服务只对本次开机有效。

若启动失败，打开应用查看「上次错误」。系统强行停止应用后，需要先手动打开一次。若系统屏蔽了开机广播，应用无法记录这次启动。

### 关于 445 端口

Android 禁止普通应用绑定 445 等特权端口。本应用始终监听高位端口（默认 1445），勾选「使用 445 端口」并授予 root 后，由 root 在 `nat` 表做重定向：

```sh
iptables -t nat -A PREROUTING -p tcp --dport 445 -j REDIRECT --to-ports 1445
iptables -t nat -A OUTPUT     -p tcp --dport 445 -j REDIRECT --to-ports 1445
```

停止服务或退出应用时会**自动删除**上述规则。仅重定向 445 的入站流量，不影响其它网络行为。

- 需要设备已 root（Magisk / KernelSU / SuperSU 等）。
- 未 root 时仍可使用 1445 等高位端口，客户端地址写 `\\IP@端口\共享名`。

## 从源码构建

环境要求：

- .NET SDK 9（含 `android` workload）
- JDK 17
- Android SDK：platform-35 + build-tools 35

```powershell
# 安装工作负载（一次性）
dotnet workload install android

# 构建
$env:ANDROID_HOME = "C:\path\to\android-sdk"
$env:JAVA_HOME    = "C:\Program Files\Microsoft\jdk-17.x.x-hotspot"
dotnet publish src/SmbServerAndroid -c Release -f net9.0-android -o output
```

产物：`output/com.fanbianyi.smbserver-Signed.apk`

> 直接 `dotnet build` 得到的是 debug 签名 APK，仅适合本地测试。正式分发请配置自己的 release keystore。

图标可用 `tools/make_icon.py` 重新生成（依赖 Pillow）。

## 权限说明

| 权限 | 用途 |
|---|---|
| `INTERNET` / `ACCESS_NETWORK_STATE` | 监听端口、读取网络地址 |
| `FOREGROUND_SERVICE(_DATA_SYNC)` | 前台服务保活 |
| `POST_NOTIFICATIONS` | 显示运行状态通知 |
| `MANAGE_EXTERNAL_STORAGE` | 读取用户选择的共享目录（含 SD 卡） |
| `RECEIVE_BOOT_COMPLETED` | 开机自启（可选） |
| `WAKE_LOCK` | 保持服务运行 |

应用不联网上传任何数据，所有共享仅发生在你所在的局域网内。

## 已知限制

- **SD 卡只读**：Android 10+ 对可移动存储限制写入，这是系统行为，非应用缺陷。
- **445 需 root**：非 root 设备只能用高位端口。
- **targetSdk 29**：为兼容直读外部存储而保留 legacy 存储模式，故不适合上架 Google Play，仅建议侧载使用。
- 仅在 Android 10 / 14 上做过真机验证（arm64）。

## 技术栈

- [.NET 9 for Android](https://github.com/dotnet/android)（MIT）
- [SMBLibrary](https://github.com/TalAloni/SMBLibrary) 1.5.8.1（LGPL-3.0-or-later）—— SMB 协议实现
- AndroidX Core（MIT AND Apache-2.0）

第三方许可详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。

## 免责声明

本软件按「现状」提供，不附带任何担保。请仅在**你有权访问的设备与网络**中使用。共享目录默认对局域网开放，请自行设置强密码并注意所共享内容的安全。因使用本软件造成的任何数据泄露、丢失或损害，作者不承担责任。

## License

[Apache License 2.0](LICENSE) © 2026 bdzdq

---

## English

A lightweight SMB / CIFS file server for Android — turn your phone into a LAN network drive.

### Features

- One-tap start/stop with a foreground service
- Custom port (default 1445) or **port 445** with root
- Custom username / password
- Pick any shared folder (internal storage, SD card, USB)
- Prominent IP card with network type and full UNC path, one-tap copy
- Chinese / English UI
- SMB1/2/3 toggles and persistent settings
- Optional **Start SMB server on boot** checkbox below Start/Stop (off by default). Save a shared folder and change the default password first. After reboot, unlock the device once. The server waits up to one minute for storage. Allow background activity and auto-start in system settings if required.
- Automatic read-only fallback when the OS forbids writes

### Quick start

1. Install the APK from [Releases](../../releases).
2. Grant "All files access" (Android 11+) or storage permission (Android 6–10).
3. Choose a shared folder, set port / username / password / share name.
4. Tap **Start Server**.
5. Connect from a PC:
   - High port: `\\192.168.1.10@1445\share`
   - Port 445 (root): `\\192.168.1.10\share`

> Default credentials `smbuser / smbpass` are for quick testing only — **change the password**.

### Port 445 requires root

Android forbids binding privileged ports for normal apps. The app always listens on a high port (1445 by default); with root, 445 traffic is redirected to it via `iptables` NAT. Rules are removed automatically when the server stops.

### Build

Requires .NET SDK 9 + `android` workload, JDK 17, Android SDK platform-35 / build-tools 35.

```powershell
dotnet publish src/SmbServerAndroid -c Release -f net9.0-android -o output
```

### License

[Apache License 2.0](LICENSE) © 2026 bdzdq

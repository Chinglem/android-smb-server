# Third-Party Notices / 第三方许可声明

本项目（SMB Server for Android）使用了以下第三方组件。其版权归各自作者所有，按各自许可条款使用。

This project uses the following third-party components, each governed by its own license.

---

## 1. SMBLibrary

- **版本 / Version**: 1.5.8.1
- **用途 / Usage**: SMB 1.0 / 2.x / 3.x 协议实现（服务端与客户端）
- **作者 / Author**: Tal Aloni
- **项目地址 / Project**: https://github.com/TalAloni/SMBLibrary
- **许可证 / License**: **LGPL-3.0-or-later**
  - 许可全文 / Full text: https://www.gnu.org/licenses/lgpl-3.0.html

### LGPL 合规说明 / LGPL Compliance Note

本应用通过 .NET 提前编译（AOT）将 SMBLibrary 静态链接进原生库
（`libaot-SMBLibrary.dll.so`）。依据 LGPL-3.0 第 4、5 条，我们通过以下方式满足
「使用户能够以修改后的库版本重新组合本作品」的义务：

- 本仓库完整公开了本应用的**全部源代码**与**可复现的构建步骤**（见 README「从源码构建」）；
- SMBLibrary 未被修改；其完整源码可从上述项目地址获取；
- 任何人可自行替换任意版本的 SMBLibrary 并重新编译本应用。

This application links SMBLibrary statically via .NET AOT
(`libaot-SMBLibrary.dll.so`). In accordance with LGPL-3.0 §4–§5, the obligation to
allow relinking with a modified library is met by publishing the **complete source
code** of this application together with **reproducible build instructions**
(see "Build" in README), keeping SMBLibrary unmodified, and making its source
available at the URL above.

---

## 2. .NET for Android / .NET Runtime

- **组件 / Components**: `Microsoft.Android.Sdk`、`Mono` / `CoreCLR` 运行时、基础类库
- **项目地址 / Project**: https://github.com/dotnet/android
- **许可证 / License**: MIT

---

## 3. AndroidX (Xamarin.AndroidX.Core 及其传递依赖)

- **版本 / Version**: Xamarin.AndroidX.Core 1.13.1.3
- **用途 / Usage**: 通知渠道、兼容性支持
- **项目地址 / Project**: https://developer.android.com/jetpack/androidx
- **许可证 / License**: MIT AND Apache-2.0

---

## 4. Android 系统图标字体

- 本应用图标由项目作者使用 Python + Pillow 自行绘制（脚本见 `tools/make_icon.py`），
  不包含任何第三方素材。
- The launcher icon is drawn from scratch by the project author with Python + Pillow
  (`tools/make_icon.py`); no third-party artwork is included.

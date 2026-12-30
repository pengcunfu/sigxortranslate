# AGENTS.md

给在本仓库工作的 AI 编码助手（Claude Code / Cursor / Codex 等）的说明，人类贡献者同样适用。
与 `Makefile`、`scripts/verify-version.ps1` 冲突时以脚本实际校验为准。

## 项目

**SigxorTranslate**：从燧岚工具箱（DevEnv）独立出来的 Windows 翻译助手，WPF 外壳 + WebView2 承载网页翻译站，`net10.0-windows`。解决方案是 `SigxorTranslate.slnx`。

- `SigxorTranslate/`：WPF 宿主（主窗口、设置窗、托盘、单实例、全局热键、翻译站目录、自动填充脚本、WebView2 环境）
- `SigxorTranslate.Tests/`：xunit 单元测试，引用宿主工程，只测纯函数 / 序列化 / 路径校验
- `scripts/`：发布与版本脚本
- `docs/`：需要时补充的参考文档

## 常用命令

```bash
make run           # Debug 编译并启动
make build         # Release 全量构建
make test          # 单元测试
make verify        # 校验 VERSION / csproj / CHANGELOG 一致
make publish       # 单文件发布 -> publish/win-x64/
make installer     # 构建 NSIS 安装包 -> publish/SigxorTranslate-<ver>-win-x64-setup.exe
make bump-version  # 递增补丁版本并同步 VERSION / csproj / CHANGELOG
make clean         # 清理构建产物
```

## 硬性约定

1. **提交信息用中文**：`类型: 标题` 加详细正文，类型用 `功能:` `修复:` `重构:` `性能:` `文档:` `样式:` `测试:` `杂项:`；**绝不添加 AI 署名**（`Co-Authored-By:`、`Generated with ...`、`Signed-off-by:`）。
2. **`Makefile` 保持纯 ASCII**：`LC_ALL=C grep -c '[^ -~\t]' Makefile` 必须为 `0`，中文写进脚本或文档。
3. **版本号三处同改**：`VERSION`、`SigxorTranslate/SigxorTranslate.csproj`（`Version` / `AssemblyVersion` / `FileVersion` / `InformationalVersion`）、`CHANGELOG.md`；改完跑 `make verify`。
4. **数据目录**：用户数据在 `文档\FNSoftware\SigxorTranslate\`（`settings.json`、`WebView2\`、`crash.log`）；不要写到 `%LOCALAPPDATA%`。改名前的 `文档\FNSoftware\SigXorTranslate\settings.json` 与 `文档\FNSoftware\DevEnv\` 只在首次启动时只读导入翻译设置，不修改、不删除旧目录。
5. **品牌**：产品 / 程序集 / 进程 / 产物名为 `SigxorTranslate`；命名空间根 `SigxorTranslate`。界面显示名（窗口标题、托盘气泡、关于/设置里的产品名、安装包与快捷方式）为 `燧岚翻译`；开始菜单目录统一用无空格的 `SigxorTranslate`，目录内只放「燧岚翻译.lnk」一个启动快捷方式，不再创建英文搜索别名快捷方式（`BRAND-05`）；安装与卸载清理旧版英文搜索别名「Sigxor Translate」与旧标识 `SigXorTranslate` / `SigXor Translate` 遗留的开始菜单目录、快捷方式、安装目录、自启值与卸载项（`BRAND-08`）。
6. **界面结构**：主窗口（`Views/MainWindow`）是翻译站图标排 + WebView2；设置是 `Views/SettingsWindow` 模态对话框；托盘使用 WinForms `NotifyIcon`，工程同时开启 `UseWPF` 与 `UseWindowsForms`，WinForms 的隐式 using 已移除，需要时显式写 `using Forms = System.Windows.Forms;`。
7. **WPF 细则**：颜色只使用 `App.xaml` 里的资源画刷 key；窗口 `Icon="/Resources/icon.ico"`；页面级 XAML 异常是静默的，排查看 `文档\FNSoftware\SigxorTranslate\crash.log`。
8. **服务层逻辑改动配测试**：格式化断言锁 `InvariantCulture`；一个被测类型一个文件。
9. **全局热键**：单个组合键（默认 `Alt+Space`）由 `Services/GlobalHotkeyService` 通过 `RegisterHotKey` 注册到专用隐藏消息窗（`App.EnsureHotkeyHost`）；录制快捷键期间 `HotkeyCaptureState` 会挂起热键，结束后恢复；设置对话框保存前会先试注册，失败则提示并留在对话框。
10. **翻译站与填充脚本**：站点目录在 `Services/WebTranslateCatalog.cs`，DOM 填充脚本在 `Services/WebFillAutomation.cs`，品牌图标在 `Resources/TranslatorIcons.xaml`。新增站点要同时改三处（目录条目、图标 DataTrigger、`CONFIGS` 选择器）并补测试。
11. **WebView2**：全进程共用 `WebView2EnvironmentFactory` 的 Environment / 用户数据目录（`文档\FNSoftware\SigxorTranslate\WebView2`）；隐藏窗口保留页面，只在退出时 `DisposeBrowser`；首次不重复 `Navigate`，否则 `NavigationCompleted` 会误报 `ConnectionAborted`。
12. **NSIS 安装包**：脚本在 `installer/SigxorTranslate.nsi`（含中文，必须保存为 UTF-8 with BOM，否则 makensis 按 ANSI 读成乱码），由 `scripts/build-installer.ps1` 传入 `APP_VERSION` / `SRCDIR` / `OUTFILE` / `ICONFILE` / `LICENSEFILE` 编译；每用户安装到 `%LOCALAPPDATA%\Programs\SigxorTranslate`，卸载清除 HKCU Run 的 `SigxorTranslate` 自启值（与 `AutostartHelper.AppName` 一致），保留数据目录；开始菜单目录为 `SigxorTranslate`，只含「燧岚翻译.lnk」一个启动快捷方式，不创建英文搜索别名快捷方式，不创建卸载快捷方式（卸载走 Windows「设置 > 应用」）；桌面快捷方式为可选组件且默认不勾选；安装与卸载清理旧中文目录、旧英文搜索别名快捷方式、旧卸载快捷方式与历史桌面快捷方式，并清理旧标识 `SigXorTranslate` 的开始菜单目录、快捷方式、旧安装目录、自启值与卸载项（`BRAND-08`）。
13. **自动更新**：`Services/UpdateService.cs` 读取 `https://github.com/pengcunfu/sigxortranslate/releases/latest/download/latest.json`（静态地址，不调用 GitHub API；`SIGXORTRANSLATE_UPDATE_MANIFEST` 可覆盖用于联调），解析与版本比较在纯函数 `ParseManifest` 中，改了解析逻辑要补测试。`Services/Updater.cs` 以 `--updater apply` 第二进程运行（`App.OnStartup` 最先分发，不抢单实例锁），备份为 `exe.bak`，新版本启动后必须调用 `Updater.MarkReady()` 写 `.update_ok`，30 秒看门狗未就绪自动回滚；更新日志写到数据目录 `updater.log`。`.github/workflows/release.yml` 在 `v*` tag 时校验版本、跑测试并发布 exe / `.sha256` / `latest.json`，同时用 NSIS 构建并上传 `win-x64-setup.exe` 安装包及 `.sha256`。

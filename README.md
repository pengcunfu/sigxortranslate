# SigxorTranslate

Windows 上的翻译助手：聚合常用网页翻译站（有道、搜狗、百度、腾讯、必应、谷歌、DeepL），按全局热键（默认 `Alt+Space`）唤起窗口并把剪贴板里的文本自动填入当前翻译站的原文输入框。从[燧岚工具箱（DevEnv）](../DevEnv) 中独立出来的 WPF + WebView2 应用。面向用户的显示名为「燧岚翻译」。

## 特性

- **一站切换**：顶部图标排按国内 / 国际分组，点图标直接切换翻译站，自动记住上次使用的站点。
- **剪贴板自动填充**：按全局快捷键或托盘「翻译剪贴板」，窗口显示并自动把剪贴板文本填入当前翻译站的原文框，尽量触发翻译；失败时提示手动 `Ctrl+V`。
- **热键可改**：设置对话框里可直接录制新的组合键，录制期间自动挂起旧热键；默认 `Alt+Space`。
- **托盘常驻**：关闭窗口默认隐藏到托盘并保留页面，再次打开不重新加载；托盘菜单支持显示窗口、翻译剪贴板、设置、退出。
- **可选开机自启**：写入当前用户 `Run` 键，启动后静默驻留托盘。
- **自动更新**：启动后静默检查 GitHub Release 的 `latest.json`，有新版本时确认并下载（SHA256 校验）；内嵌更新器原地替换 exe 并重启，新版本 30 秒内未就绪会自动回滚。关于对话框、主窗口「关于 → 检查更新…」、托盘菜单可手动检查；设置里可关闭启动自动检查。
- **深链接不丢**：页面内导航、右键菜单中文化、细滚动条注入等保持 DevEnv 原有体验。

## 目录

| 目录 | 说明 |
|------|------|
| `SigxorTranslate/` | WPF 宿主：主窗口、设置窗、托盘、单实例、全局热键、翻译站目录与自动填充脚本、WebView2 环境 |
| `SigxorTranslate.Tests/` | xunit 单元测试（站点目录、填充脚本生成、热键解析与校验、设置读写与旧配置导入） |
| `scripts/` | 版本校验、递增、发布、NSIS 安装包构建、停止进程脚本 |
| `installer/` | NSIS 安装脚本（每用户安装，无需管理员权限） |

数据目录：`文档\FNSoftware\SigxorTranslate\`（`settings.json`、`WebView2\`、`crash.log`）。

安装包开始菜单目录为无空格的 `SigxorTranslate`，只含「燧岚翻译」一个启动快捷方式，不再创建英文搜索别名快捷方式；安装与卸载会清理旧版遗留的英文搜索别名快捷方式。

首次启动没有设置时会只读导入改名前的旧数据 `文档\FNSoftware\SigXorTranslate\settings.json`（旧目录不修改、不删除）；若仍没有设置，再尝试从 `文档\FNSoftware\DevEnv\data.json` 的 `Config.TranslatorHotkey` 与 `文档\FNSoftware\DevEnv\Translator\config.json` 导入快捷键和上次使用的翻译站；导入后不再读取旧配置。

## 常用命令

```bash
make run          # Debug 编译并启动
make build        # Release 编译整个解决方案
make test         # 单元测试
make verify       # 校验 VERSION / csproj / CHANGELOG 一致
make publish      # 单文件发布 -> publish/win-x64/
make installer    # 构建 NSIS 安装包 -> publish/SigxorTranslate-<版本>-win-x64-setup.exe
make bump-version # 递增补丁版本并同步 VERSION / csproj / CHANGELOG
make release      # 校验版本后打 v<版本> 标签并推送，触发 GitHub Actions 发布
make clean        # 清理构建产物
```

## 发布与更新

- 版本号三处一致：`VERSION`、`SigxorTranslate/SigxorTranslate.csproj`、`CHANGELOG.md`，由 `make verify` 校验。
- 发版：`make bump-version`（或 `BUMP_ARGS="-Part minor"`）→ 提交 → `make release` 打 `v<版本>` 标签并推送。
- `.github/workflows/release.yml` 在 tag 推送后跑测试、发布单文件 exe，并用 NSIS 构建安装包，把 `SigxorTranslate-<版本>-win-x64.exe`、`SigxorTranslate-<版本>-win-x64-setup.exe`、各自的 `.sha256` 以及 `latest.json` 上传到 GitHub Release。
- 客户端更新源：`https://github.com/pengcunfu/sigxortranslate/releases/latest/download/latest.json`（静态地址，不调用 GitHub API）；本地联调可用环境变量 `SIGXORTRANSLATE_UPDATE_MANIFEST` 覆盖清单地址。

## 系统要求

- Windows 10 / 11 x64
- .NET 10 Desktop Runtime（框架依赖发布）
- Microsoft Edge WebView2 Runtime

## 许可

Apache-2.0，见 [LICENSE](LICENSE) 与 [NOTICE](NOTICE)。

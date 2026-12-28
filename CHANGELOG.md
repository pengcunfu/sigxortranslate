# Changelog

本文件记录各版本变更。发布新版本时请在此补充条目，并打 Git 标签（如 `v0.1.0`）触发 Release 工作流。

格式基于 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)。

## [0.2.3] - 2026-12-28

### Changed

- 界面显示名与安装包快捷方式改为「燧岚翻译」，装配名与进程名仍为 SigXorTranslate；升级时清理旧版开始菜单快捷方式

## [0.2.2] - 2026-12-28

### Changed

- GitHub Actions 发布流水线接入 NSIS 安装包构建，Release 同时上传 win-x64-setup.exe 安装包及 SHA256

## [0.2.1] - 2026-12-28

### Changed

- 修复 GitHub Actions 发布流水线中版本校验步骤因 PowerShell 残留 LASTEXITCODE 导致的误判

## [0.2.0] - 2026-12-28

### Added
- 版本管理：统一从程序集文件版本读取当前版本（`VersionInfo`），关于 / 设置对话框共用
- 自动检查更新：启动后延迟 5 秒静默读取 GitHub Releases 的 `latest.json`，有新版本时确认后下载并安装；设置里可关闭
- 手动检查更新：关于对话框「检查更新」按钮、主窗口菜单「关于 → 检查更新…」、托盘菜单「检查更新」
- 自研更新器：单文件 exe 下载并做 SHA256 校验，`--updater apply` 第二进程等待主进程退出后原地替换并重启，看门狗 30 秒未就绪自动回滚
- GitHub Actions 发布流水线（`.github/workflows/release.yml`）：推送 `v*` 标签时校验版本、跑测试、发布单文件 exe、`.sha256` 与 `latest.json`

## [0.1.0] - 2026-12-28

### Added
- 从燧岚工具箱（DevEnv）独立出翻译助手，新建 WPF + WebView2 项目 SigXorTranslate
- 保留站点图标排（国内：有道、搜狗、百度、腾讯；国际：必应、谷歌、DeepL）、默认站点记忆与标题显示
- 保留剪贴板文本自动 DOM 填充（各站专用选择器 + 通用启发式回退，尽量触发翻译按钮）与失败提示
- 全局快捷键（默认 Alt+Space，可在设置对话框录制）唤起窗口并翻译剪贴板；注册失败有气泡提示
- 托盘图标与菜单（显示主窗口 / 翻译剪贴板 / 设置 / 退出）、关闭隐藏到托盘并保留页面、单实例唤醒、可选开机自启
- 首次启动导入 DevEnv 的 data.json 快捷键与 Translator/config.json 上次站点
- 数据目录为 文档\FNSoftware\SigXorTranslate（设置、WebView2 用户数据、crash.log）
- 集成 NSIS 安装包构建（`make installer`）：每用户安装到 `%LOCALAPPDATA%\Programs\SigXorTranslate`，无需管理员权限，含开始菜单快捷方式、可选桌面快捷方式与卸载程序，卸载保留用户数据

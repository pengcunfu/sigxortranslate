# Changelog

本文件记录各版本变更。发布新版本时请在此补充条目，并打 Git 标签（如 `v0.1.0`）触发 Release 工作流。

格式基于 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)。

## [0.1.0] - 2026-12-28

### Added
- 从燧岚工具箱（DevEnv）独立出翻译助手，新建 WPF + WebView2 项目 SigXorTranslate
- 保留站点图标排（国内：有道、搜狗、百度、腾讯；国际：必应、谷歌、DeepL）、默认站点记忆与标题显示
- 保留剪贴板文本自动 DOM 填充（各站专用选择器 + 通用启发式回退，尽量触发翻译按钮）与失败提示
- 全局快捷键（默认 Alt+Space，可在设置对话框录制）唤起窗口并翻译剪贴板；注册失败有气泡提示
- 托盘图标与菜单（显示主窗口 / 翻译剪贴板 / 设置 / 退出）、关闭隐藏到托盘并保留页面、单实例唤醒、可选开机自启
- 首次启动导入 DevEnv 的 data.json 快捷键与 Translator/config.json 上次站点
- 数据目录为 文档\FNSoftware\SigXorTranslate（设置、WebView2 用户数据、crash.log）

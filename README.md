# FakutoriSaveManager（存档工具）

万物工厂（Fakutori）存档导入/管理工具，WPF + .NET Framework 4.8，离线可运行。界面骨架基于 UI-Template v2.0.0（深色玻璃卡片外壳）。

## 功能

- 自动检测游戏存档目录 `%USERPROFILE%\AppData\LocalLow\AntoineLatour\Fakutori` 下的数字 SteamID 子目录。
- 列出 `Saves/*.es3`（自动/手动存档）、`global.es3`（全局存档）、`options.es3`（设置存档）。
- 拖拽 `.es3` 文件（或目录）到上传区，或点击选择文件，复制进游戏存档目录；同名存档弹覆盖确认。
- 条目卡片支持「打开目录」「删除」；空态提供「重新检测」。

## 分支与发布

- `source` 分支：完整源代码（不含编译出的应用 exe；`tools/roslyn` 离线编译器保留在内）。
- `main` 分支：各版本成品 exe，位于 `releases/v<版本>/`，并附使用说明。
- 每个版本打 `v<版本>` tag，指向 `main` 的成品提交；对应 Release 附件提供 ASCII 命名的 exe 下载。

## 目录结构

```
assets/      MiSans 字体、AppIcon.ico 软件图标
bin/         构建产物 FakutoriSaveManager.exe（不提交）
lib/         内嵌的依赖库
licenses/    第三方依赖与字体声明
src/         全部 C# 与 XAML 源码
tools/roslyn Roslyn 编译器（本地离线编译）
work/        编译期生成的资源包（不提交）
```

## 构建

运行 `Build.cmd` 或 `pwsh -File Build.ps1`。所需 Roslyn 编译器和引用库都在本地 `tools/`、`lib/`，不需要联网。`Build.ps1 -Verify` 会加载真实窗口、确认存档页可见、MiSans 字体与 WPF-UI 加载，并生成检查报告与预览图到 `bin/`。

- `version.txt` 保存当前语义版本（主.次.修订），`Build.ps1` 把它写入 `src/Version.g.cs`，窗口标题与关于信息读这个常量。
- `Build.ps1 -Package` 产出独立版文件夹 `dist/FakutoriSaveManager-v<版本>-独立版/`（内含 exe 与使用说明）。

运行需要 Windows 自带的 .NET Framework 4.8（Windows 10 1803 及以上默认自带）。

## 作者

Richard阿辰 · 哔哩哔哩主页 <https://space.bilibili.com/17479419>

## 版权归属

本作归属 Richard阿辰，最终解释权归作者所有。任何人不得随意修改、转发或魔改本作及其衍生版本；转载、引用或二次分发请先征得作者同意，并保留作者署名与来源。

## 许可

WPF-UI 及其依赖遵循各自的开源许可，声明见 `licenses/`。MiSans 字体版权归北京小米移动软件有限公司所有。

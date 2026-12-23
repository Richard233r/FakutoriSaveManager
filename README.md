# FakutoriSaveManager（万物工厂存档管理器）

万物工厂（Fakutori）存档导入/管理工具，WPF + .NET Framework 4.8，离线可运行。界面骨架基于 UI-Template v2.0.0（深色玻璃卡片外壳）。

## 功能

- 自动检测游戏存档目录 `%USERPROFILE%\AppData\LocalLow\AntoineLatour\Fakutori` 下的数字 SteamID 子目录。
- 列出 `Saves/*.es3`（自动/手动存档）、`global.es3`（全局存档）、`options.es3`（设置存档）。
- 拖拽 `.es3` 文件（或目录）到上传区，或点击选择文件，复制进游戏存档目录；同名存档弹覆盖确认。
- 条目卡片支持「打开目录」「删除」；空态提供「重新检测」。
- 左侧第二个分栏「模组」（v1.1.0 新增）：自动探测游戏目录（Steam 注册表 / vdf / appmanifest，支持重新检测、打开目录、手动选择目录），用与设置页一致的 GlassSwitch 开关分别管理两个独立模组包，均为内嵌 payload，一键安装/卸载：
  - 「模组前置」：万物工厂-BepInEx前置包（BepInEx 5.4.23.6 加载器，独立包）。
  - 「蓝图框选无上限」：独立模组 DLL，解除「创建蓝图」的 15×15 框选上限并放宽蓝图方块坐标过滤，与「复制」工具一致无上限。
  - 关闭前置时若模组已安装会确认后一并移除；未开前置时开模组会提示先开前置；游戏运行中拒绝切换；页面右上角按钮统一使用 Element UI 风格按钮（`UiButtonHelper`）。
- 模组页「自检」（`ModsPage.Verify()` / `--verify`）会在临时目录验证前置与模组的安装/卸载流程。

## 内置模组「蓝图框选无上限」v1.1.0 功能

随存档管理器内嵌（`payload/FakutoriBlueprintUnlimited.dll`），单独打包为 `万物工厂-蓝图框选无上限-v1.1.0.zip`（仅 DLL + 使用说明）：

- 解除原版「创建蓝图」工具 `CreateBlueprintTool.maxSelectionSize = 15` 限制（`Unlimited=true` 时返回 -1，与复制/克隆工具一致），并放宽 `SelectionCursor.SetContentFromBlueprint` 过滤谓词里的 15 格硬编码坐标边界；框选提示文本「（最大 15x15）」在无上限时替换为「（无上限）」。
- 游戏主菜单按钮列新增原版样式的「模组」按钮（克隆原版「额外内容」按钮，位于「额外内容」与「退出」之间；7 个按钮按运行时 RectTransform 自动重排间距并下移底部社区栏，避免重叠）。
- 点击「模组」后弹出模组列表窗口：直接使用游戏原版 UI 背景面板（克隆原版 Extras menu 的 Window：原版面板底图与 HUD panel 材质、角色插画、标题、原版按钮样式与 Show/Hide 窗口动画），列出已加载模组名称与版本（来自 `Chainloader.PluginInfos`）及 BepInEx 版本，未加载的插件 DLL 标为「未加载」；「返回」按钮或 Esc 关闭并回到主菜单。

## 分支与发布

- `source` 分支：完整源代码（不含编译出的应用 exe；`tools/roslyn` 离线编译器保留在内）。
- `main` 分支：各版本成品 exe，位于 `releases/v<版本>/`，并附使用说明。
- 每个版本打 `v<版本>` tag，指向 `main` 的成品提交；对应 Release 附件提供 ASCII 命名的 exe 下载。

## 目录结构

```
assets/      MiSans 字体、AppIcon.ico 软件图标
bin/         构建产物 万物工厂存档管理器.exe（不提交）
lib/         内嵌的依赖库
licenses/    第三方依赖与字体声明
src/         全部 C# 与 XAML 源码
tools/roslyn Roslyn 编译器（本地离线编译）
work/        编译期生成的资源包（不提交）
```

## 构建

运行 `Build.cmd` 或 `pwsh -File Build.ps1`。所需 Roslyn 编译器和引用库都在本地 `tools/`、`lib/`，不需要联网。`Build.ps1 -Verify` 会加载真实窗口、确认存档页可见、MiSans 字体与 WPF-UI 加载，并生成检查报告与预览图到 `bin/`。

- `version.txt` 保存当前语义版本（主.次.修订），`Build.ps1` 把它写入 `src/Version.g.cs`，窗口标题与关于信息读这个常量。
- `Build.ps1 -Package` 产出独立版文件夹 `dist/万物工厂存档管理器-v<版本>-独立版/`（内含 exe 与使用说明）。

运行需要 Windows 自带的 .NET Framework 4.8（Windows 10 1803 及以上默认自带）。

## 作者

Richard阿辰 · 哔哩哔哩主页 <https://space.bilibili.com/17479419>

## 版权归属

本作归属 Richard阿辰，最终解释权归作者所有。任何人不得随意修改、转发或魔改本作及其衍生版本；转载、引用或二次分发请先征得作者同意，并保留作者署名与来源。

## 许可

WPF-UI 及其依赖遵循各自的开源许可，声明见 `licenses/`。MiSans 字体版权归北京小米移动软件有限公司所有。

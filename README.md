# FakutoriSaveManager（万物工厂存档管理器）

万物工厂（Fakutori）存档导入/管理工具，WPF + .NET Framework 4.8，离线可运行。界面骨架基于 UI-Template v2.0.0（深色玻璃卡片外壳）。

## 功能

- 自动检测游戏存档目录 `%USERPROFILE%\AppData\LocalLow\AntoineLatour\Fakutori` 下的数字 SteamID 子目录。
- 列出 `Saves/*.es3`（自动/手动存档）、`global.es3`（全局存档）、`options.es3`（设置存档）。
- 拖拽 `.es3` 文件（或目录）到上传区，或点击选择文件，复制进游戏存档目录；同名存档弹覆盖确认。
- 条目卡片支持「打开目录」「删除」；空态提供「重新检测」。
- 左侧第二个分栏「模组」（v1.1.0 新增，v1.3.0 分页，v1.3.2 调整分页归属）：自动探测游戏目录（Steam 注册表 / vdf / appmanifest，支持重新检测、打开目录、手动选择目录），用与设置页一致的 GlassSwitch 开关管理模组，payload 均内嵌在 exe 里，一键安装/卸载，无需手动复制文件：
  - 分页标签：第 1 页「蓝图框选无上限」= 本作自带的「模组前置（BepInEx 前置包）」+「蓝图框选无上限」；第 2 页「FakutoriModLoader」= 另一位作者的两项内容（「加载器前置 FakutoriModLoader」+「FactoryBlueprints」）。当前页用 Element UI Primary 按钮高亮，另一页为 Default 按钮；分页下仍保留「打开模组压缩包」与拖拽检测区。
  - 第 1 页「模组前置（BepInEx 前置包）」：内嵌本作自带的 `BepInExPack.zip`（BepInEx 5.4.23.6，不含 FactoryMenu），解压到游戏根目录（`winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`、`BepInEx/`）。
  - 第 1 页「蓝图框选无上限」：独立模组 DLL（v1.2.1），自动放进 `BepInEx\plugins`，解除「创建蓝图」的 15×15 框选上限并放宽蓝图方块坐标过滤，与「复制」工具一致无上限；需先开本页的「模组前置」。
  - 第 2 页「加载器前置（FakutoriModLoader）」：内嵌第三方 `FakutoriModLoader-0.2.0-beta.1-win-x64.zip` 加载器整包——BepInEx 5.4.23.6 + 内置模组管理器 `BepInEx/plugins/FactoryMenu.dll`（GUID `fakutori.menu`），进游戏主菜单「额外内容」与「退出」之间的「模组」按钮由 FactoryMenu 提供（模组列表、启停、配置与回收区）。
  - 第 2 页「FactoryBlueprints」：另一位作者的 `FactoryBlueprints-1.0.zip`（预加载补丁 `BepInEx\patchers\FactoryBlueprints.dll`，默认蓝图边长 64 格，配置 `BepInEx\config\FactoryBlueprints.cfg`），自动解压到 `BepInEx\patchers` 与 `BepInEx\docs\FactoryBlueprints`；需先开本页的「加载器前置」。
  - 两套前置共用游戏根目录的 BepInEx 目录（检测：已装 BepInEx 且无 `FactoryMenu.dll` = 本作前置；有 `FactoryMenu.dll` = 他的加载器），同一时间只能启用一套：开启一套时若另一套已装会确认「替换前置并移除已装模组」，确认后先 `UninstallBepInEx` 再装新的。
  - 与 FactoryMenu 联动：在管理器里停用/回收会把 DLL 改名为 `.dll.disabled` / `.dll.removed`，存档管理器开关同步显示为关；再次打开开关会先清掉旧的 `.disabled` / `.removed` 副本再放一份生效 DLL，避免同标识重复。关闭前置时若本套模组已安装会确认后一并移除；未开前置时开模组会提示先开前置；游戏运行中拒绝切换（点开关直接弹窗提示先退出游戏）；页面按钮统一使用 Element UI 风格按钮（`UiButtonHelper`）。
- 模组页「自检」（`ModsPage.Verify()` / `--verify`）会在临时目录验证两套前置的安装/卸载与 FactoryMenu 检测（内置 BepInEx 包不含 FactoryMenu，FakutoriModLoader 包含 FactoryMenu.dll + docs）、两个模组的安装/卸载流程、`.disabled`/`.removed` 清理、分页开关归属（第 1 页 = Prerequisite + BlueprintUnlimited，第 2 页 = LoaderPack + FactoryBlueprints，各 2 个），以及模组压缩包识别逻辑。
- 模组页「模组压缩包」（v1.2.0 新增）：与存档页同款的虚线拖拽区 + 「打开模组压缩包」按钮（可多选 .zip，拖入文件夹会展开其中 .zip）。压缩包送入 `ModPackageInspector.Inspect` 检测是否为本游戏模组：先看是不是加载器整包（`winhttp.dll` / `doorstop_config.ini` / `BepInEx/core/BepInEx.dll`），再读取其余 DLL（根目录、`BepInEx/plugins`、`BepInEx/patchers` 等，跳过 `BepInEx/core`），含 BepInEx 插件/补丁标记（`BepInEx` / `BepInPlugin` / `BasePatcher`）且带本游戏标识（`Fakutori` / `com.richard.fakutori`）即判定为万物工厂模组——同时支持插件型模组与 `BepInEx/patchers` 预加载补丁（另一位作者的 FactoryBlueprints 这类）。识别成功会加入「已识别的模组」列表（压缩包名、大小、DLL 名、插件标识、打开所在目录）；其他游戏的 BepInEx 插件、BepInEx 前置包 / 模组加载器整包（含其内置管理器插件）与普通压缩包会提示不是本游戏模组。

## 内置模组「蓝图框选无上限」v1.2.1 功能

随存档管理器内嵌（`payload/FakutoriBlueprintUnlimited.dll`），单独打包为 `万物工厂-蓝图框选无上限-v1.2.1.zip`（仅 DLL + 使用说明）：

- 解除原版「创建蓝图」工具 `CreateBlueprintTool.maxSelectionSize = 15` 限制（`Unlimited=true` 时返回 -1，与复制/克隆工具一致），并放宽 `SelectionCursor.SetContentFromBlueprint` 过滤谓词里的 15 格硬编码坐标边界；框选提示文本「（最大 15x15）」在无上限时替换为「（无上限）」。
- v1.2.0/v1.2.1：检测到 FactoryMenu（插件 GUID `local.fakutori.menu`）已加载时，主菜单「模组」入口交给它，本模组不再注入自己的按钮（避免两个按钮重叠）；在 FactoryMenu 列表中显示为 `Fakutori Blueprint Unlimited Selection`。
- 未装 FactoryMenu 时的自带入口（v1.1.0）：游戏主菜单按钮列新增原版样式的「模组」按钮（克隆原版「额外内容」按钮，位于「额外内容」与「退出」之间；7 个按钮按运行时 RectTransform 自动重排间距并下移底部社区栏，避免重叠）。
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

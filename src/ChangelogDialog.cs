using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Navigation;
using Wpf.Ui.Controls;
using TextBlock = System.Windows.Controls.TextBlock;

namespace FakutoriSaveManager
{
    // Same changelog window composition as the translation toolbox: FluentWindow, TitleBar,
    // scrolling stack of CardExpander entries.
    public static class ChangelogDialog
    {
        private static string language = "zh-CN";
        private static string L(string zh, string en) { return language == "en-US" ? en : zh; }

        // Author details shown on the about page; the address opens in the default browser.
        internal const string AuthorName = "Richard阿辰";
        internal const string BilibiliUrl = "https://space.bilibili.com/17479419";
        internal const string CopyrightNotice = "本作归属 Richard阿辰，最终解释权归作者所有，任何人不得随意修改、转发或魔改。";
        internal static Hyperlink AuthorLink { get; private set; }

        private static TextBlock Text(string value, bool secondary = false)
        {
            var label = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap };
            label.SetResourceReference(TextBlock.ForegroundProperty, secondary ? "TextFillColorTertiaryBrush" : "TextFillColorPrimaryBrush");
            if (secondary) label.FontSize = 12;
            return label;
        }
        private static void AddCard(StackPanel parent, string titleText, string detail, bool expanded, SymbolRegular icon, params string[] changes)
        {
            var header = new StackPanel();
            var title = Text(titleText);
            title.FontWeight = FontWeights.SemiBold;
            header.Children.Add(title);
            header.Children.Add(Text(detail, true));
            var body = new StackPanel();
            foreach (string change in changes)
            {
                var item = Text("•  " + change);
                item.Margin = new Thickness(16, 8, 18, 4);
                body.Children.Add(item);
            }
            var card = new CardExpander
            {
                Header = header,
                Icon = new SymbolIcon(icon),
                Content = body,
                ContentPadding = new Thickness(0, 4, 0, 12),
                Margin = new Thickness(0, 0, 0, 10),
                IsExpanded = expanded
            };
            parent.Children.Add(card);
        }
        // Same expander shell as AddCard, but the body is a custom element (used for the author link).
        private static void AddCardContent(StackPanel parent, string titleText, string detail, bool expanded, SymbolRegular icon, UIElement content)
        {
            var header = new StackPanel();
            var title = Text(titleText);
            title.FontWeight = FontWeights.SemiBold;
            header.Children.Add(title);
            header.Children.Add(Text(detail, true));
            var card = new CardExpander
            {
                Header = header,
                Icon = new SymbolIcon(icon),
                Content = content,
                ContentPadding = new Thickness(0, 4, 0, 12),
                Margin = new Thickness(0, 0, 0, 10),
                IsExpanded = expanded
            };
            parent.Children.Add(card);
        }
        private static void OpenAuthorLink(object sender, RequestNavigateEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); } catch { }
            e.Handled = true;
        }
        private static void AddAuthorCard(StackPanel parent)
        {
            var body = new StackPanel();
            var author = Text(L("作者 ID：" + AuthorName, "Author ID: " + AuthorName));
            author.FontSize = 13;
            author.Margin = new Thickness(16, 8, 18, 4);
            body.Children.Add(author);
            // The page itself carries only the link text; the address is in the tooltip.
            var account = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(16, 4, 18, 4) };
            account.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            account.Inlines.Add(new Run(L("哔哩哔哩：", "Bilibili: ")));
            AuthorLink = new Hyperlink(new Run(L("点我前往关注", "Follow me on Bilibili")))
            {
                NavigateUri = new Uri(BilibiliUrl),
                ToolTip = BilibiliUrl,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            AuthorLink.RequestNavigate += OpenAuthorLink;
            account.Inlines.Add(AuthorLink);
            body.Children.Add(account);
            var hint = Text(L("点击链接会用默认浏览器打开主页。", "The link opens the page in your default browser."), true);
            hint.Margin = new Thickness(16, 4, 18, 4);
            body.Children.Add(hint);
            AddCardContent(parent, L("作者资料", "Author"), L("制作与维护", "Made and maintained by"), true, SymbolRegular.Person24, body);
        }
        private static void AddEntry(StackPanel parent, string version, string date, bool current, params string[] changes)
        {
            AddCard(parent, version + (current ? L(" · 本次更新", " · Current release") : ""), date, current,
                current ? SymbolRegular.ArrowDownload24 : SymbolRegular.History24, changes);
        }

        public static FluentWindow Create(Window owner, string uiLanguage)
        {
            language = uiLanguage == "en-US" ? "en-US" : "zh-CN";
            var dialog = new FluentWindow
            {
                Title = L("更新日志", "Changelog"),
                Width = 560,
                Height = 440,
                MinWidth = 450,
                MinHeight = 330,
                Owner = owner,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ExtendsContentIntoTitleBar = true,
                WindowBackdropType = WindowBackdropType.None
            };
            dialog.SetResourceReference(Control.FontFamilyProperty, "TextThemeFontFamily");
            dialog.SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
            dialog.SetResourceReference(Control.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var titleBar = new TitleBar { Title = dialog.Title };
            grid.Children.Add(titleBar);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Visible, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly };
            Grid.SetRow(scroll, 1);
            var panel = new StackPanel { Margin = new Thickness(24, 16, 24, 24) };
            var intro = Text(L("查看本次更新内容。", "Review this release."), true);
            intro.Margin = new Thickness(0, 0, 0, 16);
            panel.Children.Add(intro);
            AddEntry(panel, "v1.3.4", "2026-12-23", true,
                L("单实例运行：同一版本重复打开时不再另开新窗口，而是直接前置聚焦已打开的窗口，新进程自动退出。", "Single instance: reopening the same version focuses the existing window instead of starting a new one; the second process exits."),
                L("版本顶替：启动时若检测到更低版本的旧实例在运行，会自动关闭旧版本并由当前新版本接管；已有同版本或更高版本在运行时，则激活已有窗口。", "Version takeover: an older running instance is closed when the newer version starts; an existing same/newer instance is activated instead."));
            AddEntry(panel, "v1.3.3", "2026-12-23", false,
                L("版本概览：按反编译结果修正内置模组对 FactoryMenu 的识别——FactoryMenu 的插件 GUID 是 local.fakutori.menu（此前按 fakutori.menu 判断，检测不到会导致主菜单出现两个「模组」按钮）；内置模组升到 v1.2.1。", "Release overview: corrected the FactoryMenu detection after inspecting the DLL — its plugin GUID is local.fakutori.menu (the earlier fakutori.menu check never matched, which would have produced two Mods buttons on the main menu); the embedded mod is now v1.2.1."),
                L("检测条件改为 GUID 等于 local.fakutori.menu（或以 fakutori.menu 结尾，不区分大小写）；检测到时跳过我方主菜单「模组」按钮，入口完全交给他的 FactoryMenu。", "Detection now matches GUID local.fakutori.menu (or any GUID ending with fakutori.menu, case-insensitive); when present our own Mods button is skipped so the entry belongs to FactoryMenu."));
            AddEntry(panel, "v1.3.2", "2026-12-23", false,
                L("版本概览：调整模组页分页归属——第 1 页「蓝图框选无上限」恢复为本作自带的「模组前置（BepInEx 前置包）」+「蓝图框选无上限」；另一位作者的两项内容（FakutoriModLoader 加载器 + FactoryBlueprints）一起放到第 2 页「FakutoriModLoader」。", "Release overview: re-grouped the Mods page tabs."),
                L("版本概览：调整模组页分页归属——第 1 页「蓝图框选无上限」恢复为本作自带的「模组前置（BepInEx 前置包）」+「蓝图框选无上限」；另一位作者的两项内容（FakutoriModLoader 加载器 + FactoryBlueprints）一起放到第 2 页「FakutoriModLoader」。", "Release overview: re-grouped the Mods page tabs — tab 1 Unlimited blueprint selection gets the built-in BepInEx prerequisite pack and the blueprint mod back; the other author's two items (FakutoriModLoader + FactoryBlueprints) now live together on tab 2 FakutoriModLoader."),
                L("第 1 页「蓝图框选无上限」：恢复「模组前置（BepInEx 前置包）」（本作自带的 BepInEx 5.4.23.6 前置包，不含 FactoryMenu）与「蓝图框选无上限」两个开关。", "Tab 1 Unlimited blueprint selection: the built-in Mod prerequisite (BepInEx pack, no FactoryMenu) and the blueprint mod switches are back."),
                L("第 2 页改名「FakutoriModLoader」：把另一位作者的「加载器前置（FakutoriModLoader，含 FactoryMenu 管理器）」和「FactoryBlueprints（蓝图扩容）」两个开关放在一起；FactoryBlueprints 需先开本页的加载器前置。", "Tab 2 renamed to FakutoriModLoader: the other author's Loader prerequisite (FakutoriModLoader with FactoryMenu) and FactoryBlueprints switches now sit together; FactoryBlueprints requires this tab's loader first."),
                L("两套前置共用同一个 BepInEx 目录，不能同时启用：开启一套时若另一套已装，会弹窗确认「替换前置并移除已装模组」，确认后自动卸掉旧的一套再装新的，不会出现两套文件混在一起。", "Both prerequisites share one BepInEx folder and cannot be active together: enabling one while the other is installed asks for confirmation to replace it and remove its mods, then swaps cleanly."));
            AddEntry(panel, "v1.3.1", "2026-12-23", false,
                L("版本概览：修复「点击模组开关没反应」——原因是游戏仍在运行，存档管理器为了文件安全拒绝写入且提示文字太小不明显；现在点开关会直接弹窗提示「游戏正在运行，请先完全退出游戏」，退出后再点开关即可自动安装。", "Release overview: fixes 'clicking the mod switches does nothing' — the game was still running, so the manager refused to write files and the inline note was easy to miss; clicking a switch now pops up a clear message to quit the game first, then the next click installs automatically."),
                L("游戏运行中点击「模组前置 / 蓝图框选无上限 / FactoryBlueprints」开关，会弹出提示框说明「检测到《万物工厂》正在运行……请先从游戏里退出，再回来点击开关即可自动安装」；未运行时的安装/卸载逻辑不变。", "While Fakutori is running, clicking any mod switch now shows a message box explaining that the game must be quit first and that the next click installs automatically; install/remove behaviour with the game closed is unchanged."));
            AddEntry(panel, "v1.3.0", "2026-12-23", false,
                L("版本概览：模组页新增分页，把「蓝图框选无上限（内置）」与另一位作者的「FactoryBlueprints」分开管理；「模组前置」换成第三方 FakutoriModLoader 加载器整包（内置 FactoryMenu 模组管理器），一键自动放置，进游戏主菜单即可用他的加载器打开模组列表，无需手动复制文件。", "Release overview: the Mods page gains sub-page tabs separating Unlimited blueprint selection (built-in) from FactoryBlueprints (third-party); the prerequisite now installs the third-party FakutoriModLoader pack with its built-in FactoryMenu manager automatically, so his loader lists and manages the mods in the main menu without manual file copying."),
                L("模组页新增分页标签：「蓝图框选无上限」（模组前置 + 蓝图框选无上限开关）与「FactoryBlueprints」（只有 FactoryBlueprints 开关），当前页高亮，切页后仍保留「打开模组压缩包」与拖拽检测区。", "New sub-page tabs on the Mods page: Unlimited blueprint selection (prerequisite + blueprint mod switches) and FactoryBlueprints (only the FactoryBlueprints switch); the active tab is highlighted and the package drop zone stays available on both tabs."),
                L("「模组前置」改为内嵌 FakutoriModLoader-0.2.0-beta.1-win-x64 加载器整包（BepInEx 5.4.23.6 + FactoryMenu.dll）：开启后一键解压到游戏根目录，主菜单「额外内容」与「退出」之间由 FactoryMenu 提供「模组」按钮，可查看模组列表、启停、配置与回收区；关闭前置会一并移除所有已装模组。", "The prerequisite now embeds the FakutoriModLoader-0.2.0-beta.1-win-x64 pack (BepInEx 5.4.23.6 + FactoryMenu.dll): enabling extracts it into the game root so FactoryMenu supplies the Mods button between Extras and Quit (mod list, enable/disable, config, trash); disabling removes all installed mods too."),
                L("「FactoryBlueprints」来自另一位作者的 FactoryBlueprints-1.0.zip（预加载补丁 BepInEx\\patchers\\FactoryBlueprints.dll，默认蓝图边长 64 格），一键自动放入 patchers 与 docs，需先开启模组前置；依赖模组前置关闭时也会一并清理。", "FactoryBlueprints comes from the other author's FactoryBlueprints-1.0.zip (preloader patcher BepInEx\\patchers\\FactoryBlueprints.dll, 64-tile blueprints by default) and is placed into patchers and docs automatically; it requires the prerequisite, which removes it too when disabled."),
                L("与 FactoryMenu 的启停联动：在管理器里停用 / 移入回收区后 DLL 会变成 .disabled / .removed，存档管理器开关同步显示为关；再次打开开关会自动清掉旧的 .disabled / .removed 副本，只保留一份生效 DLL，避免同标识重复。", "Interop with FactoryMenu toggles: disabling or trashing a DLL in his manager renames it to .disabled / .removed, which the save manager mirrors as off; turning the switch back on clears the stale .disabled / .removed copies so only one active DLL remains."),
                L("内置「蓝图框选无上限」模组同步升到 v1.2.0：检测到 FactoryMenu 已加载时，不再自己注入主菜单「模组」按钮，主菜单入口交给他的管理器，避免两个按钮重叠；在 FactoryMenu 列表中显示为 Fakutori Blueprint Unlimited Selection。", "The embedded Unlimited blueprint selection mod is updated to v1.2.0: when FactoryMenu is loaded it no longer injects its own Mods button and leaves the main-menu entry to his manager, and it appears in FactoryMenu's list as Fakutori Blueprint Unlimited Selection."));
            AddEntry(panel, "v1.2.0", "2026-12-23", false,
                L("版本概览：模组页新增「打开模组压缩包」与拖拽导入——把 .zip 模组压缩包拖进虚线框或点按钮选择，自动检测是否为本游戏（万物工厂）的模组，是则加入「已识别的模组」列表。", "Release overview: the Mods page gains Open mod package and drag-and-drop import — drop or pick a .zip to check whether it is a Fakutori mod; recognised packages are listed under Recognized mods."),
                L("「打开模组压缩包」按钮：弹出文件选择框（可多选 .zip），选中后逐个检测。", "Open mod package button: opens a file dialog (multi-select .zip) and inspects each file."),
                L("与存档页同款的虚线拖拽区：把 .zip 拖进虚线框即可检测，支持一次拖入多个文件，拖入文件夹会展开其中的 .zip；点击拖拽区等同「打开模组压缩包」。", "Dashed drop zone styled like the save page: drop .zip files onto it; multiple files and folders (expanded for .zip) are supported; clicking the zone equals Open mod package."),
                L("检测规则：压缩包内（根目录、BepInEx/plugins、BepInEx/patchers 等）含 BepInEx 插件 / 补丁标记且带本游戏标识（Fakutori / com.richard.fakutori）的 DLL 即视为万物工厂模组；其他游戏的 BepInEx 插件、BepInEx 前置包 / 模组加载器整包、普通压缩包会提示不是本游戏模组。", "Detection: a DLL inside the archive (root, BepInEx/plugins, BepInEx/patchers, …) with BepInEx plugin / patcher markers and the Fakutori marker (Fakutori / com.richard.fakutori) counts as a Fakutori mod; other games' BepInEx plugins, the BepInEx prerequisite / mod loader pack and ordinary archives are reported as not a Fakutori mod."),
                L("识别成功的压缩包展示在「已识别的模组」列表：显示压缩包名、大小、模组 DLL 名与插件标识，并可一键打开所在目录；同一路径重复拖入只更新不重复添加。", "Recognised packages appear in the Recognized mods list with archive name, size, mod DLL name and plugin ID, plus an Open folder button; dropping the same path again updates the entry instead of duplicating it."));
            AddEntry(panel, "v1.1.0", "2026-12-23", false,
                L("版本概览：左侧新增第二个分栏「模组」，把蓝图框选无上限模组做成可开关的图形化界面；BepInEx 前置与无上限模组拆成两个独立包，并内嵌到存档管理器里一键安装/卸载。", "Release overview: a new Mods rail entry turns the unlimited blueprint mod into graphical switches; the BepInEx prerequisite and the mod are now separate packs embedded in the save manager for one-click install/remove."),
                L("侧边栏第二个分栏「模组」（拼图图标）：显示当前游戏目录，支持重新检测、打开目录、手动选择目录。", "Second rail entry Mods (puzzle icon): shows the game folder and supports re-detect, open folder and manual folder choice."),
                L("「模组前置（BepInEx 前置包）」与「蓝图框选无上限」两个独立开关，使用与设置页一致的 GlassSwitch 样式，并显示已安装/未安装状态。", "Two independent GlassSwitch toggles — BepInEx prerequisite and Unlimited blueprint selection — with installed / not installed status."),
                L("关闭前置时若模组已安装会先确认并一并移除；未开启前置时开启模组会提示先开启前置；游戏运行中拒绝切换。", "Turning off the prerequisite confirms and removes an installed mod too; enabling the mod without the prerequisite asks you to enable it first; toggles are refused while the game is running."),
                L("模组页、设置页与通知面板的所有按钮统一使用 Element UI 风格按钮（UiButtonHelper）。", "Every button on the mods page, settings page and notification panel now uses the Element UI style button helper (UiButtonHelper)."),
                L("内置的「蓝图框选无上限」模组同步更新到 v1.1.0：游戏主菜单按钮列新增原版样式的「模组」按钮（位于「额外内容」与「退出」之间），点击后弹出用原版 UI 背景面板制作的模组列表，显示已加载模组的名称与版本，支持「返回」按钮和 Esc 关闭。", "The embedded Unlimited blueprint selection mod is updated to v1.1.0: the main menu now has a native-style Mods button between Extras and Quit that opens a mod list panel built from the game's original UI background panel, listing loaded mod names and versions, closed via Back or Esc."));
            AddEntry(panel, "v1.0.0", "2026-12-17", false,
                L("版本概览：万物工厂存档管理器首版，从工具箱中抽出存档导入/管理功能，基于 UI-Template v2.0.0 深色玻璃卡片骨架。", "Release overview: first release of the Fakutori Save Manager, extracted from the toolbox; built on the UI-Template v2.0.0 dark glass-panel shell."),
                L("自动检测 Fakutori 存档目录，列出 Saves/*.es3、global.es3、options.es3。", "Automatically detects the Fakutori save directory and lists Saves/*.es3, global.es3 and options.es3."),
                L("拖拽或点选 .es3 导入到游戏存档目录，同名存档弹覆盖确认；条目支持打开目录与删除。", "Drag or pick .es3 files to import into the game save dir with overwrite confirmation; entries support opening the folder and deleting."),
                L("左侧悬浮图标栏含主页、设置；设置页提供界面语言、自定义背景、退出到托盘、更新日志与关于。", "The floating rail keeps Home and Settings; the settings page offers UI language, custom background, minimize to tray, changelog and about."));
            scroll.Content = panel;
            grid.Children.Add(scroll);
            dialog.Content = grid;
            return dialog;
        }

        public static FluentWindow CreateAbout(Window owner, string uiLanguage)
        {
            // Reuse the changelog's exact FluentWindow, TitleBar, ScrollViewer and card composition.
            var dialog = Create(owner, uiLanguage);
            dialog.Title = L("关于万物工厂存档管理器", "About Fakutori Save Manager");
            var grid = (Grid)dialog.Content;
            ((TitleBar)grid.Children[0]).Title = dialog.Title;
            var scroll = (ScrollViewer)grid.Children[1];
            var panel = (StackPanel)scroll.Content;
            panel.Children.Clear();
            var intro = Text(L("查看万物工厂存档管理器的版本、项目概况与界面说明。", "Version, overview and interface notes."), true);
            intro.Margin = new Thickness(0, 0, 0, 16);
            panel.Children.Add(intro);
            AddAuthorCard(panel);
            AddCard(panel, L("版权归属", "Copyright"), L("归属作者所有", "All rights reserved by the author"), true, SymbolRegular.Shield24,
                L("本作归属 " + AuthorName + "，最终解释权归作者所有。", "This work belongs to " + AuthorName + "; the author holds the final right of interpretation."),
                L("任何人不得随意修改、转发或魔改本作及其衍生版本。", "No one may modify, redistribute or rework this work or its derivatives without permission."),
                L("转载、引用或二次分发请先征得作者同意，并保留作者署名与来源。", "Quoting or redistributing requires the author's consent, with the author credit and source kept."),
                L("作者主页：哔哩哔哩 " + BilibiliUrl, "Author page: Bilibili " + BilibiliUrl));
            AddCard(panel, AppVersion.Label(language), L("项目概况", "Overview"), false, SymbolRegular.AppGeneric24,
                L("独立存档工具，界面使用 Fluent 深色风格。", "A standalone save manager with a Fluent dark interface."),
                L("左侧图标栏包含主页、模组、设置三个入口。", "The left icon rail contains the Home, Mods and Settings entries."),
                L("主页为存档管理页：检测存档目录、列出 .es3，支持拖拽导入、打开目录与删除。", "The home page manages saves: it detects the save dir, lists .es3 files, and supports drag import, opening the folder and deleting."),
                L("模组页分两页：「蓝图框选无上限」页是本作自带的「模组前置（BepInEx 前置包）」+「蓝图框选无上限」模组；「FakutoriModLoader」页是另一位作者的「加载器前置（FakutoriModLoader，含 FactoryMenu 管理器）」+「FactoryBlueprints（蓝图扩容）」。安装包全部内嵌，一键自动放到游戏目录，无需手动复制文件；两套前置共用 BepInEx 目录，只能启用一套（切换会确认后替换）。支持「打开模组压缩包」与拖拽 .zip，自动检测是否为本游戏模组并列入「已识别的模组」。", "Mods page has two tabs: Unlimited blueprint selection (built-in BepInEx prerequisite pack + the blueprint mod) and FakutoriModLoader (the other author's loader with FactoryMenu + FactoryBlueprints). All payloads are embedded and placed automatically; the two prerequisites share one BepInEx folder so only one can be active (switching confirms and replaces). Open mod package and drag-and-drop .zip detect whether an archive is a Fakutori mod and list it under Recognized mods."),
                L("内置蓝图框选无上限模组 v1.2.0：解除「创建蓝图」15×15 框选上限；未装 FactoryMenu 时在主菜单提供原版样式「模组」入口，已装 FactoryMenu 时主菜单入口交给它、不再重复注入按钮。", "Embedded Unlimited blueprint selection mod v1.2.0: removes the 15×15 create-blueprint selection cap; it supplies its own native-style Mods entry when FactoryMenu is absent and leaves the entry to FactoryMenu when present."));
            AddCard(panel, L("界面来源与许可", "Interface and licenses"), L("控件与字体", "Controls and fonts"), false, SymbolRegular.LockClosed24,
                L("使用 WPF-UI 4.3.0 控件与 Fluent 图标。", "Uses WPF-UI 4.3.0 controls and Fluent icons."),
                L("WPF-UI 遵循 MIT 许可；MiSans 字体版权归北京小米移动软件有限公司所有。", "WPF-UI follows the MIT license; the MiSans font is copyright Beijing Xiaomi Mobile Software Co., Ltd."),
                L("运行需要 Windows .NET Framework 4.8。", "Requires Windows .NET Framework 4.8."));
            return dialog;
        }

        public static void Show(Window owner, string uiLanguage) { Create(owner, uiLanguage).ShowDialog(); }
        public static void ShowAbout(Window owner, string uiLanguage) { CreateAbout(owner, uiLanguage).ShowDialog(); }
    }
}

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
            AddEntry(panel, "v" + AppVersion.Number, "2026-12-23", true,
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
                L("模组页：用图形化开关分别管理 BepInEx 前置包与蓝图框选无上限模组，内嵌安装包，可一键安装/卸载。", "Mods page: graphical switches manage the BepInEx prerequisite pack and the Unlimited blueprint selection mod, with embedded payloads for one-click install/remove."),
                L("内置蓝图框选无上限模组 v1.1.0：解除「创建蓝图」15×15 框选上限，并在游戏主菜单新增原版样式的「模组」按钮，点开可见原版 UI 背景面板制作的模组列表（名称 + 版本）。", "Embedded Unlimited blueprint selection mod v1.1.0: removes the 15×15 create-blueprint selection cap and adds a native-style Mods button on the main menu that opens a mod list panel built from the game's original UI background panel (name + version)."));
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

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Wpf.Ui.Controls;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;
using Path = System.IO.Path;
using TextBlock = System.Windows.Controls.TextBlock;

namespace FakutoriSaveManager
{
    // 模组管理页（左侧第二个分栏）：用图形化 GlassSwitch 开关管理两个相互独立的对象——
    // ① 模组前置（BepInEx 前置包）；② 蓝图框选无上限（独立模组 DLL）。
    // 另有「模组压缩包」拖拽 / 打开区域：拖入或选择 .zip 后自动检测是否为本游戏模组，是则列入「已识别的模组」。
    // 页面所有按钮统一由 UiButtonHelper（Element UI 风格）创建。
    public sealed class ModsPage : System.Windows.Controls.Page
    {
        private readonly string configDir;
        private readonly bool verifyMode;
        private string language = "zh-CN";
        private string note = "";
        private string packageNote = "";
        private string activeTab = "blueprint";
        private readonly List<ModPackageInfo> recognizedMods = new List<ModPackageInfo>();
        private readonly ScrollViewer scroll;
        private readonly StackPanel content;
        private bool loading;

        public ModsPage(string configDirectory, bool verifyMode = false)
        {
            configDir = configDirectory;
            this.verifyMode = verifyMode;
            scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                CanContentScroll = false,
                PanningMode = PanningMode.VerticalOnly
            };
            content = new StackPanel { Margin = new Thickness(24, 18, 24, 24) };
            scroll.Content = content;
            Content = scroll;
            Loaded += delegate { Render(); };
        }

        private string L(string zh, string en) { return language == "en-US" ? en : zh; }
        private string OverrideFile { get { return Path.Combine(configDir, "gamepath.txt"); } }

        public ScrollViewer Scroll { get { return scroll; } }

        public void SetLanguage(string lang)
        {
            string normalized = lang == "en-US" ? "en-US" : "zh-CN";
            if (language == normalized) return;
            language = normalized;
            if (IsLoaded) QueueRender();
        }

        // 用户手动选择过的游戏目录优先；否则按 Steam 安装信息自动探测。
        private string ResolveGameDir()
        {
            try
            {
                if (File.Exists(OverrideFile))
                {
                    string saved = File.ReadAllText(OverrideFile).Trim().Trim('"');
                    if (GameLocator.IsValidGameDir(saved)) return saved;
                }
            }
            catch { }
            return GameLocator.Detect();
        }

        private void QueueRender()
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(Render)); return; }
            Dispatcher.BeginInvoke(new Action(Render), DispatcherPriority.Background);
        }

        private TextBlock Text(string value, bool secondary)
        {
            var text = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap };
            text.SetResourceReference(TextBlock.ForegroundProperty, secondary ? "TextFillColorSecondaryBrush" : "TextFillColorPrimaryBrush");
            if (secondary) { text.FontSize = 12; text.Margin = new Thickness(0, 4, 0, 0); }
            return text;
        }

        private TextBlock SectionTitle(string value)
        {
            var text = new TextBlock { Text = value, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 0, 0, 8) };
            text.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            return text;
        }

        private void Render()
        {
            if (content == null) return;
            loading = true;
            content.Children.Clear();
            string gameDir = ResolveGameDir();
            bool hasGame = gameDir != null;
            bool bep = hasGame && ModInstaller.IsOwnPrerequisiteInstalled(gameDir);
            bool mod = hasGame && ModInstaller.IsBlueprintModInstalled(gameDir);
            bool loader = hasGame && ModInstaller.IsLoaderMenuInstalled(gameDir);
            bool running = hasGame && ModInstaller.IsGameRunning();

            content.Children.Add(SectionTitle(L("游戏目录", "Game folder")));
            content.Children.Add(BuildGameDirCard(gameDir));

            if (running)
            {
                var runTip = Text(L("游戏正在运行：请先完全退出游戏，再切换下面的开关。", "The game is running. Exit it completely before toggling the switches below."), true);
                runTip.Margin = new Thickness(4, 8, 4, 0);
                content.Children.Add(runTip);
            }
            if (note.Length > 0)
            {
                var noteText = Text(note, true);
                noteText.Margin = new Thickness(4, 8, 4, 0);
                noteText.Tag = "ModsNote";
                content.Children.Add(noteText);
            }

            var packageTitle = SectionTitle(L("模组压缩包", "Mod packages"));
            packageTitle.Margin = new Thickness(2, 18, 0, 8);
            content.Children.Add(packageTitle);
            content.Children.Add(BuildModPackageCard());
            if (recognizedMods.Count > 0)
            {
                var recognizedTitle = SectionTitle(L("已识别的模组（" + recognizedMods.Count + "）", "Recognized mods (" + recognizedMods.Count + ")"));
                recognizedTitle.Margin = new Thickness(2, 18, 0, 8);
                content.Children.Add(recognizedTitle);
                for (int i = 0; i < recognizedMods.Count; i++) content.Children.Add(BuildRecognizedModCard(recognizedMods[i]));
            }

            var togglesTitle = SectionTitle(L("模组开关", "Mod toggles"));
            togglesTitle.Margin = new Thickness(2, 18, 0, 8);
            content.Children.Add(togglesTitle);

            // 模组页内的分页：第 1 页是本作自带方案（BepInEx 前置包 + 蓝图框选无上限），
            // 第 2 页把另一位作者的两项内容放在一起（FakutoriModLoader 加载器 + FactoryBlueprints）。
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            var tabBlueprint = activeTab == TabBlueprint
                ? UiButtonHelper.Primary(L("蓝图框选无上限", "Unlimited blueprint selection"), delegate { SwitchTab(TabBlueprint); })
                : UiButtonHelper.Default(L("蓝图框选无上限", "Unlimited blueprint selection"), delegate { SwitchTab(TabBlueprint); });
            tabBlueprint.Tag = "ModsTab_blueprint";
            tabBlueprint.Margin = new Thickness(0, 0, 8, 0);
            tabs.Children.Add(tabBlueprint);
            var tabFactory = activeTab == TabFactoryBlueprints
                ? UiButtonHelper.Primary("FakutoriModLoader", delegate { SwitchTab(TabFactoryBlueprints); })
                : UiButtonHelper.Default("FakutoriModLoader", delegate { SwitchTab(TabFactoryBlueprints); });
            tabFactory.Tag = "ModsTab_factoryblueprints";
            tabs.Children.Add(tabFactory);
            content.Children.Add(tabs);

            if (activeTab == TabFactoryBlueprints)
            {
                content.Children.Add(BuildSwitchCard(
                    SymbolRegular.PlugConnected24,
                    L("加载器前置（FakutoriModLoader）", "Loader prerequisite (FakutoriModLoader)"),
                    L("另一位作者的加载器整包 v0.2.0-beta.1 · BepInEx 5.4.23.6 + 内置管理器 FactoryMenu · 一键解压到游戏根目录，主菜单会出现「模组」按钮（模组列表 / 启停 / 配置）", "Third-party loader v0.2.0-beta.1 · BepInEx 5.4.23.6 + built-in manager FactoryMenu · extracted into the game root so the main menu gets a Mods button (list / toggles / config)"),
                    loader, hasGame, OnLoaderPackChanged, "LoaderPack"));
                bool factory = hasGame && ModInstaller.IsFactoryBlueprintsInstalled(gameDir);
                content.Children.Add(BuildSwitchCard(
                    SymbolRegular.Grid24,
                    L("FactoryBlueprints（蓝图扩容）", "FactoryBlueprints (larger blueprints)"),
                    L("另一位作者的第三方模组 · 预加载补丁 BepInEx\\patchers\\FactoryBlueprints.dll · 蓝图边长默认 64 格（可在 BepInEx\\config\\FactoryBlueprints.cfg 调整 15–128 格）· 内置 FactoryBlueprints-1.0.zip",
                        "Third-party mod by another author · preloader patcher BepInEx\\patchers\\FactoryBlueprints.dll · blueprint side length defaults to 64 tiles (tune 15–128 in BepInEx\\config\\FactoryBlueprints.cfg) · bundles FactoryBlueprints-1.0.zip"),
                    factory, hasGame, OnFactoryBlueprintsChanged, "FactoryBlueprints"));
            }
            else
            {
                content.Children.Add(BuildSwitchCard(
                    SymbolRegular.PlugConnected24,
                    L("模组前置（BepInEx 前置包）", "Mod prerequisite (BepInEx pack)"),
                    L("本作自带的 BepInEx 5.4.23.6 加载器前置包 · 所有模组运行必需的加载器 · 独立前置包", "Built-in BepInEx 5.4.23.6 loader pack · prerequisites for every mod · separate pack"),
                    bep, hasGame, OnPrerequisiteChanged, "Prerequisite"));
                content.Children.Add(BuildSwitchCard(
                    SymbolRegular.PuzzlePiece24,
                    L("蓝图框选无上限", "Unlimited blueprint selection"),
                    L("解除创建蓝图 15×15 的框选限制，与复制工具一致 · 独立模组 DLL v1.2.1 · 自动放进 BepInEx\\plugins", "Removes the 15×15 limit when selecting a blueprint, matching the copy tool · standalone mod DLL v1.2.0 · placed into BepInEx\\plugins automatically"),
                    mod, hasGame, OnModChanged, "BlueprintUnlimited"));
            }
            loading = false;
        }

        private const string TabBlueprint = "blueprint";
        private const string TabFactoryBlueprints = "factoryblueprints";

        private void SwitchTab(string tab)
        {
            if (activeTab == tab) return;
            activeTab = tab;
            QueueRender();
        }

        private void OnFactoryBlueprintsChanged(bool turnOn)
        {
            string gameDir = ResolveGameDir();
            if (CanToggle(gameDir))
            {
                if (turnOn && !ModInstaller.IsLoaderMenuInstalled(gameDir))
                {
                    note = L("请先在本页开启「加载器前置（FakutoriModLoader）」，再开启「FactoryBlueprints」。", "Turn on the loader prerequisite (FakutoriModLoader) on this tab before enabling FactoryBlueprints.");
                }
                else if (turnOn)
                {
                    try
                    {
                        ModInstaller.InstallFactoryBlueprints(gameDir);
                        note = L("已安装「FactoryBlueprints」模组（预加载补丁），重启游戏后生效。", "FactoryBlueprints installed. Restart the game to take effect.");
                    }
                    catch (Exception ex) { note = L("安装 FactoryBlueprints 失败：", "Failed to install FactoryBlueprints: ") + ex.Message; }
                }
                else
                {
                    try
                    {
                        ModInstaller.UninstallFactoryBlueprints(gameDir);
                        note = L("已卸载「FactoryBlueprints」模组。", "FactoryBlueprints removed.");
                    }
                    catch (Exception ex) { note = L("卸载 FactoryBlueprints 失败：", "Failed to remove FactoryBlueprints: ") + ex.Message; }
                }
            }
            QueueRender();
        }

        // 「模组压缩包」卡片：与存档页同款的虚线拖拽区 + 「打开模组压缩包」按钮 + 识别结果提示。
        private Border BuildModPackageCard()
        {
            var card = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 4) };
            card.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorSecondaryBrush");
            var stack = new StackPanel();
            stack.Children.Add(BuildModDropZone());

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            var open = UiButtonHelper.Primary(L("打开模组压缩包", "Open mod package"), PickModPackage);
            open.Margin = new Thickness(0, 0, 8, 0);
            open.Tag = "OpenModPackageButton";
            buttons.Children.Add(open);
            stack.Children.Add(buttons);

            if (packageNote.Length > 0)
            {
                var noteText = Text(packageNote, true);
                noteText.Margin = new Thickness(2, 10, 2, 0);
                noteText.Tag = "ModPackageNote";
                stack.Children.Add(noteText);
            }
            card.Child = stack;
            return card;
        }

        // 与存档页 BuildDropZone 同样的虚线拖拽区样式：支持拖入 .zip，点击等同「打开模组压缩包」。
        private Grid BuildModDropZone()
        {
            var zone = new Grid
            {
                Height = 130,
                AllowDrop = true,
                Cursor = Cursors.Hand,
                Tag = "ModPackageDropZone"
            };

            var rect = new Rectangle { RadiusX = 8, RadiusY = 8, StrokeThickness = 1 };
            rect.SetResourceReference(Rectangle.FillProperty, "SolidBackgroundFillColorSecondaryBrush");
            rect.SetResourceReference(Rectangle.StrokeProperty, "StrokeColorDefaultBrush");
            rect.StrokeDashArray = new DoubleCollection { 6, 4 };
            zone.Children.Add(rect);

            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var icon = new SymbolIcon(SymbolRegular.ArrowUpload24)
            {
                Width = 32, Height = 32, Margin = new Thickness(0, 0, 0, 10),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            stack.Children.Add(icon);

            var primary = new TextBlock
            {
                Text = L("将模组压缩包拖拽到此处，或点击「打开模组压缩包」", "Drop a mod package here, or click \"Open mod package\""),
                FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center
            };
            primary.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            stack.Children.Add(primary);

            var hint = new TextBlock
            {
                Text = L("支持 .zip 模组压缩包，拖入后自动检测是否为本游戏模组", "Supports .zip mod packages; each archive is checked to see whether it is a Fakutori mod"),
                FontSize = 12, Margin = new Thickness(0, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            stack.Children.Add(hint);
            zone.Children.Add(stack);

            zone.MouseLeftButtonUp += delegate { PickModPackage(); };
            zone.DragEnter += delegate { rect.SetResourceReference(Rectangle.StrokeProperty, "SystemAccentColorPrimaryBrush"); };
            zone.DragLeave += delegate { rect.SetResourceReference(Rectangle.StrokeProperty, "StrokeColorDefaultBrush"); };
            zone.Drop += delegate (object sender, DragEventArgs e)
            {
                rect.SetResourceReference(Rectangle.StrokeProperty, "StrokeColorDefaultBrush");
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                var raw = (string[])e.Data.GetData(DataFormats.FileDrop);
                var expanded = new List<string>();
                foreach (string path in raw)
                {
                    try
                    {
                        if (Directory.Exists(path)) expanded.AddRange(Directory.GetFiles(path, "*.zip", SearchOption.AllDirectories));
                        else expanded.Add(path);
                    }
                    catch { }
                }
                AcceptModPackages(expanded.ToArray());
            };
            return zone;
        }

        private Border BuildRecognizedModCard(ModPackageInfo info)
        {
            var card = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 0, 8), Tag = "RecognizedModCard" };
            card.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorSecondaryBrush");

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = new SymbolIcon(SymbolRegular.PuzzlePiece24)
            {
                Width = 28, Height = 28, Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            Grid.SetColumn(icon, 0);
            grid.Children.Add(icon);

            var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var name = Text(info.FileName, false);
            name.FontSize = 14;
            name.FontWeight = FontWeights.SemiBold;
            name.Margin = new Thickness(0);
            body.Children.Add(name);

            string meta = L("万物工厂模组", "Fakutori mod") + " · " + FormatSize(info.SizeBytes);
            if (info.DllNames.Count > 0) meta += L(" · DLL：", " · DLL: ") + string.Join("、", info.DllNames.ToArray());
            if (!string.IsNullOrEmpty(info.PluginGuid)) meta += L(" · 标识：", " · ID: ") + info.PluginGuid;
            var metaText = Text(meta, true);
            metaText.Margin = new Thickness(0, 4, 0, 0);
            body.Children.Add(metaText);
            Grid.SetColumn(body, 1);
            grid.Children.Add(body);

            var open = UiButtonHelper.Default(L("打开所在目录", "Open folder"), delegate { OpenModContainingFolder(info); });
            open.VerticalAlignment = VerticalAlignment.Center;
            open.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetColumn(open, 2);
            grid.Children.Add(open);

            card.Child = grid;
            return card;
        }

        private void PickModPackage()
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Filter = L("模组压缩包 (*.zip)|*.zip", "Mod packages (*.zip)|*.zip"),
                    Multiselect = true,
                    Title = L("选择模组压缩包", "Choose a mod package")
                };
                if (dialog.ShowDialog() == true) AcceptModPackages(dialog.FileNames);
            }
            catch (Exception ex)
            {
                packageNote = L("打开模组压缩包失败：", "Failed to open the mod package: ") + ex.Message;
                QueueRender();
            }
        }

        // 逐个检测拖入 / 选择的压缩包：是万物工厂模组就加入列表，否则给出不是本游戏模组的提示。
        private void AcceptModPackages(string[] paths)
        {
            if (paths == null || paths.Length == 0) return;
            int added = 0, rejected = 0;
            string lastReason = "";
            foreach (string path in paths)
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
                ModPackageInfo info = ModPackageInspector.Inspect(path);
                if (info.Kind == ModPackageKind.FakutoriMod)
                {
                    int existing = recognizedMods.FindIndex(m => string.Equals(m.ZipPath, info.ZipPath, StringComparison.OrdinalIgnoreCase));
                    if (existing >= 0) recognizedMods[existing] = info; else recognizedMods.Add(info);
                    added++;
                }
                else
                {
                    rejected++;
                    lastReason = info.FileName + L("：", ": ") + DescribeRejected(info);
                }
            }
            if (added > 0 && rejected == 0)
            {
                packageNote = L("已识别 " + added + " 个万物工厂模组压缩包，已加入下方「已识别的模组」列表。",
                    "Recognised " + added + " Fakutori mod package(s); added to the Recognized mods list below.");
            }
            else if (added > 0)
            {
                packageNote = L("已识别 " + added + " 个万物工厂模组压缩包，已加入列表；另有 " + rejected + " 个文件不是本游戏模组，已忽略（" + lastReason + "）。",
                    "Recognised " + added + " Fakutori mod package(s) and added them to the list; " + rejected + " other file(s) were ignored (" + lastReason + ").");
            }
            else
            {
                packageNote = L("未识别到万物工厂模组：", "No Fakutori mod recognised: ") + lastReason;
            }
            QueueRender();
        }

        private string DescribeRejected(ModPackageInfo info)
        {
            switch (info.Kind)
            {
                case ModPackageKind.PrerequisitePack:
                    return (info.DllNames.Count > 0
                        ? L("这是 BepInEx 前置包 / 模组加载器整包（内含 " + string.Join("、", info.DllNames.ToArray()) + "），不是单独的模组压缩包。", "this is the BepInEx prerequisite / mod loader pack (bundles " + string.Join(", ", info.DllNames.ToArray()) + "), not a standalone mod package.")
                        : L("这是 BepInEx 前置包 / 模组加载器整包，不是模组压缩包，请用上方的「模组前置」开关安装。", "this is the BepInEx prerequisite / mod loader pack, not a mod package; use the prerequisite switch above."));
                case ModPackageKind.OtherBepInExMod:
                    return L("这是 BepInEx 插件，但不是万物工厂（Fakutori）的模组。", "this is a BepInEx plugin, but not a Fakutori mod.");
                case ModPackageKind.NotZip:
                    return L("不是 .zip 压缩包。", "not a .zip archive.");
                case ModPackageKind.NotModPackage:
                    return L("压缩包里没有找到 BepInEx 模组 DLL。", "no BepInEx mod DLL was found inside.");
                default:
                    return L("无法读取压缩包：", "cannot read the archive: ") + (info.Message ?? "");
            }
        }

        private static void OpenModContainingFolder(ModPackageInfo info)
        {
            try
            {
                string folder = string.IsNullOrEmpty(info.ZipPath) ? null : Path.GetDirectoryName(info.ZipPath);
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch { }
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024 * 1024) return (bytes / 1024.0 / 1024.0).ToString("0.0") + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            return bytes + " B";
        }

        private Border BuildGameDirCard(string gameDir)
        {
            var card = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 4) };
            card.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorSecondaryBrush");
            var stack = new StackPanel();

            var label = Text(L("当前游戏目录", "Current game folder"), true);
            label.Margin = new Thickness(0, 0, 0, 4);
            stack.Children.Add(label);

            var path = new TextBlock
            {
                Text = gameDir ?? L("未检测到游戏，请点击「选择游戏目录」指定包含 Fakutori.exe 的文件夹。", "Game not found. Choose the folder that contains Fakutori.exe."),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };
            path.SetResourceReference(TextBlock.ForegroundProperty, gameDir != null ? "TextFillColorPrimaryBrush" : "TextFillColorSecondaryBrush");
            path.Tag = "GameDirPath";
            stack.Children.Add(path);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var recheck = UiButtonHelper.Primary(L("重新检测", "Detect again"), ReDetect);
            recheck.Margin = new Thickness(0, 0, 8, 0);
            buttons.Children.Add(recheck);

            var open = UiButtonHelper.Default(L("打开游戏目录", "Open folder"), OpenGameFolder);
            open.Margin = new Thickness(0, 0, 8, 0);
            open.IsEnabled = gameDir != null;
            buttons.Children.Add(open);

            buttons.Children.Add(UiButtonHelper.Default(L("选择游戏目录", "Choose folder"), ChooseGameFolder));
            stack.Children.Add(buttons);

            card.Child = stack;
            return card;
        }

        private Border BuildSwitchCard(SymbolRegular symbol, string title, string description, bool installed, bool enabled, Action<bool> changed, string tag)
        {
            var card = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 12) };
            card.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorSecondaryBrush");
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = new SymbolIcon(symbol) { Width = 32, Height = 32, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            Grid.SetColumn(icon, 0);
            grid.Children.Add(icon);

            var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var titleBlock = Text(title, false);
            titleBlock.FontSize = 14;
            titleBlock.FontWeight = FontWeights.SemiBold;
            titleBlock.Margin = new Thickness(0);
            body.Children.Add(titleBlock);
            var desc = Text(description, true);
            desc.Margin = new Thickness(0, 4, 8, 0);
            body.Children.Add(desc);
            Grid.SetColumn(body, 1);
            grid.Children.Add(body);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            var chip = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            chip.SetResourceReference(Border.BackgroundProperty, "ChipBackgroundBrush");
            var chipText = new TextBlock { Text = installed ? L("已安装", "Installed") : L("未安装", "Not installed"), FontSize = 11 };
            chipText.SetResourceReference(TextBlock.ForegroundProperty, installed ? "TextFillColorPrimaryBrush" : "TextFillColorTertiaryBrush");
            chip.Child = chipText;
            chip.Tag = tag + "Status";
            right.Children.Add(chip);

            // 与其他设置条目一致的 GlassSwitch 开关样式。
            var toggle = new ToggleButton
            {
                Style = (Style)Application.Current.Resources["GlassSwitch"],
                IsChecked = installed,
                IsEnabled = enabled,
                VerticalAlignment = VerticalAlignment.Center,
                Tag = tag + "Switch"
            };
            toggle.Checked += delegate { if (!loading) changed(true); };
            toggle.Unchecked += delegate { if (!loading) changed(false); };
            right.Children.Add(toggle);
            Grid.SetColumn(right, 2);
            grid.Children.Add(right);

            card.Child = grid;
            return card;
        }

        private void ReDetect()
        {
            try { if (File.Exists(OverrideFile)) File.Delete(OverrideFile); } catch { }
            note = L("已重新检测游戏目录。", "Game folder detected again.");
            QueueRender();
        }

        private void OpenGameFolder()
        {
            string gameDir = ResolveGameDir();
            if (gameDir == null) { note = L("未检测到游戏目录。", "Game folder not found."); QueueRender(); return; }
            try { Process.Start("explorer.exe", "\"" + gameDir + "\""); }
            catch (Exception ex) { note = ex.Message; QueueRender(); }
        }

        private void ChooseGameFolder()
        {
            try
            {
                using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dialog.Description = L("选择包含 Fakutori.exe 的游戏目录", "Choose the game folder that contains Fakutori.exe");
                    string current = ResolveGameDir();
                    if (current != null) dialog.SelectedPath = current;
                    if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                    string picked = dialog.SelectedPath;
                    if (!GameLocator.IsValidGameDir(picked))
                    {
                        note = L("所选文件夹里没有 Fakutori.exe，请选择游戏根目录。", "The chosen folder does not contain Fakutori.exe.");
                        QueueRender();
                        return;
                    }
                    Directory.CreateDirectory(configDir);
                    File.WriteAllText(OverrideFile, picked);
                    note = L("已保存游戏目录。", "Game folder saved.");
                    QueueRender();
                }
            }
            catch (Exception ex)
            {
                note = L("选择游戏目录失败：", "Failed to choose the game folder: ") + ex.Message;
                QueueRender();
            }
        }

        // 切换前的通用检查：游戏目录可用且游戏未在运行。
        private bool CanToggle(string gameDir)
        {
            if (gameDir == null) { note = L("未检测到游戏目录，请先点击「选择游戏目录」。", "Game folder not found. Choose it first."); return false; }
            if (ModInstaller.IsGameRunning())
            {
                note = L("游戏正在运行，请先完全退出游戏再切换开关。", "The game is running. Exit it completely before toggling.");
                if (!verifyMode)
                {
                    MessageBox.Show(L("检测到《万物工厂》正在运行，文件被占用时无法安装。\n\n请先从游戏里退出（完全关闭游戏窗口），再回来点击开关，即可自动安装，无需手动复制文件。", "Fakutori is running; files cannot be installed while they are in use.\n\nQuit the game completely, then click the switch again to install automatically."), L("游戏正在运行", "Game is running"), MessageBoxButton.OK, MessageBoxImage.Information);
                }
                return false;
            }
            return true;
        }

        // 第 1 页「模组前置（BepInEx 前置包）」：本作自带的 BepInEx 5.4.23.6 前置包。
        // 与另一位作者的 FakutoriModLoader 共用同一个 BepInEx 目录，两套前置只能留一套。
        private void OnPrerequisiteChanged(bool turnOn)
        {
            string gameDir = ResolveGameDir();
            if (CanToggle(gameDir))
            {
                if (turnOn)
                {
                    bool replaced = false;
                    if (ModInstaller.IsLoaderMenuInstalled(gameDir))
                    {
                        bool confirmed = verifyMode;
                        if (!verifyMode)
                        {
                            confirmed = MessageBox.Show(L("当前已安装另一位作者的「FakutoriModLoader 加载器」（可能还装有 FactoryBlueprints）。\n\n两个前置共用同一个 BepInEx 目录，不能同时启用。继续会用「BepInEx 前置包」替换它，并移除已安装的模组（FactoryBlueprints 等），是否继续？", "The other author's FakutoriModLoader pack is installed (possibly with FactoryBlueprints).\n\nBoth prerequisites share the same BepInEx folder and cannot be active together. Continue to replace it with the BepInEx pack and remove the installed mod(s)?"), L("替换模组前置", "Replace prerequisite"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
                        }
                        if (!confirmed) { note = L("已取消替换模组前置。", "Replacing the prerequisite was cancelled."); QueueRender(); return; }
                        ModInstaller.UninstallBepInEx(gameDir);
                        replaced = true;
                    }
                    try
                    {
                        ModInstaller.InstallBepInEx(gameDir);
                        note = replaced
                            ? L("已用「BepInEx 前置包」替换另一位作者的加载器（已安装的模组一并移除），重启游戏后生效。", "Replaced the other author's loader with the BepInEx pack (installed mods removed). Restart the game to take effect.")
                            : L("已安装模组前置（BepInEx 前置包），重启游戏后生效。", "Prerequisite installed. Restart the game to take effect.");
                    }
                    catch (Exception ex) { note = L("安装前置失败：", "Failed to install the prerequisite: ") + ex.Message; }
                }
                else
                {
                    bool modOn = ModInstaller.IsBlueprintModInstalled(gameDir);
                    bool confirmed = true;
                    if (modOn && !verifyMode)
                    {
                        confirmed = MessageBox.Show(L("关闭前置会同时移除已安装的「蓝图框选无上限」模组，是否继续？", "Turning off the prerequisite also removes the installed blueprint mod. Continue?"), L("关闭模组前置", "Disable prerequisite"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
                    }
                    if (confirmed)
                    {
                        try
                        {
                            ModInstaller.UninstallBepInEx(gameDir);
                            note = modOn
                                ? L("已卸载模组前置，并同时移除了「蓝图框选无上限」模组。", "Prerequisite removed together with the blueprint mod.")
                                : L("已卸载模组前置。", "Prerequisite removed.");
                        }
                        catch (Exception ex) { note = L("卸载前置失败：", "Failed to remove the prerequisite: ") + ex.Message; }
                    }
                }
            }
            QueueRender();
        }

        // 第 2 页「加载器前置（FakutoriModLoader）」：另一位作者的加载器整包（BepInEx + 内置管理器 FactoryMenu）。
        private void OnLoaderPackChanged(bool turnOn)
        {
            string gameDir = ResolveGameDir();
            if (CanToggle(gameDir))
            {
                if (turnOn)
                {
                    bool replaced = false;
                    if (ModInstaller.IsOwnPrerequisiteInstalled(gameDir))
                    {
                        bool confirmed = verifyMode;
                        if (!verifyMode)
                        {
                            string extra = ModInstaller.IsBlueprintModInstalled(gameDir)
                                ? L("\n\n已安装的「蓝图框选无上限」模组也会一并移除。", "\n\nThe installed blueprint mod will be removed too.")
                                : "";
                            confirmed = MessageBox.Show(L("当前已安装本作的「BepInEx 前置包」。" + extra + "\n\n两个前置共用同一个 BepInEx 目录，不能同时启用。继续会用「FakutoriModLoader 加载器」替换它，是否继续？", "The built-in BepInEx pack is installed." + extra + "\n\nBoth prerequisites share the same BepInEx folder and cannot be active together. Continue to replace it with the FakutoriModLoader pack?"), L("替换模组前置", "Replace prerequisite"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
                        }
                        if (!confirmed) { note = L("已取消替换模组前置。", "Replacing the prerequisite was cancelled."); QueueRender(); return; }
                        ModInstaller.UninstallBepInEx(gameDir);
                        replaced = true;
                    }
                    try
                    {
                        ModInstaller.InstallLoaderPack(gameDir);
                        note = replaced
                            ? L("已用「FakutoriModLoader 加载器」替换 BepInEx 前置包（原模组一并移除），重启游戏后主菜单会出现「模组」按钮。", "Replaced the BepInEx pack with FakutoriModLoader (previous mods removed). Restart the game to see the Mods button on the main menu.")
                            : L("已安装 FakutoriModLoader 加载器（含 FactoryMenu 管理器），重启游戏后主菜单会出现「模组」按钮。", "FakutoriModLoader (with FactoryMenu) installed. Restart the game to see the Mods button on the main menu.");
                    }
                    catch (Exception ex) { note = L("安装加载器失败：", "Failed to install the loader: ") + ex.Message; }
                }
                else
                {
                    bool modOn = ModInstaller.IsFactoryBlueprintsInstalled(gameDir);
                    bool confirmed = true;
                    if (modOn && !verifyMode)
                    {
                        confirmed = MessageBox.Show(L("关闭加载器会同时移除已安装的「FactoryBlueprints」模组，是否继续？", "Turning off the loader also removes the installed FactoryBlueprints mod. Continue?"), L("关闭加载器前置", "Disable loader"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
                    }
                    if (confirmed)
                    {
                        try
                        {
                            ModInstaller.UninstallBepInEx(gameDir);
                            note = modOn
                                ? L("已卸载 FakutoriModLoader 加载器，并同时移除了「FactoryBlueprints」模组。", "Loader removed together with the FactoryBlueprints mod.")
                                : L("已卸载 FakutoriModLoader 加载器。", "Loader removed.");
                        }
                        catch (Exception ex) { note = L("卸载加载器失败：", "Failed to remove the loader: ") + ex.Message; }
                    }
                }
            }
            QueueRender();
        }

        private void OnModChanged(bool turnOn)
        {
            string gameDir = ResolveGameDir();
            if (CanToggle(gameDir))
            {
                if (turnOn && !ModInstaller.IsOwnPrerequisiteInstalled(gameDir))
                {
                    note = L("请先开启「模组前置」（BepInEx 前置包），再开启「蓝图框选无上限」。", "Turn on the mod prerequisite (BepInEx pack) before enabling the blueprint mod.");
                }
                else if (turnOn)
                {
                    try
                    {
                        ModInstaller.InstallBlueprintMod(gameDir);
                        note = L("已安装「蓝图框选无上限」模组，重启游戏后生效。", "Blueprint mod installed. Restart the game to take effect.");
                    }
                    catch (Exception ex) { note = L("安装模组失败：", "Failed to install the mod: ") + ex.Message; }
                }
                else
                {
                    try
                    {
                        ModInstaller.UninstallBlueprintMod(gameDir);
                        note = L("已卸载「蓝图框选无上限」模组。", "Blueprint mod removed.");
                    }
                    catch (Exception ex) { note = L("卸载模组失败：", "Failed to remove the mod: ") + ex.Message; }
                }
            }
            QueueRender();
        }

        private static int CountGlassSwitches(DependencyObject parent)
        {
            int count = 0;
            if (parent == null) return 0;
            var toggle = parent as ToggleButton;
            if (toggle != null && ReferenceEquals(toggle.Style, Application.Current.Resources["GlassSwitch"])) count++;
            int children = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < children; i++) count += CountGlassSwitches(VisualTreeHelper.GetChild(parent, i));
            return count;
        }        // 在临时目录里自检内嵌 payload 的安装 / 卸载，不触碰真实游戏目录。
        internal void Verify()
        {
            byte[] pack = ModInstaller.ReadPayloadBytes(ModInstaller.BepInExPackResource);
            byte[] plugin = ModInstaller.ReadPayloadBytes(ModInstaller.PluginResource);
            if (pack == null || pack.Length < 100000) throw new Exception("Embedded BepInEx pack resource is missing or too small.");
            if (plugin == null || plugin.Length < 1000) throw new Exception("Embedded blueprint mod DLL resource is missing or too small.");
            int toggles = CountGlassSwitches(content);
            if (toggles != 2) throw new Exception("Mods page should show two GlassSwitch toggles, got " + toggles + ".");
            if (FindByTag(content, "ModsTab_blueprint") == null || FindByTag(content, "ModsTab_factoryblueprints") == null) throw new Exception("Mods page is missing the sub-page tabs.");
            byte[] factoryPayload = ModInstaller.ReadPayloadBytes(ModInstaller.FactoryBlueprintsResource);
            if (factoryPayload == null || factoryPayload.Length < 1000) throw new Exception("Embedded FactoryBlueprints payload is missing or too small.");
            byte[] loaderPayload = ModInstaller.ReadPayloadBytes(ModInstaller.LoaderPackResource);
            if (loaderPayload == null || loaderPayload.Length < 100000) throw new Exception("Embedded FakutoriModLoader pack resource is missing or too small.");

            string tempRoot = Path.Combine(Path.GetTempPath(), "FakutoriSaveManager-mods-verify-" + Guid.NewGuid().ToString("N"));
            string game = Path.Combine(tempRoot, "Castelet");
            string empty = Path.Combine(tempRoot, "Empty");
            Directory.CreateDirectory(game);
            Directory.CreateDirectory(empty);
            try
            {
                File.WriteAllBytes(Path.Combine(game, GameLocator.GameExeName), new byte[] { 0 });
                if (!GameLocator.IsValidGameDir(game) || GameLocator.IsValidGameDir(empty) || GameLocator.IsValidGameDir(null)) throw new Exception("Game folder validation failed.");
                if (ModInstaller.IsBepInExInstalled(game) || ModInstaller.IsBlueprintModInstalled(game)) throw new Exception("Mods reported installed in an empty folder.");

                ModInstaller.InstallBepInEx(game);
                if (!ModInstaller.IsBepInExInstalled(game) || !ModInstaller.IsOwnPrerequisiteInstalled(game)) throw new Exception("BepInEx prerequisite was not installed.");
                if (ModInstaller.IsLoaderMenuInstalled(game)) throw new Exception("The built-in BepInEx pack must not bundle the FactoryMenu manager.");
                if (!File.Exists(Path.Combine(game, "doorstop_config.ini")) || !File.Exists(Path.Combine(game, "BepInEx", "core", "0Harmony.dll"))) throw new Exception("BepInEx prerequisite files are incomplete.");
                if (File.Exists(Path.Combine(game, "使用说明.txt"))) throw new Exception("Guide text should not be extracted into the game folder.");
                if (ModInstaller.IsBlueprintModInstalled(game)) throw new Exception("Prerequisite install must not install the blueprint mod.");

                ModInstaller.InstallBlueprintMod(game);
                if (!ModInstaller.IsBlueprintModInstalled(game)) throw new Exception("Blueprint mod DLL was not installed.");
                byte[] installed = File.ReadAllBytes(Path.Combine(game, "BepInEx", "plugins", ModInstaller.PluginFileName));
                if (installed.Length != plugin.Length) throw new Exception("Installed DLL size does not match the embedded payload.");
                for (int i = 0; i < installed.Length; i++) if (installed[i] != plugin[i]) throw new Exception("Installed DLL bytes do not match the embedded payload.");

                // 模拟在 FactoryMenu 里停用本模组（DLL 被改名为 .disabled）后，再从存档管理器重新开启：
                // 必须清掉 .disabled 副本，只保留一份生效的 DLL。
                string modDllPath = Path.Combine(game, "BepInEx", "plugins", ModInstaller.PluginFileName);
                File.Move(modDllPath, modDllPath + ".disabled");
                if (ModInstaller.IsBlueprintModInstalled(game)) throw new Exception("A .disabled mod DLL should count as not enabled.");
                ModInstaller.InstallBlueprintMod(game);
                if (!ModInstaller.IsBlueprintModInstalled(game) || File.Exists(modDllPath + ".disabled")) throw new Exception("Re-enabling the blueprint mod should clear the .disabled copy.");
                File.Move(modDllPath, modDllPath + ".removed");
                ModInstaller.InstallBlueprintMod(game);
                if (!ModInstaller.IsBlueprintModInstalled(game) || File.Exists(modDllPath + ".removed")) throw new Exception("Re-enabling the blueprint mod should clear the .removed copy.");

                ModInstaller.UninstallBlueprintMod(game);
                if (ModInstaller.IsBlueprintModInstalled(game)) throw new Exception("Blueprint mod DLL was not removed.");
                if (!ModInstaller.IsBepInExInstalled(game)) throw new Exception("Removing the mod must keep the prerequisite.");

                // 第三方模组 FactoryBlueprints（预加载补丁，装在 BepInEx/patchers）。
                if (ModInstaller.IsFactoryBlueprintsInstalled(game)) throw new Exception("FactoryBlueprints reported installed in a clean folder.");
                ModInstaller.InstallFactoryBlueprints(game);
                if (!ModInstaller.IsFactoryBlueprintsInstalled(game)) throw new Exception("FactoryBlueprints patcher was not installed.");
                if (!File.Exists(Path.Combine(game, "BepInEx", "patchers", ModInstaller.FactoryBlueprintsDllName))) throw new Exception("FactoryBlueprints.dll was not extracted into BepInEx/patchers.");
                if (!File.Exists(Path.Combine(game, "BepInEx", "docs", "FactoryBlueprints", "README.txt"))) throw new Exception("FactoryBlueprints README was not extracted into BepInEx/docs/FactoryBlueprints.");
                if (File.Exists(Path.Combine(game, "使用说明.txt"))) throw new Exception("Mod payloads must not extract a guide into the game folder.");
                ModInstaller.UninstallFactoryBlueprints(game);
                if (ModInstaller.IsFactoryBlueprintsInstalled(game) || Directory.Exists(Path.Combine(game, "BepInEx", "docs", "FactoryBlueprints"))) throw new Exception("FactoryBlueprints was not removed cleanly.");
                if (!ModInstaller.IsBepInExInstalled(game)) throw new Exception("Removing FactoryBlueprints must keep the prerequisite.");

                ModInstaller.InstallBlueprintMod(game);
                ModInstaller.InstallFactoryBlueprints(game);
                ModInstaller.UninstallBepInEx(game);
                if (ModInstaller.IsBepInExInstalled(game) || ModInstaller.IsLoaderMenuInstalled(game) || Directory.Exists(Path.Combine(game, "BepInEx")) || File.Exists(Path.Combine(game, "winhttp.dll"))) throw new Exception("BepInEx prerequisite was not fully removed.");
                if (ModInstaller.IsBlueprintModInstalled(game) || ModInstaller.IsFactoryBlueprintsInstalled(game)) throw new Exception("Mods should be removed together with the prerequisite.");

                // 另一位作者的 FakutoriModLoader 加载器整包（BepInEx 5.4.23.6 + FactoryMenu.dll）。
                ModInstaller.InstallLoaderPack(game);
                if (!ModInstaller.IsBepInExInstalled(game) || !ModInstaller.IsLoaderMenuInstalled(game)) throw new Exception("FakutoriModLoader pack was not installed.");
                if (ModInstaller.IsOwnPrerequisiteInstalled(game)) throw new Exception("With FactoryMenu present, the built-in BepInEx prerequisite should report not installed.");
                if (!File.Exists(Path.Combine(game, "BepInEx", "plugins", ModInstaller.LoaderMenuDllName))) throw new Exception("FactoryMenu.dll was not extracted from the loader pack.");
                if (!File.Exists(Path.Combine(game, "BepInEx", "docs", "FactoryMenu", "README.txt"))) throw new Exception("FactoryMenu docs were not extracted from the loader pack.");
                if (!File.Exists(Path.Combine(game, "doorstop_config.ini")) || !File.Exists(Path.Combine(game, "BepInEx", "core", "0Harmony.dll"))) throw new Exception("Loader pack files are incomplete.");
                ModInstaller.InstallFactoryBlueprints(game);
                if (!ModInstaller.IsFactoryBlueprintsInstalled(game)) throw new Exception("FactoryBlueprints patcher was not installed under the loader pack.");
                ModInstaller.UninstallBepInEx(game);
                if (ModInstaller.IsBepInExInstalled(game) || ModInstaller.IsLoaderMenuInstalled(game) || Directory.Exists(Path.Combine(game, "BepInEx")) || File.Exists(Path.Combine(game, "winhttp.dll"))) throw new Exception("Loader pack was not fully removed.");
                if (ModInstaller.IsBlueprintModInstalled(game) || ModInstaller.IsFactoryBlueprintsInstalled(game)) throw new Exception("Mods should be removed together with the loader pack.");

                VerifyModPackageDetection(pack, plugin, tempRoot);
            }
            finally { try { Directory.Delete(tempRoot, true); } catch { } }

            // 分页检查：第 2 页把另一位作者的两项（加载器 + FactoryBlueprints）放在一起，2 个开关；
            // 第 1 页恢复为 BepInEx 前置包 + 蓝图框选无上限，2 个开关。
            activeTab = TabFactoryBlueprints;
            Render();
            if (FindByTag(content, "LoaderPackSwitch") == null || FindByTag(content, "FactoryBlueprintsSwitch") == null) throw new Exception("FakutoriModLoader sub-page is missing its GlassSwitch toggles.");
            if (FindByTag(content, "PrerequisiteSwitch") != null || FindByTag(content, "BlueprintUnlimitedSwitch") != null) throw new Exception("Built-in prerequisite switches must not appear on the FakutoriModLoader sub-page.");
            int factoryToggles = CountGlassSwitches(content);
            if (factoryToggles != 2) throw new Exception("FakutoriModLoader sub-page should show two GlassSwitch toggles, got " + factoryToggles + ".");
            if (FindByTag(content, "ModPackageDropZone") == null) throw new Exception("Mod package drop zone should stay visible on the FakutoriModLoader sub-page.");
            activeTab = TabBlueprint;
            Render();
            if (FindByTag(content, "PrerequisiteSwitch") == null || FindByTag(content, "BlueprintUnlimitedSwitch") == null) throw new Exception("Unlimited blueprint sub-page is missing the built-in prerequisite or mod toggle.");
            if (FindByTag(content, "LoaderPackSwitch") != null || FindByTag(content, "FactoryBlueprintsSwitch") != null) throw new Exception("The other author's toggles must not appear on the Unlimited blueprint sub-page.");
            int blueprintToggles = CountGlassSwitches(content);
            if (blueprintToggles != 2) throw new Exception("Unlimited blueprint sub-page should show two GlassSwitch toggles, got " + blueprintToggles + ".");
        }

        // 自检「打开 / 拖入模组压缩包」的识别逻辑：本游戏模组（根目录插件、BepInEx/patchers 补丁）、
        // 其他游戏插件、BepInEx 前置包 / 模组加载器整包、普通压缩包、非 zip 文件，以及拖拽区与按钮是否存在。
        private void VerifyModPackageDetection(byte[] bepPack, byte[] plugin, string tempRoot)
        {
            if (FindByTag(content, "ModPackageDropZone") == null) throw new Exception("Mods page is missing the mod package drop zone.");
            if (FindByTag(content, "OpenModPackageButton") == null) throw new Exception("Mods page is missing the Open mod package button.");

            string goodZip = Path.Combine(tempRoot, "FakutoriMod.zip");
            WriteZip(goodZip, new Dictionary<string, byte[]>
            {
                { "FakutoriBlueprintUnlimited.dll", plugin },
                { "使用说明.txt", Encoding.UTF8.GetBytes("guide") }
            });
            ModPackageInfo good = ModPackageInspector.Inspect(goodZip);
            if (good.Kind != ModPackageKind.FakutoriMod) throw new Exception("Embedded Fakutori mod zip was not recognised as a Fakutori mod: " + good.Kind);
            if (good.DllNames.Count != 1 || good.DllNames[0] != ModInstaller.PluginFileName) throw new Exception("Recognised mod DLL name mismatch.");
            if (string.IsNullOrEmpty(good.PluginGuid) || good.PluginGuid.IndexOf("com.richard.fakutori", StringComparison.OrdinalIgnoreCase) < 0) throw new Exception("Fakutori plugin GUID was not extracted: " + good.PluginGuid);

            // 另一位作者的预加载补丁（BepInEx/patchers 下，无 BepInEx/plugins 目录）也要能识别为本游戏模组。
            string patcherZip = Path.Combine(tempRoot, "FactoryBlueprints-like.zip");
            WriteZip(patcherZip, new Dictionary<string, byte[]>
            {
                { "BepInEx/patchers/FactoryBlueprints.dll", Encoding.ASCII.GetBytes("BepInEx.Preloader BasePatcher FakutoriMods.Blueprints FactoryBlueprints") }
            });
            ModPackageInfo patcher = ModPackageInspector.Inspect(patcherZip);
            if (patcher.Kind != ModPackageKind.FakutoriMod) throw new Exception("BepInEx/patchers Fakutori patcher was not recognised: " + patcher.Kind);

            string loaderZip = Path.Combine(tempRoot, "loader.zip");
            WriteZip(loaderZip, new Dictionary<string, byte[]>
            {
                { "winhttp.dll", new byte[] { 1, 2, 3 } },
                { "doorstop_config.ini", Encoding.UTF8.GetBytes("[General]") },
                { "BepInEx/core/BepInEx.dll", Encoding.ASCII.GetBytes("BepInEx core") },
                { "BepInEx/plugins/FactoryMenu.dll", Encoding.ASCII.GetBytes("BepInEx BepInPlugin fakutori.menu FakutoriMods.Menu") }
            });
            ModPackageInfo loader = ModPackageInspector.Inspect(loaderZip);
            if (loader.Kind != ModPackageKind.PrerequisitePack) throw new Exception("BepInEx loader pack (with bundled plugin) was not classified as a loader pack: " + loader.Kind);

            if (bepPack != null)
            {
                string packZip = Path.Combine(tempRoot, "BepInExPack.zip");
                File.WriteAllBytes(packZip, bepPack);
                ModPackageInfo embeddedPack = ModPackageInspector.Inspect(packZip);
                if (embeddedPack.Kind != ModPackageKind.PrerequisitePack) throw new Exception("Embedded BepInEx pack was not classified as a loader pack: " + embeddedPack.Kind);
            }

            string otherZip = Path.Combine(tempRoot, "other-mod.zip");
            WriteZip(otherZip, new Dictionary<string, byte[]>
            {
                { "OtherGameMod.dll", Encoding.ASCII.GetBytes("BepInEx.Bootstrap BaseUnityPlugin SomeOtherGame.Mod") }
            });
            ModPackageInfo other = ModPackageInspector.Inspect(otherZip);
            if (other.Kind != ModPackageKind.OtherBepInExMod) throw new Exception("Other game BepInEx plugin should be rejected, got: " + other.Kind);

            string plainZip = Path.Combine(tempRoot, "plain.zip");
            WriteZip(plainZip, new Dictionary<string, byte[]>
            {
                { "readme.txt", Encoding.UTF8.GetBytes("hello") }
            });
            ModPackageInfo plain = ModPackageInspector.Inspect(plainZip);
            if (plain.Kind != ModPackageKind.NotModPackage) throw new Exception("Plain zip should be rejected, got: " + plain.Kind);

            string textFile = Path.Combine(tempRoot, "note.txt");
            File.WriteAllText(textFile, "not a zip");
            ModPackageInfo notZip = ModPackageInspector.Inspect(textFile);
            if (notZip.Kind != ModPackageKind.NotZip) throw new Exception("Non-zip file should be rejected, got: " + notZip.Kind);
        }

        private static void WriteZip(string path, IDictionary<string, byte[]> entries)
        {
            using (FileStream fs = File.Create(path))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (KeyValuePair<string, byte[]> kv in entries)
                {
                    ZipArchiveEntry entry = zip.CreateEntry(kv.Key);
                    using (Stream s = entry.Open()) s.Write(kv.Value, 0, kv.Value.Length);
                }
            }
        }

        private static FrameworkElement FindByTag(DependencyObject parent, string tag)
        {
            if (parent == null) return null;
            var element = parent as FrameworkElement;
            if (element != null && string.Equals(element.Tag as string, tag, StringComparison.Ordinal)) return element;
            int children = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < children; i++)
            {
                FrameworkElement found = FindByTag(VisualTreeHelper.GetChild(parent, i), tag);
                if (found != null) return found;
            }
            return null;
        }
    }
}
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;
using TextBlock = System.Windows.Controls.TextBlock;

namespace FakutoriSaveManager
{
    // 模组管理页（左侧第二个分栏）：用图形化 GlassSwitch 开关管理两个相互独立的对象——
    // ① 模组前置（BepInEx 前置包）；② 蓝图框选无上限（独立模组 DLL）。
    // 页面所有按钮统一由 UiButtonHelper（Element UI 风格）创建。
    public sealed class ModsPage : System.Windows.Controls.Page
    {
        private readonly string configDir;
        private readonly bool verifyMode;
        private string language = "zh-CN";
        private string note = "";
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
            bool bep = hasGame && ModInstaller.IsBepInExInstalled(gameDir);
            bool mod = hasGame && ModInstaller.IsBlueprintModInstalled(gameDir);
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

            var togglesTitle = SectionTitle(L("模组开关", "Mod toggles"));
            togglesTitle.Margin = new Thickness(2, 18, 0, 8);
            content.Children.Add(togglesTitle);
            content.Children.Add(BuildSwitchCard(
                SymbolRegular.PlugConnected24,
                L("模组前置（BepInEx 前置包）", "Mod prerequisite (BepInEx pack)"),
                L("所有模组运行必需的加载器 · BepInEx 5.4.23.6 · 独立前置包", "Loader required by every mod · BepInEx 5.4.23.6 · separate pack"),
                bep, hasGame, OnPrerequisiteChanged, "Prerequisite"));
            content.Children.Add(BuildSwitchCard(
                SymbolRegular.PuzzlePiece24,
                L("蓝图框选无上限", "Unlimited blueprint selection"),
                L("解除创建蓝图 15×15 的框选限制，与复制工具一致 · 独立模组 DLL v1.0.0", "Removes the 15×15 limit when selecting a blueprint, matching the copy tool · standalone mod DLL v1.0.0"),
                mod, hasGame, OnModChanged, "BlueprintUnlimited"));
            loading = false;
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
            if (ModInstaller.IsGameRunning()) { note = L("游戏正在运行，请先退出游戏再切换开关。", "The game is running. Exit it before toggling."); return false; }
            return true;
        }

        private void OnPrerequisiteChanged(bool turnOn)
        {
            string gameDir = ResolveGameDir();
            if (CanToggle(gameDir))
            {
                if (turnOn)
                {
                    try
                    {
                        ModInstaller.InstallBepInEx(gameDir);
                        note = L("已安装模组前置（BepInEx 前置包），重启游戏后生效。", "Prerequisite installed. Restart the game to take effect.");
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

        private void OnModChanged(bool turnOn)
        {
            string gameDir = ResolveGameDir();
            if (CanToggle(gameDir))
            {
                if (turnOn && !ModInstaller.IsBepInExInstalled(gameDir))
                {
                    note = L("请先开启「模组前置」，再开启「蓝图框选无上限」。", "Turn on the mod prerequisite before enabling the blueprint mod.");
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
                if (!ModInstaller.IsBepInExInstalled(game)) throw new Exception("BepInEx prerequisite was not installed.");
                if (!File.Exists(Path.Combine(game, "doorstop_config.ini")) || !File.Exists(Path.Combine(game, "BepInEx", "core", "0Harmony.dll"))) throw new Exception("BepInEx prerequisite files are incomplete.");
                if (File.Exists(Path.Combine(game, "使用说明.txt"))) throw new Exception("Guide text should not be extracted into the game folder.");
                if (ModInstaller.IsBlueprintModInstalled(game)) throw new Exception("Prerequisite install must not install the blueprint mod.");

                ModInstaller.InstallBlueprintMod(game);
                if (!ModInstaller.IsBlueprintModInstalled(game)) throw new Exception("Blueprint mod DLL was not installed.");
                byte[] installed = File.ReadAllBytes(Path.Combine(game, "BepInEx", "plugins", ModInstaller.PluginFileName));
                if (installed.Length != plugin.Length) throw new Exception("Installed DLL size does not match the embedded payload.");
                for (int i = 0; i < installed.Length; i++) if (installed[i] != plugin[i]) throw new Exception("Installed DLL bytes do not match the embedded payload.");

                ModInstaller.UninstallBlueprintMod(game);
                if (ModInstaller.IsBlueprintModInstalled(game)) throw new Exception("Blueprint mod DLL was not removed.");
                if (!ModInstaller.IsBepInExInstalled(game)) throw new Exception("Removing the mod must keep the prerequisite.");

                ModInstaller.InstallBlueprintMod(game);
                ModInstaller.UninstallBepInEx(game);
                if (ModInstaller.IsBepInExInstalled(game) || Directory.Exists(Path.Combine(game, "BepInEx")) || File.Exists(Path.Combine(game, "winhttp.dll"))) throw new Exception("BepInEx prerequisite was not fully removed.");
                if (ModInstaller.IsBlueprintModInstalled(game)) throw new Exception("Mod DLL should be removed together with the prerequisite.");
            }
            finally { try { Directory.Delete(tempRoot, true); } catch { } }
        }
    }
}
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Wpf.Ui.Controls;
using Button = Wpf.Ui.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxResult = System.Windows.MessageBoxResult;
using Path = System.IO.Path;

namespace FakutoriSaveManager
{
    // 单条存档记录。
    public sealed class SaveEntry
    {
        public string FilePath;
        public string FileName;
        public long SizeBytes;
        public DateTime Modified;
        public string Kind; // 自动存档 / 手动存档 / 全局存档 / 设置存档
    }

    // 存档管理页：进入即检测游戏存档目录；无存档给出提示，有存档则列出存档并支持拖拽导入恢复。
    public sealed class SavePage : Page
    {
        private Grid root;
        private ScrollViewer scroll;
        private StackPanel listPanel;
        private Grid dropZone;
        private TextBlock statusText;
        private FrameworkElement emptyState;
        private FrameworkElement contentState;
        private TextBlock headerCount;
        private TextBlock emptyHint;
        private bool prompted;
        private readonly bool verifyMode;

        // 游戏存档根目录：%USERPROFILE%\AppData\LocalLow\AntoineLatour\Fakutori
        private static string SaveBaseDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "AppData", "LocalLow", "AntoineLatour", "Fakutori");

        public SavePage(bool verifyMode = false)
        {
            this.verifyMode = verifyMode;
            root = new Grid();

            contentState = BuildContentState();
            emptyState = BuildEmptyState();
            root.Children.Add(emptyState);
            root.Children.Add(contentState);
            Content = root;

            Loaded += delegate { Refresh(); };
            scroll.PreviewMouseWheel += delegate (object sender, MouseWheelEventArgs e)
            {
                if (ScrollByWheel(e.Delta)) e.Handled = true;
            };
        }

        public ScrollViewer Scroll { get { return scroll; } }

        // 定位数字 SteamID 子目录。
        private static string FindSteamDir()
        {
            if (!Directory.Exists(SaveBaseDir)) return null;
            return Directory.GetDirectories(SaveBaseDir)
                .FirstOrDefault(d => Path.GetFileName(d).All(char.IsDigit));
        }

        private List<SaveEntry> LoadEntries()
        {
            var list = new List<SaveEntry>();
            var steam = FindSteamDir();
            if (steam == null) return list;

            var savesDir = Path.Combine(steam, "Saves");
            if (Directory.Exists(savesDir))
            {
                foreach (var file in Directory.GetFiles(savesDir, "*.es3"))
                {
                    var name = Path.GetFileName(file);
                    var kind = name.Equals("_autosave.es3", StringComparison.OrdinalIgnoreCase)
                        ? "自动存档" : "手动存档";
                    list.Add(MakeEntry(file, kind));
                }
            }

            foreach (var file in Directory.GetFiles(steam, "*.es3"))
            {
                var name = Path.GetFileName(file);
                if (name.Equals("global.es3", StringComparison.OrdinalIgnoreCase)) list.Add(MakeEntry(file, "全局存档"));
                else if (name.Equals("options.es3", StringComparison.OrdinalIgnoreCase)) list.Add(MakeEntry(file, "设置存档"));
            }

            return list.OrderBy(e => e.Kind).ThenByDescending(e => e.Modified).ToList();
        }

        private static SaveEntry MakeEntry(string file, string kind)
        {
            var info = new FileInfo(file);
            return new SaveEntry
            {
                FilePath = file,
                FileName = Path.GetFileName(file),
                SizeBytes = info.Length,
                Modified = info.LastWriteTime,
                Kind = kind
            };
        }

        private void Refresh()
        {
            var entries = LoadEntries();
            // options.es3 仅为设置文件，不计作游戏存档。
            bool hasSave = entries.Any(e => e.Kind != "设置存档");

            if (!hasSave)
            {
                contentState.Visibility = Visibility.Collapsed;
                emptyState.Visibility = Visibility.Visible;
                if (!prompted)
                {
                    prompted = true;
                    if (!verifyMode)
                    {
                        MessageBox.Show("未检测到游戏存档，请先运行一次游戏并保存，再回到本页面查看。",
                            "存档", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                return;
            }

            emptyState.Visibility = Visibility.Collapsed;
            contentState.Visibility = Visibility.Visible;
            headerCount.Text = "共 " + entries.Count + " 项";

            listPanel.Children.Clear();
            foreach (var entry in entries) listPanel.Children.Add(BuildEntryCard(entry));
            scroll.ScrollToTop();
        }

        private FrameworkElement BuildEmptyState()
        {
            var box = new Border
            {
                Padding = new Thickness(24),
                Margin = new Thickness(16)
            };
            box.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorSecondaryBrush");

            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 420 };
            var icon = new SymbolIcon(SymbolRegular.Save24)
            {
                Width = 36, Height = 36, Margin = new Thickness(0, 0, 0, 12),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            stack.Children.Add(icon);

            var title = new TextBlock
            {
                Text = "未检测到游戏存档",
                FontSize = 16, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            stack.Children.Add(title);

            emptyHint = new TextBlock
            {
                Text = "请先运行一次游戏并保存，再回到本页面查看存档。",
                FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 16),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            emptyHint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            stack.Children.Add(emptyHint);

            var retry = UiButtonHelper.Primary("重新检测", () => { prompted = false; Refresh(); });
            retry.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(retry);

            box.Child = stack;
            return Center80(box);
        }

        // 内容占可用宽度 80% 并居中：左右两列各占 10% 作为内缩边距。
        private static Grid Center80(Border inner)
        {
            var outer = new Grid();
            outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Star) });
            outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80, GridUnitType.Star) });
            outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Star) });
            Grid.SetColumn(inner, 1);
            outer.Children.Add(inner);
            return outer;
        }

        private FrameworkElement BuildContentState()
        {
            var panel = new StackPanel { Margin = new Thickness(16, 16, 16, 16) };

            headerCount = new TextBlock { FontSize = 12, Margin = new Thickness(0, 0, 0, 12) };
            headerCount.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            panel.Children.Add(headerCount);

            // Element UI 风格拖拽上传区。
            dropZone = BuildDropZone();
            panel.Children.Add(dropZone);

            statusText = new TextBlock { FontSize = 12, Margin = new Thickness(4, 10, 4, 10), TextWrapping = TextWrapping.Wrap };
            statusText.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            panel.Children.Add(statusText);

            scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                CanContentScroll = false,
                PanningMode = PanningMode.VerticalOnly
            };
            listPanel = new StackPanel();
            scroll.Content = listPanel;
            panel.Children.Add(scroll);

            var box = new Border { Child = panel };
            return Center80(box);
        }

        private Grid BuildDropZone()
        {
            var zone = new Grid
            {
                Height = 150,
                Margin = new Thickness(0, 0, 0, 4),
                AllowDrop = true,
                Cursor = Cursors.Hand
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
                Text = "将存档文件拖拽到此处，或点击选择",
                FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center
            };
            primary.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            stack.Children.Add(primary);

            var hint = new TextBlock
            {
                Text = "支持 .es3 存档文件，导入后将恢复到游戏存档目录",
                FontSize = 12, Margin = new Thickness(0, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
            stack.Children.Add(hint);
            zone.Children.Add(stack);

            zone.MouseLeftButtonUp += delegate { PickFiles(); };
            zone.DragEnter += delegate { rect.SetResourceReference(Rectangle.StrokeProperty, "SystemAccentColorPrimaryBrush"); };
            zone.DragLeave += delegate { rect.SetResourceReference(Rectangle.StrokeProperty, "StrokeColorDefaultBrush"); };
            zone.Drop += delegate (object sender, DragEventArgs e)
            {
                rect.SetResourceReference(Rectangle.StrokeProperty, "StrokeColorDefaultBrush");
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                var raw = (string[])e.Data.GetData(DataFormats.FileDrop);
                var expanded = new List<string>();
                foreach (var path in raw)
                {
                    if (Directory.Exists(path)) expanded.AddRange(Directory.GetFiles(path, "*.es3", SearchOption.AllDirectories));
                    else expanded.Add(path);
                }
                ImportFiles(expanded.ToArray());
            };

            return zone;
        }

        private void PickFiles()
        {
            var dialog = new OpenFileDialog
            {
                Filter = "存档文件 (*.es3)|*.es3",
                Multiselect = true,
                Title = "选择要导入的存档"
            };
            if (dialog.ShowDialog() == true) ImportFiles(dialog.FileNames);
        }

        private void ImportFiles(string[] paths)
        {
            var steam = FindSteamDir();
            if (steam == null)
            {
                statusText.Text = "未找到游戏存档目录，无法导入。";
                return;
            }

            var savesDir = Path.Combine(steam, "Saves");
            Directory.CreateDirectory(savesDir);

            int ok = 0, skip = 0;
            foreach (var src in paths)
            {
                if (!File.Exists(src)) continue;
                if (!string.Equals(Path.GetExtension(src), ".es3", StringComparison.OrdinalIgnoreCase)) { skip++; continue; }

                var dest = Path.Combine(savesDir, Path.GetFileName(src));
                if (File.Exists(dest))
                {
                    var result = MessageBox.Show($"已存在同名存档「{Path.GetFileName(src)}」，是否覆盖？",
                        "导入存档", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (result != MessageBoxResult.Yes) { skip++; continue; }
                }
                try
                {
                    File.Copy(src, dest, true);
                    ok++;
                }
                catch (Exception ex)
                {
                    skip++;
                    statusText.Text = "导入失败：" + ex.Message;
                }
            }

            statusText.Text = $"导入完成：成功 {ok} 项" + (skip > 0 ? $"，跳过 {skip} 项" : "");
            Refresh();
        }

        private Border BuildEntryCard(SaveEntry entry)
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 12)
            };
            card.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorSecondaryBrush");

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = new SymbolIcon(SymbolRegular.Save24)
            {
                Width = 32, Height = 32, Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            Grid.SetColumn(icon, 0);

            var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var name = new TextBlock
            {
                Text = entry.FileName, FontWeight = FontWeights.SemiBold, FontSize = 14,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            body.Children.Add(name);

            var meta = new TextBlock
            {
                Text = $"{entry.Kind} · {FormatSize(entry.SizeBytes)} · {entry.Modified:yyyy-MM-dd HH:mm}",
                FontSize = 11, Margin = new Thickness(0, 4, 0, 0)
            };
            meta.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            body.Children.Add(meta);
            Grid.SetColumn(body, 1);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            var openBtn = UiButtonHelper.Default("打开目录", () => OpenContainingFolder(entry));
            openBtn.Margin = new Thickness(0, 0, 12, 0);
            actions.Children.Add(openBtn);

            var deleteBtn = UiButtonHelper.Default("删除", () => DeleteEntry(entry));
            actions.Children.Add(deleteBtn);
            Grid.SetColumn(actions, 2);

            grid.Children.Add(icon);
            grid.Children.Add(body);
            grid.Children.Add(actions);
            card.Child = grid;
            return card;
        }

        private static void OpenContainingFolder(SaveEntry entry)
        {
            var folder = Path.GetDirectoryName(entry.FilePath);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            Process.Start("explorer.exe", "\"" + folder + "\"");
        }

        private void DeleteEntry(SaveEntry entry)
        {
            var result = MessageBox.Show($"确定要删除存档「{entry.FileName}」吗？此操作不可恢复。",
                "删除存档", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            try
            {
                File.Delete(entry.FilePath);
                statusText.Text = $"已删除：{entry.FileName}";
            }
            catch (Exception ex)
            {
                statusText.Text = "删除失败：" + ex.Message;
            }
            Refresh();
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024 * 1024) return (bytes / 1024.0 / 1024.0).ToString("0.0") + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            return bytes + " B";
        }

        internal bool ScrollByWheel(int delta)
        {
            if (scroll == null || scroll.ScrollableHeight <= 0) return false;
            double target = Math.Max(0, Math.Min(scroll.ScrollableHeight, scroll.VerticalOffset - delta));
            if (Math.Abs(target - scroll.VerticalOffset) <= 0.1) return false;
            scroll.ScrollToVerticalOffset(target);
            return true;
        }

        public void RenderLanguage() { }

        internal void Verify() { }
    }
}

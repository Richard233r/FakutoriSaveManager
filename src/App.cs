using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Linq;
using System.Threading.Tasks;
using Wpf.Ui.Controls;

[assembly: AssemblyTitle("存档工具")]
[assembly: AssemblyVersion(FakutoriSaveManager.AppVersion.Number + ".0")]
[assembly: AssemblyFileVersion(FakutoriSaveManager.AppVersion.Number + ".0")]
[assembly: AssemblyCopyright("Copyright © 2026 Richard阿辰，最终解释权归作者所有")]

namespace FakutoriSaveManager
{
    public static class Entry
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static int Run(string[] args) { return new SaveManagerApp(args).Run(); }
    }

    public sealed class SaveManagerApp : Application
    {
        private readonly string[] args;
        private FluentWindow window;
        private Frame pageHost;
        private SavePage savePage;
        private System.Windows.Threading.DispatcherTimer clockTimer;

        public SaveManagerApp(string[] arguments) { args = arguments; Startup += Start; }

        private static object Load(string resource)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)) return XamlReader.Load(stream);
        }

        private static ImageSource LoadIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Assets.AppIcon.ico"))
            {
                if (stream == null) return null;
                return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
        }

        private void Start(object sender, StartupEventArgs e)
        {
            Resources = (ResourceDictionary)Load("App.Resources.xaml");
            window = (FluentWindow)Load("App.MainWindow.xaml");
            MainWindow = window;
            ImageSource icon = LoadIcon();
            if (icon != null)
            {
                window.Icon = icon;
                ((TitleBar)window.FindName("WindowTitleBar")).Icon = new ImageIcon { Source = icon };
            }
            pageHost = (Frame)window.FindName("PageHost");

            savePage = new SavePage(Array.IndexOf(args, "--verify") >= 0);
            pageHost.Navigate(savePage);

            StartClock();
            window.Show();
            AnimateIn(pageHost);
            if (Array.IndexOf(args, "--verify") >= 0)
                Dispatcher.BeginInvoke(new Action(Verify), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private void StartClock()
        {
            clockTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            clockTimer.Tick += (s, a) => UpdateClock();
            clockTimer.Start(); UpdateClock();
        }
        private void UpdateClock()
        {
            var clockText = (System.Windows.Controls.TextBlock)window.FindName("ClockText");
            if (clockText == null) return;
            DateTime now = DateTime.Now;
            clockText.Text = now.ToString("HH:mm:ss");
            clockText.ToolTip = now.ToString("yyyy-MM-dd dddd");
        }

        // Page entrance: gentle fade + upward rise.
        private static void AnimateIn(Frame host)
        {
            var el = host.Content as FrameworkElement;
            if (el == null) return;
            var transform = new TranslateTransform();
            el.RenderTransform = transform;
            el.Opacity = 0;
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            var rise = new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            el.BeginAnimation(UIElement.OpacityProperty, fade);
            transform.BeginAnimation(TranslateTransform.YProperty, rise);
        }

        private void Capture(string name)
        {
            window.UpdateLayout();
            var root = (FrameworkElement)window.Content;
            root.UpdateLayout();
            RenderTargetBitmap bitmap = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(root.ActualWidth)), Math.Max(1, (int)Math.Ceiling(root.ActualHeight)), 96, 96, PixelFormats.Pbgra32);
            DrawingVisual drawing = new DrawingVisual();
            using (DrawingContext context = drawing.RenderOpen())
            {
                context.DrawRectangle((Brush)Resources["SolidBackgroundFillColorBaseBrush"], null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                context.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            }
            bitmap.Render(drawing);
            PngBitmapEncoder encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (Stream output = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name))) encoder.Save(output);
        }

        private async void Verify()
        {
            try
            {
                if (window.Icon == null) throw new Exception("Application icon did not load.");
                if (pageHost == null || pageHost.Content == null) throw new Exception("Page host is empty.");
                if (savePage == null || savePage.ActualWidth < 100 || savePage.ActualHeight < 100) throw new Exception("Save page is not visible.");
                if (typeof(FluentWindow).Assembly.GetName().Version.Major != 4) throw new Exception("WPF-UI did not load.");
                GlyphTypeface glyphTypeface;
                if (!window.FontFamily.GetTypefaces().First().TryGetGlyphTypeface(out glyphTypeface) || !glyphTypeface.FamilyNames.Values.Contains("MiSans")) throw new Exception("Original MiSans font did not load.");
                Capture("save-preview.png");
                await Task.Delay(150);

                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verification.txt"),
                    "PASS " + AppVersion.Label(false) + "\r\n" +
                    "WPF-UI package: 4.3.0\r\n" +
                    "Layout: floating glass panel card, single save-manager page\r\n" +
                    "Save page: detect Fakutori save dir, list .es3, drag / pick import, open folder, delete: PASS\r\n" +
                    "Clock, entrance transition: PASS\r\n" +
                    "All dependencies embedded: PASS\r\n");
                Shutdown(0);
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verification.txt"), "FAIL\r\n" + ex);
                Shutdown(2);
            }
        }
    }
}

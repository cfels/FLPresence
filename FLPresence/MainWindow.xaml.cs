using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Windows.Graphics;
using Windows.UI;

namespace FLPresence
{
    public sealed partial class MainWindow : Window
    {
        private static readonly int[] FlVers = { 2026, 2025, 2024, 21, 20 };

        private readonly RPC _rpc = new RPC();
        private readonly AppSettings _settings = AppSettings.Load();
        private bool _introPlayed;
        private bool _loadingSettings;
        private Storyboard? _logoStretch;

        public MainWindow()
        {
            InitializeComponent();

            if (SettingsFlyout.SystemBackdrop is UnRetardedAcrylicDrop flyoutBackdrop)
            {
                flyoutBackdrop.Apply(
                    UnRetardedAcrylicDrop.DefaultTint,
                    UnRetardedAcrylicDrop.FlyoutTintOpacity,
                    UnRetardedAcrylicDrop.FlyoutLuminosityOpacity);
            }

            AppWindow.Resize(new SizeInt32(560, 780));

            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
            }

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);

            AppWindow.SetIcon("Assets/AppIcon.ico");

            RootFrame.Navigate(typeof(MainPage));

            btn2.IsEnabled = false;

            Closed += (s, e) => _rpc.Stop();

            Activated += MainWindow_Activated;
        }

        private async void MainWindow_Activated(object sender, WindowActivatedEventArgs e)
        {
            Activated -= MainWindow_Activated;

            if (!_settings.MatchLogo)
                return;

            try
            {
                await ApplyBlurAsync(true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private void MainContentGrid_Loaded(object sender, RoutedEventArgs e)
        {
            if (_introPlayed)
                return;

            _introPlayed = true;

            Storyboard storyboard = new Storyboard();

            void Animate(
                DependencyObject target,
                string property,
                double from,
                double to,
                double duration,
                double delay = 0)
            {
                DoubleAnimation animation = new DoubleAnimation
                {
                    From = from,
                    To = to,
                    Duration = TimeSpan.FromSeconds(duration),
                    BeginTime = TimeSpan.FromSeconds(delay),
                    EasingFunction = new CubicEase
                    {
                        EasingMode = EasingMode.EaseOut
                    }
                };

                Storyboard.SetTarget(animation, target);
                Storyboard.SetTargetProperty(animation, property);
                storyboard.Children.Add(animation);
            }

            Animate(LogoRotation, "Angle", -90, 360, 0.65);
            Animate(LogoImage, "Opacity", 0, 1, 0.45);

            Animate(TitleTransform, "TranslateY", 30, 0, 0.5, 0.3);
            Animate(TitleTransform, "ScaleX", 0.94, 1, 0.5, 0.3);
            Animate(TitleTransform, "ScaleY", 0.94, 1, 0.5, 0.3);
            Animate(ChujFLP, "Opacity", 0, 1, 0.45, 0.3);

            Animate(StartTransform, "TranslateY", 30, 0, 0.5, 0.45);
            Animate(StartTransform, "ScaleX", 0.94, 1, 0.5, 0.45);
            Animate(StartTransform, "ScaleY", 0.94, 1, 0.5, 0.45);
            Animate(btn1, "Opacity", 0, 1, 0.45, 0.45);

            Animate(StopTransform, "TranslateY", 30, 0, 0.5, 0.55);
            Animate(StopTransform, "ScaleX", 0.94, 1, 0.5, 0.55);
            Animate(StopTransform, "ScaleY", 0.94, 1, 0.5, 0.55);
            Animate(btn2, "Opacity", 0, 1, 0.45, 0.55);

            Animate(FooterLinks, "Opacity", 0, 1, 0.4, 0.75);

            storyboard.Begin();
        }

        private void matchLogoSwitch_loaded(object sender, RoutedEventArgs e)
        {
            _loadingSettings = true;
            ((ToggleSwitch)sender).IsOn = _settings.MatchLogo;
            _loadingSettings = false;
        }

        private void logoAnimSwitch_loaded(object sender, RoutedEventArgs e)
        {
            _loadingSettings = true;
            ((ToggleSwitch)sender).IsOn = _settings.LogoAnim;
            _loadingSettings = false;
        }

        private void logoAnim_toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings)
                return;

            _settings.LogoAnim = ((ToggleSwitch)sender).IsOn;
            _settings.Save();
        }

        private void LogoButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_settings.LogoAnim)
                return;

            _logoStretch?.Stop();

            Storyboard storyboard = new Storyboard();

            void Stretch(string property, params (double seconds, double value)[] frames)
            {
                DoubleAnimationUsingKeyFrames animation = new DoubleAnimationUsingKeyFrames();

                foreach ((double seconds, double value) in frames)
                {
                    animation.KeyFrames.Add(new EasingDoubleKeyFrame
                    {
                        KeyTime = TimeSpan.FromSeconds(seconds),
                        Value = value,
                        EasingFunction = new CubicEase
                        {
                            EasingMode = EasingMode.EaseOut
                        }
                    });
                }

                Storyboard.SetTarget(animation, LogoScale);
                Storyboard.SetTargetProperty(animation, property);
                storyboard.Children.Add(animation);
            }

            Stretch("ScaleX", (0, 1), (0.2, 5.9), (0.45, 1.3), (0.7, 1));
            Stretch("ScaleY", (0, 1), (0.2, 1.3), (0.4, 1.3), (0.7, 1));

            _logoStretch = storyboard;
            storyboard.Begin();
        }

        private static bool IsFlRunning()
        {
            foreach (string name in new[] { "FL64", "FL" })
            {
                Process[] procs = Process.GetProcessesByName(name);
                bool found = procs.Length > 0;

                foreach (Process p in procs)
                    p.Dispose();

                if (found)
                    return true;
            }

            return false;
        }

        private static string? FindFlExe()
        {
            string[] roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
            }
            .Where(r => !string.IsNullOrEmpty(r))
            .Distinct()
            .ToArray();

            foreach (string root in roots)
            {
                foreach (int year in FlVers)
                {
                    string path = Path.Combine(
                        root,
                        "Image-Line",
                        "FL Studio " + year,
                        "FL64.exe"
                    );

                    if (File.Exists(path))
                        return path;
                }
            }

            foreach (string root in roots)
            {
                string imageLine = Path.Combine(root, "Image-Line");

                if (!Directory.Exists(imageLine))
                    continue;

                foreach (string dir in Directory
                    .GetDirectories(imageLine, "FL Studio*")
                    .OrderByDescending(d => d))
                {
                    string path = Path.Combine(dir, "FL64.exe");

                    if (File.Exists(path))
                        return path;
                }
            }

            return null;
        }

        private async void matchLogo_toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings)
                return;

            bool matched = ((ToggleSwitch)sender).IsOn;

            _settings.MatchLogo = matched;
            _settings.Save();

            try
            {
                await ApplyBlurAsync(matched);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private async Task ApplyBlurAsync(bool matched)
        {
            Color tint = matched
                ? await LogoSampler.GetTintAsync()
                : UnRetardedAcrylicDrop.DefaultTint;

            float tintOpacity = matched
                ? UnRetardedAcrylicDrop.MatchedTintOpacity
                : UnRetardedAcrylicDrop.DefaultTintOpacity;

            float luminosityOpacity = matched
                ? UnRetardedAcrylicDrop.MatchedLuminosityOpacity
                : UnRetardedAcrylicDrop.DefaultLuminosityOpacity;

            if (SystemBackdrop is UnRetardedAcrylicDrop windowBackdrop)
                windowBackdrop.Apply(tint, tintOpacity, luminosityOpacity);
        }

        private void ShowOpenflbro()
        {
            openflbro.IsHitTestVisible = true;
            openflbro.Opacity = 1;
            openflbro.Translation = new Vector3(0, 0, 0);
        }

        private void HideOpenflbro()
        {
            openflbro.IsHitTestVisible = false;
            openflbro.Opacity = 0;
            openflbro.Translation = new Vector3(0, 40, 0);
        }

        private void dismissFL_btn(object sender, RoutedEventArgs e)
        {
            HideOpenflbro();
        }

        private async void openFL_btn(object sender, RoutedEventArgs e)
        {
            HideOpenflbro();

            string? exe = FindFlExe();

            if (exe == null)
                return;

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    UseShellExecute = true
                });
            }
            catch
            {
                return;
            }

            for (int i = 0; i < 30; i++)
            {
                await Task.Delay(1000);

                if (IsFlRunning())
                {
                    _rpc.Start();
                    btn1.IsEnabled = false;
                    btn2.IsEnabled = true;
                    return;
                }
            }
        }

        private void startRPC_btn(object sender, RoutedEventArgs e)
        {
            if (!IsFlRunning())
            {
                ShowOpenflbro();
                return;
            }

            HideOpenflbro();
            _rpc.Start();
            btn1.IsEnabled = false;
            btn2.IsEnabled = true;
        }

        private void stopRPC_btn(object sender, RoutedEventArgs e)
        {
            _rpc.Stop();
            HideOpenflbro();
            btn1.IsEnabled = true;
            btn2.IsEnabled = false;
        }
    }
}
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Common;
using Perde.Core;

namespace Perde
{
    public partial class MainWindow : Window
    {
        private readonly Curtain _curtain;
        private readonly CurtainSettings _settings;
        private readonly Action _save;
        private readonly DispatcherTimer _saveSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };

        internal MainWindow(Curtain curtain, HotkeyManager hotkeys, CurtainSettings settings, Action save)
        {
            _curtain = curtain;
            _settings = settings;
            _save = save;
            InitializeComponent();
            _saveSoon.Tick += (_, __) => { _saveSoon.Stop(); _save(); };

            DarknessSlider.Minimum = CurtainSettings.MinDarkness;
            DarknessSlider.Maximum = CurtainSettings.MaxDarkness;
            DarknessSlider.Value = settings.Darkness;
            DarknessSlider.ValueChanged += (_, e) => ChangeDarkness((int)Math.Round(e.NewValue));
            ShowDarkness();
            ScreensSwitch.IsChecked = settings.DimOtherScreens;

            BindKey(ToggleKey, hotkeys, 1, settings.ToggleKey, () => _curtain.SetDown(!_curtain.IsDown), code => settings.ToggleKey = code);
            BindKey(PinKey, hotkeys, 2, settings.PinKey, () => _curtain.SetPinned(!_curtain.Pinned), code => settings.PinKey = code);

            _curtain.Changed += Refresh;
            Refresh();
        }

        public event Action? HiddenToTray;

        private void BindKey(HotkeyBox box, HotkeyManager hotkeys, int id, string code, Action action, Action<string> store)
        {
            box.Manager = hotkeys;
            box.Value = Hotkey.Parse(code, default);
            box.ShowTaken(!hotkeys.Set(id, box.Value, action));
            box.Picked = hotkey =>
            {
                if (!hotkeys.Set(id, hotkey, action)) return false;
                store(hotkey.Code);
                _save();
                return true;
            };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Theme.Frame(this);
            _curtain.OwnWindow = new WindowInteropHelper(this).Handle;
            LocationChanged += (_, __) => _curtain.Update();
            SizeChanged += (_, __) => _curtain.Update();
            StateChanged += (_, __) => _curtain.Update();
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            // Tek ekranda bu ayarın karşılığı yok.
            ScreensSwitch.Visibility = System.Windows.Forms.SystemInformation.MonitorCount > 1 ? Visibility.Visible : Visibility.Collapsed;
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (AppHost.Quitting || Application.Current == null || Dispatcher.HasShutdownStarted) return;
            e.Cancel = true;
            Hide();
            _curtain.Update();
            HiddenToTray?.Invoke();
        }

        private void ChangeDarkness(int value)
        {
            if (value == _settings.Darkness) return;
            _settings.Darkness = value;
            _curtain.SetDarkness(value);
            ShowDarkness();
            _saveSoon.Stop();
            _saveSoon.Start();
        }

        private void ShowDarkness()
        {
            DarknessText.Text = "%" + _settings.Darkness;
            StageDark.Opacity = _settings.Darkness / 100.0;
        }

        private void OnToggle(object sender, RoutedEventArgs e) => _curtain.SetDown(!_curtain.IsDown);

        // Click değil Checked: erişilebilirlik araçları anahtarı tıklamadan çevirir.
        private void OnPin(object sender, RoutedEventArgs e)
        {
            if (PinSwitch.IsChecked == _curtain.Pinned) return;
            _curtain.SetPinned(PinSwitch.IsChecked == true);
            Refresh();
        }

        private void OnScreens(object sender, RoutedEventArgs e)
        {
            if (ScreensSwitch.IsChecked == _settings.DimOtherScreens) return;
            _settings.DimOtherScreens = ScreensSwitch.IsChecked == true;
            _curtain.SetDimOtherScreens(_settings.DimOtherScreens);
            _save();
        }

        private void Refresh()
        {
            ToggleButton.Content = _curtain.IsDown ? "Perdeyi kaldır" : "Perdeyi indir";
            PinSwitch.IsChecked = _curtain.Pinned;
            var title = _curtain.TargetTitle;
            TargetText.Text = title.Length > 0 ? "Işıkta: " + title
                : _curtain.IsDown ? "Işık için bir pencereye tıkla" : "Önce bir pencereye tıkla, sonra perdeyi indir";
        }
    }
}

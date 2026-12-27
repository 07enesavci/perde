using System;
using System.Drawing;
using System.Windows;
using Common;
using Perde.Core;

namespace Perde
{
    public partial class App : Application
    {
        private AppHost? _host;
        private Curtain? _curtain;
        private HotkeyManager? _hotkeys;
        private Tray? _tray;
        private SettingsStore<CurtainSettings>? _store;
        private CurtainSettings _settings = new CurtainSettings();
        private MainWindow? _window;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            _host = new AppHost("Perde", e.Args);
            if (!_host.IsFirst) { _host.SignalFirst(); Shutdown(); return; }
            _host.CatchCrashes(this);

            _store = new SettingsStore<CurtainSettings>(_host.DataFolder, "ayarlar.json");
            _settings = _store.Load();
            _settings.Normalize();

            Theme.Start("#E5606B", "#B3283A", "#1F0509", "#FFFFFF", _host.ForceDark);
            _curtain = new Curtain();
            _curtain.SetDarkness(_settings.Darkness);
            _curtain.SetDimOtherScreens(_settings.DimOtherScreens);
            _hotkeys = new HotkeyManager();
            _window = new MainWindow(_curtain, _hotkeys, _settings, Save);
            MainWindow = _window;
            _window.HiddenToTray += OnHiddenToTray;

            using (var stream = GetResourceStream(new Uri("Assets/app.ico", UriKind.Relative)).Stream)
                _tray = new Tray("Perde", new Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize), ShowWindow);
            var toggle = _tray.Add("Perdeyi indir", () => _curtain.SetDown(!_curtain.IsDown));
            _tray.Add("Pencereyi aç", ShowWindow);
            _tray.AddLine();
            _tray.Add("Çık", AppHost.Quit);
            _tray.OnOpening(() => toggle.Text = _curtain.IsDown ? "Perdeyi kaldır" : "Perdeyi indir");

            _host.OnShowRequested(ShowWindow);
            if (!_host.StartHidden) ShowWindow();
        }

        private void ShowWindow()
        {
            if (_window == null) return;
            _window.Show();
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        }

        private void OnHiddenToTray()
        {
            if (_settings.TrayHintShown) return;
            _settings.TrayHintShown = true;
            Save();
            _tray?.Tell("Perde burada çalışmaya devam ediyor", "Kapatmak için simgeye sağ tıkla, Çık'ı seç.");
        }

        private void Save() => _store?.Save(_settings);

        protected override void OnExit(ExitEventArgs e)
        {
            Theme.Stop();
            if (_window != null) Save();
            _curtain?.Dispose();
            _hotkeys?.Dispose();
            _tray?.Dispose();
            _host?.Dispose();
            base.OnExit(e);
        }
    }
}

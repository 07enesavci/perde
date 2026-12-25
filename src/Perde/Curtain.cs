using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Perde.Core;
using Perde.Native;
using Rect = Perde.Native.Rect;

namespace Perde
{
    /// <summary>Pencere olaylarını izler, ışığı ve karanlığı günceller.</summary>
    internal sealed class Curtain : IDisposable
    {
        private const double FadeMs = 160;

        private readonly CurtainWindow _window = new CurtainWindow();
        private readonly Spotlight _spot = new Spotlight(new WindowProbe());
        private readonly WindowProbe _probe = new WindowProbe();
        private readonly Win32.WinEventProc _onEvent;
        private readonly IntPtr _foregroundHook, _minimizeHook;
        private readonly DispatcherTimer _fade, _watch;
        private readonly Stopwatch _clock = new Stopwatch();
        private IntPtr _moveHook;
        private uint _movePid;
        private byte _from, _alpha, _to;
        private bool _shown;

        public Curtain()
        {
            _onEvent = OnEvent;
            _foregroundHook = Win32.SetWinEventHook(0x0003, 0x0003, IntPtr.Zero, _onEvent, 0, 0, 0);
            _minimizeHook = Win32.SetWinEventHook(0x0016, 0x0017, IntPtr.Zero, _onEvent, 0, 0, 0);
            _fade = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(12) };
            _fade.Tick += (_, __) => StepFade();
            // Olay göndermeden kapanan veya boyut değiştiren pencereler için.
            _watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _watch.Tick += (_, __) => Update();
            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            _spot.OnForeground(Win32.GetForegroundWindow());
        }

        public event Action? Changed;

        public bool IsDown { get; private set; }
        public bool Pinned => _spot.Pinned;
        public IntPtr OwnWindow { get; set; }
        public int Darkness { get; private set; } = 70;
        public bool DimOtherScreens { get; private set; } = true;
        public string TargetTitle => _spot.Target == IntPtr.Zero ? "" : WindowProbe.Title(_spot.Target);

        public void SetDown(bool down)
        {
            if (IsDown == down) return;
            IsDown = down;
            if (down)
            {
                _spot.OnForeground(Win32.GetForegroundWindow());
                if (_spot.Target == IntPtr.Zero) _spot.OnForeground(FirstWindowBelow());
                _watch.Start();
            }
            else _watch.Stop();
            Update();
            Changed?.Invoke();
        }

        public void SetDarkness(int percent) { Darkness = percent; Update(); }

        public void SetDimOtherScreens(bool value) { DimOtherScreens = value; Update(); }

        public bool SetPinned(bool pinned)
        {
            var ok = _spot.SetPinned(pinned);
            if (!_spot.Pinned) _spot.OnForeground(Win32.GetForegroundWindow());
            Update();
            Changed?.Invoke();
            return ok;
        }

        public void Update()
        {
            var before = (_spot.Target, _spot.Pinned);
            _spot.Refresh();
            FollowMoves();

            // Işık alacak pencere yoksa perde kalkar; masaüstü karanlıkta kalmaz.
            var visible = IsDown && _spot.Target != IntPtr.Zero;
            if (visible)
            {
                var holes = new List<Hole>();
                foreach (var w in new[] { _spot.Target, _spot.Dialog, OwnWindow })
                {
                    if (w == IntPtr.Zero || _probe.Classify(w) == WindowKind.Gone) continue;
                    holes.Add(new Hole(WindowProbe.Bounds(w), WindowProbe.CornerRadius(w)));
                }
                _window.SetShape(Cover(), holes);
            }
            FadeTo(visible ? CurtainSettings.ToAlpha(Darkness) : (byte)0);
            if (before != (_spot.Target, _spot.Pinned)) Changed?.Invoke();
        }

        /// <summary>Henüz pencere seçilmediyse en öndeki sıradan pencereyi bulur.</summary>
        private IntPtr FirstWindowBelow()
        {
            for (var w = Win32.GetTopWindow(IntPtr.Zero); w != IntPtr.Zero; w = Win32.GetWindow(w, 2))
            {
                if (_probe.Classify(w) != WindowKind.Normal || WindowProbe.Title(w).Length == 0) continue;
                if (!WindowProbe.IsToolWindow(w)) return w;
            }
            return IntPtr.Zero;
        }

        private Rect Cover()
        {
            var all = CurtainWindow.AllScreens();
            if (DimOtherScreens) return all;
            var rect = WindowProbe.Bounds(_spot.Target);
            var info = new Win32.MonitorInfo { Size = 40 };
            return Win32.GetMonitorInfoW(Win32.MonitorFromRect(ref rect, 2), ref info) ? info.Monitor : all;
        }

        private void FollowMoves()
        {
            uint pid = 0;
            if (IsDown && _spot.Target != IntPtr.Zero) Win32.GetWindowThreadProcessId(_spot.Target, out pid);
            if (pid == _movePid) return;
            if (_moveHook != IntPtr.Zero) Win32.UnhookWinEvent(_moveHook);
            _moveHook = pid == 0 ? IntPtr.Zero : Win32.SetWinEventHook(0x8001, 0x800B, IntPtr.Zero, _onEvent, pid, 0, 0);
            _movePid = pid;
        }

        private void OnEvent(IntPtr hook, uint evt, IntPtr hwnd, int obj, int child, uint thread, uint time)
        {
            if (obj != 0 || child != 0) return; // yalnızca pencerenin kendisi
            if (evt == 0x0003)
            {
                _spot.OnForeground(hwnd);
                if (IsDown && _probe.Classify(hwnd) == WindowKind.Normal) _window.BringToTop();
                Update();
                Changed?.Invoke();
            }
            else if (IsDown && (evt == 0x0016 || evt == 0x0017 || hwnd == _spot.Target || hwnd == _spot.Dialog)) Update();
        }

        private void OnDisplayChanged(object sender, EventArgs e) =>
            Application.Current?.Dispatcher.BeginInvoke(new Action(Update));

        private void FadeTo(byte alpha)
        {
            if (alpha == _to && (_fade.IsEnabled || _alpha == alpha)) return;
            var slide = _shown && _to != 0 && alpha != 0; // kaydırıcı sürükleniyor: gecikme olmasın
            _from = _alpha;
            _to = alpha;
            if (alpha != 0 && !_shown) { _shown = true; _window.SetAlpha(0); _window.Show(); }
            if (slide || !SystemParameters.ClientAreaAnimation) { _fade.Stop(); Finish(); return; }
            _clock.Restart();
            _fade.Start();
        }

        private void StepFade()
        {
            var t = Math.Min(1, _clock.Elapsed.TotalMilliseconds / FadeMs);
            if (t >= 1) { _fade.Stop(); Finish(); return; }
            _alpha = (byte)(_from + (_to - _from) * (1 - (1 - t) * (1 - t)));
            _window.SetAlpha(_alpha);
        }

        private void Finish()
        {
            _alpha = _to;
            _window.SetAlpha(_alpha);
            if (_alpha == 0 && _shown) { _shown = false; _window.Hide(); }
        }

        public void Dispose()
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            _fade.Stop();
            _watch.Stop();
            foreach (var hook in new[] { _foregroundHook, _minimizeHook, _moveHook })
                if (hook != IntPtr.Zero) Win32.UnhookWinEvent(hook);
            _window.Dispose();
        }
    }
}

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Common
{
    /// <summary>Tıklayınca yeni kısayolu bekleyen düğme. Esc eskisini korur.</summary>
    public sealed class HotkeyBox : Button
    {
        private Hotkey _value;
        private bool _listening;
        private bool _taken;

        public HotkeyBox()
        {
            SetResourceReference(StyleProperty, "KeyButton");
            ToolTip = "Değiştirmek için tıkla";
        }

        public HotkeyManager? Manager { get; set; }
        /// <summary>Seçimi uygular; kısayol alınamadıysa false döner.</summary>
        public Func<Hotkey, bool>? Picked { get; set; }

        public Hotkey Value
        {
            get => _value;
            set { _value = value; Refresh(); }
        }

        public void ShowTaken(bool taken) { _taken = taken; Refresh(); }

        private void Refresh()
        {
            Content = _listening ? "Tuşlara bas…" : _taken ? _value.Label + " dolu" : _value.Label;
            SetResourceReference(ForegroundProperty, _taken && !_listening ? "Danger" : "Ink");
            ToolTip = _taken ? "Bu kısayolu başka bir program kullanıyor. Değiştirmek için tıkla." : "Değiştirmek için tıkla";
        }

        protected override void OnClick()
        {
            base.OnClick();
            if (_listening) { Finish(); return; }
            _listening = true;
            Manager?.Suspend();
            Focus();
            Refresh();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (!_listening) { base.OnPreviewKeyDown(e); return; }
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape) { Finish(); return; }
            var candidate = new Hotkey(Keyboard.Modifiers, key);
            if (!candidate.IsUsable) return;
            Finish();
            Accept(candidate);
        }

        internal void Accept(Hotkey candidate)
        {
            var old = _value;
            _value = candidate;
            _taken = !(Picked?.Invoke(candidate) ?? true);
            if (_taken && !old.Equals(candidate))
            {
                // Dolu kısayolu kaydetme: çalışan eskisine dön, nedenini göster.
                _value = old;
                var oldFails = !(Picked?.Invoke(old) ?? true);
                _taken = oldFails;
                Refresh();
                Content = candidate.Label + " dolu";
                SetResourceReference(ForegroundProperty, "Danger");
                var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                timer.Tick += (_, __) => { timer.Stop(); if (!_listening) Refresh(); };
                timer.Start();
                return;
            }
            Refresh();
        }

        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnLostKeyboardFocus(e);
            if (_listening) Finish();
        }

        private void Finish()
        {
            _listening = false;
            Manager?.Resume();
            Refresh();
        }
    }
}

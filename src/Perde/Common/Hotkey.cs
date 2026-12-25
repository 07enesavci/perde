using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace Common
{
    /// <summary>Ctrl + F10 gibi bir kısayol. Ayar dosyasında "Control+F10" diye durur.</summary>
    public readonly struct Hotkey : IEquatable<Hotkey>
    {
        public Hotkey(ModifierKeys modifiers, Key key) { Modifiers = modifiers; Key = key; }

        public ModifierKeys Modifiers { get; }
        public Key Key { get; }

        private static readonly (ModifierKeys Flag, string Code, string Label)[] Parts =
        {
            (ModifierKeys.Control, "Control", "Ctrl"),
            (ModifierKeys.Alt, "Alt", "Alt"),
            (ModifierKeys.Shift, "Shift", "Shift"),
            (ModifierKeys.Windows, "Windows", "Win"),
        };

        /// <summary>
        /// Tek başına harf, yazı yazmayı bozar. Ctrl+Alt+harf ise Türkçe klavyede AltGr'dir (@, €, ₺).
        /// F12 tek başına Windows hata ayıklayıcısına ayrılmıştır.
        /// </summary>
        public bool IsUsable
        {
            get
            {
                if (Key == Key.None || IsModifier(Key) || Key == Key.Escape) return false;
                var isFunction = Key >= Key.F1 && Key <= Key.F24;
                if (isFunction) return !(Key == Key.F12 && Modifiers == ModifierKeys.None);
                if (Modifiers == ModifierKeys.None || Modifiers == ModifierKeys.Shift) return false;
                return (Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != (ModifierKeys.Control | ModifierKeys.Alt);
            }
        }

        public static bool IsModifier(Key key) =>
            key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftAlt || key == Key.RightAlt ||
            key == Key.LeftShift || key == Key.RightShift || key == Key.LWin || key == Key.RWin || key == Key.System;

        public string Code
        {
            get
            {
                var self = this;
                return string.Concat(Parts.Where(p => self.Modifiers.HasFlag(p.Flag)).Select(p => p.Code + "+")) + Key;
            }
        }

        public string Label
        {
            get
            {
                var self = this;
                return string.Concat(Parts.Where(p => self.Modifiers.HasFlag(p.Flag)).Select(p => p.Label + " + ")) + KeyLabel(Key);
            }
        }

        public static Hotkey Parse(string? code, Hotkey fallback)
        {
            if (string.IsNullOrWhiteSpace(code)) return fallback;
            var pieces = code!.Split('+');
            var modifiers = ModifierKeys.None;
            foreach (var piece in pieces.Take(pieces.Length - 1))
            {
                var match = Parts.FirstOrDefault(p => p.Code == piece);
                if (match.Code == null) return fallback;
                modifiers |= match.Flag;
            }
            if (!Enum.TryParse(pieces[pieces.Length - 1], out Key key)) return fallback;
            var result = new Hotkey(modifiers, key);
            return result.IsUsable ? result : fallback;
        }

        private static string KeyLabel(Key key)
        {
            if (key >= Key.D0 && key <= Key.D9) return ((int)key - (int)Key.D0).ToString();
            if (key >= Key.NumPad0 && key <= Key.NumPad9) return "Num " + ((int)key - (int)Key.NumPad0);
            switch (key)
            {
                case Key.Space: return "Boşluk";
                case Key.Return: return "Enter";
                case Key.Prior: return "Page Up";
                case Key.Next: return "Page Down";
                case Key.Left: return "←";
                case Key.Right: return "→";
                case Key.Up: return "↑";
                case Key.Down: return "↓";
            }
            if (key.ToString().StartsWith("Oem", StringComparison.Ordinal))
            {
                var c = MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(key), 2) & 0x7FFF;
                if (c > 32) return char.ToUpper((char)c, new System.Globalization.CultureInfo("tr-TR")).ToString();
            }
            return key.ToString();
        }

        public bool Equals(Hotkey other) => Modifiers == other.Modifiers && Key == other.Key;
        public override bool Equals(object? obj) => obj is Hotkey h && Equals(h);
        public override int GetHashCode() => ((int)Modifiers << 16) ^ (int)Key;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint MapVirtualKey(uint code, uint type);
    }

    /// <summary>Kısayolları Windows'a kaydeder. Klavyeyi izlemez, yalnızca kendi kısayolunu duyar.</summary>
    public sealed class HotkeyManager : IDisposable
    {
        private sealed class Entry
        {
            public Hotkey Hotkey;
            public Action Action = () => { };
            public bool Registered;
        }

        private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();
        private readonly HwndSource _source;
        private bool _suspended;

        public HotkeyManager()
        {
            _source = new HwndSource(new HwndSourceParameters("kisayol") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
            _source.AddHook(OnMessage);
        }

        /// <returns>Başka bir program bu kısayolu kullanıyorsa false.</returns>
        public bool Set(int id, Hotkey hotkey, Action action)
        {
            Unregister(id);
            var entry = new Entry { Hotkey = hotkey, Action = action };
            _entries[id] = entry;
            if (!_suspended) entry.Registered = Register(id, hotkey);
            return entry.Registered;
        }

        public bool IsActive(int id) => _entries.TryGetValue(id, out var e) && e.Registered;

        /// <summary>Yeni kısayol seçilirken eskiler çalışmasın diye.</summary>
        public void Suspend()
        {
            if (_suspended) return;
            _suspended = true;
            foreach (var id in _entries.Keys) Unregister(id);
        }

        public void Resume()
        {
            if (!_suspended) return;
            _suspended = false;
            foreach (var pair in _entries) pair.Value.Registered = Register(pair.Key, pair.Value.Hotkey);
        }

        private bool Register(int id, Hotkey h) =>
            RegisterHotKey(_source.Handle, id, (uint)h.Modifiers | 0x4000, (uint)KeyInterop.VirtualKeyFromKey(h.Key));

        private void Unregister(int id)
        {
            if (!_entries.TryGetValue(id, out var entry) || !entry.Registered) return;
            UnregisterHotKey(_source.Handle, id);
            entry.Registered = false;
        }

        private IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0312 && _entries.TryGetValue(wParam.ToInt32(), out var entry))
            {
                handled = true;
                entry.Action();
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            foreach (var id in _entries.Keys) Unregister(id);
            _source.Dispose();
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    }
}

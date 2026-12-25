using System;
using System.Collections.Generic;
using System.Text;
using Perde.Core;

namespace Perde.Native
{
    internal sealed class WindowProbe : IWindowProbe
    {
        private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow",
            "TopLevelWindowForOverflowXamlIsland", "XamlExplorerHostIslandWindow", "MultitaskingViewFrame",
            "ForegroundStaging", "TaskSwitcherWnd", "Windows.UI.Core.CoreWindow", "Shell_InputSwitchTopLevelWindow",
            "#32768", // menü
        };

        private readonly uint _ownPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        public WindowKind Classify(IntPtr window)
        {
            if (window == IntPtr.Zero || !Win32.IsWindow(window) || !Win32.IsWindowVisible(window) || Win32.IsIconic(window))
                return WindowKind.Gone;
            if (Win32.DwmGetWindowAttribute(window, 14, out int cloaked, 4) == 0 && cloaked != 0) return WindowKind.Gone;
            Win32.GetWindowThreadProcessId(window, out var pid);
            if (pid == _ownPid) return WindowKind.Own;
            if (ShellClasses.Contains(ClassName(window))) return WindowKind.Shell;
            return Bounds(window).IsEmpty ? WindowKind.Gone : WindowKind.Normal;
        }

        public IntPtr Owner(IntPtr window) => Win32.GetWindow(window, 4);

        /// <summary>Pencerenin görünen sınırı. GetWindowRect görünmez kenarlığı da katar.</summary>
        public static Rect Bounds(IntPtr window)
        {
            if (Win32.DwmGetWindowAttribute(window, 9, out Rect rect, 16) == 0 && !rect.IsEmpty) return rect;
            return Win32.GetWindowRect(window, out rect) ? rect : default;
        }

        public static int CornerRadius(IntPtr window)
        {
            if (Environment.OSVersion.Version.Build < 22000 || Win32.IsZoomed(window)) return 0;
            try { if (Win32.IsWindowArranged(window)) return 0; }
            catch (EntryPointNotFoundException) { }
            var rect = Bounds(window);
            var info = new Win32.MonitorInfo { Size = 40 };
            if (Win32.GetMonitorInfoW(Win32.MonitorFromRect(ref rect, 2), ref info) &&
                rect.Width >= info.Monitor.Width && rect.Height >= info.Monitor.Height) return 0;
            return (int)Math.Round(8 * Win32.GetDpiForWindow(window) / 96.0);
        }

        public static string Title(IntPtr window)
        {
            var text = new StringBuilder(256);
            Win32.GetWindowTextW(window, text, text.Capacity);
            return text.ToString();
        }

        /// <summary>Etkinleşmeyen, araç türü veya tıklamayı geçiren pencereler ışık adayı değildir.</summary>
        public static bool IsToolWindow(IntPtr window) => (Win32.GetWindowLongW(window, -20) & (0x80 | 0x8000000 | 0x20)) != 0;

        private static string ClassName(IntPtr window)
        {
            var text = new StringBuilder(256);
            Win32.GetClassNameW(window, text, text.Capacity);
            return text.ToString();
        }
    }
}

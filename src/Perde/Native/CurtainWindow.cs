using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;

namespace Perde.Native
{
    public readonly struct Hole : IEquatable<Hole>
    {
        public Hole(Rect rect, int radius) { Rect = rect; Radius = radius; }
        public Rect Rect { get; }
        public int Radius { get; }
        public bool Equals(Hole o) => Radius == o.Radius && Rect.Left == o.Rect.Left && Rect.Top == o.Rect.Top &&
                                      Rect.Right == o.Rect.Right && Rect.Bottom == o.Rect.Bottom;
        public override bool Equals(object? obj) => obj is Hole h && Equals(h);
        public override int GetHashCode() => Rect.Left ^ (Rect.Top << 8) ^ (Rect.Right << 16) ^ Rect.Bottom ^ Radius;
    }

    /// <summary>
    /// Bütün ekranları kaplayan, tıklamaları alttaki programa geçiren siyah pencere.
    /// Işık, pencerenin bölgesinden kesilen deliktir.
    /// </summary>
    internal sealed class CurtainWindow : IDisposable
    {
        private const string ClassName = "PerdeKatmani";
        private static Win32.WndProc? _proc; // çöp toplayıcı silmesin

        private readonly IntPtr _handle;
        private Rect _area;
        private Hole[] _holes = Array.Empty<Hole>();
        private Rect _cover;

        public CurtainWindow()
        {
            if (_proc == null)
            {
                _proc = Win32.DefWindowProcW;
                var cls = new Win32.WndClass
                {
                    WndProc = Marshal.GetFunctionPointerForDelegate(_proc),
                    Instance = Win32.GetModuleHandleW(null),
                    Background = Win32.GetStockObject(4),
                    ClassName = ClassName,
                };
                if (Win32.RegisterClassW(ref cls) == 0) throw new Win32Exception();
            }
            // LAYERED | TRANSPARENT | TOOLWINDOW | NOACTIVATE | TOPMOST
            _handle = Win32.CreateWindowExW(0x80000 | 0x20 | 0x80 | 0x8000000 | 0x8, ClassName, "Perde katmanı", 0x80000000,
                0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, Win32.GetModuleHandleW(null), IntPtr.Zero);
            if (_handle == IntPtr.Zero) throw new Win32Exception();
            SetAlpha(0);
        }

        public IntPtr Handle => _handle;

        public static Rect AllScreens()
        {
            int x = Win32.GetSystemMetrics(76), y = Win32.GetSystemMetrics(77);
            return new Rect(x, y, x + Win32.GetSystemMetrics(78), y + Win32.GetSystemMetrics(79));
        }

        public void SetAlpha(byte alpha) => Win32.SetLayeredWindowAttributes(_handle, 0, alpha, 2);

        public void Show()
        {
            Win32.ShowWindow(_handle, 8);
            BringToTop();
        }

        public void Hide() => Win32.ShowWindow(_handle, 0);

        /// <summary>Görev çubuğu da en üstte durur; tıklanınca perdenin önüne geçer.</summary>
        public void BringToTop() => Win32.SetWindowPos(_handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);

        /// <param name="cover">Karartılacak alan (bütün ekranlar veya tek ekran).</param>
        public void SetShape(Rect cover, IEnumerable<Hole> holes)
        {
            var list = holes.ToArray();
            var area = AllScreens();
            var moved = !new Hole(area, 0).Equals(new Hole(_area, 0));
            if (!moved && new Hole(cover, 0).Equals(new Hole(_cover, 0)) && list.SequenceEqual(_holes)) return;

            if (moved) Win32.SetWindowPos(_handle, IntPtr.Zero, area.Left, area.Top, area.Width, area.Height, 0x4 | 0x10);
            _area = area;
            _cover = cover;
            _holes = list;

            var region = Win32.CreateRectRgn(cover.Left - area.Left, cover.Top - area.Top, cover.Right - area.Left, cover.Bottom - area.Top);
            foreach (var hole in list)
            {
                var r = hole.Rect;
                int left = r.Left - area.Left, top = r.Top - area.Top, right = r.Right - area.Left, bottom = r.Bottom - area.Top;
                // CreateRoundRectRgn sağ ve alt kenarı bir piksel eksik alır.
                var cut = hole.Radius > 0
                    ? Win32.CreateRoundRectRgn(left, top, right + 1, bottom + 1, hole.Radius * 2, hole.Radius * 2)
                    : Win32.CreateRectRgn(left, top, right, bottom);
                Win32.CombineRgn(region, region, cut, 4);
                Win32.DeleteObject(cut);
            }
            // Başarılıysa bölgenin sahibi artık Windows'tur, silinmez.
            if (Win32.SetWindowRgn(_handle, region, true) == 0) Win32.DeleteObject(region);
        }

        public void Dispose() => Win32.DestroyWindow(_handle);
    }
}

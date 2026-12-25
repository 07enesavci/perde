using System;

namespace Perde.Core
{
    public enum WindowKind
    {
        /// <summary>Işık alabilecek sıradan pencere.</summary>
        Normal,
        /// <summary>Masaüstü, görev çubuğu, Alt+Tab ekranı ve Başlat menüsü.</summary>
        Shell,
        /// <summary>Perde'nin kendi penceresi.</summary>
        Own,
        /// <summary>Kapanmış, gizli veya simge durumunda.</summary>
        Gone,
    }

    public interface IWindowProbe
    {
        WindowKind Classify(IntPtr window);
        /// <summary>İletişim kutusunun bağlı olduğu pencere; yoksa sıfır.</summary>
        IntPtr Owner(IntPtr window);
    }

    /// <summary>Işığın hangi pencerede olacağına karar verir.</summary>
    public sealed class Spotlight
    {
        private readonly IWindowProbe _probe;

        public Spotlight(IWindowProbe probe) => _probe = probe;

        /// <summary>Işıktaki ana pencere.</summary>
        public IntPtr Target { get; private set; }
        /// <summary>Ana pencerenin öndeki iletişim kutusu.</summary>
        public IntPtr Dialog { get; private set; }
        public bool Pinned { get; private set; }

        public void OnForeground(IntPtr window)
        {
            if (window == IntPtr.Zero || _probe.Classify(window) != WindowKind.Normal) { Refresh(); return; }

            var root = MainWindowOf(window);
            if (Pinned && _probe.Classify(Target) == WindowKind.Gone) Pinned = false;
            if (Pinned && root != Target) return;

            Target = root;
            Dialog = window == root ? IntPtr.Zero : window;
        }

        /// <summary>
        /// Sahip zincirindeki en üst görünür pencere. Bazı programların ana penceresi de
        /// görünmez bir pencereye bağlıdır; o hesaba katılmaz.
        /// </summary>
        private IntPtr MainWindowOf(IntPtr window)
        {
            var main = window;
            var next = _probe.Owner(window);
            for (var i = 0; i < 16 && next != IntPtr.Zero; i++, next = _probe.Owner(next))
                if (_probe.Classify(next) == WindowKind.Normal) main = next;
            return main;
        }

        /// <summary>Kapanan veya küçültülen pencereyi bırakır.</summary>
        public void Refresh()
        {
            if (Dialog != IntPtr.Zero && _probe.Classify(Dialog) != WindowKind.Normal) Dialog = IntPtr.Zero;
            if (Target == IntPtr.Zero || _probe.Classify(Target) == WindowKind.Normal) return;
            Target = Dialog;
            Dialog = IntPtr.Zero;
            Pinned = false;
        }

        /// <returns>Sabitlenecek pencere yoksa false.</returns>
        public bool SetPinned(bool pinned)
        {
            Refresh();
            Pinned = pinned && Target != IntPtr.Zero;
            return Pinned == pinned;
        }
    }
}

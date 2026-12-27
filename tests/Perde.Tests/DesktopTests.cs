using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Forms;
using Common.Tests;
using Xunit;

namespace Perde.Tests
{
    /// <summary>Gerçek programı açar ve ekrandaki pikselleri ölçer. Birkaç saniye ekranı kullanır.</summary>
    [Trait("Category", "Desktop")]
    public sealed class DesktopTests : IDisposable
    {
        private const int Dark = 76; // beyaz, %70 karanlıkta
        private readonly TestWindows _windows = new TestWindows();
        private readonly RunningApp _app;
        private readonly Form _back, _target;
        private readonly AutomationElement _main;

        public DesktopTests()
        {
            _back = _windows.Open(Screen.PrimaryScreen.Bounds, Color.White, "Zemin");
            _target = _windows.Open(new Rectangle(60, 60, 400, 300), Color.White, "Hedef");
            _app = new RunningApp(new Uri(typeof(App).Assembly.CodeBase).LocalPath);
            try
            {
                _main = _app.Window("Perde");
                _windows.Front(_target);
            }
            catch { Dispose(); throw; }
        }

        /// <summary>Beyaz zeminin o noktada ne kadar parlak göründüğü.</summary>
        private int Brightness(int x, int y)
        {
            if (!Session.Locked) return ScreenPixels.At(x, y).G;
            var curtain = FindWindowW("PerdeKatmani", null);
            GetWindowThreadProcessId(curtain, out var pid);
            Assert.Equal(_app.Process.Id, pid);
            if (!IsWindowVisible(curtain)) return 255;
            GetLayeredWindowAttributes(curtain, out _, out var alpha, out _);
            GetWindowRect(curtain, out var rect);
            var region = CreateRectRgn(0, 0, 0, 0);
            GetWindowRgn(curtain, region);
            var covered = PtInRegion(region, x - rect.Left, y - rect.Top);
            DeleteObject(region);
            return covered ? 255 - alpha : 255;
        }

        private void Expect(string what, int x, int y, int brightness)
        {
            int seen = -1;
            try { Wait.Until(what, () => Math.Abs((seen = Brightness(x, y)) - brightness) <= 2, 4000); }
            catch (TimeoutException) { throw new Xunit.Sdk.XunitException($"{what}: ({x},{y}) {seen}, beklenen {brightness}"); }
        }

        private string LitWindow() => _main.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "TargetText"))?.Current.Name ?? "";

        private void Lower() => RunningApp.Press(RunningApp.ById(_main, "ToggleButton"));

        [Fact]
        public void Pencere_disi_kararir_isik_pencereyi_izler()
        {
            Expect("başlangıçta aydınlık", 30, 500, 255);
            Lower();
            _windows.Front(_target);
            Expect("dışarısı karanlık", 30, 500, Dark);
            Expect("görev çubuğunun yeri karanlık (zemin tam ekran)", 5, Screen.PrimaryScreen.Bounds.Bottom - 5, Dark);
            Expect("pencere aydınlık", 260, 200, 255);
            Expect("sol kenar içi", 60, 200, 255);
            Expect("sol kenar dışı", 59, 200, Dark);
            Expect("sağ kenar içi", 459, 200, 255);
            Expect("sağ kenar dışı", 460, 200, Dark);
            Expect("alt kenar içi", 260, 359, 255);
            Expect("alt kenar dışı", 260, 360, Dark);

            _windows.Do(() => _target.Location = new Point(60, 500));
            Expect("eski yer karardı", 260, 200, Dark);
            Expect("yeni yer aydınlandı", 260, 600, 255);

            _windows.Do(() => _target.Size = new Size(200, 300));
            Expect("küçülen pencerenin yanı karardı", 400, 600, Dark);

            Lower();
            Expect("perde kalktı", 30, 450, 255);
        }

        [Fact]
        public void Perdenin_kendi_penceresi_karanlikta_kalmaz()
        {
            var before = _main.Current.BoundingRectangle;
            int x = (int)before.Left + 12, y = (int)before.Bottom - 14;
            _windows.Front(_target);
            Lower();
            Expect("dışarısı karanlık", 30, 500, Dark);
            Assert.True(Session.Locked ? Brightness(x, y) == 255 : ScreenPixels.At(x, y).R >= 22, "kendi penceresi karardı");
        }

        [Fact]
        public void Sabitlenen_isik_yerinde_kalir_iletisim_kutusu_aydinlanir()
        {
            var other = _windows.Open(new Rectangle(60, 500, 300, 200), Color.White, "Diğer");
            _windows.Front(_target);
            Lower();
            // Araya başka bir programın penceresi girerse ışık haklı olarak ona geçer; sabitlemeden önce geri al.
            var lit = "";
            try { Wait.Until("ışık hedefte", () => { if ((lit = LitWindow()) == "Işıkta: Hedef") return true; _windows.Front(_target); return false; }); }
            catch (TimeoutException) { throw new Xunit.Sdk.XunitException("ışık hedefte değil: " + lit); }
            RunningApp.Press(RunningApp.ById(_main, "PinSwitch"));
            _windows.Front(other);
            Expect("öteki pencere karanlık", 200, 600, Dark);
            Expect("sabit pencere aydınlık", 260, 200, 255);

            var dialog = _windows.Open(new Rectangle(500, 100, 200, 100), Color.White, "Kutu", _target);
            _windows.Front(dialog);
            Expect("iletişim kutusu aydınlık", 600, 150, 255);
            Expect("ana pencere aydınlık", 260, 200, 255);
            _windows.Do(() => dialog.Close());
            Expect("kapanan kutunun yeri karanlık", 600, 150, Dark);

            _windows.Do(() => _target.WindowState = FormWindowState.Minimized);
            _windows.Front(other);
            Expect("küçülen pencereden ışık ayrıldı", 200, 600, 255);
        }

        [Fact]
        public void Tiklamalar_perdeden_gecer()
        {
            _windows.Front(_target);
            Lower();
            Expect("dışarısı karanlık", 30, 500, Dark);
            var style = GetWindowLongW(FindWindowW("PerdeKatmani", null), -20);
            Assert.Equal(0x20 | 0x80000 | 0x8000000, style & (0x20 | 0x80000 | 0x8000000));
            if (Session.Locked) return;
            Assert.Equal(_windows.Do(() => _back.Handle), WindowFromPoint(new Point(30, 500)));
        }

        [Fact]
        public void Karanlik_kaydirici_ve_kayit()
        {
            _windows.Front(_target);
            Lower();
            var slider = (RangeValuePattern)RunningApp.ById(_main, "DarknessSlider").GetCurrentPattern(RangeValuePattern.Pattern);
            slider.SetValue(95);
            Expect("çok karanlık", 30, 500, 13);
            slider.SetValue(30);
            Expect("az karanlık", 30, 500, 179);
            Wait.Until("kayıt", () => _app.ReadData("ayarlar.json").Contains("\"Darkness\":30"));
        }

        [Fact]
        public void Carpiyla_gizlenir_ikinci_acilis_pencereyi_geri_getirir()
        {
            ((WindowPattern)_main.GetCurrentPattern(WindowPattern.Pattern)).Close();
            var handle = new IntPtr(_main.Current.NativeWindowHandle);
            Wait.Until("gizlendi", () => !IsWindowVisible(handle));
            Assert.False(_app.Process.HasExited);
            _windows.Front(_target);
            using var second = _app.Launch("");
            Assert.True(second.WaitForExit(10000));
            Wait.Until("geri geldi", () => IsWindowVisible(handle));
            if (!Session.Locked) Wait.Until("öne geldi", () => TestWindows.GetForegroundWindow() == handle);
        }

        [Fact]
        public void Oturum_kapanirken_ipucu_bosa_harcanmaz()
        {
            _app.EndSession();
            Assert.Contains("\"TrayHintShown\":false", _app.ReadData("ayarlar.json"));
        }

        public void Dispose() { try { _app.Dispose(); } finally { _windows.Dispose(); } }

        [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowW(string cls, string? title);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr w, out int pid);
        [DllImport("user32.dll")] private static extern bool GetLayeredWindowAttributes(IntPtr w, out uint key, out byte alpha, out uint flags);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr w, out NativeRect rect);
        [DllImport("user32.dll")] private static extern int GetWindowRgn(IntPtr w, IntPtr region);
        [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr w, int index);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("gdi32.dll")] private static extern bool PtInRegion(IntPtr region, int x, int y);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr w);
    }
}

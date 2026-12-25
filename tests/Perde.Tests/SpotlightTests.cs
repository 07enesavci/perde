using System;
using System.Collections.Generic;
using Perde.Core;
using Xunit;

namespace Perde.Tests
{
    public class SpotlightTests
    {
        private sealed class FakeWindows : IWindowProbe
        {
            public readonly Dictionary<int, WindowKind> Kinds = new Dictionary<int, WindowKind>();
            public readonly Dictionary<int, int> Owners = new Dictionary<int, int>();
            public WindowKind Classify(IntPtr w) => Kinds.TryGetValue(w.ToInt32(), out var k) ? k : WindowKind.Gone;
            public IntPtr Owner(IntPtr w) => Owners.TryGetValue(w.ToInt32(), out var o) ? new IntPtr(o) : IntPtr.Zero;
        }

        private readonly FakeWindows _windows = new FakeWindows();
        private readonly Spotlight _spot;

        public SpotlightTests()
        {
            _spot = new Spotlight(_windows);
            _windows.Kinds[1] = _windows.Kinds[2] = _windows.Kinds[11] = WindowKind.Normal;
            _windows.Kinds[50] = WindowKind.Shell;
            _windows.Kinds[60] = WindowKind.Own;
            _windows.Owners[11] = 1;
        }

        private void Go(int window) => _spot.OnForeground(new IntPtr(window));
        private int Target => _spot.Target.ToInt32();
        private int Dialog => _spot.Dialog.ToInt32();

        [Fact]
        public void Isik_one_gelen_pencereyi_izler() { Go(1); Assert.Equal(1, Target); Go(2); Assert.Equal(2, Target); }

        [Theory]
        [InlineData(50)]
        [InlineData(60)]
        [InlineData(0)]
        [InlineData(999)]
        public void Kabuk_ve_kendi_penceremiz_isigi_calmaz(int other) { Go(1); Go(other); Assert.Equal(1, Target); }

        [Fact]
        public void Iletisim_kutusu_ana_pencereyle_birlikte_aydinlanir()
        {
            Go(1); Go(11);
            Assert.Equal(1, Target); Assert.Equal(11, Dialog);
            _windows.Kinds.Remove(11);
            _spot.Refresh();
            Assert.Equal(1, Target); Assert.Equal(0, Dialog);
        }

        [Fact]
        public void Gizli_sahibi_olan_pencerede_isik_pencerenin_kendisinde_kalir()
        {
            _windows.Owners[2] = 77; // gizli sahip
            Go(2);
            Assert.Equal(2, Target); Assert.Equal(0, Dialog);
        }

        [Fact]
        public void Gizli_sahipli_programin_kutusu_da_ana_pencereyle_aydinlanir()
        {
            _windows.Owners[1] = 77; // kutu 11 -> ana pencere 1 -> gizli 77
            Go(1); _spot.SetPinned(true); Go(11);
            Assert.Equal(1, Target); Assert.Equal(11, Dialog);
        }

        [Fact]
        public void Dongulu_sahip_zinciri_takilmaz() { _windows.Owners[1] = 2; _windows.Owners[2] = 1; Go(1); Assert.NotEqual(0, Target); }

        [Fact]
        public void Sabitken_baska_pencere_isigi_alamaz()
        {
            Go(1);
            Assert.True(_spot.SetPinned(true));
            Go(2); Assert.Equal(1, Target);
            Go(11); Assert.Equal(11, Dialog);
            Assert.True(_spot.SetPinned(false));
            Go(2); Assert.Equal(2, Target);
        }

        [Fact]
        public void Sabit_pencere_kapaninca_yeniden_izlemeye_baslar()
        {
            Go(1); _spot.SetPinned(true);
            _windows.Kinds.Remove(1);
            Go(2);
            Assert.False(_spot.Pinned); Assert.Equal(2, Target);
        }

        [Fact]
        public void Pencere_yokken_sabitlenemez() { Assert.False(_spot.SetPinned(true)); Assert.False(_spot.Pinned); }

        [Fact]
        public void Kapanan_pencereyi_birakir() { Go(1); _windows.Kinds.Remove(1); _spot.Refresh(); Assert.Equal(0, Target); }
    }

    public class CurtainSettingsTests
    {
        [Theory]
        [InlineData(-5, 10)]
        [InlineData(100, 95)]
        [InlineData(42, 42)]
        public void Karanlik_sinirlarda_kalir(int given, int expected)
        {
            var s = new CurtainSettings { Darkness = given };
            s.Normalize();
            Assert.Equal(expected, s.Darkness);
        }

        [Fact]
        public void Ayni_iki_kisayol_varsayilana_doner()
        {
            var s = new CurtainSettings { ToggleKey = "Control+F5", PinKey = "Control+F5" };
            s.Normalize();
            Assert.NotEqual(s.ToggleKey, s.PinKey);
        }

        [Fact]
        public void Saydamlik_cevrimi() { Assert.Equal(179, CurtainSettings.ToAlpha(70)); Assert.Equal(242, CurtainSettings.ToAlpha(95)); }
    }
}

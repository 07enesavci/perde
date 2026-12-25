using System;
using System.Windows.Input;
using Common;

namespace Perde.Core
{
    public sealed class CurtainSettings
    {
        public const int MinDarkness = 10;
        public const int MaxDarkness = 95;
        public static readonly Hotkey DefaultToggle = new Hotkey(ModifierKeys.Control, Key.F10);
        public static readonly Hotkey DefaultPin = new Hotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.F10);

        /// <summary>Yüzde. 100'e izin yok: her şey simsiyah olursa program aranır.</summary>
        public int Darkness { get; set; } = 70;
        public bool DimOtherScreens { get; set; } = true;
        public string ToggleKey { get; set; } = DefaultToggle.Code;
        public string PinKey { get; set; } = DefaultPin.Code;
        public bool TrayHintShown { get; set; }

        public void Normalize()
        {
            Darkness = Math.Max(MinDarkness, Math.Min(MaxDarkness, Darkness));
            ToggleKey = Hotkey.Parse(ToggleKey, DefaultToggle).Code;
            PinKey = Hotkey.Parse(PinKey, DefaultPin).Code;
            if (ToggleKey == PinKey) { ToggleKey = DefaultToggle.Code; PinKey = DefaultPin.Code; }
        }

        public static byte ToAlpha(int darkness) => (byte)Math.Round(darkness * 255 / 100.0, MidpointRounding.AwayFromZero);
    }
}

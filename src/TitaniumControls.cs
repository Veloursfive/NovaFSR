using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NovaFSR
{
    public enum UiThemeKind
    {
        Default = 0,
        Hermes = 1,
        Y2K = 2,
        MacGlass = 3
    }

    public class UiAccentOption
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public string HexMain { get; set; }
        public string HexHover { get; set; }
        public string HexDark { get; set; }
        public string HexLight { get; set; }
    }

    public static class TitaniumFonts
    {
        public static readonly FontFamily Sans;
        public static readonly FontFamily Serif;
        public static readonly FontFamily Mono;

        static TitaniumFonts()
        {
            try
            {
                if (!UriParser.IsKnownScheme("pack"))
                {
                    string ensurePack = System.IO.Packaging.PackUriHelper.UriSchemePack;
                    if (ensurePack == null) { }
                }
                if (Application.ResourceAssembly == null)
                {
                    Application.ResourceAssembly = typeof(TitaniumFonts).Assembly;
                }
            }
            catch { }

            Sans = CreatePackFont(
                "./fonts/#AnthropicSans, Noto Sans SC, Microsoft YaHei UI, Segoe UI",
                "Noto Sans SC, Microsoft YaHei UI, Segoe UI");

            Serif = CreatePackFont(
                "./fonts/#AnthropicSerif, Noto Serif SC, Georgia, Microsoft YaHei UI, Segoe UI",
                "Noto Serif SC, Georgia, Microsoft YaHei UI, Segoe UI");

            Mono = CreatePackFont(
                "./fonts/#AnthropicMono, Cascadia Mono, Consolas, Noto Sans SC, Microsoft YaHei UI, Segoe UI",
                "Cascadia Mono, Consolas, Noto Sans SC, Microsoft YaHei UI, Segoe UI");
        }

        private static FontFamily CreatePackFont(string packSpec, string fallbackSpec)
        {
            try
            {
                Uri packBaseUri = new Uri("pack://application:,,,/NovaFSR;component/");
                return new FontFamily(packBaseUri, packSpec);
            }
            catch
            {
                return new FontFamily(fallbackSpec);
            }
        }
    }

    public static class TitaniumPalette
    {
        public static UiThemeKind CurrentTheme { get; private set; }
        public static bool IsDarkTheme { get { return CurrentTheme == UiThemeKind.Hermes; } }

        // Typography
        public static SolidColorBrush Ink { get; private set; }
        public static SolidColorBrush InkSoft { get; private set; }
        public static SolidColorBrush Muted { get; private set; }
        public static SolidColorBrush LabelGray { get; private set; }
        public static SolidColorBrush PowerText { get; private set; }
        public static SolidColorBrush WhiteSoft { get; private set; }
        public static Color TextEmbossedShadowColor { get; private set; }
        public static double TextEmbossedShadowOpacity { get; private set; }

        // Primary Accents
        public static SolidColorBrush PopOrange { get; private set; }
        public static SolidColorBrush PopOrangeDark { get; private set; }
        public static SolidColorBrush PopOrangeHover { get; private set; }

        // Chassis & Chrome
        public static SolidColorBrush ChassisBorder { get; private set; }
        public static SolidColorBrush ChassisBevelTop { get; private set; }
        public static SolidColorBrush ChassisBevelBot { get; private set; }
        public static SolidColorBrush ChassisBevelBotLine { get; private set; }
        public static SolidColorBrush FooterTintBg { get; private set; }
        public static SolidColorBrush SeamDark { get; private set; }
        public static SolidColorBrush SeamLight { get; private set; }
        public static SolidColorBrush EngravedLine { get; private set; }

        // LCD Readout
        public static SolidColorBrush LcdOuterRingBg { get; private set; }
        public static SolidColorBrush LcdOuterRingBorder { get; private set; }
        public static SolidColorBrush LcdBezelBorder { get; private set; }
        public static SolidColorBrush LcdAmber { get; private set; }
        public static SolidColorBrush LcdAmberStrong { get; private set; }
        public static SolidColorBrush LcdAmberDim { get; private set; }
        public static SolidColorBrush LcdRed { get; private set; }
        public static SolidColorBrush LcdGreen { get; private set; }
        public static SolidColorBrush LcdDashedLine { get; private set; }
        public static Color LcdGlowColor { get; private set; }
        public static Color LcdDotColor { get; private set; }
        public static Color LcdRingShadowColor { get; private set; }
        public static double LcdRingShadowOpacity { get; private set; }

        // Header Chips, Ghost Links, Window Well, Badge & LED
        public static SolidColorBrush ChipBg { get; private set; }
        public static SolidColorBrush ChipHoverBg { get; private set; }
        public static SolidColorBrush ChipPressedBg { get; private set; }
        public static SolidColorBrush ChipBorderTop { get; private set; }
        public static SolidColorBrush ChipBorderBottom { get; private set; }
        public static SolidColorBrush ChipText { get; private set; }
        public static SolidColorBrush GhostText { get; private set; }
        public static SolidColorBrush GhostHoverBg { get; private set; }
        public static SolidColorBrush WinWellBorder { get; private set; }
        public static SolidColorBrush WinKeyDrop { get; private set; }
        public static SolidColorBrush WinKeyIcon { get; private set; }
        public static SolidColorBrush BadgeBg { get; private set; }
        public static SolidColorBrush BadgeBorder { get; private set; }
        public static SolidColorBrush BadgeText { get; private set; }
        public static SolidColorBrush LedOffBg { get; private set; }
        public static SolidColorBrush LedOffBorder { get; private set; }
        public static SolidColorBrush LedOnBg { get; private set; }
        public static Color LedOnGlowColor { get; private set; }

        // Keys & Power Button
        public static SolidColorBrush KeyBaseWhite { get; private set; }
        public static SolidColorBrush KeyBaseRim { get; private set; }
        public static SolidColorBrush KeyMidRim { get; private set; }
        public static SolidColorBrush KeyBorder { get; private set; }
        public static SolidColorBrush KeyInnerHi { get; private set; }
        public static SolidColorBrush KeySelectedBorder { get; private set; }
        public static SolidColorBrush KeySelectedLed { get; private set; }
        public static Color KeySelectedLedGlowColor { get; private set; }
        public static SolidColorBrush KeySelectedText { get; private set; }
        public static SolidColorBrush KeyDisabledText { get; private set; }
        public static SolidColorBrush PowerRimDark { get; private set; }
        public static SolidColorBrush PowerRimMid { get; private set; }
        public static SolidColorBrush PowerBorder { get; private set; }
        public static SolidColorBrush PowerTopShine { get; private set; }

        // Sheets, Cards, Inputs & Checkboxes
        public static SolidColorBrush OverlayVeilBg { get; private set; }
        public static SolidColorBrush SheetBorder { get; private set; }
        public static SolidColorBrush CardBg { get; private set; }
        public static SolidColorBrush CardBorder { get; private set; }
        public static SolidColorBrush DocsPaperBg { get; private set; }
        public static SolidColorBrush DocsPaperBorder { get; private set; }
        public static SolidColorBrush WarnCardBg { get; private set; }
        public static SolidColorBrush WarnCardBorder { get; private set; }
        public static SolidColorBrush InputBg { get; private set; }
        public static SolidColorBrush InputBorder { get; private set; }
        public static SolidColorBrush InputHoverBg { get; private set; }
        public static SolidColorBrush CheckBoxUncheckedBg { get; private set; }
        public static SolidColorBrush CheckBoxUncheckedBorder { get; private set; }
        public static SolidColorBrush SheetPrimaryRim { get; private set; }
        public static SolidColorBrush SheetPrimaryText { get; private set; }
        public static SolidColorBrush RowDivider { get; private set; }
        public static SolidColorBrush CloseBtnHoverBg { get; private set; }

        // Knob
        public static SolidColorBrush KnobTickMajor { get; private set; }
        public static SolidColorBrush KnobTickMinor { get; private set; }
        public static SolidColorBrush KnobTickDisabled { get; private set; }
        public static SolidColorBrush KnobTickShadow { get; private set; }
        public static SolidColorBrush KnobMidCollarFill { get; private set; }
        public static SolidColorBrush KnobMidCollarStroke { get; private set; }
        public static SolidColorBrush KnobDarkSeam { get; private set; }
        public static SolidColorBrush KnobFaceOutline { get; private set; }
        public static SolidColorBrush KnobPctText { get; private set; }
        public static SolidColorBrush KnobNeedleBorder { get; private set; }
        public static Color KnobNeedleGlowColor { get; private set; }
        public static SolidColorBrush KnobScaleShadow { get; private set; }

        public static readonly UiAccentOption[] AccentPresets = new UiAccentOption[]
        {
            new UiAccentOption { Key = "Auto",    Label = "跟随主题", HexMain = "#808080", HexHover = "#999999", HexDark = "#555555", HexLight = "#B8B8B8" },
            new UiAccentOption { Key = "Orange",  Label = "工业橙",   HexMain = "#F55B19", HexHover = "#FA6927", HexDark = "#BC3900", HexLight = "#FF8A4B" },
            new UiAccentOption { Key = "Blue",    Label = "苹果蓝",   HexMain = "#007AFF", HexHover = "#1E8EFF", HexDark = "#0051C8", HexLight = "#3EA0FF" },
            new UiAccentOption { Key = "Cobalt",  Label = "克莱因蓝", HexMain = "#3B5BFF", HexHover = "#5773FF", HexDark = "#1E36D6", HexLight = "#738BFF" },
            new UiAccentOption { Key = "Cyan",    Label = "极光青",   HexMain = "#00B8D9", HexHover = "#1BD0F0", HexDark = "#007F99", HexLight = "#4FE0FA" },
            new UiAccentOption { Key = "Violet",  Label = "幻影紫",   HexMain = "#8B5CF6", HexHover = "#A178FF", HexDark = "#6535D9", HexLight = "#B392FF" },
            new UiAccentOption { Key = "Rose",    Label = "绯樱红",   HexMain = "#F43F5E", HexHover = "#FF5C77", HexDark = "#BE123C", HexLight = "#FF7A91" },
            new UiAccentOption { Key = "Emerald", Label = "翡翠绿",   HexMain = "#10B981", HexHover = "#26CE96", HexDark = "#047857", HexLight = "#4AE0AC" },
            new UiAccentOption { Key = "Amber",   Label = "琥珀金",   HexMain = "#EAB308", HexHover = "#FACC15", HexDark = "#A16207", HexLight = "#FDE047" }
        };

        public static string CurrentAccentKey { get; private set; }
        private static UiAccentOption _activeAccentOverride;

        static TitaniumPalette()
        {
            ApplyTheme(UiThemeKind.Default, "Auto");
        }

        public static UiAccentOption FindAccentOption(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return AccentPresets[0];
            for (int i = 0; i < AccentPresets.Length; i++)
            {
                if (string.Equals(AccentPresets[i].Key, key.Trim(), StringComparison.OrdinalIgnoreCase))
                    return AccentPresets[i];
            }
            return AccentPresets[0];
        }

        public static UiThemeKind ParseTheme(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return UiThemeKind.Default;
            string n = name.Trim();
            if (string.Equals(n, "Hermes", StringComparison.OrdinalIgnoreCase)) return UiThemeKind.Hermes;
            if (string.Equals(n, "Y2K", StringComparison.OrdinalIgnoreCase)) return UiThemeKind.Y2K;
            if (string.Equals(n, "MacGlass", StringComparison.OrdinalIgnoreCase)) return UiThemeKind.MacGlass;
            return UiThemeKind.Default;
        }

        public static string GetThemeDisplayName(UiThemeKind kind)
        {
            switch (kind)
            {
                case UiThemeKind.Hermes: return "Hermes Agent · 苍穹王座";
                case UiThemeKind.Y2K: return "千禧年 Y2K · 液态玻璃";
                case UiThemeKind.MacGlass: return "Mac 毛玻璃 · 原生透明";
                default: return "默认 · 钛银工业";
            }
        }

        public static void ApplyTheme(UiThemeKind kind)
        {
            ApplyTheme(kind, CurrentAccentKey ?? "Auto");
        }

        public static void ApplyTheme(UiThemeKind kind, string accentKey)
        {
            CurrentTheme = kind;
            switch (kind)
            {
                case UiThemeKind.Hermes:
                    ApplyHermesPalette();
                    break;
                case UiThemeKind.Y2K:
                    ApplyY2KPalette();
                    break;
                case UiThemeKind.MacGlass:
                    ApplyMacGlassPalette();
                    break;
                default:
                    ApplyDefaultPalette();
                    break;
            }

            UiAccentOption opt = FindAccentOption(accentKey);
            CurrentAccentKey = opt.Key;
            if (opt.Key == "Auto")
            {
                _activeAccentOverride = null;
                return;
            }

            _activeAccentOverride = opt;
            Color cMain = (Color)ColorConverter.ConvertFromString(opt.HexMain);
            Color cLight = (Color)ColorConverter.ConvertFromString(opt.HexLight);
            Color cDark = (Color)ColorConverter.ConvertFromString(opt.HexDark);
            bool lightFill = (0.299 * cMain.R + 0.587 * cMain.G + 0.114 * cMain.B) > 178.0;
            SolidColorBrush btnText = lightFill ? Hex("#1A1610") : Hex("#FFFFFF");

            PopOrange = Freeze(cMain);
            PopOrangeHover = Hex(opt.HexHover);
            PopOrangeDark = IsDarkTheme ? Freeze(cLight) : Freeze(cDark);

            PowerText = btnText;
            SheetPrimaryText = btnText;
            PowerRimDark = Freeze(DarkenColor(cDark, 0.72));
            PowerRimMid = Freeze(cDark);
            PowerBorder = Freeze(cDark);
            SheetPrimaryRim = Freeze(cDark);
            PowerTopShine = Freeze(Color.FromArgb(0xB8, cLight.R, cLight.G, cLight.B));

            KeySelectedLed = Freeze(cLight);
            KeySelectedLedGlowColor = cMain;
            if (CurrentTheme != UiThemeKind.Default)
                KeySelectedBorder = Freeze(cDark);

            LedOnBg = Freeze(cLight);
            LedOnGlowColor = cMain;

            KnobNeedleBorder = Freeze(cDark);
            KnobNeedleGlowColor = cMain;
        }

        private static Color DarkenColor(Color c, double factor)
        {
            return Color.FromArgb(
                c.A,
                (byte)Math.Max(0, Math.Min(255, Math.Round(c.R * factor))),
                (byte)Math.Max(0, Math.Min(255, Math.Round(c.G * factor))),
                (byte)Math.Max(0, Math.Min(255, Math.Round(c.B * factor))));
        }

        private static void ApplyDefaultPalette()
        {
            Ink = Hex("#232423");
            InkSoft = Hex("#3E403E");
            Muted = Hex("#4C4E4D");
            LabelGray = Hex("#555752");
            PowerText = Hex("#281606");
            WhiteSoft = Freeze(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF));
            TextEmbossedShadowColor = Colors.White;
            TextEmbossedShadowOpacity = 0.88;

            PopOrange = Hex("#F55B19");
            PopOrangeDark = Hex("#BC3900");
            PopOrangeHover = Hex("#AD3500");

            ChassisBorder = Hex("#9A9C98");
            ChassisBevelTop = Freeze(Color.FromArgb(0xEE, 0xFF, 0xFF, 0xFF));
            ChassisBevelBot = Hex("#AAABA8");
            ChassisBevelBotLine = Freeze(Color.FromArgb(0xD0, 0xF6, 0xF6, 0xF2));
            FooterTintBg = Freeze(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF));
            SeamDark = Hex("#A6A8A4");
            SeamLight = Freeze(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF));
            EngravedLine = Hex("#AEAFAB");

            LcdOuterRingBg = Hex("#070806");
            LcdOuterRingBorder = Hex("#8D908B");
            LcdBezelBorder = Hex("#22231F");
            LcdAmber = Hex("#FFB860");
            LcdAmberStrong = Hex("#FFB45F");
            LcdAmberDim = Hex("#E5B97D");
            LcdRed = Hex("#FF7A6E");
            LcdGreen = Hex("#9AE68F");
            LcdDashedLine = Freeze(Color.FromArgb(0x52, 0xFF, 0xBD, 0x5C));
            LcdGlowColor = Color.FromRgb(0xFF, 0x90, 0x1D);
            LcdDotColor = Color.FromArgb(0x18, 0xFE, 0xB0, 0x60);
            LcdRingShadowColor = Colors.White;
            LcdRingShadowOpacity = 0.9;

            ChipBg = Freeze(Color.FromArgb(0x18, 0x85, 0x87, 0x84));
            ChipHoverBg = Freeze(Color.FromArgb(0x2A, 0x6A, 0x6C, 0x68));
            ChipPressedBg = Freeze(Color.FromArgb(0x36, 0x45, 0x47, 0x44));
            ChipBorderTop = Freeze(Color.FromArgb(0x45, 0x27, 0x2B, 0x28));
            ChipBorderBottom = Freeze(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF));
            ChipText = Hex("#555653");
            GhostText = Hex("#42433F");
            GhostHoverBg = Freeze(Color.FromArgb(0x16, 0x22, 0x23, 0x20));
            WinWellBorder = Freeze(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF));
            WinKeyDrop = Hex("#757772");
            WinKeyIcon = Hex("#2F302E");
            BadgeBg = Freeze(Color.FromArgb(0x14, 0x26, 0x27, 0x22));
            BadgeBorder = Freeze(Color.FromArgb(0x28, 0x14, 0x18, 0x13));
            BadgeText = Hex("#3B3D39");
            LedOffBg = Hex("#767971");
            LedOffBorder = Hex("#353632");
            LedOnBg = Hex("#FFD690");
            LedOnGlowColor = Color.FromRgb(0xF5, 0x6C, 0x28);

            KeyBaseWhite = Freeze(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF));
            KeyBaseRim = Hex("#797A76");
            KeyMidRim = Hex("#A9AAA6");
            KeyBorder = Hex("#92938E");
            KeyInnerHi = Freeze(Color.FromArgb(0xC8, 0xFF, 0xFF, 0xFF));
            KeySelectedBorder = Hex("#1F201E");
            KeySelectedLed = Hex("#FF7B3D");
            KeySelectedLedGlowColor = Color.FromRgb(0xF5, 0x5B, 0x19);
            KeySelectedText = Brushes.White;
            KeyDisabledText = Hex("#6A6C67");
            PowerRimDark = Hex("#953611");
            PowerRimMid = Hex("#BC4713");
            PowerBorder = Hex("#A64617");
            PowerTopShine = Freeze(Color.FromArgb(0xB8, 0xFF, 0xCE, 0x9D));

            OverlayVeilBg = Freeze(Color.FromArgb(0x70, 0x05, 0x08, 0x12));
            SheetBorder = Hex("#D0D0CB");
            CardBg = Hex("#EFEFE9");
            CardBorder = Hex("#BDBFB9");
            DocsPaperBg = Freeze(Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF));
            DocsPaperBorder = Freeze(Color.FromArgb(0x66, 0x9A, 0x9C, 0x98));
            WarnCardBg = Hex("#F8EAE5");
            WarnCardBorder = Hex("#D98E77");
            InputBg = Hex("#F7F7F4");
            InputBorder = Hex("#A5A7A2");
            InputHoverBg = Hex("#E3E4DF");
            CheckBoxUncheckedBg = Hex("#F3F3EF");
            CheckBoxUncheckedBorder = Hex("#9A9B96");
            SheetPrimaryRim = Hex("#AD4317");
            SheetPrimaryText = Hex("#1A130D");
            RowDivider = Freeze(Color.FromArgb(0x36, 0x88, 0x88, 0x88));
            CloseBtnHoverBg = Freeze(Color.FromArgb(0x18, 0x22, 0x23, 0x20));

            KnobTickMajor = Hex("#292A28");
            KnobTickMinor = Hex("#565853");
            KnobTickDisabled = Hex("#9EA09C");
            KnobTickShadow = Freeze(Color.FromArgb(0xDC, 0xFF, 0xFF, 0xFF));
            KnobMidCollarFill = Hex("#595A55");
            KnobMidCollarStroke = Hex("#797C78");
            KnobDarkSeam = Hex("#191A17");
            KnobFaceOutline = Freeze(Color.FromArgb(0x66, 0x67, 0x6A, 0x64));
            KnobPctText = Hex("#4A4B48");
            KnobNeedleBorder = Hex("#C63D06");
            KnobNeedleGlowColor = Color.FromRgb(0xF5, 0x5B, 0x19);
            KnobScaleShadow = Freeze(Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF));
        }

        private static void ApplyHermesPalette()
        {
            Ink = Hex("#F2F2F7");
            InkSoft = Hex("#D7DEF5");
            Muted = Hex("#B0B9D6");
            LabelGray = Hex("#8E9AC4");
            PowerText = Hex("#F5F7FF");
            WhiteSoft = Freeze(Color.FromArgb(0x40, 0x85, 0x85, 0xFF));
            TextEmbossedShadowColor = Color.FromRgb(0x04, 0x05, 0x12);
            TextEmbossedShadowOpacity = 0.85;

            PopOrange = Hex("#5B6EFF");
            PopOrangeDark = Hex("#9AA8FF");
            PopOrangeHover = Hex("#B7C2FF");

            ChassisBorder = Freeze(Color.FromArgb(0x70, 0x85, 0x85, 0xFF));
            ChassisBevelTop = Freeze(Color.FromArgb(0x48, 0xA5, 0xB8, 0xFF));
            ChassisBevelBot = Hex("#03030D");
            ChassisBevelBotLine = Freeze(Color.FromArgb(0x36, 0x85, 0x85, 0xFF));
            FooterTintBg = Freeze(Color.FromArgb(0x90, 0x06, 0x07, 0x18));
            SeamDark = Freeze(Color.FromArgb(0x52, 0x85, 0x85, 0xFF));
            SeamLight = Freeze(Color.FromArgb(0x28, 0x00, 0x00, 0x00));
            EngravedLine = Freeze(Color.FromArgb(0x58, 0x85, 0x85, 0xFF));

            LcdOuterRingBg = Hex("#050512");
            LcdOuterRingBorder = Freeze(Color.FromArgb(0x78, 0x85, 0x85, 0xFF));
            LcdBezelBorder = Hex("#0B0C20");
            LcdAmber = Hex("#A5D6FF");
            LcdAmberStrong = Hex("#E8F4FF");
            LcdAmberDim = Hex("#8CA8D4");
            LcdRed = Hex("#FF8B94");
            LcdGreen = Hex("#00F279");
            LcdDashedLine = Freeze(Color.FromArgb(0x58, 0x85, 0x99, 0xFF));
            LcdGlowColor = Color.FromRgb(0x38, 0x62, 0xFF);
            LcdDotColor = Color.FromArgb(0x16, 0x85, 0xA8, 0xFF);
            LcdRingShadowColor = Color.FromRgb(0x18, 0x24, 0x7A);
            LcdRingShadowOpacity = 0.55;

            ChipBg = Freeze(Color.FromArgb(0x88, 0x13, 0x14, 0x2B));
            ChipHoverBg = Freeze(Color.FromArgb(0xC0, 0x20, 0x22, 0x48));
            ChipPressedBg = Freeze(Color.FromArgb(0xD8, 0x10, 0x12, 0x2E));
            ChipBorderTop = Freeze(Color.FromArgb(0x5C, 0x85, 0x85, 0xFF));
            ChipBorderBottom = Freeze(Color.FromArgb(0x30, 0x85, 0x85, 0xFF));
            ChipText = Hex("#C9D2F2");
            GhostText = Hex("#C3CDEB");
            GhostHoverBg = Freeze(Color.FromArgb(0x2E, 0x85, 0x85, 0xFF));
            WinWellBorder = Freeze(Color.FromArgb(0x45, 0x85, 0x85, 0xFF));
            WinKeyDrop = Hex("#040410");
            WinKeyIcon = Hex("#DCE4FF");
            BadgeBg = Freeze(Color.FromArgb(0x55, 0x00, 0x00, 0xD0));
            BadgeBorder = Freeze(Color.FromArgb(0x66, 0x85, 0x85, 0xFF));
            BadgeText = Hex("#DDE4FF");
            LedOffBg = Hex("#242748");
            LedOffBorder = Hex("#52588A");
            LedOnBg = Hex("#00F279");
            LedOnGlowColor = Color.FromRgb(0x00, 0xF2, 0x79);

            KeyBaseWhite = Freeze(Color.FromArgb(0x30, 0x85, 0x85, 0xFF));
            KeyBaseRim = Hex("#060616");
            KeyMidRim = Hex("#1A1C3A");
            KeyBorder = Freeze(Color.FromArgb(0x68, 0x85, 0x85, 0xFF));
            KeyInnerHi = Freeze(Color.FromArgb(0x42, 0xC6, 0xD2, 0xFF));
            KeySelectedBorder = Hex("#8585FF");
            KeySelectedLed = Hex("#79C0FF");
            KeySelectedLedGlowColor = Color.FromRgb(0x30, 0x60, 0xFF);
            KeySelectedText = Hex("#FFFFFF");
            KeyDisabledText = Hex("#6D7496");
            PowerRimDark = Hex("#00007A");
            PowerRimMid = Hex("#090AC4");
            PowerBorder = Hex("#7F8AFF");
            PowerTopShine = Freeze(Color.FromArgb(0x7A, 0xC2, 0xCE, 0xFF));

            OverlayVeilBg = Freeze(Color.FromArgb(0x9A, 0x02, 0x03, 0x0D));
            SheetBorder = Freeze(Color.FromArgb(0x6E, 0x85, 0x85, 0xFF));
            CardBg = Freeze(Color.FromArgb(0xCC, 0x13, 0x14, 0x2B));
            CardBorder = Freeze(Color.FromArgb(0x4A, 0x85, 0x85, 0xFF));
            DocsPaperBg = Freeze(Color.FromArgb(0xCC, 0x0C, 0x0D, 0x22));
            DocsPaperBorder = Freeze(Color.FromArgb(0x52, 0x85, 0x85, 0xFF));
            WarnCardBg = Freeze(Color.FromArgb(0xCC, 0x2E, 0x14, 0x22));
            WarnCardBorder = Freeze(Color.FromArgb(0x88, 0xF0, 0x94, 0x9E));
            InputBg = Hex("#121329");
            InputBorder = Freeze(Color.FromArgb(0x64, 0x85, 0x85, 0xFF));
            InputHoverBg = Hex("#22254C");
            CheckBoxUncheckedBg = Hex("#14152E");
            CheckBoxUncheckedBorder = Hex("#6D75B8");
            SheetPrimaryRim = Hex("#000080");
            SheetPrimaryText = Hex("#FFFFFF");
            RowDivider = Freeze(Color.FromArgb(0x32, 0x85, 0x85, 0xFF));
            CloseBtnHoverBg = Freeze(Color.FromArgb(0x34, 0x85, 0x85, 0xFF));

            KnobTickMajor = Hex("#DCE5FF");
            KnobTickMinor = Hex("#6F7AA8");
            KnobTickDisabled = Hex("#3A4064");
            KnobTickShadow = Freeze(Color.FromArgb(0x90, 0x02, 0x03, 0x0F));
            KnobMidCollarFill = Hex("#0E1024");
            KnobMidCollarStroke = Hex("#4B5394");
            KnobDarkSeam = Hex("#03030D");
            KnobFaceOutline = Freeze(Color.FromArgb(0x85, 0x85, 0x85, 0xFF));
            KnobPctText = Hex("#A5D6FF");
            KnobNeedleBorder = Hex("#B8CBFF");
            KnobNeedleGlowColor = Color.FromRgb(0x3B, 0x5B, 0xFF);
            KnobScaleShadow = Freeze(Color.FromArgb(0xB0, 0x02, 0x03, 0x0D));
        }

        private static void ApplyY2KPalette()
        {
            Ink = Hex("#102542");
            InkSoft = Hex("#1E3B63");
            Muted = Hex("#3B5579");
            LabelGray = Hex("#4B6790");
            PowerText = Hex("#FFFFFF");
            WhiteSoft = Freeze(Color.FromArgb(0xEA, 0xFF, 0xFF, 0xFF));
            TextEmbossedShadowColor = Colors.White;
            TextEmbossedShadowOpacity = 0.92;

            PopOrange = Hex("#0088FF");
            PopOrangeDark = Hex("#0055CC");
            PopOrangeHover = Hex("#006AE6");

            ChassisBorder = Freeze(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF));
            ChassisBevelTop = Freeze(Color.FromArgb(0xF6, 0xFF, 0xFF, 0xFF));
            ChassisBevelBot = Freeze(Color.FromArgb(0xC0, 0x7A, 0xA8, 0xDC));
            ChassisBevelBotLine = Freeze(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF));
            FooterTintBg = Freeze(Color.FromArgb(0x46, 0xFF, 0xFF, 0xFF));
            SeamDark = Freeze(Color.FromArgb(0x72, 0x79, 0xA4, 0xD8));
            SeamLight = Freeze(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF));
            EngravedLine = Freeze(Color.FromArgb(0x78, 0x7B, 0xA6, 0xD8));

            LcdOuterRingBg = Hex("#07162E");
            LcdOuterRingBorder = Freeze(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));
            LcdBezelBorder = Hex("#183E6B");
            LcdAmber = Hex("#5CF2FF");
            LcdAmberStrong = Hex("#C6FCFF");
            LcdAmberDim = Hex("#8AC4F2");
            LcdRed = Hex("#FF7CA3");
            LcdGreen = Hex("#58FFB8");
            LcdDashedLine = Freeze(Color.FromArgb(0x66, 0x5C, 0xF2, 0xFF));
            LcdGlowColor = Color.FromRgb(0x00, 0xB8, 0xFF);
            LcdDotColor = Color.FromArgb(0x1E, 0x62, 0xF2, 0xFF);
            LcdRingShadowColor = Colors.White;
            LcdRingShadowOpacity = 0.95;

            ChipBg = Freeze(Color.FromArgb(0x7C, 0xFF, 0xFF, 0xFF));
            ChipHoverBg = Freeze(Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF));
            ChipPressedBg = Freeze(Color.FromArgb(0x88, 0xBF, 0xDF, 0xFF));
            ChipBorderTop = Freeze(Color.FromArgb(0x8C, 0x80, 0xAD, 0xDE));
            ChipBorderBottom = Freeze(Color.FromArgb(0xF0, 0xFF, 0xFF, 0xFF));
            ChipText = Hex("#1B3C68");
            GhostText = Hex("#1F4270");
            GhostHoverBg = Freeze(Color.FromArgb(0x46, 0xFF, 0xFF, 0xFF));
            WinWellBorder = Freeze(Color.FromArgb(0xDC, 0xFF, 0xFF, 0xFF));
            WinKeyDrop = Hex("#7295BE");
            WinKeyIcon = Hex("#12315A");
            BadgeBg = Freeze(Color.FromArgb(0x36, 0x00, 0x88, 0xFF));
            BadgeBorder = Freeze(Color.FromArgb(0x66, 0x00, 0x72, 0xE5));
            BadgeText = Hex("#0B3572");
            LedOffBg = Hex("#92B0D1");
            LedOffBorder = Hex("#4B709C");
            LedOnBg = Hex("#44FFEA");
            LedOnGlowColor = Color.FromRgb(0x00, 0xC8, 0xFF);

            KeyBaseWhite = Freeze(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF));
            KeyBaseRim = Hex("#6C90BA");
            KeyMidRim = Hex("#A4C2E5");
            KeyBorder = Freeze(Color.FromArgb(0xCC, 0x8E, 0xB3, 0xDD));
            KeyInnerHi = Freeze(Color.FromArgb(0xEC, 0xFF, 0xFF, 0xFF));
            KeySelectedBorder = Hex("#0060D6");
            KeySelectedLed = Hex("#4AF3FF");
            KeySelectedLedGlowColor = Color.FromRgb(0x00, 0xD2, 0xFF);
            KeySelectedText = Brushes.White;
            KeyDisabledText = Hex("#6882A3");
            PowerRimDark = Hex("#0042A8");
            PowerRimMid = Hex("#006BE6");
            PowerBorder = Hex("#7CD4FF");
            PowerTopShine = Freeze(Color.FromArgb(0xE8, 0xFF, 0xFF, 0xFF));

            OverlayVeilBg = Freeze(Color.FromArgb(0x60, 0x12, 0x29, 0x4A));
            SheetBorder = Freeze(Color.FromArgb(0xE8, 0xFF, 0xFF, 0xFF));
            CardBg = Freeze(Color.FromArgb(0xAC, 0xEE, 0xF6, 0xFF));
            CardBorder = Freeze(Color.FromArgb(0xAA, 0x9F, 0xC1, 0xEA));
            DocsPaperBg = Freeze(Color.FromArgb(0xC8, 0xF8, 0xFC, 0xFF));
            DocsPaperBorder = Freeze(Color.FromArgb(0xAA, 0x9A, 0xBD, 0xE6));
            WarnCardBg = Freeze(Color.FromArgb(0xCC, 0xFF, 0xE9, 0xF2));
            WarnCardBorder = Hex("#E586B2");
            InputBg = Freeze(Color.FromArgb(0xDC, 0xF6, 0xFB, 0xFF));
            InputBorder = Hex("#8EB2DB");
            InputHoverBg = Hex("#D6EAFF");
            CheckBoxUncheckedBg = Hex("#F0F7FF");
            CheckBoxUncheckedBorder = Hex("#7CA3CE");
            SheetPrimaryRim = Hex("#0042A8");
            SheetPrimaryText = Hex("#FFFFFF");
            RowDivider = Freeze(Color.FromArgb(0x46, 0x6A, 0x95, 0xCA));
            CloseBtnHoverBg = Freeze(Color.FromArgb(0x42, 0x00, 0x88, 0xFF));

            KnobTickMajor = Hex("#15345C");
            KnobTickMinor = Hex("#5075A3");
            KnobTickDisabled = Hex("#9AB3D1");
            KnobTickShadow = Freeze(Color.FromArgb(0xE8, 0xFF, 0xFF, 0xFF));
            KnobMidCollarFill = Hex("#6586AE");
            KnobMidCollarStroke = Hex("#C6E2FF");
            KnobDarkSeam = Hex("#0D213D");
            KnobFaceOutline = Freeze(Color.FromArgb(0xAA, 0xFF, 0xFF, 0xFF));
            KnobPctText = Hex("#24528A");
            KnobNeedleBorder = Hex("#0052C2");
            KnobNeedleGlowColor = Color.FromRgb(0x00, 0xAA, 0xFF);
            KnobScaleShadow = Freeze(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF));
        }

        private static void ApplyMacGlassPalette()
        {
            Ink = Hex("#16181D");
            InkSoft = Hex("#24272E");
            Muted = Hex("#454954");
            LabelGray = Hex("#525866");
            PowerText = Hex("#FFFFFF");
            WhiteSoft = Freeze(Color.FromArgb(0xE8, 0xFF, 0xFF, 0xFF));
            TextEmbossedShadowColor = Colors.White;
            TextEmbossedShadowOpacity = 0.72;

            PopOrange = Hex("#007AFF");
            PopOrangeDark = Hex("#0051C8");
            PopOrangeHover = Hex("#0062CC");

            ChassisBorder = Freeze(Color.FromArgb(0x9C, 0xFF, 0xFF, 0xFF));
            ChassisBevelTop = Freeze(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF));
            ChassisBevelBot = Freeze(Color.FromArgb(0x28, 0x00, 0x00, 0x00));
            ChassisBevelBotLine = Freeze(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF));
            FooterTintBg = Freeze(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));
            SeamDark = Freeze(Color.FromArgb(0x24, 0x00, 0x00, 0x00));
            SeamLight = Freeze(Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF));
            EngravedLine = Freeze(Color.FromArgb(0x34, 0x00, 0x00, 0x00));

            LcdOuterRingBg = Freeze(Color.FromArgb(0x2E, 0x00, 0x00, 0x00));
            LcdOuterRingBorder = Freeze(Color.FromArgb(0xA6, 0xFF, 0xFF, 0xFF));
            LcdBezelBorder = Freeze(Color.FromArgb(0x4E, 0xFF, 0xFF, 0xFF));
            LcdAmber = Hex("#64D2FF");
            LcdAmberStrong = Hex("#FFFFFF");
            LcdAmberDim = Hex("#CBD5E1");
            LcdRed = Hex("#FF6961");
            LcdGreen = Hex("#30D158");
            LcdDashedLine = Freeze(Color.FromArgb(0x46, 0xFF, 0xFF, 0xFF));
            LcdGlowColor = Color.FromRgb(0x00, 0x7A, 0xFF);
            LcdDotColor = Color.FromArgb(0x0E, 0xFF, 0xFF, 0xFF);
            LcdRingShadowColor = Colors.White;
            LcdRingShadowOpacity = 0.55;

            ChipBg = Freeze(Color.FromArgb(0x56, 0xFF, 0xFF, 0xFF));
            ChipHoverBg = Freeze(Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF));
            ChipPressedBg = Freeze(Color.FromArgb(0x48, 0xD8, 0xDC, 0xE4));
            ChipBorderTop = Freeze(Color.FromArgb(0x2E, 0x00, 0x00, 0x00));
            ChipBorderBottom = Freeze(Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF));
            ChipText = Hex("#1F2329");
            GhostText = Hex("#22262C");
            GhostHoverBg = Freeze(Color.FromArgb(0x44, 0xFF, 0xFF, 0xFF));
            WinWellBorder = Freeze(Color.FromArgb(0x9C, 0xFF, 0xFF, 0xFF));
            WinKeyDrop = Freeze(Color.FromArgb(0x28, 0x00, 0x00, 0x00));
            WinKeyIcon = Hex("#16181D");
            BadgeBg = Freeze(Color.FromArgb(0x24, 0x00, 0x7A, 0xFF));
            BadgeBorder = Freeze(Color.FromArgb(0x48, 0x00, 0x7A, 0xFF));
            BadgeText = Hex("#0055C4");
            LedOffBg = Hex("#8E939C");
            LedOffBorder = Hex("#5C6069");
            LedOnBg = Hex("#30D158");
            LedOnGlowColor = Color.FromRgb(0x30, 0xD1, 0x58);

            KeyBaseWhite = Freeze(Color.FromArgb(0x6E, 0xFF, 0xFF, 0xFF));
            KeyBaseRim = Freeze(Color.FromArgb(0x2C, 0x00, 0x00, 0x00));
            KeyMidRim = Freeze(Color.FromArgb(0x16, 0x00, 0x00, 0x00));
            KeyBorder = Freeze(Color.FromArgb(0x34, 0x00, 0x00, 0x00));
            KeyInnerHi = Freeze(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));
            KeySelectedBorder = Hex("#0062CC");
            KeySelectedLed = Hex("#64D2FF");
            KeySelectedLedGlowColor = Color.FromRgb(0x00, 0x7A, 0xFF);
            KeySelectedText = Brushes.White;
            KeyDisabledText = Hex("#7A7F89");
            PowerRimDark = Hex("#004999");
            PowerRimMid = Hex("#0062CC");
            PowerBorder = Freeze(Color.FromArgb(0xB8, 0x8F, 0xC8, 0xFF));
            PowerTopShine = Freeze(Color.FromArgb(0xA8, 0xFF, 0xFF, 0xFF));

            OverlayVeilBg = Freeze(Color.FromArgb(0x3C, 0x00, 0x00, 0x00));
            SheetBorder = Freeze(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));
            CardBg = Freeze(Color.FromArgb(0x9E, 0xFF, 0xFF, 0xFF));
            CardBorder = Freeze(Color.FromArgb(0x28, 0x00, 0x00, 0x00));
            DocsPaperBg = Freeze(Color.FromArgb(0xBE, 0xFF, 0xFF, 0xFF));
            DocsPaperBorder = Freeze(Color.FromArgb(0x28, 0x00, 0x00, 0x00));
            WarnCardBg = Freeze(Color.FromArgb(0xC2, 0xFF, 0xEB, 0xE8));
            WarnCardBorder = Hex("#FF8E82");
            InputBg = Freeze(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));
            InputBorder = Freeze(Color.FromArgb(0x34, 0x00, 0x00, 0x00));
            InputHoverBg = Freeze(Color.FromArgb(0x30, 0x00, 0x7A, 0xFF));
            CheckBoxUncheckedBg = Freeze(Color.FromArgb(0xBE, 0xFF, 0xFF, 0xFF));
            CheckBoxUncheckedBorder = Hex("#A1A5AE");
            SheetPrimaryRim = Hex("#004C9E");
            SheetPrimaryText = Hex("#FFFFFF");
            RowDivider = Freeze(Color.FromArgb(0x24, 0x00, 0x00, 0x00));
            CloseBtnHoverBg = Freeze(Color.FromArgb(0x1E, 0x00, 0x00, 0x00));

            KnobTickMajor = Hex("#16181D");
            KnobTickMinor = Hex("#4B4F5A");
            KnobTickDisabled = Hex("#9CA1AB");
            KnobTickShadow = Freeze(Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF));
            KnobMidCollarFill = Freeze(Color.FromArgb(0x4E, 0x4A, 0x4E, 0x58));
            KnobMidCollarStroke = Freeze(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));
            KnobDarkSeam = Freeze(Color.FromArgb(0x64, 0x16, 0x18, 0x1D));
            KnobFaceOutline = Freeze(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF));
            KnobPctText = Hex("#3A3E48");
            KnobNeedleBorder = Hex("#0056B8");
            KnobNeedleGlowColor = Color.FromRgb(0x00, 0x7A, 0xFF);
            KnobScaleShadow = Freeze(Color.FromArgb(0x9C, 0xFF, 0xFF, 0xFF));
        }

        public static SolidColorBrush Freeze(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static SolidColorBrush Hex(string hex)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            return Freeze(c);
        }

        public static LinearGradientBrush Grad(string c1, string c2, double x1, double y1, double x2, double y2)
        {
            var g = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString(c1),
                (Color)ColorConverter.ConvertFromString(c2),
                new Point(x1, y1), new Point(x2, y2));
            g.Freeze();
            return g;
        }

        public static LinearGradientBrush ChassisBrush()
        {
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.85, 1.0) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#0D0F29"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#07071A"), 0.52));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#040412"), 1.0));
                    g.Freeze();
                    return g;
                }
                case UiThemeKind.Y2K:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1.0, 1.0) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#ECF6FF"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#D2E4FB"), 0.48));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#C4D7F5"), 0.78));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#DCE3FF"), 1.0));
                    g.Freeze();
                    return g;
                }
                case UiThemeKind.MacGlass:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1.0, 1.0) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#58FFFFFF"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#38F2F6FC"), 0.52));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#4EEEF2F8"), 1.0));
                    g.Freeze();
                    return g;
                }
                default:
                {
                    // 121deg warm titanium silver gradient: #EDEDEB -> 49% #DFDFDC -> #CDCECA
                    var g = new LinearGradientBrush { StartPoint = new Point(0.0, 0.0), EndPoint = new Point(0.86, 0.52) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#EDEDEB"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#DFDFDC"), 0.49));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#CDCECA"), 1.0));
                    g.Freeze();
                    return g;
                }
            }
        }

        public static LinearGradientBrush KeycapBrush()
        {
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#202242", "#14152D", 0.0, 0.0, 0.25, 1.0);
                case UiThemeKind.Y2K:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.2, 1.0) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#FFFFFF"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#DFEEFF"), 0.50));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#CBE0FA"), 1.0));
                    g.Freeze();
                    return g;
                }
                case UiThemeKind.MacGlass:
                    return Grad("#8AFFFFFF", "#6EF2F5FA", 0.0, 0.0, 0.0, 1.0);
                default:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0.0, 0.0), EndPoint = new Point(0.35, 1.0) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#F9F9F6"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#EBECE9"), 0.54));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#DEDFDB"), 1.0));
                    g.Freeze();
                    return g;
                }
            }
        }

        public static LinearGradientBrush KeycapHoverBrush()
        {
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#2B2F5A", "#1B1D3D", 0.0, 0.0, 0.25, 1.0);
                case UiThemeKind.Y2K:
                    return Grad("#FFFFFF", "#D8ECFF", 0.0, 0.0, 0.2, 1.0);
                case UiThemeKind.MacGlass:
                    return Grad("#B8FFFFFF", "#94F5F8FD", 0.0, 0.0, 0.0, 1.0);
                default:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0.0, 0.0), EndPoint = new Point(0.35, 1.0) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#FFFFFF"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#F2F3F0"), 0.54));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#E4E5E1"), 1.0));
                    g.Freeze();
                    return g;
                }
            }
        }

        public static LinearGradientBrush KeycapPressedBrush()
        {
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#111229", "#1B1C3A", 0.0, 0.0, 0.0, 1.0);
                case UiThemeKind.Y2K:
                    return Grad("#C3DCF9", "#E0F0FF", 0.0, 0.0, 0.0, 1.0);
                case UiThemeKind.MacGlass:
                    return Grad("#72DDE3EC", "#88F0F3F8", 0.0, 0.0, 0.0, 1.0);
                default:
                    return Grad("#DEDFD9", "#EBECE9", 0.0, 0.0, 0.0, 1.0);
            }
        }

        public static LinearGradientBrush KeySelectedBg()
        {
            if (_activeAccentOverride != null && CurrentTheme != UiThemeKind.Default)
            {
                return Grad(_activeAccentOverride.HexMain, _activeAccentOverride.HexDark, 0, 0, 0, 1);
            }
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#2430A8", "#0E1368", 0, 0, 0, 1);
                case UiThemeKind.Y2K:
                    return Grad("#1F9EFF", "#0055E0", 0, 0, 0, 1);
                case UiThemeKind.MacGlass:
                    return Grad("#1A8CFF", "#0062CC", 0, 0, 0, 1);
                default:
                    return Grad("#30312F", "#41423E", 0, 0, 0, 1);
            }
        }

        public static LinearGradientBrush OrangeRunBrush()
        {
            if (_activeAccentOverride != null)
            {
                return Grad(_activeAccentOverride.HexLight, _activeAccentOverride.HexMain, 0, 0, 0, 1);
            }
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#2F4BFF", "#0000DC", 0, 0, 0, 1);
                case UiThemeKind.Y2K:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#4CE0FF"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#008CFF"), 0.48));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#005AE6"), 1.0));
                    g.Freeze();
                    return g;
                }
                case UiThemeKind.MacGlass:
                    return Grad("#2E96FF", "#007AFF", 0, 0, 0, 1);
                default:
                    return Grad("#FF8A4B", "#F55B19", 0, 0, 0, 1);
            }
        }

        public static LinearGradientBrush OrangeRunHoverBrush()
        {
            if (_activeAccentOverride != null)
            {
                return Grad(_activeAccentOverride.HexLight, _activeAccentOverride.HexHover, 0, 0, 0, 1);
            }
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#4963FF", "#161BF2", 0, 0, 0, 1);
                case UiThemeKind.Y2K:
                    return Grad("#72ECFF", "#126CFF", 0, 0, 0, 1);
                case UiThemeKind.MacGlass:
                    return Grad("#45A4FF", "#1484FF", 0, 0, 0, 1);
                default:
                    return Grad("#FF9961", "#FA6927", 0, 0, 0, 1);
            }
        }

        public static LinearGradientBrush LcdBgBrush()
        {
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0.0, 0.0), EndPoint = new Point(0.32, 1.0) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#EB101230"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#F207081C"), 0.60));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#EB0D102C"), 1.0));
                    g.Freeze();
                    return g;
                }
                case UiThemeKind.Y2K:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0.0, 0.0), EndPoint = new Point(0.32, 1.0) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#13335C"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#081B38"), 0.58));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#0B264C"), 1.0));
                    g.Freeze();
                    return g;
                }
                case UiThemeKind.MacGlass:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0.0, 0.0), EndPoint = new Point(0.30, 1.0) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#B8191D26"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#C612161F"), 0.62));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#B8191E28"), 1.0));
                    g.Freeze();
                    return g;
                }
                default:
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0.0, 0.0), EndPoint = new Point(0.28, 1.0) };
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#2D2E2B"), 0.0));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#161815"), 0.61));
                    g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#20211F"), 1.0));
                    g.Freeze();
                    return g;
                }
            }
        }

        public static LinearGradientBrush WinWellBg()
        {
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#B0050514", "#B01A1E40", 0, 0, 0, 1);
                case UiThemeKind.Y2K:
                    return Grad("#7C88ACD6", "#88D6E9FF", 0, 0, 0, 1);
                case UiThemeKind.MacGlass:
                    return Grad("#20000000", "#18FFFFFF", 0, 0, 0, 1);
                default:
                    return Grad("#8C8E89", "#ADAFAB", 0, 0, 0, 1);
            }
        }

        public static LinearGradientBrush SheetBgBrush()
        {
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#F013142C", "#F40A0B1C", 0.0, 0.0, 0.65, 1.0);
                case UiThemeKind.Y2K:
                    return Grad("#EAF2F8FF", "#E2D6E8FF", 0.0, 0.0, 0.65, 1.0);
                case UiThemeKind.MacGlass:
                    return Grad("#E4FAFBFD", "#DCF0F4FA", 0.0, 0.0, 0.65, 1.0);
                default:
                    return Grad("#F0F0EC", "#D6D7D3", 0.0, 0.0, 0.65, 1.0);
            }
        }

        public static LinearGradientBrush SheetPrimaryOrangeBrush()
        {
            if (_activeAccentOverride != null)
                return Grad(_activeAccentOverride.HexLight, _activeAccentOverride.HexMain, 0, 0, 0, 1);
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#3854FF", "#0000E0", 0, 0, 0, 1);
                case UiThemeKind.Y2K:
                    return Grad("#4CE0FF", "#0066F5", 0, 0, 0, 1);
                case UiThemeKind.MacGlass:
                    return Grad("#2E96FF", "#007AFF", 0, 0, 0, 1);
                default:
                    return Grad("#FF9656", "#F55B19", 0, 0, 0, 1);
            }
        }

        public static LinearGradientBrush SheetPrimaryOrangeHoverBrush()
        {
            if (_activeAccentOverride != null)
                return Grad(_activeAccentOverride.HexLight, _activeAccentOverride.HexHover, 0, 0, 0, 1);
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#526CFF", "#1C24F5", 0, 0, 0, 1);
                case UiThemeKind.Y2K:
                    return Grad("#70EAFF", "#187AFF", 0, 0, 0, 1);
                case UiThemeKind.MacGlass:
                    return Grad("#45A4FF", "#1484FF", 0, 0, 0, 1);
                default:
                    return Grad("#FFA268", "#FA6A2A", 0, 0, 0, 1);
            }
        }

        public static LinearGradientBrush KnobOuterLip()
        {
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#283068", "#8585FF", 0.5, 0.0, 0.5, 1.0);
                case UiThemeKind.Y2K:
                    return Grad("#84A9D6", "#FFFFFF", 0.5, 0.0, 0.5, 1.0);
                case UiThemeKind.MacGlass:
                    return Grad("#3A000000", "#DDFFFFFF", 0.5, 0.0, 0.5, 1.0);
                default:
                    return Grad("#989A95", "#FFFFFF", 0.5, 0.0, 0.5, 1.0);
            }
        }

        public static LinearGradientBrush KnobNeedleBrush()
        {
            if (_activeAccentOverride != null)
                return Grad(_activeAccentOverride.HexLight, _activeAccentOverride.HexMain, 0, 0, 1, 0);
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#9AA8FF", "#283EFF", 0, 0, 1, 0);
                case UiThemeKind.Y2K:
                    return Grad("#54E8FF", "#0066FF", 0, 0, 1, 0);
                case UiThemeKind.MacGlass:
                    return Grad("#33A0FF", "#007AFF", 0, 0, 1, 0);
                default:
                    return Grad("#FF8A4B", "#EE4F10", 0, 0, 1, 0);
            }
        }

        public static LinearGradientBrush GetActiveAccentSparkBrush()
        {
            if (_activeAccentOverride != null)
                return Grad(_activeAccentOverride.HexLight, _activeAccentOverride.HexMain, 0, 0, 1, 1);
            switch (CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    return Grad("#85A8FF", "#283EFF", 0, 0, 1, 1);
                case UiThemeKind.Y2K:
                    return Grad("#54F0FF", "#0066FF", 0, 0, 1, 1);
                case UiThemeKind.MacGlass:
                    return Grad("#38A0FF", "#007AFF", 0, 0, 1, 1);
                default:
                    return Grad("#FF7633", "#F05212", 0, 0, 1, 1);
            }
        }
    }

    public static class TitaniumTextures
    {
        private static readonly Dictionary<UiThemeKind, BitmapSource> KnurledCache = new Dictionary<UiThemeKind, BitmapSource>();
        private static readonly Dictionary<UiThemeKind, BitmapSource> FaceCache = new Dictionary<UiThemeKind, BitmapSource>();
        private static readonly Dictionary<UiThemeKind, DrawingBrush> BrushedCache = new Dictionary<UiThemeKind, DrawingBrush>();
        private static readonly Dictionary<UiThemeKind, DrawingBrush> LcdDotsCache = new Dictionary<UiThemeKind, DrawingBrush>();
        private static readonly Dictionary<UiThemeKind, DrawingBrush> VentCache = new Dictionary<UiThemeKind, DrawingBrush>();
        private static BitmapImage _hermesBackdrop;
        private static BitmapImage _sponsorWechatQr;
        private static BitmapImage _sponsorAlipayQr;
        private static string _customWallpaperCacheKey = "";
        private static BitmapSource _customWallpaperCache;

        public static BitmapSource LoadCustomWallpaper(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            try
            {
                var fi = new System.IO.FileInfo(path);
                if (!fi.Exists) return null;
                string key = path + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
                if (string.Equals(_customWallpaperCacheKey, key, StringComparison.OrdinalIgnoreCase) && _customWallpaperCache != null)
                    return _customWallpaperCache;

                byte[] bytes = System.IO.File.ReadAllBytes(path);
                if (bytes == null || bytes.Length < 64) return null;

                using (var ms = new System.IO.MemoryStream(bytes))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth = 1600;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();
                    _customWallpaperCacheKey = key;
                    _customWallpaperCache = bmp;
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }

        public static DrawingBrush GetBrushedMetalBrush()
        {
            return GetBrushedMetalBrush(TitaniumPalette.CurrentTheme);
        }

        public static DrawingBrush GetBrushedMetalBrush(UiThemeKind theme)
        {
            DrawingBrush cached;
            if (BrushedCache.TryGetValue(theme, out cached)) return cached;

            var group = new DrawingGroup();
            if (theme == UiThemeKind.Hermes)
            {
                group.Children.Add(new GeometryDrawing(
                    TitaniumPalette.Freeze(Color.FromArgb(0x0E, 0x85, 0xA8, 0xFF)),
                    null, new RectangleGeometry(new Rect(0, 0, 1, 0.5))));
                group.Children.Add(new GeometryDrawing(
                    TitaniumPalette.Freeze(Color.FromArgb(0x08, 0x00, 0x00, 0x00)),
                    null, new RectangleGeometry(new Rect(0, 2.0, 1, 0.7))));
            }
            else if (theme == UiThemeKind.Y2K)
            {
                group.Children.Add(new GeometryDrawing(
                    TitaniumPalette.Freeze(Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF)),
                    null, new RectangleGeometry(new Rect(0, 0, 1, 0.8))));
                group.Children.Add(new GeometryDrawing(
                    TitaniumPalette.Freeze(Color.FromArgb(0x08, 0x42, 0x8C, 0xE6)),
                    null, new RectangleGeometry(new Rect(0, 2.4, 1, 0.6))));
            }
            else if (theme == UiThemeKind.MacGlass)
            {
                group.Children.Add(new GeometryDrawing(
                    TitaniumPalette.Freeze(Color.FromArgb(0x08, 0xFF, 0xFF, 0xFF)),
                    null, new RectangleGeometry(new Rect(0, 0, 1, 0.6))));
            }
            else
            {
                group.Children.Add(new GeometryDrawing(
                    TitaniumPalette.Freeze(Color.FromArgb(0x07, 0x00, 0x00, 0x00)),
                    null, new RectangleGeometry(new Rect(0, 0, 1, 0.6))));
                group.Children.Add(new GeometryDrawing(
                    TitaniumPalette.Freeze(Color.FromArgb(0x13, 0xFF, 0xFF, 0xFF)),
                    null, new RectangleGeometry(new Rect(0, 2.3, 1, 0.55))));
                group.Children.Add(new GeometryDrawing(
                    TitaniumPalette.Freeze(Color.FromArgb(0x05, 0x00, 0x00, 0x00)),
                    null, new RectangleGeometry(new Rect(0, 3.0, 1, 0.6))));
            }

            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 1, 4),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 1, 4),
                ViewboxUnits = BrushMappingMode.Absolute,
                Opacity = theme == UiThemeKind.Hermes ? 0.52 : (theme == UiThemeKind.MacGlass ? 0.40 : 0.72)
            };
            brush.Freeze();
            BrushedCache[theme] = brush;
            return brush;
        }

        public static DrawingBrush GetLcdDotGridBrush()
        {
            return GetLcdDotGridBrush(TitaniumPalette.CurrentTheme);
        }

        public static DrawingBrush GetLcdDotGridBrush(UiThemeKind theme)
        {
            DrawingBrush cached;
            if (LcdDotsCache.TryGetValue(theme, out cached)) return cached;

            Color dotColor = Color.FromArgb(0x18, 0xFE, 0xB0, 0x60);
            if (theme == UiThemeKind.Hermes) dotColor = Color.FromArgb(0x16, 0x85, 0xA8, 0xFF);
            else if (theme == UiThemeKind.Y2K) dotColor = Color.FromArgb(0x1E, 0x5C, 0xF2, 0xFF);
            else if (theme == UiThemeKind.MacGlass) dotColor = Color.FromArgb(0x0E, 0xFF, 0xFF, 0xFF);

            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(dotColor),
                null,
                new EllipseGeometry(new Point(0.8, 0.8), 0.65, 0.65)));

            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 3, 3),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 3, 3),
                ViewboxUnits = BrushMappingMode.Absolute
            };
            brush.Freeze();
            LcdDotsCache[theme] = brush;
            return brush;
        }

        public static DrawingBrush GetVentTileBrush()
        {
            return GetVentTileBrush(TitaniumPalette.CurrentTheme);
        }

        public static DrawingBrush GetVentTileBrush(UiThemeKind theme)
        {
            DrawingBrush cached;
            if (VentCache.TryGetValue(theme, out cached)) return cached;

            Color rimHi, collar, center;
            if (theme == UiThemeKind.Hermes)
            {
                rimHi = Color.FromArgb(0x36, 0x85, 0x85, 0xFF);
                collar = Color.FromRgb(0x17, 0x1A, 0x3D);
                center = Color.FromRgb(0x05, 0x05, 0x14);
            }
            else if (theme == UiThemeKind.Y2K)
            {
                rimHi = Color.FromArgb(0xEA, 0xFF, 0xFF, 0xFF);
                collar = Color.FromRgb(0x6D, 0x95, 0xC6);
                center = Color.FromRgb(0x28, 0x4E, 0x82);
            }
            else if (theme == UiThemeKind.MacGlass)
            {
                rimHi = Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF);
                collar = Color.FromArgb(0x38, 0x3A, 0x3A, 0x42);
                center = Color.FromArgb(0x52, 0x1D, 0x1D, 0x1F);
            }
            else
            {
                rimHi = Color.FromRgb(0xFD, 0xFD, 0xFB);
                collar = Color.FromRgb(0x5D, 0x60, 0x5D);
                center = Color.FromRgb(0x26, 0x27, 0x26);
            }

            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(rimHi),
                null,
                new EllipseGeometry(new Point(4.0, 5.15), 2.15, 2.05)));
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(collar),
                null,
                new EllipseGeometry(new Point(4.0, 4.0), 2.05, 2.05)));
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(center),
                null,
                new EllipseGeometry(new Point(4.0, 3.85), 1.55, 1.55)));

            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 9, 9),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 9, 9),
                ViewboxUnits = BrushMappingMode.Absolute
            };
            brush.Freeze();
            VentCache[theme] = brush;
            return brush;
        }

        public static BitmapSource GetHermesBackdropImage()
        {
            if (_hermesBackdrop != null) return _hermesBackdrop;
            _hermesBackdrop = LoadPackBitmap("pack://application:,,,/NovaFSR;component/themes/hermes_throne.jpg");
            return _hermesBackdrop;
        }

        public static BitmapSource GetSponsorWechatQrImage()
        {
            if (_sponsorWechatQr != null) return _sponsorWechatQr;
            _sponsorWechatQr = LoadPackBitmap("pack://application:,,,/NovaFSR;component/sponsor/wechat_qr.png");
            return _sponsorWechatQr;
        }

        public static BitmapSource GetSponsorAlipayQrImage()
        {
            if (_sponsorAlipayQr != null) return _sponsorAlipayQr;
            _sponsorAlipayQr = LoadPackBitmap("pack://application:,,,/NovaFSR;component/sponsor/alipay_qr.png");
            return _sponsorAlipayQr;
        }

        private static BitmapImage LoadPackBitmap(string packUri)
        {
            try
            {
                if (!UriParser.IsKnownScheme("pack"))
                {
                    string ensurePack = System.IO.Packaging.PackUriHelper.UriSchemePack;
                    if (ensurePack == null) { }
                }
                if (Application.ResourceAssembly == null)
                    Application.ResourceAssembly = typeof(TitaniumTextures).Assembly;

                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(packUri, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        public static BitmapSource GetKnurledRingBitmap(int size)
        {
            return GetKnurledRingBitmap(size, TitaniumPalette.CurrentTheme);
        }

        public static BitmapSource GetKnurledRingBitmap(int size, UiThemeKind theme)
        {
            BitmapSource cached;
            if (KnurledCache.TryGetValue(theme, out cached) && cached.PixelWidth == size) return cached;

            var wb = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
            int stride = size * 4;
            byte[] pixels = new byte[size * stride];

            double cx = (size - 1) * 0.5;
            double cy = (size - 1) * 0.5;
            double outerR = size * 0.5 - 1.0;

            double hiR, hiG, hiB, midR, midG, midB, dkR, dkG, dkB, tailR, tailG, tailB;
            if (theme == UiThemeKind.Hermes)
            {
                hiR = 138; hiG = 152; hiB = 255;
                midR = 52; midG = 60; midB = 122;
                dkR = 12; dkG = 14; dkB = 34;
                tailR = 78; tailG = 88; tailB = 168;
            }
            else if (theme == UiThemeKind.Y2K)
            {
                hiR = 255; hiG = 255; hiB = 255;
                midR = 148; midG = 186; midB = 232;
                dkR = 54; dkG = 92; dkB = 144;
                tailR = 205; tailG = 228; tailB = 255;
            }
            else if (theme == UiThemeKind.MacGlass)
            {
                hiR = 255; hiG = 255; hiB = 255;
                midR = 198; midG = 201; midB = 208;
                dkR = 126; dkG = 130; dkB = 140;
                tailR = 226; tailG = 229; tailB = 235;
            }
            else
            {
                hiR = 255; hiG = 255; hiB = 255;
                midR = 153; midG = 155; midB = 149;
                dkR = 69; dkG = 70; dkB = 65;
                tailR = 191; tailG = 192; tailB = 187;
            }

            for (int y = 0; y < size; y++)
            {
                double dy = y - cy;
                int rowOff = y * stride;
                for (int x = 0; x < size; x++)
                {
                    double dx = x - cx;
                    double r = Math.Sqrt(dx * dx + dy * dy);
                    double alpha = Clamp01(outerR - r + 0.5);
                    if (alpha <= 0.0) continue;

                    double deg = Math.Atan2(dx, -dy) * 180.0 / Math.PI;
                    if (deg < 0.0) deg += 360.0;
                    double t = deg % 1.8;

                    double cr, cg, cb;
                    if (t < 0.40)
                    {
                        cr = hiR; cg = hiG; cb = hiB;
                    }
                    else if (t < 0.49)
                    {
                        double k = (t - 0.40) / 0.09;
                        cr = Lerp(hiR, midR, k); cg = Lerp(hiG, midG, k); cb = Lerp(hiB, midB, k);
                    }
                    else if (t < 0.99)
                    {
                        cr = midR; cg = midG; cb = midB;
                    }
                    else if (t < 1.14)
                    {
                        double k = (t - 0.99) / 0.15;
                        cr = Lerp(midR, dkR, k); cg = Lerp(midG, dkG, k); cb = Lerp(midB, dkB, k);
                    }
                    else if (t < 1.42)
                    {
                        cr = dkR; cg = dkG; cb = dkB;
                    }
                    else if (t < 1.50)
                    {
                        double k = (t - 1.42) / 0.08;
                        cr = Lerp(dkR, tailR, k); cg = Lerp(dkG, tailG, k); cb = Lerp(dkB, tailB, k);
                    }
                    else
                    {
                        double k = (t - 1.50) / 0.30;
                        cr = Lerp(tailR, hiR, k); cg = Lerp(tailG, hiG, k); cb = Lerp(tailB, hiB, k);
                    }

                    double proj = (dx * 0.978 + dy * 0.208) / outerR;
                    if (proj < -0.25)
                    {
                        double hi = Clamp01((-proj - 0.25) / 0.75) * 0.25;
                        cr = Lerp(cr, theme == UiThemeKind.Hermes ? 185.0 : 255.0, hi);
                        cg = Lerp(cg, theme == UiThemeKind.Hermes ? 200.0 : 255.0, hi);
                        cb = Lerp(cb, 255.0, hi);
                    }
                    else if (proj > 0.0 && proj < 0.70)
                    {
                        double sh = Math.Sin(proj / 0.70 * Math.PI) * 0.22;
                        cr *= (1.0 - sh);
                        cg *= (1.0 - sh);
                        cb *= (1.0 - sh);
                    }
                    else if (proj >= 0.70)
                    {
                        double rim = Clamp01((proj - 0.70) / 0.30) * 0.22;
                        cr = Lerp(cr, theme == UiThemeKind.Hermes ? 140.0 : 255.0, rim);
                        cg = Lerp(cg, theme == UiThemeKind.Hermes ? 160.0 : 255.0, rim);
                        cb = Lerp(cb, 255.0, rim);
                    }

                    double finalAlpha = theme == UiThemeKind.MacGlass ? alpha * 0.84 : alpha;
                    byte a = (byte)Math.Round(finalAlpha * 255.0);
                    int idx = rowOff + x * 4;
                    pixels[idx + 0] = (byte)Math.Round(ClampByte(cb) * finalAlpha);
                    pixels[idx + 1] = (byte)Math.Round(ClampByte(cg) * finalAlpha);
                    pixels[idx + 2] = (byte)Math.Round(ClampByte(cr) * finalAlpha);
                    pixels[idx + 3] = a;
                }
            }

            wb.WritePixels(new Int32Rect(0, 0, size, size), pixels, stride, 0);
            wb.Freeze();
            KnurledCache[theme] = wb;
            return wb;
        }

        public static BitmapSource GetAnisotropicFaceBitmap(int size)
        {
            return GetAnisotropicFaceBitmap(size, TitaniumPalette.CurrentTheme);
        }

        public static BitmapSource GetAnisotropicFaceBitmap(int size, UiThemeKind theme)
        {
            BitmapSource cached;
            if (FaceCache.TryGetValue(theme, out cached) && cached.PixelWidth == size) return cached;

            var wb = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
            int stride = size * 4;
            byte[] pixels = new byte[size * stride];

            double cx = (size - 1) * 0.5;
            double cy = (size - 1) * 0.5;
            double outerR = size * 0.5 - 1.0;

            double[] stops = new double[] { 0.00, 0.07, 0.14, 0.28, 0.41, 0.50, 0.62, 0.78, 0.88, 1.00 };
            byte[][] colors;
            if (theme == UiThemeKind.Hermes)
            {
                colors = new byte[][]
                {
                    new byte[] { 0x10, 0x12, 0x2B },
                    new byte[] { 0x22, 0x28, 0x58 },
                    new byte[] { 0x35, 0x3E, 0x82 },
                    new byte[] { 0x12, 0x14, 0x2E },
                    new byte[] { 0x28, 0x30, 0x6A },
                    new byte[] { 0x10, 0x12, 0x2B },
                    new byte[] { 0x32, 0x3C, 0x7D },
                    new byte[] { 0x16, 0x19, 0x38 },
                    new byte[] { 0x2D, 0x34, 0x70 },
                    new byte[] { 0x10, 0x12, 0x2B }
                };
            }
            else if (theme == UiThemeKind.Y2K)
            {
                colors = new byte[][]
                {
                    new byte[] { 0xC6, 0xDC, 0xF8 },
                    new byte[] { 0xE8, 0xF4, 0xFF },
                    new byte[] { 0xFF, 0xFF, 0xFF },
                    new byte[] { 0xC0, 0xD7, 0xF4 },
                    new byte[] { 0xEE, 0xEA, 0xFF },
                    new byte[] { 0xBF, 0xE5, 0xFF },
                    new byte[] { 0xFF, 0xFF, 0xFF },
                    new byte[] { 0xCC, 0xDF, 0xF7 },
                    new byte[] { 0xF4, 0xFB, 0xFF },
                    new byte[] { 0xC6, 0xDC, 0xF8 }
                };
            }
            else if (theme == UiThemeKind.MacGlass)
            {
                colors = new byte[][]
                {
                    new byte[] { 0xE4, 0xE6, 0xEC },
                    new byte[] { 0xF4, 0xF5, 0xF8 },
                    new byte[] { 0xFF, 0xFF, 0xFF },
                    new byte[] { 0xE8, 0xEA, 0xEF },
                    new byte[] { 0xF8, 0xF9, 0xFC },
                    new byte[] { 0xE6, 0xE8, 0xEE },
                    new byte[] { 0xFF, 0xFF, 0xFF },
                    new byte[] { 0xEB, 0xED, 0xF2 },
                    new byte[] { 0xFC, 0xFC, 0xFE },
                    new byte[] { 0xE4, 0xE6, 0xEC }
                };
            }
            else
            {
                colors = new byte[][]
                {
                    new byte[] { 0xBA, 0xBB, 0xB6 },
                    new byte[] { 0xE2, 0xE3, 0xDF },
                    new byte[] { 0xFD, 0xFE, 0xFB },
                    new byte[] { 0xBD, 0xBE, 0xB9 },
                    new byte[] { 0xE9, 0xE9, 0xE5 },
                    new byte[] { 0xC2, 0xC3, 0xBE },
                    new byte[] { 0xFB, 0xFB, 0xF9 },
                    new byte[] { 0xC8, 0xCA, 0xC5 },
                    new byte[] { 0xF9, 0xF9, 0xF8 },
                    new byte[] { 0xBA, 0xBB, 0xB6 }
                };
            }

            double grooveAmp = theme == UiThemeKind.MacGlass ? 2.0 : (theme == UiThemeKind.Hermes ? 3.2 : 3.8);

            for (int y = 0; y < size; y++)
            {
                double dy = y - cy;
                int rowOff = y * stride;
                for (int x = 0; x < size; x++)
                {
                    double dx = x - cx;
                    double r = Math.Sqrt(dx * dx + dy * dy);
                    double alpha = Clamp01(outerR - r + 0.5);
                    if (alpha <= 0.0) continue;

                    double deg = Math.Atan2(dx, -dy) * 180.0 / Math.PI;
                    if (deg < 0.0) deg += 360.0;
                    double frac = ((deg - 12.0 + 360.0) % 360.0) / 360.0;

                    int s = 0;
                    while (s < stops.Length - 2 && frac > stops[s + 1]) s++;
                    double seg = (stops[s + 1] - stops[s]);
                    double k = seg > 0.0 ? (frac - stops[s]) / seg : 0.0;

                    double cr = Lerp(colors[s][0], colors[s + 1][0], k);
                    double cg = Lerp(colors[s][1], colors[s + 1][1], k);
                    double cb = Lerp(colors[s][2], colors[s + 1][2], k);

                    double groove = Math.Sin(r * (Math.PI * 2.0 / 3.4));
                    double delta = groove * grooveAmp;
                    cr += delta; cg += delta; cb += delta;

                    double edgeDist = outerR - r;
                    if (edgeDist < 2.2)
                    {
                        double rimShade = (1.0 - edgeDist / 2.2) * (dy < 0 ? 12.0 : -14.0);
                        cr += rimShade; cg += rimShade; cb += rimShade;
                    }

                    double finalAlpha = theme == UiThemeKind.MacGlass ? alpha * 0.84 : alpha;
                    byte a = (byte)Math.Round(finalAlpha * 255.0);
                    int idx = rowOff + x * 4;
                    pixels[idx + 0] = (byte)Math.Round(ClampByte(cb) * finalAlpha);
                    pixels[idx + 1] = (byte)Math.Round(ClampByte(cg) * finalAlpha);
                    pixels[idx + 2] = (byte)Math.Round(ClampByte(cr) * finalAlpha);
                    pixels[idx + 3] = a;
                }
            }

            wb.WritePixels(new Int32Rect(0, 0, size, size), pixels, stride, 0);
            wb.Freeze();
            FaceCache[theme] = wb;
            return wb;
        }

        private static double Clamp01(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }

        private static double ClampByte(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 255.0) return 255.0;
            return v;
        }

        private static double Lerp(double a, double b, double t)
        {
            return a + (b - a) * t;
        }
    }

    public class TitaniumKnobControl : Grid
    {
        private static readonly int[] AnchorPercents = new int[] { 33, 50, 67, 75, 90, 100 };

        public event Action<int> PercentChanged;
        public event Action LockedInteractionAttempted;
        public event Action UnavailableInteractionAttempted;

        private readonly Canvas _canvas;
        private readonly System.Windows.Shapes.Path[] _majorTicks = new System.Windows.Shapes.Path[6];
        private readonly Button[] _anchorButtons = new Button[6];
        private readonly RotateTransform _knurledRotate;
        private readonly RotateTransform _needleRotate;
        private readonly TextBlock _ratioText;
        private readonly System.Windows.Documents.Run _ratioNumRun;
        private readonly System.Windows.Documents.Run _ratioSignRun;
        private readonly TextBlock _pctText;
        private readonly FrameworkElement _knobHitTarget;
        private readonly DispatcherTimer _sweepTickTimer;

        private int _percent = DriverEngine.DefaultScalePercent; // 33..100 (%)
        private bool _isLocked;
        private bool _supportsCustomRatios = true;
        private bool _isFeatureAvailable = true;
        private bool _isDragging;
        private double? _lastDragAngle;
        private int _lastMinorTickIndex = int.MinValue;
        private bool _endStopPlayedForCurrentHit;
        private double _sweepStartAngle;
        private double _sweepTargetAngle;
        private int _lastSweepTickSlot;
        private bool _sweepActive;

        public TitaniumKnobControl()
        {
            Width = double.NaN;
            Height = double.NaN;
            Focusable = true;
            FocusVisualStyle = null;
            Background = Brushes.Transparent;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            ToolTipService.SetShowOnDisabled(this, true);

            _sweepTickTimer = new DispatcherTimer(DispatcherPriority.Render);
            _sweepTickTimer.Interval = TimeSpan.FromMilliseconds(18);
            _sweepTickTimer.Tick += OnSweepTickTimer;
            Unloaded += (s, e) => StopSweepTickTimer();

            var vb = new Viewbox
            {
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            _canvas = new Canvas
            {
                Width = 400,
                Height = 400,
                Background = Brushes.Transparent
            };

            // Map each anchor percent to its nearest tick index among 0..60
            int[] majorTickIndices = new int[AnchorPercents.Length];
            for (int a = 0; a < AnchorPercents.Length; a++)
            {
                majorTickIndices[a] = Math.Max(0, Math.Min(60, (int)Math.Round((AngleForPercent(AnchorPercents[a]) + 120.0) / 4.0)));
            }

            // 1. 61 Ticks from -120deg to +120deg (step 4deg), with 1px engraved shadow underneath
            for (int k = 0; k <= 60; k++)
            {
                int majorIdx = -1;
                for (int a = 0; a < majorTickIndices.Length; a++)
                {
                    if (majorTickIndices[a] == k) { majorIdx = a; break; }
                }
                bool isMajor = (majorIdx >= 0);
                bool isHalf = !isMajor && (k % 5 == 0);
                double yTop = isMajor ? 44.0 : (isHalf ? 51.0 : 55.0);
                double strokeW = isMajor ? 3.2 : (isHalf ? 2.1 : 1.3);
                double angle = k * 4.0 - 120.0;

                var geom = new LineGeometry(new Point(200, 65), new Point(200, yTop));
                var pShadow = new System.Windows.Shapes.Path
                {
                    Data = geom,
                    Stroke = TitaniumPalette.KnobTickShadow,
                    StrokeThickness = strokeW,
                    RenderTransform = new RotateTransform(angle, 200, 200),
                    IsHitTestVisible = false
                };
                Canvas.SetTop(pShadow, 1.0);
                _canvas.Children.Add(pShadow);

                var p = new System.Windows.Shapes.Path
                {
                    Data = geom,
                    Stroke = isMajor ? TitaniumPalette.KnobTickMajor : TitaniumPalette.KnobTickMinor,
                    StrokeThickness = strokeW,
                    RenderTransform = new RotateTransform(angle, 200, 200),
                    IsHitTestVisible = false
                };
                _canvas.Children.Add(p);

                if (isMajor)
                {
                    _majorTicks[majorIdx] = p;
                }
            }

            // 2. Knob ambient drop shadow & beveled bezel rings (center 200,200)
            // Cache all 3 static blurred shadow ellipses once into a single BitmapCache (no text inside)
            var shadowCacheCanvas = new Canvas
            {
                Width = 400,
                Height = 400,
                IsHitTestVisible = false,
                CacheMode = new BitmapCache()
            };

            Color shColor = TitaniumPalette.IsDarkTheme
                ? Color.FromArgb(0x78, 0x00, 0x00, 0x10)
                : Color.FromArgb(0x28, 0x20, 0x21, 0x1C);
            var softShadow = new Ellipse
            {
                Width = 250,
                Height = 250,
                Fill = TitaniumPalette.Freeze(shColor),
                IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = 24, RenderingBias = RenderingBias.Performance }
            };
            Canvas.SetLeft(softShadow, 81);
            Canvas.SetTop(softShadow, 96);
            shadowCacheCanvas.Children.Add(softShadow);

            var midShadow = new Ellipse
            {
                Width = 246,
                Height = 246,
                Fill = TitaniumPalette.Freeze(Color.FromArgb(TitaniumPalette.IsDarkTheme ? (byte)0x8A : (byte)0x48, 0x08, 0x0A, 0x18)),
                IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = 12, RenderingBias = RenderingBias.Performance }
            };
            Canvas.SetLeft(midShadow, 80);
            Canvas.SetTop(midShadow, 89);
            shadowCacheCanvas.Children.Add(midShadow);

            var faceShadow = new Ellipse
            {
                Width = 224,
                Height = 224,
                Fill = TitaniumPalette.Freeze(Color.FromArgb(0x50, 0x10, 0x12, 0x1A)),
                IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = 4, RenderingBias = RenderingBias.Performance }
            };
            Canvas.SetLeft(faceShadow, 88);
            Canvas.SetTop(faceShadow, 90);
            shadowCacheCanvas.Children.Add(faceShadow);

            _canvas.Children.Add(shadowCacheCanvas);

            var outerLip = new Ellipse
            {
                Width = 256,
                Height = 256,
                Stroke = TitaniumPalette.KnobOuterLip(),
                StrokeThickness = 2.0,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(outerLip, 72);
            Canvas.SetTop(outerLip, 72.5);
            _canvas.Children.Add(outerLip);

            var midCollar = new Ellipse
            {
                Width = 252,
                Height = 252,
                Fill = TitaniumPalette.KnobMidCollarFill,
                Stroke = TitaniumPalette.KnobMidCollarStroke,
                StrokeThickness = 1.5,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(midCollar, 74);
            Canvas.SetTop(midCollar, 74);
            _canvas.Children.Add(midCollar);

            var darkSeam = new Ellipse
            {
                Width = 246,
                Height = 246,
                Fill = TitaniumPalette.KnobDarkSeam,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(darkSeam, 77);
            Canvas.SetTop(darkSeam, 77.5);
            _canvas.Children.Add(darkSeam);

            // 3. Rotating knurled metal outer ring (turns in lockstep with needle)
            _knurledRotate = new RotateTransform(AngleForPercent(_percent), 122, 122);
            var knurledImg = new Image
            {
                Width = 244,
                Height = 244,
                Source = TitaniumTextures.GetKnurledRingBitmap(512),
                RenderTransform = _knurledRotate,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(knurledImg, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(knurledImg, 78);
            Canvas.SetTop(knurledImg, 78);
            _canvas.Children.Add(knurledImg);

            // 4. Anisotropic brushed metal face (diameter 224, centered at 200,200)
            var faceImg = new Image
            {
                Width = 224,
                Height = 224,
                Source = TitaniumTextures.GetAnisotropicFaceBitmap(512),
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(faceImg, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(faceImg, 88);
            Canvas.SetTop(faceImg, 88);
            _canvas.Children.Add(faceImg);

            // Subtle glossy specular arc for Y2K liquid-glass knob face
            if (TitaniumPalette.CurrentTheme == UiThemeKind.Y2K)
            {
                var domeHighlight = new Ellipse
                {
                    Width = 178,
                    Height = 96,
                    IsHitTestVisible = false,
                    Fill = TitaniumPalette.Grad("#9CFFFFFF", "#00FFFFFF", 0.5, 0.0, 0.5, 1.0)
                };
                Canvas.SetLeft(domeHighlight, 111);
                Canvas.SetTop(domeHighlight, 94);
                _canvas.Children.Add(domeHighlight);
            }

            var faceOutline = new Ellipse
            {
                Width = 224,
                Height = 224,
                Stroke = TitaniumPalette.KnobFaceOutline,
                StrokeThickness = 1.0,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(faceOutline, 88);
            Canvas.SetTop(faceOutline, 88);
            _canvas.Children.Add(faceOutline);

            // 5. Rotating accent indicator needle on knob face
            _needleRotate = new RotateTransform(AngleForPercent(_percent), 112, 112);
            var needleHost = new Grid
            {
                Width = 224,
                Height = 224,
                RenderTransform = _needleRotate,
                IsHitTestVisible = false
            };
            var needleBorder = new Border
            {
                Width = 8,
                Height = 36,
                CornerRadius = new CornerRadius(4),
                Background = TitaniumPalette.KnobNeedleBrush(),
                BorderBrush = TitaniumPalette.KnobNeedleBorder,
                BorderThickness = new Thickness(0.6),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 12, 0, 0),
                Effect = new DropShadowEffect
                {
                    Color = TitaniumPalette.KnobNeedleGlowColor,
                    Opacity = TitaniumPalette.IsDarkTheme ? 0.85 : 0.45,
                    BlurRadius = TitaniumPalette.IsDarkTheme ? 10 : 5,
                    ShadowDepth = 0.0,
                    Direction = 270
                }
            };
            needleHost.Children.Add(needleBorder);
            Canvas.SetLeft(needleHost, 88);
            Canvas.SetTop(needleHost, 88);
            _canvas.Children.Add(needleHost);

            // 6. Center upright readout (percentage primary + ratio secondary)
            var centerStack = new StackPanel
            {
                Width = 200,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _ratioNumRun = new System.Windows.Documents.Run("67")
            {
                FontFamily = TitaniumFonts.Serif,
                FontSize = 52,
                FontWeight = FontWeights.SemiBold
            };
            _ratioSignRun = new System.Windows.Documents.Run("%")
            {
                FontFamily = TitaniumFonts.Mono,
                FontSize = 36,
                FontWeight = FontWeights.SemiBold
            };
            _ratioText = new TextBlock
            {
                Foreground = TitaniumPalette.Ink,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(2, 6, 0, -4)
            };
            _ratioText.Inlines.Add(_ratioNumRun);
            _ratioText.Inlines.Add(_ratioSignRun);
            _pctText = new TextBlock
            {
                Text = "1.50×",
                FontFamily = TitaniumFonts.Mono,
                FontSize = 17.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.KnobPctText,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            };
            centerStack.Children.Add(_ratioText);
            centerStack.Children.Add(_pctText);
            Canvas.SetLeft(centerStack, 100);
            Canvas.SetTop(centerStack, 143);
            _canvas.Children.Add(centerStack);

            // 7. Interactive Hit Area on Knob Face
            var hitCircle = new Ellipse
            {
                Width = 248,
                Height = 248,
                Fill = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            hitCircle.MouseLeftButtonDown += OnKnobMouseDown;
            hitCircle.MouseMove += OnKnobMouseMove;
            hitCircle.MouseLeftButtonUp += OnKnobMouseUp;
            hitCircle.LostMouseCapture += OnKnobLostCapture;
            hitCircle.MouseWheel += OnKnobMouseWheel;
            Canvas.SetLeft(hitCircle, 76);
            Canvas.SetTop(hitCircle, 76);
            _knobHitTarget = hitCircle;
            _canvas.Children.Add(hitCircle);

            // 8. Six clickable percentage preset buttons around outer perimeter
            for (int i = 0; i < AnchorPercents.Length; i++)
            {
                int pctVal = AnchorPercents[i];
                double rad = AngleForPercent(pctVal) * Math.PI / 180.0;
                double cx = 200.0 + 183.0 * Math.Sin(rad);
                double cy = 200.0 - 179.0 * Math.Cos(rad);

                var btn = CreateScaleLabelButton(string.Format("{0}%", pctVal), pctVal);
                Canvas.SetLeft(btn, cx - 26.0);
                Canvas.SetTop(btn, cy - 17.0);
                _canvas.Children.Add(btn);
                _anchorButtons[i] = btn;
            }

            // 9. Bottom Label "渲染比例"
            var label = new TextBlock
            {
                Text = "渲染比例",
                Width = 140,
                TextAlignment = TextAlignment.Center,
                FontFamily = TitaniumFonts.Serif,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.InkSoft,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(label, 130);
            Canvas.SetTop(label, 354);
            _canvas.Children.Add(label);

            vb.Child = _canvas;
            Children.Add(vb);

            KeyDown += OnControlKeyDown;
            UpdateVisuals(false, true, false);
        }

        public int Percent { get { return _percent; } }
        public float Ratio { get { return DriverEngine.PercentToScaleRatio(_percent); } }

        public void SetPercent(int percent, bool animate, bool raiseEvent)
        {
            int clamped = ClampPercent(percent);
            bool changed = (clamped != _percent);
            double prevAngle = _needleRotate != null ? _needleRotate.Angle : AngleForPercent(_percent);
            _percent = clamped;
            if (animate)
            {
                StartInteractiveSweepTo(prevAngle, AngleForPercent(_percent), changed);
            }
            else
            {
                StopSweepTickTimer();
                UpdateVisuals(false, true, false);
            }
            if (changed && raiseEvent && PercentChanged != null)
                PercentChanged(_percent);
        }

        public void SetStateFlags(bool isLocked, bool isFeatureAvailable, bool supportsCustomRatios)
        {
            _isLocked = isLocked;
            _isFeatureAvailable = isFeatureAvailable;
            _supportsCustomRatios = supportsCustomRatios;
            Opacity = isFeatureAvailable ? 1.0 : 0.48;
            if (_knobHitTarget != null)
                _knobHitTarget.Cursor = isFeatureAvailable ? (_isLocked ? Cursors.Arrow : Cursors.Hand) : Cursors.No;
            UpdateVisuals(false, true, false);
        }

        public int ComputePercentFromPointForTest(Point canvasPoint, double? previousAngle, out double? newLastAngle)
        {
            newLastAngle = previousAngle;
            double dx = canvasPoint.X - 200.0;
            double dy = canvasPoint.Y - 200.0;
            if (Math.Sqrt(dx * dx + dy * dy) < 36.0)
                return _percent;

            double deg = Math.Atan2(dx, -dy) * 180.0 / Math.PI;
            if (previousAngle.HasValue && Math.Abs(deg - previousAngle.Value) > 180.0)
                return _percent;

            newLastAngle = deg;
            if (Math.Abs(deg) > 150.0)
                return _percent;

            return ClampToAllowed(PercentForAngle(deg));
        }

        public static double ComputeDampedAngleForTest(double rawDeg, int currentPercent, bool supportsCustom)
        {
            // Rubberized end-stop compression past -120..+120
            if (rawDeg < -120.0)
            {
                double excess = -120.0 - rawDeg;
                return -120.0 - 4.0 * Math.Tanh(excess / 14.0);
            }
            if (rawDeg > 120.0)
            {
                double excess = rawDeg - 120.0;
                return 120.0 + 4.0 * Math.Tanh(excess / 14.0);
            }

            if (supportsCustom)
                return rawDeg;

            double center = AngleForPercent(ClampPercent(currentPercent));
            double delta = rawDeg - center;
            double absDelta = Math.Abs(delta);
            if (absDelta <= 60.0)
            {
                double u = absDelta / 60.0;
                if (u > 1.0) u = 1.0;
                double curved = 0.26 * u + 0.74 * Math.Pow(u, 2.35);
                return center + Math.Sign(delta) * 28.0 * curved;
            }
            return rawDeg;
        }

        private int ClampToAllowed(int candidate)
        {
            int c = ClampPercent(candidate);
            if (_supportsCustomRatios) return c;
            return (c >= 84) ? 100 : DriverEngine.DefaultScalePercent;
        }

        private static int ClampPercent(int v)
        {
            return DriverEngine.ClampScalePercent(v);
        }

        private static double AngleForPercent(int pct)
        {
            return -120.0 + (ClampPercent(pct) - 33) * 240.0 / 67.0;
        }

        private static int PercentForAngle(double deg)
        {
            double clampedDeg = deg;
            if (clampedDeg < -120.0) clampedDeg = -120.0;
            if (clampedDeg > 120.0) clampedDeg = 120.0;
            return ClampPercent(33 + (int)Math.Round((clampedDeg + 120.0) * 67.0 / 240.0));
        }

        private static bool IsAnchorPercent(int pct)
        {
            for (int i = 0; i < AnchorPercents.Length; i++)
            {
                if (AnchorPercents[i] == pct) return true;
            }
            return false;
        }

        private Button CreateScaleLabelButton(string text, int pctVal)
        {
            var btn = new Button
            {
                Width = 52,
                Height = 34,
                Content = text,
                Tag = pctVal,
                Cursor = Cursors.Hand,
                FontFamily = TitaniumFonts.Mono,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Focusable = true
            };
            System.Windows.Automation.AutomationProperties.SetName(btn, text);

            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.ForegroundProperty, TitaniumPalette.PopOrangeHover));
            tpl.Triggers.Add(hover);

            btn.Template = tpl;
            btn.Click += (s, e) =>
            {
                Focus();
                if (!_isFeatureAvailable)
                {
                    if (UnavailableInteractionAttempted != null) UnavailableInteractionAttempted();
                    return;
                }
                if (_isLocked)
                {
                    if (LockedInteractionAttempted != null) LockedInteractionAttempted();
                    return;
                }
                int target = ClampToAllowed(pctVal);
                if (target != _percent)
                {
                    SetPercent(target, true, true);
                }
                else
                {
                    KnobAcousticEngine.PlayEndStop();
                }
            };
            return btn;
        }

        private void OnKnobMouseDown(object sender, MouseButtonEventArgs e)
        {
            Focus();
            if (!_isFeatureAvailable)
            {
                if (UnavailableInteractionAttempted != null) UnavailableInteractionAttempted();
                e.Handled = true;
                return;
            }
            if (_isLocked)
            {
                if (LockedInteractionAttempted != null) LockedInteractionAttempted();
                e.Handled = true;
                return;
            }
            StopSweepTickTimer();
            _isDragging = true;
            _lastDragAngle = null;
            _endStopPlayedForCurrentHit = false;
            _lastMinorTickIndex = (int)Math.Round(AngleForPercent(_percent) / 4.0);
            _knobHitTarget.CaptureMouse();
            _knobHitTarget.Cursor = Cursors.Hand;
            HandleDragPoint(e.GetPosition(_canvas));
            e.Handled = true;
        }

        private void OnKnobMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging || !_knobHitTarget.IsMouseCaptured) return;
            HandleDragPoint(e.GetPosition(_canvas));
        }

        private void OnKnobMouseUp(object sender, MouseButtonEventArgs e)
        {
            FinishDrag();
        }

        private void OnKnobLostCapture(object sender, MouseEventArgs e)
        {
            FinishDrag();
        }

        private void FinishDrag()
        {
            if (!_isDragging) return;
            _isDragging = false;
            _lastDragAngle = null;
            _endStopPlayedForCurrentHit = false;
            if (_knobHitTarget.IsMouseCaptured) _knobHitTarget.ReleaseMouseCapture();

            double targetAngle = AngleForPercent(_percent);
            double displaced = Math.Abs(_needleRotate.Angle - targetAngle);
            AnimateBothTransforms(targetAngle, 145, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 });
            if (displaced > 4.0)
                KnobAcousticEngine.PlayMinorTick();
        }

        private void HandleDragPoint(Point p)
        {
            double dx = p.X - 200.0;
            double dy = p.Y - 200.0;
            if (Math.Sqrt(dx * dx + dy * dy) < 36.0)
                return;

            double deg = Math.Atan2(dx, -dy) * 180.0 / Math.PI;
            if (_lastDragAngle.HasValue && Math.Abs(deg - _lastDragAngle.Value) > 180.0)
                return;
            _lastDragAngle = deg;

            // Rubberized end-stop resistance past -120..+120
            if (deg < -120.0 || deg > 120.0)
            {
                double stopAngle = ComputeDampedAngleForTest(deg, _percent, _supportsCustomRatios);
                SetBothTransformsImmediate(stopAngle);
                int stopPct = deg < -120.0 ? (_supportsCustomRatios ? DriverEngine.MinScalePercent : DriverEngine.DefaultScalePercent) : DriverEngine.MaxScalePercent;
                if (stopPct != _percent)
                {
                    _percent = stopPct;
                    _lastMinorTickIndex = (int)Math.Round(AngleForPercent(_percent) / 4.0);
                    UpdateVisuals(false, false, false);
                    KnobAcousticEngine.PlayMajorDetent();
                    if (PercentChanged != null) PercentChanged(_percent);
                }
                else if (!_endStopPlayedForCurrentHit)
                {
                    _endStopPlayedForCurrentHit = true;
                    KnobAcousticEngine.PlayEndStop();
                }
                return;
            }
            _endStopPlayedForCurrentHit = false;

            if (!_supportsCustomRatios)
            {
                double curCenter = AngleForPercent(_percent);
                if (Math.Abs(deg - curCenter) < 60.0)
                {
                    double damped = ComputeDampedAngleForTest(deg, _percent, false);
                    SetBothTransformsImmediate(damped);
                    int tickIdx = (int)Math.Round(damped / 4.0);
                    if (tickIdx != _lastMinorTickIndex)
                    {
                        _lastMinorTickIndex = tickIdx;
                        KnobAcousticEngine.PlayMinorTick();
                    }
                    return;
                }
                int snapPct = ClampToAllowed(PercentForAngle(deg));
                if (snapPct != _percent)
                {
                    _percent = snapPct;
                    double snapAngle = AngleForPercent(_percent);
                    _lastMinorTickIndex = (int)Math.Round(snapAngle / 4.0);
                    UpdateTextAndTicksOnly();
                    AnimateBothTransforms(snapAngle, 105, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 });
                    KnobAcousticEngine.PlayMajorDetent();
                    if (PercentChanged != null) PercentChanged(_percent);
                }
                return;
            }

            // Continuous 1%-step dragging across 33%..100%
            SetBothTransformsImmediate(deg);
            int targetPct = PercentForAngle(deg);
            int curTickIdx = (int)Math.Round(deg / 4.0);
            if (targetPct != _percent)
            {
                _percent = targetPct;
                UpdateTextAndTicksOnly();
                if (IsAnchorPercent(_percent))
                {
                    _lastMinorTickIndex = curTickIdx;
                    KnobAcousticEngine.PlayMajorDetent();
                }
                else if (curTickIdx != _lastMinorTickIndex)
                {
                    _lastMinorTickIndex = curTickIdx;
                    KnobAcousticEngine.PlayMinorTick();
                }
                if (PercentChanged != null) PercentChanged(_percent);
            }
            else if (curTickIdx != _lastMinorTickIndex)
            {
                _lastMinorTickIndex = curTickIdx;
                KnobAcousticEngine.PlayMinorTick();
            }
        }

        private void OnKnobMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_isFeatureAvailable) return;
            if (_isLocked)
            {
                if (LockedInteractionAttempted != null) LockedInteractionAttempted();
                e.Handled = true;
                return;
            }
            int dir = e.Delta > 0 ? 1 : -1;
            StepByDelta(dir);
            e.Handled = true;
        }

        private void OnControlKeyDown(object sender, KeyEventArgs e)
        {
            int dir = 0;
            if (e.Key == Key.Right || e.Key == Key.Up) dir = 1;
            else if (e.Key == Key.Left || e.Key == Key.Down) dir = -1;
            if (dir == 0) return;

            e.Handled = true;
            if (!_isFeatureAvailable) return;
            if (_isLocked)
            {
                if (LockedInteractionAttempted != null) LockedInteractionAttempted();
                return;
            }
            StepByDelta(dir);
        }

        private int StepToNextAnchor(int dir)
        {
            if (dir > 0)
            {
                for (int i = 0; i < AnchorPercents.Length; i++)
                {
                    if (AnchorPercents[i] > _percent) return AnchorPercents[i];
                }
                return AnchorPercents[AnchorPercents.Length - 1];
            }
            for (int i = AnchorPercents.Length - 1; i >= 0; i--)
            {
                if (AnchorPercents[i] < _percent) return AnchorPercents[i];
            }
            return AnchorPercents[0];
        }

        private void StepByDelta(int dir)
        {
            int target;
            if (!_supportsCustomRatios)
                target = (dir > 0) ? 100 : DriverEngine.DefaultScalePercent;
            else if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                target = StepToNextAnchor(dir);
            else
                target = ClampPercent(_percent + dir);

            if (target != _percent)
                SetPercent(target, true, true);
            else
                KnobAcousticEngine.PlayEndStop();
        }

        private void StartInteractiveSweepTo(double fromAngle, double targetAngle, bool playDetentOnLock)
        {
            UpdateTextAndTicksOnly();
            double dist = Math.Abs(targetAngle - fromAngle);
            if (!SystemParameters.ClientAreaAnimation || dist < 1.0)
            {
                StopSweepTickTimer();
                SetBothTransformsImmediate(targetAngle);
                if (playDetentOnLock) KnobAcousticEngine.PlayMajorDetent();
                return;
            }

            int steps = Math.Max(1, (int)Math.Round(dist / 48.0));
            int durationMs = Math.Min(290, 140 + steps * 30);

            _sweepStartAngle = fromAngle;
            _sweepTargetAngle = targetAngle;
            _lastSweepTickSlot = 0;
            _sweepActive = playDetentOnLock;

            if (playDetentOnLock)
            {
                _sweepTickTimer.Start();
            }

            AnimateBothTransforms(targetAngle, durationMs, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.24 });
        }

        private void OnSweepTickTimer(object sender, EventArgs e)
        {
            if (!_sweepActive)
            {
                StopSweepTickTimer();
                return;
            }
            double cur = _needleRotate.Angle;
            double total = Math.Abs(_sweepTargetAngle - _sweepStartAngle);
            double traveled = Math.Abs(cur - _sweepStartAngle);
            double remaining = Math.Abs(_sweepTargetAngle - cur);

            if (remaining <= 2.2)
            {
                StopSweepTickTimer();
                KnobAcousticEngine.PlayMajorDetent();
                return;
            }

            if (total > 20.0)
            {
                int slot = (int)(traveled / 16.0);
                if (slot > _lastSweepTickSlot && remaining > 12.0)
                {
                    _lastSweepTickSlot = slot;
                    KnobAcousticEngine.PlayMinorTick();
                }
            }
        }

        private void StopSweepTickTimer()
        {
            _sweepActive = false;
            if (_sweepTickTimer != null && _sweepTickTimer.IsEnabled)
                _sweepTickTimer.Stop();
        }

        private void SetBothTransformsImmediate(double angle)
        {
            _needleRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            _needleRotate.Angle = angle;
            if (_knurledRotate != null)
            {
                _knurledRotate.BeginAnimation(RotateTransform.AngleProperty, null);
                _knurledRotate.Angle = angle;
            }
        }

        private void AnimateBothTransforms(double targetAngle, int durationMs, IEasingFunction easing)
        {
            if (!SystemParameters.ClientAreaAnimation)
            {
                SetBothTransformsImmediate(targetAngle);
                return;
            }
            var anim = new DoubleAnimation
            {
                To = targetAngle,
                Duration = TimeSpan.FromMilliseconds(durationMs),
                EasingFunction = easing
            };
            _needleRotate.BeginAnimation(RotateTransform.AngleProperty, anim, HandoffBehavior.SnapshotAndReplace);
            if (_knurledRotate != null)
            {
                var ringAnim = new DoubleAnimation
                {
                    To = targetAngle,
                    Duration = TimeSpan.FromMilliseconds(durationMs),
                    EasingFunction = easing
                };
                _knurledRotate.BeginAnimation(RotateTransform.AngleProperty, ringAnim, HandoffBehavior.SnapshotAndReplace);
            }
        }

        private void UpdateTextAndTicksOnly()
        {
            float ratio = DriverEngine.PercentToScaleRatio(_percent);
            if (_percent >= 100)
            {
                _ratioNumRun.FontSize = 46;
                _ratioSignRun.FontSize = 32;
            }
            else
            {
                _ratioNumRun.FontSize = 52;
                _ratioSignRun.FontSize = 36;
            }
            _ratioNumRun.Text = _percent.ToString();
            _pctText.Text = string.Format("{0:0.00}×", ratio);
            System.Windows.Automation.AutomationProperties.SetName(this, string.Format("渲染比例 {0}%（{1:0.00} 倍）", _percent, ratio));

            for (int i = 0; i < AnchorPercents.Length; i++)
            {
                int ap = AnchorPercents[i];
                bool isLit = (_percent == ap);
                bool isAllowed = _supportsCustomRatios || ap == DriverEngine.DefaultScalePercent || ap == DriverEngine.MaxScalePercent;
                if (_majorTicks[i] != null)
                {
                    _majorTicks[i].Stroke = isLit
                        ? TitaniumPalette.PopOrange
                        : (isAllowed ? TitaniumPalette.KnobTickMajor : TitaniumPalette.KnobTickDisabled);
                }
                if (_anchorButtons[i] != null)
                {
                    _anchorButtons[i].IsEnabled = !_isFeatureAvailable || isAllowed;
                    _anchorButtons[i].Cursor = !_isFeatureAvailable ? Cursors.Help : Cursors.Hand;
                    _anchorButtons[i].Foreground = isLit
                        ? TitaniumPalette.PopOrangeDark
                        : (isAllowed ? TitaniumPalette.Ink : TitaniumPalette.KnobTickDisabled);
                    _anchorButtons[i].Opacity = isAllowed ? 1.0 : 0.45;
                }
            }
        }

        private void UpdateVisuals(bool animate, bool immediate, bool playAudio)
        {
            UpdateTextAndTicksOnly();
            double targetAngle = AngleForPercent(_percent);
            if (!animate || immediate || !SystemParameters.ClientAreaAnimation)
            {
                SetBothTransformsImmediate(targetAngle);
            }
            else
            {
                AnimateBothTransforms(targetAngle, 210, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.24 });
                if (playAudio) KnobAcousticEngine.PlayMajorDetent();
            }
        }
    }

    public static class TitaniumUiFactory
    {
        public static FrameworkElement CreateBrandLogo(double width, double height)
        {
            var vb = new Viewbox { Width = width, Height = height, Stretch = Stretch.Uniform };
            var c = new Canvas { Width = 28, Height = 28 };

            var whiteDrop = new DropShadowEffect
            {
                Color = TitaniumPalette.TextEmbossedShadowColor,
                Opacity = TitaniumPalette.IsDarkTheme ? 0.5 : 0.85,
                ShadowDepth = 1.0,
                BlurRadius = 0.4,
                Direction = 270
            };

            Brush chevBrush;
            Brush sparkBrush = TitaniumPalette.GetActiveAccentSparkBrush();
            switch (TitaniumPalette.CurrentTheme)
            {
                case UiThemeKind.Hermes:
                    chevBrush = TitaniumPalette.Grad("#F2F4FF", "#AEB9EB", 0, 0, 1, 1);
                    break;
                case UiThemeKind.Y2K:
                    chevBrush = TitaniumPalette.Grad("#1B3F72", "#0D2448", 0, 0, 1, 1);
                    break;
                case UiThemeKind.MacGlass:
                    chevBrush = TitaniumPalette.Grad("#2C2C2E", "#1D1D1F", 0, 0, 1, 1);
                    break;
                default:
                    chevBrush = TitaniumPalette.Grad("#2E302D", "#1C1D1B", 0, 0, 1, 1);
                    break;
            }

            var chevron = new Polygon
            {
                Points = new PointCollection(new[]
                {
                    new Point(14, 3.2),
                    new Point(23.6, 14.8),
                    new Point(19.3, 14.8),
                    new Point(14, 8.6),
                    new Point(8.7, 14.8),
                    new Point(4.4, 14.8)
                }),
                Fill = chevBrush,
                Effect = whiteDrop
            };

            var spark = new Polygon
            {
                Points = new PointCollection(new[]
                {
                    new Point(14, 12.8),
                    new Point(18.6, 18.2),
                    new Point(14, 23.6),
                    new Point(9.4, 18.2)
                }),
                Fill = sparkBrush,
                Effect = whiteDrop
            };

            c.Children.Add(chevron);
            c.Children.Add(spark);
            vb.Child = c;
            return vb;
        }

        public static FrameworkElement CreateFlowArrows(double width)
        {
            var vb = new Viewbox { Width = width, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
            var c = new Canvas { Width = 42, Height = 18 };
            double[] ops = new double[] { 0.28, 0.50, 0.80, 1.00 };
            double[] xs = new double[] { 3, 13, 23, 33 };
            for (int i = 0; i < 4; i++)
            {
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse(string.Format("M{0},3 L{1},9 L{0},15", xs[i], xs[i] + 6)),
                    Stroke = TitaniumPalette.LcdAmber,
                    StrokeThickness = 2.2,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    Opacity = ops[i]
                });
            }
            vb.Child = c;
            return vb;
        }

        public static FrameworkElement CreateVectorIcon(string pathData, double size, Brush stroke, double thickness)
        {
            var vb = new Viewbox { Width = size, Height = size, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
            var c = new Canvas { Width = 24, Height = 24 };
            c.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = stroke,
                StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = c;
            return vb;
        }

        public static Button CreateWindowKeyButton(string iconPath, bool isClose, string tooltip)
        {
            var btn = new Button
            {
                Width = 51,
                Height = 36,
                Cursor = Cursors.Hand,
                ToolTip = tooltip,
                Background = TitaniumPalette.KeycapBrush(),
                Foreground = TitaniumPalette.WinKeyIcon
            };
            System.Windows.Automation.AutomationProperties.SetName(btn, tooltip);

            var icon = CreateVectorIcon(iconPath, 18, TitaniumPalette.WinKeyIcon, 1.9);
            var vbIcon = icon as Viewbox;
            var iconCanvas = vbIcon != null ? vbIcon.Child as Canvas : null;
            var iconPathEl = iconCanvas != null && iconCanvas.Children.Count > 0 ? iconCanvas.Children[0] as System.Windows.Shapes.Path : null;
            if (iconPathEl != null)
            {
                iconPathEl.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = btn });
            }
            btn.Content = icon;

            bool isMac = TitaniumPalette.CurrentTheme == UiThemeKind.MacGlass;
            var tpl = new ControlTemplate(typeof(Button));
            var outer = new FrameworkElementFactory(typeof(Grid));
            var drop = new FrameworkElementFactory(typeof(Border));
            drop.Name = "drop";
            drop.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            drop.SetValue(Border.BackgroundProperty, TitaniumPalette.WinKeyDrop);
            drop.SetValue(FrameworkElement.MarginProperty, new Thickness(0, isMac ? 1 : 2, 0, 0));

            var cap = new FrameworkElementFactory(typeof(Border));
            cap.Name = "cap";
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            cap.SetValue(Border.BackgroundProperty, TitaniumPalette.KeycapBrush());
            cap.SetValue(Border.BorderBrushProperty, TitaniumPalette.KeyInnerHi);
            cap.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));
            cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, isMac ? 1 : 2));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cap.AppendChild(cp);

            outer.AppendChild(drop);
            outer.AppendChild(cap);
            tpl.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            if (isClose)
            {
                hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.Grad("#F66A42", "#D9411A", 0, 0, 0, 1), "cap"));
                hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.Hex("#A13313"), "drop"));
                hover.Setters.Add(new Setter(Border.BorderBrushProperty, TitaniumPalette.Hex("#FFC6A9"), "cap"));
                hover.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            }
            else
            {
                hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.KeycapHoverBrush(), "cap"));
            }
            tpl.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, isMac ? 1 : 2, 0, 0), "cap"));
            tpl.Triggers.Add(pressed);

            btn.Template = tpl;
            return btn;
        }

        public static Button CreateMechanicalSilverButton(object content, double minWidth, double height, double cornerRadius, double fontSize)
        {
            var btn = new Button
            {
                Content = content,
                MinWidth = minWidth,
                Height = height,
                Cursor = Cursors.Hand,
                FontSize = fontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                Background = TitaniumPalette.KeycapBrush()
            };

            bool isMac = TitaniumPalette.CurrentTheme == UiThemeKind.MacGlass;
            bool isY2K = TitaniumPalette.CurrentTheme == UiThemeKind.Y2K;

            var tpl = new ControlTemplate(typeof(Button));
            var outer = new FrameworkElementFactory(typeof(Grid));
            outer.Name = "root";

            double stackDepth = isMac ? 1.0 : 4.0;

            if (!isMac)
            {
                var baseWhite = new FrameworkElementFactory(typeof(Border));
                baseWhite.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
                baseWhite.SetValue(Border.BackgroundProperty, TitaniumPalette.KeyBaseWhite);
                baseWhite.SetValue(FrameworkElement.MarginProperty, new Thickness(-0.5, 4, -0.5, 0));

                var baseRim = new FrameworkElementFactory(typeof(Border));
                baseRim.Name = "baseRim";
                baseRim.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
                baseRim.SetValue(Border.BackgroundProperty, TitaniumPalette.KeyBaseRim);
                baseRim.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 1));

                var midRim = new FrameworkElementFactory(typeof(Border));
                midRim.Name = "midRim";
                midRim.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
                midRim.SetValue(Border.BackgroundProperty, TitaniumPalette.KeyMidRim);
                midRim.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));

                outer.AppendChild(baseWhite);
                outer.AppendChild(baseRim);
                outer.AppendChild(midRim);
            }
            else
            {
                var macShadow = new FrameworkElementFactory(typeof(Border));
                macShadow.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
                macShadow.SetValue(Border.BackgroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0x16, 0x00, 0x00, 0x00)));
                macShadow.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1.5, 0, 0));
                outer.AppendChild(macShadow);
            }

            var cap = new FrameworkElementFactory(typeof(Border));
            cap.Name = "cap";
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            cap.SetValue(Border.BackgroundProperty, TitaniumPalette.KeycapBrush());
            cap.SetValue(Border.BorderBrushProperty, TitaniumPalette.KeyBorder);
            cap.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, stackDepth));
            cap.SetValue(Border.ClipToBoundsProperty, true);

            var capGrid = new FrameworkElementFactory(typeof(Grid));
            var innerHi = new FrameworkElementFactory(typeof(Border));
            innerHi.SetValue(Border.CornerRadiusProperty, new CornerRadius(Math.Max(1.0, cornerRadius - 1.0)));
            innerHi.SetValue(Border.BorderBrushProperty, TitaniumPalette.KeyInnerHi);
            innerHi.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));
            capGrid.AppendChild(innerHi);

            if (isY2K)
            {
                var gloss = new FrameworkElementFactory(typeof(Border));
                gloss.SetValue(Border.CornerRadiusProperty, new CornerRadius(Math.Max(1.0, cornerRadius - 1.0), Math.Max(1.0, cornerRadius - 1.0), 4, 4));
                gloss.SetValue(Border.BackgroundProperty, TitaniumPalette.Grad("#CCFFFFFF", "#18FFFFFF", 0, 0, 0, 1));
                gloss.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
                gloss.SetValue(FrameworkElement.HeightProperty, Math.Max(10.0, (height - stackDepth) * 0.46));
                gloss.SetValue(FrameworkElement.MarginProperty, new Thickness(1, 1, 1, 0));
                gloss.SetValue(UIElement.IsHitTestVisibleProperty, false);
                capGrid.AppendChild(gloss);
            }

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(FrameworkElement.MarginProperty, new Thickness(14, 0, 14, 0));
            capGrid.AppendChild(cp);

            cap.AppendChild(capGrid);
            outer.AppendChild(cap);
            tpl.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.KeycapHoverBrush(), "cap"));
            tpl.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, isMac ? 1 : 3, 0, isMac ? 0 : 1), "cap"));
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.KeycapPressedBrush(), "cap"));
            tpl.Triggers.Add(pressed);

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "root"));
            tpl.Triggers.Add(disabled);

            btn.Template = tpl;
            return btn;
        }

        public static Button CreateRecessedHeaderChip(string text, string tooltip)
        {
            var btn = new Button
            {
                Content = text,
                Height = 28,
                Cursor = Cursors.Hand,
                FontFamily = TitaniumFonts.Sans,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.ChipText,
                ToolTip = tooltip,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(9, 0, 9, 0)
            };
            System.Windows.Automation.AutomationProperties.SetName(btn, tooltip);

            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(TitaniumPalette.CurrentTheme == UiThemeKind.Y2K ? 9 : 5));
            bd.SetValue(Border.BackgroundProperty, TitaniumPalette.ChipBg);
            bd.SetValue(Border.BorderBrushProperty, TitaniumPalette.ChipBorderTop);
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));

            var bot = new FrameworkElementFactory(typeof(Border));
            bot.SetValue(Border.CornerRadiusProperty, new CornerRadius(TitaniumPalette.CurrentTheme == UiThemeKind.Y2K ? 9 : 5));
            bot.SetValue(Border.BorderBrushProperty, TitaniumPalette.ChipBorderBottom);
            bot.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
            bot.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bot.AppendChild(cp);
            bd.AppendChild(bot);
            tpl.VisualTree = bd;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.ChipHoverBg, "bd"));
            hover.Setters.Add(new Setter(Control.ForegroundProperty, TitaniumPalette.Ink));
            tpl.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.ChipPressedBg, "bd"));
            tpl.Triggers.Add(pressed);

            btn.Template = tpl;
            return btn;
        }

        public static Button CreateOrangePowerButton(double minWidth, double height, out TextBlock labelBlock)
        {
            bool isMac = TitaniumPalette.CurrentTheme == UiThemeKind.MacGlass;
            bool isY2K = TitaniumPalette.CurrentTheme == UiThemeKind.Y2K;
            double rad = isY2K ? 16 : 9;

            var btn = new Button
            {
                MinWidth = minWidth,
                Height = height,
                Cursor = Cursors.Hand,
                Foreground = TitaniumPalette.PowerText,
                FontFamily = TitaniumFonts.Serif,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold
            };

            var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var icon = CreateVectorIcon("M12,2 L12,12 M5.55,5.6 A9,9 0 1 0 18.45,5.6", 18, TitaniumPalette.PowerText, 2.35);
            icon.Margin = new Thickness(0, 0, 11, 0);
            labelBlock = new TextBlock
            {
                Text = "开启FSR4",
                FontFamily = TitaniumFonts.Serif,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.PowerText,
                VerticalAlignment = VerticalAlignment.Center
            };
            content.Children.Add(icon);
            content.Children.Add(labelBlock);
            btn.Content = content;

            var tpl = new ControlTemplate(typeof(Button));
            var outer = new FrameworkElementFactory(typeof(Grid));
            outer.Name = "root";

            double stackDepth = isMac ? 2.0 : 4.0;
            if (!isMac)
            {
                var bottomWhite = new FrameworkElementFactory(typeof(Border));
                bottomWhite.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad));
                bottomWhite.SetValue(Border.BackgroundProperty, TitaniumPalette.KeyBaseWhite);
                bottomWhite.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 0));

                var rimDark = new FrameworkElementFactory(typeof(Border));
                rimDark.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad));
                rimDark.SetValue(Border.BackgroundProperty, TitaniumPalette.PowerRimDark);
                rimDark.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 1));

                var rimMid = new FrameworkElementFactory(typeof(Border));
                rimMid.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad));
                rimMid.SetValue(Border.BackgroundProperty, TitaniumPalette.PowerRimMid);
                rimMid.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 3));

                outer.AppendChild(bottomWhite);
                outer.AppendChild(rimDark);
                outer.AppendChild(rimMid);
            }
            else
            {
                var macDrop = new FrameworkElementFactory(typeof(Border));
                macDrop.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad));
                macDrop.SetValue(Border.BackgroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0x36, 0x00, 0x62, 0xCC)));
                macDrop.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 0));
                outer.AppendChild(macDrop);
            }

            var cap = new FrameworkElementFactory(typeof(Border));
            cap.Name = "cap";
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad));
            cap.SetValue(Border.BackgroundProperty, TitaniumPalette.OrangeRunBrush());
            cap.SetValue(Border.BorderBrushProperty, TitaniumPalette.PowerBorder);
            cap.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, stackDepth));
            cap.SetValue(Border.ClipToBoundsProperty, true);

            var capGrid = new FrameworkElementFactory(typeof(Grid));
            var topShine = new FrameworkElementFactory(typeof(Border));
            topShine.SetValue(Border.CornerRadiusProperty, new CornerRadius(Math.Max(1.0, rad - 1.0)));
            topShine.SetValue(Border.BorderBrushProperty, TitaniumPalette.PowerTopShine);
            topShine.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));
            capGrid.AppendChild(topShine);

            if (isY2K)
            {
                var gel = new FrameworkElementFactory(typeof(Border));
                gel.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad - 1.0, rad - 1.0, 10, 10));
                gel.SetValue(Border.BackgroundProperty, TitaniumPalette.Grad("#B8FFFFFF", "#12FFFFFF", 0, 0, 0, 1));
                gel.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
                gel.SetValue(FrameworkElement.HeightProperty, 22.0);
                gel.SetValue(FrameworkElement.MarginProperty, new Thickness(3, 1, 3, 0));
                gel.SetValue(UIElement.IsHitTestVisibleProperty, false);
                capGrid.AppendChild(gel);
            }

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(FrameworkElement.MarginProperty, new Thickness(20, 0, 20, 0));
            capGrid.AppendChild(cp);

            cap.AppendChild(capGrid);
            outer.AppendChild(cap);
            tpl.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.OrangeRunHoverBrush(), "cap"));
            tpl.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, isMac ? 2 : 4, 0, 0), "cap"));
            tpl.Triggers.Add(pressed);

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "root"));
            tpl.Triggers.Add(disabled);

            btn.Template = tpl;
            return btn;
        }

        public static Button CreateModelKeyButton(string label, out Border ledBar, out TextBlock titleTb)
        {
            bool isMac = TitaniumPalette.CurrentTheme == UiThemeKind.MacGlass;
            bool isY2K = TitaniumPalette.CurrentTheme == UiThemeKind.Y2K;
            double rad = isY2K ? 12 : 9;

            var btn = new Button
            {
                Height = 64,
                Cursor = Cursors.Hand,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            ToolTipService.SetShowOnDisabled(btn, true);
            System.Windows.Automation.AutomationProperties.SetName(btn, label);

            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            ledBar = new Border
            {
                Width = 22,
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = TitaniumPalette.LedOffBg,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 7)
            };
            titleTb = new TextBlock
            {
                Text = label,
                FontFamily = TitaniumFonts.Serif,
                FontSize = 15.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            stack.Children.Add(ledBar);
            stack.Children.Add(titleTb);
            btn.Content = stack;

            var tpl = new ControlTemplate(typeof(Button));
            var root = new FrameworkElementFactory(typeof(Grid));
            root.Name = "root";

            double stackDepth = isMac ? 1.5 : 4.0;
            if (!isMac)
            {
                var baseWhite = new FrameworkElementFactory(typeof(Border));
                baseWhite.Name = "baseWhite";
                baseWhite.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad));
                baseWhite.SetValue(Border.BackgroundProperty, TitaniumPalette.KeyBaseWhite);
                baseWhite.SetValue(FrameworkElement.MarginProperty, new Thickness(-0.5, 4, -0.5, 0));

                var baseRim = new FrameworkElementFactory(typeof(Border));
                baseRim.Name = "baseRim";
                baseRim.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad));
                baseRim.SetValue(Border.BackgroundProperty, TitaniumPalette.KeyBaseRim);
                baseRim.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 1));

                var midRim = new FrameworkElementFactory(typeof(Border));
                midRim.Name = "midRim";
                midRim.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad));
                midRim.SetValue(Border.BackgroundProperty, TitaniumPalette.KeyMidRim);
                midRim.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));

                root.AppendChild(baseWhite);
                root.AppendChild(baseRim);
                root.AppendChild(midRim);
            }
            else
            {
                var macShadow = new FrameworkElementFactory(typeof(Border));
                macShadow.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad));
                macShadow.SetValue(Border.BackgroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0x18, 0x00, 0x00, 0x00)));
                macShadow.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1.5, 0, 0));
                root.AppendChild(macShadow);
            }

            var cap = new FrameworkElementFactory(typeof(Border));
            cap.Name = "cap";
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad));
            cap.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            cap.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            cap.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, stackDepth));
            cap.SetValue(Border.ClipToBoundsProperty, true);

            var capGrid = new FrameworkElementFactory(typeof(Grid));
            if (isY2K)
            {
                var gloss = new FrameworkElementFactory(typeof(Border));
                gloss.SetValue(Border.CornerRadiusProperty, new CornerRadius(rad - 1.0, rad - 1.0, 6, 6));
                gloss.SetValue(Border.BackgroundProperty, TitaniumPalette.Grad("#88FFFFFF", "#08FFFFFF", 0, 0, 0, 1));
                gloss.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
                gloss.SetValue(FrameworkElement.HeightProperty, 26.0);
                gloss.SetValue(FrameworkElement.MarginProperty, new Thickness(1, 1, 1, 0));
                gloss.SetValue(UIElement.IsHitTestVisibleProperty, false);
                capGrid.AppendChild(gloss);
            }

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            capGrid.AppendChild(cp);

            cap.AppendChild(capGrid);
            root.AppendChild(cap);
            tpl.VisualTree = root;

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42, "root"));
            tpl.Triggers.Add(disabled);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, isMac ? 1.5 : 3, 0, isMac ? 0 : 1), "cap"));
            tpl.Triggers.Add(pressed);

            btn.Template = tpl;
            ApplyModelKeyVisual(btn, ledBar, titleTb, false);
            return btn;
        }

        public static void ApplyModelKeyVisual(Button btn, Border ledBar, TextBlock titleTb, bool isSelected, bool isAvailable = true)
        {
            if (!isAvailable)
            {
                btn.Background = TitaniumPalette.KeycapBrush();
                btn.BorderBrush = TitaniumPalette.KeyBorder;
                btn.Margin = new Thickness(0);
                btn.RenderTransform = null;
                btn.Opacity = 0.48;
                btn.Cursor = Cursors.Help;
                ledBar.Background = TitaniumPalette.LedOffBg;
                ledBar.Effect = null;
                titleTb.Foreground = TitaniumPalette.KeyDisabledText;
                return;
            }

            btn.Opacity = 1.0;
            btn.Cursor = Cursors.Hand;
            if (isSelected)
            {
                btn.Background = TitaniumPalette.KeySelectedBg();
                btn.BorderBrush = TitaniumPalette.KeySelectedBorder;
                btn.Margin = new Thickness(0);
                btn.RenderTransform = new TranslateTransform(0, TitaniumPalette.CurrentTheme == UiThemeKind.MacGlass ? 1.0 : 2.5);
                ledBar.Background = TitaniumPalette.KeySelectedLed;
                ledBar.Effect = new DropShadowEffect
                {
                    Color = TitaniumPalette.KeySelectedLedGlowColor,
                    Opacity = 0.95,
                    ShadowDepth = 0,
                    BlurRadius = 9
                };
                titleTb.Foreground = TitaniumPalette.KeySelectedText;
            }
            else
            {
                btn.Background = TitaniumPalette.KeycapBrush();
                btn.BorderBrush = TitaniumPalette.KeyBorder;
                btn.Margin = new Thickness(0);
                btn.RenderTransform = null;
                ledBar.Background = TitaniumPalette.LedOffBg;
                ledBar.Effect = null;
                titleTb.Foreground = TitaniumPalette.Ink;
            }
        }

        public static Button CreateGhostLinkButton(string text, string iconPath)
        {
            var btn = new Button
            {
                Cursor = Cursors.Hand,
                Height = 36,
                Padding = new Thickness(6, 0, 6, 0),
                Foreground = TitaniumPalette.GhostText,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0)
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!string.IsNullOrEmpty(iconPath))
            {
                var ic = CreateVectorIcon(iconPath, 16, TitaniumPalette.GhostText, 1.7);
                ic.Margin = new Thickness(0, 0, 6, 0);
                sp.Children.Add(ic);
            }
            sp.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Foreground = TitaniumPalette.GhostText,
                VerticalAlignment = VerticalAlignment.Center
            });
            btn.Content = sp;

            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.GhostHoverBg, "bd"));
            tpl.Triggers.Add(hover);

            btn.Template = tpl;
            return btn;
        }

        public static CheckBox CreateOrangeCheckBox(bool isChecked)
        {
            var cb = new CheckBox
            {
                IsChecked = isChecked,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Width = 22,
                Height = 22
            };

            var tpl = new ControlTemplate(typeof(CheckBox));
            var box = new FrameworkElementFactory(typeof(Border));
            box.Name = "box";
            box.SetValue(Border.WidthProperty, 20.0);
            box.SetValue(Border.HeightProperty, 20.0);
            box.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            box.SetValue(Border.BackgroundProperty, TitaniumPalette.CheckBoxUncheckedBg);
            box.SetValue(Border.BorderBrushProperty, TitaniumPalette.CheckBoxUncheckedBorder);
            box.SetValue(Border.BorderThicknessProperty, new Thickness(1.2));

            var check = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            check.Name = "chk";
            check.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M4,10 L8,14 L15.5,5.5"));
            check.SetValue(Shape.StrokeProperty, Brushes.White);
            check.SetValue(Shape.StrokeThicknessProperty, 2.3);
            check.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
            check.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
            check.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
            check.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            box.AppendChild(check);
            tpl.VisualTree = box;

            var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.PopOrange, "box"));
            checkedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, TitaniumPalette.SheetPrimaryRim, "box"));
            checkedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "chk"));
            tpl.Triggers.Add(checkedTrigger);

            cb.Template = tpl;
            return cb;
        }

        public static ComboBox CreateLightSilverComboBox()
        {
            var cb = new ComboBox
            {
                FontSize = 12,
                Height = 32,
                Foreground = TitaniumPalette.Ink,
                Background = TitaniumPalette.InputBg,
                BorderBrush = TitaniumPalette.InputBorder,
                DisplayMemberPath = "ComboLabel"
            };

            var tpl = new ControlTemplate(typeof(ComboBox));
            var rootGrid = new FrameworkElementFactory(typeof(Grid));

            var toggle = new FrameworkElementFactory(typeof(ToggleButton));
            toggle.Name = "ToggleButton";
            toggle.SetValue(ToggleButton.FocusableProperty, false);
            toggle.SetValue(ToggleButton.ClickModeProperty, ClickMode.Press);
            toggle.SetBinding(ToggleButton.IsCheckedProperty, new System.Windows.Data.Binding("IsDropDownOpen")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent),
                Mode = System.Windows.Data.BindingMode.TwoWay
            });

            var toggleTpl = new ControlTemplate(typeof(ToggleButton));
            var tBd = new FrameworkElementFactory(typeof(Border));
            tBd.SetValue(Border.BackgroundProperty, TitaniumPalette.InputBg);
            tBd.SetValue(Border.BorderBrushProperty, TitaniumPalette.InputBorder);
            tBd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            tBd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            var arrow = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            arrow.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M0,0 L4.5,4.5 L9,0"));
            arrow.SetValue(Shape.StrokeProperty, TitaniumPalette.Muted);
            arrow.SetValue(Shape.StrokeThicknessProperty, 1.6);
            arrow.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
            arrow.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
            arrow.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
            arrow.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            arrow.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1, 11, 0));
            tBd.AppendChild(arrow);
            toggleTpl.VisualTree = tBd;
            toggle.SetValue(Control.TemplateProperty, toggleTpl);
            rootGrid.AppendChild(toggle);

            var contentSite = new FrameworkElementFactory(typeof(ContentPresenter));
            contentSite.SetValue(UIElement.IsHitTestVisibleProperty, false);
            contentSite.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("SelectionBoxItem")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });
            contentSite.SetValue(TextBlock.ForegroundProperty, TitaniumPalette.Ink);
            contentSite.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            contentSite.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 26, 0));
            contentSite.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            rootGrid.AppendChild(contentSite);

            var popup = new FrameworkElementFactory(typeof(Popup));
            popup.Name = "Popup";
            popup.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
            popup.SetValue(Popup.AllowsTransparencyProperty, true);
            popup.SetValue(Popup.FocusableProperty, false);
            popup.SetValue(Popup.PopupAnimationProperty, PopupAnimation.Fade);
            popup.SetBinding(Popup.IsOpenProperty, new System.Windows.Data.Binding("IsDropDownOpen")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });

            var dropBorder = new FrameworkElementFactory(typeof(Border));
            dropBorder.SetValue(Border.BackgroundProperty, TitaniumPalette.InputBg);
            dropBorder.SetValue(Border.BorderBrushProperty, TitaniumPalette.InputBorder);
            dropBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            dropBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            dropBorder.SetBinding(FrameworkElement.MinWidthProperty, new System.Windows.Data.Binding("ActualWidth")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });
            var sv = new FrameworkElementFactory(typeof(ScrollViewer));
            var itemsPresenter = new FrameworkElementFactory(typeof(ItemsPresenter));
            sv.AppendChild(itemsPresenter);
            dropBorder.AppendChild(sv);
            popup.AppendChild(dropBorder);
            rootGrid.AppendChild(popup);

            tpl.VisualTree = rootGrid;
            cb.Template = tpl;

            var itemStyle = new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.ForegroundProperty, TitaniumPalette.Ink));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, Brushes.Transparent));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.PaddingProperty, new Thickness(10, 7, 10, 7)));
            var hoverT = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverT.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, TitaniumPalette.InputHoverBg));
            itemStyle.Triggers.Add(hoverT);
            cb.ItemContainerStyle = itemStyle;

            return cb;
        }
    }
}

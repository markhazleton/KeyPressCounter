namespace MWH.KeyPressCounter.Ui;

/// <summary>
/// Make Bold Spark brand colors for the desktop UI.
/// </summary>
/// <remarks>
/// The core values come from the Make Bold Solutions logo: rust <c>#982407</c>,
/// near-black <c>#040605</c> and gray <c>#787878</c>. The other values are tints and
/// shades chosen so text meets WCAG AA contrast on the surfaces where it is used.
/// When Windows high contrast is on, every color maps to a system color instead.
/// </remarks>
internal static class BrandTheme
{
    internal const string ProductName = "KeyPressCounter";
    internal const string BrandName = "Make Bold Spark";
    internal const string CompanyName = "Make Bold Solutions";
    internal const string Tagline = "Count activity. Keep it private.";
    internal const string ProjectSiteUrl = "https://keypresscounter.makeboldspark.com/";
    internal const string BrandSiteUrl = "https://makeboldspark.com/";
    internal const string RepositoryUrl = "https://github.com/MarkHazleton/KeyPressCounter";
    internal const string AuthorSiteUrl = "https://markhazleton.com";

    internal static bool HighContrast => SystemInformation.HighContrast;

    // Brand core
    internal static Color Spark => HighContrast ? SystemColors.Highlight : Color.FromArgb(0x98, 0x24, 0x07);
    internal static Color SparkBright => HighContrast ? SystemColors.Highlight : Color.FromArgb(0xE0, 0x5A, 0x2B);
    internal static Color Ink => HighContrast ? SystemColors.Window : Color.FromArgb(0x0B, 0x0D, 0x0C);

    // Chrome (header and sidebar)
    internal static Color Chrome => HighContrast ? SystemColors.Window : Color.FromArgb(0x14, 0x17, 0x16);
    internal static Color ChromeHover => HighContrast ? SystemColors.Highlight : Color.FromArgb(0x22, 0x26, 0x25);
    internal static Color ChromeSelected => HighContrast ? SystemColors.Highlight : Color.FromArgb(0x2A, 0x1A, 0x14);
    internal static Color ChromeText => HighContrast ? SystemColors.WindowText : Color.FromArgb(0xF2, 0xF0, 0xED);
    internal static Color ChromeMuted => HighContrast ? SystemColors.WindowText : Color.FromArgb(0xA8, 0xA6, 0xA3);

    // Content
    internal static Color Canvas => HighContrast ? SystemColors.Window : Color.FromArgb(0xF6, 0xF4, 0xF1);
    internal static Color Card => HighContrast ? SystemColors.Window : Color.White;
    internal static Color Border => HighContrast ? SystemColors.WindowText : Color.FromArgb(0xE3, 0xDF, 0xDA);
    internal static Color Text => HighContrast ? SystemColors.WindowText : Color.FromArgb(0x1A, 0x1A, 0x1A);
    internal static Color Muted => HighContrast ? SystemColors.WindowText : Color.FromArgb(0x63, 0x63, 0x63);

    // Data series
    internal static Color Keyboard => HighContrast ? SystemColors.Highlight : Color.FromArgb(0x98, 0x24, 0x07);
    internal static Color Mouse => HighContrast ? SystemColors.HotTrack : Color.FromArgb(0x1D, 0x6A, 0x72);
    internal static Color Good => HighContrast ? SystemColors.WindowText : Color.FromArgb(0x2E, 0x7D, 0x4F);

    // Charts are drawn on a dark plot, so their series use brighter variants.
    internal static Color Plot => HighContrast ? SystemColors.Window : Color.FromArgb(0x12, 0x15, 0x14);
    internal static Color PlotGrid => HighContrast ? SystemColors.GrayText : Color.FromArgb(0x2C, 0x30, 0x2F);
    internal static Color PlotText => HighContrast ? SystemColors.WindowText : Color.FromArgb(0xB4, 0xB1, 0xAD);
    internal static Color SeriesSpark => HighContrast ? SystemColors.Highlight : Color.FromArgb(0xF0, 0x6A, 0x3A);
    internal static Color SeriesTeal => HighContrast ? SystemColors.HotTrack : Color.FromArgb(0x3C, 0xC2, 0xB4);
    internal static Color SeriesSand => HighContrast ? SystemColors.WindowText : Color.FromArgb(0xE8, 0xC1, 0x6A);
    internal static Color SeriesStone => HighContrast ? SystemColors.GrayText : Color.FromArgb(0x9A, 0xA5, 0xB1);

    internal const string FontFamily = "Segoe UI";
    internal const string MonoFontFamily = "Consolas";
}

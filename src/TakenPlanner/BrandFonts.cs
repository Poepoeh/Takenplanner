using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace TakenPlanner;

/// <summary>
/// Huisstijl-lettertypen (Inter voor tekst, Plus Jakarta Sans voor koppen), meegeleverd in de app zelf,
/// zodat ze niet op de pc geïnstalleerd hoeven te worden. Lukt laden niet, dan valt alles terug op Segoe UI.
/// </summary>
internal static class BrandFonts
{
    public const string Text = "Inter";
    public const string TextSemiBold = "Inter SemiBold";
    public const string Heading = "Plus Jakarta Sans ExtraBold";

    private static readonly string[] Files =
    {
        "Inter-Regular.ttf", "Inter-Bold.ttf", "Inter-SemiBold.ttf", "PlusJakartaSans-ExtraBold.ttf"
    };

    private static readonly PrivateFontCollection Collection = new();
    private static readonly Dictionary<string, FontFamily> Families = new(StringComparer.OrdinalIgnoreCase);

    [DllImport("gdi32.dll")]
    private static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, ref uint pcFonts);

    static BrandFonts()
    {
        try
        {
            var asm = typeof(BrandFonts).Assembly;
            foreach (var file in Files)
            {
                using var stream = asm.GetManifestResourceStream("TakenPlanner.Fonts." + file);
                if (stream == null) continue;
                var data = new byte[stream.Length];
                stream.ReadExactly(data);
                // Het geheugen blijft bewust gereserveerd zolang de app draait: GDI+ leest het lettertype daar.
                IntPtr ptr = Marshal.AllocCoTaskMem(data.Length);
                Marshal.Copy(data, 0, ptr, data.Length);
                Collection.AddMemoryFont(ptr, data.Length);
                // Ook bij GDI aanmelden, zodat gewone WinForms-besturingselementen (TextRenderer) het lettertype tekenen.
                uint count = 0;
                AddFontMemResourceEx(ptr, (uint)data.Length, IntPtr.Zero, ref count);
            }
            foreach (var family in Collection.Families) Families[family.Name] = family;
        }
        catch
        {
            // Terugvallen op Segoe UI.
        }
    }

    /// <summary>Maakt een lettertype uit de huisstijl, of het meegegeven systeemlettertype als dat niet lukt.</summary>
    public static Font Create(string family, float size, FontStyle style = FontStyle.Regular, string fallback = "Segoe UI")
    {
        if (Families.TryGetValue(family, out var f) && f.IsStyleAvailable(style))
            return new Font(f, size, style);
        return new Font(fallback, size, style);
    }

    /// <summary>Normale tekst (Inter).</summary>
    public static Font Regular(float size, FontStyle style = FontStyle.Regular) => Create(Text, size, style, "Segoe UI");

    /// <summary>Halfvette tekst (Inter SemiBold), voor kolomkoppen en knoppen.</summary>
    public static Font SemiBold(float size) => Create(TextSemiBold, size, FontStyle.Regular, "Segoe UI Semibold");

    /// <summary>Kop (Plus Jakarta Sans ExtraBold).</summary>
    public static Font Head(float size) => Create(Heading, size, FontStyle.Regular, "Segoe UI Semibold");
}

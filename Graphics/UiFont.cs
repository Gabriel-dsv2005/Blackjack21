using System.Numerics;
using Raylib_cs;

namespace Blackjack21.Graphics;

public enum FontWeight
{
    Regular,
    Bold,
    Display
}

public sealed class UiFont : IDisposable
{
    private readonly Dictionary<FontWeight, string?> _fontPaths = new();
    private readonly Dictionary<(FontWeight weight, int size), Font> _cache = new();
    private readonly int[] _codepoints;
    private readonly Font _fallback;

    public UiFont(int _unusedBaseSize = 32)
    {
        _codepoints = BuildMultilingualCodepoints();
        _fallback = Raylib.GetFontDefault();

        string? fontsDir = ResolveFontsDir();
        string gsStatic = fontsDir is not null ? Path.Combine(fontsDir, "Google_Sans", "static") : "";

        _fontPaths[FontWeight.Regular] = FirstExisting([
            fontsDir is not null ? Path.Combine(fontsDir, "ui.ttf") : "",
            Path.Combine(gsStatic, "GoogleSans-Regular.ttf"),
            Path.Combine(gsStatic, "GoogleSans-Medium.ttf"),
            @"C:\Windows\Fonts\segoeui.ttf",
            @"C:\Windows\Fonts\calibri.ttf",
            @"C:\Windows\Fonts\arial.ttf"
        ]);
        _fontPaths[FontWeight.Bold] = FirstExisting([
            fontsDir is not null ? Path.Combine(fontsDir, "ui_bold.ttf") : "",
            Path.Combine(gsStatic, "GoogleSans-SemiBold.ttf"),
            Path.Combine(gsStatic, "GoogleSans-Bold.ttf"),
            @"C:\Windows\Fonts\segoeuib.ttf",
            @"C:\Windows\Fonts\arialbd.ttf"
        ]);
        _fontPaths[FontWeight.Display] = FirstExisting([
            fontsDir is not null ? Path.Combine(fontsDir, "display.ttf") : "",
            Path.Combine(gsStatic, "GoogleSans-Bold.ttf"),
            fontsDir is not null ? Path.Combine(fontsDir, "GoogleSans-BoldItalic.ttf") : "",
            @"C:\Windows\Fonts\segoeuib.ttf",
            @"C:\Windows\Fonts\bahnschrift.ttf"
        ]);

        Console.WriteLine($"[UiFont] Regular: {Path.GetFileName(_fontPaths[FontWeight.Regular] ?? "default")}");
        Console.WriteLine($"[UiFont] Bold:    {Path.GetFileName(_fontPaths[FontWeight.Bold] ?? "default")}");
        Console.WriteLine($"[UiFont] Display: {Path.GetFileName(_fontPaths[FontWeight.Display] ?? "default")}");

        foreach (int s in new[] { 15, 17, 19, 21, 24 })
        {
            _ = GetFont(FontWeight.Regular, s);
            _ = GetFont(FontWeight.Bold, s);
        }
        _ = GetFont(FontWeight.Display, 34);
        _ = GetFont(FontWeight.Display, 42);
        _ = GetFont(FontWeight.Display, 48);
    }

    public Font GetFont(FontWeight weight, float size)
    {
        int keySize = SnapSize(size);
        var key = (weight, keySize);
        if (_cache.TryGetValue(key, out var cached))
            return cached;

        if (_fontPaths.TryGetValue(weight, out string? path) && !string.IsNullOrEmpty(path))
        {
            var loaded = Raylib.LoadFontEx(path, keySize, _codepoints, _codepoints.Length);
            if (loaded.Texture.Id != 0)
            {
                Raylib.SetTextureFilter(loaded.Texture, TextureFilter.Bilinear);
                _cache[key] = loaded;
                return loaded;
            }
        }

        return _fallback;
    }

    public static float DefaultSpacing(float size) => Math.Clamp(size * 0.025f, 0.25f, 1.1f);

    public void Draw(string text, float x, float y, float size, Color color, FontWeight weight = FontWeight.Regular, bool shadow = true)
    {
        if (string.IsNullOrEmpty(text)) return;
        int drawSize = SnapSize(size);
        var font = GetFont(weight, drawSize);
        float px = MathF.Round(x);
        float py = MathF.Round(y);
        float spacing = DefaultSpacing(drawSize);

        if (shadow)
        {
            byte sa = (byte)Math.Min(210, (int)(color.A * 0.78f));
            Raylib.DrawTextEx(font, text, new Vector2(px + 1f, py + 1.5f), drawSize, spacing, new Color((byte)0, (byte)0, (byte)0, sa));
        }

        Raylib.DrawTextEx(font, text, new Vector2(px, py), drawSize, spacing, color);
    }

    public Vector2 Measure(string text, float size, FontWeight weight = FontWeight.Regular)
    {
        if (string.IsNullOrEmpty(text)) return Vector2.Zero;
        int drawSize = SnapSize(size);
        return Raylib.MeasureTextEx(GetFont(weight, drawSize), text, drawSize, DefaultSpacing(drawSize));
    }

    public void DrawCentered(string text, Rectangle rect, float size, Color color, FontWeight weight = FontWeight.Bold, bool shadow = true)
    {
        var m = Measure(text, size, weight);
        float x = rect.X + (rect.Width - m.X) * 0.5f;
        float y = rect.Y + (rect.Height - m.Y) * 0.5f - 0.5f;
        Draw(text, x, y, size, color, weight, shadow);
    }

    public void DrawWrapped(string text, float x, float y, float maxWidth, float size, float lineHeight, Color color, FontWeight weight = FontWeight.Regular)
    {
        if (string.IsNullOrEmpty(text)) return;

        float cy = y;
        foreach (var paragraph in text.Split('\n'))
        {
            string line = "";
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string test = string.IsNullOrEmpty(line) ? word : $"{line} {word}";
                if (Measure(test, size, weight).X > maxWidth && !string.IsNullOrEmpty(line))
                {
                    Draw(line, x, cy, size, color, weight, shadow: true);
                    cy += lineHeight;
                    line = word;
                }
                else
                {
                    line = test;
                }
            }
            if (!string.IsNullOrEmpty(line))
            {
                Draw(line, x, cy, size, color, weight, shadow: true);
                cy += lineHeight;
            }
        }
    }

    private static int SnapSize(float size)
    {
        int s = Math.Clamp((int)MathF.Round(size), 14, 54);
        if (s <= 15) return 15;
        if (s <= 17) return 17;
        if (s <= 19) return 19;
        if (s <= 21) return 21;
        if (s <= 24) return 24;
        if (s <= 28) return 28;
        if (s <= 34) return 34;
        if (s <= 42) return 42;
        return 48;
    }

    private static string? FirstExisting(string[] candidates)
    {
        foreach (var c in candidates)
            if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
        return null;
    }

    private static string? ResolveFontsDir()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (int i = 0; i < 5 && dir is not null; i++)
        {
            string c = Path.Combine(dir.FullName, "assets_fonts");
            if (Directory.Exists(c)) return c;
            dir = dir.Parent;
        }
        return null;
    }

    private static int[] BuildMultilingualCodepoints()
    {
        var set = new HashSet<int>();
        for (int c = 32; c <= 126; c++) set.Add(c);      // ASCII (EN)
        for (int c = 160; c <= 255; c++) set.Add(c);     // Latin-1 (PT + DE umlauts/ß)
        for (int c = 0x0400; c <= 0x045F; c++) set.Add(c); // Cirilico (RU: А-Я, а-я, Ё, ё)
        int[] extras = [0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x201E, 0x2022, 0x2026, 0x20AC, 0x2116];
        foreach (int e in extras) set.Add(e);
        return [.. set.Order()];
    }

    public void Dispose()
    {
        foreach (var f in _cache.Values)
            Raylib.UnloadFont(f);
        _cache.Clear();
    }
}
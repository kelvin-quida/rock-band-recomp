using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace RockBandLauncher;

internal static class Theme
{
    // Core Rock Band 1 stage dark palette
    public static readonly Color BgWindow = Color.FromArgb(11, 13, 20);
    public static readonly Color BgSidebar = Color.FromArgb(15, 18, 28);
    public static readonly Color BgCard = Color.FromArgb(21, 25, 38);
    public static readonly Color BgCardAlt = Color.FromArgb(25, 30, 45);
    public static readonly Color BgInput = Color.FromArgb(30, 35, 52);
    public static readonly Color BgInputHover = Color.FromArgb(40, 47, 70);
    public static readonly Color BgRowHover = Color.FromArgb(28, 33, 50);

    public static readonly Color BorderSubtle = Color.FromArgb(36, 42, 62);
    public static readonly Color BorderControl = Color.FromArgb(52, 60, 88);

    public static readonly Color TextPrimary = Color.FromArgb(243, 245, 249);
    public static readonly Color TextSecondary = Color.FromArgb(156, 165, 185);
    public static readonly Color TextMuted = Color.FromArgb(107, 116, 138);

    // Rock Band 1 accents
    public static readonly Color RbCrimson = Color.FromArgb(34, 46, 132);
    public static readonly Color RbCrimsonHover = Color.FromArgb(48, 64, 168);
    public static readonly Color RbGold = Color.FromArgb(245, 158, 11);
    public static readonly Color RbCyan = Color.FromArgb(56, 189, 248);

    // Status & Frets
    public static readonly Color StatusGreen = Color.FromArgb(34, 197, 94);
    public static readonly Color StatusGreenHover = Color.FromArgb(45, 212, 108);
    public static readonly Color StatusAmber = Color.FromArgb(251, 191, 36);
    public static readonly Color StatusRed = Color.FromArgb(248, 113, 113);

    public static readonly Color FretGreen = Color.FromArgb(34, 197, 94);
    public static readonly Color FretRed = Color.FromArgb(239, 68, 68);
    public static readonly Color FretYellow = Color.FromArgb(234, 179, 8);
    public static readonly Color FretBlue = Color.FromArgb(59, 130, 246);
    public static readonly Color FretOrange = Color.FromArgb(249, 115, 22);

    // Fonts
    public static Font CreateFont(float size, FontStyle style = FontStyle.Regular, string family = "Segoe UI")
        => new(family, size, style, GraphicsUnit.Point);

    public static readonly Font FontDisplay = CreateFont(22f, FontStyle.Bold);
    public static readonly Font FontSectionTitle = CreateFont(15f, FontStyle.Bold);
    public static readonly Font FontCardTitle = CreateFont(11f, FontStyle.Bold);
    public static readonly Font FontBody = CreateFont(9.5f, FontStyle.Regular);
    public static readonly Font FontBodyBold = CreateFont(9.5f, FontStyle.Bold);
    public static readonly Font FontSmall = CreateFont(8.5f, FontStyle.Regular);
    public static readonly Font FontSmallBold = CreateFont(8.5f, FontStyle.Bold);

    public static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0)
        {
            path.AddRectangle(rect);
            return path;
        }

        int d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        if (d <= 0)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void EnableDarkTitleBar(IntPtr handle)
    {
        try
        {
            int useDark = 1;
            const int DWMWA_USE_IMMUTABLE_DARK_MODE = 20;
            const int DWMWA_CAPTION_COLOR = 35;
            DwmSetWindowAttribute(handle, DWMWA_USE_IMMUTABLE_DARK_MODE, ref useDark, sizeof(int));

            int captionColor = ColorTranslator.ToWin32(BgSidebar);
            DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));
        }
        catch
        {
            // Ignore on older Windows versions
        }
    }

    public static void EnableDarkScrollbars(Control control)
    {
        static void Apply(IntPtr handle)
        {
            try
            {
                SetWindowTheme(handle, "DarkMode_Explorer", null);
            }
            catch
            {
                // Ignore on older Windows versions
            }
        }

        if (control.IsHandleCreated)
            Apply(control.Handle);
        control.HandleCreated += (_, _) => Apply(control.Handle);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? pszSubAppName, string? pszSubIdList);
}

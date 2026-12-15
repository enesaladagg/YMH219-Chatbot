using System.Drawing.Drawing2D;

namespace Chatbot.UI;

/// <summary>
/// Uygulamanın renk paleti, yazı tipleri ve ortak çizim yardımcıları.
/// Kontroller renkleri doğrudan yazmak yerine buradan okur; böylece ileride
/// koyu tema eklemek yalnızca <see cref="Koyu"/> bayrağını değiştirmek olur.
/// </summary>
internal static class Tema
{
    /// <summary>Şimdilik açık tema kullanılıyor; koyu renkler hazır bekliyor.</summary>
    public static bool Koyu { get; set; }

    // Genel yüzeyler
    public static Color Yuzey => Sec(0x1A1D26, 0xFFFFFF);
    public static Color SohbetZemin => Sec(0x12141B, 0xF5F6FA);
    public static Color GirdiZemin => Sec(0x20242F, 0xF8F9FC);
    public static Color Cizgi => Sec(0x2C3140, 0xE2E5EC);
    public static Color Yazi => Sec(0xE6E8F0, 0x1E2230);
    public static Color Soluk => Sec(0x8B93A7, 0x6B7285);

    // Vurgu rengi (kullanıcı balonu, birincil buton)
    public static Color Vurgu => Sec(0x5C7CFA, 0x4C6EF5);
    public static Color VurguKoyu => Sec(0x4C6EF5, 0x3B5BDB);
    public static Color VurguSoluk => Sec(0x34407A, 0xB4C0F9);
    public static Color VurguYazi => Sec(0xFFFFFF, 0xFFFFFF);

    // Asistan balonu
    public static Color AsistanBalon => Sec(0x232837, 0xFFFFFF);
    public static Color AsistanKenar => Sec(0x2E3445, 0xE2E5EC);

    // Hata balonu
    public static Color HataBalon => Sec(0x3A1E24, 0xFDEDEF);
    public static Color HataKenar => Sec(0x6B2A35, 0xF3C1C7);
    public static Color HataYazi => Sec(0xFFB3BC, 0x8F1D2A);

    // Durum renkleri
    public static Color Basari => Sec(0x51CF66, 0x2F9E44);
    public static Color Tehlike => Sec(0xFF6B6B, 0xE03131);
    public static Color Uyari => Sec(0xFFC078, 0xF08C00);

    public static readonly Font Govde = new("Segoe UI", 10.5F);
    public static readonly Font Kucuk = new("Segoe UI", 9F);
    public static readonly Font Kalin = new("Segoe UI Semibold", 10F);
    public static readonly Font Baslik = new("Segoe UI Semibold", 14F);
    public static readonly Font BosDurumBaslik = new("Segoe UI Semibold", 13F);

    private static Color Sec(int koyu, int acik) => Color.FromArgb(unchecked((int)0xFF000000) | (Koyu ? koyu : acik));

    /// <summary>96 DPI'ya göre verilen ölçüyü kontrolün bulunduğu ekranın ölçeğine çevirir.</summary>
    public static int Px(Control kontrol, float deger) => (int)Math.Round(deger * kontrol.DeviceDpi / 96f);

    /// <summary>Köşeleri yuvarlatılmış dikdörtgen yolu (balonlar ve çerçeveler için).</summary>
    public static GraphicsPath Yuvarlak(RectangleF alan, float yaricap)
    {
        var cap = Math.Max(1, Math.Min(yaricap * 2, Math.Min(alan.Width, alan.Height)));
        var yol = new GraphicsPath();
        yol.AddArc(alan.X, alan.Y, cap, cap, 180, 90);
        yol.AddArc(alan.Right - cap, alan.Y, cap, cap, 270, 90);
        yol.AddArc(alan.Right - cap, alan.Bottom - cap, cap, cap, 0, 90);
        yol.AddArc(alan.X, alan.Bottom - cap, cap, cap, 90, 90);
        yol.CloseFigure();
        return yol;
    }

    /// <summary>Standart Button'a düz, modern bir görünüm verir.</summary>
    public static void ButonBicimle(Button buton, bool birincil)
    {
        buton.FlatStyle = FlatStyle.Flat;
        buton.Font = Kalin;
        buton.Cursor = Cursors.Hand;
        buton.UseVisualStyleBackColor = false;
        buton.FlatAppearance.BorderSize = birincil ? 0 : 1;
        buton.FlatAppearance.BorderColor = Cizgi;
        buton.FlatAppearance.MouseOverBackColor = birincil ? VurguKoyu : GirdiZemin;
        buton.FlatAppearance.MouseDownBackColor = birincil ? VurguKoyu : Cizgi;
        buton.ForeColor = birincil ? VurguYazi : Yazi;
        buton.BackColor = birincil ? Vurgu : Yuzey;

        // Düz butonlar pasifken rengini kendiliğinden soldurmaz; bunu biz yapıyoruz.
        if (birincil)
            buton.EnabledChanged += (_, _) => buton.BackColor = buton.Enabled ? Vurgu : VurguSoluk;
    }
}

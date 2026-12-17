using System.Drawing.Drawing2D;

namespace Chatbot.UI;

/// <summary>Standart kontrollerin temada hangi renkleri alacağını söyler (kontrolün Tag'ine yazılır).</summary>
internal enum TemaRolu
{
    /// <summary>Üst çubuk, alt çubuk gibi beyaz/koyu yüzeyler.</summary>
    Yuzey,
    SohbetZemin,
    YanPanel,
    /// <summary>TextBox, ComboBox gibi yazı girilen kutular.</summary>
    Girdi,
    /// <summary>1 piksellik ayırıcı çizgiler.</summary>
    Cizgi,
    /// <summary>Yalnızca yazı rengi soluk (gri) olan etiketler.</summary>
    SolukYazi,
    BirincilButon,
    IkincilButon,
    /// <summary>Simge yazı tipiyle çizilen kenarlıksız küçük butonlar.</summary>
    SimgeButon
}

/// <summary>Renklerini kendisi yöneten (elle çizilen) kontroller tema değişince bu metotla güncellenir.</summary>
internal interface ITemaUyumlu
{
    void TemaUygula();
}

/// <summary>
/// Uygulamanın renk paleti, yazı tipleri ve ortak çizim yardımcıları.
/// Renkler sabit değil, <see cref="Koyu"/> bayrağına göre hesaplanan özelliklerdir; tema
/// değişince <see cref="AgacaUygula"/> tüm kontrolleri yeni renklerle boyar.
/// </summary>
internal static class Tema
{
    public static bool Koyu { get; set; }

    // Genel yüzeyler
    public static Color Yuzey => Sec(0x1A1D26, 0xFFFFFF);
    public static Color SohbetZemin => Sec(0x12141B, 0xF5F6FA);
    public static Color YanPanel => Sec(0x161921, 0xEEF0F5);
    public static Color GirdiZemin => Sec(0x20242F, 0xF8F9FC);
    public static Color Cizgi => Sec(0x2C3140, 0xE2E5EC);
    public static Color Yazi => Sec(0xE6E8F0, 0x1E2230);
    public static Color Soluk => Sec(0x8B93A7, 0x6B7285);

    // Liste öğeleri (yan paneldeki sohbetler)
    public static Color SeciliOge => Sec(0x2A3150, 0xDDE3FB);
    public static Color UzerindeOge => Sec(0x1F2330, 0xE4E7EF);

    // Vurgu rengi (kullanıcı balonu, birincil buton)
    public static Color Vurgu => Sec(0x5C7CFA, 0x4C6EF5);
    public static Color VurguKoyu => Sec(0x4C6EF5, 0x3B5BDB);
    public static Color VurguSoluk => Sec(0x34407A, 0xB4C0F9);
    public static Color VurguSolukYazi => Sec(0x8C9BD9, 0xFFFFFF);
    public static Color VurguYazi => Sec(0xFFFFFF, 0xFFFFFF);

    // Asistan balonu
    public static Color AsistanBalon => Sec(0x232837, 0xFFFFFF);
    public static Color AsistanKenar => Sec(0x2E3445, 0xE2E5EC);

    // Asistan yanıtındaki kod kutusu (balondan biraz farklı tonda)
    public static Color KodZemin => Sec(0x191C25, 0xF5F7FA);
    public static Color KodBaslikZemin => Sec(0x1F2330, 0xEBEEF4);
    public static Color KodKenar => Sec(0x343A4D, 0xDDE1E9);

    // Sistem bilgisi balonu (komut çıktıları)
    public static Color BilgiBalon => Sec(0x1C202B, 0xE9ECF3);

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
    public static readonly Font CokKucuk = new("Segoe UI", 8.25F);
    public static readonly Font KucukEgik = new("Segoe UI", 8.25F, FontStyle.Italic);
    public static readonly Font Kalin = new("Segoe UI Semibold", 10F);
    public static readonly Font Baslik = new("Segoe UI Semibold", 14F);
    public static readonly Font BosDurumBaslik = new("Segoe UI Semibold", 13F);

    /// <summary>Kod blokları için eş aralıklı yazı tipi: Cascadia Mono yoksa Consolas.</summary>
    public static readonly Font Kod = EsAralikliFont(9.75F);

    private static Font EsAralikliFont(float boyut)
    {
        // Yüklü olmayan bir yazı tipi istenirse .NET sessizce başkasına düşer; bu yüzden adı denetlenir.
        var cascadia = new Font("Cascadia Mono", boyut);
        if (cascadia.Name == "Cascadia Mono") return cascadia;
        cascadia.Dispose();
        return new Font("Consolas", boyut);
    }

    /// <summary>Windows 10/11 ile gelen simge yazı tipi (ayarlar dişlisi, yenile oku...).</summary>
    public static readonly Font Simge = new("Segoe MDL2 Assets", 11F);

    private static Color Sec(int koyu, int acik) => Color.FromArgb(unchecked((int)0xFF000000) | (Koyu ? koyu : acik));

    /// <summary>96 DPI'ya göre verilen ölçüyü kontrolün bulunduğu ekranın ölçeğine çevirir.</summary>
    public static int Px(Control kontrol, float deger) => (int)Math.Round(deger * kontrol.DeviceDpi / 96f);

    // ---------------------------------------------------------------- Tema uygulama

    /// <summary>Kontrole bir tema rolü verir ve hemen o rolün renklerini uygular.</summary>
    public static T Rol<T>(T kontrol, TemaRolu rol) where T : Control
    {
        kontrol.Tag = rol;
        RolUygula(kontrol, rol);
        return kontrol;
    }

    /// <summary>
    /// Kontrolü ve tüm alt kontrollerini güncel temaya göre yeniden boyar: rolü olanlar rolüne göre,
    /// <see cref="ITemaUyumlu"/> olanlar kendi metotlarıyla. Rolü olmayan etiketler arka plan ve
    /// yazı rengini üst kontrolden (ambient) alır.
    /// </summary>
    public static void AgacaUygula(Control kok)
    {
        if (kok is Form form) form.ForeColor = Yazi;
        if (kok.Tag is TemaRolu rol) RolUygula(kok, rol);
        if (kok is ITemaUyumlu uyumlu) uyumlu.TemaUygula();
        if (kok is TextBox and not Controls.SecilebilirMetin or ListBox or ScrollableControl { AutoScroll: true }) KaydirmaCubuguTemasi(kok);

        foreach (Control alt in kok.Controls) AgacaUygula(alt);
        kok.Invalidate();
    }

    // Tutamacı (handle) henüz oluşmamış kontroller için olaya bir kez abone olunur.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> KaydirmaIzlenenler = new();

    /// <summary>
    /// Kaydırma çubukları Windows tarafından çizilir; koyu temada Windows 10/11'in koyu
    /// "DarkMode_Explorer" görünümü istenir, açık temada normal görünüme dönülür.
    /// </summary>
    public static void KaydirmaCubuguTemasi(Control kontrol)
    {
        if (KaydirmaIzlenenler.TryAdd(kontrol, new object()))
            kontrol.HandleCreated += (_, _) => KaydirmaCubuguTemasi(kontrol);
        if (!kontrol.IsHandleCreated) return;
        try
        {
            // Kenarlıklı metin kutularında "DarkMode_CFD" kenarlığı da koyulaştırır; kenarlıksız kod kutusunda
            // (SecilebilirMetin) yalnızca kaydırma çubuğu önemlidir, onu da "DarkMode_Explorer" koyulaştırır.
            var tema = !Koyu ? "Explorer" : kontrol is TextBox and not Controls.SecilebilirMetin ? "DarkMode_CFD" : "DarkMode_Explorer";
            SetWindowTheme(kontrol.Handle, tema, null);
        }
        catch (DllNotFoundException)
        {
        }
    }

    [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

    private static void RolUygula(Control kontrol, TemaRolu rol)
    {
        switch (rol)
        {
            case TemaRolu.Yuzey: kontrol.BackColor = Yuzey; break;
            case TemaRolu.SohbetZemin: kontrol.BackColor = SohbetZemin; break;
            case TemaRolu.YanPanel: kontrol.BackColor = YanPanel; break;
            case TemaRolu.Cizgi: kontrol.BackColor = Cizgi; break;
            case TemaRolu.SolukYazi: kontrol.ForeColor = Soluk; break;
            case TemaRolu.Girdi:
                kontrol.BackColor = GirdiZemin;
                kontrol.ForeColor = Yazi;
                break;
            case TemaRolu.BirincilButon when kontrol is Button b: ButonRenkleri(b, birincil: true); break;
            case TemaRolu.IkincilButon when kontrol is Button b: ButonRenkleri(b, birincil: false); break;
            case TemaRolu.SimgeButon when kontrol is Button b:
                ButonRenkleri(b, birincil: false);
                b.FlatAppearance.BorderSize = 0;
                b.BackColor = b.Parent?.BackColor ?? Yuzey;
                break;
        }
    }

    // ---------------------------------------------------------------- Çizim yardımcıları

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
        Rol(buton, birincil ? TemaRolu.BirincilButon : TemaRolu.IkincilButon);

        // Düz butonlar pasifken rengini kendiliğinden soldurmaz; bunu biz yapıyoruz.
        if (birincil)
            buton.EnabledChanged += (_, _) => buton.BackColor = buton.Enabled ? Vurgu : VurguSoluk;
        // Windows pasif buton yazısını kendi seçtiği koyu griyle çizer; koyu temada okunmaz.
        // Bu yüzden pasif butonun yazısı tema rengiyle yeniden çizilir.
        buton.Paint += (_, e) => PasifYaziCiz(buton, birincil, e.Graphics);
    }

    private static void PasifYaziCiz(Button buton, bool birincil, Graphics g)
    {
        if (buton.Enabled) return;
        var kenar = buton.FlatAppearance.BorderSize;
        var ic = Rectangle.Inflate(buton.ClientRectangle, -kenar, -kenar);
        using (var zemin = new SolidBrush(buton.BackColor)) g.FillRectangle(zemin, ic);

        var bicim = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis
                    | (buton.TextAlign is ContentAlignment.MiddleLeft or ContentAlignment.TopLeft or ContentAlignment.BottomLeft
                        ? TextFormatFlags.Left
                        : TextFormatFlags.HorizontalCenter);
        var alan = new Rectangle(ic.X + buton.Padding.Left, ic.Y, ic.Width - buton.Padding.Horizontal, ic.Height);
        TextRenderer.DrawText(g, buton.Text, buton.Font, alan, birincil ? VurguSolukYazi : Soluk, bicim);
    }

    /// <summary>Segoe MDL2 simgesi gösteren, kenarlıksız kare buton (ör. ayarlar dişlisi, yenile oku).</summary>
    public static Button SimgeButonu(string simge, Control olcek, int boyut = 34)
    {
        var buton = new Button
        {
            Text = simge,
            Font = Simge,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            Size = new Size(Px(olcek, boyut), Px(olcek, boyut)),
            Margin = Padding.Empty,
            TextAlign = ContentAlignment.MiddleCenter
        };
        // Üst kontrol değişince (ör. panele eklenince) zemin rengi ona uysun.
        buton.ParentChanged += (_, _) => RolUygula(buton, TemaRolu.SimgeButon);
        return Rol(buton, TemaRolu.SimgeButon);
    }

    private static void ButonRenkleri(Button buton, bool birincil)
    {
        buton.FlatAppearance.BorderSize = birincil ? 0 : 1;
        buton.FlatAppearance.BorderColor = Cizgi;
        buton.FlatAppearance.MouseOverBackColor = birincil ? VurguKoyu : (Koyu ? Cizgi : GirdiZemin);
        buton.FlatAppearance.MouseDownBackColor = birincil ? VurguKoyu : Cizgi;
        buton.ForeColor = birincil ? VurguYazi : Yazi;
        buton.BackColor = birincil ? (buton.Enabled ? Vurgu : VurguSoluk) : Yuzey;
    }

    /// <summary>
    /// Windows 10/11'de pencerenin başlık çubuğunu da temaya uydurur (koyu temada koyu başlık).
    /// Eski Windows sürümlerinde çağrı sessizce etkisiz kalır.
    /// </summary>
    public static void BaslikCubugunuAyarla(Form form)
    {
        if (!form.IsHandleCreated) return;
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        var deger = Koyu ? 1 : 0;
        try
        {
            DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref deger, sizeof(int));
        }
        catch (DllNotFoundException)
        {
        }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}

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
    SolukYazi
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
    /// <summary>Seçili kartın / menü öğesinin hafif vurgulu zemini.</summary>
    public static Color VurguZemin => Sec(0x232B4A, 0xEDF1FF);

    // Açma/kapama anahtarı (bkz. Controls.GecisAnahtari): kapalıyken izin rengi; açıkken Vurgu kullanılır.
    public static Color AnahtarKapali => Sec(0x434A5E, 0xC3C9D6);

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

    // Butonların üzerine gelme / basılı / pasif durumları (bkz. Controls.AnimasyonluButon)
    public static Color IkincilUzerinde => Sec(0x242938, 0xF2F4F8);
    public static Color IkincilBasili => Sec(0x2C3242, 0xE6E9F0);
    public static Color IkincilKenarUzerinde => Sec(0x3C4458, 0xC9CFDB);
    public static Color SimgeUzerinde => Sec(0x272C3A, 0xEBEEF4);
    public static Color SimgeBasili => Sec(0x313748, 0xDFE3EB);
    public static Color PasifZemin => Sec(0x262A36, 0xE9ECF2);
    public static Color PasifYazi => Sec(0x6B7286, 0x8E95A6);
    /// <summary>Gönder butonu "Durdur"a dönünce aldığı renk.</summary>
    public static Color Durdur => Sec(0xE5484D, 0xE03131);

    // Bildirim (toast) kutusu: iki temada da zeminden ayrışan, yüksek karşıtlıklı.
    public static Color BildirimZemin => Sec(0xE6E8F0, 0x1E2230);
    public static Color BildirimYazi => Sec(0x1A1D26, 0xF5F6FA);

    // Durum renkleri
    public static Color Basari => Sec(0x51CF66, 0x2F9E44);
    public static Color Tehlike => Sec(0xFF6B6B, 0xE03131);
    public static Color Uyari => Sec(0xFFC078, 0xF08C00);

    // ---------------------------------------------------------------- Ölçü ölçeği
    // Boşluklar ve köşe yarıçapları rastgele sayılar yerine bu küçük ölçekten seçilir (96 DPI'da piksel;
    // Px ile ekran ölçeğine çevrilir). Böylece uygulamanın her yerinde aynı ritim olur.

    /// <summary>Boşluk ölçeği: 4 / 8 / 12 / 16 / 24.</summary>
    public static class Bosluk
    {
        public const int XS = 4;
        public const int S = 8;
        public const int M = 12;
        public const int L = 16;
        public const int XL = 24;
    }

    /// <summary>Mesaj balonunun altındaki küçük kare simge butonlarının kenarı (96 DPI'da piksel).</summary>
    public const int KucukButonBoyu = 28;

    /// <summary>Küçük simge butonlarındaki simgenin boyutu (punto).</summary>
    public const float KucukSimgeBoyutu = 10F;

    /// <summary>Köşe yarıçapları: küçük öğeler 6, butonlar ve kutular 8, balonlar 14.</summary>
    public static class Yaricap
    {
        public const int Kucuk = 6;
        public const int Orta = 8;
        public const int Buyuk = 14;
    }

    // ---------------------------------------------------------------- Yazı tipleri
    // Hiyerarşi: BosDurumBaslik (karşılama) > Baslik (pencere başlığı) > Kalin (bölüm başlığı, buton) > Govde (mesaj) >
    // Kucuk (ikincil yazı) > CokKucuk (açıklama, saat, durum satırı).

    public static readonly Font Govde = new("Segoe UI", 10.5F);
    public static readonly Font Kucuk = new("Segoe UI", 9F);
    public static readonly Font CokKucuk = new("Segoe UI", 8.25F);
    public static readonly Font KucukEgik = new("Segoe UI", 8.25F, FontStyle.Italic);
    public static readonly Font Kalin = new("Segoe UI Semibold", 10F);
    /// <summary>Küçük ama vurgulu yazı: üst çubuktaki seçici butonlar ve açılır menüdeki öğe adları.</summary>
    public static readonly Font KucukKalin = new("Segoe UI Semibold", 9F);
    public static readonly Font Baslik = new("Segoe UI Semibold", 14F);
    public static readonly Font BosDurumBaslik = new("Segoe UI Semibold", 15F);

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

    /// <summary>Simge butonlarının varsayılan simge yazı tipi (ayarlar dişlisi, yenile oku...).</summary>
    public static Font Simge => SimgeFontu(11F);

    private static readonly Dictionary<float, Font> SimgeFontlari = new();

    /// <summary>
    /// İstenen boyutta simge yazı tipi: Windows 11'deki "Segoe Fluent Icons", yoksa Windows 10'daki
    /// "Segoe MDL2 Assets". Aynı boyut için hep aynı Font nesnesi döner (her çizimde yenisi oluşturulmaz).
    /// </summary>
    public static Font SimgeFontu(float boyut)
    {
        // Kilit: testler birden çok iş parçacığında aynı anda kontrol oluşturabilir; sözlük eşzamanlı yazmaya dayanıklı değildir.
        lock (SimgeFontlari)
        {
            if (SimgeFontlari.TryGetValue(boyut, out var font)) return font;
            font = new Font("Segoe Fluent Icons", boyut);
            if (font.Name != "Segoe Fluent Icons")
            {
                // Yüklü olmayan yazı tipi istenince .NET sessizce başkasına düşer; bu yüzden adı denetlenir.
                font.Dispose();
                font = new Font("Segoe MDL2 Assets", boyut);
            }
            SimgeFontlari[boyut] = font;
            return font;
        }
    }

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
            // Yazı girilen kutularda "DarkMode_CFD" kenarlığı da koyulaştırır; salt okunur kutularda (balondaki metin,
            // kod paneli) yalnızca kaydırma çubuğu önemlidir, onu da "DarkMode_Explorer" koyulaştırır.
            var tema = !Koyu ? "Explorer" : kontrol is TextBox { ReadOnly: false } ? "DarkMode_CFD" : "DarkMode_Explorer";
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

    /// <summary>
    /// Yumuşak renkli, köşeleri yuvarlak küçük bir kare içinde tek renkli simge çizer (rol/model menüsü, Ayarlar'daki
    /// roller). Böylece tüm simgeler aynı biçimde görünür. <paramref name="kenar"/> verilirse ince bir çerçeve de çizilir.
    /// </summary>
    public static void SimgeKaresiCiz(Graphics g, RectangleF alan, string simge, float simgeBoyutu, Color zemin, Color simgeRengi,
        float yaricap, Color? kenar = null)
    {
        var eski = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var yol = Yuvarlak(alan, yaricap))
        {
            using var firca = new SolidBrush(zemin);
            g.FillPath(firca, yol);
            if (kenar is { } k)
            {
                using var kalem = new Pen(k);
                g.DrawPath(kalem, yol);
            }
        }
        g.SmoothingMode = eski;
        // Simge yazı tipinin karakterleri satır kutusunun üst yarısına yakın durur; ortalı görünsün diye 1 px aşağı alınır.
        var kutu = Rectangle.Round(alan);
        kutu.Offset(0, 1);
        TextRenderer.DrawText(g, simge, SimgeFontu(simgeBoyutu), kutu, simgeRengi,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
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

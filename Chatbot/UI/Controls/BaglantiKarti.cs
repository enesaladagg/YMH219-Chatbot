using System.Drawing.Drawing2D;
using System.Globalization;
using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.UI.Controls;

/// <summary>Bağlantı kartındaki bir satır: solda etiket, sağda değer ve isteğe bağlı açıklama notu.</summary>
internal sealed record KartSatiri(string Etiket, string Deger, string? Not = null);

/// <summary>
/// "Bağlantı bilgisi" kartı: yanıtların gerçekten nereden geldiğini gösterir. Ollama için sürüm, model
/// (aile · parametre · nicemleme), modelin GPU'da mı CPU'da mı çalıştığı, sunucunun yanıt süresi ve son yanıtın
/// hızı (token/sn) yazar; "localhost"un bu bilgisayar demek olduğu da tek satırla açıklanır.
/// Üst çubuktaki bağlantı hapına tıklanınca <see cref="AcilirKart"/> içinde açılır.
/// Satırların metni <see cref="Satirlar"/> ile arayüzden bağımsız üretilir (testlerde doğrudan denenir).
/// </summary>
internal sealed class BaglantiKarti : Control, ITemaUyumlu
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    private IReadOnlyList<KartSatiri> _satirlar = Array.Empty<KartSatiri>();
    private string _baslik = "Bağlantı bilgisi";
    private string _ozet = "";
    private BaglantiDurumu _durum = BaglantiDurumu.Denetleniyor;

    public BaglantiKarti()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Width = Tema.Px(this, 440);
        YenidenSina.Font = AyarlarButonu.Font = Tema.Kucuk;
        YenidenSina.Size = new Size(Tema.Px(this, 128), Tema.Px(this, 32));
        AyarlarButonu.Size = new Size(Tema.Px(this, 150), Tema.Px(this, 32));
        Controls.Add(YenidenSina);
        Controls.Add(AyarlarButonu);
        TemaUygula();
    }

    /// <summary>Bağlantıyı yeniden dener ve gecikmeyi ölçer.</summary>
    public AnimasyonluButon YenidenSina { get; } = new(ButonTuru.Ikincil, "Yeniden sına", Simgeler.Yenile);

    /// <summary>Ayarlar penceresini Bağlantı bölümünde açar.</summary>
    public AnimasyonluButon AyarlarButonu { get; } = new(ButonTuru.Ikincil, "Bağlantı ayarları", Simgeler.Ayarlar);

    /// <summary>Gösterilen satırlar (testler için).</summary>
    public IReadOnlyList<KartSatiri> GosterilenSatirlar => _satirlar;

    /// <summary>Kartın üstündeki kısa özet cümlesi.</summary>
    public string Ozet => _ozet;

    public void TemaUygula()
    {
        BackColor = Tema.Yuzey;
        Invalidate();
    }

    /// <summary>Kartı verilen bilgilerle doldurur ve yüksekliğini içeriğe göre ayarlar.</summary>
    /// <param name="bilgi">Son denetimin sonucu; null ise henüz denetlenmedi ("denetleniyor").</param>
    /// <param name="bulut">Bulut API mi, yerel Ollama mı?</param>
    /// <param name="sonYanit">Son yanıtın ölçümleri; henüz yanıt yoksa null.</param>
    public void Goster(BaglantiBilgisi? bilgi, bool bulut, string adres, string? model, YanitIstatistigi? sonYanit)
    {
        _satirlar = Satirlar(bilgi, bulut, adres, model, sonYanit);
        (_durum, _ozet) = bilgi switch
        {
            null => (BaglantiDurumu.Denetleniyor, "Bağlantı denetleniyor…"),
            { Basarili: false } => (BaglantiDurumu.Yok, bulut ? "Bulut servisine ulaşılamadı." : "Ollama'ya ulaşılamadı. Ollama uygulaması açık mı?"),
            _ when bulut => (BaglantiDurumu.Bagli, $"Yanıtlar {BaglantiDenetleyici.Sunucu(adres)} sunucusundaki modelden geliyor."),
            { Yerel: true } => (BaglantiDurumu.Bagli, "Yanıtlar bu bilgisayarda çalışan gerçek bir dil modelinden geliyor."),
            _ => (BaglantiDurumu.Bagli, "Yanıtlar ağdaki başka bir bilgisayarda çalışan Ollama'dan geliyor.")
        };
        _baslik = bulut ? "Bağlantı bilgisi · Bulut API" : "Bağlantı bilgisi · Ollama";
        Height = YukseklikHesapla();
        PerformLayout();
        Invalidate();
    }

    /// <summary>Kartta gösterilecek satırları üretir. Bilinmeyen bilgiler satır olarak hiç eklenmez.</summary>
    internal static IReadOnlyList<KartSatiri> Satirlar(BaglantiBilgisi? bilgi, bool bulut, string adres, string? model, YanitIstatistigi? sonYanit)
    {
        var satirlar = new List<KartSatiri>();
        var yerel = BaglantiDenetleyici.YerelAdresMi(adres);
        if (bulut)
            satirlar.Add(new("Sağlayıcı", "Bulut API (OpenAI uyumlu)", $"Mesajlar internet üzerinden {BaglantiDenetleyici.Sunucu(adres)} sunucusuna gönderilir"));
        else
            satirlar.Add(new("Sağlayıcı", yerel ? "Ollama · bu bilgisayarda" : "Ollama · ağdaki bilgisayar",
                yerel ? "Ücretsiz · internet ve API anahtarı gerekmez" : null));
        satirlar.Add(new("Adres", adres, yerel ? "\"localhost\" = bu bilgisayar; istekler ağ kartından dışarı çıkmaz" : null));

        if (bilgi is null)
        {
            satirlar.Add(new("Durum", "Denetleniyor…"));
            return satirlar;
        }
        if (!bilgi.Basarili)
        {
            satirlar.Add(new("Durum", bilgi.Hata ?? "Bağlantı kurulamadı",
                bulut ? "Adresi ve API anahtarını Ayarlar'dan kontrol edin" : "Ollama'yı başlatın (ör. terminalde 'ollama serve'), sonra yeniden sınayın"));
            return satirlar;
        }

        if (bilgi.Surum is { } surum) satirlar.Add(new("Ollama sürümü", surum));
        var modelAdi = model ?? bilgi.Model;
        if (bilgi.ModelAyrintisi is { } ayrinti)
        {
            satirlar.Add(new("Model", ayrinti.Ozet(), ayrinti.BaglamUzunlugu is { } baglam
                ? $"Bir seferde en fazla {baglam.ToString("N0", Turkce)} token görebilir" : null));
        }
        else if (modelAdi is not null)
        {
            satirlar.Add(new("Model", modelAdi));
        }
        if (!bulut)
            satirlar.Add(new("Çalıştığı yer", bilgi.Yuklu?.CalistigiYer ?? "Şu an belleğe yüklü değil",
                bilgi.Yuklu is null ? "Model ilk mesajda yüklenir; ilk yanıt birkaç saniye gecikebilir" : null));
        satirlar.Add(new("Modeller", $"{bilgi.ModelSayisi} model kurulu"));
        if (bilgi.Gecikme is { } gecikme) satirlar.Add(new("Sunucu yanıtı", YanitIstatistigi.SureMetni(gecikme), "Model listesinin gelme süresi"));
        satirlar.Add(sonYanit is null
            ? new("Son yanıt", "Henüz yanıt yok")
            : new("Son yanıt", (sonYanit with { Model = "" }).Ozet(), "Üretilen token sayısı · hız · toplam süre"));
        return satirlar;
    }

    // ---------------------------------------------------------------- Ölçüler

    private const TextFormatFlags Sarma = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;

    private int Ic => Tema.Px(this, 18);
    private int EtiketGenisligi => Tema.Px(this, 112);
    private int DegerGenisligi => Width - 2 * Ic - EtiketGenisligi;
    private int BaslikYuksekligi => Tema.Px(this, 64);

    private int SatirYuksekligi(KartSatiri satir)
    {
        var deger = TextRenderer.MeasureText(satir.Deger, Tema.Kucuk, new Size(DegerGenisligi, int.MaxValue), Sarma).Height;
        var not = satir.Not is null ? 0 : Tema.Px(this, 2) + TextRenderer.MeasureText(satir.Not, Tema.CokKucuk, new Size(DegerGenisligi, int.MaxValue), Sarma).Height;
        return deger + not + Tema.Px(this, 9);
    }

    private int AltCubukYuksekligi => Tema.Px(this, 56);

    private int YukseklikHesapla() =>
        BaslikYuksekligi + Tema.Px(this, 10) + _satirlar.Sum(SatirYuksekligi) + AltCubukYuksekligi;

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var y = Height - AltCubukYuksekligi + (AltCubukYuksekligi - YenidenSina.Height) / 2;
        YenidenSina.Location = new Point(Ic, y);
        AyarlarButonu.Location = new Point(Width - Ic - AyarlarButonu.Width, y);
    }

    // ---------------------------------------------------------------- Çizim

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Başlık: durum renginde yuvarlak simge, kalın başlık ve altında özet cümlesi.
        var renk = _durum switch
        {
            BaglantiDurumu.Bagli => Tema.Basari,
            BaglantiDurumu.Yok => Tema.Tehlike,
            BaglantiDurumu.Uyari => Tema.Uyari,
            _ => Tema.Vurgu
        };
        var simge = Tema.Px(this, 34);
        var simgeAlani = new RectangleF(Ic, Tema.Px(this, 16), simge, simge);
        using (var zemin = new SolidBrush(Animasyonlar.Yumusatma.Saydamlastir(renk, 0.16)))
            g.FillEllipse(zemin, simgeAlani);
        var glif = _durum switch { BaglantiDurumu.Bagli => Simgeler.Onay, BaglantiDurumu.Yok => Simgeler.Hata, _ => Simgeler.Baglanti };
        TextRenderer.DrawText(g, glif, Tema.SimgeFontu(12F), Rectangle.Round(simgeAlani), renk,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var yaziX = Ic + simge + Tema.Px(this, 12);
        var yaziGenisligi = Width - yaziX - Ic;
        TextRenderer.DrawText(g, _baslik, Tema.Kalin, new Rectangle(yaziX, Tema.Px(this, 14), yaziGenisligi, Tema.Px(this, 22)), Tema.Yazi,
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(g, _ozet, Tema.Kucuk, new Rectangle(yaziX, Tema.Px(this, 36), yaziGenisligi, Tema.Px(this, 24)), Tema.Soluk,
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

        using var cizgi = new Pen(Tema.Cizgi);
        g.DrawLine(cizgi, 0, BaslikYuksekligi, Width, BaslikYuksekligi);

        // Satırlar: solda soluk etiket, sağda değer; değerin altında varsa küçük not.
        var y = BaslikYuksekligi + Tema.Px(this, 10);
        foreach (var satir in _satirlar)
        {
            TextRenderer.DrawText(g, satir.Etiket, Tema.Kucuk, new Rectangle(Ic, y, EtiketGenisligi - Tema.Px(this, 8), Tema.Px(this, 20)), Tema.Soluk,
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            var degerAlani = new Rectangle(Ic + EtiketGenisligi, y, DegerGenisligi, int.MaxValue / 4);
            var degerYuksekligi = TextRenderer.MeasureText(satir.Deger, Tema.Kucuk, new Size(DegerGenisligi, int.MaxValue), Sarma).Height;
            TextRenderer.DrawText(g, satir.Deger, Tema.Kucuk, degerAlani, satir.Etiket == "Durum" && _durum == BaglantiDurumu.Yok ? Tema.Tehlike : Tema.Yazi, Sarma);
            if (satir.Not is not null)
                TextRenderer.DrawText(g, satir.Not, Tema.CokKucuk, degerAlani with { Y = y + degerYuksekligi + Tema.Px(this, 2) }, Tema.Soluk, Sarma);
            y += SatirYuksekligi(satir);
        }

        g.DrawLine(cizgi, 0, Height - AltCubukYuksekligi, Width, Height - AltCubukYuksekligi);
    }
}

/// <summary>
/// Bir kontrolü açılır pencere (popover) olarak gösterir. <see cref="ToolStripDropDown"/> sayesinde dışarı
/// tıklanınca veya Esc'ye basılınca kendiliğinden kapanır ve ana pencereden odağı kalıcı olarak almaz.
/// Kenarlığı ve zemini temaya göre çizilir; Windows 11'de köşeleri yuvarlatılır.
/// </summary>
internal sealed class AcilirKart : ToolStripDropDown
{
    private readonly ToolStripControlHost _tasiyici;

    public AcilirKart(Control icerik)
    {
        Icerik = icerik;
        Padding = new Padding(1);
        DropShadowEnabled = true;
        _tasiyici = new ToolStripControlHost(icerik) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false };
        Items.Add(_tasiyici);
        BoyutuGuncelle();
        icerik.SizeChanged += (_, _) => BoyutuGuncelle();
    }

    public Control Icerik { get; }

    private void BoyutuGuncelle()
    {
        _tasiyici.Size = Icerik.Size;
        Size = new Size(Icerik.Width + Padding.Horizontal, Icerik.Height + Padding.Vertical);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Windows 11: açılır pencerenin köşeleri yuvarlak olsun (DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2).
        var tercih = 2;
        try { DwmSetWindowAttribute(Handle, 33, ref tercih, sizeof(int)); }
        catch (DllNotFoundException) { }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Tema.Yuzey);
        using var kalem = new Pen(Tema.Cizgi);
        e.Graphics.DrawRectangle(kalem, 0, 0, Width - 1, Height - 1);
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}

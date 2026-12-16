using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Chatbot.Models;

namespace Chatbot.UI.Controls;

/// <summary>Balonun görünümünü ve hizasını belirleyen tür.</summary>
internal enum BalonTuru
{
    Kullanici,
    Asistan,
    Hata
}

/// <summary>
/// Tek bir mesajı yuvarlak köşeli bir balon içinde gösterir. Arka plan elle çizilir,
/// metin ise seçilebilir olsun diye içteki <see cref="SecilebilirMetin"/> kutusunda durur.
/// Balonun altında küçük bir satır vardır: saat ve (asistan mesajlarında) "Kopyala",
/// son yanıtta ayrıca "Yeniden üret" bağlantıları. Bağlantılar fare balonun üzerindeyken görünür.
/// </summary>
internal sealed class MesajBalonu : Control, ISohbetOgesi, ITemaUyumlu
{
    private const TextFormatFlags OlcumBicimi =
        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding;
    private const string DurdurulduNotu = "(yanıt durduruldu)";

    private readonly SecilebilirMetin _metin;
    private readonly string? _baslik;
    private readonly LinkLabel? _kopyala;
    private readonly LinkLabel? _yenidenUret;
    private int _sonEnFazlaGenislik = -1;
    private int _balonGenisligi;
    private int _balonYuksekligi;
    private bool _uzerinde;
    private bool _sonYanit;

    /// <summary>Balonun gösterdiği geçmiş mesajı; hata balonlarında ve canlı (akan) balonda null'dır.</summary>
    public Mesaj? Mesaj { get; }

    public BalonTuru Tur { get; }

    public OgeHizasi Hiza => Tur == BalonTuru.Kullanici ? OgeHizasi.Sag : OgeHizasi.Sol;

    /// <summary>Kullanıcı bu balondaki "Yeniden üret" bağlantısına tıkladı.</summary>
    public event EventHandler? YenidenUretIstendi;

    public MesajBalonu(BalonTuru tur, string metin, Mesaj? mesaj = null, string? baslik = null)
    {
        Tur = tur;
        Mesaj = mesaj;
        _baslik = baslik;

        // Kendi çizimimizi çift tamponla yapıyoruz ki yeniden boyutlandırmada titreme olmasın.
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

        _metin = new SecilebilirMetin
        {
            // TextBox satır sonu olarak \r\n bekler; modelden gelen \n'ler dönüştürülür.
            Text = metin.ReplaceLineEndings("\r\n"),
            Font = Tema.Govde
        };
        Controls.Add(_metin);

        // Kopyala/Yeniden üret yalnızca geçmişteki asistan mesajlarında anlamlıdır.
        if (tur == BalonTuru.Asistan && mesaj is not null)
        {
            _kopyala = BaglantiOlustur("Kopyala");
            _kopyala.LinkClicked += (_, _) => Kopyala();
            _yenidenUret = BaglantiOlustur("Yeniden üret");
            _yenidenUret.LinkClicked += (_, _) => YenidenUretIstendi?.Invoke(this, EventArgs.Empty);
        }

        // Fare balonun veya içindeki kontrollerin üzerine gelince bağlantılar görünür.
        foreach (var kontrol in new Control[] { this, _metin })
        {
            kontrol.MouseEnter += (_, _) => UzerindeAyarla(true);
            kontrol.MouseLeave += (_, _) => FareCiktiMiDenetle();
        }

        TemaUygula();
        BaglantilariGuncelle();
    }

    /// <summary>
    /// Son asistan yanıtı mı? Öyleyse "Yeniden üret" gösterilir ve bağlantılar fare üzerinde
    /// olmasa da görünür kalır. Panel yanıt beklenirken bunu false yapar.
    /// </summary>
    public bool SonYanit
    {
        get => _sonYanit;
        set
        {
            if (_sonYanit == value) return;
            _sonYanit = value;
            BaglantilariGuncelle();
        }
    }

    /// <summary>Canlı (akan) yanıt balonunun metnini değiştirir; boyut bir sonraki yerleşimde yeniden hesaplanır.</summary>
    public void MetniGuncelle(string metin)
    {
        _metin.Text = metin.ReplaceLineEndings("\r\n");
        _sonEnFazlaGenislik = -1;
    }

    /// <summary>Balonun gösterdiği metin (testler ve kopyalama için).</summary>
    public string Metin => _metin.Text;

    public void TemaUygula()
    {
        BackColor = Tema.SohbetZemin;
        _metin.BackColor = DolguRengi;
        _metin.ForeColor = YaziRengi;
        foreach (var baglanti in new[] { _kopyala, _yenidenUret })
        {
            if (baglanti is null) continue;
            baglanti.BackColor = Tema.SohbetZemin;
            baglanti.LinkColor = Tema.Soluk;
            baglanti.ActiveLinkColor = Tema.Vurgu;
            baglanti.VisitedLinkColor = Tema.Soluk;
        }
        Invalidate();
    }

    private Color DolguRengi => Tur switch
    {
        BalonTuru.Kullanici => Tema.Vurgu,
        BalonTuru.Hata => Tema.HataBalon,
        _ => Tema.AsistanBalon
    };

    private Color? KenarRengi => Tur switch
    {
        BalonTuru.Hata => Tema.HataKenar,
        BalonTuru.Asistan => Tema.AsistanKenar,
        _ => null
    };

    private Color YaziRengi => Tur switch
    {
        BalonTuru.Kullanici => Tema.VurguYazi,
        BalonTuru.Hata => Tema.HataYazi,
        _ => Tema.Yazi
    };

    private int YatayBosluk => Tema.Px(this, 14);
    private int DikeyBosluk => Tema.Px(this, 10);
    private int BaslikYuksekligi => _baslik is null ? 0 : TextRenderer.MeasureText(_baslik, Tema.Kalin).Height + Tema.Px(this, 4);
    private int NotYuksekligi => Mesaj?.Kesildi == true ? TextRenderer.MeasureText(DurdurulduNotu, Tema.KucukEgik).Height + Tema.Px(this, 2) : 0;

    /// <summary>Saat yalnızca geçmişteki mesajlarda gösterilir (hata ve canlı balonda yok).</summary>
    private string? SaatMetni => Mesaj?.Zaman.ToString("HH:mm");
    private int AltSatirYuksekligi => SaatMetni is null ? 0 : TextRenderer.MeasureText("09:41", Tema.CokKucuk).Height + Tema.Px(this, 4);

    public void Boyutla(int enFazlaGenislik)
    {
        // Ölçüm pahalı olduğu için aynı genişlikle tekrar çağrılırsa atlanır.
        if (enFazlaGenislik == _sonEnFazlaGenislik) return;
        _sonEnFazlaGenislik = enFazlaGenislik;

        var icEnFazla = Math.Max(Tema.Px(this, 40), enFazlaGenislik - 2 * YatayBosluk);

        // 1) Metnin doğal genişliğini ölç: kısa mesajlarda balon dar kalsın.
        var dogal = TextRenderer.MeasureText(_metin.Text, _metin.Font, new Size(icEnFazla, int.MaxValue), OlcumBicimi).Width;
        if (_baslik is not null)
            dogal = Math.Max(dogal, TextRenderer.MeasureText(_baslik, Tema.Kalin).Width);
        if (NotYuksekligi > 0)
            dogal = Math.Max(dogal, TextRenderer.MeasureText(DurdurulduNotu, Tema.KucukEgik).Width);

        // Ölçüm farklarına karşı küçük bir güvenlik payı eklenir.
        var genislik = Math.Min(icEnFazla, dogal + Tema.Px(this, 4));
        _metin.Width = genislik;

        // 2) Yüksekliği tahmin etmek yerine TextBox'a o genişlikte kaç satıra sardığını soruyoruz.
        var satirYuksekligi = TextRenderer.MeasureText("Ağ", _metin.Font, Size.Empty, TextFormatFlags.NoPadding).Height;
        var metinYuksekligi = _metin.SatirSayisi * satirYuksekligi + Tema.Px(this, 2);
        _metin.Height = metinYuksekligi;

        _balonGenisligi = genislik + 2 * YatayBosluk;
        _balonYuksekligi = metinYuksekligi + BaslikYuksekligi + NotYuksekligi + 2 * DikeyBosluk;

        // Alt satır (saat + bağlantılar) balondan geniş olabilir; kontrol ikisini de kapsar.
        var altGenislik = AltSatirGenisligi();
        Size = new Size(Math.Min(Math.Max(_balonGenisligi, altGenislik), Math.Max(_balonGenisligi, enFazlaGenislik)),
                        _balonYuksekligi + AltSatirYuksekligi);

        _metin.Location = new Point(BalonX + YatayBosluk, DikeyBosluk + BaslikYuksekligi);
        AltSatiriYerlestir();
    }

    /// <summary>Kullanıcı balonu sağa yaslı olduğu için balon kontrolün sağ kenarına çizilir.</summary>
    private int BalonX => Hiza == OgeHizasi.Sag ? Width - _balonGenisligi : 0;

    private int SaatGenisligi => SaatMetni is null ? 0 : TextRenderer.MeasureText(SaatMetni, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Width;

    private int AltSatirGenisligi()
    {
        var genislik = SaatGenisligi + Tema.Px(this, 4);
        foreach (var baglanti in new[] { _kopyala, _yenidenUret })
            if (baglanti is not null) genislik += baglanti.PreferredWidth + Tema.Px(this, 6);
        return genislik;
    }

    private void AltSatiriYerlestir()
    {
        var y = _balonYuksekligi + Tema.Px(this, 2);
        var x = BalonX + Tema.Px(this, 4) + SaatGenisligi + Tema.Px(this, 8);
        foreach (var baglanti in new[] { _kopyala, _yenidenUret })
        {
            if (baglanti is null) continue;
            baglanti.Location = new Point(x, y);
            x += baglanti.PreferredWidth + Tema.Px(this, 6);
        }
    }

    private LinkLabel BaglantiOlustur(string metin)
    {
        var baglanti = new LinkLabel
        {
            Text = metin,
            Font = Tema.CokKucuk,
            AutoSize = true,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            LinkBehavior = LinkBehavior.HoverUnderline,
            TabStop = false
        };
        baglanti.MouseEnter += (_, _) => UzerindeAyarla(true);
        baglanti.MouseLeave += (_, _) => FareCiktiMiDenetle();
        Controls.Add(baglanti);
        return baglanti;
    }

    private void BaglantilariGuncelle()
    {
        var goster = _uzerinde || _sonYanit;
        if (_kopyala is not null) _kopyala.Visible = goster;
        if (_yenidenUret is not null) _yenidenUret.Visible = goster && _sonYanit;
    }

    private void UzerindeAyarla(bool uzerinde)
    {
        if (_uzerinde == uzerinde) return;
        _uzerinde = uzerinde;
        BaglantilariGuncelle();
    }

    /// <summary>
    /// MouseLeave, fare balondan içindeki bir kontrole geçince de gelir. Bu yüzden imlecin
    /// gerçekten balonun dışına çıkıp çıkmadığına bakılır.
    /// </summary>
    private void FareCiktiMiDenetle()
    {
        if (IsDisposed) return;
        UzerindeAyarla(ClientRectangle.Contains(PointToClient(Cursor.Position)));
    }

    private void Kopyala()
    {
        if (_kopyala is null || Mesaj is null) return;
        try
        {
            Clipboard.SetText(Mesaj.Icerik);
            _kopyala.Text = "Kopyalandı ✓";
        }
        catch (ExternalException)
        {
            // Pano başka bir programca kilitliyse kopyalama sessizce başarısız olur.
            _kopyala.Text = "Kopyalanamadı";
        }

        // Kısa bir süre sonra eski yazıya dön.
        var zamanlayici = new System.Windows.Forms.Timer { Interval = 1500 };
        zamanlayici.Tick += (_, _) =>
        {
            zamanlayici.Dispose();
            if (!_kopyala.IsDisposed) _kopyala.Text = "Kopyala";
        };
        zamanlayici.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var alan = new RectangleF(BalonX + 0.5f, 0.5f, _balonGenisligi - 1.5f, _balonYuksekligi - 1.5f);
        using (var yol = Tema.Yuvarlak(alan, Tema.Px(this, 14)))
        {
            using var firca = new SolidBrush(DolguRengi);
            g.FillPath(firca, yol);
            if (KenarRengi is { } kenar)
            {
                using var kalem = new Pen(kenar);
                g.DrawPath(kalem, yol);
            }
        }

        if (_baslik is not null)
        {
            TextRenderer.DrawText(g, _baslik, Tema.Kalin, new Point(BalonX + YatayBosluk, DikeyBosluk),
                Tur == BalonTuru.Hata ? Tema.Tehlike : Tema.Soluk, TextFormatFlags.NoPadding);
        }

        if (NotYuksekligi > 0)
        {
            TextRenderer.DrawText(g, DurdurulduNotu, Tema.KucukEgik,
                new Point(BalonX + YatayBosluk, _metin.Bottom + Tema.Px(this, 2)), Tema.Soluk, TextFormatFlags.NoPadding);
        }

        if (SaatMetni is { } saat)
        {
            var genislik = SaatGenisligi;
            var x = Hiza == OgeHizasi.Sag ? Width - genislik - Tema.Px(this, 4) : BalonX + Tema.Px(this, 4);
            TextRenderer.DrawText(g, saat, Tema.CokKucuk, new Point(x, _balonYuksekligi + Tema.Px(this, 3)),
                Tema.Soluk, TextFormatFlags.NoPadding);
        }
    }
}

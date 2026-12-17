using System.Drawing.Drawing2D;
using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.UI.Controls;

/// <summary>Balonun görünümünü ve hizasını belirleyen tür.</summary>
internal enum BalonTuru
{
    Kullanici,
    Asistan,
    Hata
}

/// <summary>
/// Tek bir mesajı yuvarlak köşeli bir balon içinde gösterir. Arka plan elle çizilir.
/// Asistan yanıtları <see cref="MarkdownAyristirici"/> ile parçalara ayrılır: her metin parçası
/// seçilebilir bir <see cref="SecilebilirMetin"/>, her kod bloğu bir <see cref="KodKutusu"/> olur
/// ve bunlar balonun içinde alt alta dizilir. Kod paneli açıksa (<see cref="KodKartlari"/>) uzun kod blokları
/// kutu yerine küçük bir <see cref="KodKarti"/> olarak gösterilir; tıklanınca kod sağdaki panelde açılır.
/// Kullanıcı ve hata balonları düz metindir.
/// Balonun altında küçük bir satır vardır: saat ve (asistan mesajlarında) "Kopyala",
/// son yanıtta ayrıca "Yeniden üret" bağlantıları. Bağlantılar fare balonun üzerindeyken görünür.
/// </summary>
internal sealed class MesajBalonu : Control, ISohbetOgesi, ITemaUyumlu
{
    private const TextFormatFlags OlcumBicimi =
        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding;
    private const string DurdurulduNotu = "(yanıt durduruldu)";
    private const string KopyalaYazisi = "Kopyala";

    // Balonun içindeki parça kontrolleri, yukarıdan aşağı sırasıyla (metin kutuları ve kod kutuları).
    private readonly List<Control> _parcalar = new();
    private readonly string? _baslik;
    private readonly LinkLabel? _kopyala;
    private readonly LinkLabel? _yenidenUret;
    private string _hamMetin = "";
    private int _sonEnFazlaGenislik = -1;
    private int _balonGenisligi;
    private int _balonYuksekligi;
    private bool _uzerinde;
    private bool _sonYanit;
    private bool _kodKartlari;
    private int? _seciliKodSirasi;
    private readonly GirisAnimasyonu _giris;
    private int _istatistikX;
    private int _istatistikY;
    // Ölçüm yazısı saat ve bağlantıların yanına sığmıyorsa onların altındaki ayrı satıra yazılır.
    private bool _istatistikAltta;
    private bool _istatistikGorunur;

    /// <summary>Balonun gösterdiği geçmiş mesajı; hata balonlarında ve canlı (akan) balonda null'dır.</summary>
    public Mesaj? Mesaj { get; }

    public BalonTuru Tur { get; }

    public OgeHizasi Hiza => Tur == BalonTuru.Kullanici ? OgeHizasi.Sag : OgeHizasi.Sol;

    /// <summary>Kullanıcı bu balondaki "Yeniden üret" bağlantısına tıkladı.</summary>
    public event EventHandler? YenidenUretIstendi;

    /// <summary>Kullanıcı bir kod kartına tıkladı; değer kartın sırasıdır (0'dan başlar).</summary>
    public event EventHandler<int>? KodAcIstendi;

    /// <param name="kodKartlari">Uzun kodlar kart olarak mı gösterilsin? (bkz. <see cref="KodKartlari"/>)</param>
    public MesajBalonu(BalonTuru tur, string metin, Mesaj? mesaj = null, string? baslik = null, bool kodKartlari = false)
    {
        Tur = tur;
        Mesaj = mesaj;
        _baslik = baslik;
        _kodKartlari = kodKartlari && tur == BalonTuru.Asistan;

        // Kendi çizimimizi çift tamponla yapıyoruz ki yeniden boyutlandırmada titreme olmasın.
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

        // Kopyala/Yeniden üret yalnızca geçmişteki asistan mesajlarında anlamlıdır.
        if (tur == BalonTuru.Asistan && mesaj is not null)
        {
            _kopyala = BaglantiOlustur(KopyalaYazisi);
            // Balonun tamamı, Markdown işaretleriyle birlikte asıl hâliyle kopyalanır.
            _kopyala.LinkClicked += (_, _) => PanoYardimcisi.Kopyala(_kopyala, mesaj.Icerik);
            _yenidenUret = BaglantiOlustur("Yeniden üret");
            _yenidenUret.LinkClicked += (_, _) => YenidenUretIstendi?.Invoke(this, EventArgs.Empty);
        }

        // Fare balonun veya içindeki kontrollerin üzerine gelince bağlantılar görünür.
        FareyiIzle(this);
        _giris = new GirisAnimasyonu(this, bitti: BaglantilariGuncelle);

        MetniGuncelle(metin);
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

    /// <summary>Balonun gösterdiği asıl metin (Markdown işaretleriyle birlikte).</summary>
    public string Metin => _hamMetin;

    /// <summary>Balonun içindeki parça kontrolleri, sırasıyla (testler ve denetim için).</summary>
    public IReadOnlyList<Control> Parcalar => _parcalar;

    /// <summary>
    /// Uzun kod blokları (bkz. <see cref="KodBilgisi.KartOlsunMu"/>) kod kutusu yerine kart olarak mı gösterilsin?
    /// Ayarlardaki "Uzun kodu yan panelde göster" seçeneğine bağlıdır; değişince balon yeniden kurulur.
    /// Yalnızca asistan balonlarında etkilidir.
    /// </summary>
    public bool KodKartlari
    {
        get => _kodKartlari;
        set
        {
            value &= Tur == BalonTuru.Asistan;
            if (_kodKartlari == value) return;
            _kodKartlari = value;
            MetniGuncelle(_hamMetin);
        }
    }

    /// <summary>Balondaki kod kartları, sırasıyla.</summary>
    public IReadOnlyList<KodKarti> Kartlar => _parcalar.OfType<KodKarti>().ToList();

    /// <summary>Kartların gösterdiği kod blokları, sırasıyla (kod paneline verilir).</summary>
    public IReadOnlyList<KodParcasi> KodBloklari => _parcalar.OfType<KodKarti>().Select(k => k.Parca).ToList();

    /// <summary>Kodu şu an panelde açık olan kartın sırası; o kart vurgulanır. Panel bu balonu göstermiyorsa null.</summary>
    public int? SeciliKodSirasi
    {
        get => _seciliKodSirasi;
        set
        {
            _seciliKodSirasi = value;
            foreach (var kart in Kartlar) kart.Secili = kart.Sira == value;
        }
    }

    /// <summary>
    /// Balonun metnini değiştirir; canlı (akan) balonda saniyede 20 kez çağrılabilir. Titreme olmasın
    /// diye parça kontrolleri baştan kurulmaz: aynı sıradaki parça aynı türdeyse yalnızca yazısı
    /// güncellenir, yalnızca türü değişen veya yeni gelen parçalar için kontrol oluşturulur.
    /// Boyut bir sonraki yerleşimde yeniden hesaplanır.
    /// </summary>
    public void MetniGuncelle(string metin)
    {
        _hamMetin = metin;
        _sonEnFazlaGenislik = -1;

        // Kullanıcının ve hata mesajlarının yazısı olduğu gibi gösterilir.
        IReadOnlyList<MarkdownParcasi> parcalar = Tur == BalonTuru.Asistan
            ? MarkdownAyristirici.Ayristir(metin)
            : new[] { new MetinParcasi(metin) };

        SuspendLayout();
        var kartSirasi = 0;
        for (var i = 0; i < parcalar.Count; i++)
        {
            var mevcut = i < _parcalar.Count ? _parcalar[i] : null;

            // Uzun kod: kart. Canlı (akan) balonda kapanış çiti henüz gelmediyse kart "yazılıyor" gösterir.
            if (parcalar[i] is KodParcasi uzunKod && KartOlsunMu(uzunKod))
            {
                var yaziliyor = Mesaj is null && !uzunKod.Kapali;
                if (mevcut is KodKarti kart) kart.Guncelle(uzunKod, kartSirasi, yaziliyor);
                else ParcaDegistir(i, KartOlustur(uzunKod, kartSirasi, yaziliyor));
                kartSirasi++;
                continue;
            }

            switch (parcalar[i], mevcut)
            {
                case (MetinParcasi p, SecilebilirMetin kutu):
                    // TextBox satır sonu olarak \r\n bekler; modelden gelen \n'ler dönüştürülür.
                    var yeni = p.Metin.ReplaceLineEndings("\r\n");
                    if (kutu.Text != yeni) kutu.Text = yeni;
                    break;
                case (KodParcasi p, KodKutusu kutu):
                    kutu.Guncelle(p);
                    break;
                default:
                    ParcaDegistir(i, ParcaOlustur(parcalar[i]));
                    break;
            }
        }
        // Artık olmayan parçaların kontrollerini kaldır.
        while (_parcalar.Count > parcalar.Count) ParcaDegistir(_parcalar.Count - 1, null);
        ResumeLayout(false);
    }

    private bool KartOlsunMu(KodParcasi kod) => _kodKartlari && KodBilgisi.KartOlsunMu(kod.Kod);

    private KodKarti KartOlustur(KodParcasi kod, int sira, bool yaziliyor)
    {
        var kart = new KodKarti(kod, sira, yaziliyor) { Secili = sira == _seciliKodSirasi };
        // Sıra, kart oluşturulduktan sonra değişebilir (Guncelle); bu yüzden tıklanınca o anki sıra okunur.
        kart.Click += (_, _) => KodAcIstendi?.Invoke(this, kart.Sira);
        FareyiIzle(kart);
        return kart;
    }

    private Control ParcaOlustur(MarkdownParcasi parca)
    {
        Control kontrol = parca switch
        {
            KodParcasi kod => new KodKutusu(kod),
            MetinParcasi metin => new SecilebilirMetin { Text = metin.Metin.ReplaceLineEndings("\r\n"), Font = Tema.Govde },
            _ => throw new ArgumentOutOfRangeException(nameof(parca))
        };
        FareyiIzle(kontrol);
        return kontrol;
    }

    /// <summary>i. sıradaki parça kontrolünü yenisiyle değiştirir (yeni null ise siler).</summary>
    private void ParcaDegistir(int sira, Control? yeni)
    {
        if (sira < _parcalar.Count)
        {
            var eski = _parcalar[sira];
            Controls.Remove(eski);
            eski.Dispose();
            if (yeni is null) _parcalar.RemoveAt(sira);
            else _parcalar[sira] = yeni;
        }
        else if (yeni is not null)
        {
            _parcalar.Add(yeni);
        }

        if (yeni is null) return;
        Controls.Add(yeni);
        RenkleriUygula(yeni);
    }

    public void GirisOynat() => _giris.Baslat();

    public void TemaUygula()
    {
        BackColor = Tema.SohbetZemin;
        foreach (var parca in _parcalar) RenkleriUygula(parca);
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

    private void RenkleriUygula(Control parca)
    {
        if (parca is ITemaUyumlu kendiRengi)
        {
            kendiRengi.TemaUygula(); // kod kutusu ve kod kartı renklerini kendileri seçer
            return;
        }
        parca.BackColor = DolguRengi;
        parca.ForeColor = YaziRengi;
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

    /// <summary>Asistan balonunun solunda logolu simge için ayrılan genişlik; diğer balonlarda 0.</summary>
    private int AvatarPayi => Tur == BalonTuru.Asistan ? UygulamaLogosu.AvatarPayi(this) : 0;

    private int YatayBosluk => Tema.Px(this, 14);
    private int DikeyBosluk => Tema.Px(this, 10);
    private int ParcaAraligi => Tema.Px(this, 8);
    private int BaslikYuksekligi => _baslik is null ? 0 : TextRenderer.MeasureText(_baslik, Tema.Kalin).Height + Tema.Px(this, 4);
    private int NotYuksekligi => Mesaj?.Kesildi == true ? TextRenderer.MeasureText(DurdurulduNotu, Tema.KucukEgik).Height + Tema.Px(this, 2) : 0;

    /// <summary>
    /// Yanıtın ölçümleri: "qwen2.5:3b · 142 token · 38 token/sn · 3,7 sn". Yalnızca ölçümü olan asistan mesajlarında;
    /// bağlantılarla birlikte (fare üzerindeyken veya son yanıtta) görünür.
    /// </summary>
    internal string? IstatistikMetni => Tur == BalonTuru.Asistan ? Mesaj?.Istatistik?.Ozet() : null;

    /// <summary>Ölçüm satırı şu an görünüyor mu? (testler için)</summary>
    internal bool IstatistikGorunuyor => _istatistikGorunur && IstatistikMetni is not null;

    /// <summary>Saat yalnızca geçmişteki mesajlarda gösterilir (hata ve canlı balonda yok).</summary>
    private string? SaatMetni => Mesaj?.Zaman.ToString("HH:mm");
    private int AltSatirYuksekligi => SaatMetni is null ? 0 : TextRenderer.MeasureText("09:41", Tema.CokKucuk).Height + Tema.Px(this, 4);

    public void Boyutla(int enFazlaGenislik)
    {
        // Ölçüm pahalı olduğu için aynı genişlikle tekrar çağrılırsa atlanır.
        if (enFazlaGenislik == _sonEnFazlaGenislik) return;
        _sonEnFazlaGenislik = enFazlaGenislik;

        var icEnFazla = Math.Max(Tema.Px(this, 40), enFazlaGenislik - AvatarPayi - 2 * YatayBosluk);

        // 1) Parçaların doğal genişliğini ölç: kısa mesajlarda balon dar kalsın.
        var dogal = 0;
        foreach (var parca in _parcalar)
        {
            dogal = Math.Max(dogal, parca switch
            {
                KodKutusu kod => kod.DogalGenislik,
                KodKarti kart => kart.DogalGenislik,
                _ => TextRenderer.MeasureText(parca.Text, parca.Font, new Size(icEnFazla, int.MaxValue), OlcumBicimi).Width
            });
        }
        if (_baslik is not null)
            dogal = Math.Max(dogal, TextRenderer.MeasureText(_baslik, Tema.Kalin).Width);
        if (NotYuksekligi > 0)
            dogal = Math.Max(dogal, TextRenderer.MeasureText(DurdurulduNotu, Tema.KucukEgik).Width);

        // Ölçüm farklarına karşı küçük bir güvenlik payı eklenir.
        var genislik = Math.Min(icEnFazla, dogal + Tema.Px(this, 4));

        // 2) Her parçayı bu genişliğe göre boyutla ve yüksekliklerini topla.
        var satirYuksekligi = TextRenderer.MeasureText("Ağ", Tema.Govde, Size.Empty, TextFormatFlags.NoPadding).Height;
        var icYukseklik = 0;
        foreach (var parca in _parcalar)
        {
            if (parca is KodKutusu kod)
            {
                kod.Boyutla(genislik);
            }
            else if (parca is KodKarti kart)
            {
                kart.Boyutla(genislik);
            }
            else if (parca is SecilebilirMetin metin)
            {
                // Yüksekliği tahmin etmek yerine TextBox'a o genişlikte kaç satıra sardığını soruyoruz.
                metin.Width = genislik;
                metin.Height = metin.SatirSayisi * satirYuksekligi + Tema.Px(this, 2);
            }
            icYukseklik += parca.Height + ParcaAraligi;
        }
        icYukseklik -= ParcaAraligi;

        _balonGenisligi = genislik + 2 * YatayBosluk;
        _balonYuksekligi = icYukseklik + BaslikYuksekligi + NotYuksekligi + 2 * DikeyBosluk;

        // Alt satır (saat + bağlantılar) balondan geniş olabilir; kontrol ikisini de kapsar.
        var kaplanan = AvatarPayi + _balonGenisligi;
        var sinir = Math.Max(kaplanan, enFazlaGenislik);
        _istatistikAltta = IstatistikMetni is not null && AltSatirGenisligi(istatistikDahil: true) > sinir;
        var altGenislik = AltSatirGenisligi(istatistikDahil: !_istatistikAltta);
        Size = new Size(Math.Min(Math.Max(kaplanan, altGenislik), sinir),
                        _balonYuksekligi + AltSatirYuksekligi * (_istatistikAltta ? 2 : 1));

        // 3) Boyut belli olunca (sağa yaslı balonda X buna bağlı) parçaları alt alta yerleştir.
        var y = DikeyBosluk + BaslikYuksekligi;
        foreach (var parca in _parcalar)
        {
            parca.Location = new Point(BalonX + YatayBosluk, y);
            y += parca.Height + ParcaAraligi;
        }
        AltSatiriYerlestir();
    }

    /// <summary>Kullanıcı balonu sağa yaslı olduğu için balon kontrolün sağ kenarına çizilir.</summary>
    private int BalonX => Hiza == OgeHizasi.Sag ? Width - _balonGenisligi : AvatarPayi;

    private int SaatGenisligi => SaatMetni is null ? 0 : TextRenderer.MeasureText(SaatMetni, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Width;

    private int AltSatirGenisligi(bool istatistikDahil)
    {
        var genislik = AvatarPayi + SaatGenisligi + Tema.Px(this, 4);
        foreach (var baglanti in new[] { _kopyala, _yenidenUret })
            if (baglanti is not null) genislik += baglanti.PreferredWidth + Tema.Px(this, 6);
        if (istatistikDahil && IstatistikMetni is { } olcum)
            genislik += Tema.Px(this, 6) + TextRenderer.MeasureText(olcum, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Width;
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
        (_istatistikX, _istatistikY) = _istatistikAltta
            ? (BalonX + Tema.Px(this, 4), _balonYuksekligi + AltSatirYuksekligi + Tema.Px(this, 1))
            : (x, _balonYuksekligi + Tema.Px(this, 3));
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
        FareyiIzle(baglanti);
        Controls.Add(baglanti);
        return baglanti;
    }

    /// <summary>Kontrolün ve içindeki tüm kontrollerin fare giriş/çıkışını izler (bağlantıları göstermek için).</summary>
    private void FareyiIzle(Control kontrol)
    {
        kontrol.MouseEnter += (_, _) => UzerindeAyarla(true);
        kontrol.MouseLeave += (_, _) => FareCiktiMiDenetle();
        if (kontrol == this) return;
        foreach (Control alt in kontrol.Controls) FareyiIzle(alt);
    }

    private void BaglantilariGuncelle()
    {
        // Giriş animasyonu sürerken bağlantılar gizli kalır; yoksa kayan görüntünün üstünde bir an belirirler.
        var animasyonSuruyor = _giris is not null && _giris.Suruyor;
        var goster = !animasyonSuruyor && (_uzerinde || _sonYanit);
        if (_kopyala is not null) _kopyala.Visible = goster;
        if (_yenidenUret is not null) _yenidenUret.Visible = goster && _sonYanit;
        if (_istatistikGorunur != goster)
        {
            _istatistikGorunur = goster;
            Invalidate();
        }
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

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (_giris.Ciz(g)) return;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var alan = new RectangleF(BalonX + 0.5f, 0.5f, _balonGenisligi - 1.5f, _balonYuksekligi - 1.5f);
        using (var yol = Tema.Yuvarlak(alan, Tema.Px(this, Tema.Yaricap.Buyuk)))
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

        if (NotYuksekligi > 0 && _parcalar.Count > 0)
        {
            TextRenderer.DrawText(g, DurdurulduNotu, Tema.KucukEgik,
                new Point(BalonX + YatayBosluk, _parcalar[^1].Bottom + Tema.Px(this, 2)), Tema.Soluk, TextFormatFlags.NoPadding);
        }

        if (SaatMetni is { } saat)
        {
            var genislik = SaatGenisligi;
            var x = Hiza == OgeHizasi.Sag ? Width - genislik - Tema.Px(this, 4) : BalonX + Tema.Px(this, 4);
            TextRenderer.DrawText(g, saat, Tema.CokKucuk, new Point(x, _balonYuksekligi + Tema.Px(this, 3)),
                Tema.Soluk, TextFormatFlags.NoPadding);
        }

        if (IstatistikGorunuyor)
        {
            TextRenderer.DrawText(g, IstatistikMetni, Tema.CokKucuk,
                new Rectangle(_istatistikX, _istatistikY, Math.Max(0, Width - _istatistikX), AltSatirYuksekligi),
                Tema.Soluk, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }

        // Asistan balonunun solunda logolu küçük simge: yanıtın modelden geldiğini görsel olarak ayırır.
        if (AvatarPayi > 0) UygulamaLogosu.AvatarCiz(g, this);
    }
}

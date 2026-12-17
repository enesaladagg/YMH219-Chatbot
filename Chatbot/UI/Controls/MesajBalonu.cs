using System.Drawing.Drawing2D;
using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI.Animasyonlar;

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
/// <para>
/// Balonun altında sabit yükseklikte bir eylem satırı vardır: soluk renkte saat ve kısa ölçüm ("02:17 · 38 token/sn")
/// ile küçük kare simge butonları. Asistan yanıtında Kopyala, Ayrıntılar (tüm ölçümler, kısaltmasız) ve son yanıtta
/// Yeniden üret; kullanıcı mesajında Kopyala ve Düzenle; hata balonunda (varsa) Tekrar dene. Butonlar fare balonun
/// üzerindeyken (son yanıtta her zaman) yumuşakça belirir; yerleri baştan ayrıldığı için belirince hiçbir şey kaymaz.
/// </para>
/// </summary>
internal sealed class MesajBalonu : Control, ISohbetOgesi, ITemaUyumlu
{
    private const TextFormatFlags OlcumBicimi =
        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding;
    private const string DurdurulduNotu = "(yanıt durduruldu)";
    private const int EylemGecisiMs = 140;

    // Balonun içindeki parça kontrolleri, yukarıdan aşağı sırasıyla (metin kutuları ve kod kutuları).
    private readonly List<Control> _parcalar = new();
    private readonly string? _baslik;
    // Eylem butonları (soldan sağa); hangisinin o an gösterileceğine EylemUygunMu karar verir.
    private readonly List<AnimasyonluButon> _eylemler = new();
    private readonly KopyalaButonu? _kopyala;
    private readonly AnimasyonluButon? _ayrinti;
    private readonly AnimasyonluButon? _yenidenUret;
    private readonly AnimasyonluButon? _duzenle;
    private readonly AnimasyonluButon? _tekrarDene;
    private readonly AnimasyonluDeger _eylemGorunurlugu;
    private string _hamMetin = "";
    private int _sonEnFazlaGenislik = -1;
    private int _balonGenisligi;
    private int _balonYuksekligi;
    private bool _uzerinde;
    private bool _sonYanit;
    private bool _kodKartlari;
    private int? _seciliKodSirasi;
    private readonly GirisAnimasyonu _giris;
    private Rectangle _altYaziAlani;

    /// <summary>Balonun gösterdiği geçmiş mesajı; hata balonlarında ve canlı (akan) balonda null'dır.</summary>
    public Mesaj? Mesaj { get; }

    public BalonTuru Tur { get; }

    public OgeHizasi Hiza => Tur == BalonTuru.Kullanici ? OgeHizasi.Sag : OgeHizasi.Sol;

    /// <summary>Kullanıcı bu balondaki "Yeniden üret" butonuna tıkladı.</summary>
    public event EventHandler? YenidenUretIstendi;

    /// <summary>Kullanıcı kendi mesajındaki "Düzenle" butonuna tıkladı; değer mesajın metnidir.</summary>
    public event EventHandler<string>? DuzenleIstendi;

    /// <summary>Kullanıcı hata balonundaki "Tekrar dene" butonuna tıkladı.</summary>
    public event EventHandler? TekrarDeneIstendi;

    /// <summary>Kullanıcı bir kod kartına tıkladı; değer kartın sırasıdır (0'dan başlar).</summary>
    public event EventHandler<int>? KodAcIstendi;

    /// <param name="kodKartlari">Uzun kodlar kart olarak mı gösterilsin? (bkz. <see cref="KodKartlari"/>)</param>
    /// <param name="tekrarDenenebilir">Hata balonunda "Tekrar dene" butonu gösterilsin mi?</param>
    public MesajBalonu(BalonTuru tur, string metin, Mesaj? mesaj = null, string? baslik = null, bool kodKartlari = false,
        bool tekrarDenenebilir = false)
    {
        Tur = tur;
        Mesaj = mesaj;
        _baslik = baslik;
        _kodKartlari = kodKartlari && tur == BalonTuru.Asistan;

        // Kendi çizimimizi çift tamponla yapıyoruz ki yeniden boyutlandırmada titreme olmasın.
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        _eylemGorunurlugu = new AnimasyonluDeger(this, EylemGecisiMs, degisti: EylemleriBoya);

        // Eylemler yalnızca geçmişteki mesajlarda anlamlıdır (canlı, akan balonda yok).
        if (mesaj is not null && tur != BalonTuru.Hata)
        {
            // Balonun tamamı, Markdown işaretleriyle birlikte asıl hâliyle kopyalanır.
            _kopyala = (KopyalaButonu)EylemEkle(new KopyalaButonu(() => mesaj.Icerik,
                tur == BalonTuru.Asistan ? "Yanıtı kopyala (Markdown)" : "Mesajı kopyala"));
            if (tur == BalonTuru.Asistan)
            {
                if (mesaj.Istatistik is { } olcum)
                {
                    _ayrinti = EylemEkle(new AnimasyonluButon(ButonTuru.KucukSimge, simge: Simgeler.Bilgi));
                    Ipucu.Ayarla(_ayrinti, olcum.Ayrinti());
                    _ayrinti.AccessibleName = "Yanıt ayrıntıları";
                    _ayrinti.AccessibleDescription = olcum.Ayrinti();
                    // Klavyeyle veya tıklanarak da açılabilsin (ipucu yalnızca fare beklemesiyle çıkar).
                    _ayrinti.Click += (_, _) => Ipucu.Goster(_ayrinti, olcum.Ayrinti());
                }
                _yenidenUret = EylemEkle(new AnimasyonluButon(ButonTuru.KucukSimge, simge: Simgeler.Yenile));
                Ipucu.Ayarla(_yenidenUret, "Yeniden üret (/tekrar)");
                _yenidenUret.Click += (_, _) => YenidenUretIstendi?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                _duzenle = EylemEkle(new AnimasyonluButon(ButonTuru.KucukSimge, simge: Simgeler.Kalem));
                Ipucu.Ayarla(_duzenle, "Düzenle: metni mesaj kutusuna alır");
                _duzenle.Click += (_, _) => DuzenleIstendi?.Invoke(this, mesaj.Icerik);
            }
        }
        else if (tur == BalonTuru.Hata && tekrarDenenebilir)
        {
            _tekrarDene = EylemEkle(new AnimasyonluButon(ButonTuru.Ikincil, "Tekrar dene", Simgeler.Yenile) { Font = Tema.Kucuk });
            _tekrarDene.Size = new Size(TextRenderer.MeasureText("Tekrar dene", Tema.Kucuk).Width + Tema.Px(this, 40),
                Tema.Px(this, Tema.KucukButonBoyu));
            Ipucu.Ayarla(_tekrarDene, "Aynı isteği yeniden gönder");
            _tekrarDene.Click += (_, _) =>
            {
                // Tek seferlik: ikinci bir tıklama aynı isteği iki kez göndermesin.
                if (!_tekrarDene.Enabled) return;
                _tekrarDene.Enabled = false;
                TekrarDeneIstendi?.Invoke(this, EventArgs.Empty);
            };
        }

        // Fare balonun veya içindeki kontrollerin üzerine gelince eylemler görünür.
        FareyiIzle(this);
        _giris = new GirisAnimasyonu(this, bitti: EylemleriGuncelle);

        MetniGuncelle(metin);
        TemaUygula();
        EylemleriGuncelle();
    }

    /// <summary>
    /// Son asistan yanıtı mı? Öyleyse "Yeniden üret" gösterilir ve eylemler fare üzerinde
    /// olmasa da görünür kalır. Panel yanıt beklenirken bunu false yapar.
    /// </summary>
    public bool SonYanit
    {
        get => _sonYanit;
        set
        {
            if (_sonYanit == value) return;
            _sonYanit = value;
            EylemleriGuncelle();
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
        foreach (var eylem in _eylemler) eylem.TemaUygula(); // renklerini her çizimde Tema'dan okurlar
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
    /// Yanıtın ölçümlerinin tek satırlık özeti: "qwen2.5:3b · 142 token · 38 token/sn · 3,7 sn". Yalnızca ölçümü olan
    /// asistan mesajlarında vardır; ekranda kısaltılmadan "i" butonunun ipucunda (satır satır) gösterilir.
    /// </summary>
    internal string? IstatistikMetni => Tur == BalonTuru.Asistan ? Mesaj?.Istatistik?.Ozet() : null;

    /// <summary>Ölçüm ayrıntıları (ve diğer eylemler) şu an görünüyor mu? (testler için)</summary>
    internal bool IstatistikGorunuyor => _eylemGorunurlugu.Hedef > 0 && _ayrinti is not null;

    /// <summary>
    /// Eylem satırındaki soluk yazı: saat ve varsa tek bir kısa ölçüm ("02:17 · 38 token/sn"). Hiç kısaltılmaz;
    /// ölçümlerin tamamı "i" butonunun ipucundadır.
    /// </summary>
    internal string? AltYazi => Mesaj is null ? null : AltYaziOlustur(Mesaj.Zaman, Tur == BalonTuru.Asistan ? Mesaj.Istatistik : null);

    /// <summary>Saat ve kısa ölçümü birleştirir (arayüzden bağımsız; testlerde doğrudan denenir).</summary>
    internal static string AltYaziOlustur(DateTime zaman, YanitIstatistigi? olcum) =>
        olcum is null ? zaman.ToString("HH:mm") : $"{zaman:HH:mm} · {olcum.KisaOzet()}";

    /// <summary>Gösterilen eylem butonları (testler için).</summary>
    internal IReadOnlyList<AnimasyonluButon> Eylemler => _eylemler.Where(EylemUygunMu).ToList();

    /// <summary>Eylem satırının yüksekliği: buton boyu + üstte küçük bir boşluk. Satır yoksa 0.</summary>
    private int AltSatirYuksekligi => AltYazi is null && _eylemler.Count == 0 ? 0 : Tema.Px(this, Tema.KucukButonBoyu + Tema.Bosluk.XS + 2);
    private int AltSatirUstu => _balonYuksekligi + Tema.Px(this, Tema.Bosluk.XS);
    private int EylemAraligi => Tema.Px(this, 2);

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

        // Eylem satırı balondan geniş olabilir; kontrol ikisini de kapsar. Satırın yüksekliği her zaman ayrılır:
        // butonlar belirip kaybolurken balonun altındaki öğeler kaymaz.
        var kaplanan = AvatarPayi + _balonGenisligi;
        var sinir = Math.Max(kaplanan, enFazlaGenislik);
        Size = new Size(Math.Min(Math.Max(kaplanan, AltSatirGenisligi()), sinir), _balonYuksekligi + AltSatirYuksekligi);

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

    private int AltYaziGenisligi => AltYazi is null ? 0 : TextRenderer.MeasureText(AltYazi, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Width;

    /// <summary>Alt yazının kenardan ve butonlardan uzaklığı.</summary>
    private int AltYaziPayi => Tema.Px(this, Tema.Bosluk.S);

    /// <summary>Eylem satırının toplam genişliği: alt yazı + (gösterilebilecek) bütün butonlar.</summary>
    private int AltSatirGenisligi()
    {
        var butonlar = _eylemler.Where(EylemUygunMu).Sum(b => b.Width + EylemAraligi);
        return AvatarPayi + Tema.Px(this, Tema.Bosluk.XS) + AltYaziGenisligi + AltYaziPayi + butonlar;
    }

    /// <summary>
    /// Asistan ve hata balonunda: soldan alt yazı, sonra butonlar. Kullanıcı balonunda (sağa yaslı) ayna görüntüsü:
    /// sağ kenarda alt yazı, solunda butonlar. Butonlar ve yazı aynı dikey merkezde durur.
    /// </summary>
    private void AltSatiriYerlestir()
    {
        var ust = AltSatirUstu;
        var satirYuksekligi = Tema.Px(this, Tema.KucukButonBoyu);
        var yaziGenisligi = AltYaziGenisligi;
        var butonlar = _eylemler.Where(EylemUygunMu).ToList();
        if (Hiza == OgeHizasi.Sag)
        {
            var yaziX = Width - Tema.Px(this, Tema.Bosluk.XS) - yaziGenisligi;
            _altYaziAlani = new Rectangle(yaziX, ust, yaziGenisligi, satirYuksekligi);
            var x = yaziX - (yaziGenisligi > 0 ? AltYaziPayi : 0);
            for (var i = butonlar.Count - 1; i >= 0; i--)
            {
                x -= butonlar[i].Width;
                butonlar[i].Location = new Point(x, ust);
                x -= EylemAraligi;
            }
            return;
        }

        var solX = BalonX + Tema.Px(this, Tema.Bosluk.XS);
        _altYaziAlani = new Rectangle(solX, ust, yaziGenisligi, satirYuksekligi);
        // Hata balonunda saat yok; "Tekrar dene" balonun hizasından başlar.
        var bx = solX + (yaziGenisligi > 0 ? yaziGenisligi + AltYaziPayi : -Tema.Px(this, Tema.Bosluk.XS));
        foreach (var buton in butonlar)
        {
            buton.Location = new Point(bx, ust);
            bx += buton.Width + EylemAraligi;
        }
    }

    private AnimasyonluButon EylemEkle(AnimasyonluButon buton)
    {
        buton.Visible = false;
        buton.Opaklik = 0;
        // Ekran okuyucu ve klavye: butonlar Tab ile gezilebilir; odak alan buton satırı görünür tutar.
        buton.GotFocus += (_, _) => EylemleriGuncelle();
        buton.LostFocus += (_, _) => EylemleriGuncelle();
        _eylemler.Add(buton);
        Controls.Add(buton);
        FareyiIzle(buton);
        return buton;
    }

    /// <summary>Buton bu balonda şu an gösterilebilir mi? (Yeniden üret yalnızca son yanıtta.)</summary>
    private bool EylemUygunMu(AnimasyonluButon buton) => buton != _yenidenUret || _sonYanit;

    /// <summary>Kontrolün ve içindeki tüm kontrollerin fare giriş/çıkışını izler (eylemleri göstermek için).</summary>
    private void FareyiIzle(Control kontrol)
    {
        kontrol.MouseEnter += (_, _) => UzerindeAyarla(true);
        kontrol.MouseLeave += (_, _) => FareCiktiMiDenetle();
        if (kontrol == this) return;
        foreach (Control alt in kontrol.Controls) FareyiIzle(alt);
    }

    /// <summary>Eylemlerin görünmesi gerekip gerekmediğini hesaplar ve görünürlüğü o yöne canlandırır.</summary>
    private void EylemleriGuncelle()
    {
        if (_eylemler.Count == 0) return;
        // Giriş animasyonu sürerken eylemler gizli kalır; yoksa kayan görüntünün üstünde bir an belirirler.
        var animasyonSuruyor = _giris is not null && _giris.Suruyor;
        var odakta = _eylemler.Any(b => b.Focused);
        var goster = _tekrarDene is not null || odakta || (!animasyonSuruyor && (_uzerinde || _sonYanit));
        if (goster) EylemleriBoya(); // görünür yapılacak butonlar hemen yerleşsin (Yeniden üret sonradan eklenebilir)
        AltSatiriYerlestir();
        _eylemGorunurlugu.Hedefle(goster ? 1 : 0);
        EylemleriBoya();
    }

    /// <summary>Görünürlük değeri değiştikçe butonları soldurur/belirtir; tamamen sönen buton gizlenir (Tab'da atlanır).</summary>
    private void EylemleriBoya()
    {
        var deger = _eylemGorunurlugu.Deger;
        var hedef = _eylemGorunurlugu.Hedef;
        foreach (var buton in _eylemler)
        {
            var uygun = EylemUygunMu(buton);
            buton.Opaklik = uygun ? deger : 0;
            buton.Visible = uygun && (deger > 0 || hedef > 0);
        }
    }

    private void UzerindeAyarla(bool uzerinde)
    {
        if (_uzerinde == uzerinde) return;
        _uzerinde = uzerinde;
        EylemleriGuncelle();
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

        if (AltYazi is { } altYazi)
        {
            TextRenderer.DrawText(g, altYazi, Tema.CokKucuk, _altYaziAlani, Tema.Soluk,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        // Asistan balonunun solunda logolu küçük simge: yanıtın modelden geldiğini görsel olarak ayırır.
        if (AvatarPayi > 0) UygulamaLogosu.AvatarCiz(g, this);
    }
}

using System.Globalization;
using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI.Controls;

namespace Chatbot.UI.Dialogs;

/// <summary>Ayarlar penceresinin bölümleri; soldaki listede bu sırayla görünür.</summary>
internal enum AyarBolumu
{
    Baglanti,
    ModelVeYanitlar,
    Gorunum,
    Roller,
    VerilerVeGizlilik,
    Hakkinda
}

/// <summary>
/// Ayarlar penceresi. Solda bölüm listesi (<see cref="GezintiMenusu"/>), sağda seçili bölümün kaydırılabilir sayfası,
/// altta Tamam / İptal / Varsayılanlara dön. Sayfalar AyarlarFormu.Bolumler.cs dosyasında kurulur.
/// <para>
/// Değişiklikler bir kopya üzerinde yapılır; Tamam'a basılınca <see cref="Sonuc"/> dolar, İptal'de asıl ayarlar hiç
/// değişmez. Tek istisna temadır: seçilen tema pencere açıkken hemen önizlenir (<see cref="TemaOnizle"/>) ve İptal'de
/// eski temaya dönülür. API anahtarı ve "Tüm sohbetleri sil" gibi dosya işlemleri de Tamam'ı beklemeden hemen yapılır.
/// </para>
/// </summary>
internal sealed partial class AyarlarFormu : Form
{
    /// <summary>Oturum boyunca en son açık bırakılan bölüm; pencere yeniden açılınca oradan devam edilir.</summary>
    private static AyarBolumu _sonBolum = AyarBolumu.Baglanti;

    private readonly Ayarlar _ayarlar;
    private readonly IReadOnlyList<string> _modeller;
    private readonly UygulamaKlasoru _klasor;
    private readonly bool _baslangictaKoyu;
    private readonly CancellationTokenSource _kapanis = new();
    private readonly ToolTip _ipucu = new();

    private readonly GezintiMenusu _menu = new();
    private readonly Panel _icerik = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<AyarBolumu, AyarSayfasi> _sayfalar = new();
    private readonly AnimasyonluButon _tamam = new(ButonTuru.Birincil, "Tamam");
    private readonly AnimasyonluButon _iptal = new(ButonTuru.Ikincil, "İptal") { DialogResult = DialogResult.Cancel };
    private readonly AnimasyonluButon _varsayilan = new(ButonTuru.Ikincil, "Varsayılanlara dön", Simgeler.Yenile);

    /// <param name="ayarlar">Şu anki ayarlar; pencere bir kopyasını düzenler.</param>
    /// <param name="modeller">"Varsayılan model" listesinde gösterilecek modeller (ana penceredeki liste).</param>
    /// <param name="klasor">Sohbetlerin ve ayarların klasörü; verilmezse gerçek %AppData% klasörü.</param>
    public AyarlarFormu(Ayarlar ayarlar, IReadOnlyList<string>? modeller = null, UygulamaKlasoru? klasor = null)
    {
        _ayarlar = ayarlar.Kopya();
        _modeller = modeller ?? Array.Empty<string>();
        _klasor = klasor ?? new UygulamaKlasoru();
        _baslangictaKoyu = Tema.Koyu;
        OnayIste = (soru, baslik) => MessageBox.Show(this, soru, baslik, MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        Text = "Ayarlar";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowIcon = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        Font = Tema.Govde;
        ClientSize = new Size(Px(900), Px(640));
        MinimumSize = new Size(Px(700), Px(500));

        ArayuzuKur();
        DegerleriYukle();
        Tema.Rol(this, TemaRolu.Yuzey);
        Tema.AgacaUygula(this);
        BolumAc(_sonBolum);
    }

    /// <summary>Tamam'a basıldıysa yeni ayarlar; aksi hâlde null.</summary>
    public Ayarlar? Sonuc { get; private set; }

    /// <summary>Pencere açılınca "Roller" bölümü açılıp özel talimat kutusuna odaklanılsın mı?</summary>
    public bool TalimataOdaklan { get; set; }

    /// <summary>Tema seçimi değişince çağrılır (true = koyu); ana pencere temayı hemen önizler.</summary>
    public Action<bool>? TemaOnizle { get; set; }

    /// <summary>"Tüm sohbetleri sil" onaylanınca çağrılır; silinen sayıyı döndürür. Ana pencere açık sohbeti de sıfırlar.</summary>
    public Func<int>? TumSohbetleriSil { get; set; }

    /// <summary>Onay sorusu (Evet/Hayır). Otomatik denemelerde pencere açılmasın diye değiştirilebilir.</summary>
    internal Func<string, string, bool> OnayIste { get; set; }

    /// <summary>Şu an açık olan bölüm.</summary>
    internal AyarBolumu AcikBolum => (AyarBolumu)_menu.Secili;

    private int Px(float deger) => Tema.Px(this, deger);

    // ---------------------------------------------------------------- Çerçeve: sol menü, içerik, alt çubuk

    private void ArayuzuKur()
    {
        var sol = new Panel { Dock = DockStyle.Left, Width = Px(236), Padding = new Padding(Px(12), Px(20), Px(12), Px(12)) };
        Tema.Rol(sol, TemaRolu.YanPanel);
        var baslik = new Label { Text = "Ayarlar", Font = Tema.Baslik, AutoSize = true, Location = new Point(Px(18), Px(18)) };
        _menu.Location = new Point(Px(12), Px(64));
        _menu.Width = sol.Width - Px(24);
        _menu.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Tema.Rol(_menu, TemaRolu.YanPanel);
        _menu.Ekle(Simgeler.Baglanti, "Bağlantı");
        _menu.Ekle(Simgeler.Model, "Model ve yanıtlar");
        _menu.Ekle(Simgeler.Gorunum, "Görünüm");
        _menu.Ekle(Simgeler.Kisi, "Roller");
        _menu.Ekle(Simgeler.Kalkan, "Veriler ve gizlilik");
        _menu.Ekle(Simgeler.Bilgi, "Hakkında");
        _menu.SeciliDegisti += (_, _) => SayfayiGoster((AyarBolumu)_menu.Secili);
        sol.Controls.Add(_menu);
        sol.Controls.Add(baslik);

        _sayfalar[AyarBolumu.Baglanti] = BaglantiSayfasi();
        _sayfalar[AyarBolumu.ModelVeYanitlar] = ModelSayfasi();
        _sayfalar[AyarBolumu.Gorunum] = GorunumSayfasi();
        _sayfalar[AyarBolumu.Roller] = RollerSayfasi();
        _sayfalar[AyarBolumu.VerilerVeGizlilik] = VerilerSayfasi();
        _sayfalar[AyarBolumu.Hakkinda] = HakkindaSayfasi();
        foreach (var sayfa in _sayfalar.Values)
        {
            sayfa.Visible = false;
            _icerik.Controls.Add(sayfa);
        }

        // Dock sırası: önce Fill olan içerik, sonra sol menü ve alt çubuk eklenir.
        Controls.Add(_icerik);
        Controls.Add(Tema.Rol(new Panel { Dock = DockStyle.Left, Width = 1 }, TemaRolu.Cizgi));
        Controls.Add(sol);
        Controls.Add(AltCubukOlustur());
    }

    /// <summary>
    /// Alt çubuk: solda "Varsayılanlara dön", sağda birincil "Tamam" ve ikincil "İptal". Butonlar sağ kenara
    /// yaslı kalsın diye sağdan sola dizen bir FlowLayoutPanel kullanılır; pencere büyüyünce yerleri korunur.
    /// </summary>
    private Control AltCubukOlustur()
    {
        var cubuk = new Panel { Dock = DockStyle.Bottom, Height = Px(64), Padding = new Padding(Px(20), Px(14), Px(20), Px(14)) };
        Tema.Rol(cubuk, TemaRolu.Yuzey);

        var sag = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false };
        _tamam.Size = _iptal.Size = new Size(Px(104), Px(36));
        _iptal.Margin = Padding.Empty;
        _tamam.Margin = new Padding(0, 0, Px(Tema.Bosluk.S), 0);
        sag.Controls.Add(_iptal);
        sag.Controls.Add(_tamam);

        _varsayilan.Size = new Size(Px(178), Px(36));
        _varsayilan.Font = Tema.Kucuk;
        _varsayilan.Dock = DockStyle.Left;
        _ipucu.SetToolTip(_varsayilan, "Bağlantı, yanıt ve görünüm ayarlarını ilk hâline getirir (özel talimat ve API anahtarı korunur).");

        cubuk.Controls.Add(sag);
        cubuk.Controls.Add(_varsayilan);
        cubuk.Controls.Add(Tema.Rol(new Panel { Dock = DockStyle.Top, Height = 1 }, TemaRolu.Cizgi));
        cubuk.Padding = cubuk.Padding with { Top = Px(13) };

        _tamam.Click += (_, _) => Onayla();
        _varsayilan.Click += (_, _) => VarsayilanlaraDon();
        AcceptButton = _tamam;
        CancelButton = _iptal;
        return cubuk;
    }

    /// <summary>Bölümü açar (menüde seçer); sayfa değişimi <see cref="SayfayiGoster"/>'de yapılır.</summary>
    internal void BolumAc(AyarBolumu bolum)
    {
        if (_menu.Secili == (int)bolum) SayfayiGoster(bolum);
        else _menu.Secili = (int)bolum;
    }

    private void SayfayiGoster(AyarBolumu bolum)
    {
        _icerik.SuspendLayout();
        foreach (var (ad, sayfa) in _sayfalar) sayfa.Visible = ad == bolum;
        _icerik.ResumeLayout(true);
        _sonBolum = bolum;
        if (bolum == AyarBolumu.ModelVeYanitlar) ModelBilgisiniYukle();
        if (bolum == AyarBolumu.VerilerVeGizlilik) SohbetSayisiniGuncelle();
    }

    // ---------------------------------------------------------------- Değerler

    private void DegerleriYukle()
    {
        _ollamaKarti.Checked = _ayarlar.SaglayiciTuru == SaglayiciTuru.Ollama;
        _bulutKarti.Checked = _ayarlar.SaglayiciTuru == SaglayiciTuru.Bulut;
        _ollamaAdresi.Text = _ayarlar.OllamaAdresi;
        _bulutAdresi.Text = _ayarlar.BulutAdresi;
        _sicaklik.Deger = (int)Math.Round(Math.Clamp(_ayarlar.Sicaklik, Ayarlar.EnDusukSicaklik, Ayarlar.EnYuksekSicaklik) * 10);
        _baglamSiniri.Value = Math.Clamp(_ayarlar.BaglamMesajSiniri, Ayarlar.EnAzBaglamMesaji, Ayarlar.EnFazlaBaglamMesaji);
        _akis.Checked = _ayarlar.AkisAcik;
        _kodPaneli.Checked = _ayarlar.KodPaneliKullan;
        _ozelTalimat.Text = _ayarlar.OzelTalimat;
        var tema = _ayarlar.TemaModu ?? TemaModu.Acik;
        _acikKarti.Checked = tema == TemaModu.Acik;
        _koyuKarti.Checked = tema == TemaModu.Koyu;
        _sistemKarti.Checked = tema == TemaModu.Sistem;
        var model = _modeller.FirstOrDefault(m => m == _ayarlar.SonModel);
        if (model is not null) _varsayilanModel.SelectedItem = model;
        else if (_varsayilanModel.Items.Count > 0) _varsayilanModel.SelectedIndex = 0;
        _anahtarKaydet.Enabled = false;

        SicaklikYazisiniGuncelle();
        SaglayiciGruplariniGuncelle();
        AnahtarBilgisiniGuncelle();
        TalimatSayaciniGuncelle();
        AdresleriDogrula();
    }

    private TemaModu SeciliTemaModu =>
        _koyuKarti.Checked ? TemaModu.Koyu : _sistemKarti.Checked ? TemaModu.Sistem : TemaModu.Acik;

    /// <summary>Penceredeki değerlerden yeni bir ayar nesnesi üretir; adres geçersizse null ve açıklama döner.</summary>
    private (Ayarlar? ayarlar, string? sorun) FormdanOku()
    {
        var yeni = _ayarlar.Kopya();
        yeni.SaglayiciTuru = _bulutKarti.Checked ? SaglayiciTuru.Bulut : SaglayiciTuru.Ollama;
        yeni.OllamaAdresi = _ollamaAdresi.Text.Trim();
        yeni.BulutAdresi = _bulutAdresi.Text.Trim();
        yeni.Sicaklik = _sicaklik.Deger / 10.0;
        yeni.BaglamMesajSiniri = (int)_baglamSiniri.Value;
        yeni.AkisAcik = _akis.Checked;
        yeni.KodPaneliKullan = _kodPaneli.Checked;
        yeni.OzelTalimat = _ozelTalimat.Text.Trim();
        yeni.TemaModu = SeciliTemaModu;
        yeni.KoyuTema = yeni.KoyuMu(SistemTemasi.KoyuMu());
        if (_varsayilanModel.SelectedItem is string model) yeni.SonModel = model;

        // Dogrula() geçersiz adresi sessizce varsayılana çevirirdi; kullanıcıya açıkça söylemek daha iyi.
        if (AdresSorunu(yeni.OllamaAdresi, "http://localhost:11434") is { } ollamaSorunu) return (null, "Ollama adresi: " + ollamaSorunu);
        if (AdresSorunu(yeni.BulutAdresi, "https://api.groq.com/openai/v1") is { } bulutSorunu) return (null, "Bulut adresi: " + bulutSorunu);
        yeni.Dogrula();
        return (yeni, null);
    }

    /// <summary>Adres geçerli bir http(s) adresi değilse kısa bir açıklama, geçerliyse null.</summary>
    internal static string? AdresSorunu(string adres, string ornek)
    {
        if (string.IsNullOrWhiteSpace(adres)) return $"adres boş olamaz (ör. {ornek}).";
        if (!Uri.TryCreate(adres.Trim(), UriKind.Absolute, out var uri)) return $"geçerli bir adres değil (ör. {ornek}).";
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return "adres http:// veya https:// ile başlamalı.";
        return null;
    }

    /// <summary>
    /// Adres kutularını denetler: hatalı adresin altına kırmızı açıklama yazar ve Tamam'ı pasifleştirir.
    /// Her tuş vuruşunda çağrılır; böylece kullanıcı hatayı yazarken görür.
    /// </summary>
    private bool AdresleriDogrula()
    {
        var ollama = AdresSorunu(_ollamaAdresi.Text, "http://localhost:11434");
        var bulut = AdresSorunu(_bulutAdresi.Text, "https://api.groq.com/openai/v1");
        IpucuYaz(_ollamaAdresSatiri, ollama is null ? OllamaAdresNotu(_ollamaAdresi.Text) : "⚠ " + char.ToUpper(ollama[0]) + ollama[1..], ollama is null ? null : Tema.Tehlike);
        IpucuYaz(_bulutAdresSatiri, bulut is null ? null : "⚠ " + char.ToUpper(bulut[0]) + bulut[1..], bulut is null ? null : Tema.Tehlike);
        var gecerli = ollama is null && bulut is null;
        _tamam.Enabled = gecerli;
        _sina.Enabled = gecerli && !_sinaniyor;
        return gecerli;
    }

    /// <summary>Geçerli Ollama adresinin altındaki bilgi: localhost'un ne demek olduğu.</summary>
    private static string OllamaAdresNotu(string adres) => BaglantiDenetleyici.YerelAdresMi(adres.Trim())
        ? "\"localhost\" (127.0.0.1) bu bilgisayar demektir: istekler internete çıkmaz, model burada çalışır."
        : "Bu adres başka bir bilgisayardaki Ollama'yı gösteriyor; o bilgisayarın açık olması gerekir.";

    private static void IpucuYaz(AyarSatiri satir, string? metin, Color? renk)
    {
        satir.Ipucu = metin;
        satir.IpucuRengi = renk;
    }

    private void Onayla()
    {
        var (yeni, sorun) = FormdanOku();
        if (yeni is null)
        {
            BolumAc(AyarBolumu.Baglanti);
            SinamaSonucuYaz(sorun!, Tema.Tehlike);
            return;
        }
        Sonuc = yeni;
        DialogResult = DialogResult.OK;
    }

    /// <summary>
    /// Bağlantı, yanıt ve görünüm ayarlarını ilk hâline getirir (onay istenir). Kullanıcının kendi yazdığı
    /// özel talimat ve kayıtlı API anahtarı silinmez. Değişiklik yine Tamam'a basılınca kalıcı olur.
    /// </summary>
    internal void VarsayilanlaraDon()
    {
        if (!OnayIste("Bağlantı, yanıt ve görünüm ayarları varsayılan değerlerine dönecek. Özel talimat ve API anahtarı korunur. Devam edilsin mi?",
                "Varsayılanlara dön")) return;
        var varsayilan = new Ayarlar();
        varsayilan.Dogrula();
        _ollamaKarti.Checked = true;
        _ollamaAdresi.Text = varsayilan.OllamaAdresi;
        _bulutAdresi.Text = varsayilan.BulutAdresi;
        _sicaklik.Deger = (int)Math.Round(varsayilan.Sicaklik * 10);
        _baglamSiniri.Value = varsayilan.BaglamMesajSiniri;
        _akis.Checked = varsayilan.AkisAcik;
        _kodPaneli.Checked = varsayilan.KodPaneliKullan;
        _acikKarti.Checked = true;
    }

    // ---------------------------------------------------------------- Tema önizleme

    /// <summary>Tema kartlarından biri seçilince temayı hem bu pencereye hem de (önizleme olarak) ana pencereye uygular.</summary>
    private void TemaSecimiDegisti()
    {
        var koyu = new Ayarlar { TemaModu = SeciliTemaModu }.KoyuMu(SistemTemasi.KoyuMu());
        _sistemKarti.Aciklama = $"Windows ayarını izler (şu an {(SistemTemasi.KoyuMu() ? "koyu" : "açık")})";
        _sistemKarti.Invalidate();
        TemayiUygula(koyu);
    }

    private void TemayiUygula(bool koyu)
    {
        if (Tema.Koyu == koyu) return;
        Tema.Koyu = koyu;
        SuspendLayout();
        Tema.AgacaUygula(this);
        ResumeLayout(true);
        Tema.BaslikCubugunuAyarla(this);
        TemaOnizle?.Invoke(koyu);
    }

    // ---------------------------------------------------------------- Pencere olayları

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.BaslikCubugunuAyarla(this);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (TalimataOdaklan)
        {
            BolumAc(AyarBolumu.Roller);
            _ozelTalimat.Focus();
        }
        else
        {
            _menu.Focus();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Süren bağlantı denemesi varsa iptal edilir.
        _kapanis.Cancel();
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        // İptal edildiyse (veya pencere kapatıldıysa) önizlenen tema geri alınır.
        if (DialogResult != DialogResult.OK && Tema.Koyu != _baslangictaKoyu)
        {
            Tema.Koyu = _baslangictaKoyu;
            TemaOnizle?.Invoke(_baslangictaKoyu);
        }
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _kapanis.Dispose();
            _ipucu.Dispose();
        }
        base.Dispose(disposing);
    }

    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");
}

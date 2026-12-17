using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI.Controls;

namespace Chatbot.UI;

/// <summary>
/// Ana pencere: üstte araç çubuğu (bağlantı durumu, rol ve model seçimi), solda kayıtlı sohbetler,
/// ortada sohbet alanı, altta mesaj kutusu, sağda (yanıtta uzun kod varsa) kod paneli. Sohbet mantığı servislerdedir; form kullanıcı
/// etkileşimini servislere iletir ve sonucu ekrana yansıtır.
/// Sınıf okunabilir kalsın diye "partial" ile dosyalara bölünmüştür:
/// MainForm.cs (kurulum, kısayollar, durum), MainForm.Gonderim.cs (mesaj gönderme, akış, durdurma),
/// MainForm.Komutlar.cs (/komutlar), MainForm.Sohbetler.cs (sol panel işlemleri),
/// MainForm.Ayarlar.cs (sağlayıcı, modeller, rol, tema, ayarlar penceresi),
/// MainForm.KodPaneli.cs (uzun kodların gösterildiği sağdaki kod paneli).
/// </summary>
public sealed partial class MainForm : Form, IBildirimAlani
{
    private const string TercihEdilenModel = "qwen2.5:3b";

    private readonly UygulamaKlasoru _klasor;
    private readonly AyarDeposu _ayarDeposu;
    private readonly ChatServisi _servis;
    private readonly SohbetOturumu _oturum;
    private Ayarlar _ayarlar;
    private ILlmSaglayici _saglayici;

    // Form kapanırken süren tüm istekleri iptal etmek için.
    private readonly CancellationTokenSource _kapanis = new();

    private readonly SohbetPaneli _sohbet = new() { Dock = DockStyle.Fill };
    private readonly SohbetListesi _liste = new();
    private readonly GirdiAlani _girdi = new();
    private readonly BaglantiGostergesi _durum = new();
    private readonly Label _baslik = new() { Text = "Sohbet Asistanı", AutoSize = true };
    private readonly UygulamaLogosu _logo = new();
    private readonly SeciciButonu _personaSecici = new("Rol seç") { MenuGenisligi = 380 };
    private readonly SeciciButonu _modelSecici = new("Model seç") { MenuGenisligi = 340, BosMetin = "Model yok" };
    private readonly AnimasyonluButon _panelButonu = new(ButonTuru.Simge, simge: Simgeler.Menu);
    private readonly AnimasyonluButon _yenile = new(ButonTuru.Simge, simge: Simgeler.Yenile);
    private readonly AnimasyonluButon _temizle = new(ButonTuru.Simge, simge: Simgeler.Sil);
    private readonly AnimasyonluButon _ayarlarButonu = new(ButonTuru.Simge, simge: Simgeler.Ayarlar);
    private readonly ToolTip _ipucu = new();

    /// <summary>
    /// Onay sorusu (Evet/Hayır). Varsayılanı MessageBox'tır; otomatik denemelerde pencere açılmasın diye değiştirilebilir.
    /// </summary>
    internal Func<string, string, bool> OnayIste { get; set; }

    public MainForm() : this(new UygulamaKlasoru())
    {
    }

    /// <param name="klasor">Ayarların ve sohbetlerin klasörü; denemelerde geçici bir klasör verilebilir.</param>
    internal MainForm(UygulamaKlasoru klasor)
    {
        _klasor = klasor;
        _ayarDeposu = new AyarDeposu(klasor);
        _ayarlar = _ayarDeposu.Yukle();
        Tema.Koyu = _ayarlar.KoyuMu(SistemTemasi.KoyuMu());

        _saglayici = SaglayiciOlustur();
        var persona = PersonaKatalogu.Bul(_ayarlar.SonPersonaId, _ayarlar.OzelTalimat);
        _servis = new ChatServisi(_saglayici, model: "", persona.SistemTalimati)
        {
            Sicaklik = _ayarlar.Sicaklik,
            BaglamMesajSiniri = _ayarlar.BaglamMesajSiniri
        };
        _oturum = new SohbetOturumu(_servis, new SohbetDeposu(klasor)) { PersonaId = persona.Id };
        OnayIste = (soru, baslik) => MessageBox.Show(this, soru, baslik, MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        Text = "Sohbet Asistanı";
        // Ölçüler Tema.Px ile elle ölçeklendiği için WinForms'un otomatik ölçeklemesi kapatılır.
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(Px(600), Px(440));
        StartPosition = FormStartPosition.CenterScreen;
        Font = Tema.Govde;
        Tema.Rol(this, TemaRolu.SohbetZemin);
        if (_ayarlar.PencereGenisligi is { } genislik && _ayarlar.PencereYuksekligi is { } yukseklik)
            Size = new Size(genislik, yukseklik);
        else
            ClientSize = new Size(Px(1100), Px(720));

        ArayuzuKur();
        OlaylariBagla();
        KodPaneliniBagla();
        PersonaSecicisiniDoldur(persona.Id);
        SohbetListesiniYenile();
        BosAciklamayiGuncelle();
        // Dar pencerede sohbet alanına yer kalsın diye sol panel kapalı başlar.
        _liste.AcikAyarla(ClientSize.Width >= Px(820), animasyonlu: false);
        Tema.AgacaUygula(this);
        KontrolleriGuncelle();
        ActiveControl = _girdi.Kutu; // Pencere açılınca doğrudan yazmaya başlanabilsin.
    }

    private int Px(float deger) => Tema.Px(this, deger);

    // ---------------------------------------------------------------- Arayüz kurulumu

    private void ArayuzuKur()
    {
        // Sağ taraf: sohbet alanı ve altında mesaj kutusu.
        var sag = new Panel { Dock = DockStyle.Fill };
        sag.Controls.Add(_sohbet);
        sag.Controls.Add(AyiriciCizgi(DockStyle.Bottom));
        sag.Controls.Add(_girdi);

        // Dock sırası: Controls dizisinde sonda olan önce yerleşir. Bu yüzden Fill olan
        // alan ilk eklenir; üst çubuk en son eklenir ve tüm genişliği kaplar. Kod paneli sağda,
        // sohbet alanı ile mesaj kutusunun ikisinin de yanında durur.
        Controls.Add(sag);
        Controls.Add(_kodPaneli);
        Controls.Add(_liste);
        Controls.Add(AyiriciCizgi(DockStyle.Top));
        Controls.Add(UstCubukOlustur());
    }

    private Control UstCubukOlustur()
    {
        var cubuk = new Panel
        {
            Dock = DockStyle.Top,
            Height = Px(64),
            Padding = new Padding(Px(10), Px(8), Px(14), Px(8))
        };
        Tema.Rol(cubuk, TemaRolu.Yuzey);

        _baslik.Font = Tema.Baslik;
        _baslik.Anchor = AnchorStyles.Left;
        _baslik.Margin = new Padding(Px(8), 0, Px(12), Px(1));
        _logo.Anchor = AnchorStyles.Left;
        _logo.Margin = new Padding(Px(6), 0, 0, 0);
        _durum.Anchor = AnchorStyles.Left;
        _durum.Margin = Padding.Empty;

        _personaSecici.Anchor = _modelSecici.Anchor = AnchorStyles.Left;
        _personaSecici.Margin = new Padding(Px(Tema.Bosluk.M), 0, Px(Tema.Bosluk.S), 0);
        _modelSecici.Margin = new Padding(0, 0, Px(Tema.Bosluk.S), 0);

        _panelButonu.Anchor = AnchorStyles.Left;
        _ipucu.SetToolTip(_modelSecici, "Yanıt üretecek model (Tab ile odaklanıp Enter'a basarak da açılır)");
        SimgeIpucu(_panelButonu, "Sohbetler panelini aç/kapat", "Ctrl+B");
        SimgeIpucu(_yenile, "Bağlantıyı ve model listesini yeniden denetle", "F5");
        SimgeIpucu(_temizle, "Bu sohbetin mesajlarını sil", "Ctrl+L");
        SimgeIpucu(_ayarlarButonu, "Ayarlar: sağlayıcı, API anahtarı, sıcaklık, tema", "Ctrl+,");

        // Sıra: ☰ · logo · başlık · bağlantı hapı · (boşluk) · rol · model · butonlar.
        // Boşluk sütunu kalan yeri doldurur; diğerleri içerikleri kadar yer kaplar.
        var bosluk = new Panel { Margin = Padding.Empty, Width = 0 };
        var dizi = new Control[] { _panelButonu, _logo, _baslik, _durum, bosluk, _personaSecici, _modelSecici, _yenile, _temizle, _ayarlarButonu };
        var tablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = dizi.Length, RowCount = 1 };
        for (var i = 0; i < dizi.Length; i++)
        {
            tablo.ColumnStyles.Add(dizi[i] == bosluk ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize));
            if (dizi[i] is AnimasyonluButon buton)
            {
                buton.Anchor = AnchorStyles.Left;
                buton.Margin = new Padding(Px(2), 0, Px(2), 0);
            }
            tablo.Controls.Add(dizi[i], i, 0);
        }
        tablo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        cubuk.Controls.Add(tablo);
        return cubuk;
    }

    /// <summary>
    /// Yalnızca simgeden oluşan butona ipucu (fare üzerine gelince) ve ekran okuyucu için ad verir;
    /// ipucunda kısayol da yazar: "Ayarlar (Ctrl+,)".
    /// </summary>
    private void SimgeIpucu(Control buton, string aciklama, string kisayol)
    {
        _ipucu.SetToolTip(buton, $"{aciklama} ({kisayol})");
        buton.AccessibleName = aciklama;
    }

    private static Panel AyiriciCizgi(DockStyle yer) => Tema.Rol(new Panel { Dock = yer, Height = 1 }, TemaRolu.Cizgi);

    // ---------------------------------------------------------------- Olaylar

    private void OlaylariBagla()
    {
        // Servis geçmiş değişince haber verir; balonları geçmişle eşitleriz.
        _servis.GecmisDegisti += (_, _) => UiDe(GecmisDegisti);
        _akisZamanlayici.Tick += AkisZamanlayici_Tick;

        Shown += (_, _) => Calistir(ModelleriYukleAsync);
        // "Sistem" teması seçiliyse Windows'un açık/koyu ayarı değişince uygulama da değişir.
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += SistemAyariDegisti;
        SizeChanged += (_, _) =>
        {
            DarPencereyeUyumla();
            KodPaneliGenisliginiUyarla();
        };
        Layout += (_, _) => DarPencereyeUyumla();

        _panelButonu.Click += (_, _) => Calistir(PaneliAcKapat);
        _yenile.Click += (_, _) => Calistir(ModelleriYukleAsync);
        _durum.Click += (_, _) => Calistir(BaglantiKartiniAc);
        _temizle.Click += (_, _) => Calistir(SohbetiTemizle);
        _ayarlarButonu.Click += (_, _) => Calistir(() => AyarlariAc());
        _modelSecici.Secildi += (_, oge) => Calistir(() => ModelSec(oge.Id, kaydet: true));
        _modelSecici.EylemSecildi += (_, oge) => Calistir(() => MenuEylemi(oge.Id));
        _modelSecici.MenuKapandi += (_, klavyeyle) => SeciciKapandi(klavyeyle);
        _personaSecici.Secildi += (_, oge) => Calistir(() => PersonaSecildi(oge.Id));
        _personaSecici.EylemSecildi += (_, oge) => Calistir(() => MenuEylemi(oge.Id));
        _personaSecici.MenuKapandi += (_, klavyeyle) => SeciciKapandi(klavyeyle);

        _girdi.GonderIstendi += (_, _) => Calistir(GirdiyiIsleAsync);
        _girdi.DurdurIstendi += (_, _) => Calistir(Durdur);
        _sohbet.YenidenUretIstendi += (_, _) => Calistir(YenidenUretAsync);
        _sohbet.OneriSecildi += (_, oneri) => Calistir(() => MetniKutuyaAl(oneri.Metin));
        _sohbet.DuzenleIstendi += (_, metin) => Calistir(() => MetniKutuyaAl(metin));

        _liste.YeniIstendi += (_, _) => Calistir(YeniSohbet);
        _liste.AcIstendi += (_, id) => Calistir(() => SohbetiAc(id));
        _liste.YenidenAdlandirIstendi += (_, id) => Calistir(() => SohbetiYenidenAdlandir(id));
        _liste.MarkdownIstendi += (_, id) => Calistir(() => SohbetiDisaAktar(id, markdown: true));
        _liste.JsonIstendi += (_, id) => Calistir(() => SohbetiDisaAktar(id, markdown: false));
        _liste.SilIstendi += (_, id) => Calistir(() => SohbetiSil(id));
        _liste.IceAktarIstendi += (_, _) => Calistir(SohbetIceAktar);
        _liste.AramaDegisti += (_, _) => Calistir(SohbetListesiniYenile);
    }

    private void GecmisDegisti()
    {
        // Yanıt bittiyse bekleyen akış parçası artık gösterilmemeli; kalıcı balon geliyor.
        if (!_servis.Mesgul) _bekleyenMetin = null;
        _sohbet.GecmisiEsitle(_servis.Gecmis);
        KodPaneliniEsitle();
        DurumSatiriniGuncelle();
    }

    /// <summary>Odaktaki kontrol Esc'yi kendisi işliyorsa true: metin içeren arama kutusu.</summary>
    private bool EscOdaktakiKontrolunMu() => _liste.AramaEscIsleyecek;

    /// <summary>Klavye kısayolları. Metin kutusu odaktayken de çalışsınlar diye formda yakalanır.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            // Esc önce süren yanıtı durdurur; yanıt yoksa açık kod panelini kapatır.
            // Ancak Esc'yi kendisi kullanan bir kontrol odaktaysa (dolu arama kutusu, açık açılır liste) ona bırakılır.
            case Keys.Escape when _bekliyor:
                Calistir(Durdur);
                return true;
            case Keys.Escape when _kodPaneli.Acik && !EscOdaktakiKontrolunMu():
                Calistir(() => KodPaneliniKapat(kullanici: true));
                return true;
            case Keys.Control | Keys.K:
                Calistir(KodPaneliniAcKapat);
                return true;
            case Keys.Control | Keys.N:
                Calistir(YeniSohbet);
                return true;
            case Keys.Control | Keys.L:
                Calistir(SohbetiTemizle);
                return true;
            case Keys.Control | Keys.T:
                Calistir(() => TemayiDegistir(!Tema.Koyu));
                return true;
            case Keys.Control | Keys.F:
                Calistir(AramayaGec);
                return true;
            case Keys.Control | Keys.B:
                Calistir(PaneliAcKapat);
                return true;
            case Keys.F5 when _yenile.Enabled:
                Calistir(ModelleriYukleAsync);
                return true;
            case Keys.Control | Keys.Oemcomma:
                Calistir(() => AyarlariAc());
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>Sol paneli kayarak açar/kapatır (☰ butonu ve Ctrl+B); kod paneli açıksa genişliği yeniden sınırlanır.</summary>
    private void PaneliAcKapat()
    {
        _liste.Acik = !_liste.Acik;
        KodPaneliGenisliginiUyarla();
    }

    /// <summary>
    /// Metni mesaj kutusuna yazar ve imleci sona koyar (boş ekrandaki öneri çipi veya bir mesajın "Düzenle" butonu).
    /// Hemen gönderilmez; kullanıcı metni düzenleyip (ya da devamını yazıp) Enter'a basar.
    /// </summary>
    private void MetniKutuyaAl(string metin)
    {
        if (_bekliyor) return;
        _girdi.Kutu.Text = metin;
        _girdi.Kutu.SelectionStart = _girdi.Kutu.TextLength;
        _girdi.Kutu.Focus();
    }

    /// <summary>Bildirimler (toast) sohbet alanının altında, mesaj kutusunun hemen üstünde ortalanır.</summary>
    Rectangle IBildirimAlani.BildirimAlani => _sohbet.RectangleToScreen(_sohbet.ClientRectangle);

    /// <summary>
    /// Dar pencerede başlık yazısı gizlenir ve rol/model kutuları daralır; bağlantı durumu ve butonlar sığsın.
    /// </summary>
    private void DarPencereyeUyumla()
    {
        _baslik.Visible = ClientSize.Width >= Px(980);
        _logo.Visible = ClientSize.Width >= Px(700);
        _durum.Kisa = ClientSize.Width < Px(860);
        // Seçiciler içeriklerine göre genişler; dar pencerede en fazla genişlikleri küçülür ve adlar "…" ile kısalır.
        var enFazla = Px(ClientSize.Width >= Px(980) ? 220 : ClientSize.Width >= Px(760) ? 180 : 150);
        _personaSecici.EnFazlaGenislik = _modelSecici.EnFazlaGenislik = enFazla;
    }

    // ---------------------------------------------------------------- Hata güvenliği

    /// <summary>
    /// Olay işleyicilerinden çağrılan işleri sarar: hiçbir hata olay işleyicisinden dışarı sızmaz,
    /// kullanıcıya sohbet alanında Türkçe bir hata balonu olarak gösterilir.
    /// </summary>
    private void Calistir(Action islem)
    {
        try
        {
            islem();
        }
        catch (Exception hata)
        {
            BeklenmeyenHata(hata);
        }
    }

    /// <summary>Asenkron işler için aynı koruma. "async void" yalnızca burada kullanılır.</summary>
    private async void Calistir(Func<Task> islem)
    {
        try
        {
            await islem();
        }
        catch (Exception hata)
        {
            BeklenmeyenHata(hata);
        }
    }

    private void BeklenmeyenHata(Exception hata)
    {
        if (IsDisposed || Disposing) return;
        _sohbet.HataEkle($"Beklenmeyen bir hata oluştu: {hata.Message}", "Tekrar deneyin; sorun sürerse uygulamayı yeniden başlatın.");
    }

    // ---------------------------------------------------------------- Durum yardımcıları

    /// <summary>Butonların ve kutuların etkinliğini tek yerden hesaplar.</summary>
    private void KontrolleriGuncelle()
    {
        var serbest = !_bekliyor;
        _temizle.Enabled = serbest;
        _ayarlarButonu.Enabled = serbest;
        _yenile.Enabled = serbest && !_modellerYukleniyor;
        _modelSecici.Enabled = serbest && !_modellerYukleniyor && _modeller.Count > 0;
        _modelSecici.BosMetin = _modellerYukleniyor ? "Yükleniyor…" : "Model yok";
        _personaSecici.Enabled = serbest;
        _liste.Enabled = serbest;
        DurumSatiriniGuncelle();
    }

    /// <summary>Mesaj kutusunun altındaki satır: "qwen2.5:3b · NTP Ders Asistanı · bağlam: 12/20 mesaj".</summary>
    private void DurumSatiriniGuncelle()
    {
        var model = string.IsNullOrWhiteSpace(_servis.Model) ? "model seçilmedi" : _servis.Model;
        var persona = SecimOgeleri.PersonaAdi(SeciliPersona);
        var baglam = _servis.Gecmis.Count == 0
            ? 0
            : BaglamYoneticisi.Kirp(_servis.Gecmis, _servis.BaglamMesajSiniri, _servis.BaglamKarakterSiniri).Count;

        var metin = $"{model} · {persona} · bağlam: {baglam}/{_servis.BaglamMesajSiniri} mesaj";
        if (_servis.SonKirpilanMesajSayisi > 0)
            metin += $" · eski {_servis.SonKirpilanMesajSayisi} mesaj bağlama alınmadı";
        _girdi.DurumMetni = metin;
    }

    /// <summary>Olay başka bir iş parçacığından gelirse işi arayüz iş parçacığına aktarır.</summary>
    private void UiDe(Action islem)
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(islem);
        else islem();
    }

    // ---------------------------------------------------------------- Kapanış

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.BaslikCubugunuAyarla(this);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Süren istek varsa iptal edilir; form kapandıktan sonra sonucu beklenmez.
        _kapanis.Cancel();
        if (!_bekliyor) _oturum.Kaydet();

        // Pencere boyutu bir sonraki açılış için saklanır (büyütülmüşse normal boyutu).
        var boyut = WindowState == FormWindowState.Normal ? Size : RestoreBounds.Size;
        _ayarlar.PencereGenisligi = boyut.Width;
        _ayarlar.PencereYuksekligi = boyut.Height;
        _ayarDeposu.Kaydet(_ayarlar);
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        (_saglayici as IDisposable)?.Dispose();
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _akisZamanlayici.Dispose();
            _istekIptal?.Dispose();
            _kapanis.Dispose();
            _acilirKart?.Dispose();
            _baglantiKarti.Dispose();
            _ipucu.Dispose();
            Microsoft.Win32.SystemEvents.UserPreferenceChanged -= SistemAyariDegisti;
        }
        base.Dispose(disposing);
    }
}

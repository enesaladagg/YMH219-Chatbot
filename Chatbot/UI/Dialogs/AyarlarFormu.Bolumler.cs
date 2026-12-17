using System.Diagnostics;
using System.Reflection;
using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI.Controls;

namespace Chatbot.UI.Dialogs;

/// <summary>
/// Ayarlar penceresinin altı bölümünün sayfaları. Her sayfa: büyük başlık + açıklama, ardından kartlar;
/// her kartta başlık/açıklama/kontrol üçlüsünden oluşan satırlar (<see cref="AyarSatiri"/>).
/// </summary>
internal sealed partial class AyarlarFormu
{
    public const string GitHubAdresi = "https://github.com/enesaladagg/YMH219-Chatbot";

    /// <summary>Açılır listede gösterilen hazır bulut adresleri (hepsi OpenAI uyumlu).</summary>
    private sealed record HazirAdres(string Ad, string Url)
    {
        public override string ToString() => Url; // Kutuda yalnızca adres görünsün.
    }

    private static readonly HazirAdres[] HazirAdresler =
    {
        new("Groq (ücretsiz katman)", "https://api.groq.com/openai/v1"),
        new("Google Gemini", "https://generativelanguage.googleapis.com/v1beta/openai"),
        new("OpenRouter", "https://openrouter.ai/api/v1"),
        new("LM Studio (yerel)", "http://localhost:1234/v1"),
        new("OpenAI", "https://api.openai.com/v1"),
    };

    // Bağlantı
    private readonly SecenekKarti _ollamaKarti = new("Ollama", "Bu bilgisayarda çalışır · ücretsiz · internet ve API anahtarı gerekmez", Simgeler.Bilgisayar);
    private readonly SecenekKarti _bulutKarti = new("Bulut API", "OpenAI uyumlu servis (Groq, Gemini, OpenRouter…) · API anahtarı gerekir", Simgeler.Bulut);
    private readonly TextBox _ollamaAdresi = new();
    private readonly TemaKutusu _bulutAdresi = new();
    private readonly TextBox _anahtar = new() { UseSystemPasswordChar = true };
    private readonly AnimasyonluButon _anahtarKaydet = new(ButonTuru.Ikincil, "Kaydet");
    private readonly AnimasyonluButon _anahtarSil = new(ButonTuru.Ikincil, "Sil") { Tehlikeli = true };
    private readonly AnimasyonluButon _sina = new(ButonTuru.Ikincil, "Bağlantıyı sına", Simgeler.Yenile);
    private AyarKarti _ollamaGrubu = null!;
    private AyarKarti _bulutGrubu = null!;
    private AyarSatiri _ollamaAdresSatiri = null!;
    private AyarSatiri _bulutAdresSatiri = null!;
    private AyarSatiri _anahtarSatiri = null!;
    private AyarSatiri _sinaSatiri = null!;
    private bool _sinaniyor;

    // Model ve yanıtlar
    private readonly TemaKutusu _varsayilanModel = new();
    private readonly Kaydirici _sicaklik = new() { EnAz = 0, EnFazla = 20 };
    private readonly SayiKutusu _baglamSiniri = new();
    private readonly GecisAnahtari _akis = new();
    private readonly GecisAnahtari _kodPaneli = new();
    private AyarSatiri _modelBilgisiSatiri = null!;
    private AyarSatiri _sicaklikSatiri = null!;
    private string? _bilgisiYuklenenModel;

    // Görünüm
    private readonly SecenekKarti _acikKarti = new("Açık", "Aydınlık arka plan", Simgeler.Gunes);
    private readonly SecenekKarti _koyuKarti = new("Koyu", "Gözü yormayan koyu renkler", Simgeler.Ay);
    private readonly SecenekKarti _sistemKarti = new("Sistem", "Windows ayarını izler", Simgeler.Bilgisayar);

    // Roller
    private readonly TextBox _ozelTalimat = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
    private AyarSatiri _talimatSatiri = null!;

    // Veriler ve gizlilik
    private AyarSatiri _sohbetSayisiSatiri = null!;
    private AyarSatiri _silSatiri = null!;

    // ---------------------------------------------------------------- Bağlantı

    private AyarSayfasi BaglantiSayfasi()
    {
        var sayfa = new AyarSayfasi();
        sayfa.Ekle(new SayfaBasligi("Bağlantı", "Yanıtların hangi servisten geleceğini seçin. Varsayılan Ollama, modeli bu bilgisayarda çalıştırır."));

        var saglayici = sayfa.Ekle(new AyarKarti("Sağlayıcı"));
        saglayici.Ekle(new KartSirasi(_ollamaKarti, _bulutKarti));
        _ollamaKarti.CheckedChanged += (_, _) => SaglayiciGruplariniGuncelle();

        _ollamaGrubu = sayfa.Ekle(new AyarKarti("Ollama"));
        // Keskin köşeli sistem kenarlığı yerine diğer girdilerle aynı yuvarlak çerçeve.
        var ollamaCercevesi = new KutuCercevesi(_ollamaAdresi);
        Tema.Rol(_ollamaAdresi, TemaRolu.Girdi);
        _ollamaAdresSatiri = _ollamaGrubu.Ekle(new AyarSatiri("Ollama adresi", "Varsayılan: http://localhost:11434", ollamaCercevesi, KontrolYeri.Altta));
        _ollamaAdresi.AccessibleName = "Ollama adresi";
        _ollamaAdresi.TextChanged += (_, _) => AdresleriDogrula();

        _bulutGrubu = sayfa.Ekle(new AyarKarti("Bulut API"));
        _bulutAdresi.DropDownStyle = ComboBoxStyle.DropDown;
        _bulutAdresi.Items.AddRange(HazirAdresler);
        _bulutAdresi.Aciklama = oge => (oge as HazirAdres)?.Ad;
        _bulutAdresi.DropDownWidth = Px(480);
        Tema.Rol(_bulutAdresi, TemaRolu.Girdi);
        _bulutAdresSatiri = _bulutGrubu.Ekle(new AyarSatiri("Servis adresi", "Listeden hazır bir servis seçin veya adresi kendiniz yazın.", _bulutAdresi, KontrolYeri.Altta));
        _bulutAdresi.TextChanged += (_, _) => AdresleriDogrula();
        _bulutAdresi.SelectedIndexChanged += (_, _) => AdresleriDogrula();

        _anahtar.PlaceholderText = "Yeni anahtarı yapıştırın";
        var anahtarCercevesi = new KutuCercevesi(_anahtar) { Width = Px(230), Margin = Padding.Empty };
        Tema.Rol(_anahtar, TemaRolu.Girdi);
        _anahtarKaydet.Width = Px(76);
        _anahtarSil.Width = Px(56);
        _anahtarKaydet.Font = _anahtarSil.Font = Tema.Kucuk;
        _anahtarKaydet.Margin = _anahtarSil.Margin = new Padding(Px(Tema.Bosluk.S), 0, 0, 0);
        _anahtarKaydet.Height = _anahtarSil.Height = anahtarCercevesi.Height;
        _ipucu.SetToolTip(_anahtarKaydet, "Kutudaki anahtarı bu bilgisayara kaydet");
        _ipucu.SetToolTip(_anahtarSil, "Kaydedilmiş anahtarı sil");
        var anahtarKutusu = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        anahtarKutusu.Controls.AddRange(new Control[] { anahtarCercevesi, _anahtarKaydet, _anahtarSil });
        _anahtarSatiri = _bulutGrubu.Ekle(new AyarSatiri("API anahtarı", null, anahtarKutusu, KontrolYeri.Altta));
        _anahtar.AccessibleName = "API anahtarı";
        _anahtarKaydet.Click += (_, _) => AnahtariKaydet();
        _anahtarSil.Click += (_, _) => AnahtariSil();
        _anahtar.TextChanged += (_, _) => _anahtarKaydet.Enabled = !string.IsNullOrWhiteSpace(_anahtar.Text);

        var sinama = sayfa.Ekle(new AyarKarti("Bağlantı testi"));
        _sina.Font = Tema.Kucuk;
        _sina.Size = new Size(Px(156), Px(34));
        _ipucu.SetToolTip(_sina, "Penceredeki ayarlarla sunucuya bağlanmayı dener (kaydetmez).");
        _sinaSatiri = sinama.Ekle(new AyarSatiri("Bağlantıyı sına",
            "Sunucuya ulaşılıp ulaşılamadığını, sürümünü, model sayısını ve yanıt süresini gösterir.", _sina));
        _sina.Click += async (_, _) => await BaglantiyiSinaAsync();
        return sayfa;
    }

    /// <summary>Seçili sağlayıcının kartı görünür, diğeri gizlenir.</summary>
    private void SaglayiciGruplariniGuncelle()
    {
        if (_ollamaGrubu is null) return;
        _ollamaGrubu.Visible = _ollamaKarti.Checked;
        _bulutGrubu.Visible = !_ollamaKarti.Checked;
        _sayfalar.GetValueOrDefault(AyarBolumu.Baglanti)?.PerformLayout();
    }

    /// <summary>Anahtarın kendisi değil, yalnızca maskelenmiş hâli ve nereden okunduğu gösterilir.</summary>
    private void AnahtarBilgisiniGuncelle()
    {
        var bulunan = ApiAnahtariOkuyucu.Bul();
        _anahtarSatiri.Aciklama = bulunan is null
            ? "Kayıtlı anahtar yok. Anahtar depoya (GitHub) girmez; Kaydet ile yalnızca bu bilgisayara yazılır."
            : $"Kullanılan anahtar: {ApiAnahtariOkuyucu.Maskele(bulunan.Anahtar)} — kaynak: {bulunan.Kaynak}. Anahtar depoya girmez.";
        _anahtarSil.Enabled = File.Exists(Path.Combine(ApiAnahtariOkuyucu.AppDataKlasoru, ApiAnahtariOkuyucu.DosyaAdi));
    }

    private void AnahtariKaydet()
    {
        try
        {
            ApiAnahtariOkuyucu.Kaydet(_anahtar.Text);
            _anahtar.Clear();
            AnahtarBilgisiniGuncelle();
            AnahtarSonucu("✓ API anahtarı kaydedildi.", Tema.Basari);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException or ArgumentException)
        {
            AnahtarSonucu($"Anahtar kaydedilemedi: {hata.Message}", Tema.Tehlike);
        }
    }

    private void AnahtariSil()
    {
        if (!OnayIste("Kaydedilmiş API anahtarı silinecek. Emin misiniz?", "API anahtarını sil")) return;
        try
        {
            ApiAnahtariOkuyucu.Sil();
            AnahtarBilgisiniGuncelle();
            AnahtarSonucu("Kaydedilmiş anahtar silindi.", null);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            AnahtarSonucu($"Anahtar silinemedi: {hata.Message}", Tema.Tehlike);
        }
    }

    private void AnahtarSonucu(string metin, Color? renk) => IpucuYaz(_anahtarSatiri, metin, renk);

    private void SinamaSonucuYaz(string metin, Color? renk)
    {
        _sinaSatiri.Aciklama = metin;
        _sinaSatiri.AciklamaRengi = renk;
    }

    /// <summary>
    /// Penceredeki ayarlarla geçici bir sağlayıcı oluşturup bağlantıyı dener. Sonuç satırında sunucu sürümü,
    /// model sayısı ve yanıt süresi (ör. "Bağlandı · Ollama 0.40.23 · 1 model · 14 ms") veya hata yazar.
    /// </summary>
    internal async Task BaglantiyiSinaAsync()
    {
        var (yeni, sorun) = FormdanOku();
        if (yeni is null)
        {
            SinamaSonucuYaz(sorun!, Tema.Tehlike);
            return;
        }

        _sinaniyor = true;
        _sina.Enabled = false;
        SinamaSonucuYaz("Bağlantı deneniyor…", null);
        ILlmSaglayici? saglayici = null;
        try
        {
            // Kutuya yeni bir anahtar yazılmışsa (henüz kaydedilmemiş olsa da) onunla denenir.
            var anahtar = string.IsNullOrWhiteSpace(_anahtar.Text) ? null : _anahtar.Text.Trim();
            saglayici = SaglayiciFabrikasi.Olustur(yeni, anahtar);
            var adres = yeni.SaglayiciTuru == SaglayiciTuru.Bulut ? yeni.BulutAdresi : yeni.OllamaAdresi;
            var bilgi = await BaglantiDenetleyici.DenetleAsync(saglayici, adres, null, _kapanis.Token);
            if (IsDisposed) return;

            if (!bilgi.Basarili)
                SinamaSonucuYaz("✕ " + bilgi.Hata, Tema.Tehlike);
            else if (bilgi.ModelSayisi == 0)
                SinamaSonucuYaz("Bağlantı kuruldu ama hiç model bulunamadı.", Tema.Uyari);
            else
            {
                var parcalar = new List<string> { "✓ Bağlandı" };
                if (bilgi.Surum is { } surum) parcalar.Add($"Ollama {surum}");
                parcalar.Add($"{bilgi.ModelSayisi} model");
                if (bilgi.Gecikme is { } gecikme) parcalar.Add(YanitIstatistigi.SureMetni(gecikme));
                parcalar.Add(bilgi.Yerel ? "bu bilgisayarda" : BaglantiDenetleyici.Sunucu(adres));
                SinamaSonucuYaz(string.Join(" · ", parcalar), Tema.Basari);
            }
        }
        catch (Exception hata)
        {
            // async olay işleyicisinden hata sızmasın; ne olursa olsun sonuç satırına yazılır.
            if (!IsDisposed && !_kapanis.IsCancellationRequested) SinamaSonucuYaz("✕ " + hata.Message, Tema.Tehlike);
        }
        finally
        {
            (saglayici as IDisposable)?.Dispose();
            _sinaniyor = false;
            if (!IsDisposed) AdresleriDogrula();
        }
    }

    // ---------------------------------------------------------------- Model ve yanıtlar

    private AyarSayfasi ModelSayfasi()
    {
        var sayfa = new AyarSayfasi();
        sayfa.Ekle(new SayfaBasligi("Model ve yanıtlar", "Hangi modelin kullanılacağını ve yanıtların nasıl üretileceğini ayarlayın."));

        var model = sayfa.Ekle(new AyarKarti("Model"));
        _varsayilanModel.DropDownStyle = ComboBoxStyle.DropDownList;
        _varsayilanModel.Height = Px(30);
        foreach (var ad in _modeller) _varsayilanModel.Items.Add(ad);
        _varsayilanModel.Enabled = _modeller.Count > 0;
        Tema.Rol(_varsayilanModel, TemaRolu.Girdi);
        model.Ekle(new AyarSatiri("Varsayılan model",
            _modeller.Count > 0 ? "Uygulama açılınca seçili gelecek model." : "Model listesi henüz alınamadı; bağlantı kurulunca burada görünür.",
            _varsayilanModel, KontrolYeri.Altta));
        _modelBilgisiSatiri = model.Ekle(new AyarSatiri("Model bilgisi", "—"));
        _varsayilanModel.SelectedIndexChanged += (_, _) => ModelBilgisiniYukle();

        var yanitlar = sayfa.Ekle(new AyarKarti("Yanıtlar"));
        _sicaklikSatiri = yanitlar.Ekle(new AyarSatiri("Sıcaklık", "Düşük değer tutarlı ve kısa, yüksek değer daha yaratıcı ve çeşitli yanıtlar verir.",
            SicaklikKontrolu(), KontrolYeri.Altta));
        _sicaklik.DegerDegisti += (_, _) => SicaklikYazisiniGuncelle();

        _baglamSiniri.Minimum = Ayarlar.EnAzBaglamMesaji;
        _baglamSiniri.Maximum = Ayarlar.EnFazlaBaglamMesaji;
        _baglamSiniri.Size = new Size(Px(116), Px(32));
        Tema.Rol(_baglamSiniri, TemaRolu.Girdi);
        yanitlar.Ekle(new AyarSatiri("Bağlam sınırı", "Modele gönderilen en fazla geçmiş mesaj sayısı. Büyük değer daha çok hatırlar ama yavaşlar.", _baglamSiniri));
        yanitlar.Ekle(new AyarSatiri("Akışlı yanıt", "Yanıt, model ürettikçe kelime kelime yazılır.", _akis));
        yanitlar.Ekle(new AyarSatiri("Kod paneli", "4 satırdan uzun kodlar sohbette kart olarak görünür ve sağdaki panelde açılır (Ctrl+K).", _kodPaneli));
        return sayfa;
    }

    /// <summary>Kaydırıcı ve altında iki uçtaki "Kesin" / "Yaratıcı" yazıları.</summary>
    private Control SicaklikKontrolu()
    {
        var kap = new Panel { Height = Px(48) };
        _sicaklik.Dock = DockStyle.Top;
        _sicaklik.AccessibleName = "Sıcaklık";
        var uclar = new Panel { Dock = DockStyle.Fill };
        uclar.Paint += (_, e) =>
        {
            e.Graphics.Clear(Tema.Yuzey);
            var bicim = TextFormatFlags.NoPadding | TextFormatFlags.Top;
            TextRenderer.DrawText(e.Graphics, "← Kesin", Tema.CokKucuk, new Rectangle(0, 0, uclar.Width, uclar.Height), Tema.Soluk, bicim);
            TextRenderer.DrawText(e.Graphics, "Yaratıcı →", Tema.CokKucuk, new Rectangle(0, 0, uclar.Width, uclar.Height), Tema.Soluk, bicim | TextFormatFlags.Right);
        };
        uclar.Resize += (_, _) => uclar.Invalidate();
        kap.Controls.Add(uclar);
        kap.Controls.Add(_sicaklik);
        return kap;
    }

    private void SicaklikYazisiniGuncelle()
    {
        var deger = _sicaklik.Deger / 10.0;
        var tanim = deger switch { < 0.4 => "kesin", < 1.0 => "dengeli", < 1.5 => "yaratıcı", _ => "çok yaratıcı" };
        _sicaklikSatiri.Baslik = $"Sıcaklık · {deger.ToString("0.0", Turkce)} ({tanim})";
        _sicaklik.AccessibleDescription = deger.ToString("0.0", Turkce);
    }

    /// <summary>
    /// Seçili varsayılan modelin ayrıntısını (aile, parametre, nicemleme, bağlam, GPU/CPU) Ollama'dan alıp satıra yazar.
    /// Yalnızca Ollama için ve model değişince bir kez istenir; hata olursa sessizce "alınamadı" yazılır.
    /// </summary>
    private async void ModelBilgisiniYukle()
    {
        var model = _varsayilanModel.SelectedItem as string;
        if (model is null || model == _bilgisiYuklenenModel || AcikBolum != AyarBolumu.ModelVeYanitlar) return;
        _bilgisiYuklenenModel = model;
        if (!_ollamaKarti.Checked || AdresSorunu(_ollamaAdresi.Text, "") is not null)
        {
            _modelBilgisiSatiri.Aciklama = $"{model} · bulut servisi ayrıntı bildirmiyor";
            return;
        }

        _modelBilgisiSatiri.Aciklama = "Bilgi alınıyor…";
        try
        {
            using var ollama = new OllamaSaglayici(_ollamaAdresi.Text.Trim(), TimeSpan.FromSeconds(10));
            var bilgi = await BaglantiDenetleyici.DenetleAsync(ollama, _ollamaAdresi.Text.Trim(), model, _kapanis.Token);
            if (IsDisposed || model != _bilgisiYuklenenModel) return;
            _modelBilgisiSatiri.Aciklama = ModelAciklamasi(bilgi, model);
        }
        catch (Exception hata)
        {
            // async void içinden hata sızmasın. Pencere kapanırken gelen iptal sessizce yok sayılır.
            if (!IsDisposed && !_kapanis.IsCancellationRequested) _modelBilgisiSatiri.Aciklama = $"{model} · bilgi alınamadı ({hata.Message})";
        }
    }

    /// <summary>"Qwen2 · 3.1B parametre · Q4_K_M · bağlam 32.768 token · diskte 1,8 GB · GPU %100 · 2,0 GB VRAM"</summary>
    internal static string ModelAciklamasi(BaglantiBilgisi bilgi, string model)
    {
        if (!bilgi.Basarili) return $"{model} · bilgi alınamadı ({bilgi.Hata})";
        if (bilgi.ModelAyrintisi is not { } ayrinti) return $"{model} · ayrıntı alınamadı";
        var parcalar = new List<string> { ayrinti.Ozet() };
        if (ayrinti.BaglamUzunlugu is { } baglam) parcalar.Add($"bağlam {baglam.ToString("N0", Turkce)} token");
        parcalar.Add(bilgi.Yuklu is { } yuklu ? yuklu.CalistigiYer : "şu an belleğe yüklü değil (ilk mesajda yüklenir)");
        return string.Join(" · ", parcalar);
    }

    // ---------------------------------------------------------------- Görünüm

    private AyarSayfasi GorunumSayfasi()
    {
        var sayfa = new AyarSayfasi();
        sayfa.Ekle(new SayfaBasligi("Görünüm", "Renk temasını seçin. Seçim hemen uygulanır; İptal'e basarsanız eski temaya dönülür."));
        var tema = sayfa.Ekle(new AyarKarti("Tema"));
        tema.Ekle(new KartSirasi(_acikKarti, _koyuKarti, _sistemKarti));
        foreach (var kart in new[] { _acikKarti, _koyuKarti, _sistemKarti })
            kart.CheckedChanged += (_, _) => { if (((RadioButton)kart).Checked) TemaSecimiDegisti(); };
        _sistemKarti.Aciklama = $"Windows ayarını izler (şu an {(SistemTemasi.KoyuMu() ? "koyu" : "açık")})";

        var ipucu = sayfa.Ekle(new AyarKarti());
        ipucu.Ekle(new AyarSatiri("Kısayol", "Ana pencerede Ctrl+T açık ve koyu tema arasında hızlıca geçer.", new TusEtiketi("Ctrl+T")));
        return sayfa;
    }

    // ---------------------------------------------------------------- Roller

    private AyarSayfasi RollerSayfasi()
    {
        var sayfa = new AyarSayfasi();
        sayfa.Ekle(new SayfaBasligi("Roller", "Rol, modele her istekte gönderilen sistem talimatıdır; botun nasıl davranacağını belirler. Üst çubuktan seçilir."));

        var hazir = sayfa.Ekle(new AyarKarti("Hazır roller"));
        foreach (var persona in PersonaKatalogu.Hazir)
            hazir.Ekle(new AyarSatiri(persona.Ad, persona.Aciklama) { Simge = SecimOgeleri.PersonaSimgesi(persona.Id) });

        var ozel = sayfa.Ekle(new AyarKarti("Özel rol"));
        var talimatCercevesi = new KutuCercevesi(_ozelTalimat, cokSatirli: true) { Height = Px(130) };
        _ozelTalimat.PlaceholderText = "Ör: Sen bir matematik öğretmenisin. Cevapları adım adım ve örnekle anlat.";
        Tema.Rol(_ozelTalimat, TemaRolu.Girdi);
        _talimatSatiri = ozel.Ekle(new AyarSatiri("Özel talimat", "\"Özel rol\" seçildiğinde modele verilecek talimat. Kısa ve açık yazın.",
            talimatCercevesi, KontrolYeri.Altta));
        _ozelTalimat.TextChanged += (_, _) => TalimatSayaciniGuncelle();
        _ozelTalimat.AccessibleName = "Özel talimat";
        return sayfa;
    }

    private void TalimatSayaciniGuncelle()
    {
        var uzunluk = _ozelTalimat.Text.Trim().Length;
        _talimatSatiri.Ipucu = uzunluk == 0 ? "Boş bırakılırsa \"Özel\" rol seçildiğinde bu sayfa açılır." : $"{uzunluk} karakter";
    }

    // ---------------------------------------------------------------- Veriler ve gizlilik

    private AyarSayfasi VerilerSayfasi()
    {
        var sayfa = new AyarSayfasi();
        sayfa.Ekle(new SayfaBasligi("Veriler ve gizlilik", "Sohbetleriniz ve ayarlarınız yalnızca bu bilgisayarda saklanır."));

        var gizlilik = sayfa.Ekle(new AyarKarti("Gizlilik"));
        gizlilik.Ekle(new AyarSatiri("Ollama ile mesajlar bilgisayardan çıkmaz",
            "Model bu bilgisayarda çalışır; istekler yalnızca localhost'a (bu bilgisayara) gider. Bulut API seçilirse mesajlar o servise gönderilir."));
        gizlilik.Ekle(new AyarSatiri("API anahtarı depoya girmez",
            "Anahtar %AppData%\\YMH219-Chatbot\\apikey.local.json dosyasında veya CHATBOT_API_KEY ortam değişkeninde durur; kaynak kodla paylaşılmaz. Bağlantı bölümünden yönetilir."));

        var veriler = sayfa.Ekle(new AyarKarti("Kayıtlı veriler"));
        veriler.Ekle(new AyarSatiri("Veri klasörü", _klasor.Kok, KucukButon("Klasörü aç", Simgeler.Klasor, KlasoruAc)));
        _sohbetSayisiSatiri = veriler.Ekle(new AyarSatiri("Kayıtlı sohbetler", "—", KucukButon("Dışa aktar…", Simgeler.Kaydet, TumunuDisaAktar)));
        var sil = KucukButon("Tümünü sil…", Simgeler.Sil, TumunuSil);
        sil.Tehlikeli = true;
        _silSatiri = veriler.Ekle(new AyarSatiri("Tüm sohbetleri sil", "Kayıtlı bütün sohbetler kalıcı olarak silinir. Geri alınamaz.", sil));
        return sayfa;
    }

    private AnimasyonluButon KucukButon(string metin, string simge, Action tiklama)
    {
        var buton = new AnimasyonluButon(ButonTuru.Ikincil, metin, simge) { Font = Tema.Kucuk, Size = new Size(Px(132), Px(32)) };
        buton.Click += (_, _) => tiklama();
        return buton;
    }

    private SohbetDeposu Depo => new(_klasor);

    private void SohbetSayisiniGuncelle()
    {
        int sayi;
        try { sayi = Depo.Listele().Count; }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException) { sayi = 0; }
        _sohbetSayisiSatiri.Aciklama = sayi == 0 ? "Henüz kayıtlı sohbet yok." : $"{sayi} sohbet · tümünü Markdown (.md) dosyaları olarak bir klasöre aktarabilirsiniz.";
    }

    private void KlasoruAc()
    {
        try
        {
            Directory.CreateDirectory(_klasor.Kok);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_klasor.Kok}\"") { UseShellExecute = true });
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _sohbetSayisiSatiri.Aciklama = $"Klasör açılamadı: {hata.Message}";
        }
    }

    private void TumunuDisaAktar()
    {
        using var pencere = new FolderBrowserDialog { Description = "Sohbetlerin aktarılacağı klasörü seçin", UseDescriptionForTitle = true };
        if (pencere.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var hedef = Path.Combine(pencere.SelectedPath, $"YMH219-Chatbot sohbetleri {DateTime.Now:yyyy-MM-dd HHmm}");
            var sayi = SohbetAktarici.TumunuMarkdownYaz(Depo, hedef);
            _sohbetSayisiSatiri.Aciklama = $"✓ {sayi} sohbet aktarıldı: {hedef}";
            _sohbetSayisiSatiri.AciklamaRengi = Tema.Basari;
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            _sohbetSayisiSatiri.Aciklama = $"Aktarılamadı: {hata.Message}";
            _sohbetSayisiSatiri.AciklamaRengi = Tema.Tehlike;
        }
    }

    /// <summary>Onay alıp bütün kayıtlı sohbetleri siler. Ana pencere bağlıysa açık sohbet de temizlenir.</summary>
    internal void TumunuSil()
    {
        if (!OnayIste("Kayıtlı bütün sohbetler kalıcı olarak silinecek. Bu işlem geri alınamaz. Emin misiniz?", "Tüm sohbetleri sil")) return;
        try
        {
            var sayi = TumSohbetleriSil?.Invoke() ?? Depo.TumunuSil();
            _silSatiri.Aciklama = sayi == 0 ? "Silinecek sohbet yoktu." : $"✓ {sayi} sohbet silindi.";
            _silSatiri.AciklamaRengi = Tema.Basari;
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            _silSatiri.Aciklama = $"Silinemedi: {hata.Message}";
            _silSatiri.AciklamaRengi = Tema.Tehlike;
        }
        SohbetSayisiniGuncelle();
        _sohbetSayisiSatiri.AciklamaRengi = null;
    }

    // ---------------------------------------------------------------- Hakkında

    private AyarSayfasi HakkindaSayfasi()
    {
        var sayfa = new AyarSayfasi();
        sayfa.Ekle(new SayfaBasligi("Sohbet Asistanı", $"Sürüm {Surum} · Bir büyük dil modeline (LLM) bağlanan masaüstü sohbet uygulaması."));

        var proje = sayfa.Ekle(new AyarKarti("Proje"));
        proje.Ekle(new AyarSatiri("Öğrenci", "Enes ALADAĞ · 250541128 · YMH 219 – Nesne Tabanlı Programlama"));
        proje.Ekle(new AyarSatiri("Teknolojiler", ".NET 8 · Windows Forms · HttpClient ve System.Text.Json · Ollama (qwen2.5:3b) veya OpenAI uyumlu bulut API · xUnit"));
        proje.Ekle(new AyarSatiri("Kaynak kod", GitHubAdresi,
            KucukButon("GitHub'da aç", Simgeler.Baglanti2, GitHubAc)));

        var kisayollar = sayfa.Ekle(new AyarKarti("Klavye kısayolları"));
        foreach (var satir in GirdiAlani.KisayolMetni.Split('\n'))
        {
            var ayrac = satir.IndexOf(": ", StringComparison.Ordinal);
            if (ayrac <= 0) continue;
            var aciklama = satir[(ayrac + 2)..];
            kisayollar.Ekle(new AyarSatiri(char.ToUpper(aciklama[0], Turkce) + aciklama[1..], null, new TusEtiketi(satir[..ayrac])));
        }
        return sayfa;
    }

    /// <summary>Proje sayfasını varsayılan tarayıcıda açar (yalnızca kullanıcı butona basınca).</summary>
    private void GitHubAc()
    {
        try
        {
            Process.Start(new ProcessStartInfo(GitHubAdresi) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception hata)
        {
            MessageBox.Show(this, $"Tarayıcı açılamadı: {hata.Message}\n{GitHubAdresi}", "GitHub", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    /// <summary>Derlemedeki sürüm (Chatbot.csproj → Version), "+commit" eki olmadan.</summary>
    internal static string Surum
    {
        get
        {
            var surum = typeof(AyarlarFormu).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";
            var arti = surum.IndexOf('+');
            return arti > 0 ? surum[..arti] : surum;
        }
    }
}

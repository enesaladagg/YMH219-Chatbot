using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI.Controls;
using Chatbot.UI.Dialogs;

namespace Chatbot.UI;

/// <summary>Sağlayıcı ve model listesi, rol (persona) seçimi, tema ve Ayarlar penceresi.</summary>
public sealed partial class MainForm
{
    private bool _modellerYukleniyor;
    private Task? _modelYukleme;
    private ILlmSaglayici? _modelYuklenenSaglayici;
    private SohbetHatasi? _sonBaglantiHatasi;

    // Kutulara kod ile değer verilirken SelectedIndexChanged olayının yan etkileri (ayar kaydı,
    // "Özel" rol için pencere açma) çalışmasın diye kullanılır.
    private bool _programatikSecim;

    // ---------------------------------------------------------------- Sağlayıcı

    /// <summary>Ayarlara göre sağlayıcı oluşturur; ayarlardaki adres bozuksa yerel Ollama'ya döner.</summary>
    private ILlmSaglayici SaglayiciOlustur()
    {
        try
        {
            return SaglayiciFabrikasi.Olustur(_ayarlar);
        }
        catch (ArgumentException)
        {
            _ayarlar.SaglayiciTuru = SaglayiciTuru.Ollama;
            _ayarlar.OllamaAdresi = OllamaSaglayici.VarsayilanAdres;
            return new OllamaSaglayici();
        }
    }

    /// <summary>Ayarlar değişince sağlayıcıyı yeniden kurar; eskisini kapatır (Dispose).</summary>
    private void SaglayiciyiYenile()
    {
        _sonBaglantiBilgisi = null;
        _modelRozetleri.Clear();
        var eski = _saglayici;
        _saglayici = SaglayiciOlustur();
        _servis.Saglayici = _saglayici;
        (eski as IDisposable)?.Dispose();
        _sonBaglantiHatasi = null;
        BosAciklamayiGuncelle();
    }

    private bool Bulut => _ayarlar.SaglayiciTuru == SaglayiciTuru.Bulut;

    private string BulutSunucusu =>
        Uri.TryCreate(_ayarlar.BulutAdresi, UriKind.Absolute, out var uri) ? uri.Host : _ayarlar.BulutAdresi;

    /// <summary>
    /// Bağlantı hapının yazısı. Bağlıyken yanıtların nereden geldiğini söyler: "Ollama · bu bilgisayarda" veya
    /// "Bulut · api.groq.com". <paramref name="ek"/> verilirse sona eklenir ("Ollama · model yok").
    /// </summary>
    private string BaglantiMetni(string? ek = null)
    {
        var nerede = Bulut ? BulutSunucusu : BaglantiDenetleyici.YerelAdresMi(_ayarlar.OllamaAdresi) ? "bu bilgisayarda" : "ağda";
        return $"{(Bulut ? "Bulut" : "Ollama")} · {ek ?? nerede}";
    }

    private void BosAciklamayiGuncelle()
    {
        _sohbet.BosAciklama = Bulut
            ? $"Yanıtlar {BulutSunucusu} üzerinden gelir · Komutlar için /yardim yazın"
            : "Yanıtlar bilgisayarınızda çalışan Ollama'dan gelir · Komutlar için /yardim yazın";
        _sohbet.Invalidate();
    }

    private void BaglantiBasarili()
    {
        _durum.Ayarla(BaglantiDurumu.Bagli, BaglantiMetni());
        _sonBaglantiHatasi = null;
    }

    private void BaglantiHatasiGoster(SohbetHatasi hata)
    {
        _sonBaglantiHatasi = hata;
        var (durum, metin) = hata.Tur switch
        {
            HataTuru.YetkisizAnahtar => (BaglantiDurumu.Uyari, "API anahtarı gerekli"),
            HataTuru.BaglantiYok or HataTuru.ZamanAsimi => (BaglantiDurumu.Yok, Bulut ? "Bulut API'ye ulaşılamadı" : "Ollama'ya ulaşılamadı"),
            _ => (BaglantiDurumu.Yok, BaglantiMetni("hata"))
        };
        _durum.Ayarla(durum, metin);
        _ipucu.SetToolTip(_durum, $"{hata.Message}\n{hata.Ipucu}");
    }

    // ---------------------------------------------------------------- Modeller

    /// <summary>
    /// Model listesini yükler. Aynı sağlayıcı için süren bir yükleme varsa yenisini başlatmaz, aynı işi bekler;
    /// böylece açılıştaki yükleme bitmeden gönderilen mesaj da doğru sonucu görür.
    /// </summary>
    private Task ModelleriYukleAsync()
    {
        if (_modelYukleme is { IsCompleted: false } && _modelYuklenenSaglayici == _saglayici) return _modelYukleme;
        _modelYuklenenSaglayici = _saglayici;
        _modelYukleme = ModelleriGetirAsync(_saglayici);
        return _modelYukleme;
    }

    /// <summary>Sağlayıcıdan model listesini alır, kutuyu doldurur ve bağlantı göstergesini günceller.</summary>
    private async Task ModelleriGetirAsync(ILlmSaglayici saglayici)
    {
        _modellerYukleniyor = true;
        _durum.Ayarla(BaglantiDurumu.Denetleniyor, "Bağlantı denetleniyor…");
        KontrolleriGuncelle();
        try
        {
            var modeller = await saglayici.ModelleriListeleAsync(_kapanis.Token);
            // Bu sırada ayarlar değiştiyse eski sağlayıcının sonucu önemsizdir.
            if (IsDisposed || saglayici != _saglayici) return;
            ModelKutusunuDoldur(modeller);

            if (modeller.Count == 0)
            {
                _durum.Ayarla(BaglantiDurumu.Uyari, BaglantiMetni("model yok"));
                _ipucu.SetToolTip(_durum, Bulut
                    ? "Servis hiç model döndürmedi; adresi Ayarlar'dan kontrol edin."
                    : $"Model indirmek için terminalde 'ollama pull {TercihEdilenModel}' çalıştırın, sonra yenileyin.");
            }
            else
            {
                BaglantiBasarili();
                _ipucu.SetToolTip(_durum, $"{saglayici.Ad}: {modeller.Count} model bulundu. Ayrıntılar için tıklayın.");
                // Sürüm, model ayrıntısı ve GPU bilgisi arka planda alınır (ipucu, kart ve model rozetleri için).
                Calistir(BaglantiBilgisiniTazeleAsync);
            }
        }
        catch (Exception hata)
        {
            if (IsDisposed || saglayici != _saglayici) return;
            ModelKutusunuDoldur(Array.Empty<string>());
            BaglantiHatasiGoster(hata as SohbetHatasi
                                 ?? new SohbetHatasi(HataTuru.BaglantiYok, $"Bağlantı kurulamadı: {hata.Message}", hata));
        }
        finally
        {
            if (saglayici == _saglayici) _modellerYukleniyor = false;
            if (!IsDisposed) KontrolleriGuncelle();
        }
    }

    /// <summary>
    /// Seçim önceliği: önceden seçili model (yenilemede korunsun) → en son kullanılan model →
    /// tercih edilen model → ilk model.
    /// </summary>
    private void ModelKutusunuDoldur(IReadOnlyList<string> modeller)
    {
        var onceki = _modelKutusu.SelectedItem as string;
        _programatikSecim = true;
        try
        {
            _modelKutusu.BeginUpdate();
            _modelKutusu.Items.Clear();
            foreach (var model in modeller) _modelKutusu.Items.Add(model);
            _modelKutusu.EndUpdate();

            var secilecek = modeller.FirstOrDefault(m => m == onceki)
                            ?? modeller.FirstOrDefault(m => m == _ayarlar.SonModel)
                            ?? modeller.FirstOrDefault(m => string.Equals(m, TercihEdilenModel, StringComparison.OrdinalIgnoreCase))
                            ?? modeller.FirstOrDefault();
            _modelKutusu.SelectedItem = secilecek;
            _servis.Model = secilecek ?? "";
        }
        finally
        {
            _programatikSecim = false;
        }
        DurumSatiriniGuncelle();
    }

    private void ModelSecildi()
    {
        _servis.Model = _modelKutusu.SelectedItem as string ?? "";
        DurumSatiriniGuncelle();
        if (_programatikSecim || _servis.Model.Length == 0) return;
        // Kullanıcının seçtiği model bir sonraki açılışta da seçili gelsin.
        _ayarlar.SonModel = _servis.Model;
        AyarlariKaydet();
    }

    private void ModelYokHatasiGoster()
    {
        if (_sonBaglantiHatasi is { } hata)
            _sohbet.HataEkle(hata.Message, hata.Ipucu);
        else if (Bulut)
            _sohbet.HataEkle("Bulut servisinde kullanılabilir bir model bulunamadı.",
                "Ayarlar (⚙) penceresinden adresi ve API anahtarını kontrol edip \"Bağlantıyı sına\"ya basın.");
        else
            _sohbet.HataEkle("Ollama'da yüklü bir model bulunamadı.",
                $"Terminalde 'ollama pull {TercihEdilenModel}' çalıştırın ve üstteki yenile butonuna basın.");
    }

    // ---------------------------------------------------------------- Rol (persona)

    /// <summary>Rol kutusunu hazır roller ve "Özel" rolle (ayarlardaki talimatla) doldurur.</summary>
    private void PersonaKutusunuDoldur(string seciliId)
    {
        _programatikSecim = true;
        try
        {
            _personaKutusu.BeginUpdate();
            _personaKutusu.Items.Clear();
            foreach (var persona in PersonaKatalogu.Hazir) _personaKutusu.Items.Add(persona);
            _personaKutusu.Items.Add(PersonaKatalogu.Ozel(_ayarlar.OzelTalimat));
            _personaKutusu.EndUpdate();
            _personaKutusu.SelectedItem = _personaKutusu.Items.Cast<Persona>().FirstOrDefault(p => p.Id == seciliId)
                                          ?? PersonaKatalogu.Varsayilan;
        }
        finally
        {
            _programatikSecim = false;
        }
        PersonaIpucunuGuncelle();
    }

    /// <summary>Kod içinden rol seçer (komut, sohbet açma). <paramref name="talimatiDegistir"/> false ise servisin talimatına dokunulmaz.</summary>
    private void PersonaSec(string personaId, bool kullaniciSecti, bool talimatiDegistir = true)
    {
        var persona = _personaKutusu.Items.Cast<Persona>().FirstOrDefault(p => p.Id == personaId) ?? PersonaKatalogu.Varsayilan;
        _programatikSecim = true;
        try
        {
            _personaKutusu.SelectedItem = persona;
        }
        finally
        {
            _programatikSecim = false;
        }
        PersonaUygula(persona, kullaniciSecti, talimatiDegistir);
    }

    private void PersonaSecildi()
    {
        if (_programatikSecim || _personaKutusu.SelectedItem is not Persona persona) return;
        PersonaUygula(persona, kullaniciSecti: true, talimatiDegistir: true);
    }

    private void PersonaUygula(Persona persona, bool kullaniciSecti, bool talimatiDegistir)
    {
        if (talimatiDegistir) _servis.SistemTalimati = persona.SistemTalimati;
        _oturum.PersonaId = persona.Id;
        _ayarlar.SonPersonaId = persona.Id;
        AyarlariKaydet();
        PersonaIpucunuGuncelle();
        DurumSatiriniGuncelle();

        // "Özel" rol talimatsız işe yaramaz; kullanıcı kutudan seçtiyse talimatı yazması için Ayarlar açılır.
        if (kullaniciSecti && persona.Id == PersonaKatalogu.OzelId && string.IsNullOrWhiteSpace(persona.SistemTalimati))
            BeginInvoke(() => Calistir(() => AyarlariAc(talimataOdaklan: true)));
    }

    private void PersonaIpucunuGuncelle()
    {
        if (_personaKutusu.SelectedItem is Persona persona)
            _ipucu.SetToolTip(_personaKutusu, $"{persona.Ad}: {persona.Aciklama}");
    }

    // ---------------------------------------------------------------- Ayarlar ve tema

    private void AyarlariKaydet()
    {
        // Yazılamazsa uygulama çalışmaya devam eder; ayarlar yalnızca bu oturumda geçerli kalır.
        _ayarDeposu.Kaydet(_ayarlar);
    }

    /// <summary>
    /// Ayarlar penceresini açar. Tamam'a basılırsa yeni ayarlar kaydedilir ve uygulanır.
    /// Pencerede API anahtarı kaydedilmiş/silinmiş olabileceği için sağlayıcı her durumda yeniden kurulur.
    /// Tema pencere açıkken önizlenir (<see cref="TemayiUygula"/>); İptal'de pencere eski temaya döner.
    /// </summary>
    private void AyarlariAc(bool talimataOdaklan = false, AyarBolumu? bolum = null)
    {
        if (_bekliyor) return;
        // Açık sohbet kaydedilsin ki "Kayıtlı sohbetler" sayısı ve dışa aktarma onu da içersin.
        OtomatikKaydet();
        var modeller = _modelKutusu.Items.Cast<string>().ToList();
        Ayarlar? yeni;
        using (var pencere = AyarlarPenceresiOlustur(modeller))
        {
            pencere.TalimataOdaklan = talimataOdaklan;
            if (bolum is { } acilacak) pencere.BolumAc(acilacak);
            pencere.ShowDialog(this);
            yeni = pencere.Sonuc;
        }
        if (IsDisposed) return;

        if (yeni is not null) AyarlariUygula(yeni);
        SaglayiciyiYenile();
        Calistir(ModelleriYukleAsync);
    }

    /// <summary>Ayarlar penceresini ana pencereye bağlı olarak (tema önizleme, tüm sohbetleri silme) oluşturur.</summary>
    internal AyarlarFormu AyarlarPenceresiOlustur(IReadOnlyList<string>? modeller = null) =>
        new(_ayarlar, modeller ?? _modelKutusu.Items.Cast<string>().ToList(), _klasor)
        {
            TemaOnizle = koyu => Calistir(() => TemayiUygula(koyu, kaydet: false)),
            TumSohbetleriSil = TumSohbetleriSil,
            OnayIste = OnayIste
        };

    /// <summary>Kayıtlı bütün sohbetleri siler ve ekranı boş, yeni bir sohbete getirir.</summary>
    private int TumSohbetleriSil()
    {
        var sayi = _oturum.TumunuSil();
        KodPaneliniKapat(kullanici: false);
        _sohbet.Temizle();
        _liste.SeciliId = null;
        SohbetListesiniYenile();
        KontrolleriGuncelle();
        return sayi;
    }

    /// <summary>Yeni ayarları kaydeder ve servis, rol, model ve temaya yansıtır.</summary>
    internal void AyarlariUygula(Ayarlar yeni)
    {
        var eskiModel = _ayarlar.SonModel;
        _ayarlar = yeni;
        AyarlariKaydet();
        _servis.Sicaklik = _ayarlar.Sicaklik;
        _servis.BaglamMesajSiniri = _ayarlar.BaglamMesajSiniri;

        // Özel rolün talimatı değişmiş olabilir: kutu yeniden doldurulur, seçili rol yeniden uygulanır.
        var secili = (_personaKutusu.SelectedItem as Persona)?.Id ?? PersonaKatalogu.VarsayilanId;
        PersonaKutusunuDoldur(secili);
        if (_personaKutusu.SelectedItem is Persona persona) PersonaUygula(persona, kullaniciSecti: false, talimatiDegistir: true);

        // Varsayılan model değiştirildiyse hemen seçilir.
        if (_ayarlar.SonModel != eskiModel && _modelKutusu.Items.Contains(_ayarlar.SonModel))
            _modelKutusu.SelectedItem = _ayarlar.SonModel;

        TemayiUygula(_ayarlar.KoyuMu(SistemTemasi.KoyuMu()));
        KodPaneliAyariniUygula();
        KontrolleriGuncelle();
    }

    /// <summary>Ctrl+T ve /tema: açık/koyu arasında geçer; seçim artık "Sistem" değil, açıkça seçilen temadır.</summary>
    internal void TemayiDegistir(bool koyu)
    {
        _ayarlar.TemaModu = koyu ? TemaModu.Koyu : TemaModu.Acik;
        TemayiUygula(koyu);
        AyarlariKaydet();
    }

    /// <summary>
    /// Temayı uygular: tüm kontrolleri yeniden boyar ve başlık çubuğunu ayarlar. <paramref name="kaydet"/> false ise
    /// (Ayarlar penceresindeki önizleme) tercih dosyaya yazılmaz.
    /// </summary>
    internal void TemayiUygula(bool koyu, bool kaydet = true)
    {
        Tema.Koyu = koyu;
        if (kaydet && _ayarlar.KoyuTema != koyu)
        {
            _ayarlar.KoyuTema = koyu;
            AyarlariKaydet();
        }
        SuspendLayout();
        Tema.AgacaUygula(this);
        ResumeLayout(true);
        Tema.BaslikCubugunuAyarla(this);
        Refresh();
    }

    /// <summary>Windows ayarı değişti (ör. koyu moda geçildi); "Sistem" teması seçiliyse uygulama da değişir.</summary>
    private void SistemAyariDegisti(object? sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (e.Category != Microsoft.Win32.UserPreferenceCategory.General) return;
        UiDe(() =>
        {
            if (_ayarlar.TemaModu != TemaModu.Sistem) return;
            var koyu = SistemTemasi.KoyuMu();
            if (koyu != Tema.Koyu) Calistir(() => TemayiUygula(koyu));
        });
    }
}

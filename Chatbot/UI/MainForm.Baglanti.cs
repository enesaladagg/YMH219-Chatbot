using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI.Controls;
using Chatbot.UI.Dialogs;

namespace Chatbot.UI;

/// <summary>
/// Bağlantı hapına tıklanınca açılan "Bağlantı bilgisi" kartı, hapın ipucu ve model listesindeki boyut rozetleri.
/// Amaç, yanıtların gerçek bir modelden (ör. bu bilgisayarda çalışan Ollama + qwen2.5:3b) geldiğini görünür ve
/// doğrulanabilir kılmaktır: sürüm, model ayrıntısı, GPU kullanımı, gecikme ve son yanıtın hızı.
/// </summary>
public sealed partial class MainForm
{
    private readonly BaglantiKarti _baglantiKarti = new();
    private AcilirKart? _acilirKart;
    private BaglantiBilgisi? _sonBaglantiBilgisi;
    private Task? _bilgiTazeleme;

    /// <summary>Model adı → parametre boyutu ("qwen2.5:3b" → "3.1B"); model kutusunda rozet olarak çizilir.</summary>
    private readonly Dictionary<string, string> _modelRozetleri = new();

    private string SaglayiciAdresi => Bulut ? _ayarlar.BulutAdresi : _ayarlar.OllamaAdresi;

    /// <summary>Son yanıtın ölçümleri: bu oturumda alınan son yanıt, yoksa açık sohbetteki son ölçümlü yanıt.</summary>
    private YanitIstatistigi? SonYanitIstatistigi =>
        _servis.SonIstatistik ?? _servis.Gecmis.LastOrDefault(m => m.Istatistik is not null)?.Istatistik;

    /// <summary>Kartı hapın altında açar ve bilgileri hemen tazeler. Kart kapanınca odak mesaj kutusuna döner.</summary>
    private void BaglantiKartiniAc()
    {
        if (_acilirKart is null)
        {
            _acilirKart = new AcilirKart(_baglantiKarti);
            _acilirKart.Closed += (_, _) =>
            {
                if (!IsDisposed) _girdi.Kutu.Focus();
            };
            _baglantiKarti.YenidenSina.Click += (_, _) => Calistir(BaglantiBilgisiniTazeleAsync);
            _baglantiKarti.AyarlarButonu.Click += (_, _) =>
            {
                _acilirKart.Close();
                BeginInvoke(() => Calistir(() => AyarlariAc(bolum: AyarBolumu.Baglanti)));
            };
        }
        BaglantiKartiniGuncelle();
        Tema.AgacaUygula(_baglantiKarti);
        _acilirKart.Show(_durum, new Point(0, _durum.Height + Px(6)));
        Calistir(BaglantiBilgisiniTazeleAsync);
    }

    /// <summary>Kart açık olsun olmasın içeriğini son bilgilerle yeniler (ör. yeni yanıt gelince).</summary>
    private void BaglantiKartiniGuncelle() =>
        _baglantiKarti.Goster(_sonBaglantiBilgisi, Bulut, SaglayiciAdresi,
            string.IsNullOrWhiteSpace(_servis.Model) ? null : _servis.Model, SonYanitIstatistigi);

    /// <summary>Süren bir tazeleme varsa onu bekler; yoksa yenisini başlatır ("Yeniden sına" art arda basılabilir).</summary>
    private Task BaglantiBilgisiniTazeleAsync()
    {
        if (_bilgiTazeleme is { IsCompleted: false }) return _bilgiTazeleme;
        _bilgiTazeleme = BaglantiBilgisiTopla();
        return _bilgiTazeleme;
    }

    private async Task BaglantiBilgisiTopla()
    {
        var saglayici = _saglayici;
        _baglantiKarti.YenidenSina.Enabled = false;
        _baglantiKarti.YenidenSina.Text = "Sınanıyor…";
        try
        {
            var bilgi = await BaglantiDenetleyici.DenetleAsync(saglayici, SaglayiciAdresi,
                string.IsNullOrWhiteSpace(_servis.Model) ? null : _servis.Model, _kapanis.Token);
            if (IsDisposed || saglayici != _saglayici) return;
            _sonBaglantiBilgisi = bilgi;

            // Hap, sınamanın sonucunu da yansıtsın (ör. Ollama sonradan kapatıldıysa kırmızıya döner).
            if (!bilgi.Basarili) BaglantiHatasiGoster(new SohbetHatasi(HataTuru.BaglantiYok, bilgi.Hata!));
            else if (bilgi.ModelSayisi > 0 && _durum.Durum != BaglantiDurumu.Bagli && !_modellerYukleniyor) BaglantiBasarili();
            if (bilgi.Basarili) BaglantiIpucunuGuncelle(bilgi);
            BaglantiKartiniGuncelle();

            if (bilgi.Basarili && saglayici is IModelBilgisiSaglayici ek)
                RozetleriGuncelle(await ek.ModelOzetleriAsync(_kapanis.Token));
        }
        catch (SohbetHatasi)
        {
            // Pencere kapanırken iptal edildi.
        }
        finally
        {
            if (!IsDisposed)
            {
                _baglantiKarti.YenidenSina.Text = "Yeniden sına";
                _baglantiKarti.YenidenSina.Enabled = true;
            }
        }
    }

    /// <summary>
    /// Hapın ipucu: fare üzerine gelince kısa özet. Ör.
    /// "Ollama 0.40.23 · bu bilgisayarda (localhost) / qwen2.5:3b · Qwen2 · 3.1B parametre · Q4_K_M / GPU %100 · 2,0 GB VRAM".
    /// </summary>
    private void BaglantiIpucunuGuncelle(BaglantiBilgisi bilgi)
    {
        var satirlar = new List<string>
        {
            Bulut
                ? $"Bulut API · {BaglantiDenetleyici.Sunucu(SaglayiciAdresi)}"
                : $"Ollama{(bilgi.Surum is { } s ? " " + s : "")} · {(bilgi.Yerel ? "bu bilgisayarda (localhost)" : SaglayiciAdresi)}"
        };
        if (bilgi.ModelAyrintisi is { } ayrinti) satirlar.Add(ayrinti.Ozet());
        else if (bilgi.Model is { } model) satirlar.Add(model);
        if (bilgi.Yuklu is { } yuklu) satirlar.Add(yuklu.CalistigiYer);
        if (SonYanitIstatistigi is { TokenHizi: { } hiz }) satirlar.Add($"Son yanıt: {hiz:0} token/sn");
        satirlar.Add("Ayrıntılar için tıklayın");
        _ipucu.SetToolTip(_durum, string.Join("\n", satirlar));
    }

    /// <summary>Model kutusundaki her modelin yanına parametre boyutunu ("3.1B") rozet olarak yazdırır.</summary>
    private void RozetleriGuncelle(IReadOnlyList<ModelAyrintisi> ozetler)
    {
        if (IsDisposed) return;
        _modelRozetleri.Clear();
        foreach (var ozet in ozetler)
            if (!string.IsNullOrWhiteSpace(ozet.ParametreBoyutu)) _modelRozetleri[ozet.Ad] = ozet.ParametreBoyutu;
        _modelKutusu.Invalidate();
    }

    /// <summary>Yanıt gelince son yanıt bilgisi kartta ve ipucunda güncellenir.</summary>
    private void YanitSonrasiBaglantiyiGuncelle()
    {
        BaglantiKartiniGuncelle();
        if (_sonBaglantiBilgisi is { Basarili: true } bilgi) BaglantiIpucunuGuncelle(bilgi);
    }
}

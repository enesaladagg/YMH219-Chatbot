using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Sohbet mantığının tamamı burada kapsüllenir: konuşma geçmişini tutar, sistem talimatını ekler,
/// bağlamı sınırlar ve isteği seçili LLM sağlayıcısına iletir. Arayüz yalnızca bu sınıfla konuşur.
/// </summary>
public sealed class ChatServisi
{
    private readonly List<Mesaj> _gecmis = new();
    private ILlmSaglayici _saglayici;
    private int _baglamMesajSiniri = 20;
    private int _baglamKarakterSiniri = 24_000;

    public ChatServisi(ILlmSaglayici saglayici, string model, string? sistemTalimati = null)
    {
        _saglayici = saglayici ?? throw new ArgumentNullException(nameof(saglayici));
        Model = model;
        SistemTalimati = sistemTalimati;
    }

    /// <summary>Kullanıcı ve asistan mesajları, eklenme sırasıyla.</summary>
    public IReadOnlyList<Mesaj> Gecmis => _gecmis;

    public ILlmSaglayici Saglayici
    {
        get => _saglayici;
        set => _saglayici = value ?? throw new ArgumentNullException(nameof(value));
    }

    public string Model { get; set; }

    /// <summary>Botun rolünü belirleyen talimat; her isteğin başına "system" mesajı olarak eklenir.</summary>
    public string? SistemTalimati { get; set; }

    public double Sicaklik { get; set; } = 0.7;

    /// <summary>Modele gönderilecek en fazla geçmiş mesaj sayısı.</summary>
    public int BaglamMesajSiniri
    {
        get => _baglamMesajSiniri;
        set => _baglamMesajSiniri = value >= 2 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Modele gönderilecek geçmişin yaklaşık karakter üst sınırı.</summary>
    public int BaglamKarakterSiniri
    {
        get => _baglamKarakterSiniri;
        set => _baglamKarakterSiniri = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Bir yanıt beklenirken true olur; aynı anda ikinci istek gönderilemez.</summary>
    public bool Mesgul { get; private set; }

    /// <summary>Son istekte bağlam sınırı yüzünden modele gönderilmeyen eski mesaj sayısı.</summary>
    public int SonKirpilanMesajSayisi { get; private set; }

    public event EventHandler? GecmisDegisti;

    /// <summary>
    /// Kullanıcı mesajını geçmişe ekler, modele gönderir ve yanıtı geçmişe ekleyip döndürür.
    /// Hata olursa kullanıcı mesajı geri alınır; böylece geçmiş tutarlı kalır ve mesaj yeniden gönderilebilir.
    /// </summary>
    /// <exception cref="SohbetHatasi">Servis yanıt veremezse.</exception>
    public async Task<Mesaj> GonderAsync(string metin, CancellationToken iptal = default)
    {
        if (string.IsNullOrWhiteSpace(metin))
            throw new ArgumentException("Boş mesaj gönderilemez.", nameof(metin));
        if (Mesgul)
            throw new InvalidOperationException("Önceki yanıt henüz tamamlanmadı.");
        if (string.IsNullOrWhiteSpace(Model))
            throw new SohbetHatasi(HataTuru.ModelBulunamadi, "Henüz bir model seçilmedi.");

        var kullaniciMesaji = Mesaj.Kullanici(metin.Trim());
        _gecmis.Add(kullaniciMesaji);
        GecmisDegisti?.Invoke(this, EventArgs.Empty);
        Mesgul = true;
        try
        {
            var yanit = await _saglayici.YanitAlAsync(IstekOlustur(), iptal);
            var asistanMesaji = Mesaj.Asistan(yanit);
            _gecmis.Add(asistanMesaji);
            return asistanMesaji;
        }
        catch
        {
            _gecmis.Remove(kullaniciMesaji);
            throw;
        }
        finally
        {
            Mesgul = false;
            GecmisDegisti?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Konuşma geçmişini siler; sistem talimatı ve model korunur.</summary>
    public void Temizle()
    {
        if (Mesgul) throw new InvalidOperationException("Yanıt beklenirken geçmiş temizlenemez.");
        _gecmis.Clear();
        SonKirpilanMesajSayisi = 0;
        GecmisDegisti?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Sistem talimatı + sınıra sığan en yeni geçmiş mesajları.</summary>
    internal SohbetIstegi IstekOlustur()
    {
        var baglam = BaglamYoneticisi.Kirp(_gecmis, BaglamMesajSiniri, BaglamKarakterSiniri);
        SonKirpilanMesajSayisi = _gecmis.Count - baglam.Count;

        var mesajlar = new List<Mesaj>(baglam.Count + 1);
        if (!string.IsNullOrWhiteSpace(SistemTalimati))
            mesajlar.Add(Mesaj.Sistem(SistemTalimati.Trim()));
        mesajlar.AddRange(baglam);
        return new SohbetIstegi(Model, mesajlar, Sicaklik);
    }
}

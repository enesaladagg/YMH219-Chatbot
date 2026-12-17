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

    /// <summary>
    /// Son yanıtın ölçümleri (model, süre ve sağlayıcı bildirdiyse token sayısı/hızı). Aynı bilgi yanıt mesajının
    /// <see cref="Mesaj.Istatistik"/> alanına da yazılır. Henüz yanıt alınmadıysa null.
    /// </summary>
    public YanitIstatistigi? SonIstatistik { get; private set; }

    public event EventHandler? GecmisDegisti;

    /// <summary>
    /// Kullanıcı mesajını geçmişe ekler, modele gönderir ve yanıtı geçmişe ekleyip döndürür.
    /// Hata olursa kullanıcı mesajı geri alınır; böylece geçmiş tutarlı kalır ve mesaj yeniden gönderilebilir.
    /// </summary>
    /// <exception cref="SohbetHatasi">Servis yanıt veremezse.</exception>
    public async Task<Mesaj> GonderAsync(string metin, CancellationToken iptal = default)
    {
        var kullaniciMesaji = KullaniciMesajiEkle(metin);
        Mesgul = true;
        try
        {
            var sure = System.Diagnostics.Stopwatch.StartNew();
            var yanit = await _saglayici.YanitAlAsync(IstekOlustur(), iptal);
            var asistanMesaji = Mesaj.Asistan(yanit) with { Istatistik = IstatistikOlustur(sure.Elapsed) };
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

    /// <summary>
    /// GonderAsync'in akışlı hâli: her yeni parça geldiğinde <paramref name="parcaGeldi"/> o ana kadarki
    /// tam metinle çağrılır. Kullanıcı yanıtı durdurursa (iptal) o ana kadar gelen kısım
    /// Kesildi=true olarak geçmişe eklenir; hiç parça gelmediyse kullanıcı mesajı geri alınır.
    /// </summary>
    /// <exception cref="SohbetHatasi">Servis yanıt veremezse veya hiç parça gelmeden iptal edilirse.</exception>
    public async Task<Mesaj> GonderAkisAsync(string metin, Action<string>? parcaGeldi, CancellationToken iptal = default)
    {
        var kullaniciMesaji = KullaniciMesajiEkle(metin);
        return await AkisIleYanitlaAsync(kullaniciMesaji, parcaGeldi, iptal);
    }

    /// <summary>
    /// Son asistan yanıtını siler ve aynı kullanıcı mesajı için yeni bir yanıt üretir.
    /// Yeni yanıt alınamazsa eski yanıt geri konur.
    /// </summary>
    public async Task<Mesaj> SonYanitiYenidenUretAsync(Action<string>? parcaGeldi, CancellationToken iptal = default)
    {
        if (Mesgul) throw new InvalidOperationException("Önceki yanıt henüz tamamlanmadı.");
        if (_gecmis.Count < 2 || _gecmis[^1].Rol != MesajRolu.Asistan)
            throw new InvalidOperationException("Yeniden üretilecek bir yanıt yok.");

        var eskiYanit = _gecmis[^1];
        _gecmis.RemoveAt(_gecmis.Count - 1);
        GecmisDegisti?.Invoke(this, EventArgs.Empty);
        try
        {
            return await AkisIleYanitlaAsync(null, parcaGeldi, iptal);
        }
        catch
        {
            _gecmis.Add(eskiYanit);
            GecmisDegisti?.Invoke(this, EventArgs.Empty);
            throw;
        }
    }

    private Mesaj KullaniciMesajiEkle(string metin)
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
        return kullaniciMesaji;
    }

    /// <param name="geriAlinacak">Hata olursa geçmişten çıkarılacak kullanıcı mesajı (yeniden üretmede null).</param>
    private async Task<Mesaj> AkisIleYanitlaAsync(Mesaj? geriAlinacak, Action<string>? parcaGeldi, CancellationToken iptal)
    {
        if (string.IsNullOrWhiteSpace(Model))
            throw new SohbetHatasi(HataTuru.ModelBulunamadi, "Henüz bir model seçilmedi.");

        Mesgul = true;
        var birikmis = new System.Text.StringBuilder();
        var sure = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await foreach (var parca in _saglayici.AkisAsync(IstekOlustur(), iptal))
            {
                birikmis.Append(parca);
                parcaGeldi?.Invoke(birikmis.ToString());
            }
            var asistanMesaji = Mesaj.Asistan(birikmis.ToString().Trim()) with { Istatistik = IstatistikOlustur(sure.Elapsed) };
            _gecmis.Add(asistanMesaji);
            return asistanMesaji;
        }
        catch (SohbetHatasi hata) when (hata.Tur == HataTuru.Iptal && birikmis.ToString().Trim().Length > 0)
        {
            // Kullanıcı durdurdu ama bir kısım yazılmıştı: o kısım boşa gitmesin.
            var yarim = Mesaj.Asistan(birikmis.ToString().Trim()) with { Kesildi = true, Istatistik = IstatistikOlustur(sure.Elapsed) };
            _gecmis.Add(yarim);
            return yarim;
        }
        catch
        {
            if (geriAlinacak is not null) _gecmis.Remove(geriAlinacak);
            throw;
        }
        finally
        {
            Mesgul = false;
            GecmisDegisti?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Yanıtın ölçümlerini birleştirir: toplam süreyi burada ölçtüğümüz süre verir (her sağlayıcıda çalışır),
    /// token sayısı ve üretim süresi ise sağlayıcı bildiriyorsa (<see cref="IYanitIstatistigiVeren"/>) ondan alınır.
    /// </summary>
    private YanitIstatistigi IstatistikOlustur(TimeSpan gecen)
    {
        var saglayicinin = (_saglayici as IYanitIstatistigiVeren)?.SonIstatistik;
        SonIstatistik = (saglayicinin ?? new YanitIstatistigi()) with { Model = Model, ToplamSure = gecen };
        return SonIstatistik;
    }

    /// <summary>Konuşma geçmişini siler; sistem talimatı ve model korunur.</summary>
    public void Temizle()
    {
        if (Mesgul) throw new InvalidOperationException("Yanıt beklenirken geçmiş temizlenemez.");
        _gecmis.Clear();
        SonKirpilanMesajSayisi = 0;
        GecmisDegisti?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Kayıtlı bir sohbeti açmak için geçmişi verilen mesajlarla değiştirir.
    /// Yalnızca kullanıcı ve asistan mesajları kabul edilir; sistem talimatı ayrıca SistemTalimati'na verilir.
    /// </summary>
    /// <exception cref="InvalidOperationException">Yanıt beklenirken.</exception>
    /// <exception cref="ArgumentException">Listede boş mesaj veya sistem mesajı varsa (geçmiş değişmez).</exception>
    public void GecmisiYukle(IEnumerable<Mesaj> mesajlar)
    {
        ArgumentNullException.ThrowIfNull(mesajlar);
        if (Mesgul) throw new InvalidOperationException("Yanıt beklenirken geçmiş değiştirilemez.");

        // Önce kopyalayıp denetle; hata varsa mevcut geçmiş bozulmasın.
        var yeni = mesajlar.ToList();
        foreach (var mesaj in yeni)
        {
            if (mesaj is null || mesaj.Icerik is null)
                throw new ArgumentException("Geçmişte boş mesaj olamaz.", nameof(mesajlar));
            if (mesaj.Rol is not (MesajRolu.Kullanici or MesajRolu.Asistan))
                throw new ArgumentException("Geçmişte yalnızca kullanıcı ve asistan mesajları olabilir.", nameof(mesajlar));
        }

        _gecmis.Clear();
        _gecmis.AddRange(yeni);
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

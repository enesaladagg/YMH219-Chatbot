using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>Sohbet aramasında bulunan tek bir sohbet (yan paneldeki bir satır).</summary>
/// <param name="Eslesme">
/// Mesaj içeriğinde bulunan yerin çevresinden kısa, tek satırlık alıntı ("…kapsülleme bir sınıfın…").
/// Aranan sözcüklerin hepsi başlıkta geçiyorsa veya arama boşsa null.
/// </param>
public sealed record AramaSonucu(Guid Id, string Baslik, DateTime GuncellemeZamani, int MesajSayisi, string? Eslesme);

/// <summary>
/// Kayıtlı sohbetlerde başlığa ve mesaj içeriklerine göre arama yapar. Arayüzden bağımsızdır.
/// <list type="bullet">
/// <item>Büyük/küçük harf ve Türkçe işaretler önemsenmez: "ogrenci" → "Öğrenci", "istanbul" → "İSTANBUL".</item>
/// <item>Birden çok sözcük yazılırsa hepsi aynı sohbette (başlıkta veya herhangi bir mesajda) geçmelidir (VE).</item>
/// <item>Boş arama tüm sohbetleri döndürür. Sonuçlar en son güncellenen en başta olacak şekilde sıralanır.</item>
/// </list>
/// Kullanıcı her harf yazdığında arama yapıldığı için okunan sohbetler bellekte tutulur; dosyanın son
/// yazılma zamanı değişmediyse dosya yeniden okunmaz.
/// </summary>
public sealed class SohbetArayici
{
    /// <summary>Alıntının yaklaşık uzunluğu (karakter).</summary>
    public const int AlintiUzunlugu = 60;

    /// <summary>Alıntıda bulunan sözcükten önce gösterilen en fazla karakter sayısı.</summary>
    private const int OncekiBaglam = 15;

    private static readonly char[] Bosluklar = { ' ', '\n', '\r', '\t' };

    private readonly SohbetDeposu _depo;
    private Dictionary<string, OnbellekKaydi> _onbellek = new();

    public SohbetArayici(SohbetDeposu depo)
    {
        _depo = depo ?? throw new ArgumentNullException(nameof(depo));
    }

    /// <summary>Sorguya uyan sohbetler, en yeni başta. Bozuk veya okunamayan dosyalar atlanır.</summary>
    public IReadOnlyList<AramaSonucu> Ara(string? sorgu)
    {
        var sozcukler = TurkceMetin.AramaIcinSadelestir(sorgu ?? "")
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        var sonuclar = new List<AramaSonucu>();
        foreach (var kayit in KayitlariOku())
        {
            var sohbet = kayit.Sohbet;
            if (!Eslesir(kayit, sozcukler, out var alinti)) continue;
            sonuclar.Add(new AramaSonucu(sohbet.Id, sohbet.Baslik, sohbet.GuncellemeZamani, sohbet.Mesajlar.Count, alinti));
        }
        return sonuclar.OrderByDescending(s => s.GuncellemeZamani).ToList();
    }

    /// <summary>
    /// Her sözcük başlıkta veya bir mesajda geçmeli. Alıntı, başlıkta bulunmayan ilk sözcüğün
    /// mesajlarda ilk geçtiği yerden alınır.
    /// </summary>
    private static bool Eslesir(OnbellekKaydi kayit, string[] sozcukler, out string? alinti)
    {
        alinti = null;
        foreach (var sozcuk in sozcukler)
        {
            if (kayit.SadeBaslik.Contains(sozcuk, StringComparison.Ordinal)) continue;

            var bulundu = false;
            for (var i = 0; i < kayit.SadeMesajlar.Length; i++)
            {
                var konum = kayit.SadeMesajlar[i].IndexOf(sozcuk, StringComparison.Ordinal);
                if (konum < 0) continue;
                alinti ??= AlintiAl(kayit.Sohbet.Mesajlar[i].Icerik, konum, sozcuk.Length);
                bulundu = true;
                break;
            }
            if (!bulundu) return false;
        }
        return true;
    }

    /// <summary>
    /// Bulunan yerin çevresinden en fazla ~60 karakter alır: bulunan sözcükten önce kısa bir bağlam
    /// (dar panelde de sözcük görünsün diye), sonra devamı. Kesim sözcük ortasına denk gelmez;
    /// satır sonları ve fazla boşluklar tek boşluğa iner, metin kesildiyse başına/sonuna "…" eklenir.
    /// Ör. "…bir sınıfın verilerini gizleyip yalnızca…".
    /// </summary>
    internal static string AlintiAl(string metin, int konum, int uzunluk)
    {
        var bas = Math.Max(0, konum - OncekiBaglam);
        var son = Math.Min(metin.Length, bas + Math.Max(AlintiUzunlugu, OncekiBaglam + uzunluk));

        // Sözcük ortasından başlamasın/bitmesin: baştaki yarım sözcük atlanır, sondaki yarım sözcük kesilir.
        if (bas > 0)
        {
            var bosluk = metin.IndexOfAny(Bosluklar, bas, konum - bas);
            if (bosluk >= 0) bas = bosluk + 1;
        }
        var bulunanSonu = konum + uzunluk;
        if (son < metin.Length && son > bulunanSonu)
        {
            var bosluk = metin.LastIndexOfAny(Bosluklar, son - 1, son - bulunanSonu);
            if (bosluk >= 0) son = bosluk;
        }

        // Emoji gibi iki parçalı (surrogate) karakterler ortasından bölünmesin.
        if (bas > 0 && char.IsLowSurrogate(metin[bas])) bas--;
        if (son < metin.Length && char.IsLowSurrogate(metin[son])) son++;

        var parca = string.Join(' ', metin[bas..son].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return (bas > 0 ? "…" : "") + parca + (son < metin.Length ? "…" : "");
    }

    /// <summary>Klasördeki sohbetleri okur; değişmemiş dosyalar için bellekteki kopya kullanılır.</summary>
    private List<OnbellekKaydi> KayitlariOku()
    {
        var yeni = new Dictionary<string, OnbellekKaydi>();
        if (Directory.Exists(_depo.Klasor))
        {
            foreach (var dosya in Directory.EnumerateFiles(_depo.Klasor, "*.json"))
            {
                if (!Guid.TryParse(Path.GetFileNameWithoutExtension(dosya), out var id)) continue;
                var zaman = File.GetLastWriteTimeUtc(dosya);
                if (!_onbellek.TryGetValue(dosya, out var kayit) || kayit.DosyaZamani != zaman)
                {
                    var sohbet = _depo.Yukle(id); // Bozuksa null döner ve dosya "*.bozuk" olarak ayrılır.
                    if (sohbet is null) continue;
                    kayit = new OnbellekKaydi(sohbet, zaman);
                }
                yeni[dosya] = kayit;
            }
        }
        _onbellek = yeni; // Silinen sohbetler bellekten de düşer.
        return yeni.Values.ToList();
    }

    /// <summary>Okunmuş bir sohbet ve aramada kullanılan sadeleştirilmiş başlık/mesaj metinleri.</summary>
    private sealed class OnbellekKaydi
    {
        public OnbellekKaydi(Sohbet sohbet, DateTime dosyaZamani)
        {
            Sohbet = sohbet;
            DosyaZamani = dosyaZamani;
            SadeBaslik = TurkceMetin.AramaIcinSadelestir(sohbet.Baslik);
            SadeMesajlar = sohbet.Mesajlar.Select(m => TurkceMetin.AramaIcinSadelestir(m.Icerik)).ToArray();
        }

        public Sohbet Sohbet { get; }
        public DateTime DosyaZamani { get; }
        public string SadeBaslik { get; }
        public string[] SadeMesajlar { get; }
    }
}

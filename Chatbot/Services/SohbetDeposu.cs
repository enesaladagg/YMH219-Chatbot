using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Kayıtlı sohbetleri yönetir. Her sohbet ayrı bir dosyadır: sohbetler/{id}.json.
/// Tek dosya yerine ayrı dosyalar sayesinde bir dosya bozulsa bile diğer sohbetler etkilenmez.
/// </summary>
public sealed class SohbetDeposu
{
    public const string KlasorAdi = "sohbetler";
    public const int BaslikUzunlugu = 40;

    public SohbetDeposu(UygulamaKlasoru klasor)
    {
        Klasor = klasor.Yol(KlasorAdi);
    }

    /// <summary>Sohbet dosyalarının bulunduğu klasör.</summary>
    public string Klasor { get; }

    /// <summary>
    /// Sohbeti kaydeder (varsa üzerine yazar). <paramref name="zamaniGuncelle"/> true ise
    /// GuncellemeZamani şimdiki zaman yapılır; böylece sohbet listede en üste çıkar.
    /// </summary>
    /// <returns>Dosyaya yazılamazsa false.</returns>
    public bool Kaydet(Sohbet sohbet, bool zamaniGuncelle = true)
    {
        ArgumentNullException.ThrowIfNull(sohbet);
        if (zamaniGuncelle) sohbet.GuncellemeZamani = DateTime.Now;
        try
        {
            JsonDosyasi.Yaz(DosyaYolu(sohbet.Id), sohbet);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Sohbeti okur. Yoksa veya bozuksa null döner (bozuk dosya "*.bozuk" olarak ayrılır).</summary>
    public Sohbet? Yukle(Guid id)
    {
        var yol = DosyaYolu(id);
        var sohbet = JsonDosyasi.Oku<Sohbet>(yol);
        if (sohbet is null) return null;
        if (sohbet.SorunBul() is not null)
        {
            JsonDosyasi.BozukOlarakAyir(yol);
            return null;
        }
        sohbet.Id = id; // Dosya adı esas alınır.
        if (string.IsNullOrWhiteSpace(sohbet.Baslik)) sohbet.Baslik = Sohbet.VarsayilanBaslik;
        sohbet.Model ??= "";
        return sohbet;
    }

    /// <summary>Tüm sohbetlerin özetleri, en son güncellenen en başta.</summary>
    public IReadOnlyList<SohbetOzeti> Listele()
    {
        if (!Directory.Exists(Klasor)) return Array.Empty<SohbetOzeti>();

        var ozetler = new List<SohbetOzeti>();
        foreach (var dosya in Directory.EnumerateFiles(Klasor, "*.json"))
        {
            if (!Guid.TryParse(Path.GetFileNameWithoutExtension(dosya), out var id)) continue;
            var sohbet = Yukle(id);
            if (sohbet is not null)
                ozetler.Add(new SohbetOzeti(sohbet.Id, sohbet.Baslik, sohbet.GuncellemeZamani, sohbet.Mesajlar.Count));
        }
        return ozetler.OrderByDescending(o => o.GuncellemeZamani).ToList();
    }

    /// <summary>Sohbet dosyasını siler. Dosya yoksa false döner.</summary>
    public bool Sil(Guid id)
    {
        var yol = DosyaYolu(id);
        if (!File.Exists(yol)) return false;
        File.Delete(yol);
        return true;
    }

    /// <summary>
    /// Kayıtlı bütün sohbet dosyalarını ({id}.json) siler; klasördeki başka dosyalara dokunmaz.
    /// </summary>
    /// <returns>Silinen sohbet sayısı.</returns>
    /// <exception cref="IOException">Bir dosya silinemezse (o ana kadar silinenler silinmiş kalır).</exception>
    public int TumunuSil()
    {
        if (!Directory.Exists(Klasor)) return 0;
        var sayi = 0;
        foreach (var dosya in Directory.EnumerateFiles(Klasor, "*.json").ToList())
        {
            if (!Guid.TryParse(Path.GetFileNameWithoutExtension(dosya), out _)) continue;
            File.Delete(dosya);
            sayi++;
        }
        return sayi;
    }

    /// <summary>
    /// İlk kullanıcı mesajından kısa, tek satırlık başlık üretir: satır sonları ve fazla boşluklar
    /// tek boşluğa iner, 40 karakterden uzunsa kesilip sonuna "…" eklenir.
    /// </summary>
    public static string OtomatikBaslik(string? ilkMesaj)
    {
        var tekSatir = string.Join(' ', (ilkMesaj ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (tekSatir.Length == 0) return Sohbet.VarsayilanBaslik;
        if (tekSatir.Length <= BaslikUzunlugu) return tekSatir;

        var uzunluk = BaslikUzunlugu;
        if (char.IsHighSurrogate(tekSatir[uzunluk - 1])) uzunluk--; // Emojiyi ortasından bölme.
        return tekSatir[..uzunluk].TrimEnd() + "…";
    }

    private string DosyaYolu(Guid id) => Path.Combine(Klasor, id.ToString() + ".json");
}

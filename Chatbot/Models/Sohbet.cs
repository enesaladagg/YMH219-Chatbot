namespace Chatbot.Models;

/// <summary>
/// Diske kaydedilen tek bir konuşma. Her sohbet sohbetler/{Id}.json dosyasında tutulur.
/// Mesajlar yalnızca kullanıcı ve asistan mesajlarıdır; sistem talimatı ayrı alanda saklanır.
/// </summary>
public sealed class Sohbet
{
    public const string VarsayilanBaslik = "Yeni sohbet";

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Baslik { get; set; } = VarsayilanBaslik;
    public string Model { get; set; } = "";

    /// <summary>Seçili rolün (persona) kimliği; ör. "genel", "ntp-ders", "ozel".</summary>
    public string? PersonaId { get; set; }

    /// <summary>Sohbet sırasında kullanılan sistem talimatı (özel rol için gerekli).</summary>
    public string? SistemTalimati { get; set; }

    public List<Mesaj> Mesajlar { get; set; } = new();
    public DateTime OlusturmaZamani { get; set; } = DateTime.Now;
    public DateTime GuncellemeZamani { get; set; } = DateTime.Now;

    /// <summary>
    /// Dosyadan okunan sohbeti denetler. Sorun yoksa null, varsa kullanıcıya gösterilecek açıklamayı döndürür.
    /// </summary>
    public string? SorunBul()
    {
        if (Id == Guid.Empty) return "Sohbet kimliği (id) eksik.";
        if (Mesajlar is null) return "Mesaj listesi bulunamadı.";
        for (var i = 0; i < Mesajlar.Count; i++)
        {
            var mesaj = Mesajlar[i];
            if (mesaj is null || mesaj.Icerik is null)
                return $"{i + 1}. mesajın içeriği eksik.";
            if (mesaj.Rol is not (MesajRolu.Kullanici or MesajRolu.Asistan))
                return $"{i + 1}. mesajın rolü geçersiz (yalnızca kullanıcı ve asistan olabilir).";
        }
        return null;
    }
}

/// <summary>Sohbet listesinde gösterilecek hafif özet; mesajların kendisini taşımaz.</summary>
public sealed record SohbetOzeti(Guid Id, string Baslik, DateTime GuncellemeZamani, int MesajSayisi);

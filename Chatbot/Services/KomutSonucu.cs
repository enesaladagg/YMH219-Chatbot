namespace Chatbot.Services;

/// <summary>Mesaj kutusuna yazılan metnin ne olduğu; arayüz bu türe göre işlem yapar.</summary>
public enum KomutTuru
{
    /// <summary>Komut değil, normal mesaj: Arguman modele gönderilecek metindir.</summary>
    KomutDegil,
    Yardim,
    Temizle,
    Yeni,
    Kaydet,
    DisaAktar,
    Tekrar,

    /// <summary>"/model" yalnız yazıldı: arayüz geçerli modeli göstermeli.</summary>
    ModelGoster,

    /// <summary>Arguman yeni model adıdır.</summary>
    ModelDegistir,

    /// <summary>"/rol" yalnız yazıldı: Mesaj rol listesini içerir.</summary>
    RolListele,

    /// <summary>Arguman seçilen rolün kimliğidir (ör. "ntp-ders").</summary>
    RolDegistir,

    /// <summary>"/sicaklik" yalnız yazıldı: arayüz geçerli sıcaklığı göstermeli.</summary>
    SicaklikGoster,

    /// <summary>Sayi yeni sıcaklık değeridir (0-2).</summary>
    SicaklikDegistir,

    /// <summary>Komut anlaşılamadı: Mesaj kullanıcıya gösterilecek açıklamadır.</summary>
    Hata
}

/// <summary>
/// KomutIsleyici'nin sonucu. Komutu çalıştırmaz, yalnızca ne istendiğini anlatır;
/// böylece ayrıştırma arayüzden bağımsız test edilebilir.
/// </summary>
/// <param name="Arguman">Normal mesaj metni, model adı, rol kimliği veya önerilen komut ("/temizle").</param>
/// <param name="Mesaj">Kullanıcıya gösterilecek metin (yardım, rol listesi, hata).</param>
/// <param name="Sayi">Sıcaklık değeri.</param>
public sealed record KomutSonucu(KomutTuru Tur, string Arguman = "", string Mesaj = "", double? Sayi = null)
{
    public bool KomutMu => Tur != KomutTuru.KomutDegil;
}

namespace Chatbot.Services;

/// <summary>Bir başlangıç önerisinin konusu. Arayüz her kategori için ayrı bir simge gösterir.</summary>
public enum OneriKategorisi
{
    Yazi,
    Kod,
    Ogrenme,
    Planlama,
    Fikir,
    Ceviri,
    Ozet,
    Matematik,
    GunlukHayat
}

/// <summary>Boş sohbet ekranındaki hazır başlangıç önerisi ("öneri çipi").</summary>
/// <param name="Baslik">Çipte görünen kısa yazı.</param>
/// <param name="Metin">Çipe tıklanınca mesaj kutusuna yazılan metin (kullanıcı düzenleyip gönderir).</param>
/// <param name="Kategori">Önerinin konusu.</param>
public sealed record Oneri(string Baslik, string Metin, OneriKategorisi Kategori);

/// <summary>
/// Karşılama ekranında gösterilen önerilerin havuzu. Uygulamanın yalnızca derslerle sınırlı olmadığını
/// göstermek için yazı, kod, öğrenme, planlama, çeviri, matematik ve günlük hayat gibi farklı konulardan
/// örnekler içerir. Ekran her boş gösterildiğinde <see cref="Sec"/> ile havuzdan birkaç öneri rastgele seçilir.
/// Arayüzden bağımsızdır; bu yüzden birim testleriyle denetlenir.
/// </summary>
public static class OneriKatalogu
{
    /// <summary>Tüm öneriler.</summary>
    public static IReadOnlyList<Oneri> Tumu { get; } = new[]
    {
        new Oneri("E-posta taslağı yaz",
            "Hocama, ödev teslim tarihini bir gün uzatmasını rica eden kibar ve kısa bir e-posta yaz.", OneriKategorisi.Yazi),
        new Oneri("Metnimi düzelt",
            "Aşağıdaki metnin yazım ve dil bilgisi hatalarını düzelt, anlamını değiştirme:\r\n", OneriKategorisi.Yazi),
        new Oneri("Python fonksiyonu yaz",
            "Python'da bir listedeki tekrar eden elemanları kaldıran bir fonksiyon yaz ve kısaca açıkla.", OneriKategorisi.Kod),
        new Oneri("Kodumu incele",
            "Aşağıdaki kodu incele; hataları ve iyileştirme önerilerini madde madde yaz:\r\n", OneriKategorisi.Kod),
        new Oneri("SQL sorgusu hazırla",
            "Ogrenciler tablosundan not ortalaması 70'in üzerindeki öğrencileri listeleyen bir SQL sorgusu yaz.", OneriKategorisi.Kod),
        new Oneri("Bir kavramı basitçe anlat",
            "Fotosentezi 10 yaşındaki bir çocuğa anlatır gibi basitçe açıkla.", OneriKategorisi.Ogrenme),
        new Oneri("Kapsüllemeyi örnekle açıkla",
            "C#'ta kapsüllemeyi (encapsulation) kısa bir sınıf örneğiyle açıkla.", OneriKategorisi.Ogrenme),
        new Oneri("Haftalık çalışma planı yap",
            "Matematik, fizik ve programlama sınavlarım var. Bana bir haftalık dengeli bir çalışma planı hazırla.", OneriKategorisi.Planlama),
        new Oneri("Bir günlük gezi planla",
            "İstanbul'da bir günlük, bütçe dostu bir gezi planı öner.", OneriKategorisi.Planlama),
        new Oneri("Proje fikri bul",
            "Üniversite öğrencilerinin yapabileceği 5 küçük yazılım projesi fikri öner.", OneriKategorisi.Fikir),
        new Oneri("Hediye fikri ver",
            "Kitap okumayı seven bir arkadaşım için 5 yaratıcı doğum günü hediyesi fikri ver.", OneriKategorisi.Fikir),
        new Oneri("İngilizceye çevir",
            "Şu cümleyi doğal bir İngilizceye çevir: \"Toplantıyı yarın sabaha erteleyebilir miyiz?\"", OneriKategorisi.Ceviri),
        new Oneri("Bir metni özetle",
            "Şu metni 3 maddede özetle:\r\n", OneriKategorisi.Ozet),
        new Oneri("Problemi adım adım çöz",
            "Bir tren saatte 80 km hızla gidiyor. 280 km'lik yolu kaç saatte alır? Adım adım çöz.", OneriKategorisi.Matematik),
        new Oneri("İndirimli fiyatı hesapla",
            "1250 TL'lik bir ürüne %18 indirim yapılırsa yeni fiyatı ne olur? İşlemi göster.", OneriKategorisi.Matematik),
        new Oneri("Pratik yemek tarifi öner",
            "Evde yumurta, patates ve soğan var. Bunlarla yapabileceğim pratik bir akşam yemeği tarifi öner.", OneriKategorisi.GunlukHayat),
        new Oneri("Daha iyi uyumak için",
            "Daha düzenli uyumak için uygulayabileceğim 5 pratik öneri ver.", OneriKategorisi.GunlukHayat),
    };

    /// <summary>
    /// Havuzdan <paramref name="adet"/> farklı öneri seçer. Önce her kategoriden en fazla bir öneri alınır
    /// (çipler çeşitli olsun); kategori yetmezse kalanlar diğer önerilerle tamamlanır.
    /// Havuzdakinden fazla istenirse havuzun tamamı (karışık sırayla) döner.
    /// </summary>
    /// <param name="rastgele">Seçimi yapan rastgele sayı üreteci; testlerde sabit tohumla verilir.</param>
    public static IReadOnlyList<Oneri> Sec(int adet, Random rastgele)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(adet);
        ArgumentNullException.ThrowIfNull(rastgele);

        // Fisher–Yates karıştırması: her sıralama eşit olasılıklı.
        var karisik = Tumu.ToArray();
        for (var i = karisik.Length - 1; i > 0; i--)
        {
            var j = rastgele.Next(i + 1);
            (karisik[i], karisik[j]) = (karisik[j], karisik[i]);
        }

        // 1. tur: her kategoriden birer tane. 2. tur: eksik kalırsa geri kalanlardan.
        var secilen = new List<Oneri>();
        var kategoriler = new HashSet<OneriKategorisi>();
        foreach (var oneri in karisik)
        {
            if (secilen.Count == adet) break;
            if (kategoriler.Add(oneri.Kategori)) secilen.Add(oneri);
        }
        foreach (var oneri in karisik)
        {
            if (secilen.Count == adet) break;
            if (!secilen.Contains(oneri)) secilen.Add(oneri);
        }
        return secilen;
    }
}

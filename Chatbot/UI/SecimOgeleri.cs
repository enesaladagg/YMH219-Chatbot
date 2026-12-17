using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.UI;

/// <summary>
/// Açılır seçim menüsündeki (rol ve model seçicileri) bir satır. Arayüzden bağımsız, sade bir veri kaydıdır;
/// çizimini <see cref="Controls.SecimMenusu"/> yapar.
/// </summary>
/// <param name="Id">Seçilince geri bildirilen kimlik (rol kimliği, model adı veya eylem kimliği).</param>
/// <param name="Baslik">Kalın yazılan ad ("Genel Asistan", "qwen2.5:3b").</param>
/// <param name="Aciklama">Adın altındaki tek satırlık gri açıklama; null ise satır tek satırlıdır.</param>
/// <param name="Simge">Segoe Fluent Icons simgesi (bkz. <see cref="Simgeler"/>); emoji değil.</param>
/// <param name="Rozet">Adın yanında küçük, yuvarlak rozet ("3.1B"); eylem satırlarında sağda kısayol ("F5").</param>
/// <param name="Ipucu">Açıklamanın sonunda yeşil renkte kısa durum bilgisi ("yüklü · GPU").</param>
internal sealed record SecimOgesi(string Id, string Baslik, string? Aciklama = null, string Simge = "", string? Rozet = null, string? Ipucu = null)
{
    /// <summary>true ise satırın üstüne ince bir ayırıcı çizgi çizilir (gruplar arasında).</summary>
    public bool AyiriciOncesi { get; init; }

    /// <summary>
    /// true ise bu bir seçenek değil, menünün altındaki bir eylemdir ("Model ekle…"): seçili hâle gelmez,
    /// onay işareti almaz ve daha sade çizilir.
    /// </summary>
    public bool Eylem { get; init; }
}

/// <summary>
/// Rol ve model menülerinin satırlarını hazırlayan, arayüzden bağımsız yardımcı metotlar (birim testleriyle denenir).
/// Rollerin simgeleri de burada seçilir: <see cref="Persona.Simge"/>'deki renkli emojiler her yazı tipinde
/// farklı göründüğü için arayüzde kullanılmaz; her role tek renkli bir Fluent simgesi eşlenir.
/// </summary>
internal static class SecimOgeleri
{
    // Menünün altındaki eylemlerin kimlikleri. "eylem:" öneki gerçek bir rol veya model adıyla karışmasın diye.
    public const string OzelDuzenleId = "eylem:ozel-duzenle";
    public const string ModelEkleId = "eylem:model-ekle";
    public const string YenileId = "eylem:yenile";
    public const string BaglantiAyarlariId = "eylem:baglanti-ayarlari";

    /// <summary>Özel rolün talimatı boşken açıklamada yazan çağrı.</summary>
    public const string BosOzelAciklama = "Kendi talimatınızı yazın";

    /// <summary>Özel rolün menüde ve üst çubukta görünen adı ("Özel" tek başına belirsiz kalıyor).</summary>
    public const string OzelRolAdi = "Özel rol";

    /// <summary>Rol kimliğine göre tek renkli simge; bilinmeyen roller için kişi simgesi.</summary>
    public static string PersonaSimgesi(string personaId) => personaId switch
    {
        PersonaKatalogu.VarsayilanId => Simgeler.Sohbet,
        "ntp-ders" => Simgeler.Egitim,
        "kod-inceleyici" => Simgeler.Kod,
        "cevirmen" => Simgeler.Ceviri,
        "ozetleyici" => Simgeler.Liste,
        "sinav-hazirlik" => Simgeler.Soru,
        PersonaKatalogu.OzelId => Simgeler.Kalem,
        _ => Simgeler.Kisi
    };

    /// <summary>Rolün menüde ve üst çubukta görünen adı.</summary>
    public static string PersonaAdi(Persona persona) => persona.Id == PersonaKatalogu.OzelId ? OzelRolAdi : persona.Ad;

    /// <summary>
    /// Rol menüsünün satırları: hazır roller, ayırıcı, "Özel rol" (açıklaması talimatın ilk kelimeleri) ve
    /// talimatı Ayarlar'da düzenleme eylemi.
    /// </summary>
    public static IReadOnlyList<SecimOgesi> PersonaOgeleri(IEnumerable<Persona> hazir, Persona ozel)
    {
        var ogeler = hazir.Select(p => new SecimOgesi(p.Id, p.Ad, p.Aciklama, PersonaSimgesi(p.Id))).ToList();
        ogeler.Add(new SecimOgesi(ozel.Id, OzelRolAdi, OzelAciklama(ozel.SistemTalimati), PersonaSimgesi(ozel.Id)) { AyiriciOncesi = true });
        ogeler.Add(new SecimOgesi(OzelDuzenleId, "Özel talimatı düzenle…", Simge: Simgeler.Ayarlar) { Eylem = true });
        return ogeler;
    }

    /// <summary>Özel rolün açıklaması: talimatın ilk kelimeleri ("Sen bir matematik öğretmenisin…") veya çağrı.</summary>
    public static string OzelAciklama(string? talimat) =>
        string.IsNullOrWhiteSpace(talimat) ? BosOzelAciklama : $"“{Kisalt(talimat, 44)}”";

    /// <summary>
    /// Metni tek satıra indirir (satır sonları ve fazla boşluklar tek boşluk olur) ve <paramref name="sinir"/>
    /// karakteri aşıyorsa kelime ortasından bölmeden kısaltıp sonuna "…" koyar.
    /// </summary>
    public static string Kisalt(string? metin, int sinir)
    {
        var tek = string.Join(' ', (metin ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (tek.Length <= sinir) return tek;
        var kesik = tek[..sinir];
        var bosluk = kesik.LastIndexOf(' ');
        // Kelime sınırı çok gerideyse (tek uzun kelime) kelimenin ortasından kesilir.
        if (bosluk > sinir / 2) kesik = kesik[..bosluk];
        return kesik.TrimEnd(' ', ',', '.', ';', ':') + "…";
    }

    /// <summary>
    /// Model menüsünün satırları. Her model için ad, parametre boyutu rozeti ("3.1B"), açıklama (aile · nicemleme ·
    /// dosya boyutu) ve o an belleğe yüklüyse "yüklü · GPU" ipucu. Altta sağlayıcıya göre eylemler yer alır.
    /// </summary>
    /// <param name="ayrintilar">Model adı → ayrıntı (Ollama'dan; bulutta boş).</param>
    /// <param name="yukluler">O an belleğe yüklü modeller (Ollama /api/ps; bulutta boş).</param>
    /// <param name="sunucu">Bulut sağlayıcının sunucu adı ("api.groq.com"); açıklamada gösterilir.</param>
    public static IReadOnlyList<SecimOgesi> ModelOgeleri(IReadOnlyList<string> modeller,
        IReadOnlyDictionary<string, ModelAyrintisi> ayrintilar, IReadOnlyList<YukluModel> yukluler, bool bulut, string? sunucu = null)
    {
        var ogeler = new List<SecimOgesi>();
        foreach (var model in modeller)
        {
            var ayrinti = ayrintilar.GetValueOrDefault(model);
            var yuklu = yukluler.FirstOrDefault(y => string.Equals(y.Ad, model, StringComparison.OrdinalIgnoreCase));
            ogeler.Add(new SecimOgesi(model, model, ModelAciklamasi(ayrinti, bulut, sunucu), bulut ? Simgeler.Bulut : Simgeler.Model,
                BosDegilse(ayrinti?.ParametreBoyutu), YukluIpucu(yuklu)));
        }

        if (!bulut)
            ogeler.Add(new SecimOgesi(ModelEkleId, "Model ekle…", Simge: Simgeler.Ekle) { Eylem = true, AyiriciOncesi = ogeler.Count > 0 });
        ogeler.Add(new SecimOgesi(YenileId, "Listeyi yenile", Simge: Simgeler.Yenile, Rozet: "F5") { Eylem = true, AyiriciOncesi = bulut && ogeler.Count > 0 });
        if (bulut)
            ogeler.Add(new SecimOgesi(BaglantiAyarlariId, "Bağlantı ayarları…", Simge: Simgeler.Ayarlar) { Eylem = true });
        return ogeler;
    }

    /// <summary>Modelin açıklama satırı: "Qwen2 · Q4_K_M · 1,9 GB"; bilgi yoksa nereden geldiği.</summary>
    public static string ModelAciklamasi(ModelAyrintisi? ayrinti, bool bulut, string? sunucu = null)
    {
        var parcalar = new List<string>();
        if (!string.IsNullOrWhiteSpace(ayrinti?.Aile)) parcalar.Add(char.ToUpperInvariant(ayrinti.Aile[0]) + ayrinti.Aile[1..]);
        if (!string.IsNullOrWhiteSpace(ayrinti?.Nicemleme)) parcalar.Add(ayrinti.Nicemleme);
        if (ayrinti?.DosyaBoyutu is > 0 and var boyut) parcalar.Add(Bicim.Boyut(boyut));
        if (parcalar.Count > 0) return string.Join(" · ", parcalar);
        return bulut ? (string.IsNullOrWhiteSpace(sunucu) ? "Bulut API" : $"Bulut · {sunucu}") : "Ollama · bu bilgisayarda kurulu";
    }

    /// <summary>Belleğe yüklü modelin kısa ipucu: "yüklü · GPU", "yüklü · CPU" veya "yüklü · GPU %60"; yüklü değilse null.</summary>
    public static string? YukluIpucu(YukluModel? yuklu) => yuklu?.GpuYuzdesi switch
    {
        null => null,
        >= 100 => "yüklü · GPU",
        <= 0 => "yüklü · CPU",
        var gpu => $"yüklü · GPU %{gpu}"
    };

    /// <summary>"Model ekle…" eyleminin açıklaması: indirme uygulamadan değil, terminalden yapılır.</summary>
    public static string ModelEklemeIpucu(string ornekModel) =>
        "Yeni bir model indirmek için terminalde şunu çalıştırın:\n" +
        $"ollama pull {ornekModel}\n" +
        "İndirme bitince üstteki yenile butonuna basın (F5); model bu listede görünür. " +
        "Diğer modeller: https://ollama.com/library";

    private static string? BosDegilse(string? metin) => string.IsNullOrWhiteSpace(metin) ? null : metin;
}

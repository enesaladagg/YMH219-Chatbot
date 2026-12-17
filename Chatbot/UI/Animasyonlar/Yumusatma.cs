namespace Chatbot.UI.Animasyonlar;

/// <summary>Bir animasyonun zaman içinde nasıl hızlanıp yavaşlayacağı (easing).</summary>
internal enum YumusatmaTuru
{
    /// <summary>Sabit hız. Dönen ve nabız gibi atan (döngülü) animasyonlarda kullanılır.</summary>
    Dogrusal,

    /// <summary>Hızlı başlar, yavaşlayarak durur ("ease-out cubic"). Üzerine gelme ve giriş animasyonları için.</summary>
    CikisKubik,

    /// <summary>Yavaş başlar, ortada hızlanır, yavaşlayarak durur ("ease-in-out quad"). Panel açma/kapama için.</summary>
    GirisCikisKare
}

/// <summary>
/// Animasyonların arayüzden bağımsız matematiği: yumuşatma (easing) eğrileri ve iki değer ya da iki renk
/// arasında ara değer bulma (doğrusal interpolasyon, "lerp"). Hiçbir kontrol veya zamanlayıcı kullanmaz;
/// bu yüzden birim testleriyle doğrudan denenebilir.
/// </summary>
internal static class Yumusatma
{
    /// <summary>
    /// 0..1 arasındaki zaman oranını (t) seçilen eğriye göre 0..1 arasındaki ilerlemeye çevirir.
    /// Aralık dışındaki t önce 0..1'e sıkıştırılır; t = 0 her zaman 0, t = 1 her zaman 1 verir.
    /// </summary>
    public static double Uygula(YumusatmaTuru tur, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return tur switch
        {
            YumusatmaTuru.CikisKubik => 1 - Math.Pow(1 - t, 3),
            YumusatmaTuru.GirisCikisKare => t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2,
            _ => t
        };
    }

    /// <summary>Geçen sürenin toplam süreye oranı (0..1). Süre 0 veya negatifse animasyon bitmiş sayılır.</summary>
    public static double Oran(double gecenMs, double sureMs) => sureMs <= 0 ? 1 : Math.Clamp(gecenMs / sureMs, 0, 1);

    /// <summary>a'dan b'ye t oranında ilerlemiş değer: t = 0 → a, t = 1 → b, t = 0,5 → tam orta.</summary>
    public static double Ara(double a, double b, double t) => a + (b - a) * t;

    /// <summary>
    /// İki renk arasında ara renk: kırmızı, yeşil, mavi ve saydamlık (alfa) kanalları ayrı ayrı
    /// <see cref="Ara(double, double, double)"/> ile karıştırılır. t 0..1 dışına taşarsa sıkıştırılır.
    /// </summary>
    public static Color RenkAra(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            Kanal(a.A, b.A, t),
            Kanal(a.R, b.R, t),
            Kanal(a.G, b.G, t),
            Kanal(a.B, b.B, t));
    }

    /// <summary>Rengin saydamlığını 0..1 arasındaki bir katsayıyla çarpar (solma efektleri için).</summary>
    public static Color Saydamlastir(Color renk, double katsayi) =>
        Color.FromArgb(Kanal(0, renk.A, Math.Clamp(katsayi, 0, 1)), renk.R, renk.G, renk.B);

    private static int Kanal(int a, int b, double t) => (int)Math.Round(Ara(a, b, t));
}

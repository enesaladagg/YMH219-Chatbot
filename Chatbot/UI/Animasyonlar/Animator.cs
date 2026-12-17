using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Chatbot.UI.Animasyonlar;

/// <summary>
/// Uygulamadaki bütün animasyonları tek bir ortak zamanlayıcıyla (saniyede ~60 kare) yürütür.
/// <para>
/// Nasıl çalışır: <see cref="Baslat"/> veya <see cref="DonguBaslat"/> bir <see cref="Animasyon"/> oluşturup
/// listeye ekler ve zamanlayıcıyı çalıştırır. Her "tick"te listedeki animasyonlara geçen süre sorulur,
/// biten animasyonlar listeden çıkar. Liste boşalınca zamanlayıcı durur; yani hiçbir şey hareket
/// etmiyorsa işlemci hiç harcanmaz.
/// </para>
/// <para>
/// Windows'ta "Animasyon efektleri" kapalıysa (Erişilebilirlik → Görsel efektler) veya kontrol ekranda
/// değilse animasyon oynatılmaz: son hâl hemen uygulanır. Döngülü animasyonlar bu durumda sabit durur.
/// </para>
/// </summary>
internal static class Animator
{
    /// <summary>İki kare arası süre (ms). 15 ms ≈ saniyede 60 kare.</summary>
    public const int KareAraligiMs = 15;

    // Not: ImplicitUsings System.Threading.Timer'ı da getirdiği için tam ad yazılır.
    private static readonly System.Windows.Forms.Timer Zamanlayici = new() { Interval = KareAraligiMs };
    private static readonly List<Animasyon> Calisanlar = new();
    private static readonly Stopwatch Kronometre = Stopwatch.StartNew();

    static Animator()
    {
        Zamanlayici.Tick += (_, _) => Ilerlet();
    }

    /// <summary>
    /// Animasyonların kullandığı saat (ms). Testler ve ekran görüntüsü araçları zamanı elle ilerletmek için değiştirebilir.
    /// </summary>
    internal static Func<double> Saat { get; set; } = () => Kronometre.Elapsed.TotalMilliseconds;

    /// <summary>Testler için: null değilse Windows ayarı yerine bu değer kullanılır.</summary>
    internal static bool? AnimasyonlarZorla { get; set; }

    /// <summary>Windows'un "animasyon efektleri" ayarı açık mı? Kapalıysa her animasyon anında son hâline atlar.</summary>
    public static bool AnimasyonlarAcik => AnimasyonlarZorla ?? SistemAnimasyonlariAcik();

    /// <summary>Ortak zamanlayıcı şu an çalışıyor mu? (Boşta false olmalı.)</summary>
    public static bool Calisiyor => Zamanlayici.Enabled;

    /// <summary>Şu an süren animasyon sayısı.</summary>
    public static int CalisanSayisi => Calisanlar.Count;

    /// <summary>
    /// Süreli bir animasyon başlatır. <paramref name="adim"/> her karede 0..1 arasında, yumuşatılmış bir
    /// ilerlemeyle çağrılır (ilk çağrı hemen 0 ile, son çağrı 1 ile yapılır); sonra <paramref name="bitti"/> çalışır.
    /// </summary>
    public static Animasyon Baslat(Control sahip, int sureMs, Action<double> adim,
                                   YumusatmaTuru tur = YumusatmaTuru.CikisKubik, Action? bitti = null)
    {
        var animasyon = new Animasyon(sahip, sureMs, tur, dongu: false, adim, bitti, Saat());
        if (!OynatilabilirMi(sahip) || sureMs <= 0)
        {
            // Animasyon yok: doğrudan son hâl.
            animasyon.SonaErdir();
            return animasyon;
        }
        adim(0);
        Ekle(animasyon);
        return animasyon;
    }

    /// <summary>
    /// Durdurulana kadar tekrar eden bir animasyon başlatır (ör. nabız gibi atan nokta, dönen halka).
    /// <paramref name="adim"/> her turda 0'dan 1'e doğrusal artan bir "evre" ile çağrılır.
    /// Animasyonlar kapalıysa bir kez 0 ile çağrılır ve sabit kalır.
    /// </summary>
    public static Animasyon DonguBaslat(Control sahip, int turSuresiMs, Action<double> adim)
    {
        var animasyon = new Animasyon(sahip, turSuresiMs, YumusatmaTuru.Dogrusal, dongu: true, adim, bitti: null, Saat());
        adim(0);
        if (OynatilabilirMi(sahip)) Ekle(animasyon);
        else animasyon.Durdur();
        return animasyon;
    }

    /// <summary>
    /// Bir kare ilerletir: her animasyona şimdiki zamanı verir, bitenleri ve kontrolü kapatılmış olanları
    /// listeden çıkarır, liste boşsa zamanlayıcıyı durdurur. Zamanlayıcı bunu ~15 ms'de bir çağırır.
    /// </summary>
    internal static void Ilerlet()
    {
        var simdi = Saat();
        // Kopya üzerinde dönülür; adım metotları yeni animasyon başlatıp listeyi değiştirebilir.
        foreach (var animasyon in Calisanlar.ToArray())
        {
            if (animasyon.Sahip.IsDisposed)
            {
                Calisanlar.Remove(animasyon);
                continue;
            }
            try
            {
                if (animasyon.Ilerle(simdi)) Calisanlar.Remove(animasyon);
            }
            catch
            {
                // Hatalı bir animasyon her karede yeniden hata vermesin diye önce listeden çıkarılır.
                Calisanlar.Remove(animasyon);
                ZamanlayiciyiGuncelle();
                throw;
            }
        }
        ZamanlayiciyiGuncelle();
    }

    internal static void Kaldir(Animasyon animasyon)
    {
        Calisanlar.Remove(animasyon);
        ZamanlayiciyiGuncelle();
    }

    private static void Ekle(Animasyon animasyon)
    {
        Calisanlar.Add(animasyon);
        ZamanlayiciyiGuncelle();
    }

    private static void ZamanlayiciyiGuncelle()
    {
        var gerekli = Calisanlar.Count > 0;
        if (Zamanlayici.Enabled != gerekli) Zamanlayici.Enabled = gerekli;
    }

    /// <summary>Ekranda görünmeyen (tutamacı oluşmamış veya gizli) kontrol için animasyon oynatmak gereksizdir.</summary>
    private static bool OynatilabilirMi(Control sahip) =>
        AnimasyonlarAcik && !sahip.IsDisposed && sahip.IsHandleCreated && sahip.Visible;

    // ---------------------------------------------------------------- Windows ayarı

    private const uint SPI_GETCLIENTAREAANIMATION = 0x1042;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref bool pvParam, uint fWinIni);

    /// <summary>
    /// "Pencerelerde animasyonları göster" (SPI_GETCLIENTAREAANIMATION) ve genel arayüz efektleri açık mı?
    /// Ayar okunamazsa açık kabul edilir.
    /// </summary>
    private static bool SistemAnimasyonlariAcik()
    {
        if (!SystemInformation.UIEffectsEnabled) return false;
        var acik = true;
        try
        {
            return !SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref acik, 0) || acik;
        }
        catch (EntryPointNotFoundException)
        {
            return true;
        }
    }
}

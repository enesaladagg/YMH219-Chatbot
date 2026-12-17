namespace Chatbot.UI.Animasyonlar;

/// <summary>
/// Çalışan tek bir animasyon: "şu kontrol için, şu sürede, her karede şu metodu 0..1 arası bir
/// ilerlemeyle çağır". Kendisi zamanlayıcı tutmaz; ortak zamanlayıcı <see cref="Animator"/>'dadır.
/// İki çeşidi vardır: süreli (sona varınca biter) ve döngülü (durdurulana kadar baştan tekrar eder).
/// </summary>
internal sealed class Animasyon
{
    private readonly double _sureMs;
    private readonly YumusatmaTuru _tur;
    private readonly Action<double> _adim;
    private readonly Action? _bitti;
    private readonly double _baslangic;

    internal Animasyon(Control sahip, double sureMs, YumusatmaTuru tur, bool dongu,
                       Action<double> adim, Action? bitti, double baslangic)
    {
        Sahip = sahip;
        _sureMs = sureMs;
        _tur = tur;
        Dongu = dongu;
        _adim = adim;
        _bitti = bitti;
        _baslangic = baslangic;
    }

    /// <summary>Animasyonun ait olduğu kontrol; kontrol kapatılırsa (Dispose) animasyon kendiliğinden düşer.</summary>
    public Control Sahip { get; }

    /// <summary>Döngülü animasyon mu (ör. dönen yükleniyor halkası)?</summary>
    public bool Dongu { get; }

    /// <summary>Animasyon sona erdi veya durduruldu mu?</summary>
    public bool Bitti { get; private set; }

    /// <summary>Animasyonu olduğu yerde keser; son kare çizilmez, "bitti" metodu çağrılmaz.</summary>
    public void Durdur()
    {
        if (Bitti) return;
        Bitti = true;
        Animator.Kaldir(this);
    }

    /// <summary>Animasyonu hemen son hâline getirir (ilerleme = 1) ve "bitti" metodunu çağırır.</summary>
    public void Bitir()
    {
        if (Bitti) return;
        Animator.Kaldir(this);
        SonaErdir();
    }

    /// <summary>
    /// Verilen andaki kareyi çizer. Süreli animasyon sona vardıysa true döner (Animator onu listeden çıkarır).
    /// Döngülü animasyonda ilerleme her turda 0'dan 1'e doğrusal olarak artar ve hiç bitmez.
    /// </summary>
    internal bool Ilerle(double simdiMs)
    {
        if (Bitti) return true;
        var gecen = simdiMs - _baslangic;
        if (Dongu)
        {
            _adim(_sureMs <= 0 ? 0 : gecen % _sureMs / _sureMs);
            return false;
        }

        var oran = Yumusatma.Oran(gecen, _sureMs);
        if (oran >= 1)
        {
            SonaErdir();
            return true;
        }
        _adim(Yumusatma.Uygula(_tur, oran));
        return false;
    }

    /// <summary>Son kare (ilerleme = 1) ve ardından "bitti" bildirimi.</summary>
    internal void SonaErdir()
    {
        Bitti = true;
        _adim(Dongu ? 0 : 1);
        _bitti?.Invoke();
    }
}

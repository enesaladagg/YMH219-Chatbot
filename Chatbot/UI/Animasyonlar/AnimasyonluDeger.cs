namespace Chatbot.UI.Animasyonlar;

/// <summary>
/// Bir kontrolün 0..1 arasındaki bir durumunu (ör. "fare üzerinde mi?", "basılı mı?") hedefe doğru
/// yumuşakça taşıyan küçük yardımcı. Kontrol çizerken <see cref="Deger"/>'i okur ve renkleri
/// <see cref="Yumusatma.RenkAra"/> ile karıştırır; değer her değiştiğinde kontrol yeniden çizdirilir.
/// <para>
/// Örnek: fare butona girince <c>uzerinde.Hedefle(1)</c>, çıkınca <c>uzerinde.Hedefle(0)</c>. Yolun yarısında
/// geri dönülürse kalan yol orantılı (daha kısa) sürede alınır; böylece hızlı gidip gelmelerde gecikme hissedilmez.
/// </para>
/// </summary>
internal sealed class AnimasyonluDeger
{
    private readonly Control _sahip;
    private readonly int _sureMs;
    private readonly YumusatmaTuru _tur;
    private readonly Action _degisti;
    private Animasyon? _animasyon;

    /// <param name="sahip">Değeri kullanan kontrol.</param>
    /// <param name="sureMs">0'dan 1'e tam geçişin süresi.</param>
    /// <param name="degisti">Değer değişince yapılacak iş; verilmezse kontrol yeniden çizdirilir (Invalidate).</param>
    public AnimasyonluDeger(Control sahip, int sureMs, YumusatmaTuru tur = YumusatmaTuru.CikisKubik, Action? degisti = null)
    {
        _sahip = sahip;
        _sureMs = sureMs;
        _tur = tur;
        _degisti = degisti ?? sahip.Invalidate;
    }

    /// <summary>Şu anki değer (0..1). Çizim sırasında okunur.</summary>
    public double Deger { get; private set; }

    /// <summary>Gidilen hedef değer.</summary>
    public double Hedef { get; private set; }

    /// <summary>Geçiş sürüyor mu?</summary>
    public bool Suruyor => _animasyon is { Bitti: false };

    /// <summary>Değeri <paramref name="hedef"/>'e doğru canlandırır. Zaten oraya gidiyorsa bir şey yapmaz.</summary>
    public void Hedefle(double hedef, int? sureMs = null)
    {
        if (hedef == Hedef && (Suruyor || Deger == hedef)) return;
        Hedef = hedef;
        _animasyon?.Durdur();

        var baslangic = Deger;
        var sure = (int)Math.Round((sureMs ?? _sureMs) * Math.Min(1, Math.Abs(hedef - baslangic)));
        _animasyon = Animator.Baslat(_sahip, sure, t =>
        {
            Deger = Yumusatma.Ara(baslangic, hedef, t);
            _degisti();
        }, _tur);
    }

    /// <summary>Değeri animasyonsuz, hemen ayarlar (ör. kontrol ilk oluşturulurken).</summary>
    public void Ayarla(double deger)
    {
        _animasyon?.Durdur();
        Deger = Hedef = deger;
        _degisti();
    }
}

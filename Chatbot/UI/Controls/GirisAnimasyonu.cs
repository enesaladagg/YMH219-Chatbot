using System.Drawing.Imaging;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Sohbet alanına yeni eklenen bir öğenin (mesaj balonu, bilgi balonu, "yazıyor" göstergesi) ~180 ms'lik
/// giriş animasyonu: öğe biraz aşağıdan yukarı kayarken saydamdan opağa geçer.
/// <para>
/// WinForms'ta alt kontrollerin (balonun içindeki metin kutuları) saydamlığı yoktur. Bu yüzden animasyon
/// başlarken öğenin o anki görüntüsü bir resme çekilir, alt kontroller kısa süre gizlenir ve öğe yalnızca
/// bu resmi giderek artan opaklıkla çizer. Animasyon bitince resim atılır, alt kontroller geri gelir.
/// Öğenin boyutu bu sırada değişirse (ör. pencere daraldı) animasyon hemen bitirilir; böylece yerleşim
/// ve önbelleğe alınmış ölçüler hiç etkilenmez.
/// </para>
/// </summary>
internal sealed class GirisAnimasyonu
{
    public const int SureMs = 180;

    private readonly Control _oge;
    private readonly Action? _bitti;
    private readonly List<Control> _gizlenenler = new();
    private Bitmap? _goruntu;
    private Animasyon? _animasyon;
    private double _ilerleme = 1;

    /// <param name="oge">Canlandırılacak öğe; <see cref="Ciz"/>'i kendi OnPaint'inin başında çağırmalıdır.</param>
    /// <param name="bitti">Alt kontroller geri getirildikten sonra yapılacak iş (ör. bağlantıların görünürlüğünü yenilemek).</param>
    public GirisAnimasyonu(Control oge, Action? bitti = null)
    {
        _oge = oge;
        _bitti = bitti;
        oge.SizeChanged += (_, _) => Bitir();
        oge.Disposed += (_, _) => Bitir();
    }

    /// <summary>Animasyon şu an oynuyor mu?</summary>
    public bool Suruyor => _goruntu is not null;

    /// <summary>Girişi başlatır. Animasyonlar kapalıysa veya öğe ekranda değilse hiçbir şey yapmaz.</summary>
    public void Baslat()
    {
        if (Suruyor || !Animator.AnimasyonlarAcik || !_oge.IsHandleCreated || !_oge.Visible
            || _oge.Width <= 0 || _oge.Height <= 0) return;

        // 1) Öğenin şu anki hâlini (alt kontrolleriyle birlikte) bir resme çiz.
        //    (Önce yerel değişkene çizilir: çizim sırasında öğenin OnPaint'i normal hâlini çizmeli.)
        var goruntu = new Bitmap(_oge.Width, _oge.Height, PixelFormat.Format32bppPArgb);
        _oge.DrawToBitmap(goruntu, new Rectangle(Point.Empty, _oge.Size));
        _goruntu = goruntu;

        // 2) Alt kontrolleri gizle; animasyon boyunca yalnızca resim çizilecek.
        foreach (Control alt in _oge.Controls)
        {
            if (!alt.Visible) continue;
            _gizlenenler.Add(alt);
            alt.Visible = false;
        }

        // 3) Resmi giderek opaklaştırarak çiz.
        _animasyon = Animator.Baslat(_oge, SureMs, t =>
        {
            _ilerleme = t;
            _oge.Invalidate();
        }, YumusatmaTuru.CikisKubik, Bitir);
    }

    /// <summary>Animasyonu hemen sonlandırır: resmi atar, gizlenen alt kontrolleri geri getirir.</summary>
    public void Bitir()
    {
        if (_goruntu is null) return;
        _animasyon?.Durdur();
        _animasyon = null;
        _goruntu.Dispose();
        _goruntu = null;
        _ilerleme = 1;
        foreach (var alt in _gizlenenler)
            if (!alt.IsDisposed && alt.Parent == _oge) alt.Visible = true;
        _gizlenenler.Clear();
        if (!_oge.IsDisposed)
        {
            _bitti?.Invoke();
            _oge.Invalidate();
        }
    }

    /// <summary>
    /// Animasyon sürüyorsa öğenin yerine resmi çizer ve true döner (öğe normal çizimini atlamalı).
    /// Resim, opaklığıyla birlikte en fazla 10 piksel aşağıdan yukarı kayar.
    /// </summary>
    public bool Ciz(Graphics g)
    {
        if (_goruntu is null) return false;
        g.Clear(_oge.BackColor);
        var kayma = (int)Math.Round((1 - _ilerleme) * Tema.Px(_oge, 10));
        using var ozellik = new ImageAttributes();
        ozellik.SetColorMatrix(new ColorMatrix { Matrix33 = (float)_ilerleme });
        g.DrawImage(_goruntu, new Rectangle(0, kayma, _goruntu.Width, _goruntu.Height),
            0, 0, _goruntu.Width, _goruntu.Height, GraphicsUnit.Pixel, ozellik);
        return true;
    }
}

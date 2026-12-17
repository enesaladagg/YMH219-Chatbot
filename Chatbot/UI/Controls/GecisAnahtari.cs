using System.ComponentModel;
using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Açma/kapama anahtarı (toggle switch). Standart <see cref="CheckBox"/>'tan türer; bu sayede Boşluk tuşuyla
/// değiştirme, Tab ile gezinme, <see cref="CheckBox.CheckedChanged"/> olayı ve ekran okuyucu desteği aynen çalışır,
/// yalnızca görünüm değişir:
/// <list type="bullet">
/// <item>Açılınca yuvarlak topuz sağa kayar ve iz rengi griden vurgu rengine geçer (~180 ms, <see cref="AnimasyonluDeger"/>).</item>
/// <item>Fare üzerindeyken topuzun çevresinde hafif bir hale belirir.</item>
/// <item>Klavyeyle odaklanınca odak halkası çizilir.</item>
/// </list>
/// Yazısı çizilmez; açıklama yanındaki satırda durur. Ekran okuyucu için <see cref="Control.AccessibleName"/> verilmelidir.
/// </summary>
[DesignerCategory("Code")]
internal sealed class GecisAnahtari : CheckBox, ITemaUyumlu
{
    public const int GecisSuresiMs = 180;

    private readonly AnimasyonluDeger _konum;
    private readonly AnimasyonluDeger _uzerinde;

    public GecisAnahtari()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
        AutoSize = false;
        Size = new Size(Tema.Px(this, 48), Tema.Px(this, 28));
        Cursor = Cursors.Hand;
        Margin = Padding.Empty;
        _konum = new AnimasyonluDeger(this, GecisSuresiMs, YumusatmaTuru.GirisCikisKare);
        _uzerinde = new AnimasyonluDeger(this, AnimasyonluButon.UzerindeSuresiMs);
    }

    /// <summary>Topuzun konumu (0 = solda/kapalı, 1 = sağda/açık); testler için.</summary>
    internal double KonumDegeri => _konum.Deger;

    public void TemaUygula() => Invalidate();

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        // Pencere henüz görünmüyorsa Animator animasyonu atlar ve topuz doğrudan yerine geçer.
        _konum.Hedefle(Checked ? 1 : 0);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _uzerinde.Hedefle(1);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _uzerinde.Hedefle(0);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.Clear(Parent?.BackColor ?? Tema.Yuzey);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // İz (track): kontrolün ortasında hap biçimli alan.
        var izYuksekligi = Tema.Px(this, 20);
        var kenar = Tema.Px(this, 3); // odak halkasına yer
        var iz = new RectangleF(kenar, (Height - izYuksekligi) / 2f, Width - 2 * kenar, izYuksekligi);
        var t = _konum.Deger;
        var izRengi = Enabled ? Yumusatma.RenkAra(Tema.AnahtarKapali, Tema.Vurgu, t) : Tema.PasifZemin;
        using (var yol = Tema.Yuvarlak(iz, iz.Height / 2))
        using (var firca = new SolidBrush(izRengi))
            g.FillPath(firca, yol);

        // Topuz: iz içinde soldan sağa kayan beyaz daire. Üzerindeyken çevresinde saydam bir hale.
        var bosluk = Tema.Px(this, 3);
        var cap = iz.Height - 2 * bosluk;
        var x = (float)Yumusatma.Ara(iz.Left + bosluk, iz.Right - bosluk - cap, t);
        var y = iz.Top + bosluk;
        if (Enabled && _uzerinde.Deger > 0)
        {
            var hale = Tema.Px(this, 3) * (float)_uzerinde.Deger;
            using var haleFircasi = new SolidBrush(Yumusatma.Saydamlastir(Color.White, 0.25 * _uzerinde.Deger));
            g.FillEllipse(haleFircasi, x - hale, y - hale, cap + 2 * hale, cap + 2 * hale);
        }
        using (var topuz = new SolidBrush(Enabled ? Color.White : Tema.PasifYazi))
            g.FillEllipse(topuz, x, y, cap, cap);

        if (Focused && ShowFocusCues)
        {
            using var kalem = new Pen(Tema.Vurgu, Tema.Px(this, 2));
            var dis = RectangleF.Inflate(iz, kenar - 1.5f, kenar - 1.5f);
            using var halka = Tema.Yuvarlak(dis, dis.Height / 2);
            g.DrawPath(kalem, halka);
        }
    }
}

using System.ComponentModel;
using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Seçilebilir kart: simge, kalın başlık, altında kısa açıklama ve sağ üstte seçim dairesi. Ayarlarda sağlayıcı
/// ("Ollama — bu bilgisayarda" / "Bulut API") ve tema (Açık / Koyu / Sistem) seçimi için kullanılır.
/// <para>
/// <see cref="RadioButton"/>'dan türer: aynı kaptaki kartlardan yalnızca biri seçili olabilir, ok tuşlarıyla
/// kartlar arasında gezilir ve ekran okuyucu onu "radyo düğmesi" olarak tanır. Seçilince kenar ve zemin
/// vurgu rengine yumuşakça geçer, seçim dairesinin içi büyüyerek dolar.
/// </para>
/// </summary>
[DesignerCategory("Code")]
internal sealed class SecenekKarti : RadioButton, ITemaUyumlu
{
    private readonly AnimasyonluDeger _secili;
    private readonly AnimasyonluDeger _uzerinde;

    public SecenekKarti(string baslik, string aciklama, string simge = "")
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
        AutoSize = false;
        Text = baslik;
        Aciklama = aciklama;
        Simge = simge;
        AccessibleDescription = aciklama;
        Cursor = Cursors.Hand;
        Margin = Padding.Empty;
        Height = Tema.Px(this, 76);
        _secili = new AnimasyonluDeger(this, 200);
        _uzerinde = new AnimasyonluDeger(this, AnimasyonluButon.UzerindeSuresiMs);
    }

    /// <summary>Başlığın altındaki soluk açıklama.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Aciklama { get; set; }

    /// <summary>Başlığın solundaki simge (bkz. <see cref="Simgeler"/>); boş olabilir.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Simge { get; set; }

    public void TemaUygula() => Invalidate();

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        _secili.Hedefle(Checked ? 1 : 0);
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

        var s = _secili.Deger;
        var alan = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var zemin = Yumusatma.RenkAra(Yumusatma.RenkAra(Tema.Yuzey, Tema.IkincilUzerinde, _uzerinde.Deger), Tema.VurguZemin, s);
        var kenar = Yumusatma.RenkAra(Yumusatma.RenkAra(Tema.Cizgi, Tema.IkincilKenarUzerinde, _uzerinde.Deger), Tema.Vurgu, s);
        using (var yol = Tema.Yuvarlak(alan, Tema.Px(this, Tema.Yaricap.Orta + 2)))
        {
            using var firca = new SolidBrush(zemin);
            g.FillPath(firca, yol);
            using var kalem = new Pen(kenar, s > 0.5 ? Tema.Px(this, 1.5f) : 1);
            g.DrawPath(kalem, yol);
        }

        var ic = Tema.Px(this, Tema.Bosluk.M);
        var x = ic;
        if (Simge.Length > 0)
        {
            var simgeAlani = new Rectangle(x, ic, Tema.Px(this, 20), Tema.Px(this, 20));
            TextRenderer.DrawText(g, Simge, Tema.SimgeFontu(12F), simgeAlani, Yumusatma.RenkAra(Tema.Soluk, Tema.Vurgu, s),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            x += simgeAlani.Width + Tema.Px(this, Tema.Bosluk.S);
        }

        // Sağ üstte seçim dairesi: dış halka, seçilince içi büyüyerek dolan nokta.
        var daire = Tema.Px(this, 18);
        var daireAlani = new RectangleF(Width - ic - daire, ic + 1, daire, daire);
        using (var halka = new Pen(Yumusatma.RenkAra(Tema.Soluk, Tema.Vurgu, s), Tema.Px(this, 1.5f)))
            g.DrawEllipse(halka, daireAlani);
        if (s > 0)
        {
            var nokta = (float)(daire * 0.5 * s);
            using var dolgu = new SolidBrush(Tema.Vurgu);
            g.FillEllipse(dolgu, daireAlani.X + (daire - nokta) / 2, daireAlani.Y + (daire - nokta) / 2, nokta, nokta);
        }

        var yaziGenisligi = (int)daireAlani.Left - x - Tema.Px(this, Tema.Bosluk.S);
        var baslikYuksekligi = TextRenderer.MeasureText(g, Text, Tema.Kalin, Size.Empty, TextFormatFlags.NoPadding).Height;
        TextRenderer.DrawText(g, Text, Tema.Kalin, new Rectangle(x, ic, yaziGenisligi, baslikYuksekligi), Enabled ? Tema.Yazi : Tema.PasifYazi,
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        var aciklamaY = ic + baslikYuksekligi + Tema.Px(this, Tema.Bosluk.XS);
        TextRenderer.DrawText(g, Aciklama, Tema.Kucuk, new Rectangle(x, aciklamaY, yaziGenisligi + daire, Height - aciklamaY - Tema.Px(this, 6)),
            Tema.Soluk, TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            using var kalem = new Pen(Tema.Vurgu, Tema.Px(this, 2));
            using var odak = Tema.Yuvarlak(RectangleF.Inflate(alan, -2, -2), Tema.Px(this, Tema.Yaricap.Orta));
            g.DrawPath(kalem, odak);
        }
    }
}

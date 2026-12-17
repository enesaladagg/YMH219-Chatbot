using System.Drawing.Drawing2D;

namespace Chatbot.UI.Controls;

/// <summary>
/// Kenarlıksız bir <see cref="TextBox"/>'ı köşeleri yuvarlak, temaya uygun bir çerçeve içinde gösterir. Standart
/// kutunun keskin köşeli sistem kenarlığı yerine uygulamanın diğer girdileriyle (mesaj kutusu, arama kutusu, seçiciler)
/// aynı görünüm elde edilir: ince çizgi rengi kenarlık, odaktayken vurgu rengi. Çerçeveye tıklamak da kutuya odaklanır.
/// </summary>
internal sealed class KutuCercevesi : Panel, ITemaUyumlu
{
    public KutuCercevesi(TextBox kutu, bool cokSatirli = false)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Kutu = kutu;
        kutu.BorderStyle = BorderStyle.None;
        kutu.Dock = DockStyle.Fill;
        var yatay = Tema.Px(this, Tema.Bosluk.S + 2);
        var dikey = Tema.Px(this, cokSatirli ? Tema.Bosluk.S : 7);
        Padding = new Padding(yatay, dikey, cokSatirli ? Tema.Px(this, 2) : yatay, dikey);
        Controls.Add(kutu);
        if (!cokSatirli) Height = kutu.PreferredHeight + Padding.Vertical;
        kutu.GotFocus += (_, _) => Invalidate();
        kutu.LostFocus += (_, _) => Invalidate();
        kutu.EnabledChanged += (_, _) => Invalidate();
        Cursor = Cursors.IBeam;
        TemaUygula();
    }

    /// <summary>Çerçevenin içindeki metin kutusu.</summary>
    public TextBox Kutu { get; }

    public void TemaUygula()
    {
        BackColor = Parent?.BackColor ?? Tema.Yuzey;
        Kutu.BackColor = Tema.GirdiZemin;
        Kutu.ForeColor = Tema.Yazi;
        Invalidate();
    }

    protected override void OnParentBackColorChanged(EventArgs e)
    {
        base.OnParentBackColorChanged(e);
        TemaUygula();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Kutu.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var odakta = Kutu.Focused;
        var alan = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var yol = Tema.Yuvarlak(alan, Tema.Px(this, Tema.Yaricap.Orta));
        using (var zemin = new SolidBrush(Tema.GirdiZemin)) g.FillPath(zemin, yol);
        using var kenar = new Pen(odakta ? Tema.Vurgu : Tema.Cizgi, odakta ? Tema.Px(this, 2) : 1);
        g.DrawPath(kenar, yol);
    }
}

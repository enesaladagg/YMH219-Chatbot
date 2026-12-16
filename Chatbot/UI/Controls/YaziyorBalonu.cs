using System.Drawing.Drawing2D;

namespace Chatbot.UI.Controls;

/// <summary>
/// Model yanıt üretirken sol tarafta görünen "Yazıyor…" göstergesi.
/// Üç nokta sırayla koyulaşarak bir zamanlayıcıyla canlandırılır.
/// </summary>
internal sealed class YaziyorBalonu : Control, ISohbetOgesi, ITemaUyumlu
{
    private const string Metin = "Yazıyor";
    private const int NoktaSayisi = 3;

    // Not: ImplicitUsings System.Threading.Timer'ı da getirdiği için tam ad yazılır.
    private readonly System.Windows.Forms.Timer _zamanlayici = new() { Interval = 350 };
    private int _etkinNokta;

    public OgeHizasi Hiza => OgeHizasi.Sol;

    public void TemaUygula() => BackColor = Tema.SohbetZemin;

    public YaziyorBalonu()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.SohbetZemin;
        _zamanlayici.Tick += (_, _) =>
        {
            _etkinNokta = (_etkinNokta + 1) % NoktaSayisi;
            Invalidate();
        };
    }

    private int NoktaCapi => Tema.Px(this, 6);
    private int NoktaAraligi => Tema.Px(this, 5);

    public void Boyutla(int enFazlaGenislik)
    {
        // Boyut metne bağlı ve sabittir; en büyük genişlik burada önemsizdir.
        var yazi = TextRenderer.MeasureText(Metin, Tema.Govde, Size.Empty, TextFormatFlags.NoPadding);
        var noktalar = NoktaSayisi * NoktaCapi + (NoktaSayisi - 1) * NoktaAraligi;
        Size = new Size(Tema.Px(this, 14) * 2 + yazi.Width + Tema.Px(this, 8) + noktalar,
                        Tema.Px(this, 10) * 2 + yazi.Height);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        // Görünmüyorken zamanlayıcı boşuna çalışmasın.
        _zamanlayici.Enabled = Visible;
        _etkinNokta = 0;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var yol = Tema.Yuvarlak(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.Px(this, 14)))
        using (var firca = new SolidBrush(Tema.AsistanBalon))
        using (var kalem = new Pen(Tema.AsistanKenar))
        {
            g.FillPath(firca, yol);
            g.DrawPath(kalem, yol);
        }

        var x = Tema.Px(this, 14);
        var yazi = TextRenderer.MeasureText(Metin, Tema.Govde, Size.Empty, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Metin, Tema.Govde, new Point(x, (Height - yazi.Height) / 2), Tema.Soluk, TextFormatFlags.NoPadding);

        x += yazi.Width + Tema.Px(this, 8);
        var y = (Height - NoktaCapi) / 2 + Tema.Px(this, 2);
        for (var i = 0; i < NoktaSayisi; i++)
        {
            using var nokta = new SolidBrush(i == _etkinNokta ? Tema.Vurgu : Tema.VurguSoluk);
            g.FillEllipse(nokta, x, y, NoktaCapi, NoktaCapi);
            x += NoktaCapi + NoktaAraligi;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _zamanlayici.Dispose();
        base.Dispose(disposing);
    }
}

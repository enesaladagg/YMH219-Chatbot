using System.Drawing.Drawing2D;

namespace Chatbot.UI.Controls;

/// <summary>
/// Komut çıktıları ve küçük uyarılar için ortada duran, gri, küçük yazılı "sistem bilgisi" balonu.
/// Konuşma geçmişinin parçası değildir; modele gönderilmez ve kaydedilmez.
/// </summary>
internal sealed class BilgiBalonu : Control, ISohbetOgesi, ITemaUyumlu
{
    private const TextFormatFlags Bicim = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl;

    private int _sonEnFazlaGenislik = -1;
    private readonly GirisAnimasyonu _giris;

    public BilgiBalonu(string metin)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Text = metin;
        Font = Tema.Kucuk;
        _giris = new GirisAnimasyonu(this);
        TemaUygula();
    }

    public void GirisOynat() => _giris.Baslat();

    public OgeHizasi Hiza => OgeHizasi.Orta;

    private int YatayBosluk => Tema.Px(this, 12);
    private int DikeyBosluk => Tema.Px(this, 7);

    public void TemaUygula()
    {
        BackColor = Tema.SohbetZemin;
        Invalidate();
    }

    public void Boyutla(int enFazlaGenislik)
    {
        if (enFazlaGenislik == _sonEnFazlaGenislik) return;
        _sonEnFazlaGenislik = enFazlaGenislik;

        var icEnFazla = Math.Max(Tema.Px(this, 40), enFazlaGenislik - 2 * YatayBosluk);
        var olcu = TextRenderer.MeasureText(Text, Font, new Size(icEnFazla, int.MaxValue), Bicim);
        Size = new Size(Math.Min(icEnFazla, olcu.Width + Tema.Px(this, 2)) + 2 * YatayBosluk, olcu.Height + 2 * DikeyBosluk);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (_giris.Ciz(g)) return;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var yol = Tema.Yuvarlak(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.Px(this, 10)))
        using (var firca = new SolidBrush(Tema.BilgiBalon))
        using (var kalem = new Pen(Tema.Cizgi))
        {
            g.FillPath(firca, yol);
            g.DrawPath(kalem, yol);
        }

        var alan = new Rectangle(YatayBosluk, DikeyBosluk, Width - 2 * YatayBosluk + Tema.Px(this, 2), Height - 2 * DikeyBosluk);
        TextRenderer.DrawText(g, Text, Font, alan, Tema.Soluk, Bicim);
    }
}

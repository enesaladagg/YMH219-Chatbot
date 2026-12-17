using System.Drawing.Drawing2D;

namespace Chatbot.UI.Controls;

/// <summary>
/// Üst çubuktaki küçük uygulama logosu: köşeleri yuvarlak, vurgu renginden biraz daha koyu tona geçen
/// (gradyan) bir kare ve içinde beyaz konuşma balonu simgesi. Asistan balonlarının yanındaki simgeyle aynı dili konuşur.
/// </summary>
internal sealed class UygulamaLogosu : Control, ITemaUyumlu
{
    public UygulamaLogosu()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(Tema.Px(this, 32), Tema.Px(this, 32));
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Sohbet Asistanı";
    }

    public void TemaUygula() => Invalidate();

    /// <summary>Logoyu verilen alana çizer; asistan balonlarının simgesi de bunu kullanır.</summary>
    public static void Ciz(Graphics g, RectangleF alan, float yaricap, float simgeBoyu)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var yol = Tema.Yuvarlak(alan, yaricap))
        using (var firca = new LinearGradientBrush(alan, Tema.Vurgu, Tema.VurguKoyu, LinearGradientMode.ForwardDiagonal))
            g.FillPath(firca, yol);
        TextRenderer.DrawText(g, Simgeler.Sohbet, Tema.SimgeFontu(simgeBoyu), Rectangle.Round(alan) with { Y = (int)alan.Y + 1 }, Tema.VurguYazi,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    /// <summary>Asistan balonlarının solunda simge için ayrılan genişlik (simge + boşluk).</summary>
    public static int AvatarPayi(Control kontrol) => Tema.Px(kontrol, 38);

    /// <summary>Asistan balonunun sol üstüne yuvarlak, logolu küçük simge ("avatar") çizer.</summary>
    public static void AvatarCiz(Graphics g, Control kontrol)
    {
        var boy = Tema.Px(kontrol, 28);
        Ciz(g, new RectangleF(0, Tema.Px(kontrol, 2), boy, boy), boy / 2f, 9.5F);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Tema.Yuzey);
        Ciz(e.Graphics, new RectangleF(0, 0, Width - 1, Height - 1), Tema.Px(this, Tema.Yaricap.Orta), 12F);
    }
}

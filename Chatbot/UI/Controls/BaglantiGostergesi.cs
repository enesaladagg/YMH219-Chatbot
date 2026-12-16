using System.Drawing.Drawing2D;

namespace Chatbot.UI.Controls;

/// <summary>Üst çubuktaki bağlantı göstergesinin durumu; noktanın rengini belirler.</summary>
internal enum BaglantiDurumu
{
    Denetleniyor,
    Bagli,
    Uyari,
    Yok
}

/// <summary>Renkli bir nokta ve yanında kısa bir yazıdan oluşan bağlantı durumu göstergesi.</summary>
internal sealed class BaglantiGostergesi : Control, ITemaUyumlu
{
    private BaglantiDurumu _durum = BaglantiDurumu.Denetleniyor;

    public BaglantiGostergesi()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Font = Tema.Kucuk;
        TemaUygula();
        Text = "Bağlantı denetleniyor…";
    }

    public void TemaUygula()
    {
        ForeColor = Tema.Soluk;
        BackColor = Tema.Yuzey;
        Invalidate();
    }

    public BaglantiDurumu Durum
    {
        get => _durum;
        set
        {
            _durum = value;
            Invalidate();
        }
    }

    /// <summary>Durumu ve yazıyı birlikte günceller.</summary>
    public void Ayarla(BaglantiDurumu durum, string metin)
    {
        Durum = durum;
        Text = metin;
    }

    private int NoktaCapi => Tema.Px(this, 9);
    private int Bosluk => Tema.Px(this, 7);

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        // Genişlik yazıya göre ayarlanır ki tablo düzeninde yer kaplamasın.
        var yazi = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding);
        Size = new Size(NoktaCapi + Bosluk + yazi.Width + Tema.Px(this, 2), Math.Max(yazi.Height, NoktaCapi) + Tema.Px(this, 4));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var renk = _durum switch
        {
            BaglantiDurumu.Bagli => Tema.Basari,
            BaglantiDurumu.Uyari => Tema.Uyari,
            BaglantiDurumu.Yok => Tema.Tehlike,
            _ => Tema.Soluk
        };
        using (var firca = new SolidBrush(renk))
            g.FillEllipse(firca, 0, (Height - NoktaCapi) / 2f, NoktaCapi, NoktaCapi);

        TextRenderer.DrawText(g, Text, Font, new Rectangle(NoktaCapi + Bosluk, 0, Width - NoktaCapi - Bosluk, Height),
            ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}

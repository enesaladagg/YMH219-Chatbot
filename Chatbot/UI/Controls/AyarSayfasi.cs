namespace Chatbot.UI.Controls;

/// <summary>
/// Yüksekliği genişliğe bağlı olan öğeler (sarılan yazılar içerenler). Ayar sayfası öğeleri alt alta dizerken
/// her birine "bu genişlikte ne kadar yükseklik istersin?" diye sorar.
/// </summary>
internal interface IYerlesimOgesi
{
    int YukseklikHesapla(int genislik);
}

/// <summary>
/// Ayarlar penceresinin sağ tarafındaki tek bir bölüm (ör. "Bağlantı"). İçine eklenen öğeleri (başlık, kartlar)
/// yukarıdan aşağı, aralarında eşit boşlukla dizer ve gerekirse dikey kaydırma çubuğu gösterir.
/// Kaydırma çubuğunun genişliği baştan ayrılır; böylece çubuk görünüp kaybolunca içerik yeniden sarılmaz ve
/// yatay kaydırma çubuğu hiç çıkmaz. Çok geniş pencerede satırlar okunaklı kalsın diye içerik genişliği sınırlıdır.
/// </summary>
internal sealed class AyarSayfasi : Panel, ITemaUyumlu
{
    private const int EnFazlaIcerikGenisligi = 720;
    private bool _yerlestiriliyor;

    public AyarSayfasi()
    {
        AutoScroll = true;
        Dock = DockStyle.Fill;
        Padding = new Padding(Tema.Px(this, 28), Tema.Px(this, 22), Tema.Px(this, 28), Tema.Px(this, 24));
        DoubleBuffered = true;
        TemaUygula();
    }

    public void TemaUygula() => BackColor = Tema.SohbetZemin;

    /// <summary>Öğeyi sayfanın sonuna ekler.</summary>
    public T Ekle<T>(T oge) where T : Control
    {
        Controls.Add(oge);
        return oge;
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        Yerlestir();
        base.OnLayout(levent);
    }

    private void Yerlestir()
    {
        if (_yerlestiriliyor) return;
        _yerlestiriliyor = true;
        try
        {
            var cubukPayi = VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth;
            var genislik = Math.Min(Tema.Px(this, EnFazlaIcerikGenisligi),
                Math.Max(Tema.Px(this, 200), ClientSize.Width - Padding.Horizontal - cubukPayi));
            var aralik = Tema.Px(this, Tema.Bosluk.L);

            // AutoScroll panellerde konum kaydırma miktarına göre verilir (AutoScrollPosition negatiftir).
            var y = AutoScrollPosition.Y + Padding.Top;
            foreach (Control oge in Controls)
            {
                if (!oge.Visible) continue;
                var yukseklik = oge is IYerlesimOgesi hesaplanan ? hesaplanan.YukseklikHesapla(genislik) : oge.Height;
                oge.SetBounds(AutoScrollPosition.X + Padding.Left, y, genislik, yukseklik);
                y += yukseklik + aralik;
            }
            // Sayfanın sonunda da biraz boşluk kalsın.
            AutoScrollMinSize = new Size(0, y - AutoScrollPosition.Y - aralik + Padding.Bottom);
        }
        finally
        {
            _yerlestiriliyor = false;
        }
    }
}

/// <summary>Bölümün en üstündeki büyük başlık ve altında bir iki cümlelik açıklama.</summary>
internal sealed class SayfaBasligi : Control, IYerlesimOgesi, ITemaUyumlu
{
    private const TextFormatFlags Sarma = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl;
    private readonly string _aciklama;

    public SayfaBasligi(string baslik, string aciklama)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Text = baslik;
        _aciklama = aciklama;
    }

    public void TemaUygula() => Invalidate();

    private int AciklamaY => TextRenderer.MeasureText(Text, Tema.Baslik, Size.Empty, TextFormatFlags.NoPadding).Height + Tema.Px(this, 6);

    public int YukseklikHesapla(int genislik) =>
        AciklamaY + TextRenderer.MeasureText(_aciklama, Tema.Kucuk, new Size(genislik, int.MaxValue), Sarma).Height + Tema.Px(this, 2);

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Tema.SohbetZemin);
        TextRenderer.DrawText(e.Graphics, Text, Tema.Baslik, Point.Empty, Tema.Yazi, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(e.Graphics, _aciklama, Tema.Kucuk, new Rectangle(0, AciklamaY, Width, Height - AciklamaY), Tema.Soluk, Sarma);
    }
}

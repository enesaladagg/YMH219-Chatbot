using Chatbot.Models;

namespace Chatbot.UI.Controls;

/// <summary>
/// Mesaj balonlarını alt alta dizen, dikey kaydırılabilen sohbet alanı.
/// Konuşma geçmişini <see cref="GecmisiEsitle"/> ile artımlı olarak yansıtır:
/// yalnızca eklenen/silinen mesajların balonu oluşturulur veya kaldırılır, gerisi korunur.
/// Hata balonları geçmişte bulunmadığı için ayrıca <see cref="HataEkle"/> ile eklenir.
/// </summary>
internal sealed class SohbetPaneli : Panel
{
    private const string BosBaslik = "Merhaba! Bir mesaj yazarak sohbete başlayın.";
    private const string BosAciklama =
        "Yanıtlar bilgisayarınızda çalışan Ollama'dan gelir; Ollama'nın açık olduğundan emin olun.";

    // Ekrandaki sırasıyla balonlar ("yazıyor" göstergesi hariç).
    private readonly List<Control> _ogeler = new();
    private readonly YaziyorBalonu _yaziyor = new() { Visible = false };
    private bool _yerlestiriliyor;

    public SohbetPaneli()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        AutoScroll = true;
        BackColor = Tema.SohbetZemin;
        // Kaydırılabilir alan son balonun altında da üstteki kadar boşluk bıraksın.
        AutoScrollMargin = new Size(0, Kenar);
        Controls.Add(_yaziyor);
    }

    private int Kenar => Tema.Px(this, 20);
    private int Aralik => Tema.Px(this, 10);

    /// <summary>Ekranda en az bir hata balonu var mı?</summary>
    public bool HataVar => _ogeler.OfType<MesajBalonu>().Any(b => b.Tur == BalonTuru.Hata);

    /// <summary>
    /// Ekrandaki mesaj balonlarını verilen geçmişle eşitler. Mesaj kayıtları (record) değer
    /// eşitliği kullandığından, aynı metinli iki mesaj karışmasın diye referans eşitliğiyle karşılaştırılır.
    /// </summary>
    public void GecmisiEsitle(IReadOnlyList<Mesaj> gecmis)
    {
        var gorunur = gecmis.Where(m => m.Rol != MesajRolu.Sistem).ToList();
        var gecmistekiler = new HashSet<Mesaj>(gorunur, ReferenceEqualityComparer.Instance);
        var degisti = false;

        SuspendLayout();
        try
        {
            // Geçmişten çıkan mesajların balonlarını kaldır (ör. hata olunca geri alınan kullanıcı mesajı).
            foreach (var balon in _ogeler.OfType<MesajBalonu>().ToList())
            {
                if (balon.Mesaj is not null && !gecmistekiler.Contains(balon.Mesaj))
                {
                    OgeKaldir(balon);
                    degisti = true;
                }
            }

            // Henüz balonu olmayan yeni mesajları sona ekle.
            var gosterilenler = new HashSet<Mesaj>(
                _ogeler.OfType<MesajBalonu>().Select(b => b.Mesaj).OfType<Mesaj>(),
                ReferenceEqualityComparer.Instance);
            foreach (var mesaj in gorunur.Where(m => !gosterilenler.Contains(m)))
            {
                var tur = mesaj.Rol == MesajRolu.Kullanici ? BalonTuru.Kullanici : BalonTuru.Asistan;
                OgeEkle(new MesajBalonu(tur, mesaj.Icerik, mesaj));
                degisti = true;
            }
        }
        finally
        {
            ResumeLayout(false);
        }

        if (degisti) Yenile();
    }

    /// <summary>Kırmızı tonlu bir hata balonu ekler (geçmişe yazılmaz).</summary>
    public void HataEkle(string mesaj, string ipucu)
    {
        var metin = string.IsNullOrWhiteSpace(ipucu) ? mesaj : $"{mesaj}\n\n{ipucu}";
        OgeEkle(new MesajBalonu(BalonTuru.Hata, metin, baslik: "Bir sorun oluştu"));
        Yenile();
    }

    /// <summary>"Yazıyor…" göstergesini açar/kapatır; gösterge her zaman en altta durur.</summary>
    public void YaziyorGoster(bool goster)
    {
        if (_yaziyor.Visible == goster) return;
        _yaziyor.Visible = goster;
        Yenile();
    }

    /// <summary>Tüm balonları (hatalar dahil) kaldırır ve boş ekranı gösterir.</summary>
    public void Temizle()
    {
        SuspendLayout();
        foreach (var oge in _ogeler.ToList()) OgeKaldir(oge);
        ResumeLayout(false);
        AutoScrollPosition = Point.Empty;
        Yenile();
    }

    private void OgeEkle(Control oge)
    {
        _ogeler.Add(oge);
        Controls.Add(oge);
    }

    private void OgeKaldir(Control oge)
    {
        _ogeler.Remove(oge);
        Controls.Remove(oge);
        oge.Dispose();
    }

    /// <summary>Yeniden yerleştirir, boş durum yazısını günceller ve en alta kaydırır.</summary>
    private void Yenile()
    {
        PerformLayout();
        Invalidate();
        // Yerleşim bittikten sonra kaydırılabilir alan güncel olur; en alta in.
        AutoScrollPosition = new Point(0, DisplayRectangle.Height);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        Yerlestir();
        base.OnLayout(levent);
    }

    /// <summary>
    /// Öğeleri yukarıdan aşağı dizer. Dikey kaydırma çubuğunun genişliği baştan ayrılır;
    /// böylece çubuk görünüp kaybolduğunda balonlar yeniden sarılmaz ve yatay çubuk hiç çıkmaz.
    /// </summary>
    private void Yerlestir()
    {
        // Çocukların konumunu değiştirmek paneli yeniden yerleşime tetikler; iç içe çağrıyı engelle.
        if (_yerlestiriliyor) return;
        _yerlestiriliyor = true;
        SuspendLayout();
        try
        {
            var cubukPayi = VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth;
            var kullanilabilir = Math.Max(Tema.Px(this, 120), ClientSize.Width - cubukPayi - 2 * Kenar);
            var balonEnFazla = Math.Min(Tema.Px(this, 720), (int)(kullanilabilir * 0.78));

            // AutoScroll panellerde konumlar kaydırma miktarına göre verilir (AutoScrollPosition negatiftir).
            var y = AutoScrollPosition.Y + Kenar;
            var hepsi = _yaziyor.Visible ? _ogeler.Append(_yaziyor) : _ogeler;
            foreach (var oge in hepsi)
            {
                var sohbetOgesi = (ISohbetOgesi)oge;
                sohbetOgesi.Boyutla(balonEnFazla);
                var x = sohbetOgesi.SagaYasli ? Kenar + kullanilabilir - oge.Width : Kenar;
                oge.Location = new Point(x, y);
                y += oge.Height + Aralik;
            }
        }
        finally
        {
            ResumeLayout(false);
            _yerlestiriliyor = false;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_ogeler.Count > 0 || _yaziyor.Visible) return;

        // Boş durum: ortada kısa bir karşılama yazısı.
        var genislik = Math.Min(ClientSize.Width - 2 * Kenar, Tema.Px(this, 520));
        var x = (ClientSize.Width - genislik) / 2;
        var baslikBoyu = TextRenderer.MeasureText(BosBaslik, Tema.BosDurumBaslik, new Size(genislik, int.MaxValue), TextFormatFlags.WordBreak);
        var aciklamaBoyu = TextRenderer.MeasureText(BosAciklama, Tema.Govde, new Size(genislik, int.MaxValue), TextFormatFlags.WordBreak);
        var y = (ClientSize.Height - baslikBoyu.Height - aciklamaBoyu.Height - Tema.Px(this, 8)) / 2;

        var ortala = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter;
        TextRenderer.DrawText(e.Graphics, BosBaslik, Tema.BosDurumBaslik,
            new Rectangle(x, y, genislik, baslikBoyu.Height), Tema.Yazi, ortala);
        TextRenderer.DrawText(e.Graphics, BosAciklama, Tema.Govde,
            new Rectangle(x, y + baslikBoyu.Height + Tema.Px(this, 8), genislik, aciklamaBoyu.Height), Tema.Soluk, ortala);
    }
}

using Chatbot.Models;

namespace Chatbot.UI.Controls;

/// <summary>
/// Mesaj balonlarını alt alta dizen, dikey kaydırılabilen sohbet alanı.
/// Konuşma geçmişini <see cref="GecmisiEsitle"/> ile artımlı olarak yansıtır:
/// yalnızca eklenen/silinen mesajların balonu oluşturulur veya kaldırılır, gerisi korunur.
/// Geçmişte olmayan öğeler (hata ve bilgi balonları, akan yanıtın "canlı" balonu) ayrıca eklenir.
/// </summary>
internal sealed class SohbetPaneli : Panel, ITemaUyumlu
{
    private const string BosBaslik = "Merhaba! Bir mesaj yazarak sohbete başlayın.";

    // Ekrandaki sırasıyla balonlar (canlı balon ve "yazıyor" göstergesi hariç).
    private readonly List<Control> _ogeler = new();
    private readonly YaziyorBalonu _yaziyor = new() { Visible = false };
    private MesajBalonu? _canli;
    private bool _yerlestiriliyor;
    private bool _eylemlerAcik = true;

    public SohbetPaneli()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        AutoScroll = true;
        // Kaydırılabilir alan son balonun altında da üstteki kadar boşluk bıraksın.
        AutoScrollMargin = new Size(0, Kenar);
        Controls.Add(_yaziyor);
        TemaUygula();
    }

    /// <summary>Bir asistan balonunda "Yeniden üret"e tıklandı.</summary>
    public event EventHandler? YenidenUretIstendi;

    /// <summary>Boş sohbette başlığın altında gösterilen açıklama (sağlayıcıya göre değişir).</summary>
    public string BosAciklama { get; set; } = "";

    private int Kenar => Tema.Px(this, 20);
    private int Aralik => Tema.Px(this, 10);

    /// <summary>Ekranda en az bir hata balonu var mı?</summary>
    public bool HataVar => _ogeler.OfType<MesajBalonu>().Any(b => b.Tur == BalonTuru.Hata);

    /// <summary>Ekrandaki öğeler, sırasıyla (testler ve denetim için).</summary>
    public IReadOnlyList<Control> Ogeler => _ogeler;

    /// <summary>Akmakta olan yanıtın balonu; yoksa null.</summary>
    public MesajBalonu? CanliBalon => _canli;

    /// <summary>
    /// Kopyala/Yeniden üret bağlantıları kullanılabilir mi? Yanıt beklenirken false yapılır;
    /// böylece aynı anda ikinci bir istek başlatılamaz.
    /// </summary>
    public bool EylemlerAcik
    {
        get => _eylemlerAcik;
        set
        {
            _eylemlerAcik = value;
            SonYanitiIsaretle();
        }
    }

    public void TemaUygula()
    {
        BackColor = Tema.SohbetZemin;
        Invalidate();
    }

    /// <summary>Kullanıcı en alttaysa true; yeni metin gelince yalnızca o zaman otomatik kaydırılır.</summary>
    public bool EnAltta =>
        !VerticalScroll.Visible || -AutoScrollPosition.Y + ClientSize.Height >= DisplayRectangle.Height - Tema.Px(this, 40);

    /// <summary>
    /// Ekrandaki mesaj balonlarını verilen geçmişle eşitler. Mesaj kayıtları (record) değer
    /// eşitliği kullandığından, aynı metinli iki mesaj karışmasın diye referans eşitliğiyle karşılaştırılır.
    /// </summary>
    public void GecmisiEsitle(IReadOnlyList<Mesaj> gecmis)
    {
        var gorunur = gecmis.Where(m => m.Rol != MesajRolu.Sistem).ToList();
        var gecmistekiler = new HashSet<Mesaj>(gorunur, ReferenceEqualityComparer.Instance);
        var altta = EnAltta;
        var degisti = false;
        var kullaniciEklendi = false;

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
                var kullanici = mesaj.Rol == MesajRolu.Kullanici;
                // Akan yanıt tamamlandı: canlı balonun yerini kalıcı balon alır (aynı yerleşimde, titremeden).
                if (!kullanici) CanliKaldir();

                var balon = new MesajBalonu(kullanici ? BalonTuru.Kullanici : BalonTuru.Asistan, mesaj.Icerik, mesaj);
                balon.YenidenUretIstendi += (_, _) => YenidenUretIstendi?.Invoke(this, EventArgs.Empty);
                OgeEkle(balon);
                kullaniciEklendi |= kullanici;
                degisti = true;
            }
            SonYanitiIsaretle();
        }
        finally
        {
            ResumeLayout(false);
        }

        // Kullanıcı yeni mesaj yazdıysa her zaman en alta inilir; diğer durumlarda okuduğu yer korunur.
        if (degisti) Yenile(altta || kullaniciEklendi);
    }

    /// <summary>Kırmızı tonlu bir hata balonu ekler (geçmişe yazılmaz).</summary>
    public void HataEkle(string mesaj, string ipucu)
    {
        var metin = string.IsNullOrWhiteSpace(ipucu) ? mesaj : $"{mesaj}\n\n{ipucu}";
        OgeEkle(new MesajBalonu(BalonTuru.Hata, metin, baslik: "Bir sorun oluştu"));
        Yenile(true);
    }

    /// <summary>Ortada küçük, gri bir sistem bilgisi balonu ekler (geçmişe yazılmaz).</summary>
    public void BilgiEkle(string metin)
    {
        OgeEkle(new BilgiBalonu(metin));
        Yenile(true);
    }

    /// <summary>"Yazıyor…" göstergesini açar/kapatır; gösterge her zaman en altta durur.</summary>
    public void YaziyorGoster(bool goster)
    {
        if (_yaziyor.Visible == goster) return;
        var altta = EnAltta;
        _yaziyor.Visible = goster;
        Yenile(altta);
    }

    /// <summary>
    /// Akan yanıtın metnini canlı balonda gösterir; balon yoksa "yazıyor" göstergesinin yerine oluşturulur.
    /// Kullanıcı yukarı kaydırıp eski mesajları okuyorsa ekran zorla aşağı çekilmez.
    /// </summary>
    public void CanliGuncelle(string metin)
    {
        var altta = EnAltta;
        if (_canli is null)
        {
            _canli = new MesajBalonu(BalonTuru.Asistan, metin);
            Controls.Add(_canli);
            _yaziyor.Visible = false;
        }
        else
        {
            _canli.MetniGuncelle(metin);
        }
        Yenile(altta);
    }

    /// <summary>Canlı balonu kaldırır (yanıt hata ile bittiğinde).</summary>
    public void CanliBitir()
    {
        if (_canli is null) return;
        CanliKaldir();
        Yenile(EnAltta);
    }

    /// <summary>Tüm balonları (hatalar dahil) kaldırır ve boş ekranı gösterir.</summary>
    public void Temizle()
    {
        SuspendLayout();
        foreach (var oge in _ogeler.ToList()) OgeKaldir(oge);
        CanliKaldir();
        ResumeLayout(false);
        AutoScrollPosition = Point.Empty;
        Yenile(true);
    }

    private void CanliKaldir()
    {
        if (_canli is null) return;
        Controls.Remove(_canli);
        _canli.Dispose();
        _canli = null;
    }

    /// <summary>"Yeniden üret" yalnızca geçmişin son mesajı bir asistan yanıtıysa ve beklenen bir yanıt yoksa görünür.</summary>
    private void SonYanitiIsaretle()
    {
        var gecmisBalonlari = _ogeler.OfType<MesajBalonu>().Where(b => b.Mesaj is not null).ToList();
        var son = gecmisBalonlari.LastOrDefault();
        foreach (var balon in gecmisBalonlari)
            balon.SonYanit = _eylemlerAcik && balon == son && balon.Tur == BalonTuru.Asistan;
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

    /// <summary>Yeniden yerleştirir, boş durum yazısını günceller; istenirse en alta kaydırır.</summary>
    private void Yenile(bool enAltaKaydir)
    {
        PerformLayout();
        Invalidate();
        // Yerleşim bittikten sonra kaydırılabilir alan güncel olur; en alta in.
        if (enAltaKaydir) AutoScrollPosition = new Point(0, DisplayRectangle.Height);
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
            IEnumerable<Control> hepsi = _ogeler;
            if (_canli is not null) hepsi = hepsi.Append(_canli);
            if (_yaziyor.Visible) hepsi = hepsi.Append(_yaziyor);
            foreach (var oge in hepsi)
            {
                var sohbetOgesi = (ISohbetOgesi)oge;
                // Bilgi balonları ortalanır; sohbet akışını bölmesin diye biraz daha dar tutulur.
                sohbetOgesi.Boyutla(sohbetOgesi.Hiza == OgeHizasi.Orta ? Math.Min(balonEnFazla, Tema.Px(this, 560)) : balonEnFazla);
                var x = sohbetOgesi.Hiza switch
                {
                    OgeHizasi.Sag => Kenar + kullanilabilir - oge.Width,
                    OgeHizasi.Orta => Kenar + (kullanilabilir - oge.Width) / 2,
                    _ => Kenar
                };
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
        if (_ogeler.Count > 0 || _yaziyor.Visible || _canli is not null) return;

        // Boş durum: ortada kısa bir karşılama yazısı.
        var genislik = Math.Max(Tema.Px(this, 60), Math.Min(ClientSize.Width - 2 * Kenar, Tema.Px(this, 520)));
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

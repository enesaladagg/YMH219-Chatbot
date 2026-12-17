using System.Drawing.Drawing2D;
using Chatbot.Models;

namespace Chatbot.UI.Controls;

/// <summary>Boş sohbet ekranındaki hazır başlangıç önerisi ("öneri çipi").</summary>
/// <param name="Baslik">Çipte görünen kısa yazı.</param>
/// <param name="Simge">Çipin solundaki simge (bkz. <see cref="Simgeler"/>).</param>
/// <param name="Metin">Mesaj kutusuna yazılacak metin.</param>
/// <param name="HemenGonder">true ise metin hemen gönderilir; false ise kullanıcı devamını yazar (ör. kodu yapıştırır).</param>
internal sealed record SohbetOnerisi(string Baslik, string Simge, string Metin, bool HemenGonder);

/// <summary>
/// Mesaj balonlarını alt alta dizen, dikey kaydırılabilen sohbet alanı.
/// Konuşma geçmişini <see cref="GecmisiEsitle"/> ile artımlı olarak yansıtır:
/// yalnızca eklenen/silinen mesajların balonu oluşturulur veya kaldırılır, gerisi korunur.
/// Geçmişte olmayan öğeler (hata ve bilgi balonları, akan yanıtın "canlı" balonu) ayrıca eklenir.
/// Yeni eklenen tek tük öğeler kısa bir giriş animasyonuyla belirir; kayıtlı bir sohbet açılırken
/// (toplu yükleme) animasyon yapılmaz. Sohbet boşken ortada bir karşılama ve öneri çipleri gösterilir.
/// </summary>
internal sealed class SohbetPaneli : Panel, ITemaUyumlu
{
    private const string BosBaslik = "Merhaba! Size nasıl yardımcı olabilirim?";

    /// <summary>Bir seferde bundan fazla öğe eklenirse (toplu yükleme) giriş animasyonu oynatılmaz.</summary>
    private const int EnFazlaAnimasyonluOge = 2;

    /// <summary>Boş ekrandaki öneri çipleri.</summary>
    public static readonly IReadOnlyList<SohbetOnerisi> Oneriler = new[]
    {
        new SohbetOnerisi("Kapsüllemeyi örnekle açıkla", Simgeler.Egitim,
            "C#'ta kapsüllemeyi (encapsulation) kısa bir sınıf örneğiyle açıkla.", HemenGonder: true),
        new SohbetOnerisi("Bu kodu incele", Simgeler.Kod,
            "Aşağıdaki kodu incele; hataları ve iyileştirme önerilerini madde madde yaz:\r\n", HemenGonder: false),
        new SohbetOnerisi("Bir metni özetle", Simgeler.Belge,
            "Şu metni 3 maddede özetle:\r\n", HemenGonder: false),
        new SohbetOnerisi("Sınav için bana soru sor", Simgeler.Soru,
            "Nesne yönelimli programlama sınavına hazırlanıyorum. Bana 3 kısa soru sor; cevaplarımı bekle, sonra değerlendir.", HemenGonder: true),
    };

    // Ekrandaki sırasıyla balonlar (canlı balon ve "yazıyor" göstergesi hariç).
    private readonly List<Control> _ogeler = new();
    private readonly YaziyorBalonu _yaziyor = new() { Visible = false };
    private readonly List<AnimasyonluButon> _cipler = new();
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

        foreach (var oneri in Oneriler)
        {
            var cip = new AnimasyonluButon(ButonTuru.Ikincil, oneri.Baslik, oneri.Simge)
            {
                Font = Tema.Kucuk,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(Tema.Px(this, Tema.Bosluk.M), 0, Tema.Px(this, Tema.Bosluk.S), 0),
                AccessibleDescription = oneri.Metin
            };
            cip.Click += (_, _) => OneriSecildi?.Invoke(this, oneri);
            _cipler.Add(cip);
            Controls.Add(cip);
        }
        TemaUygula();
    }

    /// <summary>Bir asistan balonunda "Yeniden üret"e tıklandı.</summary>
    public event EventHandler? YenidenUretIstendi;

    /// <summary>Boş ekrandaki bir öneri çipine tıklandı.</summary>
    public event EventHandler<SohbetOnerisi>? OneriSecildi;

    /// <summary>Boş sohbette başlığın altında gösterilen açıklama (sağlayıcıya göre değişir).</summary>
    public string BosAciklama { get; set; } = "";

    private int Kenar => Tema.Px(this, Tema.Bosluk.XL);
    private int Aralik => Tema.Px(this, Tema.Bosluk.M);

    /// <summary>Ekranda en az bir hata balonu var mı?</summary>
    public bool HataVar => _ogeler.OfType<MesajBalonu>().Any(b => b.Tur == BalonTuru.Hata);

    /// <summary>Ekrandaki öğeler, sırasıyla (testler ve denetim için).</summary>
    public IReadOnlyList<Control> Ogeler => _ogeler;

    /// <summary>Akmakta olan yanıtın balonu; yoksa null.</summary>
    public MesajBalonu? CanliBalon => _canli;

    /// <summary>Boş ekrandaki öneri çipleri (testler için).</summary>
    public IReadOnlyList<AnimasyonluButon> Cipler => _cipler;

    /// <summary>Sohbet boş mu? (Karşılama ekranı ve öneri çipleri yalnızca o zaman görünür.)</summary>
    public bool Bos => _ogeler.Count == 0 && !_yaziyor.Visible && _canli is null;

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
    /// <param name="animasyonlu">
    /// false ise yeni balonlar animasyonsuz eklenir (ör. kayıtlı sohbet açılırken). true olsa da bir
    /// seferde ikiden fazla balon eklenirse animasyon yapılmaz.
    /// </param>
    public void GecmisiEsitle(IReadOnlyList<Mesaj> gecmis, bool animasyonlu = true)
    {
        var gorunur = gecmis.Where(m => m.Rol != MesajRolu.Sistem).ToList();
        var gecmistekiler = new HashSet<Mesaj>(gorunur, ReferenceEqualityComparer.Instance);
        var altta = EnAltta;
        var degisti = false;
        var kullaniciEklendi = false;
        var canlandirilacaklar = new List<ISohbetOgesi>();
        var eklenenSayisi = 0;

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
                // Bu balon yeni değil, canlı balonun devamıdır; giriş animasyonu oynatılmaz.
                var canliYerine = !kullanici && _canli is not null;
                if (!kullanici) CanliKaldir();

                var balon = new MesajBalonu(kullanici ? BalonTuru.Kullanici : BalonTuru.Asistan, mesaj.Icerik, mesaj);
                balon.YenidenUretIstendi += (_, _) => YenidenUretIstendi?.Invoke(this, EventArgs.Empty);
                OgeEkle(balon);
                eklenenSayisi++;
                if (!canliYerine) canlandirilacaklar.Add(balon);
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
        if (!degisti) return;
        Yenile(altta || kullaniciEklendi);
        if (animasyonlu && eklenenSayisi <= EnFazlaAnimasyonluOge)
            foreach (var oge in canlandirilacaklar) oge.GirisOynat();
    }

    /// <summary>Kırmızı tonlu bir hata balonu ekler (geçmişe yazılmaz).</summary>
    public void HataEkle(string mesaj, string ipucu)
    {
        var metin = string.IsNullOrWhiteSpace(ipucu) ? mesaj : $"{mesaj}\n\n{ipucu}";
        var balon = new MesajBalonu(BalonTuru.Hata, metin, baslik: "Bir sorun oluştu");
        OgeEkle(balon);
        Yenile(true);
        balon.GirisOynat();
    }

    /// <summary>Ortada küçük, gri bir sistem bilgisi balonu ekler (geçmişe yazılmaz).</summary>
    public void BilgiEkle(string metin)
    {
        var balon = new BilgiBalonu(metin);
        OgeEkle(balon);
        Yenile(true);
        balon.GirisOynat();
    }

    /// <summary>"Yazıyor…" göstergesini açar/kapatır; gösterge her zaman en altta durur.</summary>
    public void YaziyorGoster(bool goster)
    {
        if (_yaziyor.Visible == goster) return;
        var altta = EnAltta;
        _yaziyor.Visible = goster;
        Yenile(altta);
        if (goster) _yaziyor.GirisOynat();
    }

    /// <summary>
    /// Akan yanıtın metnini canlı balonda gösterir; balon yoksa "yazıyor" göstergesinin yerine oluşturulur.
    /// Kullanıcı yukarı kaydırıp eski mesajları okuyorsa ekran zorla aşağı çekilmez.
    /// Canlı balon "yazıyor" göstergesinin yerini aldığı için giriş animasyonu oynatılmaz; her güncellemede de oynatılmaz.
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

    /// <summary>Yeniden yerleştirir, boş durumu günceller; istenirse en alta kaydırır.</summary>
    private void Yenile(bool enAltaKaydir)
    {
        // Öneri çipleri yalnızca boş sohbette görünür (görünmeyen kontroller kaydırma alanına katılmaz).
        var bos = Bos;
        foreach (var cip in _cipler) cip.Visible = bos;
        PerformLayout();
        Invalidate();
        // Yerleşim bittikten sonra kaydırılabilir alan güncel olur; en alta in. Boş ekran hep baştan gösterilir.
        if (bos) AutoScrollPosition = Point.Empty;
        else if (enAltaKaydir) AutoScrollPosition = new Point(0, DisplayRectangle.Height);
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
            if (Bos)
            {
                CipleriYerlestir();
                return;
            }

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

    // ---------------------------------------------------------------- Boş ekran (karşılama)

    /// <summary>Boş ekrandaki parçaların konumları; hem çizim hem çiplerin yerleşimi aynı hesabı kullanır.</summary>
    private readonly record struct BosDuzen(Rectangle Simge, Rectangle Baslik, Rectangle Aciklama, Rectangle[] Cipler);

    /// <summary>
    /// Ortalanmış blok: yuvarlak simge, başlık, açıklama ve 2 sütunlu (dar pencerede tek sütunlu) öneri çipleri.
    /// Yükseklik yetmezse önce simge çıkarılır; blok hiçbir zaman üst kenarın dışına taşmaz.
    /// </summary>
    private BosDuzen BosDurumDuzeni()
    {
        var genislik = Math.Max(Tema.Px(this, 120), Math.Min(ClientSize.Width - 2 * Kenar, Tema.Px(this, 560)));
        var x = (ClientSize.Width - genislik) / 2;
        var sutun = genislik >= Tema.Px(this, 440) ? 2 : 1;
        var cipAraligi = Tema.Px(this, Tema.Bosluk.S);
        var cipGenisligi = (genislik - (sutun - 1) * cipAraligi) / sutun;
        var cipYuksekligi = Tema.Px(this, 40);
        var satir = (_cipler.Count + sutun - 1) / sutun;
        var cipBlogu = satir * cipYuksekligi + (satir - 1) * cipAraligi;

        const TextFormatFlags Sar = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter;
        var baslikBoyu = TextRenderer.MeasureText(BosBaslik, Tema.BosDurumBaslik, new Size(genislik, int.MaxValue), Sar).Height;
        var aciklamaBoyu = TextRenderer.MeasureText(BosAciklama, Tema.Govde, new Size(genislik, int.MaxValue), Sar).Height;

        var simgeBoyu = Tema.Px(this, 56);
        var simgeAraligi = Tema.Px(this, Tema.Bosluk.L);
        var metinAraligi = Tema.Px(this, Tema.Bosluk.S);
        var cipUstAraligi = Tema.Px(this, Tema.Bosluk.XL);
        var toplam = simgeBoyu + simgeAraligi + baslikBoyu + metinAraligi + aciklamaBoyu + cipUstAraligi + cipBlogu;
        if (toplam > ClientSize.Height - 2 * Kenar)
        {
            // Alçak pencerede simge gösterilmez; çipler sığsın.
            toplam -= simgeBoyu + simgeAraligi;
            simgeBoyu = simgeAraligi = 0;
        }

        // Alçak pencerede blok sığmazsa panel kaydırılabilir; konumlar da balonlardaki gibi kaydırma miktarına göre verilir.
        var y = AutoScrollPosition.Y + Math.Max(Kenar, (ClientSize.Height - toplam) / 2);
        var simge = new Rectangle((ClientSize.Width - simgeBoyu) / 2, y, simgeBoyu, simgeBoyu);
        y += simgeBoyu + simgeAraligi;
        var baslik = new Rectangle(x, y, genislik, baslikBoyu);
        y += baslikBoyu + metinAraligi;
        var aciklama = new Rectangle(x, y, genislik, aciklamaBoyu);
        y += aciklamaBoyu + cipUstAraligi;

        var cipler = new Rectangle[_cipler.Count];
        for (var i = 0; i < cipler.Length; i++)
        {
            var (s, k) = (i / sutun, i % sutun);
            cipler[i] = new Rectangle(x + k * (cipGenisligi + cipAraligi), y + s * (cipYuksekligi + cipAraligi), cipGenisligi, cipYuksekligi);
        }
        return new BosDuzen(simge, baslik, aciklama, cipler);
    }

    private void CipleriYerlestir()
    {
        var duzen = BosDurumDuzeni();
        for (var i = 0; i < _cipler.Count; i++) _cipler[i].Bounds = duzen.Cipler[i];
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!Bos) return;

        var g = e.Graphics;
        var duzen = BosDurumDuzeni();
        if (duzen.Simge.Width > 0)
        {
            // Vurgu renginin soluk tonunda bir daire ve içinde sohbet simgesi.
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var firca = new SolidBrush(Tema.SeciliOge)) g.FillEllipse(firca, duzen.Simge);
            TextRenderer.DrawText(g, Simgeler.Sohbet, Tema.SimgeFontu(20F), duzen.Simge, Tema.Vurgu,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        var ortala = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter;
        TextRenderer.DrawText(g, BosBaslik, Tema.BosDurumBaslik, duzen.Baslik, Tema.Yazi, ortala);
        TextRenderer.DrawText(g, BosAciklama, Tema.Govde, duzen.Aciklama, Tema.Soluk, ortala);
    }
}

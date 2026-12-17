using System.Drawing.Drawing2D;
using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.UI.Controls;

/// <summary>Bir kod kartına tıklandı: hangi balonun kaçıncı kartı.</summary>
internal sealed record KodAcmaIstegi(MesajBalonu Balon, int Sira);

/// <summary>
/// Mesaj balonlarını alt alta dizen, dikey kaydırılabilen sohbet alanı.
/// Konuşma geçmişini <see cref="GecmisiEsitle"/> ile artımlı olarak yansıtır:
/// yalnızca eklenen/silinen mesajların balonu oluşturulur veya kaldırılır, gerisi korunur.
/// Geçmişte olmayan öğeler (hata ve bilgi balonları, akan yanıtın "canlı" balonu) ayrıca eklenir.
/// Yeni eklenen tek tük öğeler kısa bir giriş animasyonuyla belirir; kayıtlı bir sohbet açılırken
/// (toplu yükleme) animasyon yapılmaz. Sohbet boşken ortada bir karşılama ve öneri çipleri gösterilir;
/// çipler her seferinde <see cref="OneriKatalogu"/>'ndaki geniş havuzdan rastgele seçilir.
/// </summary>
internal sealed class SohbetPaneli : Panel, ITemaUyumlu
{
    private const string BosBaslik = "Merhaba! Ne konuşmak istersiniz?";
    private const string BosAltBaslik = "Aklınıza gelen her şeyi sorabilirsiniz: yazı, kod, ders, plan, çeviri…";
    private const int CipSayisi = 4;

    /// <summary>Bir seferde bundan fazla öğe eklenirse (toplu yükleme) giriş animasyonu oynatılmaz.</summary>
    private const int EnFazlaAnimasyonluOge = 2;

    // Ekrandaki sırasıyla balonlar (canlı balon ve "yazıyor" göstergesi hariç).
    private readonly List<Control> _ogeler = new();
    private readonly YaziyorBalonu _yaziyor = new() { Visible = false };
    private readonly List<AnimasyonluButon> _cipler = new();
    private MesajBalonu? _canli;
    private bool _yerlestiriliyor;
    private bool _eylemlerAcik = true;
    private bool _uzunKoduKartla;
    private bool _bosGosteriliyor;

    public SohbetPaneli()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        AutoScroll = true;
        // Kaydırılabilir alan son balonun altında da üstteki kadar boşluk bıraksın.
        AutoScrollMargin = new Size(0, Kenar);
        Controls.Add(_yaziyor);

        // Çip kontrolleri bir kez oluşturulur; boş ekran her gösterildiğinde yalnızca içerikleri değişir.
        for (var i = 0; i < CipSayisi; i++)
        {
            var cip = new AnimasyonluButon(ButonTuru.Ikincil)
            {
                Font = Tema.Kucuk,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(Tema.Px(this, Tema.Bosluk.M), 0, Tema.Px(this, Tema.Bosluk.S), 0)
            };
            cip.Click += (_, _) =>
            {
                if (cip.Tag is Oneri oneri) OneriSecildi?.Invoke(this, oneri);
            };
            _cipler.Add(cip);
            Controls.Add(cip);
        }
        CipleriKaristir();
        _bosGosteriliyor = true;
        TemaUygula();
    }

    /// <summary>Bir asistan balonunda "Yeniden üret"e tıklandı.</summary>
    public event EventHandler? YenidenUretIstendi;

    /// <summary>Bir kullanıcı balonunda "Düzenle"ye tıklandı; değer mesajın metnidir.</summary>
    public event EventHandler<string>? DuzenleIstendi;

    /// <summary>Boş ekrandaki bir öneri çipine tıklandı.</summary>
    public event EventHandler<Oneri>? OneriSecildi;

    /// <summary>Bir asistan balonundaki kod kartına tıklandı.</summary>
    public event EventHandler<KodAcmaIstegi>? KodAcIstendi;

    /// <summary>
    /// Akan yanıt bitti ve canlı balonun yerini geçmişteki kalıcı balon aldı (yeni balon verilir).
    /// Kod paneli canlı balonun kodunu gösteriyorsa bundan sonra yeni balona bağlanır.
    /// </summary>
    public event EventHandler<MesajBalonu>? CanliBalonKalicilasti;

    /// <summary>Boş sohbette öneri çiplerinin altında küçük yazıyla gösterilen not (sağlayıcıya göre değişir).</summary>
    public string BosAciklama { get; set; } = "";

    /// <summary>Öneri çiplerini seçen rastgele sayı üreteci (ekran görüntüsü araçları sabit tohum verebilir).</summary>
    internal Random Rastgele { get; set; } = new();

    /// <summary>
    /// Uzun kodlar balonlarda kart olarak mı gösterilsin (kod paneli açık mı)? Değişince ekrandaki tüm
    /// asistan balonları yeni duruma göre yeniden kurulur.
    /// </summary>
    public bool UzunKoduKartla
    {
        get => _uzunKoduKartla;
        set
        {
            if (_uzunKoduKartla == value) return;
            _uzunKoduKartla = value;
            foreach (var balon in TumBalonlar()) balon.KodKartlari = value;
            Yenile(EnAltta);
        }
    }

    /// <summary>Ekrandaki tüm mesaj balonları (canlı balon dahil).</summary>
    public IEnumerable<MesajBalonu> TumBalonlar()
    {
        var balonlar = _ogeler.OfType<MesajBalonu>();
        return _canli is null ? balonlar : balonlar.Append(_canli);
    }

    /// <summary>Boş ekrandaki çiplere havuzdan yeni, rastgele öneriler yerleştirir.</summary>
    internal void CipleriKaristir()
    {
        var oneriler = OneriKatalogu.Sec(_cipler.Count, Rastgele);
        for (var i = 0; i < _cipler.Count; i++)
        {
            var cip = _cipler[i];
            var oneri = i < oneriler.Count ? oneriler[i] : null;
            cip.Tag = oneri;
            cip.Text = oneri?.Baslik ?? "";
            cip.Simge = oneri is null ? "" : KategoriSimgesi(oneri.Kategori);
            cip.AccessibleDescription = oneri?.Metin;
        }
    }

    private static string KategoriSimgesi(OneriKategorisi kategori) => kategori switch
    {
        OneriKategorisi.Yazi => Simgeler.Eposta,
        OneriKategorisi.Kod => Simgeler.Kod,
        OneriKategorisi.Ogrenme => Simgeler.Egitim,
        OneriKategorisi.Planlama => Simgeler.Takvim,
        OneriKategorisi.Fikir => Simgeler.Ampul,
        OneriKategorisi.Ceviri => Simgeler.Ceviri,
        OneriKategorisi.Ozet => Simgeler.Belge,
        OneriKategorisi.Matematik => Simgeler.HesapMakinesi,
        _ => Simgeler.Ev
    };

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
        MesajBalonu? kalicilasan = null;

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

                var balon = BalonOlustur(kullanici ? BalonTuru.Kullanici : BalonTuru.Asistan, mesaj.Icerik, mesaj);
                balon.YenidenUretIstendi += (_, _) => YenidenUretIstendi?.Invoke(this, EventArgs.Empty);
                balon.DuzenleIstendi += (_, metin) => DuzenleIstendi?.Invoke(this, metin);
                OgeEkle(balon);
                if (canliYerine) kalicilasan = balon;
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
        if (kalicilasan is not null) CanliBalonKalicilasti?.Invoke(this, kalicilasan);
        if (animasyonlu && eklenenSayisi <= EnFazlaAnimasyonluOge)
            foreach (var oge in canlandirilacaklar) oge.GirisOynat();
    }

    /// <summary>
    /// Kırmızı tonlu bir hata balonu ekler (geçmişe yazılmaz). <paramref name="tekrarDene"/> verilirse balonun altında
    /// "Tekrar dene" butonu çıkar ve tıklanınca bu iş çalıştırılır.
    /// </summary>
    public MesajBalonu HataEkle(string mesaj, string ipucu, Action? tekrarDene = null)
    {
        var metin = string.IsNullOrWhiteSpace(ipucu) ? mesaj : $"{mesaj}\n\n{ipucu}";
        var balon = new MesajBalonu(BalonTuru.Hata, metin, baslik: "Bir sorun oluştu", tekrarDenenebilir: tekrarDene is not null);
        if (tekrarDene is not null) balon.TekrarDeneIstendi += (_, _) => tekrarDene();
        OgeEkle(balon);
        Yenile(true);
        balon.GirisOynat();
        return balon;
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
            _canli = BalonOlustur(BalonTuru.Asistan, metin, mesaj: null);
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

    /// <summary>Mesaj balonu oluşturur; kod kartı tıklamalarını panelin kendi olayına bağlar.</summary>
    private MesajBalonu BalonOlustur(BalonTuru tur, string metin, Mesaj? mesaj)
    {
        var balon = new MesajBalonu(tur, metin, mesaj, kodKartlari: _uzunKoduKartla);
        balon.KodAcIstendi += (_, sira) => KodAcIstendi?.Invoke(this, new KodAcmaIstegi(balon, sira));
        return balon;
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
        // Boş ekran yeniden gösterilirken (ör. yeni sohbet) çiplere havuzdan yeni öneriler gelir.
        var bos = Bos;
        if (bos && !_bosGosteriliyor) CipleriKaristir();
        _bosGosteriliyor = bos;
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
    private readonly record struct BosDuzen(Rectangle Simge, Rectangle Baslik, Rectangle AltBaslik, Rectangle[] Cipler, Rectangle Not);

    /// <summary>
    /// Ortalanmış blok: yuvarlak simge, başlık, alt başlık, 2 sütunlu (dar pencerede tek sütunlu) öneri çipleri
    /// ve en altta küçük yazıyla not (yanıtların nereden geldiği).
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
        var altBaslikBoyu = TextRenderer.MeasureText(BosAltBaslik, Tema.Govde, new Size(genislik, int.MaxValue), Sar).Height;
        var notBoyu = TextRenderer.MeasureText(BosAciklama, Tema.CokKucuk, new Size(genislik, int.MaxValue), Sar).Height;

        var simgeBoyu = Tema.Px(this, 56);
        var simgeAraligi = Tema.Px(this, Tema.Bosluk.L);
        var metinAraligi = Tema.Px(this, Tema.Bosluk.S);
        var cipUstAraligi = Tema.Px(this, Tema.Bosluk.XL);
        var notUstAraligi = Tema.Px(this, Tema.Bosluk.L);
        var toplam = simgeBoyu + simgeAraligi + baslikBoyu + metinAraligi + altBaslikBoyu + cipUstAraligi + cipBlogu + notUstAraligi + notBoyu;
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
        var altBaslik = new Rectangle(x, y, genislik, altBaslikBoyu);
        y += altBaslikBoyu + cipUstAraligi;

        var cipler = new Rectangle[_cipler.Count];
        for (var i = 0; i < cipler.Length; i++)
        {
            var (s, k) = (i / sutun, i % sutun);
            cipler[i] = new Rectangle(x + k * (cipGenisligi + cipAraligi), y + s * (cipYuksekligi + cipAraligi), cipGenisligi, cipYuksekligi);
        }
        var not = new Rectangle(x, y + cipBlogu + notUstAraligi, genislik, notBoyu);
        return new BosDuzen(simge, baslik, altBaslik, cipler, not);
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
        TextRenderer.DrawText(g, BosAltBaslik, Tema.Govde, duzen.AltBaslik, Tema.Soluk, ortala);
        TextRenderer.DrawText(g, BosAciklama, Tema.CokKucuk, duzen.Not, Tema.Soluk, ortala);
    }
}

using System.Drawing.Drawing2D;
using Chatbot.Services;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Asistan balonunda uzun bir kod bloğunun yerine gösterilen küçük, tıklanabilir kart (Claude'daki
/// "artifact" kartları gibi). Solda kod simgesi, ortada başlık ("Ogrenci sınıfı") ve altında
/// "C# · 18 satır", sağda "Aç" yazar. Tıklanınca kod sağdaki <see cref="KodPaneli"/>'nde açılır.
/// <para>
/// Animasyonlar: fare üzerine gelince zemin ve kenar rengi yumuşakça değişir; panelde açık olan kartın
/// kenarı vurgu rengine döner; kod hâlâ yazılıyorsa küçük bir nokta nabız gibi atar.
/// </para>
/// Kart çizimi tamamen elle yapılır; renkler her çizimde <see cref="Tema"/>'dan okunur.
/// </summary>
internal sealed class KodKarti : Control, ITemaUyumlu
{
    private const string AcYazisi = "Aç";
    private const int NabizSuresiMs = 1000;

    private readonly AnimasyonluDeger _uzerinde;
    private readonly AnimasyonluDeger _secim;
    private Animasyon? _nabiz;
    private double _nabizEvresi;
    private KodParcasi _parca;
    private string _baslik = "";
    private string _bilgi = "";
    private bool _secili;
    private bool _yaziliyor;

    /// <param name="parca">Kartın temsil ettiği kod bloğu.</param>
    /// <param name="sira">Yanıttaki kartlar arasında kaçıncı olduğu (0'dan başlar).</param>
    /// <param name="yaziliyor">Kod hâlâ akıyor mu? (canlı yanıtta kapanış çiti gelmemişse)</param>
    public KodKarti(KodParcasi parca, int sira, bool yaziliyor)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        // Tıklanınca odağı mesaj kutusundan çalmasın.
        SetStyle(ControlStyles.Selectable, false);
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;

        _uzerinde = new AnimasyonluDeger(this, AnimasyonluButon.UzerindeSuresiMs);
        _secim = new AnimasyonluDeger(this, 200);
        _parca = parca;
        Guncelle(parca, sira, yaziliyor);
    }

    /// <summary>Kartın gösterdiği kod bloğu.</summary>
    public KodParcasi Parca => _parca;

    /// <summary>Yanıttaki kartlar arasında kaçıncı olduğu (0'dan başlar).</summary>
    public int Sira { get; private set; }

    /// <summary>Kartta yazan başlık (testler ve ekran okuyucu için).</summary>
    public string Baslik => _baslik;

    /// <summary>Başlığın altındaki bilgi satırı: "C# · 18 satır".</summary>
    public string Bilgi => _bilgi;

    /// <summary>Kartın kodu şu an panelde açık mı? Açıksa kenarı vurgu rengine döner.</summary>
    public bool Secili
    {
        get => _secili;
        set
        {
            if (_secili == value) return;
            _secili = value;
            _secim.Hedefle(value ? 1 : 0);
        }
    }

    /// <summary>Kod hâlâ yazılıyor mu? Öyleyse bilgi satırında "yazılıyor…" ve atan bir nokta görünür.</summary>
    public bool Yaziliyor => _yaziliyor;

    /// <summary>Akış sırasında kod büyüdükçe çağrılır; yalnızca yazılar ve nabız güncellenir.</summary>
    public void Guncelle(KodParcasi parca, int sira, bool yaziliyor)
    {
        _parca = parca;
        Sira = sira;
        _baslik = KodBilgisi.Baslik(parca.Kod, sira + 1);
        var satir = KodBilgisi.SatirSayisi(parca.Kod);
        _bilgi = $"{KodBilgisi.DilEtiketi(parca.Dil)} · {satir} satır";
        AccessibleName = $"{_baslik}, {_bilgi}. Kod panelinde aç";
        if (_yaziliyor != yaziliyor)
        {
            _yaziliyor = yaziliyor;
            NabziGuncelle();
        }
        Invalidate();
    }

    private int Px(float deger) => Tema.Px(this, deger);
    private int IcBosluk => Px(Tema.Bosluk.M);
    private int SimgeBoyu => Px(36);

    /// <summary>Kartın tercih ettiği genişlik: başlık sığsın, ama balonu gereğinden fazla genişletmesin.</summary>
    public int DogalGenislik
    {
        get
        {
            var yazi = Math.Max(TextRenderer.MeasureText(_baslik, Tema.Kalin).Width,
                                TextRenderer.MeasureText("yazılıyor… · " + _bilgi, Tema.CokKucuk).Width);
            var toplam = IcBosluk + SimgeBoyu + IcBosluk + yazi + IcBosluk + AcGenisligi + IcBosluk;
            return Math.Clamp(toplam, Px(300), Px(440));
        }
    }

    /// <summary>Dar kartta (ör. çok dar pencere) "Aç" yazısı gösterilmez, yalnızca simgesi kalır; başlığa yer açılır.</summary>
    private bool AcYazisiGorunur => Width >= Px(260);

    private int AcGenisligi =>
        TextRenderer.MeasureText(Simgeler.PaneldeAc, Tema.SimgeFontu(9F), Size.Empty, TextFormatFlags.NoPadding).Width
        + (AcYazisiGorunur ? Px(Tema.Bosluk.XS) + TextRenderer.MeasureText(AcYazisi, Tema.Kalin, Size.Empty, TextFormatFlags.NoPadding).Width : 0);

    /// <summary>Kartı balonun içine yerleştirir: en fazla doğal genişliği kadar, sabit yükseklikte.</summary>
    public void Boyutla(int genislik) => Size = new Size(Math.Min(genislik, DogalGenislik), Px(60));

    public void TemaUygula() => Invalidate();

    // ---------------------------------------------------------------- Fare

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _uzerinde.Hedefle(1);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _uzerinde.Hedefle(0);
    }

    // ---------------------------------------------------------------- Nabız (yazılıyor)

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NabziGuncelle();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        NabziGuncelle();
    }

    /// <summary>Kod yazılırken ve kart ekrandayken nabız döngüsü çalışır; aksi hâlde durdurulur.</summary>
    private void NabziGuncelle()
    {
        var gerekli = _yaziliyor && IsHandleCreated && Visible;
        if (gerekli && _nabiz is not { Bitti: false })
        {
            _nabiz = Animator.DonguBaslat(this, NabizSuresiMs, evre =>
            {
                _nabizEvresi = evre;
                Invalidate();
            });
        }
        else if (!gerekli && _nabiz is not null)
        {
            _nabiz.Durdur();
            _nabiz = null;
            _nabizEvresi = 0;
        }
    }

    // ---------------------------------------------------------------- Çizim

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        // Köşelerin dışı asistan balonunun dolgu rengiyle doldurulur (kart hep asistan balonunun içindedir).
        g.Clear(Tema.AsistanBalon);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var u = _uzerinde.Deger;
        var s = _secim.Deger;
        var zemin = Yumusatma.RenkAra(Tema.KodZemin, Tema.KodBaslikZemin, u);
        var kenar = Yumusatma.RenkAra(Yumusatma.RenkAra(Tema.KodKenar, Tema.IkincilKenarUzerinde, u), Tema.Vurgu, s);
        var kalinlik = 1f + (float)s * 0.5f * Px(1);

        var alan = new RectangleF(kalinlik / 2 + 0.5f, kalinlik / 2 + 0.5f, Width - kalinlik - 1.5f, Height - kalinlik - 1.5f);
        using (var yol = Tema.Yuvarlak(alan, Px(Tema.Yaricap.Orta + 2)))
        {
            using (var firca = new SolidBrush(zemin)) g.FillPath(firca, yol);
            using var kalem = new Pen(kenar, kalinlik);
            g.DrawPath(kalem, yol);
        }

        // Solda yuvarlak köşeli kare içinde kod simgesi.
        var simge = new Rectangle(IcBosluk, (Height - SimgeBoyu) / 2, SimgeBoyu, SimgeBoyu);
        using (var yol = Tema.Yuvarlak(simge, Px(Tema.Yaricap.Kucuk)))
        using (var firca = new SolidBrush(Tema.SeciliOge))
        {
            g.FillPath(firca, yol);
        }
        TextRenderer.DrawText(g, Simgeler.Kod, Tema.SimgeFontu(13F), simge, Tema.Vurgu,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Sağda "Aç" (fare üzerindeyken veya kart seçiliyken vurgu renginde).
        var acRengi = Yumusatma.RenkAra(Tema.Soluk, Tema.Vurgu, Math.Max(u, s));
        var acX = Width - IcBosluk - AcGenisligi;
        const TextFormatFlags Dikey = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        var simgeGenisligi = TextRenderer.MeasureText(Simgeler.PaneldeAc, Tema.SimgeFontu(9F), Size.Empty, TextFormatFlags.NoPadding).Width;
        TextRenderer.DrawText(g, Simgeler.PaneldeAc, Tema.SimgeFontu(9F), new Rectangle(acX, Px(1), simgeGenisligi + 1, Height), acRengi, Dikey);
        if (AcYazisiGorunur)
            TextRenderer.DrawText(g, AcYazisi, Tema.Kalin, new Rectangle(acX + simgeGenisligi + Px(Tema.Bosluk.XS), 0, Width, Height), acRengi, Dikey);

        // Ortada başlık ve altında bilgi satırı.
        var yaziX = simge.Right + IcBosluk;
        var yaziGenisligi = Math.Max(0, acX - IcBosluk - yaziX);
        var baslikBoyu = TextRenderer.MeasureText(g, "Ağ", Tema.Kalin, Size.Empty, TextFormatFlags.NoPadding).Height;
        var bilgiBoyu = TextRenderer.MeasureText(g, "Ağ", Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Height;
        var aralik = Px(3);
        var y = (Height - baslikBoyu - aralik - bilgiBoyu) / 2;
        const TextFormatFlags Tek = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, _baslik, Tema.Kalin, new Rectangle(yaziX, y, yaziGenisligi, baslikBoyu + 2), Tema.Yazi, Tek);

        var bilgiY = y + baslikBoyu + aralik;
        var x = yaziX;
        if (_yaziliyor)
        {
            // Nabız gibi atan nokta: opaklığı yumuşak bir dalgayla artıp azalır.
            var nokta = Px(6);
            var opaklik = 0.35 + 0.65 * (0.5 + 0.5 * Math.Cos(_nabizEvresi * 2 * Math.PI));
            using (var firca = new SolidBrush(Yumusatma.Saydamlastir(Tema.Vurgu, opaklik)))
                g.FillEllipse(firca, x, bilgiY + (bilgiBoyu - nokta) / 2f, nokta, nokta);
            x += nokta + Px(Tema.Bosluk.XS);
            const string Yaziliyor = "yazılıyor… · ";
            TextRenderer.DrawText(g, Yaziliyor, Tema.CokKucuk, new Point(x, bilgiY), Tema.Vurgu, TextFormatFlags.NoPadding);
            x += TextRenderer.MeasureText(g, Yaziliyor, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Width;
        }
        TextRenderer.DrawText(g, _bilgi, Tema.CokKucuk, new Rectangle(x, bilgiY, Math.Max(0, yaziX + yaziGenisligi - x), bilgiBoyu + 2), Tema.Soluk, Tek);
    }
}

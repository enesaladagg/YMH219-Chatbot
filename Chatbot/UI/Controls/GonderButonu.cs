using System.ComponentModel;
using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Mesaj kutusunun yanındaki Gönder/Durdur butonu. <see cref="DurdurModu"/> açılınca buton ~220 ms içinde
/// "Gönder"den (vurgu rengi, ok simgesi) "Durdur"a (kırmızı, kare simgesi) dönüşür: renk yumuşakça karışır,
/// eski içerik yukarı kayarak söner, yeni içerik aşağıdan gelerek belirir. Yanıt beklendiği sürece kare
/// simgesinin çevresinde dönen ince bir halka "çalışıyor" bilgisini verir.
/// </summary>
[DesignerCategory("Code")]
internal sealed class GonderButonu : AnimasyonluButon
{
    public const string GonderYazisi = "Gönder";
    public const string DurdurYazisi = "Durdur";
    private const int DonusumSuresiMs = 220;
    private const int HalkaTurSuresiMs = 1000;

    private readonly AnimasyonluDeger _donusum;
    private Animasyon? _halka;
    private double _halkaEvresi;
    private bool _durdurModu;

    public GonderButonu() : base(ButonTuru.Birincil, GonderYazisi)
    {
        _donusum = new AnimasyonluDeger(this, DonusumSuresiMs, YumusatmaTuru.GirisCikisKare);
    }

    /// <summary>true: yanıt bekleniyor, buton "Durdur" olur ve dönen halka gösterilir.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DurdurModu
    {
        get => _durdurModu;
        set
        {
            if (_durdurModu == value) return;
            _durdurModu = value;
            // Text erişilebilirlik (ekran okuyucu) için de güncel tutulur; çizimi IcerikCiz yapar.
            Text = value ? DurdurYazisi : GonderYazisi;
            _donusum.Hedefle(value ? 1 : 0);

            _halka?.Durdur();
            _halka = value ? Animator.DonguBaslat(this, HalkaTurSuresiMs, evre =>
            {
                _halkaEvresi = evre;
                Invalidate();
            }) : null;
        }
    }

    /// <summary>Gönder → Durdur dönüşümünün ilerlemesi (0..1); testler için.</summary>
    internal double DonusumDegeri => _donusum.Deger;

    /// <summary>Dönen halka animasyonu çalışıyor mu? (Yanıt bitince durmalı.)</summary>
    internal bool HalkaDonuyor => _halka is { Bitti: false };

    protected override Color ZeminRengi()
    {
        var gonder = base.ZeminRengi();
        if (_donusum.Deger <= 0) return gonder;
        // Durdur modunda buton hep etkindir; üzerine gelince biraz koyulaşır.
        var durdur = Yumusatma.RenkAra(Tema.Durdur, Color.Black, 0.12 * UzerindeDegeri + 0.1 * BasiliDegeri);
        return Yumusatma.RenkAra(gonder, durdur, _donusum.Deger);
    }

    protected override Color YaziRengi() => _donusum.Deger > 0 ? Tema.VurguYazi : base.YaziRengi();

    protected override void IcerikCiz(Graphics g, Rectangle alan, Color renk)
    {
        // İlk yarıda eski içerik solup yukarı kayar, ikinci yarıda yeni içerik aşağıdan gelir;
        // ikisi aynı anda çizilmez, böylece yazılar üst üste binmez.
        var d = _donusum.Deger;
        var kayma = Tema.Px(this, 6);
        var zemin = ZeminRengi();
        if (d < 0.5)
        {
            var gorunurluk = 1 - d * 2;
            var y = (int)Math.Round(-kayma * (1 - gorunurluk));
            Ciz(g, alan with { Y = alan.Y + y }, Yumusatma.RenkAra(zemin, renk, gorunurluk), durdur: false);
        }
        else
        {
            var gorunurluk = (d - 0.5) * 2;
            var y = (int)Math.Round(kayma * (1 - gorunurluk));
            Ciz(g, alan with { Y = alan.Y + y }, Yumusatma.RenkAra(zemin, renk, gorunurluk), durdur: true);
        }
    }

    /// <summary>Simge + yazı grubunu ortalayarak çizer.</summary>
    private void Ciz(Graphics g, Rectangle alan, Color renk, bool durdur)
    {
        var yazi = durdur ? DurdurYazisi : GonderYazisi;
        var yaziGenisligi = TextRenderer.MeasureText(g, yazi, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
        var simge = Tema.Px(this, 18);
        var aralik = Tema.Px(this, Tema.Bosluk.S);
        var x = alan.X + (alan.Width - simge - aralik - yaziGenisligi) / 2;
        var simgeAlani = new Rectangle(x, alan.Y + (alan.Height - simge) / 2, simge, simge);

        if (durdur) DurdurSimgesiCiz(g, simgeAlani, renk);
        else
            TextRenderer.DrawText(g, Simgeler.Gonder, Tema.SimgeFontu(11F), simgeAlani with { Y = simgeAlani.Y + Tema.Px(this, 1) }, renk,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(g, yazi, Font, new Rectangle(x + simge + aralik, alan.Y, yaziGenisligi + 2, alan.Height), renk,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    /// <summary>Ortada küçük yuvarlak köşeli kare; çevresinde soluk bir halka ve onun üzerinde dönen bir yay.</summary>
    private void DurdurSimgesiCiz(Graphics g, Rectangle alan, Color renk)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var kalinlik = Math.Max(1.5f, Tema.Px(this, 2));
        var halka = RectangleF.Inflate(alan, -kalinlik / 2, -kalinlik / 2);
        using (var soluk = new Pen(Yumusatma.Saydamlastir(renk, 0.3), kalinlik))
            g.DrawEllipse(soluk, halka);
        using (var yay = new Pen(renk, kalinlik) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(yay, halka, (float)(_halkaEvresi * 360) - 90, 100);

        var kare = Tema.Px(this, 7);
        var kareAlani = new RectangleF(alan.X + (alan.Width - kare) / 2f, alan.Y + (alan.Height - kare) / 2f, kare, kare);
        using var yol = Tema.Yuvarlak(kareAlani, Tema.Px(this, 1.5f));
        using var firca = new SolidBrush(renk);
        g.FillPath(firca, yol);
    }
}

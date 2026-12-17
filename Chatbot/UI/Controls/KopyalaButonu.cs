using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Küçük kare "Kopyala" butonu. Tıklanınca metni panoya yazar ve simgesi ~1,5 saniyeliğine yeşil bir onay işaretine
/// dönüşür (iki simge yumuşakça birbirine geçer); ipucu da "Kopyalandı" olur. Böylece ayrı bir bildirim penceresine
/// gerek kalmadan kopyalamanın olduğu, tıklanan yerde görülür. Pano kilitliyse hata bildirimi gösterilir.
/// </summary>
internal sealed class KopyalaButonu : AnimasyonluButon
{
    private const int GecisSuresiMs = 160;
    private const int OnayGosterimMs = 1500;

    private readonly Func<string> _metin;
    private readonly AnimasyonluDeger _onay;
    private readonly System.Windows.Forms.Timer _geriDon = new() { Interval = OnayGosterimMs };
    private readonly string _ipucu;

    /// <param name="metin">Tıklandığı andaki kopyalanacak metni verir (akan yanıtta metin değişebilir).</param>
    /// <param name="ipucu">Fare üzerine gelince görünen açıklama ("Yanıtı kopyala").</param>
    public KopyalaButonu(Func<string> metin, string ipucu) : base(ButonTuru.KucukSimge, simge: Simgeler.Kopyala)
    {
        _metin = metin;
        _ipucu = ipucu;
        AccessibleName = ipucu;
        _onay = new AnimasyonluDeger(this, GecisSuresiMs);
        _geriDon.Tick += (_, _) =>
        {
            _geriDon.Stop();
            _onay.Hedefle(0);
            Ipucu.Ayarla(this, _ipucu);
        };
        Ipucu.Ayarla(this, ipucu);
    }

    /// <summary>Onay işareti şu an görünüyor mu? (testler için)</summary>
    internal bool OnayGorunuyor => _onay.Hedef > 0;

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!PanoYardimcisi.Kopyala(this, _metin(), basariBildirimi: false)) return;
        _onay.Hedefle(1);
        Ipucu.Ayarla(this, "Kopyalandı");
        AccessibilityNotifyClients(System.Windows.Forms.AccessibleEvents.NameChange, -1);
        _geriDon.Stop();
        _geriDon.Start();
    }

    protected override void IcerikCiz(Graphics g, Rectangle alan, Color renk)
    {
        var t = _onay.Deger;
        // Kopyala simgesi söner ve hafifçe küçülür, onay işareti yeşil olarak belirir.
        if (t < 1) SimgeCiz(g, alan, Simgeler.Kopyala, Yumusatma.Saydamlastir(renk, 1 - t));
        if (t > 0) SimgeCiz(g, alan, Simgeler.Onay, Yumusatma.Saydamlastir(Enabled ? Tema.Basari : renk, t));
    }

    private void SimgeCiz(Graphics g, Rectangle alan, string simge, Color renk)
    {
        // TextRenderer saydamlığı desteklemez; yarı saydam renk için zemine karıştırılmış opak renk kullanılır.
        var opak = Yumusatma.RenkAra(ZeminRengi(), Color.FromArgb(255, renk), renk.A / 255.0);
        var kutu = alan with { Y = alan.Y + Tema.Px(this, 1) };
        TextRenderer.DrawText(g, simge, Tema.SimgeFontu(Tema.KucukSimgeBoyutu), kutu, opak,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _geriDon.Dispose();
        base.Dispose(disposing);
    }
}

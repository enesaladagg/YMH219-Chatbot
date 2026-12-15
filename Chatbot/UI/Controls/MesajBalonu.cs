using System.Drawing.Drawing2D;
using Chatbot.Models;

namespace Chatbot.UI.Controls;

/// <summary>Balonun görünümünü ve hizasını belirleyen tür.</summary>
internal enum BalonTuru
{
    Kullanici,
    Asistan,
    Hata
}

/// <summary>
/// Tek bir mesajı yuvarlak köşeli bir balon içinde gösterir. Arka plan elle çizilir,
/// metin ise seçilebilir olsun diye içteki <see cref="SecilebilirMetin"/> kutusunda durur.
/// Balon genişliği metne göre küçülür, uzun metinlerde en büyük genişlikte alt satıra sarılır.
/// </summary>
internal sealed class MesajBalonu : Control, ISohbetOgesi
{
    private const TextFormatFlags OlcumBicimi =
        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding;

    private readonly SecilebilirMetin _metin;
    private readonly string? _baslik;
    private int _sonEnFazlaGenislik = -1;

    /// <summary>Balonun gösterdiği geçmiş mesajı; hata balonlarında null'dır.</summary>
    public Mesaj? Mesaj { get; }

    public BalonTuru Tur { get; }

    public bool SagaYasli => Tur == BalonTuru.Kullanici;

    public MesajBalonu(BalonTuru tur, string metin, Mesaj? mesaj = null, string? baslik = null)
    {
        Tur = tur;
        Mesaj = mesaj;
        _baslik = baslik;

        // Kendi çizimimizi çift tamponla yapıyoruz ki yeniden boyutlandırmada titreme olmasın.
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.SohbetZemin;

        _metin = new SecilebilirMetin
        {
            // TextBox satır sonu olarak \r\n bekler; modelden gelen \n'ler dönüştürülür.
            Text = metin.ReplaceLineEndings("\r\n"),
            Font = Tema.Govde,
            BackColor = DolguRengi,
            ForeColor = YaziRengi
        };
        Controls.Add(_metin);
    }

    private Color DolguRengi => Tur switch
    {
        BalonTuru.Kullanici => Tema.Vurgu,
        BalonTuru.Hata => Tema.HataBalon,
        _ => Tema.AsistanBalon
    };

    private Color? KenarRengi => Tur switch
    {
        BalonTuru.Hata => Tema.HataKenar,
        BalonTuru.Asistan => Tema.AsistanKenar,
        _ => null
    };

    private Color YaziRengi => Tur switch
    {
        BalonTuru.Kullanici => Tema.VurguYazi,
        BalonTuru.Hata => Tema.HataYazi,
        _ => Tema.Yazi
    };

    private int YatayBosluk => Tema.Px(this, 14);
    private int DikeyBosluk => Tema.Px(this, 10);
    private int BaslikYuksekligi => _baslik is null ? 0 : TextRenderer.MeasureText(_baslik, Tema.Kalin).Height + Tema.Px(this, 4);

    public void Boyutla(int enFazlaGenislik)
    {
        // Ölçüm pahalı olduğu için aynı genişlikle tekrar çağrılırsa atlanır.
        if (enFazlaGenislik == _sonEnFazlaGenislik) return;
        _sonEnFazlaGenislik = enFazlaGenislik;

        var icEnFazla = Math.Max(Tema.Px(this, 40), enFazlaGenislik - 2 * YatayBosluk);

        // 1) Metnin doğal genişliğini ölç: kısa mesajlarda balon dar kalsın.
        var dogal = TextRenderer.MeasureText(_metin.Text, _metin.Font, new Size(icEnFazla, int.MaxValue), OlcumBicimi).Width;
        if (_baslik is not null)
            dogal = Math.Max(dogal, TextRenderer.MeasureText(_baslik, Tema.Kalin).Width);

        // Ölçüm farklarına karşı küçük bir güvenlik payı eklenir.
        var genislik = Math.Min(icEnFazla, dogal + Tema.Px(this, 4));
        _metin.Width = genislik;

        // 2) Yüksekliği tahmin etmek yerine TextBox'a o genişlikte kaç satıra sardığını soruyoruz.
        var satirYuksekligi = TextRenderer.MeasureText("Ağ", _metin.Font, Size.Empty, TextFormatFlags.NoPadding).Height;
        var metinYuksekligi = _metin.SatirSayisi * satirYuksekligi + Tema.Px(this, 2);

        _metin.Height = metinYuksekligi;
        _metin.Location = new Point(YatayBosluk, DikeyBosluk + BaslikYuksekligi);
        Size = new Size(genislik + 2 * YatayBosluk, metinYuksekligi + BaslikYuksekligi + 2 * DikeyBosluk);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var alan = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var yol = Tema.Yuvarlak(alan, Tema.Px(this, 14)))
        {
            using var firca = new SolidBrush(DolguRengi);
            g.FillPath(firca, yol);
            if (KenarRengi is { } kenar)
            {
                using var kalem = new Pen(kenar);
                g.DrawPath(kalem, yol);
            }
        }

        if (_baslik is not null)
        {
            TextRenderer.DrawText(g, _baslik, Tema.Kalin, new Point(YatayBosluk, DikeyBosluk),
                Tur == BalonTuru.Hata ? Tema.Tehlike : Tema.Soluk, TextFormatFlags.NoPadding);
        }
    }
}

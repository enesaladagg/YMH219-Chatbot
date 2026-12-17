using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Ayarlar penceresinin solundaki bölüm listesi (Bağlantı, Model ve yanıtlar, Görünüm...). Her satırda simge ve ad
/// vardır. Seçili satırın vurgulu zemini, yeni seçilen satıra kayarak geçer (~220 ms); solunda ince bir vurgu çubuğu
/// durur. Fareyle tıklanır veya klavyeyle ↑/↓ (Home/End) ile gezilir. Öğeleri elle çizdiği için tema değişince
/// yalnızca yeniden çizilmesi yeterlidir.
/// </summary>
internal sealed class GezintiMenusu : Control, ITemaUyumlu
{
    private const int KaymaSuresiMs = 220;

    private readonly List<(string Simge, string Baslik)> _ogeler = new();
    private readonly AnimasyonluDeger _kayma;
    private int _secili = -1;
    private int _onceki = -1;
    private int _uzerinde = -1;

    public GezintiMenusu()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.PageTabList;
        _kayma = new AnimasyonluDeger(this, KaymaSuresiMs, YumusatmaTuru.GirisCikisKare);
    }

    /// <summary>Seçili bölüm değişti (fare, klavye veya kod ile).</summary>
    public event EventHandler? SeciliDegisti;

    public int OgeYuksekligi => Tema.Px(this, 40);

    public int OgeSayisi => _ogeler.Count;

    public void Ekle(string simge, string baslik)
    {
        _ogeler.Add((simge, baslik));
        Height = Padding.Vertical + _ogeler.Count * OgeYuksekligi;
        Invalidate();
    }

    public string Baslik(int sira) => _ogeler[sira].Baslik;

    /// <summary>Seçili öğenin sırası; değişince vurgu yeni satıra kayar.</summary>
    public int Secili
    {
        get => _secili;
        set
        {
            value = Math.Clamp(value, 0, _ogeler.Count - 1);
            if (value == _secili) return;
            // Vurgu kutusu önceki seçili satırdan yeni satıra kayar.
            _onceki = _secili < 0 ? value : _secili;
            _secili = value;
            AccessibleName = _ogeler[value].Baslik;
            _kayma.Ayarla(0);
            _kayma.Hedefle(1);
            SeciliDegisti?.Invoke(this, EventArgs.Empty);
        }
    }

    public void TemaUygula() => Invalidate();

    private Rectangle OgeAlani(int sira) =>
        new(Padding.Left, Padding.Top + sira * OgeYuksekligi, Width - Padding.Horizontal, OgeYuksekligi);

    private int KonumdakiOge(Point nokta)
    {
        for (var i = 0; i < _ogeler.Count; i++)
            if (OgeAlani(i).Contains(nokta)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var oge = KonumdakiOge(e.Location);
        if (oge == _uzerinde) return;
        _uzerinde = oge;
        Cursor = oge >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _uzerinde = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var oge = KonumdakiOge(e.Location);
        if (oge >= 0) Secili = oge;
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_ogeler.Count == 0) return;
        Secili = e.KeyCode switch
        {
            Keys.Up => (_secili - 1 + _ogeler.Count) % _ogeler.Count,
            Keys.Down => (_secili + 1) % _ogeler.Count,
            Keys.Home => 0,
            Keys.End => _ogeler.Count - 1,
            _ => _secili
        };
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var yaricap = Tema.Px(this, Tema.Yaricap.Orta);

        if (_uzerinde >= 0 && _uzerinde != _secili)
        {
            using var yol = Tema.Yuvarlak(RectangleF.Inflate(OgeAlani(_uzerinde), 0, -2), yaricap);
            using var firca = new SolidBrush(Tema.UzerindeOge);
            g.FillPath(firca, yol);
        }

        if (_secili >= 0)
        {
            // Vurgu kutusu önceki satırdan seçili satıra doğru kayar.
            var y = (float)Yumusatma.Ara(OgeAlani(_onceki).Y, OgeAlani(_secili).Y, _kayma.Deger);
            var vurgu = new RectangleF(Padding.Left, y + 2, Width - Padding.Horizontal, OgeYuksekligi - 4);
            using (var yol = Tema.Yuvarlak(vurgu, yaricap))
            using (var firca = new SolidBrush(Tema.VurguZemin))
                g.FillPath(firca, yol);
            var cubuk = new RectangleF(vurgu.X + Tema.Px(this, 2), vurgu.Y + vurgu.Height * 0.25f, Tema.Px(this, 3), vurgu.Height * 0.5f);
            using (var yol = Tema.Yuvarlak(cubuk, cubuk.Width / 2))
            using (var firca = new SolidBrush(Tema.Vurgu))
                g.FillPath(firca, yol);
        }

        for (var i = 0; i < _ogeler.Count; i++)
        {
            var alan = OgeAlani(i);
            var secili = i == _secili;
            var renk = secili ? Tema.Yazi : Tema.Soluk;
            var simgeAlani = new Rectangle(alan.X + Tema.Px(this, 14), alan.Y, Tema.Px(this, 20), alan.Height);
            TextRenderer.DrawText(g, _ogeler[i].Simge, Tema.SimgeFontu(11F), simgeAlani with { Y = simgeAlani.Y + 1 },
                secili ? Tema.Vurgu : Tema.Soluk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var yaziX = simgeAlani.Right + Tema.Px(this, 10);
            TextRenderer.DrawText(g, _ogeler[i].Baslik, secili ? Tema.Kalin : Tema.Govde,
                new Rectangle(yaziX, alan.Y, alan.Right - yaziX - Tema.Px(this, 4), alan.Height), renk,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }

        if (Focused && ShowFocusCues && _secili >= 0)
        {
            using var kalem = new Pen(Tema.Vurgu, Tema.Px(this, 1.5f));
            using var yol = Tema.Yuvarlak(RectangleF.Inflate(OgeAlani(_secili), -1, -2), yaricap);
            g.DrawPath(kalem, yol);
        }
    }
}

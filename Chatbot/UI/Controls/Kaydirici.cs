using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Temaya uyan kaydırıcı (slider). Standart TrackBar koyu temada açık renkli kaldığı için elle çizilir:
/// ince bir iz, değere kadar vurgu renginde dolu kısım ve sürüklenebilen yuvarlak topuz.
/// Fareyle tıklanan noktaya atlar ve sürüklenir; klavyede ←/→ (bir adım), PageUp/PageDown (beş adım),
/// Home/End (uçlar) çalışır. Fare üzerindeyken veya sürüklenirken topuz hafifçe büyür.
/// </summary>
internal sealed class Kaydirici : Control, ITemaUyumlu
{
    private readonly AnimasyonluDeger _vurgu;
    private int _deger;
    private int _enAz;
    private int _enFazla = 10;
    private bool _surukleniyor;

    public Kaydirici()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Height = Tema.Px(this, 28);
        AccessibleRole = AccessibleRole.Slider;
        _vurgu = new AnimasyonluDeger(this, AnimasyonluButon.UzerindeSuresiMs);
    }

    public event EventHandler? DegerDegisti;

    public int EnAz
    {
        get => _enAz;
        set { _enAz = value; Deger = _deger; Invalidate(); }
    }

    public int EnFazla
    {
        get => _enFazla;
        set { _enFazla = Math.Max(value, _enAz + 1); Deger = _deger; Invalidate(); }
    }

    /// <summary>Seçili değer; aralık dışına çıkarsa sıkıştırılır.</summary>
    public int Deger
    {
        get => _deger;
        set
        {
            value = Math.Clamp(value, _enAz, _enFazla);
            if (value == _deger) return;
            _deger = value;
            AccessibleDescription = value.ToString();
            Invalidate();
            DegerDegisti?.Invoke(this, EventArgs.Empty);
        }
    }

    public void TemaUygula() => Invalidate();

    private float KenarPayi => Tema.Px(this, 14);
    private float IzGenisligi => Math.Max(1, Width - 2 * KenarPayi);
    private float TopuzX => KenarPayi + IzGenisligi * (_deger - _enAz) / (_enFazla - _enAz);

    /// <summary>Ekrandaki x konumuna karşılık gelen değer (en yakın adıma yuvarlanır).</summary>
    private int KonumdanDeger(int x) =>
        _enAz + (int)Math.Round(Math.Clamp((x - KenarPayi) / IzGenisligi, 0, 1) * (_enFazla - _enAz));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        _surukleniyor = true;
        Capture = true;
        Deger = KonumdanDeger(e.X);
        _vurgu.Hedefle(1);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_surukleniyor) Deger = KonumdanDeger(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _surukleniyor = false;
        Capture = false;
        if (!ClientRectangle.Contains(e.Location)) _vurgu.Hedefle(0);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _vurgu.Hedefle(1);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_surukleniyor) _vurgu.Hedefle(0);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        Deger = e.KeyCode switch
        {
            Keys.Left or Keys.Down => _deger - 1,
            Keys.Right or Keys.Up => _deger + 1,
            Keys.PageDown => _deger - 5,
            Keys.PageUp => _deger + 5,
            Keys.Home => _enAz,
            Keys.End => _enFazla,
            _ => _deger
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
        g.Clear(Parent?.BackColor ?? Tema.Yuzey);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var orta = Height / 2f;
        var kalinlik = Tema.Px(this, 4);
        var iz = new RectangleF(KenarPayi, orta - kalinlik / 2f, IzGenisligi, kalinlik);
        using (var yol = Tema.Yuvarlak(iz, kalinlik / 2f))
        using (var firca = new SolidBrush(Tema.AnahtarKapali))
            g.FillPath(firca, yol);

        var dolu = iz with { Width = Math.Max(kalinlik, TopuzX - KenarPayi) };
        using (var yol = Tema.Yuvarlak(dolu, kalinlik / 2f))
        using (var firca = new SolidBrush(Enabled ? Tema.Vurgu : Tema.PasifYazi))
            g.FillPath(firca, yol);

        // Topuz: vurgu renkli kenarlı beyaz daire; üzerindeyken biraz büyür.
        var r = Tema.Px(this, 7) + Tema.Px(this, 2) * (float)_vurgu.Deger;
        var topuz = new RectangleF(TopuzX - r, orta - r, 2 * r, 2 * r);
        if (Focused && ShowFocusCues)
        {
            using var hale = new SolidBrush(Yumusatma.Saydamlastir(Tema.Vurgu, 0.3));
            g.FillEllipse(hale, RectangleF.Inflate(topuz, Tema.Px(this, 4), Tema.Px(this, 4)));
        }
        using (var firca = new SolidBrush(Color.White))
            g.FillEllipse(firca, topuz);
        using (var kalem = new Pen(Enabled ? Tema.Vurgu : Tema.PasifYazi, Tema.Px(this, 2)))
            g.DrawEllipse(kalem, RectangleF.Inflate(topuz, -1, -1));
    }
}

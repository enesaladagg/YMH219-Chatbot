using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Temaya uyan sayı seçici: köşeleri yuvarlak bir kutuda ortada değer, iki yanda "−" ve "+" butonları.
/// Standart NumericUpDown'ın koyu temada beyaz kalan ok butonlarının yerini alır.
/// <list type="bullet">
/// <item>Fareyle: − / + tıklanır (basılı tutmak gerekmez; aralık küçüktür).</item>
/// <item>Klavyeyle: Tab ile odaklanır; ↑/↓ veya +/− birer, PageUp/PageDown beşer, Home/End uçlara gider.</item>
/// <item>Fare tekerleği değeri değiştirmez, sayfayı kaydırır (kaydırırken değer kazara değişmesin).</item>
/// </list>
/// </summary>
internal sealed class SayiKutusu : Control, ITemaUyumlu
{
    private int _deger;
    private int _enAz;
    private int _enFazla = 100;
    private readonly AnimasyonluDeger _azaltUzerinde;
    private readonly AnimasyonluDeger _artirUzerinde;

    public SayiKutusu()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.SpinButton;
        Font = Tema.Govde;
        _azaltUzerinde = new AnimasyonluDeger(this, AnimasyonluButon.UzerindeSuresiMs);
        _artirUzerinde = new AnimasyonluDeger(this, AnimasyonluButon.UzerindeSuresiMs);
        Size = new Size(Tema.Px(this, 112), Tema.Px(this, 32));
    }

    /// <summary>Değer değişti (kullanıcı veya kod).</summary>
    public event EventHandler? DegerDegisti;

    public int Minimum
    {
        get => _enAz;
        set { _enAz = value; Value = _deger; }
    }

    public int Maximum
    {
        get => _enFazla;
        set { _enFazla = value; Value = _deger; }
    }

    /// <summary>Seçili değer; [Minimum, Maximum] aralığına sıkıştırılır.</summary>
    public int Value
    {
        get => _deger;
        set
        {
            var yeni = Math.Clamp(value, _enAz, Math.Max(_enAz, _enFazla));
            if (yeni == _deger) return;
            _deger = yeni;
            AccessibleDescription = yeni.ToString();
            Invalidate();
            DegerDegisti?.Invoke(this, EventArgs.Empty);
        }
    }

    public void TemaUygula() => Invalidate();

    private int ButonGenisligi => Height;
    private Rectangle AzaltAlani => new(0, 0, ButonGenisligi, Height);
    private Rectangle ArtirAlani => new(Width - ButonGenisligi, 0, ButonGenisligi, Height);

    // ---------------------------------------------------------------- Fare ve klavye

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _azaltUzerinde.Hedefle(AzaltAlani.Contains(e.Location) && _deger > _enAz ? 1 : 0);
        _artirUzerinde.Hedefle(ArtirAlani.Contains(e.Location) && _deger < _enFazla ? 1 : 0);
        Cursor = (AzaltAlani.Contains(e.Location) || ArtirAlani.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _azaltUzerinde.Hedefle(0);
        _artirUzerinde.Hedefle(0);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        if (AzaltAlani.Contains(e.Location)) Value--;
        else if (ArtirAlani.Contains(e.Location)) Value++;
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled = TusIsle(e.KeyCode);
    }

    /// <summary>Tuşu işler; işlendiyse true (testler doğrudan çağırır).</summary>
    internal bool TusIsle(Keys tus)
    {
        switch (tus)
        {
            case Keys.Up or Keys.Add or Keys.Oemplus: Value++; return true;
            case Keys.Down or Keys.Subtract or Keys.OemMinus: Value--; return true;
            case Keys.PageUp: Value += 5; return true;
            case Keys.PageDown: Value -= 5; return true;
            case Keys.Home: Value = _enAz; return true;
            case Keys.End: Value = _enFazla; return true;
        }
        return false;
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

    // ---------------------------------------------------------------- Çizim

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Tema.Yuzey);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var alan = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var yol = Tema.Yuvarlak(alan, Tema.Px(this, Tema.Yaricap.Orta)))
        {
            using var zemin = new SolidBrush(Tema.GirdiZemin);
            g.FillPath(zemin, yol);
            var odak = Focused && ShowFocusCues;
            using var kenar = new Pen(Focused ? Tema.Vurgu : Tema.Cizgi, odak ? Tema.Px(this, 2) : 1);
            g.DrawPath(kenar, yol);
        }

        ButonCiz(g, AzaltAlani, Simgeler.Eksi, _azaltUzerinde.Deger, Enabled && _deger > _enAz);
        ButonCiz(g, ArtirAlani, Simgeler.Ekle, _artirUzerinde.Deger, Enabled && _deger < _enFazla);

        var degerAlani = Rectangle.FromLTRB(AzaltAlani.Right, 0, ArtirAlani.Left, Height);
        TextRenderer.DrawText(g, _deger.ToString(), Font, degerAlani, Enabled ? Tema.Yazi : Tema.PasifYazi,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    private void ButonCiz(Graphics g, Rectangle alan, string simge, double uzerinde, bool etkin)
    {
        if (uzerinde > 0 && etkin)
        {
            var ic = RectangleF.Inflate(alan, -Tema.Px(this, 4), -Tema.Px(this, 4));
            using var yol = Tema.Yuvarlak(ic, Tema.Px(this, Tema.Yaricap.Kucuk));
            using var firca = new SolidBrush(Yumusatma.Saydamlastir(Tema.SimgeUzerinde, uzerinde));
            g.FillPath(firca, yol);
        }
        var renk = etkin ? Yumusatma.RenkAra(Tema.Soluk, Tema.Yazi, uzerinde) : Tema.PasifYazi;
        TextRenderer.DrawText(g, simge, Tema.SimgeFontu(8F), alan with { Y = alan.Y + 1 }, renk,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

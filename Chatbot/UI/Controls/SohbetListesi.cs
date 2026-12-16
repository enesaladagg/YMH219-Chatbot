using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.UI.Controls;

/// <summary>
/// Soldaki "Sohbetler" paneli: yeni sohbet butonu, kayıtlı sohbetlerin listesi (başlık + göreli tarih)
/// ve içe aktarma butonu. Sağ tık menüsünden yeniden adlandırma, dışa aktarma ve silme istenir.
/// Panel hiçbir işi kendisi yapmaz; yalnızca olay (event) yayınlar, işi ana pencere yapar.
/// </summary>
internal sealed class SohbetListesi : Panel, ITemaUyumlu
{
    private readonly Button _yeni = new() { Text = "+  Yeni sohbet" };
    private readonly Button _iceAktar = new() { Text = "İçe aktar…" };
    private readonly ListBox _liste = new();
    private readonly Label _bos = new() { Text = "Henüz kayıtlı sohbet yok.", AutoSize = false, TextAlign = ContentAlignment.TopCenter };
    private readonly ContextMenuStrip _menu = new();
    private readonly Panel _cizgi = new() { Dock = DockStyle.Right, Width = 1 };
    private int _uzerindeIndeks = -1;
    private Guid? _menuHedefi;
    private Guid? _seciliId;

    public SohbetListesi()
    {
        Dock = DockStyle.Left;
        Width = Tema.Px(this, 250);
        Padding = new Padding(Tema.Px(this, 10), Tema.Px(this, 12), Tema.Px(this, 10), Tema.Px(this, 10));
        Tema.Rol(this, TemaRolu.YanPanel);

        Tema.ButonBicimle(_yeni, birincil: false);
        _yeni.Dock = DockStyle.Top;
        _yeni.Height = Tema.Px(this, 36);
        _yeni.TextAlign = ContentAlignment.MiddleLeft;
        _yeni.Padding = new Padding(Tema.Px(this, 8), 0, 0, 0);
        _yeni.Click += (_, _) => YeniIstendi?.Invoke(this, EventArgs.Empty);

        Tema.ButonBicimle(_iceAktar, birincil: false);
        _iceAktar.Dock = DockStyle.Bottom;
        _iceAktar.Height = Tema.Px(this, 32);
        _iceAktar.Font = Tema.Kucuk;
        _iceAktar.Click += (_, _) => IceAktarIstendi?.Invoke(this, EventArgs.Empty);

        var baslik = new Label
        {
            Text = "SOHBETLER",
            Font = Tema.CokKucuk,
            Dock = DockStyle.Top,
            Height = Tema.Px(this, 30),
            TextAlign = ContentAlignment.BottomLeft,
            Padding = new Padding(Tema.Px(this, 4), 0, 0, Tema.Px(this, 4))
        };
        Tema.Rol(baslik, TemaRolu.SolukYazi);

        _liste.Dock = DockStyle.Fill;
        _liste.BorderStyle = BorderStyle.None;
        _liste.DrawMode = DrawMode.OwnerDrawFixed;
        _liste.ItemHeight = Tema.Px(this, 46);
        _liste.IntegralHeight = false;
        _liste.Font = Tema.Govde;
        _liste.DrawItem += OgeCiz;
        _liste.MouseMove += (_, e) => UzerindeAyarla(_liste.IndexFromPoint(e.Location));
        _liste.MouseLeave += (_, _) => UzerindeAyarla(-1);
        _liste.MouseUp += Liste_MouseUp;
        _liste.KeyDown += Liste_KeyDown;

        _bos.Dock = DockStyle.Fill;
        _bos.Font = Tema.Kucuk;
        _bos.Padding = new Padding(0, Tema.Px(this, 16), 0, 0);
        Tema.Rol(_bos, TemaRolu.SolukYazi);

        MenuKur();

        // Dock sırası: Fill olanlar önce eklenir, kenardakiler sonra.
        var listeAlani = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, Tema.Px(this, 2), 0, Tema.Px(this, 8)) };
        listeAlani.Controls.Add(_liste);
        listeAlani.Controls.Add(_bos);
        Controls.Add(listeAlani);
        Controls.Add(baslik);
        Controls.Add(_yeni);
        Controls.Add(_iceAktar);
        Controls.Add(Tema.Rol(_cizgi, TemaRolu.Cizgi));

        TemaUygula();
        BosDurumuGuncelle();
    }

    public event EventHandler? YeniIstendi;
    public event EventHandler? IceAktarIstendi;
    public event EventHandler<Guid>? AcIstendi;
    public event EventHandler<Guid>? YenidenAdlandirIstendi;
    public event EventHandler<Guid>? MarkdownIstendi;
    public event EventHandler<Guid>? JsonIstendi;
    public event EventHandler<Guid>? SilIstendi;

    /// <summary>Listede vurgulanan (ekranda açık olan) sohbet.</summary>
    public Guid? SeciliId
    {
        get => _seciliId;
        set
        {
            _seciliId = value;
            _liste.Invalidate();
        }
    }

    /// <summary>Listedeki sohbet özetleri (testler için).</summary>
    public IReadOnlyList<SohbetOzeti> Sohbetler => _liste.Items.Cast<SohbetOzeti>().ToList();

    /// <summary>Listeyi verilen özetlerle yeniden doldurur; kaydırma konumu korunur.</summary>
    public void Doldur(IReadOnlyList<SohbetOzeti> sohbetler)
    {
        var ust = _liste.TopIndex;
        _liste.BeginUpdate();
        _liste.Items.Clear();
        foreach (var ozet in sohbetler) _liste.Items.Add(ozet);
        _liste.EndUpdate();
        if (_liste.Items.Count > 0) _liste.TopIndex = Math.Min(ust, _liste.Items.Count - 1);
        BosDurumuGuncelle();
    }

    public void TemaUygula()
    {
        _liste.BackColor = Tema.YanPanel;
        _liste.ForeColor = Tema.Yazi;
        _bos.BackColor = Tema.YanPanel;
        _menu.BackColor = Tema.Yuzey;
        _menu.ForeColor = Tema.Yazi;
        _liste.Invalidate();
    }

    private void BosDurumuGuncelle()
    {
        _bos.Visible = _liste.Items.Count == 0;
        _liste.Visible = !_bos.Visible;
    }

    private void MenuKur()
    {
        _menu.Font = Tema.Kucuk;
        _menu.ShowImageMargin = false;
        _menu.Items.Add("Yeniden adlandır…", null, (_, _) => MenuOlayi(YenidenAdlandirIstendi));
        _menu.Items.Add("Markdown olarak dışa aktar…", null, (_, _) => MenuOlayi(MarkdownIstendi));
        _menu.Items.Add("JSON olarak dışa aktar…", null, (_, _) => MenuOlayi(JsonIstendi));
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Sil", null, (_, _) => MenuOlayi(SilIstendi));
    }

    private void MenuOlayi(EventHandler<Guid>? olay)
    {
        if (_menuHedefi is { } id) olay?.Invoke(this, id);
    }

    /// <summary>Sol tık sohbeti açar; sağ tık, imlecin altındaki sohbet için menüyü gösterir.</summary>
    private void Liste_MouseUp(object? sender, MouseEventArgs e)
    {
        var indeks = _liste.IndexFromPoint(e.Location);
        if (indeks < 0 || indeks >= _liste.Items.Count) return;
        var ozet = (SohbetOzeti)_liste.Items[indeks];

        if (e.Button == MouseButtons.Left)
        {
            AcIstendi?.Invoke(this, ozet.Id);
        }
        else if (e.Button == MouseButtons.Right)
        {
            _menuHedefi = ozet.Id;
            _menu.Show(_liste, e.Location);
        }
    }

    /// <summary>Klavyeyle de kullanılabilsin: Enter açar, Delete siler, F2 yeniden adlandırır.</summary>
    private void Liste_KeyDown(object? sender, KeyEventArgs e)
    {
        if (_liste.SelectedItem is not SohbetOzeti ozet) return;
        var olay = e.KeyCode switch
        {
            Keys.Enter => AcIstendi,
            Keys.Delete => SilIstendi,
            Keys.F2 => YenidenAdlandirIstendi,
            _ => null
        };
        if (olay is null) return;
        e.Handled = true;
        olay.Invoke(this, ozet.Id);
    }

    private void UzerindeAyarla(int indeks)
    {
        if (_uzerindeIndeks == indeks) return;
        _uzerindeIndeks = indeks;
        _liste.Invalidate();
    }

    /// <summary>Her satır: üstte başlık (sığmazsa "…"), altta küçük gri göreli tarih.</summary>
    private void OgeCiz(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _liste.Items.Count) return;
        var ozet = (SohbetOzeti)_liste.Items[e.Index];
        var g = e.Graphics;

        var zemin = ozet.Id == _seciliId ? Tema.SeciliOge
                  : e.Index == _uzerindeIndeks ? Tema.UzerindeOge
                  : Tema.YanPanel;
        using (var firca = new SolidBrush(Tema.YanPanel)) g.FillRectangle(firca, e.Bounds);
        var kutu = Rectangle.Inflate(e.Bounds, 0, -Tema.Px(this, 2));
        using (var yol = Tema.Yuvarlak(kutu, Tema.Px(this, 8)))
        using (var firca = new SolidBrush(zemin))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillPath(firca, yol);
        }

        var ic = Tema.Px(this, 10);
        var baslikAlani = new Rectangle(kutu.X + ic, kutu.Y + Tema.Px(this, 4), kutu.Width - 2 * ic, kutu.Height / 2);
        var tarihAlani = new Rectangle(baslikAlani.X, kutu.Y + kutu.Height / 2 + Tema.Px(this, 1), baslikAlani.Width, kutu.Height / 2 - Tema.Px(this, 3));
        TextRenderer.DrawText(g, ozet.Baslik, ozet.Id == _seciliId ? Tema.Kalin : Tema.Kucuk, baslikAlani, Tema.Yazi,
            TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, $"{GoreceTarih.Bicimle(ozet.GuncellemeZamani)} · {ozet.MesajSayisi} mesaj", Tema.CokKucuk,
            tarihAlani, Tema.Soluk, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.Top);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _menu.Dispose();
        base.Dispose(disposing);
    }
}

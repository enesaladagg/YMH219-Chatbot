using Chatbot.Services;

namespace Chatbot.UI.Controls;

/// <summary>
/// Soldaki "Sohbetler" paneli: yeni sohbet butonu, arama kutusu, kayıtlı sohbetlerin listesi
/// (başlık + göreli tarih ya da aramada bulunan alıntı) ve içe aktarma butonu. Sağ tık menüsünden
/// yeniden adlandırma, dışa aktarma ve silme istenir.
/// Panel hiçbir işi kendisi yapmaz; yalnızca olay (event) yayınlar, işi (arama dahil) ana pencere yapar.
/// </summary>
internal sealed class SohbetListesi : Panel, ITemaUyumlu
{
    private const string BosMetni = "Henüz kayıtlı sohbet yok.";
    private const string SonucYokMetni = "Sonuç bulunamadı";

    private readonly Button _yeni = new() { Text = "+  Yeni sohbet" };
    private readonly AramaKutusu _arama = new() { Dock = DockStyle.Fill };
    private readonly Button _iceAktar = new() { Text = "İçe aktar…" };
    private readonly ListBox _liste = new();
    private readonly Label _bos = new() { Text = BosMetni, AutoSize = false, TextAlign = ContentAlignment.TopCenter };
    private readonly ContextMenuStrip _menu = new();
    private readonly Panel _cizgi = new() { Dock = DockStyle.Right, Width = 1 };
    private int _uzerindeIndeks = -1;
    private Guid? _menuHedefi;
    private Guid? _seciliId;
    private string _sonArama = "";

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

        // Arama kutusu "Yeni sohbet"in altında, üstten biraz boşlukla durur.
        var aramaAlani = new Panel { Dock = DockStyle.Top, Height = _arama.Height + Tema.Px(this, 10), Padding = new Padding(0, Tema.Px(this, 10), 0, 0) };
        aramaAlani.Controls.Add(_arama);
        _arama.AramaDegisti += (_, _) => AramaDegisti?.Invoke(this, EventArgs.Empty);
        _arama.Kutu.KeyDown += Arama_KeyDown;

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
        Controls.Add(aramaAlani);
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

    /// <summary>Arama metni değişti (kısa bir beklemeden sonra); ana pencere listeyi yeniden doldurmalı.</summary>
    public event EventHandler? AramaDegisti;

    /// <summary>Arama kutusundaki metin. Boşsa tüm sohbetler listelenir.</summary>
    public string AramaMetni
    {
        get => _arama.Metin;
        set => _arama.Kutu.Text = value;
    }

    /// <summary>Ctrl+F: arama kutusuna odaklanır ve yazılanı seçer (hemen üzerine yazılabilsin).</summary>
    public void AramayaOdaklan()
    {
        _arama.Kutu.Focus();
        _arama.Kutu.SelectAll();
    }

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

    /// <summary>Listede görünen sohbetler (arama varsa yalnızca bulunanlar).</summary>
    public IReadOnlyList<AramaSonucu> Sohbetler => _liste.Items.Cast<AramaSonucu>().ToList();

    /// <summary>
    /// Listeyi verilen sohbetlerle yeniden doldurur. Arama aynıysa (ör. otomatik kayıttan sonra)
    /// kaydırma konumu korunur; arama değiştiyse liste başa döner.
    /// </summary>
    public void Doldur(IReadOnlyList<AramaSonucu> sohbetler)
    {
        var ust = AramaMetni == _sonArama ? _liste.TopIndex : 0;
        _sonArama = AramaMetni;
        _liste.BeginUpdate();
        _liste.Items.Clear();
        foreach (var sonuc in sohbetler) _liste.Items.Add(sonuc);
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

    /// <summary>Liste boşsa gri bir açıklama gösterilir: hiç sohbet yok mu, yoksa arama mı sonuç vermedi?</summary>
    private void BosDurumuGuncelle()
    {
        _bos.Text = _sonArama.Length > 0 ? SonucYokMetni : BosMetni;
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
        var ozet = (AramaSonucu)_liste.Items[indeks];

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
        if (_liste.SelectedItem is not AramaSonucu ozet) return;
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

    /// <summary>Arama kutusunda Enter ilk sonucu açar, aşağı ok listeye geçer (klavyeyle seçim için).</summary>
    private void Arama_KeyDown(object? sender, KeyEventArgs e)
    {
        if (_liste.Items.Count == 0) return;
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true; // "ding" sesini engeller
            AcIstendi?.Invoke(this, ((AramaSonucu)_liste.Items[0]).Id);
        }
        else if (e.KeyCode == Keys.Down)
        {
            e.Handled = true;
            _liste.Focus();
            _liste.SelectedIndex = 0;
        }
    }

    private void UzerindeAyarla(int indeks)
    {
        if (_uzerindeIndeks == indeks) return;
        _uzerindeIndeks = indeks;
        _liste.Invalidate();
    }

    /// <summary>
    /// Her satır: üstte başlık (sığmazsa "…"), altta küçük gri göreli tarih. Arama mesajlarda bir şey
    /// bulduysa alt satırda tarih yerine bulunan yerin alıntısı gösterilir (satır yüksekliği değişmez).
    /// </summary>
    private void OgeCiz(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _liste.Items.Count) return;
        var ozet = (AramaSonucu)_liste.Items[e.Index];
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
        var altSatir = ozet.Eslesme ?? $"{GoreceTarih.Bicimle(ozet.GuncellemeZamani)} · {ozet.MesajSayisi} mesaj";
        TextRenderer.DrawText(g, altSatir, ozet.Eslesme is null ? Tema.CokKucuk : Tema.KucukEgik,
            tarihAlani, Tema.Soluk, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _menu.Dispose();
        base.Dispose(disposing);
    }
}

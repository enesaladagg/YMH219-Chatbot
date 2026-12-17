using Chatbot.UI.Controls;

namespace Chatbot.UI.Dialogs;

/// <summary>
/// Tek satırlık metin isteyen küçük pencere (ör. sohbeti yeniden adlandırma). Üstte açıklama ve metin kutusu,
/// altta Ayarlar penceresindeki gibi hafif gri bir şeritte sağa yaslı "Tamam" (birincil) ve "İptal" (ikincil).
/// </summary>
internal sealed class MetinGirisFormu : Form
{
    private readonly TextBox _kutu = new();

    public MetinGirisFormu(string baslik, string etiket, string varsayilan)
    {
        Text = baslik;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        Font = Tema.Govde;
        ClientSize = new Size(Px(440), Px(176));

        var kenar = Px(Tema.Bosluk.XL);
        var aciklama = new Label { Text = etiket, AutoSize = true, Location = new Point(kenar, Px(Tema.Bosluk.L + 4)) };

        _kutu.Text = varsayilan;
        var cerceve = new KutuCercevesi(_kutu);
        cerceve.SetBounds(kenar, Px(46), ClientSize.Width - 2 * kenar, cerceve.Height);
        Tema.Rol(_kutu, TemaRolu.Girdi);

        // Alt şerit: butonlar sağ kenara yaslı, aralarında 8 px (Bosluk.S).
        var alt = new Panel { Dock = DockStyle.Bottom, Height = Px(68) };
        Tema.Rol(alt, TemaRolu.YanPanel);
        var tamam = new AnimasyonluButon(ButonTuru.Birincil, "Tamam") { DialogResult = DialogResult.OK };
        var iptal = new AnimasyonluButon(ButonTuru.Ikincil, "İptal") { DialogResult = DialogResult.Cancel };
        var genislik = Px(96);
        var butonBoyu = Px(36);
        var y = (alt.Height - butonBoyu) / 2;
        iptal.SetBounds(ClientSize.Width - kenar - genislik, y, genislik, butonBoyu);
        tamam.SetBounds(iptal.Left - Px(Tema.Bosluk.S) - genislik, y, genislik, butonBoyu);
        alt.Controls.AddRange(new Control[] { tamam, iptal });
        alt.Controls.Add(Tema.Rol(new Panel { Dock = DockStyle.Top, Height = 1 }, TemaRolu.Cizgi));

        Controls.AddRange(new Control[] { aciklama, cerceve, alt });
        ActiveControl = _kutu;
        AcceptButton = tamam;
        CancelButton = iptal;
        Tema.Rol(this, TemaRolu.Yuzey);
        Tema.AgacaUygula(this);
    }

    private int Px(float deger) => Tema.Px(this, deger);

    /// <summary>Girilen metin (baştaki/sondaki boşluklar atılmış).</summary>
    public string Deger => _kutu.Text.Trim();

    /// <summary>Pencereyi gösterir; Tamam'a basılırsa girilen metni, aksi hâlde null döndürür.</summary>
    public static string? Sor(IWin32Window sahip, string baslik, string etiket, string varsayilan = "")
    {
        using var form = new MetinGirisFormu(baslik, etiket, varsayilan);
        return form.ShowDialog(sahip) == DialogResult.OK ? form.Deger : null;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.BaslikCubugunuAyarla(this);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _kutu.SelectAll();
        _kutu.Focus();
    }
}

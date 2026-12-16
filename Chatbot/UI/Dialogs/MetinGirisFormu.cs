namespace Chatbot.UI.Dialogs;

/// <summary>Tek satırlık metin isteyen küçük pencere (ör. sohbeti yeniden adlandırma).</summary>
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
        ClientSize = new Size(Px(420), Px(150));
        Padding = new Padding(Px(16));

        var aciklama = new Label { Text = etiket, AutoSize = true, Location = new Point(Px(16), Px(16)) };

        _kutu.Text = varsayilan;
        _kutu.BorderStyle = BorderStyle.FixedSingle;
        _kutu.SetBounds(Px(16), Px(44), Px(388), Px(28));
        Tema.Rol(_kutu, TemaRolu.Girdi);

        var tamam = new Button { Text = "Tamam", DialogResult = DialogResult.OK };
        var iptal = new Button { Text = "İptal", DialogResult = DialogResult.Cancel };
        Tema.ButonBicimle(tamam, birincil: true);
        Tema.ButonBicimle(iptal, birincil: false);
        tamam.SetBounds(Px(212), Px(98), Px(92), Px(34));
        iptal.SetBounds(Px(312), Px(98), Px(92), Px(34));

        Controls.AddRange(new Control[] { aciklama, _kutu, tamam, iptal });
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

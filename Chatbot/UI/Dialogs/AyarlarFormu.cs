using System.Globalization;
using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI.Controls;

namespace Chatbot.UI.Dialogs;

/// <summary>
/// Ayarlar penceresi: sağlayıcı (Ollama / bulut API), adresler, API anahtarı, sıcaklık, bağlam sınırı,
/// akış, koyu tema, kod paneli ve "Özel" rolün talimatı. Değişiklikler bir kopya üzerinde yapılır;
/// Tamam'a basılınca <see cref="Sonuc"/> dolar, İptal'de asıl ayarlar hiç değişmez.
/// API anahtarı ise ayarlar.json'a değil, Kaydet butonuyla ayrı bir dosyaya hemen yazılır.
/// </summary>
internal sealed class AyarlarFormu : Form
{
    /// <summary>Açılır listede gösterilen hazır bulut adresleri (hepsi OpenAI uyumlu).</summary>
    private sealed record HazirAdres(string Ad, string Url)
    {
        public override string ToString() => Url; // Kutuda yalnızca adres görünsün.
    }

    private static readonly HazirAdres[] HazirAdresler =
    {
        new("Groq (ücretsiz katman)", "https://api.groq.com/openai/v1"),
        new("Google Gemini", "https://generativelanguage.googleapis.com/v1beta/openai"),
        new("OpenRouter", "https://openrouter.ai/api/v1"),
        new("LM Studio (yerel)", "http://localhost:1234/v1"),
        new("OpenAI", "https://api.openai.com/v1"),
    };

    private readonly Ayarlar _ayarlar;
    private readonly CancellationTokenSource _kapanis = new();

    private readonly RadioButton _ollamaSecenegi = new() { Text = "Ollama (bilgisayarımda)", AutoSize = true };
    private readonly RadioButton _bulutSecenegi = new() { Text = "Bulut API (OpenAI uyumlu)", AutoSize = true };
    private readonly TextBox _ollamaAdresi = new();
    private readonly TemaKutusu _bulutAdresi = new();
    private readonly TextBox _anahtar = new() { UseSystemPasswordChar = true };
    private readonly AnimasyonluButon _anahtarKaydet = new(ButonTuru.Ikincil, "Kaydet");
    private readonly AnimasyonluButon _anahtarSil = new(ButonTuru.Ikincil, "Sil");
    private readonly Label _anahtarBilgisi = new() { AutoSize = true };
    private readonly TrackBar _sicaklik = new() { Minimum = 0, Maximum = 20, TickFrequency = 5, SmallChange = 1, LargeChange = 5 };
    private readonly Label _sicaklikDegeri = new() { AutoSize = true };
    private readonly NumericUpDown _baglamSiniri = new();
    private readonly CheckBox _akis = new() { Text = "Yanıtı yazılırken göster (akış)", AutoSize = true };
    private readonly CheckBox _koyuTema = new() { Text = "Koyu tema", AutoSize = true };
    private readonly CheckBox _kodPaneli = new() { Text = "Uzun kodu yan panelde göster", AutoSize = true };
    private readonly TextBox _ozelTalimat = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
    private readonly AnimasyonluButon _sina = new(ButonTuru.Ikincil, "Bağlantıyı sına", Simgeler.Yenile);
    private readonly Label _sinamaSonucu = new() { AutoSize = true };
    private readonly ToolTip _ipucu = new();

    public AyarlarFormu(Ayarlar ayarlar)
    {
        _ayarlar = ayarlar.Kopya();

        Text = "Ayarlar";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        Font = Tema.Govde;
        ClientSize = new Size(Px(600), Px(690));

        ArayuzuKur();
        DegerleriYukle();
        Tema.Rol(this, TemaRolu.Yuzey);
        Tema.AgacaUygula(this);
    }

    /// <summary>Tamam'a basıldıysa yeni ayarlar; aksi hâlde null.</summary>
    public Ayarlar? Sonuc { get; private set; }

    /// <summary>Pencere açılınca odaklanılacak alan: "Özel" rol seçilince talimat kutusu.</summary>
    public bool TalimataOdaklan { get; set; }

    private int Px(float deger) => Tema.Px(this, deger);

    // ---------------------------------------------------------------- Arayüz

    private void ArayuzuKur()
    {
        var tablo = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            AutoScroll = true,
            Padding = new Padding(Px(Tema.Bosluk.XL), Px(Tema.Bosluk.L), Px(Tema.Bosluk.XL), Px(Tema.Bosluk.S))
        };
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        Bolum(tablo, "Bağlantı");
        var saglayicilar = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        saglayicilar.Controls.Add(_ollamaSecenegi);
        saglayicilar.Controls.Add(_bulutSecenegi);
        Satir(tablo, "Sağlayıcı", saglayicilar);

        _ollamaAdresi.Dock = DockStyle.Fill;
        Satir(tablo, "Ollama adresi", Tema.Rol(_ollamaAdresi, TemaRolu.Girdi));

        // Açılır listede ad ve adres birlikte çizilir; kutuya yalnızca adres yazılır, elle de değiştirilebilir.
        _bulutAdresi.DropDownStyle = ComboBoxStyle.DropDown;
        _bulutAdresi.Dock = DockStyle.Fill;
        _bulutAdresi.Items.AddRange(HazirAdresler);
        _bulutAdresi.Aciklama = oge => (oge as HazirAdres)?.Ad;
        _bulutAdresi.DropDownWidth = Px(480);
        _ipucu.SetToolTip(_bulutAdresi, "Listeden hazır bir servis seçin veya adresi kendiniz yazın.");
        Satir(tablo, "Bulut adresi", Tema.Rol(_bulutAdresi, TemaRolu.Girdi));

        _anahtar.Width = Px(230);
        _anahtar.PlaceholderText = "Yeni anahtarı yapıştırın";
        Tema.Rol(_anahtar, TemaRolu.Girdi);
        _anahtarKaydet.Size = new Size(Px(76), Px(30));
        _anahtarSil.Size = new Size(Px(56), Px(30));
        _ipucu.SetToolTip(_anahtarKaydet, "Kutudaki anahtarı bu bilgisayara kaydet");
        _ipucu.SetToolTip(_anahtarSil, "Kaydedilmiş anahtarı sil");
        _anahtarKaydet.Font = _anahtarSil.Font = Tema.Kucuk;
        _anahtarKaydet.Margin = new Padding(Px(Tema.Bosluk.S), 0, 0, 0);
        _anahtarSil.Margin = new Padding(Px(Tema.Bosluk.S), 0, 0, 0);
        var anahtarSatiri = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, Px(3), 0, Px(3)) };
        anahtarSatiri.Controls.AddRange(new Control[] { _anahtar, _anahtarKaydet, _anahtarSil });
        Satir(tablo, "API anahtarı", anahtarSatiri);

        _anahtarBilgisi.Font = Tema.CokKucuk;
        _anahtarBilgisi.MaximumSize = new Size(Px(400), 0);
        Satir(tablo, "", Tema.Rol(_anahtarBilgisi, TemaRolu.SolukYazi));

        // Bağlantı sınaması bu bölümün sonunda: buton ve yanında sonucu (yeşil/kırmızı yazı).
        _sina.Font = Tema.Kucuk;
        _sina.Size = new Size(Px(150), Px(32));
        _sina.Margin = Padding.Empty;
        _ipucu.SetToolTip(_sina, "Penceredeki ayarlarla model listesini isteyerek bağlantıyı dener (kaydetmez).");
        _sinamaSonucu.Font = Tema.Kucuk;
        _sinamaSonucu.MaximumSize = new Size(Px(260), 0);
        _sinamaSonucu.Margin = new Padding(Px(Tema.Bosluk.M), Px(7), 0, 0);
        var sinaSatiri = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, Px(Tema.Bosluk.S), 0, Px(3)) };
        sinaSatiri.Controls.AddRange(new Control[] { _sina, _sinamaSonucu });
        Satir(tablo, "", sinaSatiri);

        Bolum(tablo, "Yanıtlar");
        _sicaklik.Width = Px(220);
        _sicaklik.AutoSize = false;
        _sicaklik.Height = Px(32);
        _sicaklikDegeri.Margin = new Padding(Px(4), Px(6), 0, 0);
        var sicaklikSatiri = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        sicaklikSatiri.Controls.Add(_sicaklik);
        sicaklikSatiri.Controls.Add(_sicaklikDegeri);
        _ipucu.SetToolTip(_sicaklik, "Düşük: tutarlı ve kısa yanıtlar. Yüksek: daha yaratıcı ve çeşitli yanıtlar.");
        Satir(tablo, "Sıcaklık", sicaklikSatiri);

        _baglamSiniri.Minimum = Ayarlar.EnAzBaglamMesaji;
        _baglamSiniri.Maximum = Ayarlar.EnFazlaBaglamMesaji;
        _baglamSiniri.Width = Px(80);
        var baglamSatiri = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, Px(3), 0, Px(3)) };
        baglamSatiri.Controls.Add(Tema.Rol(_baglamSiniri, TemaRolu.Girdi));
        baglamSatiri.Controls.Add(Tema.Rol(new Label { Text = "mesaj (modele gönderilen en fazla geçmiş)", AutoSize = true, Font = Tema.Kucuk, Margin = new Padding(Px(6), Px(5), 0, 0) }, TemaRolu.SolukYazi));
        Satir(tablo, "Bağlam sınırı", baglamSatiri);

        Satir(tablo, "", _akis);

        Bolum(tablo, "Görünüm ve rol");
        Satir(tablo, "", _koyuTema);
        _ipucu.SetToolTip(_kodPaneli, "Açıkken 4 satırdan uzun kodlar sohbette küçük bir kart olarak görünür ve sağdaki kod panelinde açılır (Ctrl+K).");
        Satir(tablo, "", _kodPaneli);
        _ozelTalimat.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _ozelTalimat.Height = Px(90);
        _ozelTalimat.PlaceholderText = "\"Özel\" rol seçildiğinde modele verilecek talimat. Ör: Sen bir matematik öğretmenisin…";
        Satir(tablo, "Özel rol talimatı", Tema.Rol(_ozelTalimat, TemaRolu.Girdi));

        Controls.Add(tablo);
        Controls.Add(AltCubukOlustur());

        _sicaklik.ValueChanged += (_, _) => _sicaklikDegeri.Text = (_sicaklik.Value / 10.0).ToString("0.0", CultureInfo.GetCultureInfo("tr-TR"));
        _anahtarKaydet.Click += (_, _) => AnahtariKaydet();
        _anahtarSil.Click += (_, _) => AnahtariSil();
        _anahtar.TextChanged += (_, _) => _anahtarKaydet.Enabled = !string.IsNullOrWhiteSpace(_anahtar.Text);
        _sina.Click += async (_, _) => await BaglantiyiSinaAsync();
    }

    /// <summary>
    /// Alt çubuk (Windows 11 iletişim kutularındaki gibi hafif gri bir şerit): sağ kenara yaslı birincil "Tamam"
    /// ve ikincil "İptal".
    /// </summary>
    private Control AltCubukOlustur()
    {
        var kenar = Px(Tema.Bosluk.XL);
        var cubuk = new Panel { Dock = DockStyle.Bottom, Height = Px(68) };
        Tema.Rol(cubuk, TemaRolu.YanPanel);

        var butonBoyu = Px(36);
        var butonY = (cubuk.Height - butonBoyu) / 2;

        var tamam = new AnimasyonluButon(ButonTuru.Birincil, "Tamam");
        var iptal = new AnimasyonluButon(ButonTuru.Ikincil, "İptal") { DialogResult = DialogResult.Cancel };
        var genislik = Px(100);
        iptal.SetBounds(ClientSize.Width - kenar - genislik, butonY, genislik, butonBoyu);
        tamam.SetBounds(iptal.Left - Px(Tema.Bosluk.S) - genislik, butonY, genislik, butonBoyu);
        tamam.Click += (_, _) => Onayla();

        cubuk.Controls.AddRange(new Control[] { tamam, iptal });
        cubuk.Controls.Add(Tema.Rol(new Panel { Dock = DockStyle.Top, Height = 1 }, TemaRolu.Cizgi));
        AcceptButton = tamam;
        CancelButton = iptal;
        return cubuk;
    }

    /// <summary>Bölüm başlığı: kalın yazı ve sağında satırın sonuna kadar uzanan ince bir çizgi.</summary>
    private void Bolum(TableLayoutPanel tablo, string baslik)
    {
        var etiket = new Panel
        {
            Height = Px(28),
            Dock = DockStyle.Fill,
            Margin = new Padding(0, tablo.RowCount == 0 ? 0 : Px(Tema.Bosluk.L), 0, Px(Tema.Bosluk.XS))
        };
        // Renkler her çizimde Tema'dan okunur; tema değişince yeniden çizilmesi yeterli.
        etiket.Paint += (_, e) =>
        {
            var yazi = TextRenderer.MeasureText(e.Graphics, baslik, Tema.Kalin, Size.Empty, TextFormatFlags.NoPadding);
            var y = (etiket.Height - yazi.Height) / 2;
            TextRenderer.DrawText(e.Graphics, baslik, Tema.Kalin, new Point(Px(3), y), Tema.Yazi, TextFormatFlags.NoPadding);
            using var kalem = new Pen(Tema.Cizgi);
            var cizgiX = Px(3) + yazi.Width + Px(Tema.Bosluk.M);
            e.Graphics.DrawLine(kalem, cizgiX, etiket.Height / 2, etiket.Width, etiket.Height / 2);
        };
        etiket.Resize += (_, _) => etiket.Invalidate();
        tablo.RowCount++;
        tablo.Controls.Add(etiket, 0, tablo.RowCount - 1);
        tablo.SetColumnSpan(etiket, 2);
    }

    private void Satir(TableLayoutPanel tablo, string etiket, Control kontrol)
    {
        tablo.RowCount++;
        var satir = tablo.RowCount - 1;
        if (etiket.Length > 0)
        {
            var label = new Label { Text = etiket, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, Px(Tema.Bosluk.XS), Px(Tema.Bosluk.L), Px(Tema.Bosluk.XS)) };
            tablo.Controls.Add(label, 0, satir);
        }
        if (kontrol.Margin == new Padding(3)) kontrol.Margin = new Padding(0, Px(3), 0, Px(3));
        tablo.Controls.Add(kontrol, 1, satir);
    }

    // ---------------------------------------------------------------- Değerler

    private void DegerleriYukle()
    {
        _ollamaSecenegi.Checked = _ayarlar.SaglayiciTuru == SaglayiciTuru.Ollama;
        _bulutSecenegi.Checked = _ayarlar.SaglayiciTuru == SaglayiciTuru.Bulut;
        _ollamaAdresi.Text = _ayarlar.OllamaAdresi;
        _bulutAdresi.Text = _ayarlar.BulutAdresi;
        _sicaklik.Value = (int)Math.Round(Math.Clamp(_ayarlar.Sicaklik, 0, 2) * 10);
        _baglamSiniri.Value = Math.Clamp(_ayarlar.BaglamMesajSiniri, Ayarlar.EnAzBaglamMesaji, Ayarlar.EnFazlaBaglamMesaji);
        _akis.Checked = _ayarlar.AkisAcik;
        _koyuTema.Checked = _ayarlar.KoyuTema;
        _kodPaneli.Checked = _ayarlar.KodPaneliKullan;
        _ozelTalimat.Text = _ayarlar.OzelTalimat;
        _anahtarKaydet.Enabled = false;
        AnahtarBilgisiniGuncelle();
    }

    /// <summary>Anahtarın kendisi değil, yalnızca maskelenmiş hâli ve nereden okunduğu gösterilir.</summary>
    private void AnahtarBilgisiniGuncelle()
    {
        var bulunan = ApiAnahtariOkuyucu.Bul();
        var konum = @"Anahtar depoya girmez; Kaydet ile %AppData%\YMH219-Chatbot\apikey.local.json dosyasına yazılır.";
        _anahtarBilgisi.Text = bulunan is null
            ? $"Kayıtlı anahtar yok. {konum}"
            : $"Kullanılan anahtar: {ApiAnahtariOkuyucu.Maskele(bulunan.Anahtar)} — kaynak: {bulunan.Kaynak}.\n{konum}";
        _anahtarSil.Enabled = File.Exists(Path.Combine(ApiAnahtariOkuyucu.AppDataKlasoru, ApiAnahtariOkuyucu.DosyaAdi));
    }

    private void AnahtariKaydet()
    {
        try
        {
            ApiAnahtariOkuyucu.Kaydet(_anahtar.Text);
            _anahtar.Clear();
            AnahtarBilgisiniGuncelle();
            SonucYaz("API anahtarı kaydedildi.", Tema.Basari);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException or ArgumentException)
        {
            SonucYaz($"Anahtar kaydedilemedi: {hata.Message}", Tema.Tehlike);
        }
    }

    private void AnahtariSil()
    {
        var cevap = MessageBox.Show(this, "Kaydedilmiş API anahtarı silinecek. Emin misiniz?", "API anahtarını sil",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (cevap != DialogResult.Yes) return;
        try
        {
            ApiAnahtariOkuyucu.Sil();
            AnahtarBilgisiniGuncelle();
            SonucYaz("Kaydedilmiş anahtar silindi.", Tema.Soluk);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            SonucYaz($"Anahtar silinemedi: {hata.Message}", Tema.Tehlike);
        }
    }

    /// <summary>Penceredeki değerlerden yeni bir ayar nesnesi üretir; adres geçersizse null ve açıklama döner.</summary>
    private (Ayarlar? ayarlar, string? sorun) FormdanOku()
    {
        var yeni = _ayarlar.Kopya();
        yeni.SaglayiciTuru = _bulutSecenegi.Checked ? SaglayiciTuru.Bulut : SaglayiciTuru.Ollama;
        yeni.OllamaAdresi = _ollamaAdresi.Text.Trim();
        yeni.BulutAdresi = _bulutAdresi.Text.Trim();
        yeni.Sicaklik = _sicaklik.Value / 10.0;
        yeni.BaglamMesajSiniri = (int)_baglamSiniri.Value;
        yeni.AkisAcik = _akis.Checked;
        yeni.KoyuTema = _koyuTema.Checked;
        yeni.KodPaneliKullan = _kodPaneli.Checked;
        yeni.OzelTalimat = _ozelTalimat.Text.Trim();

        // Dogrula() geçersiz adresi sessizce varsayılana çevirirdi; kullanıcıya açıkça söylemek daha iyi.
        if (!AdresGecerli(yeni.OllamaAdresi)) return (null, "Ollama adresi geçerli bir http(s) adresi olmalı (ör. http://localhost:11434).");
        if (!AdresGecerli(yeni.BulutAdresi)) return (null, "Bulut adresi geçerli bir http(s) adresi olmalı (ör. https://api.groq.com/openai/v1).");
        yeni.Dogrula();
        return (yeni, null);
    }

    private static bool AdresGecerli(string adres) =>
        Uri.TryCreate(adres, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private void Onayla()
    {
        var (yeni, sorun) = FormdanOku();
        if (yeni is null)
        {
            SonucYaz(sorun!, Tema.Tehlike);
            return;
        }
        Sonuc = yeni;
        DialogResult = DialogResult.OK;
    }

    /// <summary>Penceredeki ayarlarla geçici bir sağlayıcı oluşturup model listesini ister.</summary>
    private async Task BaglantiyiSinaAsync()
    {
        var (yeni, sorun) = FormdanOku();
        if (yeni is null)
        {
            SonucYaz(sorun!, Tema.Tehlike);
            return;
        }

        _sina.Enabled = false;
        SonucYaz("Bağlantı deneniyor…", Tema.Soluk);
        ILlmSaglayici? saglayici = null;
        try
        {
            // Kutuya yeni bir anahtar yazılmışsa (henüz kaydedilmemiş olsa da) onunla denenir.
            var anahtar = string.IsNullOrWhiteSpace(_anahtar.Text) ? null : _anahtar.Text.Trim();
            saglayici = SaglayiciFabrikasi.Olustur(yeni, anahtar);
            var modeller = await saglayici.ModelleriListeleAsync(_kapanis.Token);
            if (IsDisposed) return;

            var ornek = string.Join(", ", modeller.Take(3)) + (modeller.Count > 3 ? ", …" : "");
            if (modeller.Count == 0)
                SonucYaz("Bağlantı kuruldu ama hiç model bulunamadı.", Tema.Uyari);
            else
                SonucYaz($"Bağlantı başarılı: {modeller.Count} model ({ornek}).", Tema.Basari);
        }
        catch (Exception hata)
        {
            if (IsDisposed) return;
            var metin = hata is SohbetHatasi sh ? sh.Message : $"Bağlantı kurulamadı: {hata.Message}";
            SonucYaz(metin, Tema.Tehlike);
        }
        finally
        {
            (saglayici as IDisposable)?.Dispose();
            if (!IsDisposed) _sina.Enabled = true;
        }
    }

    private void SonucYaz(string metin, Color renk)
    {
        _sinamaSonucu.Text = metin;
        _sinamaSonucu.ForeColor = renk;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.BaslikCubugunuAyarla(this);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (TalimataOdaklan) _ozelTalimat.Focus();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Süren bağlantı denemesi varsa iptal edilir.
        _kapanis.Cancel();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _kapanis.Dispose();
            _ipucu.Dispose();
        }
        base.Dispose(disposing);
    }
}

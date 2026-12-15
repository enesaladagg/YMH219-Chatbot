using System.Drawing.Drawing2D;
using Chatbot.Services;
using Chatbot.UI.Controls;

namespace Chatbot.UI;

/// <summary>
/// Ana pencere: üst çubuk (başlık, bağlantı durumu, model seçimi), ortada sohbet alanı,
/// altta mesaj kutusu. Sohbet mantığı ChatServisi'ndedir; form yalnızca kullanıcı
/// etkileşimini servise iletir ve servisin durumunu ekrana yansıtır.
/// </summary>
public sealed class MainForm : Form
{
    private const string TercihEdilenModel = "qwen2.5:3b";
    private const string VarsayilanTalimat = "Sen yardımsever bir Türkçe asistansın. Yanıtlarını açık ve kısa tut.";

    private readonly OllamaSaglayici _saglayici;
    private readonly ChatServisi _servis;
    // Form kapanırken süren istekleri iptal etmek için.
    private readonly CancellationTokenSource _kapanis = new();

    private readonly SohbetPaneli _sohbet = new() { Dock = DockStyle.Fill };
    private readonly BaglantiGostergesi _durum = new();
    private readonly ComboBox _modelKutusu = new();
    private readonly Button _yenile = new() { Text = "Yenile" };
    private readonly Button _temizle = new() { Text = "Temizle" };
    private readonly TextBox _girdi = new();
    private readonly Button _gonder = new() { Text = "Gönder" };
    private readonly ToolTip _ipucu = new();

    private bool _bekliyor;
    private bool _modellerYukleniyor;
    private Task? _modelYukleme;

    public MainForm()
    {
        _saglayici = new OllamaSaglayici();
        _servis = new ChatServisi(_saglayici, model: "", VarsayilanTalimat);

        Text = "Sohbet Asistanı";
        // Ölçüler Tema.Px ile elle ölçeklendiği için WinForms'un otomatik ölçeklemesi kapatılır.
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(Tema.Px(this, 960), Tema.Px(this, 680));
        MinimumSize = new Size(Tema.Px(this, 560), Tema.Px(this, 420));
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Tema.SohbetZemin;
        Font = Tema.Govde;

        ArayuzuKur();
        OlaylariBagla();
        KontrolleriGuncelle();
        ActiveControl = _girdi; // Pencere açılınca doğrudan yazmaya başlanabilsin.
    }

    private int Px(float deger) => Tema.Px(this, deger);

    // ---------------------------------------------------------------- Arayüz kurulumu

    private void ArayuzuKur()
    {
        var ustCubuk = UstCubukOlustur();
        var altCubuk = GirdiAlaniOlustur();

        // Dock sırası: Controls dizisinde sonda olan önce yerleşir. Bu yüzden Fill olan
        // sohbet alanı ilk eklenir, kenar çubukları ve ayırıcı çizgiler ondan sonra.
        Controls.Add(_sohbet);
        Controls.Add(AyiriciCizgi(DockStyle.Top));
        Controls.Add(ustCubuk);
        Controls.Add(AyiriciCizgi(DockStyle.Bottom));
        Controls.Add(altCubuk);
    }

    private Control UstCubukOlustur()
    {
        var cubuk = new Panel
        {
            Dock = DockStyle.Top,
            Height = Px(68),
            BackColor = Tema.Yuzey,
            Padding = new Padding(Px(20), Px(10), Px(16), Px(10))
        };

        var baslik = new Label
        {
            Text = "Sohbet Asistanı",
            Font = Tema.Baslik,
            ForeColor = Tema.Yazi,
            AutoSize = true,
            Margin = Padding.Empty
        };
        _durum.Margin = new Padding(Px(2), Px(2), 0, 0);

        // Bağlantı durumu başlığın altında durur; dar pencerede butonlara yer kalsın.
        var baslikGrubu = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty,
            BackColor = Tema.Yuzey
        };
        baslikGrubu.Controls.Add(baslik);
        baslikGrubu.Controls.Add(_durum);

        _modelKutusu.DropDownStyle = ComboBoxStyle.DropDownList;
        _modelKutusu.FlatStyle = FlatStyle.Flat;
        _modelKutusu.Font = Tema.Govde;
        _modelKutusu.Width = Px(200);
        _modelKutusu.Anchor = AnchorStyles.Left;
        _modelKutusu.Margin = new Padding(Px(16), 0, Px(8), 0);
        _ipucu.SetToolTip(_modelKutusu, "Yanıt üretecek Ollama modeli");

        Tema.ButonBicimle(_yenile, birincil: false);
        _yenile.Size = new Size(Px(80), Px(34));
        _yenile.Anchor = AnchorStyles.Left;
        _yenile.Margin = new Padding(0, 0, Px(8), 0);
        _ipucu.SetToolTip(_yenile, "Ollama bağlantısını ve model listesini yeniden denetle");

        Tema.ButonBicimle(_temizle, birincil: false);
        _temizle.Size = new Size(Px(90), Px(34));
        _temizle.Anchor = AnchorStyles.Left;
        _temizle.Margin = Padding.Empty;
        _ipucu.SetToolTip(_temizle, "Sohbet geçmişini sil");

        // Başlık sola yaslanır ve boş alanı doldurur; diğerleri içerikleri kadar yer kaplar.
        var tablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Tema.Yuzey };
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 3; i++) tablo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        tablo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tablo.Controls.Add(baslikGrubu, 0, 0);
        tablo.Controls.Add(_modelKutusu, 1, 0);
        tablo.Controls.Add(_yenile, 2, 0);
        tablo.Controls.Add(_temizle, 3, 0);

        cubuk.Controls.Add(tablo);
        return cubuk;
    }

    private Control GirdiAlaniOlustur()
    {
        var cubuk = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = Px(100),
            BackColor = Tema.Yuzey,
            Padding = new Padding(Px(20), Px(14), Px(20), Px(14))
        };

        // Kenarlıksız TextBox'ı yuvarlak köşeli, çizgili bir çerçevenin içine koyuyoruz.
        var cerceve = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Tema.Yuzey,
            Padding = new Padding(Px(12), Px(9), Px(6), Px(9))
        };
        cerceve.Paint += (_, e) => CerceveCiz(cerceve, e.Graphics);
        cerceve.Resize += (_, _) => cerceve.Invalidate();
        cerceve.Click += (_, _) => _girdi.Focus();

        _girdi.Multiline = true;
        _girdi.AcceptsReturn = true; // Shift+Enter yeni satır ekleyebilsin.
        _girdi.WordWrap = true;
        _girdi.ScrollBars = ScrollBars.Vertical;
        _girdi.BorderStyle = BorderStyle.None;
        _girdi.Dock = DockStyle.Fill;
        _girdi.Font = Tema.Govde;
        _girdi.BackColor = Tema.GirdiZemin;
        _girdi.ForeColor = Tema.Yazi;
        _girdi.PlaceholderText = "Mesajınızı yazın…  (Enter: gönder, Shift+Enter: yeni satır)";
        cerceve.Controls.Add(_girdi);

        Tema.ButonBicimle(_gonder, birincil: true);
        _gonder.Dock = DockStyle.Right;
        _gonder.Width = Px(110);

        cubuk.Controls.Add(cerceve);
        cubuk.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Px(12), BackColor = Tema.Yuzey });
        cubuk.Controls.Add(_gonder);
        return cubuk;
    }

    private void CerceveCiz(Control cerceve, Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var alan = new RectangleF(0.5f, 0.5f, cerceve.Width - 1.5f, cerceve.Height - 1.5f);
        using var yol = Tema.Yuvarlak(alan, Px(10));
        using var firca = new SolidBrush(Tema.GirdiZemin);
        using var kalem = new Pen(_girdi.Focused ? Tema.Vurgu : Tema.Cizgi);
        g.FillPath(firca, yol);
        g.DrawPath(kalem, yol);
    }

    private static Panel AyiriciCizgi(DockStyle yer) => new() { Dock = yer, Height = 1, BackColor = Tema.Cizgi };

    // ---------------------------------------------------------------- Olaylar

    private void OlaylariBagla()
    {
        // Servis geçmiş değişince haber verir; balonları geçmişle eşitleriz.
        _servis.GecmisDegisti += (_, _) => UiDe(() => _sohbet.GecmisiEsitle(_servis.Gecmis));

        Shown += async (_, _) => await ModelleriYukleAsync();
        _yenile.Click += async (_, _) => await ModelleriYukleAsync();
        _temizle.Click += (_, _) => SohbetiTemizle();
        _gonder.Click += async (_, _) => await MesajGonderAsync();
        _modelKutusu.SelectedIndexChanged += (_, _) => _servis.Model = _modelKutusu.SelectedItem as string ?? "";

        _girdi.TextChanged += (_, _) => KontrolleriGuncelle();
        _girdi.KeyDown += Girdi_KeyDown;
        // Çerçevenin kenar rengi odakla değiştiği için yeniden çizdirilir.
        _girdi.GotFocus += (_, _) => _girdi.Parent?.Invalidate();
        _girdi.LostFocus += (_, _) => _girdi.Parent?.Invalidate();
    }

    private async void Girdi_KeyDown(object? sender, KeyEventArgs e)
    {
        // Enter gönderir, Shift+Enter normal şekilde yeni satır ekler.
        if (e.KeyCode != Keys.Enter || e.Shift) return;
        e.SuppressKeyPress = true; // "ding" sesini ve fazladan satırı engeller
        await MesajGonderAsync();
    }

    /// <summary>
    /// Mesajı servise gönderir. Olay işleyicilerinden çağrıldığı için hiçbir hatayı dışarı sızdırmaz:
    /// SohbetHatasi sohbet alanında hata balonu olarak gösterilir, yazılan metin kutuya geri konur.
    /// </summary>
    private async Task MesajGonderAsync()
    {
        var metin = _girdi.Text;
        if (_bekliyor || string.IsNullOrWhiteSpace(metin)) return;

        // Model seçili değilse (ör. açılışta Ollama kapalıydı) önce listeyi bir kez daha dene;
        // yine yoksa nedenini açıkça söyle. Metin kutuda kalır.
        if (string.IsNullOrWhiteSpace(_servis.Model))
        {
            await ModelleriYukleAsync();
            if (IsDisposed) return;
            if (string.IsNullOrWhiteSpace(_servis.Model))
            {
                ModelYokHatasiGoster();
                return;
            }
        }

        _girdi.Clear();
        BeklemeModu(true);
        try
        {
            // await sırasında arayüz iş parçacığı serbest kalır; pencere donmaz.
            await _servis.GonderAsync(metin, _kapanis.Token);
            if (IsDisposed) return;
            _durum.Ayarla(BaglantiDurumu.Bagli, "Ollama bağlı");
        }
        catch (SohbetHatasi hata)
        {
            if (IsDisposed) return;
            // Servis başarısız kullanıcı mesajını geçmişten zaten çıkardı; metni kullanıcıya geri veriyoruz.
            _sohbet.HataEkle(hata.Message, hata.Ipucu);
            MetniGeriKoy(metin);
            if (hata.Tur == HataTuru.BaglantiYok)
                _durum.Ayarla(BaglantiDurumu.Yok, "Ollama'ya ulaşılamadı");
        }
        catch (Exception hata)
        {
            if (IsDisposed) return;
            _sohbet.HataEkle($"Beklenmeyen bir hata oluştu: {hata.Message}", "Tekrar deneyin; sorun sürerse uygulamayı yeniden başlatın.");
            MetniGeriKoy(metin);
        }
        finally
        {
            if (!IsDisposed)
            {
                BeklemeModu(false);
                _girdi.Focus();
            }
        }
    }

    private void ModelYokHatasiGoster()
    {
        if (_durum.Durum == BaglantiDurumu.Yok)
            _sohbet.HataEkle("Ollama'ya ulaşılamadığı için model seçilemedi.",
                "Ollama'yı başlatın (ör. 'ollama serve') ve üstteki Yenile butonuna basın.");
        else
            _sohbet.HataEkle("Ollama'da yüklü bir model bulunamadı.",
                $"Terminalde 'ollama pull {TercihEdilenModel}' çalıştırın ve Yenile'ye basın.");
    }

    private void MetniGeriKoy(string metin)
    {
        // Kullanıcı beklerken yeni bir şey yazdıysa onu silmeyelim.
        _girdi.Text = string.IsNullOrEmpty(_girdi.Text) ? metin : metin + Environment.NewLine + _girdi.Text;
        _girdi.SelectionStart = _girdi.TextLength;
    }

    /// <summary>
    /// Model listesini yükler. Zaten süren bir yükleme varsa yenisini başlatmaz, aynı işi bekler;
    /// böylece açılıştaki yükleme bitmeden gönderilen mesaj da doğru sonucu görür.
    /// </summary>
    private Task ModelleriYukleAsync()
    {
        if (_modelYukleme is { IsCompleted: false }) return _modelYukleme;
        _modelYukleme = ModelleriGetirAsync();
        return _modelYukleme;
    }

    /// <summary>Ollama'dan model listesini alır, kutuyu doldurur ve bağlantı göstergesini günceller.</summary>
    private async Task ModelleriGetirAsync()
    {
        _modellerYukleniyor = true;
        _durum.Ayarla(BaglantiDurumu.Denetleniyor, "Bağlantı denetleniyor…");
        KontrolleriGuncelle();
        try
        {
            var modeller = await _saglayici.ModelleriListeleAsync(_kapanis.Token);
            if (IsDisposed) return;
            ModelKutusunuDoldur(modeller);

            if (modeller.Count == 0)
            {
                _durum.Ayarla(BaglantiDurumu.Uyari, "Ollama bağlı, model yok");
                _ipucu.SetToolTip(_durum, $"Model indirmek için terminalde 'ollama pull {TercihEdilenModel}' çalıştırın, sonra Yenile'ye basın.");
            }
            else
            {
                _durum.Ayarla(BaglantiDurumu.Bagli, "Ollama bağlı");
                _ipucu.SetToolTip(_durum, $"{modeller.Count} model bulundu.");
            }
        }
        catch (Exception hata)
        {
            if (IsDisposed) return;
            _durum.Ayarla(BaglantiDurumu.Yok, "Ollama'ya ulaşılamadı");
            var ayrinti = hata is SohbetHatasi sh ? $"{sh.Message}\n{sh.Ipucu}" : hata.Message;
            _ipucu.SetToolTip(_durum, ayrinti);
        }
        finally
        {
            _modellerYukleniyor = false;
            if (!IsDisposed) KontrolleriGuncelle();
        }
    }

    /// <summary>
    /// Seçim önceliği: önceden seçili model (Yenile'de korunsun) → tercih edilen model → ilk model.
    /// </summary>
    private void ModelKutusunuDoldur(IReadOnlyList<string> modeller)
    {
        var onceki = _modelKutusu.SelectedItem as string;
        _modelKutusu.BeginUpdate();
        _modelKutusu.Items.Clear();
        foreach (var model in modeller) _modelKutusu.Items.Add(model);
        _modelKutusu.EndUpdate();

        var secilecek = modeller.FirstOrDefault(m => m == onceki)
                        ?? modeller.FirstOrDefault(m => string.Equals(m, TercihEdilenModel, StringComparison.OrdinalIgnoreCase))
                        ?? modeller.FirstOrDefault();
        _modelKutusu.SelectedItem = secilecek;
        _servis.Model = secilecek ?? "";
    }

    private void SohbetiTemizle()
    {
        if (_bekliyor) return;
        if (_servis.Gecmis.Count > 0)
        {
            var cevap = MessageBox.Show(this, "Tüm sohbet geçmişi silinecek. Emin misiniz?", "Sohbeti temizle",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (cevap != DialogResult.Yes) return;
            _servis.Temizle();
        }
        // Geçmişte bulunmayan hata balonlarını da kaldırır.
        _sohbet.Temizle();
        _girdi.Focus();
    }

    // ---------------------------------------------------------------- Durum yardımcıları

    private void BeklemeModu(bool bekliyor)
    {
        _bekliyor = bekliyor;
        _sohbet.YaziyorGoster(bekliyor);
        KontrolleriGuncelle();
    }

    /// <summary>Butonların ve model kutusunun etkinliğini tek yerden hesaplar.</summary>
    private void KontrolleriGuncelle()
    {
        _gonder.Enabled = !_bekliyor && !string.IsNullOrWhiteSpace(_girdi.Text);
        _temizle.Enabled = !_bekliyor;
        _yenile.Enabled = !_bekliyor && !_modellerYukleniyor;
        _modelKutusu.Enabled = !_bekliyor && !_modellerYukleniyor && _modelKutusu.Items.Count > 0;
    }

    /// <summary>Olay başka bir iş parçacığından gelirse işi arayüz iş parçacığına aktarır.</summary>
    private void UiDe(Action islem)
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(islem);
        else islem();
    }

    // ---------------------------------------------------------------- Kapanış

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Süren model isteği varsa iptal edilir; form kapandıktan sonra sonucu beklenmez.
        _kapanis.Cancel();
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _saglayici.Dispose();
        base.OnFormClosed(e);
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

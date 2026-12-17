using System.Runtime.InteropServices;

namespace Chatbot.UI.Controls;

/// <summary>
/// Kod panelinin gövdesi: solda satır numaraları, sağda eş aralıklı yazıyla seçilebilir kod.
/// Kod satırları sarılmaz; uzun kod yalnızca bu alanın içinde yatay ve dikey kaydırılır.
/// <para>
/// Kod salt okunur bir TextBox'tadır (seçip kopyalamak için). Satır numaraları ayrı, elle çizilen dar bir
/// şerittir: TextBox her kaydırıldığında hangi satırın en üstte olduğunu söyler, şerit de numaraları o
/// satırın hizasından başlayarak çizer. Böylece numaralar kodla birlikte kayar ama yatay kaydırmada yerinde kalır.
/// </para>
/// </summary>
internal sealed class KodGorunumu : Panel, ITemaUyumlu
{
    private readonly KodKutusuMetni _metin = new();
    private readonly SatirNumaralari _numaralar;
    private readonly Panel _metinAlani;
    private string _gosterilen = "";
    private int _satirSayisi = 1;
    private int _enUzunSatirGenisligi;

    public KodGorunumu()
    {
        _numaralar = new SatirNumaralari(_metin) { Dock = DockStyle.Left };
        _metin.Dock = DockStyle.Fill;
        // Kod, başlığın altındaki çizgiye yapışmasın diye üstten biraz boşlukla başlar.
        var metinAlani = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, Tema.Px(this, Tema.Bosluk.S), 0, 0) };
        metinAlani.Controls.Add(_metin);
        _metinAlani = metinAlani;
        _metin.IlkSatirDegisti += (_, _) => _numaralar.Invalidate();
        _metin.Resize += (_, _) => KaydirmaCubuklariniGuncelle();
        _metin.HandleCreated += (_, _) => KaydirmaCubuklariniGuncelle();

        Controls.Add(metinAlani);
        Controls.Add(_numaralar);
        TemaUygula();
    }

    /// <summary>Ekrandaki kod (sekmeler 4 boşluğa, satır sonları \r\n'ye çevrilmiş hâli).</summary>
    public string GosterilenMetin => _gosterilen;

    /// <summary>Kodun satır sayısı.</summary>
    public int SatirSayisi => _satirSayisi;

    /// <summary>Kodun yazıldığı kutu (testler için).</summary>
    internal TextBox Metin => _metin;

    /// <summary>
    /// Kodu gösterir. Yeni kod ekrandakinin devamıysa (akış sırasında kod büyüyorsa) yalnızca eklenen kısım
    /// sona yazılır ve görünüm sona kayar; böylece her güncellemede baştan yazılıp titremez.
    /// Başka bir kodsa kutu baştan doldurulur ve en başa dönülür.
    /// </summary>
    public void Goster(string kod)
    {
        // Sekmeler TextBox'ta çok geniş görünür; ekranda 4 boşluk olarak gösterilir (kopyalanan kod değişmez).
        var yeni = kod.Replace("\t", "    ").ReplaceLineEndings("\r\n");
        if (yeni == _gosterilen) return;

        if (_gosterilen.Length > 0 && yeni.StartsWith(_gosterilen, StringComparison.Ordinal))
        {
            _metin.AppendText(yeni[_gosterilen.Length..]);
            // Görünüm son satırda kalır ama yatayda en başa döner: uzun bir satır yazılırken (ve yanıt bitince)
            // kod sağa kaymış hâlde kalmasın.
            var sonSatirBasi = _metin.GetFirstCharIndexFromLine(_metin.GetLineFromCharIndex(_metin.TextLength));
            _metin.Select(Math.Max(0, sonSatirBasi), 0);
            _metin.ScrollToCaret();
        }
        else
        {
            _metin.Text = yeni;
            _metin.Select(0, 0);
            _metin.ScrollToCaret();
        }
        _gosterilen = yeni;

        var satirlar = yeni.Split("\r\n");
        _satirSayisi = Math.Max(1, satirlar.Length);
        var enUzun = satirlar.MaxBy(s => s.Length) ?? "";
        _enUzunSatirGenisligi = TextRenderer.MeasureText(enUzun, Tema.Kod, Size.Empty, TextFormatFlags.NoPadding).Width;
        _numaralar.SatirSayisi = _satirSayisi;
        KaydirmaCubuklariniGuncelle();
        _numaralar.Invalidate();
    }

    public void TemaUygula()
    {
        BackColor = Tema.KodZemin;
        _metinAlani.BackColor = Tema.KodZemin;
        _metin.BackColor = Tema.KodZemin;
        _metin.ForeColor = Tema.Yazi;
        Tema.KaydirmaCubuguTemasi(_metin);
        _numaralar.Invalidate();
    }

    // ---------------------------------------------------------------- Kaydırma çubukları

    private const int SB_HORZ = 0;
    private const int SB_VERT = 1;

    [DllImport("user32.dll")]
    private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

    /// <summary>
    /// Kaydırma çubukları yalnızca gerektiğinde görünür: kod kutuya sığıyorsa boş, gri çubuklar çıkmasın.
    /// (ScrollBars özelliğini değiştirmek kutuyu yeniden oluşturur ve kaydırma konumunu sıfırlar; bu yüzden
    /// çubuklar Windows'a doğrudan gösterilir/gizlenir.)
    /// </summary>
    private void KaydirmaCubuklariniGuncelle()
    {
        if (!_metin.IsHandleCreated) return;
        var satirYuksekligi = TextRenderer.MeasureText("Ağ", Tema.Kod, Size.Empty, TextFormatFlags.NoPadding).Height;
        var cubukKalinligi = SystemInformation.HorizontalScrollBarHeight;
        var genislik = _metin.Width - _metin.SolBosluk;
        var yukseklik = _metin.Height;

        // Bir çubuk diğerinin yerini daraltabilir; bu yüzden iki kez bakılır.
        var yatay = _enUzunSatirGenisligi > genislik;
        var dikey = _satirSayisi * satirYuksekligi > yukseklik - (yatay ? cubukKalinligi : 0);
        yatay = _enUzunSatirGenisligi > genislik - (dikey ? SystemInformation.VerticalScrollBarWidth : 0);
        ShowScrollBar(_metin.Handle, SB_HORZ, yatay);
        ShowScrollBar(_metin.Handle, SB_VERT, dikey);
    }

    // ---------------------------------------------------------------- İç sınıflar

    /// <summary>
    /// Kodun yazıldığı salt okunur kutu. Kaydırıldığında (çubuk, fare tekerleği, klavye, seçerken sürükleme)
    /// en üstteki satır değişirse <see cref="IlkSatirDegisti"/> olayını yayınlar.
    /// </summary>
    private sealed class KodKutusuMetni : TextBox
    {
        private const int WM_PAINT = 0x000F;
        private const int WM_VSCROLL = 0x0115;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_KEYDOWN = 0x0100;
        private const int EM_GETFIRSTVISIBLELINE = 0x00CE;
        private const int EM_SETMARGINS = 0x00D3;
        private const int EC_LEFTMARGIN = 0x1;
        private int _sonIlkSatir;

        public KodKutusuMetni()
        {
            Multiline = true;
            ReadOnly = true;
            WordWrap = false;
            ScrollBars = ScrollBars.Both;
            BorderStyle = BorderStyle.None;
            Font = Tema.Kod;
            TabStop = false;
            Cursor = Cursors.IBeam;
        }

        public event EventHandler? IlkSatirDegisti;

        /// <summary>Kodun sol kenardan boşluğu (satır numaralarına yapışmasın).</summary>
        public int SolBosluk => Tema.Px(this, Tema.Bosluk.S);

        /// <summary>Kutunun en üstünde görünen satırın numarası (0'dan başlar).</summary>
        public int IlkGorunurSatir => IsHandleCreated ? (int)SendMessage(Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero) : 0;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SendMessage(Handle, EM_SETMARGINS, (IntPtr)EC_LEFTMARGIN, (IntPtr)SolBosluk);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            // Kaydırma birçok yoldan olabilir; hepsinin sonunda kutu yeniden çizilir. Bu iletilerden sonra
            // en üstteki satır değişmiş mi diye bakmak yeterlidir.
            if (m.Msg is WM_PAINT or WM_VSCROLL or WM_MOUSEWHEEL or WM_KEYDOWN)
            {
                var ilk = IlkGorunurSatir;
                if (ilk == _sonIlkSatir) return;
                _sonIlkSatir = ilk;
                IlkSatirDegisti?.Invoke(this, EventArgs.Empty);
            }
        }

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    }

    /// <summary>Kodun solundaki satır numarası şeridi; numaraları kutudaki satırlarla aynı hizada çizer.</summary>
    private sealed class SatirNumaralari : Control
    {
        private const int WM_MOUSEWHEEL = 0x020A;
        private readonly KodKutusuMetni _metin;
        private int _satirSayisi = 1;

        public SatirNumaralari(KodKutusuMetni metin)
        {
            _metin = metin;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            GenislikAyarla();
        }

        public int SatirSayisi
        {
            get => _satirSayisi;
            set
            {
                if (_satirSayisi == value) return;
                _satirSayisi = value;
                GenislikAyarla();
                Invalidate();
            }
        }

        /// <summary>Şerit, en büyük satır numarasının basamak sayısı kadar (en az 2 basamak) geniştir.</summary>
        private void GenislikAyarla()
        {
            var basamak = new string('8', Math.Max(2, _satirSayisi.ToString().Length));
            Width = TextRenderer.MeasureText(basamak, Tema.Kod, Size.Empty, TextFormatFlags.NoPadding).Width + 2 * Tema.Px(this, Tema.Bosluk.S);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Tema.KodBaslikZemin);
            using (var cizgi = new Pen(Tema.KodKenar))
                g.DrawLine(cizgi, Width - 1, 0, Width - 1, Height);
            if (!_metin.IsHandleCreated || _metin.TextLength == 0) return;

            // En üstteki satırın y konumu ve satır yüksekliği doğrudan kutudan okunur; ölçüm farkı olmaz.
            var ilk = _metin.IlkGorunurSatir;
            var ilkKonum = _metin.GetPositionFromCharIndex(_metin.GetFirstCharIndexFromLine(ilk));
            var satirYuksekligi = TextRenderer.MeasureText("Ağ", Tema.Kod, Size.Empty, TextFormatFlags.NoPadding).Height;
            if (ilk + 1 < _satirSayisi)
            {
                var ikinci = _metin.GetPositionFromCharIndex(_metin.GetFirstCharIndexFromLine(ilk + 1));
                if (ikinci.Y > ilkKonum.Y) satirYuksekligi = ikinci.Y - ilkKonum.Y;
            }

            // Kutu ile şerit farklı panellerde durduğu için konum ekran koordinatları üzerinden çevrilir.
            var y = _metin.PointToScreen(ilkKonum).Y - PointToScreen(Point.Empty).Y;
            var sag = Width - Tema.Px(this, Tema.Bosluk.S);
            for (var satir = ilk; satir < _satirSayisi && y < Height; satir++, y += satirYuksekligi)
            {
                TextRenderer.DrawText(g, (satir + 1).ToString(), Tema.Kod, new Rectangle(0, y, sag, satirYuksekligi),
                    Tema.Soluk, TextFormatFlags.Right | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
        }

        /// <summary>Numaraların üzerinde tekerlek çevrilince kod kaysın.</summary>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEWHEEL && _metin.IsHandleCreated)
            {
                KodKutusuMetni.SendMessage(_metin.Handle, m.Msg, m.WParam, m.LParam);
                return;
            }
            base.WndProc(ref m);
        }
    }
}

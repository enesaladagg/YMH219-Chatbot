namespace Chatbot.UI.Controls;

/// <summary>
/// Temaya uyan açılır kutu. Standart ComboBox düz (Flat) stilde bile kenarlığını, ok butonunu ve
/// seçili öğe alanını sistem renkleriyle (koyu temada beyaz) çizer. Bu sınıf öğeleri kendisi çizer
/// (OwnerDraw) ve Windows çizimi bitirdikten sonra kenarlığı ve oku tema renkleriyle yeniden çizer.
/// </summary>
internal sealed class TemaKutusu : ComboBox
{
    private const int WM_PAINT = 0x000F;
    private const int WM_PRINTCLIENT = 0x0318;
    private const string OkSimgesi = ""; // Segoe MDL2 "aşağı ok"

    private static readonly Font OkYaziTipi = new("Segoe MDL2 Assets", 7.5F);

    public TemaKutusu()
    {
        FlatStyle = FlatStyle.Flat;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = Tema.Px(this, 24);
        // Kenar rengi odağa göre değiştiği için yeniden çizdirilir.
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
        DropDownClosed += (_, _) => Invalidate();
    }

    /// <summary>
    /// İsteğe bağlı: açılır listede öğenin yanında soluk renkte gösterilecek açıklama
    /// (ör. adresin yanında "Groq"). Kutunun kendisinde yalnızca öğenin metni görünür.
    /// </summary>
    public Func<object, string?>? Aciklama { get; set; }

    /// <summary>
    /// İsteğe bağlı: öğenin sağında küçük, yuvarlak bir rozet içinde gösterilecek kısa bilgi (ör. model için "3.1B").
    /// Hem açılır listede hem de kutunun kendisinde çizilir.
    /// </summary>
    public Func<object, string?>? Rozet { get; set; }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count || Items[e.Index] is not { } item) return;
        // Listede seçili satır vurgu rengiyle; kapalı kutudaki (ComboBoxEdit) metin normal zeminde çizilir.
        var vurgulu = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using (var zemin = new SolidBrush(vurgulu ? Tema.Vurgu : BackColor)) e.Graphics.FillRectangle(zemin, e.Bounds);

        var yazi = vurgulu ? Tema.VurguYazi : Enabled ? ForeColor : Tema.Soluk;
        var bicim = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        var alan = Rectangle.Inflate(e.Bounds, -Tema.Px(this, 3), 0);
        if (Rozet?.Invoke(item) is { Length: > 0 } rozet) alan.Width -= RozetCiz(e.Graphics, rozet, alan, vurgulu) + Tema.Px(this, 6);
        var aciklama = (e.State & DrawItemState.ComboBoxEdit) == 0 ? Aciklama?.Invoke(item) : null;
        if (aciklama is null)
        {
            TextRenderer.DrawText(e.Graphics, GetItemText(item), Font, alan, yazi, bicim);
            return;
        }

        // Açıklamalı satır: solda açıklama, sağda öğe metni (soluk).
        var solGenislik = Math.Min(alan.Width / 2, Tema.Px(this, 170));
        TextRenderer.DrawText(e.Graphics, aciklama, Font, alan with { Width = solGenislik }, yazi, bicim);
        TextRenderer.DrawText(e.Graphics, GetItemText(item), Font,
            alan with { X = alan.X + solGenislik, Width = alan.Width - solGenislik }, vurgulu ? Tema.VurguYazi : Tema.Soluk, bicim);
    }

    /// <summary>Rozeti satırın sağ kenarına çizer ve kapladığı genişliği döndürür.</summary>
    private int RozetCiz(Graphics g, string rozet, Rectangle satir, bool vurgulu)
    {
        var yazi = TextRenderer.MeasureText(g, rozet, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding);
        var genislik = yazi.Width + Tema.Px(this, 12);
        var yukseklik = Math.Min(satir.Height - 2, yazi.Height + Tema.Px(this, 4));
        var alan = new RectangleF(satir.Right - genislik, satir.Y + (satir.Height - yukseklik) / 2f, genislik, yukseklik);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var yol = Tema.Yuvarlak(alan, yukseklik / 2f))
        using (var firca = new SolidBrush(vurgulu ? Animasyonlar.Yumusatma.Saydamlastir(Color.White, 0.25) : Tema.VurguZemin))
            g.FillPath(firca, yol);
        TextRenderer.DrawText(g, rozet, Tema.CokKucuk, Rectangle.Round(alan), vurgulu ? Tema.VurguYazi : Tema.Vurgu,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        return genislik;
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == WM_PAINT)
        {
            using var g = Graphics.FromHwnd(Handle);
            UstunuCiz(g);
        }
        else if (m.Msg == WM_PRINTCLIENT && m.WParam != IntPtr.Zero)
        {
            // DrawToBitmap (ekran görüntüsü) bu mesajı kullanır; aynı çizim oraya da yapılır.
            using var g = Graphics.FromHdc(m.WParam);
            UstunuCiz(g);
        }
    }

    private void UstunuCiz(Graphics g)
    {
        var okGenisligi = SystemInformation.VerticalScrollBarWidth + Tema.Px(this, 2);
        var ok = new Rectangle(Width - okGenisligi - 1, 1, okGenisligi, Height - 2);

        // Ok butonunun sistem rengindeki zeminini kutunun zeminiyle örtüp yerine sade bir ok çiziyoruz.
        using (var zemin = new SolidBrush(BackColor)) g.FillRectangle(zemin, ok);
        TextRenderer.DrawText(g, OkSimgesi, OkYaziTipi, ok, Enabled ? Tema.Soluk : Tema.Cizgi,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Dış kenarlık tema çizgisi rengiyle, hemen içindeki sistem kenarlığı zemin rengiyle örtülür.
        using var ic = new Pen(BackColor);
        g.DrawRectangle(ic, 1, 1, Width - 3, Height - 3);
        using var kenar = new Pen(Focused || DroppedDown ? Tema.Vurgu : Tema.Cizgi);
        g.DrawRectangle(kenar, 0, 0, Width - 1, Height - 1);
    }
}

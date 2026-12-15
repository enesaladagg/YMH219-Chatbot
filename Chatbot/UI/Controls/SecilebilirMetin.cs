using System.Runtime.InteropServices;

namespace Chatbot.UI.Controls;

/// <summary>
/// Balonların içindeki metin. Etiket (Label) yerine salt okunur, kenarlıksız bir TextBox
/// kullanılır; böylece kullanıcı metni fareyle seçip kopyalayabilir (Ctrl+C, sağ tık menüsü).
/// </summary>
internal sealed class SecilebilirMetin : TextBox
{
    private const int WM_MOUSEWHEEL = 0x020A;
    private const int EM_SETMARGINS = 0x00D3;
    private const int EC_LEFTMARGIN = 0x1;
    private const int EC_RIGHTMARGIN = 0x2;

    public SecilebilirMetin()
    {
        Multiline = true;
        ReadOnly = true;
        WordWrap = true;
        BorderStyle = BorderStyle.None;
        ScrollBars = ScrollBars.None;
        TabStop = false;
        Cursor = Cursors.IBeam;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // TextBox'ın varsayılan sol/sağ iç boşluğunu sıfırla; metin balon başlığıyla aynı hizada başlasın.
        SendMessage(Handle, EM_SETMARGINS, (IntPtr)(EC_LEFTMARGIN | EC_RIGHTMARGIN), IntPtr.Zero);
    }

    /// <summary>Metnin kontrolün o anki genişliğine göre kaç satıra sarıldığı.</summary>
    public int SatirSayisi => TextLength == 0 ? 1 : GetLineFromCharIndex(TextLength) + 1;

    protected override void WndProc(ref Message m)
    {
        // Fare tekerleği metin kutusunun üzerindeyken TextBox mesajı yutar ve sohbet kaymaz.
        // Bu yüzden mesajı, kaydırılabilen ilk üst kontrole (sohbet paneline) iletiyoruz.
        if (m.Msg == WM_MOUSEWHEEL && KaydirilabilirUst() is { } hedef)
        {
            SendMessage(hedef.Handle, m.Msg, m.WParam, m.LParam);
            return;
        }
        base.WndProc(ref m);
    }

    private ScrollableControl? KaydirilabilirUst()
    {
        for (var ust = Parent; ust != null; ust = ust.Parent)
        {
            if (ust is ScrollableControl { AutoScroll: true } kaydirilabilir)
                return kaydirilabilir;
        }
        return null;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}

namespace Chatbot.UI.Controls;

/// <summary>
/// Mesaj balonlarındaki küçük butonların ortak ipucu (tooltip) nesnesi. Her balon için ayrı bir ToolTip
/// oluşturmak yerine tek bir nesne paylaşılır; ipucu metni kontrol başına ayrı tutulur.
/// </summary>
internal static class Ipucu
{
    // Her arayüz iş parçacığının kendi ToolTip nesnesi olur (WinForms nesneleri tek iş parçacığına aittir; testler paralel çalışır).
    [ThreadStatic] private static ToolTip? _ortak;

    private static ToolTip Ortak => _ortak ??= new ToolTip { InitialDelay = 400, ReshowDelay = 100, AutoPopDelay = 15000 };

    /// <summary>Kontrolün ipucunu ayarlar; ekran okuyucu için erişilebilir adı boşsa onu da doldurur.</summary>
    public static void Ayarla(Control kontrol, string metin)
    {
        Ortak.SetToolTip(kontrol, metin);
        if (string.IsNullOrEmpty(kontrol.AccessibleName)) kontrol.AccessibleName = metin.Split('\n')[0];
    }

    /// <summary>Kontrolün ipucu metni (testler için).</summary>
    public static string Metin(Control kontrol) => Ortak.GetToolTip(kontrol) ?? "";

    /// <summary>İpucunu hemen, kontrolün altında gösterir (klavyeyle veya tıklanarak açılan "ayrıntılar" için).</summary>
    public static void Goster(Control kontrol, string metin, int sureMs = 8000)
    {
        if (!kontrol.IsHandleCreated || !kontrol.Visible) return;
        Ortak.Show(metin, kontrol, 0, kontrol.Height + Tema.Px(kontrol, 4), sureMs);
    }
}

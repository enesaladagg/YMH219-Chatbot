using Microsoft.Win32;

namespace Chatbot.Services;

/// <summary>
/// Windows'un uygulama teması ayarını okur (Ayarlar → Kişiselleştirme → Renkler → "Varsayılan uygulama modu").
/// Ayar kayıt defterinde HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize altındaki
/// AppsUseLightTheme değeridir: 0 → koyu, 1 → açık. Değer yoksa (eski Windows) açık kabul edilir.
/// </summary>
public static class SistemTemasi
{
    public const string AnahtarYolu = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public const string DegerAdi = "AppsUseLightTheme";

    /// <summary>Windows şu an koyu uygulama modunda mı?</summary>
    public static bool KoyuMu()
    {
        try
        {
            using var anahtar = Registry.CurrentUser.OpenSubKey(AnahtarYolu);
            return DegerdenKoyuMu(anahtar?.GetValue(DegerAdi));
        }
        catch (Exception hata) when (hata is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    /// <summary>Kayıt defterindeki değeri yorumlar: yalnızca 0 (DWORD) koyu demektir.</summary>
    public static bool DegerdenKoyuMu(object? deger) => deger is int sayi && sayi == 0;
}

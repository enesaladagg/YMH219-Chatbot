namespace Chatbot.UI.Controls;

/// <summary>Sohbet panelindeki bir öğenin yatay hizası.</summary>
internal enum OgeHizasi
{
    /// <summary>Asistan ve hata balonları.</summary>
    Sol,

    /// <summary>Kullanıcı balonları.</summary>
    Sag,

    /// <summary>Sistem bilgisi (komut çıktıları).</summary>
    Orta
}

/// <summary>
/// Sohbet panelinde alt alta dizilen her öğenin (mesaj balonu, "yazıyor" göstergesi...)
/// ortak sözleşmesi. Panel öğeleri tanımadan yalnızca bu arayüz üzerinden yerleştirir.
/// </summary>
internal interface ISohbetOgesi
{
    OgeHizasi Hiza { get; }

    /// <summary>Öğe, verilen en büyük genişliği aşmayacak şekilde kendi boyutunu hesaplar.</summary>
    void Boyutla(int enFazlaGenislik);

    /// <summary>Öğeyi kısa bir kayarak-belirme animasyonuyla gösterir (bkz. <see cref="GirisAnimasyonu"/>).</summary>
    void GirisOynat();
}

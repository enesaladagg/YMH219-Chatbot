namespace Chatbot.UI.Controls;

/// <summary>
/// Sohbet panelinde alt alta dizilen her öğenin (mesaj balonu, "yazıyor" göstergesi...)
/// ortak sözleşmesi. Panel öğeleri tanımadan yalnızca bu arayüz üzerinden yerleştirir.
/// </summary>
internal interface ISohbetOgesi
{
    /// <summary>true ise öğe sağa (kullanıcı tarafı), değilse sola yaslanır.</summary>
    bool SagaYasli { get; }

    /// <summary>Öğe, verilen en büyük genişliği aşmayacak şekilde kendi boyutunu hesaplar.</summary>
    void Boyutla(int enFazlaGenislik);
}

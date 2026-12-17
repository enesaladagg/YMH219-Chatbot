namespace Chatbot.Models;

/// <summary>
/// Botun rolü: adı, kısa açıklaması ve modele gönderilecek sistem talimatı.
/// Hazır roller PersonaKatalogu'ndadır.
/// </summary>
/// <param name="Simge">Metin ortamları için kısa simge (emoji; ör. ToString). Arayüz bunu çizmez; her role tek renkli bir
/// Fluent simgesi eşler (bkz. UI.SecimOgeleri.PersonaSimgesi). Boş olabilir.</param>
public sealed record Persona(string Id, string Ad, string Aciklama, string SistemTalimati, string Simge = "")
{
    public string GorunenAd => Simge.Length > 0 ? $"{Simge} {Ad}" : Ad;

    /// <summary>ComboBox gibi denetimler ToString'i gösterdiği için okunabilir ad döndürülür.</summary>
    public override string ToString() => GorunenAd;
}

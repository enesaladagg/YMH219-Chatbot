namespace Chatbot.Models;

/// <summary>Bir mesajı kimin yazdığını belirtir. LLM servisleri bu üç rolü bekler.</summary>
public enum MesajRolu
{
    Sistem,
    Kullanici,
    Asistan
}

public static class MesajRoluUzantilari
{
    /// <summary>Servislerin JSON'da beklediği rol adı ("system", "user", "assistant").</summary>
    public static string ApiAdi(this MesajRolu rol) => rol switch
    {
        MesajRolu.Sistem => "system",
        MesajRolu.Kullanici => "user",
        MesajRolu.Asistan => "assistant",
        _ => throw new ArgumentOutOfRangeException(nameof(rol), rol, null)
    };

    public static MesajRolu ApiAdindanCoz(string ad) => ad switch
    {
        "system" => MesajRolu.Sistem,
        "user" => MesajRolu.Kullanici,
        "assistant" => MesajRolu.Asistan,
        _ => throw new ArgumentException($"Bilinmeyen rol: {ad}", nameof(ad))
    };
}

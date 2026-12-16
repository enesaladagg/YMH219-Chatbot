namespace Chatbot.Models;

/// <summary>Sohbetin hangi LLM servisiyle yapılacağı.</summary>
public enum SaglayiciTuru
{
    /// <summary>Bilgisayarda çalışan Ollama sunucusu.</summary>
    Ollama,

    /// <summary>OpenAI uyumlu bir bulut API'si.</summary>
    Bulut
}

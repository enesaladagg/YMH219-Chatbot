namespace Chatbot.Models;

/// <summary>Sağlayıcıya gönderilen tek bir istek: hangi model, hangi mesajlar, hangi ayarlar.</summary>
public sealed record SohbetIstegi(string Model, IReadOnlyList<Mesaj> Mesajlar, double Sicaklik = 0.7);

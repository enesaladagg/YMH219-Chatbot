using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Chatbot.Services;

namespace Chatbot.Tests;

/// <summary>
/// "localhost" adresine bağlanırken IPv6 (::1) denemesinin beklenmediğini doğrular. Gerçek Ollama gibi yalnızca
/// IPv4'te (127.0.0.1) dinleyen küçük bir sahte HTTP sunucusu açılır; istek hızlıca yanıtlanmalıdır.
/// </summary>
public class LocalhostBaglantiTestleri
{
    [Fact]
    public async Task YalnizcaIpv4DinleyenSunucuya_LocalhostIleHizliBaglanir()
    {
        var dinleyici = new TcpListener(IPAddress.Loopback, 0);
        dinleyici.Start();
        var port = ((IPEndPoint)dinleyici.LocalEndpoint).Port;
        var sunucu = Task.Run(async () =>
        {
            using var istemci = await dinleyici.AcceptTcpClientAsync();
            using var akis = istemci.GetStream();
            var tampon = new byte[4096];
            _ = await akis.ReadAsync(tampon);
            var govde = """{"version":"9.9.9"}""";
            var yanit = $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {govde.Length}\r\nConnection: close\r\n\r\n{govde}";
            await akis.WriteAsync(Encoding.ASCII.GetBytes(yanit));
        });

        try
        {
            using var saglayici = new OllamaSaglayici($"http://localhost:{port}", TimeSpan.FromSeconds(10));
            var sure = Stopwatch.StartNew();
            var surum = await saglayici.SurumAlAsync();

            Assert.Equal("9.9.9", surum);
            Assert.True(sure.Elapsed < TimeSpan.FromSeconds(1), $"Bağlantı {sure.ElapsedMilliseconds} ms sürdü; IPv6 denemesi bekleniyor olabilir.");
            await sunucu;
        }
        finally
        {
            dinleyici.Stop();
        }
    }
}

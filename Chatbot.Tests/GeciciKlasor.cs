using Chatbot.Services;

namespace Chatbot.Tests;

/// <summary>Her test için ayrı, test bitince silinen geçici klasör. Gerçek %AppData% verisine dokunulmaz.</summary>
internal sealed class GeciciKlasor : IDisposable
{
    public GeciciKlasor()
    {
        Yol = Path.Combine(Path.GetTempPath(), "ymh219-chatbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Yol);
        Klasor = new UygulamaKlasoru(Yol);
    }

    public string Yol { get; }
    public UygulamaKlasoru Klasor { get; }

    /// <summary>Klasördeki (alt klasörler dahil) tüm dosyaların adları.</summary>
    public string[] TumDosyalar() =>
        Directory.GetFiles(Yol, "*", SearchOption.AllDirectories).Select(Path.GetFileName).ToArray()!;

    public void Dispose()
    {
        try { Directory.Delete(Yol, recursive: true); }
        catch (IOException) { }
    }
}

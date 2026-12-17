namespace Chatbot.Models;

/// <summary>
/// Bir modelin teknik bilgileri (Ollama /api/show ve /api/tags yanıtlarından). Bilinmeyen alanlar null kalır.
/// </summary>
/// <param name="Ad">Model adı, ör. "qwen2.5:3b".</param>
/// <param name="Aile">Model ailesi, ör. "qwen2".</param>
/// <param name="ParametreBoyutu">Parametre sayısı, ör. "3.1B" (3,1 milyar).</param>
/// <param name="Nicemleme">Ağırlıkların sıkıştırma biçimi (quantization), ör. "Q4_K_M".</param>
/// <param name="BaglamUzunlugu">Modelin bir seferde görebileceği en fazla token sayısı.</param>
/// <param name="DosyaBoyutu">Modelin diskteki boyutu (bayt).</param>
public sealed record ModelAyrintisi(
    string Ad,
    string? Aile = null,
    string? ParametreBoyutu = null,
    string? Nicemleme = null,
    int? BaglamUzunlugu = null,
    long? DosyaBoyutu = null)
{
    /// <summary>"qwen2.5:3b · Qwen2 · 3.1B parametre · Q4_K_M" gibi tek satırlık açıklama.</summary>
    public string Ozet()
    {
        var parcalar = new List<string> { Ad };
        if (!string.IsNullOrWhiteSpace(Aile)) parcalar.Add(char.ToUpperInvariant(Aile[0]) + Aile[1..]);
        if (!string.IsNullOrWhiteSpace(ParametreBoyutu)) parcalar.Add($"{ParametreBoyutu} parametre");
        if (!string.IsNullOrWhiteSpace(Nicemleme)) parcalar.Add(Nicemleme);
        return string.Join(" · ", parcalar);
    }
}

/// <summary>
/// Ollama'da o an belleğe yüklenmiş (çalışmaya hazır) bir model (/api/ps). Boyut, modelin bellekte
/// kapladığı yerdir; bunun ne kadarının ekran kartı belleğinde (VRAM) olduğu ayrıca bildirilir.
/// </summary>
public sealed record YukluModel(string Ad, long Boyut, long VramBoyutu)
{
    /// <summary>Modelin ekran kartında (GPU) duran yüzdesi: 100 → tamamen GPU, 0 → tamamen işlemci (CPU).</summary>
    public int GpuYuzdesi => Boyut <= 0 ? 0 : (int)Math.Round(100.0 * Math.Clamp(VramBoyutu, 0, Boyut) / Boyut);

    /// <summary>"GPU %100 · 2,0 GB VRAM", "CPU · 2,0 GB RAM" veya "GPU %60 / CPU %40".</summary>
    public string CalistigiYer => GpuYuzdesi switch
    {
        >= 100 => $"GPU %100 · {Bicim.Boyut(VramBoyutu)} VRAM",
        <= 0 => $"CPU · {Bicim.Boyut(Boyut)} RAM",
        var gpu => $"GPU %{gpu} / CPU %{100 - gpu}"
    };
}

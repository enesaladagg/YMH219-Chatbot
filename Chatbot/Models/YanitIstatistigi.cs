using System.Globalization;
using System.Text.Json.Serialization;

namespace Chatbot.Models;

/// <summary>
/// Bir yanıtın ölçümleri: hangi model, kaç token, ne kadar sürdü. Ollama bu sayıları her yanıtın sonunda
/// kendisi bildirir (eval_count, eval_duration...); bulut servisleri yalnızca token sayısını ("usage") verebilir.
/// Bilinmeyen değerler null kalır. Arayüz bunu balonun altında "qwen2.5:3b · 142 token · 38 token/sn · 3,7 sn"
/// biçiminde gösterir; böylece yanıtın gerçekten bir modelden geldiği ve ne kadar hızlı üretildiği görülür.
/// </summary>
public sealed record YanitIstatistigi
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Yanıtı üreten model (ör. "qwen2.5:3b").</summary>
    public string Model { get; init; } = "";

    /// <summary>İstek gönderildiğinden yanıtın son parçasına kadar geçen süre (kullanıcının beklediği süre).</summary>
    public TimeSpan ToplamSure { get; init; }

    /// <summary>Modelin ürettiği token sayısı (Ollama: eval_count, OpenAI: completion_tokens).</summary>
    public int? TokenSayisi { get; init; }

    /// <summary>Modelin yalnızca token üretmek için harcadığı süre (Ollama: eval_duration).</summary>
    public TimeSpan? UretimSuresi { get; init; }

    /// <summary>Modelin belleğe yüklenme süresi (Ollama: load_duration). İlk istekte birkaç saniye olabilir.</summary>
    public TimeSpan? YuklemeSuresi { get; init; }

    /// <summary>Modele gönderilen metnin token sayısı (Ollama: prompt_eval_count, OpenAI: prompt_tokens).</summary>
    public int? IstemTokenSayisi { get; init; }

    /// <summary>
    /// Saniyedeki token sayısı. Varsa yalnızca üretim süresine, yoksa toplam süreye bölünür.
    /// Token sayısı bilinmiyorsa veya süre sıfırsa null.
    /// </summary>
    [JsonIgnore]
    public double? TokenHizi
    {
        get
        {
            if (TokenSayisi is not > 0) return null;
            var sure = UretimSuresi is { TotalSeconds: > 0 } uretim ? uretim : ToplamSure;
            return sure.TotalSeconds > 0 ? TokenSayisi.Value / sure.TotalSeconds : null;
        }
    }

    /// <summary>
    /// Tek satırlık özet: "qwen2.5:3b · 142 token · 38 token/sn · 3,7 sn". Model ilk kez yükleniyorsa
    /// (yükleme 1 saniyeden uzunsa) sonuna "model yüklemesi 5,3 sn" eklenir.
    /// </summary>
    public string Ozet()
    {
        var parcalar = new List<string>();
        if (!string.IsNullOrWhiteSpace(Model)) parcalar.Add(Model);
        if (TokenSayisi is { } token) parcalar.Add($"{token} token");
        if (TokenHizi is { } hiz) parcalar.Add(HizMetni(hiz));
        parcalar.Add(SureMetni(ToplamSure));
        if (YuklemeSuresi is { TotalSeconds: >= 1 } yukleme) parcalar.Add($"model yüklemesi {SureMetni(yukleme)}");
        return string.Join(" · ", parcalar);
    }

    /// <summary>
    /// Balonun altındaki saat yanına sığan tek ölçüm: hız biliniyorsa "38 token/sn", bilinmiyorsa toplam süre ("3,7 sn").
    /// Ayrıntıların tamamı <see cref="Ayrinti"/>'dadır.
    /// </summary>
    public string KisaOzet() => TokenHizi is { } hiz ? HizMetni(hiz) : SureMetni(ToplamSure);

    /// <summary>
    /// Ölçümlerin tamamı, her biri ayrı satırda ve hiçbiri kısaltılmadan (balonun "i" simgesinin ipucu):
    /// <code>
    /// Model: qwen2.5:3b
    /// Üretilen: 142 token
    /// Hız: 38 token/sn
    /// Toplam süre: 3,7 sn
    /// Model yüklemesi: 5,3 sn
    /// </code>
    /// Bilinmeyen değerlerin satırı hiç yazılmaz.
    /// </summary>
    public string Ayrinti()
    {
        var satirlar = new List<string>();
        if (!string.IsNullOrWhiteSpace(Model)) satirlar.Add($"Model: {Model}");
        if (TokenSayisi is { } token)
            satirlar.Add(IstemTokenSayisi is { } istem ? $"Üretilen: {token} token (istem: {istem} token)" : $"Üretilen: {token} token");
        if (TokenHizi is { } hiz) satirlar.Add($"Hız: {HizMetni(hiz)}");
        satirlar.Add($"Toplam süre: {SureMetni(ToplamSure)}");
        if (YuklemeSuresi is { TotalMilliseconds: > 0 } yukleme) satirlar.Add($"Model yüklemesi: {SureMetni(yukleme)}");
        return string.Join("\n", satirlar);
    }

    /// <summary>"38 token/sn"; 10'dan küçük hızlar bir ondalıkla ("7,5 token/sn").</summary>
    public static string HizMetni(double hiz) => $"{hiz.ToString(hiz >= 10 ? "0" : "0.0", Turkce)} token/sn";

    /// <summary>Kısa süre yazısı: 1 saniyeden kısa ise "850 ms", değilse "3,7 sn".</summary>
    public static string SureMetni(TimeSpan sure) => sure.TotalSeconds < 1
        ? $"{Math.Max(0, (int)Math.Round(sure.TotalMilliseconds))} ms"
        : $"{sure.TotalSeconds.ToString("0.0", Turkce)} sn";
}

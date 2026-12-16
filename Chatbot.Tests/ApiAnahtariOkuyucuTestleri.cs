using Chatbot.Services;

namespace Chatbot.Tests;

/// <summary>Gerçek ortam değişkenine ve %AppData%'ya dokunmadan, geçici klasörlerle çalışır.</summary>
public sealed class ApiAnahtariOkuyucuTestleri : IDisposable
{
    private readonly string _kok = Path.Combine(Path.GetTempPath(), "ymh219-anahtar-" + Guid.NewGuid().ToString("N"));
    private readonly string _exe;
    private readonly string _appData;

    public ApiAnahtariOkuyucuTestleri()
    {
        _exe = Path.Combine(_kok, "exe");
        _appData = Path.Combine(_kok, "appdata", "YMH219-Chatbot");
        Directory.CreateDirectory(_exe);
    }

    public void Dispose()
    {
        if (Directory.Exists(_kok)) Directory.Delete(_kok, recursive: true);
    }

    private static Func<string, string?> Ortam(string? deger)
        => ad => ad == ApiAnahtariOkuyucu.OrtamDegiskeni ? deger : null;

    private static void DosyaYaz(string klasor, string icerik)
    {
        Directory.CreateDirectory(klasor);
        File.WriteAllText(Path.Combine(klasor, ApiAnahtariOkuyucu.DosyaAdi), icerik);
    }

    private ApiAnahtari? Bul(string? ortam = null) => ApiAnahtariOkuyucu.Bul(Ortam(ortam), _exe, _appData);

    [Fact]
    public void HicbirYerdeYoksa_Null()
    {
        Assert.Null(Bul());
    }

    [Fact]
    public void Oncelik_OrtamDegiskeni_ExeKlasoru_AppData()
    {
        DosyaYaz(_exe, """{"apiKey":"exe-anahtari"}""");
        DosyaYaz(_appData, """{"apiKey":"appdata-anahtari"}""");

        var ortamdan = Bul("  ortam-anahtari ");
        Assert.Equal("ortam-anahtari", ortamdan!.Anahtar);
        Assert.Contains(ApiAnahtariOkuyucu.OrtamDegiskeni, ortamdan.Kaynak);

        var exeden = Bul();
        Assert.Equal("exe-anahtari", exeden!.Anahtar);
        Assert.Contains("uygulama klasörü", exeden.Kaynak);

        File.Delete(Path.Combine(_exe, ApiAnahtariOkuyucu.DosyaAdi));
        var appDatadan = Bul();
        Assert.Equal("appdata-anahtari", appDatadan!.Anahtar);
        Assert.Contains("AppData", appDatadan.Kaynak);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(ApiAnahtariOkuyucu.OrnekDeger)]
    public void BosVeyaOrnekOrtamDegeri_AtlanirSonrakiKaynagaGecilir(string ortam)
    {
        DosyaYaz(_appData, """{"apiKey":"appdata-anahtari"}""");
        Assert.Equal("appdata-anahtari", Bul(ortam)!.Anahtar);
    }

    [Theory]
    [InlineData("{bozuk json")]
    [InlineData("""{"apiKey":""}""")]
    [InlineData("""{"baskaAlan":"x"}""")]
    [InlineData("""{"apiKey":"BURAYA_ANAHTARINIZI_YAZIN"}""")]
    [InlineData("")]
    public void BozukVeyaBosExeDosyasi_AtlanirAppDataOkunur(string icerik)
    {
        DosyaYaz(_exe, icerik);
        DosyaYaz(_appData, """{"apiKey":"appdata-anahtari"}""");
        Assert.Equal("appdata-anahtari", Bul()!.Anahtar);
    }

    [Fact]
    public void Kaydet_AppDataKlasorunuOlusturur_VeGeriOkunur()
    {
        Assert.False(Directory.Exists(_appData));

        var yol = ApiAnahtariOkuyucu.Kaydet("  gsk_kaydedilen_anahtar_9f2c ", _appData);

        Assert.Equal(Path.Combine(_appData, ApiAnahtariOkuyucu.DosyaAdi), yol);
        Assert.Contains("\"apiKey\"", File.ReadAllText(yol));
        var bulunan = Bul();
        Assert.Equal("gsk_kaydedilen_anahtar_9f2c", bulunan!.Anahtar);
        Assert.Contains("AppData", bulunan.Kaynak);
    }

    [Fact]
    public void Kaydet_VarOlanAnahtarinUzerineYazar()
    {
        ApiAnahtariOkuyucu.Kaydet("eski-anahtar", _appData);
        ApiAnahtariOkuyucu.Kaydet("yeni-anahtar", _appData);
        Assert.Equal("yeni-anahtar", Bul()!.Anahtar);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Kaydet_BosAnahtar_ArgumentException(string anahtar)
    {
        Assert.Throws<ArgumentException>(() => ApiAnahtariOkuyucu.Kaydet(anahtar, _appData));
        Assert.False(File.Exists(Path.Combine(_appData, ApiAnahtariOkuyucu.DosyaAdi)));
    }

    [Fact]
    public void Sil_KayitliAnahtariKaldirir()
    {
        ApiAnahtariOkuyucu.Kaydet("anahtar", _appData);
        Assert.True(ApiAnahtariOkuyucu.Sil(_appData));
        Assert.Null(Bul());
        Assert.False(ApiAnahtariOkuyucu.Sil(_appData));
    }

    [Theory]
    [InlineData("gsk_abcdefghijklmnop9f2c", "gsk_…9f2c")]
    [InlineData("sk-proj-1234567890ABCDEF", "sk-p…CDEF")]
    [InlineData("kisa1234", "…34")]
    [InlineData("a", "…a")]
    [InlineData("", "(yok)")]
    [InlineData(null, "(yok)")]
    public void Maskele_AnahtarinCoguGizlenir(string? anahtar, string beklenen)
    {
        Assert.Equal(beklenen, ApiAnahtariOkuyucu.Maskele(anahtar));
    }

    [Fact]
    public void Kayit_ToStringAnahtariAcikGostermez()
    {
        var kayit = new ApiAnahtari("gsk_cok_gizli_anahtar_9f2c", "test");
        Assert.DoesNotContain("cok_gizli", kayit.ToString());
        Assert.Contains("gsk_…9f2c", kayit.ToString());
    }
}

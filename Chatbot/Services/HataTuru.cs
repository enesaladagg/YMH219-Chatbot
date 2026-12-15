namespace Chatbot.Services;

/// <summary>Kullanıcıya gösterilecek mesajı seçmek için hata sınıflandırması.</summary>
public enum HataTuru
{
    BaglantiYok,
    ZamanAsimi,
    ModelBulunamadi,
    YetkisizAnahtar,
    IstekSiniri,
    SunucuHatasi,
    GecersizYanit,
    Iptal
}

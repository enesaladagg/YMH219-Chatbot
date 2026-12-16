namespace Chatbot.Services;

/// <summary>İçe aktarılmak istenen sohbet dosyası okunamadığında veya geçersiz olduğunda fırlatılır.</summary>
public sealed class SohbetDosyasiHatasi : Exception
{
    public SohbetDosyasiHatasi(string mesaj, Exception? ic = null) : base(mesaj, ic)
    {
    }
}

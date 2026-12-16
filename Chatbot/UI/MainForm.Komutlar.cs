using System.Globalization;
using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.UI;

/// <summary>
/// "/" ile başlayan komutların çalıştırılması. Ayrıştırma KomutIsleyici'dedir (arayüzden bağımsız,
/// test edilebilir); burada yalnızca sonucun türüne göre ilgili iş yapılır. Komut çıktıları sohbet
/// geçmişine girmeyen gri "sistem bilgisi" balonlarıyla gösterilir.
/// </summary>
public sealed partial class MainForm
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    private async Task KomutuCalistirAsync(KomutSonucu komut)
    {
        switch (komut.Tur)
        {
            case KomutTuru.Yardim:
            case KomutTuru.RolListele:
            case KomutTuru.Hata:
                _sohbet.BilgiEkle(komut.Mesaj);
                break;

            case KomutTuru.Temizle:
                SohbetiTemizle();
                break;

            case KomutTuru.Yeni:
                YeniSohbet();
                break;

            case KomutTuru.Kaydet:
                ElleKaydet();
                break;

            case KomutTuru.DisaAktar:
                if (_servis.Gecmis.Count == 0) _sohbet.BilgiEkle("Dışa aktarılacak mesaj yok.");
                else SohbetiDisaAktar(_oturum.Guncel.Id, markdown: true);
                break;

            case KomutTuru.Tekrar:
                await YenidenUretAsync();
                break;

            case KomutTuru.ModelGoster:
                _sohbet.BilgiEkle($"Geçerli model: {ModelAdi()}\nKullanılabilir modeller: {ModelListesi()}");
                break;

            case KomutTuru.ModelDegistir:
                ModelDegistir(komut.Arguman);
                break;

            case KomutTuru.RolDegistir:
                RolDegistir(komut.Arguman);
                break;

            case KomutTuru.SicaklikGoster:
                _sohbet.BilgiEkle($"Sıcaklık: {_servis.Sicaklik.ToString("0.0#", Turkce)} (0 = tutarlı, 2 = çok yaratıcı)");
                break;

            case KomutTuru.SicaklikDegistir when komut.Sayi is { } sicaklik:
                _servis.Sicaklik = sicaklik;
                _ayarlar.Sicaklik = sicaklik;
                AyarlariKaydet();
                _sohbet.BilgiEkle($"Sıcaklık {sicaklik.ToString("0.0#", Turkce)} olarak ayarlandı.");
                break;
        }
    }

    private string ModelAdi() => string.IsNullOrWhiteSpace(_servis.Model) ? "(seçilmedi)" : _servis.Model;

    private string ModelListesi() =>
        _modelKutusu.Items.Count == 0 ? "(liste boş; bağlantıyı denetleyin)" : string.Join(", ", _modelKutusu.Items.Cast<string>());

    /// <summary>"/model ad": ad listede varsa (büyük/küçük harf duyarsız) seçilir.</summary>
    private void ModelDegistir(string ad)
    {
        var bulunan = _modelKutusu.Items.Cast<string>()
            .FirstOrDefault(m => string.Equals(m, ad, StringComparison.OrdinalIgnoreCase));
        if (bulunan is null)
        {
            _sohbet.BilgiEkle($"\"{ad}\" adında bir model bulunamadı.\nKullanılabilir modeller: {ModelListesi()}");
            return;
        }
        _modelKutusu.SelectedItem = bulunan;
        _sohbet.BilgiEkle($"Model değiştirildi: {bulunan}");
    }

    /// <summary>"/rol kimlik": rol kutusunda ilgili rolü seçer; seçim olayı talimatı değiştirir.</summary>
    private void RolDegistir(string personaId)
    {
        var persona = _personaKutusu.Items.Cast<Persona>().FirstOrDefault(p => p.Id == personaId);
        if (persona is null) return;
        PersonaSec(persona.Id, kullaniciSecti: false);

        if (persona.Id == PersonaKatalogu.OzelId && string.IsNullOrWhiteSpace(persona.SistemTalimati))
            _sohbet.BilgiEkle("Özel rol seçildi ama talimatı boş. Talimatı Ayarlar (⚙) penceresinden yazabilirsiniz.");
        else
            _sohbet.BilgiEkle($"Rol değiştirildi: {persona.Ad}. {persona.Aciklama}");
    }
}

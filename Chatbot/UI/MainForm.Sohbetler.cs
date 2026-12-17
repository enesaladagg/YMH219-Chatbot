using System.Text;
using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI.Controls;
using Chatbot.UI.Dialogs;

namespace Chatbot.UI;

/// <summary>
/// Sol paneldeki sohbet işlemleri: yeni, aç, yeniden adlandır, dışa/içe aktar, sil, temizle ve
/// her yanıttan sonra otomatik kayıt. Kayıt ayrıntıları SohbetOturumu'ndadır.
/// Yanıt beklenirken bu işlemlerin hiçbiri yapılmaz (geçmiş değişmemeli).
/// </summary>
public sealed partial class MainForm
{
    private void YeniSohbet()
    {
        if (_bekliyor) return;
        OtomatikKaydet();
        _oturum.YeniBaslat();
        KodPaneliniKapat(kullanici: false);
        _sohbet.Temizle();
        _liste.SeciliId = null;
        KontrolleriGuncelle();
        _girdi.Kutu.Focus();
    }

    private void SohbetiAc(Guid id)
    {
        if (_bekliyor || id == _oturum.Guncel.Id) return;
        OtomatikKaydet();

        var sohbet = _oturum.Ac(id);
        if (sohbet is null)
        {
            _sohbet.BilgiEkle("Sohbet açılamadı: dosya bulunamadı veya bozuk.");
            SohbetListesiniYenile();
            return;
        }
        SohbetiEkranaGetir(sohbet);
    }

    /// <summary>Açılan (veya içe aktarılan) sohbetin balonlarını, rolünü ve modelini ekrana yansıtır.</summary>
    private void SohbetiEkranaGetir(Sohbet sohbet)
    {
        // Önceki sohbetin hata/bilgi balonları da gitsin diye panel tamamen temizlenip yeniden doldurulur.
        // Kod paneli kapanır; eski yanıtlardaki kodlar kartlarına tıklanınca açılır.
        KodPaneliniKapat(kullanici: false);
        _sohbet.Temizle();
        _sohbet.GecmisiEsitle(_servis.Gecmis, animasyonlu: false); // toplu yükleme: balonlar animasyonsuz gelir

        // Rol: kayıtlı talimat varsa servis onu zaten aldı; yoksa rolün kendi talimatı kullanılır.
        PersonaSec(sohbet.PersonaId ?? PersonaKatalogu.VarsayilanId, kullaniciSecti: false, talimatiDegistir: sohbet.SistemTalimati is null);

        if (!string.IsNullOrWhiteSpace(sohbet.Model) && sohbet.Model != _servis.Model)
        {
            var model = _modelKutusu.Items.Cast<string>().FirstOrDefault(m => m == sohbet.Model);
            if (model is not null)
                _modelKutusu.SelectedItem = model;
            else
                _sohbet.BilgiEkle($"Bu sohbet \"{sohbet.Model}\" modeliyle yapılmıştı; o model şu an listede yok, {ModelAdi()} kullanılacak.");
        }

        _liste.SeciliId = sohbet.Id;
        KontrolleriGuncelle();
        _girdi.Kutu.Focus();
    }

    /// <summary>Her tamamlanan yanıttan sonra çağrılır. Yazılamazsa sohbet alanında küçük bir uyarı çıkar.</summary>
    private void OtomatikKaydet()
    {
        if (_servis.Gecmis.Count == 0) return;
        if (!_oturum.Kaydet())
            _sohbet.BilgiEkle("Sohbet diske kaydedilemedi; uygulama klasörüne yazma izni olmayabilir.");
        SohbetListesiniYenile();
        _liste.SeciliId = _oturum.Guncel.Id;
    }

    private void ElleKaydet()
    {
        if (_servis.Gecmis.Count == 0)
        {
            _sohbet.BilgiEkle("Kaydedilecek mesaj yok.");
            return;
        }
        if (_oturum.Kaydet())
            Bildirim.Goster(this, $"Sohbet kaydedildi: {_oturum.Guncel.Baslik}");
        else
            _sohbet.BilgiEkle("Sohbet diske kaydedilemedi; uygulama klasörüne yazma izni olmayabilir.");
        SohbetListesiniYenile();
        _liste.SeciliId = _oturum.Guncel.Id;
    }

    /// <summary>Açık sohbetin mesajlarını (ve kayıtlı kopyasını) siler; onay istenir.</summary>
    private void SohbetiTemizle()
    {
        if (_bekliyor) return;
        if (_servis.Gecmis.Count > 0)
        {
            if (!OnayIste("Bu sohbetin tüm mesajları silinecek (kayıtlı kopyası da). Emin misiniz?", "Sohbeti temizle")) return;
            try
            {
                _oturum.Temizle();
            }
            catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
            {
                _sohbet.BilgiEkle($"Kayıtlı sohbet dosyası silinemedi: {hata.Message}");
            }
            SohbetListesiniYenile();
        }
        // Geçmişte bulunmayan hata ve bilgi balonlarını da kaldırır.
        KodPaneliniKapat(kullanici: false);
        _sohbet.Temizle();
        _liste.SeciliId = null;
        KontrolleriGuncelle();
        _girdi.Kutu.Focus();
    }

    private void SohbetiYenidenAdlandir(Guid id)
    {
        if (_bekliyor) return;
        var eski = _liste.Sohbetler.FirstOrDefault(o => o.Id == id)?.Baslik ?? _oturum.Guncel.Baslik;
        var yeni = MetinGirisFormu.Sor(this, "Sohbeti yeniden adlandır", "Yeni başlık:", eski);
        if (yeni is null || yeni == eski) return;

        if (!_oturum.YenidenAdlandir(id, yeni))
            _sohbet.BilgiEkle("Sohbetin adı değiştirilemedi (dosya bulunamadı veya yazılamadı).");
        SohbetListesiniYenile();
    }

    private void SohbetiSil(Guid id)
    {
        if (_bekliyor) return;
        var baslik = _liste.Sohbetler.FirstOrDefault(o => o.Id == id)?.Baslik ?? "Bu";
        if (!OnayIste($"\"{baslik}\" sohbeti kalıcı olarak silinecek. Emin misiniz?", "Sohbeti sil")) return;

        var acikOlan = id == _oturum.Guncel.Id;
        try
        {
            _oturum.Sil(id);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            _sohbet.BilgiEkle($"Sohbet silinemedi: {hata.Message}");
            return;
        }

        if (acikOlan)
        {
            KodPaneliniKapat(kullanici: false);
            _sohbet.Temizle();
            _liste.SeciliId = null;
        }
        SohbetListesiniYenile();
        KontrolleriGuncelle();
    }

    /// <summary>Sohbeti kullanıcının seçtiği dosyaya Markdown veya JSON olarak yazar.</summary>
    private void SohbetiDisaAktar(Guid id, bool markdown)
    {
        var sohbet = _oturum.Oku(id);
        if (sohbet is null || sohbet.Mesajlar.Count == 0)
        {
            _sohbet.BilgiEkle("Dışa aktarılacak mesaj yok.");
            return;
        }

        using var pencere = new SaveFileDialog
        {
            Title = markdown ? "Markdown olarak dışa aktar" : "JSON olarak dışa aktar",
            Filter = markdown ? "Markdown dosyası (*.md)|*.md" : "JSON dosyası (*.json)|*.json",
            FileName = $"sohbet_{GuvenliDosyaAdi(sohbet.Baslik)}{(markdown ? ".md" : ".json")}"
        };
        if (pencere.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            if (markdown)
                File.WriteAllText(pencere.FileName, SohbetAktarici.DisaAktarMarkdown(sohbet), new UTF8Encoding(false));
            else
                SohbetAktarici.DisaAktarJson(sohbet, pencere.FileName);
            Bildirim.Goster(this, $"Dışa aktarıldı: {Path.GetFileName(pencere.FileName)}");
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            _sohbet.BilgiEkle($"Dosya yazılamadı: {hata.Message}");
        }
    }

    private void SohbetIceAktar()
    {
        if (_bekliyor) return;
        using var pencere = new OpenFileDialog
        {
            Title = "Sohbet içe aktar",
            Filter = "Sohbet JSON dosyası (*.json)|*.json|Tüm dosyalar (*.*)|*.*"
        };
        if (pencere.ShowDialog(this) != DialogResult.OK) return;

        OtomatikKaydet();
        try
        {
            var sohbet = _oturum.IceAktar(pencere.FileName);
            SohbetiEkranaGetir(sohbet);
            Bildirim.Goster(this, $"İçe aktarıldı: {sohbet.Baslik}");
        }
        catch (SohbetDosyasiHatasi hata)
        {
            _sohbet.HataEkle(hata.Message, "Bu uygulamanın \"JSON olarak dışa aktar\" ile oluşturduğu bir dosya seçin.");
        }
        SohbetListesiniYenile();
    }

    /// <summary>
    /// Sol paneldeki listeyi diskten yeniden doldurur. Arama kutusunda bir şey yazılıysa yalnızca ona uyan
    /// sohbetler gösterilir; böylece kayıt, yeniden adlandırma ve silmeden sonra da arama korunur.
    /// </summary>
    private void SohbetListesiniYenile()
    {
        try
        {
            _liste.Doldur(_oturum.Ara(_liste.AramaMetni));
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            // Klasör okunamıyorsa liste boş kalır; sohbet etmeye engel değil.
        }
    }

    /// <summary>Ctrl+F: sol panel kapalıysa açılır ve arama kutusuna geçilir.</summary>
    private void AramayaGec()
    {
        _liste.Acik = true;
        _liste.AramayaOdaklan();
    }

    /// <summary>Dosya adında kullanılamayan karakterleri "_" yapar: "C# nedir?" → "C# nedir_".</summary>
    private static string GuvenliDosyaAdi(string baslik)
    {
        var gecersiz = Path.GetInvalidFileNameChars();
        var ad = new string(baslik.Select(c => gecersiz.Contains(c) ? '_' : c).ToArray()).Trim();
        return ad.Length == 0 ? "sohbet" : ad[..Math.Min(ad.Length, 60)];
    }
}

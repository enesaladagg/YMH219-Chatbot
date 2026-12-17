using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.UI;

/// <summary>Mesaj gönderme, yanıtın canlı (akışlı) gösterilmesi, durdurma ve yeniden üretme.</summary>
public sealed partial class MainForm
{
    // Akış parçaları çok sık gelebilir (saniyede onlarca). Her parçada ekranı yeniden çizmek
    // uzun yanıtlarda arayüzü yavaşlatır; bu yüzden gelen son metin burada bekletilir ve
    // zamanlayıcı saniyede en fazla 20 kez balona aktarır.
    private readonly System.Windows.Forms.Timer _akisZamanlayici = new() { Interval = 50 };
    private string? _bekleyenMetin;

    // Yalnızca o anki isteği iptal eder; form kapanışının belirteciyle birleştirilir (linked).
    private CancellationTokenSource? _istekIptal;
    private bool _bekliyor;

    /// <summary>Mesaj kutusundaki metni işler: önce komut mu diye bakılır, değilse modele gönderilir.</summary>
    private async Task GirdiyiIsleAsync()
    {
        var ham = _girdi.Kutu.Text;
        if (_bekliyor || string.IsNullOrWhiteSpace(ham)) return;

        var sonuc = KomutIsleyici.Coz(ham);
        if (sonuc.KomutMu)
        {
            _girdi.Kutu.Clear();
            await KomutuCalistirAsync(sonuc);
            return;
        }
        if (string.IsNullOrWhiteSpace(sonuc.Arguman)) return;
        await MesajGonderAsync(sonuc.Arguman, ham);
    }

    /// <param name="metin">Modele gönderilecek metin.</param>
    /// <param name="ham">Kutuya yazılan asıl metin; gönderim başarısız olursa kutuya geri konur.</param>
    private async Task MesajGonderAsync(string metin, string ham)
    {
        // Model seçili değilse (ör. açılışta Ollama kapalıydı) önce listeyi bir kez daha dene;
        // yine yoksa nedenini açıkça söyle. Metin kutuda kalır.
        if (string.IsNullOrWhiteSpace(_servis.Model))
        {
            await ModelleriYukleAsync();
            if (IsDisposed) return;
            if (string.IsNullOrWhiteSpace(_servis.Model))
            {
                ModelYokHatasiGoster();
                return;
            }
        }

        // "Tekrar dene" ile yeniden gönderilirken kutuda kullanıcının yeni yazdığı bir metin varsa silinmez.
        if (_girdi.Kutu.Text == ham) _girdi.Kutu.Clear();
        await YanitBekleAsync(iptal => _ayarlar.AkisAcik
            ? _servis.GonderAkisAsync(metin, ParcaGeldi, iptal)
            : _servis.GonderAsync(metin, iptal), geriKonacak: ham, tekrar: () => MesajGonderAsync(metin, ham));
    }

    /// <summary>Son asistan yanıtını siler ve aynı soru için yenisini (akışla) üretir.</summary>
    private async Task YenidenUretAsync()
    {
        if (_bekliyor) return;
        if (_servis.Gecmis.Count == 0 || _servis.Gecmis[^1].Rol != MesajRolu.Asistan)
        {
            _sohbet.BilgiEkle("Yeniden üretilecek bir yanıt yok.");
            return;
        }
        await YanitBekleAsync(iptal => _servis.SonYanitiYenidenUretAsync(ParcaGeldi, iptal), geriKonacak: null, tekrar: YenidenUretAsync);
    }

    /// <summary>
    /// Gönderme ve yeniden üretmenin ortak kısmı: bekleme moduna geçer, işi çalıştırır, hataları
    /// kullanıcıya uygun biçimde gösterir ve başarılı yanıttan sonra sohbeti otomatik kaydeder.
    /// </summary>
    /// <param name="tekrar">Hata balonundaki "Tekrar dene" butonunun yapacağı iş (aynı isteği yeniden gönderir).</param>
    private async Task YanitBekleAsync(Func<CancellationToken, Task<Mesaj>> islem, string? geriKonacak, Func<Task> tekrar)
    {
        _istekIptal = CancellationTokenSource.CreateLinkedTokenSource(_kapanis.Token);
        BeklemeModu(true);
        try
        {
            // await sırasında arayüz iş parçacığı serbest kalır; pencere donmaz.
            await islem(_istekIptal.Token);
            if (IsDisposed) return;
            BaglantiBasarili();
            OtomatikKaydet();
            YanitSonrasiBaglantiyiGuncelle();
        }
        catch (SohbetHatasi hata) when (hata.Tur == HataTuru.Iptal)
        {
            // Hiç parça gelmeden durduruldu: servis kullanıcı mesajını geri aldı, metni kutuya geri veriyoruz.
            if (IsDisposed) return;
            _sohbet.BilgiEkle("Yanıt durduruldu.");
            if (geriKonacak is not null) _girdi.MetniGeriKoy(geriKonacak);
        }
        catch (SohbetHatasi hata)
        {
            if (IsDisposed) return;
            _sohbet.HataEkle(hata.Message, hata.Ipucu, () => Calistir(() => TekrarDeneAsync(tekrar)));
            if (geriKonacak is not null) _girdi.MetniGeriKoy(geriKonacak);
            if (hata.Tur == HataTuru.BaglantiYok) BaglantiHatasiGoster(hata);
        }
        catch (InvalidOperationException hata)
        {
            // Ör. yeniden üretilecek yanıt kalmamış; kullanıcıya kısa bilgi yeter.
            if (IsDisposed) return;
            _sohbet.BilgiEkle(hata.Message);
        }
        finally
        {
            _istekIptal.Dispose();
            _istekIptal = null;
            if (!IsDisposed)
            {
                BeklemeModu(false);
                _sohbet.CanliBitir();
                KodPaneliniEsitle();
                _girdi.Kutu.Focus();
            }
        }
    }

    /// <summary>Hata balonundaki "Tekrar dene": süren bir yanıt yoksa aynı isteği yeniden gönderir.</summary>
    private Task TekrarDeneAsync(Func<Task> tekrar)
    {
        if (_bekliyor)
        {
            _sohbet.BilgiEkle("Önce süren yanıtın bitmesini bekleyin.");
            return Task.CompletedTask;
        }
        return tekrar();
    }

    /// <summary>Servis her yeni parçada o ana kadarki tam metni verir; yalnızca saklanır, ekrana zamanlayıcı aktarır.</summary>
    private void ParcaGeldi(string tamMetin) => Interlocked.Exchange(ref _bekleyenMetin, tamMetin);

    private void AkisZamanlayici_Tick(object? sender, EventArgs e)
    {
        var metin = Interlocked.Exchange(ref _bekleyenMetin, null);
        if (metin is null || !_bekliyor) return;
        _sohbet.CanliGuncelle(metin);
        CanliKoduGuncelle(); // yanıtta uzun kod varsa kod paneli de canlı güncellenir
    }

    /// <summary>Gönder butonu "Durdur" iken veya Esc'ye basılınca o anki isteği iptal eder.</summary>
    private void Durdur()
    {
        _istekIptal?.Cancel();
    }

    private void BeklemeModu(bool bekliyor)
    {
        _bekliyor = bekliyor;
        _girdi.Bekliyor = bekliyor;
        _sohbet.YaziyorGoster(bekliyor);
        // Yanıt beklenirken "Yeniden üret" gibi eylemler gizlenir; ikinci bir istek başlatılamasın.
        _sohbet.EylemlerAcik = !bekliyor;
        if (bekliyor)
        {
            KodPaneliYanitBasladi();
            _akisZamanlayici.Start();
        }
        else
        {
            _akisZamanlayici.Stop();
            _bekleyenMetin = null;
        }
        KontrolleriGuncelle();
    }
}

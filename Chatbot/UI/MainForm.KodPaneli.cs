using System.Text;
using Chatbot.Services;
using Chatbot.UI.Controls;

namespace Chatbot.UI;

/// <summary>
/// Sağdaki kod paneliyle sohbet arasındaki koordinasyon (Claude'daki gibi: yazı sohbette, uzun kod yan panelde).
/// <list type="bullet">
/// <item>Bir kod kartına tıklanınca o yanıtın kodları panelde açılır, açık olan kart vurgulanır.</item>
/// <item>Yanıt akarken uzun bir kod yazılmaya başlarsa panel kendiliğinden açılır ve kod canlı büyür.
/// Kullanıcı bu yanıt sırasında paneli kapattıysa aynı yanıt için yeniden açılmaz.</item>
/// <item>Panelin genişliği sürüklenerek değişir ve ayarlara kaydedilir; dar pencerede sol panel kapanır.</item>
/// </list>
/// Panel ve kartlar arayüz parçalarıdır; hangi kodun ne zaman gösterileceğine burada karar verilir.
/// </summary>
public sealed partial class MainForm
{
    private readonly KodPaneli _kodPaneli = new();

    // Panelde kodu gösterilen balon ve bu balonun akan (canlı) yanıt balonu olup olmadığı.
    private MesajBalonu? _kodBalonu;
    private bool _kodBalonuCanli;

    // Şu anki yanıt sırasında kullanıcı paneli kapattı mı / kendisi başka bir kod mu seçti?
    // İkisi de her yeni yanıtın başında sıfırlanır (bkz. KodPaneliYanitBasladi).
    private bool _kodPaneliBuYanittaKapatildi;
    private bool _kodBuYanittaElleSecildi;

    private int KodPaneliEnAz => Px(320);
    private int SohbetEnAz => Px(360);

    private void KodPaneliniBagla()
    {
        _sohbet.UzunKoduKartla = _ayarlar.KodPaneliKullan;
        _sohbet.KodAcIstendi += (_, istek) => Calistir(() => KodKartiTiklandi(istek));
        _sohbet.CanliBalonKalicilasti += (_, yeni) => Calistir(() => CanliBalonKalicilasti(yeni));
        _kodPaneli.KapatIstendi += (_, _) => Calistir(() => KodPaneliniKapat(kullanici: true));
        _kodPaneli.KaydetIstendi += (_, _) => Calistir(KoduKaydet);
        _kodPaneli.SiraDegisti += (_, sira) => Calistir(() => KodSirasiDegisti(sira));
        _kodPaneli.GenislikIstendi += (_, genislik) => Calistir(() => _kodPaneli.TamGenislik = KodPaneliGenisligiSinirla(genislik));
        _kodPaneli.GenislikBirakildi += (_, _) => Calistir(KodPaneliGenisliginiKaydet);
        _kodPaneli.TamGenislik = KodPaneliGenisligiSinirla(_ayarlar.KodPaneliGenisligi ?? VarsayilanKodPaneliGenisligi());
    }

    // ---------------------------------------------------------------- Açma, kapama, gösterme

    private void KodKartiTiklandi(KodAcmaIstegi istek)
    {
        ElleAcildi();
        KodPanelindeGoster(istek.Balon, istek.Sira);
    }

    /// <summary>
    /// Kullanıcı paneli yanıt sürerken kendisi açtı: seçimine dokunulmasın ama daha önce kapattıysa
    /// "bu yanıtta kapatıldı" bilgisi silinsin ki canlı kod panelde büyümeye devam etsin.
    /// </summary>
    private void ElleAcildi()
    {
        if (!_bekliyor) return;
        _kodBuYanittaElleSecildi = true;
        _kodPaneliBuYanittaKapatildi = false;
    }

    /// <summary>Balonun <paramref name="sira"/>'daki kodunu panelde gösterir (gerekirse paneli açar) ve kartını vurgular.</summary>
    private void KodPanelindeGoster(MesajBalonu balon, int sira)
    {
        if (_kodBalonu != balon && _kodBalonu is { IsDisposed: false } eski) eski.SeciliKodSirasi = null;
        _kodBalonu = balon;
        _kodBalonuCanli = balon == _sohbet.CanliBalon;
        _kodPaneli.Goster(balon.KodBloklari, sira, yaziliyor: _kodBalonuCanli);
        balon.SeciliKodSirasi = _kodPaneli.Sira;
        if (!_kodPaneli.Acik) KodPaneliniAc();
    }

    private void KodPaneliniAc()
    {
        // Dar pencerede sohbet alanına yer kalmayacaksa sol paneldeki sohbet listesi kapatılır.
        if (_liste.Acik && ClientSize.Width - _liste.TamGenislik - KodPaneliEnAz < SohbetEnAz)
            _liste.Acik = false;
        _kodPaneli.TamGenislik = KodPaneliGenisligiSinirla(_ayarlar.KodPaneliGenisligi ?? VarsayilanKodPaneliGenisligi());
        _kodPaneli.AcikAyarla(true, animasyonlu: true);
    }

    /// <param name="kullanici">Kullanıcı mı kapattı (× veya Esc)? Öyleyse süren yanıt için panel yeniden açılmaz.</param>
    private void KodPaneliniKapat(bool kullanici, bool animasyonlu = true)
    {
        if (kullanici && _bekliyor) _kodPaneliBuYanittaKapatildi = true;
        if (_kodBalonu is { IsDisposed: false } balon) balon.SeciliKodSirasi = null;
        _kodBalonu = null;
        _kodBalonuCanli = false;
        // Odak panelin içindeyken kapatılırsa (kod metni veya buton), mesaj kutusuna geri verilir.
        var odakPaneldeydi = _kodPaneli.ContainsFocus;
        _kodPaneli.AcikAyarla(false, animasyonlu);
        if (odakPaneldeydi) _girdi.Kutu.Focus();
    }

    /// <summary>
    /// Ctrl+K: panel açıksa kapatır; kapalıysa sohbetteki son kodu açar. Sohbette kart yoksa kısa bir bildirim gösterir.
    /// </summary>
    private void KodPaneliniAcKapat()
    {
        if (_kodPaneli.Acik)
        {
            KodPaneliniKapat(kullanici: true);
            return;
        }
        var balon = _sohbet.TumBalonlar().LastOrDefault(b => b.KodBloklari.Count > 0);
        if (balon is null)
        {
            Bildirim.Goster(this, _ayarlar.KodPaneliKullan
                ? "Bu sohbette panelde açılacak uzun bir kod yok."
                : "Kod paneli Ayarlar'dan kapatılmış.", BildirimTuru.Bilgi);
            return;
        }
        ElleAcildi();
        KodPanelindeGoster(balon, balon.KodBloklari.Count - 1);
    }

    private void KodSirasiDegisti(int sira)
    {
        if (_bekliyor) _kodBuYanittaElleSecildi = true;
        if (_kodBalonu is { IsDisposed: false } balon) balon.SeciliKodSirasi = sira;
    }

    // ---------------------------------------------------------------- Akış sırasında

    /// <summary>Yeni bir yanıt başlarken çağrılır: "bu yanıtta kapatıldı/elle seçildi" bilgileri sıfırlanır.</summary>
    private void KodPaneliYanitBasladi()
    {
        _kodPaneliBuYanittaKapatildi = false;
        _kodBuYanittaElleSecildi = false;
    }

    /// <summary>
    /// Akış zamanlayıcısı canlı balonu güncelledikten sonra çağrılır. Canlı yanıtta uzun kod varsa panel
    /// kendiliğinden açılır ve en son yazılan kodu gösterir; kullanıcı bu yanıtta paneli kapattıysa veya
    /// kendisi başka bir kod seçtiyse ona dokunulmaz (seçtiği kod canlı yanıttaysa yine de büyümeye devam eder).
    /// </summary>
    private void CanliKoduGuncelle()
    {
        var canli = _sohbet.CanliBalon;
        if (canli is null || _kodPaneliBuYanittaKapatildi) return;
        var bloklar = canli.KodBloklari;
        if (bloklar.Count == 0) return;

        if (_kodBalonu == canli)
            KodPanelindeGoster(canli, _kodBuYanittaElleSecildi ? _kodPaneli.Sira : bloklar.Count - 1);
        else if (!_kodBuYanittaElleSecildi)
            KodPanelindeGoster(canli, bloklar.Count - 1);
    }

    /// <summary>Yanıt bitti: panel canlı balonun kodunu gösteriyorsa aynı kodu yeni (kalıcı) balondan göstermeye devam eder.</summary>
    private void CanliBalonKalicilasti(MesajBalonu yeni)
    {
        if (!_kodBalonuCanli || _kodBalonu is null) return;
        var sira = _kodPaneli.Sira;
        _kodBalonu = null;
        if (yeni.KodBloklari.Count > sira) KodPanelindeGoster(yeni, sira);
        else KodPaneliniKapat(kullanici: false);
    }

    /// <summary>
    /// Sohbet değiştikten sonra çağrılır: paneldeki kodun balonu ekrandan kalktıysa (yeniden üretme, hata ile
    /// biten akış) panel kapatılır.
    /// </summary>
    private void KodPaneliniEsitle()
    {
        if (_kodBalonu is { IsDisposed: true }) KodPaneliniKapat(kullanici: false);
    }

    // ---------------------------------------------------------------- Ayar ve genişlik

    /// <summary>Ayarlardaki "Uzun kodu yan panelde göster" değişince balonlar yeniden kurulur; kapatıldıysa panel de kapanır.</summary>
    private void KodPaneliAyariniUygula()
    {
        _sohbet.UzunKoduKartla = _ayarlar.KodPaneliKullan;
        if (!_ayarlar.KodPaneliKullan && _kodPaneli.Acik) KodPaneliniKapat(kullanici: false, animasyonlu: false);
    }

    /// <summary>Sohbet listesi açıksa ondan sonra kalan genişlik: kod paneli ve sohbet alanı bunu paylaşır.</summary>
    private int KodPaneliIcinAlan => ClientSize.Width - (_liste.Acik ? _liste.TamGenislik : 0);

    /// <summary>Hiç sürüklenmediyse panel, kalan alanın yaklaşık yarısını alır (en fazla 640 piksel).</summary>
    private int VarsayilanKodPaneliGenisligi() => Math.Min(Px(640), (int)(KodPaneliIcinAlan * 0.48));

    /// <summary>Panel en az 320 piksel olur ve sohbet alanına en az 360 piksel bırakır (pencere çok darsa panel önceliklidir).</summary>
    private int KodPaneliGenisligiSinirla(int istenen)
    {
        var enFazla = Math.Max(KodPaneliEnAz, KodPaneliIcinAlan - SohbetEnAz);
        return Math.Clamp(istenen, KodPaneliEnAz, enFazla);
    }

    /// <summary>Pencere boyutu veya sol panel değişince panelin genişliği yeniden sınırlanır (sohbet sıkışmasın).</summary>
    private void KodPaneliGenisliginiUyarla()
    {
        if (!_kodPaneli.Acik || _kodPaneli.AnimasyonSuruyor) return;
        var hedef = KodPaneliGenisligiSinirla(_ayarlar.KodPaneliGenisligi ?? VarsayilanKodPaneliGenisligi());
        if (hedef != _kodPaneli.TamGenislik) _kodPaneli.TamGenislik = hedef;
    }

    private void KodPaneliGenisliginiKaydet()
    {
        _ayarlar.KodPaneliGenisligi = _kodPaneli.TamGenislik;
        AyarlariKaydet();
    }

    // ---------------------------------------------------------------- Kaydetme

    /// <summary>Paneldeki kodu kullanıcının seçtiği dosyaya yazar; uzantı kodun dilinden önerilir (python → .py).</summary>
    private void KoduKaydet()
    {
        if (_kodPaneli.Gosterilen is not { } blok) return;
        var uzanti = KodBilgisi.DosyaUzantisi(blok.Dil);
        var dil = KodBilgisi.DilEtiketi(blok.Dil);
        using var pencere = new SaveFileDialog
        {
            Title = "Kodu farklı kaydet",
            Filter = $"{dil} dosyası (*{uzanti})|*{uzanti}|Tüm dosyalar (*.*)|*.*",
            FileName = KodBilgisi.DosyaAdi(blok.Kod, blok.Dil, _kodPaneli.Sira + 1)
        };
        if (pencere.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(pencere.FileName, blok.Kod, new UTF8Encoding(false));
            Bildirim.Goster(this, $"Kaydedildi: {Path.GetFileName(pencere.FileName)}");
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            Bildirim.Goster(this, $"Dosya yazılamadı: {hata.Message}", BildirimTuru.Hata);
        }
    }
}

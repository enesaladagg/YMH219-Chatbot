using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Ekranda açık olan sohbeti yönetir: ChatServisi'ndeki geçmişi bir <see cref="Sohbet"/> kaydıyla
/// eşleştirir ve SohbetDeposu'na kaydeder/oradan açar. Arayüz kayıt ayrıntılarını bilmez;
/// "yeni sohbet", "aç", "kaydet", "sil" gibi işleri bu sınıfa söyler.
/// </summary>
public sealed class SohbetOturumu
{
    private readonly ChatServisi _servis;
    private readonly SohbetDeposu _depo;
    private readonly SohbetArayici _arayici;

    public SohbetOturumu(ChatServisi servis, SohbetDeposu depo)
    {
        _servis = servis ?? throw new ArgumentNullException(nameof(servis));
        _depo = depo ?? throw new ArgumentNullException(nameof(depo));
        _arayici = new SohbetArayici(depo);
    }

    /// <summary>Açık sohbetin bilgileri (kimlik, başlık, rol...). Mesajlar kaydedilirken servisten alınır.</summary>
    public Sohbet Guncel { get; private set; } = new();

    /// <summary>Açık sohbetin rol kimliği.</summary>
    public string PersonaId
    {
        get => Guncel.PersonaId ?? PersonaKatalogu.VarsayilanId;
        set => Guncel.PersonaId = value;
    }

    /// <summary>Kayıtlı sohbetlerin özetleri (en yeni başta).</summary>
    public IReadOnlyList<SohbetOzeti> Listele() => _depo.Listele();

    /// <summary>Kayıtlı sohbetlerde arar (başlık ve mesajlar); boş sorgu tüm sohbetleri döndürür.</summary>
    public IReadOnlyList<AramaSonucu> Ara(string? sorgu) => _arayici.Ara(sorgu);

    /// <summary>Geçmişi temizleyip yeni, boş bir sohbet başlatır. Seçili rol korunur.</summary>
    public void YeniBaslat()
    {
        var persona = PersonaId;
        _servis.Temizle();
        Guncel = new Sohbet { PersonaId = persona, Model = _servis.Model };
    }

    /// <summary>
    /// Kayıtlı sohbeti açar ve geçmişini servise yükler. Kayıtlı sistem talimatı varsa o da yüklenir;
    /// modeli ve rolü seçmek arayüzün işidir (model listede olmayabilir).
    /// </summary>
    /// <returns>Sohbet bulunamazsa veya bozuksa null (açık sohbet değişmez).</returns>
    public Sohbet? Ac(Guid id)
    {
        var sohbet = _depo.Yukle(id);
        if (sohbet is null) return null;

        _servis.GecmisiYukle(sohbet.Mesajlar);
        if (sohbet.SistemTalimati is not null) _servis.SistemTalimati = sohbet.SistemTalimati;
        Guncel = sohbet;
        return sohbet;
    }

    /// <summary>
    /// Servisteki geçmişi açık sohbete aktarır ve diske yazar. Başlık hâlâ varsayılansa ilk kullanıcı
    /// mesajından üretilir. Boş sohbet kaydedilmez (true döner).
    /// </summary>
    /// <returns>Dosyaya yazılamazsa false.</returns>
    public bool Kaydet()
    {
        if (_servis.Gecmis.Count == 0) return true;
        Esitle(Guncel);
        return _depo.Kaydet(Guncel);
    }

    /// <summary>Açık sohbetin dışa aktarılabilecek güncel bir kopyası (diske yazmaz).</summary>
    public Sohbet AnlikKopya()
    {
        var kopya = new Sohbet
        {
            Id = Guncel.Id,
            Baslik = Guncel.Baslik,
            PersonaId = Guncel.PersonaId,
            OlusturmaZamani = Guncel.OlusturmaZamani,
            GuncellemeZamani = Guncel.GuncellemeZamani
        };
        Esitle(kopya);
        return kopya;
    }

    /// <summary>Açık sohbetin mesajlarını siler; sohbet kayıtlıysa dosyası da silinir.</summary>
    /// <exception cref="IOException">Dosya silinemezse.</exception>
    public void Temizle()
    {
        _servis.Temizle();
        _depo.Sil(Guncel.Id);
        Guncel.Mesajlar.Clear();
        Guncel.Baslik = Sohbet.VarsayilanBaslik;
    }

    /// <summary>Sohbetin başlığını değiştirir. Açık sohbet henüz kaydedilmemişse yalnızca bellekte değişir.</summary>
    /// <returns>Sohbet bulunamazsa veya yazılamazsa false.</returns>
    public bool YenidenAdlandir(Guid id, string yeniBaslik)
    {
        var baslik = string.IsNullOrWhiteSpace(yeniBaslik) ? Sohbet.VarsayilanBaslik : yeniBaslik.Trim();
        if (id == Guncel.Id)
        {
            Guncel.Baslik = baslik;
            if (_servis.Gecmis.Count == 0) return true;
            Esitle(Guncel);
            return _depo.Kaydet(Guncel, zamaniGuncelle: false);
        }

        var sohbet = _depo.Yukle(id);
        if (sohbet is null) return false;
        sohbet.Baslik = baslik;
        return _depo.Kaydet(sohbet, zamaniGuncelle: false);
    }

    /// <summary>Kayıtlı bir sohbeti siler. Silinen açık sohbetse yeni bir sohbet başlatılır.</summary>
    /// <exception cref="IOException">Dosya silinemezse.</exception>
    public bool Sil(Guid id)
    {
        var silindi = _depo.Sil(id);
        if (id == Guncel.Id) YeniBaslat();
        return silindi;
    }

    /// <summary>Kayıtlı bütün sohbetleri siler ve yeni, boş bir sohbet başlatır (Ayarlar → Veriler ve gizlilik).</summary>
    /// <returns>Silinen sohbet sayısı.</returns>
    /// <exception cref="IOException">Bir dosya silinemezse.</exception>
    public int TumunuSil()
    {
        var sayi = _depo.TumunuSil();
        YeniBaslat();
        return sayi;
    }

    /// <summary>Kayıtlı sohbet sayısı.</summary>
    public int KayitliSayisi() => _depo.Listele().Count;

    /// <summary>Kayıtlı bir sohbeti (açık olanı da) dışa aktarmak için okur.</summary>
    public Sohbet? Oku(Guid id) => id == Guncel.Id ? AnlikKopya() : _depo.Yukle(id);

    /// <summary>JSON dosyasındaki sohbeti depoya ekler ve açar.</summary>
    /// <exception cref="SohbetDosyasiHatasi">Dosya okunamazsa veya geçersizse.</exception>
    public Sohbet IceAktar(string yol)
    {
        var sohbet = SohbetAktarici.IceAktarJson(yol);
        if (!_depo.Kaydet(sohbet, zamaniGuncelle: false))
            throw new SohbetDosyasiHatasi("Sohbet uygulama klasörüne kaydedilemedi.");
        return Ac(sohbet.Id) ?? throw new SohbetDosyasiHatasi("İçe aktarılan sohbet açılamadı.");
    }

    /// <summary>Servisin geçmişini, modelini ve talimatını verilen sohbet kaydına kopyalar.</summary>
    private void Esitle(Sohbet hedef)
    {
        hedef.Mesajlar = _servis.Gecmis.ToList();
        hedef.Model = _servis.Model;
        hedef.SistemTalimati = _servis.SistemTalimati;
        if (hedef.Baslik == Sohbet.VarsayilanBaslik)
            hedef.Baslik = SohbetDeposu.OtomatikBaslik(hedef.Mesajlar.FirstOrDefault(m => m.Rol == MesajRolu.Kullanici)?.Icerik);
    }
}

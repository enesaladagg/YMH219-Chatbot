# YMH219-Chatbot — Sohbet Asistanı

**Öğrenci:** Enes ALADAĞ  ·  **Öğrenci No:** 250541128

Bir büyük dil modeline (LLM) bağlanıp kullanıcıyla sohbet eden masaüstü uygulaması (C# / .NET 8, Windows Forms).
Uygulama yalnızca ders için değil, **genel amaçlı bir asistandır**: yazı ve e-posta, kod, ders konuları, planlama, çeviri, matematik veya günlük sorular — aklınıza gelen her şeyi sorabilirsiniz.
Varsayılan olarak bilgisayarda çalışan **Ollama** kullanılır (ücretsiz, internet ve API anahtarı gerekmez).
İstenirse Ayarlar'dan OpenAI uyumlu bir **bulut API** (Groq, Gemini, OpenRouter…) seçilebilir.
İstekler `HttpClient` ile asenkron gönderilir, JSON `System.Text.Json` ile hazırlanıp çözülür. Konuşma geçmişi bir koleksiyonda tutulur ve her istekte modele gönderildiği için bot önceki mesajları hatırlar.
Sohbet mantığının tamamı `ChatServisi` sınıfındadır.

![Sohbet ekranı](docs/screenshots/sohbet-acik-tema.png)

## Model Tercihi

| | Ollama (varsayılan) | Bulut API (isteğe bağlı) |
|---|---|---|
| Nerede çalışır | Kendi bilgisayarında (`http://localhost:11434`) | Servis sağlayıcının sunucusunda |
| Ücret / anahtar | Ücretsiz, anahtar yok | Çoğunun ücretsiz katmanı var; API anahtarı gerekir |
| Kullanılan model | `qwen2.5:3b` (Türkçe bilen, ~1,9 GB, 8 GB ekran kartında rahat çalışır) | Sağlayıcının modelleri (ör. Groq `llama-3.1-8b-instant`) |
| İnternet | Yalnızca modeli indirirken | Her istekte |

Geliştirme ve ekran görüntüleri **Ollama + qwen2.5:3b** ile yapılmıştır.

> **"localhost" ne demek?** `http://localhost:11434` adresindeki *localhost* (127.0.0.1) **bu bilgisayar** demektir. Ollama modeli kendi bilgisayarınızda (ekran kartında) çalıştırır; mesajlar internete çıkmaz, API anahtarı ve ücret gerekmez. Doğrulamak için üst çubuktaki **Ollama · bu bilgisayarda** yazısına tıklayın: Ollama sürümü, modelin GPU'da çalıştığı ve saniyedeki token hızı görünür.

## Özellikler

**Temel (föydeki asgari gereksinimler)**
- Mesaj yazıp gönderme; yanıt sohbet balonu olarak görünür (Enter gönderir, Shift+Enter yeni satır)
- Konuşma geçmişi tutulur ve her istekte modele gönderilir (bağlam korunur)
- Servise ulaşılamazsa uygulama çökmez: kırmızı hata balonunda **ne olduğu ve ne yapılacağı** yazar, gönderilemeyen metin kutuya geri konur
- Sohbet mantığı `ChatServisi` sınıfında, sağlayıcılar `ILlmSaglayici` arayüzünün arkasında kapsüllenmiştir

**İsteğe bağlı geliştirmeler (föydeki dört maddenin hepsi)**
- **Sistem talimatı / rol:** Genel Asistan, NTP Ders Asistanı, Kod İnceleyici, Çevirmen, Özetleyici, Sınav Hazırlık ve kendi yazdığınız "Özel" rol
- **Geçmişi dosyaya kaydetme/okuma:** her yanıttan sonra otomatik kayıt, sol panelde kayıtlı sohbetler; Markdown veya JSON olarak dışa aktarma, JSON'dan içe aktarma
- **Model seçimi:** Ollama'da yüklü modeller (veya bulut servisinin modelleri) üst çubuktan seçilir
- **Geçmişi temizleme:** çöp kutusu düğmesi, `Ctrl+L` veya `/temizle` komutu (onay sorulur)

**Ek olarak eklenenler**
- **Akışlı yanıt (streaming):** yanıt model ürettikçe ekranda yazılır; **Durdur** düğmesi veya `Esc` ile kesilebilir, gelen kısım "(yanıt durduruldu)" notuyla saklanır
- **Mesaj eylemleri:** yanıtların altında saat ve hız ("02:17 · 94 token/sn") ile simge butonları: **Kopyala** (tıklayınca onay işaretine dönüşür), **Ayrıntılar** (i: model, token, hız, toplam süre, yükleme süresi) ve son yanıtta **Yeniden üret**. Kendi mesajınızı **Düzenle** ile kutuya geri alabilir, hata balonundan **Tekrar dene** ile isteği yeniden gönderebilirsiniz
- **Rol ve model seçimi:** üst çubuktaki seçiciler açılınca simgeli, açıklamalı ve seçili öğesi işaretli bir menü kartı gösterir; model menüsünde boyut (3.1B), nicemleme ve "yüklü · GPU" bilgisi yer alır. Tamamen klavyeyle kullanılabilir (Tab, Enter, ↑/↓, Esc); fare tekerleği seçimi yanlışlıkla değiştirmez
- **Kod paneli (Claude tarzı):** yanıttaki 4 satırdan uzun kodlar sohbette küçük bir kart olarak görünür, kodun kendisi sağdaki panelde satır numaralarıyla açılır; yazı sohbette, kod panelde kalır. Yanıt akarken panel kendiliğinden açılır ve kod canlı büyür. Panelde **Kopyala**, dile göre uzantı öneren **Farklı kaydet…** (python → .py, csharp → .cs) ve birden çok kod varsa ‹ 1/3 › geçişi bulunur; panelin genişliği sol kenarından sürüklenerek ayarlanır ve hatırlanır. Kısa kodlar sohbetin içinde eş aralıklı bir kutuda kalır
- **Sohbetlerde arama:** yan paneldeki "Sohbetlerde ara…" kutusu (`Ctrl+F`) kayıtlı sohbetleri başlığa ve mesaj içeriğine göre yazarken süzer; büyük/küçük harf ve Türkçe karakterler önemsenmez ("ogrenci" → "Öğrenci"), birden çok sözcük yazılırsa hepsi aranır, bulunan yerin kısa alıntısı listede gösterilir
- **Sohbet komutları:** `/yardim`, `/temizle`, `/yeni`, `/model`, `/rol`, `/sicaklik`, `/kaydet`, `/disaaktar`, `/tekrar`; yanlış yazılan komut için öneri ("/temzle" → "/temizle?")
- **Bağlam yönetimi:** modele en fazla N mesaj (varsayılan 20) ve belirli bir karakter sınırı gönderilir; dışarıda kalan eski mesaj sayısı durum satırında gösterilir
- **Bağlantı bilgisi:** üst çubuktaki *Ollama · bu bilgisayarda* yazısına tıklayınca Ollama sürümü, model (Qwen2 · 3.1B parametre · Q4_K_M), modelin GPU/CPU'da çalıştığı, sunucu gecikmesi ve son yanıtın hızı görünür; *Yeniden sına* ile ölçüm tekrarlanır
- **Yanıt ölçümleri:** her yanıt için gerçek değerler Ollama'dan alınır (ör. `qwen2.5:3b · 142 token · 38 token/sn · 3,7 sn`, ilk yanıtta model yükleme süresi de); kısa hâli yanıtın altında, tamamı (i) butonunda
- **Ayarlar penceresi** altı bölümden oluşur: **Bağlantı** (sağlayıcı kartları, adres doğrulama, *Bağlantıyı sına*: sürüm · model sayısı · gecikme), **Model ve yanıtlar** (varsayılan model ve bilgisi, Kesin ↔ Yaratıcı sıcaklık kaydırıcısı, bağlam sınırı, akış ve kod paneli anahtarları), **Görünüm** (Açık / Koyu / **Sistem**; seçim anında önizlenir, İptal geri alır), **Roller** (hazır roller ve karakter sayaçlı özel talimat), **Veriler ve gizlilik** (veri klasörü, tüm sohbetleri Markdown olarak dışa aktarma, onaylı *Tüm sohbetleri sil*, API anahtarı), **Hakkında** (sürüm, öğrenci bilgisi, teknolojiler, GitHub, kısayollar)
- **Açık / koyu / sistem teması** (çalışırken değişir; Sistem, Windows temasını izler), logo ve asistan simgesi, model listesinde boyut rozeti (3.1B), Gönder butonu mesaj kutusunun içinde, uzun metinde karakter sayacı, pencere boyutunun hatırlanması
- Ayrıntılı hata sınıflandırması: bağlantı yok, zaman aşımı, model bulunamadı, geçersiz anahtar, istek sınırı, sunucu hatası, bozuk yanıt
- 573 otomatik test (xUnit); sahte HTTP sunucusuyla Ollama'sız çalışır, Ollama açıksa gerçek modelle uçtan uca testler de çalışır

**Arayüz ve animasyonlar**
- **Animasyonlu butonlar:** üzerine gelince yumuşak renk geçişi, basınca hafif içe çökme, birincil butonlarda tıklanan noktadan yayılan dalga, klavyeyle gezinirken görünür odak halkası; iki temada da okunabilen pasif görünüm
- **Gönder / Durdur:** yanıt beklenirken buton renk geçişiyle kırmızı "Durdur"a dönüşür, çevresinde dönen halka yanıtın sürdüğünü gösterir
- **Karşılama ekranı:** boş sohbette yazı, kod, öğrenme, planlama, çeviri, matematik ve günlük hayat gibi farklı konulardan her seferinde rastgele seçilen öneri çipleri; tıklayınca metin mesaj kutusuna yazılır, düzenleyip gönderebilirsiniz
- Yeni mesajlar kısa bir kayarak belirme animasyonuyla gelir (kayıtlı sohbet açılırken ve akış sırasında yapılmaz)
- Sohbetler paneli kayarak açılır/kapanır (☰ veya `Ctrl+B`); açık sohbetin solunda vurgu çubuğu görünür
- "Panoya kopyalandı", "Sohbet kaydedildi" gibi geri bildirimler pencerenin altında beliren ve kendiliğinden sönen bildirimle gösterilir
- Bağlantı denetlenirken durum noktası nabız gibi atar
- Tüm animasyonlar **tek bir ortak zamanlayıcı** (~60 fps) ve yumuşatma eğrileriyle çalışır; hiçbir şey hareket etmiyorken zamanlayıcı durur, boşta işlemci harcanmaz. Windows'ta "Animasyon efektleri" kapalıysa animasyonlar atlanır
- Tutarlı tasarım: 4/8/12/16/24 boşluk ölçeği, ortak köşe yarıçapları, yazı tipi hiyerarşisi; tüm simge butonlarında kısayol ipuçları

## Ekran Görüntüleri

![Kod paneli](docs/screenshots/kod-paneli.png)

![Karşılama ekranı](docs/screenshots/bos-ekran.png)

| Koyu tema | Komutlar |
|---|---|
| ![Koyu tema](docs/screenshots/sohbet-koyu-tema.png) | ![Komutlar](docs/screenshots/komutlar.png) |

| Rol seçimi | Bağlantı bilgisi |
|---|---|
| ![Rol seçimi](docs/screenshots/rol-secimi.png) | ![Bağlantı bilgisi](docs/screenshots/baglanti-bilgisi.png) |

| Ayarlar (Model ve yanıtlar) | Ayarlar (Bağlantı) |
|---|---|
| ![Ayarlar - model](docs/screenshots/ayarlar-model.png) | ![Ayarlar - bağlantı](docs/screenshots/ayarlar.png) |

| Servise ulaşılamadığında |
|---|
| ![Bağlantı hatası](docs/screenshots/baglanti-hatasi.png) |

## Kullanılan Teknolojiler

| Teknoloji | Kullanım |
|---|---|
| .NET 8, Windows Forms | Uygulama ve arayüz (tasarımcı dosyası yok, arayüz kodla kurulur) |
| `HttpClient`, `async/await` | Servise POST/GET istekleri; akışta `HttpCompletionOption.ResponseHeadersRead` |
| `IAsyncEnumerable<string>` | Yanıt parçalarının akış olarak okunması |
| `System.Text.Json` | İstek gövdesi, yanıt çözümleme, sohbet ve ayar dosyaları |
| `CancellationToken` | Yanıtı durdurma, pencere kapanırken istekleri iptal etme |
| [Ollama](https://ollama.com) | Yerel LLM sunucusu (`/api/chat`, `/api/tags`) |
| OpenAI uyumlu API | Bulut seçeneği (`/chat/completions`, `/models`, SSE akışı) |

**NuGet paketleri:** Uygulama projesi ek paket kullanmaz (yalnızca .NET 8 kütüphaneleri).
Test projesi: `xunit` 2.9.3, `xunit.runner.visualstudio` 2.8.2, `Microsoft.NET.Test.Sdk` 17.12.0.

## Kurulum ve Çalıştırma

Gereksinimler: Windows 10/11, [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (veya .NET 8 destekli Visual Studio 2022).

**1. Ollama'yı kurun ve modeli indirin** (bir kez):

```
winget install Ollama.Ollama
ollama pull qwen2.5:3b
```

Ollama kurulduktan sonra arka planda kendiliğinden çalışır. Çalışmıyorsa `ollama serve` ile başlatılabilir.
Daha zayıf bir bilgisayarda `qwen2.5:1.5b` veya `qwen2.5:0.5b` de kullanılabilir; uygulama yüklü modelleri kendisi listeler.

**2. Uygulamayı çalıştırın:**

```
git clone https://github.com/enesaladagg/YMH219-Chatbot.git
cd YMH219-Chatbot
dotnet run --project Chatbot
```

Visual Studio ile: `YMH219-Chatbot.sln` dosyasını açın, başlangıç projesi `Chatbot` iken **F5**.

### Bulut API kullanmak (isteğe bağlı)

1. Sağlayıcıdan bir API anahtarı alın (ör. Groq).
2. Uygulamada **Ayarlar (⚙) → Bulut API** seçin, adres listesinden sağlayıcıyı seçin, anahtarı yapıştırıp **Kaydet**'e basın.

Anahtar **koda yazılmaz ve depoya girmez**. Şu sırayla aranır:
1. `CHATBOT_API_KEY` ortam değişkeni
2. Programın yanındaki `apikey.local.json`
3. `%AppData%\YMH219-Chatbot\apikey.local.json` (Ayarlar'dan kaydedilen)

`apikey*.json` ve `*.local.json` dosyaları `.gitignore` ile dışarıda tutulur. Biçim için `apikey.local.example.json` dosyasına bakın.

Hazır adresler: Groq `https://api.groq.com/openai/v1` · Google Gemini `https://generativelanguage.googleapis.com/v1beta/openai` · OpenRouter `https://openrouter.ai/api/v1` · LM Studio `http://localhost:1234/v1` · OpenAI `https://api.openai.com/v1`

### Testler

```
dotnet test
```

- Testlerin çoğu sahte bir HTTP sunucusu kullanır; internet veya Ollama gerekmez.
- Ollama açık ve `qwen2.5:3b` yüklüyse `CanliOllamaTestleri` gerçek modelle bağlamın korunduğunu ve akışı da sınar. Ollama yoksa bu testler sessizce geçer.
- README görüntülerini yeniden üretmek için (PowerShell): `$env:EKRAN_GORUNTUSU=1; dotnet test --filter EkranGoruntuleri`

## Kullanım

| Kısayol | İşlem |
|---|---|
| `Enter` / `Shift+Enter` | Gönder / yeni satır |
| `Esc` | Yanıtı durdur; yanıt yazılmıyorsa kod panelini kapatır |
| `Ctrl+N` | Yeni sohbet |
| `Ctrl+L` | Geçmişi temizle |
| `Ctrl+T` | Açık / koyu tema |
| `Ctrl+F` | Sohbetlerde ara (Esc temizler) |
| `Ctrl+B` | Sohbetler panelini aç / kapat |
| `F5` | Bağlantıyı ve model listesini yenile |
| `Ctrl+,` | Ayarlar |
| `Ctrl+K` | Kod panelini aç / kapat |

| Komut | İşlem |
|---|---|
| `/yardim` | Komut listesi |
| `/temizle` | Sohbet geçmişini temizler |
| `/yeni` | Yeni sohbet başlatır |
| `/model [ad]` | Modeli değiştirir; ad yoksa geçerli modeli gösterir |
| `/rol [ad]` | Rolü değiştirir (ör. `/rol ntp-ders`); ad yoksa rolleri listeler |
| `/sicaklik [0-2]` | Yaratıcılığı ayarlar (ör. `/sicaklik 0,3`) |
| `/kaydet`, `/disaaktar` | Sohbeti kaydeder / dosyaya aktarır |
| `/tekrar` | Son yanıtı yeniden üretir |

`/` ile başlayan bir metni komut olmadan göndermek için başına bir `/` daha ekleyin (`//...`).

## Mimari

```
Chatbot/
├─ Models/        Mesaj, MesajRolu, SohbetIstegi, Sohbet, Persona, Ayarlar
├─ Services/
│  ├─ ChatServisi.cs          Sohbet mantığı: geçmiş, sistem talimatı, bağlam, gönderme/akış/yeniden üretme
│  ├─ ILlmSaglayici.cs        Sağlayıcı sözleşmesi (YanitAlAsync, AkisAsync, ModelleriListeleAsync)
│  ├─ OllamaSaglayici.cs      Ollama /api/chat (NDJSON akışı), /api/tags
│  ├─ OpenAiUyumluSaglayici.cs  Bulut API /chat/completions (SSE akışı), /models
│  ├─ BaglamYoneticisi.cs     Modele gönderilecek geçmişi sınırlar
│  ├─ SohbetHatasi.cs, HataTuru.cs, HttpHataCevirici.cs   Anlaşılır hata modeli
│  ├─ SohbetDeposu.cs, SohbetAktarici.cs, SohbetOturumu.cs  Kayıt, dışa/içe aktarma, açık sohbet
│  ├─ AyarDeposu.cs, JsonDosyasi.cs, UygulamaKlasoru.cs    Ayarlar ve güvenli JSON yazma
│  ├─ PersonaKatalogu.cs, KomutIsleyici.cs                 Roller ve /komutlar
│  ├─ MarkdownAyristirici.cs, KodBilgisi.cs               Kod bloklarını ayırma, başlık/uzantı bilgisi
│  ├─ SohbetArayici.cs, OneriKatalogu.cs                  Sohbetlerde arama, karşılama önerileri
│  ├─ BaglantiDenetleyici.cs, SistemTemasi.cs            Sürüm/model/GPU bilgisi ve gecikme, Windows teması
│  └─ ApiAnahtariOkuyucu.cs, SaglayiciFabrikasi.cs        Anahtarın bulunması, sağlayıcı seçimi
└─ UI/
   ├─ MainForm*.cs            Ana pencere (partial: gönderim, komutlar, sohbetler, ayarlar, kod paneli)
   ├─ Animasyonlar/          Ortak zamanlayıcı (Animator), yumuşatma eğrileri, animasyonlu değerler
   ├─ Controls/               Animasyonlu buton, Gönder/Durdur, mesaj balonu, kod kartı ve kod paneli, sohbet paneli, bildirim…
   ├─ Dialogs/                Ayarlar (bölümlü) ve metin girişi pencereleri
   └─ Tema.cs                 Açık/koyu renkler ve ölçekleme
Chatbot.Tests/                xUnit testleri, sahte sağlayıcı ve sahte HTTP sunucusu
```

**Akış:** `MainForm` → `KomutIsleyici` (komut mu?) → `ChatServisi.GonderAkisAsync` → `BaglamYoneticisi` ile geçmiş kırpılır, başına sistem talimatı eklenir → `ILlmSaglayici.AkisAsync` (Ollama veya bulut) → parçalar arayüze iletilir → yanıt geçmişe eklenir → `SohbetOturumu` sohbeti kaydeder.
Hata olursa sağlayıcı alt düzey hataları (`HttpRequestException`, `JsonException`, zaman aşımı) tek bir `SohbetHatasi` türüne çevirir; servis kullanıcı mesajını geri alır ve arayüz hata balonunu gösterir.

**Veri klasörü:** `%AppData%\YMH219-Chatbot\` — `ayarlar.json`, `sohbetler\{id}.json`, isteğe bağlı `apikey.local.json`.

## Bilinen Sınırlamalar ve Geliştirme Notları

- Yanıtlarda yalnızca temel Markdown işlenir: kod blokları (` ``` `) ayrı, eş aralıklı yazılı ve kopyalanabilir kutularda gösterilir; kalın/eğik, başlık ve madde işaretleri sade metne çevrilir. Tablolar, bağlantılar ve resimler işlenmez, kodda sözdizimi renklendirmesi yoktur.
- Küçük yerel modeller (3B) zaman zaman yanlış veya Türkçesi bozuk yanıt verebilir ve "kısa yaz" gibi talimatlara her zaman uymaz; daha büyük bir model veya bulut API daha iyi sonuç verir.
- İlk mesajda model belleğe yüklendiği için yanıt birkaç saniye ile birkaç dakika arasında gecikebilir.
- Bağlam sınırı mesaj ve karakter sayısıyla yaklaşık olarak hesaplanır; gerçek token sayımı yapılmaz.
- Bulut API'de anahtar dosyada düz metin olarak tutulur (yalnızca kullanıcının kendi `%AppData%` klasöründe).
- `/temizle` geçerli sohbetin kayıtlı dosyasını da siler (onay sorulduktan sonra).
- Dosya seçme pencereleri, yeniden adlandırma penceresi ve pano (Kopyala) otomatik testlerin kapsamı dışındadır; bunların altındaki kaydetme ve içe aktarma kodu testlidir.

Uygulama yasal ve eğitsel amaçla geliştirilmiştir; hazır rollerin talimatları zararlı içerik isteklerini reddetmesini söyler.

---

**Ders:** YMH 219 – Nesne Tabanlı Programlama  ·  **Öğrenci:** Enes ALADAĞ  ·  **Öğrenci No:** 250541128

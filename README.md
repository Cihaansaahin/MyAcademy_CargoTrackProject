<p align="center">
  <img src="docs/images/cover.png" alt="CargoTrack: şubeler arası kargo takibi, uçtan uca. Yönetim paneli ve mobil takip ekranı" width="100%">
</p>

# CargoTrack — Şubeler Arası Kurumsal Kargo Takip Sistemi

CargoTrack, MyAcademy kapsamında geliştirilen bir **case çalışmasıdır**: şubeler ve transfer merkezleri üzerinden ilerleyen kurumsal bir kargo takip sistemi.
Üç rol vardır: **Admin** (tanımlar, raporlar, işlem kayıtları), **şube personeli / Manager** (kargo kabul, dağıtım, teslim) ve **müşteri / User** (kendi kargoları).
Ayrıca giriş yapmadan herkes **takip numarasıyla** kargosunun durumunu görebilir (`/takip`).

---

## İçindekiler

1. [Teknolojiler](#teknolojiler)
2. [Mimari](#mimari)
3. [Özellikler](#özellikler)
4. [Ekran görüntüleri](#ekran-görüntüleri)
5. [Öne çıkan tasarım kararları](#öne-çıkan-tasarım-kararları)
6. [Güvenlik](#güvenlik)
7. [Kurulum](#kurulum)
8. [Demo](#demo)
9. [Testler](#testler)
10. [Bilinen eksikler ve ileri adımlar](#bilinen-eksikler-ve-ileri-adımlar)
11. [Lisans / not](#lisans--not)

---

## Teknolojiler

| Alan | Kullanılan |
|---|---|
| Platform | .NET 10 (SDK sürümü [`global.json`](global.json) içinde), C# |
| Web | ASP.NET Core MVC (Areas: Admin / Manager / User) |
| Veri | Entity Framework Core 10 + SQL Server (code-first migration) |
| Kimlik | ASP.NET Core Identity (cookie, roller, hesap kilidi) |
| Doğrulama | FluentValidation 12 |
| Eşleme | Mapster 10 |
| QR kod | QRCoder 1.8 (kabul fişindeki takip linki) |
| Grafikler | Chart.js 4.4.7 (CDN, sabit sürüm + SRI; sadece Admin genel bakış) |
| Arayüz | Bootstrap (paneller), Tailwind CSS Play CDN (sadece herkese açık sayfalar: takip) |
| Test | xUnit 2.9 |

---

## Mimari

N katmanlı yapı. Oklar "referans verir" demektir; bağımlılık hep içe doğrudur.

```mermaid
flowchart TD
    WebUI["CargoTrack.WebUI<br/>MVC, Areas, middleware"] --> Business["CargoTrack.Business<br/>servisler, iş kuralları, validator, seed"]
    WebUI --> DTO["CargoTrack.DTO<br/>ekran / form modelleri"]
    Business --> DataAccess["CargoTrack.DataAccess<br/>DbContext, Repository, UnitOfWork, migration"]
    Business --> DTO
    Business --> Entity["CargoTrack.Entity<br/>entity, enum, rol adları"]
    DataAccess --> Entity
    DTO --> Entity
    BTests["CargoTrack.Business.Tests"] --> Business
    WTests["CargoTrack.WebUI.Tests"] --> WebUI
```

```
CargoTrack.slnx
├── CargoTrack.Entity          → entity'ler, enum'lar, RoleNames, claim adları
├── CargoTrack.DTO             → katmanlar arası taşınan modeller
├── CargoTrack.DataAccess      → DbContext, konfigürasyonlar, Repository + UnitOfWork, migration'lar, temel seed
├── CargoTrack.Business        → servisler, saf iş kuralı sınıfları, validator'lar, demo seed
├── CargoTrack.WebUI           → controller'lar, view'lar, middleware'ler, Program.cs
├── CargoTrack.Business.Tests  → iş kuralı birim testleri
└── CargoTrack.WebUI.Tests     → güvenlik "bekçi" testleri (yansıma) + middleware testleri
```

**Kurallar**

- **WebUI, DbContext'e dokunmaz.** Controller'lar sadece Business servislerini (`I...Service`) çağırır; veriye giden tek yol Business'tır.
- **Repository + UnitOfWork:** Repository sadece ekler / sorgular, **`SaveChanges` çağırmaz.** Kaydetme ve transaction kararı servisin, `IUnitOfWork` üzerindendir. Böylece bir işlemdeki birden fazla değişiklik (kargo + hareket + işlem kaydı) birlikte kaydedilir ya da hiçbiri kaydedilmez.
- **Saf iş kuralı sınıfları:** DB'ye ve saate dokunmayan, "şimdi" bilgisini parametreyle alan küçük sınıflar. Hepsi birim testlidir:

| Kural | Sınıf |
|---|---|
| Fiyat (bölge × ağırlık/desi × teslimat tipi + ek hizmet) | [`CargoPriceCalculator`](CargoTrack.Business/Pricing/CargoPriceCalculator.cs) |
| SLA / tahmini teslim tarihi (iş günü, 17:00 kesim saati) | [`DeliverySlaCalculator`](CargoTrack.Business/Sla/DeliverySlaCalculator.cs) |
| Takip numarası (`MYC-YYYY-NNNNNN`) | [`TrackingNumber`](CargoTrack.Business/Tracking/TrackingNumber.cs) |
| Durum makinesi (hangi durumdan hangisine geçilebilir) | [`CargoStateMachine`](CargoTrack.Business/StateMachine/CargoStateMachine.cs) |
| Teslim kodu (6 hane, 5 yanlış girişte kilit) | [`DeliveryCode`](CargoTrack.Business/Deliveries/DeliveryCode.cs), [`DeliveryCodeHasher`](CargoTrack.Business/Deliveries/DeliveryCodeHasher.cs) |
| Kişisel veri maskeleme (herkese açık takip) | [`PersonalDataMask`](CargoTrack.Business/Tracking/PersonalDataMask.cs) |
| 3 başarısız teslim denemesi → iade | [`DeliveryAttempts`](CargoTrack.Business/Deliveries/DeliveryAttempts.cs) |
| Rapor aralığı ve oranlar | [`ReportMath`](CargoTrack.Business/Reports/ReportMath.cs), [`AdminDashboardMath`](CargoTrack.Business/Dashboards/AdminDashboardMath.cs) |
| Tarife düzenleme (fiyat > 0, üst sınır, 2 ondalık, ekspres ≥ standart) | [`PriceRules`](CargoTrack.Business/Pricing/PriceRules.cs) |
| Hesap yönetimi korumaları (kendi hesabı, son yönetici, kilit) | [`UserAdminRules`](CargoTrack.Business/Users/UserAdminRules.cs) |

---

## Özellikler

**Admin** (`/Admin`)
- Tanımlar: şubeler, transfer merkezleri, müşteriler (+ adresler), personel (+ giriş hesabı açma / pasifleştirme).
- Genel bakış: sistem geneli kartlar, 7 günlük trafik grafiği, durum dağılımı, en yoğun 5 şube.
- 5 rapor: şube sıralaması, şube hacmi ve başarı oranı, geciken şubeler, personel performansı, genel özet.
- Tüm kargolar: liste, detay, durum değiştirme.
- Fiyat kuralları: tarife ve ek hizmet ücretlerini düzenleme. Değişiklik sadece yeni kargoları etkiler.
- Kullanıcılar: liste, arama ve filtre, pasifleştirme (açık oturum da düşer), kilit açma, şifre sıfırlama. Rol değiştirme bilinçli olarak yok.
- İşlem kayıtları (audit log): filtreleme, sayfalama, eski / yeni değer karşılaştırması.

**Şube personeli — Manager** (`/Manager`) — sadece kendi şubesinin kargoları
- Kargo kabul: müşteri arama (telefonla), fiyat teklifi, kabul; **QR kodlu kabul fişi**.
- Kargo listesi ve detay; durum değiştirme ve düzeltme notu.
- Dağıtım listesi; dağıtıma çıkarken alıcıya **6 haneli teslim kodu** (SMS).
- Kodla teslim; başarısız teslim denemesi bildirme; **3 başarısız denemede otomatik iade**.
- Sorunlu kargolar ekranı (teslim edilemeyenler ve iade sürecindekiler) ve iadeyi göndericiye teslim ederek tamamlama.
- Şube genel bakış.

**Müşteri — User** (`/User`)
- Genel bakış (kartlar, yakında gelecek kargolar), "Kargolarım" (gönderdiğim ve bana gelen kargolar), geçmiş gönderiler, kargo detayı.
- Müşteriler kendileri kayıt olabilir (`/Account/Register`).

**Herkes** (girişsiz)
- `/takip` ve `/takip/{takipNo}`: durum, hareket geçmişi, maskeli gönderici / alıcı adı. Kabul fişindeki QR bu adrese gider.

**Arayüz**
- Paneller ve herkese açık sayfalar aynı tasarım şablonunun renklerini, yazı tipini (Hanken Grotesk) ve ikonlarını (Material Symbols) kullanır.
- Durum renkleri tek kaynaktan gelir ([`CargoStatusPalette`](CargoTrack.WebUI/Extensions/CargoStatusPalette.cs)): grafikler, kartlar ve rozetler aynı paleti kullanır.
- Durum rozetleri tek tiptir (`<status-badge>` TagHelper'ı) ve inline stil kullanmaz.

## Ekran görüntüleri

Görüntüler demo verisiyle alındı; kişi, adres ve telefonlar uydurmadır. Büyütmek için resme tıkla.

### Herkese açık takip

<a href="docs/images/screenshots/public-tracking.png"><img src="docs/images/screenshots/public-tracking.png" alt="Giriş yapmadan takip: durum, hareket geçmişi ve maskeli gönderici / alıcı adı." width="800"></a>

<sub>Giriş yapmadan takip: durum, hareket geçmişi ve maskeli gönderici / alıcı adı.</sub>

### Yönetici paneli

<table>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/images/screenshots/admin-dashboard.png"><img src="docs/images/screenshots/admin-dashboard.png" alt="Genel Bakış: sistem geneli kartlar, 7 günlük kabul / teslim grafiği, durum dağılımı ve en yoğun şubeler." width="400"></a><br>
      <sub>Genel Bakış: sistem geneli kartlar, 7 günlük kabul / teslim grafiği, durum dağılımı ve en yoğun şubeler.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/images/screenshots/admin-reports.png"><img src="docs/images/screenshots/admin-reports.png" alt="Şube hacmi ve başarı oranı raporu: işlem sayısı, günlük ortalama ve deneme bazlı başarı." width="400"></a><br>
      <sub>Şube hacmi ve başarı oranı raporu: işlem sayısı, günlük ortalama ve deneme bazlı başarı.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/images/screenshots/admin-audit-diff.png"><img src="docs/images/screenshots/admin-audit-diff.png" alt="İşlem kaydı detayı: alanların eski ve yeni değerleri, değişen alan vurgulu." width="400"></a><br>
      <sub>İşlem kaydı detayı: alanların eski ve yeni değerleri, değişen alan vurgulu.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/images/screenshots/admin-price-rules.png"><img src="docs/images/screenshots/admin-price-rules.png" alt="Fiyat kuralları: tarife ve ek hizmet ücretleri; değişiklik sadece yeni kargoları etkiler." width="400"></a><br>
      <sub>Fiyat kuralları: tarife ve ek hizmet ücretleri; değişiklik sadece yeni kargoları etkiler.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/images/screenshots/admin-users.png"><img src="docs/images/screenshots/admin-users.png" alt="Kullanıcılar: rol bağlı kayıttan gelir (personel → Manager, müşteri → User), ekrandan atanmaz." width="400"></a><br>
      <sub>Kullanıcılar: rol bağlı kayıttan gelir (personel → Manager, müşteri → User), ekrandan atanmaz.</sub>
    </td>
    <td width="50%"></td>
  </tr>
</table>

### Şube paneli

<table>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/images/screenshots/manager-cargo-create.png"><img src="docs/images/screenshots/manager-cargo-create.png" alt="Kargo kabul: müşteriyi telefonla bul, fiyat teklifini gör, kabul et." width="400"></a><br>
      <sub>Kargo kabul: müşteriyi telefonla bul, fiyat teklifini gör, kabul et.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/images/screenshots/manager-receipt-qr.png"><img src="docs/images/screenshots/manager-receipt-qr.png" alt="Kabul fişi: takip numarası ve girişsiz takibe götüren QR kod." width="400"></a><br>
      <sub>Kabul fişi: takip numarası ve girişsiz takibe götüren QR kod.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/images/screenshots/manager-cargo-detail.png"><img src="docs/images/screenshots/manager-cargo-detail.png" alt="Kargo detayı: durum değiştirme ve hareket geçmişi; personel sadece kendi şubesinin kargolarını görür." width="400"></a><br>
      <sub>Kargo detayı: durum değiştirme ve hareket geçmişi; personel sadece kendi şubesinin kargolarını görür.</sub>
    </td>
    <td width="50%" valign="top">
      <a href="docs/images/screenshots/manager-distribution.png"><img src="docs/images/screenshots/manager-distribution.png" alt="Dağıtım listesi: dağıtımdaki kargolar, kodla teslim ve başarısız deneme bildirimi." width="400"></a><br>
      <sub>Dağıtım listesi: dağıtımdaki kargolar, kodla teslim ve başarısız deneme bildirimi.</sub>
    </td>
  </tr>
</table>

### Müşteri paneli

<a href="docs/images/screenshots/user-dashboard.png"><img src="docs/images/screenshots/user-dashboard.png" alt="Müşteri genel bakış: gönderdiğim ve bana gelen kargoların özeti, yakında gelecek kargolar." width="800"></a>

<sub>Müşteri genel bakış: gönderdiğim ve bana gelen kargoların özeti, yakında gelecek kargolar.</sub>

### Mobil

<table>
  <tr>
    <td align="center" valign="top">
      <a href="docs/images/screenshots/mobile-menu.png"><img src="docs/images/screenshots/mobile-menu.png" alt="Mobilde şube paneli menüsü" width="260"></a><br>
      <sub>Mobilde panel menüsü açılır kenar çubuğuna dönüşür.</sub>
    </td>
    <td align="center" valign="top">
      <a href="docs/images/screenshots/mobile-tracking.png"><img src="docs/images/screenshots/mobile-tracking.png" alt="Mobilde girişsiz kargo takibi" width="260"></a><br>
      <sub>Girişsiz takip telefonda da okunaklı.</sub>
    </td>
  </tr>
</table>

---

## Öne çıkan tasarım kararları

- **Durum makinesi + hareket + işlem kaydı tek transaction'da.** Her durum değişikliği önce `CargoStateMachine` ile, sonra şube kuralıyla (ör. kargoyu sadece varış şubesi teslim alır) kontrol edilir. Geçerliyse kargo, bir `CargoMovement` (hareket geçmişi) ve bir `AuditLog` satırı tek `SaveChanges` ile, yani tek transaction'da yazılır. Kargo kabulünde iki kayıt adımı olduğu için açık transaction kullanılır. Neden: "durumu değişmiş ama geçmişi / kaydı olmayan kargo" asla oluşamaz.
- **Eşzamanlılık kontrolü (concurrency token).** `Cargo.Status` ve teslim kodu hata sayacı concurrency token'dır. Neden: iki personel aynı kargoyu aynı anda değiştirirse ikincisi sessizce birincinin üzerine yazmaz, hata alır ve sayfayı yeniler.
- **Teslim kodu düz saklanmaz, HMAC-SHA256 ile saklanır.** 6 haneli kodun sadece 1 milyon ihtimali var; düz SHA-256'yı DB'yi ele geçiren biri saniyede çözer. HMAC'in anahtarı DB'de değil, yapılandırmada (`DeliveryCode:HmacKey`). Kodun kendisi hiçbir ekranda görünmez, sadece SMS'e gider.
- **Kod deneme sınırı.** Aynı kapıda 5 yanlış kod girişi → kod kilitlenir, yeni kod gönderilmesi gerekir. Neden: kapıda kaba kuvvetle kod denenmesin.
- **3 başarısız teslim denemesi → otomatik iade.** Kurye 3 kez gidip teslim edemezse kargo kendiliğinden "İade sürecinde" durumuna geçer. Neden: kural insanın hatırlamasına bırakılmaz.
- **Veri kapsamı kimlikten gelir, parametreden asla.** Şube personelinin her sorgusu `ScopedCargos()` kapısından (şube filtresi), müşterinin her sorgusu `MyCargos()` kapısından (müşteri filtresi) geçer. Şube / müşteri bilgisi giriş cookie'sindeki claim'den okunur; URL veya formdan gelen bir değere güvenilmez.
- **Başkasının kaydında 404, 403 değil (IDOR).** Kendi şubenize / size ait olmayan bir kargonun Id'sini yazarsanız "yok" cevabı alırsınız. Neden: 403 "bu kayıt var ama senin değil" demektir ve kaydın varlığını sızdırır.
- **Herkese açık takip dar tutuldu.**
  - Ayrı bir beyaz liste DTO'su kullanır; ekrana sadece izin verilen alanlar gelir (adres, telefon, fiyat yok).
  - Adlar maskelidir ve yıldız sayısı sabittir (`M*** Y***`): adın uzunluğu bile sızmaz.
  - Arama tam eşitlikle yapılır (`LIKE` yok, kısmi numarayla kargo bulunamaz).
  - IP başına dakikada 20 istek sınırı vardır: numaralar script'le taranamaz.
- **Soft delete + global filtre.** Silinen kayıt DB'den gitmez (`IsDeleted`), DbContext'teki global sorgu filtresi onu her sorgudan otomatik gizler. Neden: geçmiş kargoların bağlı olduğu şube / müşteri kaydı kaybolmaz.
- **İşlem kayıtları sadece eklenir (append-only).** Yazma (`IAuditLogService`) ve okuma (`IAuditLogQueryService`, sadece Admin) ayrı servislerdir; kayıt güncelleyen / silen bir yol yoktur.
- **Ücret kabul anında kargoya yazılır (snapshot).** Kargonun ücreti kabul edildiği an `Cargo.Price`'a kaydedilir ve sonradan tarifeden yeniden hesaplanmaz. Neden: Admin tarifeyi değiştirdiğinde geçmiş kargoların ücreti ve raporlar değişmez.
- **Hesap yönetimi güvenli varsayılanlarla.**
  - Pasifleştirme ve şifre sıfırlama security stamp'i yeniler; açık oturum en geç 1 dakikada düşer.
  - Yönetici kendi hesabını pasifleştiremez; son aktif yönetici pasifleştirilemez.
  - Rol ekrandan atanmaz, hesabın bağlı olduğu kayıttan gelir (personel → Manager, müşteri → User). Neden: serbest rol atama bir yetki yükseltme kapısı olurdu.
- **Metrik tanımları açık.**
  - **Teslimat oranı** sonuç bazlıdır: teslim / (teslim + iade).
  - **Başarı oranı** deneme bazlıdır: başarılı teslim / (başarılı + başarısız deneme).
  - Payda 0 ise sonuç "veri yok" olur, %0 değil.
  - Tarih aralıkları yarı açıktır: `[Başlangıç, Bitiş + 1 gün)`. Gün sonundaki kayıtlar kaçmaz, saat oyunu gerekmez.

---

## Güvenlik

**Kimlik ve oturum**
- Şifre: en az 8 karakter, büyük + küçük harf + rakam.
- Hesap kilidi: 5 yanlış denemede 5 dakika kilit.
- Cookie (`CargoTrack.Auth`): HttpOnly, sadece HTTPS, SameSite=Lax, 8 saat (kayan süre).
- Security stamp her dakika kontrol edilir: pasif yapılan personel en geç 1 dakika içinde dışarı düşer.
- Login'deki `returnUrl` sadece yerel adres kabul eder (open redirect yok).

**İstek sınırı (rate limiting, IP başına)**

| Politika | Nerede | Sınır |
|---|---|---|
| `public-tracking` | `/takip` (tüm takip controller'ı) | dakikada 20 istek |
| `login` | sadece giriş formunun POST'u (formu görmek sınırsız) | dakikada 10 deneme |

Sınır aşılınca `429` döner, `Retry-After: 60` başlığı ve Türkçe açıklama gelir. Politika adları [`RateLimitPolicies`](CargoTrack.WebUI/Security/RateLimitPolicies.cs) içinde sabittir.

**Güvenlik başlıkları** ([`SecurityHeadersMiddleware`](CargoTrack.WebUI/Middlewares/SecurityHeadersMiddleware.cs)). Her cevaba eklenir; statik dosyalar, hata sayfaları ve 429 cevapları dahil:

| Başlık | Değer |
|---|---|
| `X-Content-Type-Options` | `nosniff` |
| `X-Frame-Options` | `DENY` |
| `Referrer-Policy` | `strict-origin-when-cross-origin` |
| `Permissions-Policy` | `camera=(), microphone=(), geolocation=()` |
| `Content-Security-Policy` | aşağıda |

`Server: Kestrel` başlığı kapalıdır.

```
default-src 'self';
script-src 'self' 'unsafe-inline' https://cdn.tailwindcss.com https://cdn.jsdelivr.net/npm/chart.js@4.4.7/dist/chart.umd.js;
style-src 'self' 'unsafe-inline' https://fonts.googleapis.com;
font-src 'self' https://fonts.gstatic.com;
img-src 'self' data:;
connect-src 'self';
object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'
```

Development ortamında `connect-src`'ye ayrıca `localhost` WebSocket adresleri eklenir: Visual Studio'nun "tarayıcıyı yenile" özelliği başka bir porttan bağlanır.

**Bilerek gevşek bırakılanlar** (bugün kapatmak sayfaları kırar):

| Gevşek kısım | Neden | Nasıl kapatılır |
|---|---|---|
| `script-src 'unsafe-inline'` | View'larda inline `<script>` blokları (Admin grafikleri, kargo kabul formu, takip sayfaları) ve `onclick="return confirm(...)"` öznitelikleri var. Inline olay özniteliklerine nonce verilemez. | Tüm inline kodu `wwwroot/js` altındaki dosyalara taşı, olayları `addEventListener` ile bağla, sonra `'unsafe-inline'`'ı kaldır (gerekirse kalan bloklara nonce). |
| `style-src 'unsafe-inline'` | Tailwind Play CDN stili çalışma anında `<style>` olarak ekler; view'larda `style="..."` var. | Tailwind'i derlenmiş CSS dosyasına çevir, `style=""` özniteliklerini sınıflara taşı. |
| `img-src data:` | Kabul fişindeki QR kodu `data:image/png` olarak gömülü; Bootstrap da `data:` SVG kullanır. | Gerekirse QR'ı ayrı bir resim adresinden sun. |

**Testlerle korunan kurallar**

- **Yansıma testleri** (uygulamayı çalıştırmadan, derlenmiş controller'ları tarar):
  - Her alan controller'ı kendi base controller'ından türer; base'ler alan + rol kilidini taşır.
  - Durum değiştiren her POST `[ValidateAntiForgeryToken]` taşır.
  - `[AllowAnonymous]` sadece izin listesindeki yerlerde bulunur: giriş, kayıt, erişim reddi, takip.
  - Giriş POST'u `login` politikasını, takip controller'ı `public-tracking` politikasını taşır.
- **Middleware birim testleri:** başlıklar yazılıyor; var olan başlık ezilmiyor; hata anında `Response.Clear()` sonrasında da başlıklar geliyor; Production CSP'sinde `localhost` yok.
- **Uçtan uca elle doğrulananlar** (geliştirme DB'sinin geçici bir kopyasında, gerçek HTTP istekleriyle):
  - Rol ve alan erişimi, şube ve müşteri kapsamı, IDOR'da 404.
  - Anti-forgery token'sız POST'un reddedilmesi.
  - İstek sınırları (giriş: 10 → 429, takip: 20 → 429).
  - Hesap kilidi, kullanıcı tespiti (user enumeration) mesajları, open redirect.
  - Cookie bayrakları, güvenlik başlıkları.
  - Headless Chrome ile 10 sayfada 0 CSP ihlali.

---

## Kurulum

### Önkoşullar

- **.NET 10 SDK.** Sürüm [`global.json`](global.json) içinde; aynı ana sürümün daha yeni bir özellik bandı da kabul edilir.
- **SQL Server.** LocalDB, Express ya da Developer sürümü olabilir.
- **Visual Studio 2022 (17.14+) veya 2026.** `.slnx` çözüm dosyasını açabilen bir sürüm gerekir. İstersen sadece `dotnet` CLI ile de çalışır.

### 1. Klonla

```powershell
git clone https://github.com/Cihaansaahin/CargoTrack.git
cd CargoTrack
```

### 2. Bağlantı cümlesi

[`CargoTrack.WebUI/appsettings.json`](CargoTrack.WebUI/appsettings.json) içindeki `ConnectionStrings:DefaultConnection` varsayılan olarak yerel SQL Server'a **Windows kimlik doğrulamasıyla** bağlanır (`Server=.`, veritabanı `CargoTrackDb`). Sunucu adın farklıysa burayı değiştir. Örneğin LocalDB için `Server=(localdb)\MSSQLLocalDB`.

### 3. Gizli ayarlar (User Secrets)

Şifreler ve anahtarlar **repoda değildir**. Bunları WebUI projesinin User Secrets'ına ekle.

**Visual Studio ile:** Solution Explorer'da `CargoTrack.WebUI`'ye sağ tıkla → **Manage User Secrets** → açılan `secrets.json` dosyasına yaz:

```json
{
  "AdminUser:Password": "<admin-şifresi>",
  "DeliveryCode:HmacKey": "<base64-anahtar>",
  "DemoUsers:Password": "<demo-hesap-şifresi>"
}
```

**CLI ile:**

```powershell
dotnet user-secrets set "AdminUser:Password" "<admin-şifresi>" --project CargoTrack.WebUI
dotnet user-secrets set "DeliveryCode:HmacKey" "<base64-anahtar>" --project CargoTrack.WebUI
dotnet user-secrets set "DemoUsers:Password" "<demo-hesap-şifresi>" --project CargoTrack.WebUI
```

| Anahtar | Ne işe yarar | Eksikse |
|---|---|---|
| `AdminUser:Password` | İlk açılışta oluşturulan admin hesabının şifresi (şifre kurallarına uymalı) | Admin hesabı yoksa uygulama açılmaz |
| `DeliveryCode:HmacKey` | Teslim kodu HMAC anahtarı: **Base64, en az 32 bayt** | Uygulama açılmaz (anahtarsız "çalışıyor gibi" görünmesin diye) |
| `DemoUsers:Password` | Sadece Development: demo personel ve müşteri hesaplarının ortak şifresi | Demo hesaplar oluşturulmaz (uyarı loglanır), demo kargolar yine oluşur |

Rastgele bir HMAC anahtarı üretmek için (PowerShell 7+):

```powershell
[Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
```

> Production'da bu değerler User Secrets yerine ortam değişkeni ya da bir anahtar kasasından verilir. Ortam değişkeninde `:` yerine `__` kullanılır, örneğin `DeliveryCode__HmacKey`.

### 4. Veritabanı (migration)

Migration'lar `CargoTrack.DataAccess` projesinde.

**Visual Studio → Package Manager Console:**

```powershell
Update-Database -Project CargoTrack.DataAccess -StartupProject CargoTrack.WebUI
```

**CLI:** `dotnet-ef` aracı kurulu değilse önce `dotnet tool install --global dotnet-ef` çalıştır.

```powershell
dotnet ef database update --project CargoTrack.DataAccess --startup-project CargoTrack.WebUI
```

81 il migration ile gelir.

### 5. Çalıştır

Visual Studio'da `CargoTrack.WebUI`'yi başlangıç projesi yap ve **F5** ile çalıştır. CLI için:

```powershell
dotnet run --project CargoTrack.WebUI --launch-profile https
```

Uygulama https://localhost:7173 adresinde açılır.

### Açılışta otomatik veri (seed)

Seed **idempotent**tir: her açılışta çalışır, var olanı tekrar eklemez.

| Ne | Ortam |
|---|---|
| Fiyat tarifesi + ek hizmet ücretleri | Her ortam |
| Roller (`Admin`, `Manager`, `User`) + admin hesabı | Her ortam |
| Demo transfer merkezleri (3) ve şubeler (6) | Sadece Development |
| Demo müşteriler (8), şube personeli, giriş hesapları, 29 kargo | Sadece Development |

Demo kargolar gerçek iş kurallarıyla (fiyat, SLA, durum makinesi) ve bugüne göre geriye dönük tarihlerle üretilir. **Production'da demo verisi oluşmaz.**

---

## Demo

### Hesaplar

Tüm demo hesapların şifresi, `DemoUsers:Password` ile **senin belirlediğin** şifredir.

| Rol | E-posta | Kapsam |
|---|---|---|
| Admin | `admin@cargotrack.com` (appsettings'teki `AdminUser:Email`; şifre `AdminUser:Password`) | Tüm sistem |
| Manager | `kadikoy.mudur@cargotrack.demo` | Kadıköy Şubesi (IST-KAD) |
| Manager | `cankaya.mudur@cargotrack.demo` | Çankaya Şubesi (ANK-CAN) |
| Manager | `konak.mudur@cargotrack.demo` | Konak Şubesi (IZM-KON) |
| User | `ayse.yilmaz@cargotrack.demo` | Ayşe Yılmaz'ın kargoları |
| User | `mehmet.demir@cargotrack.demo` | Mehmet Demir'in kargoları |
| User | `zeynep.kaya@cargotrack.demo` | Zeynep Kaya'nın kargoları |

### Demo kargo senaryoları (29 kargo)

| Senaryo | Adet |
|---|---|
| Zamanında teslim | 7 |
| Geç teslim (transfer merkezinde beklemiş) | 2 |
| 1 başarısız denemeden sonra teslim | 2 |
| 2 başarısız denemeden sonra teslim | 1 |
| 3 denemede iade, iade tamamlandı | 1 |
| 3 denemede iade, iade sürecinde | 1 |
| 1 başarısız deneme, yeniden dağıtım bekliyor | 2 |
| Dağıtımda | 3 |
| Varış şubesinde | 2 |
| Transfer merkezinde | 3 |
| Gönderici şubesinde | 2 |
| Bugün kabul edildi | 3 |

Aktif kargoların bir kısmı tahmini teslim tarihini geçmiştir. Böylece "geciken" kartları ve "Geciken şubeler" raporu boş kalmaz.

**IDOR denemesi için:** Zeynep, Ayşe'den kendisine gelen kargoyu görür. Ayşe'nin Elif'e gönderdiği kargonun Id'sini adres çubuğuna yazarsa 404 alır.

### Önerilen demo akışı

1. **Kargo kabul:** `kadikoy.mudur` ile giriş yap → Kargo Kabul. Gönderici olarak Deniz Öztürk'ü, alıcı olarak Ayşe Yılmaz'ı seç (müşteriyi telefonla bulursun). İkisi de Kadıköy'de olduğu için transfer merkezi atlanır ve tüm akışı tek müdür hesabıyla yürütebilirsin. Fiyat teklifini gör → kabul et.
2. **Fiş:** Açılan kabul fişinde takip numarası ve **QR kod** var.
3. **Herkese açık takip:** Çıkış yap (ya da gizli pencere aç). `/takip` sayfasına takip numarasını yaz ya da QR'ı okut. Adlar maskeli görünür.
4. **Varış şubesine getir:** Kargo detayında durumu sırayla "Gönderici şubesinde" → "Varış şubesinde" yap. Farklı illerde kargoyu çıkış şubesi transfer merkezine gönderir, varış şubesi teslim alır; transfer merkezleri arası aktarmayı Admin yapar.
5. **Dağıtıma çıkar:** Kargo dağıtıma çıkınca alıcıya 6 haneli kod "SMS" olarak gider. Geliştirmede gerçek SMS yoktur: kod uygulama loguna `[SMS SİMÜLASYONU]` satırı olarak düşer (Visual Studio → Output → ASP.NET Core Web Server). Bu işi `LogSmsSender` yapar.
6. **Teslim:** Kodla teslim et. İstersen önce yanlış kod dene ya da "teslim edilemedi" bildir; 3. başarısız denemede kargo kendiliğinden iadeye düşer.
7. **Müşteri paneli:** Alıcı müşteri ile (ör. `ayse.yilmaz`) giriş yap, kargonun geçmişini gör.
8. **Admin:** Admin ile giriş yap; Genel Bakış, Raporlar ve İşlem Kayıtları ekranlarında az önce yaptığın her adımın izini gör.

---

## Testler

**Visual Studio:** Test → Test Explorer → **Run All**. **CLI:** çözüm klasöründe şunu çalıştır:

```powershell
dotnet test
```

| Proje | Test sayısı | Kapsam |
|---|---|---|
| `CargoTrack.Business.Tests` | 286 | Fiyat, SLA, takip numarası, durum makinesi, hareket kuralları, teslim kodu ve deneme sınırları, maskeleme, QR, rapor ve dashboard hesapları, audit farkı, müşteri rolü, demo zaman çizelgesi (haftanın her günü), fiyat kuralları (tarife doğrulama, ekspres ≥ standart), kullanıcı koruma kuralları (kendi hesabı, son yönetici, kilit, şifre tekrarı) |
| `CargoTrack.WebUI.Tests` | 72 | Güvenlik bekçileri: alan / rol kilidi, anti-forgery, AllowAnonymous izin listesi, rate limit politikaları, güvenlik başlıkları ve CSP; durum paleti, `status.css` ve durum rozeti TagHelper'ı |
| **Toplam** | **358** | |

Sayılar `[Theory]` satırlarını da içerir. Testler DB gerektirmez.

---

## Bilinen eksikler ve ileri adımlar

- **CSP `'unsafe-inline'`:** Inline script ve olay öznitelikleri JS dosyalarına taşınınca kaldırılabilir (bkz. [Güvenlik](#güvenlik)).
- **Tailwind Play CDN:** Geliştirme amaçlıdır. Derlenmiş CSS dosyasına geçilmeli; bu hem performans hem CSP için gerekli.
- **Hesap kilidi mesajı:** "Hesabınız kilitlendi" mesajı, o e-postayla bir hesap olduğunu belli eder. Kullanıcıya ne olduğunu açıkça söylemek için bilinçli seçilmiş bir takastır.
- **QR linki:** Kabul fişindeki adres şu an gelen isteğin adresinden üretiliyor. Canlıda yapılandırılmış bir genel adres (ör. `PublicSite:BaseUrl`) ve dar bir `AllowedHosts` kullanılmalı.
- **Proxy / load balancer arkasında:** IP bazlı sınırlar için `ForwardedHeaders` ayarlanmalı; yoksa tüm kullanıcılar tek IP'den geliyor görünür.
- **SMS:** Gerçek sağlayıcı yok, `LogSmsSender` mesajı loga yazar. Gerçek sağlayıcı için `ISmsSender`'ın yeni bir uygulaması yazılır ve kaydında tek satır değişir.
- **Fiyat satırlarında concurrency token yok:** Aynı satırı aynı anda düzenleyen iki yöneticiden son kaydeden kazanır; iki değişiklik de işlem kayıtlarında görünür.
- **Müşteri hesabı ↔ eski müşteri kaydı birleştirme:** Kendi kaydolan bir müşteri, şubede daha önce açılmış aynı kişinin kaydıyla otomatik birleşmez. Güvenli birleştirme için telefon (SMS) doğrulaması gerekir.
- **Demo verisi ve işlem kayıtları:** Demo kargolar seed ile üretildiği için onlara ait işlem kayıtları (audit log) yok; işlem kayıtları uygulamada yapılan gerçek işlemlerle dolar.

---

## Lisans / not

Bu proje **eğitim amaçlı bir case çalışmasıdır**. Gerçek bir kargo firmasıyla ilgisi yoktur. Demo verisindeki kişi, adres ve telefonlar uydurmadır.

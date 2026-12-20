# CinemaTicketingSystem — DDD İnceleme Raporu

Tarih: 2026-12-17 · Kapsam: `main` dalı, .NET 11 + RabbitMQ.Client sürümü.

## Durum (2026-12-17, `ddd-review-fixes` dalı)

Aşağıdaki 15 bulgunun hepsi için düzeltme yapıldı. Doğrulama: 226 birim/entegrasyon testi, `.http` senaryoları
(21 istek) ve çalışan API'ye karşı 38 kural kontrolü; hepsi geçti.

> **Sonradan değişen:** Bu rapor o günkü durumu anlatır. 10. bulgunun düzeltmesi daha sonra sadeleştirildi:
> aggregate'ler artık integration event'i `AddIntegrationEvent` ile kendileri üretir, arada domain event → integration
> event çeviren handler yoktur ve event tanımları `Domain/BoundedContexts/{Context}/IntegrationEvents` altındadır.
> Güncel hali: [events.md](events.md).

| # | Bulgu | Önem | Düzeltme | Nasıl doğrulandı |
|---|---|---|---|---|
| 1 | Aynı koltuk iki kullanıcıya tutulabiliyordu | Kritik | `SeatAvailabilityService` (domain servisi) + hold oluşturulduğu anda süreli + `UX_SeatHolds_Screening_Seat` unique index | API: ikinci kullanıcı `409` alıyor; birim testi |
| 2 | Ödeme doğrulanmıyordu | Kritik | Issuance varlığı, sahibi, ödenmişliği ve tutarı kontrol ediliyor; tutar Ticketing'den geliyor | API: `404` / `400` / `409`; satır yazılmıyor |
| 3 | Tek biletli issuance `500` | Yüksek | `TotalPrice` her zaman yeni `Price` nesnesi | API: `201`; birim testi |
| 4 | Ödeme sonrası bilet onayı kaybolabiliyordu | Yüksek | Transactional outbox + tüketicide 3 deneme + dead-letter kuyruğu | API: RabbitMQ kapalıyken ödeme, açılınca onay; zehirli mesaj dead-letter'da |
| 5 | Kapasite hesabı yanlış | Yüksek | `SeatAvailabilityService.CountAvailableSeats` koltuk sayıyor (rezervasyon + satılmış) | Birim testi |
| 6 | Rezervasyon süre kuralları dağınık | Orta | `ReservationRules` (6 saat son rezervasyon, 4 saat önce sona erme); mesaj `{0}` parametreli | Mevcut testler |
| 7 | Onaylanmamış hold expire olmuyordu | Orta | `ExpiresAt` oluşturulurken atanıyor; süresi dolan hold koltuğu serbest bırakıyor | API + birim testi |
| 8 | Kurallar application katmanındaydı | Orta | `SeatAvailabilityService`, `ReservationEligibilityPolicy`, `MovieHallCompatibilityService` domain'de | Derleme + testler |
| 9 | Ticketing, Catalog'u doğrudan okuyordu | Orta | `ICatalogQueryService` silindi; koltuk sayısı Scheduling snapshot'ından | Senaryo |
| 10 | Integration event'ler domain modeline bağlıydı | Orta | Yalnızca ilkel tipler, `Application.Contracts/IntegrationEvents`; aggregate yalnızca domain event üretiyor | Senaryo + loglar |
| 11 | Shared kernel altyapıya bağımlıydı | Orta | MediatR kaldırıldı (kendi `DomainEventDispatcher`); `Options` Application.Contracts'a taşındı | Derleme |
| 12 | Public setter'lar | Düşük | `Purchase`, snapshot'lar, `User.UserName`, `RefreshToken` kapatıldı; navigation'lar `protected set` | Derleme + testler |
| 13 | Zaman doğrudan okunuyordu | Düşük | `DomainClock` (hep UTC, testte değiştirilebilir) | Birim testleri |
| 14 | Belirsiz adlandırma | Düşük | `HoldStatus { Pending, Confirmed, Expired }`, `TicketIssuanceAppService`, hata mesajları | — |
| 15 | Ölü model | Düşük | Her domain event loglanıyor; `MovieAssignedToHallEvent` silindi, `TicketIssuanceCreatedEvent` üretiliyor; rezervasyondan bilet endpoint'i açıldı; `ValidationFilter<T>` tipleri düzeltildi | Senaryo + loglar |

**İkinci tur: ilk turda bırakılanlar da düzeltildi**

| Konu | Düzeltme | Nasıl doğrulandı |
|---|---|---|
| Salonda olmayan koltuk tutulabiliyordu | Koltuk düzeni Catalog → Scheduling → Ticketing event'leriyle taşınıyor; `ScheduledMovieShow.EnsureSeatsExist` | API: `Z9` için `400` |
| Ticketing, Scheduling'i senkron sorguluyordu | Ticketing kendi `ScheduledMovieShow` kopyasını tutuyor (`MovieScheduledIntegrationEvent`); `IScheduleQueryService` silindi | Senaryo |
| Lazy loading / `virtual` navigation | Proxy'ler kaldırıldı; aggregate'ler `AutoInclude` ile bütün yükleniyor | Senaryo + testler |
| `IGenericRepository` ad-hoc predicate'ler | `WhereAsync`, `GetAsync`, `ExistsAsync`, `CountAsync(predicate)`, `DeleteRangeAsync(predicate)`, `GetPagedAsync` kaldırıldı; yerine specification | Derleme |
| Rezervasyonu sona erdiren iş yoktu | `TicketingMaintenanceHostedService` (varsayılan 60 sn): rezervasyonu `Expired` yapar, süresi dolan hold'ları siler; süresi geçmiş rezervasyon iş çalışmadan da koltuğu tutmaz | API: süre geçince durum `Expired`, başka kullanıcı koltuğu tutabiliyor |
| Onaylanan rezervasyonun hold'ları kalıyordu | `ReservationConfirmedEvent` handler'ı hold'ları aynı transaction'da siliyor | API: onaydan sonra 0 hold |
| Eşzamanlı hold denenmemişti | — | API: 10 turda aynı anda iki istek; her turda tam bir kazanan, 10/10'unda unique index devreye girdi |
| Dolu koltuk senaryosu API'de denenmemişti | — | API: rezerve koltuk için `409` |
| Okunamayan istek `500` dönüyordu | `BadRequestExceptionHandler`: bozuk JSON / geçersiz GUID için `400` | API |
| NU1903 güvenlik uyarısı | `Microsoft.Bcl.Cryptography` 11.0.1'e sabitlendi | Derleme uyarısız |
| `tr.json` eksik mesajlar | 43 anahtarın hepsi iki dilde var | — |

Eski veritabanları için: `AddScheduledMovieShowsAndHallSeats` migration'ı mevcut salon ve programları yeni tablolara
kopyalar; eski sürümden kalma bir veritabanında denendi.

**Üçüncü tur: loglar ve veritabanı satır satır kontrol edilirken bulunanlar (düzeltildi)**

| Bulgu | Düzeltme |
|---|---|
| Ödenmiş rezervasyon `Confirmed` kalıyor, sonra iş tarafından `Expired` yapılacaktı | `TicketIssuance.ReservationId` + `Reservation.Complete()`; ödeme onayında rezervasyon `Completed` olur |
| `ReservationSeat`, hold'un `SeatPosition` nesnesini paylaşıyordu (EF uyarısı) | Kurucuda kopyalanıyor |
| Domain event logunda koleksiyonlar okunmuyor, tarih biçimi thread'e göre değişiyordu | Payload JSON olarak loglanıyor |
| "received" satırı "published" satırından önce çıkıyordu | Gönderimden önce `publishing`, broker onayından sonra `confirmed` loglanıyor |
| Bilet tutarı kolonlarında precision belirtilmemişti (EF uyarısı) | `HasPrecision(18, 2)`; mevcut kolonla aynı, şema değişmedi |
| İç içe koleksiyon yüklemede EF uyarısı | `SplitQuery` açıkça seçildi |

Sonuç: tam senaryoda uygulama hiç `warn` / `fail` satırı üretmiyor.

**Dördüncü tur: "yapıda mantık hatası var mı?" sorusuyla yapılan yeni inceleme (2026-12-18)**

İlk dördü çalışan API'de yeniden üretildi, sonra düzeltildi; hepsi düzeltmeden sonra yeniden sınandı.

| Bulgu | Düzeltme | Nasıl doğrulandı |
|---|---|---|
| Aynı koltuk iki müşteriye satılabiliyordu: ödenmemiş kesim koltuğu korumuyor, ödeme anında koltuk yeniden doğrulanmıyordu | Kesim oluşturulduğu andan itibaren koltuğu tutar (10 dk ödeme süresi); hold'lar kesimle aynı transaction'da silinir; `LiveTicketSeats` unique index'li görünümü | API: ikinci müşteri `409`; süre dolunca koltuk açılıyor; satılmış koltuk için tek onaylı kesim |
| Aynı müşteri aynı koltuk için iki kez ücretlendirilebiliyordu | Ödeme bekleyen kesim herkesi engeller; `Purchases.TicketIssuanceId` unique index | API: ikinci kesim reddediliyor; aynı anda iki ödemeden biri `409` ve iade |
| Geçmiş tarihe bilet satılıyordu; "belirli bir günün seansı" modelde yoktu | `ScreeningPeriod` (programın oynadığı günler) → Ticketing kopyası; `ScheduledMovieShow.EnsureCanBeBooked` | API: geçmiş, dönem dışı ve başlamış seans için `400` |
| Hold iptali müşterinin tüm hold'larını siliyordu | İptal bir seansı adlandırır (`CancelSeatHoldRequest`) | API: diğer günün hold'u kalıyor |
| Seans çakışma kuralı application katmanında ve yarışa açıktı | `HallProgramPolicy` (domain servisi) + `CinemaHallSnapshot.ProgramVersion` eşzamanlılık belirteci | API: aynı anda iki çakışan seanstan biri `409`, 5/5 tur |
| Gece yarısını aşan seans yanlış hesaplanıyordu | `ShowTime.ConflictsWith` dakikaları gece yarısından sayar, günü sarar | Birim testi + API: 23:30 seansı varken 00:30 reddediliyor |
| Film çıkış tarihi programlamayı etkilemiyordu | `MovieCreatedIntegrationEvent` tarihi taşır; çıkıştan önce programlanamaz | API: `400` |
| Kart bilgileri alınıp atılıyor, `Purchase`'ın durumu yoktu | `IPaymentGateway`; `Purchase.PaymentReference`, `Status` (`Completed`, `Refunded`) | API: reddedilen kart `402`, kayıt oluşmuyor |
| Ticketing ↔ Purchases çift yönlü bağımlıydı (senkron sorgu + event) | Purchases kendi `PaymentRequest` kopyasını tutuyor; iki yön de event | Senaryo |
| Ödeme alınıp bilet onaylanamazsa para müşteride kalmıyordu | Telafi: `PurchaseRejectedIntegrationEvent` → iade, `Refunded` | API: iptal edilmiş kesime ödeme → satın alma `Refunded` |
| Salon adı kuralı iki yerde iki farklı yazılmıştı | `Cinema.HasHallNamed` tek tanım, harf duyarsız | API: farklı harf büyüklüğüyle aynı ad `400` |
| Şifre uzunluğu üç yerde üç değerdi | `AccountConst`; validator, `Password` ve Identity aynı sabiti kullanıyor | API: 6 ve 19 karakter `400` |
| Value object paylaşımı üçüncü kez çıktı (`Purchase` ↔ `PaymentRequest`) | `Price.Copy()`, `SeatPosition.Copy()`; aggregate'ler kendilerine verileni kopyalayarak saklıyor | Birim testi; senaryoda EF uyarısı yok |
| Eşzamanlı çakışma `500` dönüyordu | `ConflictExceptionHandler`: `409` | API |

Doğrulama: 239 test, `.http` senaryoları 21/21 (uygulama logunda `warn`/`fail` yok), çalışan API'ye karşı 65 kural
kontrolü. Eski veritabanında (çifte satılmış koltuklar içeren) migration denendi: fazladan satışlar iptal edildi,
kısıt oluşturuldu.

**Hâlâ açık olanlar**
- Saat dilimi yok: seans saati (19:00) yerel saattir, `DomainClock` UTC'dir ve ikisi doğrudan karşılaştırılır.
  Tek saat dilimli bir kurulumda sonuç birkaç saat kayar.
- Ödeme sağlayıcısı bir taklittir (`FakePaymentGateway`); gerçek bir sağlayıcı aynı arayüzle eklenmeli.
- Aynı salona aynı anda eklenen iki seans çakışmasa bile biri `409` alır ve yeniden denemelidir (iyimser kilit).
- Bu sürümden önce programlanmış seansların gösterim dönemi "her zaman" (2000–2099) olarak işaretlendi.
- 13 domain event'in handler'ı yok. Bunlar bildirim niteliğinde; `DomainEventDispatcher` her birini logluyor.
  İhtiyaç doğmadan handler eklemek yerine böyle bırakıldı.
- Salona sonradan koltuk eklenirse (`CinemaHall.AddSeat`) Scheduling ve Ticketing kopyaları güncellenmez; bunun
  için bir endpoint de event de yok.
- Program değişirse (`Schedule.UpdateShowTime`) Ticketing kopyası güncellenmez; bunun da endpoint'i yok.
- Hold ile bilet arasında tutar değişmez varsayılıyor: bilet fiyatı `ScheduledMovieShow` kopyasından alınır.
- Gerçek (üretim) veritabanında hiçbir şey çalıştırılmadı; tüm doğrulama yerel container'larda yapıldı.

**6. bulgu için düzeltme:** ilk raporda "üç farklı değer" denmişti. 6 saat (son rezervasyon anı) ile 4 saat
(rezervasyonun sona ermesi) iki ayrı ve birbiriyle tutarlı kuralmış; yanlış olan yalnızca mesajdaki "2 saat" ve
iki sabitin aynı adı taşımasıydı. Değerler korunup `ReservationRules` altında adlandırıldı.

Aşağıdaki bölümler bulguların **düzeltme öncesi** hâlini anlatır.

---

## A. Hatalı kurgulanmış iş kuralları

### 1. Aynı koltuk iki kullanıcıya tutulabiliyor — Kritik, doğrulandı

**Ne oluyor:** İki farklı kullanıcı aynı seans ve tarih için A3 ve A4'ü tuttu; ikisi de `204` aldı.
`Ticketing.SeatHolds` tablosunda aynı iki koltuk için 4 satır, 2 müşteri oluştu. İkisi de hold'u onayladı (`204`).
Sonra ikisi de bilet oluştururken `400 "The selected seat A4 is already taken"` aldı: koltuk kimseye satılamadı.

**Neden:**
- `SeatHoldAppService.CreateAsync` (`CinemaTicketingSystem.Application/Ticketing/SeatHoldAppService.cs:25`) çakışmayı
  `ActiveSeatHoldsByScheduleAndDateSpec` ile arıyor. Bu spec yalnızca `Status == HoldStatus.Hold && ExpiresAt > now`
  olanları getiriyor.
- Yeni hold `Status = Active`, `ExpiresAt = null` ile oluşuyor (`SeatHold.cs:28`), yani başkasına görünmüyor.
- `ConfirmAsync` (`SeatHoldAppService.cs:71-77`) onaylarken çakışmayı tekrar kontrol etmiyor.
- Veritabanında koltuk için unique index ya da concurrency token yok (tek unique index `RefreshToken.Token`).

**DDD açısından:** "Bir koltuk aynı seansta tek kişide olabilir" kuralının sahibi yok. `SeatHold` tek koltuğu temsil
ettiği için kuralı kendi içinde koruyamıyor; kural application servisinde bir sorguya bırakılmış.

**Öneri:** Kuralı bir domain servisine (ya da seans başına koltuk durumunu tutan bir aggregate'e) taşı; hold'u
oluşturulduğu anda süreli ve görünür yap; `(ScheduledMovieShowId, ScreeningDate, Row, Number)` üzerine unique index ekle.

### 2. Ödeme, bilet ve tutar doğrulanmadan kabul ediliyor — Kritik, doğrulandı

**Ne oluyor:** Var olmayan rastgele bir `ticketIssuanceId` ve `1 TRY` tutarla `POST /api/v1/purchases` çağrıldı;
`204` döndü ve `Purchases.Purchases` tablosuna satır yazıldı (2 → 3).

**Neden:** `PurchaseAppService.Create` (`CinemaTicketingSystem.Application/Purchase/PurchaseAppService.cs:21-24`)
issuance'ın var olduğunu, kullanıcıya ait olduğunu ve tutarın issuance tutarıyla eşleştiğini kontrol etmiyor.
Tutar istemciden geliyor; kodda `//TODO` notu var.

**DDD açısından:** `Purchase` aggregate'i geçersiz durumda oluşturulabiliyor. Ayrıca tüm alanları public setter
(`Purchase.cs:29-35`), yani oluşturulduktan sonra da serbestçe değiştirilebilir.

**Öneri:** Tutarı istemciden alma; Ticketing'den (issuance toplamı) al. Purchase oluşturulmadan önce issuance'ın
varlığını ve sahibini doğrula. Setter'ları kapat.

### 3. Tek biletli issuance her zaman 500 dönüyor — Yüksek, doğrulandı

**Ne oluyor:** Tek koltuk tutulup onaylandı; `POST /api/v1/ticketing/issuance` `500` döndü. Log:
`The property 'TicketIssuanceId' belongs to the type 'TicketIssuance.TotalPrice#Price', but is being used with an
instance of type 'Ticket.Price#Price'.` İki koltukla aynı akış çalışıyor.

**Neden:** `TicketIssuance.CalculateTotalPrice` (`TicketIssuance.cs:102-110`) fiyatları
`Aggregate((total, next) => total + next)` ile topluyor. Tek bilet varsa `Aggregate` toplama yapmadan biletin kendi
`Price` nesnesini döndürüyor; `TotalPrice` ile `Ticket.Price` aynı nesneyi paylaşıyor ve EF Core bunu reddediyor.

**DDD açısından:** Value object paylaşılmamalı, kopyalanmalı. Hata persistence'ta patlıyor ama kaynağı domain'de.

**Öneri:** Toplamı her zaman yeni bir `Price` olarak üret (ör. sıfır değerinden başlayan toplama).

### 4. Ödeme alındıktan sonra bilet onayı kaybolabiliyor — Yüksek

**Ne oluyor:** 2. maddedeki sahte ödemede `PurchaseCreatedIntegrationEventHandler` `Sequence contains no elements`
hatası verdi (`PurchaseCreatedIntegrationEventHandler.cs:21`, `SingleAsync`). Mesaj tekrar kuyruğa alınmadı, düştü.
Ödeme kaydı duruyor, karşılığında onaylanmış bilet yok. Bu kısım doğrulandı.

**Aynı sonucu doğuran, denenmemiş iki yol daha var (kod okuması):**
- Integration event kayıttan *sonra* yayınlanıyor (`DomainEventsInterceptor.cs:44-66`). RabbitMQ o anda kapalıysa
  ödeme commit edilmiş, event hiç gönderilmemiş olur.
- Handler geçici bir hatayla (ör. veritabanı) düşerse retry ya da dead-letter yok.

**Öneri:** Outbox: integration event'i aynı transaction'da bir tabloya yaz, ayrı bir işleyici yayınlasın.
Tüketici tarafında retry + dead-letter kuyruğu.

### 5. Rezervasyon kapasite hesabı yanlış — Yüksek, kod okuması

`ReservationAppService.Confirm` (`ReservationAppService.cs:136-138`):

```csharp
int reservationCount = reservationList.Count;                       // rezervasyon adedi
int availableSeatCount = catalogInfo.Data!.SeatCount - reservationCount;
```

Koltuk sayısından rezervasyon *adedi* çıkarılıyor; rezerve edilen *koltuk* sayısı çıkarılmalı. 10 koltukluk
salonda 5'er koltuklu 2 rezervasyon varken hesap "8 boş koltuk" der. Satılmış biletler de hesaba girmiyor.

### 6. Rezervasyon süresi kuralı üç yerde üç farklı değer — Orta

| Yer | Değer |
|---|---|
| `ReservationEligibilityPolicy.cs:14` | `ReservationCutoffHours = 6` (seansa 6 saatten az kaldıysa reddet) |
| `Reservation.cs:17` | `ReservationCutoffHours = -4` (`ExpirationTime` = seans − 4 saat) |
| `Resources/en.json:24` | "Reservations cannot be made **2 hours** before or after the show." |

Veritabanında görüldü: 19:00 seansı için `ExpirationTime = 15:00`. Aynı kavram iki katmanda iki ayrı sabitle
tanımlanmış, kullanıcıya gösterilen mesaj üçüncü bir değer söylüyor.

### 7. Onaylanmamış hold hiç expire olmuyor — Orta, kod okuması

`SeatHold` oluşturulurken `ExpiresAt` atanmıyor; `IsExpired()` (`SeatHold.cs:59-61`) `DateTime.UtcNow > null`
karşılaştırması yaptığı için hep `false` döner. Süre yalnızca `ConfirmHold()` içinde başlıyor (`SeatHold.cs:47`).
Kullanıcı onaylamazsa hold sonsuza kadar kalır. `HoldStatus.Expired` değeri hiçbir yerde atanmıyor.

---

## B. Tasarım sorunları

### 8. İş kuralları application katmanında

- Koltuk çakışma mantığı `ReservationAppService.Create` ve `TicketPurchaseAppService.Create` içinde neredeyse aynı
  kodla iki kez yazılmış; biri kullanıcının kendi hold'larını hariç tutuyordu, diğeri tutmuyordu (düzeltildi).
- `ReservationEligibilityPolicy` ve `MovieHallCompatibilityService` `IDomainService` uyguluyor ama
  `CinemaTicketingSystem.Application` projesinde duruyor.
- Sonuç: 5. ve 6. maddelerdeki tutarsızlıklar. Kuralın tek bir sahibi olsaydı oluşmazdı.

### 9. Context sınırı application katmanında deliniyor

Ticketing servisleri `ICatalogQueryService` üzerinden Catalog aggregate'lerini (`Movie`, `Cinema`) doğrudan okuyor
(`ReservationAppService.cs:24`, `TicketIssuanceAppService.cs:24`). Scheduling aynı ihtiyacı snapshot + integration
event ile çözüyor. İki farklı entegrasyon tarzı var; Ticketing, Catalog'un iç modeline bağımlı.

### 10. Integration event'ler domain modeline bağlı

- `MovieCreatedIntegrationEvent` `Duration`, `PurchaseCreatedIntegrationEvent` `PayerId` taşıyor. Bunlar domain
  value object'leri; sözleşme domain modeli değişince kırılır.
- Aggregate'ler integration event'i doğrudan üretiyor (`AggregateRoot.AddIntegrationEvent`, `AggregateRoot.cs:32`).
- `CinemaHallCreatedEvent` ile `CinemaHallCreatedIntegrationEvent`, `MovieCreatedEvent` ile
  `MovieCreatedIntegrationEvent` aynı veriyi iki kez taşıyor.
- `PurchaseCreatedIntegrationEvent` `Purchases/DomainEvents` klasöründe.

Daha temiz kurgu: aggregate yalnızca domain event üretir; application'daki bir handler bunu ilkel tiplerden oluşan
integration event'e çevirir.

### 11. Shared kernel altyapıya bağımlı

- `IDomainEvent : INotification`, `IIntegrationEvent : INotification` (`CinemaTicketingSytem.Domain.Core/IDomainEvent.cs`):
  domain katmanı MediatR'a bağımlı.
- `Options/TokenOption.cs`, `ClientTokenOption.cs`, `Client.cs`: JWT ve istemci ayarları kernel'de.

### 12. Kapsülleme eksikleri

Public setter: `Purchase` (tüm alanlar), `MovieSnapshot.Duration`, `CinemaHallSnapshot.SeatCount`, `User.UserName`,
`RefreshToken.Token/Expiration/UserId`. Lazy loading için `virtual` navigation'lar ve geri referanslar
(`Seat.CinemaHall`, `CinemaHall.Cinema`, `ReservationSeat.Reservation`) domain'e sızmış.

### 13. Zaman doğrudan okunuyor

14 domain dosyası saati doğrudan okuyor; çoğu `DateTime.UtcNow`, `Schedule` ise `DateTime.Now` / `DateTime.Today` kullanıyor
(`Schedule.cs:48,57,75`): yerel saat ile UTC karışık. Zamanı dışarıdan almak (`TimeProvider` ya da parametre)
hem tutarlılık hem test için gerekli.

### 14. Dil (ubiquitous language) belirsiz

- `HoldStatus { Active, Hold, Expired }`: onaylanmış hold'un adı `Hold`; yeni oluşan `Active` aslında aktif sayılmıyor.
- `ActiveSeatHoldsByScheduleAndDateSpec` adındaki "Active", `HoldStatus.Active` değil `HoldStatus.Hold` arıyor.
- `TicketPurchaseAppService` sınıfı `TicketIssuanceAppService.cs` dosyasında; "purchase" ve "issuance" karışıyor.
- Kopyala-yapıştır mesajlar: `PayerId` "ContentManagerId cannot be empty" (`PayerId.cs:14`), `CustomerId` "UserId cannot be empty".

### 15. Ölü model

- 15 domain event'ten 14'ünü dinleyen yok.
- `MovieAssignedToHallEvent` ve `TicketIssuanceCreatedEvent` tanımlı ama hiçbir aggregate üretmiyor.
- `CreateTicketIssuanceFromReservationTicketsEndpoint` yazılmış ama route grubuna eklenmemiş; rezervasyondan bilete
  geçiş API'den yapılamıyor.
- Birkaç endpoint'te `ValidationFilter<T>` yanlış tiple bağlı, validator'lar çalışmıyor.

---

## Event logları

Olaylar şu satırlarla loglanır (`Information`):

```
[DomainEvent] PurchaseCreatedEvent raised, 1 handler(s): PurchaseCreatedEvent { ... }
[IntegrationEvent] PurchaseCreatedIntegrationEvent stored in outbox (<id>): {"purchaseId":...}
[DomainEvent] PurchaseCreatedEvent handled by PurchaseCreatedEventHandler
[IntegrationEvent] PurchaseCreatedIntegrationEvent published to RabbitMQ (<id>)
[IntegrationEvent] PurchaseCreatedIntegrationEvent received from RabbitMQ (<id>)
[DomainEvent] TicketIssuanceConfirmedEvent raised, 1 handler(s): ...
[IntegrationEvent] PurchaseCreatedIntegrationEvent handled by PurchaseCreatedIntegrationEventHandler (<id>)
```

Görsel harita: [events-infographic.svg](events-infographic.svg). Bağlam haritası: [context-map.md](context-map.md).

# 10. Uçtan Uca Senaryo

`CinemaTicketingSystem.Host/https/00-full-scenario.http` dosyasındaki 21 isteğin her birinde sistemde ne olduğu.
Dosyayı çalıştırıp uygulama logunu bu belgeyle birlikte okumak, önceki belgelerdeki her kavramı çalışırken
gösterir.

## Genel akış

```mermaid
flowchart LR
    A["A. Üyelik<br/>1–2"] --> B["B. Katalog<br/>3–8"] --> C["C. Program<br/>9–10"] --> D["D. Rezervasyon<br/>11–17"] --> E["E. Bilet<br/>18–20"] --> F["F. Ödeme<br/>21"]
```

| Bölüm | Context | Ne gösterir |
|---|---|---|
| A | Accounts | Kimlik; sonraki isteklerde yalnızca `UserId` dolaşır |
| B | Catalog → Scheduling | İki integration event, iki kopya model |
| C | Scheduling → Ticketing | Domain servisi; seansın Ticketing'e kopyalanması |
| D | Ticketing, Purchases | Durum makineleri; aynı transaction'da çalışan domain event handler'ları |
| E | Ticketing | Hold'dan doğrudan bilet |
| F | Purchases → Ticketing | Kopya üzerinden ödeme kontrolü, outbox, idempotent tüketici |

## A. Üyelik

| # | İstek | Ne olur |
|---|---|---|
| 1 | `POST /accounts/auth/signup` | `User` oluşturulur. `Email`, `UserName`, `Password` value object'leri kendi kurallarını uygular. |
| 2 | `POST /accounts/auth/signin` | JWT üretilir; içinde kullanıcı kimliği vardır. `RefreshToken` kaydedilir. |

Bundan sonra `Authorization: Bearer ...` başlığı taşıyan her istekte Ticketing ve Purchases, kullanıcıyı yalnızca
bu kimlikle tanır (`CustomerId`, `PayerId`). Accounts bir daha sorgulanmaz.

## B. Katalog

| # | İstek | Ne olur |
|---|---|---|
| 3 | `POST /catalogs/cinemas` | `Cinema` aggregate'i oluşur. Event yok. |
| 4 | `GET /catalogs/cinemas` | Okuma. |
| 5 | `POST /catalogs/cinemas/{id}/hall` | `cinema.AddHall(hall)`; 7 koltuklu salon. **İlk integration event.** |
| 6 | `GET /catalogs/cinemas/{id}/hall` | Okuma. |
| 7 | `POST /catalogs/movies` | `Movie` oluşur. **İkinci integration event.** |
| 8 | `GET /catalogs/movies` | Okuma. |

5. istekte log:

```
[DomainEvent] CinemaHallCreatedEvent raised, 1 handler(s): {...}
[IntegrationEvent] CinemaHallCreatedIntegrationEvent stored in outbox (<id>): {"hallId":"...","supportedTechnologies":3,"seatCount":7,"seats":["A:1",...]}
[DomainEvent] CinemaHallCreatedEvent handled by CinemaHallCreatedEventHandler
[IntegrationEvent] CinemaHallCreatedIntegrationEvent publishing to RabbitMQ (<id>)
[IntegrationEvent] CinemaHallCreatedIntegrationEvent received from RabbitMQ (<id>)
[IntegrationEvent] CinemaHallCreatedIntegrationEvent confirmed by RabbitMQ, outbox row closed (<id>)
[IntegrationEvent] CinemaHallCreatedIntegrationEvent handled by CinemaHallCreatedIntegrationEventHandler (<id>)
```

İlk üç satır isteğin içinde, aynı transaction'da olur. Son dört satır istek `204` döndükten sonra, arka planda.
Sonuç: Scheduling şemasında bir `CinemaHallSnapshot` satırı.

Bakılacak yer: `supportedTechnologies: 3`. Catalog'da bir enum olan değer (`Standard | IMAX`), context sınırını
bir tamsayı olarak geçer.

## C. Program

| # | İstek | Ne olur |
|---|---|---|
| 9 | `POST /schedules/halls/{hallId}/movies` | 1,5 sn bekleme, sonra `Schedule` oluşur: her gün 19:00, filmin çıkış tarihinden itibaren 60 gün. **Üçüncü integration event.** |
| 10 | `GET /schedules/halls/{hallId}/movies` | Okuma; `scheduleId` alınır. |

9\. istekte Scheduling kendi kopyalarına bakar, Catalog'a gitmez:

1. `MovieSnapshot` ve `CinemaHallSnapshot` yüklenir. Yoksa "film/salon bulunamadı": event henüz gelmemiştir.
   Bekleme bu yüzdendir.
2. `MovieHallCompatibilityService`: salon filmin teknolojisini destekliyor mu?
3. Bitiş saati verilmediği için film süresinden hesaplanır: 19:00 + 90 dk = 20:30.
4. `HallProgramPolicy`: film çıkış tarihinden önce programlanıyor mu; aynı salonda ortak günü olan başka bir
   seansla çakışıyor mu?
5. `new Schedule(...)` → `MovieScheduledEvent` → handler salon kopyasından koltukları alır →
   `MovieScheduledIntegrationEvent` outbox'a.

Sonuç: Ticketing şemasında bir `ScheduledMovieShow` satırı (19:00–20:30, gösterim günleri, 100 TRY, 7 koltuk). Bundan sonra
Ticketing hiçbir context'e soru sormaz.

## D. Rezervasyon

| # | İstek | Aggregate | Durum değişimi |
|---|---|---|---|
| 11 | `POST /ticketing/seatholds` (A2, B2) | 2 × `SeatHold` | → `Pending`, 5 dk |
| 12 | `POST /ticketing/seatholds/confirm` | 2 × `SeatHold` | `Pending` → `Confirmed`, 5 dk daha |
| 13 | `POST /ticketing/reservation` | `Reservation` | → `Created`, 2 koltuk |
| 14 | `POST /ticketing/reservation/confirm/{id}` | `Reservation` + hold'lar | `Created` → `Confirmed`; hold'lar silinir |
| 15 | `POST /ticketing/seatholds/cancel` | — | Bu seansın hold'ları iptal edilir; kalmamıştır |
| 16 | `POST /ticketing/reservation/{id}/issuance` | `TicketIssuance` | → `Created`, 2 bilet, 200 TRY, 10 dk ödeme süresi |
| 17 | `POST /purchases` | `Purchase` | 1,5 sn bekleme, ödeme; ardından bilet ve rezervasyon tamamlanır |

**11. istek** — koltuk tutma. Sırayla:
1. `ScheduledMovieShow` var mı? (yoksa 404)
2. `show.EnsureCanBeBooked`: seçilen gün gösterimin günlerinden biri mi, seans henüz başlamadı mı? (400)
3. `show.EnsureSeatsExist`: A2 ve B2 bu salonda var mı? (`Z9` istenseydi 400)
4. `SeatAvailabilityService.EnsureSeatsAreFree`: satılmış, ödeme bekleyen, rezerve ya da başkası tarafından
   tutulmuş mu? (409)
5. Her koltuk için bir `SeatHold` oluşur. Aynı anda başka biri aynı koltuğu aldıysa unique index reddeder (409).

**14. istek** — onay. Tek transaction'da iki aggregate türü değişir:

```
[DomainEvent] ReservationConfirmedEvent raised, 1 handler(s): {...}
[DomainEvent] ReservationConfirmedEvent handled by ReservationConfirmedEventHandler
```

Handler, rezerve edilen koltukların hold'larını siler. Rezervasyon artık koltuğu kendisi korur. Sona erme zamanı
yazılır: seans günü 19:00 − 4 saat = 15:00.

**17. istek** — rezervasyonun ödemesi. F bölümündeki akışın aynısı; ek olarak rezervasyon tamamlanır:

```
[DomainEvent] TicketIssuanceConfirmedEvent raised, 1 handler(s): {..., "ReservationId":"..."}
[DomainEvent] TicketIssuanceConfirmedEvent handled by TicketIssuanceConfirmedEventDomainEventHandler
[DomainEvent] ReservationCompletedEvent raised, 0 handler(s): {...}
```

Bir handler'ın yaptığı değişiklik (rezervasyonu tamamlamak) yeni bir domain event üretmiştir; dağıtıcı onu da
aynı transaction içinde işler.

## E. Bilet (rezervasyonsuz)

| # | İstek | Ne olur |
|---|---|---|
| 18 | `POST /ticketing/seatholds` (A1, B1) | 2 hold, `Pending` |
| 19 | `POST /ticketing/seatholds/confirm` | `Confirmed` |
| 20 | `POST /ticketing/issuance` | `TicketIssuance` oluşur: 2 bilet × 100 TRY = 200 TRY |

20\. istekte bilet fiyatı Ticketing'in kendi kopyasından (`ScheduledMovieShow.TicketPrice`) gelir. Aynı transaction'da
hold'lar silinir: koltuğu artık bilet kesimi korur. Kesim `Created` durumundadır ve 10 dakika ödeme bekler;
ödenmezse koltuk serbest kalır. Aynı anda `TicketIssuanceCreatedIntegrationEvent` Purchases'a gider ve orada bir
`PaymentRequest` oluşur.

3 bilet alınsaydı toplam 300 değil 270 TRY olurdu (%10 indirim); kural `TicketIssuance`'ın içindedir.

## F. Ödeme

| # | İstek | Ne olur |
|---|---|---|
| 21 | `POST /purchases` | 1,5 sn bekleme (ödeme talebi Purchases'a ulaşsın); ödeme alınır; bilet arka planda onaylanır |

```mermaid
sequenceDiagram
    participant C as İstemci
    participant P as Purchases
    participant G as Ödeme sağlayıcısı
    participant MQ as RabbitMQ
    participant T as Ticketing

    C->>P: POST /purchases (200 TRY)
    P->>P: PaymentRequest.EnsurePayable (kendi kopyası:<br/>sahibi, tutar, son ödeme anı)
    P->>G: kartı çek
    G-->>P: onay + referans
    P->>P: new Purchase(...) → PurchaseCreatedEvent → outbox
    P-->>C: 204
    P->>MQ: PurchaseCreatedIntegrationEvent
    MQ->>T: mesaj
    T->>T: ticketIssuance.Confirm()
    T->>T: handler: rezervasyonu tamamla
```

Purchases bu istekte Ticketing'i çağırmaz. Kart bilgisi saklanmaz; yalnızca sağlayıcının referansı tutulur.
Projedeki sağlayıcı bir taklittir (`FakePaymentGateway`): `4000000000000002` dışındaki her kartı onaylar.

Reddedilen durumlar (denenebilir):

| İstek | Yanıt |
|---|---|
| Var olmayan `ticketIssuanceId` | 404 |
| Başka müşterinin bilet kesimi | 404 |
| Tutar bilet toplamından farklı | 400 |
| Aynı bilet kesimini ikinci kez ödemek | 409 |
| Ödeme süresi (10 dk) dolduktan sonra ödemek | 409 |
| Sağlayıcının reddettiği kart (`4000000000000002`) | 402 |

## Senaryo bittiğinde veritabanı

| Tablo | Durum |
|---|---|
| `Ticketing.Reservations` | 1 satır, `Completed`, koltuklar A2 ve B2 |
| `Ticketing.TicketIssuance` | 2 satır, ikisi de `Confirmed`, 200'er TRY; biri rezervasyona bağlı |
| `Ticketing.Tickets` | 4 satır: A1, B1, A2, B2 |
| `Purchases.Purchases` | 2 satır |
| `Purchases.PaymentRequests` | 2 satır, ikisi de `Paid` |
| `Ticketing.SeatHolds` | Boş: rezervasyon onayında ve bilet kesiminde silindi |
| `messaging.OutboxMessages` | 7 satır, hepsi yayınlanmış: salon, film, program, 2 bilet kesimi, 2 ödeme |
| `scheduling.CinemaHallSnapshots`, `MovieSnapshot` | Birer kopya |
| `Ticketing.ScheduledMovieShows` | 1 kopya |

## Derste canlı denenebilecekler

| Deney | Nasıl | Gösterdiği |
|---|---|---|
| Çifte hold | İki farklı kullanıcıyla aynı koltuğu tut | Domain servisi → 409 |
| Olmayan koltuk | `Z9` koltuğunu tut | `ScheduledMovieShow.EnsureSeatsExist` → 400 |
| Eventual consistency | 9. istekteki beklemeyi kaldır | "Film bulunamadı" alınabilir: kopya henüz gelmemiş olabilir |
| Outbox | RabbitMQ'yu durdur, ödeme yap, tekrar başlat | İstek 204; outbox satırı bekler; broker gelince bilet onaylanır |
| Hold süresi | Hold'u onaylamadan 5 dakika bekle | Onay reddedilir; koltuk başkasına açılır |
| Ödeme süresi | Bilet kes, 10 dakika ödeme yapma | Ödeme `409`; kesim iptal edilir, koltuk serbest kalır |
| Çifte sipariş | Aynı hold'larla bilet kesmeyi iki kez çağır | İkincisi reddedilir |
| Geçmiş tarih | `screeningDate` olarak dünü gönder | 400: gösterim günleri dışında ya da seans başlamış |
| Reddedilen kart | Ödemede `4000000000000002` kullan | 402; satın alma kaydı oluşmaz |
| İndirim | 3 koltuk tutup bilet kes | Toplam 270 TRY |
| Yanlış tutar | Ödemede 1 TRY gönder | 400: tutar bilet toplamıyla eşleşmiyor |

## Hangi kavram hangi istekte?

| Kavram | İstek |
|---|---|
| Value object kuralı | 1 (e-posta, şifre) |
| Aggregate root üzerinden değişiklik | 5 (`cinema.AddHall`) |
| Domain event → integration event | 5, 7, 9, 16, 17, 20, 21 |
| Anti-corruption layer / kopya model | 5, 7, 9, 16, 20 (tüketici tarafı) |
| Domain servisi | 9 (uyumluluk), 11, 13, 14, 16, 20 (koltuk uygunluğu) |
| Durum makinesi | 11–14 |
| Aynı transaction'da domain event handler'ı | 14, 17, 21 |
| Outbox ve idempotent tüketici | 5, 7, 9, 16, 17, 20, 21 |

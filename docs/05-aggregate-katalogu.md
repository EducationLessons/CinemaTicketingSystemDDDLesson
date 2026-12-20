# 6. Aggregate Kataloğu

Her aggregate için: içinde ne var, hangi kuralı koruyor, hangi event'leri üretiyor.

"Değişmez" (invariant): aggregate'in her işlemden sonra doğru kalması gereken kural.

## Catalog

### Cinema

| | |
|---|---|
| Root | `Cinema` |
| İçinde | `CinemaHall` (entity) → `Seat` (entity) → `SeatPosition`; `Address` (value object) |
| Dosya | `BoundedContexts/Catalog/Cinema.cs` |

| Değişmez | Nerede |
|---|---|
| Bir sinemada aynı adlı iki salon olamaz | `Cinema.AddHall` → `CinemaHallAlreadyExistsException` |
| Bir salonda aynı konumda iki koltuk olamaz | `CinemaHall.AddSeat` → `SeatAlreadyExistsException` |
| Salonun kapasitesi koltuk sayısıdır | `CinemaHall.Capacity` (hesaplanır, saklanmaz) |
| Adres alanları boş olamaz | `Address` kurucusu |

Event: `CinemaHallCreatedIntegrationEvent` (`AddHall`). Salonun koltuk düzenini de taşır.

Neden salon ayrı bir aggregate değil? "Aynı adlı iki salon olamaz" kuralı sinemanın tüm salonlarına bakmayı
gerektirir; bu yüzden salonlar sinemanın içindedir.

### Movie

| | |
|---|---|
| Root | `Movie` |
| İçinde | `Duration` (value object) |
| Dosya | `BoundedContexts/Catalog/Movie.cs` |

| Değişmez | Nerede |
|---|---|
| Başlık ve poster adresi zorunlu | `SetTitle`, `SetPosterImageUrl` |
| Süre 0 ile 600 dakika arası | `Duration` kurucusu |
| Film, en erken gösterim tarihinden önce vizyona giremez | `StartShowing` |

Event'ler: `MovieCreatedIntegrationEvent` (kurucu), `MovieShowingStartedEvent`, `MovieShowingEndedEvent`.

## Scheduling

### Schedule

| | |
|---|---|
| Root | `Schedule` |
| İçinde | `ShowTime`, `ScreeningPeriod`, `Price` (value object) |
| Başka aggregate'lere bağ | `MovieId`, `HallId` (yalnızca kimlik) |
| Dosya | `BoundedContexts/Scheduling/Schedule.cs` |

| Değişmez | Nerede |
|---|---|
| Film ve salon kimliği boş olamaz | Kurucu |
| Bitiş saati açıkça verilmişse başlangıçtan sonra olmalı; süreden hesaplanan seans gece yarısını aşabilir | `ShowTime.Create` |
| Son gösterim günü ilkinden önce olamaz | `ScreeningPeriod` kurucusu |

Aggregate'in dışında, ama Scheduling'in kuralları:

| Kural | Nerede |
|---|---|
| Salon filmin teknolojisini desteklemeli; IMAX için en az 100 koltuk | `MovieHallCompatibilityService` (domain servisi) |
| Seans süresi filmin süresiyle eşleşmeli | `MovieSnapshot.IsValidDuration` |
| Aynı salonda, ortak günü olan seanslar çakışamaz (30 dakika temizlik dahil, gece yarısını aşan seanslar dahil) | `HallProgramPolicy` (domain servisi), `ShowTime.ConflictsWith` |
| Film, en erken gösterim tarihinden önce programlanamaz | `HallProgramPolicy`, `MovieSnapshot.CanBeScreenedFrom` |
| Aynı salonun programını aynı anda iki istek değiştiremez | `CinemaHallSnapshot.ProgramVersion` (eşzamanlılık belirteci) |

Event: `MovieScheduledIntegrationEvent` (kurucu), `MovieShowTimeChangedIntegrationEvent` (`UpdateShowTime`).

### MovieSnapshot, CinemaHallSnapshot

Catalog'dan gelen bilgilerin Scheduling'deki kopyaları. Kimlikleri kaynak nesnenin kimliğidir. Yalnızca integration
event handler'ları tarafından oluşturulurlar; bir kullanıcı isteği onları değiştirmez.

| Kopya | Alanlar |
|---|---|
| `MovieSnapshot` | `Duration`, `SupportedTechnology`, `EarliestScreeningDate` |
| `CinemaHallSnapshot` | `SeatCount`, `SupportedTechnologies`, `Seats` (`SeatLayout`), `ProgramVersion` |

## Ticketing

### ScheduledMovieShow

Scheduling'deki bir seansın Ticketing'deki kopyası. Kimliği programın kimliğidir.

| Alan | Ne için |
|---|---|
| `StartTime`, `EndTime` | Seans başladı mı; rezervasyon için geç mi |
| `FirstScreeningDate`, `LastScreeningDate` | Seçilen gün bu gösterimin günlerinden biri mi |
| `TicketPrice` | Bilet fiyatı |
| `HallSeats` (`SeatLayout`) | İstenen koltuk bu salonda var mı |

Kurallar: `EnsureSeatsExist` — salonda olmayan koltuk tutulamaz. `EnsureCanBeBooked` — yalnızca gösterimin
oynadığı bir gün ve henüz başlamamış bir seans için koltuk alınabilir.

### ShowMovie

Catalog'daki bir filmin Ticketing'deki kopyası: yalnızca başlık. Kimliği filmin kimliğidir. Catalog'un
`MovieCreatedIntegrationEvent`'inden oluşur; aynı event'ten Scheduling kendi `MovieSnapshot`'ını üretir.

Okunduğu yer: koltuk haritası sorgusu (`GET /ticketing/shows/{id}/seats`, `ShowSeatsAppService`). Müşteri koltuk
seçmeden önce film adını, seans saatini, fiyatı ve her koltuğun boş olup olmadığını buradan görür; sorgu yalnızca
Ticketing'in kendi verisini kullanır, başka context'e sormaz.

### SeatHold

| | |
|---|---|
| Root | `SeatHold` |
| İçinde | `SeatPosition`, `CustomerId` |
| Kapsam | **Tek koltuk.** İki koltuk tutmak iki `SeatHold` demektir. |
| Dosya | `BoundedContexts/Ticketing/Holds/SeatHold.cs` |

Durumlar:

```mermaid
stateDiagram-v2
    [*] --> Pending: koltuk seçildi (5 dk)
    Pending --> Confirmed: ConfirmHold() (5 dk daha)
    Pending --> [*]: süre doldu / iptal
    Confirmed --> [*]: rezervasyon onaylandı, bilet kesildi, süre doldu ya da iptal
```

| Değişmez | Nerede |
|---|---|
| Hold oluşturulduğu andan itibaren sürelidir | Kurucu: `ExpiresAt = şimdi + 5 dk` |
| Süresi dolan hold onaylanamaz | `ConfirmHold` → `SeatHoldExpired` |
| Yalnızca onaylı ve süresi dolmamış hold rezervasyona ya da bilete dönüşür | `CanBeConvertedToReservationOrPurchase` |

Event'ler: `SeatHoldStartedEvent`, `SeatHoldConfirmedEvent`.

Bir hold silinerek biter; kalıcı bir "bitti" durumu yoktur. Süresi dolanları arka plan işi siler.

### Reservation

| | |
|---|---|
| Root | `Reservation` |
| İçinde | `ReservationSeat` (entity) → `SeatPosition` |
| Dosya | `BoundedContexts/Ticketing/Reservations/Reservation.cs` |

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Confirmed: Confirm()
    Confirmed --> Completed: biletleri ödendi
    Confirmed --> Expired: seanstan 4 saat önce
    Confirmed --> Cancelled: Cancel()
    Created --> Cancelled: Cancel()
```

| Değişmez | Nerede |
|---|---|
| En çok 10 koltuk | `AddSeat` |
| Aynı koltuk iki kez eklenemez | `AddSeat` |
| Koltuksuz rezervasyon onaylanamaz | `Confirm` |
| Onaylanınca sona erme zamanı belirlenir: seans − 4 saat | `Confirm`, `ReservationRules.ExpiresBeforeShowHours` |
| Yalnızca onaylı rezervasyon tamamlanabilir | `Complete` |
| Süresi dolmuş rezervasyon iptal edilemez | `Cancel` |

Aggregate dışındaki kural: rezervasyon seanstan en az 6 saat önce yapılır (`ReservationEligibilityPolicy`,
`ReservationRules.BookingCutoffHours`).

Event'ler: `ReservationCreatedEvent`, `SeatReservedEvent`, `SeatReservationReleasedEvent`,
`ReservationConfirmedEvent`, `ReservationCompletedEvent`, `ReservationCancelledEvent`, `ReservationExpiredEvent`.

### TicketIssuance

| | |
|---|---|
| Root | `TicketIssuance` |
| İçinde | `Ticket` (entity) → `SeatPosition`, `Price`; `TotalPrice` |
| Başka aggregate'lere bağ | `ScheduledMovieShowId`, `ReservationId` (isteğe bağlı) |
| Dosya | `BoundedContexts/Ticketing/Issuance/TicketIssuance.cs` |

```mermaid
stateDiagram-v2
    [*] --> Created: biletler kesildi, 10 dk ödeme bekleniyor
    Created --> Confirmed: ödeme geldi
    Created --> Cancelled: ödeme süresi doldu
```

| Değişmez | Nerede |
|---|---|
| En çok 10 bilet | `AddTicket` |
| Aynı koltuk için iki bilet olamaz | `AddTicket` |
| Toplam, biletlerin toplamıdır; 3 ve üzeri bilette %10 indirim | `CalculateTotalPrice`, `ApplyBulkDiscountIfEligible` |
| Kesim oluşturulduğu andan itibaren koltuğu tutar: önce ödeme süresince, ödenince kalıcı olarak | `OccupiesSeat`, `PaymentWindowMinutes` |
| Onay tekrarlanabilir: ikinci kez çağrılırsa hiçbir şey değişmez | `Confirm` |
| İptal edilmiş kesim onaylanamaz; ödenmiş kesim iptal edilemez | `Confirm`, `Cancel` |
| Bilet bir kez kullanılır | `Ticket.MarkAsUsed` |

Domain event'ler: `TicketIssuanceConfirmedEvent`, `TicketReleasedEvent`, `TicketUsedEvent`. Integration event'ler:
`TicketIssuanceCreatedIntegrationEvent`, `TicketIssuanceCancelledIntegrationEvent`,
`PurchaseRejectedIntegrationEvent`.

Koltuğun sahipliği el değiştirir: hold → bilet kesimi. Kesim oluşturulurken hold'lar aynı transaction'da silinir;
o andan sonra koltuğu kesim korur. Ödeme süresi (10 dakika) dolarsa koltuk yeniden serbesttir ve kesim iptal
edilir. Aynı koltuk için ikinci bir kesim, aynı müşteriden gelse bile reddedilir.

## Purchases

### PaymentRequest

Ticketing'deki bir bilet kesiminin Purchases'taki kopyası: ödenmeyi bekleyen şey. Kimliği bilet kesiminin
kimliğidir. `TicketIssuanceCreatedIntegrationEvent` ile oluşur.

| Alan | Ne için |
|---|---|
| `PayerId` | Ödemeyi yalnızca borçlusu yapabilir |
| `AmountDue` | Ödenen tutar tam olarak bu olmalı |
| `PaymentDueUtc` | Bu andan sonra ödeme kabul edilmez |
| `Status` | `Open`, `Paid`, `Cancelled` |

Kural: `EnsurePayable` — bir kez, zamanında ve tam tutarla ödenir.

### Purchase

| | |
|---|---|
| Root | `Purchase` |
| İçinde | `PayerId`, `Price` |
| Başka aggregate'lere bağ | `TicketIssuanceId` |
| Dosya | `BoundedContexts/Purchases/Purchase.cs` |

```mermaid
stateDiagram-v2
    [*] --> Completed: ödeme sağlayıcısı onayladı
    Completed --> Refunded: Ticketing bileti onaylayamadı
```

| Değişmez | Nerede |
|---|---|
| Ödeyen, tutar, bilet kesimi ve sağlayıcının ödeme referansı zorunlu | Kurucu |
| Alanları dışarıdan değiştirilemez | Tüm setter'lar `private` |
| İade tekrarlanabilir: ikinci kez çağrılırsa hiçbir şey değişmez | `Refund` |

Kart bilgileri saklanmaz; ödeme sağlayıcısına (`IPaymentGateway`) verilir ve yalnızca dönen referans tutulur.
Bir bilet kesimi için tek satın alma olabilir (`Purchases.TicketIssuanceId` üzerinde unique index).

Event'ler: `PurchaseCreatedIntegrationEvent` (kurucu), `PurchaseRefundedEvent`.

## Accounts

### User, RefreshToken

| Aggregate | İçinde | Not |
|---|---|---|
| `User` | `Email`, `UserName`, `Password` | Saklama ASP.NET Identity ile (`AppUser`); `AccountRepository` ikisi arasında çevirir |
| `RefreshToken` | `Token`, `Expiration`, `UserId` | Kimliği `UserId`'dir: kullanıcı başına bir tane |

## Birden çok aggregate'i ilgilendiren kurallar

Bunlar hiçbir aggregate'in içinde değildir; domain servisinde durur.

| Kural | Servis | Çağıran |
|---|---|---|
| Bir koltuk aynı seansta tek müşteride olabilir | `SeatAvailabilityService.EnsureSeatsAreFree` | Hold, rezervasyon ve bilet servisleri |
| Boş koltuk sayısı = salon − (satılmış + ödeme bekleyen + rezerve) | `SeatAvailabilityService.CountAvailableSeats` | Rezervasyon onayı |
| Bir salonun seansları çakışmaz; film çıkış tarihinden önce programlanmaz | `HallProgramPolicy.EnsureCanBeScheduled` | Programlama |
| Rezerve koltukların onaylı hold'u olmalı | `ReservationEligibilityPolicy.ValidateOwnershipAndValidity` | Rezervasyon onayı |

"Bir koltuk tek müşteride" kuralının son savunma hattı veritabanındadır; aynı anda gelen iki istekten biri reddedilir.

| Aşama | Kısıt |
|---|---|
| Koltuk tutma | `Ticketing.SeatHolds` üzerinde `(ScheduledMovieShowId, ScreeningDate, Row, Number)` unique index |
| Bilet kesme ve satış | `Ticketing.LiveTicketSeats`: iptal edilmemiş kesimlerin biletleri üzerinde unique index'li görünüm (indexed view) |
| Ödeme | `Purchases.Purchases.TicketIssuanceId` unique index |
| Programlama | `CinemaHallSnapshot.ProgramVersion` eşzamanlılık belirteci |

## Özet tablo

| Context | Aggregate | İç entity | Durum makinesi | Event sayısı |
|---|---|---|---|---|
| Catalog | `Cinema` | `CinemaHall`, `Seat` | — | 1 |
| Catalog | `Movie` | — | — | 3 |
| Scheduling | `Schedule` | — | — | 1 |
| Scheduling | `MovieSnapshot`, `CinemaHallSnapshot` | — | — | 0 |
| Ticketing | `ScheduledMovieShow` | — | — | 0 |
| Ticketing | `ShowMovie` | — | — | 0 |
| Ticketing | `SeatHold` | — | Pending → Confirmed | 2 |
| Ticketing | `Reservation` | `ReservationSeat` | Created → Confirmed → Completed / Expired / Cancelled | 7 |
| Ticketing | `TicketIssuance` | `Ticket` | Created → Confirmed / Cancelled | 6 |
| Purchases | `PaymentRequest` | — | Open → Paid / Cancelled | 0 |
| Purchases | `Purchase` | — | Completed → Refunded | 2 |
| Accounts | `User`, `RefreshToken` | — | — | 0 |

Event sayısı, aggregate'in ürettiği domain ve integration event'lerin toplamıdır.

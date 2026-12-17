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

Event: `CinemaHallCreatedEvent` (`AddHall`). Salonun koltuk düzenini de taşır.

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

Event'ler: `MovieCreatedEvent` (kurucu), `MovieShowingStartedEvent`, `MovieShowingEndedEvent`.

## Scheduling

### Schedule

| | |
|---|---|
| Root | `Schedule` |
| İçinde | `ShowTime`, `Price` (value object) |
| Başka aggregate'lere bağ | `MovieId`, `HallId` (yalnızca kimlik) |
| Dosya | `BoundedContexts/Scheduling/Schedule.cs` |

| Değişmez | Nerede |
|---|---|
| Film ve salon kimliği boş olamaz | Kurucu |
| Seans başlangıcı bitişinden önce | `ShowTime.Create` |

Aggregate'in dışında, ama Scheduling'in kuralları:

| Kural | Nerede |
|---|---|
| Salon filmin teknolojisini desteklemeli; IMAX için en az 100 koltuk | `MovieHallCompatibilityService` (domain servisi) |
| Seans süresi filmin süresiyle eşleşmeli | `MovieSnapshot.IsValidDuration` |
| Aynı salonda seanslar çakışamaz (30 dakika temizlik dahil) | `ShowTime.ConflictsWith`, `ScheduleAppService` içinde tüm seanslara karşı |

Event: `MovieScheduledEvent` (kurucu).

### MovieSnapshot, CinemaHallSnapshot

Catalog'dan gelen bilgilerin Scheduling'deki kopyaları. Kimlikleri kaynak nesnenin kimliğidir. Yalnızca integration
event handler'ları tarafından oluşturulurlar; bir kullanıcı isteği onları değiştirmez.

| Kopya | Alanlar |
|---|---|
| `MovieSnapshot` | `Duration`, `SupportedTechnology` |
| `CinemaHallSnapshot` | `SeatCount`, `SupportedTechnologies`, `Seats` (`SeatLayout`) |

## Ticketing

### ScheduledMovieShow

Scheduling'deki bir seansın Ticketing'deki kopyası. Kimliği programın kimliğidir.

| Alan | Ne için |
|---|---|
| `StartTime`, `EndTime` | Rezervasyon için geç mi |
| `TicketPrice` | Bilet fiyatı |
| `HallSeats` (`SeatLayout`) | İstenen koltuk bu salonda var mı |

Kural: `EnsureSeatsExist` — salonda olmayan koltuk tutulamaz.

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
    Confirmed --> [*]: rezervasyon onaylandı, bilet ödendi, süre doldu ya da iptal
```

| Değişmez | Nerede |
|---|---|
| Hold oluşturulduğu andan itibaren sürelidir | Kurucu: `ExpiresAt = şimdi + 5 dk` |
| Süresi dolan hold onaylanamaz | `ConfirmHold` → `SeatHoldExpired` |
| Yalnızca onaylı ve süresi dolmamış hold rezervasyona ya da bilete dönüşür | `CanBeConvertedToReservationOrPurchase` |

Event'ler: `SeatHoldStarted`, `SeatHoldConfirmed`.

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
    Confirmed --> Canceled: Cancel()
    Created --> Canceled: Cancel()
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
`ReservationConfirmedEvent`, `ReservationCompletedEvent`, `ReservationCanceledEvent`, `ReservationExpiredEvent`.

### TicketIssuance

| | |
|---|---|
| Root | `TicketIssuance` |
| İçinde | `Ticket` (entity) → `SeatPosition`, `Price`; `TotalPrice` |
| Başka aggregate'lere bağ | `ScheduledMovieShowId`, `ReservationId` (isteğe bağlı) |
| Dosya | `BoundedContexts/Ticketing/Issuance/TicketIssuance.cs` |

```mermaid
stateDiagram-v2
    [*] --> Created: biletler kesildi, ödeme bekleniyor
    Created --> Confirmed: ödeme geldi
    Created --> Cancelled: Cancel()
```

| Değişmez | Nerede |
|---|---|
| En çok 10 bilet | `AddTicket` |
| Aynı koltuk için iki bilet olamaz | `AddTicket` |
| Toplam, biletlerin toplamıdır; 3 ve üzeri bilette %10 indirim | `CalculateTotalPrice`, `ApplyBulkDiscountIfEligible` |
| Onay tekrarlanabilir: ikinci kez çağrılırsa hiçbir şey değişmez | `Confirm` |
| Bilet bir kez kullanılır | `Ticket.MarkAsUsed` |

Event'ler: `TicketIssuanceCreatedEvent`, `TicketIssuanceConfirmedEvent`, `TicketReleasedEvent`, `TicketUsedEvent`.

Yalnızca **onaylı** bilet kesimi koltuğu "satılmış" yapar. Ödenmemiş kesim koltuğu korumaz; koltuğu o sırada
hold ya da rezervasyon korur.

## Purchases

### Purchase

| | |
|---|---|
| Root | `Purchase` |
| İçinde | `PayerId`, `Price` |
| Başka aggregate'lere bağ | `TicketIssuanceId` |
| Dosya | `BoundedContexts/Purchases/Purchase.cs` |

| Değişmez | Nerede |
|---|---|
| Ödeyen, tutar ve bilet kesimi zorunlu | Kurucu |
| Oluşturulduktan sonra değişmez | Tüm setter'lar `private` |

Aggregate dışındaki kurallar (`PurchaseAppService`): bilet kesimi var olmalı ve ödeyene ait olmalı; tutar bilet
toplamıyla eşleşmeli; aynı kesim iki kez ödenemez.

Event: `PurchaseCreatedEvent`.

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
| Boş koltuk sayısı = salon − (satılmış + rezerve) | `SeatAvailabilityService.CountAvailableSeats` | Rezervasyon onayı |
| Rezerve koltukların onaylı hold'u olmalı | `ReservationEligibilityPolicy.ValidateOwnershipAndValidity` | Rezervasyon onayı |

"Bir koltuk tek müşteride" kuralının son savunma hattı veritabanındadır: `Ticketing.SeatHolds` üzerinde
`(ScheduledMovieShowId, ScreeningDate, Row, Number)` unique index. Aynı anda gelen iki istekten biri reddedilir.

## Özet tablo

| Context | Aggregate | İç entity | Durum makinesi | Event sayısı |
|---|---|---|---|---|
| Catalog | `Cinema` | `CinemaHall`, `Seat` | — | 1 |
| Catalog | `Movie` | — | — | 3 |
| Scheduling | `Schedule` | — | — | 1 |
| Scheduling | `MovieSnapshot`, `CinemaHallSnapshot` | — | — | 0 |
| Ticketing | `ScheduledMovieShow` | — | — | 0 |
| Ticketing | `SeatHold` | — | Pending → Confirmed | 2 |
| Ticketing | `Reservation` | `ReservationSeat` | Created → Confirmed → Completed / Expired / Canceled | 7 |
| Ticketing | `TicketIssuance` | `Ticket` | Created → Confirmed / Cancelled | 4 |
| Purchases | `Purchase` | — | — | 1 |
| Accounts | `User`, `RefreshToken` | — | — | 0 |

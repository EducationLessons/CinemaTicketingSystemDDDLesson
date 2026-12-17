# 5. Taktik Tasarım

Taktik tasarım, bir bounded context'in içindeki modelin yapı taşlarıdır. Her birini projedeki bir örnekle gösterir.

| Yapı taşı | Bir cümleyle | Projede |
|---|---|---|
| Value object | Kimliği olmayan, değeriyle tanımlanan, değişmez nesne | `Price`, `SeatPosition`, `ShowTime` |
| Entity | Kimliği olan, zamanla değişen nesne | `Ticket`, `CinemaHall`, `Seat` |
| Aggregate | Birlikte tutarlı kalması gereken nesneler kümesi; tek giriş kapısı var | `Reservation`, `TicketIssuance` |
| Domain event | Alanda olmuş, önemli bir şey | `ReservationConfirmedEvent` |
| Domain servisi | Tek bir aggregate'e ait olmayan kural | `SeatAvailabilityService` |
| Repository | Aggregate'i saklayıp geri getiren koleksiyon görünümü | `IReservationRepository` |
| Specification | Adı olan, yeniden kullanılabilir sorgu ölçütü | `ConfirmedReservationsByScheduleAndDateSpec` |
| Application servisi | Kullanım senaryosunu yöneten, kural içermeyen katman | `ReservationAppService` |

## Value object

Kimliği yoktur; iki `Price(100, "TRY")` birbirinin aynısıdır. Değişmez: değiştirmek yerine yenisi oluşturulur.
Kendi kuralını kendisi korur: geçersiz bir value object var olamaz.

```csharp
// Price.cs
public Price(decimal amount, string currency)
{
    Amount = Guard.Against.Negative(amount, nameof(amount), "Amount cannot be negative.");
    Currency = Guard.Against.NullOrWhiteSpace(currency, nameof(currency), "Currency is required.")
        .ToUpperInvariant();
}

public static Price operator +(Price a, Price b)
{
    if (a.Currency != b.Currency)
        throw new InvalidOperationException("Cannot add prices with different currencies.");
    return new Price(a.Amount + b.Amount, a.Currency);
}
```

`decimal` yerine `Price` kullanmanın kazancı: TRY ile USD'yi toplamak derleme sonrası değil, kuralın yazıldığı
yerde engellenir.

| Value object | Koruduğu kural |
|---|---|
| `Price` | Tutar negatif olamaz; para birimi zorunlu; farklı para birimleri toplanamaz |
| `SeatPosition` | Sıra boş olamaz (büyük harfe çevrilir); numara pozitif |
| `Duration` | 0 ile 600 dakika arası |
| `ShowTime` | Açık bitiş saati başlangıçtan sonra; çakışma hesabı gece yarısını aşan seansları kapsar |
| `ScreeningPeriod` | Son gün ilk günden önce olamaz |
| `SeatLayout` | Bir salonun koltuk kümesi; değişmez |
| `Address` | Ülke, şehir, ilçe, sokak, posta kodu zorunlu |
| `Email`, `Password`, `UserName` | Biçim ve uzunluk kuralları |
| `CustomerId`, `PayerId`, `UserId` | Boş `Guid` olamaz; her context'in kendi kimlik tipi |

Eşitlik `ValueObject` taban sınıfında, `GetEqualityComponents()` ile tanımlanır.

**Dikkat:** bir value object örneği iki sahip arasında paylaşılmamalıdır; kopyalanmalıdır. Projede bu üç kez
hataya yol açtı (tek biletli satışta `Price`, rezervasyonda `SeatPosition`, ödemede yine `Price`); bkz.
[inceleme raporu](ddd-review.md). Kural artık koda yazılı: `Price.Copy()` ve `SeatPosition.Copy()` var, ve bir
aggregate kendisine verilen value object'in kopyasını saklar.

## Entity

Kimliği vardır; özellikleri değişse de aynı nesne kalır. İki bilet aynı koltuk ve aynı fiyatla olsa bile
farklıdır, çünkü `Id`'leri farklıdır.

```csharp
// Ticket.cs
public void MarkAsUsed()
{
    if (IsUsed)
        throw new BusinessException(ErrorCodes.TicketAlreadyUsed).AddData(TicketCode);

    IsUsed = true;
    UsedAt = DomainClock.UtcNow;
}
```

Setter'lar `private`'tır. Durum yalnızca iş anlamı taşıyan metotlarla değişir (`MarkAsUsed`), böylece kural
atlanamaz.

## Aggregate

Bir aggregate, tek bir birim gibi ele alınan nesneler kümesidir. Dışarıdan yalnızca **aggregate root**'a
erişilir; içindeki entity'lere doğrudan dokunulmaz.

```
Reservation (root)
 └── ReservationSeat (entity)
      └── SeatPosition (value object)
```

```csharp
// Reservation.cs
public void AddSeat(ReservationSeat reservationSeat)
{
    if (_reservationSeatList.Count >= MaxSeatCountPerReservation)
        throw new BusinessException(ErrorCodes.MaxSeatsPerReservation).AddData(MaxSeatCountPerReservation);

    if (_reservationSeatList.Any(s => s.SeatPosition == reservationSeat.SeatPosition))
        throw new BusinessException(ErrorCodes.SeatAlreadyReserved)...;

    _reservationSeatList.Add(reservationSeat);
    AddDomainEvent(new SeatReservedEvent(Id, ScheduledMovieShowId, CustomerId, reservationSeat.SeatPosition));
}

public IReadOnlyCollection<ReservationSeat> ReservationSeatList => _reservationSeatList.AsReadOnly();
```

Koltuk listesi dışarıya salt okunur verilir. Listeye eklemenin tek yolu `AddSeat`'tir; "en çok 10 koltuk" ve "aynı
koltuk iki kez olamaz" kuralları bu yüzden çiğnenemez.

### Aggregate tasarım kuralları

| Kural | Projede |
|---|---|
| Dışarıdan yalnızca root'a erişilir | `reservation.AddSeat(...)`; `ReservationSeat` için repository yok |
| Aggregate'ler birbirine kimlikle bağlanır | `TicketIssuance.ScheduledMovieShowId`, `Schedule.MovieId` |
| Aggregate bütün olarak yüklenir ve kaydedilir | EF'te `AutoInclude`; lazy loading yok |
| Bir transaction'da bir aggregate değiştirilir | İstisnalar domain event handler'larıyla, bilinçli; bkz. [tutarlılık](07-tutarlilik.md) |
| Küçük tutulur | `SeatHold` tek koltuk; `Reservation` yalnızca kendi koltukları |

### Aggregate sınırı nasıl seçilir?

Soru: **hangi kural, her zaman, anında doğru olmak zorunda?** O kuralın dokunduğu nesneler aynı aggregate'tedir.

- "Bir rezervasyonda en çok 10 koltuk" → koltuklar `Reservation`'ın içinde.
- "Bir sinemada aynı adlı iki salon olamaz" → salonlar `Cinema`'nın içinde.
- "Bir koltuk aynı seansta tek kişide olabilir" → bu kural `SeatHold`, `Reservation` ve `TicketIssuance`'ı
  birlikte ilgilendirir. Hepsini tek aggregate yapmak devasa bir nesne ve sürekli kilit çakışması demektir. Çözüm
  aşağıda.

## Domain servisi

Bir kural tek bir aggregate'e sığmıyorsa domain servisine konur. Durum tutmaz; aggregate'leri alır, karar verir.

```csharp
// SeatAvailabilityService.cs
public DomainResult EnsureSeatsAreFree(
    CustomerId customerId,
    IReadOnlyCollection<SeatPosition> requestedSeats,
    IReadOnlyCollection<SeatHold> seatHoldsOfScreening,
    IReadOnlyCollection<TicketIssuance> issuancesOfScreening,
    IReadOnlyCollection<Reservation> confirmedReservationsOfScreening)
```

Bir koltuk dört durumda doludur: satılmış, ödeme bekleyen bir siparişte, başkası tarafından rezerve edilmiş, ya da
başkası tarafından tutulmuş.
Kural üç aggregate'i ilgilendirdiği için hiçbirinin içinde değil, serviste durur. Üç farklı application servisi
(hold, rezervasyon, bilet) aynı servisi çağırır.

| Domain servisi | Kural |
|---|---|
| `SeatAvailabilityService` | Bir koltuk aynı seansta tek müşteride olabilir ve bir kez satılır; boş koltuk sayısı |
| `ReservationEligibilityPolicy` | Rezervasyon seanstan en az 6 saat önce yapılır; her koltuğun onaylı hold'u olmalı |
| `MovieHallCompatibilityService` | Salon filmin teknolojisini desteklemeli; IMAX için en az 100 koltuk |
| `HallProgramPolicy` | Bir salonun seansları çakışmaz; film çıkış tarihinden önce programlanmaz |

Domain servisi veritabanına gitmez. Veriyi application servisi yükler, karar için domain servisine verir.

## Repository ve specification

Repository, aggregate'ler için bir koleksiyon gibi davranır. Arayüzü domain'dedir, uygulaması altyapıda.
**Yalnızca aggregate root'ların repository'si vardır.**

Sorgu ölçütleri specification sınıflarıdır; adları iş dilindedir:

```csharp
// "Bu seansın, hâlâ geçerli olan onaylı rezervasyonları"
public ConfirmedReservationsByScheduleAndDateSpec(Guid scheduledMovieShowId, DateOnly screeningDate)
{
    DateTime utcNow = DomainClock.UtcNow;

    AddCriteria(x =>
        x.ScheduledMovieShowId == scheduledMovieShowId &&
        x.ScreeningDate == screeningDate &&
        x.Status == ReservationStatus.Confirmed &&
        x.ExpirationTime > utcNow);
}
```

Repository arayüzünde serbest `Where(predicate)` yoktur. Application katmanı rastgele sorgu yazamaz; her sorgunun
bir adı ve tek bir tanımı vardır. "Geçerli rezervasyon" tanımı değişirse tek yer değişir.

## Domain event

Aggregate, olan şeyi bir event olarak kaydeder; kimin ilgileneceğini bilmez.

```csharp
// TicketIssuance.cs
public void Confirm()
{
    if (IsConfirmed()) return;

    Status = TicketIssuanceStatus.Confirmed;
    AddDomainEvent(new TicketIssuanceConfirmedEvent(Id, CustomerId, ScheduledMovieShowId, ScreeningDate,
        TicketList.Select(t => t.SeatPosition).ToList(), ReservationId));
}
```

Bu event'in handler'ı, aynı transaction içinde koltuk hold'larını siler ve varsa rezervasyonu tamamlar.
`TicketIssuance` bunların hiçbirini bilmez. Tam liste: [events.md](events.md).

## Application servisi

Senaryoyu yönetir; kural içermez. Tipik akış:

```csharp
// ReservationAppService.Confirm (özet)
Reservation? reservation = await reservationRepository.GetByIdAsync(reservationId);      // 1. yükle
ScreeningSeatState state = await screeningSeatStateReader.LoadAsync(...);                // 2. gereken veriyi topla
DomainResult seatsAreFree = seatAvailabilityService.EnsureSeatsAreFree(...);             // 3. kuralı domain'e sor
reservation.Confirm(show.StartTime);                                                     // 4. aggregate'e söyle
await appDependencyService.UnitOfWork.SaveChangesAsync();                                // 5. kaydet
```

| Application servisi yapar | Yapmaz |
|---|---|
| Aggregate'leri yükler, kaydeder | İş kuralına karar vermez |
| Domain servislerini ve aggregate metotlarını çağırır | Aggregate'in alanlarını doğrudan değiştirmez |
| Sonucu HTTP'ye uygun yanıta çevirir | Başka context'in domain modeline dokunmaz |

## Kuralı ihlal edince ne olur?

| Durum | Mekanizma | HTTP |
|---|---|---|
| Aggregate içinde kural ihlali | `BusinessException(ErrorCodes.X)` | `BusinessExceptionHandler` → 400 |
| Domain servisi "hayır" der | `DomainResult.Failure(ErrorCodes.X, veri)` | Application servisi `AppResult.Error` döner (400 / 404 / 409) |
| Girdi biçimi hatalı | FluentValidation, `ValidationFilter<T>` | 400 |

Hata kodları `ErrorCodes` içindedir; metinleri `Resources/en.json` ve `tr.json`'dan gelir.

## Zaman

Domain `DateTime.UtcNow`'u doğrudan okumaz; `DomainClock.UtcNow` kullanır. Testte saat değiştirilebilir:

```csharp
DomainClock.Use(new FixedTimeProvider(now));
SeatHold hold = NewHold();
_clock.Advance(TimeSpan.FromMinutes(SeatHold.PendingHoldMinutes + 1));
Assert.True(hold.IsExpired());
```

Süreye bağlı kurallar (hold'un dolması, rezervasyon için geç kalmak) böylece beklemeden test edilir.

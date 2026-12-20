# 3. Context Map

Context map, bounded context'ler arasındaki ilişkileri gösterir: kim kime bağımlı, bilgi hangi yönde akıyor, hangi
desenle bağlanıyorlar. Kod değil, ilişki haritasıdır.

## Harita

```mermaid
flowchart TB
    SK["<b>Shared Kernel</b><br/>Entity, AggregateRoot, ValueObject<br/>Price, Duration, SeatPosition, SeatLayout<br/>IDomainEvent, IIntegrationEvent, DomainClock"]

    ACC["<b>Accounts</b><br/>User, RefreshToken"]
    CAT["<b>Catalog</b><br/>Cinema, Movie"]
    SCH["<b>Scheduling</b><br/>Schedule<br/>MovieSnapshot, CinemaHallSnapshot"]
    TIC["<b>Ticketing</b><br/>SeatHold, Reservation, TicketIssuance<br/>ScheduledMovieShow, ShowMovie"]
    PUR["<b>Purchases</b><br/>Purchase, PaymentRequest"]

    CAT -- "CinemaHallCreatedIntegrationEvent<br/>(U → D, Published Language + ACL)<br/>MovieCreatedIntegrationEvent<br/>(U → D, Open Host Service + Published Language → ACL)" --> SCH
    CAT -- "MovieCreatedIntegrationEvent<br/>(U → D, Open Host Service + Published Language → ACL)" --> TIC
    SCH -- "MovieScheduledIntegrationEvent<br/>(U → D, Published Language + ACL)" --> TIC
    TIC -- "TicketIssuanceCreatedIntegrationEvent<br/>TicketIssuanceCancelledIntegrationEvent<br/>PurchaseRejectedIntegrationEvent<br/>(Published Language + ACL)" --> PUR
    PUR -- "PurchaseCreatedIntegrationEvent<br/>(Published Language)" --> TIC
    ACC -. "UserId, JWT içinde<br/>(Open Host Service → Conformist)" .-> TIC
    ACC -. "UserId, JWT içinde<br/>(Open Host Service → Conformist)" .-> PUR

    SK -.- CAT
    SK -.- SCH
    SK -.- TIC
    SK -.- PUR
    SK -.- ACC
```

Düz ok: asenkron integration event. Kesikli ok: event olmayan bağımlılık. Context'ler arasında senkron çağrı yoktur. **U** upstream (bilginin kaynağı),
**D** downstream (bilgiyi kullanan). `A → B` yazımında A upstream'in, B downstream'in uyguladığı desendir.

## İlişkiler

| Upstream | Downstream | Ne akıyor | Nasıl | Desen |
|---|---|---|---|---|
| Catalog | Scheduling | Salon: koltuk sayısı, teknoloji, koltuk düzeni | `CinemaHallCreatedIntegrationEvent` | Published Language + Anti-Corruption Layer |
| Catalog | Scheduling | Film: süre, teknoloji, en erken gösterim tarihi | `MovieCreatedIntegrationEvent` | Open Host Service + Published Language → Anti-Corruption Layer |
| Catalog | Ticketing | Film: başlık | `MovieCreatedIntegrationEvent` (aynı event) | Open Host Service + Published Language → Anti-Corruption Layer |
| Scheduling | Ticketing | Seans: saat, bilet fiyatı, salonun koltukları | `MovieScheduledIntegrationEvent` | Published Language + Anti-Corruption Layer |
| Ticketing | Purchases | Ödenecek şey: kim, ne kadar, ne zamana kadar | `TicketIssuanceCreatedIntegrationEvent` | Published Language + Anti-Corruption Layer |
| Ticketing | Purchases | "Bu kesim iptal oldu, artık ödenemez" | `TicketIssuanceCancelledIntegrationEvent` | Published Language |
| Purchases | Ticketing | "Bu biletler ödendi" | `PurchaseCreatedIntegrationEvent` | Published Language |
| Ticketing | Purchases | "Bu ödemeyi onaylayamadım, iade et" | `PurchaseRejectedIntegrationEvent` | Published Language (telafi) |
| Accounts | Ticketing, Purchases | Kullanıcının kimliği | JWT'deki kullanıcı kimliği (`IUserContext`) | Open Host Service → Conformist |
| Shared Kernel | Hepsi | Temel sınıflar ve ortak value object'ler | Proje referansı | Shared Kernel |

Catalog ile Ticketing arasındaki tek ilişki film başlığıdır: Ticketing, Catalog'un herkese açık
`MovieCreatedIntegrationEvent`'ine abone olur. Salonun koltukları ise Ticketing'e Scheduling üzerinden,
`MovieScheduledIntegrationEvent` içinde ulaşır.

## Desenler ve projedeki karşılıkları

### Published Language
Context'ler arasında dolaşan mesajların ortak, belgelenmiş biçimi. Projede integration event'lerdir:
`CinemaTicketingSystem.Domain/BoundedContexts/{Context}/IntegrationEvents`. Yalnızca ilkel tipler taşırlar (`Guid`,
`int`, `decimal`, `string`, `TimeOnly`, `DateOnly`, `string[]`); hiçbir domain sınıfı içermezler.

```csharp
public record MovieCreatedIntegrationEvent(Guid MovieId, string Title, double DurationMinutes,
    int SupportedTechnology, DateOnly? EarliestScreeningDate) : IIntegrationEvent;
```

Neden ilkel tip? Catalog `Duration` sınıfını yeniden düzenlerse Scheduling etkilenmemeli. Sözleşme, iki tarafın iç
modelinden bağımsızdır.

### Anti-Corruption Layer (ACL)
Downstream context'in, upstream'in modelini kendi modeline çevirdiği katman. Projede integration event
handler'ları bu işi yapar:

| Gelen event | Çeviren | Çıkan model |
|---|---|---|
| `CinemaHallCreatedIntegrationEvent` | `CinemaHallCreatedIntegrationEventHandler` | `CinemaHallSnapshot` |
| `MovieCreatedIntegrationEvent` | `MovieCreatedIntegrationEventHandler` (Scheduling) | `MovieSnapshot` |
| `MovieCreatedIntegrationEvent` | `ShowMovieCreatedIntegrationEventHandler` (Ticketing) | `ShowMovie` |
| `MovieScheduledIntegrationEvent` | `MovieScheduledIntegrationEventHandler` | `ScheduledMovieShow` |
| `TicketIssuanceCreatedIntegrationEvent` | `TicketIssuanceCreatedIntegrationEventHandler` | `PaymentRequest` |

```csharp
// Scheduling, Catalog'un "int" olarak yolladığı değeri kendi diline çevirir
MovieSnapshot snapshot = new(message.MovieId, new Duration(message.DurationMinutes),
    (ScreeningTechnology)message.SupportedTechnology, message.EarliestScreeningDate);
```

Sonuç: Scheduling'in kodu `Movie` sınıfını hiç görmez. Catalog poster alanını silse ya da yüz yeni alan eklese
Scheduling derlenmeye devam eder.

### İki yönlü ilişki ve telafi
Ticketing ile Purchases birbirine iki yönde de event gönderir; hiçbiri diğerini çağırmaz.

1. Ticketing bilet keser → `TicketIssuanceCreatedIntegrationEvent` → Purchases kendi `PaymentRequest` kopyasını oluşturur.
2. Müşteri öder → Purchases yalnızca kendi kopyasına bakar (sahibi, tutar, son ödeme anı) → `PurchaseCreatedIntegrationEvent`.
3. Ticketing bileti onaylar.

İki context aynı transaction'da olmadığı için bir boşluk vardır: ödeme son saniyede kabul edilmiş, ama onay
Ticketing'e ulaşmadan kesim iptal edilmiş olabilir. O durumda Ticketing `PurchaseRejectedIntegrationEvent` yayınlar,
Purchases parayı iade eder ve satın almayı `Refunded` yapar. Buna **telafi** (compensation) denir: dağıtık bir
işlemde geri alınamayan adım, onu tersine çeviren ikinci bir adımla dengelenir.

### Open Host Service
Upstream, her tüketiciye ayrı bir entegrasyon hazırlamaz; herkese açık tek bir protokol sunar. Yeni bir tüketici
geldiğinde upstream'de hiçbir şey değişmez. Bu bir HTTP API olmak zorunda değildir: protokol bir event de, bir token
da olabilir. Projede iki örneği var.

**Catalog → Scheduling, Ticketing.** Catalog `MovieCreatedIntegrationEvent`'i kimin dinlediğini bilmeden yayınlar.
İki context aynı event'e abonedir ve her biri yalnızca ihtiyacı olanı alır:

| Abone | Aldığı | Kendi modeli | Kuyruk |
|---|---|---|---|
| Scheduling | Süre, teknoloji, en erken gösterim tarihi | `MovieSnapshot` | `cinema-ticketing.MovieCreatedIntegrationEvent` |
| Ticketing | Başlık | `ShowMovie` | `cinema-ticketing.MovieCreatedIntegrationEvent.Ticketing` |

```csharp
// RegisterServiceBus: aynı event, iki abone, iki kuyruk
services.AddIntegrationEventHandler<MovieCreatedIntegrationEvent, MovieCreatedIntegrationEventHandler>();
services.AddIntegrationEventHandler<MovieCreatedIntegrationEvent, ShowMovieCreatedIntegrationEventHandler>(
    "Ticketing");
```

Her abonenin kendi kuyruğu vardır; ikisi tek kuyruğu paylaşsaydı mesajları bölüşür, her biri filmlerin yalnızca bir
kısmını görürdü. Event'e `Title` alanı Ticketing istediği için değil, filmin genel bir bilgisi olduğu için eklendi:
sözleşme belirli bir tüketiciye göre biçimlenmez. Published Language mesajın *biçimini*, Open Host Service ise o
mesajın *herkese açık sunulmasını* anlatır; bu yüzden birlikte anılırlar.

**Accounts → Ticketing, Purchases.** Accounts kimliği standart bir protokolle sunar: imzalı JWT ve içindeki
kullanıcı kimliği (`TokenService`). Token'ı kimin okuyacağını bilmez; yeni bir context aynı token'ı okuyarak
katılır.

### Conformist
Downstream, upstream'in modelini olduğu gibi kabul eder. Ticketing ve Purchases, Accounts'un ürettiği kullanıcı
kimliğini çevirmeden kullanır; yalnızca kendi tipine sarar (`CustomerId`, `PayerId`). Accounts'u hiç sorgulamazlar:
kimlik JWT'den gelir. Open Host Service ile Conformist aynı ilişkinin iki ucudur: Accounts protokolü sunar (upstream),
Ticketing ve Purchases onu çevirmeden kabul eder (downstream). Catalog'un event'inde ise downstream Conformist
değildir: Scheduling ve Ticketing gelen veriyi kendi modellerine çevirir (ACL).

### Shared Kernel
İki ya da daha fazla context'in ortak sahip olduğu küçük model. Projede `CinemaTicketingSytem.Domain.Core`.
Bedeli: buradaki bir değişiklik herkesi etkiler. Bu yüzden küçük tutulur; iş kuralı içermez, yalnızca yapı taşları
ve herkesin aynı anladığı birkaç value object vardır (`Price`, `SeatPosition`).

## Bağımlılık yönü

```
Catalog ──► Scheduling ──► Ticketing ◄──► Purchases
                                        (iki yönde de yalnızca event)
Catalog ──► Ticketing              (yalnızca film başlığı)
Accounts ──► Ticketing, Purchases  (yalnızca kimlik)
```

- **Catalog** kimseyi tanımaz. En bağımsız context.
- **Ticketing** en çok bilgiyi tüketen context: seans bilgisini Scheduling'den, film başlığını Catalog'dan, ödeme
  haberini Purchases'tan alır.
  Core alt alan olması bununla tutarlıdır; diğerleri ona hizmet eder.
- **Ticketing ↔ Purchases** çift yönlüdür ama iki yön de event'tir: Ticketing ödenecek şeyi bildirir, Purchases
  ödendiğini bildirir. Biri çalışmıyorken diğeri işine devam eder.

## Haritada olmayanlar

Bu projede kullanılmayan, derste adı geçebilecek desenler:

| Desen | Ne zaman kullanılır | Projede neden yok |
|---|---|---|
| Partnership | İki ekip birlikte başarır ya da birlikte batar | Tek ekip |
| Separate Ways | Entegrasyon değmez, iki context ayrı yaşar | Tüm context'ler birbirine ihtiyaç duyuyor |
| Big Ball of Mud | Sınırı olmayan eski sistem | — |

## Haritanın geçmişi

Harita kodla birlikte değişti; değişiklikler [inceleme raporunda](ddd-review.md) anlatılıyor.

| Önce | Şimdi |
|---|---|
| Ticketing, Catalog'un `Movie` ve `Cinema` aggregate'lerini doğrudan okuyordu | Aggregate'leri okumuyor; yalnızca yayınlanan `MovieCreatedIntegrationEvent`'ten kendi `ShowMovie` kopyasını tutuyor |
| `MovieCreatedIntegrationEvent`'in tek tüketicisi Scheduling'di; Open Host Service yoktu | Ticketing de abone: Catalog'un event'i Open Host Service oldu. Accounts'un JWT'si de bu adla işaretlendi |
| Ticketing, Scheduling'i her istekte senkron sorguluyordu | `MovieScheduledIntegrationEvent` ile kendi kopyasını tutuyor |
| Integration event'ler `Duration`, `PayerId` gibi domain tiplerini taşıyordu | Yalnızca ilkel tipler |
| Aggregate domain event üretiyor, application katmanındaki bir handler onu integration event'e çeviriyordu | Aggregate integration event'i kendisi üretir (`AddIntegrationEvent`); `IntegrationEventsToOutboxInterceptor` aynı transaction'da outbox'a yazar |
| Purchases, ödeme öncesi Ticketing'i senkron sorguluyordu | `TicketIssuanceCreatedIntegrationEvent` ile kendi `PaymentRequest` kopyasını tutuyor |

Ayrıntılı mekanizma: [Bounded context'ler nasıl konuşuyor](03-bounded-context-iletisimi.md).

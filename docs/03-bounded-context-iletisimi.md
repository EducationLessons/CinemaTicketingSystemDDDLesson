# 4. Bounded Context'ler Nasıl Konuşuyor?

Kısa cevap: birbirlerini çağırmazlar. Bir context'te bir şey olur, bunu bir **integration event** ile duyurur;
ilgilenen context event'i alır ve **kendi modeline** yazar. Bir sonraki ihtiyaçta kendi kopyasına bakar.

## Üç yol

| Yol | Projede | Ne zaman |
|---|---|---|
| **Integration event** (asenkron) | 4 event, RabbitMQ üzerinden | Varsayılan yol |
| **Senkron sorgu** | Yalnızca Purchases → Ticketing | Değerin o an doğru olması şartsa |
| **Kimlik paylaşımı** | `UserId` → `CustomerId`, `PayerId` | Yalnızca "kim" bilgisi gerekiyorsa |

Aynı context'in içindeki iletişim farklıdır: orada **domain event** kullanılır, aynı transaction'da çalışır.
Farkı: [events.md](events.md).

## 1. Integration event ile konuşma

### Örnek: salon eklendiğinde

Catalog'a bir salon eklenir. Scheduling, o salona film programlayabilmek için salonu bilmelidir.

```mermaid
sequenceDiagram
    participant C as İstemci
    participant CAT as Catalog
    participant DB as Veritabanı
    participant OB as Outbox yayıncısı
    participant MQ as RabbitMQ
    participant SCH as Scheduling

    C->>CAT: POST /catalogs/cinemas/{id}/hall
    CAT->>CAT: cinema.AddHall(hall)<br/>→ CinemaHallCreatedEvent (domain event)
    CAT->>CAT: handler: integration event'e çevir
    CAT->>DB: tek transaction:<br/>salon + outbox satırı
    CAT-->>C: 204
    OB->>DB: bekleyen outbox satırlarını oku
    OB->>MQ: CinemaHallCreatedIntegrationEvent
    MQ->>SCH: mesaj
    SCH->>DB: CinemaHallSnapshot oluştur
```

İstemci `204` aldığında Scheduling henüz salonu bilmiyor olabilir. Bilgi birkaç milisaniye sonra ulaşır.

### Adım adım, kodla

**1. Aggregate bir domain event üretir.** Catalog'un domain kodu başka context'lerin varlığından habersizdir.

```csharp
// Cinema.cs
public void AddHall(CinemaHall hall)
{
    // ... kurallar
    cinemaHalls.Add(hall);
    AddDomainEvent(new CinemaHallCreatedEvent(hall.Id, hall.SupportedTechnologies, hall.Capacity,
        SeatLayout.From(hall.Seats.Select(seat => seat.SeatPosition))));
}
```

**2. Application katmanındaki handler onu integration event'e çevirir.** "Bunu dışarıya duyurmalı mıyım, hangi
biçimde?" kararı domain'in değil application katmanının işidir.

```csharp
// CinemaHallCreatedEventHandler.cs
public Task HandleAsync(CinemaHallCreatedEvent message, CancellationToken cancellationToken = default)
{
    outbox.Enqueue(new CinemaHallCreatedIntegrationEvent(message.HallId, (int)message.hallTechnology,
        message.SeatCount, message.Seats.Codes.ToArray()));
    return Task.CompletedTask;
}
```

Domain tipleri (`ScreeningTechnology`, `SeatLayout`) burada ilkel tiplere dönüşür (`int`, `string[]`).

**3. Event outbox tablosuna, iş değişikliğiyle aynı transaction'da yazılır.** Salon kaydedildiyse event de
kaydedilmiştir; salon kaydedilemediyse event de yoktur.

**4. Yayıncı satırı RabbitMQ'ya gönderir.** `OutboxPublisherHostedService` bekleyen satırları okur, gönderir,
broker onaylayınca satırı kapatır.

**5. Tüketici mesajı alır ve kendi modeline çevirir (ACL).**

```csharp
// CinemaHallCreatedIntegrationEventHandler.cs (Scheduling)
if (await cinemaHallSnapshotRepository.GetByIdAsync(message.HallId, cancellationToken) is not null) return;

CinemaHallSnapshot snapshot = new(message.HallId, message.SeatCount,
    (ScreeningTechnology)message.SupportedTechnologies, SeatLayout.FromCodes(message.Seats));

await cinemaHallSnapshotRepository.AddAsync(snapshot, cancellationToken);
await unitOfWork.SaveChangesAsync(cancellationToken);
```

İlk satır önemlidir: mesaj iki kez gelirse ikincisi hiçbir şey yapmaz.

### Dört event, bir zincir

```mermaid
flowchart LR
    A["Salon eklendi<br/>(Catalog)"] -- CinemaHallCreated… --> S1["CinemaHallSnapshot<br/>(Scheduling)"]
    B["Film eklendi<br/>(Catalog)"] -- MovieCreated… --> S2["MovieSnapshot<br/>(Scheduling)"]
    S1 --> P["Film programlandı<br/>(Scheduling)"]
    S2 --> P
    P -- MovieScheduled… --> T["ScheduledMovieShow<br/>(Ticketing)"]
    T --> H["Koltuk tut, rezerve et,<br/>bilet kes (Ticketing)"]
    H --> O["Ödeme (Purchases)"]
    O -- PurchaseCreated… --> K["Bilet onaylandı<br/>(Ticketing)"]
```

Koltuk düzeni bu zincirde iki kez el değiştirir: Catalog → Scheduling (`CinemaHallCreatedIntegrationEvent`),
sonra Scheduling → Ticketing (`MovieScheduledIntegrationEvent`). Ticketing, Catalog'u hiç tanımaz.

## 2. Kopya model (snapshot)

Bir context başka bir context'in verisine ihtiyaç duyduğunda ona sormaz; ihtiyacı kadarını kendi tablosunda tutar.

| Kopya | Sahibi | Kaynağı | İçinde ne var | Ne için |
|---|---|---|---|---|
| `MovieSnapshot` | Scheduling | Catalog `Movie` | Süre, teknoloji | Seans süresi filme uyuyor mu; salon filmi gösterebilir mi |
| `CinemaHallSnapshot` | Scheduling | Catalog `CinemaHall` | Koltuk sayısı, teknoloji, koltuk düzeni | IMAX için yeterli koltuk var mı; koltukları Ticketing'e iletmek |
| `ScheduledMovieShow` | Ticketing | Scheduling `Schedule` | Saat, bilet fiyatı, salonun koltukları | Koltuk bu salonda var mı; bilet kaç lira; rezervasyon için geç mi |

Kopyanın **kazancı**: Scheduling film programlarken Catalog çalışmıyor olsa da çalışır. Ticketing bilet satarken
Scheduling'e ihtiyaç duymaz.

Kopyanın **bedeli**: kısa bir süre eski olabilir, ve kaynak değişirse kopyayı güncelleyen bir event gerekir.

**Projedeki açık nokta:** yalnızca "oluşturuldu" event'leri var. Salona sonradan koltuk eklenirse ya da seans saati
değişirse kopyalar güncellenmez; bunun için ne endpoint ne event yazıldı. Derste iyi bir alıştırma:
`CinemaHallSeatsChangedIntegrationEvent` eklemek için nerelere dokunmak gerekir?

## 3. Senkron sorgu: tek istisna

Purchases, ödemeyi kaydetmeden önce Ticketing'e sorar:

```csharp
// PurchaseAppService.cs
TicketIssuancePaymentInfo? issuance =
    await ticketIssuanceQueryService.GetPaymentInfo(userId, request.TicketIssuanceId);
```

Dönen şey `TicketIssuance` aggregate'i değil, bu soruya özel küçük bir kayıttır: kimlik, tutar, para birimi,
ödenmiş mi.

Neden burada kopya değil de sorgu? Çünkü yanlış tutarla ödeme almak ya da aynı bileti iki kez ödetmek kabul
edilemez; değer o an doğru olmalı. Bedeli: Ticketing çalışmıyorsa ödeme alınamaz. Bu bir tasarım tercihidir.

Mikroservise geçilirse bu çağrı bir HTTP isteğine dönüşür; arayüz (`ITicketIssuanceQueryService`) aynı kalır.

## 4. Kimlik paylaşımı

Ticketing ve Purchases, kullanıcının yalnızca kimliğine ihtiyaç duyar. Accounts'u sorgulamazlar; kimlik JWT'den
okunur (`IUserContext.UserId`) ve context'in kendi tipine sarılır:

```csharp
CustomerId customerId = appDependencyService.UserContext.UserId;   // Ticketing
```

## Sonuçları

### Eventual consistency
Bir context'te yapılan değişiklik diğerinde hemen görünmez.

| Durum | Ne olur |
|---|---|
| Film eklendikten hemen sonra programlamak | "Film bulunamadı" (`MovieSnapshot` henüz oluşmadı) |
| Programlandıktan hemen sonra koltuk tutmak | "Gösterim bulunamadı" (`ScheduledMovieShow` henüz oluşmadı) |
| Ödemeden hemen sonra bileti sorgulamak | Bilet henüz onaylanmamış görünür |

`.http` senaryolarındaki 1,5 saniyelik iki bekleme bu yüzdendir. Gerçek bir arayüzde bu gecikme insan hızının çok
altındadır.

### En az bir kez teslim
Outbox ve RabbitMQ bir mesajın kaybolmamasını sağlar, ama iki kez gelmesini engellemez. Bu yüzden her tüketici
**idempotent**tir:

| Tüketici | İkinci gelişte |
|---|---|
| Snapshot oluşturanlar | Kayıt varsa çıkar |
| `PurchaseCreatedIntegrationEventHandler` | `TicketIssuance.Confirm()` zaten onaylıysa hiçbir şey yapmaz |

### Hata durumları

| Ne bozulur | Ne olur |
|---|---|
| RabbitMQ kapalı | Event outbox'ta bekler; broker açılınca gönderilir. İstek başarılı döner. |
| Tüketici handler'ı hata verir | 3 kez denenir; yine olmazsa mesaj `cinema-ticketing.dead-letter` kuyruğuna taşınır |
| İş kaydı başarısız olur | Outbox satırı da yazılmaz; hiç event çıkmaz |

## Altyapı özeti

| Parça | Yer |
|---|---|
| Integration event tanımları | `CinemaTicketingSystem.Application.Abstraction/IntegrationEvents` |
| Domain event → integration event çeviren handler'lar | `CinemaTicketingSystem.Application/**/EventHandlers` |
| Outbox tablosu ve yazıcısı | `CinemaTicketingSystem.Persistence/Outbox` |
| RabbitMQ yayıncısı ve tüketicisi | `CinemaTicketingSystem.ServiceBus` |
| Tüketici handler'ları (ACL) | `CinemaTicketingSystem.Application/**/IntegrationEventHandlers`, `Ticketing/EventHandlers` |
| Kayıt (hangi event, hangi handler) | `CinemaTicketingSystem.Host/Extensions/DependencyInjections.Extensions.cs` → `RegisterServiceBus` |

RabbitMQ: exchange `cinema-ticketing.integration-events` (direct), routing key event tipinin adı, her event için
bir kuyruk: `cinema-ticketing.{EventAdı}`.

## Derste sorulacak sorular

1. Scheduling, film süresini öğrenmek için Catalog'un veritabanı tablosunu okusaydı ne kaybederdik?
2. Integration event içinde `Duration` sınıfını göndermek neden kötü fikir?
3. Aggregate neden integration event'i kendisi üretmiyor?
4. Bir mesaj iki kez gelirse hangi handler bozulurdu, neden bozulmuyor?
5. Purchases → Ticketing sorgusunu da event'e çevirmek mümkün mü? Neyi feda ederdik?

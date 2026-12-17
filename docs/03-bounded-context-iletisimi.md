# 4. Bounded Context'ler Nasıl Konuşuyor?

Kısa cevap: birbirlerini çağırmazlar. Bir context'te bir şey olur, bunu bir **integration event** ile duyurur;
ilgilenen context event'i alır ve **kendi modeline** yazar. Bir sonraki ihtiyaçta kendi kopyasına bakar.

## İki yol

| Yol | Projede | Ne zaman |
|---|---|---|
| **Integration event** (asenkron) | 7 event, RabbitMQ üzerinden | Tek yol |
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

### Yedi event, bir zincir

```mermaid
flowchart LR
    A["Salon eklendi<br/>(Catalog)"] -- CinemaHallCreated… --> S1["CinemaHallSnapshot<br/>(Scheduling)"]
    B["Film eklendi<br/>(Catalog)"] -- MovieCreated… --> S2["MovieSnapshot<br/>(Scheduling)"]
    S1 --> P["Film programlandı<br/>(Scheduling)"]
    S2 --> P
    P -- MovieScheduled… --> T["ScheduledMovieShow<br/>(Ticketing)"]
    T --> H["Koltuk tut, rezerve et,<br/>bilet kes (Ticketing)"]
    H -- TicketIssuanceCreated… --> R["PaymentRequest<br/>(Purchases)"]
    R --> O["Ödeme (Purchases)"]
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
| `ScheduledMovieShow` | Ticketing | Scheduling `Schedule` | Saat, gösterim günleri, bilet fiyatı, salonun koltukları | Koltuk bu salonda var mı; o gün seans var mı; bilet kaç lira |
| `PaymentRequest` | Purchases | Ticketing `TicketIssuance` | Kim, ne kadar, ne zamana kadar | Ödeme kabul edilebilir mi |

Kopyanın **kazancı**: Scheduling film programlarken Catalog çalışmıyor olsa da çalışır. Ticketing bilet satarken
Scheduling'e ihtiyaç duymaz. Purchases ödeme alırken Ticketing'e ihtiyaç duymaz.

Kopyanın **bedeli**: kısa bir süre eski olabilir, ve kaynak değişirse kopyayı güncelleyen bir event gerekir.

**Projedeki açık nokta:** yalnızca "oluşturuldu" event'leri var. Salona sonradan koltuk eklenirse ya da seans saati
değişirse kopyalar güncellenmez; bunun için ne endpoint ne event yazıldı. Derste iyi bir alıştırma:
`CinemaHallSeatsChangedIntegrationEvent` eklemek için nerelere dokunmak gerekir?

## 3. İki yönlü konuşma ve telafi

Ticketing ile Purchases iki yönde de event gönderir.

```mermaid
sequenceDiagram
    participant T as Ticketing
    participant MQ as RabbitMQ
    participant P as Purchases
    participant G as Ödeme sağlayıcısı

    T->>MQ: TicketIssuanceCreatedIntegrationEvent (tutar, son ödeme anı)
    MQ->>P: PaymentRequest oluştur
    Note over P: müşteri öder
    P->>P: PaymentRequest.EnsurePayable (kendi kopyası)
    P->>G: kartı çek
    P->>MQ: PurchaseCreatedIntegrationEvent
    MQ->>T: bileti onayla
    alt kesim o arada iptal edilmişse
        T->>MQ: PurchaseRejectedIntegrationEvent
        MQ->>P: iade et, Purchase = Refunded
    end
```

Purchases ödemeyi kabul ederken Ticketing'e sormaz; kendi `PaymentRequest` kopyasına bakar:

```csharp
// PurchaseAppService.cs
PaymentRequest? paymentRequest = await paymentRequestRepository.GetByIdAsync(request.TicketIssuanceId);
DomainResult payable = paymentRequest.EnsurePayable(new Price(request.Price.Amount, request.Price.Currency));
```

Kopya yeterlidir çünkü tutar değişmez ve son ödeme anı bir saattir; ikisi de event ile bir kez gelir.

Geriye tek bir boşluk kalır: ödeme son saniyede kabul edilir, ama onay Ticketing'e ulaşmadan kesim iptal edilmiş
olur (örneğin RabbitMQ bir süre kapalıydı). İki context'i tek transaction'a almak mümkün değildir; çözüm
**telafi**dir: Ticketing `PurchaseRejectedIntegrationEvent` yayınlar, Purchases parayı iade eder.

Projenin önceki sürümünde Purchases, Ticketing'i senkron sorguluyordu. O tasarımda Ticketing çalışmıyorsa ödeme
alınamıyordu ve iki context birbirine çift yönlü bağlıydı.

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
| Bilet kesildikten hemen sonra ödemek | "Bilet kaydı bulunamadı" (`PaymentRequest` henüz oluşmadı) |
| Ödemeden hemen sonra bileti sorgulamak | Bilet henüz onaylanmamış görünür |

`.http` senaryolarındaki 1,5 saniyelik dört bekleme bu yüzdendir. Gerçek bir arayüzde bu gecikme insan hızının çok
altındadır.

### En az bir kez teslim
Outbox ve RabbitMQ bir mesajın kaybolmamasını sağlar, ama iki kez gelmesini engellemez. Bu yüzden her tüketici
**idempotent**tir:

| Tüketici | İkinci gelişte |
|---|---|
| Snapshot oluşturanlar | Kayıt varsa çıkar |
| `PurchaseCreatedIntegrationEventHandler` | `TicketIssuance.Confirm()` zaten onaylıysa hiçbir şey yapmaz |
| `PurchaseRejectedIntegrationEventHandler` | Satın alma zaten iade edilmişse çıkar |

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
5. Ödeme ile bilet onayı neden tek transaction'da yapılamıyor? Telafi olmasa hangi durumda müşteri zarar görürdü?

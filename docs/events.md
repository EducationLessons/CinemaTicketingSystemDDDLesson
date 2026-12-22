# 7. Domain Event'ler ve Integration Event'ler

Görsel özet: [events-infographic.svg](events-infographic.svg) · Context ilişkileri: [context-map.md](context-map.md)

## İkisinin farkı

| | Domain event | Integration event |
|---|---|---|
| Kapsam | Tek bounded context'in içi | Bounded context'ler arası |
| Ne zaman çalışır | Kayıttan hemen önce, aynı transaction'da | Kayıttan sonra, asenkron |
| Taşıyıcı | `DomainEventDispatcher` (process içi) | Outbox tablosu + RabbitMQ |
| Handler arayüzü | `IDomainEventHandler<T>` | `IIntegrationEventHandler<T>` |
| Handler hata verirse | İşlemin tamamı geri alınır | 3 deneme, sonra `cinema-ticketing.dead-letter` kuyruğu |
| İçerik | Domain tipleri (`SeatPosition`, `Duration` ...) | Yalnızca ilkel tipler |
| Nerede tanımlı | `CinemaTicketingSystem.Domain/BoundedContexts/**/DomainEvents` | `CinemaTicketingSystem.Domain/BoundedContexts/{Context}/IntegrationEvents` |
| Aggregate nasıl üretir | `AddDomainEvent(...)` | `AddIntegrationEvent(...)` |

Aggregate'ler iki tür event'i de kendileri üretir. Başka bir context'in bilmesi gereken bir şey olduğunda aggregate
`AddIntegrationEvent` çağırır; arada çeviri yapan bir handler yoktur. Kayıt sırasında
`IntegrationEventsToOutboxInterceptor` bu event'leri outbox tablosuna yazar.

## Integration event'ler

Yedi tane var; her biri bir context'teki değişikliği, o bilgiye ihtiyacı olan başka bir context'e taşır.
Context'ler arasında senkron çağrı yoktur.

| Event | Tetikleyen | Kimden → kime | Alıcıda ne olur |
|---|---|---|---|
| `CinemaHallCreatedIntegrationEvent` | Sinemaya salon ekleme (`POST /catalogs/cinemas/{id}/hall`) | Catalog → Scheduling | Salonun kopyası oluşur: koltuk sayısı, teknoloji, koltuk düzeni |
| `MovieCreatedIntegrationEvent` | Film ekleme (`POST /catalogs/movies`) | Catalog → Scheduling, Ticketing | İki abone, iki kopya. Scheduling: süre, teknoloji, en erken gösterim tarihi (`MovieSnapshot`). Ticketing: başlık (`ShowMovie`) |
| `MovieScheduledIntegrationEvent` | Filmi salona programlama (`POST /schedules/halls/{id}/movies`) | Scheduling → Ticketing | Gösterimin kopyası oluşur: saat, gösterim günleri, bilet fiyatı, salonun koltukları |
| `MovieShowTimeChangedIntegrationEvent` | Seans saatini değiştirme (`PUT /schedules/{id}/show-time`) | Scheduling → Ticketing | Gösterim kopyasının saati güncellenir |
| `TicketIssuanceCreatedIntegrationEvent` | Bilet kesme (`POST /ticketing/issuance`, `.../reservation/{id}/issuance`) | Ticketing → Purchases | Ödeme talebi oluşur: kim, ne kadar, ne zamana kadar |
| `TicketIssuanceCancelledIntegrationEvent` | Ödenmeyen kesimin iptali (arka plan işi ya da yeni kesim sırasında) | Ticketing → Purchases | Ödeme talebi iptal edilir; artık ödenemez |
| `PurchaseCreatedIntegrationEvent` | Ödeme (`POST /purchases`) | Purchases → Ticketing | Bilet onaylanır; bilet rezervasyondan geldiyse rezervasyon `Completed` olur |
| `PurchaseRejectedIntegrationEvent` | Ödemesi gelen kesim Ticketing'de iptal edilmişse | Ticketing → Purchases | Telafi: para iade edilir, satın alma `Refunded` olur |

İlk beşi veri kopyalamak için: her context kararını kendi kopyasına bakarak verir. Scheduling film programlarken
Catalog'a sormaz; Ticketing koltuk satarken Scheduling'e sormaz; Purchases ödeme alırken Ticketing'e sormaz.

Altıncısı bir iş adımını tamamlar: ödeme Purchases'ta alınır, biletin onaylanması Ticketing'in işidir.

Yedincisi bir **telafi**dir (compensation): iki context aynı transaction'da olmadığı için "ödeme alındı ama bilet
onaylanamadı" durumu oluşabilir. Geri alınamayan bir adım, onu tersine çeviren ikinci bir adımla dengelenir.

**Sonucu:** kopya, event gelene kadar yoktur. Film eklendikten hemen sonra programlamaya çalışılırsa "film
bulunamadı" döner; bilet kesildikten hemen sonra ödenmeye çalışılırsa "bilet kaydı bulunamadı" döner. `.http`
senaryolarındaki 1,5 saniyelik dört bekleme bu yüzden var.

### Her integration event'in izlediği yol

| Adım | Nerede | Log satırı |
|---|---|---|
| 1. Aggregate event'i kendi listesine ekler | `AggregateRoot.AddIntegrationEvent()` | — |
| 2. Kayıttan hemen önce event outbox'a yazılır (iş değişikliğiyle aynı transaction) | `IntegrationEventsToOutboxInterceptor` | `stored in outbox` |
| 3. Yayıncı satırı RabbitMQ'ya gönderir | `OutboxPublisherHostedService` | `publishing to RabbitMQ` |
| 4. Tüketici mesajı alır | `RabbitMqConsumerHostedService` | `received from RabbitMQ` |
| 5. Broker teslimi onaylar, outbox satırı kapanır | `OutboxPublisherHostedService` | `confirmed by RabbitMQ, outbox row closed` |
| 6. Handler çalışır | `IIntegrationEventHandler<T>` | `handled by ...` |

Hangi aggregate hangi integration event'i üretir:

| Event | Aggregate ve metot |
|---|---|
| `CinemaHallCreatedIntegrationEvent` | `Cinema.AddHall()` |
| `MovieCreatedIntegrationEvent` | `new Movie(...)` |
| `MovieScheduledIntegrationEvent` | `new Schedule(...)` |
| `MovieShowTimeChangedIntegrationEvent` | `Schedule.UpdateShowTime()`, saat gerçekten değiştiyse |
| `TicketIssuanceCreatedIntegrationEvent` | `TicketIssuance.Issue()` |
| `TicketIssuanceCancelledIntegrationEvent` | `TicketIssuance.Cancel()` |
| `PurchaseRejectedIntegrationEvent` | `TicketIssuance.ConfirmPayment()`, ödemesi gelen kesim iptal edilmişse |
| `PurchaseCreatedIntegrationEvent` | `new Purchase(...)` |

Exchange `cinema-ticketing.integration-events` (direct), routing key event tipinin adı, kuyruk
`cinema-ticketing.{EventAdı}`. Bir event'in ikinci abonesi kendi kuyruğunu alır:
`cinema-ticketing.{EventAdı}.{Abone}` (örnek: `cinema-ticketing.MovieCreatedIntegrationEvent.Ticketing`).
RabbitMQ kapalıysa satır outbox'ta bekler; mesaj en az bir kez teslim edilir, bu yüzden tüketiciler aynı mesajı iki
kez aldığında ikinciyi etkisiz geçer.

### Sonradan abone olan bir context

Bir context bir event'e, o event'ler zaten yayınlandıktan sonra abone olursa geçmişteki mesajları almaz. Projede
bu oldu: Ticketing `MovieCreatedIntegrationEvent`'e abone olmadan önce eklenen filmlerin `ShowMovie` kopyası
yoktu ve web arayüzü film adını gösteremedi.

Çözüm, yayıncının sözleşmeyi yeniden yayınlamasıdır: `POST /catalogs/movies/republish` her film için
`Movie.RepublishCreated()` çağırır ve event'ler outbox'a yazılır. Aboneler idempotent olduğu için (kopyası olanı
atlar) Scheduling etkilenmez, yalnızca eksik olan Ticketing kopyalarını oluşturur.

## Domain event'ler

15 tane var. İkisinin handler'ı var; kalan 13'ü yalnızca loglanır. Hepsi tek context'in içinde kalır.

### Handler'ı olanlar

| Event | Aggregate ve metot | Tetikleyen | Handler ne yapar |
|---|---|---|---|
| `TicketIssuanceConfirmedEvent` | `TicketIssuance.Confirm()` | `PurchaseCreatedIntegrationEvent` tüketildiğinde | Bilet rezervasyondan geldiyse rezervasyonu `Completed` yapar |
| `ReservationConfirmedEvent` | `Reservation.Confirm()` | Rezervasyon onayı | Rezerve edilen koltukların hold'larını siler |

### Yalnızca loglananlar

| Event | Aggregate ve metot | Tetikleyen |
|---|---|---|
| `SeatHoldStartedEvent` | `new SeatHold(...)` | Koltuk tutma |
| `SeatHoldConfirmedEvent` | `SeatHold.ConfirmHold()` | Hold onayı |
| `ReservationCreatedEvent` | `new Reservation(...)` | Rezervasyon oluşturma |
| `SeatReservedEvent` | `Reservation.AddSeat()` | Rezervasyon oluşturma (koltuk başına bir kez) |
| `ReservationCompletedEvent` | `Reservation.Complete()` | Rezervasyonun biletleri ödendiğinde |
| `ReservationExpiredEvent` | `Reservation.Expire()` | `TicketingMaintenanceHostedService`, süresi dolan rezervasyon için |
| `PurchaseRefundedEvent` | `Purchase.Refund()` | `PurchaseRejectedIntegrationEvent` tüketildiğinde |
| `ReservationCancelledEvent` | `Reservation.Cancel()` | Çağıran yok |
| `SeatReservationReleasedEvent` | `Reservation.RemoveSeat()` | Çağıran yok |
| `TicketReleasedEvent` | `TicketIssuance.RemoveTicket()` | Çağıran yok |
| `TicketUsedEvent` | `TicketIssuance.MarkTicketsAsUsed()` | Çağıran yok |
| `MovieShowingStartedEvent` | `Movie.StartShowing()` | Çağıran yok |
| `MovieShowingEndedEvent` | `Movie.EndShowing()` | Çağıran yok |

"Çağıran yok": metot domain'de var ama hiçbir endpoint ya da servis onu çağırmıyor, bu yüzden event bugün
üretilmiyor.

### Her domain event'in izlediği yol

| Adım | Nerede | Log satırı |
|---|---|---|
| 1. Aggregate event'i kendi listesine ekler | `AggregateRoot.AddDomainEvent()` | — |
| 2. Kayıttan hemen önce event'ler toplanır | `DomainEventsInterceptor.SavingChangesAsync` | — |
| 3. Dağıtıcı event'i loglar ve handler'ları bulur | `DomainEventDispatcher` | `raised, N handler(s): {...}` |
| 4. Her handler aynı transaction içinde çalışır | `IDomainEventHandler<T>` | `handled by ...` |

Handler başka bir aggregate'i değiştirip yeni event üretebilir; dağıtım, üretilecek event kalmayana kadar sürer
(en çok 10 tur).

## Bir bilet satışının logdaki izi

Bilet kesme (`POST /ticketing/issuance`):

```
[IntegrationEvent] TicketIssuanceCreatedIntegrationEvent stored in outbox (<id>): {"ticketIssuanceId":"...","amount":200.00,"currency":"TRY","paymentDueUtc":"..."}
[IntegrationEvent] TicketIssuanceCreatedIntegrationEvent publishing to RabbitMQ (<id>)
[IntegrationEvent] TicketIssuanceCreatedIntegrationEvent received from RabbitMQ (<id>)
[IntegrationEvent] TicketIssuanceCreatedIntegrationEvent confirmed by RabbitMQ, outbox row closed (<id>)
[IntegrationEvent] TicketIssuanceCreatedIntegrationEvent handled by TicketIssuanceCreatedIntegrationEventHandler (<id>)
```

Ödeme (`POST /purchases`):

```
[Payment] charged 200.00 TRY on card ending 1111 (pay_...)
[IntegrationEvent] PurchaseCreatedIntegrationEvent stored in outbox (<id>): {...}
[IntegrationEvent] PurchaseCreatedIntegrationEvent publishing to RabbitMQ (<id>)
[IntegrationEvent] PurchaseCreatedIntegrationEvent received from RabbitMQ (<id>)
[IntegrationEvent] PurchaseCreatedIntegrationEvent confirmed by RabbitMQ, outbox row closed (<id>)
[DomainEvent] TicketIssuanceConfirmedEvent raised, 1 handler(s): {...}
[DomainEvent] TicketIssuanceConfirmedEvent handled by TicketIssuanceConfirmedEventHandler
[DomainEvent] ReservationCompletedEvent raised, 0 handler(s): {...}
[IntegrationEvent] PurchaseCreatedIntegrationEvent handled by PurchaseCreatedIntegrationEventHandler (<id>)
```

`ReservationCompletedEvent` satırı yalnızca bilet bir rezervasyondan geldiyse çıkar.

## Olayları canlı izlemek

Web uygulamasının her sayfasında sağda **Canlı olaylar** paneli açık gelir. Sitede bir işlem yapıldığı anda o işlemin fırlattığı olaylar panele düşer; bu akışa sistemdeki herkesin işlemleri ve arka plan işleri de dahildir.

- **Domain event** tek bir kart olarak görünür. Kartta olayı fırlatan bounded context ve aggregate (`Ticketing · SeatHold` gibi), payload ve onu dinleyen handler'lar yer alır. Dinleyeni olmayan olayda `Dinleyen yok` yazar.
- **Integration event** de tek bir kartta görünür, ama kart olayın yolculuğunu adım adım işaretler: *Outbox'a yazıldı* → *RabbitMQ'ya gönderildi* → *İşlendi: {Handler}*. Bu adımlar outbox kaydının id'si üzerinden aynı karta bağlanır.
- Dinleyenler elle yazılmaz. Domain event'lerde DI'a kaydedilen `IDomainEventHandler<T>`'lerden, integration event'lerde `AddIntegrationEventHandler` aboneliklerinden okunur.

API tarafında:

| Uç | Ne döner |
|---|---|
| `GET api/v1/events` | Bellekte tutulan son 200 olay (JSON) |
| `GET api/v1/events/stream` | Canlı akış (Server-Sent Events, olay tipi `feed`). Yeniden bağlanan istemci `Last-Event-ID` gönderir; akış kaldığı yerden devam eder. |

Olaylar yalnızca bellekte tutulur; API yeniden başlatıldığında akış sıfırlanır.

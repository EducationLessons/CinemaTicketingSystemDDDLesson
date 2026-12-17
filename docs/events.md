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
| Nerede tanımlı | `CinemaTicketingSystem.Domain/BoundedContexts/**/DomainEvents` | `CinemaTicketingSystem.Application.Abstraction/IntegrationEvents` |

Aggregate'ler yalnızca domain event üretir. Başka bir context'in bilmesi gereken bir şey olduğunda, application
katmanındaki bir domain event handler'ı onu integration event'e çevirip outbox'a yazar.

## Integration event'ler

Dört tane var; her biri bir context'teki değişikliği, o bilgiye ihtiyacı olan başka bir context'e taşır.

| Event | Tetikleyen istek | Kimden → kime | Alıcıda ne olur |
|---|---|---|---|
| `CinemaHallCreatedIntegrationEvent` | Sinemaya salon ekleme (`POST /catalogs/cinemas/{id}/hall`) | Catalog → Scheduling | Salonun kopyası oluşur: koltuk sayısı, teknoloji, koltuk düzeni |
| `MovieCreatedIntegrationEvent` | Film ekleme (`POST /catalogs/movies`) | Catalog → Scheduling | Filmin kopyası oluşur: süre, teknoloji |
| `MovieScheduledIntegrationEvent` | Filmi salona programlama (`POST /schedules/halls/{id}/movies`) | Scheduling → Ticketing | Gösterimin kopyası oluşur: saat, bilet fiyatı, salonun koltukları |
| `PurchaseCreatedIntegrationEvent` | Ödeme (`POST /purchases`) | Purchases → Ticketing | Bilet onaylanır; aynı işlemde hold'lar silinir, bilet rezervasyondan geldiyse rezervasyon `Completed` olur |

İlk üçü veri kopyalamak için. Scheduling bir filmi programlarken Catalog'a sormaz, kendi kopyasına bakar: salon
bu teknolojiyi destekliyor mu, IMAX için yeterli koltuk var mı, seans süresi filme uyuyor mu. Ticketing de koltuk
tutarken, rezervasyon ve bilet oluştururken Scheduling'e sormaz; koltuk bu salonda var mı, fiyat ne, seans kaçta
sorularını kendi kopyasından yanıtlar.

Dördüncüsü bir iş adımını tamamlar: ödeme Purchases'ta kaydedilir, biletin onaylanması Ticketing'in işidir.

**Sonucu:** kopya, event gelene kadar yoktur. Film eklendikten hemen sonra programlamaya çalışılırsa "film
bulunamadı" döner; `.http` senaryolarındaki 1,5 saniyelik iki bekleme bu yüzden var.

### Her integration event'in izlediği yol

| Adım | Nerede | Log satırı |
|---|---|---|
| 1. Domain event handler'ı event'i outbox'a yazar (iş değişikliğiyle aynı transaction) | `IntegrationEventOutbox` | `stored in outbox` |
| 2. Yayıncı satırı RabbitMQ'ya gönderir | `OutboxPublisherHostedService` | `publishing to RabbitMQ` |
| 3. Tüketici mesajı alır | `RabbitMqConsumerHostedService` | `received from RabbitMQ` |
| 4. Broker teslimi onaylar, outbox satırı kapanır | `OutboxPublisherHostedService` | `confirmed by RabbitMQ, outbox row closed` |
| 5. Handler çalışır | `IIntegrationEventHandler<T>` | `handled by ...` |

Exchange `cinema-ticketing.integration-events` (direct), routing key event tipinin adı, kuyruk
`cinema-ticketing.{EventAdı}`. RabbitMQ kapalıysa satır outbox'ta bekler; mesaj en az bir kez teslim edilir, bu
yüzden tüketiciler aynı mesajı iki kez aldığında ikinciyi etkisiz geçer.

## Domain event'ler

19 tane var. Altısının handler'ı var; kalan 13'ü yalnızca loglanır.

### Handler'ı olanlar

| Event | Aggregate ve metot | Tetikleyen | Handler ne yapar |
|---|---|---|---|
| `CinemaHallCreatedEvent` | `Cinema.AddHall()` | Salon ekleme | `CinemaHallCreatedIntegrationEvent`'i outbox'a yazar |
| `MovieCreatedEvent` | `new Movie(...)` | Film ekleme | `MovieCreatedIntegrationEvent`'i outbox'a yazar |
| `MovieScheduledEvent` | `new Schedule(...)` | Filmi salona programlama | Salon kopyasından koltukları alıp `MovieScheduledIntegrationEvent`'i outbox'a yazar |
| `PurchaseCreatedEvent` | `new Purchase(...)` | Ödeme | `PurchaseCreatedIntegrationEvent`'i outbox'a yazar |
| `ReservationConfirmedEvent` | `Reservation.Confirm()` | Rezervasyon onayı | Rezerve edilen koltukların hold'larını siler |
| `TicketIssuanceConfirmedEvent` | `TicketIssuance.Confirm()` | `PurchaseCreatedIntegrationEvent` tüketildiğinde | Biletlerin hold'larını siler; bilet rezervasyondan geldiyse rezervasyonu `Completed` yapar |

### Yalnızca loglananlar

| Event | Aggregate ve metot | Tetikleyen |
|---|---|---|
| `SeatHoldStarted` | `new SeatHold(...)` | Koltuk tutma |
| `SeatHoldConfirmed` | `SeatHold.ConfirmHold()` | Hold onayı |
| `ReservationCreatedEvent` | `new Reservation(...)` | Rezervasyon oluşturma |
| `SeatReservedEvent` | `Reservation.AddSeat()` | Rezervasyon oluşturma (koltuk başına bir kez) |
| `ReservationCompletedEvent` | `Reservation.Complete()` | Rezervasyonun biletleri ödendiğinde |
| `ReservationExpiredEvent` | `Reservation.Expire()` | `TicketingMaintenanceHostedService`, süresi dolan rezervasyon için |
| `TicketIssuanceCreatedEvent` | `new TicketIssuance(...)` | Bilet oluşturma (hold'dan ya da rezervasyondan) |
| `ReservationCanceledEvent` | `Reservation.Cancel()` | Çağıran yok |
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

## Bir ödemenin logdaki izi

```
[DomainEvent] PurchaseCreatedEvent raised, 1 handler(s): {...}
[IntegrationEvent] PurchaseCreatedIntegrationEvent stored in outbox (<id>): {...}
[DomainEvent] PurchaseCreatedEvent handled by PurchaseCreatedEventHandler
[IntegrationEvent] PurchaseCreatedIntegrationEvent publishing to RabbitMQ (<id>)
[IntegrationEvent] PurchaseCreatedIntegrationEvent received from RabbitMQ (<id>)
[IntegrationEvent] PurchaseCreatedIntegrationEvent confirmed by RabbitMQ, outbox row closed (<id>)
[DomainEvent] TicketIssuanceConfirmedEvent raised, 1 handler(s): {...}
[DomainEvent] TicketIssuanceConfirmedEvent handled by TicketIssuanceConfirmedEventDomainEventHandler
[DomainEvent] ReservationCompletedEvent raised, 0 handler(s): {...}
[IntegrationEvent] PurchaseCreatedIntegrationEvent handled by PurchaseCreatedIntegrationEventHandler (<id>)
```

`ReservationCompletedEvent` satırı yalnızca bilet bir rezervasyondan geldiyse çıkar.

# 8. Katmanlar ve Proje Yapısı

Katmanların amacı: iş kurallarını (domain) teknik ayrıntılardan (veritabanı, HTTP, mesaj kuyruğu) korumak.
Kural tektir: **bağımlılıklar içe doğru akar.** Domain hiçbir şeye bağımlı değildir.

## Projeler

| Katman | Proje (klasör) | İçinde ne var |
|---|---|---|
| Shared Kernel | `CinemaTicketingSystem.SharedKernel` (`CinemaTicketingSytem.Domain.Core`) | `Entity`, `AggregateRoot`, `ValueObject`, ortak value object'ler, event arayüzleri, `DomainClock`, hata kodları |
| Domain | `CinemaTicketingSystem.Domain` | Aggregate'ler, domain event'ler, domain servisleri, repository arayüzleri, specification'lar |
| Application sözleşmeleri | `CinemaTicketingSystem.Application.Contracts` (`...Application.Abstraction`) | Servis arayüzleri, istek/yanıt DTO'ları, integration event tanımları, outbox arayüzleri |
| Application | `CinemaTicketingSystem.Application` | Application servisleri, event handler'ları |
| Sunum | `CinemaTicketingSystem.Presentation.API` (`...API`) | Minimal API endpoint'leri, validator'lar, hata işleyiciler |
| Altyapı | `...Infrastructure.Persistence` (`...Persistence`) | EF Core `AppDbContext`, eşlemeler, repository'ler, migration'lar, outbox |
| Altyapı | `...Infrastructure.Messaging` (`...ServiceBus`) | Domain event dağıtıcısı, RabbitMQ yayıncısı ve tüketicisi |
| Altyapı | `...Infrastructure.Authentication` (`...Authentication`) | JWT üretimi, `UserContext` |
| Altyapı | `...Infrastructure.Caching` (`...Caching`) | Bellek içi önbellek |
| Altyapı | `...Infrastructure.DbMigrator` (`...DbMigrator`) | Migration'ları uygulayan konsol uygulaması |
| Bileşim kökü | `CinemaTicketingSystem.WebApi.Host` (`...Host`) | `Program.cs`, bağımlılık kayıtları, arka plan işleri, `.http` senaryoları |
| Orkestrasyon | `CinemaTicketingSystem.AppHost` | Aspire AppHost: SQL Server, RabbitMQ, migrator ve API'yi yerelde birlikte başlatır; uygulama koduna bağımlı değildir |
| Ortak çalışma zamanı ayarları | `CinemaTicketingSystem.ServiceDefaults` | OpenTelemetry (log, trace, metrik), sağlık uç noktaları, servis keşfi; API ve migrator tarafından kullanılır, iş kuralı içermez |

Bazı klasör adları proje adından farklıdır; parantez içindeki klasör adıdır.

## Bağımlılık yönü

```mermaid
flowchart TB
    HOST["Host<br/>(bileşim kökü)"]
    API["Presentation.API"]
    APP["Application"]
    CON["Application.Contracts"]
    DOM["Domain"]
    SK["SharedKernel"]
    PER["Infrastructure.Persistence"]
    MSG["Infrastructure.Messaging"]
    AUTH["Infrastructure.Authentication"]

    HOST --> API
    HOST --> APP
    HOST --> PER
    HOST --> MSG
    HOST --> AUTH
    API --> CON
    APP --> CON
    APP --> DOM
    PER --> DOM
    PER --> CON
    MSG --> CON
    AUTH --> CON
    CON --> SK
    DOM --> SK
```

Okunacak üç şey:

1. **`Domain` yalnızca `SharedKernel`'e bağımlıdır.** EF Core, ASP.NET, RabbitMQ referansı yoktur. Domain testleri
   veritabanı olmadan, milisaniyeler içinde çalışır (231 test).
2. **`Presentation.API` domain'i görmez.** Endpoint'ler yalnızca `Application.Contracts`'taki arayüzleri ve
   DTO'ları bilir. Bir endpoint yanlışlıkla bir aggregate'i dışarı veremez.
3. **Her şeyi bilen tek proje `Host`'tur.** Arayüzleri uygulamalarla orada eşleştirir.

## Bağımlılığın tersine çevrilmesi

Application servisi bir aggregate'i kaydetmek ister ama veritabanını bilmemelidir. Çözüm: arayüz içeride,
uygulaması dışarıda.

| Arayüz (içeride) | Uygulama (dışarıda) |
|---|---|
| `IReservationRepository` — Domain | `ReservationRepository` — Persistence |
| `IUnitOfWork` — Domain | `UnitOfWork` — Persistence |
| `IDomainEventMediator` — SharedKernel | `DomainEventDispatcher` — Messaging |
| `IIntegrationEventOutbox` — Application.Contracts | `IntegrationEventOutbox` — Persistence |
| `IIntegrationEventBus` — SharedKernel | `IntegrationEventBus` (RabbitMQ) — Messaging |
| `IUserContext` — SharedKernel | `UserContext` (JWT) — Authentication |
| `IPaymentGateway` — Application.Contracts | `FakePaymentGateway` (geliştirme için taklit) — Host |

RabbitMQ yerine başka bir kuyruk kullanmak, yalnızca `Infrastructure.Messaging` projesini değiştirmek demektir.
Bu projede bu gerçekten yapıldı: MassTransit'ten `RabbitMQ.Client`'a geçilirken domain ve application koduna
dokunulmadı.

## Bir isteğin yolculuğu

`POST /api/v1/ticketing/reservation/confirm/{id}`

| # | Katman | Sınıf | Ne yapar |
|---|---|---|---|
| 1 | Sunum | `ConfirmReservationEndpoint` | Rotayı eşler, `IReservationAppService.Confirm` çağırır |
| 2 | Application | `ReservationAppService` | Rezervasyonu ve seansın koltuk durumunu yükler |
| 3 | Domain | `ReservationEligibilityPolicy`, `SeatAvailabilityService` | Kuralları değerlendirir |
| 4 | Domain | `Reservation.Confirm()` | Durumu değiştirir, `ReservationConfirmedEvent` üretir |
| 5 | Application | `UnitOfWork.SaveChangesAsync()` | Kaydı başlatır |
| 6 | Altyapı | `DomainEventsInterceptor` | Kayıttan önce domain event'leri toplar |
| 7 | Altyapı | `DomainEventDispatcher` | Event'i loglar, handler'ı çalıştırır |
| 8 | Application | `ReservationConfirmedEventHandler` | Rezerve koltukların hold'larını siler |
| 9 | Altyapı | EF Core | Rezervasyon güncellemesi ve hold silmeleri tek transaction'da yazılır |
| 10 | Sunum | `EndpointResultExt.ToGenericResult` | `AppResult` → HTTP 204 |

## Klasör düzeni: context'e göre

Her katman kendi içinde bounded context'e göre bölünmüştür. Bir context'in tüm kodunu bulmak için her projede
aynı adlı klasöre bakılır.

```
CinemaTicketingSystem.Domain/BoundedContexts/
    Accounts/  Catalog/  Purchases/  Scheduling/  Ticketing/
CinemaTicketingSystem.Application/
    Account/   Catalog/  Purchase/   Schedules/   Ticketing/
CinemaTicketingSystem.API/
    Account/   Catalog/  Purchase/   Schedule/    Ticketing/
CinemaTicketingSystem.Persistence/
    Accounts/  Catalog/  Purchases/  Scheduling/  Ticketing/   Outbox/
```

Ticketing, domain'de alt bölümlere ayrılır: `Holds/`, `Reservations/`, `Issuance/`, `Shows/`, `Services/`.

## Endpoint yapısı

Her endpoint kendi klasöründedir: endpoint, validator ve ilgili DTO bir aradadır.

```
API/Ticketing/SeatHold/Create/
    CreateSeatHoldEndpoint.cs
    CreateSeatHoldRequestValidator.cs
```

Doğrulama iki katmandadır ve farklı şeyleri kontrol eder:

| Katman | Ne | Örnek |
|---|---|---|
| Sunum (`ValidationFilter<T>` + FluentValidation) | İsteğin biçimi | "Koltuk listesi boş olamaz" |
| Domain | İş kuralı | "Bu koltuk başkası tarafından tutuluyor" |

## Kayıt (dependency injection)

`CinemaTicketingSystem.Host/Extensions/DependencyInjections.Extensions.cs`:

| Metot | Ne kaydeder |
|---|---|
| `RegisterConventions` | `IScopedDependency` gibi işaret arayüzlerini taşıyan sınıfları (application servisleri) |
| `RegisterDomainServices` | `IDomainService` taşıyan domain servislerini |
| `RegisterPersistence` | `AppDbContext`, repository'ler, `UnitOfWork`, outbox |
| `RegisterServiceBus` | RabbitMQ, integration event handler'ları, domain event dağıtıcısı ve handler'ları |

## Dürüst notlar

- `Infrastructure.Persistence`, `Application.Contracts`'a bağımlıdır (outbox arayüzleri orada durduğu için).
  Altyapının application sözleşmelerine bağımlı olması katman kuralını bozmaz, ama `Persistence → Domain`
  kadar "saf" değildir.
- Tek `AppDbContext` tüm context'lerin tablolarını içerir. Context'ler şemalarla ayrılır, ama teknik olarak bir
  sorgu iki context'in tablosunu birleştirebilir. Bunu engelleyen derleyici değil, kuraldır.
- Hata kodları ve çeviri dosyaları (`en.json`, `tr.json`) Shared Kernel'dedir; tüm context'ler ortak kullanır.

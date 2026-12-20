# 9. Tutarlılık ve Transaction'lar

Bu belgenin sorusu: bir işlem sırasında **ne anında doğru olmak zorunda, ne birazdan doğru olsa yeter?**

## İki tür tutarlılık

| | Anında (transactional) | Sonradan (eventual) |
|---|---|---|
| Nerede | Bir aggregate'in içinde; aynı context'te domain event handler'larıyla | Context'ler arasında |
| Araç | Veritabanı transaction'ı | Outbox + RabbitMQ |
| Başarısız olursa | Hiçbir şey kaydedilmez | Yeniden denenir; sonunda dead-letter |
| Örnek | Rezervasyon onayı + hold'ların silinmesi | Ödeme → biletin onaylanması |

Kural: **aggregate içinde anında, aggregate'ler ve context'ler arasında sonradan.** Projede bir istisna var:
aynı context'teki domain event handler'ları aynı transaction'da çalışır (aşağıda).

## Bir `SaveChanges` içinde ne olur?

```mermaid
sequenceDiagram
    participant S as Application servisi
    participant U as UnitOfWork
    participant I as DomainEventsInterceptor
    participant D as DomainEventDispatcher
    participant H as Domain event handler
    participant DB as Veritabanı
    participant P as Outbox yayıncısı

    S->>U: SaveChangesAsync()
    U->>I: SavingChanges (kayıttan önce)
    loop event kalmayana kadar (en çok 10 tur)
        I->>D: aggregate'lerin domain event'leri
        D->>H: HandleAsync(event)
        H-->>D: başka aggregate değişir
    end
    U->>U: IntegrationEventsToOutboxInterceptor:<br/>integration event'ler outbox satırı olur
    U->>DB: TEK transaction:<br/>tüm aggregate değişiklikleri + outbox satırları
    DB-->>U: tamam
    U->>P: uyandır (outbox'ta yeni satır var)
```

Dikkat edilecek üç şey:

1. **Domain event'ler kayıttan önce dağıtılır.** Handler'ın yaptığı değişiklik aynı transaction'a girer.
2. **Handler yeni event üretebilir.** Örnek: ödeme onayı → `TicketIssuanceConfirmedEvent` → handler rezervasyonu
   tamamlar → `ReservationCompletedEvent`. Dağıtım, event kalmayana kadar sürer.
3. **Bir handler hata verirse hiçbir şey kaydedilmez.** Ne aggregate, ne hold silmeleri, ne outbox satırı.
4. **Integration event'ler domain event'lerden sonra toplanır.** Bir handler'ın değiştirdiği aggregate de
   integration event üretebilir; o da aynı transaction'daki outbox'a girer.

## "Bir transaction'da bir aggregate" kuralı ve istisnaları

Klasik kural: bir transaction yalnızca bir aggregate'i değiştirir; diğerleri event'le, sonradan güncellenir.

Projede aynı context içinde bu kural bilinçli olarak esnetiliyor:

| Tetikleyen | Aynı transaction'da değişen diğer aggregate'ler | Neden anında |
|---|---|---|
| `Reservation.Confirm()` | Rezerve koltukların `SeatHold`'ları silinir | Rezervasyon koltuğu koruyor; hold artık gereksiz |
| Bilet kesme | Kullanılan `SeatHold`'lar silinir; süresi dolmuş eski kesimler iptal edilir | Koltuğun sahipliği hold'dan kesime geçer; arada boşluk olmamalı |
| `TicketIssuance.Confirm()` | Varsa `Reservation` tamamlanır | Ödenmiş bilet ile "hâlâ bekleyen" rezervasyon aynı anda görünmemeli |
| Hold oluşturma | Birden çok `SeatHold` birlikte eklenir; süresi dolmuş eskiler silinir | Müşteri iki koltuk istediyse ya ikisi ya hiçbiri |

Bedeli: bu aggregate'ler aynı veritabanında olmak zorunda. Ticketing tek bir context olduğu için sorun değil.
**Context sınırı aşılırken bu asla yapılmaz**; orada her zaman integration event kullanılır.

## Context'ler arası: outbox

Sorun: ödeme kaydedildi ama "ödendi" mesajı RabbitMQ'ya gönderilemeden uygulama çöktü. Para alındı, bilet
onaylanmadı.

Çözüm, mesajı iki ayrı sisteme (veritabanı ve kuyruk) aynı anda yazmaya çalışmamaktır:

| Adım | Ne | Garanti |
|---|---|---|
| 1 | Ödeme ve outbox satırı **aynı transaction'da** veritabanına yazılır | İkisi birlikte var ya da yok |
| 2 | Ayrı bir iş (`OutboxPublisherHostedService`) bekleyen satırları RabbitMQ'ya gönderir | Broker kapalıysa bekler, sonra dener |
| 3 | Broker onaylayınca satır "yayınlandı" olarak işaretlenir | Onaysız satır yeniden gönderilir |

Tablo: `messaging.OutboxMessages` (`EventName`, `Payload`, `OccurredOnUtc`, `ProcessedOnUtc`, `Attempts`,
`LastError`).

Sınandı: RabbitMQ durdurulup ödeme yapıldı. İstek `204` döndü, satır outbox'ta bekledi; broker açılınca bilet
onaylandı.

## En az bir kez teslim → idempotent tüketici

Outbox bir mesajın **kaybolmamasını** sağlar, **bir kez gelmesini** değil. Adım 2 ile 3 arasında çökme olursa
mesaj yeniden gönderilir. Bu yüzden her tüketici aynı mesajı ikinci kez aldığında zararsız olmalıdır.

| Tüketici | Nasıl idempotent |
|---|---|
| `CinemaHallCreatedIntegrationEventHandler` | Snapshot varsa çıkar |
| `MovieCreatedIntegrationEventHandler` | Snapshot varsa çıkar |
| `ShowMovieCreatedIntegrationEventHandler` | Film kopyası varsa çıkar |
| `MovieScheduledIntegrationEventHandler` | Gösterim kopyası varsa çıkar |
| `MovieShowTimeChangedIntegrationEventHandler` | Aynı saati ikinci kez yazmak hiçbir şeyi değiştirmez |
| `TicketIssuanceCreatedIntegrationEventHandler` | Ödeme talebi varsa çıkar |
| `PurchaseCreatedIntegrationEventHandler` | `TicketIssuance.Confirm()` zaten onaylıysa hiçbir şey yapmaz, event üretmez |
| `PurchaseRejectedIntegrationEventHandler` | Satın alma zaten iade edilmişse çıkar |

Aynı düşünce API tarafında da var: bir rezervasyonu ikinci kez onaylamak hata değildir, `204` döner.

## Tüketici hata verirse

```
1. deneme ─ hata ─► 300 ms bekle
2. deneme ─ hata ─► 600 ms bekle
3. deneme ─ hata ─► mesaj cinema-ticketing.dead-letter kuyruğuna
```

Her deneme yeni bir kapsamda (scope) çalışır; yarım kalmış bir değişiklik bir sonraki denemeye taşınmaz.
Dead-letter'a düşen mesaj kaybolmaz; bir insanın bakması gerekir.

## Eşzamanlılık: aynı koltuk, aynı an

İki müşteri aynı koltuğu aynı milisaniyede isterse:

```
A: koltuk boş mu? ── evet ──┐
B: koltuk boş mu? ── evet ──┤  (ikisi de aynı anda baktı)
A: hold ekle ───────────────┤
B: hold ekle ───────────────┘  ← ikisi de başarılı olursa kural çiğnenir
```

Uygulamadaki kontrol (`SeatAvailabilityService`) bu yarışı tek başına önleyemez. Son savunma veritabanındadır:

```
UX_SeatHolds_Screening_Seat: (ScheduledMovieShowId, ScreeningDate, Row, Number)  UNIQUE
```

İkinci `INSERT` reddedilir; `UnitOfWork` bunu `UniqueConstraintViolationException`'a çevirir, application servisi
`409 Seat ... is currently held by another customer` döner.

Sınandı: 10 turda iki istek aynı anda gönderildi. Her turda tam bir kazanan çıktı; **10 turun 10'unda** uygulama
kontrolü yarışı kaçırdı ve index devreye girdi. Index olmasa çifte hold oluşurdu.

Ders: "önce kontrol et, sonra yaz" eşzamanlı isteklerde yetmez. Değişmez ya tek bir aggregate'in içinde
(optimistic concurrency ile) ya da veritabanı kısıtıyla korunmalıdır.

### Aynı kuralın dört savunma hattı

Koltuğun sahipliği aşamalardan geçer: hold → (rezervasyon) → bilet kesimi → satış. Her aşamanın kendi kısıtı var:

| Aşama | Yarış | Kısıt | Sınandı |
|---|---|---|---|
| Koltuk tutma | İki müşteri aynı koltuk | `SeatHolds` unique index | 10 turda 10 tek kazanan |
| Bilet kesme | Aynı istek iki kez (çift tıklama) | `LiveTicketSeats` unique index'li görünüm; hold bir kez silinebilir | 5 turda 5 tek kesim |
| Ödeme | Aynı kesim için iki ödeme | `Purchases.TicketIssuanceId` unique index; kaybeden ödeme iade edilir | Bir `204`, bir `409` |
| Programlama | Aynı salona çakışan iki seans | `CinemaHallSnapshot.ProgramVersion` eşzamanlılık belirteci | 5 turda 5 tek kayıt |

`LiveTicketSeats` bir **indexed view**'dur: iptal edilmemiş kesimlerin biletlerini `(gösterim, gün, sıra, numara)`
olarak listeler ve üzerinde unique index vardır. Koltuk `Tickets` tablosunda, gösterim ve gün `TicketIssuance`
tablosunda durduğu için sıradan bir unique index bu kuralı ifade edemez.

Kaybeden istek `409` alır. Özel bir mesajı olmayan çakışmalar için `ConflictExceptionHandler` genel bir "tekrar
deneyin" yanıtı döner.

## Telafi (compensation)

İki context'i tek transaction'a almak mümkün değildir. Ödeme Purchases'ta alınır, bilet Ticketing'de onaylanır;
ikisinin arasında RabbitMQ vardır.

| Durum | Ne olur |
|---|---|
| Ödeme süresi dolmuş | Purchases kendi kopyasına bakar ve ödemeyi baştan reddeder (`409`) |
| Ödeme son saniyede alındı, onay gelmeden kesim iptal edildi | Ticketing `PurchaseRejectedIntegrationEvent` yayınlar → Purchases iade eder, satın alma `Refunded` olur |
| Aynı kesim için iki ödeme aynı anda geçti | Unique index birini reddeder; o istek kendi çekimini hemen iade eder |

İkinci satırı seyrekleştirmek için arka plan işi, ödeme süresi dolan kesimi 1 dakika gecikmeyle iptal eder.

## Zamana bağlı kurallar

Bazı durumlar bir istekle değil, zamanın geçmesiyle değişir.

| Kural | Anında nasıl doğru | Kalıcı durumu kim günceller |
|---|---|---|
| Hold 5 dakikada sona erer | `SeatHold.IsExpired()` saati okur; süresi dolan hold koltuğu tutmaz | `TicketingMaintenanceHostedService` siler |
| Rezervasyon seanstan 4 saat önce sona erer | Sorgu `ExpirationTime > şimdi` ölçütünü içerir | Aynı iş `Expired` yapar, `ReservationExpiredEvent` üretir |
| Ödenmeyen bilet kesimi 10 dakikada koltuğu bırakır | `TicketIssuance.OccupiesSeat()` saati okur | Aynı iş `Cancelled` yapar; Purchases'a event gider |
| Başlamış ya da geçmiş seansa koltuk alınmaz | `ScheduledMovieShow.EnsureCanBeBooked()` saati okur | — |

Önemli ayrıntı: kuralın doğruluğu arka plan işine **bağlı değildir**. İş hiç çalışmasa bile süresi dolmuş bir hold
ya da rezervasyon koltuğu tutmaz, çünkü her okuma saati kontrol eder. İş yalnızca kayıtları temizler ve event'i
üretir. Aralığı: `Ticketing:MaintenanceIntervalSeconds` (varsayılan 60).

Saat tek bir yerden okunur: `DomainClock.UtcNow`. Her yerde UTC.

## Özet: hangi garanti nerede

| Garanti | Mekanizma |
|---|---|
| Aggregate her zaman geçerli | Kurallar aggregate'in metotlarında; setter'lar kapalı |
| Aynı context'teki yan etkiler ya hep ya hiç | Domain event handler'ları aynı transaction'da |
| Integration event kaybolmaz | Transactional outbox |
| Mesaj iki kez gelirse zarar vermez | Idempotent tüketiciler |
| Bozuk mesaj kuyruğu tıkamaz | 3 deneme + dead-letter kuyruğu |
| Bir koltuk tek müşteride, bir kez satılır | Domain servisi + her aşamada veritabanı kısıtı |
| Ödeme alındıysa ya bilet onaylanır ya para iade edilir | Telafi event'i |
| Süre dolunca hak biter | Her okumada saat kontrolü + temizlik işi |

## Derste sorulacak sorular

1. Ödeme ile bilet onayı neden aynı transaction'da değil? Olsaydı ne kazanır, ne kaybederdik?
2. Rezervasyon onayı ile hold silme neden aynı transaction'da? Ayrı olsaydı hangi hatalı durum görülebilirdi?
3. Outbox olmadan, "önce kaydet, sonra yayınla" yaklaşımında hangi an tehlikelidir?
4. Unique index olmadan aynı kural başka nasıl korunabilirdi?
5. Arka plan işi bir saat çalışmasa sistem hangi yanlış cevabı verirdi? (Cevap: hiçbirini.)

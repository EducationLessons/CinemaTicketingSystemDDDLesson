# 2. Ortak Dil (Ubiquitous Language)

Ortak dil, iş tarafının ve geliştiricinin aynı kelimeyi aynı anlamda kullanmasıdır. Kelime konuşmada, kodda ve
veritabanında aynıdır. Bir kelimenin anlamı ancak bir bounded context içinde kesindir.

## Sözlük

### Catalog

| Terim | Kodda | Anlamı |
|---|---|---|
| Sinema | `Cinema` | Adı ve adresi olan işletme; salonların sahibi |
| Salon | `CinemaHall` | Sinemanın içindeki gösterim salonu; desteklediği teknolojiler ve koltukları var |
| Koltuk | `Seat` | Salondaki fiziksel koltuk; konumu ve tipi var |
| Koltuk tipi | `SeatType` | Regular, VIP, Accessible |
| Film | `Movie` | Başlık, süre, poster, desteklediği teknoloji |
| Gösterim teknolojisi | `ScreeningTechnology` | Standard, IMAX ...; birden fazlası birlikte seçilebilir |
| Vizyona girmek | `Movie.StartShowing()` | Filmin gösterilmeye başlaması |

### Scheduling

| Terim | Kodda | Anlamı |
|---|---|---|
| Program | `Schedule` | Bir filmin bir salonda, belirli bir saat aralığında ve fiyatla gösterilmesi |
| Seans saati | `ShowTime` | Başlangıç ve bitiş saati; seans gece yarısını aşabilir |
| Gösterim günleri | `ScreeningPeriod` | Programın oynadığı ilk ve son gün; arada her gün bir seans |
| Çakışma | `ShowTime.ConflictsWith()` | İki seansın, aradaki 30 dakikalık temizlik süresi dahil üst üste gelmesi |
| Uyumluluk | `MovieHallCompatibilityService` | Salonun filmin teknolojisini desteklemesi; IMAX için en az 100 koltuk |
| Film kopyası | `MovieSnapshot` | Scheduling'in film hakkında bildiği kadarı: süre, teknoloji |
| Salon kopyası | `CinemaHallSnapshot` | Scheduling'in salon hakkında bildiği kadarı: koltuk sayısı, teknoloji, koltuk düzeni |

### Ticketing

| Terim | Kodda | Anlamı |
|---|---|---|
| Gösterim | `ScheduledMovieShow` | Satışa açık seans; Ticketing'in programdan aldığı kopya |
| Gösterim tarihi | `ScreeningDate` | Seansın hangi gün izleneceği; program saati verir, müşteri günü seçer |
| Koltuk konumu | `SeatPosition` | Sıra ve numara ("A", 3) |
| Koltuk tutma | `SeatHold` | Müşterinin bir koltuk üzerindeki kısa süreli hakkı |
| Bekleyen / onaylı hold | `HoldStatus.Pending` / `Confirmed` | Seçildi ama onaylanmadı / onaylandı, rezervasyona ya da bilete dönüşebilir |
| Rezervasyon | `Reservation` | Ödeme yapmadan koltuk ayırmak; seanstan 4 saat önce sona erer |
| Bilet kesme | `TicketIssuance` | Bir müşteri için kesilen biletlerin tamamı; 10 dakika ödeme bekler, ödeme gelince onaylanır |
| Bilet | `Ticket` | Tek bir koltuk için giriş hakkı; kodu ve fiyatı var |
| Müşteri | `CustomerId` | Koltuğu tutan, rezerve eden, bileti alan kişi |

### Purchases

| Terim | Kodda | Anlamı |
|---|---|---|
| Ödeme talebi | `PaymentRequest` | Ödenmeyi bekleyen şey: kim, ne kadar, ne zamana kadar; Ticketing'den gelen kopya |
| Satın alma | `Purchase` | Ödeme sağlayıcısının onayladığı ödeme; iade edilebilir |
| Ödeyen | `PayerId` | Ödemeyi yapan kişi |

### Accounts

| Terim | Kodda | Anlamı |
|---|---|---|
| Kullanıcı | `User` | Sisteme kayıtlı kişi; e-posta, kullanıcı adı, şifre |
| Yenileme belirteci | `RefreshToken` | Oturumu yeniden açmak için kullanılan belirteç |

## Aynı kişi, üç isim

Tek bir gerçek insan üç context'te üç farklı adla anılır:

| Context | Adı | Neden bu ad |
|---|---|---|
| Accounts | Kullanıcı (`UserId`) | Giriş yapan, şifresi olan biri |
| Ticketing | Müşteri (`CustomerId`) | Koltuk seçen, bilet alan biri |
| Purchases | Ödeyen (`PayerId`) | Parası çekilen biri |

Üçünün de değeri aynı `Guid`'dir ve JWT'den gelir. Yine de ayrı tiplerdir: Ticketing'in kodu "kullanıcının şifresi"
gibi bir şeyi düşünemez bile, çünkü elinde yalnızca bir `CustomerId` vardır. Derste sorulacak soru: tek bir
`UserId` kullansak ne kaybederdik? Cevap: her context'in kendi dilini ve Accounts'tan bağımsızlığını.

## Aynı şey, üç model

| Gerçek dünyada | Catalog | Scheduling | Ticketing |
|---|---|---|---|
| Bir film | `Movie` (zengin) | `MovieSnapshot` (süre, teknoloji) | `ShowMovie` (başlık) |
| Bir salon | `CinemaHall` + `Seat` listesi | `CinemaHallSnapshot` | `ScheduledMovieShow.HallSeats` |
| Bir seans | — | `Schedule` (sahibi) | `ScheduledMovieShow` (kopya) |

Kopyalar bilerek küçüktür: her context yalnızca kendi kurallarını çalıştırmak için gereken alanları tutar.

Aynı düşünce Ticketing ile Purchases arasında da var: Ticketing'in `TicketIssuance`'ı Purchases'ta `PaymentRequest`
olarak görünür. Purchases için o bir "bilet" değil, bir "alacak"tır.

## Dil kodda nasıl görünür?

Metot adları iş cümleleridir, teknik işlem adları değil:

| İş cümlesi | Kod |
|---|---|
| "Sinemaya salon ekle" | `cinema.AddHall(hall)` |
| "Koltuk tutmayı onayla" | `seatHold.ConfirmHold()` |
| "Rezervasyonu onayla" | `reservation.Confirm(startTime)` |
| "Rezervasyonun süresi doldu" | `reservation.Expire()` |
| "Bileti onayla" | `ticketIssuance.Confirm()` |

`SetStatus(1)` ya da `Update()` gibi adlar yoktur; durum yalnızca bu metotlarla değişir.

## Dil bozulduğunda

Projenin eski sürümünde `HoldStatus { Active, Hold, Expired }` vardı. Yeni oluşan hold'un adı `Active`'ti ama
sistem onu aktif saymıyordu; onaylanmış hold'un adı ise `Hold`'du. Aynı kodda gerçek bir hata da vardı: "aktif hold"
sorgusu yeni oluşan hold'ları görmediği için iki müşteri aynı koltuğu tutabiliyordu. Adlar `Pending` ve `Confirmed` olarak düzeltildi. Ayrıntısı:
[inceleme raporu](ddd-review.md).

Ders: yanlış ad yalnızca okunabilirlik sorunu değildir; kuralın yanlış yazılmasına yol açar.

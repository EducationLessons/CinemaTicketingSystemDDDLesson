# 1. Stratejik Tasarım

Stratejik tasarım "hangi modeli nerede kuracağız?" sorusudur. Kod yazmadan önce alanın parçalarını ve sınırlarını
belirler.

## Alan (domain)

Bir sinema zincirinin bilet satışı: sinemalar ve salonlar tanımlanır, filmler programa konur, müşteri koltuk seçer,
rezervasyon yapar ya da bilet alır, ödeme yapar.

## Alt alanlar (subdomain)

Alt alan, işin doğal bir parçasıdır; yazılımdan bağımsız olarak vardır.

| Alt alan | Tür | Neden |
|---|---|---|
| Bilet satışı (koltuk tutma, rezervasyon, bilet) | **Core** | İşin rekabet ettiği yer. Kurallar burada yoğun: bir koltuk tek kişide olmalı, süreler, kapasite. En çok özen buraya gider. |
| Program (hangi film, hangi salonda, kaçta) | **Supporting** | İşe özgü ama ayırt edici değil. Çakışma ve uyumluluk kuralları var. |
| Katalog (sinema, salon, koltuk, film) | **Supporting** | Çoğunlukla veri tanımı; az kural. |
| Ödeme | **Generic** | Her işte benzer. Gerçek hayatta bir ödeme sağlayıcısına devredilir. |
| Kimlik (kayıt, giriş) | **Generic** | Hazır çözümle karşılanır; projede ASP.NET Identity ve JWT. |

Bu sınıflandırma bir yorumdur, kodda yazılı değildir. Dersin sorusu şudur: en iyi geliştiriciler ve en çok test
nereye gitmeli? Cevap core alt alandır.

## Bounded context'ler

Bounded context, bir modelin ve o modelin dilinin geçerli olduğu sınırdır. Projede beş tane var; her biri
`CinemaTicketingSystem.Domain/BoundedContexts/` altında bir klasördür.

| Context | Sorumluluk | Aggregate'ler | Alt alan |
|---|---|---|---|
| **Catalog** | Sinema, salon, koltuk ve film tanımları | `Cinema`, `Movie` | Katalog |
| **Scheduling** | Filmi salonun programına koymak | `Schedule`, `MovieSnapshot`, `CinemaHallSnapshot` | Program |
| **Ticketing** | Koltuk tutma, rezervasyon, bilet | `SeatHold`, `Reservation`, `TicketIssuance`, `ScheduledMovieShow`, `ShowMovie` | Bilet satışı |
| **Purchases** | Ödeme almak | `Purchase`, `PaymentRequest` | Ödeme |
| **Accounts** | Kullanıcı ve oturum | `User`, `RefreshToken` | Kimlik |

Bunlara ek olarak **Shared Kernel** (`CinemaTicketingSytem.Domain.Core`) var: tüm context'lerin paylaştığı küçük
çekirdek. İçinde temel sınıflar (`Entity`, `AggregateRoot`, `ValueObject`), ortak value object'ler (`Price`,
`Duration`, `SeatPosition`, `SeatLayout`), event arayüzleri ve `DomainClock` bulunur.

## Alt alan ile bounded context aynı şey değil

| | Alt alan | Bounded context |
|---|---|---|
| Nerede yaşar | Problem uzayında (iş) | Çözüm uzayında (yazılım) |
| Kim belirler | İşin doğası | Tasarım kararı |
| Projede | "Bilet satışı" | `Ticketing` |

Bu projede bire bir eşleşiyorlar. Her zaman böyle olmaz: eski bir sistemde tek bir context birkaç alt alanı
kapsayabilir.

## Sınırı nereden çizdik?

Sınırın doğru yerde olduğunun işareti, aynı kelimenin iki tarafta farklı anlam taşımasıdır.

| Kelime | Catalog'da | Scheduling'de | Ticketing'de |
|---|---|---|---|
| Film | Başlık, poster, açıklama, süre, gösterim tarihleri (`Movie`) | Yalnızca süre ve teknoloji (`MovieSnapshot`) | Yalnızca kimlik ve başlık (`ShowMovie`) |
| Salon | Ad, koltuklar, koltuk tipleri (`CinemaHall`) | Koltuk sayısı, teknoloji, koltuk düzeni (`CinemaHallSnapshot`) | Gösterimin koltuk listesi (`ScheduledMovieShow.HallSeats`) |
| Koltuk | Tipi olan bir nesne: Regular, VIP, Accessible (`Seat`) | — | Bir konum: sıra ve numara (`SeatPosition`) |

Catalog filmin posterini bilir, Scheduling bilmez ve bilmesi gerekmez. Tek bir büyük `Movie` sınıfı her ihtiyacı
karşılamaya çalışsaydı, her değişiklik üç ekibi de etkilerdi. Ayrıntısı: [Ortak dil](02-ortak-dil.md).

## Bu projede sınırlar nasıl uygulanıyor?

Proje bir **modüler monolit**: tek uygulama, tek veritabanı, ama context'ler birbirinden ayrı.

| Kural | Nasıl sağlanıyor |
|---|---|
| Bir context'in domain kodu başka context'in tipini kullanmaz | `BoundedContexts/` altındaki klasörler arasında `using` yok |
| Aggregate'ler birbirine nesne ile değil kimlik ile bağlanır | `Schedule.MovieId`, `TicketIssuance.ScheduledMovieShowId` |
| Context'ler birbirini doğrudan çağırmaz | İletişim integration event ile; bkz. [iletişim](03-bounded-context-iletisimi.md) |
| Her context'in kendi veritabanı şeması var | `catalogs`, `scheduling`, `Ticketing`, `Purchases`, `accounts`, `messaging` |

**Dürüst not:** tek `AppDbContext` ve tek veritabanı kullanıldığı için sınırı derleyici değil disiplin koruyor.
Mikroservise geçilirse her context kendi veritabanını alır; kod tarafında bunun için değişmesi gereken çok az şey
kaldı, çünkü context'ler zaten yalnızca event'lerle konuşuyor.

# DDD Ders Notları — CinemaTicketingSystem

Bu klasör, projeyi Domain-Driven Design anlatırken kullanmak için hazırlandı. Her belge bir konuyu, projedeki
gerçek kodla anlatır. Sıra, dersin doğal akışına göredir.

## Okuma sırası

| # | Belge | Soru |
|---|---|---|
| 1 | [Stratejik tasarım](01-stratejik-tasarim.md) | Alan nedir, hangi parçalara ayrıldı, neden? |
| 2 | [Ortak dil](02-ortak-dil.md) | Aynı kelime farklı context'lerde ne anlama geliyor? |
| 3 | [Context map](context-map.md) | Context'ler arasındaki ilişkiler ve desenler neler? |
| 4 | [Bounded context'ler nasıl konuşuyor](03-bounded-context-iletisimi.md) | Bir context'teki değişiklik diğerine nasıl ulaşıyor? |
| 5 | [Taktik tasarım](04-taktik-tasarim.md) | Entity, value object, aggregate, domain servisi kodda nasıl görünüyor? |
| 6 | [Aggregate kataloğu](05-aggregate-katalogu.md) | Hangi aggregate hangi kuralı koruyor? |
| 7 | [Event'ler](events.md) | Hangi domain ve integration event'ler var, kim dinliyor? |
| 8 | [Katmanlar](06-katmanlar.md) | Projeler nasıl ayrıldı, bağımlılık yönü ne? |
| 9 | [Tutarlılık ve transaction'lar](07-tutarlilik.md) | Ne aynı anda, ne sonradan tutarlı oluyor? |
| 10 | [Uçtan uca senaryo](08-uctan-uca-senaryo.md) | Bilet alınırken sistemde adım adım ne oluyor? |
| 11 | [İnceleme raporu](ddd-review.md) | Projede hangi DDD hataları vardı, nasıl düzeltildi? |

Görsel özet: [events-infographic.svg](events-infographic.svg)

## Bir ders için önerilen akış

1. **Problem** (1, 2): sinema bileti satmak; kelimelerin context'e göre değişen anlamı.
2. **Sınırlar** (3, 4): beş context, aralarındaki event'ler, kopya modeller.
3. **Model** (5, 6): bir aggregate'in içi; kuralın sahibi kim?
4. **Çalışan sistem** (7, 9, 10): `00-full-scenario.http` çalıştırılır, log satırları belgeyle birlikte okunur.
5. **Dersler** (11): gerçek hatalar ve düzeltmeleri.

## Projeyi çalıştırmak

### Aspire ile (önerilen)

Tek komut SQL Server'ı, RabbitMQ'yu, migration'ı ve API'yi doğru sırayla başlatır. Gereken: .NET 11 SDK, Docker ve
[Aspire CLI](https://aspire.dev).

```bash
aspire start --apphost CinemaTicketingSystem.AppHost/CinemaTicketingSystem.AppHost.csproj
```

| Kaynak | Ne | Not |
|---|---|---|
| `sql` → `CinemaTicketingDb` | SQL Server container'ı ve veritabanı | Kalıcı volume; yeniden başlatınca veri durur |
| `rabbitmq` | RabbitMQ container'ı (yönetim arayüzüyle) | Kalıcı volume |
| `db-migrator` | EF Core migration'larını uygular, sonra kapanır | API bunun bitmesini bekler |
| `api` | Web API, `http://localhost:5094` | `.http` senaryoları bu adresi kullanır |

Bağlantı bilgileri AppHost tarafından verilir; `appsettings.Development.json`'daki değerler kullanılmaz. Komutun
yazdığı dashboard adresinden her kaynağın durumu ve logları (event logları dahil) izlenir. Durdurmak için
`aspire stop`.

Kaynak grafiği: `CinemaTicketingSystem.AppHost/AppHost.cs`.

API ve migrator `CinemaTicketingSystem.ServiceDefaults` projesini kullanır: logları, trace'leri ve metrikleri
OpenTelemetry ile dashboard'a gönderir, API'ye `/health` ve `/alive` uç noktalarını ekler. Bir integration event'in
yayınlanması ve tüketilmesi dashboard'da tek bir trace olarak görünür. Aspire olmadan çalıştırıldığında hiçbir yere
veri gönderilmez.

### Aspire olmadan

| Gereken | Not |
|---|---|
| .NET 11 SDK | |
| SQL Server | Bağlantı: `ConnectionStrings:CinemaTicketingDb` |
| RabbitMQ | `localhost:5672`, `guest/guest` (`RabbitMq` ayar bölümü) |

```bash
# 1. Veritabanını oluştur / güncelle
dotnet run --project CinemaTicketingSystem.DbMigrator

# 2. API'yi başlat (http://localhost:5094)
dotnet run --project CinemaTicketingSystem.Host --launch-profile http
```

Senaryolar `CinemaTicketingSystem.Host/https/` altında: `00-full-scenario.http` her şeyi tek dosyada, `01`–`06`
aynı akışı adım adım çalıştırır.

Bu belgeler 2026-12-18 tarihli koda göre yazıldı.

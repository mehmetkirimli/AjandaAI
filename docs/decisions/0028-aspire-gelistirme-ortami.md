# 0028 - Geliştirme ortamı: Aspire (docker-compose'un yerine)
**Durum:** Kabul edildi
**Tarih:** 2026-12-07

## Bağlam
Geliştirme ortamı üç ayrı adımla açılıyordu: `docker compose up -d` (Postgres + Mongo), `dotnet run` (API),
`npm run dev` (web). Loglar Mongo'da, trace yoktu. Ürün sahibi Aspire'ı öğrenmek ve kullanmak istedi;
mevcut veriler test verisiydi, silinmesi kabul edildi. Aspire 17.0.1 (.NET 10 ister; ADR 0026).

## Karar
- `backend/src/AjandaAI.AppHost`: Postgres 16, Mongo 7, API ve web'i başlatır. Repo kökünden `aspire run`
  (`aspire.config.json`). 17'nin yeni biçimi: `Microsoft.NET.Sdk` + `AddDotnetProject` (eski
  `Aspire.AppHost.Sdk` / `AddProject<T>` obsolete). docker-compose.yml kaldırıldı.
- `backend/src/AjandaAI.ServiceDefaults`: OpenTelemetry + `/health`, `/alive`. Yalnızca Api referans eder.
- **Portlar sabit** (Aspire varsayılanı rastgele): Postgres 5434, Mongo 27018, API 5250, web 5173. Bunlara bağlı
  olanlar: integration testler, MCP'ler, CORS, e-posta doğrulama linki, Vite proxy'si, `.env.development`.
- **İmaj sürümleri sabit**: Aspire 17 varsayılanı postgres:18 / mongo:9.0; `WithImageTag("16")` / `("7")`.
  `WithImageTag`, `WithDataVolume`'dan önce gelir (veri yolu sürüme göre seçilir).
- **Container'lar kalıcı** (`ContainerLifetime.Persistent`), adları sabit (`ajandaai-postgres`, `ajandaai-mongo`):
  AppHost kapansa da veritabanları ve MCP bağlantıları çalışır; integration testler AppHost'suz koşar.
- **Bağlantılar Aspire'dan**: `WithReference(db, connectionName: "DefaultConnection")`; Serilog Mongo adresi
  `Serilog__WriteTo__1__Args__databaseUrl` ile (WriteTo dizisinde MongoDB 2. eleman). Web'e
  `VITE_API_BASE_URL`. Aspire'sız `dotnet run` için appsettings.Development.json aynı değerleri taşır.
- **Mongo artık şifreli ve TLS zorunlu** (Aspire varsayılanı; sertifika ASP.NET Core geliştirme sertifikası).
  Serilog adresi `...?authSource=admin&tls=true`. MCP için salt okunur `ajandaai_okuma` kullanıcısı
  (`docker/mongo-init/`). Root kullanıcı yalnızca uygulamanın.
- **Okuma rolü script'i ikiye bölündü**: init script'i boş veritabanında var olmayan tablolara izin veriyordu
  (sıfırdan kurulumda init yarıda kesilirdi; dolu volume yüzünden hiç fark edilmemişti). Tablo kısıtları
  `docker/postgres-sonrasi/okuma-tablo-yetkileri.sql` ile her migration'dan sonra verilir.
- **ServiceDefaults şablondan farkları**: resilience ve service discovery çıkarıldı (servisler arası HTTP yok;
  tüm HttpClient'lara gizli retry istenmedi, ADR 0025). Health endpoint'leri `AllowAnonymous` (FallbackPolicy).
- **Loglar**: Serilog `writeToProviders: true` → Mongo + konsol + Aspire dashboard. Health yoklamaları
  Serilog filtresiyle hiç loglanmaz (ilk denemede Mongo'daki 18 logun 16'sı health yoklamasıydı).

## Gerekçe
- Tek komut, tek ekran: kaynak durumu, loglar, trace'ler ve metrikler dashboard'da; `aspire` CLI ile
  terminalden de (`describe`, `logs`, `wait`, `resource api rebuild`).
- Sabit portlar ve kalıcı container'lar sayesinde Aspire dışı her şey (testler, MCP, `dotnet run`) aynen çalışır.

## Sonuçlar
- Doğrulama: tüm kaynaklar Healthy; 134 unit + 252 integration test yeşil; Postgres ve Mongo init script'leri
  sıfırdan kurulumda çalıştı; okuma kullanıcıları okur, gizli tablo / yazma / silme reddedilir; Aspire'sız
  `dotnet run` Mongo'ya TLS ile yazar; web `VITE_API_BASE_URL`'i Aspire'dan alır.
- Yeni gereksinim: Aspire CLI (`dotnet tool install --global Aspire.Cli`).
- AddDatabase, Postgres imajının kendi açtığı `ajandaai` veritabanını yeniden oluşturmaya çalışır;
  container logunda zararsız bir `database "ajandaai" already exists` satırı görünür.
- Loglar iki yerde: Mongo (kalıcı, MCP ile sorgulanır) ve dashboard (geçici, yalnızca AppHost açıkken).
- Mongo MCP kaydı kullanıcı ayarıdır; yeni bağlantı dizesiyle elle yeniden eklenir (docs/mcp-kurulum.md).
- Açık: Aspire `publish`/`deploy` (canlı ortam) kullanılmıyor; ayrı karar.

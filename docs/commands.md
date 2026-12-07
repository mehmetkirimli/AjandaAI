# Commands

Tüm komutlar repo kökünden çalıştırılır. .NET solution `backend/`, web istemcisi `frontend/`
altındadır (ADR 0021). Kökte `.sln` yoktur; build/test için klasör adı verilir: `dotnet build backend`.

## Build
dotnet build backend                          → tüm solution'ı derler
dotnet build backend --nologo                 → sade çıktı
dotnet clean backend                          → build çıktılarını siler
dotnet restore backend                        → paketleri geri yükler

## Test
dotnet test backend                                    → hepsi (unit + entegrasyon)
dotnet test backend/tests/AjandaAI.Tests               → sadece unit testler (sahte repository, DB gerekmez)
dotnet test backend/tests/AjandaAI.IntegrationTests    → sadece entegrasyon testleri (gerçek HTTP + PostgreSQL)
dotnet test backend --filter "FullyQualifiedName~Activity"  → sadece Activity testleri

### Entegrasyon testleri
ÖN KOŞUL: ajandaai-postgres container'ı ayakta olmalı (bir kez `aspire run`; container kalıcıdır)
ve ajandaai_test veritabanı mevcut olmalı (bkz. "Test veritabanı"). Postgres kapalıysa
entegrasyon testlerinin hepsi bağlantı hatasıyla kırılır; unit testler etkilenmez.

- API, WebApplicationFactory<Program> ile bellekte "Test" ortamında açılır → ajandaai_test.
- Bağlanılan veritabanı ajandaai_test değilse testler hiçbir şey silmeden durur.
- Her test sınıfı başlamadan: bekleyen migration'lar uygulanır, ardından
  TRUNCATE reminders, activities, users RESTART IDENTITY CASCADE.
  Seed kategoriler (categories) korunur.
- Sınıflar aynı veritabanını paylaştığı için paralel çalışma kapalıdır.
- MigrationTests geçici bir ajandaai_migration_{guid} veritabanı açıp tüm
  migration'ları baştan uygular ve test sonunda siler.

## Çalıştırma (Aspire, ADR 0028)
aspire run                            → Postgres + Mongo + API + web + dashboard (Ctrl+C ile durur)
aspire run --detach                   → arka planda başlatır, terminali bırakır
aspire stop                           → AppHost'u durdurur (Postgres/Mongo container'ları KALIR: Persistent)
aspire ps                             → çalışan AppHost'lar ve dashboard adresi
aspire describe                       → kaynakların durumu, sağlığı, adresleri
aspire logs api                       → bir kaynağın logları (api, web, postgres, mongo)
aspire wait web                       → kaynak sağlıklı olana kadar bekler
aspire resource api rebuild           → yalnızca API'yi yeniden derleyip başlatır (diğerleri çalışır)

Adresler sabittir: web 5173, API 5250, Postgres 5434, Mongo 27018 (gerekçe: AppHost.cs başı).
Scalar (API dokümanı): http://localhost:5250/scalar — ham doküman: /openapi/v1.json (ADR 0027)

Aspire'sız (yalnızca API): Postgres/Mongo container'ları ayaktayken
dotnet run --project backend/src/AjandaAI.Api --launch-profile http
→ bağlantılar appsettings.Development.json'dan gelir (Aspire ile aynı değerler).

## Ortam Yönetimi

### Hangi dosya yüklenir
appsettings.json her zaman yüklenir (Logging, AllowedHosts — connection string YOK).
Üstüne ortam adına göre appsettings.{Ortam}.json biner:

| Ortam       | Dosya                         | Veritabanı     | Git'te |
|-------------|-------------------------------|----------------|--------|
| Development | appsettings.Development.json  | ajandaai       | evet   |
| Test        | appsettings.Test.json         | ajandaai_test  | evet   |
| Production  | appsettings.Production.json   | (gizli)        | HAYIR  |

Başlangıçta şu satır loglanır (şifre loglanmaz):
  Ortam: Development, Veritabanı: ajandaai

### Ortam adı nereden gelir (öncelik sırası, yüksekten düşüğe)
1. Komut satırı argümanı: --environment {Ortam}
2. DOTNET_ENVIRONMENT
3. ASPNETCORE_ENVIRONMENT
4. Hiçbiri yoksa: Production

DİKKAT: Bu proje WebApplication.CreateBuilder kullanır. Bu modelde
DOTNET_ENVIRONMENT, ASPNETCORE_ENVIRONMENT'ı EZER (klasik WebHost'un tersi).
Bu makinede doğrulandı: DOTNET_ENVIRONMENT=Development tanımlıyken
ASPNETCORE_ENVIRONMENT=Test vermek uygulamayı Development'ta açar.

Bu makinede DOTNET_ENVIRONMENT=Development kalıcı olarak tanımlıdır;
bu yüzden argümansız çalıştırma Development'a düşer.

### Test ortamında çalıştırma
dotnet run --project backend/src/AjandaAI.Api -- --environment Test

"--" ŞART: SDK 9'da `dotnet run` kendi -e/--environment seçeneğini tanır
(environment variable atamak için); "--" olmadan argüman uygulamaya ulaşmaz.

Test veritabanına migration:
  dotnet ef database update --project backend/src/AjandaAI.Infrastructure --startup-project backend/src/AjandaAI.Api -- --environment Test

### Production
appsettings.Production.json git'e GİRMEZ (.gitignore). Şablon:
backend/src/AjandaAI.Api/appsettings.Production.example.json (placeholder değerler).
Gerçek değerler dosyaya değil, sunucuda environment variable olarak verilmelidir:
  ConnectionStrings__DefaultConnection="Host=...;Database=...;Username=...;Password=..."
  DOTNET_ENVIRONMENT=Production

### Test veritabanı
ajandaai_test, ajandaai ile aynı Postgres sunucusundadır.
docker/postgres-init/01-create-test-db.sql yalnızca BOŞ volume ile ilk
başlatmada çalışır. Mevcut volume'da elle oluşturmak için:
  docker exec -e PGPASSWORD=ajandaai ajandaai-postgres psql -U ajandaai -d ajandaai -c "CREATE DATABASE ajandaai_test OWNER ajandaai;"

## Container'lar (Aspire yönetir, ADR 0028)
Container adları sabit: ajandaai-postgres, ajandaai-mongo. Volume'ler: ajandaai-aspire-pgdata, ajandaai-aspire-mongodata.
Aspire'ın container'ı soket bağlantısında da şifre ister → psql için -e PGPASSWORD=ajandaai.
docker exec -e PGPASSWORD=ajandaai ajandaai-postgres psql -U ajandaai -d ajandaai   → psql
docker exec ajandaai-mongo mongosh --tls --tlsAllowInvalidCertificates -u ajandaai -p ajandaai --authenticationDatabase admin ajandaai_logs
                                                                                    → mongosh (Mongo TLS zorunlu)
Sıfırdan kurulum (VERİYİ SİLER): aspire stop; docker rm -f ajandaai-postgres ajandaai-mongo;
  docker volume rm ajandaai-aspire-pgdata ajandaai-aspire-mongodata; aspire run → migration + okuma izinleri.

### Okuma rolü izinleri
Her `database update`'ten sonra (ve sıfırdan kurulumda) çalıştırılır; tekrar çalıştırmak güvenlidir:
  Get-Content -Raw docker/postgres-sonrasi/okuma-tablo-yetkileri.sql | docker exec -i -e PGPASSWORD=ajandaai ajandaai-postgres psql -U ajandaai -d ajandaai -v ON_ERROR_STOP=1
Gerekçe: init script'i boş veritabanında çalışır, tablolar o anda yoktur (ADR 0028).

## Migration — SADECE db-agent
dotnet ef migrations add {Ad} --project backend/src/AjandaAI.Infrastructure --startup-project backend/src/AjandaAI.Api
dotnet ef database update --project backend/src/AjandaAI.Infrastructure --startup-project backend/src/AjandaAI.Api
dotnet ef migrations list --project backend/src/AjandaAI.Infrastructure --startup-project backend/src/AjandaAI.Api

Diğer agent'lar bu komutları ÇALIŞTIRAMAZ. Gerekçe: docs/database.md

## Hook Testi
Migration hook'u değiştirildiğinde regresyon testini çalıştırın:
powershell -ExecutionPolicy Bypass -File .claude/hooks/hook-test.ps1

17 senaryo test edilir: gerçek migration komutları engellenmeli,
dosyaya metin yazan komutlar ve build/test komutları geçmeli.

## Doğrulama Zinciri
Her değişiklikten sonra sırasıyla:
1. dotnet build backend   → 0 warning / 0 error olmalı
2. dotnet test backend    → tüm testler geçmeli

Bu zincir kırıksa iş tamamlanmış sayılmaz.

## Bilinen Ortam Sorunları

dotnet-ef PATH'te olmayabilir. Tam yol:
%USERPROFILE%\.dotnet\tools\dotnet-ef.exe
Kalıcı çözüm: bu klasörü kullanıcı PATH'ine ekleyin.

Build almadan önce çalışan AjandaAI.Api process'ini kapatın.
Çalışan uygulama bin/ altındaki DLL'leri kilitler ve
build "dosya kopyalanamadı" hatası verir. Aspire altında: `aspire resource api stop`,
build, `aspire resource api start` (veya tek adımda `aspire resource api rebuild`).
AppHost kodu (AppHost.cs) değiştiyse `dotnet build backend` çalışan AppHost.exe'yi de kopyalayamaz (MSB3027):
önce `aspire stop`, sonra build. AppHost değişmediyse çalışırken build sorunsuzdur (dosyaya dokunulmaz).

# Database

## Veritabanı
PostgreSQL 16. Aspire AppHost ile container olarak ayağa kaldırılır (`aspire run`, ADR 0028); port 5434.
Container kalıcıdır (Persistent): AppHost kapansa da çalışmaya devam eder.
Her migration'dan sonra okuma rolü izinleri yenilenir: docs/commands.md "Okuma rolü izinleri".
EF Core, Code First yaklaşımı.

## Enum Saklama
Tüm enum'lar veritabanında STRING olarak saklanır.
HasConversion<string>() kullanılır. Int saklama yasak.

## DbContext Kuralları
AppDbContext tek yerdedir: Infrastructure/Persistence/AppDbContext.cs

Entity yapılandırmaları AppDbContext içine YAZILMAZ.
Her entity kendi IEntityTypeConfiguration<T> dosyasını alır:
  Infrastructure/Persistence/Configurations/{Entity}Configuration.cs

AppDbContext sadece şunu çağırır:
  modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

Bu kural, birden fazla agent'ın aynı dosyada çakışmasını önlemek içindir.

## Migration Kuralları — KRİTİK
Migration üretme yetkisi TEK bir agent'a aittir: db-agent

Diğer tüm agent'lar için YASAK komutlar:
- dotnet ef migrations add
- dotnet ef migrations remove
- dotnet ef database update

Migration ihtiyacı olan agent, kendi migration'ını üretmez.
Bunun yerine takım lideri (SendMessage, to: "main") veya db-agent'a bildirir.

Bu kural .claude/hooks/block-migrations.ps1 ile PreToolUse hook'u
olarak zorlanır. Hook kazara ihlali önleyen bir korkuluktur;
komutu dolaylı yoldan (script içinden) çağırmayı yakalamaz.

Gerekçe: Migration dosyaları zaman damgalı ve zincirlemedir.
Paralel üretilen iki migration, birbirini tanımayan iki dal oluşturur
ve __EFMigrationsHistory tablosunu bozar.

## Migration İsimlendirme
Add{Entity}, Update{Entity}{Alan}, Remove{Entity} formatında.
Örnek: AddActivity, AddCategoryLookup

## Migration İsimlendirme — İstisna
MakeUserEmailIndexCaseInsensitive migration'ı kalıba uymuyor
(UpdateUserEmail olmalıydı). Uygulanmış olduğu için yeniden
adlandırılmadı: uygulanmış bir migration'ın adı değiştirilirse
__EFMigrationsHistory ile eşleşmez ve zincir bozulur.

## Migration İsimlendirme — İstisna 2
AddAuthentication migration'ı kalıba uymuyor: birden fazla entity (RefreshToken,
EmailVerificationToken) ve User alanları tek migration'da toplandığı için (ADR 0018).

## Raw SQL ile Tanımlı Index'ler
ix_users_email_lower index'i lower(email) üzerinde tanımlıdır ve
EF Core 8 bu ifadeyi model içinde tanımlayamaz. Index migration'da
raw SQL olarak durur. UserConfiguration'a Email unique index'i
GERİ EKLEMEYİN, çift index oluşur.

## İsimlendirme — snake_case
Tüm tablo ve kolon adları PostgreSQL'de snake_case olarak saklanır.
EFCore.NamingConventions paketi + UseSnakeCaseNamingConvention() ile
otomatik uygulanır.

C# tarafında property'ler PascalCase kalır (Activity.CreatedAt),
veritabanında snake_case olur (activities.created_at).

Configuration dosyalarında ToTable() veya HasColumnName() ile
elle isim vermek YASAK. Convention bozulur.

Gerekçe: PostgreSQL tırnaksız tanımlayıcıları küçük harfe çevirir.
PascalCase kolonlar her sorguda çift tırnak gerektirir.

## Yetkilendirme Notu — v2
v1'de authentication yok. v2'de auth eklendiğinde, kullanıcıya ait
kayıtları dönen HER sorguda UserId kontrolü zorunludur.
Aksi halde IDOR açığı oluşur (/api/activities/6 ile başkasının
verisine erişim).

## DateOnly İstisnası
`ActivitySeries.StartDate/EndDate` saat dilimi taşımayan takvim günleridir; `DateOnly` (PostgreSQL `date`) kullanılır. ADR 0004'ün DateTimeOffset kuralının bilinçli istisnasıdır (ADR 0022).

## Şema Notları
### categories
| Kolon | Tip | Not |
|---|---|---|
| id | integer | PK; seed Id'leri sabit (1..10) |
| name | varchar(100) | zorunlu, unique (`ix_categories_name`) |
| sort_order | integer | zorunlu, index'li (`ix_categories_sort_order`); görüntüleme sırası (ADR 0023 Karar 1). Seed'de `SortOrder = Id`; `AddCategorySortOrder` migration'ı mevcut kayıtları `ROW_NUMBER() OVER (ORDER BY id)` ile 1..N doldurur |
| is_active | boolean | zorunlu, default true |
| created_at | timestamptz | zorunlu |

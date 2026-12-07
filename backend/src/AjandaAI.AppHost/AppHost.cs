// Aspire AppHost (ADR 0028): geliştirme ortamının tamamını tek komutla başlatır.
// Repo kökünden: aspire run  → PostgreSQL + MongoDB (container) + API + web (Vite) + dashboard.
//
// PORTLAR SABİTTİR. Aspire normalde rastgele port verir; bu projede şu adreslere bağlı başka şeyler var:
//   5434  PostgreSQL  → integration testler (appsettings.Test.json), postgres-okuma MCP'si, dotnet ef
//   27018 MongoDB     → mongodb-loglar MCP'si, Aspire'sız çalıştırmada Serilog
//   5250  API         → frontend .env.development, Vite /api proxy'si (LAN modu), Scalar adresi
//   5173  web         → API CORS izni, e-posta doğrulama linki (Frontend:BaseUrl)

var builder = DistributedApplication.CreateBuilder(args);

// Kullanıcı adı/şifre parametreleri appsettings.json "Parameters" bölümünden okunur (yalnızca geliştirme değerleri).
var dbUser = builder.AddParameter("db-kullanici");
var dbPassword = builder.AddParameter("db-sifre", secret: true);

// --- PostgreSQL ---------------------------------------------------------------------------------------------
// WithImageTag, WithDataVolume'dan ÖNCE gelir: volume içindeki veri yolu imaj sürümüne göre seçilir
// (Aspire 17'nin varsayılanı postgres:18; biz 16'da kalıyoruz).
// Persistent: AppHost durunca container kapanmaz; veriler ve MCP bağlantısı uygulama kapalıyken de durur.
// Init script'leri yalnızca volume boşken (ilk kurulumda) çalışır: ajandaai_test veritabanı + okuma rolü.
var postgres = builder.AddPostgres("postgres", dbUser, dbPassword, port: 5434)
    .WithImageTag("16")
    .WithDataVolume("ajandaai-aspire-pgdata")
    .WithInitFiles("../../../docker/postgres-init")
    .WithContainerName("ajandaai-postgres")
    .WithLifetime(ContainerLifetime.Persistent);

var appDb = postgres.AddDatabase("ajandaai");

// --- MongoDB (Serilog log deposu) ---------------------------------------------------------------------------
// Aspire Mongo'yu kullanıcı/şifre (auth) VE zorunlu TLS ile kurar; sertifika ASP.NET Core geliştirme
// sertifikasıdır. Bağlantı adresleri buna göre değişti (ADR 0028). Varsayılan imaj mongo:9.0; 7'de kalıyoruz.
// Init dosyası ilk kurulumda salt okunur log kullanıcısını (MCP için) oluşturur.
var mongo = builder.AddMongoDB("mongo", port: 27018, userName: dbUser, password: dbPassword)
    .WithImageTag("7")
    .WithDataVolume("ajandaai-aspire-mongodata")
    .WithInitFiles("../../../docker/mongo-init")
    .WithContainerName("ajandaai-mongo")
    .WithLifetime(ContainerLifetime.Persistent);

var logsDb = mongo.AddDatabase("logs", "ajandaai_logs");

// --- API ----------------------------------------------------------------------------------------------------
// Port, API'nin launchSettings.json "http" profilinden gelir (5250).
// WithReference: bağlantı dizesi ortam değişkeniyle verilir (ConnectionStrings__DefaultConnection);
// appsettings.Development.json'daki değeri ezer. Ad "DefaultConnection" çünkü kod bu adı okuyor.
// Serilog'un Mongo adresi kendi config bölümünde durur; WriteTo dizisindeki 2. eleman (index 1) MongoDB'dir.
// WaitFor: veritabanları sağlıklı olmadan API başlatılmaz.
var api = builder.AddDotnetProject("api", "../AjandaAI.Api/AjandaAI.Api.csproj")
    .WithReference(appDb, connectionName: "DefaultConnection")
    .WithEnvironment("Serilog__WriteTo__1__Args__databaseUrl", logsDb.Resource.ConnectionStringExpression)
    .WithHttpHealthCheck("/health")
    .WaitFor(appDb)
    .WaitFor(logsDb);

// --- Web (React + Vite) -------------------------------------------------------------------------------------
// npm install'u Aspire kendisi yapar, sonra "npm run dev" çalıştırır.
// IsProxied = false: Aspire araya proxy koymaz, Vite 5173'ü kendisi dinler (vite.config.ts strictPort).
// VITE_API_BASE_URL ortam değişkeni .env.development'tan önceliklidir; API adresini Aspire verir.
builder.AddViteApp("web", "../../../frontend")
    .WithEndpoint("http", endpoint =>
    {
        endpoint.Port = 5173;
        endpoint.IsProxied = false;
    })
    .WithEnvironment("VITE_API_BASE_URL", api.GetEndpoint("http"))
    .WaitFor(api);

builder.Build().Run();

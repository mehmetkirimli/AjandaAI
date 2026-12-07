# 0026 - .NET 8'den .NET 10'a geçiş
**Durum:** Kabul edildi
**Tarih:** 2026-12-07

## Bağlam
Backend `net8.0` hedefliyordu. .NET 8'in (LTS) Microsoft desteği 2026-11-10'da bitti. Makinede
.NET 10 SDK (10.0.401) kurulu. ADR 0025'teki `Microsoft.Extensions.AI` / `Microsoft.Extensions.*`
paketleri zaten 10.x hattındaydı.

## Karar
- Tüm projeler (`src/` ve `tests/`) `net10.0` hedefler (ürün sahibi kararı).
- Framework'e bağlı paketler 10.x hattına çekildi: ASP.NET Core / EF Core / Identity / Mvc.Testing
  10.0.15, Npgsql EF Core 10.0.4, EFCore.NamingConventions 10.0.1, Serilog.AspNetCore 10.0.0.
- Swagger korunur: Swashbuckle 10.3.1 (Microsoft.OpenApi 2.x). Bearer tanımı yeni API'ye uyarlandı
  (`OpenApiSecuritySchemeReference`, `AddSecurityRequirement(document => ...)`).
  **Aynı gün değişti:** Swashbuckle kaldırıldı, yerine yerleşik OpenAPI + Scalar geldi ([ADR 0027](0027-openapi-ve-scalar.md)).
- Serilog.Enrichers.ClientInfo 2.9.0 → 3.0.0: eski sürüm, bilinen açığı olan
  `Microsoft.AspNetCore.WebUtilities` 2.3.0'ı transitif getiriyordu (NU1902).

## Gerekçe
- Desteği biten runtime güvenlik yaması almaz; .NET 10 LTS'tir (destek 2028-11'e kadar).
- .NET 11 de kurulu ama STS; LTS hattında kalmak tercih edildi.
- Migration'lar ve şema değişmedi (`has-pending-model-changes`: değişiklik yok).

## Sonuçlar
- Doğrulama: build 0 hata/0 uyarı; 134 unit + 252 integration test yeşil; `/swagger/v1/swagger.json`
  Bearer şemasıyla üretiliyor.
- Global `dotnet-ef` aracı 9.0.2; çalışıyor ama uyarı veriyor. Yeni kurulumda
  `dotnet tool update --global dotnet-ef --version 10.*`.
- Yerleşik `AddOpenApi()` + Scalar seçeneği ADR 0027 ile uygulandı.

# 0027 - Yerleşik OpenAPI + Scalar (Swagger'ın yerine)
**Durum:** Kabul edildi
**Tarih:** 2026-12-07

## Bağlam
.NET 10'a geçişte (ADR 0026) Swashbuckle 10.x'e yükseltilip korunmuştu. .NET 9'dan beri OpenAPI dokümanı
framework'ün kendisiyle (`Microsoft.AspNetCore.OpenApi`, `AddOpenApi`) üretiliyor ve Microsoft şablonları
Swashbuckle'ı artık içermiyor. Ürün sahibi arayüz olarak Scalar'ı tercih etti.

## Karar
- Doküman: yerleşik `AddOpenApi()` → `GET /openapi/v1.json` (OpenAPI 3.1). Swashbuckle kaldırıldı.
- Arayüz: `Scalar.AspNetCore` 3.4.3 (MIT) → `/scalar`. `launchSettings.json` açılış adresi `scalar`.
- Bearer şeması bir document transformer ile eklenir; Scalar'da "Authentication → Bearer Token" alanı olarak görünür.
- İkisi de yalnızca Development'ta açıktır ve `AllowAnonymous()` ile işaretlidir. Swagger UI bir middleware'di;
  bunlar endpoint olduğu için `FallbackPolicy` (giriş şartı) onlara da uygulanır, işaret konmazsa 401 döner.
  Korumalı uçlar yine token ister.
- Scalar'ın varsayılanlarından üçü kapatıldı:
  - `HideDeveloperTools()`: localhost'ta açılışta e-posta isteyen "Deploy your .NET app on Scalar" reklam penceresi
    bu araç çubuğunun parçası.
  - `DisableTelemetry()`: varsayılan açık; istek gönderildiğinde Scalar'a bilgi gider.
  - `DisableAgent()`: "Agent Scalar" AI sohbeti API dokümanını Scalar'ın servisine gönderir.

## Gerekçe
- Swashbuckle .NET 10 için gereksiz bir üçüncü taraf bağımlılık; yerleşik üretici framework ile birlikte güncellenir.
- Scalar daha sade bir arayüz sunar, istek örneklerini hazır olarak birçok dilde (curl, C#, JS…) gösterir.

## Sonuçlar
- `/swagger` artık yok. Dokümanlarda geçen "Swagger'da Authorize" adımı Scalar'da "Bearer Token" alanıdır.
- Doğrulama: aynı 24 path, Bearer şeması ve global güvenlik gereksinimi; 134 unit + 252 integration test yeşil;
  tarayıcıda sayfa açılır, konsolda hata yok, reklam penceresi çıkmaz.
- ADR 0009'daki kısıt sürüyor: yanıt status kodları dokümanda görünmez.
- Scalar'ın yeni sürümlerinde varsayılanlar değişebilir; yükseltmeden sonra `/scalar` bir kez açılıp
  istenmeyen pencere veya dış bağlantı olup olmadığı kontrol edilir.

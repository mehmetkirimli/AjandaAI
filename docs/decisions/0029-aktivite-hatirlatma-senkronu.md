# 0029 - Aktivite değiştiğinde hatırlatmaların senkronu
**Durum:** Kabul edildi
**Tarih:** 2026-12-08

## Bağlam
2026-12-08 review'unda Activity ile Reminder arasında iki tutarlılık açığı bulundu:

1. **Pasife alınan aktivitenin hatırlatmaları ortada kalıyordu.** Aktivite üç yoldan pasife alınır
   (tekil silme, seri durdurma `deactivate?from=`, admin `DELETE /api/admin/activities/{id}`).
   Hiçbiri hatırlatmalara dokunmuyordu; `GET /api/reminders` sorgusu `Activity.IsActive` filtrelemediği için
   silinmiş aktivitenin hatırlatmaları listede `IsSent=false` olarak görünmeye devam ediyordu. Bildirim
   altyapısı (roadmap v2.5) geldiğinde bu, silinmiş aktivite için bildirim gönderilmesi demekti.
2. **Aktivitenin başlangıcı değişince hatırlatmalar yerinde kalıyordu.** "Hatırlatma, aktivitenin
   başlangıcından sonra olamaz" kuralı yalnızca hatırlatma yazılırken kontrol ediliyordu. Aktivite
   öne çekilince hatırlatma başlangıçtan sonraya düşebiliyordu; takvimde sürükle-bırak bunu sıradan hale getirir.

Aktiviteyi yeniden aktif etmenin bugün hiçbir yolu yoktur (pasife alma tek yönlüdür).

## Karar
1. **Pasife alma:** Aktivite hangi yoldan pasife alınırsa alınsın, **gönderilmemiş** (`IsSent = false`)
   hatırlatmaları aynı işlemde (tek transaction) **hard delete** edilir. Gönderilmiş hatırlatmalar geçmiş
   kaydı olarak kalır.
2. **Başlangıç değişimi:** Aktivitenin `Start`'ı değiştiğinde gönderilmemiş hatırlatmaları aradaki fark
   (`yeniStart − eskiStart`) kadar kaydırılır. Kaydırma sonrası zamanı "şimdi"den sonra olmayan hatırlatma
   silinir (ADR 0022: geçmişe düşen hatırlatma atlanır). Gönderilmiş hatırlatmalara dokunulmaz.
   `Start` değişmiyorsa (yalnızca başlık, bitiş vb.) hatırlatmalar değişmez.
3. Aktivite güncellemesi ile hatırlatma değişiklikleri tek transaction'dadır; güncelleme reddedilirse
   (doğrulama hatası, 404) hiçbir hatırlatma değişmez.
4. Mimari: `ActivityService` `IReminderRepository`'yi tanımaz (docs/architecture.md, FK yönü). Senkron,
   `Activity.Reminders` navigation'ı üzerinden aktivite tarafında, aktivite yazımıyla aynı işlemde yapılır
   (seri oluşturmadaki hatırlatma eklemeyle aynı desen). Admin yolu (`AdminRepository`) aynı kuralı uygular.

Test senaryoları: [docs/hatirlatma-senkron-test-senaryolari.md](../hatirlatma-senkron-test-senaryolari.md) (`REMSYNC-xx`).

## Gerekçe
- **Silme, filtre yerine:** Reminder zaten hard delete entity'sidir (ADR 0006). Filtre seçilseydi her yeni
  sorgu (kullanıcı listesi, admin listesi, ileride bildirim servisi) `Activity.IsActive` koşulunu hatırlamak
  zorunda kalırdı; ADR 0006'nın "filtreyi unutan kod silinmiş kaydı işler" uyarısının ta kendisi. Silme ile
  kural veride sağlanır, sorgulara yük binmez. Aktivite geri getirilemediği için silinen hatırlatmanın
  döneceği bir senaryo yoktur.
- **Gönderilmişler korunur:** Gönderim bir olaydır, geçmiştir; aktivite silinse de "bildirim gitti" bilgisi
  doğrudur.
- **Kaydırma, silme yerine:** Kullanıcının kurduğu şey göreli bir niyettir ("15 dk önce"). Aktivite nereye
  giderse niyet onunla gider. Yalnızca kuralı bozanları silmek, aktivite ileri kaydığında "2 saat 15 dk önce"
  gibi anlamsız hatırlatmalar bırakırdı. Fark kadar kaydırma "RemindAt ≤ Start" kuralını kendiliğinden korur.

## Sonuçlar
- `GET /api/reminders` ek filtre olmadan doğru sonuç verir; bildirim servisi pasif aktiviteyi düşünmek zorunda değildir.
- Kısıt: gönderilmiş hatırlatmalar pasif aktiviteye bağlı kalır ve kullanıcı listesinde görünür (geçmiş kaydı).
- Kısıt: ileride aktiviteyi geri getirme (undo) eklenirse silinen hatırlatmalar geri gelmez; o gün bu ADR yeniden değerlendirilir.
- Kısıt: hatırlatmaların zamanını yalnızca aktivite yazım yolları değiştirir; ileride yeni bir aktivite yazım
  yolu eklenirse bu kuralı uygulamak zorundadır.
- Bilinen kısıt (eşzamanlılık): hatırlatma oluşturma validator'ı ile insert arasına aynı aktivitenin pasife alınması
  girerse, pasif aktivitede gönderilmemiş bir hatırlatma kalabilir (READ COMMITTED'da FK'nın KEY SHARE kilidi
  `is_active` güncellemesiyle çakışmaz). Benzer şekilde iki eşzamanlı Start güncellemesinde kaydırma farkı eski
  Start'tan hesaplanabilir. Pencere milisaniyelerdir; optimistic concurrency (review bulgusu 1c) gelince yeniden bakılır.
- Uygulama anında (2026-12-08) geliştirme veritabanında pasif aktiviteye bağlı gönderilmemiş hatırlatma yoktu;
  geriye dönük temizlik betiği gerekmedi.

# Aktivite–hatırlatma senkronu test senaryoları

Kararlar: [ADR 0029](decisions/0029-aktivite-hatirlatma-senkronu.md). Kimlik test adında veya yorumunda geçer
(`REMSYNC-xx`); kalite kapısı (ADR 0020) bu kimlikleri arar. Veritabanı davranışını doğrulayan senaryolar
entegrasyon testidir (gerçek PostgreSQL); "silindi" iddiası veritabanından okunarak kontrol edilir.

## Pasife alma (Karar 1)
| Id | Senaryo | Beklenen |
|---|---|---|
| REMSYNC-01 | Gönderilmemiş 2 hatırlatması olan aktivite `DELETE /api/activities/{id}` | 200; iki hatırlatma veritabanında yok; `GET /api/reminders` listesinde yok; `GET /api/reminders/{id}` 404 |
| REMSYNC-02 | Aktivitenin 1 gönderilmiş (`IsSent=true`) + 1 gönderilmemiş hatırlatması var, aktivite silinir | gönderilmiş kalır, gönderilmemiş silinir |
| REMSYNC-03 | Aynı kullanıcının silinmeyen başka bir aktivitesinin hatırlatması | değişmez |
| REMSYNC-04 | Zaten pasif aktiviteye tekrar `DELETE` | 200 (mevcut davranış); hata yok, başka hatırlatma etkilenmez |
| REMSYNC-05 | Kullanıcı A, B'nin aktivitesini silmeye çalışır | 404; B'nin hatırlatmaları değişmez |
| REMSYNC-06 | Seri durdurma `deactivate?from=` ortadaki bir gün; her oluşumun hatırlatması var | `from` ve sonrasındaki oluşumların gönderilmemiş hatırlatmaları silinir; öncekilerinki kalır |
| REMSYNC-07 | Admin `DELETE /api/admin/activities/{id}` | aktivitenin gönderilmemiş hatırlatmaları silinir, gönderilmiş kalır |

## Başlangıç değişimi (Karar 2–3)
| Id | Senaryo | Beklenen |
|---|---|---|
| REMSYNC-10 | Start 14:00 → 12:00 (2 saat öne), hatırlatma 13:45 | hatırlatma 11:45 |
| REMSYNC-11 | Start 2 gün ileri, hatırlatmalar 1 gün önce ve 15 dk önce | ikisi de 2 gün ileri kayar (göreli fark korunur) |
| REMSYNC-12 | Kaydırma bir hatırlatmayı "şimdi"den önceye düşürür (diğeri gelecekte kalır) | geçmişe düşen silinir, diğeri kayar; güncelleme 200 |
| REMSYNC-13 | Gönderilmiş hatırlatması olan aktivitenin Start'ı değişir | gönderilmiş hatırlatmanın `RemindAt`'i değişmez |
| REMSYNC-14 | Start aynı, yalnızca başlık / End / kategori değişir | hatırlatmalar birebir aynı |
| REMSYNC-15 | Start değişen güncelleme doğrulamadan kalır (örn. boş başlık → 400) | hatırlatmalar değişmez |
| REMSYNC-16 | Serinin tek bir oluşumunun Start'ı değişir | yalnızca o oluşumun hatırlatması kayar; kardeş oluşumlarınki değişmez |
| REMSYNC-17 | Kaydırma sonrası kural | kalan her gönderilmemiş hatırlatma için `RemindAt ≤ yeni Start` |

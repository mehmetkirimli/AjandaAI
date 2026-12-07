-- ajandaai_okuma rolünün tablo izinleri (ADR 0024 §3). Migration'dan SONRA çalıştırılır; tekrar çalıştırmak
-- güvenlidir. Her yeni migration'dan sonra yeniden çalıştırılır: varsayılan izinler yeni tabloları okunur yapar,
-- gizli olanları bu script kapatır. Komut: docs/commands.md "Okuma rolü izinleri".
GRANT SELECT ON ALL TABLES IN SCHEMA public TO ajandaai_okuma;
-- Gizli veri kapalı: token tabloları ve şifre özeti okunamaz.
REVOKE SELECT ON refresh_tokens, email_verification_tokens, personal_access_tokens FROM ajandaai_okuma;
REVOKE SELECT ON users FROM ajandaai_okuma;
GRANT SELECT (id, email, display_name, time_zone_id, created_at, updated_at, is_active, email_confirmed_at, role, location) ON users TO ajandaai_okuma;

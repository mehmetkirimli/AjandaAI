-- Salt okunur kullanıcı: PostgreSQL MCP'si (Claude Code) bununla bağlanır, yazamaz (ADR 0024 §3).
-- Yalnızca boş volume ile ilk başlatmada çalışır. Bu anda tablolar HENÜZ YOKTUR (migration sonra uygulanır);
-- bu yüzden burada yalnızca boş veritabanında geçerli komutlar durur. Tabloya özel kısıtlar
-- (token tabloları, şifre özeti) migration'dan sonra docker/postgres-sonrasi/okuma-tablo-yetkileri.sql ile verilir.
CREATE ROLE ajandaai_okuma LOGIN PASSWORD 'ajandaai_okuma';
GRANT CONNECT ON DATABASE ajandaai TO ajandaai_okuma;
\connect ajandaai
GRANT USAGE ON SCHEMA public TO ajandaai_okuma;
-- Migration'ların oluşturacağı tablolar otomatik okunabilir olur; gizli olanlar sonradan kapatılır.
ALTER DEFAULT PRIVILEGES FOR ROLE ajandaai IN SCHEMA public GRANT SELECT ON TABLES TO ajandaai_okuma;

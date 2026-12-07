// Salt okunur log kullanıcısı: MongoDB MCP'si (Claude Code) bununla bağlanır, yazamaz/silemez (ADR 0028).
// Yalnızca BOŞ volume ile ilk başlatmada çalışır (Aspire WithInitFiles → /docker-entrypoint-initdb.d).
// Şifre yalnızca yerel geliştirme içindir; root kullanıcı (ajandaai) uygulamanın Serilog sink'inindir.
db.getSiblingDB('admin').createUser({
  user: 'ajandaai_okuma',
  pwd: 'ajandaai_okuma',
  roles: [{ role: 'read', db: 'ajandaai_logs' }],
});

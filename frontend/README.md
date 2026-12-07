# AjandaAI Frontend

React + TypeScript (Vite) web istemcisi. Yığın: Mantine, TanStack Query, React Router, dnd-kit (ADR 0021).

## Çalıştırma

Önerilen: repo kökünden `aspire run` (ADR 0028). Veritabanları, API ve bu frontend birlikte açılır;
`npm install` ve `npm run dev`'i Aspire kendisi yapar, API adresini `VITE_API_BASE_URL` ile verir.

Elle (Aspire'sız), API ayaktayken:
```
cd frontend
npm install
npm run dev
```
Uygulama `http://localhost:5173` adresinde açılır (port sabittir, backend CORS ve doğrulama linki bu adrese ayarlı).
API `http://localhost:5250` adresindedir.

Kayıt sonrası doğrulama bağlantısı e-posta ile gitmez; backend konsol log'unda
`http://localhost:5173/verify-email?token=...` olarak yazılır. Linki tarayıcıda aç.

## Komutlar

- `npm run dev` geliştirme sunucusu
- `npm run build` TypeScript kontrolü + üretim derlemesi
- `npm run lint` lint (oxlint)

## Ortam

`.env.development` içinde `VITE_API_BASE_URL=http://localhost:5250`.

Aynı ağdaki başka bir bilgisayardan erişim: `npm run dev:lan` (Vite ağa açılır, `/api` istekleri proxy ile `localhost:5250`'e gider). Güvenlik duvarında 5173 portuna izin verilmeli.

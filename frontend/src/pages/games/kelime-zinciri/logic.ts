// KELİME ZİNCİRİ - Başlangıç kelimesini hedefe çevir. Her adımda sadece BİR harf değişir
// ve her ara kelime sözlükte olan anlamlı bir Türkçe kelime olmalı.  Örn: ACİL → ... → KİRA
// (Python: oyunlar/kelime_zinciri.py) Saf oyun mantığı; ekran KelimeZinciri.tsx'te.
import { randomChoice, type Rng } from '../ortak'

export const N = 4
export const ALPHABET = 'ABCÇDEFGĞHIİJKLMNOÖPRSŞTUÜVYZ'

// Başlangıç/hedef olarak seçilecek, herkesin bildiği kelimeler (ara adımlarda tüm sözlük serbest)
export const COMMON = `ELMA KAPI MASA KEDİ KUZU KALE KAYA DERE OKUL SAAT PARA SOBA LALE GECE KARE KOLA TAVA
PİDE ÜZÜM İNCİ İPEK AYAK KULE SÜRE KASA YAKA ŞAKA DOST YAZI ACİL KİRA KARA ADAM ADAY ADIM ANNE
BABA BORU BOYA DOLU EKİM EKİN ETEK EVET FARE FİLM HALI HAVA İLAÇ İŞÇİ KABA KALP KAZA KIRK KİLO
KOKU KOYU KUTU LİSE MAMA MAVİ MİDE MODA NANE NİNE ODUN OYUN RENK SARI SAYI SOFA SULU TAKI TANE
TURP UCUZ UYKU VAZO YARA ÇAKI ÇATI ÇİFT DEVE DOĞU ESKİ HALA KOCA KÖŞE KURU NOTA OTEL PERİ PİRE
SALI TAZE TEPE TOKA TOST VALİ YAPI YELE ŞİŞE SİNİ ASİL ADİL AKIL KÖLE KAŞE BAKİ DANA ŞANS`.split(/\s+/)

export type Zorluk = 'Kolay' | 'Orta' | 'Zor'
export const DIFFICULTY: Record<Zorluk, [number, number]> = { Kolay: [3, 4], Orta: [5, 6], Zor: [7, 15] }
export const ZORLUKLAR = Object.keys(DIFFICULTY) as Zorluk[]

export function fark(a: string, b: string): number {
  let d = 0
  const len = Math.min(a.length, b.length)
  for (let i = 0; i < len; i++) if (a[i] !== b[i]) d++
  return d
}

export function komsular(word: string, words: ReadonlySet<string>): string[] {
  const out: string[] = []
  for (let i = 0; i < N; i++) {
    for (const c of ALPHABET) {
      if (c !== word[i]) {
        const w = word.slice(0, i) + c + word.slice(i + 1)
        if (words.has(w)) out.push(w)
      }
    }
  }
  return out
}

// BFS: start'tan her kelimeye en kısa adım sayısı ve geri izleme tablosu.
export function mesafeler(start: string, words: ReadonlySet<string>): { dist: Map<string, number>; prev: Map<string, string | null> } {
  const dist = new Map<string, number>([[start, 0]])
  const prev = new Map<string, string | null>([[start, null]])
  const q = [start]
  for (let head = 0; head < q.length; head++) {
    const w = q[head]
    for (const x of komsular(w, words)) {
      if (!dist.has(x)) {
        dist.set(x, (dist.get(w) ?? 0) + 1)
        prev.set(x, w)
        q.push(x)
      }
    }
  }
  return { dist, prev }
}

export function enKisaYol(a: string, b: string, words: ReadonlySet<string>): string[] | null {
  const { dist, prev } = mesafeler(a, words)
  if (!dist.has(b)) return null
  const path = [b]
  for (let p = prev.get(b); p; p = prev.get(p)) path.push(p)
  return path.reverse()
}

export function bulmacaUret(zorluk: Zorluk, words: ReadonlySet<string>, rng?: Rng): [string, string] {
  const [lo, hi] = DIFFICULTY[zorluk]
  const common = [...new Set(COMMON)].filter((w) => w.length === N && words.has(w))
  if (common.length > 0) {
    for (let k = 0; k < 200; k++) {
      const start = randomChoice(common, rng)
      const { dist } = mesafeler(start, words)
      const hedefler = common.filter((w) => {
        const d = dist.get(w) ?? -1
        return lo <= d && d <= hi
      })
      if (hedefler.length > 0) return [start, randomChoice(hedefler, rng)]
    }
  }
  return ['ACİL', 'KİRA']
}

// Hamle geçerliyse null, değilse oyuncuya gösterilecek hata mesajı döner.
export function hamleKontrol(current: string, next: string, words: ReadonlySet<string>, used: ReadonlySet<string>): string | null {
  if (next.length !== N) return `Kelime ${N} harfli olmalı`
  const d = fark(current, next)
  if (d === 0) return 'Aynı kelimeyi yazdın, bir harfi değiştir'
  if (d > 1) return `Sadece BİR harf değiştirebilirsin (${d} harf değişti)`
  if (!words.has(next)) return `'${next}' sözlükte yok`
  if (used.has(next)) return `'${next}' kelimesini zaten kullandın`
  return null
}

// İki kelimede değişen ilk harfin sırası (yoksa null).
export function degisenHarf(a: string, b: string): number | null {
  for (let i = 0; i < N; i++) if (a[i] !== b[i]) return i
  return null
}

// Zafer yorumu (Python: win)
export function zaferMesaji(adim: number, optimal: number, hints: number): string {
  let yorum: string
  if (adim === optimal && hints === 0) yorum = '⭐⭐⭐ Mükemmel, en kısa yolu buldun!'
  else if (adim <= optimal + 2) yorum = '⭐⭐ Çok iyi!'
  else yorum = '⭐ Başardın!'
  const ipucu = hints ? `, ${hints} ipucu` : ''
  return `🎉 ${adim} adımda çözdün (en kısa: ${optimal}${ipucu}). ${yorum}\nYeni bulmaca için Enter.`
}

// İpucu (Python: hint): tek sayılı ipucu harf sırasını, çift sayılı sonraki kelimeyi söyler.
export function ipucuMesaji(current: string, target: string, words: ReadonlySet<string>, hints: number): string | null {
  const yol = enKisaYol(current, target, words)
  if (!yol || yol.length < 2) return null
  const sonraki = yol[1]
  const i = degisenHarf(current, sonraki) ?? 0
  return hints % 2 === 1 ? `💡 ${i + 1}. harfi değiştirmeyi dene` : `💡 Sonraki kelime: ${sonraki}`
}

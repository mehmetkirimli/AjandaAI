// Oyunların paylaştığı saf yardımcılar (Python: oyunlar/ortak.py). React'tan bağımsızdır.

export const TR_LETTERS = new Set('ABCÇDEFGĞHIİJKLMNOÖPRSŞTUVYZÜQWX')

// Ekran klavyesi (Kelime Avı ve Kelime Zinciri aynı düzeni kullanır).
export const KEY_ROWS: string[][] = [
  [...'QWERTYUIOPĞÜ'],
  [...'ASDFGHJKLŞİ'],
  ['ENTER', ...'ZXCVBNMÖÇ', '⌫'],
]

// Python'daki tr_upper: Türkçede 'i' -> 'İ', 'ı' -> 'I'.
export function trUpper(s: string): string {
  return s.toLocaleUpperCase('tr-TR')
}

export type Rng = () => number

// Python: random.choice
export function randomChoice<T>(items: readonly T[], rng: Rng = Math.random): T {
  return items[Math.floor(rng() * items.length)]
}

export type MsgTone = 'ok' | 'warn' | 'info' | 'muted'
export type LetterColor = 'green' | 'orange' | 'gray'

// Renk tek bilgi taşıyıcısı değildir: ekran okuyucu bu etiketleri duyar.
export const COLOR_LABEL: Record<LetterColor, string> = {
  green: 'doğru yerde',
  orange: 'kelimede var, yeri yanlış',
  gray: 'kelimede yok',
}

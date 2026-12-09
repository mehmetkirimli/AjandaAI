// KELİME AVI - Türkçe Wordle. 4 harften 8 harfe, her seviyede 5 hak. (Python: oyunlar/kelime_avi.py)
// Saf oyun mantığı; ekran KelimeAvi.tsx'te.
import { randomChoice, TR_LETTERS, type LetterColor, type MsgTone, type Rng } from '../ortak'

export const MAX_TRIES = 5
export const LEVELS = [4, 5, 6, 7, 8]

export type Color = LetterColor
export const PRIORITY: Record<Color, number> = { gray: 1, orange: 2, green: 3 }

export const WORDS: Record<number, string[]> = {
  4: ['ELMA', 'KAPI', 'MASA', 'KEDİ', 'KUZU', 'KALE', 'KAYA', 'DERE', 'OKUL', 'SAAT',
    'PARA', 'SOBA', 'LALE', 'GECE', 'ÖĞLE', 'KARE', 'KOLA', 'TAVA', 'PİDE', 'ÜZÜM',
    'İNCİ', 'İPEK', 'ŞİİR', 'AYAK', 'KULE', 'SÜRE', 'KASA', 'YAKA', 'ŞAKA', 'DOST', 'YAZI'],
  5: ['ARMUT', 'KİTAP', 'BULUT', 'DENİZ', 'ARABA', 'ÇİÇEK', 'KÖPRÜ', 'ŞEKER', 'SABAH',
    'AKŞAM', 'ÇANTA', 'ÇORBA', 'KEMİK', 'ORMAN', 'BÖCEK', 'KALEM', 'DOLAP', 'ŞEHİR',
    'BAHÇE', 'TAVUK', 'YILAN', 'KOYUN', 'ÖRDEK', 'MERAK', 'HAYAT', 'SEVGİ', 'GÜNEŞ',
    'ÇAMUR', 'DÜĞÜN', 'HAVUÇ', 'KİRAZ', 'ÇİLEK', 'TABAK', 'KAŞIK', 'ÇATAL'],
  6: ['YILDIZ', 'YAĞMUR', 'PEYNİR', 'KARPUZ', 'SİNCAP', 'KAPLAN', 'TAVŞAN', 'BARDAK',
    'MUTFAK', 'SANDIK', 'ÇİFTÇİ', 'DOKTOR', 'MEKTUP', 'YASTIK', 'YORGAN', 'ELBİSE',
    'GÖMLEK', 'KARTAL', 'BALKON', 'ZÜRAFA', 'GÖZLÜK', 'GAZETE', 'SİNEMA', 'KAMYON',
    'OTOBÜS', 'FINDIK', 'TERAZİ', 'ŞELALE'],
  7: ['KELEBEK', 'PENCERE', 'ÖĞRENCİ', 'ŞEFTALİ', 'PATATES', 'DOMATES', 'TELEFON',
    'BULMACA', 'HASTANE', 'OYUNCAK', 'KARINCA', 'TİYATRO', 'ARKADAŞ', 'BİSKÜVİ',
    'PAPATYA', 'ISPANAK', 'ANAHTAR', 'ŞEMSİYE', 'KARAKOL', 'GÖKYÜZÜ', 'ÇEKMECE',
    'ASANSÖR', 'MAKARNA', 'SEMAVER'],
  8: ['ÖĞRETMEN', 'SANDALYE', 'PORTAKAL', 'TEKERLEK', 'DEĞİRMEN', 'MERDİVEN',
    'ÇİKOLATA', 'SALINCAK', 'KALDIRIM', 'KAMPANYA', 'MÜHENDİS', 'GAZETECİ',
    'DONDURMA', 'KURABİYE', 'PATLICAN', 'KARANFİL', 'YOLCULUK', 'AYAKKABI',
    'BAHÇIVAN', 'KOMŞULUK'],
}

// İki turlu renk hesabı: önce yeşiller harfi 'harcar', sonra turuncu/gri.
export function evaluate(guess: string, secret: string): Color[] {
  const result: Color[] = Array.from({ length: secret.length }, () => 'gray')
  const remaining = new Map<string, number>()
  const len = Math.min(guess.length, secret.length)
  for (let i = 0; i < len; i++) {
    if (guess[i] === secret[i]) result[i] = 'green'
    else remaining.set(secret[i], (remaining.get(secret[i]) ?? 0) + 1)
  }
  for (let i = 0; i < guess.length; i++) {
    const g = guess[i]
    if (result[i] !== 'green' && (remaining.get(g) ?? 0) > 0) {
      result[i] = 'orange'
      remaining.set(g, (remaining.get(g) ?? 0) - 1)
    }
  }
  return result
}

// ------------------------------------------------------------ oyun durumu

export type Status = 'playing' | 'revealing' | 'won' | 'lost' | 'champion'
export type Tone = MsgTone

export interface Row {
  word: string
  colors: Color[]
}

export interface AviState {
  levelIdx: number
  used: string[]
  secret: string
  rows: Row[] // gönderilmiş tahminler (Python: self.row = rows.length)
  current: string
  status: Status
  revealed: number // açılma animasyonunda son satırın kaç harfi boyandı
  keyState: Record<string, Color>
  msg: string
  tone?: Tone
}

export function wordLength(s: AviState): number {
  return LEVELS[s.levelIdx]
}

// Python: start_level
export function startLevel(levelIdx: number, used: string[], rng?: Rng): AviState {
  const n = LEVELS[levelIdx]
  const fresh = WORDS[n].filter((w) => !used.includes(w))
  const pool = fresh.length > 0 ? fresh : WORDS[n]
  const secret = randomChoice(pool, rng)
  return {
    levelIdx,
    used: [...used, secret],
    secret,
    rows: [],
    current: secret[0], // ipucu: ilk harf hazır gelir
    status: 'playing',
    revealed: 0,
    keyState: {},
    msg: 'İlk harf senden, gerisi bizden 😉',
  }
}

export function infoText(s: AviState): string {
  return `Seviye ${s.levelIdx + 1}/${LEVELS.length}  •  ${wordLength(s)} harf  •  ${MAX_TRIES} hak`
}

// Python: next_after_end
export function nextAfterEnd(s: AviState, rng?: Rng): AviState {
  if (s.status === 'won') return startLevel(s.levelIdx + 1, s.used, rng)
  if (s.status === 'champion') return startLevel(0, [], rng)
  return startLevel(s.levelIdx, s.used, rng)
}

export type PressResult = { state: AviState; submitted: boolean }

// Python: press. Tahmin sözlükte kontrol EDİLMEZ (orijinal davranış).
// `submitted` true ise açılma animasyonu başlatılmalıdır.
export function press(s: AviState, key: string, rng?: Rng): PressResult {
  if (s.status !== 'playing') {
    if (key === 'ENTER' && s.status !== 'revealing') return { state: nextAfterEnd(s, rng), submitted: false }
    return { state: s, submitted: false }
  }
  const n = wordLength(s)
  if (key === '⌫') {
    if (s.current.length > 1) return { state: { ...s, current: s.current.slice(0, -1) }, submitted: false } // ipucu olan ilk harf silinemez
    return { state: s, submitted: false }
  }
  if (key === 'ENTER') return submit(s)
  if (key.length === 1 && TR_LETTERS.has(key) && s.current.length < n) {
    if (s.current.length === 1 && key === s.current) return { state: s, submitted: false } // oyuncu alışkanlıkla ilk harfi tekrar yazdıysa yok say
    return { state: { ...s, current: s.current + key }, submitted: false }
  }
  return { state: s, submitted: false }
}

function submit(s: AviState): PressResult {
  const n = wordLength(s)
  if (s.current.length < n) return { state: { ...s, msg: `Kelime ${n} harfli olmalı`, tone: 'warn' }, submitted: false }
  const row: Row = { word: s.current, colors: evaluate(s.current, s.secret) }
  return {
    state: { ...s, rows: [...s.rows, row], current: '', status: 'revealing', revealed: 0 },
    submitted: true,
  }
}

// Python: reveal (bir adım). i. harfi boyar, klavye rengini önceliğe göre günceller.
export function revealStep(s: AviState, i: number): AviState {
  const row = s.rows[s.rows.length - 1]
  if (s.status !== 'revealing' || !row || i >= row.word.length) return s
  const ch = row.word[i]
  const color = row.colors[i]
  const prev = s.keyState[ch]
  const keyState = PRIORITY[color] > (prev ? PRIORITY[prev] : 0) ? { ...s.keyState, [ch]: color } : s.keyState
  return { ...s, revealed: i + 1, keyState }
}

// Python: reveal'in sonu + finish_row
export function finishRow(s: AviState): AviState {
  if (s.status !== 'revealing') return s
  const word = s.rows[s.rows.length - 1].word
  const base: AviState = { ...s, status: 'playing', revealed: word.length }
  if (word === s.secret) {
    if (s.levelIdx === LEVELS.length - 1) {
      return { ...base, status: 'champion', msg: '🏆 ŞAMPİYON! Tüm seviyeleri bitirdin. (Enter: baştan başla)', tone: 'ok' }
    }
    return { ...base, status: 'won', msg: "✅ Bravo! Sonraki seviye için Enter'a bas.", tone: 'ok' }
  }
  const next: AviState = { ...base, current: s.secret[0] }
  if (s.rows.length === MAX_TRIES) {
    return { ...next, status: 'lost', msg: `❌ Kelime: ${s.secret}  —  Enter ile bu seviyeyi tekrar dene.`, tone: 'warn' }
  }
  return { ...next, msg: `Kalan hak: ${MAX_TRIES - s.rows.length}`, tone: undefined }
}

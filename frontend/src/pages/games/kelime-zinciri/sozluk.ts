// Kelime Zinciri sözlüğü: public/oyunlar/sozluk.txt (statik dosya, API değil).
// Yalnızca oyun açılınca yüklenir; 4 harfliler ayıklanır ve modül seviyesinde bir kez önbelleğe alınır.
import { N } from './logic'

let cache: Promise<ReadonlySet<string>> | null = null

export function kelimeler4(): Promise<ReadonlySet<string>> {
  if (!cache) {
    const loading = fetch(`${import.meta.env.BASE_URL}oyunlar/sozluk.txt`)
      .then((res) => {
        if (!res.ok) throw new Error(`Sözlük yüklenemedi (${res.status})`)
        return res.text()
      })
      .then((text) => {
        // Satırlar NFC, büyük harf; Türkçe harflerin hepsi tek UTF-16 birimi, `length` güvenli.
        const words = new Set<string>()
        for (const line of text.split('\n')) {
          const w = line.trim().normalize('NFC')
          if (w.length === N) words.add(w)
        }
        return words as ReadonlySet<string>
      })
    // Hata olursa bir sonraki denemede yeniden yüklensin.
    loading.catch(() => {
      if (cache === loading) cache = null
    })
    cache = loading
  }
  return cache
}

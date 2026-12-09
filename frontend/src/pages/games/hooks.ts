import { useCallback, useEffect, useEffectEvent, useRef } from 'react'
import { trUpper } from './ortak'

// Odak bir yazı alanında veya açık bir diyalogda (⌘K paleti, aktivite formu, mobil menü) ise oyun tuşları yok sayılır.
function isTypingTarget(target: EventTarget | null): boolean {
  if (!(target instanceof HTMLElement)) return false
  if (target.isContentEditable) return true
  return target.closest('input, textarea, select, [contenteditable=""], [contenteditable="true"], [role="dialog"]') !== null
}

// Odaktaki buton/bağlantıda Enter'ın kendi işi (tıklama) vardır; oyuna aktarılmaz.
function isActivatable(target: EventTarget | null): boolean {
  return target instanceof HTMLElement && target.closest('button, a[href], [role="button"], summary') !== null
}

/**
 * Oyun sayfası açıkken fiziksel klavyeyi dinler (unmount'ta bırakır).
 * Tuşlar Python'daki on_key gibi tek biçime çevrilir: 'ENTER', '⌫' ya da Türkçe büyük harf / rakam.
 * `onKey` tuşu işlediyse true döner; yalnızca o zaman varsayılan davranış ve yayılım durdurulur
 * (böylece Pano'nun "C" kısayolu harf yazarken açılmaz, ama ⌘K ve diğer kısayollar çalışır).
 */
export function useGameKeys(onKey: (key: string) => boolean) {
  const handle = useEffectEvent((e: KeyboardEvent) => {
    if (e.defaultPrevented || e.isComposing || e.ctrlKey || e.metaKey || e.altKey) return
    if (isTypingTarget(e.target)) return
    let key: string | null = null
    if (e.key === 'Enter') {
      if (!isActivatable(e.target)) key = 'ENTER'
    } else if (e.key === 'Backspace') {
      key = '⌫'
    } else if (e.key.length === 1 && e.key.trim()) {
      key = trUpper(e.key)
    }
    if (key !== null && onKey(key)) {
      e.preventDefault()
      e.stopPropagation()
    }
  })

  useEffect(() => {
    const listener = (e: KeyboardEvent) => handle(e)
    // Yakalama aşaması: uygulamanın document üzerindeki kısayollarından önce çalışır.
    window.addEventListener('keydown', listener, true)
    return () => window.removeEventListener('keydown', listener, true)
  }, [])
}

/**
 * Oyun zamanlayıcıları (açılma animasyonu, bilgisayar hamlesi). Sayfadan çıkınca hepsi temizlenir;
 * Python'daki `winfo_exists` kontrollerinin karşılığı.
 */
export function useTimers() {
  const ids = useRef(new Set<number>())

  useEffect(() => {
    const set = ids.current
    return () => {
      set.forEach((id) => window.clearTimeout(id))
      set.clear()
    }
  }, [])

  const later = useCallback((fn: () => void, ms: number) => {
    const id = window.setTimeout(() => {
      ids.current.delete(id)
      fn()
    }, ms)
    ids.current.add(id)
  }, [])

  const clearAll = useCallback(() => {
    ids.current.forEach((id) => window.clearTimeout(id))
    ids.current.clear()
  }, [])

  return { later, clearAll }
}

// Ekrandaki oyun butonları fareyle tıklanınca odağı almaz: ardından basılan fiziksel Enter oyuna gider.
// Tab ile odaklanan butonlar klavyeyle normal çalışır.
export const keepFocus = {
  onMouseDown: (e: { preventDefault: () => void }) => e.preventDefault(),
}

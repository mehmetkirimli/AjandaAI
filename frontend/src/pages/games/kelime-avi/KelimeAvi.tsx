import { useState, type CSSProperties } from 'react'
import { GameMessage, GameShell, OnScreenKeyboard } from '../GameShell'
import { useGameKeys, useTimers } from '../hooks'
import { COLOR_LABEL, TR_LETTERS } from '../ortak'
import {
  finishRow,
  infoText,
  MAX_TRIES,
  press,
  revealStep,
  startLevel,
  wordLength,
  type AviState,
  type Color,
} from './logic'

const REVEAL_MS = 160

interface TileView {
  ch: string
  color?: Color
  hint?: boolean
  typed?: boolean
}

function tileLabel(t: TileView): string {
  if (!t.ch) return 'boş'
  if (t.color) return `${t.ch}: ${COLOR_LABEL[t.color]}`
  if (t.hint) return `${t.ch}: ipucu, doğru yerde`
  return t.ch
}

// Python: tiles + draw_current. Satırları durumdan hesaplar.
function boardRows(s: AviState): TileView[][] {
  const n = wordLength(s)
  const rows: TileView[][] = []
  s.rows.forEach((row, r) => {
    const last = r === s.rows.length - 1
    const shown = last && s.status === 'revealing' ? s.revealed : n
    rows.push([...row.word].map((ch, c) => ({ ch, color: c < shown ? row.colors[c] : undefined, typed: true })))
  })
  // Etkin satır yalnızca oynanırken çizilir; ipucu olan ilk harf yeşil gösterilir.
  if (s.status === 'playing' && s.rows.length < MAX_TRIES) {
    rows.push(Array.from({ length: n }, (_, c) => ({ ch: s.current[c] ?? '', hint: c === 0, typed: c < s.current.length })))
  }
  while (rows.length < MAX_TRIES) rows.push(Array.from({ length: n }, () => ({ ch: '' })))
  return rows
}

export default function KelimeAvi() {
  const [state, setState] = useState<AviState>(() => startLevel(0, []))
  const timers = useTimers()

  const handlePress = (key: string) => {
    const { state: next, submitted } = press(state, key)
    if (next !== state) setState(next)
    if (submitted) {
      // Python: reveal — her harf 160 ms arayla boyanır, sonra finish_row. Sayfadan çıkınca zamanlayıcılar temizlenir.
      const n = wordLength(next)
      for (let i = 0; i < n; i++) timers.later(() => setState((s) => revealStep(s, i)), i * REVEAL_MS)
      timers.later(() => setState(finishRow), n * REVEAL_MS)
    }
  }

  useGameKeys((key) => {
    if (key === 'ENTER' || key === '⌫' || TR_LETTERS.has(key)) {
      handlePress(key)
      return true
    }
    return false
  })

  const n = wordLength(state)
  const rows = boardRows(state)
  // Python'daki kare boyutları; dar ekranda CSS küçültür.
  const size = n <= 5 ? 64 : n <= 6 ? 54 : 46

  return (
    <GameShell title="Kelimeyi tahmin et" subtitle={infoText(state)}>
      <div className="wordle-board" style={{ '--n': n, '--size': `${size}px` } as CSSProperties}>
        {rows.map((row, r) => (
          <div key={`${state.secret}-${r}`} className="wordle-row" role="group" aria-label={`Tahmin ${r + 1}`}>
            {row.map((t, c) => (
              <span
                key={c}
                role="img"
                className="wordle-tile"
                aria-label={tileLabel(t)}
                data-color={t.color ?? (t.hint ? 'green' : undefined)}
                data-typed={t.typed || undefined}
              >
                {t.ch}
              </span>
            ))}
          </div>
        ))}
      </div>
      <GameMessage text={state.msg} tone={state.tone} />
      <OnScreenKeyboard onKey={handlePress} keyState={state.keyState} />
    </GameShell>
  )
}

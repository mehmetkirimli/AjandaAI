import { Button, Stack } from '@mantine/core'
import { IconBrain, IconRobot, IconUsers, type Icon } from '@tabler/icons-react'
import { useEffect, useRef, useState } from 'react'
import { GameMessage, GameShell } from '../GameShell'
import { keepFocus, useGameKeys, useTimers } from '../hooks'
import type { MsgTone } from '../ortak'
import {
  aiMove,
  click,
  computerToMove,
  newRound,
  NUMPAD,
  play,
  playerName,
  scoreText,
  startMatch,
  subtitle,
  winner,
  winningLine,
  type Level,
  type Mode,
  type Round,
} from './logic'

const MODES: { icon: Icon; text: string; mode: Mode; level: Level | null }[] = [
  { icon: IconUsers, text: '2 Kişi', mode: '2p', level: null },
  { icon: IconRobot, text: 'Bilgisayar — Kolay', mode: 'ai', level: 'kolay' },
  { icon: IconBrain, text: 'Bilgisayar — Zor', mode: 'ai', level: 'zor' },
]

// Python'daki bekleme süreleri: tur başında bilgisayar başlıyorsa 400 ms, oyuncudan sonra 350 ms.
const START_DELAY = 400
const REPLY_DELAY = 350

function statusLine(r: Round): { text: string; tone?: MsgTone } {
  const w = r.over ? winner(r.board) : null
  if (w === 'draw') return { text: '🤝 Berabere!', tone: 'muted' }
  if (w) return { text: `🎉 ${playerName(r, w)} kazandı!`, tone: 'ok' }
  return { text: `Sıra: ${playerName(r, r.turn)} (${r.turn})` }
}

export default function Xox() {
  const [round, setRound] = useState<Round | null>(null) // null: mod seçim ekranı
  const latest = useRef(round)
  const timers = useTimers()

  useEffect(() => {
    latest.current = round
  })

  // Python: computer_turn. Zamanlayıcı ateşlendiğinde en güncel tura bakar (tur bitti / sıra değişti ise oynamaz).
  const computerTurn = () => {
    const r = latest.current
    if (!r || !computerToMove(r) || r.level === null) return
    const next = play(r, aiMove(r.board, 'O', r.level))
    latest.current = next
    setRound(next)
  }

  const begin = (r: Round) => {
    timers.clearAll()
    latest.current = r
    setRound(r)
    if (computerToMove(r)) timers.later(computerTurn, START_DELAY)
  }

  const handleClick = (i: number) => {
    if (!round) return
    const next = click(round, i)
    if (!next) return
    latest.current = next
    setRound(next)
    if (computerToMove(next)) timers.later(computerTurn, REPLY_DELAY)
  }

  const modeScreen = () => {
    timers.clearAll()
    setRound(null)
  }

  // 1-9 tuşlarıyla da oynanabilir (sayısal tuş takımı düzeni); yalnızca oyun tahtası açıkken.
  useGameKeys((key) => {
    if (!round || !Object.hasOwn(NUMPAD, key)) return false
    handleClick(NUMPAD[key])
    return true
  })

  if (!round) {
    return (
      <GameShell title="XOX" subtitle="Mod seç">
        <Stack gap={12} w="100%" maw={300} mt="sm">
          {MODES.map(({ icon: ModeIcon, text, mode, level }) => (
            <Button
              key={text}
              variant="sketch"
              h={48}
              fz={15}
              leftSection={<ModeIcon size={18} stroke={1.8} aria-hidden />}
              onClick={() => begin(startMatch(mode, level))}
            >
              {text}
            </Button>
          ))}
        </Stack>
      </GameShell>
    )
  }

  const line = winningLine(round.board)
  const status = statusLine(round)
  const cpuTurn = computerToMove(round)

  return (
    <GameShell title="XOX" subtitle={subtitle(round)}>
      <div className="xox-grid" role="group" aria-label="XOX tahtası">
        {[0, 1, 2].map((row) => (
          <div key={row} className="xox-row">
            {[0, 1, 2].map((col) => {
              const i = row * 3 + col
              const v = round.board[i]
              const win = line?.includes(i) ?? false
              return (
                <button
                  key={i}
                  type="button"
                  className="xox-cell"
                  data-mark={v || undefined}
                  data-win={win || undefined}
                  aria-label={`${row + 1}. satır ${col + 1}. sütun: ${v || 'boş'}${win ? ', kazanan çizgi' : ''}`}
                  aria-disabled={round.over || Boolean(v) || cpuTurn || undefined}
                  onClick={() => handleClick(i)}
                  {...keepFocus}
                >
                  {v}
                </button>
              )
            })}
          </div>
        ))}
      </div>
      <GameMessage text={status.text} tone={status.tone} minLines={1} />
      <p className="game-score">{scoreText(round)}</p>
      <div className="game-bar">
        <Button variant="ink" h={40} onClick={() => begin(newRound(round))} {...keepFocus}>
          Yeni tur
        </Button>
        <Button variant="sketch" h={40} onClick={modeScreen} {...keepFocus}>
          Mod değiştir
        </Button>
      </div>
    </GameShell>
  )
}

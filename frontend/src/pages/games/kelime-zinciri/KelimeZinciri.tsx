import { Button, Loader, Stack } from '@mantine/core'
import { IconAdjustments, IconArrowBackUp, IconArrowRight, IconBulb, IconFlag, IconRefresh } from '@tabler/icons-react'
import { useEffect, useState, type ReactNode } from 'react'
import { GameMessage, GameShell, OnScreenKeyboard } from '../GameShell'
import { keepFocus, useGameKeys } from '../hooks'
import { TR_LETTERS, type MsgTone } from '../ortak'
import {
  bulmacaUret,
  degisenHarf,
  DIFFICULTY,
  enKisaYol,
  hamleKontrol,
  ipucuMesaji,
  N,
  zaferMesaji,
  ZORLUKLAR,
  type Zorluk,
} from './logic'
import { kelimeler4 } from './sozluk'

interface Puzzle {
  zorluk: Zorluk
  start: string
  target: string
  optimal: number
  chain: string[]
  typed: string
  hints: number
  state: 'playing' | 'done'
}

interface Msg {
  text: string
  tone?: MsgTone
}

function yolUzunlugu(a: string, b: string, words: ReadonlySet<string>): number {
  return (enKisaYol(a, b, words)?.length ?? 1) - 1
}

// Python: word_tiles. `variant`: panel (normal), target (hedef, yeşil), typed (yazılan, belirgin çerçeve).
function WordTiles({
  word,
  variant = 'panel',
  highlight = null,
  size = 'sm',
  label,
}: {
  word: string
  variant?: 'panel' | 'target' | 'typed'
  highlight?: number | null
  size?: 'sm' | 'md'
  label: string
}) {
  return (
    <div className="chain-word" data-size={size} role="img" aria-label={label}>
      {Array.from({ length: N }, (_, i) => (
        <span key={i} className="chain-tile" data-variant={variant} data-changed={highlight === i || undefined} aria-hidden>
          {word[i] ?? ''}
        </span>
      ))}
    </div>
  )
}

function Label({ children }: { children: ReactNode }) {
  return <span className="chain-label">{children}</span>
}

export default function KelimeZinciri() {
  const [words, setWords] = useState<ReadonlySet<string> | null>(null)
  const [loadError, setLoadError] = useState(false)
  const [attempt, setAttempt] = useState(0)
  const [game, setGame] = useState<Puzzle | null>(null) // null: zorluk ekranı (Python: state "menu")
  const [msg, setMsg] = useState<Msg>({ text: '' })
  const [zorIlk, setZorIlk] = useState(true)

  // Sözlük yalnızca bu oyun açılınca yüklenir (modül seviyesinde önbellekli).
  useEffect(() => {
    let alive = true
    kelimeler4()
      .then((w) => {
        if (alive) setWords(w)
      })
      .catch(() => {
        if (alive) setLoadError(true)
      })
    return () => {
      alive = false
    }
  }, [attempt])

  const flash = (text: string, tone?: MsgTone) => setMsg({ text, tone })

  // Python: new_puzzle
  const newPuzzle = (zorluk: Zorluk) => {
    if (!words) return
    // İlk zor bulmaca her zaman ACİL → KİRA (Python: zor_ilk).
    const ilkZor = zorluk === 'Zor' && zorIlk
    if (ilkZor) setZorIlk(false)
    const [start, target] = ilkZor ? ['ACİL', 'KİRA'] : bulmacaUret(zorluk, words)
    setGame({ zorluk, start, target, optimal: yolUzunlugu(start, target, words), chain: [start], typed: '', hints: 0, state: 'playing' })
    setMsg({ text: '' })
  }

  const difficultyScreen = () => {
    setGame(null)
    setMsg({ text: '' })
  }

  const submit = (g: Puzzle, w: ReadonlySet<string>) => {
    const current = g.chain[g.chain.length - 1]
    const hata = hamleKontrol(current, g.typed, w, new Set(g.chain))
    if (hata) return flash(hata, 'warn')
    const chain = [...g.chain, g.typed]
    if (g.typed === g.target) {
      setGame({ ...g, chain, typed: '', state: 'done' })
      flash(zaferMesaji(chain.length - 1, g.optimal, g.hints), 'ok')
    } else {
      setGame({ ...g, chain, typed: '' })
      flash(`👍 Güzel! Hedefe en az ${yolUzunlugu(g.typed, g.target, w)} adım kaldı.`)
    }
  }

  // Python: press
  const handlePress = (key: string) => {
    if (!game || !words) return
    if (game.state !== 'playing') {
      if (key === 'ENTER' && game.state === 'done') newPuzzle(game.zorluk)
      return
    }
    if (key === '⌫') setGame({ ...game, typed: game.typed.slice(0, -1) })
    else if (key === 'ENTER') submit(game, words)
    else if (key.length === 1 && TR_LETTERS.has(key) && game.typed.length < N) setGame({ ...game, typed: game.typed + key })
  }

  const undo = () => {
    if (!game || game.state !== 'playing' || game.chain.length === 1) return
    setGame({ ...game, chain: game.chain.slice(0, -1), typed: '' })
    flash('Bir adım geri alındı')
  }

  const hint = () => {
    if (!game || !words || game.state !== 'playing') return
    const hints = game.hints + 1
    const text = ipucuMesaji(game.chain[game.chain.length - 1], game.target, words, hints)
    if (!text) return
    setGame({ ...game, hints })
    flash(text, 'info')
  }

  const giveUp = () => {
    if (!game || !words || game.state !== 'playing') return
    const yol = enKisaYol(game.chain[game.chain.length - 1], game.target, words) ?? []
    setGame({ ...game, state: 'done' })
    flash('Bir çözüm: ' + yol.join(' → ') + '\nYeni bulmaca için Enter.', 'warn')
  }

  useGameKeys((key) => {
    if (!game) return false
    if (key === 'ENTER' || key === '⌫' || TR_LETTERS.has(key)) {
      handlePress(key)
      return true
    }
    return false
  })

  if (!game) {
    return (
      <GameShell title="Kelime Zinciri" subtitle="Zorluk seç">
        <p className="game-sub" style={{ whiteSpace: 'pre-line', marginTop: 0 }}>
          {'Her adımda yalnızca bir harf değiştir.\nHer ara kelime anlamlı olmalı.'}
        </p>
        {words ? (
          <Stack gap={12} w="100%" maw={300} mt="xs">
            {ZORLUKLAR.map((z) => {
              const [lo, hi] = DIFFICULTY[z]
              const etiket = z !== 'Zor' ? `${z}  (${lo}-${hi} adım)` : `${z}  (${lo}+ adım)`
              return (
                <Button key={z} variant="sketch" h={48} fz={15} onClick={() => newPuzzle(z)}>
                  {etiket}
                </Button>
              )
            })}
          </Stack>
        ) : loadError ? (
          <Stack align="center" gap="sm" mt="md">
            <p className="game-msg" data-tone="warn" role="alert">
              Sözlük yüklenemedi. Bağlantını kontrol edip tekrar dene.
            </p>
            <Button
              variant="sketch"
              onClick={() => {
                setLoadError(false)
                setAttempt((a) => a + 1)
              }}
            >
              Tekrar dene
            </Button>
          </Stack>
        ) : (
          <Stack align="center" gap="xs" mt="md" role="status" aria-live="polite">
            <Loader size="sm" color="var(--graphite)" />
            <span className="muted">Sözlük yükleniyor…</span>
          </Stack>
        )}
      </GameShell>
    )
  }

  const current = game.chain[game.chain.length - 1]
  const adim = game.chain.length - 1
  const degisen = game.chain.length > 1 ? degisenHarf(game.chain[game.chain.length - 2], current) : null

  const actions: { text: string; icon: ReactNode; onClick: () => void }[] = [
    { text: 'Geri al', icon: <IconArrowBackUp size={16} stroke={1.8} />, onClick: undo },
    { text: 'İpucu', icon: <IconBulb size={16} stroke={1.8} />, onClick: hint },
    { text: 'Pes et', icon: <IconFlag size={16} stroke={1.8} />, onClick: giveUp },
    { text: 'Yeni', icon: <IconRefresh size={16} stroke={1.8} />, onClick: () => newPuzzle(game.zorluk) },
    { text: 'Zorluk', icon: <IconAdjustments size={16} stroke={1.8} />, onClick: difficultyScreen },
  ]

  return (
    <GameShell title="Kelime Zinciri" subtitle={`${game.zorluk}  •  En kısa yol: ${game.optimal} adım`}>
      <div className="chain-goal">
        <WordTiles word={game.start} label={`Başlangıç: ${game.start}`} />
        <IconArrowRight size={22} stroke={2} className="muted" aria-hidden />
        <WordTiles word={game.target} variant="target" label={`Hedef: ${game.target}`} />
      </div>

      <p className="chain-path">
        {game.chain.join('  →  ')} <span className="muted">({adim} adım)</span>
      </p>

      <Label>Şu anki kelime</Label>
      <WordTiles
        word={current}
        size="md"
        highlight={degisen}
        label={`Şu anki kelime: ${current}${degisen !== null ? `, ${degisen + 1}. harf değişti` : ''}`}
      />
      <Label>Yeni kelime (bir harf değiştir)</Label>
      <WordTiles word={game.typed} size="md" variant="typed" label={`Yeni kelime: ${game.typed || 'boş'}`} />

      <GameMessage text={msg.text} tone={msg.tone} minLines={3} />

      <div className="game-bar">
        {actions.map((a) => (
          <Button key={a.text} variant="sketch" size="compact-sm" h={36} leftSection={a.icon} onClick={a.onClick} {...keepFocus}>
            {a.text}
          </Button>
        ))}
      </div>

      <OnScreenKeyboard onKey={handlePress} />
    </GameShell>
  )
}

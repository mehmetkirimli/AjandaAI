import { IconArrowLeft, IconBackspace } from '@tabler/icons-react'
import type { CSSProperties, ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { PageBody, PanelHeader } from '../../components/PanelHeader'
import { keepFocus } from './hooks'
import { COLOR_LABEL, KEY_ROWS, type LetterColor, type MsgTone } from './ortak'
import './games.css'

// Oyun sayfası kabuğu (Python: BaseGame.header): başlık, "← Oyunlar" dönüşü, alt başlık.
export function GameShell({ title, subtitle, children }: { title: string; subtitle?: string; children: ReactNode }) {
  return (
    <>
      <PanelHeader title={title} kicker="oyunlar">
        <Link to="/oyunlar" className="text-btn game-back">
          <IconArrowLeft size={16} stroke={2} aria-hidden />
          Oyunlar
        </Link>
      </PanelHeader>
      <PageBody>
        <div className="game-wrap">
          {subtitle && <p className="game-sub">{subtitle}</p>}
          {children}
        </div>
      </PageBody>
    </>
  )
}

// Oyunun durum satırı (Python: flash). Çok satırlı mesajlar korunur.
export function GameMessage({ text, tone, minLines = 2 }: { text: string; tone?: MsgTone; minLines?: number }) {
  return (
    <p className="game-msg" data-tone={tone} role="status" aria-live="polite" style={{ '--lines': minLines } as CSSProperties}>
      {text}
    </p>
  )
}

// Ekran klavyesi (Python: KEY_ROWS). Renkli tuşlar etiketiyle de belli olur.
export function OnScreenKeyboard({
  onKey,
  keyState,
}: {
  onKey: (key: string) => void
  keyState?: Record<string, LetterColor>
}) {
  return (
    <div className="osk" role="group" aria-label="Ekran klavyesi">
      {KEY_ROWS.map((row, r) => (
        <div key={r} className="osk-row">
          {row.map((k) => {
            const color = keyState?.[k]
            const wide = k === 'ENTER' || k === '⌫'
            const label = k === '⌫' ? 'Sil' : k === 'ENTER' ? 'Enter' : color ? `${k}, ${COLOR_LABEL[color]}` : k
            return (
              <button
                key={k}
                type="button"
                className="osk-key"
                data-wide={wide || undefined}
                data-color={color}
                aria-label={label}
                onClick={() => onKey(k)}
                {...keepFocus}
              >
                {k === '⌫' ? <IconBackspace size={18} stroke={1.8} aria-hidden /> : k}
              </button>
            )
          })}
        </div>
      ))}
    </div>
  )
}

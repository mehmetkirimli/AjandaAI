// XOX (Tic-Tac-Toe) - 2 kişi ya da bilgisayara karşı (kolay / zor). (Python: oyunlar/xox.py)
// Saf oyun mantığı; ekran Xox.tsx'te.
import { randomChoice, type Rng } from '../ortak'

export type Player = 'X' | 'O'
export type Cell = Player | ''
export type Board = Cell[]
export type Result = Player | 'draw' | null
export type Level = 'kolay' | 'zor'
export type Mode = '2p' | 'ai'

export const LINES: [number, number, number][] = [
  [0, 1, 2], [3, 4, 5], [6, 7, 8], [0, 3, 6], [1, 4, 7], [2, 5, 8], [0, 4, 8], [2, 4, 6],
]

// 'X' / 'O' kazandıysa onu, berabereyse 'draw', devam ediyorsa null döner.
export function winner(board: Board): Result {
  for (const [a, b, c] of LINES) {
    if (board[a] && board[a] === board[b] && board[b] === board[c]) return board[a] as Player
  }
  return board.every(Boolean) ? 'draw' : null
}

export function winningLine(board: Board): [number, number, number] | null {
  for (const line of LINES) {
    const [a, b, c] = line
    if (board[a] && board[a] === board[b] && board[b] === board[c]) return line
  }
  return null
}

// [skor, hamle]. Bilgisayar 'me'; mükemmel oyun, yenilmez.
export function minimax(board: Board, player: Player, me: Player): [number, number | null] {
  const w = winner(board)
  if (w === me) return [1, null]
  if (w === 'draw') return [0, null]
  if (w) return [-1, null]
  const other: Player = player === 'X' ? 'O' : 'X'
  let best: [number, number] | null = null
  for (let i = 0; i < 9; i++) {
    if (!board[i]) {
      board[i] = player
      const [score] = minimax(board, other, me)
      board[i] = ''
      if (best === null || (player === me && score > best[0]) || (player !== me && score < best[0])) best = [score, i]
    }
  }
  // winner() null iken en az bir boş kare vardır; best dolu gelir.
  return best ?? [0, null]
}

export function aiMove(board: Board, me: Player, level: Level, rng?: Rng): number {
  const empty = board.flatMap((c, i) => (c ? [] : [i]))
  if (level === 'kolay') return randomChoice(empty, rng)
  if (empty.length === 9) return randomChoice([0, 2, 4, 6, 8], rng) // ilk hamlede her seferinde aynı yeri oynamasın
  return minimax([...board], me, me)[1] ?? empty[0]
}

// ------------------------------------------------------------ tur durumu

export interface Score {
  X: number
  O: number
  draw: number
}

export interface Round {
  mode: Mode
  level: Level | null
  score: Score
  humanFirst: boolean
  board: Board
  turn: Player
  over: boolean
}

// Python: start
export function startMatch(mode: Mode, level: Level | null): Round {
  return newRound({ mode, level, score: { X: 0, O: 0, draw: 0 }, humanFirst: true })
}

// Python: new_round. Bilgisayara karşı oynarken turları sırayla sen ve bilgisayar başlatır.
export function newRound(r: Pick<Round, 'mode' | 'level' | 'score' | 'humanFirst'>): Round {
  return {
    mode: r.mode,
    level: r.level,
    score: r.score,
    humanFirst: r.humanFirst,
    board: Array<Cell>(9).fill(''),
    turn: r.mode === '2p' || r.humanFirst ? 'X' : 'O',
    over: false,
  }
}

// Bilgisayar sırası mı (insan tıklayamaz, bilgisayar oynamalı)?
export function computerToMove(r: Round): boolean {
  return r.mode === 'ai' && !r.over && r.turn === 'O'
}

// Python: play
export function play(r: Round, i: number): Round {
  const board = [...r.board]
  board[i] = r.turn
  const w = winner(board)
  if (w) {
    return {
      ...r,
      board,
      over: true,
      score: { ...r.score, [w]: r.score[w] + 1 },
      humanFirst: r.mode === 'ai' ? !r.humanFirst : r.humanFirst,
    }
  }
  return { ...r, board, turn: r.turn === 'X' ? 'O' : 'X' }
}

// Python: click. Geçersizse null döner.
export function click(r: Round, i: number): Round | null {
  if (r.over || r.board[i]) return null
  if (r.mode === 'ai' && r.turn === 'O') return null // bilgisayarın sırası
  return play(r, i)
}

export function playerName(r: Pick<Round, 'mode'>, p: Player): string {
  if (r.mode === '2p') return `Oyuncu ${p}`
  return p === 'X' ? 'Sen' : 'Bilgisayar'
}

export function subtitle(r: Round): string {
  return r.mode === '2p' ? '2 kişi  •  X başlar' : `Bilgisayara karşı (${r.level})  •  Sen: X`
}

export function scoreText(r: Round): string {
  const s = r.score
  return `${playerName(r, 'X')}: ${s.X}   •   ${playerName(r, 'O')}: ${s.O}   •   Berabere: ${s.draw}`
}

// 1-9 tuşlarıyla da oynanabilir (sayısal tuş takımı düzeni)
export const NUMPAD: Record<string, number> = { '7': 0, '8': 1, '9': 2, '4': 3, '5': 4, '6': 5, '1': 6, '2': 7, '3': 8 }

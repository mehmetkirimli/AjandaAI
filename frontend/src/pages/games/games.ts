// Oyun kaydı (Python: oyunlar/__init__.py → oyunlari_bul).
// Yeni oyun = bir klasör/dosya + bu listeye bir satır; menüde ve /oyunlar/:slug rotasında kendiliğinden görünür.
import { IconLetterCase, IconLink, IconTicTac, type Icon } from '@tabler/icons-react'
import { lazy, type ComponentType, type LazyExoticComponent } from 'react'

export interface GameInfo {
  slug: string
  name: string
  icon: Icon
  desc: string
  order: number // menüdeki sıra
  component: LazyExoticComponent<ComponentType>
}

const ALL: GameInfo[] = [
  {
    slug: 'kelime-avi',
    name: 'Kelime Avı',
    icon: IconLetterCase,
    desc: 'Gizli kelimeyi 5 hakta bul. 4 harften başla, 8 harfe kadar çık.',
    order: 1,
    component: lazy(() => import('./kelime-avi/KelimeAvi')),
  },
  {
    slug: 'xox',
    name: 'XOX',
    icon: IconTicTac,
    desc: 'Klasik tic-tac-toe. Arkadaşınla ya da bilgisayara karşı oyna.',
    order: 2,
    component: lazy(() => import('./xox/Xox')),
  },
  {
    slug: 'kelime-zinciri',
    name: 'Kelime Zinciri',
    icon: IconLink,
    desc: 'Her adımda tek harf değiştirerek kelimeyi hedefe dönüştür. ACİL → … → KİRA',
    order: 3,
    component: lazy(() => import('./kelime-zinciri/KelimeZinciri')),
  },
]

// Python: sorted(games, key=lambda g: (g.ORDER, g.NAME))
export const GAMES: readonly GameInfo[] = [...ALL].sort((a, b) => a.order - b.order || a.name.localeCompare(b.name, 'tr'))

export function findGame(slug: string | undefined): GameInfo | undefined {
  return GAMES.find((g) => g.slug === slug)
}

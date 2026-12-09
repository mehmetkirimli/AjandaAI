import { Center, Loader } from '@mantine/core'
import { Suspense } from 'react'
import { useParams } from 'react-router-dom'
import { NotFoundPage } from '../NotFoundPage'
import { findGame } from './games'

// /oyunlar/:slug — oyun bileşeni ilk açılışta yüklenir; bilinmeyen slug 404 sayfasına düşer.
export default function GamePage() {
  const { slug } = useParams()
  const game = findGame(slug)
  if (!game) return <NotFoundPage />
  const Game = game.component
  return (
    <Suspense
      fallback={
        <Center h="50vh">
          <Loader color="var(--graphite)" />
        </Center>
      }
    >
      {/* key: başka oyuna geçince durum sıfırlansın. */}
      <Game key={game.slug} />
    </Suspense>
  )
}

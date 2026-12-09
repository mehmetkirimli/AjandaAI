import { Link } from 'react-router-dom'
import { PageBody, PanelHeader } from '../../components/PanelHeader'
import { GAMES } from './games'
import './games.css'

// Oyun menüsü (Python: ana menü). Kartlar kayıttaki sıraya göre.
export default function GamesPage() {
  return (
    <>
      <PanelHeader title="Oyunlar" kicker="kısa bir mola" />
      <PageBody>
        <ul className="games-grid">
          {GAMES.map(({ slug, name, icon: GameIcon, desc }) => (
            <li key={slug}>
              <Link to={`/oyunlar/${slug}`} className="paper game-card">
                <span className="avatar" style={{ width: 44, height: 44 }} aria-hidden>
                  <GameIcon size={22} stroke={1.7} />
                </span>
                <span className="game-card-name">{name}</span>
                <span className="game-card-desc">{desc}</span>
              </Link>
            </li>
          ))}
        </ul>
      </PageBody>
    </>
  )
}

import { ActionLink } from '../components/ActionButton'
import PageFeedback from '../components/PageFeedback'
import { translate as t, useUiLanguage } from '../i18n/language'
export default function EmptySectionPage({ title }: { title: string }) {
  useUiLanguage();

  return <main id="main-content" className="container empty-section-page" tabIndex={-1}>
    <header className="section-heading"><span className="section-eyebrow">OhlaJapa</span><h1>{t(title)}</h1></header>
    <PageFeedback kind="info" title="Tính năng đang được chuẩn bị" description="Trong lúc chờ, bạn có thể tra từ hoặc ôn tập bằng bộ thẻ của mình."><ActionLink icon="search" className="btn btn--primary" to="/dictionary">{t('Tra cứu từ vựng')}</ActionLink><ActionLink icon="book" className="btn btn--secondary" to="/flashcards">{t('Flashcards của tôi')}</ActionLink></PageFeedback>
  </main>
}

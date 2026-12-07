import { translate as t, useUiLanguage } from '../i18n/language'
export default function EmptySectionPage({ title }: { title: string }) {
  useUiLanguage();

  return <main id="main-content" className="container empty-section-page" tabIndex={-1}>
    <h1>{t(title)}</h1>
  </main>
}

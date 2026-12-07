import { translate as t, useUiLanguage } from '../i18n/language'
import KanjiStudy from '../components/KanjiStudy'

export default function KanjiPage() {
  useUiLanguage();

    return (
        <main id="main-content" className="container dictionary-page kanji-curriculum-page" tabIndex={-1}>
            <header className="kanji-curriculum-intro">
                <h1>{t("Kanji theo JLPT")}</h1>
                <p>{t("Toàn bộ Kanji trong database, chia theo cấp độ N5–N1 và nhóm chưa phân cấp. Chọn một chữ để bắt đầu học.")}</p>
            </header>
            <KanjiStudy queryParam="studyQ" />
        </main>
    )
}

import { translate as t, useUiLanguage } from '../i18n/language'
import { useMeaningLanguage } from './MeaningLanguage'
import LoadingSpinner from './LoadingSpinner'
import { useEffect, useId, useState } from 'react'
import { Link, useLocation } from 'react-router-dom'
import {
    getKanjiByLiteral,
    type Kanji,
} from '../api/kanjiApi'

interface RelatedKanjiProps {
    word: string
    title?: string
    selectedLiteral?: string
}

function extractKanji(word: string): string[] {
    const characters = Array.from(word)

    return [...new Set(
        characters.filter(character =>
            /\p{Script=Han}/u.test(character)
        )
    )]
}

export default function RelatedKanji({
    word,
    title = t('Kanji trong từ'),
    selectedLiteral,
}: RelatedKanjiProps) {
  useUiLanguage();

    const descriptionId = useId()
    const meanings = useMeaningLanguage()
    const [kanjiList, setKanjiList] = useState<Kanji[]>([])
    const [loading, setLoading] = useState(false)
    const [error, setError] = useState('')

    const location = useLocation()

    const searchQuery =
        new URLSearchParams(location.search).get('q') || word

    useEffect(() => {
        const characters = extractKanji(word)
        const controller = new AbortController()

        setKanjiList([])
        setError('')

        if (characters.length === 0) {
            setLoading(false)
            return
        }

        setLoading(true)

        async function loadKanji() {
            try {
                const results = await Promise.all(
                    characters.map(character =>
                        getKanjiByLiteral(
                            character,
                            controller.signal
                        )
                    )
                )

                if (!controller.signal.aborted) {
                    setKanjiList(results)
                }
            } catch (err) {
                if (!controller.signal.aborted) {
                    setError(
                        err instanceof Error
                            ? err.message
                            : t('Không thể tải Kanji liên quan.')
                    )
                }
            } finally {
                if (!controller.signal.aborted) {
                    setLoading(false)
                }
            }
        }

        void loadKanji()

        return () => controller.abort()
    }, [word])

    const characters = extractKanji(word)

    if (characters.length === 0) {
        return null
    }

    return (
        <aside className="related-kanji">
            <h2>{t(title)}</h2>

            {loading && (
                <p className="related-kanji-status"><LoadingSpinner label={t("Đang tải Kanji...")} /></p>
            )}

            {error && (
                <p className="related-kanji-error">
                    {t(error)}
                </p>
            )}

            {!loading && !error && (

                <div className="related-kanji-list">
                    {kanjiList.map(kanji => (
                        <div
                            key={kanji.literal}
                            className={`related-kanji-entry${selectedLiteral === kanji.literal
                                ? ' related-kanji-entry--active'
                                : ''
                                }`}
                        >
                            <Link className="related-kanji-item related-kanji-choice"
                              to={`/kanji/${encodeURIComponent(kanji.literal)}?${new URLSearchParams({q:searchQuery}).toString()}`}
                              state={{search:searchQuery}}
                              aria-label={kanji.literal}
                              aria-describedby={`${descriptionId}-${kanji.literal.codePointAt(0)}`}
                              aria-current={selectedLiteral===kanji.literal?'page':undefined}
                              title={t('Xem chi tiết Kanji {0}',[kanji.literal])}>
                              <span className="related-kanji-character" lang="ja">{kanji.literal}</span>
                              <span className="related-kanji-info" id={`${descriptionId}-${kanji.literal.codePointAt(0)}`}>
                                <strong>{kanji.sinoVietnameseReadings.join(', ') || t('Chưa có âm Hán Việt')}</strong>
                                <span>On: {kanji.onReadings.join('、') || '—'}</span>
                                <span>Kun: {kanji.kunReadings.join('、') || '—'}</span>
                                <span>{meanings(kanji).join('; ') || t('Chưa có nghĩa')}</span>
                              </span>

                            </Link>

                        </div>
                    ))}
                </div>

            )}
        </aside>
    )
}

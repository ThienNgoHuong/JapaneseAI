import { translate as t, useUiLanguage } from '../i18n/language'
import { useMeaningLanguage } from './MeaningLanguage'
import LoadingSpinner from './LoadingSpinner'
import KanjiStrokeOrder from './KanjiStrokeOrder'
import { useEffect, useState } from 'react'
import { Link, useLocation } from 'react-router-dom'
import {
    getKanjiByLiteral,
    type Kanji,
} from '../api/kanjiApi'

interface RelatedKanjiProps {
    word: string
    title?: string
    showStrokeOrder?: boolean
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
    showStrokeOrder = false,
    selectedLiteral,
}: RelatedKanjiProps) {
  useUiLanguage();

    const meanings = useMeaningLanguage()
    const [kanjiList, setKanjiList] = useState<Kanji[]>([])
    const [loading, setLoading] = useState(false)
    const [error, setError] = useState('')
    const [expandedKanji, setExpandedKanji] = useState<string | null>(null)

    const location = useLocation()

    const searchQuery =
        new URLSearchParams(location.search).get('q') || word

    function toggleKanji(literal: string) {
        setExpandedKanji(current =>
            current === literal ? null : literal
        )
    }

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
                            <div className="related-kanji-item">
                                <Link
                                    className="related-kanji-character"
                                    to={`/kanji/${encodeURIComponent(kanji.literal)}?${new URLSearchParams({
                                        q: searchQuery
                                    }).toString()}`}
                                    state={{ search: searchQuery }}
                                    title={t("Xem chi tiết Kanji {0}", [kanji.literal])}
                                >
                                    {kanji.literal}
                                </Link>

                                <div className="related-kanji-info">
                                    <strong>
                                        {kanji.sinoVietnameseReadings.join(', ') ||
                                            t('Chưa có âm Hán Việt')}
                                    </strong>
                                    {selectedLiteral === kanji.literal && (
                                        <span className="related-kanji-selected">{t("● Đang xem")} </span>
                                    )}

                                    <span>
                                        On: {kanji.onReadings.join('、') || '—'}
                                    </span>

                                    <span>
                                        Kun: {kanji.kunReadings.join('、') || '—'}
                                    </span>

                                    <span>
                                        {meanings(kanji).join('; ') ||
                                            t('Chưa có nghĩa')}
                                    </span>

                                    {showStrokeOrder && (
                                        <button
                                            type="button"
                                            className="related-kanji-expand"
                                            aria-expanded={expandedKanji === kanji.literal}
                                            onClick={() => toggleKanji(kanji.literal)}
                                        >
                                            {expandedKanji === kanji.literal
                                                ? t('Ẩn thứ tự nét ▲')
                                                : t('Xem thứ tự nét ▼')}
                                        </button>
                                    )}
                                </div>
                            </div>

                            {showStrokeOrder && expandedKanji === kanji.literal && (
                                <div className="related-kanji-strokes">
                                    <KanjiStrokeOrder
                                        key={kanji.literal}
                                        literal={kanji.literal}
                                    />
                                </div>
                            )}
                        </div>
                    ))}
                </div>

            )}
        </aside>
    )
}

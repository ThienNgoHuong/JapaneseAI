import { translate as t, useUiLanguage } from '../i18n/language'
import { SkeletonRows } from './LoadingSkeleton'
import { useEffect, useState } from 'react'
import type {
    ExampleSentence,
    FuriganaPart,
} from '../api/exampleSentenceApi'

import {
    prefetchExampleSentences,
} from '../api/exampleSentenceCache'

interface ExampleSentencesProps {
    keyword: string
    limit?: number
}

function renderHighlightedText(
    text: string,
    matchedText: string | null
) {
    if (!matchedText) return text

    const parts = text.split(matchedText)

    if (parts.length === 1) return text

    return parts.map((part, index) => (
        <span key={index}>
            {index > 0 && (
                <mark className="example-sentence-highlight">
                    {matchedText}
                </mark>
            )}
            {part}
        </span>
    ))
}

function renderFurigana(
    parts: FuriganaPart[],
    matchedText: string | null
) {
    // Tìm vị trí từ cần highlight trong toàn bộ câu.
    // Cách này vẫn hoạt động khi từ bị chia thành nhiều đoạn.
    const fullText = parts.map(part => part.text).join('')
    const highlightRanges: Array<[number, number]> = []

    if (matchedText) {
        let position = 0

        while (true) {
            const index = fullText.indexOf(matchedText, position)
            if (index === -1) break

            highlightRanges.push([
                index,
                index + matchedText.length,
            ])

            position = index + matchedText.length
        }
    }

    let offset = 0

    return parts.map((part, index) => {
        const start = offset
        const end = start + part.text.length
        offset = end

        const isHighlighted = highlightRanges.some(
            ([from, to]) => start < to && end > from
        )

        const content = part.reading ? (
            <ruby>
                {part.text}
                <rt>{part.reading}</rt>
            </ruby>
        ) : (
            part.text
        )

        return (
            <span
                key={index}
                className={
                    isHighlighted
                        ? 'example-sentence-highlight'
                        : undefined
                }
            >
                {content}
            </span>
        )
    })
}

export default function ExampleSentences({
    keyword,
    limit = 5,
}: ExampleSentencesProps) {
  const language = useUiLanguage();

    const [sentences, setSentences] = useState<ExampleSentence[]>([])
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')


    useEffect(() => {
        const controller = new AbortController()

        async function load() {
            setSentences([])
            setError('')

            if (!keyword.trim()) {
                setLoading(false)
                return
            }

            setLoading(true)

            try {
                const result = await prefetchExampleSentences(
                    keyword,
                    limit,
                    controller.signal
                )

                if (!controller.signal.aborted) {
                    setSentences(result)
                }
            } catch (err) {
                if (!controller.signal.aborted) {
                    setError(
                        err instanceof Error
                            ? err.message
                            : t('Không thể tải câu ví dụ.')
                    )
                }
            } finally {
                if (!controller.signal.aborted) {
                    setLoading(false)
                }
            }
        }

        void load()

        return () => {
            controller.abort()
        }
    }, [keyword, limit])


    return (
        <section className="example-sentences" aria-busy={loading}>
            <div className="example-sentences-header">
                <h2>{t("Câu ví dụ")}</h2>

                <span>例文</span>


            </div>

            {loading && (
                <SkeletonRows rows={3} label={t("Đang tải câu ví dụ...")} />
            )}

            {!loading && error && (
                <p className="example-sentences-error">
                    {t(error)}
                </p>
            )}

            {!loading && !error && sentences.length === 0 && (
                <p className="example-sentences-status">{t("Chưa có câu ví dụ cho mục này.")} </p>
            )}

            {!loading && !error && sentences.length > 0 && (
                <div className="example-sentences-list">
                    {sentences.map((sentence, sentenceIndex) => (
                        <article
                            className="example-sentence-item"
                            key={sentence.tatoebaId}
                        >
                            <span className="example-sentence-number" aria-hidden="true">{String(sentenceIndex+1).padStart(2,'0')}</span>
                            <div className="example-sentence-content">
                            <p
                                className="example-sentence-japanese"
                                lang="ja"
                            >
                                {sentence.furigana?.length
                                    ? renderFurigana(
                                        sentence.furigana,
                                        sentence.matchedText ?? null
                                    )
                                    : renderHighlightedText(
                                        sentence.japaneseText,
                                        sentence.matchedText ?? null
                                    )}
                            </p>

                            <div className="example-sentence-translations">
                                {(() => {
                                    const english = sentence.englishTranslations?.find(text => text.trim())
                                    const vietnamese = sentence.vietnameseTranslations.find(text => text.trim())
                                    const text = language === 'en' ? english ?? vietnamese : vietnamese ?? english
                                    const locale = language === 'en' ? (english ? 'en' : 'vi') : (vietnamese ? 'vi' : 'en')
                                    return text ? <p className="example-sentence-vietnamese" lang={locale}>{text}</p> : null
                                })()}
                            </div>

                            <a
                                className="example-sentence-source"
                                href={`https://tatoeba.org/en/sentences/show/${sentence.tatoebaId}`}
                                target="_blank"
                                rel="noopener noreferrer"
                            >{t("Nguồn: Tatoeba ↗")} · CC BY 2.0 FR</a>
                            </div>
                        </article>
                    ))}
                </div>
            )}
        </section>
    )
}

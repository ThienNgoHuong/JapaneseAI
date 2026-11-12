
import { useEffect, useState } from 'react'
import { Link, useLocation, useParams } from 'react-router-dom'
import { getKanjiByLiteral, type Kanji } from '../api/kanjiApi'

export default function KanjiDetailPage() {
    const { literal } = useParams<{ literal: string }>()
    const location = useLocation()

    const search = (location.state as { search?: string } | null)?.search ?? ''
    const backUrl = search
        ? `/kanji?q=${encodeURIComponent(search)}`
        : '/kanji'

    const [kanji, setKanji] = useState<Kanji | null>(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')

    useEffect(() => {
        if (!literal) {
            setLoading(false)
            setError('Không tìm thấy Kanji.')
            return
        }

        const controller = new AbortController()

        setLoading(true)
        setError('')
        setKanji(null)

        getKanjiByLiteral(literal, controller.signal)
            .then((data) => {
                if (!controller.signal.aborted) {
                    setKanji(data)
                }
            })
            .catch((err) => {
                if (!controller.signal.aborted) {
                    setError(
                        err instanceof Error
                            ? err.message
                            : 'Không thể tải chi tiết Kanji.'
                    )
                }
            })
            .finally(() => {
                if (!controller.signal.aborted) {
                    setLoading(false)
                }
            })

        return () => controller.abort()
    }, [literal])

    return (
        <main className="container">
            <Link to={backUrl}>← Quay lại tìm kiếm Kanji</Link>

            {loading && <p>Đang tải Kanji...</p>}

            {error && <p className="error">{error}</p>}

            {!loading && kanji && (
                <article className="vocabulary-card kanji-detail">
                    <h1 className="kanji-character">{kanji.literal}</h1>

                    <p>
                        <strong>Âm Hán Việt:</strong>{' '}
                        {kanji.sinoVietnameseReadings.join(', ') || '—'}
                    </p>

                    <p><strong>Số nét:</strong> {kanji.strokeCount || '—'}</p>
                    <p><strong>Grade:</strong> {kanji.grade ?? '—'}</p>
                    <p><strong>Frequency:</strong> {kanji.frequency ?? '—'}</p>

                    <h2>音読み — Âm On</h2>
                    <p>{kanji.onReadings.join('、') || 'Chưa có dữ liệu'}</p>

                    <h2>訓読み — Âm Kun</h2>
                    <p>{kanji.kunReadings.join('、') || 'Chưa có dữ liệu'}</p>

                    <h2>名乗り — Nanori</h2>
                    <p>{kanji.nanoriReadings.join('、') || 'Chưa có dữ liệu'}</p>

                    <h2>Nghĩa tiếng Việt</h2>
                    <p>
                        {kanji.vietnameseMeanings.join('; ') ||
                            'Chưa có dữ liệu tiếng Việt'}
                    </p>

                    <h2>English meanings</h2>
                    <p>
                        {kanji.englishMeanings.join('; ') ||
                            'Chưa có dữ liệu'}
                    </p>

                </article>
            )}
        </main>
    )
}

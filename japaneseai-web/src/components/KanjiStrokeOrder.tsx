import LoadingSpinner from './LoadingSpinner'

import { useEffect, useRef, useState } from 'react'
import { getKanjiStrokes, type Stroke } from '../api/kanjiStrokeApi'

interface Props {
    literal: string
}

const STROKE_DURATION = 900

export default function KanjiStrokeOrder({ literal }: Props) {
    const [strokes, setStrokes] = useState<Stroke[]>([])
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')
    const [playing, setPlaying] = useState(false)
    const [progress, setProgress] = useState(0)
    const svgRef = useRef<SVGSVGElement>(null)
    const animationRef = useRef<number | null>(null)
    const lastTimeRef = useRef<number | null>(null)
    const progressRef = useRef(0)
    const speedRef = useRef(2)

    useEffect(() => {
        const controller = new AbortController()

        setLoading(true)
        setError('')
        setStrokes([])
        setPlaying(false)
        setProgress(0)
        progressRef.current = 0

        async function loadSvg() {
            try {
                const parsedStrokes = await getKanjiStrokes(literal, controller.signal)

                if (!controller.signal.aborted) {
                    setStrokes(parsedStrokes)
                    progressRef.current = 0
                    setProgress(0)
                    setPlaying(true)
                }
            } catch (err) {
                if (!controller.signal.aborted) {
                    setError(
                        err instanceof Error
                            ? err.message
                            : 'Không thể tải KanjiVG.'
                    )
                }
            } finally {
                if (!controller.signal.aborted) {
                    setLoading(false)
                }
            }
        }

        void loadSvg()

        return () => controller.abort()
    }, [literal])

    // Cập nhật nét đang vẽ bằng stroke-dashoffset
    useEffect(() => {
        const svg = svgRef.current
        if (!svg || strokes.length === 0) return

        const paths = svg.querySelectorAll<SVGPathElement>(
            '.kanji-animated-stroke'
        )

        paths.forEach((path, index) => {
            const length = path.getTotalLength()
            const strokeProgress = Math.max(
                0,
                Math.min(1, progress - index)
            )

            path.style.strokeDasharray = `${length}`
            path.style.strokeDashoffset =
                `${length * (1 - strokeProgress)}`
        })
    }, [progress, strokes])

    // Animation theo thời gian thực
    useEffect(() => {
        if (!playing || strokes.length === 0) return

        lastTimeRef.current = null

        const animate = (timestamp: number) => {
            if (lastTimeRef.current === null) {
                lastTimeRef.current = timestamp
            }

            const delta = timestamp - lastTimeRef.current
            lastTimeRef.current = timestamp

            const next = Math.min(
                strokes.length,
                progressRef.current +
                (delta / STROKE_DURATION) * speedRef.current
            )

            progressRef.current = next
            setProgress(next)

            if (next >= strokes.length) {
                setPlaying(false)
                return
            }

            animationRef.current = requestAnimationFrame(animate)
        }

        animationRef.current = requestAnimationFrame(animate)

        return () => {
            if (animationRef.current !== null) {
                cancelAnimationFrame(animationRef.current)
            }
            lastTimeRef.current = null
        }
    }, [playing, strokes.length])




    const replay = () => {
        progressRef.current = 0
        setProgress(0)
        setPlaying(true)
    }



    return (
        <section className="kanji-stroke-order">
            <h2>Thứ tự viết nét — 書き順</h2>

            {loading && <p><LoadingSpinner label="Đang tải KanjiVG..." /></p>}
            {error && <p className="error">{error}</p>}

            {!loading && !error && strokes.length > 0 && (
                <>
                    <div className="kanji-stroke-frame">
                        <button
                            type="button"
                            className="kanji-replay-button"
                            onClick={replay}
                            title="Viết lại"
                            aria-label="Viết lại thứ tự nét"
                        >
                            <svg
                                width="20"
                                height="20"
                                viewBox="0 0 24 24"
                                fill="none"
                                stroke="currentColor"
                                strokeWidth="2"
                                strokeLinecap="round"
                                strokeLinejoin="round"
                                aria-hidden="true"
                            >
                                <path d="M3 12a9 9 0 1 0 3-6.7" />
                                <path d="M3 3v6h6" />
                            </svg>
                        </button>

                        {/* Giữ nguyên SVG KanjiVG hiện tại ở đây */}
                        <svg
                            ref={svgRef}
                            viewBox="0 0 109 109"
                            className="kanji-stroke-svg"
                            role="img"
                            aria-label={`Thứ tự viết nét chữ ${literal}`}
                        >
                            {strokes.map(stroke => (
                                <path
                                    key={`background-${stroke.id}`}
                                    d={stroke.d}
                                    transform={stroke.transform}
                                    fill="none"
                                    stroke="#d1d5db"
                                    strokeWidth="3"
                                    strokeLinecap="round"
                                    strokeLinejoin="round"
                                />
                            ))}

                            {strokes.map(stroke => (
                                <path
                                    key={`animated-${stroke.id}`}
                                    className="kanji-animated-stroke"
                                    d={stroke.d}
                                    transform={stroke.transform}
                                    fill="none"
                                    stroke="#111827"
                                    strokeWidth="3"
                                    strokeLinecap="round"
                                    strokeLinejoin="round"
                                    strokeDasharray="1000"
                                    strokeDashoffset="1000"
                                />
                            ))}
                        </svg>
                    </div>

                    <p>
                        Nét {Math.min(
                            Math.ceil(progress),
                            strokes.length
                        )} / {strokes.length}
                    </p>


                </>
            )}
        </section>
    )
}

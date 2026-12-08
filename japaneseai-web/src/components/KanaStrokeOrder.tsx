import ActionButton from './ActionButton'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useEffect, useId, useRef, useState } from 'react'
import { getKanaStrokes, type KanaStrokeData } from '../api/kanaStrokeApi'
import LoadingSpinner from './LoadingSpinner'
import './KanaStrokeOrder.css'

function Player({ data }: { data: KanaStrokeData }) {
  useUiLanguage();

  const id = useId().replace(/[^a-zA-Z0-9_-]/g, '')
  const count = data.strokes.length
  const [reducedMotion] = useState(() => window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false)
  const [progress, setProgress] = useState(reducedMotion ? count : 0)
  const [playing, setPlaying] = useState(!reducedMotion)
  const position = useRef(reducedMotion ? count : 0)
  useEffect(() => {
    if (!playing) return
    let frame = 0
    let previous: number | undefined
    const tick = (timestamp: number) => {
      if (previous === undefined) previous = timestamp
      position.current = Math.min(count, position.current + (timestamp - previous) / 1000)
      previous = timestamp
      setProgress(position.current)
      if (position.current >= count) setPlaying(false)
      else frame = requestAnimationFrame(tick)
    }
    frame = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(frame)
  }, [playing, count])
  function move(next: number) { setPlaying(false); position.current = next; setProgress(next) }
  function replay() {
    if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) { move(count); return }
    position.current = 0; setProgress(0); setPlaying(true)
  }
  return <>
    <div className="kana-writing-frame">
      <button className="kana-writing-replay" onClick={replay} aria-label={t("Viết lại thứ tự nét")} title={t("Viết lại")}>
        <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M3 12a9 9 0 1 0 3-6.7" /><path d="M3 3v6h6" /></svg>
      </button>
    <svg className="kana-writing-board" viewBox={data.viewBox} role="img" aria-label={t("Thứ tự viết {0}: {1} nét", [data.symbol, count])}>
      <path className="kana-writing-guide" d="M512 0V1024M0 512H1024M0 0L1024 1024M0 1024L1024 0" />
      <defs>{data.strokes.flatMap((stroke, i) => stroke.segments.map((segment, j) => <clipPath key={`${i}-${j}`} id={`${id}-${i}-${j}`}><path d={segment.outline} /></clipPath>))}</defs>
      {data.strokes.flatMap((stroke, i) => stroke.segments.map((segment, j) => {
        const fraction = Math.min(1, Math.max(0, (progress - i) / 0.82))
        return <g key={`${i}-${j}`}><path className="kana-writing-outline" d={segment.outline} />
          <path className="kana-writing-ink" d={segment.median} clipPath={`url(#${id}-${i}-${j})`} pathLength={3333} strokeDasharray={3337} strokeDashoffset={3339 * (1 - fraction)} /></g>
      }))}
    </svg>
    </div>

  </>
}

function Writing({ symbol }: { symbol: string }) {
  useUiLanguage();

  const [retry, setRetry] = useState(0)
  const [result, setResult] = useState<{ retry: number; data?: KanaStrokeData; error?: string }>({ retry: -1 })
  useEffect(() => {
    const controller = new AbortController()
    void getKanaStrokes(symbol, controller.signal).then(data => {
      if (!controller.signal.aborted) setResult({ retry, data })
    }).catch(error => {
      if (!controller.signal.aborted) setResult({ retry, error: error instanceof Error ? error.message : t('Không tải được cách viết.') })
    })
    return () => controller.abort()
  }, [symbol, retry])
  const pending = result.retry !== retry
  return <section className="kana-writing" aria-label={t("Cách viết {0}", [symbol])} aria-busy={pending}>
    <h3>{t("Cách viết · 書き順")}</h3>
    {pending && <LoadingSpinner label={t("Đang tải nét viết…")} />}
    {!pending && result.error && <div role="alert"><p>{t(result.error)}</p><ActionButton icon="retry" onClick={() => setRetry(value => value + 1)}>{t("Tải lại cách viết")}</ActionButton></div>}
    {!pending && result.data && <Player key={symbol} data={result.data} />}
    <details className="kana-writing-source"><summary>{t("Nguồn nét viết")}</summary><a href="https://github.com/parsimonhi/animCJK" target="_blank" rel="noreferrer">AnimCJK · FM-SH ↗</a><a href="/kana-strokes/LGPL-3.0.txt" target="_blank" rel="noreferrer">LGPL 3.0+</a><a href={`/kana-strokes/original/${symbol.codePointAt(0)}.svg`} target="_blank" rel="noreferrer">{t("SVG nguồn ↗")}</a></details>
  </section>
}

export default function KanaStrokeOrder({ symbol }: { symbol: string }) {
  useUiLanguage();
 return <Writing key={symbol} symbol={symbol} /> }

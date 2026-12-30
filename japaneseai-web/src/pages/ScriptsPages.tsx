import { resolveApiUrl } from '../api/apiConfig'
import ActionButton from '../components/ActionButton'
import ActionIcon from '../components/ActionIcon'
import { SkeletonBoard } from '../components/LoadingSkeleton'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useEffect, useRef, useState } from 'react'
import { Link, Navigate, useParams, useSearchParams } from 'react-router-dom'
import KanjiStudy from '../components/KanjiStudy'
import KanjiWriting from '../components/KanjiWriting'
import WritingPractice from '../components/WritingPractice'
import type { WritingScript } from '../api/writingApi'
import KanaStrokeOrder from '../components/KanaStrokeOrder'
import { kanaPage, type KanaCharacter, type KanaPage } from '../api/scriptsApi'
import './ScriptsPages.css'

const groups = [{ key: 'basic', label: 'Âm cơ bản' }, { key: 'voiced', label: 'Âm đục' }, { key: 'semivoiced', label: 'Âm bán đục' }]
const tabs = ['hiragana', 'katakana', 'kanji']
const label = (value: string) => value[0].toUpperCase() + value.slice(1)

function Speaker({ loading = false }: { loading?: boolean }) {
  return <ActionIcon name={loading ? 'spinner' : 'speaker'} size={18} className={loading ? 'is-spinning' : ''} />
}

function KanaChart({ data, writing, initialSymbol }: { data: KanaPage; writing: boolean; initialSymbol?:string|null }) {
  useUiLanguage();

  const [group, setGroup] = useState(data.items.find(item=>item.symbol===initialSymbol)?.group??'basic')
  const [romaji, setRomaji] = useState(true)
  const [selected, setSelected] = useState<KanaCharacter | undefined>(data.items.find(item=>item.symbol===initialSymbol))
  const [playing, setPlaying] = useState<string | null>(null)
  const [loading, setLoading] = useState<string | null>(null)
  const [error, setError] = useState('')
  const playerRef = useRef<HTMLAudioElement>(null)
  const requestRef = useRef(0)
  useEffect(() => { const player = playerRef.current; const pending = requestRef; return () => { pending.current++; player?.pause() } }, [])
  const items = data.items.filter(item => item.group === group)
  const rows = [...new Set(items.map(item => item.rowOrder))]
  function stop() { requestRef.current++; playerRef.current?.pause(); playerRef.current?.removeAttribute('src'); playerRef.current?.load(); setPlaying(null); setLoading(null); setError('') }
  async function play(item: KanaCharacter) {
    stop(); setSelected(item)
    const player = playerRef.current
    if (!player) return
    if (!item.audio) { player.removeAttribute('src'); player.load(); return }
    const request = requestRef.current
    player.dataset.soundKey = String(item.id)
    player.src = resolveApiUrl(item.audio.url)
    setLoading(String(item.id))
    try {
      await player.play()
      if (request === requestRef.current) { setLoading(null); setPlaying(String(item.id)) }
    } catch {
      if (request === requestRef.current) { setLoading(null); setError(t('Chưa phát được audio. Hãy nhấn Nghe để thử lại.')) }
    }
  }
  function changeGroup(next: string) { stop(); setGroup(next); setSelected(undefined); if (playerRef.current) { playerRef.current.removeAttribute('src'); playerRef.current.load() } }
  if (!data.items.length) return <p className="scripts-feedback">{t("Bảng chữ đang được chuẩn bị. Hãy tải lại sau.")}</p>
  return <>
    {data.items.some(item => !item.audio) && <p className="kana-coverage">{data.items.filter(item => item.audio).length}/{data.items.length} {t("âm đã có bản thu. Audio đang được bổ sung; tải lại trang để cập nhật.")}</p>}
    <div className="kana-controls"><nav aria-label={t("Nhóm âm")}>{groups.map(g => <button key={g.key} aria-pressed={g.key === group} onClick={() => changeGroup(g.key)}>{t(g.label)}<span>{data.items.filter(item => item.group === g.key).length}</span></button>)}</nav>
      <ActionButton icon={romaji?'eyeOff':'eye'} className="kana-romaji-toggle" aria-pressed={romaji} onClick={() => setRomaji(value => !value)}>{romaji ? t('Ẩn romaji') : t('Hiện romaji')}</ActionButton></div>
    <div className={`kana-study-layout${writing?' is-writing':''}`}><section className="kana-board" aria-label={t("Bảng {0}", [label(data.script)])}>
      <div className="kana-column-headings">{['a', 'i', 'u', 'e', 'o'].map(vowel => <span key={vowel}>{vowel}</span>)}</div>
      {rows.map(row => <div className="kana-row" key={row}>{[0, 1, 2, 3, 4].map(column => {
        const item = items.find(item => item.rowOrder === row && item.column === column)
        const isLoading = loading === String(item?.id)
        return item ? <div key={column} className="kana-cell"><button className={`kana-tile${selected?.id === item.id ? ' is-selected' : ''}${playing === String(item.id) ? ' is-playing' : ''}`}
          aria-label={`${item.symbol} · ${item.romaji} · ${t('Xem chữ')}`} aria-pressed={selected?.id === item.id} onClick={() => {stop();setSelected(item)}}>
          <span className="kana-symbol" lang="ja">{item.symbol}</span>{romaji && <span className="kana-romaji">{item.romaji}</span>}
        </button>{!writing&&item.audio&&<button type="button" className="kana-tile-listen" aria-label={t('Nghe âm {0}',[item.symbol])} aria-busy={isLoading} disabled={isLoading} onClick={()=>void play(item)}><Speaker loading={isLoading}/></button>}</div> : <span key={column} className="kana-empty" aria-hidden="true" />
      })}</div>)}
    </section>
    <aside className="kana-detail" aria-label={t("Chữ đang học")}><p hidden={!!selected} className="kana-selection-prompt">{t("Chọn một chữ để bắt đầu học hoặc luyện viết.")}</p>
      {writing && selected ? <WritingPractice key={selected.symbol} script={data.script as WritingScript} symbol={selected.symbol} onNext={()=>{const index=items.findIndex(item=>item.id===selected.id);stop();setSelected(items[(index+1)%items.length])}}/> : <>
      {selected && <><span className="kana-detail-eyebrow">{label(data.script)} · {t(groups.find(g => g.key === selected.group)?.label ?? '')}</span>
        <div className="kana-detail-symbol" lang="ja">{selected.symbol}</div><h2>{selected.romaji}</h2>
        <button className="kana-play" aria-label={t("Nghe phát âm")} title={t("Nghe phát âm")} aria-busy={loading === String(selected.id)} disabled={!selected.audio || loading === String(selected.id)} onClick={() => void play(selected)}><Speaker loading={loading === String(selected.id)} /></button>
        {!selected.audio && <p className="kana-note">{t("Bản thu cho âm này đang được bổ sung.")}</p>}
      </>}
      <audio ref={playerRef} hidden preload="none"
        onPlaying={event => { setLoading(null); setPlaying(event.currentTarget.dataset.soundKey ?? null) }}
        onPause={() => setPlaying(null)} onEnded={() => setPlaying(null)}
        onError={() => { setLoading(null); setPlaying(null); setError(t('Audio chưa khả dụng. Hãy thử lại sau.')) }} />
      {error && <p className="kana-audio-error" role="alert">{t(error)}</p>}
      {selected && <KanaStrokeOrder symbol={selected.symbol} />}
      {selected?.note && <p className="kana-note">{selected.note}</p>}
      {selected?.audio && <details className="kana-audio-credit"><summary>{t("Nguồn audio")}</summary><p>{selected.audio.author}</p><a href={selected.audio.sourceUrl} target="_blank" rel="noreferrer">{selected.audio.sourceUrl.startsWith('https://github.com/Kuuuube/kana-quiz-sounds/')?'Kana Quiz Sounds · Folder 2 ↗':'Wikimedia Commons ↗'}</a><a href={selected.audio.licenseUrl} target="_blank" rel="noreferrer">{selected.audio.license}</a></details>}
    </>}
    </aside></div>
    <section className="kana-next-lesson"><h2>{t("Tiếp theo: âm ghép và nhịp đọc")}</h2><p>{t("きゃ・しゅ・ちょ, chữ nhỏ っ・ッ và dấu kéo dài ー sẽ có bài riêng, kèm từ minh họa. Không đọc từng chữ rời để thay cho âm ghép.")}</p></section>
  </>
}

export default function ScriptsPage() {
  useUiLanguage();

  const { script = 'hiragana' } = useParams()
  const [retry, setRetry] = useState(0)
  const [params,setParams]=useSearchParams()
  const writing=params.get('practice')==='1'
  function setWriting(value:boolean){const next=new URLSearchParams(params);if(value)next.set('practice','1');else next.delete('practice');setParams(next,{replace:true})}
  const [kanji,setKanji]=useState(params.get('symbol')||'')
  const key = `${script}:${retry}`
  const [result, setResult] = useState<{ key: string; data?: KanaPage; error?: string }>({ key: '' })
  useEffect(() => {
    if (script !== 'hiragana' && script !== 'katakana') return
    const controller = new AbortController()
    void kanaPage(script, controller.signal).then(data => { if (!controller.signal.aborted) setResult({ key, data }) })
      .catch(error => { if (!controller.signal.aborted) setResult({ key, error: error instanceof Error ? error.message : t('Không tải được bảng chữ.') }) })
    return () => controller.abort()
  }, [script, key])
  if (!tabs.includes(script)) return <Navigate to="/scripts/hiragana" replace />
  const loading = result.key !== key
  return <main id="main-content" className={`container scripts-page scripts-page--${script}`} tabIndex={-1}>
    <header className="scripts-intro"><span>{t("JAPANESE SCRIPTS")}</span><h1>{label(script)}</h1><p>{script === 'kanji' ? t('Khám phá chữ Hán trong tiếng Nhật.') : t('Chọn chữ để học, nhấn biểu tượng loa để nghe phát âm.')}</p></header>
    <nav className="scripts-tabs" aria-label={t("Hệ chữ")}>{tabs.map(tab => <Link key={tab} to={`/scripts/${tab}`} aria-current={script === tab ? 'page' : undefined}>{label(tab)}</Link>)}</nav>
    <div className="scripts-practice-modes" aria-label={t('Chế độ học chữ')}><ActionButton icon="book" aria-pressed={!writing} onClick={()=>setWriting(false)}>{t('Học')}</ActionButton><ActionButton icon="brush" aria-pressed={writing} onClick={()=>setWriting(true)}>{t('Luyện viết')}</ActionButton></div>
    {script === 'kanji' ? writing ? <KanjiWriting selected={kanji} onSelect={setKanji}/> : <KanjiStudy /> : <>
      {loading && <SkeletonBoard label={t("Đang tải bảng chữ…")} />}
      {!loading && result.error && <div className="scripts-feedback" role="alert"><p>{t(result.error)}</p><ActionButton icon="retry" onClick={() => setRetry(value => value + 1)}>{t("Thử lại")}</ActionButton></div>}
      {!loading && result.data && <KanaChart key={script} data={result.data} writing={writing} initialSymbol={params.get('symbol')} />}
    </>}
  </main>
}

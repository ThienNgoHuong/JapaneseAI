import ActionButton, { ActionLink } from '../components/ActionButton'
import ActionIcon from '../components/ActionIcon'
import { ReviewDeckSummary } from './LearningPages'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useEffect, useRef, useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import DeckEditor from '../components/FlashcardDeckEditor'
import { deckCards, deleteCard, deleteDeck, listDecks, sourceLink, type CardPage, type Deck, type Flashcard } from '../api/flashcardsApi'
import { decksChanged, FlashcardButton, flashcardsChanged } from '../components/FlashcardComposer'
import LoadingSpinner from '../components/LoadingSpinner'
import { SkeletonCardGrid, SkeletonDetail, SkeletonRows } from '../components/LoadingSkeleton'
import FlashcardModal from '../components/FlashcardModal'
import '../components/Flashcards.css'

function useRefresh() {
  const [revision, setRevision] = useState(0)
  useEffect(() => {
    const change = () => setRevision(x => x + 1)
    window.addEventListener('flashcards-changed', change)
    window.addEventListener('decks-changed', change)
    return () => {
      window.removeEventListener('flashcards-changed', change)
      window.removeEventListener('decks-changed', change)
    }
  }, [])
  return [revision, () => setRevision(x => x + 1)] as const
}

export function FlashcardDecksPage() {
  useUiLanguage();

  const [revision, refresh] = useRefresh(); const [result, setResult] = useState<{ revision: number; items?: Deck[]; error?: string }>({ revision: -1 })
  const [editor, setEditor] = useState<Deck | 'new' | null>(null); const [remove, setRemove] = useState<string | null>(null); const [busy, setBusy] = useState(false); const [error, setError] = useState('')
  useEffect(() => { const controller = new AbortController(); void listDecks(controller.signal).then(items => { if (!controller.signal.aborted) setResult({ revision, items }) }).catch(e => { if (!controller.signal.aborted) setResult({ revision, error: e.message }) }); return () => controller.abort() }, [revision])
  async function erase(deck: Deck) { if (busy) return; setBusy(true); setError(''); try { await deleteDeck(deck); setRemove(null); decksChanged(); flashcardsChanged() } catch (e) { setError(e instanceof Error ? e.message : t('Không xóa được bộ thẻ.')) } finally { setBusy(false) } }
  const loading = result.revision !== revision
  return <main id="main-content" className="container fc-page" tabIndex={-1} aria-busy={loading}>
    <header className="fc-page-heading"><div><span className="fc-eyebrow">{t("単語帳 · Góc ghi nhớ")}</span><h1>{t("Flashcards của tôi")}</h1><p>{t("Lưu từ mới, câu hay và mẫu ngữ pháp theo cách của bạn.")}</p></div><ActionButton icon="plus" className="fc-primary btn btn--primary" onClick={() => setEditor('new')}>{t("Tạo bộ thẻ")}</ActionButton></header>
    <ReviewDeckSummary /><p className="fc-profile-note">{t("Bộ thẻ riêng của tài khoản bạn · Nội dung được lưu để tiếp tục học trên các thiết bị.")}</p>
    {loading && <SkeletonCardGrid columns={3} count={3} label={t("Đang tải bộ thẻ…")} />}{!loading && result.error && <div className="fc-feedback" role="alert"><p>{t(result.error)}</p><ActionButton icon="retry" onClick={refresh}>{t("Tải lại bộ thẻ")}</ActionButton></div>}{error && <p className="fc-error" role="alert">{t(error)}</p>}
    {!loading && result.items?.length === 0 && <section className="fc-empty"><img src="/study-neko.svg" alt="" width="200" height="150" /><h2>{t("Bộ thẻ đầu tiên của bạn")}</h2><p>{t("Tạo bộ thẻ riêng, tự viết nội dung hoặc thêm từ trang đang học.")}</p><ActionButton icon="plus" className="fc-secondary btn btn--secondary" onClick={() => setEditor('new')}>{t("Tạo bộ thẻ đầu tiên")}</ActionButton></section>}
    {!loading && result.items && result.items.length > 0 && <div className="fc-deck-grid">{result.items.map((deck, index) => <article className="fc-deck-tile" key={deck.id}><Link className="fc-deck-link card" to={`/flashcards/${deck.id}`}><div className="fc-deck-top"><span className="fc-book-mark" aria-hidden="true">帳</span><span>{String(index + 1).padStart(2, '0')}</span></div><h2>{deck.name}</h2><p>{deck.description || t('Từ và câu bạn muốn ghi nhớ.')}</p><div className="fc-deck-count"><span>{deck.cardCount} {t("thẻ")}</span><span aria-hidden="true">{t("Mở bộ thẻ ↗")}</span></div></Link><div className="fc-deck-actions"><ActionLink icon="play" to={`/flashcards/${deck.id}/study`}>{t("Học bộ thẻ")}</ActionLink><ActionButton icon="edit" onClick={() => setEditor(deck)}>{t("Sửa")}</ActionButton><ActionButton icon="trash" className="fc-text-danger" onClick={() => setRemove(deck.id)}>{t("Xóa")}</ActionButton></div>{remove === deck.id && <FlashcardModal title={t("Xóa bộ thẻ?")} alert busy={busy} onClose={() => setRemove(null)}><div className="fc-modal-body"><p>{t("Xóa “")}{deck.name}{t("” và")} {deck.cardCount} {t("thẻ? Thao tác này không thể hoàn tác.")}</p>{error && <p role="alert" className="fc-error">{t(error)}</p>}</div><footer className="fc-modal-actions"><ActionButton icon="close" className="fc-secondary" disabled={busy} onClick={() => setRemove(null)}>{t("Giữ lại")}</ActionButton><ActionButton icon="trash" pending={busy} className="fc-primary" disabled={busy} onClick={() => void erase(deck)}>{busy ? t('Đang xóa…') : t('Xóa bộ này')}</ActionButton></footer></FlashcardModal>}</article>)}</div>}
    {editor && <DeckEditor deck={editor === 'new' ? undefined : editor} close={() => setEditor(null)} />}
  </main>
}

export function FlashcardDeckPage() {
  useUiLanguage();
  const { id = '' } = useParams(); const [params, setParams] = useSearchParams(); const query = (params.get('q') ?? '').slice(0, 100); return <DeckContent key={`${id}:${query}`} id={id} query={query} search={q => setParams(q ? { q } : {})} />
}

function DeckContent({ id, query, search }: { id: string; query: string; search: (q: string) => void }) {
  useUiLanguage();

  const [offset, setOffset] = useState(0); const [revision, setRevision] = useState(0); const [term, setTerm] = useState(query)
  const [result, setResult] = useState<{ key: string; data?: CardPage; error?: string }>({ key: '' }); const key = `${offset}:${revision}`
  const [remove, setRemove] = useState<string | null>(null); const [busy, setBusy] = useState(false); const [actionError, setActionError] = useState(''); const [editing, setEditing] = useState(false)
  const [preview, setPreview] = useState<Flashcard | null>(null)
  useEffect(() => { const changed = () => { setOffset(0); setRevision(x => x + 1) }; window.addEventListener('flashcards-changed', changed); return () => window.removeEventListener('flashcards-changed', changed) }, [])
  useEffect(() => { const controller = new AbortController(); void deckCards(id, offset, query, controller.signal).then(data => { if (!controller.signal.aborted) setResult(previous => ({ key, data: { ...data, items: offset ? [...(previous.data?.items ?? []), ...data.items] : data.items } })) }).catch(e => { if (!controller.signal.aborted) setResult(previous => ({ ...previous, key, error: e.message })) }); return () => controller.abort() }, [id, offset, query, key])
  async function erase(card: Flashcard) { if (busy) return; setBusy(true); setActionError(''); try { await deleteCard(card); setRemove(null); flashcardsChanged() } catch (e) { setActionError(e instanceof Error ? e.message : t('Không xóa được thẻ.')) } finally { setBusy(false) } }
  const data = result.data; const loading = result.key !== key
  return <main id="main-content" className="container fc-page" tabIndex={-1} aria-busy={loading}>
    <ActionLink icon="back" className="fc-back" to="/flashcards">{t("Bộ thẻ của tôi")}</ActionLink>
    <ReviewDeckSummary deckId={id} />
    {data && <><header className="fc-page-heading"><div><span className="fc-eyebrow">{t("Bộ thẻ riêng ·")} {data.deck.cardCount} {t("thẻ")}</span><h1>{data.deck.name}</h1>{data.deck.description && <p>{data.deck.description}</p>}</div><div className="fc-heading-actions"><ActionButton icon="edit" className="fc-secondary" onClick={() => setEditing(true)}>{t("Sửa bộ thẻ")}</ActionButton><FlashcardButton deckId={id} draft={{ front: '', back: '', sourceKind: 'manual' }} /></div></header><div className="fc-deck-tools"><form onSubmit={event => { event.preventDefault(); search(term.trim()) }}><label className="fc-sr-only" htmlFor="fc-card-search">{t("Tìm thẻ trong bộ")}</label><input id="fc-card-search" value={term} maxLength={100} onChange={event => setTerm(event.target.value)} placeholder={t("Tìm từ, nghĩa hoặc cách đọc…")} /><ActionButton icon="search" className="fc-secondary" type="submit">{t("Tìm thẻ")}</ActionButton></form>{data.deck.cardCount > 0 && <ActionLink icon="play" className="fc-study-link" to={`/flashcards/${id}/study`}>{t("Học bộ thẻ")}</ActionLink>}</div></>}
    {loading && (data ? <LoadingSpinner variant="section" label={t("Đang tải thẻ…")} /> : <SkeletonRows rows={4} label={t("Đang tải thẻ…")} />)}{result.error && <div className="fc-feedback" role="alert"><p>{t(result.error)}</p><ActionButton icon="retry" onClick={() => setRevision(x => x + 1)}>{t("Tải lại thẻ")}</ActionButton></div>}{actionError && <p role="alert" className="fc-error">{t(actionError)}</p>}
    {data && data.items.length === 0 && !loading && <section className="fc-empty"><span className="fc-empty-glyph" lang="ja">言</span><h2>{query ? t('Chưa tìm thấy thẻ phù hợp') : t('Bộ thẻ chưa có nội dung')}</h2><p>{query ? t('Thử một từ khóa khác.') : t('Tạo thẻ riêng hoặc thêm từ trang từ vựng, Kanji, ngữ pháp và bài đọc.')}</p><FlashcardButton deckId={id} draft={{ front: '', back: '', sourceKind: 'manual' }} /></section>}
    {data && data.items.length > 0 && <div className="fc-card-list">{data.items.map(card => <article className="fc-saved-card" key={card.id}><div className="fc-card-copy"><span className="fc-card-kind">{{ manual: t('Tự tạo'), vocabulary: t('Từ vựng'), kanji: 'Kanji', grammar: t('Ngữ pháp'), reading: t('Bài đọc') }[card.sourceKind]}</span><h2 lang="ja">{card.front}</h2>{card.reading && <p lang="ja" className="fc-card-reading">{card.reading}</p>}<p className="fc-card-answer">{card.back}</p>{sourceLink(card) && <ActionLink icon="external" className="fc-source-link" to={sourceLink(card)!}>{t("Mở nguồn")}</ActionLink>}</div><div className="fc-card-actions"><ActionButton icon="eye" onClick={() => setPreview(card)}>{t("Xem thẻ")}</ActionButton><FlashcardButton draft={card} card={card}>{t("Sửa thẻ")}</FlashcardButton><ActionButton icon="trash" className="fc-text-danger" onClick={() => setRemove(card.id)}>{t("Xóa thẻ")}</ActionButton></div>{remove === card.id && <FlashcardModal title={t("Xóa thẻ?")} alert busy={busy} onClose={() => setRemove(null)}><div className="fc-modal-body"><p>{t("Xóa thẻ “")}{card.front}{t("”? Thao tác này không thể hoàn tác.")}</p>{actionError && <p role="alert" className="fc-error">{t(actionError)}</p>}</div><footer className="fc-modal-actions"><ActionButton icon="close" className="fc-secondary" disabled={busy} onClick={() => setRemove(null)}>{t("Giữ lại")}</ActionButton><ActionButton icon="trash" pending={busy} className="fc-primary" disabled={busy} onClick={() => void erase(card)}>{busy ? t('Đang xóa…') : t('Xóa thẻ này')}</ActionButton></footer></FlashcardModal>}</article>)}</div>}
    {data?.hasMore && !loading && !result.error && <ActionButton icon="next" className="fc-load-more" onClick={() => setOffset(data.items.length)}>{t("Xem thêm thẻ")}</ActionButton>}
    {preview && <FlashcardModal title={t("Chi tiết flashcard")} onClose={() => setPreview(null)}><div className="fc-modal-body fc-preview"><span className="fc-eyebrow">{t("Mặt trước")}</span><h3 lang="ja">{preview.front}</h3>{preview.reading && <p lang="ja">{preview.reading}</p>}<span className="fc-eyebrow">{t("Mặt sau")}</span><p>{preview.back}</p>{preview.example && <><h3>{t("Ví dụ / ngữ cảnh")}</h3><p lang="ja">{preview.example}</p></>}{preview.notes && <><h3>{t("Ghi chú")}</h3><p>{preview.notes}</p></>}</div><footer className="fc-modal-actions"><ActionButton icon="close" className="fc-secondary" onClick={() => setPreview(null)}>{t("Đóng")}</ActionButton></footer></FlashcardModal>}
    {editing && data && <DeckEditor deck={data.deck} close={() => setEditing(false)} onSaved={updated => setResult(prev => prev.data ? { ...prev, data: { ...prev.data, deck: updated } } : prev)} />}
  </main>
}

export function FlashcardStudyPage() {
  useUiLanguage();
  const { id = '' } = useParams(); return <Study key={id} id={id} />
}

function Study({ id }: { id: string }) {
  useUiLanguage();

  const [data, setData] = useState<CardPage | null>(null); const [error, setError] = useState(''); const [retry, setRetry] = useState(0)
  const [index, setIndex] = useState(0); const [flipped, setFlipped] = useState(false); const [complete, setComplete] = useState(false); const [loadingNext, setLoadingNext] = useState(false)
  const [seen, setSeen] = useState<Set<string>>(new Set()); const lock = useRef(false)
  const nextController = useRef<AbortController | null>(null)
  useEffect(() => {
    const controller = new AbortController()
    void deckCards(id, 0, '', controller.signal).then(rows => { if (!controller.signal.aborted) { setData(rows); setError('') } }).catch(e => { if (!controller.signal.aborted) setError(e.message) })
    return () => { controller.abort(); nextController.current?.abort() }
  }, [id, retry])
  async function next() {
    if (!data || !flipped || lock.current) return
    lock.current = true; setError(''); setSeen(previous => new Set([...previous, data.items[index].id]))
    try {
      if (index + 1 < data.items.length) { setIndex(x => x + 1); setFlipped(false) }
      else if (data.hasMore) {
        nextController.current?.abort()
        const controller = new AbortController()
        nextController.current = controller
        setLoadingNext(true)
        const page = await deckCards(id, data.items.length, '', controller.signal)
        if (controller.signal.aborted) return
        setData({ ...page, items: [...data.items, ...page.items] })
        if (page.items.length) { setIndex(x => x + 1); setFlipped(false) } else setComplete(true)
      }
      else setComplete(true)
    } catch (e) { if (!nextController.current?.signal.aborted) setError(e instanceof Error ? e.message : t('Không tải được thẻ tiếp theo.')) }
    finally { lock.current = false; setLoadingNext(false) }
  }
  const card = data?.items[index]
  return <main id="main-content" className="container fc-page fc-study" tabIndex={-1}><ActionLink icon="back" className="fc-back" to={`/flashcards/${id}`}>{t("Quay lại bộ thẻ")}</ActionLink>
    {data && <header className="fc-study-heading"><span className="fc-eyebrow">{t("記憶 · Học flashcard")}</span><h1>{data.deck.name}</h1>{card && !complete && <p>{t("Thẻ")} {index + 1} / {data.total}<span>{t("Nhấn vào thẻ để lật")}</span></p>}</header>}
    {!data && !error && <SkeletonDetail label={t("Đang chuẩn bị thẻ…")} />}{error && <div role="alert" className="fc-feedback"><p>{t(error)}</p><ActionButton icon="retry" onClick={() => data ? void next() : setRetry(x => x + 1)}>{t("Thử lại")}</ActionButton></div>}
    {data && !data.items.length && <section className="fc-empty"><h2>{t("Bộ thẻ chưa có nội dung")}</h2><ActionLink icon="plus" to={`/flashcards/${id}`}>{t("Thêm thẻ để bắt đầu")}</ActionLink></section>}
    {card && !complete && <><button key={card.id} className={`fc-study-card fc-flip-card${flipped ? ' is-flipped' : ''}`} onClick={() => setFlipped(x => !x)} aria-label={flipped ? t('Xem mặt trước') : t('Hiện đáp án')} aria-pressed={flipped}><span className="fc-flip-inner"><span className="fc-flip-face fc-flip-front" aria-hidden={flipped}><span className="fc-study-side">{t("Mặt trước")}</span><span className="fc-study-main" lang="ja">{card.front}</span></span><span className="fc-flip-face fc-flip-back" aria-hidden={!flipped}><span className="fc-study-side">{t("Mặt sau")}</span><span className="fc-study-main">{card.back}</span>{card.reading && <span className="fc-study-reading" lang="ja">{card.reading}</span>}</span></span></button>{flipped && (card.example || card.notes) && <div className="fc-study-extra">{card.example && <div><h2>{t("Ví dụ / ngữ cảnh")}</h2><p lang="ja">{card.example}</p></div>}{card.notes && <div><h2>{t("Ghi chú")}</h2><p>{card.notes}</p></div>}</div>}<div className="fc-study-controls"><ActionButton icon="back" className="fc-secondary" disabled={index === 0 || loadingNext} onClick={() => { setIndex(x => x - 1); setFlipped(false) }}>{t("Thẻ trước")}</ActionButton>{!flipped ? <ActionButton icon="eye" className="fc-primary btn btn--primary" onClick={() => setFlipped(true)}>{t("Hiện đáp án")}</ActionButton> : <ActionButton icon="next" pending={loadingNext} className="fc-primary btn btn--primary" disabled={loadingNext} onClick={() => void next()}>{loadingNext ? t('Đang tải…') : index === data!.total - 1 ? t('Hoàn thành') : t('Thẻ tiếp theo')}</ActionButton>}</div></>}
    {complete && <section className="fc-complete"><span className="fc-complete-mark" aria-hidden="true"><ActionIcon name="check" size={28} /></span><h2>{t("Đã học hết lượt này")}</h2><p>{t("Bạn đã xem đáp án của")} {seen.size} {t("thẻ.")}</p><div><ActionButton icon="retry" className="fc-primary" onClick={() => { setIndex(0); setFlipped(false); setComplete(false); setSeen(new Set()) }}>{t("Học lại bộ thẻ")}</ActionButton><ActionLink icon="back" to={`/flashcards/${id}`}>{t("Quay lại bộ thẻ")}</ActionLink></div></section>}
  </main>
}

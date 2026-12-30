import ActionButton from '../components/ActionButton'
import FilterSelect from '../components/FilterSelect'
import { SkeletonRows } from '../components/LoadingSkeleton'
import { translate as t, useUiLanguage } from '../i18n/language'
import { secureFetch } from '../api/authApi'
import { useEffect, useState, type FormEvent } from 'react'
import './KanjiReviewAdminPage.css'

const endpoint = '/api/admin/kanji-reviews'

type QueueItem = { id: number; literal: string; aiQualityStatus: string }
type QueuePage = { items: QueueItem[]; nextAfterKanjiId: number | null }
type Review = {
  kanjiId: number
  literal: string
  englishMeanings: string[]
  vietnameseMeanings: string[]
  sourceHash: string
  canSave?: boolean
  evidence: { ReviewReason?: string; SuggestedMeanings?: string[]; QualityWarnings?: string[] }
}

export default function KanjiReviewAdminPage() {
  useUiLanguage();

  const [page, setPage] = useState<QueuePage>()
  const [queueAttempt, setQueueAttempt] = useState(0)
  const [queueLoading, setQueueLoading] = useState(true)
  const [detailLoading, setDetailLoading] = useState(false)
  const [cursor, setCursor] = useState(0)
  const [needsReviewOnly, setNeedsReviewOnly] = useState(false)
  const [selected, setSelected] = useState<number | 'sample'>()
  const [review, setReview] = useState<Review>()
  const [access, setAccess] = useState<number>()
  const [notice, setNotice] = useState('')
  const [decision, setDecision] = useState('')
  const [submitting, setSubmitting] = useState(false)
  const [previewBody, setPreviewBody] = useState('')
  const [reviewerName, setReviewerName] = useState('')

  useEffect(() => {
    const request = new AbortController()
    setQueueLoading(true)
    secureFetch(`${endpoint}?afterKanjiId=${cursor}&needsReviewOnly=${needsReviewOnly}`, { signal: request.signal })
      .then(async response => {
        if (request.signal.aborted) return
        setAccess(response.status)
        if (response.ok) {
          const next: QueuePage = await response.json()
          if (!request.signal.aborted) setPage(next)
        } else if (response.status === 403) {
          setNotice(t('Bạn không có quyền thực hiện thao tác này.'))
        } else if (response.status !== 404) {
          setNotice(t('Không tải được hàng chờ.'))
        }
      })
      .catch(() => {
        if (!request.signal.aborted) setNotice(t('Không kết nối được API.'))
      })
      .finally(() => {
        if (!request.signal.aborted) setQueueLoading(false)
      })
    return () => request.abort()
  }, [cursor, needsReviewOnly, queueAttempt])

  useEffect(() => {
    if (!selected) { setDetailLoading(false); return }
    const request = new AbortController()
    setDetailLoading(true)
    secureFetch(`${endpoint}/${selected}`, { signal: request.signal })
      .then(async response => {
        if (!response.ok) throw new Error()
        const detail: Review = await response.json()
        if (!request.signal.aborted) setReview(detail)
      })
      .catch(() => {
        if (!request.signal.aborted) setNotice(t('Không tải được hồ sơ. Hãy tải lại hàng chờ.'))
      })
      .finally(() => {
        if (!request.signal.aborted) setDetailLoading(false)
      })
    return () => request.abort()
  }, [selected])

  function changePage(next: number) {
    setSelected(undefined)
    setReview(undefined)
    setDecision('')
    setPreviewBody('')
    setNotice('')
    setCursor(next)
  }

  async function preview(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!review) return
    const form = new FormData(event.currentTarget)
    const isSample = selected === 'sample'
    setPreviewBody('')
    setSubmitting(true)
    setNotice('')
    try {
      const reviewDecision = {
        kanjiId: review.kanjiId,
        kanji: review.literal,
        sourceHash: review.sourceHash,
        decision,
        reviewerNote: String(form.get('note') ?? ''),
        correctedMeanings: String(form.get('meanings') ?? '').split('\n').map(value => value.trim()).filter(Boolean),
        decidedAtUtc: new Date().toISOString(),
      }
      const body = isSample ? reviewDecision : { decision: reviewDecision }
      const serialized = JSON.stringify(body)
      const response = await secureFetch(`${endpoint}/${selected}/preview`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: serialized,
      })
      const result = await response.json().catch(() => null)
      if (response.ok && result?.isAccepted && review.canSave) setPreviewBody(serialized)
      setNotice(response.ok && result?.isAccepted
        ? t('Quyết định hợp lệ ở chế độ xem trước.')
        : result?.errors?.join(' ') || t('Không thể xem trước quyết định. Hãy tải lại hồ sơ.'))
    } catch {
      setNotice(t('Không kết nối được API để xem trước quyết định.'))
    } finally {
      setSubmitting(false)
    }
  }

  async function saveDecision(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!review?.canSave || !previewBody || !reviewerName.trim()) return
    setSubmitting(true)
    setNotice('')
    try {
      const response = await secureFetch(`${endpoint}/${review.kanjiId}/decision`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ ...JSON.parse(previewBody), reviewerName }),
      })
      const result = await response.json().catch(() => null)
      if (!response.ok || !result?.databaseWritten) {
        setNotice(result?.errors?.join(' ') || t('Không thể xác nhận đã lưu. Hãy tải lại hàng chờ.'))
        return
      }
      setPage(current => current && { ...current, items: current.items.filter(item => item.id !== review.kanjiId) })
      setSelected(undefined)
      setReview(undefined)
      setDecision('')
      setNotice(t('Đã lưu quyết định vào database test.'))
    } catch {
      setNotice(t('Mất kết nối khi lưu. Hãy tải lại hàng chờ để kiểm tra trạng thái.'))
    } finally {
      setPreviewBody('')
      setSubmitting(false)
    }
  }

  function selectReview(next: number | 'sample') {
    setNotice('')
    setDecision('')
    setPreviewBody('')
    setReview(undefined)
    setSelected(next)
  }

  return (
    <main className="review-admin" id="main-content">
      <header className="review-admin-heading">
        <h1>{t("Duyệt bản dịch Kanji")}</h1>
        <p>{t("Đối chiếu nghĩa tiếng Anh, bản dịch tiếng Việt và nhận xét AI trước khi quyết định.")}</p>
      </header>
      {access === 404 && <p className="review-admin-notice">{t("Trang thử nghiệm chỉ có khi chạy API ở chế độ Development trên máy local.")}</p>}
      {access === 403 && <p className="review-admin-notice" role="alert">{t("Bạn không có quyền thực hiện thao tác này.")}</p>}
      {access !== 404 && access !== 403 && <div className="review-admin-grid">
        <section className="review-admin-card review-admin-queue" aria-labelledby="review-queue-title" aria-busy={queueLoading}>
          <h2 id="review-queue-title">{t("Hàng chờ duyệt")}</h2>
          <label className="review-admin-filter"><input type="checkbox" checked={needsReviewOnly} disabled={submitting || queueLoading}
            onChange={event => {
              setNeedsReviewOnly(event.target.checked)
              setPage(undefined)
              changePage(0)
            }} /><span>{t("Chỉ hiện Kanji cần xem lại")}</span></label>
          {queueLoading && <SkeletonRows rows={4} compact label={t("Đang tải hàng chờ…")} />}
          {notice && !page && !queueLoading && <div className="review-admin-recovery" role="alert"><p>{t(notice)}</p><ActionButton icon="retry" type="button" disabled={submitting} onClick={() => { setNotice(''); setAccess(undefined); setPage(undefined); setQueueAttempt(value => value + 1) }}>{t('Thử lại')}</ActionButton></div>}
          {!queueLoading && <ul className="review-admin-list">
            {page?.items.map(item => (
              <li key={item.id}>
                <button className="review-admin-item" type="button" aria-pressed={selected === item.id}
                  disabled={submitting} onClick={() => { if (selected !== item.id) selectReview(item.id) }}>
                  <span className="review-admin-glyph" lang="ja">{item.literal}</span>
                  <span>
                    <span className={item.aiQualityStatus === 'NeedsReview' ? 'review-admin-flag' : ''}>
                      {item.aiQualityStatus === 'NeedsReview' ? t('AI đề nghị xem lại') : t('AI đánh giá đạt')}
                    </span>
                    <small>ID {item.id}</small>
                  </span>
                </button>
              </li>
            ))}
          </ul>}
          {!queueLoading && page?.items.length === 0 && <p className="review-admin-muted">{t("Chưa có hồ sơ trong hàng chờ này.")}</p>}
          <div className="review-admin-queue-actions">
            {cursor > 0 && <ActionButton icon="home" type="button" disabled={submitting || queueLoading} onClick={() => changePage(0)}>{t("Trang đầu")}</ActionButton>}
            {page && page.nextAfterKanjiId !== null &&
              <ActionButton icon="next" type="button" disabled={submitting || queueLoading} onClick={() => changePage(page.nextAfterKanjiId!)}>{t("Trang tiếp")}</ActionButton>}
          </div>
          <button className="review-admin-sample" type="button" aria-pressed={selected === 'sample'}
            disabled={submitting} onClick={() => { if (selected !== 'sample') selectReview('sample') }}>{t("Thử Kanji mẫu 亜")} </button>
        </section>
        {review ? <section className="review-admin-card review-admin-detail" aria-label={t("Hồ sơ bản dịch")}>
          <header className="review-admin-detail-heading">
            <h2 className="review-admin-glyph" lang="ja">{review.literal}</h2>
            <div>
              <strong>{selected === 'sample' ? t('Hồ sơ mẫu') : `Kanji ID ${review.kanjiId}`}</strong>
              <p className="review-admin-muted">{selected === 'sample' ? t('Xem trước quyết định') : review.canSave ? t('Có thể lưu vào database test') : t('Chế độ xem trước')}</p>
            </div>
          </header>
          <div className="review-admin-meanings">
            <section><h3>{t("Nghĩa tiếng Anh")}</h3><ul>{review.englishMeanings.map((value, index) => <li key={index}>{value}</li>)}</ul></section>
            <section><h3>{t("Bản dịch tiếng Việt")}</h3><ul>{review.vietnameseMeanings.map((value, index) => <li key={index}>{value}</li>)}</ul></section>
          </div>
          <section className="review-admin-evidence">
            <h3>{t("Nhận xét AI")}</h3>
            <p>{review.evidence?.ReviewReason || t('Chưa có nhận xét.')}</p>
            {!!review.evidence?.SuggestedMeanings?.length && <><h4>{t("Nghĩa đề xuất")}</h4><ul>{review.evidence.SuggestedMeanings.map((value, index) => <li key={index}>{value}</li>)}</ul></>}
            {!!review.evidence?.QualityWarnings?.length && <div className="review-admin-warnings"><h4>{t("Cần xem lại")}</h4><ul>{review.evidence.QualityWarnings.map((value, index) => <li key={index}>{value}</li>)}</ul></div>}
          </section>
          <h3>{t("Quyết định của người duyệt")}</h3>
          <form key={selected} onSubmit={preview} onChange={() => setPreviewBody('')}>
            <fieldset disabled={submitting}>
              <label>{t("Quyết định")} <FilterSelect value={decision} onChange={event => setDecision(event.target.value)} required>
                <option value="">{t("Chọn quyết định")}</option>
                <option value="Approved">{t("Duyệt")}</option>
                <option value="Rejected">{t("Từ chối")}</option>
                <option value="NeedsCorrection">{t("Cần sửa")}</option>
              </FilterSelect></label>
              <label>{t("Ghi chú")} <textarea name="note" required={decision === 'Rejected' || decision === 'NeedsCorrection'} /></label>
              {decision === 'NeedsCorrection' && <label>{t("Nghĩa sửa, mỗi dòng một nghĩa")} <textarea name="meanings" required /></label>}
              <ActionButton icon="eye" variant="primary" pending={submitting} className="review-admin-primary" type="submit">{submitting ? t('Đang xử lý…') : t('Xem trước quyết định')}</ActionButton>
            </fieldset>
          </form>
          {notice && <p className="review-admin-notice" role="status">{t(notice)}</p>}
          {review.canSave && previewBody && <form onSubmit={saveDecision}>
            <label>{t("Tên người duyệt")} <input value={reviewerName}
              onChange={event => setReviewerName(event.target.value)} maxLength={100} required /></label>
            <ActionButton icon="save" variant="primary" pending={submitting} className="review-admin-primary" type="submit" disabled={submitting || !reviewerName.trim()}>{t("Xác nhận lưu vào database test")} </ActionButton>
          </form>}
        </section> : <section className="review-admin-card review-admin-placeholder" aria-busy={detailLoading}>
          {detailLoading ? <SkeletonRows rows={4} label={t("Đang tải hồ sơ…")} /> : <p>{t('Chọn một Kanji trong hàng chờ để xem bản dịch.')}</p>}
          {notice && <p className="review-admin-notice" role="status">{t(notice)}</p>}
        </section>}
      </div>}
    </main>
  )
}

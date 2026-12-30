import ActionButton, { ActionLink } from './ActionButton'
import { SkeletonRows } from './LoadingSkeleton'
import { useLearning } from './useLearning'
import { translate as t, useUiLanguage } from '../i18n/language'
import type { WritingProgress } from '../api/writingApi'
import './WritingPractice.css'

export default function WritingSummary({
  state,
}: {
  state?: { data?: WritingProgress; error?: string; loading: boolean; reload: () => void }
} = {}) {
  useUiLanguage()
  const fallback = useLearning<WritingProgress>(state ? '' : 'me/writing-practice/progress', state ? undefined : 'writing-changed')
  const { data, error, loading, reload } = state ?? fallback
  return (
    <section className="writing-dashboard" aria-busy={loading}>
      <h2>{t('Luyện viết')}</h2>
      {loading ? (
        <SkeletonRows rows={1} compact label={t('Đang tải tiến độ…')} />
      ) : error ? (
        <div role="alert">
          <p>{t('Chưa tải được tiến độ luyện viết.')}</p>
          <ActionButton icon="retry" onClick={reload}>{t('Thử lại')}</ActionButton>
        </div>
      ) : (
        <p>{t('{0} lượt hôm nay · {1} chữ đã luyện', [data?.today ?? 0, data?.characters ?? 0])}</p>
      )}
      <div className="learn-actions">
        {data?.latest ? (
          <ActionLink icon="brush" className="btn btn--primary" to={'/scripts/' + data.latest.script + '?practice=1&symbol=' + encodeURIComponent(data.latest.symbol)}>
            {t('Tiếp tục luyện {0}', [data.latest.symbol])}
          </ActionLink>
        ) : (
          <ActionLink icon="play" className="btn btn--primary" to="/scripts/hiragana?practice=1">
            {t('Bắt đầu luyện viết')}
          </ActionLink>
        )}
        <ActionLink icon="brush" to="/scripts/katakana?practice=1">Katakana</ActionLink>
        <ActionLink icon="brush" to="/scripts/kanji?practice=1">Kanji</ActionLink>
      </div>
    </section>
  )
}

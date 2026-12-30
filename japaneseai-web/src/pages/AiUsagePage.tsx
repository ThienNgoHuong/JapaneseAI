import { usageDateRange } from '../api/usageDates'
import { useState } from 'react'
import ActionButton from '../components/ActionButton'
import ActionIcon, { type ActionIconName } from '../components/ActionIcon'
import FilterSelect from '../components/FilterSelect'
import { SkeletonDashboard, SkeletonTable } from '../components/LoadingSkeleton'
import { useLearning } from '../components/useLearning'
import { translate as t, useUiLanguage } from '../i18n/language'
import './AiUsagePage.css'

type Summary = { requests: number; succeeded: number; responses: number; failed: number; cancelled: number; unknownTokens: number; inputTokens: number; outputTokens: number; thinkingTokens: number; cachedTokens: number; averageDurationMs: number; reportedCostUsd: number | null; estimatedCostUsd: number | null; unknownCosts: number }
type Entry = { id: string; requestId: string; jobId: string | null; attempt: number; feature: string; provider: string; model: string; providerRequestId: string | null; status: string; errorCode: string | null; httpStatus: number | null; inputTokens: number | null; outputTokens: number | null; thinkingTokens: number | null; cachedTokens: number | null; costUsd: number | null; costSource: string; createdAt: string; durationMs: number }
type Dashboard = { timezone: string; from: string; to: string; page: number; pageSize: number; total: number; summary: Summary; series: { date: string; requests: number; inputTokens: number; outputTokens: number; thinkingTokens: number }[]; items: Entry[]; providers: string[]; models: string[]; features: string[]; statuses: string[] }

function statusClass(status: string) {
  const lower = status.toLowerCase()
  if (lower.includes('fail') || lower.includes('error') || lower.includes('cancel') || lower.includes('timeout')) return 'admin-status is-disabled'
  return 'admin-status'
}

export default function AiUsagePage() {
  const language = useUiLanguage(), tr = (vi: string, en: string) => language === 'en' ? en : vi
  const [preset, setPreset] = useState('month'), [dates, setDates] = useState(() => usageDateRange('month'))
  const [provider, setProvider] = useState(''), [model, setModel] = useState(''), [feature, setFeature] = useState(''), [status, setStatus] = useState(''), [group, setGroup] = useState('day'), [page, setPage] = useState(1), [selected, setSelected] = useState<Entry | null>(null)
  const params = new URLSearchParams({ ...dates, provider, model, feature, status, groupBy: group, page: String(page), pageSize: '25' })
  const { data, error, loading, refreshing, reload } = useLearning<Dashboard>('admin/ai-usage?' + params)
  const number = (v: number | null | undefined) => v == null ? '—' : v.toLocaleString(language === 'en' ? 'en-GB' : 'vi-VN')
  const money = (v: number | null) => v == null ? tr('Chưa biết', 'Unknown') : new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 6 }).format(v)
  const reset = () => { setPage(1); setSelected(null) }
  const max = Math.max(1, ...(data?.series.map(p => p.inputTokens + p.outputTokens + p.thinkingTokens) ?? []))

  return (
    <main id="main-content" className="admin-page usage-page" aria-busy={loading || refreshing}>
      <header className="admin-page-heading usage-heading">
        <div>
          <span>OHLAJAPA · AI USAGE</span>
          <h1>{tr('Mỗi request, một góc nhìn', 'Every request, in view')}</h1>
          <p>{tr('Token, hiệu năng và chi phí trên toàn hệ thống.', 'Tokens, performance and costs across the system.')}</p>
        </div>
        <img src="/study-neko.svg" alt="" width="130" height="98" />
      </header>
      <section className="admin-card usage-filters" aria-label={tr('Bộ lọc usage', 'Usage filters')}>
        <label>{tr('Thời gian', 'Period')}<FilterSelect value={preset} onChange={e => { const p = e.target.value; setPreset(p); if (p !== 'custom') setDates(usageDateRange(p)); reset() }}>{[['today', 'Hôm nay', 'Today'], ['week', '7 ngày', 'Last 7 days'], ['month', 'Tháng này', 'This month'], ['custom', 'Tùy chọn', 'Custom']].map(([v, vi, en]) => <option key={v} value={v}>{tr(vi, en)}</option>)}</FilterSelect></label>
        <label>{tr('Từ ngày', 'From')}<input type="date" value={dates.from} max={dates.to} onChange={e => { setPreset('custom'); setDates({ ...dates, from: e.target.value }); reset() }} /></label>
        <label>{tr('Đến ngày', 'Through')}<input type="date" value={dates.to} min={dates.from} onChange={e => { setPreset('custom'); setDates({ ...dates, to: e.target.value }); reset() }} /></label>
        {[[tr('Provider', 'Provider'), provider, setProvider, data?.providers ?? []], [tr('Model', 'Model'), model, setModel, data?.models ?? []], [tr('Tính năng', 'Feature'), feature, setFeature, data?.features ?? []], [tr('Trạng thái', 'Status'), status, setStatus, data?.statuses ?? []]].map(([label, value, setter, options]) => (
          <label key={label as string}>{label as string}<FilterSelect value={value as string} onChange={e => { (setter as (v: string) => void)(e.target.value); reset() }}><option value="">{tr('Tất cả', 'All')}</option>{(options as string[]).map(v => <option key={v} value={v}>{v}</option>)}</FilterSelect></label>
        ))}
        <label>{tr('Nhóm biểu đồ', 'Chart grouping')}<FilterSelect value={group} onChange={e => { setGroup(e.target.value); reset() }}><option value="day">{tr('Theo ngày', 'Daily')}</option><option value="month">{tr('Theo tháng', 'Monthly')}</option></FilterSelect></label>
        <ActionButton icon="retry" pending={loading || refreshing} onClick={reload}>{tr('Tải lại', 'Refresh')}</ActionButton>
      </section>
      <p className="usage-note">{tr('Múi giờ báo cáo: Việt Nam (UTC+7). Lỗi/hủy không trừ lượt tạo thành công, nhưng request AI vẫn có thể tốn token.', 'Reporting timezone: Vietnam (UTC+7). Failed/cancelled generations do not use a successful generation allowance, but AI requests may consume tokens.')}</p>
      {loading && <><SkeletonDashboard stats={6} /><SkeletonTable rows={5} /></>}
      {error && <section className="admin-card admin-error" role="alert"><p>{t(error)}</p><ActionButton icon="retry" onClick={reload}>{tr('Thử lại', 'Retry')}</ActionButton></section>}
      {data && (
        <>
          <div className="usage-stats">
            {([
              [tr('Request đã ghi', 'Recorded requests'), number(data.summary.requests), 'globe'],
              [tr('Request hợp lệ', 'Validated requests'), `${number(data.summary.succeeded)} · ${data.summary.requests ? Math.round(data.summary.succeeded / data.summary.requests * 100) : 0}%`, 'checkCircle'],
              ['Input / Output', `${number(data.summary.inputTokens)} / ${number(data.summary.outputTokens)}`, 'book'],
              [tr('Thinking / Cache', 'Thinking / Cache'), `${number(data.summary.thinkingTokens)} / ${number(data.summary.cachedTokens)}`, 'hint'],
              [tr('Thời gian trung bình', 'Average latency'), `${(data.summary.averageDurationMs / 1000).toFixed(1)}s`, 'clock'],
              [tr('Chi phí đã báo', 'Reported cost'), money(data.summary.reportedCostUsd), 'settings'],
            ] as [string, string, ActionIconName][]).map(([label, value, icon]) => (
              <article className="admin-card usage-stat" key={label}><ActionIcon name={icon} size={20} /><span>{label}</span><strong>{value}</strong></article>
            ))}
          </div>
          <p className="usage-note">{tr('Lỗi', 'Failed')}: {data.summary.failed} · {tr('Đã hủy', 'Cancelled')}: {data.summary.cancelled} · {tr('Chỉ xác nhận HTTP', 'HTTP response only')}: {data.summary.responses} · {tr('Request thiếu token', 'Requests with missing tokens')}: {data.summary.unknownTokens} · {tr('Chưa biết chi phí', 'Unknown cost')}: {data.summary.unknownCosts} · {tr('Chi phí ước tính', 'Estimated cost')}: {money(data.summary.estimatedCostUsd)}</p>
          <section className="admin-card">
            <div className="admin-table-heading"><h2>{tr('Nhịp sử dụng token', 'Token activity')}</h2><span>{data.from} → {data.to}</span></div>
            {data.series.length ? (
              <>
                <div className="usage-chart" role="img" aria-label={tr('Biểu đồ token theo thời gian; dữ liệu chi tiết ở bảng bên dưới.', 'Token activity over time; detailed values follow in the table.')}>
                  {data.series.map(p => (
                    <div className="usage-chart-column" key={p.date} title={`${p.date}: input ${p.inputTokens}, output ${p.outputTokens}, thinking ${p.thinkingTokens}`}>
                      <span className="usage-chart-value">{number(p.inputTokens + p.outputTokens + p.thinkingTokens)}</span>
                      <div className="usage-bar-track">
                        <div className="usage-bar" style={{ height: `${Math.max(2, (p.inputTokens + p.outputTokens + p.thinkingTokens) / max * 100)}%` }}>
                          <span className="usage-bar-input" style={{ flex: p.inputTokens }} />
                          <span className="usage-bar-output" style={{ flex: p.outputTokens }} />
                          <span className="usage-bar-thinking" style={{ flex: p.thinkingTokens }} />
                        </div>
                      </div>
                      <span>{group === 'month' ? p.date.slice(0, 7) : p.date.slice(5)}</span>
                    </div>
                  ))}
                </div>
                <p className="usage-legend">
                  <span><i className="usage-swatch usage-swatch--input" aria-hidden="true" /> Input</span>
                  <span><i className="usage-swatch usage-swatch--output" aria-hidden="true" /> Output</span>
                  <span><i className="usage-swatch usage-swatch--thinking" aria-hidden="true" /> Thinking</span>
                </p>
                <details>
                  <summary>{tr('Xem số liệu biểu đồ', 'View chart data')}</summary>
                  <div className="admin-table-wrap">
                    <table className="admin-usage-table">
                      <thead><tr><th>{tr('Ngày', 'Date')}</th><th>Requests</th><th>Input</th><th>Output</th><th>Thinking</th></tr></thead>
                      <tbody>{data.series.map(p => <tr key={p.date}><td>{p.date}</td><td>{number(p.requests)}</td><td>{number(p.inputTokens)}</td><td>{number(p.outputTokens)}</td><td>{number(p.thinkingTokens)}</td></tr>)}</tbody>
                    </table>
                  </div>
                </details>
              </>
            ) : (
              <div className="usage-empty"><ActionIcon name="book" size={22} /><p>{tr('Chưa có request trong khoảng đã chọn.', 'No requests in the selected period.')}</p></div>
            )}
          </section>
          <section className="admin-card">
            <div className="admin-table-heading"><h2>{tr('Lịch sử request', 'Request history')}</h2><span>{number(data.total)} requests</span></div>
            <p className="usage-note">{tr('Token chưa được provider trả về hiển thị —. Usage lịch sử chỉ giữ số liệu đã có; không suy diễn chi phí.', 'Tokens not returned by the provider show —. Historical usage preserves available data only; costs are not inferred.')}</p>
            <div className="admin-table-wrap">
              <table className="admin-usage-table">
                <thead><tr>{[tr('Thời gian / Model', 'Time / Model'), tr('Tính năng', 'Feature'), tr('Trạng thái', 'Status'), 'Input / Output', tr('Thời gian', 'Latency'), tr('Chi phí', 'Cost'), tr('Chi tiết', 'Details')].map((v, i) => <th key={i}>{v}</th>)}</tr></thead>
                <tbody>
                  {data.items.map(u => (
                    <tr key={u.id}>
                      <td><strong>{u.model}</strong><small>{new Date(u.createdAt).toLocaleString(language === 'en' ? 'en-GB' : 'vi-VN', { timeZone: data.timezone })} · {u.provider}</small></td>
                      <td>{u.feature}<small>#{u.attempt}</small></td>
                      <td><span className={statusClass(u.status)}>{u.status}</span>{u.errorCode && <small>{u.errorCode}</small>}</td>
                      <td>{number(u.inputTokens)} / {number(u.outputTokens)}</td>
                      <td>{number(u.durationMs)}ms</td>
                      <td>{money(u.costUsd)}<small>{u.costSource}</small></td>
                      <td><ActionButton icon="eye" aria-expanded={selected?.id === u.id} onClick={() => setSelected(selected?.id === u.id ? null : u)}>{tr('Chi tiết', 'Details')}</ActionButton></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {!data.items.length && <p className="admin-empty">{tr('Không có request phù hợp.', 'No matching requests.')}</p>}
            {selected && (
              <aside className="usage-detail">
                <h3>{tr('Chi tiết request', 'Request details')}</h3>
                <dl>
                  <dt>Request ID</dt><dd>{selected.requestId}</dd>
                  <dt>Provider request</dt><dd>{selected.providerRequestId ?? '—'}</dd>
                  <dt>Job</dt><dd>{selected.jobId ?? '—'}</dd>
                  <dt>HTTP</dt><dd>{selected.httpStatus ?? '—'}</dd>
                  <dt>Thinking / Cache</dt><dd>{number(selected.thinkingTokens)} / {number(selected.cachedTokens)}</dd>
                </dl>
              </aside>
            )}
            <nav className="admin-actions admin-pagination" aria-label={tr('Phân trang request', 'Request pagination')}>
              <ActionButton icon="back" disabled={page <= 1 || refreshing} onClick={() => { setPage(page - 1); setSelected(null) }}>{tr('Trước', 'Previous')}</ActionButton>
              <span>{page}/{Math.max(1, Math.ceil(data.total / data.pageSize))}</span>
              <ActionButton icon="next" disabled={page * data.pageSize >= data.total || refreshing} onClick={() => { setPage(page + 1); setSelected(null) }}>{tr('Tiếp', 'Next')}</ActionButton>
            </nav>
          </section>
        </>
      )}
    </main>
  )
}

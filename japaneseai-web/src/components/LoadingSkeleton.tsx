import { translate as t, useUiLanguage } from '../i18n/language'
import './LoadingSkeleton.css'

function Status({ label }: { label: string }) {
  return <span className="skeleton-sr">{t(label)}</span>
}

export function SkeletonCardGrid({
  count = 6,
  columns = 3,
  hasMedia = false,
  label = 'Đang tải dữ liệu…',
}: {
  count?: number
  columns?: 2 | 3
  hasMedia?: boolean
  label?: string
}) {
  useUiLanguage()
  return (
    <div
      className={`skeleton-grid skeleton-grid--${columns}`}
      role="status"
      aria-live="polite"
      aria-busy="true"
    >
      <Status label={label} />
      {Array.from({ length: count }, (_, i) => (
        <div className="skeleton-card" key={i} aria-hidden="true">
          {hasMedia && <div className="skeleton-block skeleton-media" />}
          <div className="skeleton-card-body">
            <div className="skeleton-row">
              <span className="skeleton-block skeleton-pill" />
              <span className="skeleton-block skeleton-pill skeleton-pill--sm" />
            </div>
            <div className="skeleton-block skeleton-title" />
            <div className="skeleton-block skeleton-line" />
            <div className="skeleton-block skeleton-line skeleton-line--short" />
          </div>
        </div>
      ))}
    </div>
  )
}

export function SkeletonDetail({
  hasSidebar = false,
  label = 'Đang tải chi tiết…',
}: {
  hasSidebar?: boolean
  label?: string
}) {
  useUiLanguage()
  return (
    <div
      className={hasSidebar ? 'skeleton-detail skeleton-detail--split' : 'skeleton-detail'}
      role="status"
      aria-live="polite"
      aria-busy="true"
    >
      <Status label={label} />
      <div className="skeleton-card skeleton-detail-main" aria-hidden="true">
        <div className="skeleton-row">
          <span className="skeleton-block skeleton-pill" />
          <span className="skeleton-block skeleton-pill skeleton-pill--sm" />
        </div>
        <div className="skeleton-block skeleton-hero-title" />
        <div className="skeleton-block skeleton-line" />
        <div className="skeleton-block skeleton-line skeleton-line--med" />
        <div className="skeleton-divider" />
        <div className="skeleton-block skeleton-line" />
        <div className="skeleton-block skeleton-line" />
        <div className="skeleton-block skeleton-line skeleton-line--short" />
      </div>
      {hasSidebar && (
        <div className="skeleton-detail-side" aria-hidden="true">
          <div className="skeleton-card">
            <div className="skeleton-block skeleton-title" />
            <div className="skeleton-block skeleton-line" />
            <div className="skeleton-block skeleton-line skeleton-line--short" />
          </div>
          <div className="skeleton-card">
            <div className="skeleton-block skeleton-title" />
            <div className="skeleton-block skeleton-line" />
          </div>
        </div>
      )}
    </div>
  )
}

export function SkeletonDashboard({
  stats = 4,
  label = 'Đang tải dữ liệu…',
}: {
  stats?: number
  label?: string
}) {
  useUiLanguage()
  return (
    <div className="skeleton-dashboard" role="status" aria-live="polite" aria-busy="true">
      <Status label={label} />
      <div className="skeleton-stat-grid" aria-hidden="true">
        {Array.from({ length: stats }, (_, i) => (
          <div className="skeleton-card skeleton-stat" key={i}>
            <div className="skeleton-block skeleton-pill skeleton-pill--sm" />
            <div className="skeleton-block skeleton-stat-value" />
            <div className="skeleton-block skeleton-line skeleton-line--short" />
          </div>
        ))}
      </div>
      <div className="skeleton-card" aria-hidden="true">
        <div className="skeleton-block skeleton-title" />
        <div className="skeleton-block skeleton-line" />
        <div className="skeleton-block skeleton-line skeleton-line--med" />
      </div>
    </div>
  )
}

export function SkeletonTable({
  rows = 5,
  label = 'Đang tải danh sách…',
}: {
  rows?: number
  label?: string
}) {
  useUiLanguage()
  return (
    <div className="skeleton-card skeleton-table" role="status" aria-live="polite" aria-busy="true">
      <Status label={label} />
      <div className="skeleton-table-head" aria-hidden="true">
        <span className="skeleton-block skeleton-line skeleton-line--med" />
        <span className="skeleton-block skeleton-pill skeleton-pill--sm" />
      </div>
      {Array.from({ length: rows }, (_, i) => (
        <div className="skeleton-table-row" key={i} aria-hidden="true">
          <span className="skeleton-block skeleton-line" />
          <span className="skeleton-block skeleton-line skeleton-line--med" />
          <span className="skeleton-block skeleton-pill" />
        </div>
      ))}
    </div>
  )
}

export function SkeletonRows({
  rows = 4,
  compact = false,
  label = 'Đang tải dữ liệu…',
}: {
  rows?: number
  compact?: boolean
  label?: string
}) {
  useUiLanguage()
  return (
    <div
      className={compact ? 'skeleton-rows skeleton-rows--compact' : 'skeleton-rows'}
      role="status"
      aria-live="polite"
      aria-busy="true"
    >
      <Status label={label} />
      {Array.from({ length: rows }, (_, i) => (
        <div className="skeleton-row-item" key={i} aria-hidden="true">
          <div className="skeleton-block skeleton-line skeleton-line--med" />
          <div className="skeleton-block skeleton-line skeleton-line--short" />
        </div>
      ))}
    </div>
  )
}

export function SkeletonBoard({
  variant = 'grid',
  label = 'Đang tải bảng chữ…',
}: {
  variant?: 'grid' | 'square'
  label?: string
}) {
  useUiLanguage()
  if (variant === 'square') {
    return (
      <div className="skeleton-board-square" role="status" aria-live="polite" aria-busy="true">
        <Status label={label} />
        <div className="skeleton-block skeleton-canvas" aria-hidden="true" />
        <div className="skeleton-row" aria-hidden="true">
          <span className="skeleton-block skeleton-btn" />
          <span className="skeleton-block skeleton-btn" />
        </div>
      </div>
    )
  }
  return (
    <div className="skeleton-board-grid" role="status" aria-live="polite" aria-busy="true">
      <Status label={label} />
      {Array.from({ length: 15 }, (_, i) => (
        <div className="skeleton-block skeleton-tile" key={i} aria-hidden="true" />
      ))}
    </div>
  )
}

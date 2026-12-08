import { translate as t, useUiLanguage } from '../i18n/language'
import './LoadingSpinner.css'

export default function LoadingSpinner({ label = t('Đang tải dữ liệu…'), className = '' }: { label?: string; className?: string }) {
  useUiLanguage();

  return <span className={`loading-indicator ${className}`} role="status" aria-live="polite" aria-atomic="true">
    <svg className="loading-ring" viewBox="0 0 32 32" fill="none" aria-hidden="true">
      <circle className="loading-ring-track" cx="16" cy="16" r="12" />
      <path d="M16 4a12 12 0 0 1 12 12" />
    </svg>
    <span className="loading-label">{t(label)}</span>
  </span>
}

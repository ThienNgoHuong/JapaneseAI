import { translate as t, useUiLanguage } from '../i18n/language'
import './LoadingSpinner.css'

export type LoadingSpinnerVariant = 'inline' | 'section' | 'page'
export type LoadingSpinnerSize = 'sm' | 'md' | 'lg'

export default function LoadingSpinner({
  label = t('Đang tải dữ liệu…'),
  className = '',
  variant = 'inline',
  size = 'md',
  hideLabel = false,
}: {
  label?: string
  className?: string
  variant?: LoadingSpinnerVariant
  size?: LoadingSpinnerSize
  hideLabel?: boolean
}) {
  useUiLanguage()

  return (
    <span
      className={`loading-indicator loading-indicator--${variant} loading-indicator--${size}${className ? ` ${className}` : ''}`}
      role="status"
      aria-live="polite"
      aria-atomic="true"
    >
      <svg className="loading-ring" viewBox="0 0 32 32" fill="none" aria-hidden="true" focusable="false">
        <circle className="loading-ring-track" cx="16" cy="16" r="12" />
        <path className="loading-ring-arc" d="M16 4a12 12 0 0 1 12 12" />
      </svg>
      <span className={hideLabel ? 'loading-label loading-label--sr' : 'loading-label'}>{t(label)}</span>
    </span>
  )
}

import './LoadingSpinner.css'

export default function LoadingSpinner({ label = 'Đang tải dữ liệu…', className = '' }: { label?: string; className?: string }) {
  return <span className={`loading-indicator ${className}`} role="status" aria-live="polite">
    <svg className="loading-ring" viewBox="0 0 32 32" fill="none" aria-hidden="true">
      <circle className="loading-ring-track" cx="16" cy="16" r="12" />
      <path d="M16 4a12 12 0 0 1 12 12" />
    </svg>
    <span className="loading-label">{label}</span>
  </span>
}

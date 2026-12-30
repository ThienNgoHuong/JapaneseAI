import type { ComponentProps } from 'react'
import { Link } from 'react-router-dom'
import ActionIcon, { type ActionIconName } from './ActionIcon'
import './ActionButton.css'

type Decoration = {
  icon: ActionIconName
  variant?: 'primary' | 'secondary' | 'quiet' | 'danger'
  pending?: boolean
}

function style(className: string, variant: Decoration['variant'], icon: ActionIconName) {
  const resolved = variant ?? (className.includes('btn--primary') ? 'primary' : icon === 'trash' ? 'danger' : 'secondary')
  return `action-button action-button--${resolved}${className ? ` ${className}` : ''}`
}

export default function ActionButton({
  icon,
  variant,
  pending = false,
  className = '',
  children,
  disabled,
  ...props
}: ComponentProps<'button'> & Decoration) {
  return (
    <button
      {...props}
      disabled={disabled || pending}
      aria-busy={pending || props['aria-busy'] || undefined}
      className={style(className, variant, icon)}
    >
      <ActionIcon name={pending ? 'spinner' : icon} size={18} className={pending ? 'is-pending is-spinning' : ''} />
      <span className="action-label">{children}</span>
    </button>
  )
}

export function ActionLink({
  icon,
  variant = 'quiet',
  className = '',
  children,
  ...props
}: ComponentProps<typeof Link> & Omit<Decoration, 'pending'>) {
  return (
    <Link {...props} className={style(className, variant, icon)}>
      <ActionIcon name={icon} size={18} />
      <span className="action-label">{children}</span>
    </Link>
  )
}

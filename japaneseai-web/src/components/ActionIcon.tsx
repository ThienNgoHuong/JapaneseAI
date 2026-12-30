import type { ReactNode } from 'react'

export type ActionIconName =
  | 'flag' | 'search' | 'plus' | 'edit' | 'trash' | 'retry' | 'save' | 'close'
  | 'next' | 'back' | 'play' | 'eye' | 'eyeOff' | 'book' | 'brush' | 'hint'
  | 'undo' | 'check' | 'checkCircle' | 'bookmark' | 'login' | 'logout' | 'user'
  | 'userPlus' | 'mail' | 'clock' | 'settings' | 'pause' | 'home' | 'external'
  | 'filter' | 'globe' | 'menu' | 'chevronDown' | 'speaker' | 'alert' | 'info'
  | 'empty' | 'dashboard' | 'scripts' | 'grammar' | 'dokkai' | 'reading'
  | 'cards' | 'quiz' | 'notebook' | 'flame' | 'spark' | 'flashcardAdd'
  | 'notebookAdd' | 'spinner'

// Hand-inked Japanese stationery icon set on a 24x24 optical grid.
// Uses organic curved strokes with subtle ink-wash fills (fillOpacity 0.12)
// so icons harmonize with OhlaJapa's warm paper, sumi ink, and hanko seal palette.
const paths: Record<ActionIconName, ReactNode> = {
  flag: <>
    <path d="M5.5 21V4.5" />
    <path d="M5.5 5.2c3.2-1.8 6.8 1.8 12.8-0.2-.6 3.2-.6 6.2 0 9.4-6 2-9.6-1.6-12.8.2z" fill="currentColor" fillOpacity="0.12" stroke="none" />
    <path d="M5.5 5.2c3.2-1.8 6.8 1.8 12.8-0.2-.5 3.1-.5 6.3 0 9.4-6 2-9.6-1.6-12.8.2" />
  </>,
  search: <>
    <circle cx="10.8" cy="10.8" r="6.3" fill="currentColor" fillOpacity="0.08" />
    <path d="M15.6 15.6c1.5 1.4 3.1 3 4.6 4.6" />
  </>,
  plus: <path d="M12 5.2c-.1 4.5.1 9.1 0 13.6M5.2 12c4.5-.1 9.1.1 13.6 0" />,
  edit: <>
    <path d="M14.8 5.2 18.8 9.2 9.4 18.6 4.6 19.6l1-4.8z" fill="currentColor" fillOpacity="0.1" stroke="none" />
    <path d="M14.2 5.8c.9-.9 2.3-1.1 3.3-.2l.9.9c.9 1 .7 2.4-.2 3.3L9.3 18.7l-4.7 1 1-4.7z" />
    <path d="m13.2 6.8 4 4" />
    <path d="M13 19.8c2.2-.1 4.6-.1 7 0" />
  </>,
  trash: <>
    <path d="M6.4 7.5h11.2l-.8 12.1a1.8 1.8 0 0 1-1.8 1.7H9a1.8 1.8 0 0 1-1.8-1.7z" fill="currentColor" fillOpacity="0.1" stroke="none" />
    <path d="M4.2 6.8c5.2-.2 10.4-.2 15.6 0" />
    <path d="M9.2 6.6V4.5a1.5 1.5 0 0 1 1.5-1.4h2.6a1.5 1.5 0 0 1 1.5 1.4v2.1" />
    <path d="M6.4 7l.9 12.4a1.8 1.8 0 0 0 1.8 1.7h5.8a1.8 1.8 0 0 0 1.8-1.7L17.6 7" />
    <path d="M10.2 10.8v6.2M13.8 10.8v6.2" />
  </>,
  retry: <>
    <path d="M4.2 12.2a7.8 7.8 0 1 0 2.3-5.6L4.2 8.8" />
    <path d="M4.2 4.2v4.6h4.6" />
  </>,
  save: <>
    <path d="M5 4.2h10.8l3.5 3.6V19a1.4 1.4 0 0 1-1.4 1.4H6.1A1.4 1.4 0 0 1 4.7 19V5.6A1.4 1.4 0 0 1 6.1 4.2z" fill="currentColor" fillOpacity="0.09" stroke="none" />
    <path d="M5.6 4.2h10.2l3.6 3.6v11a1.4 1.4 0 0 1-1.4 1.4H6a1.4 1.4 0 0 1-1.4-1.4V5.6A1.4 1.4 0 0 1 6 4.2z" />
    <path d="M8.2 4.4v4.8c0 .5.4.9.9.9h5.4c.5 0 .9-.4.9-.9V4.4" />
    <path d="M8.2 20v-5.8c0-.6.5-1 1-1h5.6c.6 0 1 .4 1 1V20" />
  </>,
  close: <path d="M6.4 6.4c3.8 3.7 7.5 7.5 11.2 11.2M17.6 6.4c-3.7 3.8-7.5 7.5-11.2 11.2" />,
  next: <path d="M4.8 12c4.7-.1 9.5-.1 14.2 0m-5.4-5.4c1.9 1.8 3.7 3.6 5.6 5.4-1.9 1.8-3.7 3.6-5.6 5.4" />,
  back: <path d="M19.2 12c-4.7-.1-9.5-.1-14.2 0m5.4-5.4c-1.9 1.8-3.7 3.6-5.6 5.4 1.9 1.8 3.7 3.6 5.6 5.4" />,
  play: <>
    <circle cx="12" cy="12" r="8.8" fill="currentColor" fillOpacity="0.09" />
    <path d="M10.1 8.6c2.1 1.1 4.1 2.2 5.9 3.4-1.8 1.2-3.8 2.3-5.9 3.4-.2-2.2-.2-4.6 0-6.8z" fill="currentColor" fillOpacity="0.2" />
  </>,
  eye: <>
    <path d="M2.6 12c2.2-4 5.5-6.2 9.4-6.2s7.2 2.2 9.4 6.2c-2.2 4-5.5 6.2-9.4 6.2S4.8 16 2.6 12z" fill="currentColor" fillOpacity="0.08" />
    <circle cx="12" cy="12" r="2.8" />
  </>,
  eyeOff: <>
    <path d="M3.5 3.5 20.5 20.5" />
    <path d="M10.2 6c.6-.1 1.2-.2 1.8-.2 3.9 0 7.2 2.2 9.4 6.2a16 16 0 0 1-3.1 3.9" />
    <path d="M6.4 7.4A15.4 15.4 0 0 0 2.6 12c2.2 4 5.5 6.2 9.4 6.2 1.6 0 3.1-.4 4.5-1.1" />
    <path d="M9.9 10.1a2.8 2.8 0 0 0 3.9 3.9" />
  </>,
  book: <>
    <path d="M3.5 5.4c2.8-.6 5.8-.2 8.5 1.4 2.7-1.6 5.7-2 8.5-1.4v13.2c-2.8-.6-5.8-.2-8.5 1.4-2.7-1.6-5.7-2-8.5-1.4z" fill="currentColor" fillOpacity="0.1" />
    <path d="M12 6.8V20" />
  </>,
  brush: <>
    <path d="M19.8 4.2c.9.9.7 2.2-.3 3.2l-7.2 7.2-2.9-2.9 7.2-7.2c1-1 2.3-1.2 3.2-.3z" fill="currentColor" fillOpacity="0.12" />
    <path d="M9.4 11.7c-2.6.6-3.3 2.5-3.9 4.5-.4 1.3-1 2.3-2.2 2.9 2.7 1.2 6.6.7 8.4-1.2 1.1-1.1 1.4-2.5.6-3.3z" fill="currentColor" fillOpacity="0.18" />
    <path d="m11.5 9.6 2.9 2.9" />
  </>,
  hint: <>
    <path d="M9.2 15.5c-.2-1.9-3-2.9-3-6.2a5.8 5.8 0 0 1 11.6 0c0 3.3-2.8 4.3-3 6.2z" fill="currentColor" fillOpacity="0.12" />
    <path d="M9.5 18.2h5M10.4 20.8h3.2" />
    <path d="M12 6.8v3.6" />
  </>,
  undo: <>
    <path d="M8.6 5.4 4.2 9.8l4.4 4.4" />
    <path d="M4.6 9.8h9.2a5.4 5.4 0 0 1 0 10.8h-2.6" />
  </>,
  check: <path d="M5.2 12.6c1.6 1.5 3.1 3.1 4.4 4.8 2.8-3.8 5.9-7.4 9.4-10.6" />,
  checkCircle: <>
    <circle cx="12" cy="12" r="8.8" fill="currentColor" fillOpacity="0.1" />
    <path d="M8.2 12.3c1.1 1.1 2.1 2.2 2.9 3.3 1.9-2.5 3.9-4.8 6.1-6.9" />
  </>,
  bookmark: <>
    <path d="M6.4 4.4c0-.6.5-1 1.1-1h9c.6 0 1.1.4 1.1 1v16.1l-5.6-3.7-5.6 3.7z" fill="currentColor" fillOpacity="0.12" />
  </>,
  login: <>
    <path d="M14.5 4.2h4.2a1.6 1.6 0 0 1 1.6 1.6v12.4a1.6 1.6 0 0 1-1.6 1.6h-4.2" />
    <path d="M3.8 12h11.4m-4.2-4.2L15.2 12 11 16.2" />
  </>,
  logout: <>
    <path d="M9.5 4.2H5.3a1.6 1.6 0 0 0-1.6 1.6v12.4a1.6 1.6 0 0 0 1.6 1.6h4.2" />
    <path d="M9.6 12h10.6m-4.2-4.2L20.2 12 16 16.2" />
  </>,
  user: <>
    <circle cx="12" cy="8.2" r="3.7" fill="currentColor" fillOpacity="0.11" />
    <path d="M4.8 20.2c.6-3.8 3.4-5.9 7.2-5.9s6.6 2.1 7.2 5.9" />
  </>,
  userPlus: <>
    <circle cx="10.2" cy="8.2" r="3.6" fill="currentColor" fillOpacity="0.11" />
    <path d="M3.8 20.2c.5-3.6 3-5.7 6.4-5.7s5.9 2.1 6.4 5.7" />
    <path d="M19 7v5M16.5 9.5h5" />
  </>,
  mail: <>
    <rect x="3.2" y="5.2" width="17.6" height="13.6" rx="2.6" fill="currentColor" fillOpacity="0.09" />
    <path d="M4.4 6.8c2.6 2.3 5.1 4.4 7.6 6.2 2.5-1.8 5-3.9 7.6-6.2" />
  </>,
  clock: <>
    <circle cx="12" cy="12" r="8.8" fill="currentColor" fillOpacity="0.09" />
    <path d="M12 7.2v5l3.4 2.1" />
  </>,
  settings: <>
    <path d="M4 7.5h3.2M12.8 7.5H20" />
    <circle cx="10" cy="7.5" r="2.6" fill="currentColor" fillOpacity="0.12" />
    <path d="M4 16.5h7.2M16.8 16.5H20" />
    <circle cx="14" cy="16.5" r="2.6" fill="currentColor" fillOpacity="0.12" />
  </>,
  pause: <>
    <circle cx="12" cy="12" r="8.8" fill="currentColor" fillOpacity="0.09" />
    <path d="M9.6 8.8v6.4M14.4 8.8v6.4" />
  </>,
  home: <>
    <path d="M5.6 10.6 12 5.4l6.4 5.2v9.2H5.6z" fill="currentColor" fillOpacity="0.1" stroke="none" />
    <path d="M3.6 11.2 12 4.4l8.4 6.8" />
    <path d="M5.8 9.8v10h12.4v-10" />
    <path d="M9.8 19.8v-5.4c0-.6.4-1 1-1h2.4c.6 0 1 .4 1 1v5.4" />
  </>,
  external: <>
    <path d="M14.2 4.4h5.4v5.4" />
    <path d="M19.4 4.6 10.8 13.2" />
    <path d="M11 5.2H6a1.6 1.6 0 0 0-1.6 1.6V18A1.6 1.6 0 0 0 6 19.6h11.2a1.6 1.6 0 0 0 1.6-1.6v-5" />
  </>,
  filter: <>
    <path d="M4 5.6h16l-6.1 7.1v5.9l-3.8-1.9v-4z" fill="currentColor" fillOpacity="0.1" />
  </>,
  globe: <>
    <circle cx="12" cy="12" r="8.8" fill="currentColor" fillOpacity="0.08" />
    <ellipse cx="12" cy="12" rx="4" ry="8.8" />
    <path d="M3.6 12h16.8" />
  </>,
  menu: <path d="M4.2 6.8c5.2-.1 10.4-.1 15.6 0M4.2 12c5.2-.1 10.4-.1 15.6 0M4.2 17.2c5.2-.1 10.4-.1 15.6 0" />,
  chevronDown: <path d="M6.8 9.4c1.8 1.9 3.5 3.6 5.2 5.2 1.7-1.6 3.4-3.3 5.2-5.2" />,
  speaker: <>
    <path d="M4.4 9.5h3.5l4.6-4v13l-4.6-4H4.4a1 1 0 0 1-1-1v-3a1 1 0 0 1 1-1z" fill="currentColor" fillOpacity="0.12" />
    <path d="M15.8 9.2c1.2 1.6 1.2 4 0 5.6" />
    <path d="M18.4 6.8c2 2.9 2 7.5 0 10.4" />
  </>,
  alert: <>
    <circle cx="12" cy="12" r="8.8" fill="currentColor" fillOpacity="0.1" />
    <path d="M12 7.8v5.2" />
    <circle cx="12" cy="16.2" r="0.7" fill="currentColor" stroke="none" />
  </>,
  info: <>
    <circle cx="12" cy="12" r="8.8" fill="currentColor" fillOpacity="0.1" />
    <path d="M12 11.2v5" />
    <circle cx="12" cy="8.2" r="0.75" fill="currentColor" stroke="none" />
  </>,
  empty: <>
    <path d="M4.5 7.2c0-1.1.9-2 2-2h11c1.1 0 2 .9 2 2v9.6c0 1.1-.9 2-2 2h-11c-1.1 0-2-.9-2-2z" fill="currentColor" fillOpacity="0.08" />
    <path d="M4.5 13.8h4.2l1.4 1.8h3.8l1.4-1.8h4.2" />
    <path d="M9.5 9.6h5" />
  </>,
  dashboard: <>
    <rect x="3.8" y="3.8" width="6.8" height="6.8" rx="1.8" fill="currentColor" fillOpacity="0.12" />
    <rect x="13.4" y="3.8" width="6.8" height="6.8" rx="1.8" />
    <rect x="3.8" y="13.4" width="6.8" height="6.8" rx="1.8" />
    <rect x="13.4" y="13.4" width="6.8" height="6.8" rx="1.8" fill="currentColor" fillOpacity="0.12" />
  </>,
  // Calligraphic hiragana あ drawn as crisp ink-brush paths (font-independent)
  scripts: <>
    <path d="M6.2 7.2c3.8-.5 7.8-.7 11.6-.4" />
    <path d="M11.6 4.2c-.4 4.8-.6 9.8.2 14.8" />
    <path d="M15.4 9.8c-1.4 5.2-4.6 8.4-7.4 8.4-1.9 0-3-1.4-2.7-3.4.5-3 3.9-5.3 7.8-5.1 3.4.2 5.7 2.2 5.4 5.1-.2 2.4-2.2 4.1-5.2 4.6" />
  </>,
  grammar: <>
    <path d="M4 5.2h5.4a3.2 3.2 0 0 1 2.6 1.4 3.2 3.2 0 0 1 2.6-1.4H20v13.6h-5.4a3.2 3.2 0 0 0-2.6 1.4 3.2 3.2 0 0 0-2.6-1.4H4z" fill="currentColor" fillOpacity="0.09" />
    <path d="M12 6.6v13.6M6.8 9.2h2.4M6.8 12.6h2.4M14.8 9.2h2.4M14.8 12.6h2.4" />
  </>,
  dokkai: <>
    <path d="M3.6 5.6c2.5-.5 5.2-.1 7.6 1.3 2.4-1.4 5.1-1.8 7.6-1.3v12.8c-2.5-.5-5.2-.1-7.6 1.3-2.4-1.4-5.1-1.8-7.6-1.3z" fill="currentColor" fillOpacity="0.09" />
    <path d="M11.2 6.9v12.8" />
    <path d="M18.6 3.4c.3 1.4.8 1.9 2.2 2.2-1.4.3-1.9.8-2.2 2.2-.3-1.4-.8-1.9-2.2-2.2 1.4-.3 1.9-.8 2.2-2.2z" fill="currentColor" stroke="none" />
  </>,
  reading: <>
    <rect x="4.4" y="3.6" width="15.2" height="16.8" rx="2.4" fill="currentColor" fillOpacity="0.09" />
    <path d="M8.2 8.2h7.6M8.2 12h7.6M8.2 15.8h4.8" />
  </>,
  cards: <>
    <path d="M7.2 4.4 18.6 6a1.8 1.8 0 0 1 1.5 2.1l-1.4 9.6" />
    <rect x="3.8" y="7.4" width="13.4" height="13.2" rx="2.2" fill="currentColor" fillOpacity="0.11" />
    <path d="M7.6 12h5.8M7.6 15.6h3.8" />
  </>,
  quiz: <>
    <rect x="4.6" y="4.8" width="14.8" height="15.6" rx="2.2" fill="currentColor" fillOpacity="0.09" />
    <path d="M9.2 3.4h5.6v3.2H9.2z" />
    <path d="m8.4 13.4 2.4 2.4 4.8-5.2" />
  </>,
  notebook: <>
    <rect x="5" y="3.6" width="14" height="16.8" rx="2.2" fill="currentColor" fillOpacity="0.1" />
    <path d="M8.8 3.8v16.4M11.6 8.4h4.4M11.6 12h3.4" />
  </>,
  flame: <>
    <path d="M12.6 3.2c1 4.2-2.2 5.4-2.2 8.1-1.5-.8-2.4-2.2-2.4-3.3-2.5 2.5-3.4 5-3.4 7a7.4 7.4 0 0 0 14.8 0c0-4.2-3.2-7.8-6.8-11.8z" fill="currentColor" fillOpacity="0.18" />
    <path d="M12 12.2c.8 2.2-1.6 2.6-1.6 4.2a2.4 2.4 0 0 0 4.8 0c0-1.6-1.5-3.2-3.2-4.2z" className="learn-flame-core" fill="currentColor" stroke="none" />
  </>,
  spark: <>
    <path d="M12 3.4c.9 3.6 2.8 5.5 6.4 6.4-3.6.9-5.5 2.8-6.4 6.4-.9-3.6-2.8-5.5-6.4-6.4 3.6-.9 5.5-2.8 6.4-6.4z" fill="currentColor" fillOpacity="0.16" />
    <path d="M18.6 15.8v3.6M16.8 17.6h3.6" />
  </>,
  flashcardAdd: <>
    <path d="M6.8 4.6 17.4 3.2a1.8 1.8 0 0 1 2 1.5l.8 5.2" />
    <rect x="3.4" y="7.4" width="12.6" height="13.2" rx="2.2" fill="currentColor" fillOpacity="0.1" />
    <path d="M6.6 11.8h4.8M6.6 15.2h3.2" />
    <circle cx="17.8" cy="17.2" r="4.2" fill="var(--surface, #fffdf8)" />
    <path d="M17.8 15.2v4M15.8 17.2h4" />
  </>,
  notebookAdd: <>
    <rect x="3.8" y="3.8" width="12.4" height="16.4" rx="2" fill="currentColor" fillOpacity="0.1" />
    <path d="M7.4 8h5.2M7.4 11.6h3.4" />
    <circle cx="17.8" cy="17.2" r="4.2" fill="var(--surface, #fffdf8)" />
    <path d="M17.8 15.2v4M15.8 17.2h4" />
  </>,
  spinner: <>
    <circle cx="12" cy="12" r="8.6" strokeOpacity="0.22" />
    <path d="M12 3.4a8.6 8.6 0 0 1 8.6 8.6" />
  </>,
}

export default function ActionIcon({
  name,
  className = '',
  size = 18,
}: {
  name: ActionIconName
  className?: string
  size?: number
}) {
  return (
    <svg
      className={className ? `action-icon ${className}` : 'action-icon'}
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.75"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      {paths[name]}
    </svg>
  )
}

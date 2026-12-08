import ActionButton from './ActionButton'
import { translate as t, useUiLanguage } from '../i18n/language'
import LoadingSpinner from './LoadingSpinner'

import { useEffect, useRef, useState } from 'react'
import { Link, NavLink, useLocation } from 'react-router-dom'

export type SearchSuggestion = {
    id: string
    title: string
    subtitle: string
    description?: string
}

type DictionarySearchProps = {
    mode: 'vocabulary' | 'kanji'
    value: string
    loading: boolean
    suggestions?: SearchSuggestion[]
    onChange: (value: string) => void
    onDraftChange: (value: string) => void
    onModeChange: (mode: 'vocabulary' | 'kanji', value: string) => void
    onSearch: (value: string) => void
    onSelectSuggestion: (suggestion: SearchSuggestion) => void
}

export default function DictionarySearch({
    mode,
    value,
    loading,
    suggestions = [],
    onChange,
    onDraftChange,
    onModeChange,
    onSearch,
    onSelectSuggestion,
}: DictionarySearchProps) {
  useUiLanguage();

    const inputRef = useRef<HTMLInputElement>(null)
    const composingRef = useRef(false)

    useEffect(() => {
        if (
            inputRef.current &&
            !composingRef.current &&
            inputRef.current.value !== value
        ) {
            inputRef.current.value = value
        }
    }, [value])
    const [open, setOpen] = useState(false)
    const [activeIndex, setActiveIndex] = useState(-1)

    const isKanji = mode === 'kanji'
    const query = value.trim()
        ? `?${new URLSearchParams({ q: value.trim() })}`
        : ''

    const location = useLocation()

    useEffect(() => {
        composingRef.current = false
        setOpen(false)
        setActiveIndex(-1)
    }, [location.pathname, location.search])
    function updateInput(nextValue: string) {
        onChange(nextValue)
        setOpen(true)
        setActiveIndex(-1)
    }

    function submitSearch() {
        if (composingRef.current) return

        setOpen(false)
        onSearch(inputRef.current?.value ?? '')
    }

    return (
        <section className="dictionary-search" aria-labelledby="search-heading">
            <div className="search-heading">
                <h1 id="search-heading">
                    {isKanji ? t('Tra cứu Kanji') : t('Tra cứu từ vựng')}
                </h1>
                <p>
                    {isKanji
                        ? t('Khám phá ý nghĩa, âm đọc và cách viết chữ Hán.')
                        : t('Tìm nghĩa, cách đọc và ví dụ sử dụng từ tiếng Nhật.')}
                </p>
            </div>

            <form
                className="search-form"
                role="search"
                onSubmit={(event) => {
                    event.preventDefault()
                    submitSearch()
                }}
            >
                <div className="search-autocomplete">
                    <div className="search-input-wrap">
                        <svg
                            className="search-icon"
                            width="20"
                            height="20"
                            viewBox="0 0 24 24"
                            fill="none"
                            stroke="currentColor"
                            strokeWidth="1.8"
                            aria-hidden="true"
                        >
                            <circle cx="10.5" cy="10.5" r="6.5" />
                            <path d="m16 16 4.5 4.5" />
                        </svg>

                        <input
                            ref={inputRef}
                            id="dictionary-query"
                            type="text"
                            lang="ja"
                            autoComplete="off"
                            spellCheck={false}
                            placeholder={
                                isKanji
                                    ? t('Nhập Kanji hoặc âm Hán Việt...')
                                    : t('Nhập từ tiếng Nhật cần tra cứu...')
                            }
                            defaultValue={value}
                            maxLength={100}
                            aria-label={t("Nhập từ cần tra cứu")}
                            aria-autocomplete="list"
                            aria-expanded={open && suggestions.length > 0}
                            aria-controls="dictionary-suggestions"
                            aria-activedescendant={
                                open && activeIndex >= 0
                                    ? `dictionary-suggestion-${activeIndex}`
                                    : undefined
                            }
                            role="combobox"
                            onInput={(event) => {
                                if (!composingRef.current) {
                                    updateInput(event.currentTarget.value)
                                } else {
                                    onDraftChange(event.currentTarget.value)
                                }
                            }}
                            onCompositionStart={() => {
                                composingRef.current = true
                                onDraftChange(inputRef.current?.value ?? '')
                                setOpen(false)
                                setActiveIndex(-1)
                            }}
                            onCompositionEnd={(event) => {
                                composingRef.current = false
                                updateInput(event.currentTarget.value)
                            }}
                            onFocus={() => setOpen(true)}
                            onKeyDown={(event) => {
                                if (
                                    composingRef.current ||
                                    event.nativeEvent.isComposing ||
                                    event.nativeEvent.keyCode === 229
                                ) {
                                    if (event.key === 'Enter') event.preventDefault()
                                    return
                                }

                                if (event.key === 'ArrowDown' && suggestions.length) {
                                    event.preventDefault()
                                    setOpen(true)
                                    setActiveIndex(index =>
                                        Math.min(index + 1, suggestions.length - 1)
                                    )
                                }

                                if (event.key === 'ArrowUp' && suggestions.length) {
                                    event.preventDefault()
                                    setOpen(true)
                                    setActiveIndex(index =>
                                        Math.max(index - 1, 0)
                                    )
                                }

                                if (event.key === 'Escape') {
                                    setOpen(false)
                                    setActiveIndex(-1)
                                }

                                if (event.key === 'Enter') {
                                    event.preventDefault()
                                    const selected = open && !loading && activeIndex >= 0
                                        ? suggestions[activeIndex] : undefined
                                    if (selected) {
                                        setOpen(false)
                                        onSelectSuggestion(selected)
                                    } else {
                                        submitSearch()
                                    }
                                }
                            }}
                        />

                        {value && (
                            <button
                                className="search-clear"
                                type="button"
                                aria-label={t("Xóa từ tìm kiếm")}
                                onClick={() => {
                                    inputRef.current!.value = ''
                                    updateInput('')
                                    inputRef.current?.focus()
                                }}
                            >
                                ×
                            </button>
                        )}
                    </div>

                    {open && value.trim() && (
                        <div
                            id="dictionary-suggestions"
                            className="search-suggestions"
                            role="listbox"
                            aria-label={t("Gợi ý tìm kiếm")}
                        >
                            {loading && (
                                <div className="search-suggestion-status"><LoadingSpinner label={t("Đang tìm gợi ý...")} /></div>
                            )}

                            {!loading && suggestions.length === 0 && (
                                <div className="search-suggestion-status">{t("Không tìm thấy kết quả phù hợp.")} </div>
                            )}

                            {!loading && suggestions.map((suggestion, index) => (
                                <button
                                    id={`dictionary-suggestion-${index}`}
                                    key={suggestion.id}
                                    type="button"
                                    role="option"
                                    aria-selected={index === activeIndex}
                                    className={
                                        `search-suggestion-item${index === activeIndex ? ' is-active' : ''
                                        }`
                                    }
                                    onMouseDown={(event) => event.preventDefault()}
                                    onClick={() => {
                                        setOpen(false)
                                        onSelectSuggestion(suggestion)
                                    }}
                                >
                                    <span className="search-suggestion-icon" aria-hidden="true">
                                        <svg
                                            width="18"
                                            height="18"
                                            viewBox="0 0 24 24"
                                            fill="none"
                                            stroke="currentColor"
                                            strokeWidth="1.8"
                                        >
                                            <circle cx="10.5" cy="10.5" r="6.5" />
                                            <path d="m16 16 4.5 4.5" />
                                        </svg>
                                    </span>

                                    <span className="search-suggestion-content">
                                        <span className="search-suggestion-main">
                                            <span className="search-suggestion-title">
                                                {suggestion.title}
                                            </span>

                                            {suggestion.subtitle && (
                                                <span className="search-suggestion-reading">
                                                    {suggestion.subtitle}
                                                </span>
                                            )}
                                        </span>

                                        {mode === 'vocabulary' && suggestion.description && (
                                            <span className="search-suggestion-meaning">
                                                {suggestion.description}
                                            </span>
                                        )}
                                    </span>
                                </button>
                            ))}
                        </div>
                    )}
                </div>

                <ActionButton icon="search" className="search-submit btn btn--primary" type="submit">{t("Tra cứu")} </ActionButton>
            </form>

            <nav className="search-tabs" aria-label={t("Loại từ điển")}>
                <NavLink
                    to={`/dictionary${query}`}
                    className={`search-tab${mode === 'vocabulary' ? ' is-active' : ''}`}
                    onClick={(event) => {
                        if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return
                        event.preventDefault()
                        setOpen(false)
                        onModeChange('vocabulary', inputRef.current?.value ?? '')
                    }}
                >{t("あ Từ vựng")} </NavLink>
                <NavLink
                    to={`/kanji${query}`}
                    className={`search-tab${mode === 'kanji' ? ' is-active' : ''}`}
                    onClick={(event) => {
                        if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return
                        event.preventDefault()
                        setOpen(false)
                        onModeChange('kanji', inputRef.current?.value ?? '')
                    }}
                >
                    漢 Kanji
                </NavLink>
            </nav>
        </section>
    )
}

export function SearchEmptyState({
    mode,
    onSearch,
}: {
    mode: 'vocabulary' | 'kanji'
    onSearch: (value: string) => void
}) {
  useUiLanguage();

    const isKanji = mode === 'kanji'
    const examples = isKanji
        ? ['学', '日', '水']
        : ['日本語', '食べる', '学校']

    return (
        <><section className="search-empty">
            <span className="empty-symbol" lang="ja">
                {isKanji ? '漢' : 'あ'}
            </span>
            <h1>{isKanji ? t('Từ điển Kanji') : t('Từ điển tiếng Nhật')}</h1>
            <img className="study-neko-hero" src="/study-neko.svg" alt="" width="240" height="180" aria-hidden="true" />
            <p>{t("Nhập từ vào ô tìm kiếm hoặc chọn một gợi ý bên dưới.")}</p>

            <div className="search-examples">
                <span>{t("Thử tra:")}</span>
                {examples.map(example => (
                    <button
                        key={example}
                        type="button"
                        onClick={() => onSearch(example)}
                    >
                        {example}
                    </button>
                ))}
            </div>
        </section>
        <nav className="study-start-links" aria-label={t("Các mục học tiếng Nhật")}>
            <Link className="study-start-link card" to="/scripts/hiragana"><span className="study-start-glyph" lang="ja" aria-hidden="true">あ</span><span><strong>{t("Bảng chữ cái")}</strong><small>{t("Nghe âm và xem cách viết")}</small></span><span className="study-start-arrow" aria-hidden="true">↗</span></Link>
            <Link className="study-start-link card" to="/grammars"><span className="study-start-glyph" lang="ja" aria-hidden="true">文</span><span><strong>{t("Ngữ pháp JLPT")}</strong><small>{t("Học từ cấp N5 đến N1")}</small></span><span className="study-start-arrow" aria-hidden="true">↗</span></Link>
            <Link className="study-start-link card" to="/readings?source=aozora"><span className="study-start-glyph" lang="ja" aria-hidden="true">読</span><span><strong>{t("Luyện đọc")}</strong><small>{t("Đọc bài và tra từ tại chỗ")}</small></span><span className="study-start-arrow" aria-hidden="true">↗</span></Link>
        </nav></>
    )
}

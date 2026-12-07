import { useUiLanguage } from '../i18n/language'
import { useOutletContext } from 'react-router-dom'
import { SearchEmptyState } from '../components/DictionarySearch'
import type { DictionaryContext } from '../components/DictionaryLayout'

export default function DictionaryPage() {
  useUiLanguage();

    const { submitSearch } = useOutletContext<DictionaryContext>()

    return (
        <main id="main-content" className="container dictionary-page" tabIndex={-1}>
            <SearchEmptyState mode="vocabulary" onSearch={submitSearch} />
        </main>
    )
}

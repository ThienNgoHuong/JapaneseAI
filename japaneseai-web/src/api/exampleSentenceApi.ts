import { translate as t } from '../i18n/language'
import { secureFetch } from './authApi'
export interface ExampleSentence {
    tatoebaId: number
    japaneseText: string
    matchedText?: string | null
    vietnameseTranslations: string[]
    englishTranslations?: string[]
    furigana: FuriganaPart[] | null
}
export interface FuriganaPart {
    text: string
    reading: string | null
}

export async function searchExampleSentences(
    keyword: string,
    limit = 5,
    signal?: AbortSignal
): Promise<ExampleSentence[]> {
    const params = new URLSearchParams({
        q: keyword,
        limit: String(limit),
    })

    const response = await secureFetch(
        `/api/example-sentences/search?${params.toString()}`,
        { signal }
    )

    if (!response.ok) {
        throw new Error(t('Không thể tải câu ví dụ.'))
    }

    return (await response.json()) as ExampleSentence[]
}

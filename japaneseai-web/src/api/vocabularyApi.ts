
export interface VocabularySense {
    order: number
    englishMeanings: string[]
    vietnameseMeanings: string[]
}

export interface Vocabulary {
    id: number
    word: string
    kanjiForms: string[]
    readings: string[]
    senses: VocabularySense[]
    jlptLevel: number | null
}

// Tìm kiếm từ vựng
export async function searchVocabulary(
    keyword: string,
    signal?: AbortSignal,
): Promise<Vocabulary[]> {
    const response = await fetch(
        `/api/vocabularies/search/v2?q=${encodeURIComponent(keyword)}&limit=20`,
        { signal },
    )

    if (!response.ok) {
        throw new Error('Không thể tìm kiếm từ vựng.')
    }

    return response.json() as Promise<Vocabulary[]>
}

// Lấy chi tiết từ vựng theo ID
export async function getVocabularyById(
    id: number,
): Promise<Vocabulary> {
    const response = await fetch(`/api/vocabularies/${id}`)

    if (!response.ok) {
        if (response.status === 404) {
            throw new Error('Không tìm thấy từ vựng.')
        }

        throw new Error('Không thể tải chi tiết từ vựng.')
    }

    return response.json() as Promise<Vocabulary>
}

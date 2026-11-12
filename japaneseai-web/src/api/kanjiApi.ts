
export interface Kanji {
    literal: string
    strokeCount: number
    grade: number | null
    jlptLevel: number | null
    frequency: number | null
    onReadings: string[]
    kunReadings: string[]
    nanoriReadings: string[]
    englishMeanings: string[]
    vietnameseMeanings: string[]
    sinoVietnameseReadings: string[]
}

export async function searchKanji(
    keyword: string,
    signal?: AbortSignal
): Promise<Kanji[]> {
    const response = await fetch(
        `/api/kanji/search?q=${encodeURIComponent(keyword)}&limit=20`,
        { signal }
    )

    if (!response.ok) {
        throw new Error('Không thể tìm kiếm Kanji.')
    }

    return response.json() as Promise<Kanji[]>
}

export async function getKanjiByLiteral(
    literal: string,
    signal?: AbortSignal
): Promise<Kanji> {
    const response = await fetch(
        `/api/kanji/${encodeURIComponent(literal)}`,
        { signal }
    )

    if (!response.ok) {
        if (response.status === 404) {
            throw new Error('Không tìm thấy Kanji.')
        }

        throw new Error('Không thể tải chi tiết Kanji.')
    }

    return response.json() as Promise<Kanji>
}

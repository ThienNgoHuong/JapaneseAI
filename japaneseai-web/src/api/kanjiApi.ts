import { translate as t } from '../i18n/language'

import { getCachedJson } from './requestCache'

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
    return getCachedJson<Kanji[]>(
        `/api/kanji/search?q=${encodeURIComponent(keyword)}&limit=20`,
        t('Không thể tìm kiếm Kanji.'),
        signal,
    )
}

export async function getKanjiByLiteral(
    literal: string,
    signal?: AbortSignal
): Promise<Kanji> {
    return getCachedJson<Kanji>(
        `/api/kanji/${encodeURIComponent(literal)}`,
        t('Không thể tải chi tiết Kanji.'),
        signal,
        t('Không tìm thấy Kanji.'),
    )
}

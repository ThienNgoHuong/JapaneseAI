import { translate as t } from '../i18n/language'

import { getCachedJson } from './requestCache'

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
    return getCachedJson<Vocabulary[]>(
        `/api/vocabularies/search/v2?q=${encodeURIComponent(keyword)}&limit=20`,
        t('Không thể tìm kiếm từ vựng.'),
        signal,
    )
}

// Lấy chi tiết từ vựng theo ID
export async function getVocabularyById(
    id: number,
    signal?: AbortSignal,
): Promise<Vocabulary> {
    return getCachedJson<Vocabulary>(
        `/api/vocabularies/${id}`,
        t('Không thể tải chi tiết từ vựng.'),
        signal,
        t('Không tìm thấy từ vựng.'),
    )
}

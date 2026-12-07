import { translate as t } from '../i18n/language'
import { secureFetch } from './authApi'
import { createRequestCache } from './requestCache'

export type Stroke = {
    id: string
    d: string
    transform?: string
}

const strokeRequests = createRequestCache<Stroke[]>()

export function getKanjiStrokes(literal: string, signal?: AbortSignal): Promise<Stroke[]> {
    const codePoint = literal.codePointAt(0)
    if (codePoint === undefined) return Promise.reject(new Error(t('Kanji không hợp lệ.')))

    const fileName = `${codePoint.toString(16).padStart(5, '0')}.svg`
    const url = `https://cdn.jsdelivr.net/gh/KanjiVG/kanjivg@master/kanji/${fileName}`

    return strokeRequests(url, async requestSignal => {
        const response = await secureFetch(url, { signal: requestSignal })
        if (!response.ok) throw new Error(t('Không tìm thấy dữ liệu KanjiVG.'))

        const doc = new DOMParser().parseFromString(await response.text(), 'image/svg+xml')
        if (doc.querySelector('parsererror')) throw new Error(t('SVG KanjiVG không hợp lệ.'))

        const strokes = Array.from(doc.querySelectorAll('path[id*="-s"]'))
            .filter(path => path.getAttribute('d'))
            .map(path => ({
                id: path.id,
                d: path.getAttribute('d')!,
                transform: path.getAttribute('transform') ?? undefined,
            }))
        if (!strokes.length) throw new Error(t('Không tìm thấy nét viết trong KanjiVG.'))
        return strokes
    }, signal)
}

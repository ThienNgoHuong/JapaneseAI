import { kanjiVgBaseUrl } from './apiConfig'
import { translate as t } from '../i18n/language'
import { secureFetch } from './authApi'
import { createRequestCache } from './requestCache'

export type Stroke = {
    id: string
    d: string
    viewBox?: string
    transform?: string
}

const strokeRequests = createRequestCache<Stroke[]>({ clearOnAuthExpired: false })

export function getKanjiStrokes(literal: string, signal?: AbortSignal): Promise<Stroke[]> {
    const codePoint = literal.codePointAt(0)
    if (codePoint === undefined) return Promise.reject(new Error(t('Kanji không hợp lệ.')))

    const fileName = `${codePoint.toString(16).padStart(5, '0')}.svg`
    const url = `${kanjiVgBaseUrl}/${fileName}`

    return strokeRequests(url, async requestSignal => {
        const response = url.startsWith('/')
            ? await secureFetch(url, { signal: requestSignal })
            : await fetch(url, { signal: requestSignal })
        if (!response.ok) throw new Error(t('Không tìm thấy dữ liệu KanjiVG.'))

        const doc = new DOMParser().parseFromString(await response.text(), 'image/svg+xml')
        if (doc.querySelector('parsererror')) throw new Error(t('SVG KanjiVG không hợp lệ.'))

        const strokes = Array.from(doc.querySelectorAll('path[id*="-s"]'))
            .filter(path => path.getAttribute('d'))
            .map(path => ({
                id: path.id,
                d: path.getAttribute('d')!,
                viewBox: doc.documentElement.getAttribute('viewBox') ?? '0 0 109 109',
                transform: (() => {const chain:string[]=[];let node:Element|null=path;while(node&&node!==doc.documentElement){const value=node.getAttribute('transform');if(value)chain.unshift(value);node=node.parentElement}return chain.join(' ')||undefined})(),
            }))
        if (!strokes.length) throw new Error(t('Không tìm thấy nét viết trong KanjiVG.'))
        return strokes
    }, signal)
}

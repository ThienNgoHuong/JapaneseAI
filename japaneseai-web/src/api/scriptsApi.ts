import { translate as t } from '../i18n/language'
import { getCachedJson } from './requestCache'
export interface KanaAudio { id: number; url: string; duration: number; author: string; sourceUrl: string; license: string; licenseUrl: string }
export interface KanaCharacter { id: number; symbol: string; soundKey: string; romaji: string; group: string; row: string; rowOrder: number; column: number; note: string; audio: KanaAudio | null }
export interface KanaPage { script: string; items: KanaCharacter[] }
export const kanaPage = (script: string, signal: AbortSignal) => getCachedJson<KanaPage>(`/api/scripts/kana/${script}`, t('Không tải được bảng chữ.'), signal)

import { translate as t } from '../i18n/language'
import { getCachedJson } from './requestCache'

export interface KanaStrokeSegment { outline: string; median: string }
export interface KanaStrokeData { symbol: string; viewBox: string; strokes: { segments: KanaStrokeSegment[] }[] }

export async function getKanaStrokes(symbol: string, signal: AbortSignal): Promise<KanaStrokeData> {
  const characters = Array.from(symbol)
  const code = symbol.codePointAt(0) ?? 0
  if (characters.length !== 1 || code < 0x3041 || code > 0x30ff) throw new Error(t('Chữ Kana không hợp lệ.'))
  const data = await getCachedJson<KanaStrokeData>(`/kana-strokes/${code}.json`, t('Không tải được cách viết. Hãy thử lại.'), signal)
  if (data.symbol !== symbol || data.viewBox !== '0 0 1024 1024' || !data.strokes?.length) throw new Error(t('Dữ liệu cách viết không hợp lệ.'))
  return data
}

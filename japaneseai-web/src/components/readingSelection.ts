// Read original text nodes: cloning a range that starts inside <rt> can
// lose that wrapper and turn a fragment of furigana into ordinary text.
export function readingRangeText(range: Range): string {
  if (range.collapsed) return ''
  const root = range.commonAncestorContainer
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT)
  const parts: string[] = []
  function append(node: Node) {
    if (node.parentElement?.closest('rt, rp, script, style') || !range.intersectsNode(node)) return
    const text = node.textContent ?? ''
    const start = range.startContainer === node ? range.startOffset : 0
    const end = range.endContainer === node ? range.endOffset : text.length
    parts.push(text.slice(start, end))
  }
  if (root.nodeType === Node.TEXT_NODE) append(root)
  else for (let node = walker.nextNode(); node; node = walker.nextNode()) append(node)
  return parts.join('')
}

export const selectedReadingText = (range: Range) => readingRangeText(range).trim().normalize('NFC')

export function readingSelectionContext(range: Range) {
  const element = range.startContainer.nodeType === Node.ELEMENT_NODE ? range.startContainer as Element : range.startContainer.parentElement
  const paragraph = element?.closest('p,li,td')
  if (!paragraph || !paragraph.contains(range.endContainer)) return selectedReadingText(range)
  const prefix = range.cloneRange()
  prefix.selectNodeContents(paragraph)
  prefix.setEnd(range.startContainer, range.startOffset)
  const whole = range.cloneRange()
  whole.selectNodeContents(paragraph)
  // Keep raw lengths until slicing: NFC can change offsets for decomposed text.
  const content = readingRangeText(whole)
  const startAt = readingRangeText(prefix).length
  const endAt = startAt + readingRangeText(range).length
  let start = startAt
  while (start > 0 && !/[。！？\n]/.test(content[start - 1])) start--
  let end = endAt
  while (end < content.length && !/[。！？\n]/.test(content[end])) end++
  return content.slice(start, Math.min(content.length, end + 1)).trim().normalize('NFC').slice(0, 4000)
}

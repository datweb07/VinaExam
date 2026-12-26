export interface TextPart {
  kind: 'text' | 'inline' | 'block';
  value: string;
}

// $$…$$, \[…\], \(…\) and $…$. A single $ only counts when it hugs the formula and no digit follows the closing one,
// so prices such as "$5 and $10" stay ordinary text.
const MATH = /\$\$([\s\S]+?)\$\$|\\\[([\s\S]+?)\\\]|\\\(([\s\S]+?)\\\)|\$(?!\s)((?:\\\$|[^$\n])+?)(?<![\s\\])\$(?!\d)/g;

export function splitMath(text: string): TextPart[] {
  const parts: TextPart[] = [];
  let last = 0;
  for (const match of text.matchAll(MATH)) {
    if (match.index > last) parts.push({ kind: 'text', value: text.slice(last, match.index) });
    const block = match[1] ?? match[2];
    parts.push(block !== undefined ? { kind: 'block', value: block } : { kind: 'inline', value: match[3] ?? match[4] });
    last = match.index + match[0].length;
  }
  if (last < text.length) parts.push({ kind: 'text', value: text.slice(last) });
  return parts;
}

import { describe, expect, it } from 'vitest';
import { splitMath } from './math';

describe('splitMath', () => {
  it('finds inline and block formulas between ordinary text', () => {
    expect(splitMath('Giải $x^2=4$ với $$x>0$$ nhé')).toEqual([
      { kind: 'text', value: 'Giải ' },
      { kind: 'inline', value: 'x^2=4' },
      { kind: 'text', value: ' với ' },
      { kind: 'block', value: 'x>0' },
      { kind: 'text', value: ' nhé' },
    ]);
    expect(splitMath(String.raw`\(a\) \[b\]`).map((p) => p.kind)).toEqual(['inline', 'text', 'block']);
  });

  it('leaves prices and lone dollar signs alone', () => {
    for (const text of ['Vé $5 và $10', 'Giá 20$ một cuốn', 'Không có công thức', '$ x $']) {
      expect(splitMath(text)).toEqual([{ kind: 'text', value: text }]);
    }
  });
});

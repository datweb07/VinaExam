import katex from 'katex';
import 'katex/dist/katex.min.css';

/** KaTeX escapes its input and `trust: false` blocks links and HTML, so question text cannot inject markup. */
export default function KatexSpan({ value, isBlock }: { value: string; isBlock: boolean }) {
  const html = katex.renderToString(value, { displayMode: isBlock, throwOnError: false, trust: false, maxExpand: 200, maxSize: 20, strict: 'ignore' });
  return <span className={isBlock ? 'block max-w-full overflow-x-auto overflow-y-hidden' : undefined} dangerouslySetInnerHTML={{ __html: html }} />;
}

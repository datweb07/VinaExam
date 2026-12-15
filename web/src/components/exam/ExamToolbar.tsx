import { Calculator, Contrast, Minus, Plus, StickyNote } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { cn } from '../../lib/cn';
import { Button, Dialog, IconButton, Textarea } from '../ui';

interface ExamToolbarProps {
  fontScale: 'sm' | 'md' | 'lg';
  onFontScaleChange: (next: 'sm' | 'md' | 'lg') => void;
  highContrast: boolean;
  onToggleHighContrast: () => void;
  noteValue: string;
  onNoteChange: (value: string) => void;
}

const CALC_KEYS = [
  '7', '8', '9', '/',
  '4', '5', '6', '*',
  '1', '2', '3', '-',
  '0', '.', '=', '+',
];

function evaluateSimpleExpression(expr: string): string {
  const sanitized = expr.replace(/[^0-9+\-*/.() ]/g, '').trim();
  if (!sanitized) return '0';
  // Tokenize numbers and + - * / operators safely without eval().
  const tokens = sanitized.match(/(\d+(?:\.\d+)?|[+\-*/])/g);
  if (!tokens || tokens.length === 0) return '0';

  const values: number[] = [];
  const ops: string[] = [];

  const precedence = (op: string) => (op === '*' || op === '/' ? 2 : 1);
  const applyOp = () => {
    const b = values.pop();
    const a = values.pop();
    const op = ops.pop();
    if (a === undefined || b === undefined || !op) return;
    if (op === '+') values.push(a + b);
    else if (op === '-') values.push(a - b);
    else if (op === '*') values.push(a * b);
    else if (op === '/') values.push(b === 0 ? Number.NaN : a / b);
  };

  for (const tok of tokens) {
    if (/^\d/.test(tok)) {
      values.push(Number(tok));
    } else {
      while (ops.length > 0 && precedence(ops[ops.length - 1]) >= precedence(tok)) {
        applyOp();
      }
      ops.push(tok);
    }
  }
  while (ops.length > 0) applyOp();

  const result = values.pop();
  if (result === undefined || !Number.isFinite(result)) return 'Error';
  return String(Math.round(result * 1_000_000) / 1_000_000);
}

export function ExamToolbar({
  fontScale,
  onFontScaleChange,
  highContrast,
  onToggleHighContrast,
  noteValue,
  onNoteChange,
}: ExamToolbarProps) {
  const { t } = useTranslation();
  const [noteOpen, setNoteOpen] = useState(false);
  const [calcOpen, setCalcOpen] = useState(false);
  const [calcExpr, setCalcExpr] = useState('');

  function handleCalcPress(key: string) {
    if (key === '=') {
      setCalcExpr((prev) => evaluateSimpleExpression(prev));
    } else {
      setCalcExpr((prev) => (prev === 'Error' ? key : prev + key));
    }
  }

  return (
    <div className="space-y-2.5">
      <div className="flex flex-wrap items-center gap-1.5">
        <div
          role="group"
          aria-label={t('examPhase3.fontSizeLabel')}
          className="inline-flex items-center rounded-pill border border-border bg-surface p-0.5"
        >
          <IconButton
            aria-label={t('examPhase3.decreaseFont')}
            size="sm"
            disabled={fontScale === 'sm'}
            onClick={() => onFontScaleChange(fontScale === 'lg' ? 'md' : 'sm')}
          >
            <Minus className="h-3.5 w-3.5" />
          </IconButton>
          <span className="px-1.5 text-ds-xs font-medium text-fg-secondary">A</span>
          <IconButton
            aria-label={t('examPhase3.increaseFont')}
            size="sm"
            disabled={fontScale === 'lg'}
            onClick={() => onFontScaleChange(fontScale === 'sm' ? 'md' : 'lg')}
          >
            <Plus className="h-3.5 w-3.5" />
          </IconButton>
        </div>

        <Button
          variant="secondary"
          size="sm"
          leftIcon={<Contrast className="h-3.5 w-3.5" />}
          onClick={onToggleHighContrast}
          className={cn(highContrast && 'border-accent text-accent bg-accent-bg/50')}
        >
          {t('examPhase3.highContrast')}
        </Button>

        <Button
          variant="secondary"
          size="sm"
          leftIcon={<StickyNote className="h-3.5 w-3.5" />}
          onClick={() => setNoteOpen((v) => !v)}
          className={cn((noteOpen || noteValue.trim()) && 'border-accent text-accent bg-accent-bg/50')}
        >
          {t('examPhase3.questionNote')}
        </Button>

        <Button
          variant="secondary"
          size="sm"
          leftIcon={<Calculator className="h-3.5 w-3.5" />}
          onClick={() => setCalcOpen(true)}
        >
          {t('examPhase3.calculator')}
        </Button>
      </div>

      {noteOpen && (
        <div className="rounded-control border border-border bg-surface/60 p-3">
          <Textarea
            label={t('examPhase3.questionNoteHint')}
            rows={2}
            value={noteValue}
            onChange={(e) => onNoteChange(e.target.value)}
            placeholder={t('examPhase3.questionNotePlaceholder')}
          />
        </div>
      )}

      <Dialog
        open={calcOpen}
        onOpenChange={setCalcOpen}
        title={t('examPhase3.calculator')}
        size="sm"
      >
        <div className="space-y-3">
          <div className="rounded-control border border-border bg-surface px-3 py-2.5 text-right font-mono text-ds-lg font-semibold text-fg min-h-[44px] tabular-nums break-all">
            {calcExpr || '0'}
          </div>
          <div className="grid grid-cols-4 gap-2">
            {CALC_KEYS.map((k) => (
              <Button
                key={k}
                variant={k === '=' ? 'accent' : 'secondary'}
                onClick={() => handleCalcPress(k)}
                className="font-mono"
              >
                {k}
              </Button>
            ))}
          </div>
          <div className="flex justify-end gap-2">
            <Button variant="secondary" size="sm" onClick={() => setCalcExpr((p) => p.slice(0, -1))}>
              ⌫
            </Button>
            <Button variant="secondary" size="sm" onClick={() => setCalcExpr('')}>
              C
            </Button>
          </div>
        </div>
      </Dialog>
    </div>
  );
}

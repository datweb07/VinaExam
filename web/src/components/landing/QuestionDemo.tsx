import { ArrowRight, CheckCircle2, Laptop, RotateCcw, XCircle } from 'lucide-react';
import { AnimatePresence, m, useReducedMotion } from 'motion/react';
import { useState, type FormEvent } from 'react';
import { LANDING_FACTS, LANDING_MEDIA } from '../../config/landingFacts';
import { cn } from '../../lib/cn';
import { Badge, Button, Card } from '../ui';
import { MediaFrame } from './MediaFrame';
import { LANDING_DURATION, LANDING_EASE } from './motion';
import { Reveal } from './Reveal';

interface QuestionDemoProps {
  isEn: boolean;
}

type DemoQuestion =
  | {
    id: string;
    kind: 'single';
    typeLabelVi: string;
    typeLabelEn: string;
    promptVi: string;
    promptEn: string;
    options: Array<{ id: string; textVi: string; textEn: string }>;
    correctId: string;
    explanationVi: string;
    explanationEn: string;
  }
  | {
    id: string;
    kind: 'boolean';
    typeLabelVi: string;
    typeLabelEn: string;
    promptVi: string;
    promptEn: string;
    correctBool: boolean;
    explanationVi: string;
    explanationEn: string;
  }
  | {
    id: string;
    kind: 'fill';
    typeLabelVi: string;
    typeLabelEn: string;
    promptVi: string;
    promptEn: string;
    placeholderVi: string;
    placeholderEn: string;
    acceptedAnswers: string[];
    explanationVi: string;
    explanationEn: string;
  };

const DEMO_QUESTIONS: DemoQuestion[] = [
  {
    id: 'q1',
    kind: 'single',
    typeLabelVi: 'Một đáp án',
    typeLabelEn: 'Single choice',
    promptVi: 'Chọn động từ đúng: "Neither the teacher nor the students ____ ready for the quiz."',
    promptEn: 'Choose the correct verb: "Neither the teacher nor the students ____ ready for the quiz."',
    options: [
      { id: 'a', textVi: 'was', textEn: 'was' },
      { id: 'b', textVi: 'were', textEn: 'were' },
      { id: 'c', textVi: 'is', textEn: 'is' },
      { id: 'd', textVi: 'has been', textEn: 'has been' },
    ],
    correctId: 'b',
    explanationVi: 'Với cấu trúc "Neither A nor B", động từ chia theo chủ ngữ gần nhất ("students" số nhiều).',
    explanationEn: 'With "Neither A nor B", the verb agrees with the nearer subject ("students", plural).',
  },
  {
    id: 'q2',
    kind: 'boolean',
    typeLabelVi: 'Đúng / Sai',
    typeLabelEn: 'True / False',
    promptVi: 'Mọi số nguyên tố lớn hơn 2 đều là số lẻ.',
    promptEn: 'Every prime number greater than 2 is an odd number.',
    correctBool: true,
    explanationVi: 'Đúng - mọi số chẵn lớn hơn 2 đều chia hết cho 2 nên không phải số nguyên tố.',
    explanationEn: 'True - any even integer greater than 2 is divisible by 2 and therefore composite.',
  },
  {
    id: 'q3',
    kind: 'fill',
    typeLabelVi: 'Điền khuyết',
    typeLabelEn: 'Fill in the blank',
    promptVi: 'Giải phương trình bậc nhất: Nếu 3x + 5 = 20 thì x bằng bao nhiêu?',
    promptEn: 'Solve the linear equation: If 3x + 5 = 20, what is the value of x?',
    placeholderVi: 'Nhập một số nguyên...',
    placeholderEn: 'Enter a whole number...',
    acceptedAnswers: ['5'],
    explanationVi: 'Trừ 5 ở cả hai vế được 3x = 15, sau đó chia cho 3 ta được x = 5.',
    explanationEn: 'Subtract 5 from both sides to get 3x = 15, then divide by 3 to get x = 5.',
  },
];

export default function QuestionDemo({ isEn }: QuestionDemoProps) {
  const reduced = useReducedMotion();
  const [index, setIndex] = useState(0);
  const [selectedChoice, setSelectedChoice] = useState<string | null>(null);
  const [fillValue, setFillValue] = useState('');
  const [submitted, setSubmitted] = useState(false);

  const current = DEMO_QUESTIONS[index];
  const media = LANDING_MEDIA.studentExam;

  const isCorrect = (() => {
    if (!submitted) return false;
    if (current.kind === 'single') return selectedChoice === current.correctId;
    if (current.kind === 'boolean') return selectedChoice === String(current.correctBool);
    return current.acceptedAnswers.includes(fillValue.trim());
  })();

  const handleSelectChoice = (choiceId: string) => {
    if (submitted) return;
    setSelectedChoice(choiceId);
    setSubmitted(true);
  };

  const handleFillSubmit = (e: FormEvent) => {
    e.preventDefault();
    if (!fillValue.trim() || submitted) return;
    setSubmitted(true);
  };

  const handleNext = () => {
    setIndex((prev) => (prev + 1) % DEMO_QUESTIONS.length);
    setSelectedChoice(null);
    setFillValue('');
    setSubmitted(false);
  };

  const handleReset = () => {
    setIndex(0);
    setSelectedChoice(null);
    setFillValue('');
    setSubmitted(false);
  };

  const isLast = index === DEMO_QUESTIONS.length - 1;

  return (
    <section id="demo" className="scroll-mt-20 border-y border-border bg-surface py-20 sm:py-24">
      <div className="mx-auto max-w-6xl px-4 sm:px-6">
        <div className="grid gap-10 lg:grid-cols-12 lg:items-center">
          {/* Left: Context + Student Exam Photo */}
          <Reveal className="space-y-5 lg:col-span-5">
            <div className="space-y-2">
              <p className="text-ds-xs font-semibold uppercase tracking-[0.14em] text-accent">
                {isEn ? 'Interactive preview' : 'Trải nghiệm trực tiếp'}
              </p>
              <h2 className="text-ds-xl sm:text-ds-2xl font-semibold tracking-tight text-fg">
                {isEn ? 'Try answering a question' : 'Thử làm một câu hỏi'}
              </h2>
              <p className="text-ds-sm text-fg-secondary leading-relaxed">
                {isEn
                  ? `Experience 3 of our ${LANDING_FACTS.questionTypes} question formats right here - no account needed.`
                  : `Thử nhanh 3 trong ${LANDING_FACTS.questionTypes} dạng câu hỏi mà học viên sẽ làm trên VinaExam, không cần đăng nhập.`}
              </p>
            </div>

            <MediaFrame
              src={media.src}
              alt={isEn ? media.altEn : media.altVi}
              width={media.width}
              height={media.height}
              aspectClass={media.aspectClass}
              placeholderLabel={isEn ? media.placeholderEn : media.placeholderVi}
              icon={<Laptop className="h-5 w-5" aria-hidden="true" />}
            />
          </Reveal>

          {/* Right: Interactive Question Card */}
          <Reveal delay={0.08} className="lg:col-span-7">
            <Card padding="lg" className="bg-bg space-y-5">
              <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border pb-3.5">
                <div className="flex items-center gap-2">
                  <Badge tone="accent">
                    {isEn ? current.typeLabelEn : current.typeLabelVi}
                  </Badge>
                  <span className="text-ds-xs text-fg-secondary tabular-nums">
                    {isEn
                      ? `Sample ${index + 1} / ${DEMO_QUESTIONS.length}`
                      : `Câu ${index + 1} / ${DEMO_QUESTIONS.length}`}
                  </span>
                </div>
                {/* <span className="text-[11px] text-fg-secondary">
                  {isEn ? 'Client-side demo' : 'Minh họa tương tác'}
                </span> */}
              </div>

              <AnimatePresence mode="wait">
                <m.div
                  key={current.id}
                  initial={reduced ? false : { opacity: 0, y: 10 }}
                  animate={{ opacity: 1, y: 0 }}
                  exit={reduced ? undefined : { opacity: 0, y: -8 }}
                  transition={{ duration: LANDING_DURATION.fast, ease: LANDING_EASE }}
                  className="space-y-4"
                >
                  <h3 className="text-ds-base font-semibold text-fg leading-snug">
                    {isEn ? current.promptEn : current.promptVi}
                  </h3>

                  {current.kind === 'single' && (
                    <div className="grid gap-2.5 sm:grid-cols-2" role="group" aria-label={isEn ? 'Answer options' : 'Các đáp án'}>
                      {current.options.map((opt, idx) => {
                        const letter = String.fromCharCode(65 + idx);
                        const isPicked = selectedChoice === opt.id;
                        const isRightOpt = opt.id === current.correctId;

                        let stateClasses = 'border-border bg-bg text-fg hover:border-accent hover:bg-surface';
                        if (submitted && isRightOpt) {
                          stateClasses = 'border-success bg-success-bg text-success font-medium';
                        } else if (submitted && isPicked && !isRightOpt) {
                          stateClasses = 'border-danger bg-danger-bg text-danger font-medium';
                        }

                        return (
                          <button
                            key={opt.id}
                            type="button"
                            disabled={submitted}
                            onClick={() => handleSelectChoice(opt.id)}
                            className={cn(
                              'flex items-center justify-between gap-2.5 rounded-control border px-3.5 py-3 text-left text-ds-sm transition-colors',
                              'disabled:cursor-default',
                              stateClasses
                            )}
                          >
                            <span className="flex items-center gap-2.5">
                              <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full border border-current/25 text-ds-xs font-semibold">
                                {letter}
                              </span>
                              <span>{isEn ? opt.textEn : opt.textVi}</span>
                            </span>
                            {submitted && isRightOpt && <CheckCircle2 className="h-4 w-4 shrink-0" aria-hidden="true" />}
                            {submitted && isPicked && !isRightOpt && <XCircle className="h-4 w-4 shrink-0" aria-hidden="true" />}
                          </button>
                        );
                      })}
                    </div>
                  )}

                  {current.kind === 'boolean' && (
                    <div className="grid grid-cols-2 gap-3" role="group" aria-label={isEn ? 'True or False' : 'Đúng hoặc Sai'}>
                      {[
                        { id: 'true', label: isEn ? 'True' : 'Đúng' },
                        { id: 'false', label: isEn ? 'False' : 'Sai' },
                      ].map((opt) => {
                        const isPicked = selectedChoice === opt.id;
                        const isRightOpt = opt.id === String(current.correctBool);

                        let stateClasses = 'border-border bg-bg text-fg hover:border-accent hover:bg-surface';
                        if (submitted && isRightOpt) {
                          stateClasses = 'border-success bg-success-bg text-success font-medium';
                        } else if (submitted && isPicked && !isRightOpt) {
                          stateClasses = 'border-danger bg-danger-bg text-danger font-medium';
                        }

                        return (
                          <button
                            key={opt.id}
                            type="button"
                            disabled={submitted}
                            onClick={() => handleSelectChoice(opt.id)}
                            className={cn(
                              'flex items-center justify-center gap-2 rounded-control border px-4 py-3.5 text-ds-sm font-medium transition-colors',
                              'disabled:cursor-default',
                              stateClasses
                            )}
                          >
                            <span>{opt.label}</span>
                            {submitted && isRightOpt && <CheckCircle2 className="h-4 w-4 shrink-0" aria-hidden="true" />}
                            {submitted && isPicked && !isRightOpt && <XCircle className="h-4 w-4 shrink-0" aria-hidden="true" />}
                          </button>
                        );
                      })}
                    </div>
                  )}

                  {current.kind === 'fill' && (
                    <form onSubmit={handleFillSubmit} className="flex flex-col sm:flex-row gap-2.5">
                      <label htmlFor="demo-fill-input" className="sr-only">
                        {isEn ? 'Your answer' : 'Đáp án của bạn'}
                      </label>
                      <input
                        id="demo-fill-input"
                        type="text"
                        inputMode="numeric"
                        value={fillValue}
                        disabled={submitted}
                        onChange={(e) => setFillValue(e.target.value)}
                        placeholder={isEn ? current.placeholderEn : current.placeholderVi}
                        className={cn(
                          'h-10 flex-1 rounded-control border bg-bg px-3.5 text-ds-sm text-fg placeholder:text-fg-disabled',
                          submitted
                            ? isCorrect
                              ? 'border-success bg-success-bg'
                              : 'border-danger bg-danger-bg'
                            : 'border-border-strong'
                        )}
                      />
                      <Button type="submit" variant="primary" disabled={submitted || !fillValue.trim()}>
                        {isEn ? 'Check answer' : 'Kiểm tra'}
                      </Button>
                    </form>
                  )}

                  {/* Accessible Live Result Feedback */}
                  <div aria-live="polite" className="min-h-[68px]">
                    {submitted ? (
                      <div
                        className={cn(
                          'rounded-control border p-3.5 space-y-1.5',
                          isCorrect
                            ? 'border-success bg-success-bg text-success'
                            : 'border-danger bg-danger-bg text-danger'
                        )}
                      >
                        <div className="flex items-center gap-2 text-ds-sm font-semibold">
                          {isCorrect ? (
                            <>
                              <CheckCircle2 className="h-4 w-4 shrink-0" aria-hidden="true" />
                              <span>{isEn ? 'Correct answer' : 'Chính xác'}</span>
                            </>
                          ) : (
                            <>
                              <XCircle className="h-4 w-4 shrink-0" aria-hidden="true" />
                              <span>{isEn ? 'Not quite right' : 'Chưa chính xác'}</span>
                            </>
                          )}
                        </div>
                        <p className="text-ds-xs text-fg leading-relaxed">
                          {isEn ? current.explanationEn : current.explanationVi}
                        </p>
                      </div>
                    ) : (
                      <p className="text-ds-xs text-fg-secondary pt-2">
                        {isEn
                          ? 'Select or submit an answer to see instant grading and explanation.'
                          : 'Chọn hoặc nhập đáp án để xem chấm điểm tức thì và lời giải thích.'}
                      </p>
                    )}
                  </div>
                </m.div>
              </AnimatePresence>

              {/* Footer Controls */}
              <div className="flex items-center justify-between gap-3 border-t border-border pt-4">
                <div className="flex items-center gap-1.5" aria-hidden="true">
                  {DEMO_QUESTIONS.map((q, idx) => (
                    <span
                      key={q.id}
                      className={cn(
                        'h-1.5 rounded-pill transition-all',
                        idx === index ? 'w-6 bg-accent-solid' : 'w-2 bg-border'
                      )}
                    />
                  ))}
                </div>

                <div className="flex items-center gap-2">
                  {submitted && isLast && (
                    <Button variant="secondary" size="sm" onClick={handleReset} leftIcon={<RotateCcw className="h-3.5 w-3.5" />}>
                      {isEn ? 'Try again' : 'Làm lại'}
                    </Button>
                  )}
                  <Button
                    variant="primary"
                    size="sm"
                    onClick={handleNext}
                    rightIcon={<ArrowRight className="h-3.5 w-3.5" />}
                  >
                    {isLast
                      ? isEn
                        ? 'Back to question 1'
                        : 'Về câu 1'
                      : isEn
                        ? 'Next question'
                        : 'Câu tiếp theo'}
                  </Button>
                </div>
              </div>
            </Card>
          </Reveal>
        </div>
      </div>
    </section>
  );
}

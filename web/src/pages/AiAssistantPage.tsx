import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, BookOpenCheck, Check, ClipboardCheck, Copy, Sparkles, Wand2 } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, Card, Input, Select, Tabs, useToast } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';

interface AiQuotaStatus {
  isConfigured: boolean;
  provider: string;
  model: string;
  planCode: string;
  planName: string;
  hasAiAccess: boolean;
  monthlyLimit: number;
  usedThisMonth: number;
  remainingThisMonth: number;
  yearMonth: string;
}

interface GeneratedQuestion {
  stem: string;
  difficulty: string;
  options: Array<{ text: string; isCorrect: boolean }>;
  explanation?: string | null;
}

interface GenerateQuestionsResult {
  questions: GeneratedQuestion[];
  provider: string;
  model: string;
  promptTokens: number;
  completionTokens: number;
  remainingQuota: number;
}

interface EssayGradingResult {
  suggestedScore: number;
  maxScore: number;
  feedback: string;
  strengths: string[];
  improvements: string[];
  provider: string;
  model: string;
  remainingQuota: number;
}

interface StudyPlanResult {
  summary: string;
  markdownPlan: string;
  provider: string;
  model: string;
  remainingQuota: number;
}

export function AiAssistantPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const isTeacherOrAdmin = user?.role === 'Admin' || user?.role === 'Teacher';

  // Question generator state
  const [subjectName, setSubjectName] = useState('IELTS Foundation');
  const [topicName, setTopicName] = useState('Grammar & Tenses');
  const [difficulty, setDifficulty] = useState('Medium');
  const [count, setCount] = useState('5');
  const [extraInstructions, setExtraInstructions] = useState('');
  const [generated, setGenerated] = useState<GenerateQuestionsResult | null>(null);

  // Essay grading state
  const [questionPrompt, setQuestionPrompt] = useState('');
  const [rubric, setRubric] = useState('');
  const [studentAnswer, setStudentAnswer] = useState('');
  const [maxScore, setMaxScore] = useState('10');
  const [gradingResult, setGradingResult] = useState<EssayGradingResult | null>(null);

  // Study plan state
  const [goal, setGoal] = useState('');
  const [weakTopics, setWeakTopics] = useState('');
  const [hoursPerWeek, setHoursPerWeek] = useState('6');
  const [weeks, setWeeks] = useState('4');
  const [studyPlanResult, setStudyPlanResult] = useState<StudyPlanResult | null>(null);

  const quotaQuery = useQuery({
    queryKey: ['ai-quota-status'],
    queryFn: async () => (await api.get<AiQuotaStatus>('/ai/quota')).data,
  });

  const generateQuestionsMutation = useMutation({
    mutationFn: async () => {
      const { data } = await api.post<GenerateQuestionsResult>('/ai/generate-questions', {
        subjectName: subjectName.trim(),
        topicName: topicName.trim(),
        difficulty,
        count: Number(count) || 5,
        language: isEn ? 'en' : 'vi',
        additionalInstructions: extraInstructions.trim() || null,
      });
      return data;
    },
    onSuccess: (res) => {
      setGenerated(res);
      void queryClient.invalidateQueries({ queryKey: ['ai-quota-status'] });
      toast({
        tone: 'success',
        title: isEn ? `Generated ${res.questions.length} questions.` : `Đã sinh ${res.questions.length} câu hỏi.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const assistGradingMutation = useMutation({
    mutationFn: async () => {
      const { data } = await api.post<EssayGradingResult>('/ai/assist-grading', {
        questionPrompt: questionPrompt.trim(),
        rubric: rubric.trim(),
        studentAnswer: studentAnswer.trim(),
        maxScore: Number(maxScore) || 10,
        language: isEn ? 'en' : 'vi',
      });
      return data;
    },
    onSuccess: (res) => {
      setGradingResult(res);
      void queryClient.invalidateQueries({ queryKey: ['ai-quota-status'] });
      toast({ tone: 'success', title: isEn ? 'AI grading suggestion ready.' : 'Đã có gợi ý chấm điểm từ AI.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const studyPlanMutation = useMutation({
    mutationFn: async () => {
      const { data } = await api.post<StudyPlanResult>('/ai/study-plan', {
        goal: goal.trim(),
        weakTopics: weakTopics
          .split(',')
          .map((t) => t.trim())
          .filter(Boolean),
        hoursPerWeek: Number(hoursPerWeek) || 6,
        weeks: Number(weeks) || 4,
        language: isEn ? 'en' : 'vi',
      });
      return data;
    },
    onSuccess: (res) => {
      setStudyPlanResult(res);
      void queryClient.invalidateQueries({ queryKey: ['ai-quota-status'] });
      toast({ tone: 'success', title: isEn ? 'Personalized study plan created.' : 'Đã tạo lộ trình ôn tập cá nhân hóa.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const quota = quotaQuery.data;
  const canInvoke = Boolean(quota?.hasAiAccess && quota?.isConfigured && quota.remainingThisMonth > 0);
  const usagePct = quota && quota.monthlyLimit > 0
    ? Math.min(100, Math.round((quota.usedThisMonth / quota.monthlyLimit) * 100))
    : 0;

  function handleGenerateQuestions(e: FormEvent) {
    e.preventDefault();
    generateQuestionsMutation.mutate();
  }

  function handleAssistGrading(e: FormEvent) {
    e.preventDefault();
    assistGradingMutation.mutate();
  }

  function handleStudyPlan(e: FormEvent) {
    e.preventDefault();
    studyPlanMutation.mutate();
  }

  const questionGenTab = (
    <div className="space-y-4">
      <Card>
        <form onSubmit={handleGenerateQuestions} className="space-y-4">
          <div className="grid gap-4 sm:grid-cols-2">
            <Input
              label={isEn ? 'Subject' : 'Môn học / Khóa học'}
              required
              value={subjectName}
              onChange={(e) => setSubjectName(e.target.value)}
            />
            <Input
              label={isEn ? 'Topic' : 'Chủ đề'}
              required
              value={topicName}
              onChange={(e) => setTopicName(e.target.value)}
            />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <Select
              label={isEn ? 'Difficulty' : 'Độ khó'}
              value={difficulty}
              onValueChange={setDifficulty}
              options={[
                { value: 'Easy', label: isEn ? 'Easy' : 'Dễ' },
                { value: 'Medium', label: isEn ? 'Medium' : 'Trung bình' },
                { value: 'Hard', label: isEn ? 'Hard' : 'Khó' },
              ]}
            />
            <Input
              label={isEn ? 'Question count (1-10)' : 'Số lượng câu hỏi (1-10)'}
              type="number"
              min={1}
              max={10}
              value={count}
              onChange={(e) => setCount(e.target.value)}
            />
          </div>
          <Input
            label={isEn ? 'Additional instructions (optional)' : 'Yêu cầu bổ sung (tùy chọn)'}
            value={extraInstructions}
            onChange={(e) => setExtraInstructions(e.target.value)}
            placeholder={isEn ? 'Focus on academic vocabulary...' : 'Tập trung vào ngữ cảnh giao tiếp thực tế...'}
          />
          <Button
            type="submit"
            leftIcon={<Wand2 className="h-4 w-4" />}
            loading={generateQuestionsMutation.isPending}
            disabled={!canInvoke}
          >
            {isEn ? 'Generate MCQ Drafts' : 'Sinh bộ câu hỏi trắc nghiệm'}
          </Button>
        </form>
      </Card>

      {generated && (
        <Card className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h3 className="text-ds-base font-semibold text-fg">
                {isEn ? `Generated Questions (${generated.questions.length})` : `Kết quả sinh câu hỏi (${generated.questions.length})`}
              </h3>
              <p className="text-ds-xs text-fg-secondary font-mono">
                {generated.provider} · {generated.model} · {generated.promptTokens + generated.completionTokens} tokens
              </p>
            </div>
            <Button
              size="sm"
              variant="secondary"
              leftIcon={<Copy className="h-3.5 w-3.5" />}
              onClick={() => {
                navigator.clipboard.writeText(JSON.stringify(generated.questions, null, 2));
                toast({ tone: 'success', title: isEn ? 'Copied JSON to clipboard.' : 'Đã sao chép JSON câu hỏi.' });
              }}
            >
              {isEn ? 'Copy JSON' : 'Sao chép JSON'}
            </Button>
          </div>

          <div className="space-y-3">
            {generated.questions.map((q, idx) => (
              <div key={idx} className="rounded-control border border-border bg-surface/50 p-3.5 space-y-2">
                <div className="flex items-start justify-between gap-2">
                  <p className="text-ds-sm font-medium text-fg">
                    {idx + 1}. {q.stem}
                  </p>
                  <Badge tone="neutral">{q.difficulty}</Badge>
                </div>
                <ul className="space-y-1 text-ds-xs">
                  {q.options.map((opt, oi) => (
                    <li
                      key={oi}
                      className={`flex items-center gap-2 ${opt.isCorrect ? 'font-semibold text-success' : 'text-fg-secondary'}`}
                    >
                      {opt.isCorrect ? <Check className="h-3.5 w-3.5 shrink-0" /> : <span className="w-3.5" />}
                      <span>{opt.text}</span>
                    </li>
                  ))}
                </ul>
                {q.explanation && (
                  <p className="text-ds-xs text-fg-secondary border-t border-border pt-2">
                    <strong>{isEn ? 'Explanation:' : 'Giải thích:'}</strong> {q.explanation}
                  </p>
                )}
              </div>
            ))}
          </div>
        </Card>
      )}
    </div>
  );

  const gradingTab = (
    <div className="space-y-4">
      <Card>
        <form onSubmit={handleAssistGrading} className="space-y-4">
          <div className="grid gap-4 sm:grid-cols-[1fr_140px]">
            <Input
              label={isEn ? 'Essay Prompt' : 'Đề bài tự luận'}
              required
              value={questionPrompt}
              onChange={(e) => setQuestionPrompt(e.target.value)}
            />
            <Input
              label={isEn ? 'Max Score' : 'Điểm tối đa'}
              type="number"
              min={1}
              max={100}
              value={maxScore}
              onChange={(e) => setMaxScore(e.target.value)}
            />
          </div>
          <label className="block space-y-1.5 text-ds-sm">
            <span className="font-medium text-fg">{isEn ? 'Grading Rubric' : 'Tiêu chí chấm điểm (Rubric)'}</span>
            <textarea
              required
              rows={3}
              value={rubric}
              onChange={(e) => setRubric(e.target.value)}
              className="w-full rounded-control border border-border bg-bg px-3 py-2 text-ds-sm text-fg focus:border-primary focus:outline-none"
            />
          </label>
          <label className="block space-y-1.5 text-ds-sm">
            <span className="font-medium text-fg">{isEn ? 'Student Submission' : 'Bài làm của học viên'}</span>
            <textarea
              required
              rows={5}
              value={studentAnswer}
              onChange={(e) => setStudentAnswer(e.target.value)}
              className="w-full rounded-control border border-border bg-bg px-3 py-2 text-ds-sm text-fg focus:border-primary focus:outline-none"
            />
          </label>
          <Button
            type="submit"
            leftIcon={<ClipboardCheck className="h-4 w-4" />}
            loading={assistGradingMutation.isPending}
            disabled={!canInvoke}
          >
            {isEn ? 'Get Grading Suggestion' : 'Phân tích & Gợi ý điểm'}
          </Button>
        </form>
      </Card>

      {gradingResult && (
        <Card className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h3 className="text-ds-base font-semibold text-fg">
              {isEn ? 'Suggested Score:' : 'Điểm gợi ý:'}{' '}
              <span className="text-primary">
                {gradingResult.suggestedScore} / {gradingResult.maxScore}
              </span>
            </h3>
            <span className="text-ds-xs font-mono text-fg-secondary">
              {gradingResult.provider} · {gradingResult.model}
            </span>
          </div>
          <p className="text-ds-sm text-fg">{gradingResult.feedback}</p>
          <div className="grid gap-3 sm:grid-cols-2 text-ds-xs">
            <div className="rounded-control bg-success/10 p-3 space-y-1">
              <p className="font-semibold text-success">{isEn ? 'Strengths' : 'Điểm mạnh'}</p>
              <ul className="list-disc pl-4 space-y-0.5 text-fg">
                {gradingResult.strengths.map((s, i) => (
                  <li key={i}>{s}</li>
                ))}
              </ul>
            </div>
            <div className="rounded-control bg-warning/10 p-3 space-y-1">
              <p className="font-semibold text-warning">{isEn ? 'Areas to Improve' : 'Cần cải thiện'}</p>
              <ul className="list-disc pl-4 space-y-0.5 text-fg">
                {gradingResult.improvements.map((s, i) => (
                  <li key={i}>{s}</li>
                ))}
              </ul>
            </div>
          </div>
        </Card>
      )}
    </div>
  );

  const studyPlanTab = (
    <div className="space-y-4">
      <Card>
        <form onSubmit={handleStudyPlan} className="space-y-4">
          <Input
            label={isEn ? 'Learning Goal' : 'Mục tiêu học tập'}
            required
            value={goal}
            onChange={(e) => setGoal(e.target.value)}
            placeholder={isEn ? 'Reach IELTS 6.5 in 4 weeks' : 'Đạt IELTS 6.5 trong 4 tuần'}
          />
          <Input
            label={isEn ? 'Weak topics (comma-separated)' : 'Chủ đề còn yếu (ngăn cách bằng dấu phẩy)'}
            required
            value={weakTopics}
            onChange={(e) => setWeakTopics(e.target.value)}
            placeholder="Listening Part 3, Reading True/False/Not Given, Writing Task 2"
          />
          <div className="grid gap-4 sm:grid-cols-2">
            <Input
              label={isEn ? 'Hours / week' : 'Số giờ / tuần'}
              type="number"
              min={1}
              max={60}
              value={hoursPerWeek}
              onChange={(e) => setHoursPerWeek(e.target.value)}
            />
            <Input
              label={isEn ? 'Duration (weeks)' : 'Thời lượng (tuần)'}
              type="number"
              min={1}
              max={24}
              value={weeks}
              onChange={(e) => setWeeks(e.target.value)}
            />
          </div>
          <Button
            type="submit"
            leftIcon={<BookOpenCheck className="h-4 w-4" />}
            loading={studyPlanMutation.isPending}
            disabled={!canInvoke}
          >
            {isEn ? 'Generate Study Plan' : 'Tạo lộ trình ôn tập'}
          </Button>
        </form>
      </Card>

      {studyPlanResult && (
        <Card className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h3 className="text-ds-base font-semibold text-fg">{studyPlanResult.summary}</h3>
            <span className="text-ds-xs font-mono text-fg-secondary">
              {studyPlanResult.provider} · {studyPlanResult.model}
            </span>
          </div>
          <pre className="whitespace-pre-wrap rounded-control bg-surface p-4 text-ds-xs font-sans leading-relaxed text-fg">
            {studyPlanResult.markdownPlan}
          </pre>
        </Card>
      )}
    </div>
  );

  const tabItems = isTeacherOrAdmin
    ? [
        { value: 'questions', label: isEn ? 'Question Generator' : 'Sinh câu hỏi', content: questionGenTab },
        { value: 'grading', label: isEn ? 'Essay Grading Assist' : 'Gợi ý chấm tự luận', content: gradingTab },
        { value: 'study-plan', label: isEn ? 'Study Plan' : 'Lộ trình ôn tập', content: studyPlanTab },
      ]
    : [{ value: 'study-plan', label: isEn ? 'Study Plan' : 'Lộ trình ôn tập', content: studyPlanTab }];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-ds-xl font-semibold text-fg flex items-center gap-2">
          <Sparkles className="h-5 w-5 text-primary" />
          {isEn ? 'AI Academic Assistant (Max)' : 'Trợ lý AI Học thuật (Gói Max)'}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {isEn
            ? 'Powered by your environment-configured AI provider (OpenRouter, Groq, Gemini, or OpenAI).'
            : 'Kết nối trực tiếp mô hình AI thật qua cấu hình môi trường (OpenRouter, Groq, Gemini hoặc OpenAI).'}
        </p>
      </div>

      {/* Quota & provider status card */}
      {quota && (
        <Card className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="flex flex-wrap items-center gap-2">
              <Badge tone={quota.hasAiAccess ? 'success' : 'warning'}>
                {isEn ? `Plan: ${quota.planName}` : `Gói: ${quota.planName}`}
              </Badge>
              <Badge tone={quota.isConfigured ? 'success' : 'danger'}>
                {quota.isConfigured
                  ? `${quota.provider} · ${quota.model}`
                  : isEn
                    ? 'AI API Key not configured'
                    : 'Chưa cấu hình Ai__ApiKey'}
              </Badge>
            </div>
            <span className="text-ds-xs text-fg-secondary">
              {quota.yearMonth}: <strong>{quota.usedThisMonth}</strong> / {quota.monthlyLimit}{' '}
              {isEn ? 'requests' : 'lượt'}
            </span>
          </div>

          {quota.monthlyLimit > 0 && (
            <div className="h-2 w-full rounded-full bg-border overflow-hidden">
              <div className="h-full bg-primary transition-all" style={{ width: `${usagePct}%` }} />
            </div>
          )}

          {!quota.hasAiAccess && (
            <div className="flex flex-wrap items-center justify-between gap-3 rounded-control border border-warning/40 bg-warning/10 p-3 text-ds-xs">
              <div className="flex items-center gap-2 text-fg">
                <AlertTriangle className="h-4 w-4 text-warning shrink-0" />
                <span>
                  {isEn
                    ? 'AI Academic Assistant requires the Max subscription plan (500 requests/month).'
                    : 'Trợ lý AI Học thuật yêu cầu gói Max (500 lượt AI/tháng).'}
                </span>
              </div>
              {user?.role === 'Admin' && (
                <Link
                  to={to('/admin/billing')}
                  className="inline-flex items-center rounded-pill bg-primary px-3 py-1 font-medium text-primary-fg hover:opacity-90"
                >
                  {isEn ? 'Upgrade to Max' : 'Nâng cấp gói Max'}
                </Link>
              )}
            </div>
          )}

          {quota.hasAiAccess && !quota.isConfigured && (
            <div className="rounded-control border border-danger/40 bg-danger/10 p-3 text-ds-xs text-fg">
              {isEn
                ? 'Set Ai__ApiKey, Ai__BaseUrl, and Ai__Model in your server environment variables (OpenRouter, Groq, Gemini, or OpenAI) to enable live AI completions.'
                : 'Vui lòng cấu hình biến môi trường Ai__ApiKey, Ai__BaseUrl và Ai__Model trên server (OpenRouter, Groq, Gemini hoặc OpenAI) để kích hoạt gọi AI thật.'}
            </div>
          )}
        </Card>
      )}

      <Tabs defaultValue={tabItems[0].value} items={tabItems} />
    </div>
  );
}

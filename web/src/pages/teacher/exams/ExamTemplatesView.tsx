import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Clock, FileStack, Plus } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  Dialog,
  EmptyState,
  Input,
  Select,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassGroupDto, ExamSummaryDto } from '../../../lib/types';
import type { CreateExamFromTemplatePayload } from './types';

interface ExamTemplatesViewProps {
  exams: ExamSummaryDto[];
  classes: ClassGroupDto[];
  onCreatedFromTemplate: (examId: string) => void;
}

export function ExamTemplatesView({
  exams,
  classes,
  onCreatedFromTemplate,
}: ExamTemplatesViewProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isVi = locale === 'vi';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const templates = exams.filter((e) => e.isTemplate === true);

  const [selectedTemplate, setSelectedTemplate] = useState<ExamSummaryDto | null>(null);
  const [title, setTitle] = useState('');
  const [startsAt, setStartsAt] = useState('');
  const [endsAt, setEndsAt] = useState('');
  const [assignedClassId, setAssignedClassId] = useState('');
  const [formError, setFormError] = useState<string | null>(null);

  const createFromTemplateMutation = useMutation({
    mutationFn: async () => {
      if (!selectedTemplate) throw new Error('Template is required.');
      const payload: CreateExamFromTemplatePayload = {
        title: title.trim(),
        startsAt: startsAt ? new Date(startsAt).toISOString() : null,
        endsAt: endsAt ? new Date(endsAt).toISOString() : null,
        assignedClassGroupId: assignedClassId || null,
      };
      const res = await api.post<{ id: string }>(
        `/exams/from-template/${selectedTemplate.id}`,
        payload
      );
      return res.data;
    },
    onSuccess: (data) => {
      toast({
        tone: 'success',
        title: isVi ? 'Đã tạo đề thi từ mẫu thành công' : 'Exam created from template',
      });
      setSelectedTemplate(null);
      setTitle('');
      setStartsAt('');
      setEndsAt('');
      setAssignedClassId('');
      setFormError(null);
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
      if (data?.id) {
        onCreatedFromTemplate(data.id);
      }
    },
    onError: (err) => setFormError(extractErrorMessage(err)),
  });

  function openTemplateDialog(template: ExamSummaryDto) {
    setSelectedTemplate(template);
    setTitle(`${template.title} - ${new Date().toLocaleDateString(isVi ? 'vi-VN' : 'en-US')}`);
    setStartsAt('');
    setEndsAt('');
    setAssignedClassId(template.assignedClassGroupId ?? '');
    setFormError(null);
  }

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (!title.trim()) return;
    setFormError(null);
    createFromTemplateMutation.mutate();
  }

  if (templates.length === 0) {
    return (
      <EmptyState
        icon={<FileStack className="h-5 w-5" />}
        title={isVi ? 'Chưa có mẫu đề thi nào' : 'No exam templates yet'}
        description={
          isVi
            ? 'Đánh dấu "Lưu làm mẫu đề thi" khi tạo đề thi mới để tái sử dụng nhanh tại đây.'
            : 'Check "Save as exam template" when creating an exam to reuse it from this library.'
        }
      />
    );
  }

  return (
    <>
      <div className="grid gap-3 md:grid-cols-2">
        {templates.map((tpl) => (
          <Card key={tpl.id} padding="md" className="space-y-3">
            <div className="flex items-start justify-between gap-3">
              <div className="min-w-0">
                <div className="text-ds-xs font-medium text-fg-secondary">{tpl.subjectName}</div>
                <div className="mt-0.5 text-ds-base font-semibold text-fg truncate">{tpl.title}</div>
                <div className="mt-2 flex flex-wrap items-center gap-3 text-ds-xs text-fg-secondary">
                  <span>{t('dashboard.student.questionsCount', { count: tpl.totalQuestions })}</span>
                  <span className="inline-flex items-center gap-1">
                    <Clock className="h-3 w-3" aria-hidden="true" />
                    {tpl.durationMinutes} {t('dashboard.student.minutes')}
                  </span>
                  <span>
                    {t('dashboard.student.passScore', {
                      score: tpl.passScore,
                      total: tpl.totalPoints,
                    })}
                  </span>
                </div>
              </div>
              <Badge tone="info">{t('phase21.template')}</Badge>
            </div>

            <div className="flex justify-end pt-1 border-t border-border-subtle">
              <Button
                variant="primary"
                size="sm"
                leftIcon={<Plus className="h-3.5 w-3.5" />}
                onClick={() => openTemplateDialog(tpl)}
              >
                {isVi ? 'Tạo đề từ mẫu này' : 'Create Exam from Template'}
              </Button>
            </div>
          </Card>
        ))}
      </div>

      <Dialog
        open={Boolean(selectedTemplate)}
        onOpenChange={(open) => {
          if (!open) {
            setSelectedTemplate(null);
            setFormError(null);
          }
        }}
        title={isVi ? 'Tạo đề thi từ mẫu' : 'Create Exam from Template'}
        description={selectedTemplate ? `${selectedTemplate.subjectName} · ${selectedTemplate.title}` : undefined}
        size="md"
      >
        <form onSubmit={handleSubmit} className="space-y-4">
          <Input
            label={t('exams.teacher.examTitle')}
            required
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            placeholder={t('exams.teacher.examTitlePlaceholder')}
          />

          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={t('lms.startsAt')}
              type="datetime-local"
              value={startsAt}
              onChange={(e) => setStartsAt(e.target.value)}
            />
            <Input
              label={t('lms.endsAt')}
              type="datetime-local"
              value={endsAt}
              onChange={(e) => setEndsAt(e.target.value)}
            />
          </div>

          <Select
            label={t('exams.teacher.assignedClass')}
            value={assignedClassId}
            onValueChange={setAssignedClassId}
            placeholder="-"
            options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />

          {formError && (
            <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger">
              {formError}
            </div>
          )}

          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setSelectedTemplate(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createFromTemplateMutation.isPending} disabled={!title.trim()}>
              {isVi ? 'Tạo đề thi' : 'Create Exam'}
            </Button>
          </div>
        </form>
      </Dialog>
    </>
  );
}

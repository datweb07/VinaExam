import * as RadixTabs from '@radix-ui/react-tabs';
import {
  BarChart3,
  BookOpen,
  CalendarClock,
  CheckCircle2,
  ClipboardCheck,
  Clock,
  Eye,
  FileCheck2,
  QrCode,
  Receipt,
  Shuffle,
  Users,
  Wallet,
} from 'lucide-react';
import { AnimatePresence, m } from 'motion/react';
import { useState } from 'react';
import { useLandingReducedMotion } from './story/useStageMode';
import { LANDING_SAMPLE_DATA } from '../../config/landingFacts';
import { cn } from '../../lib/cn';
import { Badge, Card, Progress } from '../ui';
import { LANDING_DURATION, LANDING_EASE } from './motion';
import { Tilt3D } from './VisualPrimitives';

interface FeatureTabsProps {
  isEn: boolean;
}

type TabKey = 'exam' | 'classroom' | 'tuition';

export function FeatureTabs({ isEn }: FeatureTabsProps) {
  const [activeTab, setActiveTab] = useState<TabKey>('exam');
  const reduced = useLandingReducedMotion();

  const tabs: Array<{ key: TabKey; label: string; icon: typeof ClipboardCheck }> = [
    { key: 'exam', label: isEn ? 'Exams & Grading' : 'Thi & chấm điểm', icon: ClipboardCheck },
    { key: 'classroom', label: isEn ? 'Classes & Grades' : 'Lớp học & điểm số', icon: BookOpen },
    { key: 'tuition', label: isEn ? 'Tuition' : 'Học phí', icon: Wallet },
  ];

  const tabContent: Record<
    TabKey,
    {
      points: Array<{ icon: typeof Shuffle; title: string; desc: string }>;
    }
  > = {
    exam: {
      points: [
        {
          icon: Shuffle,
          title: isEn ? 'Unique paper per student' : 'Mỗi học viên một đề riêng',
          desc: isEn
            ? 'Every student receives a different exam at the same difficulty level based on your blueprint.'
            : 'Mỗi học viên một đề khác nhau, cùng độ khó, theo ma trận đề bạn đặt.',
        },
        {
          icon: Clock,
          title: isEn ? 'Reliable auto-submission' : 'Hết giờ tự động nộp bài',
          desc: isEn
            ? 'Exams submit automatically when time runs out, independent of the student device clock.'
            : 'Hết giờ là tự động nộp bài, không phụ thuộc đồng hồ máy học viên.',
        },
        {
          icon: Eye,
          title: isEn ? 'Focus event history' : 'Ghi nhận chuyển tab khi thi',
          desc: isEn
            ? 'Tab switches and window exits are logged clearly so teachers can review them while grading.'
            : 'Ghi nhận thoát tab, đổi cửa sổ để giáo viên xem lại khi chấm.',
        },
        {
          icon: BarChart3,
          title: isEn ? 'Question quality report' : 'Báo cáo chất lượng câu hỏi',
          desc: isEn
            ? 'See at a glance which questions are too easy, too hard, or confusing for the class.'
            : 'Báo cáo cho biết câu hỏi nào quá dễ, quá khó hoặc gây nhiễu.',
        },
      ],
    },
    classroom: {
      points: [
        {
          icon: CalendarClock,
          title: isEn ? 'Conflict-free scheduling' : 'Xếp lịch tránh trùng tự động',
          desc: isEn
            ? 'Organize courses, rooms, and classes with instant alerts when teachers or rooms overlap.'
            : 'Quản lý khóa học, phòng học và cảnh báo ngay khi trùng giáo viên hoặc phòng.',
        },
        {
          icon: BookOpen,
          title: isEn ? 'Organized class materials' : 'Tài liệu & bài tập theo chương',
          desc: isEn
            ? 'Post announcements, share chapter files, and collect homework in one class stream.'
            : 'Đăng thông báo, tài liệu theo chương, giao và thu bài tập ngay trong lớp.',
        },
        {
          icon: FileCheck2,
          title: isEn ? 'Weighted gradebook & export' : 'Sổ điểm theo trọng số',
          desc: isEn
            ? 'Combine exams, homework, and attendance into final scores and export to CSV anytime.'
            : 'Tổng hợp điểm kiểm tra, bài tập theo trọng số và xuất tệp CSV bất kỳ lúc nào.',
        },
        {
          icon: Users,
          title: isEn ? 'Dedicated parent view' : 'Cổng theo dõi cho phụ huynh',
          desc: isEn
            ? 'Parents check attendance, schedules, and exam results without calling the front desk.'
            : 'Phụ huynh xem điểm danh, lịch học và kết quả thi của con mà không cần hỏi thủ công.',
        },
      ],
    },
    tuition: {
      points: [
        {
          icon: QrCode,
          title: isEn ? 'Automatic VietQR matching' : 'Tự đối soát chuyển khoản VietQR',
          desc: isEn
            ? 'Tuition invoices reconcile automatically when parents pay via the generated VietQR code.'
            : 'Học phí tự đối soát khi phụ huynh chuyển khoản qua mã VietQR.',
        },
        {
          icon: Receipt,
          title: isEn ? 'Clear installment tracking' : 'Theo dõi học phí theo đợt',
          desc: isEn
            ? 'Split tuition into installments, track balances, and see overdue payments immediately.'
            : 'Chia nhỏ học phí theo đợt đóng, kiểm soát công nợ và khoản quá hạn rõ ràng.',
        },
        {
          icon: CheckCircle2,
          title: isEn ? 'Transparent payment history' : 'Lịch sử thu chi minh bạch',
          desc: isEn
            ? 'Every payment and adjustment is recorded with timestamp and handler for easy audits.'
            : 'Mọi khoản thu và điều chỉnh đều lưu rõ thời điểm, người xử lý để dễ kiểm tra.',
        },
      ],
    },
  };

  return (
    <section id="features" className="scroll-mt-20 bg-bg py-20 sm:py-24">
      <div className="mx-auto max-w-6xl px-4 sm:px-6">
        <div className="max-w-2xl mb-10">
          <p className="text-ds-xs font-semibold uppercase tracking-[0.14em] text-accent">
            {isEn ? 'Core modules' : 'Tính năng cốt lõi'}
          </p>
          <h2 className="mt-2 text-ds-xl sm:text-ds-2xl font-semibold tracking-tight text-fg">
            {isEn ? 'Everything a center runs every day' : 'Mọi công việc vận hành trung tâm trong một chỗ'}
          </h2>
          <p className="mt-2.5 text-ds-sm sm:text-ds-base text-fg-secondary">
            {isEn
              ? 'Switch between modules to preview how teachers, students, and admins use VinaExam.'
              : 'Chọn từng nhóm tính năng để xem cách giáo viên, học viên và quản lý thao tác thực tế.'}
          </p>
        </div>

        <RadixTabs.Root
          value={activeTab}
          onValueChange={(v) => setActiveTab(v as TabKey)}
          className="space-y-8"
        >
          {/* Segmented Control */}
          <RadixTabs.List
            aria-label={isEn ? 'Product feature categories' : 'Nhóm tính năng sản phẩm'}
            className="inline-flex flex-wrap items-center gap-1 rounded-pill border border-border bg-surface p-1"
          >
            {tabs.map((tab) => {
              const Icon = tab.icon;
              const isSelected = activeTab === tab.key;
              return (
                <RadixTabs.Trigger
                  key={tab.key}
                  value={tab.key}
                  className={cn(
                    'relative inline-flex items-center gap-2 rounded-pill px-4 py-2 text-ds-sm font-medium transition-colors',
                    isSelected
                      ? 'bg-primary text-primary-fg'
                      : 'text-fg-secondary hover:text-fg'
                  )}
                >
                  <Icon className="h-4 w-4 shrink-0" aria-hidden="true" />
                  <span>{tab.label}</span>
                </RadixTabs.Trigger>
              );
            })}
          </RadixTabs.List>

          {/* Animated Panel Content */}
          <RadixTabs.Content value={activeTab} forceMount className="outline-none">
            <AnimatePresence mode="wait">
              <m.div
                key={activeTab}
                initial={reduced ? false : { opacity: 0, y: 12 }}
                animate={{ opacity: 1, y: 0 }}
                exit={reduced ? undefined : { opacity: 0, y: -8 }}
                transition={{ duration: LANDING_DURATION.fast, ease: LANDING_EASE }}
                className="grid gap-8 lg:grid-cols-12 lg:items-start"
              >
                {/* Left: Benefit Cards */}
                <div className="space-y-3 lg:col-span-5">
                  {tabContent[activeTab].points.map((point) => {
                    const Icon = point.icon;
                    return (
                      <div
                        key={point.title}
                        tabIndex={0}
                        className="group rounded-card border border-border bg-bg p-4 transition-all duration-200 hover:-translate-y-0.5 hover:border-accent focus-visible:border-accent"
                      >
                        <div className="flex items-start gap-3">
                          <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-control bg-accent-bg text-accent transition-transform duration-200 group-hover:translate-x-0.5">
                            <Icon className="h-4 w-4" aria-hidden="true" />
                          </span>
                          <div className="space-y-1">
                            <h3 className="text-ds-sm font-semibold text-fg">{point.title}</h3>
                            <p className="text-ds-xs sm:text-ds-sm text-fg-secondary leading-relaxed">
                              {point.desc}
                            </p>
                          </div>
                        </div>
                      </div>
                    );
                  })}
                </div>

                {/* Right: Live Token-Built UI Mockup */}
                <Tilt3D className="lg:col-span-7" intensity={4}>
                  {activeTab === 'exam' && <ExamMockup isEn={isEn} />}
                  {activeTab === 'classroom' && <ClassroomMockup isEn={isEn} />}
                  {activeTab === 'tuition' && <TuitionMockup isEn={isEn} />}
                </Tilt3D>
              </m.div>
            </AnimatePresence>
          </RadixTabs.Content>
        </RadixTabs.Root>
      </div>
    </section>
  );
}

function ExamMockup({ isEn }: { isEn: boolean }) {
  const stats = LANDING_SAMPLE_DATA.featureMockups.exam;
  return (
    <Card padding="lg" className="bg-surface space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border pb-3.5">
        <div>
          <p className="text-ds-sm font-semibold text-fg">
            {isEn ? 'English Grammar · Mid-term Exam' : 'Ngữ pháp Tiếng Anh · Đề giữa kỳ'}
          </p>
          <p className="text-ds-xs text-fg-secondary">
            {isEn ? 'Question 12 of 40 · Single Choice' : 'Câu 12 / 40 · Trắc nghiệm một đáp án'}
          </p>
        </div>
        <Badge tone="accent">{isEn ? 'Focus mode on' : 'Chế độ tập trung'}</Badge>
      </div>

      {/* Question Card */}
      <div className="rounded-card border border-border bg-bg p-4 space-y-3">
        <p className="text-ds-sm font-medium text-fg">
          {isEn
            ? 'By the time the seminar started, most participants ____ their seats.'
            : 'Khi hội thảo bắt đầu, phần lớn người tham dự ____ chỗ ngồi của mình.'}
        </p>
        <div className="grid gap-2 sm:grid-cols-2">
          {[
            { label: 'A', text: isEn ? 'have taken' : 'đã chọn', selected: false },
            { label: 'B', text: isEn ? 'had taken' : 'đã ổn định trước đó', selected: true },
            { label: 'C', text: isEn ? 'will take' : 'sẽ chọn', selected: false },
            { label: 'D', text: isEn ? 'are taking' : 'đang chọn', selected: false },
          ].map((opt) => (
            <div
              key={opt.label}
              className={cn(
                'flex items-center gap-2.5 rounded-control border px-3 py-2 text-ds-xs',
                opt.selected
                  ? 'border-accent bg-accent-bg text-accent font-medium'
                  : 'border-border bg-bg text-fg-secondary'
              )}
            >
              <span
                className={cn(
                  'flex h-5 w-5 shrink-0 items-center justify-center rounded-full text-[11px] font-semibold',
                  opt.selected ? 'bg-accent-solid text-accent-solid-fg' : 'bg-surface text-fg-secondary'
                )}
              >
                {opt.label}
              </span>
              <span>{opt.text}</span>
            </div>
          ))}
        </div>
      </div>

      {/* Class Summary Metrics */}
      <div className="grid grid-cols-3 gap-3">
        <div className="rounded-control border border-border bg-bg p-3">
          <p className="text-[11px] text-fg-secondary">{isEn ? 'Class size' : 'Sĩ số lớp'}</p>
          <p className="mt-0.5 text-ds-lg font-semibold text-fg tabular-nums">{stats.classSize}</p>
        </div>
        <div className="rounded-control border border-border bg-bg p-3">
          <p className="text-[11px] text-fg-secondary">{isEn ? 'Average score' : 'Điểm trung bình'}</p>
          <p className="mt-0.5 text-ds-lg font-semibold text-fg tabular-nums">
            {isEn ? stats.averageScore.toFixed(1) : stats.averageScore.toFixed(1).replace('.', ',')}
          </p>
        </div>
        <div className="rounded-control border border-border bg-bg p-3">
          <p className="text-[11px] text-fg-secondary">{isEn ? 'Submitted' : 'Tỷ lệ nộp bài'}</p>
          <p className="mt-0.5 text-ds-lg font-semibold text-success tabular-nums">{stats.submissionRate}%</p>
        </div>
      </div>

      {/* <p className="text-[11px] text-fg-secondary text-right">
        {isEn ? 'Sample data for interface preview.' : 'Dữ liệu minh họa giao diện làm bài.'}
      </p> */}
    </Card>
  );
}

function ClassroomMockup({ isEn }: { isEn: boolean }) {
  const data = LANDING_SAMPLE_DATA.featureMockups.classroom;
  return (
    <Card padding="lg" className="bg-surface space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border pb-3.5">
        <div>
          <p className="text-ds-sm font-semibold text-fg">
            {isEn ? data.classNameEn : data.classNameVi}
          </p>
          <p className="text-ds-xs text-fg-secondary">
            {isEn ? 'Attendance & weighted gradebook' : 'Điểm danh & sổ điểm tổng hợp'}
          </p>
        </div>
        <Badge tone="success">{isEn ? 'No schedule conflict' : 'Lịch không trùng'}</Badge>
      </div>

      <div className="rounded-card border border-border bg-bg divide-y divide-border-subtle overflow-hidden">
        {data.students.map((student) => (
          <div
            key={student.nameVi}
            className="grid grid-cols-12 items-center gap-3 px-4 py-3 text-ds-xs"
          >
            <div className="col-span-5 min-w-0">
              <p className="font-medium text-fg truncate">
                {isEn ? student.nameEn : student.nameVi}
              </p>
              <p className="text-[11px] text-fg-secondary">
                {student.status === 'present'
                  ? isEn
                    ? 'Present today'
                    : 'Có mặt hôm nay'
                  : isEn
                    ? 'Late 10 min'
                    : 'Đi muộn 10 phút'}
              </p>
            </div>
            <div className="col-span-5">
              <Progress
                value={student.attendance}
                tone={student.attendance >= 90 ? 'accent' : 'warning'}
                label={isEn ? 'Attendance' : 'Chuyên cần'}
              />
            </div>
            <div className="col-span-2 text-right">
              <span className="font-semibold text-fg tabular-nums">
                {isEn ? student.avgEn : student.avg}
              </span>
            </div>
          </div>
        ))}
      </div>

      {/* <p className="text-[11px] text-fg-secondary text-right">
        {isEn ? 'Sample data for classroom preview.' : 'Dữ liệu minh họa bảng lớp học.'}
      </p> */}
    </Card>
  );
}

function TuitionMockup({ isEn }: { isEn: boolean }) {
  const invoices = LANDING_SAMPLE_DATA.featureMockups.tuition.invoices;
  return (
    <Card padding="lg" className="bg-surface space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border pb-3.5">
        <div>
          <p className="text-ds-sm font-semibold text-fg">
            {isEn ? 'October Tuition Invoices' : 'Danh sách học phí tháng 10'}
          </p>
          <p className="text-ds-xs text-fg-secondary">
            {isEn ? 'Auto-matched via VietQR bank transfer' : 'Tự động gạch nợ khi phụ huynh chuyển khoản VietQR'}
          </p>
        </div>
        <Badge tone="accent">VietQR</Badge>
      </div>

      <div className="rounded-card border border-border bg-bg divide-y divide-border-subtle overflow-hidden">
        {invoices.map((inv) => (
          <div
            key={inv.code}
            className="flex flex-wrap items-center justify-between gap-3 px-4 py-3 text-ds-xs"
          >
            <div className="min-w-0">
              <p className="font-medium text-fg">
                {isEn ? inv.studentEn : inv.studentVi}
              </p>
              <p className="font-mono text-[11px] text-fg-secondary">{inv.code}</p>
            </div>
            <div className="flex items-center gap-3">
              <span className="font-semibold text-fg tabular-nums">
                {isEn ? inv.amountEn : inv.amountVi}
              </span>
              {inv.paid ? (
                <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                  {isEn ? 'Paid' : 'Đã thanh toán'}
                </Badge>
              ) : (
                <Badge tone="warning">
                  {isEn ? 'Pending' : 'Chờ thanh toán'}
                </Badge>
              )}
            </div>
          </div>
        ))}
      </div>

      {/* <p className="text-[11px] text-fg-secondary text-right">
        {isEn ? 'Sample data for tuition preview.' : 'Dữ liệu minh họa quản lý học phí.'}
      </p> */}
    </Card>
  );
}

import {
  ArrowRight,
  ArrowUpRight,
  BadgeCheck,
  BriefcaseBusiness,
  GraduationCap,
} from 'lucide-react';
import {
  VINAEXAM_PARENT,
  VINAEXAM_SUBSIDIARIES,
  type EcosystemSubsidiaryConfig,
  type EcosystemUnitId,
} from '../../config/ecosystem';
import { cn } from '../../lib/cn';
import { Badge } from '../ui';
import { Reveal } from './Reveal';

interface EcosystemSectionProps {
  isEn: boolean;
}

interface SubsidiaryCopy {
  roleVi: string;
  roleEn: string;
  synergyVi: string;
  synergyEn: string;
  ctaVi: string;
  ctaEn: string;
}

const SUBSIDIARY_COPY: Record<EcosystemUnitId, SubsidiaryCopy> = {
  vinaflash: {
    roleVi: 'Ứng dụng tự học tiếng Anh mỗi ngày cho người Việt: bài ngắn, nghe nói và thẻ ôn SM-2 ngoại tuyến.',
    roleEn: 'Daily English-learning app for Vietnamese speakers: short lessons, listening/speaking, and offline SM-2 flashcards.',
    synergyVi: 'Nối dài bài học trên lớp VinaExam thành thói quen luyện từ vựng và phản xạ hằng ngày.',
    synergyEn: 'Extends VinaExam classroom study into a daily vocabulary and speaking habit.',
    ctaVi: 'Mở trang VinaFlash',
    ctaEn: 'Visit VinaFlash',
  },
  vinamentor: {
    roleVi: 'Nền tảng kết nối gia sư 1-1 và chấm chữa bài tự luận chuyên sâu (Writing / Speaking).',
    roleEn: 'Platform connecting learners with 1-on-1 tutors and detailed Writing & Speaking feedback.',
    synergyVi: 'Dữ liệu bài thi trên VinaExam chỉ ra điểm yếu → gợi ý đặt lịch gia sư kèm đúng phần yếu đó.',
    synergyEn: 'VinaExam test analytics pinpoint weak areas → suggests 1-on-1 tutoring tailored to those exact gaps.',
    ctaVi: 'Mở trang VinaMentor',
    ctaEn: 'Visit VinaMentor',
  },
  vinacareer: {
    roleVi: 'Cổng kết nối việc làm và du học dựa trên năng lực học tập thực tế.',
    roleEn: 'Employment and study-abroad portal built on verified real-world performance.',
    synergyVi: 'Dùng chính kết quả thi và lịch sử chuyên cần trên VinaExam làm Hồ sơ năng lực số (Verified Profile) gửi nhà tuyển dụng.',
    synergyEn: 'Turns VinaExam exam scores and attendance records into a digital Verified Profile for recruiters.',
    ctaVi: 'Mở trang VinaCareer',
    ctaEn: 'Visit VinaCareer',
  },
};

function MicrosoftMiniIcon() {
  return (
    <svg viewBox="0 0 21 21" className="h-3.5 w-3.5 shrink-0" aria-hidden="true">
      <path fill="#f25022" d="M0 0h10v10H0z" />
      <path fill="#7fba00" d="M11 0h10v10H11z" />
      <path fill="#00a4ef" d="M0 11h10v10H0z" />
      <path fill="#ffb900" d="M11 11h10v10H11z" />
    </svg>
  );
}

function AndroidMiniIcon() {
  return (
    <svg viewBox="0 0 24 24" className="h-3.5 w-3.5 shrink-0 text-[#3DDC84]" fill="currentColor" aria-hidden="true">
      <path d="M17.523 15.341a.999.999 0 1 1 0-1.998.999.999 0 0 1 0 1.998m-11.046 0a.999.999 0 1 1 0-1.998.999.999 0 0 1 0 1.998m11.405-6.02 1.997-3.46a.416.416 0 0 0-.152-.567.416.416 0 0 0-.568.152l-2.022 3.503C15.654 8.273 13.904 7.89 12 7.89s-3.654.383-5.137 1.059L4.841 5.446a.416.416 0 0 0-.568-.152.416.416 0 0 0-.152.567l1.997 3.46C2.688 11.186.343 14.658 0 18.761h24c-.343-4.103-2.688-7.575-6.118-9.44" />
    </svg>
  );
}

function SubsidiaryMark({ unit, isEn }: { unit: EcosystemSubsidiaryConfig; isEn: boolean }) {
  if (unit.logoSrc) {
    return (
      <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-xl border border-border bg-white p-1.5 shadow-sm">
        <img
          src={unit.logoSrc}
          alt={isEn ? `${unit.name} logo` : `Logo ${unit.name}`}
          width="48"
          height="48"
          loading="lazy"
          decoding="async"
          className="h-full w-full object-contain"
        />
      </div>
    );
  }

  if (unit.id === 'vinamentor') {
    return (
      <div
        aria-hidden="true"
        className="flex h-12 w-12 shrink-0 items-center justify-center rounded-xl border border-border bg-accent-bg text-accent shadow-sm"
      >
        <GraduationCap className="h-6 w-6" />
      </div>
    );
  }

  return (
    <div
      aria-hidden="true"
      className="relative flex h-12 w-12 shrink-0 items-center justify-center rounded-xl border border-border bg-warning-bg text-warning shadow-sm"
    >
      <BriefcaseBusiness className="h-5 w-5" />
      <BadgeCheck className="absolute -right-1 -bottom-1 h-4 w-4 rounded-full bg-bg text-success" />
    </div>
  );
}

function SubsidiaryCard({
  unit,
  isEn,
}: {
  unit: EcosystemSubsidiaryConfig;
  isEn: boolean;
}) {
  const copy = SUBSIDIARY_COPY[unit.id];
  const isLive = unit.status === 'live';
  const alias = isEn ? unit.aliasEn : unit.aliasVi;
  const role = isEn ? copy.roleEn : copy.roleVi;
  const synergy = isEn ? copy.synergyEn : copy.synergyVi;
  const hasUrl = Boolean(unit.websiteUrl);

  const openContact = () => {
    window.dispatchEvent(new Event('vinaexam:open-contact'));
  };

  const headerInner = (
    <>
      <SubsidiaryMark unit={unit} isEn={isEn} />
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-2">
          <h3 className="text-ds-base font-semibold text-fg transition-colors group-hover:text-accent">
            {unit.name}
          </h3>
          <Badge tone={isLive ? 'success' : 'neutral'}>
            {isLive
              ? isEn ? 'Active' : 'Đang hoạt động'
              : isEn ? 'Roadmap' : 'Sắp ra mắt'}
          </Badge>
        </div>
        <p className="mt-0.5 text-ds-xs text-fg-secondary">{alias}</p>
      </div>
      <span
        aria-hidden="true"
        className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-full border border-border bg-surface text-fg-secondary transition-colors group-hover:border-accent group-hover:bg-accent-bg group-hover:text-accent"
      >
        <ArrowUpRight className="h-4 w-4 transition-transform duration-200 group-hover:translate-x-0.5 group-hover:-translate-y-0.5" />
      </span>
    </>
  );

  return (
    <article
      className={cn(
        'flex h-full flex-col justify-between rounded-2xl border bg-bg p-5 transition-colors duration-200 hover:border-border-strong',
        isLive ? 'border-border-strong' : 'border-border'
      )}
    >
      <div className="space-y-4">
        {/* Clickable header (logo + name + arrow) pointing to the product's website or contact */}
        {hasUrl ? (
          <a
            href={unit.websiteUrl!}
            target="_blank"
            rel="noopener noreferrer"
            aria-label={`${isEn ? copy.ctaEn : copy.ctaVi} (${unit.name})`}
            className="group flex items-start gap-3.5 rounded-xl focus-visible:outline-accent"
          >
            {headerInner}
          </a>
        ) : (
          <button
            type="button"
            onClick={openContact}
            aria-label={`${unit.name} — ${isEn ? 'Request early access' : 'Liên hệ tìm hiểu'}`}
            className="group flex w-full items-start gap-3.5 rounded-xl text-left focus-visible:outline-accent"
          >
            {headerInner}
          </button>
        )}

        <p className="text-ds-sm leading-relaxed text-fg-secondary">{role}</p>

        {/* Closed-loop data synergy callout */}
        <div className="rounded-xl border border-border-subtle bg-surface px-3.5 py-3">
          <p className="text-[11px] font-semibold uppercase tracking-[0.1em] text-accent">
            {isEn ? 'Connected with VinaExam' : 'Liên kết với VinaExam'}
          </p>
          <p className="mt-1 text-ds-xs leading-relaxed text-fg">{synergy}</p>
        </div>
      </div>

      {/* Compact bottom action bar */}
      <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-border-subtle pt-3.5">
        {unit.quickLinks && unit.quickLinks.length > 0 ? (
          <div className="flex flex-wrap items-center gap-2">
            {unit.quickLinks.map((link) => (
              <a
                key={link.id}
                href={link.href}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex items-center gap-1.5 rounded-pill border border-border bg-surface px-2.5 py-1 text-ds-xs font-medium text-fg transition-colors hover:border-border-strong hover:bg-surface-hover"
              >
                {link.id === 'microsoft' ? <MicrosoftMiniIcon /> : <AndroidMiniIcon />}
                <span>{link.label}</span>
              </a>
            ))}
          </div>
        ) : hasUrl ? (
          <a
            href={unit.websiteUrl!}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex items-center gap-1 text-ds-xs font-semibold text-accent hover:underline"
          >
            <span>{isEn ? copy.ctaEn : copy.ctaVi}</span>
            <ArrowUpRight className="h-3.5 w-3.5" aria-hidden="true" />
          </a>
        ) : (
          <button
            type="button"
            onClick={openContact}
            className="inline-flex items-center gap-1 text-ds-xs font-medium text-fg-secondary transition-colors hover:text-accent"
          >
            <span>{isEn ? 'Partner / Early access' : 'Liên hệ hợp tác & đăng ký sớm'}</span>
            <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
          </button>
        )}
      </div>
    </article>
  );
}

export function EcosystemSection({ isEn }: EcosystemSectionProps) {
  return (
    <section
      id="ecosystem"
      aria-labelledby="ecosystem-heading"
      className="scroll-mt-20 border-t border-border bg-surface py-16 sm:py-24"
    >
      <div className="mx-auto max-w-6xl px-4 sm:px-6">
        {/* Header */}
        <Reveal className="mx-auto max-w-2xl text-center">
          <p className="text-ds-xs font-semibold uppercase tracking-[0.16em] text-accent">
            {isEn ? 'VinaExam Ecosystem' : 'Hệ sinh thái VinaExam'}
          </p>
          <h2
            id="ecosystem-heading"
            className="mt-3 text-3xl font-semibold tracking-tight text-fg sm:text-4xl"
          >
            {isEn ? 'A closed Vietnamese education ecosystem' : 'Hệ sinh thái giáo dục khép kín'}
          </h2>
          <p className="mt-3 text-ds-sm leading-relaxed text-fg-secondary sm:text-ds-base">
            {isEn
              ? 'VinaExam anchors assessment and learning data at the center, connecting specialized member platforms from daily practice and 1-on-1 mentoring to verified career pathways.'
              : 'VinaExam giữ vai trò công ty mẹ và lõi dữ liệu học tập, kết nối liền mạch các nền tảng thành viên từ tự học mỗi ngày, gia sư 1-1 đến cơ hội nghề nghiệp và du học.'}
          </p>
        </Reveal>

        {/* Hierarchy Tree: Parent (Top) -> Connector Lines -> 3 Subsidiaries (Bottom) */}
        <div className="mt-10 sm:mt-12">
          {/* Root Node: VinaExam (Parent Company) */}
          <div className="mx-auto max-w-xl">
            <a
              href={VINAEXAM_PARENT.href}
              className="flex items-center gap-4 rounded-2xl border-2 border-accent bg-bg p-5 shadow-[0_8px_28px_rgba(19,75,206,0.08)] dark:shadow-[0_10px_32px_rgba(0,0,0,0.45)]"
            >
              <div className="flex h-14 w-14 shrink-0 items-center justify-center rounded-2xl border border-border bg-surface p-2.5">
                <img
                  src={VINAEXAM_PARENT.logoSrc}
                  alt={isEn ? 'VinaExam logo' : 'Logo VinaExam'}
                  width="56"
                  height="56"
                  loading="lazy"
                  decoding="async"
                  className="h-full w-full object-contain"
                />
              </div>
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-2">
                  <h3 className="text-ds-lg font-semibold tracking-tight text-fg">
                    {VINAEXAM_PARENT.name}
                  </h3>
                  <Badge tone="accent">{isEn ? 'Parent company · Core hub' : 'Công ty mẹ · Trung tâm hệ sinh thái'}</Badge>
                </div>
                <p className="mt-1 text-ds-xs leading-relaxed text-fg-secondary sm:text-ds-sm">
                  {isEn
                    ? 'Online exams, LMS, gradebook & center operations - the verified learning data core powering every member platform.'
                    : 'Thi trực tuyến, Mini LMS, sổ điểm & quản trị trung tâm - lõi dữ liệu học tập xác thực nuôi dưỡng toàn bộ hệ sinh thái.'}
                </p>
              </div>
            </a>
          </div>

          {/* Desktop 3-Branch Org Tree Connector */}
          <div aria-hidden="true" className="hidden lg:block">
            <div className="mx-auto h-7 w-px bg-border-strong" />
            <div className="relative mx-auto h-7 w-full">
              {/* Horizontal bus connecting centers of columns 1, 2, 3 (1/6 to 5/6) */}
              <div className="absolute top-0 left-[16.6667%] right-[16.6667%] h-px bg-border-strong" />
              {/* Vertical drops into each subsidiary card */}
              <div className="absolute top-0 left-[16.6667%] h-7 w-px bg-border-strong" />
              <div className="absolute top-0 left-1/2 h-7 w-px -translate-x-1/2 bg-border-strong" />
              <div className="absolute top-0 right-[16.6667%] h-7 w-px bg-border-strong" />
              {/* Subtle node dots */}
              <span className="absolute bottom-0 left-[16.6667%] h-2 w-2 -translate-x-1/2 translate-y-1/2 rounded-full bg-accent" />
              <span className="absolute bottom-0 left-1/2 h-2 w-2 -translate-x-1/2 translate-y-1/2 rounded-full bg-accent" />
              <span className="absolute bottom-0 right-[16.6667%] h-2 w-2 translate-x-1/2 translate-y-1/2 rounded-full bg-accent" />
            </div>
          </div>

          {/* Mobile / Tablet Vertical Stem Connector */}
          <div aria-hidden="true" className="flex flex-col items-center py-1 lg:hidden">
            <div className="h-6 w-px bg-border-strong" />
            <span className="h-2 w-2 rounded-full bg-accent" />
          </div>

          {/* Subsidiary Level: VinaFlash, VinaMentor, VinaCareer */}
          <div className="grid gap-5 pt-2 lg:grid-cols-3 lg:pt-0">
            {VINAEXAM_SUBSIDIARIES.map((unit) => (
              <SubsidiaryCard key={unit.id} unit={unit} isEn={isEn} />
            ))}
          </div>
        </div>
      </div>
    </section>
  );
}

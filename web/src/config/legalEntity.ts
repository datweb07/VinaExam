export interface LegalEntityConfig {
  name: string;
  taxId: string;
  representative: string;
  address: string;
  email: string;
  privacyEmail: string;
  phone: string;
  supportHours: string;
}

export interface OfficeLocationConfig {
  lat: number;
  lng: number;
  address: string;
}

export const LEGAL_DOC_VERSION = 'v1.0';
export const LEGAL_EFFECTIVE_DATE = '2026-01-01';
export const LEGAL_UPDATED_DATE = '2026-12-06';

export const legalEntity: LegalEntityConfig = {
  name: import.meta.env.VITE_LEGAL_ENTITY_NAME || '[CẦN ĐIỀN: Tên pháp nhân / Hộ kinh doanh vận hành VinaExam]',
  taxId: import.meta.env.VITE_LEGAL_ENTITY_TAX_ID || '[CẦN ĐIỀN: Mã số thuế / Số ĐKKD]',
  representative: import.meta.env.VITE_LEGAL_ENTITY_REPRESENTATIVE || '[CẦN ĐIỀN: Họ tên người đại diện pháp luật]',
  address: import.meta.env.VITE_LEGAL_ENTITY_ADDRESS || '[CẦN ĐIỀN: Địa chỉ trụ sở đăng ký]',
  email: import.meta.env.VITE_LEGAL_ENTITY_EMAIL || 'legal@vinaexam.vn',
  privacyEmail: import.meta.env.VITE_LEGAL_ENTITY_PRIVACY_EMAIL || 'privacy@vinaexam.vn',
  phone: import.meta.env.VITE_LEGAL_ENTITY_PHONE || '[CẦN ĐIỀN: Số điện thoại hỗ trợ]',
  supportHours: import.meta.env.VITE_LEGAL_ENTITY_SUPPORT_HOURS || '08:00 - 18:00 (GMT+7, T2-T7)',
};

function parseCoord(raw: string | undefined, fallback: number, min: number, max: number): number {
  if (!raw) return fallback;
  const cleaned = raw.trim().replace(/,+$/, '');
  const n = Number(cleaned);
  return Number.isFinite(n) && n >= min && n <= max ? n : fallback;
}

export const officeLocation: OfficeLocationConfig = {
  lat: parseCoord(import.meta.env.VITE_OFFICE_LAT, 10.776889, -90, 90),
  lng: parseCoord(import.meta.env.VITE_OFFICE_LNG, 106.700806, -180, 180),
  address: import.meta.env.VITE_OFFICE_ADDRESS || legalEntity.address,
};

export interface PublicPlanDto {
  id: string;
  code: string;
  name: string;
  planType: string;
  monthlyPriceVnd: number;
  yearlyPriceVnd: number;
  monthlyPriceUsd: number;
  yearlyPriceUsd: number;
  trialDays: number;
  maxUsers: number;
  maxStorageBytes: number;
  aiMonthlyRequests: number;
  features: string[];
  isPopular: boolean;
}

export interface LandingPlanConfig {
  code: 'free' | 'pro' | 'max';
  name: string;
  popular?: boolean;
  monthlyVnd: number;
  yearlyVnd: number;
  monthlyUsd: number;
  yearlyUsd: number;
  trialDays: number;
  maxUsers: number;
  maxStorageBytes: number;
  aiMonthlyRequests: number;
  badgeVi?: string;
  badgeEn?: string;
  descVi: string;
  descEn: string;
  ctaVi: string;
  ctaEn: string;
  featuresVi: string[];
  featuresEn: string[];
}

function formatStorageLabel(bytes: number): string {
  const gb = bytes / (1024 * 1024 * 1024);
  if (gb >= 1) {
    return `${Math.round(gb)} GB`;
  }
  const mb = Math.round(bytes / (1024 * 1024));
  return `${mb} MB`;
}

/**
 * Static fallback synchronized with the authoritative PostgreSQL `Plans` seed (`DevDataSeeder.cs`).
 * Used automatically when `GET /api/v1/plans` is unreachable or cold-starting.
 */
export const LANDING_PLANS: LandingPlanConfig[] = [
  {
    code: 'free',
    name: 'Free',
    monthlyVnd: 0,
    yearlyVnd: 0,
    monthlyUsd: 0,
    yearlyUsd: 0,
    trialDays: 7,
    maxUsers: 50,
    maxStorageBytes: 536_870_912, // 512 MB
    aiMonthlyRequests: 0,
    descVi: 'Dùng thử đầy đủ 7 ngày kể từ lúc tạo trung tâm, không cần thẻ thanh toán.',
    descEn: 'Full 7-day trial from center creation, no credit card required.',
    ctaVi: 'Bắt đầu dùng thử 7 ngày',
    ctaEn: 'Start 7-day free trial',
    featuresVi: [
      'Tối đa 50 tài khoản & 512 MB dung lượng lưu trữ',
      'Đầy đủ tính năng tạo đề, thi trực tuyến và giám sát làm bài',
      'Quản lý lớp học, lịch học, điểm danh và sổ điểm',
      'Quản lý học phí và đối soát chuyển khoản VietQR tự động',
      'Thời hạn sử dụng 7 ngày dùng thử',
    ],
    featuresEn: [
      'Up to 50 users & 512 MB file storage',
      'Full online exam builder, auto-submit, and focus monitoring',
      'Classrooms, schedules, attendance, and weighted gradebook',
      'Tuition tracking and automatic VietQR bank transfer matching',
      '7-day full-featured evaluation window',
    ],
  },
  {
    code: 'pro',
    name: 'Pro',
    popular: true,
    monthlyVnd: 499_000,
    yearlyVnd: 4_790_000, // ~20% off
    monthlyUsd: 19,
    yearlyUsd: 182,
    trialDays: 7,
    maxUsers: 500,
    maxStorageBytes: 10_737_418_240, // 10 GB
    aiMonthlyRequests: 0,
    badgeVi: 'Phổ biến',
    badgeEn: 'Popular',
    descVi: 'Mở khóa vận hành lâu dài cho trung tâm & trường học ổn định.',
    descEn: 'Unlocks continuous production access for growing centers and schools.',
    ctaVi: 'Chọn gói Pro',
    ctaEn: 'Choose Pro',
    featuresVi: [
      'Tối đa 500 tài khoản & 10 GB dung lượng lưu trữ',
      'Duyệt tài khoản tự đăng ký và mời hàng loạt bằng tệp CSV',
      'Tùy chỉnh logo, màu thương hiệu và tên người gửi email',
      'Báo cáo phân tích độ khó và độ phân hóa từng câu hỏi',
      'Lịch sử thao tác quản trị và khôi phục dữ liệu đã xóa',
    ],
    featuresEn: [
      'Up to 500 users & 10 GB file storage',
      'Self-registration approvals & bulk CSV invitations',
      'Custom center logo, accessible brand accent, and email sender name',
      'Question difficulty and discrimination reports after each exam',
      'Admin activity history and recovery of deleted records',
    ],
  },
  {
    code: 'max',
    name: 'Max',
    monthlyVnd: 1_290_000,
    yearlyVnd: 12_384_000, // 20% off
    monthlyUsd: 49,
    yearlyUsd: 470,
    trialDays: 7,
    maxUsers: 5_000,
    maxStorageBytes: 107_374_182_400, // 100 GB
    aiMonthlyRequests: 500,
    descVi: 'Toàn bộ tính năng Pro kèm bộ trợ lý AI (500 lượt/tháng) & quy mô lớn.',
    descEn: 'Everything in Pro plus AI teaching assistants (500 requests/mo) and priority support.',
    ctaVi: 'Chọn gói Max',
    ctaEn: 'Choose Max',
    featuresVi: [
      'Tối đa 5.000 tài khoản & 100 GB dung lượng lưu trữ',
      'AI sinh câu hỏi trắc nghiệm từ nội dung giáo viên cung cấp',
      'AI gợi ý chấm điểm & nhận xét bài tự luận (GV duyệt cuối)',
      'AI tạo lộ trình ôn tập cá nhân hóa cho học viên',
      'Hạn mức 500 lượt AI/tháng & Hỗ trợ ưu tiên',
    ],
    featuresEn: [
      'Up to 5,000 users & 100 GB file storage',
      'AI MCQ generation from teacher-provided study material',
      'AI essay grading & feedback suggestions (teacher-approved)',
      'AI personalized study plan generation for students',
      '500 AI requests/month quota & priority support',
    ],
  },
];

/**
 * Merges live backend `GET /api/v1/plans` rows (authoritative prices, limits, quotas)
 * onto the localized Landing Page presentation model, falling back to `LANDING_PLANS` on error.
 */
export function mergeLivePlans(livePlans?: PublicPlanDto[]): LandingPlanConfig[] {
  if (!livePlans || livePlans.length === 0) {
    return LANDING_PLANS;
  }

  const byCode = new Map(livePlans.map((p) => [p.code.toLowerCase(), p]));
  return LANDING_PLANS.map((fallback) => {
    const live = byCode.get(fallback.code);
    if (!live) return fallback;

    const storage = formatStorageLabel(live.maxStorageBytes);
    const usersVi = live.maxUsers.toLocaleString('vi-VN');
    const usersEn = live.maxUsers.toLocaleString('en-US');

    const featuresVi = [
      `Tối đa ${usersVi} tài khoản & ${storage} dung lượng lưu trữ`,
      ...fallback.featuresVi.slice(1).map((line) =>
        fallback.code === 'max' && line.includes('lượt AI/tháng')
          ? `Hạn mức ${live.aiMonthlyRequests.toLocaleString('vi-VN')} lượt AI/tháng & Hỗ trợ ưu tiên`
          : fallback.code === 'free' && line.includes('dùng thử')
            ? `Thời hạn sử dụng ${live.trialDays} ngày dùng thử`
            : line
      ),
    ];

    const featuresEn = [
      `Up to ${usersEn} users & ${storage} file storage`,
      ...fallback.featuresEn.slice(1).map((line) =>
        fallback.code === 'max' && line.includes('AI requests/month')
          ? `${live.aiMonthlyRequests.toLocaleString('en-US')} AI requests/month quota & priority support`
          : fallback.code === 'free' && line.includes('evaluation window')
            ? `${live.trialDays}-day full-featured evaluation window`
            : line
      ),
    ];

    return {
      ...fallback,
      name: live.name,
      popular: live.isPopular,
      monthlyVnd: live.monthlyPriceVnd,
      yearlyVnd: live.yearlyPriceVnd,
      monthlyUsd: live.monthlyPriceUsd,
      yearlyUsd: live.yearlyPriceUsd,
      trialDays: live.trialDays,
      maxUsers: live.maxUsers,
      maxStorageBytes: live.maxStorageBytes,
      aiMonthlyRequests: live.aiMonthlyRequests,
      featuresVi,
      featuresEn,
    };
  });
}

export function formatPlanPrice(plan: LandingPlanConfig, billingCycle: 'monthly' | 'yearly', locale: 'vi' | 'en'): string {
  if (plan.monthlyVnd === 0) {
    return locale === 'en' ? '$0' : '0 ₫';
  }
  if (locale === 'en') {
    const amount = billingCycle === 'yearly' ? Math.round(plan.yearlyUsd / 12) : plan.monthlyUsd;
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 0 }).format(amount);
  }
  const amount = billingCycle === 'yearly' ? Math.round(plan.yearlyVnd / 12) : plan.monthlyVnd;
  return new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND', maximumFractionDigits: 0 }).format(amount);
}

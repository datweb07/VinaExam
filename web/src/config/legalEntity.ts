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

export const officeLocation: OfficeLocationConfig = {
  lat: Number(import.meta.env.VITE_OFFICE_LAT) || 10.776889,
  lng: Number(import.meta.env.VITE_OFFICE_LNG) || 106.700806,
  address: import.meta.env.VITE_OFFICE_ADDRESS || legalEntity.address,
};

export interface LandingPlanConfig {
  code: 'free' | 'pro' | 'max';
  name: string;
  popular?: boolean;
  monthlyVnd: number;
  yearlyVnd: number;
  monthlyUsd: number;
  yearlyUsd: number;
  badgeVi?: string;
  badgeEn?: string;
  descVi: string;
  descEn: string;
  ctaVi: string;
  ctaEn: string;
  featuresVi: string[];
  featuresEn: string[];
}

export const LANDING_PLANS: LandingPlanConfig[] = [
  {
    code: 'free',
    name: 'Free',
    monthlyVnd: 0,
    yearlyVnd: 0,
    monthlyUsd: 0,
    yearlyUsd: 0,
    descVi: 'Dùng thử đầy đủ 7 ngày kể từ lúc tạo trung tâm, không cần thẻ thanh toán.',
    descEn: 'Full 7-day trial from center creation, no credit card required.',
    ctaVi: 'Bắt đầu dùng thử 7 ngày',
    ctaEn: 'Start 7-day free trial',
    featuresVi: [
      'Toàn bộ tính năng Thi online & Chống gian lận',
      'Toàn bộ tính năng Mini LMS, Lịch học & Gradebook',
      'Sổ cái học phí bất biến & VietQR/SePay riêng',
      'Đa ngôn ngữ VI/EN, Dark mode & White-label cơ bản',
      'Thời hạn sử dụng 7 ngày dùng thử',
    ],
    featuresEn: [
      'Full Online Exam & Anti-cheat suite',
      'Full Mini LMS, Schedules & Weighted Gradebook',
      'Append-only Tuition Ledger & dedicated VietQR/SePay',
      'VI/EN i18n, Dark mode & Basic White-label',
      '7-day full-featured evaluation window',
    ],
  },
  {
    code: 'pro',
    name: 'Pro',
    popular: true,
    monthlyVnd: 490_000,
    yearlyVnd: 4_704_000, // 20% off
    monthlyUsd: 19,
    yearlyUsd: 182,
    badgeVi: 'Phổ biến',
    badgeEn: 'Popular',
    descVi: 'Mở khóa không giới hạn thời gian dùng thử cho trung tâm vận hành ổn định.',
    descEn: 'Unlocks continuous production access for growing centers and schools.',
    ctaVi: 'Chọn gói Pro',
    ctaEn: 'Choose Pro',
    featuresVi: [
      'Tất cả tính năng của gói Free, không giới hạn 7 ngày',
      'Tối đa 500 tài khoản & 5 GB dung lượng lưu trữ',
      'Tự đăng ký + Duyệt tài khoản & Import CSV hàng loạt',
      'Thương hiệu riêng (Logo, màu nhấn AA, Email FromName)',
      'Nhật ký kiểm toán (Audit Log) & Khôi phục dữ liệu xóa mềm',
    ],
    featuresEn: [
      'Everything in Free with continuous subscription access',
      'Up to 500 users & 5 GB file storage',
      'Self-registration approvals & bulk CSV invitations',
      'White-label branding (Logo, WCAG AA accent, Email FromName)',
      'Full Audit Logs & Soft-delete record recovery',
    ],
  },
  {
    code: 'max',
    name: 'Max',
    monthlyVnd: 990_000,
    yearlyVnd: 9_504_000, // 20% off
    monthlyUsd: 39,
    yearlyUsd: 374,
    descVi: 'Toàn bộ tính năng Pro kèm bộ trợ lý AI & hỗ trợ mở rộng cho hệ thống lớn.',
    descEn: 'Everything in Pro plus AI teaching assistants and priority support.',
    ctaVi: 'Chọn gói Max',
    ctaEn: 'Choose Max',
    featuresVi: [
      'Toàn bộ tính năng gói Pro (tối đa 2.000 user, 20 GB)',
      'AI sinh câu hỏi trắc nghiệm từ tài liệu giáo viên dán vào',
      'AI gợi ý điểm & nhận xét bài tự luận (GV duyệt điểm cuối)',
      'AI tóm tắt kết quả học tập gửi phụ huynh',
      'AI phát hiện câu hỏi trùng / mơ hồ & Hỗ trợ ưu tiên',
    ],
    featuresEn: [
      'Everything in Pro (up to 2,000 users, 20 GB storage)',
      'AI MCQ generation from teacher-provided study material',
      'AI essay grading & feedback suggestions (teacher-approved)',
      'AI student progress summaries for parents',
      'AI duplicate/ambiguous question detection & priority support',
    ],
  },
];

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

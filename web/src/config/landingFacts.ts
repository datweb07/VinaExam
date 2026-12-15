/**
 * Centralized, verifiable product facts and labeled sample data for the Landing Page.
 *
 * Rule:
 * - `PRODUCT_FACTS` must only contain numbers verified directly in code/docs.
 * - `SAMPLE_DATA` is strictly for UI mockups and must always be accompanied by a
 *   "Dữ liệu minh họa" / "Sample data" label in the UI.
 */

export const LANDING_FACTS = {
  /** Verified in `web/src/config/legalEntity.ts` (`LANDING_PLANS[0].trialDays`) */
  trialDays: 7,
  /** Verified in `web/src/lib/types.ts` (`QuestionType` union: SingleChoice, MultipleChoice, TrueFalse, FillInTheBlank, Essay, Matching, Ordering) */
  questionTypes: 7,
  /** Verified in `web/src/components/RoleGuard.tsx` & `web/src/lib/types.ts` (Admin, Teacher, Student, Parent) */
  centerRoles: 4,
  /** Verified in `LandingPage` FAQ & `BillingTermsPage` / `PrivacyPage` retention policy */
  lockedRetentionDays: 30,
  /** Verified in `web/src/config/legalEntity.ts` (`LANDING_PLANS`: Free, Pro, Max) */
  planTiers: 3,
  /** Verified in `web/src/config/legalEntity.ts` (`yearlyVnd` vs `monthlyVnd * 12`) */
  yearlyDiscountPercent: 20,
} as const;

export const LANDING_MEDIA = {
  heroBackground: { src: '/landing/bg-hero.webp', width: 1920, height: 1080, altVi: 'Phòng thi tại trung tâm đào tạo', altEn: 'An examination room at a training center' },
  dashboardPreview: { src: '/landing/dashboard-preview.webp', width: 1600, height: 1000, altVi: 'Bản xem trước bảng điều khiển VinaExam', altEn: 'VinaExam dashboard preview' },
  roleTeacher: { src: '/landing/role-teacher.webp', width: 1200, height: 900, altVi: 'Giáo viên sử dụng nền tảng', altEn: 'A teacher using the platform' },
  roleStudent: { src: '/landing/role-student.webp', width: 1200, height: 900, altVi: 'Học viên làm bài trên nền tảng', altEn: 'A student taking an exam on the platform' },
  roleManager: { src: '/landing/role-manager.webp', width: 1200, height: 900, altVi: 'Quản lý trung tâm vận hành lớp học', altEn: 'A center manager coordinating classes' },
  gallery1: { src: '/landing/gallery-1.webp', width: 1000, height: 700, altVi: 'Không gian lớp học', altEn: 'A classroom' },
  gallery2: { src: '/landing/gallery-2.webp', width: 1000, height: 700, altVi: 'Học viên sử dụng máy tính', altEn: 'Students using computers' },
  gallery3: { src: '/landing/gallery-3.webp', width: 1000, height: 700, altVi: 'Giáo viên hướng dẫn học viên', altEn: 'A teacher guiding students' },
  gallery4: { src: '/landing/gallery-4.webp', width: 1000, height: 700, altVi: 'Phòng học tại trung tâm', altEn: 'A training center classroom' },
  securityBackground: { src: '/landing/bg-security.webp', width: 1920, height: 1080, altVi: 'Không gian làm việc bảo mật', altEn: 'A secure working environment' },
  ctaBackground: { src: '/landing/bg-cta.webp', width: 1920, height: 1000, altVi: 'Không gian học tập hiện đại', altEn: 'A modern learning environment' },
  heroTeacher: {
    src: '/landing/hero-teacher.webp',
    width: 960,
    height: 720,
    aspectClass: 'aspect-[4/3]',
    altVi: 'Giáo viên đang hướng dẫn học viên trong lớp học tại trung tâm đào tạo',
    altEn: 'A teacher guiding students inside a training center classroom',
    placeholderVi: 'Ảnh giáo viên hướng dẫn lớp học',
    placeholderEn: 'Teacher guiding a classroom photo',
    filename: 'web/public/landing/hero-teacher.webp',
  },
  studentExam: {
    src: '/landing/student-exam.webp',
    width: 800,
    height: 600,
    aspectClass: 'aspect-[4/3]',
    altVi: 'Học viên làm bài kiểm tra trực tuyến trên máy tính xách tay',
    altEn: 'A student taking an online exam on a laptop',
    placeholderVi: 'Ảnh học viên làm bài thi trên laptop',
    placeholderEn: 'Student taking an exam on laptop photo',
    filename: 'web/public/landing/student-exam.webp',
  },
  centerManager: {
    src: '/landing/center-manager.webp',
    width: 800,
    height: 560,
    aspectClass: 'aspect-[10/7]',
    altVi: 'Quản lý trung tâm đào tạo làm việc trên máy tính',
    altEn: 'A training center manager working at a computer',
    placeholderVi: 'Ảnh quản lý trung tâm làm việc với máy tính',
    placeholderEn: 'Center manager working at a computer photo',
    filename: 'web/public/landing/center-manager.webp',
  },
} as const;

/**
 * Realistic sample numbers used ONLY inside UI preview mockups.
 * Every mockup rendering these values displays a "Dữ liệu minh họa" / "Sample data" caption.
 */
export const LANDING_SAMPLE_DATA = {
  hero: {
    examTitleVi: 'Kiểm tra giữa kỳ · Tiếng Anh B1',
    examTitleEn: 'Mid-term Test · English B1',
    initialRemainingSeconds: 26 * 60 + 42,
    submittedStudents: 27,
    totalStudents: 28,
    latestStudentVi: 'Nguyễn Minh Anh',
    latestStudentEn: 'Minh Anh Nguyen',
    latestScore: 8.5,
    latestCorrect: 34,
    latestTotal: 40,
    tuitionAmountVi: '2.400.000 ₫',
    tuitionAmountEn: '2,400,000 VND',
    tuitionClassVi: 'Lớp IELTS 6.0 · T10',
    tuitionClassEn: 'IELTS 6.0 · Oct',
  },
  featureMockups: {
    exam: {
      classSize: 28,
      averageScore: 7.4,
      submissionRate: 96,
    },
    classroom: {
      classNameVi: 'Lớp Toán 10A · Sáng T7',
      classNameEn: 'Math 10A · Sat Morning',
      students: [
        { nameVi: 'Trần Gia Huy', nameEn: 'Gia Huy Tran', attendance: 95, avg: '8,4', avgEn: '8.4', status: 'present' as const },
        { nameVi: 'Lê Thảo Vy', nameEn: 'Thao Vy Le', attendance: 100, avg: '9,1', avgEn: '9.1', status: 'present' as const },
        { nameVi: 'Phạm Quốc Bảo', nameEn: 'Quoc Bao Pham', attendance: 88, avg: '7,2', avgEn: '7.2', status: 'late' as const },
        { nameVi: 'Nguyễn Ngọc Hân', nameEn: 'Ngoc Han Nguyen', attendance: 92, avg: '7,8', avgEn: '7.8', status: 'present' as const },
      ],
    },
    tuition: {
      invoices: [
        { code: 'HP-2026-104', studentVi: 'Lê Thảo Vy', studentEn: 'Thao Vy Le', amountVi: '2.400.000 ₫', amountEn: '2,400,000 VND', paid: true },
        { code: 'HP-2026-105', studentVi: 'Trần Gia Huy', studentEn: 'Gia Huy Tran', amountVi: '2.400.000 ₫', amountEn: '2,400,000 VND', paid: true },
        { code: 'HP-2026-106', studentVi: 'Phạm Quốc Bảo', studentEn: 'Quoc Bao Pham', amountVi: '1.200.000 ₫', amountEn: '1,200,000 VND', paid: false },
      ],
    },
  },
} as const;

import { ArrowLeft, Printer } from 'lucide-react';
import { Link } from 'react-router-dom';
import { FloatingActions } from '../components/landing/FloatingActions';
import { Badge, Button, Card } from '../components/ui';
import {
  LEGAL_DOC_VERSION,
  LEGAL_EFFECTIVE_DATE,
  LEGAL_UPDATED_DATE,
  legalEntity,
} from '../config/legalEntity';
import { useLocale } from '../i18n/useLocale';

export type LegalDocKey = 'terms' | 'privacy' | 'billing-terms' | 'dpa' | 'cookies';

interface LegalSection {
  id: string;
  title: string;
  paragraphs: string[];
}

interface LegalDocumentContent {
  title: string;
  subtitle: string;
  sections: LegalSection[];
}

function getLegalDoc(docKey: LegalDocKey, isEn: boolean): LegalDocumentContent {
  const opInfo = `${legalEntity.name} (${isEn ? 'Tax ID / Business Reg.' : 'MST / ĐKKD'}: ${legalEntity.taxId}; ${isEn ? 'Representative' : 'Đại diện pháp luật'}: ${legalEntity.representative}; ${isEn ? 'Address' : 'Địa chỉ'}: ${legalEntity.address}; Email: ${legalEntity.email}; ${isEn ? 'Phone' : 'Điện thoại'}: ${legalEntity.phone}).`;

  switch (docKey) {
    case 'terms':
      return isEn
        ? {
          title: 'Terms of Service',
          subtitle: 'Governing commercial production use of the VinaExam SaaS platform.',
          sections: [
            {
              id: 'scope',
              title: '1. Commercial Service & Scope',
              paragraphs: [
                'VinaExam is a live commercial multi-tenant B2B SaaS platform (not a demo or non-production sandbox) providing online examination, anti-cheat monitoring, learning management (LMS), and tuition ledger tools for educational centers and schools ("Organization" or "Customer").',
                `Operating Entity: ${opInfo}`,
                'These Terms are governed by the laws of the Socialist Republic of Vietnam, including the Law on Electronic Transactions No. 20/2023/QH15 (effective 01/07/2024), the Law on Protection of Consumers\' Rights No. 19/2023/QH15 (effective 01/07/2024), and the Law on Personal Data Protection No. 91/2025/QH15 (effective 01/01/2026).',
              ],
            },
            {
              id: 'accounts',
              title: '2. Organization Accounts & Responsibilities',
              paragraphs: [
                'Each Organization receives an isolated tenant workspace. The Organization Administrator is solely responsible for managing user invitations, role assignments, self-registration approvals, password hygiene, and the legality of all exam content, study materials, and student records uploaded to their workspace.',
                'Prohibited conduct includes: attempting cross-tenant access or IDOR exploitation, uploading unlawful/copyright-infringing material, abusing email/webhook endpoints, scraping, or bypassing plan quotas.',
              ],
            },
            {
              id: 'plans-trial',
              title: '3. Plans, 7-Day Free Trial & Account Locking',
              paragraphs: [
                'New Organizations start with a 7-day Free Trial granting full access to core Exam and LMS features. Upon expiration without an active Pro or Max subscription, operational access is locked (while Administrators retain restricted access to upgrade, export data, or contact support).',
                'Locked tenant data is retained for 30 days (DataRetentionDays) with advance warning emails before permanent deletion/anonymization.',
              ],
            },
            {
              id: 'ai-features',
              title: '4. AI Features & Limitations (Max Plan)',
              paragraphs: [
                'AI-assisted features (question generation, essay grading suggestions, parent summaries, quality checks) are assistive tools only. Teachers and Administrators remain strictly responsible for reviewing and approving all final exam questions, scores, and communications.',
              ],
            },
            {
              id: 'ip-liability',
              title: '5. Intellectual Property, SLA & Limitation of Liability',
              paragraphs: [
                'Organizations retain full ownership of their question banks, student data, and course materials. VinaExam retains all rights to the platform software, design system, and trademarks.',
                'Students, teachers, and parents may sign in with Google only when their Center enables this option. Center Administrators and SuperAdmins must use email and password. Google provides a verified email address, display name, and stable subject identifier for authentication and tenant account linking. Users can unlink Google from Profile after setting a password.',
                'Service is provided on a commercially reasonable availability basis without guaranteeing zero downtime. To the fullest extent permitted by Vietnamese law, total aggregate liability shall not exceed the subscription fees actually paid by the Organization in the preceding 3 months.',
              ],
            },
            {
              id: 'disputes',
              title: '6. Governing Law & Dispute Resolution',
              paragraphs: [
                'Disputes shall first be resolved amicably within 30 days. Failing amicable settlement, either party may bring the dispute before a competent People\'s Court in Vietnam or Vietnam International Arbitration Centre (VIAC) as mutually agreed.',
              ],
            },
          ],
        }
        : {
          title: 'Điều khoản Sử dụng Dịch vụ',
          subtitle: 'Áp dụng cho việc vận hành thương mại chính thức trên nền tảng SaaS VinaExam.',
          sections: [
            {
              id: 'scope',
              title: '1. Phạm vi dịch vụ thương mại & Căn cứ pháp lý',
              paragraphs: [
                'VinaExam là nền tảng SaaS B2B đa trung tâm đang vận hành thương mại thực tế (không phải bản demo hay thử nghiệm nội bộ), cung cấp công cụ thi trực tuyến, giám sát chống gian lận, quản lý lớp học (LMS) và sổ cái học phí cho các trung tâm/trường học ("Khách hàng" hoặc "Trung tâm").',
                `Đơn vị vận hành: ${opInfo}`,
                'Điều khoản này được điều chỉnh theo pháp luật nước Cộng hòa Xã hội Chủ nghĩa Việt Nam, bao gồm Luật Giao dịch điện tử số 20/2023/QH15 (hiệu lực 01/07/2024), Luật Bảo vệ quyền lợi người tiêu dùng số 19/2023/QH15 (hiệu lực 01/07/2024), và Luật Bảo vệ dữ liệu cá nhân số 91/2025/QH15 (hiệu lực 01/01/2026).',
              ],
            },
            {
              id: 'accounts',
              title: '2. Tài khoản Trung tâm & Trách nhiệm',
              paragraphs: [
                'Mỗi Trung tâm được cấp một không gian dữ liệu cô lập theo mã định danh (Tenant). Quản trị viên Trung tâm chịu trách nhiệm quản lý phân quyền, lời mời, duyệt đăng ký và tính hợp pháp của toàn bộ ngân hàng câu hỏi, tài liệu, danh sách học viên thuộc phạm vi Trung tâm.',
                'Học sinh, giáo viên và phụ huynh có thể đăng nhập bằng Google nếu Trung tâm bật tính năng này. Quản trị viên Trung tâm và SuperAdmin phải dùng email và mật khẩu. Google cung cấp email đã xác minh, tên hiển thị và mã định danh ổn định để xác thực/liên kết tài khoản theo Trung tâm. Người dùng có thể hủy liên kết trong Hồ sơ sau khi đặt mật khẩu.',
                'Nghiêm cấm mọi hành vi: cố tình truy cập dữ liệu chéo trung tâm (IDOR), tấn công hệ thống, spam email/webhook, phát tán nội dung vi phạm pháp luật hoặc bản quyền, vượt giới hạn gói trái phép.',
              ],
            },
            {
              id: 'plans-trial',
              title: '3. Gói dịch vụ, Dùng thử 7 ngày & Khóa tài khoản',
              paragraphs: [
                'Trung tâm mới được dùng thử miễn phí 7 ngày với đầy đủ tính năng lõi. Hết hạn dùng thử mà chưa nâng cấp gói Pro/Max, hệ thống sẽ chuyển sang trạng thái Khóa (Locked): người dùng thường tạm ngưng truy cập, trong khi Quản trị viên Trung tâm vẫn đăng nhập được vùng hẹp để thanh toán nâng cấp, xuất dữ liệu hoặc liên hệ hỗ trợ.',
                'Dữ liệu của Trung tâm bị khóa được lưu giữ tối thiểu 30 ngày (kèm email cảnh báo trước khi xóa) trước khi xóa vĩnh viễn/ẩn danh hóa.',
              ],
            },
            {
              id: 'ai-features',
              title: '4. Tính năng AI & Giới hạn trách nhiệm (Gói Max)',
              paragraphs: [
                'Các tính năng AI (sinh câu hỏi, gợi ý chấm tự luận, tóm tắt nhận xét gửi phụ huynh, phát hiện câu hỏi mơ hồ) chỉ mang tính chất hỗ trợ. Giáo viên và Trung tâm luôn là người kiểm duyệt và chịu trách nhiệm cuối cùng về đề thi, điểm số và thông tin gửi ra ngoài.',
              ],
            },
            {
              id: 'ip-liability',
              title: '5. Sở hữu trí tuệ, Mức độ sẵn sàng & Giới hạn trách nhiệm',
              paragraphs: [
                'Trung tâm giữ toàn quyền sở hữu đối với câu hỏi, tài liệu giảng dạy và dữ liệu học viên của mình. Đơn vị vận hành giữ quyền sở hữu trí tuệ đối với mã nguồn, giao diện và thương hiệu VinaExam.',
                'Trong phạm vi tối đa pháp luật Việt Nam cho phép, tổng mức bồi thường thiệt hại (nếu có) không vượt quá tổng phí thuê bao mà Trung tâm đã thực thanh toán trong 03 tháng liền kề trước thời điểm phát sinh sự cố.',
              ],
            },
            {
              id: 'disputes',
              title: '6. Luật áp dụng & Giải quyết tranh chấp',
              paragraphs: [
                'Mọi tranh chấp trước hết được giải quyết thông qua thương lượng trong 30 ngày. Trường hợp không đạt thỏa thuận, tranh chấp sẽ được giải quyết tại Tòa án nhân dân có thẩm quyền tại Việt Nam theo quy định pháp luật.',
              ],
            },
          ],
        };

    case 'privacy':
      return isEn
        ? {
          title: 'Privacy & Personal Data Protection Policy',
          subtitle: 'Compliant with Vietnam Personal Data Protection Law No. 91/2025/QH15 & Decree 356/2025/NĐ-CP.',
          sections: [
            {
              id: 'legal-basis',
              title: '1. Legal Framework & Controller/Processor Roles',
              paragraphs: [
                'This policy is established pursuant to the Law on Personal Data Protection No. 91/2025/QH15 (passed 26/06/2025, effective 01/01/2026) and Decree No. 356/2025/NĐ-CP (issued 31/12/2025, effective 01/01/2026).',
                `For center representatives and platform billing contacts, ${legalEntity.name} acts as Data Controller. For students, teachers, and parents managed inside a Center's workspace, the Center is the Data Controller and VinaExam acts strictly as Data Processor.`,
              ],
            },
            {
              id: 'data-collected',
              title: '2. Personal Data Collected & Purposes',
              paragraphs: [
                'Account & Identity: full name, email address, phone number, role, hashed password (PBKDF2-HMAC-SHA512), avatar image.',
                'Optional Google sign-in: the verified email address, display name, and stable Google subject identifier (sub). VinaExam uses these claims to authenticate and link one Google identity per user per Center. We do not fetch, store, or hotlink Google profile photos. Google is the identity provider; no Gmail, Drive, Calendar, or other Google API access is requested. ID tokens are validated by the backend and never stored in audit logs. Administrators cannot use or link Google.',
                'Academic & Proctoring: exam answers, grades, attendance records, assignment submissions, and anti-cheat session telemetry (tab switches, IP/User-Agent logs for exam integrity).',
                'Billing & Audit: tuition invoices, immutable payment ledger entries, bank transfer reconciliation references, and security audit logs.',
              ],
            },
            {
              id: 'minors',
              title: '3. Data of Minors (Children)',
              paragraphs: [
                'Where a Center enrolls students under 16 years of age, the Center (as Data Controller) is responsible for obtaining verifiable consent from parents or legal guardians in accordance with Vietnamese law before creating accounts or processing student data.',
              ],
            },
            {
              id: 'third-parties',
              title: '4. Third-Party Sub-processors & Cross-Border Transfers',
              paragraphs: [
                'To operate the service, limited data may be processed by infrastructure providers: PostgreSQL cloud hosting, Cloudinary (media storage), SMTP/transactional email provider, SePay/Vietnamese banks (payment reconciliation), and optional AI providers (only on Max plan; student PII is anonymized/stripped before AI inference whenever not strictly required).',
                'Where cloud infrastructure involves cross-border data storage/processing, VinaExam prepares impact assessment dossiers in compliance with Law 91/2025/QH15 and Decree 356/2025/NĐ-CP.',
              ],
            },
            {
              id: 'retention-security',
              title: '5. Retention (Including 30-Day Post-Lock Window) & Security',
              paragraphs: [
                'Active tenant data is retained for the duration of the service relationship. After an account is locked due to expired trial/subscription, data is retained for 30 days (with advance email notifications) before permanent deletion or anonymization.',
                'Security controls include strict per-tenant isolation (TenantId + global query filters), PBKDF2 password hashing, SHA-256 hashed one-time tokens, encrypted payment secrets, HTTPS/TLS, and immutable audit logs. In the event of a personal data breach, affected parties and competent authorities will be notified within statutory timelines.',
              ],
            },
            {
              id: 'rights',
              title: '6. Data Subject Rights & Contact Channel',
              paragraphs: [
                'Data subjects have the right to be informed, consent/withdraw consent, access, rectify, delete, restrict processing, obtain a copy of data, and file complaints under Law 91/2025/QH15.',
                `Privacy contact channel: ${legalEntity.privacyEmail} (or contact your Center Administrator for student/teacher records).`,
              ],
            },
          ],
        }
        : {
          title: 'Chính sách Bảo mật & Xử lý Dữ liệu Cá nhân',
          subtitle: 'Tuân thủ Luật Bảo vệ dữ liệu cá nhân số 91/2025/QH15 và Nghị định 356/2025/NĐ-CP.',
          sections: [
            {
              id: 'legal-basis',
              title: '1. Căn cứ pháp lý & Phân định vai trò',
              paragraphs: [
                'Chính sách này được ban hành căn cứ Luật Bảo vệ dữ liệu cá nhân số 91/2025/QH15 (thông qua ngày 26/06/2025, hiệu lực 01/01/2026) và Nghị định số 356/2025/NĐ-CP (ban hành ngày 31/12/2025, hiệu lực 01/01/2026).',
                `Đối với dữ liệu đại diện đăng ký và thanh toán gói, ${legalEntity.name} là Bên kiểm soát dữ liệu. Đối với dữ liệu học viên, giáo viên, phụ huynh trong không gian của từng Trung tâm, Trung tâm là Bên kiểm soát dữ liệu và VinaExam là Bên xử lý dữ liệu theo ủy quyền.`,
              ],
            },
            {
              id: 'data-collected',
              title: '2. Loại dữ liệu thu thập & Mục đích xử lý',
              paragraphs: [
                'Dữ liệu định danh & tài khoản: họ tên, email, số điện thoại, vai trò, mật khẩu dạng băm (PBKDF2-HMAC-SHA512), ảnh đại diện.',
                'Đăng nhập Google (tùy chọn): email đã xác minh, tên hiển thị và mã định danh Google ổn định (sub). VinaExam dùng các claim này để xác thực và liên kết tối đa một danh tính Google cho mỗi người dùng tại mỗi Trung tâm. Chúng tôi không tải, lưu hay hotlink ảnh hồ sơ Google; không xin quyền Gmail, Drive, Calendar hay API Google khác. Backend xác minh ID token và không lưu token trong audit log. Quản trị viên không được đăng nhập/liên kết Google.',
                'Dữ liệu học tập & khảo thí: bài làm, điểm số, điểm danh, bài tập, sự kiện chống gian lận trong phiên thi (chuyển tab, IP/User-Agent phục vụ đảm bảo công bằng kỳ thi).',
                'Dữ liệu tài chính & kiểm toán: hóa đơn học phí, sổ cái thanh toán bất biến, mã đối soát ngân hàng và nhật ký kiểm toán bảo mật (AuditLog).',
              ],
            },
            {
              id: 'minors',
              title: '3. Dữ liệu cá nhân của trẻ em / người chưa thành niên',
              paragraphs: [
                'Trường hợp Trung tâm quản lý học viên dưới 16 tuổi, Trung tâm (với tư cách Bên kiểm soát dữ liệu) có trách nhiệm xin sự đồng ý hợp lệ của cha, mẹ hoặc người giám hộ hợp pháp trước khi khởi tạo tài khoản và đưa dữ liệu lên nền tảng.',
              ],
            },
            {
              id: 'third-parties',
              title: '4. Chia sẻ với bên thứ ba & Chuyển dữ liệu ra nước ngoài',
              paragraphs: [
                'Hệ thống sử dụng các đối tác hạ tầng gồm: dịch vụ lưu trữ cơ sở dữ liệu PostgreSQL, Cloudinary (lưu trữ ảnh/tài liệu), nhà cung cấp SMTP gửi email, SePay/ngân hàng Việt Nam (đối soát chuyển khoản), và nhà cung cấp AI (chỉ áp dụng ở gói Max; dữ liệu định danh học sinh được ẩn danh hóa tối đa trước khi gửi tới AI).',
                'Trường hợp hạ tầng đám mây có lưu trữ/xử lý ngoài lãnh thổ Việt Nam, Đơn vị vận hành thực hiện hồ sơ đánh giá tác động theo Luật 91/2025/QH15 và Nghị định 356/2025/NĐ-CP.',
              ],
            },
            {
              id: 'retention-security',
              title: '5. Thời gian lưu giữ (30 ngày sau khóa) & Biện pháp bảo mật',
              paragraphs: [
                'Dữ liệu được lưu giữ trong suốt thời gian Trung tâm sử dụng dịch vụ. Khi Trung tâm bị khóa do hết hạn dùng thử/thuê bao, dữ liệu được lưu giữ thêm 30 ngày kèm email cảnh báo trước khi xóa vĩnh viễn hoặc ẩn danh hóa.',
                'Biện pháp kỹ thuật: cô lập tuyệt đối theo TenantId (EF Core Global Query Filter), băm mật khẩu PBKDF2, token một lần băm SHA-256, mã hóa bí mật thanh toán, truyền tải HTTPS/TLS và AuditLog. Khi xảy ra sự cố lộ lọt dữ liệu cá nhân, chúng tôi thông báo cho cơ quan có thẩm quyền và bên liên quan theo đúng thời hạn luật định.',
              ],
            },
            {
              id: 'rights',
              title: '6. Quyền của chủ thể dữ liệu & Kênh tiếp nhận',
              paragraphs: [
                'Chủ thể dữ liệu có đầy đủ quyền được biết, quyền đồng ý/rút lại sự đồng ý, quyền truy cập, chỉnh sửa, xóa, hạn chế xử lý, cung cấp bản sao dữ liệu và khiếu nại theo Luật 91/2025/QH15.',
                `Kênh tiếp nhận yêu cầu về dữ liệu cá nhân: ${legalEntity.privacyEmail} (hoặc liên hệ trực tiếp Quản trị viên Trung tâm nơi bạn đang theo học).`,
              ],
            },
          ],
        };

    case 'billing-terms':
      return isEn
        ? {
          title: 'Billing, Trial & Refund Policy',
          subtitle: 'Transparent VND bank transfer billing via VietQR & SePay.',
          sections: [
            {
              id: 'currency',
              title: '1. Pricing Currency & Payment Method',
              paragraphs: [
                'All official subscription payments are settled exclusively in Vietnamese Dong (VND) via VietQR bank transfer reconciled automatically through SePay. USD figures shown in the English interface are reference estimates only.',
                'VinaExam does NOT store credit cards and does NOT auto-debit your bank account. Each renewal is initiated explicitly by your Center Administrator.',
              ],
            },
            {
              id: 'orders-expiry',
              title: '2. Payment Orders, Expiration & Reconciliation',
              paragraphs: [
                'Each upgrade or renewal generates a unique payment code (e.g., VNEXXXXXXX) valid for 24 hours. Transfers with exact amount and matching code activate the plan immediately upon SePay webhook confirmation.',
                'Transfers with wrong amounts, missing/mismatched codes, or paid after order expiration are routed to our manual reconciliation queue for SuperAdmin verification within 1 business day.',
              ],
            },
            {
              id: 'refunds',
              title: '3. Refunds & Cancellation',
              paragraphs: [
                'Because every Center receives a full-featured 7-day Free Trial prior to payment, paid subscription fees are generally non-refundable once activated, except in cases of duplicate accidental transfers, verified billing errors, or prolonged platform outage exceeding 72 consecutive hours.',
                `To request manual reconciliation or an eligible refund, email ${legalEntity.email} with your order code and bank transfer receipt.`,
              ],
            },
            {
              id: 'invoices',
              title: '4. Payment Receipts & Tax Invoices',
              paragraphs: [
                'A downloadable PDF payment receipt is issued automatically for every confirmed payment. Issuance of statutory VAT/e-invoices depends on the legal/tax registration status of the Operating Entity and will be handled upon request with the Center\'s Tax ID.',
              ],
            },
          ],
        }
        : {
          title: 'Chính sách Thanh toán, Dùng thử & Hoàn tiền',
          subtitle: 'Quy định rõ ràng về thanh toán chuyển khoản VND qua VietQR & SePay.',
          sections: [
            {
              id: 'currency',
              title: '1. Đơn vị tiền tệ & Phương thức thanh toán',
              paragraphs: [
                'Mọi giao dịch thanh toán gói dịch vụ chính thức đều được thực hiện bằng Đồng Việt Nam (VND) qua chuyển khoản ngân hàng VietQR và đối soát tự động qua SePay. Giá USD hiển thị trên giao diện tiếng Anh chỉ mang tính tham khảo.',
                'VinaExam không lưu thẻ thanh toán và không tự động trừ tiền định kỳ. Mọi giao dịch gia hạn đều do Quản trị viên Trung tâm chủ động tạo đơn.',
              ],
            },
            {
              id: 'orders-expiry',
              title: '2. Thời hạn đơn hàng & Đối soát giao dịch bất thường',
              paragraphs: [
                'Mỗi đơn nâng cấp/gia hạn có mã thanh toán duy nhất (ví dụ VNEXXXXXXX) với thời hạn 24 giờ. Giao dịch chuyển đúng số tiền và đúng mã sẽ tự động kích hoạt gói ngay khi nhận webhook SePay.',
                'Trường hợp chuyển sai nội dung, thừa/thiếu tiền hoặc chuyển sau khi đơn hết hạn: hệ thống tự đưa vào hàng chờ đối soát thủ công để bộ phận vận hành kiểm tra và xử lý trong vòng 01 ngày làm việc.',
              ],
            },
            {
              id: 'refunds',
              title: '3. Chính sách Hủy & Hoàn tiền',
              paragraphs: [
                'Do mỗi Trung tâm đều có 07 ngày dùng thử miễn phí đầy đủ tính năng trước khi trả phí, phí thuê bao đã kích hoạt không hoàn lại, ngoại trừ các trường hợp: chuyển khoản trùng lặp, lỗi tính phí từ hệ thống, hoặc gián đoạn dịch vụ kéo dài quá 72 giờ liên tục do lỗi hạ tầng của chúng tôi.',
                `Mọi yêu cầu đối soát hoặc hoàn tiền hợp lệ xin gửi về ${legalEntity.email} kèm mã đơn và biên lai chuyển khoản.`,
              ],
            },
            {
              id: 'invoices',
              title: '4. Biên nhận thanh toán & Hóa đơn',
              paragraphs: [
                'Hệ thống tự động xuất biên nhận PDF cho mỗi lần thanh toán thành công. Việc xuất hóa đơn điện tử theo quy định thuế thực hiện theo tư cách pháp lý của Đơn vị vận hành khi Trung tâm cung cấp đầy đủ thông tin Mã số thuế.',
              ],
            },
          ],
        };

    case 'dpa':
      return isEn
        ? {
          title: 'Data Processing Agreement (DPA)',
          subtitle: 'Allocation of Controller (Center) and Processor (VinaExam) obligations under Law 91/2025/QH15.',
          sections: [
            {
              id: 'roles',
              title: '1. Roles of the Parties',
              paragraphs: [
                'The educational Center/School ("Customer") is the Data Controller with respect to all personal data of its students, parents, teachers, and staff stored on VinaExam.',
                `${legalEntity.name} ("Processor") processes such personal data solely on documented instructions from the Customer to deliver the VinaExam SaaS features.`,
              ],
            },
            {
              id: 'obligations',
              title: '2. Processor & Controller Obligations',
              paragraphs: [
                'Processor shall: maintain strict multi-tenant logical isolation, implement technical/organizational safeguards, restrict staff access via audited SuperAdmin workflows, notify Customer promptly of any personal data breach, and assist Customer in fulfilling data subject access/deletion requests.',
                'Controller shall: establish lawful basis/consent (including parental consent for minors under 16), configure role permissions properly, and ensure accuracy of uploaded records.',
              ],
            },
            {
              id: 'subprocessors-deletion',
              title: '3. Sub-processors & Post-Termination Deletion',
              paragraphs: [
                'Customer authorizes the use of essential sub-processors (cloud PostgreSQL, Cloudinary, SMTP, SePay, and optional AI provider on Max plan with PII minimization).',
                'Upon termination or 30 days after account locking, Customer may export its data; thereafter, Processor will permanently delete or anonymize Customer personal data unless retention is required by Vietnamese law.',
              ],
            },
          ],
        }
        : {
          title: 'Thỏa thuận Xử lý Dữ liệu Cá nhân (DPA)',
          subtitle: 'Phân định trách nhiệm Bên kiểm soát (Trung tâm) và Bên xử lý (VinaExam) theo Luật 91/2025/QH15.',
          sections: [
            {
              id: 'roles',
              title: '1. Vai trò của các Bên',
              paragraphs: [
                'Trung tâm / Trường học ("Khách hàng") là Bên kiểm soát dữ liệu đối với toàn bộ dữ liệu cá nhân của học viên, phụ huynh, giáo viên và nhân sự do mình quản lý trên VinaExam.',
                `${legalEntity.name} ("Bên xử lý") chỉ xử lý dữ liệu cá nhân theo đúng chỉ dẫn và phạm vi cung cấp dịch vụ của Khách hàng.`,
              ],
            },
            {
              id: 'obligations',
              title: '2. Trách nhiệm của hai Bên',
              paragraphs: [
                'Bên xử lý cam kết: duy trì cô lập dữ liệu chéo tenant, áp dụng biện pháp bảo mật kỹ thuật, ghi AuditLog mọi truy cập quản trị, thông báo kịp thời khi xảy ra sự cố lộ lọt dữ liệu và hỗ trợ Khách hàng đáp ứng yêu cầu của chủ thể dữ liệu.',
                'Bên kiểm soát cam kết: có căn cứ pháp lý và sự đồng ý hợp lệ (bao gồm đồng ý của cha mẹ/người giám hộ đối với học viên dưới 16 tuổi), phân quyền đúng người dùng và chịu trách nhiệm về tính chính xác của dữ liệu.',
              ],
            },
            {
              id: 'subprocessors-deletion',
              title: '3. Bên xử lý phụ & Trả/Xóa dữ liệu khi chấm dứt',
              paragraphs: [
                'Khách hàng chấp thuận việc sử dụng các bên xử lý phụ thiết yếu (hạ tầng PostgreSQL, Cloudinary, SMTP, SePay và nhà cung cấp AI ở gói Max với cơ chế ẩn danh hóa PII tối đa).',
                'Khi chấm dứt hợp đồng hoặc trong thời hạn 30 ngày sau khi khóa, Khách hàng có quyền xuất dữ liệu của mình; sau thời hạn đó Bên xử lý sẽ xóa vĩnh viễn hoặc ẩn danh hóa dữ liệu trừ khi pháp luật Việt Nam yêu cầu lưu giữ.',
              ],
            },
          ],
        };

    case 'cookies':
      return isEn
        ? {
          title: 'Cookie & Local Storage Policy',
          subtitle: 'Minimal, strictly necessary browser storage only - no advertising trackers.',
          sections: [
            {
              id: 'what-we-use',
              title: '1. Strictly Necessary Browser Storage',
              paragraphs: [
                'VinaExam does NOT use third-party advertising cookies or cross-site behavioral tracking.',
                'We only use strictly necessary localStorage keys to operate the web application: `vinaexam_auth` (JWT access & refresh session), `vinaexam_theme` (Light/Dark preference), `vinaexam_locale` (VI/EN language), and `vinaexam_sidebar_collapsed` (UI layout preference).',
              ],
            },
            {
              id: 'third-party-tiles',
              title: '2. Embedded Map Tiles',
              paragraphs: [
                'The interactive office map in the landing page footer loads map tiles lazily from CARTO / OpenStreetMap only when scrolled into view. Standard HTTP requests to tile servers carry your browser IP address to deliver map imagery.',
              ],
            },
          ],
        }
        : {
          title: 'Chính sách Cookie & Lưu trữ Cục bộ',
          subtitle: 'Chỉ sử dụng lưu trữ trình duyệt thiết yếu - không theo dõi quảng cáo.',
          sections: [
            {
              id: 'what-we-use',
              title: '1. Dữ liệu lưu trữ thiết yếu trên trình duyệt',
              paragraphs: [
                'VinaExam KHÔNG sử dụng cookie quảng cáo của bên thứ ba hay theo dõi hành vi chéo trang.',
                'Hệ thống chỉ sử dụng các khóa `localStorage` thiết yếu để vận hành ứng dụng: `vinaexam_auth` (phiên đăng nhập JWT/Refresh Token), `vinaexam_theme` (chế độ Sáng/Tối), `vinaexam_locale` (ngôn ngữ VI/EN) và `vinaexam_sidebar_collapsed` (trạng thái thanh điều hướng).',
              ],
            },
            {
              id: 'third-party-tiles',
              title: '2. Tải bản đồ tương tác ở chân trang',
              paragraphs: [
                'Bản đồ trụ sở ở cuối trang giới thiệu chỉ tải lười (lazy-load) lớp nền từ CARTO / OpenStreetMap khi bạn cuộn tới chân trang. Trình duyệt sẽ gửi yêu cầu HTTP tiêu chuẩn tới máy chủ bản đồ để hiển thị hình ảnh.',
              ],
            },
          ],
        };
  }
}

export function LegalPage({ docKey }: { docKey: LegalDocKey }) {
  const { locale, to } = useLocale();
  const isEn = locale === 'en';
  const doc = getLegalDoc(docKey, isEn);

  const navLinks: Array<{ key: LegalDocKey; label: string }> = [
    { key: 'terms', label: isEn ? 'Terms of Service' : 'Điều khoản sử dụng' },
    { key: 'privacy', label: isEn ? 'Privacy Policy' : 'Chính sách bảo mật' },
    { key: 'billing-terms', label: isEn ? 'Billing & Refunds' : 'Thanh toán & Hoàn tiền' },
    { key: 'dpa', label: isEn ? 'Data Processing (DPA)' : 'Xử lý dữ liệu (DPA)' },
    { key: 'cookies', label: isEn ? 'Cookie Policy' : 'Chính sách Cookie' },
  ];

  return (
    <div className="min-h-screen bg-bg text-fg">
      <header className="sticky top-0 z-30 border-b border-border bg-bg/95 backdrop-blur-sm print:hidden">
        <div className="mx-auto flex max-w-5xl items-center justify-between px-4 py-3 sm:px-6">
          <Link to={to('/')} className="inline-flex items-center gap-1.5 text-ds-sm font-medium text-fg hover:text-info">
            <ArrowLeft className="h-4 w-4" />
            VinaExam
          </Link>
          <div className="flex items-center gap-2">
            <Button size="sm" variant="secondary" leftIcon={<Printer className="h-3.5 w-3.5" />} onClick={() => window.print()}>
              {isEn ? 'Print / PDF' : 'In / Lưu PDF'}
            </Button>
          </div>
        </div>
      </header>

      <main className="mx-auto max-w-5xl px-4 py-8 sm:px-6">
        <div className="mb-6 flex flex-wrap gap-2 print:hidden">
          {navLinks.map((item) => (
            <Link
              key={item.key}
              to={to(`/${item.key}`)}
              className={`rounded-pill border px-3 py-1 text-ds-xs font-medium transition-colors ${item.key === docKey
                  ? 'border-primary bg-primary text-primary-fg'
                  : 'border-border bg-bg text-fg-secondary hover:text-fg'
                }`}
            >
              {item.label}
            </Link>
          ))}
        </div>

        <div className="grid gap-8 lg:grid-cols-[240px_1fr]">
          {/* Table of Contents */}
          <aside className="hidden lg:block print:hidden">
            <div className="sticky top-20 space-y-2">
              <p className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                {isEn ? 'On this page' : 'Mục lục'}
              </p>
              <ul className="space-y-1.5 text-ds-xs">
                {doc.sections.map((s) => (
                  <li key={s.id}>
                    <a href={`#${s.id}`} className="text-fg-secondary hover:text-info transition-colors">
                      {s.title}
                    </a>
                  </li>
                ))}
              </ul>
            </div>
          </aside>

          {/* Document Body */}
          <article className="space-y-6">
            <div className="border-b border-border pb-5">
              <div className="flex flex-wrap items-center gap-2 mb-2">
                <Badge tone="neutral">{LEGAL_DOC_VERSION}</Badge>
                <span className="text-ds-xs text-fg-secondary">
                  {isEn ? `Effective: ${LEGAL_EFFECTIVE_DATE}` : `Hiệu lực từ: ${LEGAL_EFFECTIVE_DATE}`} ·{' '}
                  {isEn ? `Updated: ${LEGAL_UPDATED_DATE}` : `Cập nhật: ${LEGAL_UPDATED_DATE}`}
                </span>
              </div>
              <h1 className="text-ds-2xl font-semibold text-fg">{doc.title}</h1>
              <p className="mt-1.5 text-ds-sm text-fg-secondary">{doc.subtitle}</p>
            </div>

            {doc.sections.map((s) => (
              <section key={s.id} id={s.id} className="scroll-mt-20 space-y-2.5">
                <h2 className="text-ds-lg font-semibold text-fg">{s.title}</h2>
                {s.paragraphs.map((p, idx) => (
                  <p key={idx} className="text-ds-sm leading-relaxed text-fg-secondary">
                    {p}
                  </p>
                ))}
              </section>
            ))}

            <Card className="mt-8 bg-surface/60 text-ds-xs text-fg-secondary space-y-1">
              <p className="font-semibold text-fg">{isEn ? 'Operating Entity Information' : 'Thông tin Đơn vị Vận hành'}</p>
              <p>{legalEntity.name}</p>
              <p>{isEn ? 'Tax ID / Business Reg.' : 'MST / ĐKKD'}: {legalEntity.taxId}</p>
              <p>{isEn ? 'Address' : 'Địa chỉ'}: {legalEntity.address}</p>
              <p>Email: {legalEntity.email} · {isEn ? 'Privacy' : 'Dữ liệu cá nhân'}: {legalEntity.privacyEmail} · Tel: {legalEntity.phone}</p>
            </Card>
          </article>
        </div>
      </main>
      <FloatingActions isEn={isEn} locale={locale} to={to} />
    </div>
  );
}

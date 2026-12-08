# Cấu hình Trợ lý AI Đa nhà cung cấp (OpenRouter, Groq, Gemini, OpenAI...)

VinaExam sử dụng **Real AI Wrapper** (`ConfigurableAiProvider` triển khai `IAiProvider`) đọc cấu hình hoàn toàn từ biến môi trường (`Ai__*`) qua `IOptionsMonitor<AiOptions>` — **không fake dữ liệu** và **không hardcode API key**. Bạn có thể đổi nhà cung cấp, API key hoặc tên model bất cứ lúc nào chỉ bằng cách đổi biến môi trường.

## 1. Danh sách biến môi trường (`Ai__*`)

| Biến môi trường | Giá trị mặc định | Mô tả |
| --- | --- | --- |
| `Ai__Provider` | `OpenAiCompatible` | `OpenAiCompatible` (OpenRouter, Groq, OpenAI, DeepSeek, Together, Mistral, Ollama) hoặc `Gemini` (Google Gemini REST API) |
| `Ai__BaseUrl` | `https://openrouter.ai/api/v1` | Endpoint gốc (không có dấu `/` cuối) |
| `Ai__ApiKey` | *(trống)* | API Key bí mật lấy từ nhà cung cấp AI (bắt buộc để gọi AI thật) |
| `Ai__Model` | `meta-llama/llama-3.3-70b-instruct:free` | Mã model cần gọi |
| `Ai__TimeoutSeconds` | `45` | Thời gian chờ tối đa (5–180 giây) |
| `Ai__MaxTokens` | `2048` | Số token đầu ra tối đa |
| `Ai__Temperature` | `0.4` | Độ sáng tạo (0.0 – 1.0) |
| `Ai__SiteUrl` | *(trống)* | Gửi header `HTTP-Referer` (khuyến nghị cho OpenRouter) |
| `Ai__SiteName` | `VinaExam` | Gửi header `X-Title` (khuyến nghị cho OpenRouter) |

---

## 2. Mẫu cấu hình nhanh theo từng nhà cung cấp

### A. OpenRouter (nhiều model miễn phí & trả phí)
```env
Ai__Provider=OpenAiCompatible
Ai__BaseUrl=https://openrouter.ai/api/v1
Ai__ApiKey=sk-or-v1-xxxxxxxxxxxx
Ai__Model=meta-llama/llama-3.3-70b-instruct:free
Ai__SiteUrl=https://vinaexam.vn
Ai__SiteName=VinaExam
```

### B. Groq (tốc độ phản hồi cực nhanh)
```env
Ai__Provider=OpenAiCompatible
Ai__BaseUrl=https://api.groq.com/openai/v1
Ai__ApiKey=gsk_xxxxxxxxxxxx
Ai__Model=llama-3.3-70b-versatile
```

### C. Google Gemini API (trực tiếp, không lộ key trên URL)
```env
Ai__Provider=Gemini
Ai__BaseUrl=https://generativelanguage.googleapis.com/v1beta
Ai__ApiKey=AIzaSyxxxxxxxxxxxx
Ai__Model=gemini-2.5-flash
```
> Lưu ý bảo mật: `ConfigurableAiProvider` truyền khóa Gemini qua header `x-goog-api-key` (không đặt trên query string `?key=...`) để tránh rò rỉ khóa vào access log hoặc proxy log.

### D. OpenAI / DeepSeek / Ollama (Local)
```env
# OpenAI
Ai__Provider=OpenAiCompatible
Ai__BaseUrl=https://api.openai.com/v1
Ai__ApiKey=sk-xxxxxxxxxxxx
Ai__Model=gpt-4o-mini

# Ollama cục bộ
Ai__Provider=OpenAiCompatible
Ai__BaseUrl=http://host.docker.internal:11434/v1
Ai__ApiKey=ollama
Ai__Model=qwen2.5:7b
```

---

## 3. Kiểm soát quyền (Entitlement) & Hạn mức hàng tháng

- **Quyền tính năng**: Toàn bộ endpoint sinh nội dung `/api/v1/ai/generate-questions`, `/api/v1/ai/assist-grading`, `/api/v1/ai/study-plan` được kiểm tra ở backend qua `IEntitlementService.EnsureFeatureAsync(...)` và chịu rate limit policy `ai` (`Sliding Window` theo `tenantId`). Trung tâm ở gói **Free** hoặc **Pro** sẽ nhận `403 Forbidden`. Ngoài ra, `GET /api/v1/ai/quota` trả trạng thái hạn mức tháng hiện tại cho mọi người dùng đã đăng nhập.
- **Hạn mức tháng**: Gói **Max** có sẵn **500 lượt/tháng** (đếm theo bảng `TenantAiUsages` có chỉ mục `(TenantId, YearMonth, Succeeded)`). Các lượt lỗi (như upstream 429/500 hoặc chưa cấu hình `Ai__ApiKey`) vẫn được ghi log chẩn đoán nhưng **không trừ vào hạn mức thành công** của trung tâm.
- **Bảo mật**: `Ai__ApiKey` không bao giờ được trả ra API response, không được ghi vào `AuditLog` hay exception message.

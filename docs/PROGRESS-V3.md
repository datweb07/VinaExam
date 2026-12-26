# Tiến độ V3

| Giai đoạn | Trạng thái |
|---|---|
| 0. An toàn, khảo sát | Xong |
| 1. Sửa B0–B13 | Xong |
| 2. Trang khóa học | Xong |
| 3. P0 | Xong |
| 4. Landing | Xong |
| 5. P1 | Đã viết xong |
| 6. Kiểm thử | Chưa chạy lại đủ sau sáu mục P1 cuối, xem mục "Chưa kiểm tra" trong `TEST-REPORT-V3.md` |

Sáu mục P1 cuối nằm trên nhánh `feat/v3-completion`, **chưa commit, chưa push**.

## Chạy tiếp

```bash
docker compose up -d postgres mailpit
bash scripts/check-local-env.sh
dotnet run --project src/VinaExam.Api          # cần ASPNETCORE_URLS=http://localhost:5080
cd web && VITE_PROXY_TARGET=http://localhost:5080 npm run dev
```


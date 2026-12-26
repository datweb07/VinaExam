# Tiến độ V3

| Giai đoạn | Trạng thái |
|---|---|
| 0. An toàn, khảo sát | Xong |
| 1. Sửa B0–B13 | Xong |
| 2. Trang khóa học | Xong |
| 3. P0 | Xong |
| 4. Landing | Xong |
| 5. P1 | Còn 6 mục, xem `BACKLOG-V3.md` |
| 6. Kiểm thử | Xong phần tự động, xem mục "Chưa kiểm tra" trong `TEST-REPORT-V3.md` |

Thay đổi nằm trên nhánh `feat/v3-lms-upgrade`, **chưa commit, chưa push**.

## Chạy tiếp

```bash
docker compose up -d postgres mailpit
bash scripts/check-local-env.sh
dotnet run --project src/VinaExam.Api          # cần ASPNETCORE_URLS=http://localhost:5080
cd web && VITE_PROXY_TARGET=http://localhost:5080 npm run dev
```

Việc kế tiếp nên làm: T7 (nhóm điểm tùy chỉnh), rồi A12 (kỳ học), vì cả hai cùng dùng phần khóa sổ điểm vừa có.

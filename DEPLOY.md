# Hướng dẫn Deploy DFGymCenter

Kiến trúc đề xuất:
- **Database:** Neon PostgreSQL
- **Backend (.NET 10 API + SignalR):** Render / Railway / Fly.io / VPS chạy [backend/Dockerfile](backend/Dockerfile)
- **Frontend (React + Vite):** Vercel (Root Directory = `frontend`)

---

## 1. Database (Neon PostgreSQL)
1. Lấy 2 chuỗi kết nối từ Neon:
   - `DATABASE_URL` (Pooled) — dùng cho API lúc chạy
   - `DATABASE_URL_UNPOOLED` (Direct) — dùng cho EF Core migration
2. Khi API khởi động, `AppDbContextInitialiser` tự chạy migration và seed dữ liệu mẫu (trên remote host sẽ không bao giờ chạy `EnsureDeletedAsync`).

---

## 2. Backend (.NET 10 Web API)
Có thể dùng Blueprint [render.yaml](render.yaml) trên Render hoặc deploy [backend/Dockerfile](backend/Dockerfile) lên bất kỳ host Docker nào.

- **Health check endpoint:** `GET /health` (liveness nhanh, không đánh thức Neon khi idle) hoặc `GET /health/ready` (kiểm tra kết nối DB).
- **Port:** Container tự bind theo biến môi trường `PORT` do nền tảng cấp (mặc định `5111`).
- **Biến môi trường cần cấu hình** (xem mẫu đầy đủ trong [.env.example](.env.example)):
  - `ASPNETCORE_ENVIRONMENT=Production`
  - `DATABASE_URL`, `DATABASE_URL_UNPOOLED`
  - `JwtSettings__Secret` (chuỗi bí mật >= 32 ký tự)
  - `FRONTEND_URL=https://deltaforcegymcenter.vercel.app`
  - `CORS_ALLOWED_ORIGINS=https://deltaforcegymcenter.vercel.app,https://*.vercel.app`
  - `PaymentSettings__Vnpay__TmnCode`, `PaymentSettings__Vnpay__HashSecret`, `PaymentSettings__Vnpay__ReturnUrl`
  - `PaymentSettings__ZaloPay__AppId`, `PaymentSettings__ZaloPay__Key1`, `PaymentSettings__ZaloPay__Key2`, `PaymentSettings__ZaloPay__ReturnUrl`, `PaymentSettings__ZaloPay__CallbackUrl`
  - `Gemini__ApiKey` (tùy chọn cho AI dinh dưỡng)

> **Lưu ý thanh toán:** Backend sẽ tự lấy `Origin` hợp lệ từ danh sách CORS để tạo `ReturnUrl` về đúng domain Vercel (kể cả link Preview), hoặc fallback về `PaymentSettings__*__ReturnUrl` / `FRONTEND_URL`.

---

## 3. Frontend (Vercel)
- **Root Directory:** `frontend`
- **Install / Build:** tự dùng [frontend/.npmrc](frontend/.npmrc) (`legacy-peer-deps=true`) và [frontend/vercel.json](frontend/vercel.json) (SPA rewrite mọi route về `/index.html`).
- **Environment Variable trên Vercel:**
  - `VITE_API_URL=https://<backend-domain>/api`
  - SignalR WebSocket tự động nối tới `https://<backend-domain>/hubs/notifications`.
- Sau khi thêm/sửa `VITE_API_URL` trên Vercel, cần **Redeploy** để Vite nhúng giá trị mới vào bundle.

---

## 4. Docker Compose (Chạy toàn bộ bằng container)
```bash
docker compose up --build -d
```
- Web: `http://localhost:5174`
- API: `http://localhost:5112`

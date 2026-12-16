# DFGym Center — Website Đặt Lịch Tập Luyện Trực Tuyến

Hệ thống đặt lịch tập luyện trực tuyến (lớp nhóm, PT 1-kèm-1) và vận hành đa chi nhánh **DFGym Center**, xây dựng theo mô hình Monorepo phân tách Frontend SPA và Backend Clean Architecture 4 tầng.

> **Công nghệ chính:** ASP.NET Core 10 Web API (.NET 10, Clean Architecture) · Entity Framework Core 10 · PostgreSQL 18 · SignalR · Google Gemini AI · React 19 + TypeScript + Vite

---

## 1. Bảng Cổng & Đường Dẫn Truy Cập

| Dịch vụ | Chạy thông thường (Local) | Chạy bằng Docker Compose |
|---|---|---|
| **Website người dùng** | `http://localhost:5173` | `http://localhost:5174` |
| **Cổng Quản trị / Nhân sự** | `http://localhost:5173/admin/login` | `http://localhost:5174/admin/login` |
| **Kiosk QR công khai** | `http://localhost:5173/kiosk` | `http://localhost:5174/kiosk` |
| **Backend API** | `http://localhost:5111` | `http://localhost:5112` |
| **Tài liệu API (Scalar UI)** | `http://localhost:5111/scalar/v1` | `http://localhost:5112/scalar/v1` |
| **Health Check (Live / Ready)** | `/health` · `/health/ready` | `/health` · `/health/ready` |
| **PostgreSQL 18** | `localhost:5433` (`DFGymCenterDb`) | `localhost:5433` (`dfgym-pg`) |

---

## 2. Hướng Dẫn Chạy Dự Án

Khi khởi động, Backend tự động chạy toàn bộ 5 EF Core Migrations và gọi `AppDbContextInitialiser` để nạp dữ liệu mẫu (tài khoản 4 vai trò, chi nhánh, gói tập, lớp học, thiết bị, chỉ số đo, nội quy và 11 tham số `SystemSettings`).

### Cách 1: Chạy thông thường (Local Development)

**Yêu cầu:** `.NET 10 SDK`, `Node.js 18+` (khuyến nghị Node 22), `PostgreSQL 18` (cài trực tiếp trên máy hoặc chỉ bật container Postgres bằng Docker).

#### Bước 1 — Chuẩn bị PostgreSQL
- **Cách 1A (Nhanh — dùng Docker chỉ cho Database):**
  ```bash
  docker compose up -d postgres
  ```
- **Cách 1B (PostgreSQL cài sẵn trên máy):** Đảm bảo dịch vụ PostgreSQL chạy ở cổng `5433`, database `DFGymCenterDb`, username/password `postgres` / `postgres` (hoặc chỉnh `ConnectionStrings:DefaultConnection` trong `backend/src/DFGymCenter.API/appsettings.json`).

#### Bước 2 — Chạy Backend (.NET 10 API)
Từ thư mục gốc `DOTNET-Project/`:
- **Nếu muốn dùng PostgreSQL cục bộ (`localhost:5433`)** *(kể cả khi thư mục gốc đang có file `.env.local` trỏ Neon)*:
  ```bash
  dotnet run --project backend/src/DFGymCenter.API --launch-profile local-pg
  ```
- **Nếu dùng cấu hình mặc định** *(tự nạp `DATABASE_URL` trong `.env.local` nếu có, ngược lại dùng `appsettings.json`)*:
  ```bash
  dotnet run --project backend/src/DFGymCenter.API
  ```
API lắng nghe tại `http://localhost:5111` và mở Scalar UI tại `http://localhost:5111/scalar/v1`.

#### Bước 3 — Chạy Frontend (React + Vite)
Mở terminal thứ 2:
```bash
cd frontend
npm install --legacy-peer-deps
npm run dev
```
Frontend chạy tại `http://localhost:5173` (Vite tự proxy `/api` và `/hubs` về `http://localhost:5111`).

---

### Cách 2: Chạy bằng Docker Compose

**Yêu cầu:** `Docker Desktop` (hỗ trợ `docker compose`).

Từ thư mục gốc `DOTNET-Project/`:
```bash
docker compose up -d --build
```
Docker Compose sẽ khởi tạo 3 container:
- `dfgym-pg` (PostgreSQL 18, cổng `5433:5432`)
- `dfgym-api` (.NET 10 Web API, cổng `5112:5111`, tự kết nối `Host=postgres;Port=5432`)
- `dfgym-web` (React build tĩnh + Nginx reverse proxy `/api/` và `/hubs/`, cổng `5174:80`)

**Các lệnh quản lý Docker thường dùng:**
```bash
docker compose ps                  # Kiểm tra trạng thái 3 container
docker compose logs -f backend     # Xem log API / quá trình seed DB
docker compose down                # Dừng container (giữ lại dữ liệu DB)
docker compose down -v             # Dừng và xóa sạch volume DB để seed lại từ đầu
```

> **Lưu ý khi chạy song song:**
> - Cổng Web/API của Docker (`5174` / `5112`) tách biệt hoàn toàn với chế độ chạy thường (`5173` / `5111`).
> - Riêng PostgreSQL container `dfgym-pg` ánh xạ ra cổng `5433` của máy host, nên nếu máy đã bật PostgreSQL cài sẵn ở cổng `5433` thì cần tắt bớt 1 bên trước khi bật Docker.
> - Nếu muốn dùng Google Gemini AI trong Docker, đặt biến môi trường `GEMINI_API_KEY=...` (trong shell hoặc file `.env` ở thư mục gốc) trước khi `docker compose up`. Nếu bỏ trống, tính năng AI Dinh dưỡng tự động fallback về thực đơn tính theo Mifflin-St Jeor.

---

### Cách 3: Triển khai Cloud (Neon + Render + Vercel)
Xem hướng dẫn cấu hình biến môi trường chi tiết trong [DEPLOY.md](DEPLOY.md) và file mẫu [.env.example](.env.example).

---

## 3. Tài Khoản Test Mặc Định

| Vai trò | Email | Tên đăng nhập | Mật khẩu | Trang đăng nhập |
|---|---|---|---|---|
| **Admin** | `admin@dfgym.vn` | `admin` | `123456` | `/admin/login` |
| **Lễ tân (`Staff`)** | `letan@dfgym.vn` | `letan_q1` | `123456` | `/admin/login` |
| **Huấn luyện viên (`Trainer`)** | `pt@dfgym.vn` | `hlv_minhkhoi` | `123456` | `/admin/login` |
| **Hội viên (`Member`)** | `hoivien@dfgym.vn` | `hoivien` | `123456` | `/login` |

---

## 4. Kiểm Thử (Unit Test · API Postman · E2E Playwright)

Xem chi tiết kịch bản kiểm thử tại [tests/README.md](tests/README.md).

```bash
# 1. Chạy Unit Test (xUnit + Moq, không cần DB — hiện có 19 unit tests)
dotnet test backend/DFGymCenter.slnx

# 2. Build & kiểm tra Frontend
npm --prefix frontend run build
npm --prefix frontend run lint

# 3. Chạy API Integration Test bằng Newman CLI (cần Backend chạy ở localhost:5111)
npx newman run tests/postman/DFGymCenter_TestCases.postman_collection.json -e tests/postman/DFGymCenter_Local.postman_environment.json

# 4. Chạy Playwright E2E (cần Backend :5111 và Frontend :5173 đang chạy)
npm --prefix tests/e2e run test:e2e
```

---

## 5. Cấu Trúc Thư Mục Thực Tế

```text
DOTNET-Project/
├── .env.example                            # Mẫu biến môi trường cho Cloud / Local
├── DEPLOY.md                               # Hướng dẫn deploy Neon, Render, Vercel
├── docker-compose.yml                      # Cấu hình 3 container: postgres, backend, frontend
├── render.yaml                             # Blueprint deploy Backend lên Render
├── backend/
│   ├── DFGymCenter.slnx                    # Solution .NET 10
│   ├── Dockerfile                          # Build & publish ASP.NET Core 10
│   ├── src/
│   │   ├── DFGymCenter.Domain/             # 28 Entities, 2 Enums, 3 Exceptions, 30 Repository Interfaces
│   │   ├── DFGymCenter.Application/        # 28 DTOs, 8 Validators, 23 Service Interfaces & Implementations
│   │   ├── DFGymCenter.Infrastructure/     # AppDbContext, 28 Fluent API Configs, 5 Migrations, Seed, Repos, Payments, BackgroundJobs
│   │   └── DFGymCenter.API/                # 24 REST Controllers, NotificationHub, Middlewares, Filters, Program.cs
│   └── tests/DFGymCenter.UnitTests/        # xUnit + Moq (19 Unit Tests)
├── frontend/
│   ├── Dockerfile                          # Build Vite + Nginx reverse proxy
│   ├── nginx.conf                          # Proxy /api/ và /hubs/ tới Backend
│   ├── vite.config.ts                      # Dev server :5173 + proxy /api, /hubs -> :5111
│   ├── vercel.json                         # SPA fallback rewrite cho Vercel
│   └── src/
│       ├── api/                            # Fetch wrapper (apiClient.ts) & API modules gọi Backend
│       ├── components/                     # Layout, QR/Barcode, TimeSlotPicker, common UI components
│       ├── pages/                          # Màn hình Auth, Kiosk, Member, Trainer, Staff, Admin
│       ├── services/                       # SignalR realtimeService.ts & trainer.service.ts
│       ├── store/                          # AppContext.tsx & helper state
│       └── types/                          # TypeScript interfaces theo phân hệ
└── tests/
    ├── postman/                            # Postman Collection & Local Environment
    └── e2e/                                # Bộ kiểm thử Playwright TypeScript
```

---

## 6. Ghi Chú Tên Các Phương Thức Ở Backend

Mục này tổng hợp tên hàm ở tầng **API Controllers** và **Application Services** cùng công dụng chính để dễ tra cứu khi đọc hoặc chỉnh sửa code Backend (mỗi phương thức đều đã có XML `/// <summary>` trực tiếp trong source C#).

### A. Controllers (`backend/src/DFGymCenter.API/Controllers/`)

- **`AuthController`**
  - `Login` — Đăng nhập bằng email/username, kiểm tra khóa tài khoản và trả về JWT Token.
  - `Register` — Đăng ký tài khoản mới (`MEMBER` hoặc `TRAINER`) và tự động cấp thẻ hội viên.
  - `ChangePassword` — Đổi mật khẩu cho người dùng đang đăng nhập.
- **`UsersController`**
  - `GetMe` — Lấy thông tin tài khoản hiện tại.
  - `UpdateMe` — Cập nhật thông tin cá nhân của người dùng hiện tại.
  - `GetAllUsers` — Lấy danh sách tài khoản theo vai trò và từ khóa tìm kiếm (`Admin`).
  - `CreateStaff` — Tạo tài khoản nhân viên `Staff` hoặc `Trainer` gắn chi nhánh (`Admin`).
  - `UpdateUserStatus` — Khóa hoặc mở khóa tài khoản người dùng (`Admin`).
  - `UpdateUserByAdmin` — Cập nhật thông tin, vai trò hoặc chi nhánh người dùng (`Admin`).
  - `ResetUserPassword` — Đặt lại mật khẩu người dùng (`Admin`).
- **`MembersController`**
  - `SearchMembers` — Tìm kiếm danh sách hội viên theo tên, email, SĐT, mã thẻ (`Staff`/`Admin`).
  - `GetMemberById` — Xem chi tiết hồ sơ hội viên, thẻ và gói tập.
  - `CreateMember` — Tạo tài khoản và hồ sơ hội viên tại quầy (`Staff`/`Admin`).
  - `UpdateMember` — Cập nhật thông tin hồ sơ hội viên.
- **`BranchesController`**
  - `GetBranches` — Lấy danh sách tất cả chi nhánh phòng tập.
  - `GetBranchById` — Xem chi tiết một chi nhánh theo mã.
  - `CreateBranch` — Tạo mới chi nhánh và danh sách phòng tập (`Admin`).
  - `UpdateBranch` — Cập nhật thông tin chi nhánh (`Admin`).
  - `DeleteBranch` — Xóa hoặc vô hiệu hóa chi nhánh (`Admin`).
- **`MembershipPlansController`**
  - `GetAll` — Lấy danh sách tất cả gói hội viên và gói PT.
  - `GetPtPlans` — Lấy danh sách các gói PT 1-kèm-1.
  - `GetById` — Xem chi tiết một gói tập.
  - `Create` — Tạo mới gói tập kèm chi nhánh áp dụng (`Admin`).
  - `Update` — Cập nhật thông tin và quyền lợi gói tập (`Admin`).
  - `Delete` — Xóa hoặc ngừng kích hoạt gói tập (`Admin`).
- **`MembershipsController`**
  - `GetMyMemberships` — Lấy danh sách gói hội viên và gói PT của tôi.
  - `Purchase` — Mua mới hoặc gia hạn nối tiếp gói tập kèm khởi tạo thanh toán.
  - `RetryPayment` — Thanh toán lại gói đang chờ xác nhận hoặc thất bại.
  - `BuyMembership` — Đăng ký mua mới gói hội viên.
  - `RenewMembership` — Gia hạn gói hội viên hiện tại.
- **`PaymentsController`**
  - `GetMyPayments` — Xem lịch sử giao dịch thanh toán của tôi.
  - `GetAllPayments` — Tra cứu giao dịch toàn chuỗi theo chi nhánh và trạng thái (`Staff`/`Admin`).
  - `ProcessPayment` — Tạo giao dịch và lấy URL thanh toán VNPay / ZaloPay Sandbox.
  - `VnpayReturn` — Xác thực chữ ký Return URL VNPay và kích hoạt gói.
  - `ZaloPayReturn` — Xác thực Return URL ZaloPay và kích hoạt gói.
  - `ZaloPayCallback` — Nhận IPN callback từ ZaloPay, kiểm tra HMAC-SHA256 và hoàn tất giao dịch.
  - `CreatePayment` — Tạo giao dịch thanh toán cho đơn gói tập.
  - `PaymentCallback` — Xử lý callback thanh toán từ cổng bên thứ 3.
  - `RetryPayment` — Tạo lại liên kết thanh toán cho giao dịch thất bại.
- **`FreezeRequestsController`**
  - `GetMyFreezeRequests` — Xem lịch sử yêu cầu bảo lưu gói của tôi.
  - `GetAllFreezeRequests` — Lấy danh sách yêu cầu bảo lưu cần duyệt (`Staff`/`Admin`).
  - `CreateFreezeRequest` — Gửi yêu cầu tạm ngưng gói tập (Freeze).
  - `HandleFreezeRequest` — Duyệt (cộng hạn, hủy lịch trùng, hoàn buổi) hoặc từ chối yêu cầu bảo lưu.
- **`ClassesController` & `ClassSessionsController`**
  - `GetAll` — Lấy danh sách lớp học nhóm theo chi nhánh, HLV.
  - `GetById` — Xem chi tiết một lớp học nhóm.
  - `Create` — Tạo mới lớp học nhóm định kỳ (`Admin`).
  - `Update` — Cập nhật cấu hình lớp học nhóm (`Admin`).
  - `Delete` — Xóa lớp học và hủy các buổi chưa diễn ra (`Admin`).
  - `GenerateSessions` — Sinh tự động các buổi học theo tuần.
  - `GetClassSessions` — Lấy danh sách buổi học của một lớp cụ thể.
  - `GetSessions` — Tìm kiếm danh sách buổi học theo chi nhánh, HLV, thời gian, trạng thái.
  - `GetSessionDetail` — Xem chi tiết buổi học, sĩ số, danh sách học viên và hàng chờ.
  - `GetTrainerSessions` — Lấy danh sách buổi dạy lớp nhóm của HLV hiện tại.
  - `RescheduleSession` — Dời lịch, đổi phòng hoặc đổi HLV dạy thay cho buổi học (`Admin`).
  - `CancelSession` — Hủy buổi học, hoàn lượt cho học viên và thông báo (`Admin`).
  - `ConfirmAttendance` — Xác nhận điểm danh Có mặt / Vắng mặt cho học viên (`Trainer`).
  - `ProcessWaitlistCutoff` — Đóng và hết hạn các lượt chờ vượt mốc cutoff.
  - `UpdateSession` (`ClassSessionsController`) — Cập nhật thông tin hoặc hủy buổi học theo mã.
- **`BookingsController`**
  - `GetMySchedule` — Lấy lịch tập sắp tới và hàng chờ của tôi.
  - `GetMyClassBookings` — Lấy danh sách đặt lớp nhóm của tôi.
  - `RegisterClass` — Đặt chỗ lớp nhóm (hoặc vào Waitlist ưu tiên nếu lớp đầy).
  - `CancelClassBooking` — Hủy đặt lớp nhóm và tự động đôn người đầu hàng chờ.
  - `CancelWaitlistEntry` — Rời khỏi danh sách chờ của buổi học.
  - `SubmitReview` — Gửi đánh giá 1–5 sao theo mã đặt lịch.
  - `BookClass` — Đặt lịch lớp nhóm (hỗ trợ đặt hộ tại quầy).
  - `CancelBooking` — Hủy đặt lịch (tự điều phối lớp nhóm hoặc PT 1-kèm-1).
  - `GetMySchedules` — Lấy TKB tổng hợp (lớp nhóm, PT và hàng chờ) theo khoảng ngày.
- **`TrainersController`**
  - `GetAll` — Lấy danh sách HLV theo chi nhánh.
  - `GetById` — Xem hồ sơ chi tiết HLV theo mã.
  - `GetMe` — Lấy hồ sơ HLV đang đăng nhập.
  - `UpdateProfile` — Cập nhật hồ sơ chuyên môn, chứng chỉ của HLV.
  - `GetAvailability` — Xem các khung giờ rảnh PT của một HLV.
  - `AddAvailability` — Mở khung giờ rảnh PT (kiểm tra 6 quy tắc và chống trùng lớp).
  - `DeleteAvailability` — Xóa khung giờ rảnh chưa có học viên đặt.
  - `GetMySchedule` — Lấy thời khóa biểu dạy tổng hợp của HLV.
  - `GetPtBalance` — Kiểm tra số buổi PT 1-kèm-1 khả dụng của hội viên.
  - `BookPt` — Đặt lịch PT 1-kèm-1 với HLV.
  - `GetMyPtBookings` — Xem danh sách lịch hẹn PT của hội viên.
  - `CancelPtBooking` — Hội viên hủy lịch PT và hoàn buổi đúng hạn.
  - `GetTrainerPtRequests` — Lấy danh sách yêu cầu đặt lịch PT gửi tới HLV.
  - `RespondPtRequest` — HLV xác nhận hoặc từ chối yêu cầu lịch PT.
  - `CompletePtSession` — HLV hoàn thành ca PT (Có mặt / Vắng mặt).
  - `CancelPtSessionByTrainer` — HLV hủy ca PT đã xác nhận và hoàn buổi.
- **`MemberCardsController`**
  - `GetMyCard` — Lấy thẻ hội viên điện tử QR/Barcode Code 39 của tôi.
  - `GetMemberCards` — Tra cứu danh sách thẻ hội viên (`Staff`/`Admin`).
  - `IssueCard` — Cấp lại thẻ mới và khóa thẻ cũ (`Staff`/`Admin`).
  - `UpdateCardStatus` — Khóa, mở khóa hoặc báo mất thẻ vĩnh viễn (`LOST`).
- **`CheckinsController` & `StaffController`**
  - `CheckInByCard` — Check-in qua quét QR/mã thẻ tại quầy hoặc Kiosk.
  - `CheckOutByCard` — Check-out qua quét QR/mã thẻ.
  - `CheckInManual` — Check-in thủ công kèm lý do (`Staff`/`Admin`).
  - `CheckOutManual` — Check-out thủ công theo thông tin hội viên.
  - `CheckOutById` — Check-out lượt tập đang mở theo mã check-in.
  - `GetActiveCheckins` — Xem danh sách khách đang có mặt tại chi nhánh.
  - `GetHistory` — Tra cứu lịch sử check-in/out theo bộ lọc (`Staff`/`Admin`).
  - `GetMyHistory` — Xem lịch sử ra/vào của chính hội viên.
  - `RunAutoCheckout` — Chạy tự động check-out lượt quá giờ đóng cửa.
  - `Scan` — Quét mã thẻ tự động phân biệt check-in / check-out.
  - `GetOccupancyAsync` — Đếm số người đang có mặt tại chi nhánh.
  - `GetDashboard` (`StaffController`) — Lấy số liệu Dashboard vận hành quầy Lễ tân.
- **`EquipmentsController`**
  - `GetAll` — Lấy danh sách thiết bị theo chi nhánh.
  - `GetById` — Xem chi tiết thiết bị.
  - `Create` — Thêm mới thiết bị (`Admin`).
  - `Update` — Cập nhật thông tin thiết bị (`Admin`).
  - `Delete` — Xóa hoặc ngừng sử dụng thiết bị (`Admin`).
  - `UpdateStatus` — Chuyển trạng thái hoạt động của thiết bị.
  - `GetReports` — Xem danh sách phiếu báo hỏng thiết bị.
  - `CreateReport` — Gửi phiếu báo hỏng thiết bị.
  - `UpdateReportStatus` — Cập nhật tiến độ xử lý sự cố thiết bị.
- **`BodyMeasurementsController` & `MetricTypesController`**
  - `GetMyMeasurements` — Lấy chuỗi các mốc đo InBody của tôi.
  - `GetBodyRecompositionAnalysis` — Phân tích xu hướng giảm mỡ / tăng cơ từ chuỗi mốc đo.
  - `CreateMeasurement` — Thêm mốc đo cơ thể mới và tự tính BMI.
  - `DeleteMeasurement` — Xóa mốc đo (chặn xóa mốc khởi điểm `IsInitial`).
  - `GetMetricTypes` / `GetAll` — Lấy danh mục chỉ số đo cơ thể.
  - `CreateMetricType` / `Create` — Thêm loại chỉ số đo mở rộng (`Admin`).
  - `UpdateMetricType` / `Update` — Cập nhật loại chỉ số đo (`Admin`).
- **`NutritionPlansController`**
  - `GetContext` — Lấy ngữ cảnh InBody gần nhất phục vụ gợi ý thực đơn.
  - `GetMyPlans` — Xem lịch sử thực đơn 5 bữa AI đã lưu.
  - `Generate` — Tính BMR/TDEE/Macros (Mifflin-St Jeor) và gọi Gemini AI tạo thực đơn 5 bữa.
- **`ReviewsController`**
  - `GetTrainerReviews` — Xem đánh giá và phân bố sao của HLV.
  - `GetClassReviews` — Xem đánh giá và phân bố sao của lớp học.
  - `GetMyReviews` — HLV xem các phản hồi đánh giá từ học viên.
  - `SubmitReview` — Gửi đánh giá 1–5 sao sau buổi tập.
- **`NotificationsController`**
  - `GetMyNotifications` — Lấy danh sách thông báo cá nhân.
  - `GetUnreadCount` — Đếm số thông báo chưa đọc.
  - `MarkAsRead` — Đánh dấu một thông báo đã đọc.
  - `MarkAllAsRead` — Đánh dấu toàn bộ thông báo đã đọc.
  - `DeleteAll` — Xóa toàn bộ thông báo cá nhân.
- **`GymRulesController` · `ReportsController` · `SystemSettingsController`**
  - `GetRules`, `CreateRule`, `UpdateRule`, `DeleteRule` — Quản lý và tra cứu nội quy phòng tập (tự gửi thông báo theo phạm vi chi nhánh).
  - `GetOverview` (`ReportsController`) — Thống kê doanh thu, churn rate, sử dụng gói, check-in, lớp học và HLV (`Admin`).
  - `GetSettings`, `UpdateSettings` (`SystemSettingsController`) — Đọc và cập nhật 11 tham số vận hành hệ thống (`Admin`).

---

### B. Application Services (`backend/src/DFGymCenter.Application/Services/`)

| Service | Tên hàm chính (`Methods`) | Nhiệm vụ |
|---|---|---|
| `AuthService` | `LoginAsync`, `RegisterAsync`, `ChangePasswordAsync`, `GetMyProfileAsync`, `UpdateMyProfileAsync`, `GetAllUsersAsync`, `CreateStaffAsync`, `UpdateUserStatusAsync`, `UpdateUserByAdminAsync`, `ResetUserPasswordAsync`, `SearchMembersAsync`, `GetMemberDetailAsync`, `CreateMemberByStaffAsync`, `UpdateMemberByStaffAsync`, `GetMemberByIdAsync`, `CreateMemberAsync`, `UpdateMemberAsync` | Xác thực JWT, PBKDF2, quản lý tài khoản nhân sự/HLV và hồ sơ hội viên |
| `BranchService` | `GetAllBranchesAsync`, `GetBranchByIdAsync`, `CreateBranchAsync`, `UpdateBranchAsync`, `DeleteBranchAsync` | CRUD chi nhánh phòng tập & danh sách phòng chức năng |
| `MembershipPlanService` | `GetAllAsync`, `GetAllPlansAsync`, `GetPlanByIdAsync`, `CreateAsync`, `UpdateAsync`, `CreatePlanAsync`, `UpdatePlanAsync`, `DeletePlanAsync` | Quản lý danh mục gói Hội viên & gói PT |
| `MembershipService` | `IsActiveOnAsync`, `CanAccessBranchAsync`, `BuyMembershipAsync`, `RenewMembershipAsync`, `GetMyMembershipsAsync`, `GetMyMembershipsByUserAsync`, `PurchaseAsync`, `RetryPaymentAsync` | Kiểm tra hiệu lực/phạm vi gói, mua mới, gia hạn nối tiếp & thanh toán lại |
| `FreezeRequestService` | `GetMyFreezeRequestsAsync`, `GetAllFreezeRequestsAsync`, `CreateFreezeRequestAsync`, `HandleFreezeRequestAsync` | Gửi & duyệt yêu cầu bảo lưu, cộng bù hạn gói, hủy lịch trùng & hoàn buổi |
| `PaymentService` | `CreatePaymentAsync`, `ProcessCallbackAsync`, `RetryPaymentAsync`, `GetMyPaymentsAsync`, `GetMyPaymentsByUserAsync`, `GetAllPaymentsAsync` | Quản lý giao dịch thanh toán & lịch sử giao dịch |
| `GymClassService` | `GetAllClassDetailsAsync`, `GetClassDetailByIdAsync`, `CreateGymClassAsync`, `UpdateGymClassAsync`, `DeleteClassAsync`, `GenerateSessionsAsync`, `GetSessionsAsync`, `GetSessionDetailAsync`, `RescheduleSessionAsync`, `CancelSessionAsync`, `GetAllClassesAsync`, `GetClassByIdAsync`, `CreateClassAsync`, `UpdateClassAsync`, `GetClassSessionsAsync`, `GetAllSessionsAsync`, `UpdateSessionAsync` | Quản lý lớp nhóm, sinh buổi tuần, dời/hủy buổi và chống trùng phòng/HLV |
| `ClassBookingService` | `RegisterClassSessionAsync`, `CancelClassBookingAsync`, `CancelWaitlistEntryAsync`, `ProcessWaitlistCutoffAsync`, `GetMyScheduleAsync`, `GetMyClassBookingsAsync`, `SubmitBookingReviewAsync`, `BookClassAsync`, `CancelBookingAsync`, `GetMySchedulesAsync` | Đặt/hủy lớp nhóm, quản lý hàng chờ ưu tiên (Waitlist) & tổng hợp lịch |
| `ClassAttendanceService` | `GetTrainerSessionsAsync`, `GetSessionDetailAsync`, `ConfirmAttendanceAsync` | Điểm danh lớp nhóm cho HLV đối chiếu dữ liệu check-in |
| `TrainerService` | `GetAllTrainersAsync`, `GetTrainerByIdAsync`, `GetCurrentTrainerProfileAsync`, `UpdateTrainerProfileAsync`, `GetTrainerAvailabilityAsync`, `AddAvailabilityAsync`, `DeleteAvailabilityAsync`, `GetMyScheduleAsync` | Hồ sơ HLV, mở/xóa khung giờ rảnh PT (6 quy tắc) & TKB dạy |
| `PersonalTrainerService` | `GetPtBalanceAsync`, `BookPtSessionAsync`, `GetMyPtBookingsAsync`, `CancelPtBookingAsync`, `GetTrainerPtRequestsAsync`, `RespondPtRequestAsync`, `CompletePtSessionAsync`, `CancelPtByTrainerAsync`, `ProcessPendingPtTimeoutsAsync` | Kiểm tra số buổi PT, đặt/xác nhận/từ chối/hoàn thành/hủy & timeout PT 1-1 |
| `PTBookingService` | `CancelPTBookingAsync` | Hủy ca PT 1-kèm-1, mở lại khung giờ rảnh và hoàn buổi |
| `MemberCardService` | `GetMyCardAsync`, `GetCardsAsync`, `IssueCardAsync`, `UpdateCardStatusAsync` | Cấp/khóa/báo mất thẻ điện tử sinh mã CSPRNG (`DF-XXXX-XXXX`) |
| `CheckinService` | `CheckInByCardAsync`, `CheckInManualAsync`, `CheckOutByCardAsync`, `CheckOutByIdAsync`, `CheckOutManualAsync`, `GetActiveCheckinsAsync`, `GetHistoryAsync`, `GetMyHistoryAsync`, `GetStaffDashboardAsync`, `AutoCheckoutExpiredSessionsAsync`, `ScanAsync`, `ManualAsync`, `GetOccupancyAsync` | Check-in/out QR & thủ công, kiểm soát hợp lệ, đối soát điểm danh & dashboard Lễ tân |
| `EquipmentService` | `GetAllAsync`, `GetByIdAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`, `UpdateStatusAsync`, `GetReportsAsync`, `CreateReportAsync`, `UpdateReportStatusAsync` | CRUD thiết bị, tiếp nhận & xử lý sự cố kèm nhật ký |
| `BodyMeasurementService` | `GetMemberMeasurementsAsync`, `CreateMeasurementAsync`, `DeleteMeasurementAsync`, `GetBodyRecompositionAnalysisAsync`, `GetMetricTypesAsync`, `CreateMetricTypeAsync`, `UpdateMetricTypeAsync` | Mô hình InBody EAV, tự tính BMI, giữ mốc gốc & phân tích Body Recomposition |
| `NutritionService` | `GetNutritionContextAsync`, `GetMyNutritionPlansAsync`, `GenerateNutritionPlanAsync` | Công thức Mifflin-St Jeor + Google Gemini API sinh thực đơn 5 bữa & fallback |
| `ReviewService` | `GetTrainerReviewsAsync`, `GetClassReviewsAsync`, `GetMyTrainerReviewsAsync`, `SubmitReviewAsync` | Đánh giá 1–5 sao & thống kê phân bố điểm HLV/lớp |
| `NotificationService` | `GetUserNotificationsAsync`, `GetUnreadCountAsync`, `MarkAsReadAsync`, `MarkAllAsReadAsync`, `DeleteAllAsync`, `SendAsync`, `SendBatchAsync`, `ExistsRecentAsync` | Lưu thông báo & đẩy thông báo thời gian thực qua `IRealtimeNotifier` |
| `ReportService` | `GetOverviewAsync` | Báo cáo doanh thu, churn rate, gia hạn, check-in, lớp học & HLV cho Admin |
| `GymRuleService` | `GetRulesAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync` | Quản lý nội quy & phát thông báo theo phạm vi chi nhánh |
| `SystemSettingService` | `GetAllSettingsAsync`, `UpdateSettingsAsync`, `GetValueAsync`, `GetIntAsync` | Quản lý & đọc tham số cấu hình hệ thống |
| `BackgroundJobService` | `ProcessWaitlistCutoffAsync`, `ProcessBookingRemindersAsync`, `GenerateWeeklyClassSessionsAsync` | Xử lý tác vụ chốt hàng chờ, nhắc lịch và sinh buổi học tuần |

---

### C. Background Services & Realtime

- `WaitlistCutoffBackgroundService` — Quét định kỳ đóng hàng chờ vượt mốc `WAITLIST_CUTOFF_HOURS` và thông báo.
- `BookingReminderBackgroundService` — Quét các buổi sắp diễn ra trong `REMINDER_BEFORE_HOURS` để gửi nhắc lịch.
- `WeeklySessionGeneratorBackgroundService` — Tự động sinh tiếp các buổi học nhóm đủ `CLASS_GENERATE_WEEKS_AHEAD` tuần.
- `AutoCheckoutBackgroundService` — Tự động check-out các lượt tập còn mở khi quá giờ đóng cửa chi nhánh.
- `PtBookingTimeoutBackgroundService` — Hủy các yêu cầu PT chờ duyệt quá hạn và hoàn buổi cho hội viên.
- `GymMaintenanceHostedService` — Khởi chạy kiểm tra bảo trì dữ liệu định kỳ trên toàn hệ thống.
- `SignalRRealtimeNotifier` / `NotificationHub` (`/hubs/notifications`) — Đẩy thông báo và cập nhật badge thời gian thực tới client.

# Bộ kiểm thử 3 tầng – DF Gym Center (TC01 – TC31)

Thư mục này tổ chức toàn bộ mã nguồn kiểm thử tự động & API theo mô hình **Test Pyramid** gồm 3 tầng:

| Tầng kiểm thử | Công cụ | Vị trí | Phạm vi Test Case |
|---|---|---|---|
| **1. Unit Test (Mock)** | xUnit + Moq (.NET 10) | [backend/tests/DFGymCenter.UnitTests](file:///c:/dotNetProject/dfgymcenter/backend/tests/DFGymCenter.UnitTests) | `TC13, TC14, TC28, TC29` (5 test methods) |
| **2. API Integration Test** | Postman Collection v2.1 | [tests/postman](file:///c:/dotNetProject/dfgymcenter/tests/postman) | `TC02, TC03, TC04, TC07, TC08, TC10, TC11, TC15, TC17, TC18, TC20, TC25, TC26, TC27, TC30, TC31` (16 TC + Setup) |
| **3. Automated E2E Test** | Playwright + TypeScript | [tests/e2e](file:///c:/dotNetProject/dfgymcenter/tests/e2e) | `TC01, TC05, TC06, TC09, TC12, TC16, TC19, TC21, TC22, TC23, TC24` (11 TC) |

---

## 1. Chạy Unit Test (xUnit + Moq)

Không cần khởi động database hay server thật:

```powershell
dotnet test backend/DFGymCenter.slnx
```

Bao gồm:
- `ClassBookingWaitlistTests.cs`:
  - `TC13_WaitlistPriorityAndAutoPromotion_PromotesVipOverNormalMember`
  - `TC14_WaitlistCutoff_RejectsJoinWithin8HoursBeforeStart`
  - `TC14_LateCancellation_Within4Hours_MarksLateCancelledWithoutQuotaRefund`
- `BackgroundJobsUnitTests.cs`:
  - `TC28_AutoCheckoutExpiredSessions_ClosesOnlyPastCloseTimeCheckins`
  - `TC29_ProcessPendingPtTimeouts_AutoCancelsRefundsSessionAndReopensSlot`

---

## 2. Chạy API Test bằng Postman / Newman

1. Đảm bảo PostgreSQL & Backend API đang chạy tại `http://localhost:5111`.
2. Mở Postman → **Import**:
   - [DFGymCenter_TestCases.postman_collection.json](file:///c:/dotNetProject/dfgymcenter/tests/postman/DFGymCenter_TestCases.postman_collection.json)
   - [DFGymCenter_Local.postman_environment.json](file:///c:/dotNetProject/dfgymcenter/tests/postman/DFGymCenter_Local.postman_environment.json)
3. Chọn Environment **DFGymCenter - Local Environment** và chạy lần lượt từ thư mục `00 - Setup & Seed Context` trở xuống bằng **Collection Runner**.
4. Nếu chạy bằng **Newman CLI**:

```powershell
npx newman run tests/postman/DFGymCenter_TestCases.postman_collection.json -e tests/postman/DFGymCenter_Local.postman_environment.json
```

---

## 3. Chạy Automated E2E Test (Playwright + TypeScript)

1. Cài đặt dependency và trình duyệt Chromium (chỉ làm 1 lần):

```powershell
npm --prefix tests/e2e install
npx --prefix tests/e2e playwright install chromium
```

2. Đảm bảo Backend API (`http://localhost:5111`) và Frontend (`http://localhost:5173`) đang chạy.
3. Chạy kiểm tra kiểu TypeScript & thực thi E2E:

```powershell
npm --prefix tests/e2e run typecheck
npm --prefix tests/e2e run test:e2e
```

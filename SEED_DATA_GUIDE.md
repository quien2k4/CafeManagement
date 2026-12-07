# Hướng Dẫn Sử Dụng Bộ Dữ Liệu Mẫu — CafeManagement

Tài liệu này tóm tắt bộ dữ liệu mẫu đã được khởi tạo vào CSDL `CafeManagementDb` (33 bảng, 7 phân hệ) và các kịch bản kiểm thử nhanh phục vụ đánh giá hệ thống.

---

## 1. Cách Nạp Lại / Reset Bộ Dữ Liệu Mẫu

Từ thư mục gốc `d:\Final_Project_IT\CafeManagement`:

- **Xóa sạch dữ liệu cũ & nạp lại toàn bộ bộ dữ liệu mẫu chuẩn (khuyến nghị trước khi chấm điểm / demo):**
  ```powershell
  dotnet run --project CafeManagement.Api -- --reset-seed
  ```
- **Chỉ nạp khi CSDL chưa có dữ liệu mẫu (an toàn, không xóa dữ liệu hiện có):**
  ```powershell
  dotnet run --project CafeManagement.Api -- --seed
  ```

> **Lưu ý:** Toàn bộ mốc thời gian (30 ngày lịch sử, ca đang mở hôm nay, đơn KDS đang chờ pha, hạn dùng voucher) được sinh động theo ngày chạy lệnh, đảm bảo dữ liệu luôn mới tại thời điểm đánh giá.

---

## 2. Danh Sách Tài Khoản Kiểm Thử (Mật Khẩu Chung: `123456`)

| Tên đăng nhập | Họ và tên | Vai trò (`RoleCode`) | Chi nhánh gán | Mục đích kiểm thử |
| :--- | :--- | :--- | :--- | :--- |
| `admin` | Nguyễn Văn Admin | `OWNER` | Toàn hệ thống | Toàn quyền, đăng nhập được mọi chi nhánh |
| `manager1` | Hoàng Minh Quân | `BRANCH_MANAGER` | `BR01` (Quận 1) | Quản lý báo cáo, nhân sự, duyệt điều chuyển, hoàn tiền |
| `cashier1` / `cashier1b` | Trần Thị Thu Ngân / Võ Ngọc Hân | `CASHIER` | `BR01` (Quận 1) | Bán hàng POS, mở/kết ca, bàn giao ca |
| `barista1` | Lê Quốc Bảo | `BARISTA` | `BR01` (Quận 1) | Màn hình KDS (đang có 4 đơn chờ/đang pha/sẵn sàng) |
| `kho1` | Phạm Thanh Tùng | `INVENTORY_STAFF` | `BR01` (Quận 1) | Nhập kho, kiểm kê, xuất kho điều chuyển, tiếp nhận QC |
| `manager2` / `cashier2` / `barista2` / `kho2` | Nhân sự Bình Thạnh | Đủ 4 vai trò | `BR02` (Bình Thạnh) | Kiểm thử phân quyền chéo (đăng nhập `BR01` sẽ bị chặn) & nhận hàng `IN_TRANSIT` |
| `manager3` / `cashier3` / `barista3` | Nhân sự Thủ Đức | 3 vai trò | `BR03` (Thủ Đức) | Kiểm thử cảnh báo hết kho (`ING_MATCHA = 0`) & nhập PO khẩn cấp |
| `staff_locked` | Lý Tạm Khóa | `CASHIER` | `BR01` (Bị khóa) | Kiểm thử từ chối đăng nhập tài khoản `INACTIVE / IsLocked` |

---

## 3. Mã Khuyến Mãi & Khách Hàng Thành Viên

### Mã khuyến mãi (`Promotions`)
| Mã Voucher | Loại giảm giá | Điều kiện | Trạng thái hiển thị |
| :--- | :--- | :--- | :--- |
| `WELCOME10` | Giảm 10% (tối đa 30.000đ) | Đơn từ 50.000đ | ✅ Đang áp dụng |
| `CAFE20K` | Giảm trực tiếp 20.000đ | Đơn từ 80.000đ | ✅ Đang áp dụng |
| `BOGO_WEEK` | Mua 1 Tặng 1 (món rẻ nhất) | Đơn từ 60.000đ | ✅ Đang áp dụng |
| `VIP25` | Giảm 25% (tối đa 50.000đ) | Đơn từ 150.000đ | ✅ Đang áp dụng |
| `FLASH50` | Giảm 50.000đ (`20/20`) | Đơn từ 120.000đ | ⛔ Hết lượt dùng |
| `SPRING15` | Giảm 15% | Đã quá `EndDate` | ⌛ Đã hết hạn |
| `PAUSE15` | Giảm 15% | `IsActive = false` | ⏸ Tạm ngưng |

### Khách hàng mẫu (`Customers` — 25 khách hàng)
- **Hạng Kim Cương (`DIAMOND`, -15%)**: `0901000001` (Nguyễn Minh Khang), `0901000002` (Trần Bảo Ngọc), `0901000003` (Lê Hoàng Phúc)
- **Hạng Vàng (`GOLD`, -10%)**: `0901000004` – `0901000008`
- **Hạng Bạc (`SILVER`, -5%)**: `0901000009` – `0901000015`
- **Hạng Đồng (`BRONZE`, 0%)**: `0901000016` – `0901000024`
- **Khách hàng mới 0 điểm (test tích điểm đơn đầu)**: `0901000025` (Khách Mới Thử Nghiệm)

---

## 4. Checklist Kiểm Thử Nhanh Theo Từng Phân Hệ

1. **POS, AI Gợi Ý Topping & Trừ Kho Tự Động**:
   - Đăng nhập `cashier1` tại `BR01` (đã có sẵn ca `OPEN` hôm nay).
   - Chọn **Trà Sữa Oolong Trân Châu** → kiểm tra AI gợi ý top topping (*Trân châu đen ~53%*, *Kem Cheese ~28%*, *Pudding ~18%*).
   - Chọn khách `0901000001` (DIAMOND) hoặc nhập voucher `WELCOME10` / `BOGO_WEEK` → thanh toán `CASH` hoặc `VIETQR` → kiểm tra thẻ kho tự động sinh dòng `SALE_CONSUMPTION`.
2. **Màn hình Pha chế (KDS)**:
   - Đăng nhập `barista1` tại `BR01` → có sẵn **4 đơn đang hoạt động** (2 `PAID`, 1 `PREPARING`, 1 `READY`) để bấm chuyển trạng thái và hoàn tất giao món.
3. **Ca làm việc (WorkShifts) & Báo cáo Z-Report**:
   - Xem lịch sử ca làm việc: có đầy đủ ca khớp tiền (`0đ`), ca thừa tiền (`+20.000đ`, `+10.000đ`) và ca thiếu tiền (`-30.000đ`, `-15.000đ`, `-25.000đ`).
   - Thử đóng ca đang mở hôm nay tại `BR01` và xem phiếu Z-Report.
4. **Hoàn tiền (Refunds)**:
   - Kiểm tra 12 đơn đã hoàn (`6 REFUNDED`, `6 PARTIALLY_REFUNDED`) ảnh hưởng trực tiếp tới Doanh thu thuần trên Dashboard, và thử tạo thêm 1 giao dịch hoàn tiền mới kèm tùy chọn *Hoàn nhập nguyên liệu*.
5. **Quản lý Kho & Cảnh báo Tồn kho**:
   - Tại `BR03` (Thủ Đức): kiểm tra **Bột Matcha (`ING_MATCHA`) = 0g** (hết hàng) và 3 nguyên liệu dưới ngưỡng cảnh báo (`ING_SUADAC`, `ING_DAO_MIENG`, `ING_LY_NHUA`).
   - Tại `BR01` và `BR02`: mỗi chi nhánh có 3 nguyên liệu dưới ngưỡng cảnh báo.
   - Kiểm tra công thức BOM: `Cà Phê Sữa Đá (Size M)` và `Trà Đào Cam Sả (Size M)` có 2 phiên bản định mức (`v1` cũ & `v2` hiện hành).
6. **Mua hàng (PO) & Tiếp nhận Kiểm định QC (GRN)**:
   - Mở Quản lý Mua hàng → có đủ 9 PO thuộc 5 trạng thái (`COMPLETED`, `PARTIALLY_RECEIVED`, `ORDERED`, `DRAFT`, `CANCELLED`).
   - Chọn 1 trong 2 PO đang ở trạng thái `ORDERED` (tại `BR01` hoặc `BR03`) hoặc `PARTIALLY_RECEIVED` để thực hiện kiểm định QC (phân loại Đạt / Cách ly / Trả lại) và kiểm tra tồn kho tăng đúng bằng số lượng Đạt chuẩn.
7. **Điều chuyển kho liên chi nhánh (`StockTransfers`)**:
   - Có đủ 8 phiếu bao phủ toàn bộ 7 trạng thái:
     - Phiếu `REQUESTED` (`BR01` → `BR03`): test **Duyệt / Từ chối**.
     - Phiếu `APPROVED` (`BR01` → `BR02`): test **Xuất kho**.
     - Phiếu `IN_TRANSIT` (`BR01` → `BR02`): đăng nhập `kho2`/`manager2` tại `BR02` để test **Nhận hàng & Đối soát sai lệch**.
     - Phiếu `COMPLETED_DISCREPANCY`: xem lịch sử đối soát thiếu hụt (`TRANSIT_LOSS`).
8. **Báo cáo Dashboard & Phân tích Nhân sự**:
   - Xem Dashboard tại `BR01` (lưu lượng cao), `BR02` (cuối tuần tăng mạnh), `BR03` (ổn định) với các mốc `Hôm nay`, `7 ngày`, `Tháng này`.
   - Mở **Phân tích Nhân sự** (`BR01`, 14 ngày): kiểm tra biểu đồ cột theo giờ (đủ mức đỏ/cam/xanh/xám), so sánh `WEEKDAY` vs `WEEKEND`, các thẻ khuyến nghị tăng/giảm nhân sự và cảnh báo ngày lễ sắp tới.

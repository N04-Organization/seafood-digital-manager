# Seafood Digital Manager

**Hệ thống quản lý thu mua, kho bể tươi sống, bán hàng POS và công nợ cho cơ sở kinh doanh thủy hải sản (vựa cua biển).**

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/Desktop-WPF%20(Windows)-0078D4?logo=windows&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/Backend-ASP.NET%20Core%20Web%20API-5C2D91)
![SQL Server](https://img.shields.io/badge/Database-SQL%20Server%202022-CC2927?logo=microsoftsqlserver&logoColor=white)
![Auth](https://img.shields.io/badge/Security-JWT%20%2B%20BCrypt-0A7E07)

---

## Mục lục

1. [Tổng quan dự án](#1-tổng-quan-dự-án)
2. [Kiến trúc hệ thống](#2-kiến-trúc-hệ-thống)
3. [Công nghệ sử dụng](#3-công-nghệ-sử-dụng)
4. [Tính năng nghiệp vụ & Trạng thái phát triển](#4-tính-năng-nghiệp-vụ--trạng-thái-phát-triển)
5. [Cấu trúc mã nguồn](#5-cấu-trúc-mã-nguồn)
6. [Thiết kế Cơ sở dữ liệu & REST API](#6-thiết-kế-cơ-sở-dữ-liệu--rest-api)
7. [Hướng dẫn cài đặt và chạy dự án](#7-hướng-dẫn-cài-đặt-và-chạy-dự-án)
8. [Tài khoản dùng thử](#8-tài-khoản-dùng-thử)
9. [Kiểm thử & Xác minh](#9-kiểm-thử--xác-minh)
10. [Quy ước phát triển & Lộ trình tiếp theo](#10-quy-ước-phát-triển--lộ-trình-tiếp-theo)

---

## 1. Tổng quan dự án

Trong hoạt động vận hành thực tế tại các vựa cua biển và thủy hải sản tươi sống, bài toán quản lý có nhiều đặc thù khắt khe hơn bán lẻ thông thường:
- **Hàng tươi sống biến động giá theo ngày**, cần cập nhật bảng giá đầu ngày và lưu vết lịch sử thay đổi giá.
- **Cơ chế định giá sỉ/lẻ linh hoạt**: khách Đại lý/Nhà hàng hưởng giá sỉ từ kg đầu tiên, trong khi khách lẻ tự động nhảy sang giá sỉ khi tổng khối lượng mua trong cùng một **nhóm hàng** đạt ngưỡng quy định.
- **Hao hụt & hàng hoàn trong giao sỉ**: đơn giao đi cần quy trình **Maker–Checker** (nhân viên nghiệm thu thực nhận → chủ sở hữu thẩm định hàng hoàn theo 3 hướng: tái nhập bể, hạ cấp sang mã thanh lý, hoặc xuất hủy).
- **Minh bạch tài chính & chống gian lận**: tách bạch quyền `Chủ sở hữu` và `Nhân viên` (ẩn giá vốn, biên lợi nhuận và sổ quỹ), lưu sổ cái tồn kho (`TheKho`) và sổ công nợ (`SoCongNo`) dạng **append-only** (bất biến), hỗ trợ tạo mã **VietQR** cục bộ và đối soát sao kê.

**Seafood Digital Manager** giải quyết trọn vẹn các bài toán trên theo kiến trúc **3-Tier LAN-first**, chạy ổn định ngay trong mạng nội bộ cửa hàng (không phụ thuộc Internet) và sẵn sàng mở rộng thêm kênh Web bán hàng online sau này.

---

## 2. Kiến trúc hệ thống

Hệ thống được tổ chức thành 3 tầng độc lập trong cùng một `.NET 8` Solution (`seafood-digital-manager.sln`):

```mermaid
flowchart LR
    subgraph Client["Tầng trình diễn (Windows POS / PC)"]
        WPF["GUI (WPF .NET 8)<br/>POS • Thu mua • Hàng hóa • Tổng quan<br/>VietQR (QRCoder) • ApiClient"]
    end

    subgraph SharedLib["Hợp đồng dữ liệu dùng chung"]
        Shared["Shared (Seafood.Shared)<br/>DTOs • Request/Response Contracts"]
    end

    subgraph Server["Tầng dịch vụ Backend (LAN / Cloud)"]
        API["Api (ASP.NET Core Web API .NET 8)<br/>JWT Auth • RBAC • Swagger • Middleware<br/>7 Controllers • 45 Endpoints • Dapper"]
    end

    subgraph DB["Tầng dữ liệu (SQL Server 2022)"]
        SQL["QuanLyThuyHaiSan (V3)<br/>20 Bảng • 6 TVP • 8 Views<br/>28 Stored Procedures • 14 Triggers • 2 Roles"]
    end

    WPF -- "HTTP / JSON + JWT Bearer" --> API
    API -- "Dapper + TVP / SP" --> SQL
    WPF -. "Reference" .-> Shared
    API -. "Reference" .-> Shared
```

### Nguyên tắc kiến trúc nổi bật
- **Không lưu chuỗi kết nối DB trên máy POS/Client**: mọi máy trạm chỉ giao tiếp với `Api` qua REST + JWT Bearer.
- **Bảo mật phòng thủ nhiều lớp (Defense-in-Depth)**: phân quyền ở cả tầng API (`[Authorize(Roles = "ChuSoHuu")]`, kiểm tra `TrangThai` tài khoản khi xác thực JWT, Rate Limiting cho `/api/auth/login`) lẫn tầng CSDL (Trigger cấm xóa vật lý chứng từ & sổ cái).
- **100% logic nghiệp vụ API đã chạy thuần C# + Dapper**: tầng `Api/Domain/` (`PosOrderBusinessHandler`, `OrderWorkflowHandler`, `FinanceLedgerHandler`, `ProcurementBusinessHandler`, `PartnerBusinessHandler`, `CatalogBusinessHandler`, `InventoryBusinessHandler`, `AuthSystemReportHandler`) kết hợp với `Api/Infrastructure/Sql*Service.cs` đảm nhiệm toàn bộ giao dịch SQL.
  > **Lưu ý về `Database/04_procedures.sql`**: API hiện **không còn gọi** Stored Procedure trong file này. File `04_procedures.sql` chỉ được giữ lại để phục vụ `07_seed_data.sql` và script kiểm thử `99_test_logic.sql` — khi chỉnh sửa nghiệp vụ, hãy sửa trực tiếp ở `Api/Domain/`.
- **Chuẩn hóa xử lý lỗi**: `ApiExceptionMiddleware` tự động ánh xạ `BusinessException` và mã lỗi SQL Server (`50xxx`, `2601/2627`, `547`, `1205`) sang HTTP status code chuẩn (`400`, `401`, `403`, `409`) kèm payload `ApiErrorResponse` thống nhất.

---

## 3. Công nghệ sử dụng

| Tầng | Công nghệ / Thư viện | Phiên bản | Vai trò |
|---|---|---|---|
| **Desktop Client (`GUI`)** | .NET WPF (`net8.0-windows`) | 8.0 | Giao diện POS, thu mua, quản trị hàng hóa & tổng quan |
| | `QRCoder` | 1.6.0 | Sinh mã ảnh VietQR chuẩn EMVCo hoàn toàn offline |
| **Shared (`Shared`)** | .NET Class Library (`net8.0`) | 8.0 | Bộ DTO hợp đồng dùng chung giữa `GUI` và `Api` |
| **Backend (`Api`)** | ASP.NET Core Web API (`net8.0`) | 8.0 | RESTful API, Middleware xử lý lỗi, CORS LAN/Web |
| | `Dapper` + `Microsoft.Data.SqlClient` | 2.1.35 / 5.2.2 | Truy vấn hiệu năng cao, thực thi Stored Procedure & TVP |
| | `Microsoft.AspNetCore.Authentication.JwtBearer` | 8.0.11 | Xác thực & phân quyền dựa trên JWT |
| | `BCrypt.Net-Next` | 4.0.3 | Băm và kiểm tra mật khẩu an toàn (cost 11) |
| | `Swashbuckle.AspNetCore` | 6.6.2 | Tài liệu API tương tác Swagger UI (hỗ trợ dán Bearer token) |
| **Database (`Database`)** | Microsoft SQL Server | 2022 | Lưu trữ dữ liệu giao dịch, sổ cái, view báo cáo & kiểm toán |

---

## 4. Tính năng nghiệp vụ & Trạng thái phát triển

### Các quy tắc nghiệp vụ cốt lõi đã bảo đảm
- **Tự động nhảy giá sỉ theo nhóm hàng**: gom tổng khối lượng theo `NhomHang`; khách lẻ đạt `NguongKgGiaSi` tự động đổi sang `GiaBanSi`, khách sỉ (`DaiLy`, `NhaHang`) áp `GiaBanSi` ngay từ kg đầu tiên.
- **Kiểm soát tồn kho nghiêm ngặt**: chặn xuất âm kho ở cả giao diện POS lẫn ràng buộc vật lý DB (`SoLuongTon >= 0`), không cho sửa trực tiếp số tồn sau khi tạo mặt hàng (mọi biến động tồn đều đi qua chứng từ hoặc phiếu điều chỉnh và ghi vào `TheKho`).
- **Tính giá vốn bình quân gia quyền**: tự động cập nhật `GiaVonBinhQuan` khi lập phiếu thu mua và đóng băng `GiaVonLucBan` trên từng dòng `ChiTietHoaDon` để báo cáo lãi gộp chính xác theo lịch sử.
- **Quy trình Maker–Checker cho đơn sỉ & hàng hoàn**: nhân viên lập đơn giao đi → ghi nhận nghiệm thu thực nhận → Chủ sở hữu thẩm định hàng hoàn (1: Tái nhập kho bể, 2: Hạ cấp sang mã thanh lý, 3: Xuất hủy hao hụt) hoặc từ chối nghiệm thu.
- **Phân quyền bảo vệ dữ liệu nhạy cảm**: `NhanVien` bị ẩn toàn bộ cột `GiaVonBinhQuan`, `GiaVonLucBan`, biên lợi nhuận, tab cập nhật bảng giá đầu ngày và các chức năng duyệt hoàn/tài chính của `ChuSoHuu`.

### Bảng tiến độ từng phân hệ

| Phân hệ | Backend API (`Api/`) | Desktop WPF (`GUI/`) | Ghi chú |
|---|:---:|:---:|---|
| **Đăng nhập, JWT & Đổi mật khẩu** | Hoàn thành | Hoàn thành | `winDangNhap`, `winDoiMatKhau`, hỗ trợ cấu hình URL server |
| **Tổng quan & Thẩm định hoàn hàng** | Hoàn thành | Hoàn thành | `ucTongQuan`, `winThamDinhHoanHang` (3 hướng xử lý + Từ chối) |
| **Bán hàng POS & In hóa đơn / VietQR** | Hoàn thành | Hoàn thành | `ucBanHangPOS`, `winHoaDonThanhToan` (bán lẻ/sỉ, đa tab, ghi nợ) |
| **Thu mua hải sản (Nhập hàng)** | Hoàn thành | Hoàn thành | `ucThuMua` (chọn NCC thật, gộp SKU, tính giá vốn bình quân) |
| **Hàng hóa, Kho bể & Bảng giá ngày** | Hoàn thành | Hoàn thành | `ucHangHoaGia`, `frmThemSuaMatHang`, `frmLichSuGia` |
| **Quản lý Đơn hàng & Nghiệm thu** | Hoàn thành | Đang phát triển | API `/api/orders` sẵn sàng; `ucDonHang` đang là khung placeholder |
| **Đối tác (Khách hàng & NCC)** | Hoàn thành | Đang phát triển | API `/api/partners` sẵn sàng; `ucDoiTac` đang là khung placeholder |
| **Công nợ, Thu/Chi & Đối soát VietQR** | Hoàn thành | Đang phát triển | API `/api/finance` sẵn sàng; `ucCongNoThuChi` đang là khung placeholder |
| **Báo cáo P&L, Lãi gộp & Kiểm toán** | Hoàn thành | Đang phát triển | API `/api/finance/reports/*` & `/audit` sẵn sàng; `ucBaoCao` placeholder |
| **Quản trị Hệ thống & Tài khoản** | Hoàn thành | Đang phát triển | API `/api/catalog/users` sẵn sàng; `ucHeThong` placeholder |

---

## 5. Cấu trúc mã nguồn

```text
seafood-digital-manager/
├── seafood-digital-manager.sln     # Solution .NET 8 gom Shared, Api, GUI
├── Database/                       # Bộ script SQL Server 2022 (V3, chạy tuần tự 01 -> 08)
│   ├── 01_tables.sql               # 20 bảng, ràng buộc CHECK/FK, 2 filtered unique indexes
│   ├── 02_tvp.sql                  # 6 Table-Valued Parameters (idempotent)
│   ├── 03_views.sql                # 8 Views nghiệp vụ, báo cáo P&L, sổ quỹ & kiểm toán
│   ├── 04_procedures.sql           # 28 Stored Procedures (25 nghiệp vụ + 3 nội bộ)
│   ├── 05_triggers.sql             # 14 Triggers chống xóa chứng từ & khóa sổ cái append-only
│   ├── 06_roles.sql                # 2 Database Roles (role_Owner, role_Staff) + phân quyền cột
│   ├── 07_seed_data.sql            # Dữ liệu mẫu cửa hàng cua biển & mật khẩu BCrypt thật
│   ├── 08_indexes.sql              # 21 Nonclustered Indexes tối ưu truy vấn (idempotent)
│   └── 99_test_logic.sql           # Bộ test tự động 25 kịch bản kiểm chứng toàn bộ nghiệp vụ DB
├── Shared/                         # Seafood.Shared (Class Library .NET 8)
│   └── Contracts/                  # 7 nhóm DTO: Auth, Catalog, Partner, Procurement, Order, InventoryFinance, Common
├── Api/                            # Seafood.Api (ASP.NET Core Web API .NET 8)
│   ├── Common/                     # TvpBuilder, ClaimsExtensions, ApiException
│   ├── Controllers/                # 7 Controllers (45 REST endpoints + /health)
│   ├── Infrastructure/             # SqlConnectionFactory & 7 Sp*Service (Dapper -> SP V3)
│   ├── Middleware/                 # ApiExceptionMiddleware (ánh xạ lỗi SQL 50xxx -> HTTP)
│   ├── Services/                   # 7 Service interfaces (DI seam)
│   ├── Properties/launchSettings.json  # Profile 'http' (localhost:5200) và 'lan' (0.0.0.0:5200)
│   └── Program.cs                  # Cấu hình DI, JWT, Swagger Bearer, CORS
└── GUI/                            # Ứng dụng Desktop WPF (.NET 8 Windows)
    ├── Services/                   # ApiClient (JWT Bearer, đọc api-url.txt), SessionContext
    ├── DTO/                        # ViewModels / DTO hiển thị cho POS & Hàng hóa
    ├── BLL/                        # KhoDuLieuChung (nạp API), TinhGiaPOSBLL, HangHoaGiaBLL, VietQRBLL
    ├── Styles/                     # Colors.xaml (bộ giao diện dùng chung)
    └── Views/                      # Màn hình chính, đăng nhập, POS, thu mua, hàng hóa, tổng quan & popups
```

---

## 6. Thiết kế Cơ sở dữ liệu & REST API

### Tổng quan CSDL (`QuanLyThuyHaiSan`)
- **20 bảng chuẩn hóa** (collation `Vietnamese_100_CI_AI` hỗ trợ tìm kiếm không dấu, đơn vị tiền tệ `DECIMAL(18,0)`): `KhoBe`, `NhomHang`, `MatHang`, `LichSuBangGia`, `NguoiDung`, `KhachHang`, `NhaCungCap`, `PhieuThuMua`, `ChiTietThuMua`, `HoaDon`, `ChiTietHoaDon`, `LichSuNghiemThu`, `XuLyHangHoan`, `PhieuThu`, `PhieuChi`, `TheKho`, `SoCongNo`, `PhieuDieuChinhTon`, `ChuyenMaThanhLy`, `BoDemChungTu`.
- **8 Views báo cáo & tra cứu**: `vw_MatHang_POS`, `vw_CanhBaoTonKho`, `vw_DonHang_ChoXuLy`, `vw_SoQuyTienMat_Ngay`, `vw_VietQR_ChuaDoiSoat`, `vw_BaoCao_LaiGop_HoaDon`, `vw_BaoCao_PnL_TheoNgay`, `vw_KiemToan_SoDu`.
- **Tính toàn vẹn kế toán**: mọi thao tác thay đổi tồn kho hoặc công nợ đều kiểm toán đối chiếu cân bằng tại `vw_KiemToan_SoDu` (kỳ vọng luôn trả về **0 dòng lệch**).

### Nhóm REST API Endpoints (45 endpoints + `/health`)

| Controller | Route gốc | Số endpoint | Chức năng chính |
|---|---|:---:|---|
| `Health` | `GET /health` | 1 | Kiểm tra tình trạng máy chủ API |
| `AuthController` | `/api/auth` | 3 | Đăng nhập JWT, lấy thông tin phiên (`/me`), đổi mật khẩu |
| `CatalogController` | `/api/catalog` | 12 | CRUD Kho bể, Nhóm hàng, Mặt hàng, Giá đầu ngày, Lịch sử giá, Người dùng |
| `PartnersController` | `/api/partners` | 4 | Tra cứu & lưu Khách hàng (lẻ/sỉ) và Nhà cung cấp |
| `ProcurementController` | `/api/procurement` | 4 | Danh sách, chi tiết, lập và hủy Phiếu thu mua |
| `OrdersController` | `/api/orders` | 8 | Danh sách, đơn chờ, chi tiết, lập đơn POS/sỉ, nghiệm thu, duyệt hoàn, từ chối, hủy đơn |
| `InventoryController` | `/api/inventory` | 4 | Cảnh báo tồn thấp, xem thẻ kho, điều chỉnh tồn, chuyển mã thanh lý |
| `FinanceController` | `/api/finance` | 10 | Thu/chi công nợ, hủy phiếu, sổ quỹ, đối soát VietQR, sổ công nợ, lãi gộp, P&L, kiểm toán số dư |

> Khi chạy ở môi trường `Development`, toàn bộ tài liệu chi tiết kèm schema request/response được mở tại **`http://localhost:5200/swagger`**.

---

## 7. Hướng dẫn cài đặt và chạy dự án

### Yêu cầu môi trường
- **Windows (khuyến nghị để chạy đủ cả `Api` + `GUI`):**
  - [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) và **Visual Studio 2022** (chọn workload *.NET desktop development* + *ASP.NET and web development*).
  - **SQL Server 2019/2022** (Express hoặc Developer) + **SSMS** (hoặc `sqlcmd`).
- **macOS / Linux (phát triển & kiểm thử `Database` + `Shared` + `Api`):**
  - `.NET 8 SDK` + **Docker Desktop** (chạy container `mcr.microsoft.com/mssql/server:2022-latest`).

---

### Bước 1: Khởi tạo Cơ sở dữ liệu `QuanLyThuyHaiSan`

#### Trên Windows — Cách A: PowerShell tự động (nhanh nhất)
Mở PowerShell tại thư mục gốc dự án (thay `.\SQLEXPRESS` bằng tên SQL instance trên máy bạn, ví dụ `localhost`):
```powershell
$server = ".\SQLEXPRESS"
1..8 | ForEach-Object {
    $file = Get-ChildItem "Database\0$($_)_*.sql"
    Write-Host "Running $($file.Name)..." -ForegroundColor Cyan
    sqlcmd -S $server -E -C -b -i $file.FullName
}
```
*(Nếu dùng tài khoản SQL `sa`, thay `-E` bằng `-U sa -P <MatKhauCuaBan>`.)*

#### Trên Windows — Cách B: Chạy thủ công qua SSMS
Mở **SSMS**, kết nối SQL Server, rồi mở và nhấn **Execute (`F5`)** lần lượt **đúng thứ tự** từ `Database/01_tables.sql` đến `Database/08_indexes.sql`.

#### Trên macOS / Linux (Docker SQL Server 2022)
```bash
# 1. Khởi chạy SQL Server 2022 trong Docker (lần đầu)
docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=SeafoodDb2026!" \
  -p 1433:1433 --name seafood-sqlserver -d mcr.microsoft.com/mssql/server:2022-latest

# 2. Nạp tuần tự 8 file SQL (đợi ~10s sau bước 1 để SQL Server sẵn sàng)
for f in Database/0[1-8]_*.sql; do
  echo "Running $f..."
  docker exec -i seafood-sqlserver /opt/mssql-tools18/bin/sqlcmd \
    -S localhost -U sa -P 'SeafoodDb2026!' -C -b -i /dev/stdin < "$f"
done
```

---

### Bước 2: Cấu hình chuỗi kết nối SQL Server cho Backend

Cấu hình mặc định trong `Api/appsettings.json` đang trỏ tới Docker (`localhost,1433` / `sa`). Trên máy Windows cá nhân, hãy ghi đè trong `Api/appsettings.Development.json` (không commit chuỗi kết nối cá nhân lên Git):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.\\SQLEXPRESS;Database=QuanLyThuyHaiSan;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  }
}
```
*(Nếu dùng SQL Server bản mặc định thì đổi `Server=.\\SQLEXPRESS` thành `Server=localhost`.)*

---

### Bước 3: Chạy dự án

#### Chạy đồng thời `Api` + `GUI` trong Visual Studio 2022 (Windows)
1. Mở `seafood-digital-manager.sln`.
2. Chuột phải vào **Solution `'seafood-digital-manager'`** → **Configure Startup Projects...**
3. Chọn **Multiple startup projects**:
   - `Api` → **Start**
   - `GUI` → **Start**
   - `Shared` → **None**
4. Nhấn **F5** (hoặc **Ctrl + F5**):
   - Backend Swagger mở tại `http://localhost:5200/swagger`.
   - Ứng dụng WPF mở cửa sổ **Đăng nhập** (mặc định kết nối `http://localhost:5200`).

#### Chạy qua LAN (1 máy chủ chạy `Api` + nhiều máy POS chạy `GUI`)
- Trên máy chủ chạy `Api` (Windows hoặc macOS):
  ```bash
  dotnet run --project Api/Api.csproj --launch-profile lan
  ```
  *(Lắng nghe `http://0.0.0.0:5200`; lưu ý mở tường lửa cổng TCP `5200` trên máy chủ.)*
- Trên máy trạm POS / máy ảo Windows, chọn 1 trong 3 cách để trỏ `GUI` tới IP máy chủ (ưu tiên giảm dần):
  1. Gõ trực tiếp `http://<IP-may-chu>:5200` vào ô **Máy chủ API** ngay trên cửa sổ đăng nhập.
  2. Đặt file `api-url.txt` chứa `http://<IP-may-chu>:5200` cùng thư mục với `GUI.exe`.
  3. Đặt biến môi trường `SEAFOOD_API_URL=http://<IP-may-chu>:5200`.

---

## 8. Tài khoản dùng thử

Dữ liệu mẫu trong `Database/07_seed_data.sql` đã tạo sẵn các tài khoản với mật khẩu băm `BCrypt` (cost 11):

| Vai trò | Tên đăng nhập | Mật khẩu | Trạng thái & Phạm vi quyền |
|---|---|---|---|
| **Chủ sở hữu** (`ChuSoHuu`) | `admin` | `Admin@123` | Toàn quyền: xem giá vốn, sửa bảng giá ngày, duyệt/từ chối hoàn hàng, tài chính & báo cáo |
| **Nhân viên bán hàng** (`NhanVien`) | `nv_banhang1` | `Staff@123` | Bán hàng POS, tạo phiếu thu mua; bị ẩn giá vốn, lợi nhuận & nút duyệt hoàn |
| **Nhân viên thu mua** (`NhanVien`) | `nv_thumua1` | `Staff@123` | Lập phiếu thu mua & bán hàng POS theo quyền nhân viên |
| **Nhân viên đã nghỉ** (`NhanVien`) | `nv_nghiviec` | *(bị khóa)* | `TrangThai = 0` — dùng để kiểm thử chặn đăng nhập & chặn giao dịch |

---

## 9. Kiểm thử & Xác minh

### Kiểm thử logic CSDL (25 test cases tự động)
File `Database/99_test_logic.sql` chạy trên bản sao/môi trường test để kiểm chứng toàn bộ 25 kịch bản nghiệp vụ (tính giá sỉ theo nhóm hàng, giá vốn bình quân, Maker–Checker 3 hướng xử lý hàng hoàn, hủy phiếu, đối soát VietQR, Trigger chống sửa/xóa sổ cái, phân quyền cột `role_Staff` và kiểm toán `vw_KiemToan_SoDu = 0`):

```powershell
# Windows (PowerShell)
sqlcmd -S .\SQLEXPRESS -E -C -b -i Database\99_test_logic.sql
```
```bash
# macOS / Linux (Docker)
docker exec -i seafood-sqlserver /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P 'SeafoodDb2026!' -C -b -i /dev/stdin < Database/99_test_logic.sql
```

### Kiểm tra biên dịch toàn bộ Solution
```bash
# Trên Windows
dotnet build seafood-digital-manager.sln

# Trên macOS / Linux (xác minh biên dịch cả WPF XAML bằng Windows targeting)
dotnet build seafood-digital-manager.sln -p:EnableWindowsTargeting=true
```

---

## 10. Quy ước phát triển & Lộ trình tiếp theo

### Quy ước Git cho nhóm
- Không push trực tiếp lên `main`; mỗi tính năng phát triển trên nhánh riêng (`feature/...`, `fix/...`, `integrate/...`) và tạo **Pull Request** để review trước khi merge.
- Không commit thư mục `bin/`, `obj/`, `.vs/` hay chuỗi kết nối SQL Server cá nhân.
- Mọi thay đổi schema CSDL phải đảm bảo chạy lại được sạch từ `01_tables.sql` → `08_indexes.sql` và pass 100% `99_test_logic.sql`.

### Lộ trình giai đoạn tiếp theo
- [ ] Hoàn thiện 5 màn hình WPF còn lại kết nối vào bộ API đã có sẵn: `ucDonHang` (nghiệm thu đơn sỉ), `ucDoiTac`, `ucCongNoThuChi` (thu/chi & đối soát VietQR), `ucBaoCao` (P&L & kiểm toán), `ucHeThong`.
- [ ] Bổ sung dự án kiểm thử tự động `Tests/` (xUnit integration tests cho toàn bộ 45 endpoints).
- [ ] Tích hợp **SignalR** cập nhật bảng giá đầu ngày và trạng thái duyệt hoàn hàng theo thời gian thực giữa máy Chủ và các máy POS.
- [ ] Tái cấu trúc từng bước sang Clean Architecture (dịch chuyển nghiệp vụ từ Stored Procedure lên C# Domain Services thông qua 7 interface đã chuẩn bị sẵn).
- [ ] Mở rộng kênh Web đặt hàng online dùng chung Backend `Seafood.Api`.

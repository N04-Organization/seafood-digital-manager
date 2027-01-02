# Seafood Digital Manager

**Hệ thống quản lý thu mua, tồn kho tươi sống, bán hàng POS, công nợ và báo cáo tài chính cho cơ sở kinh doanh thủy hải sản.**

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
4. [Tính năng nghiệp vụ & Các phân hệ](#4-tính-năng-nghiệp-vụ--các-phân-hệ)
5. [Cấu trúc mã nguồn](#5-cấu-trúc-mã-nguồn)
6. [Thiết kế Cơ sở dữ liệu & REST API](#6-thiết-kế-cơ-sở-dữ-liệu--rest-api)
7. [Hướng dẫn cài đặt và chạy dự án](#7-hướng-dẫn-cài-đặt-và-chạy-dự-án)
8. [Tài khoản dùng thử](#8-tài-khoản-dùng-thử)
9. [Kiểm thử & Xác minh](#9-kiểm-thử--xác-minh)
10. [Quy ước phát triển & Định hướng mở rộng](#10-quy-ước-phát-triển--định-hướng-mở-rộng)

---

## 1. Tổng quan dự án

Trong vận hành thực tế tại các vựa cua biển và thủy hải sản tươi sống, bài toán quản lý đòi hỏi kiểm soát chặt chẽ hơn bán lẻ thông thường:
- **Biến động giá theo ngày:** Bảng giá thu mua, giá sỉ và giá lẻ thay đổi thường xuyên đầu mỗi ngày và cần lưu vết lịch sử biến động giá theo từng mặt hàng.
- **Tách bạch đối tượng giá sỉ/lẻ:** Khách sỉ (`Đại lý`, `Nhà hàng`) hưởng bảng giá sỉ riêng và hỗ trợ quy trình xuất giao đi – ghi nợ; khách lẻ (`Khách lẻ vãng lai` hoặc khách lẻ có lưu thông tin) áp bảng giá lẻ và thanh toán ngay tại quầy.
- **Hao hụt & hàng hoàn khi giao sỉ (Maker–Checker):** Nhân viên ghi nhận khối lượng thực nhận và số kg hoàn khi giao hàng → Chủ sở hữu thẩm định xử lý riêng từng mặt hàng hoàn theo 3 hướng (*tái nhập mã gốc*, *hạ cấp sang mã thanh lý*, hoặc *xuất hủy hao hụt*).
- **Kiểm soát tồn kho & giá vốn bình quân:** Quản lý tồn kho tập trung theo từng mặt hàng (`MatHang`), tính tự động giá vốn bình quân gia quyền khi thu mua, hỗ trợ kiểm kê hao hụt và chuyển cua yếu sang mã thanh lý.
- **Minh bạch dòng tiền & chống thất thoát:** Tách quyền chặt chẽ giữa `Chủ sở hữu` và `Nhân viên` (ẩn giá vốn, lợi nhuận, báo cáo và quản trị hệ thống), lưu sổ cái tồn kho (`TheKho`) và sổ cái công nợ (`SoCongNo`) dạng **append-only** (bất biến), hỗ trợ tạo mã QR chuyển khoản chuẩn EMVCo/NAPAS offline và đối soát sao kê ngân hàng.

**Seafood Digital Manager** được thiết kế theo kiến trúc **3-Tier LAN-first**, vận hành ổn định trong mạng nội bộ cửa hàng (không phụ thuộc Internet) và sẵn sàng mở rộng thêm máy trạm hoặc kênh đặt hàng web sau này.

---

## 2. Kiến trúc hệ thống

Toàn bộ hệ thống được tổ chức trong 1 `.NET 8` Solution (`seafood-digital-manager.sln`) gồm 3 project độc lập và bộ script CSDL SQL Server:

```mermaid
flowchart LR
    subgraph Client["Tầng trình diễn (Windows Desktop / POS)"]
        WPF["GUI (WPF .NET 8)<br/>9 Phân hệ • Design System thống nhất<br/>QRCoder Offline • ApiClient (JWT)"]
    end

    subgraph SharedLib["Hợp đồng dữ liệu dùng chung"]
        Shared["Shared (Seafood.Shared)<br/>DTOs • Request/Response Contracts"]
    end

    subgraph Server["Tầng dịch vụ Backend (LAN / Web API)"]
        API["Api (ASP.NET Core Web API .NET 8)<br/>8 Controllers • 58 Endpoints • Swagger<br/>Api/Domain (C# + Dapper) • JWT • Rate Limit"]
    end

    subgraph DB["Tầng dữ liệu (SQL Server 2022)"]
        SQL["QuanLyThuyHaiSan<br/>21 Bảng • 8 Views • 14 Triggers<br/>27 Indexes • 2 Roles • Audit & Self-Check"]
    end

    WPF -- "HTTP / JSON + JWT Bearer" --> API
    API -- "Dapper + Transaction / UPDLOCK" --> SQL
    WPF -. "Reference" .-> Shared
    API -. "Reference" .-> Shared
```

### Nguyên tắc kiến trúc nổi bật
- **Không lưu chuỗi kết nối SQL trên máy trạm POS:** Mọi máy trạm `GUI` chỉ giao tiếp với `Api` qua HTTP REST + JWT Bearer Token.
- **100% logic nghiệp vụ API chạy thuần C# + Dapper:** Tầng `Api/Domain/` (`PosOrderBusinessHandler`, `OrderWorkflowHandler`, `FinanceLedgerHandler`, `ProcurementBusinessHandler`, `PartnerBusinessHandler`, `CatalogBusinessHandler`, `InventoryBusinessHandler`, `AuthSystemReportHandler`, `VoucherAndLedgerHelper`) kết hợp với `Api/Infrastructure/Sql*Service.cs` xử lý giao dịch SQL với khóa bi quan `UPDLOCK, HOLDLOCK` theo thứ tự khóa nhất quán (`MatHang` tăng dần → `KhachHang`/`NhaCungCap` → `BoDemChungTu`) để phòng tránh deadlock.
  > **Lưu ý về `Database/04_procedures.sql`:** Backend API **không còn gọi** Stored Procedure trong file này. File `04_procedures.sql` (cùng `02_tvp.sql`) được giữ lại để phục vụ nạp dữ liệu mẫu `07_seed_data.sql` và kịch bản kiểm thử `99_test_logic.sql`. Khi chỉnh sửa nghiệp vụ hệ thống, thực hiện trực tiếp tại `Api/Domain/`.
- **Bảo mật phòng thủ nhiều lớp (Defense-in-Depth):**
  - **Tầng API:** Phân quyền `[Authorize(Roles = "ChuSoHuu")]` trên toàn bộ endpoint nhạy cảm; kiểm tra trạng thái hoạt động tài khoản ngay tại `JwtBearerEvents.OnTokenValidated` (kèm `UserActiveStatusCache` 30 giây và xóa cache tức thì khi Chủ khóa tài khoản); Rate Limiting cho `POST /api/auth/login` (10 lần/phút/IP); hỗ trợ ghi đè khóa ký JWT qua biến môi trường `SEAFOOD_JWT_KEY`.
  - **Tầng CSDL:** 14 Trigger chống xóa vật lý chứng từ, khóa trường tài chính, khóa 1 chiều xác nhận sao kê và khóa bất biến sổ cái; ràng buộc `CHECK` bảo vệ dấu vết hủy/sao kê; 2 Database Roles (`role_Owner`, `role_Staff`) phân quyền đến từng cột.
- **Chuẩn hóa xử lý lỗi tập trung:** `ApiExceptionMiddleware` tự động ánh xạ `BusinessException` và mã lỗi SQL Server (`50xxx`, `2601/2627`, `547`, `1205`) sang HTTP status code chuẩn (`400`, `401`, `403`, `404`, `409`) theo định dạng `ApiErrorResponse`.

---

## 3. Công nghệ sử dụng

| Tầng | Công nghệ / Thư viện | Phiên bản | Vai trò |
|---|---|---|---|
| **Desktop Client (`GUI`)** | .NET WPF (`net8.0-windows`) | 8.0 | Giao diện quản trị & bán hàng POS trên Windows |
| | `QRCoder` | 1.6.0 | Sinh ảnh mã QR chuyển khoản chuẩn EMVCo/NAPAS hoàn toàn offline |
| **Shared (`Shared`)** | .NET Class Library (`net8.0`) | 8.0 | Bộ hợp đồng DTO, hằng số vai trò, phương thức thanh toán dùng chung |
| **Backend (`Api`)** | ASP.NET Core Web API (`net8.0`) | 8.0 | RESTful API, Middleware xử lý lỗi, Rate Limiting, CORS LAN |
| | `Dapper` + `Microsoft.Data.SqlClient` | 2.1.35 / 5.2.2 | Truy vấn hiệu năng cao, quản lý transaction SQL Server |
| | `Microsoft.AspNetCore.Authentication.JwtBearer` | 8.0.11 | Xác thực JWT & kiểm tra hiệu lực tài khoản |
| | `BCrypt.Net-Next` | 4.0.3 | Băm và xác thực mật khẩu an toàn (cost 11) |
| | `Swashbuckle.AspNetCore` | 6.6.2 | Tài liệu API tương tác Swagger UI (hỗ trợ dán Bearer Token) |
| **Database (`Database`)** | Microsoft SQL Server | 2022 | Lưu trữ giao dịch, sổ cái bất biến, view báo cáo & tự kiểm toán |

---

## 4. Tính năng nghiệp vụ & Các phân hệ

### Các quy tắc nghiệp vụ cốt lõi
- **Định giá sỉ/lẻ theo đối tượng khách hàng:** Khách sỉ (`DaiLy`, `NhaHang`) áp `GiaBanSi`; khách lẻ (`KhachLe`) áp `GiaBanLe`. Đơn giá bán được tính và chốt hoàn toàn ở Backend (`PosOrderBusinessHandler`). *(Cột `NhomHang.NguongKgGiaSi` vẫn được giữ trong schema/DTO để sẵn sàng mở rộng chính sách giá theo sản lượng về sau.)*
- **Kiểm soát tồn kho & giá vốn chặt chẽ:** Chặn xuất âm kho ở cả giao diện POS lẫn ràng buộc vật lý DB (`SoLuongTon >= 0`). Mọi biến động tồn (thu mua, xuất bán, hoàn hàng, hủy đơn, kiểm kê hao hụt, chuyển mã thanh lý) đều cập nhật `GiaVonBinhQuan` và ghi lịch sử vào sổ cái `TheKho`.
- **Quy trình Maker–Checker cho đơn sỉ & hàng hoàn:** Nhân viên lập đơn giao đi (`Đang giao`) → nhập khối lượng thực nhận (`Nghiệm thu`) → nếu có hàng hoàn, đơn chuyển sang `Chờ duyệt hoàn` để Chủ sở hữu thẩm định xử lý **riêng từng mặt hàng** (1: Nhập lại mã gốc, 2: Chuyển sang mã thanh lý, 3: Xuất hủy hao hụt) hoặc từ chối nghiệm thu.
- **Bảo mật dữ liệu theo vai trò:** `NhanVien` không xem được báo cáo lãi/lỗ, quản trị hệ thống, `GiaVonBinhQuan`, `GiaVonLucBan`, bảng giá đầu ngày và các thao tác hủy chứng từ / duyệt hoàn / xác nhận sao kê của `ChuSoHuu`.

### Toàn bộ 9 phân hệ đã hoàn thiện (`Api` + `GUI`)

| # | Phân hệ | Màn hình / Popup chính (`GUI/Views/`) | Chức năng nổi bật |
|:-:|---|---|---|
| 1 | **Đăng nhập & Kết nối LAN** | `winDangNhap`, `winDoiMatKhau`, `winCauHinhMayChuLan` | Đăng nhập JWT, đổi mật khẩu (có nút hiện/ẩn), đổi địa chỉ máy chủ API & đo độ trễ |
| 2 | **Tổng quan & Thông báo** | `ucTongQuan`, `winThamDinhHoanHang`, Chuông thông báo trên `MainWindow` | KPI ngày theo vai trò, cơ cấu giá trị tồn kho theo giá vốn, nhảy nhanh tới mặt hàng sắp hết / đơn chờ xử lý |
| 3 | **Bán hàng POS** | `ucBanHangPOS`, `winHoaDonThanhToan`, `frmXemTruocHoaDon` | Bán lẻ/sỉ, đa tab hóa đơn, sinh mã QR chuyển khoản & bản in dùng số hóa đơn thật, chuyển giao diện Doanh nghiệp / Tết Việt |
| 4 | **Hàng hóa, Giá & Tồn kho** | `ucHangHoaGia`, `frmThemSuaMatHang`, `frmLichSuGia`, `winQuanLyNhomHang`, `winKiemKeThanhLy` | Quản lý mặt hàng, cập nhật giá ngày trực tiếp trên lưới, xem lịch sử giá, quản lý nhóm hàng, kiểm kê hao hụt, chuyển cua yếu sang mã thanh lý & xem thẻ kho |
| 5 | **Thu mua hải sản** | `ucThuMua`, `frmXemTruocPhieuThuMua` | Lập phiếu thu mua theo NCC, tự gộp SKU trùng, tính giá vốn bình quân, in phiếu & hủy phiếu (Chủ sở hữu) |
| 6 | **Đơn hàng & Nghiệm thu** | `ucDonHang` | Tra cứu hóa đơn, lọc đơn sỉ đang giao & chờ duyệt hoàn, nghiệm thu thực nhận, thẩm định hoàn hàng chi tiết từng dòng, hủy hóa đơn |
| 7 | **Đối tác** | `ucDoiTac`, `frmThemDoiTac` | Quản lý Khách hàng (lẻ/sỉ) và Nhà cung cấp, lọc còn nợ / ngừng hoạt động, xem nhanh công nợ |
| 8 | **Công nợ, Thu/Chi & Sao kê** | `ucCongNoThuChi`, `frmChiTietCongNoKhachHang`, `frmChiTietCongNoNcc` | Gạch nợ 2 chiều KH/NCC, lập & hủy phiếu Thu/Chi, sổ quỹ theo ngày, đối soát sao kê chuyển khoản, tra cứu sổ cái công nợ |
| 9 | **Báo cáo & Quản trị Hệ thống** | `ucBaoCao`, `ucHeThong`, `frmThemSuaTaiKhoan`, `winXacNhanPhucHoi`, `winXemQuyenVaiTro` | Báo cáo Lãi/Lỗ (P&L) & Top bán chạy; quản trị tài khoản; sao lưu/xuất/tải/xóa/phục hồi `.bak` xác thực 2 bước; cấu hình cửa hàng, ngân hàng & mẫu in; Nhật ký hoạt động (Audit Log); kiểm tra kết nối & đối soát toàn vẹn dữ liệu |

---

## 5. Cấu trúc mã nguồn

```text
seafood-digital-manager/
├── seafood-digital-manager.sln      # Solution .NET 8 gom Shared, Api, GUI
├── Database/                        # Bộ script SQL Server 2022 (chạy tuần tự 01 -> 08)
│   ├── 01_tables.sql                # 21 bảng, CHECK/FK/Audit constraints, 2 Filtered Unique Indexes
│   ├── 02_tvp.sql                   # 6 Table-Valued Parameters (phục vụ SP/seed/test)
│   ├── 03_views.sql                 # 8 Views tra cứu, báo cáo P&L, sổ quỹ & tự kiểm toán
│   ├── 04_procedures.sql            # 28 Stored Procedures (phục vụ 07_seed_data & 99_test_logic)
│   ├── 05_triggers.sql              # 14 Triggers chống xóa chứng từ, khóa sao kê & sổ cái append-only
│   ├── 06_roles.sql                 # 2 Database Roles (role_Owner, role_Staff) + phân quyền cột
│   ├── 07_seed_data.sql             # Dữ liệu mẫu cửa hàng cua biển & tài khoản BCrypt (idempotent)
│   ├── 08_indexes.sql               # 25 Nonclustered/Filtered Indexes tối ưu truy vấn & XOR
│   └── 99_test_logic.sql            # Bộ kiểm thử tự động 25 kịch bản nghiệp vụ DB
├── Shared/                          # Seafood.Shared (Class Library .NET 8)
│   └── Contracts/                   # 7 nhóm DTO: Auth, Catalog, Partner, Procurement, Order, InventoryFinance, Common
├── Api/                             # Seafood.Api (ASP.NET Core Web API .NET 8)
│   ├── Common/                      # BusinessException, ClaimsExtensions, UserActiveStatusCache
│   ├── Controllers/                 # 8 Controllers (57 endpoints + GET /health = 58 endpoints)
│   ├── Domain/                      # 9 Business Handlers thuần C# + Dapper
│   ├── Infrastructure/              # DbConnectionFactory, 8 Sql*Service, SystemMaintenanceService
│   ├── Middleware/                  # ApiExceptionMiddleware
│   ├── Services/                    # IServices.cs (9 DI interfaces)
│   ├── Properties/launchSettings.json
│   ├── appsettings.json             # Cấu hình mặc định & Jwt
│   ├── appsettings.Development.json # Cấu hình dev chuẩn (không sửa tay chuỗi kết nối cá nhân)
│   └── Program.cs                   # DI, JWT OnTokenValidated, RateLimiter, Swagger, appsettings.Local.json
└── GUI/                             # Ứng dụng Desktop WPF (.NET 8 Windows)
    ├── Services/                    # ApiClient (JWT Bearer, đọc api-url.txt), SessionContext
    ├── DTO/                         # DTO hiển thị POS & Hàng hóa
    ├── BLL/                         # KhoDuLieuChung, TinhGiaPOSBLL, HangHoaGiaBLL, ThuMuaBLL, VietQRBLL, CauHinhHeThongBLL, NganHangCatalog
    ├── Styles/                      # Colors.xaml (Design System chung), PosThemeDefault.xaml, PosThemeTet.xaml
    ├── Views/                       # 9 màn hình chính, *.Keyboard.cs, *ViewModels.cs & Popups/
    ├── MainWindow.xaml(.cs)         # Khung điều hướng, phân quyền hiển thị, chuông thông báo
    └── App.xaml(.cs)                # Tự khởi động Seafood.Api nội bộ khi chạy localhost
```

---

## 6. Thiết kế Cơ sở dữ liệu & REST API

### Tổng quan CSDL (`QuanLyThuyHaiSan`)
- **21 bảng chuẩn hóa** (collation `Vietnamese_100_CI_AI`, tiền tệ `DECIMAL(18,0)`, khối lượng `DECIMAL(10,3)`):
  - *Danh mục & Quản trị (8):* `NguoiDung`, `KhoBe`, `NhomHang`, `MatHang`, `LichSuBangGia`, `NhaCungCap`, `KhachHang`, `BoDemChungTu`
  - *Thu mua (2):* `PhieuThuMua`, `ChiTietThuMua`
  - *Bán hàng & Nghiệm thu (4):* `HoaDon`, `ChiTietHoaDon`, `XuLyHangHoan`, `LichSuNghiemThu`
  - *Điều chỉnh tồn & Thanh lý (2):* `PhieuDieuChinhTon`, `ChiTietDieuChinhTon`
  - *Dòng tiền & Sổ cái bất biến (4):* `PhieuThu`, `PhieuChi`, `TheKho`, `SoCongNo` (thiết kế XOR đảm bảo mỗi dòng gắn chặt `MaKH` **hoặc** `MaNCC`)
  - *Giám sát hệ thống (1):* `NhatKyHeThong`
- **8 Views nghiệp vụ & kiểm toán:** `vw_MatHang_BanHang`, `vw_CanhBaoTonKho`, `vw_HoaDon_ChoXuLy`, `vw_SoQuyTienMat_Ngay`, `vw_VietQR_ChuaDoiSoat`, `vw_LoiNhuanGop_HoaDon`, `vw_BaoCao_PnL_TheoNgay`, `vw_KiemToan_SoDu`.
- **Tự kiểm toán toàn vẹn:** `vw_KiemToan_SoDu` đối chiếu số dư trên `MatHang`, `KhachHang`, `NhaCungCap` với chuỗi lũy kế của `TheKho` và `SoCongNo` (kỳ vọng luôn trả về **0 dòng lệch**).

### Danh sách REST API Endpoints (58 endpoints)

| Controller | Route gốc | Số endpoint | Chức năng chính |
|---|---|:---:|---|
| `Health` | `GET /health` | 1 | Kiểm tra trạng thái API & kết nối SQL Server |
| `AuthController` | `/api/auth` | 3 | Đăng nhập JWT (có Rate Limit), thông tin phiên (`/me`), đổi mật khẩu |
| `CatalogController` | `/api/catalog` | 14 | Quản lý Kho bể, Nhóm hàng (thêm/sửa/xóa), Mặt hàng (POS/Chủ, thêm/sửa/xóa), cập nhật giá, lịch sử giá, Người dùng |
| `PartnersController` | `/api/partners` | 4 | Tra cứu & lưu Khách hàng (lẻ/sỉ) và Nhà cung cấp |
| `ProcurementController` | `/api/procurement` | 4 | Danh sách, chi tiết, lập và hủy Phiếu thu mua |
| `OrdersController` | `/api/orders` | 8 | Danh sách, đơn chờ xử lý, chi tiết, lập hóa đơn POS/sỉ, nghiệm thu, duyệt hoàn, từ chối nghiệm thu, hủy hóa đơn |
| `InventoryController` | `/api/inventory` | 4 | Cảnh báo tồn thấp, xem thẻ kho, điều chỉnh/kiểm kê tồn kho, chuyển mã thanh lý |
| `FinanceController` | `/api/finance` | 13 | Danh sách & lập Phiếu thu/Phiếu chi, hủy phiếu, sổ quỹ ngày, đối soát chuyển khoản, sổ cái công nợ, lãi gộp, P&L, top bán chạy, kiểm toán số dư |
| `SystemController` | `/api/system` | 7 | Thông tin SQL Server & danh sách `.bak`, sao lưu, phục hồi (xác thực 2 bước), tải/nhập/xóa file backup, nhật ký hoạt động Audit Log |

> Khi chạy ở môi trường `Development`, tài liệu tương tác Swagger UI mở tại **`http://localhost:5200/swagger`**.

---

## 7. Hướng dẫn cài đặt và chạy dự án

### Yêu cầu môi trường
- **Windows (khuyến nghị để chạy đủ `Api` + `GUI`):**
  - [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) và **Visual Studio 2022** (workload *.NET desktop development* + *ASP.NET and web development*).
  - **SQL Server 2019/2022** (Express hoặc Developer) + **SSMS** (hoặc `sqlcmd`).
- **macOS / Linux (phát triển & kiểm thử `Database` + `Shared` + `Api`):**
  - `.NET 8 SDK` + **Docker Desktop** (chạy container `mcr.microsoft.com/mssql/server:2022-latest`).

---

### Bước 1: Khởi tạo Cơ sở dữ liệu `QuanLyThuyHaiSan`

#### Trên Windows — Cách A: PowerShell tự động (khuyên dùng)
Mở PowerShell tại thư mục gốc dự án (thay `.\SQLEXPRESS` bằng tên SQL Server instance trên máy bạn, ví dụ `localhost` hoặc `TENMAY\MSSQLSERVER01`):

```powershell
$server = ".\SQLEXPRESS"
1..8 | ForEach-Object {
    $file = Get-ChildItem "Database\0$($_)_*.sql"
    Write-Host "Running $($file.Name)..." -ForegroundColor Cyan
    sqlcmd -S $server -E -C -b -I -f 65001 -i $file.FullName
}
```

> **Quan trọng trên Windows:** Luôn giữ đủ cờ **`-f 65001 -I -b`** khi chạy `sqlcmd`:
> - `-f 65001`: ép đọc file `.sql` theo bảng mã **UTF-8** (tránh lỗi vỡ dấu tiếng Việt như `Quản trị viên` → `Quáº£n trá»‹ viÃªn`).
> - `-I`: bật `QUOTED_IDENTIFIER ON` (bắt buộc cho các Filtered Index).
> - `-b`: dừng ngay nếu gặp lỗi SQL.
> *(Nếu dùng tài khoản SQL `sa`, thay `-E` bằng `-U sa -P <MatKhauCuaBan>`.)*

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
    -S localhost -U sa -P 'SeafoodDb2026!' -C -b -I -i /dev/stdin < "$f"
done
```

---

### Bước 2: Cấu hình chuỗi kết nối SQL Server cá nhân (`appsettings.Local.json`)

Để tránh xung đột Git khi mỗi thành viên dùng tên SQL Server khác nhau, **không sửa trực tiếp `Api/appsettings.Development.json`**. Thay vào đó, tạo file mới **`Api/appsettings.Local.json`** (đã được `.gitignore` bỏ qua và được `Api/Program.cs` tự động nạp ghi đè sau cùng):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.\\SQLEXPRESS;Database=QuanLyThuyHaiSan;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```
*(Nếu dùng SQL Server bản mặc định trên máy cài `localhost` thì có thể bỏ qua bước này vì mặc định đã trỏ `Server=localhost`.)*

---

### Bước 3: Chạy dự án

#### Chạy trong Visual Studio 2022 (Windows)
- **Cách nhanh:** Đặt `GUI` làm Startup Project và nhấn **F5** — `GUI` sẽ tự kiểm tra cổng `5200` và tự khởi chạy `Seafood.Api` ở nền (và tự đóng `Api` khi tắt `GUI`).
- **Cách debug đồng thời cả `Api` + `GUI`:** Chuột phải vào **Solution `'seafood-digital-manager'`** → **Configure Startup Projects...** → chọn **Multiple startup projects** (`Api`: Start, `GUI`: Start, `Shared`: None) → nhấn **F5**.
  - Swagger UI mở tại `http://localhost:5200/swagger`.
  - Cửa sổ **Đăng nhập** WPF mặc định kết nối `http://localhost:5200`.

#### Chạy qua mạng LAN (1 máy chủ chạy `Api` + nhiều máy POS chạy `GUI`)
- Trên máy chủ chạy `Api`:
  ```bash
  dotnet run --project Api/Api.csproj --launch-profile lan
  ```
  *(Lắng nghe `http://0.0.0.0:5200`; nhớ mở tường lửa cổng TCP `5200` trên máy chủ.)*
- Trên máy trạm POS, trỏ `GUI` tới IP máy chủ bằng 1 trong 3 cách:
  1. Bấm **Đổi máy chủ** ngay trên màn hình đăng nhập (hoặc **Hệ thống → Kết nối → Cấu hình LAN**) và nhập `http://<IP-may-chu>:5200`.
  2. Đặt file `api-url.txt` chứa `http://<IP-may-chu>:5200` cùng thư mục với `GUI.exe`.
  3. Đặt biến môi trường `SEAFOOD_API_URL=http://<IP-may-chu>:5200`.

---

## 8. Tài khoản dùng thử

Dữ liệu mẫu trong `Database/07_seed_data.sql` tạo sẵn 4 tài khoản với mật khẩu băm `BCrypt` (cost 11):

| Vai trò | Tên đăng nhập | Mật khẩu | Trạng thái & Phạm vi quyền |
|---|---|---|---|
| **Chủ sở hữu** (`ChuSoHuu`) | `admin` | `Admin@123` | Toàn quyền: xem giá vốn, sửa bảng giá ngày, duyệt/từ chối hoàn hàng, hủy chứng từ, báo cáo P&L & quản trị hệ thống |
| **Nhân viên bán hàng** (`NhanVien`) | `nv_banhang1` | `Staff@123` | Bán hàng POS, thu mua, nghiệm thu đơn sỉ, thu/chi công nợ; bị ẩn giá vốn, báo cáo & hệ thống |
| **Nhân viên thu mua** (`NhanVien`) | `nv_thumua1` | `Staff@123` | Quyền nhân viên tương tự `nv_banhang1` |
| **Nhân viên đã nghỉ** (`NhanVien`) | `nv_nghiviec` | *(bị khóa)* | `TrangThai = 0` — dùng để kiểm thử chặn đăng nhập & chặn giao dịch |

---

## 9. Kiểm thử & Xác minh

### Kiểm thử logic CSDL (25 test cases tự động)
File `Database/99_test_logic.sql` kiểm chứng 25 kịch bản nghiệp vụ ở tầng DB (giá vốn bình quân, Maker–Checker 3 hướng xử lý hàng hoàn, hủy phiếu, đối soát chuyển khoản, 14 Trigger bất biến, phân quyền cột `role_Staff` và tự kiểm toán `vw_KiemToan_SoDu = 0`):

```powershell
# Windows (PowerShell)
sqlcmd -S .\SQLEXPRESS -E -C -b -I -f 65001 -i Database\99_test_logic.sql
```
```bash
# macOS / Linux (Docker)
docker exec -i seafood-sqlserver /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P 'SeafoodDb2026!' -C -b -I -i /dev/stdin < Database/99_test_logic.sql
```

### Kiểm tra biên dịch toàn bộ Solution
```bash
# Trên Windows
dotnet build seafood-digital-manager.sln

# Trên macOS / Linux (xác minh biên dịch cả WPF XAML bằng Windows targeting)
dotnet build seafood-digital-manager.sln -p:EnableWindowsTargeting=true
```

---

## 10. Quy ước phát triển & Định hướng mở rộng

### Quy ước Git của nhóm
- Không push trực tiếp lên `main`; mọi tính năng/sửa lỗi đều tách nhánh mới từ `main` (`feature/...`, `fix/...`, `chore/...`, `docs/...`) và gộp qua **Pull Request**.
- Không commit `bin/`, `obj/`, `.vs/`, `.DS_Store` hay file cấu hình máy cá nhân `Api/appsettings.Local.json`.
- Mọi thay đổi schema CSDL phải chạy sạch từ `01_tables.sql` → `08_indexes.sql` với `-f 65001 -I -b` và đảm bảo `vw_KiemToan_SoDu` trả về **0 dòng bất thường**.

### Định hướng mở rộng tiếp theo
- [ ] Bổ sung project kiểm thử tự động `Tests/` (xUnit integration tests phủ toàn bộ tầng `Api/Domain/`).
- [ ] Tích hợp **SignalR** đồng bộ bảng giá đầu ngày và trạng thái duyệt hoàn hàng theo thời gian thực giữa máy Chủ và các máy trạm POS.
- [ ] Kết nối cổng cân điện tử RS-232/USB đọc trực tiếp số kg vào màn hình POS và Thu mua.
- [ ] Mở rộng kênh Web đặt hàng online dùng chung Backend `Seafood.Api`.

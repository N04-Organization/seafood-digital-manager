using Seafood.Shared.Contracts;

namespace Seafood.Api.Services;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task ChangePasswordAsync(int maND, string username, ChangePasswordRequest request, CancellationToken ct = default);
    Task<bool> IsUserActiveAsync(int maND, CancellationToken ct = default);
}

public interface ICatalogService
{
    Task<IReadOnlyList<KhoBeDto>> GetKhoBeAsync(CancellationToken ct = default);
    Task<int> SaveKhoBeAsync(int maChuSoHuu, SaveKhoBeRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<NhomHangDto>> GetNhomHangAsync(CancellationToken ct = default);
    Task<int> SaveNhomHangAsync(int maChuSoHuu, SaveNhomHangRequest request, CancellationToken ct = default);
    Task DeleteNhomHangAsync(int maChuSoHuu, int maNhom, CancellationToken ct = default);

    Task<IReadOnlyList<MatHangPosDto>> GetMatHangPosAsync(string? keyword, int? maNhom, CancellationToken ct = default);
    Task<IReadOnlyList<MatHangAdminDto>> GetMatHangAdminAsync(string? keyword, int? maNhom, bool? trangThai, CancellationToken ct = default);
    Task<int> CreateMatHangAsync(int maChuSoHuu, CreateMatHangRequest request, CancellationToken ct = default);
    Task UpdateMatHangAsync(int maChuSoHuu, int maMH, UpdateMatHangRequest request, CancellationToken ct = default);
    Task<DeleteMatHangResponse> DeleteMatHangAsync(int maChuSoHuu, int maMH, CancellationToken ct = default);
    Task UpdatePriceAsync(int maChuSoHuu, int maMH, UpdatePriceRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<LichSuBangGiaDto>> GetLichSuBangGiaAsync(int maMH, CancellationToken ct = default);

    Task<IReadOnlyList<NguoiDungDto>> GetNguoiDungAsync(CancellationToken ct = default);
    Task<int> SaveNguoiDungAsync(int maChuSoHuu, SaveNguoiDungRequest request, CancellationToken ct = default);
}

public interface IPartnerService
{
    Task<IReadOnlyList<KhachHangDto>> GetKhachHangAsync(string? loai, string? keyword, bool onlyActive, CancellationToken ct = default);
    Task<int> SaveKhachHangStaffAsync(SaveKhachHangRequest request, CancellationToken ct = default);
    Task<int> SaveKhachHangOwnerAsync(int maChuSoHuu, SaveKhachHangRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<NhaCungCapDto>> GetNhaCungCapAsync(string? keyword, bool onlyActive, CancellationToken ct = default);
    Task<int> SaveNhaCungCapAsync(SaveNhaCungCapRequest request, CancellationToken ct = default);
}

public interface IProcurementService
{
    Task<IReadOnlyList<PhieuThuMuaSummaryDto>> GetListAsync(DateTime? fromDate, DateTime? toDate, int? maNCC, CancellationToken ct = default);
    Task<PhieuThuMuaDetailDto?> GetDetailAsync(long maPTM, CancellationToken ct = default);
    Task<CreatedVoucherResponse> CreateAsync(int maNV, CreatePhieuThuMuaRequest request, CancellationToken ct = default);
    Task CancelAsync(int maChuSoHuu, long maPTM, CancelVoucherRequest request, CancellationToken ct = default);
}

public interface IOrderService
{
    Task<IReadOnlyList<HoaDonChoXuLyDto>> GetPendingQueueAsync(CancellationToken ct = default);
    Task<IReadOnlyList<HoaDonSummaryDto>> GetListAsync(DateTime? fromDate, DateTime? toDate, int? maKH, byte? trangThai, CancellationToken ct = default);
    Task<HoaDonDetailDto?> GetDetailAsync(long maHD, bool includeCostPrice, CancellationToken ct = default);
    Task<CreatedVoucherResponse> CreateAsync(int maNV, CreateHoaDonRequest request, CancellationToken ct = default);
    Task InspectWholesaleAsync(int maNV, long maHD, NghiemThuRequest request, CancellationToken ct = default);
    Task ApproveReturnAsync(int maChuSoHuu, long maHD, DuyetHoanHangRequest request, CancellationToken ct = default);
    Task RejectInspectionAsync(int maChuSoHuu, long maHD, TuChoiNghiemThuRequest request, CancellationToken ct = default);
    Task CancelAsync(int maChuSoHuu, long maHD, CancelVoucherRequest request, CancellationToken ct = default);
}

public interface IInventoryService
{
    Task<IReadOnlyList<CanhBaoTonKhoDto>> GetLowStockAlertsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<TheKhoDto>> GetStockLedgerAsync(int? maMH, int top, CancellationToken ct = default);
    Task<string> AdjustStockAsync(int maChuSoHuu, DieuChinhTonRequest request, CancellationToken ct = default);
    Task<string> TransferToLiquidationAsync(int maChuSoHuu, ChuyenMaThanhLyRequest request, CancellationToken ct = default);
}

public interface IFinanceService
{
    Task<CreatedVoucherResponse> CollectCustomerDebtAsync(int maNV, LapPhieuThuNoRequest request, CancellationToken ct = default);
    Task<CreatedVoucherResponse> PaySupplierDebtAsync(int maNV, LapPhieuChiTraNoRequest request, CancellationToken ct = default);
    Task CancelCashVoucherAsync(int maChuSoHuu, HuyPhieuThuChiRequest request, CancellationToken ct = default);
    Task ConfirmVietQrStatementAsync(int maChuSoHuu, long maPT, CancellationToken ct = default);

    Task<IReadOnlyList<SoQuyNgayDto>> GetDailyCashbookAsync(DateTime? fromDate, DateTime? toDate, CancellationToken ct = default);
    Task<IReadOnlyList<PhieuThuDto>> GetReceiptsAsync(DateTime? fromDate, DateTime? toDate, int? maKH, byte? trangThai, CancellationToken ct = default);
    Task<IReadOnlyList<PhieuChiDto>> GetPaymentsAsync(DateTime? fromDate, DateTime? toDate, int? maNCC, byte? trangThai, CancellationToken ct = default);
    Task<IReadOnlyList<VietQRChuaDoiSoatDto>> GetUnreconciledVietQrAsync(CancellationToken ct = default);
    Task<IReadOnlyList<SoCongNoDto>> GetDebtLedgerAsync(int? maKH, int? maNCC, int top, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken ct = default);
    Task<IReadOnlyList<LoiNhuanGopHoaDonDto>> GetGrossProfitByOrderAsync(DateTime? fromDate, DateTime? toDate, CancellationToken ct = default);
    Task<IReadOnlyList<BaoCaoPnLNgayDto>> GetDailyPnLAsync(DateTime? fromDate, DateTime? toDate, CancellationToken ct = default);
    Task<IReadOnlyList<TopMatHangBanChayDto>> GetTopProductsReportAsync(DateTime? fromDate, DateTime? toDate, int top, CancellationToken ct = default);
    Task<IReadOnlyList<KiemToanSoDuDto>> GetBalanceAuditAsync(CancellationToken ct = default);
}

public interface IAuditLogService
{
    Task WriteAsync(
        int? maND,
        string? tenDangNhap,
        string? hoTen,
        string phanHe,
        string hanhDong,
        string? doiTuong,
        string moTa,
        string mucDo = AuditLevels.Info,
        CancellationToken ct = default);

    Task<IReadOnlyList<AuditLogDto>> QueryAsync(
        DateTime? fromDate,
        DateTime? toDate,
        string? phanHe,
        string? mucDo,
        string? keyword,
        int top = 200,
        CancellationToken ct = default);
}

public interface ISystemMaintenanceService
{
    Task<SystemInfoDto> GetSystemInfoAsync(CancellationToken ct = default);
    Task<BackupDatabaseResponse> BackupDatabaseAsync(int maChuSoHuu, string username, BackupDatabaseRequest request, CancellationToken ct = default);
    Task RestoreDatabaseAsync(int maChuSoHuu, string username, RestoreDatabaseRequest request, CancellationToken ct = default);
    Task<(Stream FileStream, string FileName)> OpenBackupForDownloadAsync(string fileName, CancellationToken ct = default);
    Task<BackupFileDto> UploadBackupAsync(int maChuSoHuu, string username, string fileName, Stream content, CancellationToken ct = default);
    Task DeleteBackupAsync(int maChuSoHuu, string username, string fileName, CancellationToken ct = default);
}

using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Seafood.Shared.Contracts;

namespace GUI.Services;

public sealed class ApiRequestException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }
    public int? SqlErrorNumber { get; }

    public ApiRequestException(int statusCode, string errorCode, string message, int? sqlErrorNumber = null)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        SqlErrorNumber = sqlErrorNumber;
    }
}

public sealed class ApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly Lazy<ApiClient> LazyInstance = new(() => new ApiClient(ResolveBaseUrl()));
    public static ApiClient Instance => LazyInstance.Value;

    private readonly HttpClient _http;
    public string BaseUrl { get; }

    public ApiClient(string baseUrl)
    {
        BaseUrl = baseUrl.TrimEnd('/');
        _http = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl + "/"),
            Timeout = TimeSpan.FromSeconds(20)
        };
    }

    private static string ResolveBaseUrl()
    {
        string? envUrl = Environment.GetEnvironmentVariable("SEAFOOD_API_URL");
        if (!string.IsNullOrWhiteSpace(envUrl))
        {
            return envUrl.Trim();
        }

        string cfgPath = Path.Combine(AppContext.BaseDirectory, "api-url.txt");
        if (File.Exists(cfgPath))
        {
            string fileUrl = File.ReadAllText(cfgPath).Trim();
            if (!string.IsNullOrWhiteSpace(fileUrl))
            {
                return fileUrl;
            }
        }

        return "http://localhost:5200";
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativeUrl, object? body = null)
    {
        HttpRequestMessage req = new(method, relativeUrl);
        if (!string.IsNullOrWhiteSpace(SessionContext.AccessToken))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", SessionContext.AccessToken);
        }

        if (body is not null)
        {
            req.Content = JsonContent.Create(body, options: JsonOptions);
        }

        return req;
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string url, object? body = null, CancellationToken ct = default)
    {
        using HttpRequestMessage req = CreateRequest(method, url, body);
        using HttpResponseMessage resp = await ExecuteWithNetworkGuardAsync(req, ct);
        await EnsureSuccessAsync(resp, ct);

        T? result = await resp.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
        return result ?? throw new ApiRequestException((int)resp.StatusCode, "EMPTY_RESPONSE", "Máy chủ trả về dữ liệu trống.");
    }

    private async Task SendNoContentAsync(HttpMethod method, string url, object? body = null, CancellationToken ct = default)
    {
        using HttpRequestMessage req = CreateRequest(method, url, body);
        using HttpResponseMessage resp = await ExecuteWithNetworkGuardAsync(req, ct);
        await EnsureSuccessAsync(resp, ct);
    }

    private async Task<HttpResponseMessage> ExecuteWithNetworkGuardAsync(HttpRequestMessage req, CancellationToken ct)
    {
        try
        {
            return await _http.SendAsync(req, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiRequestException(0, "NETWORK_ERROR",
                $"Không thể kết nối tới máy chủ API ({BaseUrl}). Vui lòng kiểm tra Seafood.Api đã chạy chưa.\nChi tiết: {ex.Message}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ApiRequestException(0, "TIMEOUT", $"Kết nối tới máy chủ API ({BaseUrl}) bị quá thời gian chờ.");
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        if (resp.IsSuccessStatusCode)
        {
            return;
        }

        string raw = await resp.Content.ReadAsStringAsync(ct);
        try
        {
            ApiErrorResponse? err = JsonSerializer.Deserialize<ApiErrorResponse>(raw, JsonOptions);
            if (err is not null && !string.IsNullOrWhiteSpace(err.Message))
            {
                throw new ApiRequestException((int)resp.StatusCode, err.Code, err.Message, err.SqlErrorNumber);
            }
        }
        catch (JsonException)
        {
            // Bỏ qua nếu server không trả JSON chuẩn
        }

        string fallback = (int)resp.StatusCode switch
        {
            401 => "Phiên đăng nhập đã hết hạn hoặc chưa đăng nhập.",
            403 => "Tài khoản của bạn không có quyền thực hiện thao tác này.",
            404 => "Không tìm thấy dữ liệu yêu cầu trên máy chủ.",
            _ => $"Lỗi máy chủ ({(int)resp.StatusCode}): {raw}"
        };
        throw new ApiRequestException((int)resp.StatusCode, $"HTTP_{(int)resp.StatusCode}", fallback);
    }

    // ==================== 1. AUTH ====================
    public Task<LoginResponse> LoginAsync(string tenDangNhap, string matKhau, CancellationToken ct = default)
        => SendAsync<LoginResponse>(HttpMethod.Post, "api/auth/login", new LoginRequest(tenDangNhap, matKhau), ct);

    public Task ChangePasswordAsync(string? matKhauHienTai, string matKhauMoi, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, "api/auth/change-password", new ChangePasswordRequest(matKhauHienTai, matKhauMoi), ct);

    // ==================== 2. CATALOG ====================
    public Task<List<KhoBeDto>> GetTanksAsync(CancellationToken ct = default)
        => SendAsync<List<KhoBeDto>>(HttpMethod.Get, "api/catalog/tanks", ct: ct);

    public Task<CreatedIdResponse> SaveTankAsync(SaveKhoBeRequest req, CancellationToken ct = default)
        => SendAsync<CreatedIdResponse>(HttpMethod.Post, "api/catalog/tanks", req, ct);

    public Task<List<NhomHangDto>> GetCategoriesAsync(CancellationToken ct = default)
        => SendAsync<List<NhomHangDto>>(HttpMethod.Get, "api/catalog/categories", ct: ct);

    public Task<CreatedIdResponse> SaveCategoryAsync(SaveNhomHangRequest req, CancellationToken ct = default)
        => SendAsync<CreatedIdResponse>(HttpMethod.Post, "api/catalog/categories", req, ct);

    public Task<List<MatHangPosDto>> GetPosProductsAsync(CancellationToken ct = default)
        => SendAsync<List<MatHangPosDto>>(HttpMethod.Get, "api/catalog/products/pos", ct: ct);

    public Task<List<MatHangAdminDto>> GetAdminProductsAsync(CancellationToken ct = default)
        => SendAsync<List<MatHangAdminDto>>(HttpMethod.Get, "api/catalog/products", ct: ct);

    public Task<CreatedIdResponse> CreateProductAsync(CreateMatHangRequest req, CancellationToken ct = default)
        => SendAsync<CreatedIdResponse>(HttpMethod.Post, "api/catalog/products", req, ct);

    public Task UpdateProductAsync(int maMH, UpdateMatHangRequest req, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Put, $"api/catalog/products/{maMH}", req, ct);

    public Task UpdatePriceAsync(int maMH, UpdatePriceRequest req, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Put, $"api/catalog/products/{maMH}/price", req, ct);

    public Task<List<LichSuBangGiaDto>> GetPriceHistoryAsync(int maMH, CancellationToken ct = default)
        => SendAsync<List<LichSuBangGiaDto>>(HttpMethod.Get, $"api/catalog/products/{maMH}/price-history", ct: ct);

    public Task<List<NguoiDungDto>> GetUsersAsync(CancellationToken ct = default)
        => SendAsync<List<NguoiDungDto>>(HttpMethod.Get, "api/catalog/users", ct: ct);

    public Task<CreatedIdResponse> SaveUserAsync(SaveNguoiDungRequest req, CancellationToken ct = default)
        => SendAsync<CreatedIdResponse>(HttpMethod.Post, "api/catalog/users", req, ct);

    // ==================== 3. PARTNERS ====================
    public Task<List<KhachHangDto>> GetCustomersAsync(string? loai = null, bool onlyActive = true, CancellationToken ct = default)
    {
        string query = $"api/partners/customers?onlyActive={onlyActive.ToString().ToLowerInvariant()}";
        if (!string.IsNullOrWhiteSpace(loai))
            query += $"&loai={Uri.EscapeDataString(loai)}";
        return SendAsync<List<KhachHangDto>>(HttpMethod.Get, query, ct: ct);
    }

    public Task<CreatedIdResponse> SaveCustomerAsync(SaveKhachHangRequest req, CancellationToken ct = default)
        => SendAsync<CreatedIdResponse>(HttpMethod.Post, "api/partners/customers", req, ct);

    public Task<List<NhaCungCapDto>> GetSuppliersAsync(bool onlyActive = true, CancellationToken ct = default)
        => SendAsync<List<NhaCungCapDto>>(HttpMethod.Get, $"api/partners/suppliers?onlyActive={onlyActive.ToString().ToLowerInvariant()}", ct: ct);

    public Task<CreatedIdResponse> SaveSupplierAsync(SaveNhaCungCapRequest req, CancellationToken ct = default)
        => SendAsync<CreatedIdResponse>(HttpMethod.Post, "api/partners/suppliers", req, ct);

    // ==================== 4. PROCUREMENT ====================
    public Task<List<PhieuThuMuaSummaryDto>> GetProcurementsAsync(CancellationToken ct = default)
        => SendAsync<List<PhieuThuMuaSummaryDto>>(HttpMethod.Get, "api/procurement", ct: ct);

    public Task<PhieuThuMuaDetailDto> GetProcurementDetailAsync(long maPTM, CancellationToken ct = default)
        => SendAsync<PhieuThuMuaDetailDto>(HttpMethod.Get, $"api/procurement/{maPTM}", ct: ct);

    public Task<CreatedVoucherResponse> CreateProcurementAsync(CreatePhieuThuMuaRequest req, CancellationToken ct = default)
        => SendAsync<CreatedVoucherResponse>(HttpMethod.Post, "api/procurement", req, ct);

    public Task CancelProcurementAsync(long maPTM, string lyDoHuy, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, $"api/procurement/{maPTM}/cancel", new CancelVoucherRequest(lyDoHuy), ct);

    // ==================== 5. ORDERS ====================
    public Task<List<HoaDonChoXuLyDto>> GetPendingOrdersAsync(CancellationToken ct = default)
        => SendAsync<List<HoaDonChoXuLyDto>>(HttpMethod.Get, "api/orders/pending", ct: ct);

    public Task<List<HoaDonSummaryDto>> GetOrdersAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken ct = default)
    {
        List<string> q = new();
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        string url = q.Count == 0 ? "api/orders" : "api/orders?" + string.Join("&", q);
        return SendAsync<List<HoaDonSummaryDto>>(HttpMethod.Get, url, ct: ct);
    }

    public Task<HoaDonDetailDto> GetOrderDetailAsync(long maHD, CancellationToken ct = default)
        => SendAsync<HoaDonDetailDto>(HttpMethod.Get, $"api/orders/{maHD}", ct: ct);

    public Task<CreatedVoucherResponse> CreateOrderAsync(CreateHoaDonRequest req, CancellationToken ct = default)
        => SendAsync<CreatedVoucherResponse>(HttpMethod.Post, "api/orders", req, ct);

    public Task InspectOrderAsync(long maHD, NghiemThuRequest req, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, $"api/orders/{maHD}/inspect", req, ct);

    public Task ApproveReturnAsync(long maHD, DuyetHoanHangRequest req, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, $"api/orders/{maHD}/approve-return", req, ct);

    public Task RejectInspectionAsync(long maHD, string lyDoTuChoi, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, $"api/orders/{maHD}/reject-inspection", new TuChoiNghiemThuRequest(lyDoTuChoi), ct);

    public Task CancelOrderAsync(long maHD, string lyDoHuy, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, $"api/orders/{maHD}/cancel", new CancelVoucherRequest(lyDoHuy), ct);

    // ==================== 6. INVENTORY ====================
    public Task<List<CanhBaoTonKhoDto>> GetLowStockAlertsAsync(CancellationToken ct = default)
        => SendAsync<List<CanhBaoTonKhoDto>>(HttpMethod.Get, "api/inventory/low-stock", ct: ct);

    public Task<List<TheKhoDto>> GetStockLedgerAsync(int? maMH = null, int top = 100, CancellationToken ct = default)
        => SendAsync<List<TheKhoDto>>(HttpMethod.Get, maMH.HasValue ? $"api/inventory/ledger?maMH={maMH}&top={top}" : $"api/inventory/ledger?top={top}", ct: ct);

    public Task<VoucherNumberResponse> AdjustStockAsync(DieuChinhTonRequest req, CancellationToken ct = default)
        => SendAsync<VoucherNumberResponse>(HttpMethod.Post, "api/inventory/adjust", req, ct);

    public Task<VoucherNumberResponse> TransferLiquidationAsync(ChuyenMaThanhLyRequest req, CancellationToken ct = default)
        => SendAsync<VoucherNumberResponse>(HttpMethod.Post, "api/inventory/transfer-liquidation", req, ct);

    // ==================== 7. FINANCE & REPORTS ====================
    public Task<List<PhieuThuDto>> GetReceiptsAsync(DateTime? fromDate = null, DateTime? toDate = null, int? maKH = null, byte? trangThai = null, CancellationToken ct = default)
    {
        List<string> q = new();
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        if (maKH.HasValue) q.Add($"maKH={maKH.Value}");
        if (trangThai.HasValue) q.Add($"trangThai={trangThai.Value}");
        string url = q.Count == 0 ? "api/finance/receipts" : "api/finance/receipts?" + string.Join("&", q);
        return SendAsync<List<PhieuThuDto>>(HttpMethod.Get, url, ct: ct);
    }

    public Task<CreatedVoucherResponse> CollectDebtAsync(LapPhieuThuNoRequest req, CancellationToken ct = default)
        => SendAsync<CreatedVoucherResponse>(HttpMethod.Post, "api/finance/receipts", req, ct);

    public Task<List<PhieuChiDto>> GetPaymentsAsync(DateTime? fromDate = null, DateTime? toDate = null, int? maNCC = null, byte? trangThai = null, CancellationToken ct = default)
    {
        List<string> q = new();
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        if (maNCC.HasValue) q.Add($"maNCC={maNCC.Value}");
        if (trangThai.HasValue) q.Add($"trangThai={trangThai.Value}");
        string url = q.Count == 0 ? "api/finance/payments" : "api/finance/payments?" + string.Join("&", q);
        return SendAsync<List<PhieuChiDto>>(HttpMethod.Get, url, ct: ct);
    }

    public Task<CreatedVoucherResponse> PayDebtAsync(LapPhieuChiTraNoRequest req, CancellationToken ct = default)
        => SendAsync<CreatedVoucherResponse>(HttpMethod.Post, "api/finance/payments", req, ct);

    public Task CancelCashVoucherAsync(HuyPhieuThuChiRequest req, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, "api/finance/vouchers/cancel", req, ct);

    public Task<List<SoQuyNgayDto>> GetCashbookAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken ct = default)
    {
        List<string> q = new();
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        string url = q.Count == 0 ? "api/finance/cashbook" : "api/finance/cashbook?" + string.Join("&", q);
        return SendAsync<List<SoQuyNgayDto>>(HttpMethod.Get, url, ct: ct);
    }

    public Task<List<VietQRChuaDoiSoatDto>> GetUnreconciledVietQrAsync(CancellationToken ct = default)
        => SendAsync<List<VietQRChuaDoiSoatDto>>(HttpMethod.Get, "api/finance/vietqr/unreconciled", ct: ct);

    public Task ConfirmVietQrAsync(long maPT, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, $"api/finance/vietqr/{maPT}/confirm", ct: ct);

    public Task<List<SoCongNoDto>> GetDebtLedgerAsync(int? maKH = null, int? maNCC = null, int top = 200, CancellationToken ct = default)
    {
        List<string> q = new() { $"top={top}" };
        if (maKH.HasValue) q.Add($"maKH={maKH.Value}");
        if (maNCC.HasValue) q.Add($"maNCC={maNCC.Value}");
        return SendAsync<List<SoCongNoDto>>(HttpMethod.Get, "api/finance/debt-ledger?" + string.Join("&", q), ct: ct);
    }

    public Task<List<LoiNhuanGopHoaDonDto>> GetGrossProfitAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken ct = default)
    {
        List<string> q = new();
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        string url = q.Count == 0 ? "api/finance/reports/gross-profit" : "api/finance/reports/gross-profit?" + string.Join("&", q);
        return SendAsync<List<LoiNhuanGopHoaDonDto>>(HttpMethod.Get, url, ct: ct);
    }

    public Task<List<BaoCaoPnLNgayDto>> GetDailyPnLAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken ct = default)
    {
        List<string> q = new();
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        string url = q.Count == 0 ? "api/finance/reports/pnl" : "api/finance/reports/pnl?" + string.Join("&", q);
        return SendAsync<List<BaoCaoPnLNgayDto>>(HttpMethod.Get, url, ct: ct);
    }

    public Task<List<TopMatHangBanChayDto>> GetTopProductsReportAsync(DateTime? fromDate = null, DateTime? toDate = null, int top = 20, CancellationToken ct = default)
    {
        List<string> q = new() { $"top={top}" };
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        return SendAsync<List<TopMatHangBanChayDto>>(HttpMethod.Get, "api/finance/reports/top-products?" + string.Join("&", q), ct: ct);
    }

    public Task<List<KiemToanSoDuDto>> GetBalanceAuditAsync(CancellationToken ct = default)
        => SendAsync<List<KiemToanSoDuDto>>(HttpMethod.Get, "api/finance/audit", ct: ct);

    // ==================== 8. SYSTEM MAINTENANCE ====================
    public async Task<bool> CheckHealthAsync(CancellationToken ct = default)
    {
        try
        {
            using HttpRequestMessage req = CreateRequest(HttpMethod.Get, "health");
            using HttpResponseMessage resp = await ExecuteWithNetworkGuardAsync(req, ct);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public Task<SystemInfoDto> GetSystemInfoAsync(CancellationToken ct = default)
        => SendAsync<SystemInfoDto>(HttpMethod.Get, "api/system/info", ct: ct);

    public Task<BackupDatabaseResponse> BackupDatabaseAsync(string? fileName = null, CancellationToken ct = default)
        => SendAsync<BackupDatabaseResponse>(HttpMethod.Post, "api/system/backup", new BackupDatabaseRequest(fileName), ct);

    public Task RestoreDatabaseAsync(string filePath, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, "api/system/restore", new RestoreDatabaseRequest(filePath), ct);
}

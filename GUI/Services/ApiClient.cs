using System.Diagnostics;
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

    private static readonly string UserApiUrlConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SeafoodDigitalManager",
        "api-url.txt");

    private HttpClient _http;
    public string BaseUrl { get; private set; }

    public event EventHandler<string>? BaseUrlChanged;

    public ApiClient(string baseUrl)
    {
        BaseUrl = NormalizeBaseUrl(baseUrl);
        _http = CreateHttpClient(BaseUrl);
    }

    public void CapNhatBaseUrl(string newBaseUrl, bool luuVaoCauHinh = true)
    {
        string normalized = NormalizeBaseUrl(newBaseUrl);
        if (!Uri.TryCreate(normalized, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Địa chỉ máy chủ API phải bắt đầu bằng http:// hoặc https:// (ví dụ: http://192.168.1.10:5200).");
        }

        HttpClient oldClient = _http;
        BaseUrl = normalized;
        _http = CreateHttpClient(BaseUrl);
        oldClient.Dispose();

        if (luuVaoCauHinh)
        {
            string? dir = Path.GetDirectoryName(UserApiUrlConfigPath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(UserApiUrlConfigPath, BaseUrl);
        }

        BaseUrlChanged?.Invoke(this, BaseUrl);
    }

    private static HttpClient CreateHttpClient(string baseUrl) => new()
    {
        BaseAddress = new Uri(baseUrl + "/"),
        Timeout = TimeSpan.FromSeconds(25)
    };

    private static string NormalizeBaseUrl(string url) => url.Trim().TrimEnd('/');

    private static string ResolveBaseUrl()
    {
        string? envUrl = Environment.GetEnvironmentVariable("SEAFOOD_API_URL");
        if (!string.IsNullOrWhiteSpace(envUrl))
        {
            return envUrl.Trim();
        }

        if (File.Exists(UserApiUrlConfigPath))
        {
            string savedUrl = File.ReadAllText(UserApiUrlConfigPath).Trim();
            if (!string.IsNullOrWhiteSpace(savedUrl))
            {
                return savedUrl;
            }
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

    public Task DeleteCategoryAsync(int maNhom, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Delete, $"api/catalog/categories/{maNhom}", ct: ct);

    public Task<List<MatHangPosDto>> GetPosProductsAsync(CancellationToken ct = default)
        => SendAsync<List<MatHangPosDto>>(HttpMethod.Get, "api/catalog/products/pos", ct: ct);

    public Task<List<MatHangAdminDto>> GetAdminProductsAsync(CancellationToken ct = default)
        => SendAsync<List<MatHangAdminDto>>(HttpMethod.Get, "api/catalog/products", ct: ct);

    public Task<CreatedIdResponse> CreateProductAsync(CreateMatHangRequest req, CancellationToken ct = default)
        => SendAsync<CreatedIdResponse>(HttpMethod.Post, "api/catalog/products", req, ct);

    public Task UpdateProductAsync(int maMH, UpdateMatHangRequest req, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Put, $"api/catalog/products/{maMH}", req, ct);

    public Task<DeleteMatHangResponse> DeleteProductAsync(int maMH, CancellationToken ct = default)
        => SendAsync<DeleteMatHangResponse>(HttpMethod.Delete, $"api/catalog/products/{maMH}", ct: ct);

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

    public Task<List<HoaDonSummaryDto>> GetOrdersAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken ct = default, int? maKH = null)
    {
        List<string> q = new();
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        if (maKH.HasValue) q.Add($"maKH={maKH.Value}");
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

    public Task<List<SoCongNoDto>> GetDebtLedgerAsync(int? maKH = null, int? maNCC = null, int top = 200, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken ct = default)
    {
        List<string> q = new() { $"top={top}" };
        if (maKH.HasValue) q.Add($"maKH={maKH.Value}");
        if (maNCC.HasValue) q.Add($"maNCC={maNCC.Value}");
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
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
        var (ok, _, _, _) = await CheckHealthDetailedAsync(null, ct);
        return ok;
    }

    public async Task<(bool Ok, HealthCheckResponse? Data, long LatencyMs, string? ErrorMessage)> CheckHealthDetailedAsync(
        string? customBaseUrl = null,
        CancellationToken ct = default)
    {
        Stopwatch sw = Stopwatch.StartNew();
        try
        {
            HttpResponseMessage resp;
            if (string.IsNullOrWhiteSpace(customBaseUrl))
            {
                using HttpRequestMessage req = CreateRequest(HttpMethod.Get, "health");
                resp = await _http.SendAsync(req, ct);
            }
            else
            {
                string target = NormalizeBaseUrl(customBaseUrl);
                if (!Uri.TryCreate(target, UriKind.Absolute, out Uri? uri)
                    || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                {
                    return (false, null, 0, "Địa chỉ API phải bắt đầu bằng http:// hoặc https://");
                }

                using HttpClient probe = new() { BaseAddress = new Uri(target + "/"), Timeout = TimeSpan.FromSeconds(8) };
                resp = await probe.GetAsync("health", ct);
            }

            using (resp)
            {
                sw.Stop();
                if (!resp.IsSuccessStatusCode)
                {
                    return (false, null, sw.ElapsedMilliseconds, $"Máy chủ phản hồi mã lỗi HTTP {(int)resp.StatusCode}.");
                }

                HealthCheckResponse? data = await resp.Content.ReadFromJsonAsync<HealthCheckResponse>(JsonOptions, ct);
                return (true, data, sw.ElapsedMilliseconds, null);
            }
        }
        catch (Exception ex)
        {
            sw.Stop();
            return (false, null, sw.ElapsedMilliseconds, ex.Message);
        }
    }

    public Task<SystemInfoDto> GetSystemInfoAsync(CancellationToken ct = default)
        => SendAsync<SystemInfoDto>(HttpMethod.Get, "api/system/info", ct: ct);

    public Task<BackupDatabaseResponse> BackupDatabaseAsync(string? fileName = null, CancellationToken ct = default)
        => SendAsync<BackupDatabaseResponse>(HttpMethod.Post, "api/system/backup", new BackupDatabaseRequest(fileName), ct);

    public Task RestoreDatabaseAsync(
        string filePath,
        string matKhauXacNhan,
        bool saoLuuTruocKhiPhucHoi = true,
        CancellationToken ct = default)
        => SendNoContentAsync(
            HttpMethod.Post,
            "api/system/restore",
            new RestoreDatabaseRequest(filePath, matKhauXacNhan, saoLuuTruocKhiPhucHoi),
            ct);

    public async Task DownloadBackupAsync(string fileName, string saveToLocalPath, CancellationToken ct = default)
    {
        using HttpRequestMessage req = CreateRequest(HttpMethod.Get, $"api/system/backups/download?fileName={Uri.EscapeDataString(fileName)}");
        using HttpResponseMessage resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        await EnsureSuccessAsync(resp, ct);

        await using Stream src = await resp.Content.ReadAsStreamAsync(ct);
        await using FileStream dst = new(saveToLocalPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await src.CopyToAsync(dst, ct);
    }

    public async Task<BackupFileDto> UploadBackupAsync(string localFilePath, CancellationToken ct = default)
    {
        using MultipartFormDataContent form = new();
        await using FileStream fs = new(localFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        using StreamContent streamContent = new(fs);
        streamContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(streamContent, "file", Path.GetFileName(localFilePath));

        using HttpRequestMessage req = new(HttpMethod.Post, "api/system/backups/upload") { Content = form };
        if (!string.IsNullOrWhiteSpace(SessionContext.AccessToken))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", SessionContext.AccessToken);
        }

        using HttpResponseMessage resp = await ExecuteWithNetworkGuardAsync(req, ct);
        await EnsureSuccessAsync(resp, ct);

        BackupFileDto? result = await resp.Content.ReadFromJsonAsync<BackupFileDto>(JsonOptions, ct);
        return result ?? throw new ApiRequestException((int)resp.StatusCode, "EMPTY_RESPONSE", "Máy chủ trả về dữ liệu trống.");
    }

    public Task DeleteBackupAsync(string fileName, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Delete, $"api/system/backups/{Uri.EscapeDataString(fileName)}", ct: ct);

    public Task<List<AuditLogDto>> GetAuditLogsAsync(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? phanHe = null,
        string? mucDo = null,
        string? keyword = null,
        int top = 200,
        CancellationToken ct = default)
    {
        List<string> q = new() { $"top={top}" };
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(phanHe)) q.Add($"phanHe={Uri.EscapeDataString(phanHe)}");
        if (!string.IsNullOrWhiteSpace(mucDo)) q.Add($"mucDo={Uri.EscapeDataString(mucDo)}");
        if (!string.IsNullOrWhiteSpace(keyword)) q.Add($"keyword={Uri.EscapeDataString(keyword)}");
        return SendAsync<List<AuditLogDto>>(HttpMethod.Get, "api/system/audit-logs?" + string.Join("&", q), ct: ct);
    }
}

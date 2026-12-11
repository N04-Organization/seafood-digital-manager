using System.Text.Json;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Middleware;

public sealed class ApiExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiExceptionMiddleware> _logger;

    public ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (BusinessException ex)
        {
            await WriteErrorAsync(context, ex.StatusCode, new ApiErrorResponse(ex.Code, ex.Message));
        }
        catch (SqlException ex)
        {
            var (status, code, message) = MapSqlException(ex);
            if (status >= 500)
                _logger.LogError(ex, "SQL Server error {Number}: {Message}", ex.Number, ex.Message);
            else
                _logger.LogWarning("Business SQL error {Number}: {Message}", ex.Number, ex.Message);

            await WriteErrorAsync(context, status, new ApiErrorResponse(code, message, ex.Number));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception");
            await WriteErrorAsync(context, 500, new ApiErrorResponse(
                "INTERNAL_SERVER_ERROR",
                "Đã xảy ra lỗi hệ thống không mong muốn."));
        }
    }

    private static (int Status, string Code, string Message) MapSqlException(SqlException ex) => ex.Number switch
    {
        // Lỗi nghiệp vụ tùy biến (50001 - 50199)
        50052 => (409, "INSUFFICIENT_STOCK", ex.Message),
        50030 => (409, "INSUFFICIENT_STOCK_FOR_CANCEL", ex.Message),
        50031 or 50070 => (409, "DEBT_ALREADY_SETTLED", ex.Message),
        50003 or 50005 or 50007 or 50015 or 50017 or 50028 or 50057 or 50065
            or 50068 or 50076 or 50081 or 50097 or 50104 or 50106 or 50107
            or 50108 or 50113 => (403, "FORBIDDEN_ACTION", ex.Message),
        50002 or 50004 or 50006 or 50010 or 50012 or 50013 or 50018 or 50023
            or 50025 or 50029 or 50044 or 50047 or 50069 or 50098 or 50101
            or 50105 => (404, "RESOURCE_NOT_FOUND", ex.Message),
        >= 50001 and <= 50199 => (400, $"BUSINESS_RULE_{ex.Number}", ex.Message),

        // Lỗi Trigger bảo vệ bất biến (50201 - 50299)
        >= 50201 and <= 50299 => (409, $"IMMUTABLE_RECORD_{ex.Number}", ex.Message),

        // Lỗi ràng buộc chuẩn SQL Server
        2601 or 2627 => (409, "DUPLICATE_DATA", "Dữ liệu đã tồn tại (trùng mã SKU, tên đăng nhập, số điện thoại hoặc tên danh mục)."),
        547 => (400, "CONSTRAINT_VIOLATION", "Dữ liệu vi phạm ràng buộc khóa ngoại hoặc ràng buộc hợp lệ của CSDL."),
        1205 => (503, "DATABASE_DEADLOCK", "Hệ thống đang bận xử lý đồng thời, vui lòng thử lại ngay."),
        229 or 230 => (403, "DB_PERMISSION_DENIED", "Không có quyền truy cập tài nguyên dữ liệu này."),
        _ => (500, "DATABASE_ERROR", "Lỗi cơ sở dữ liệu khi thực thi yêu cầu.")
    };

    private static Task WriteErrorAsync(HttpContext context, int statusCode, ApiErrorResponse body)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        return context.Response.WriteAsync(JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }));
    }
}

using System.Collections.Concurrent;

namespace Seafood.Api.Common;

/// <summary>
/// Bộ nhớ đệm ngắn hạn (30 giây) lưu trạng thái hoạt động của tài khoản phục vụ xác thực JWT,
/// cho phép hủy hiệu lực tức thì ngay khi Chủ sở hữu khóa tài khoản nhân viên.
/// </summary>
public sealed class UserActiveStatusCache
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);
    private readonly ConcurrentDictionary<int, (bool IsActive, DateTime ExpiresAtUtc)> _entries = new();

    public bool TryGet(int maND, out bool isActive)
    {
        if (_entries.TryGetValue(maND, out var entry) && entry.ExpiresAtUtc > DateTime.UtcNow)
        {
            isActive = entry.IsActive;
            return true;
        }

        isActive = false;
        return false;
    }

    public void Set(int maND, bool isActive)
    {
        _entries[maND] = (isActive, DateTime.UtcNow.Add(CacheDuration));
    }

    public void Invalidate(int maND)
    {
        _entries.TryRemove(maND, out _);
    }
}

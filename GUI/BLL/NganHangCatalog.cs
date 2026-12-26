namespace GUI.BLL;

public sealed record NganHangInfo(string Bin, string TenVietTat, string TenDayDu)
{
    public string TenHienThi => $"{TenVietTat} — {TenDayDu}";
    public override string ToString() => TenHienThi;
}

public static class NganHangCatalog
{
    public static IReadOnlyList<NganHangInfo> DanhSach { get; } =
    [
        new("970423", "TPBank", "Ngân hàng TMCP Tiên Phong"),
        new("970436", "Vietcombank", "Ngân hàng TMCP Ngoại thương Việt Nam"),
        new("970418", "BIDV", "Ngân hàng TMCP Đầu tư và Phát triển Việt Nam"),
        new("970415", "VietinBank", "Ngân hàng TMCP Công thương Việt Nam"),
        new("970407", "Techcombank", "Ngân hàng TMCP Kỹ thương Việt Nam"),
        new("970422", "MB Bank", "Ngân hàng TMCP Quân đội"),
        new("970416", "ACB", "Ngân hàng TMCP Á Châu"),
        new("970432", "VPBank", "Ngân hàng TMCP Việt Nam Thịnh Vượng"),
        new("970405", "Agribank", "Ngân hàng Nông nghiệp và Phát triển Nông thôn"),
        new("970403", "Sacombank", "Ngân hàng TMCP Sài Gòn Thương Tín"),
        new("970441", "VIB", "Ngân hàng TMCP Quốc tế Việt Nam"),
        new("970437", "HDBank", "Ngân hàng TMCP Phát triển TP. Hồ Chí Minh"),
        new("970448", "OCB", "Ngân hàng TMCP Phương Đông"),
        new("970443", "SHB", "Ngân hàng TMCP Sài Gòn - Hà Nội"),
        new("970426", "MSB", "Ngân hàng TMCP Hàng hải Việt Nam"),
        new("970440", "SeABank", "Ngân hàng TMCP Đông Nam Á"),
        new("970431", "Eximbank", "Ngân hàng TMCP Xuất Nhập khẩu Việt Nam"),
        new("970449", "LPBank", "Ngân hàng TMCP Lộc Phát Việt Nam")
    ];

    public static NganHangInfo? TimTheoBin(string? bin)
    {
        if (string.IsNullOrWhiteSpace(bin)) return null;
        string clean = bin.Trim();
        return DanhSach.FirstOrDefault(x => string.Equals(x.Bin, clean, StringComparison.OrdinalIgnoreCase));
    }

    public static NganHangInfo? TimTheoTuKhoa(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string kw = text.Trim();
        return DanhSach.FirstOrDefault(x =>
            string.Equals(x.TenHienThi, kw, StringComparison.OrdinalIgnoreCase)
            || string.Equals(x.TenVietTat, kw, StringComparison.OrdinalIgnoreCase)
            || string.Equals(x.Bin, kw, StringComparison.OrdinalIgnoreCase));
    }

    public static List<NganHangInfo> Loc(string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return DanhSach.ToList();
        string kw = keyword.Trim();
        return DanhSach.Where(x =>
            x.TenHienThi.Contains(kw, StringComparison.OrdinalIgnoreCase)
            || x.Bin.Contains(kw, StringComparison.OrdinalIgnoreCase)).ToList();
    }
}

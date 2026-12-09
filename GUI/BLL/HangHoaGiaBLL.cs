using GUI.DTO;

namespace GUI.BLL;

public static class HangHoaGiaBLL
{
    /// <summary>
    /// Tính biên lãi gộp (%) = ((Giá bán - Giá nhập) / Giá bán) * 100.
    /// </summary>
    public static decimal TinhBienLaiPhanTram(decimal giaBan, decimal giaNhap)
    {
        if (giaBan <= 0m)
        {
            return 0m;
        }

        return Math.Round(((giaBan - giaNhap) / giaBan) * 100m, 1, MidpointRounding.AwayFromZero);
    }

    public static List<MatHangDTO> LocMatHang(
        IEnumerable<MatHangDTO> dsMatHang,
        string? tuKhoa,
        string? maNhom,
        string? maKhoBe,
        string? trangThai)
    {
        IEnumerable<MatHangDTO> query = dsMatHang;

        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            string kw = tuKhoa.Trim();
            query = query.Where(m =>
                m.MaSKU.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                m.TenMH.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(maNhom) && !string.Equals(maNhom, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(m => string.Equals(m.MaNhom, maNhom, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(maKhoBe) && !string.Equals(maKhoBe, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(m => string.Equals(m.MaKhoBe, maKhoBe, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(trangThai) && !string.Equals(trangThai, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            query = trangThai switch
            {
                "DangBan" => query.Where(m => m.DangKinhDoanh && !m.LaHangThanhLy),
                "DaKhoa" => query.Where(m => !m.DangKinhDoanh),
                "SapHetTon" => query.Where(m => m.LaCanhBaoTon),
                "ThanhLy" => query.Where(m => m.LaHangThanhLy),
                _ => query
            };
        }

        return query.ToList();
    }

    public static string? KiemTraHopLeMatHang(
        MatHangDTO mh,
        IEnumerable<MatHangDTO> dsHienCo,
        bool laThemMoi)
    {
        if (string.IsNullOrWhiteSpace(mh.MaSKU))
        {
            return "Mã SKU không được để trống.";
        }

        if (string.IsNullOrWhiteSpace(mh.TenMH))
        {
            return "Tên mặt hàng không được để trống.";
        }

        if (string.IsNullOrWhiteSpace(mh.MaNhom))
        {
            return "Vui lòng chọn nhóm hàng.";
        }

        if (laThemMoi && dsHienCo.Any(x => string.Equals(x.MaSKU, mh.MaSKU.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            return $"Mã SKU '{mh.MaSKU.Trim()}' đã tồn tại trong danh mục.";
        }

        if (mh.GiaNhapGanNhat < 0m)
        {
            return "Giá nhập gần nhất không được âm.";
        }

        if (mh.GiaBanLe <= 0m)
        {
            return "Giá bán lẻ phải lớn hơn 0.";
        }

        if (mh.NguongKgGiaSi.HasValue && mh.GiaBanSi <= 0m)
        {
            return "Nhóm hàng có ngưỡng giá sỉ nên Giá bán sỉ phải lớn hơn 0.";
        }

        if (mh.SoLuongTon < 0m || mh.NguongTonToiThieu < 0m)
        {
            return "Số lượng tồn và ngưỡng tồn tối thiểu không được âm.";
        }

        if (decimal.Round(mh.SoLuongTon, 3) != mh.SoLuongTon ||
            decimal.Round(mh.NguongTonToiThieu, 3) != mh.NguongTonToiThieu)
        {
            return "Trọng lượng chỉ hỗ trợ tối đa 3 chữ số thập phân (DECIMAL 10,3).";
        }

        return null;
    }

    public static int CapNhatBangGiaNgay(
        IList<MatHangDTO> dsMatHang,
        IList<BangGiaNgayItemDTO> dsBangGia,
        IList<LichSuGiaDTO> dsLichSu,
        string nguoiCapNhat,
        string ghiChu,
        DateTime thoiDiem)
    {
        int soDaCapNhat = 0;
        string ghiChuSach = string.IsNullOrWhiteSpace(ghiChu)
            ? "Điều chỉnh bảng giá ngày"
            : ghiChu.Trim();

        foreach (BangGiaNgayItemDTO item in dsBangGia)
        {
            if (!item.DaThayDoi)
            {
                continue;
            }

            MatHangDTO? matHang = dsMatHang.FirstOrDefault(m =>
                string.Equals(m.MaSKU, item.MaSKU, StringComparison.OrdinalIgnoreCase));
            if (matHang is null)
            {
                continue;
            }

            decimal giaSiMoi = item.NguongKgGiaSi.HasValue ? item.GiaBanSiMoi : item.GiaBanLeMoi;

            dsLichSu.Insert(0, new LichSuGiaDTO
            {
                MaSKU = matHang.MaSKU,
                NgayCapNhat = thoiDiem,
                GiaNhap = matHang.GiaNhapGanNhat,
                GiaBanLeCu = matHang.GiaBanLe,
                GiaBanLeMoi = item.GiaBanLeMoi,
                GiaBanSiCu = matHang.GiaBanSi,
                GiaBanSiMoi = giaSiMoi,
                NguoiCapNhat = nguoiCapNhat,
                GhiChu = ghiChuSach
            });

            matHang.GiaBanLe = item.GiaBanLeMoi;
            matHang.GiaBanSi = giaSiMoi;
            matHang.NgayCapNhatGia = thoiDiem;

            item.GiaBanLeCu = item.GiaBanLeMoi;
            item.GiaBanSiCu = giaSiMoi;
            soDaCapNhat++;
        }

        return soDaCapNhat;
    }

    public static void DongBoThongKeNhomVaKhoBe(
        IList<NhomHangDTO> dsNhom,
        IList<KhoBeDTO> dsKhoBe,
        IList<MatHangDTO> dsMatHang)
    {
        Dictionary<string, NhomHangDTO> mapNhom = dsNhom.ToDictionary(n => n.MaNhom, StringComparer.OrdinalIgnoreCase);
        Dictionary<string, KhoBeDTO> mapKho = dsKhoBe.ToDictionary(k => k.MaKhoBe, StringComparer.OrdinalIgnoreCase);

        foreach (NhomHangDTO nhom in dsNhom)
        {
            nhom.SoLuongSKU = 0;
        }

        foreach (KhoBeDTO kho in dsKhoBe)
        {
            kho.DangChuaKg = 0m;
        }

        foreach (MatHangDTO mh in dsMatHang)
        {
            if (mapNhom.TryGetValue(mh.MaNhom, out NhomHangDTO? nhom))
            {
                mh.TenNhom = nhom.TenNhom;
                mh.NguongKgGiaSi = nhom.NguongKgGiaSi;
                nhom.SoLuongSKU++;
            }

            if (!string.IsNullOrWhiteSpace(mh.MaKhoBe) && mapKho.TryGetValue(mh.MaKhoBe, out KhoBeDTO? kho))
            {
                mh.TenKhoBe = kho.TenKhoBe;
                if (mh.DangKinhDoanh)
                {
                    kho.DangChuaKg += mh.SoLuongTon;
                }
            }
            else
            {
                mh.TenKhoBe = "Chưa gán";
            }
        }
    }

    /// <summary>
    /// Danh mục mã mặt hàng chuẩn có sẵn (do admin / nhân viên được duyệt thêm vào) để chọn nhanh.
    /// </summary>
    public static List<MatHangDTO> TaoMockDanhMucMaHangChuan(IEnumerable<MatHangDTO> dsHienCo)
    {
        List<MatHangDTO> macDinh =
        [
            new MatHangDTO { MaSKU = "CUA-Y5", TenMH = "Cua Y5", MaNhom = "NH-CUA" },
            new MatHangDTO { MaSKU = "CUA-Y1", TenMH = "Cua thịt Y1 (3-4 con/kg)", MaNhom = "NH-CUA" },
            new MatHangDTO { MaSKU = "CUA-GACH-L1", TenMH = "Cua gạch loại 1 đầy gạch", MaNhom = "NH-CUA" },
            new MatHangDTO { MaSKU = "GHE-XANH-L1", TenMH = "Ghẹ xanh sống loại 1", MaNhom = "NH-CUA" },
            new MatHangDTO { MaSKU = "TOM-SU-20", TenMH = "Tôm sú sống (Size 20 con/kg)", MaNhom = "NH-TOM" },
            new MatHangDTO { MaSKU = "TOM-THE-40", TenMH = "Tôm thẻ chân trắng (Size 40)", MaNhom = "NH-TOM" },
            new MatHangDTO { MaSKU = "TOM-CANG-XANH", TenMH = "Tôm càng xanh sống", MaNhom = "NH-TOM" },
            new MatHangDTO { MaSKU = "CA-MU-DO", TenMH = "Cá mú đỏ sống (1.5-2kg/con)", MaNhom = "NH-CA" },
            new MatHangDTO { MaSKU = "MUC-LA-CAU", TenMH = "Mực lá câu tươi ướp đá", MaNhom = "NH-CA" },
            new MatHangDTO { MaSKU = "CUA-NGOP-TL", TenMH = "Cua ngộp/yếu thanh lý trong ngày", MaNhom = "NH-TL" },
            new MatHangDTO { MaSKU = "TOM-HUM-BONG", TenMH = "Tôm hùm bông sống (Size 1kg+)", MaNhom = "NH-VIP" }
        ];

        foreach (MatHangDTO mh in dsHienCo)
        {
            if (!macDinh.Any(x => string.Equals(x.MaSKU, mh.MaSKU, StringComparison.OrdinalIgnoreCase)))
            {
                macDinh.Add(new MatHangDTO
                {
                    MaSKU = mh.MaSKU,
                    TenMH = mh.TenMH,
                    MaNhom = mh.MaNhom
                });
            }
        }

        return macDinh;
    }

    // shortcut: Mock Data tách riêng để thay bằng DAL/MatHangDAL.cs khi nối SQL Server.
    public static List<NhomHangDTO> TaoMockNhomHang()
    {
        return
        [
            new NhomHangDTO
            {
                MaNhom = "NH-CUA",
                TenNhom = "Cua - Ghẹ sống",
                NguongKgGiaSi = 5.0m,
                MoTa = "Cua Cà Mau, ghẹ xanh sục oxy"
            },
            new NhomHangDTO
            {
                MaNhom = "NH-TOM",
                TenNhom = "Tôm các loại",
                NguongKgGiaSi = 5.0m,
                MoTa = "Tôm sú, tôm thẻ, tôm càng xanh"
            },
            new NhomHangDTO
            {
                MaNhom = "NH-CA",
                TenNhom = "Cá biển & Mực tươi",
                NguongKgGiaSi = 10.0m,
                MoTa = "Cá mú đỏ, cá thu phấn, mực lá câu"
            },
            new NhomHangDTO
            {
                MaNhom = "NH-TL",
                TenNhom = "Hàng ngộp / Thanh lý",
                NguongKgGiaSi = 3.0m,
                MoTa = "Hàng yếu cần ướp đá xả nhanh trong ngày"
            },
            new NhomHangDTO
            {
                MaNhom = "NH-VIP",
                TenNhom = "Hàng cao cấp (chỉ bán lẻ)",
                NguongKgGiaSi = null,
                MoTa = "Tôm hùm bông, bào ngư nhập khẩu"
            }
        ];
    }

    public static List<KhoBeDTO> TaoMockKhoBe()
    {
        return
        [
            new KhoBeDTO
            {
                MaKhoBe = "BE-A1",
                TenKhoBe = "Bể A1 - Nước mặn",
                LoaiKhoBe = "Bể nước mặn",
                SucChuaKg = 80m
            },
            new KhoBeDTO
            {
                MaKhoBe = "BE-B1",
                TenKhoBe = "Bể B1 - Cua Ghẹ",
                LoaiKhoBe = "Bể nước mặn",
                SucChuaKg = 60m
            },
            new KhoBeDTO
            {
                MaKhoBe = "KHO-DA",
                TenKhoBe = "Kho đá vảy K1",
                LoaiKhoBe = "Kho lạnh / Đá vảy",
                SucChuaKg = 150m
            },
            new KhoBeDTO
            {
                MaKhoBe = "BE-VIP",
                TenKhoBe = "Bể VIP - Tuần hoàn lạnh",
                LoaiKhoBe = "Bể nước mặn",
                SucChuaKg = 30m
            }
        ];
    }

    public static List<MatHangDTO> TaoMockMatHang(IList<NhomHangDTO> dsNhom, IList<KhoBeDTO> dsKhoBe)
    {
        DateTime homNay = new(2026, 12, 9, 7, 30, 0);
        List<MatHangDTO> list =
        [
            new MatHangDTO
            {
                MaSKU = "CUA-Y1",
                TenMH = "Cua thịt Y1 (3-4 con/kg)",
                MaNhom = "NH-CUA",
                MaKhoBe = "BE-B1",
                SoLuongTon = 18.5m,
                NguongTonToiThieu = 8.0m,
                GiaNhapGanNhat = 340000m,
                GiaBanLe = 460000m,
                GiaBanSi = 415000m,
                PhanLoaiHang = "Tươi sống",
                DangKinhDoanh = true,
                NgayCapNhatGia = homNay
            },
            new MatHangDTO
            {
                MaSKU = "CUA-GACH-L1",
                TenMH = "Cua gạch loại 1 đầy gạch",
                MaNhom = "NH-CUA",
                MaKhoBe = "BE-B1",
                SoLuongTon = 4.2m,
                NguongTonToiThieu = 6.0m,
                GiaNhapGanNhat = 430000m,
                GiaBanLe = 580000m,
                GiaBanSi = 530000m,
                PhanLoaiHang = "Tươi sống",
                DangKinhDoanh = true,
                NgayCapNhatGia = homNay
            },
            new MatHangDTO
            {
                MaSKU = "GHE-XANH-L1",
                TenMH = "Ghẹ xanh sống loại 1",
                MaNhom = "NH-CUA",
                MaKhoBe = "BE-B1",
                SoLuongTon = 5.0m,
                NguongTonToiThieu = 5.0m,
                GiaNhapGanNhat = 350000m,
                GiaBanLe = 460000m,
                GiaBanSi = 415000m,
                PhanLoaiHang = "Tươi sống",
                DangKinhDoanh = true,
                NgayCapNhatGia = homNay
            },
            new MatHangDTO
            {
                MaSKU = "TOM-SU-20",
                TenMH = "Tôm sú sống (Size 20 con/kg)",
                MaNhom = "NH-TOM",
                MaKhoBe = "BE-A1",
                SoLuongTon = 22.0m,
                NguongTonToiThieu = 10.0m,
                GiaNhapGanNhat = 285000m,
                GiaBanLe = 380000m,
                GiaBanSi = 340000m,
                PhanLoaiHang = "Tươi sống",
                DangKinhDoanh = true,
                NgayCapNhatGia = homNay
            },
            new MatHangDTO
            {
                MaSKU = "TOM-THE-40",
                TenMH = "Tôm thẻ chân trắng (Size 40)",
                MaNhom = "NH-TOM",
                MaKhoBe = "BE-A1",
                SoLuongTon = 3.8m,
                NguongTonToiThieu = 8.0m,
                GiaNhapGanNhat = 155000m,
                GiaBanLe = 210000m,
                GiaBanSi = 185000m,
                PhanLoaiHang = "Tươi sống",
                DangKinhDoanh = true,
                NgayCapNhatGia = homNay
            },
            new MatHangDTO
            {
                MaSKU = "CA-MU-DO",
                TenMH = "Cá mú đỏ sống (1.5-2kg/con)",
                MaNhom = "NH-CA",
                MaKhoBe = "BE-A1",
                SoLuongTon = 16.4m,
                NguongTonToiThieu = 8.0m,
                GiaNhapGanNhat = 410000m,
                GiaBanLe = 540000m,
                GiaBanSi = 490000m,
                PhanLoaiHang = "Tươi sống",
                DangKinhDoanh = true,
                NgayCapNhatGia = homNay
            },
            new MatHangDTO
            {
                MaSKU = "MUC-LA-CAU",
                TenMH = "Mực lá câu tươi ướp đá",
                MaNhom = "NH-CA",
                MaKhoBe = "KHO-DA",
                SoLuongTon = 2.6m,
                NguongTonToiThieu = 5.0m,
                GiaNhapGanNhat = 265000m,
                GiaBanLe = 350000m,
                GiaBanSi = 315000m,
                PhanLoaiHang = "Ướp đá",
                DangKinhDoanh = true,
                NgayCapNhatGia = homNay
            },
            new MatHangDTO
            {
                MaSKU = "CUA-NGOP-TL",
                TenMH = "Cua ngộp/yếu thanh lý trong ngày",
                MaNhom = "NH-TL",
                MaKhoBe = "KHO-DA",
                SoLuongTon = 6.5m,
                NguongTonToiThieu = 2.0m,
                GiaNhapGanNhat = 220000m,
                GiaBanLe = 235000m,
                GiaBanSi = 210000m,
                PhanLoaiHang = "Ngộp / Thanh lý",
                DangKinhDoanh = true,
                NgayCapNhatGia = homNay
            },
            new MatHangDTO
            {
                MaSKU = "TOM-HUM-BONG",
                TenMH = "Tôm hùm bông sống (Size 1kg+)",
                MaNhom = "NH-VIP",
                MaKhoBe = "BE-VIP",
                SoLuongTon = 6.4m,
                NguongTonToiThieu = 3.0m,
                GiaNhapGanNhat = 1150000m,
                GiaBanLe = 1450000m,
                GiaBanSi = 1450000m,
                PhanLoaiHang = "Tươi sống",
                DangKinhDoanh = true,
                NgayCapNhatGia = homNay
            },
            new MatHangDTO
            {
                MaSKU = "BAO-NGU-HAN",
                TenMH = "Bào ngư Hàn Quốc (Tạm ngưng)",
                MaNhom = "NH-VIP",
                MaKhoBe = "BE-VIP",
                SoLuongTon = 0m,
                NguongTonToiThieu = 2.0m,
                GiaNhapGanNhat = 780000m,
                GiaBanLe = 980000m,
                GiaBanSi = 980000m,
                PhanLoaiHang = "Tươi sống",
                DangKinhDoanh = false,
                NgayCapNhatGia = homNay.AddDays(-2)
            }
        ];

        DongBoThongKeNhomVaKhoBe(dsNhom, dsKhoBe, list);
        return list;
    }

    public static List<LichSuGiaDTO> TaoMockLichSuGia()
    {
        return
        [
            new LichSuGiaDTO
            {
                MaSKU = "CUA-Y1",
                NgayCapNhat = new DateTime(2026, 12, 9, 7, 30, 0),
                GiaNhap = 340000m,
                GiaBanLeCu = 445000m,
                GiaBanLeMoi = 460000m,
                GiaBanSiCu = 400000m,
                GiaBanSiMoi = 415000m,
                NguoiCapNhat = "Chủ sở hữu",
                GhiChu = "Giá cua Cà Mau đầu ngày tăng nhẹ"
            },
            new LichSuGiaDTO
            {
                MaSKU = "CUA-Y1",
                NgayCapNhat = new DateTime(2026, 12, 7, 6, 45, 0),
                GiaNhap = 330000m,
                GiaBanLeCu = 440000m,
                GiaBanLeMoi = 445000m,
                GiaBanSiCu = 395000m,
                GiaBanSiMoi = 400000m,
                NguoiCapNhat = "Chủ sở hữu",
                GhiChu = "Cập nhật bảng giá cuối tuần"
            },
            new LichSuGiaDTO
            {
                MaSKU = "CUA-GACH-L1",
                NgayCapNhat = new DateTime(2026, 12, 9, 7, 30, 0),
                GiaNhap = 430000m,
                GiaBanLeCu = 560000m,
                GiaBanLeMoi = 580000m,
                GiaBanSiCu = 515000m,
                GiaBanSiMoi = 530000m,
                NguoiCapNhat = "Chủ sở hữu",
                GhiChu = "Hàng gạch son đẹp về ít"
            },
            new LichSuGiaDTO
            {
                MaSKU = "TOM-SU-20",
                NgayCapNhat = new DateTime(2026, 12, 9, 7, 30, 0),
                GiaNhap = 285000m,
                GiaBanLeCu = 390000m,
                GiaBanLeMoi = 380000m,
                GiaBanSiCu = 350000m,
                GiaBanSiMoi = 340000m,
                NguoiCapNhat = "Chủ sở hữu",
                GhiChu = "Giảm giá kích cầu do lô nhập dồi dào"
            },
            new LichSuGiaDTO
            {
                MaSKU = "CUA-NGOP-TL",
                NgayCapNhat = new DateTime(2026, 12, 9, 9, 15, 0),
                GiaNhap = 220000m,
                GiaBanLeCu = 270000m,
                GiaBanLeMoi = 235000m,
                GiaBanSiCu = 240000m,
                GiaBanSiMoi = 210000m,
                NguoiCapNhat = "Chủ sở hữu",
                GhiChu = "Hạ giá xả nhanh hàng cua ngộp"
            }
        ];
    }
}

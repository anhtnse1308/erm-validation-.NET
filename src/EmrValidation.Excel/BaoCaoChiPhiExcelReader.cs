using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using EmrValidation.Core.BaoCao;

namespace EmrValidation.Excel
{
    /// <summary>File không đúng bố cục báo cáo chi phí do chương trình xuất.</summary>
    public sealed class BaoCaoFormatException : Exception
    {
        public BaoCaoFormatException(string message) : base(message) { }
    }

    /// <summary>
    /// Đọc lại file BÁO CÁO CHI PHÍ đã xuất (BaoCaoChiPhiExcelWriter) về model <see cref="BaoCaoChiPhi"/>
    /// để cộng dồn. Chỉ đọc số, không dùng công thức; số trong file đã làm tròn 2 số lẻ.
    /// </summary>
    public static class BaoCaoChiPhiExcelReader
    {
        private static readonly Regex SttNgoaiTru = new Regex(@"^1\.([1-5])$", RegexOptions.Compiled);
        private static readonly Regex SttNgoaiTru02 = new Regex(@"^1\.3\.\d+$", RegexOptions.Compiled);
        private const string TienTo_MaNgoaiDanhMuc = "MA_KHOA ngoài danh mục:";

        /// <exception cref="BaoCaoFormatException">File không đúng bố cục báo cáo.</exception>
        public static BaoCaoChiPhi Read(string file)
        {
            using (XLWorkbook wb = ExcelService.MoWorkbook(file))
            {
                BaoCaoChiPhi bc = TinhBaoCaoChiPhi.TaoTrong();

                DocTongHop(wb, bc);

                foreach (BaoCaoKhoa k in bc.Khoa) DocSheetKhoa(wb, k, true);
                foreach (BaoCaoKhoa k in bc.KhoaNgoaiTru) DocSheetKhoa(wb, k, true);
                DocSheetKhoa(wb, bc.Khac, false);
                DocSheetKhoa(wb, bc.KhacNgoaiTru, false);

                return bc;
            }
        }

        // =====================================================================
        // TONG_HOP
        // =====================================================================
        private static void DocTongHop(XLWorkbook wb, BaoCaoChiPhi bc)
        {
            IXLWorksheet ws;
            if (!wb.TryGetWorksheet("TONG_HOP", out ws))
                throw new BaoCaoFormatException("Thiếu sheet TONG_HOP.");

            TongHopBenhVien th = bc.TongHop;
            var thay = new HashSet<string>();
            bool thayTong = false;

            int last = ws.LastRowUsed() == null ? 0 : ws.LastRowUsed().RowNumber();
            for (int r = 3; r <= last; r++)
            {
                string stt = ws.Cell(r, 1).GetString().Trim();
                string noiDung = ws.Cell(r, 2).GetString().Trim();

                if (noiDung.StartsWith("TỔNG CỘNG", StringComparison.OrdinalIgnoreCase))
                {
                    thayTong = true;
                    break;   // các dòng sau là ghi chú
                }
                if (stt.Length == 0 && noiDung.Length == 0) continue;
                if (stt == "1") continue;   // dòng tổng ngoại trú: tự tính từ các dòng con

                if (stt == "2")
                {
                    th.NoiTruLuot = SoNguyen(ws, r, 3);
                    th.NoiTruTien = So(ws, r, 4);
                    thay.Add("2");
                    continue;
                }

                Match m = SttNgoaiTru.Match(stt);
                if (m.Success)
                {
                    int idx = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) - 1;
                    DongLoaiKcb d = th.NgoaiTru[idx];
                    // Dòng 1.5 (Khác) bỏ qua so tên: file xuất bản cũ ghi "khác 03", bản mới ghi "khác 03 và 09"
                    if (idx != 4 && !string.Equals(noiDung, d.NoiDung, StringComparison.OrdinalIgnoreCase))
                        throw new BaoCaoFormatException(string.Format(
                            "Sheet TONG_HOP, dòng {0}: STT {1} phải là \"{2}\" nhưng file ghi \"{3}\".",
                            r, stt, d.NoiDung, noiDung));
                    d.Luot = SoNguyen(ws, r, 3);
                    d.Tien = So(ws, r, 4);
                    thay.Add(stt);
                    continue;
                }

                if (SttNgoaiTru02.IsMatch(stt))
                {
                    th.NgoaiTru02TheoKhoa.Add(new DongTheoKhoa
                    {
                        Ten = noiDung,
                        Luot = SoNguyen(ws, r, 3),
                        Tien = So(ws, r, 4)
                    });
                    continue;
                }

                throw new BaoCaoFormatException(string.Format(
                    "Sheet TONG_HOP, dòng {0}: không nhận ra dòng (STT \"{1}\", nội dung \"{2}\").", r, stt, noiDung));
            }

            foreach (string can in new[] { "1.1", "1.2", "1.3", "1.4", "1.5", "2" })
                if (!thay.Contains(can))
                    throw new BaoCaoFormatException("Sheet TONG_HOP: thiếu dòng STT " + can + ".");
            if (!thayTong)
                throw new BaoCaoFormatException("Sheet TONG_HOP: không thấy dòng TỔNG CỘNG TOÀN BỆNH VIỆN.");
        }

        // =====================================================================
        // Sheet của từng khoa (...NT, ...NGT, KHACNT, KHACNGT)
        // =====================================================================
        private static void DocSheetKhoa(XLWorkbook wb, BaoCaoKhoa k, bool batBuoc)
        {
            string ten = k.Khoa.KyHieu + (k.NoiTru ? "NT" : "NGT");
            IXLWorksheet ws;
            if (!wb.TryGetWorksheet(ten, out ws))
            {
                if (batBuoc) throw new BaoCaoFormatException("Thiếu sheet " + ten + ".");
                return;   // KHACNT, KHACNGT chỉ có khi có số liệu
            }

            var thay = new HashSet<string>();
            int last = ws.LastRowUsed() == null ? 0 : ws.LastRowUsed().RowNumber();
            for (int r = 3; r <= last; r++)
            {
                string stt = ws.Cell(r, 1).GetString().Trim();

                switch (stt)
                {
                    case "1": k.Luot = SoNguyen(ws, r, 3); break;
                    case "2": k.TienThuoc = So(ws, r, 4); break;
                    case "3": DocSoLieu(ws, r, k.XetNghiem); break;
                    case "4": DocSoLieu(ws, r, k.CDHA); break;
                    case "4.1": DocSoLieu(ws, r, k.CT); break;
                    case "4.2": DocSoLieu(ws, r, k.MRI); break;
                    case "5": DocSoLieu(ws, r, k.GiuongBenh); break;
                    case "5.1": k.TongNgayDtri = So(ws, r, 3); break;
                    case "6": DocSoLieu(ws, r, k.ThuThuat); break;
                    case "7": DocSoLieu(ws, r, k.PhauThuat); break;
                    case "8": DocSoLieu(ws, r, k.VtytKemPttt); break;
                    default:
                        // dòng phân nhóm, ghi chú (không có STT số) bỏ qua; riêng ghi chú mã khoa ngoài danh mục thì đọc lại
                        if (stt.StartsWith(TienTo_MaNgoaiDanhMuc, StringComparison.OrdinalIgnoreCase))
                            DocMaNgoaiDanhMuc(stt, k);
                        continue;
                }
                thay.Add(stt);
            }

            // Chỉ tiêu 6, 7, 8 có thể thiếu ở file xuất bằng bản cũ (chỉ B1-B4 mới có): coi là 0.
            foreach (string can in new[] { "1", "2", "3", "4", "4.1", "4.2", "5", "5.1" })
                if (!thay.Contains(can))
                    throw new BaoCaoFormatException("Sheet " + ten + ": thiếu dòng STT " + can + ".");
        }

        private static void DocMaNgoaiDanhMuc(string text, BaoCaoKhoa k)
        {
            string ds = text.Substring(TienTo_MaNgoaiDanhMuc.Length);
            foreach (string ma in ds.Split(','))
            {
                string m = ma.Trim();
                if (m.Length == 0 || m.StartsWith("...", StringComparison.Ordinal)) continue;
                k.MaNgoaiDanhMuc.Add(m);
            }
        }

        private static void DocSoLieu(IXLWorksheet ws, int r, SoLieu v)
        {
            v.SoLuong = So(ws, r, 3);
            v.Tien = So(ws, r, 4);
        }

        // =====================================================================
        // Đọc ô số
        // =====================================================================
        private static int SoNguyen(IXLWorksheet ws, int r, int c)
        {
            return (int)Math.Round(So(ws, r, c));
        }

        /// <summary>Ô trống = 0; ô số lấy giá trị; ô chữ thì thử đổi sang số, không được thì báo sai bố cục.</summary>
        private static double So(IXLWorksheet ws, int r, int c)
        {
            IXLCell cell = ws.Cell(r, c);
            if (cell.IsEmpty()) return 0;
            if (cell.DataType == XLDataType.Number) return cell.GetDouble();

            string s = cell.GetString().Trim().Replace(",", "");
            if (s.Length == 0) return 0;
            double v;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;

            throw new BaoCaoFormatException(string.Format(
                "Sheet {0}, dòng {1}, cột {2}: giá trị không phải số: \"{3}\".", ws.Name, r, c, s));
        }
    }
}
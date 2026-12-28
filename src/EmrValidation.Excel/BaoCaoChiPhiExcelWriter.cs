using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using EmrValidation.Core.BaoCao;

namespace EmrValidation.Excel
{
    /// <summary>
    /// Ghi BÁO CÁO CHI PHÍ BHYT: &lt;ten_goc&gt;[&lt;timestamp&gt;]_bao_cao_chi_phi.xlsx
    /// Sheet TONG_HOP (Phần I); Phần II: mỗi khoa hai sheet xen kẽ theo ký hiệu khoa:
    /// ...NT (nội trú, vd A1NT) và ...NGT (ngoại trú, vd A1NGT; riêng KB, CC chỉ có NGT).
    /// KHACNT, KHACNGT chỉ tạo khi có số liệu thuộc mã khoa ngoài danh mục.
    /// </summary>
    public static class BaoCaoChiPhiExcelWriter
    {
        private const string FillCha = "#DDEBF7";   // dòng chỉ tiêu cấp 1 / dòng phân nhóm
        private const string FmtNguyen = "#,##0";
        private const string FmtThapPhan = "#,##0.00";

        public static string Write(string excelFile, BaoCaoChiPhi bc)
        {
            return Write(excelFile, bc, "bao_cao_chi_phi");
        }

        /// <summary>
        /// Như trên nhưng đặt hậu tố tên file (VD "bao_cao_chi_phi_cong_don" cho báo cáo cộng dồn).
        /// File xuất nằm cùng thư mục với <paramref name="excelFile"/>.
        /// </summary>
        public static string Write(string excelFile, BaoCaoChiPhi bc, string hauTo)
        {
            var wb = new XLWorkbook();
            string now = XlKit.Now();

            GhiTongHop(wb, bc, now);

            // Xen kẽ theo thứ tự danh mục: KBNGT, CCNGT, A1NT, A1NGT, A2NT, A2NGT, ..., B5NT, B5NGT
            foreach (KhoaInfo ki in DanhMucKhoa.TatCa)
            {
                BaoCaoKhoa nt = bc.Khoa.FirstOrDefault(x => x.Khoa.MaKhoa == ki.MaKhoa);
                BaoCaoKhoa ngt = bc.KhoaNgoaiTru.FirstOrDefault(x => x.Khoa.MaKhoa == ki.MaKhoa);
                if (nt != null) GhiKhoa(wb, nt, now);
                if (ngt != null) GhiKhoa(wb, ngt, now);
            }
            if (bc.Khac.CoDuLieu) GhiKhoa(wb, bc.Khac, now);
            if (bc.KhacNgoaiTru.CoDuLieu) GhiKhoa(wb, bc.KhacNgoaiTru, now);

            string outFile = XlKit.OutPath(excelFile, hauTo);
            wb.SaveAs(outFile);
            return outFile;
        }

        // =====================================================================
        // TONG_HOP: tổng hợp toàn bệnh viện
        // =====================================================================
        private static void GhiTongHop(XLWorkbook wb, BaoCaoChiPhi bc, string now)
        {
            var hdr = new[] { "STT", "NỘI DUNG", "SỐ LƯỢT KCB", "TIỀN BHYT CHI TRẢ" };
            var s = new XlSheet(wb.Worksheets.Add("TONG_HOP"), hdr);
            s.Title("BÁO CÁO CHI PHÍ BHYT – TỔNG HỢP TOÀN BỆNH VIỆN  –  " + now, 4, 28);
            for (int ci = 0; ci < hdr.Length; ci++) s.Header(2, ci + 1, hdr[ci]);
            s.RowHeight(2, 24);

            TongHopBenhVien th = bc.TongHop;
            int r = 3;

            // 1. Ngoại trú
            GhiDong(s, r++, "1", "Ngoại trú", th.NgoaiTruLuot, th.NgoaiTruTien, FillCha, XlFont.Bold);
            for (int i = 0; i < th.NgoaiTru.Count; i++)
            {
                DongLoaiKcb d = th.NgoaiTru[i];
                string stt = "1." + (i + 1);
                GhiDong(s, r++, stt, d.NoiDung, d.Luot, d.Tien, XlSheet.FillEven, XlFont.Data);

                if (d.Ma == "02")
                {
                    for (int j = 0; j < th.NgoaiTru02TheoKhoa.Count; j++)
                    {
                        DongTheoKhoa dk = th.NgoaiTru02TheoKhoa[j];
                        GhiDong(s, r++, stt + "." + (j + 1), "    " + dk.Ten, dk.Luot, dk.Tien,
                                XlSheet.FillEven, XlFont.Data);
                    }
                }
            }

            // 2. Nội trú
            GhiDong(s, r++, "2", "Nội trú (03, 09)", th.NoiTruLuot, th.NoiTruTien, FillCha, XlFont.Bold);

            // Tổng cộng
            GhiDong(s, r++, "", "TỔNG CỘNG TOÀN BỆNH VIỆN", th.TongLuot, th.TongTien, XlSheet.FillSum, XlFont.WhiteBold);

            // Ghi chú
            r++;
            s.Note(r++, 4, "Nhiều MA_LOAI_KCB (cách nhau \";\"): lấy mã sau cùng. MA_KHOA ngoại trú và dòng XML3: lấy mã sau cùng.");
            s.Note(r++, 4, "MA_KHOA hồ sơ nội trú (XML1): lấy khoa đầu tiên khác K01, K02 (VD K01;K19;K26 → K19).");
            s.Note(r++, 4, "Sheet ...NT: nội trú (MA_LOAI_KCB sau cùng = 03 hoặc 09), không gồm K01 (KB), K02 (CC).");
            s.Note(r++, 4, "Sheet ...NGT: ngoại trú (MA_LOAI_KCB sau cùng khác 03 và 09), gồm cả KB và CC.");
            s.Note(r++, 4, "Dòng XML3 tính theo hồ sơ (MA_LK) nội trú hoặc ngoại trú; mã khoa ngoài danh mục: KHACNT, KHACNGT.");
            s.Note(r++, 4, "Chi phí nội trú XML3 (trừ dòng khoa K02) tính cho khoa ra viện (XML7 MA_KHOA_RV); không có MA_KHOA_RV thì theo MA_KHOA của dòng.");
            if (bc.NguonCongDon.Count > 0)
            {
                string ten = string.Join("; ", bc.NguonCongDon.Take(3).Select(f => Path.GetFileName(f)));
                if (bc.NguonCongDon.Count > 3) ten += "; ...";
                s.Note(r++, 4, "Cộng dồn từ " + bc.NguonCongDon.Count + " file: " + ten);
            }
            else
            {
                s.Note(r++, 4, string.Format(CultureInfo.InvariantCulture,
                    "XML1: {0} hồ sơ; XML3: {1} dòng ({2} dòng có MA_LK không có trong XML1 bị bỏ).",
                    bc.SoXml1, bc.SoXml3, bc.SoXml3KhongCoHoSo));
            }

            s.Finish(2);
        }

        // =====================================================================
        // Sheet của từng khoa (mẫu mục II.4)
        // =====================================================================
        private static void GhiKhoa(XLWorkbook wb, BaoCaoKhoa k, string now)
        {
            var hdr = new[] { "STT", "NỘI DUNG", "SỐ LƯỢNG", "TỔNG TIỀN (ĐỒNG)" };
            var s = new XlSheet(wb.Worksheets.Add(k.Khoa.KyHieu + (k.NoiTru ? "NT" : "NGT")), hdr);

            string maKhoa = k.Khoa.MaKhoa.Length > 0 ? "  (MA_KHOA: " + k.Khoa.MaKhoa + ")" : "";
            string loai = k.NoiTru ? "ĐIỀU TRỊ NỘI TRÚ" : "ĐIỀU TRỊ NGOẠI TRÚ";
            s.Title("TỔNG HỢP CHI TIẾT " + loai + "  –  " + k.Khoa.Ten + maKhoa + "  –  " + now, 4, 40);
            for (int ci = 0; ci < hdr.Length; ci++) s.Header(2, ci + 1, hdr[ci]);
            s.RowHeight(2, 24);

            int r = 3;
            GhiDong(s, r++, "1", k.NoiTru ? "Lượt KCB nội trú" : "Lượt điều trị ngoại trú", k.Luot, null,
                    XlSheet.FillEven, XlFont.Data);
            GhiDong(s, r++, "2", "Tiền thuốc", null, k.TienThuoc, XlSheet.FillEven, XlFont.Data);
            GhiSoLieu(s, ref r, "3", "Xét nghiệm", k.XetNghiem);
            GhiSoLieu(s, ref r, "4", "CĐHA", k.CDHA);
            GhiSoLieu(s, ref r, "4.1", "    Trong đó: CT", k.CT);
            GhiSoLieu(s, ref r, "4.2", "    Trong đó: MRI", k.MRI);
            GhiSoLieu(s, ref r, "5", "Giường bệnh", k.GiuongBenh);
            GhiDong(s, r++, "5.1", "Tổng số ngày điều trị", k.TongNgayDtri, null, XlSheet.FillEven, XlFont.Data);

            GhiDong(s, r++, "", "Chỉ tiêu bổ sung", null, null, FillCha, XlFont.Bold);
            GhiSoLieu(s, ref r, "6", "Thủ thuật", k.ThuThuat);
            GhiSoLieu(s, ref r, "7", "Phẫu thuật", k.PhauThuat);
            GhiSoLieu(s, ref r, "8", "Vật tư thanh toán kèm PTTT", k.VtytKemPttt);

            if (k.MaNgoaiDanhMuc.Count > 0)
            {
                List<string> ds = k.MaNgoaiDanhMuc.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                string text = string.Join(", ", ds.Take(15));
                if (ds.Count > 15) text += ", ... (" + ds.Count + " mã)";
                r++;
                s.Note(r, 4, "MA_KHOA ngoài danh mục: " + text);
            }

            s.Finish(2);
        }

        // =====================================================================
        // Tiện ích ghi dòng / ô số
        // =====================================================================
        private static void GhiSoLieu(XlSheet s, ref int r, string stt, string noiDung, SoLieu v)
        {
            GhiDong(s, r++, stt, noiDung, v.SoLuong, v.Tien, XlSheet.FillEven, XlFont.Data);
        }

        /// <summary>Một dòng 4 cột: STT, nội dung, số (cột 3), số (cột 4). Số null thì để ô trống.</summary>
        private static void GhiDong(XlSheet s, int r, string stt, string noiDung, double? so3, double? so4,
                                    string fill, XlFont font)
        {
            s.Cell(r, 1, stt, fill, font, XlAlign.Center);
            s.Cell(r, 2, noiDung, fill, font, XlAlign.Left);
            GhiSo(s, r, 3, so3, fill, font);
            GhiSo(s, r, 4, so4, fill, font);
        }

        private static void GhiSo(XlSheet s, int r, int c, double? v, string fill, XlFont font)
        {
            s.Cell(r, c, null, fill, font, XlAlign.Center);   // chỉ áp style và viền
            if (!v.HasValue) return;

            double x = Math.Round(v.Value, 2, MidpointRounding.AwayFromZero);
            bool nguyen = Math.Abs(x - Math.Round(x)) < 0.005;
            string fmt = nguyen ? FmtNguyen : FmtThapPhan;

            IXLCell cell = s.Ws.Cell(r, c);
            cell.SetValue(x);
            cell.Style.NumberFormat.Format = fmt;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            s.Track(c, x.ToString(fmt, CultureInfo.InvariantCulture));
        }
    }
}
using System;
using System.Collections.Generic;
using System.Globalization;
using ClosedXML.Excel;
using EmrValidation.Core.BaoCao;

namespace EmrValidation.Excel
{
    /// <summary>
    /// Ghi BÁO CÁO CHI PHÍ THEO LOẠI HÌNH KCB VÀ MỨC HƯỞNG: &lt;ten_goc&gt;[&lt;timestamp&gt;]_bao_cao_muc_huong.xlsx
    /// Một sheet BAO_CAO: hàng là chỉ tiêu, mỗi nhóm (loại hình × điều kiện mức hưởng) hai cột SỐ LƯỢNG và TỔNG TIỀN.
    /// Không có cột tổng cộng vì hồ sơ thỏa nhiều nhóm được tính ở từng nhóm.
    /// </summary>
    public static class BaoCaoMucHuongExcelWriter
    {
        private const string FmtNguyen = "#,##0";
        private const string FmtThapPhan = "#,##0.00";

        private delegate double? LayDong(NhomMucHuong n, bool laTien);

        public static string Write(string excelFile, BaoCaoMucHuong bc)
        {
            var wb = new XLWorkbook();
            string now = XlKit.Now();

            int soCot = 2 + 2 * bc.Nhom.Count;
            var hdr = new List<string> { "STT", "NỘI DUNG" };
            foreach (NhomMucHuong n in bc.Nhom)
            {
                hdr.Add("SỐ LƯỢNG");
                hdr.Add("TỔNG TIỀN (ĐỒNG)");
            }

            var s = new XlSheet(wb.Worksheets.Add("BAO_CAO"), hdr);
            s.Title("BÁO CÁO CHI PHÍ BHYT THEO LOẠI HÌNH KCB VÀ MỨC HƯỞNG  –  " + now, soCot, 28);

            // Hàng tiêu đề: dòng 2 là tên nhóm (gộp 2 cột), dòng 3 là SỐ LƯỢNG / TỔNG TIỀN
            s.Header(2, 1, "STT");
            s.Header(3, 1, "");
            s.Ws.Range(2, 1, 3, 1).Merge();
            s.Header(2, 2, "NỘI DUNG");
            s.Header(3, 2, "");
            s.Ws.Range(2, 2, 3, 2).Merge();
            for (int i = 0; i < bc.Nhom.Count; i++)
            {
                int c = 3 + 2 * i;
                s.Header(2, c, bc.Nhom[i].TieuDe);
                s.Header(2, c + 1, "");
                s.Ws.Range(2, c, 2, c + 1).Merge();
                s.Header(3, c, "SỐ LƯỢNG");
                s.Header(3, c + 1, "TỔNG TIỀN (ĐỒNG)");
            }
            s.RowHeight(2, 32);
            s.RowHeight(3, 24);

            // Các dòng chỉ tiêu (giống bảng báo cáo từng khoa; dòng 1 thêm tiền BHYT chi trả T_BHTT)
            int r = 4;
            GhiDong(s, ref r, "1", "Lượt KCB (tiền: BHYT chi trả T_BHTT)", bc, (n, tien) => tien ? n.TienBhtt : (double?)n.Luot);
            GhiDong(s, ref r, "2", "Tiền thuốc", bc, (n, tien) => tien ? n.TienThuoc : (double?)null);
            GhiDong(s, ref r, "3", "Xét nghiệm", bc, (n, tien) => tien ? n.XetNghiem.Tien : n.XetNghiem.SoLuong);
            GhiDong(s, ref r, "4", "CĐHA", bc, (n, tien) => tien ? n.CDHA.Tien : n.CDHA.SoLuong);
            GhiDong(s, ref r, "4.1", "    Trong đó: CT", bc, (n, tien) => tien ? n.CT.Tien : n.CT.SoLuong);
            GhiDong(s, ref r, "4.2", "    Trong đó: MRI", bc, (n, tien) => tien ? n.MRI.Tien : n.MRI.SoLuong);
            GhiDong(s, ref r, "5", "Giường bệnh", bc, (n, tien) => tien ? n.GiuongBenh.Tien : n.GiuongBenh.SoLuong);
            GhiDong(s, ref r, "5.1", "Tổng số ngày điều trị", bc, (n, tien) => tien ? (double?)null : n.TongNgayDtri);
            GhiDong(s, ref r, "6", "Thủ thuật", bc, (n, tien) => tien ? n.ThuThuat.Tien : n.ThuThuat.SoLuong);
            GhiDong(s, ref r, "7", "Phẫu thuật", bc, (n, tien) => tien ? n.PhauThuat.Tien : n.PhauThuat.SoLuong);
            GhiDong(s, ref r, "8", "Vật tư thanh toán kèm PTTT", bc, (n, tien) => tien ? n.VtytKemPttt.Tien : n.VtytKemPttt.SoLuong);

            // Ghi chú
            r++;
            s.Note(r++, soCot, "Loại hình KCB: " + bc.LoaiHinhText + "  |  Mức hưởng (T_BHTT / T_TONGCHI_BH x 100, làm tròn 2 số lẻ): " + bc.MucHuongText);
            s.Note(r++, soCot, "Mỗi nhóm = một loại hình KCB x một nhóm điều kiện mức hưởng (\",\" là VÀ, \";\" là HOẶC); hồ sơ thỏa nhiều nhóm được tính ở từng nhóm, không có cột tổng cộng.");
            s.Note(r++, soCot, "Hồ sơ nhiều MA_LOAI_KCB (cách nhau \";\"): lấy mã sau cùng. Không chia theo khoa; dòng XML3 tính theo MA_LK của hồ sơ thỏa điều kiện.");
            s.Note(r++, soCot, string.Format(CultureInfo.InvariantCulture,
                "XML1: {0} hồ sơ; {1} hồ sơ có T_TONGCHI_BH bằng 0 hoặc trống nên không tính được mức hưởng (bị loại khi có lọc mức hưởng).",
                bc.SoXml1, bc.SoXml1KhongTinhDuocMucHuong));

            s.Finish(3);

            // Độ rộng cột nhóm cố định (tiêu đề nhóm gộp 2 cột nên không tự co theo chữ)
            s.Ws.Column(1).Width = 7;
            for (int i = 0; i < bc.Nhom.Count; i++)
            {
                s.Ws.Column(3 + 2 * i).Width = 14;
                s.Ws.Column(4 + 2 * i).Width = 20;
            }

            string outFile = XlKit.OutPath(excelFile, "bao_cao_muc_huong");
            wb.SaveAs(outFile);
            return outFile;
        }

        /// <summary>Một dòng chỉ tiêu: STT, nội dung, rồi với mỗi nhóm (số lượng, tiền). Giá trị null thì để ô trống.</summary>
        private static void GhiDong(XlSheet s, ref int r, string stt, string noiDung, BaoCaoMucHuong bc, LayDong lay)
        {
            s.Cell(r, 1, stt, XlSheet.FillEven, XlFont.Data, XlAlign.Center);
            s.Cell(r, 2, noiDung, XlSheet.FillEven, XlFont.Data, XlAlign.Left);
            for (int i = 0; i < bc.Nhom.Count; i++)
            {
                GhiSo(s, r, 3 + 2 * i, lay(bc.Nhom[i], false));
                GhiSo(s, r, 4 + 2 * i, lay(bc.Nhom[i], true));
            }
            r++;
        }

        private static void GhiSo(XlSheet s, int r, int c, double? v)
        {
            s.Cell(r, c, null, XlSheet.FillEven, XlFont.Data, XlAlign.Center);   // chỉ áp style và viền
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
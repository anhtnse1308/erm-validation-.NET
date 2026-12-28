using System;
using System.Collections.Generic;
using System.Globalization;
using EmrValidation.Core.Helpers;
using EmrValidation.Core.Models;

namespace EmrValidation.Core.BaoCao
{
    /// <summary>
    /// Điều kiện mức hưởng (%). Cách ghi: "," là VÀ, ";" là HOẶC.
    /// VD ">=50,&lt;=80;95" = (từ 50 đến 80) HOẶC (bằng 95). Mỗi điều kiện: &gt;=, &lt;=, &gt;, &lt;, = hoặc một số đơn (= số đó).
    /// Số thập phân dùng dấu "." (VD 79.5). Rỗng = không lọc theo mức hưởng.
    /// </summary>
    public sealed class DieuKienMucHuong
    {
        private sealed class Term
        {
            public string Op;
            public double Value;
        }

        private readonly List<List<Term>> _nhom = new List<List<Term>>();

        /// <summary>Văn bản của từng nhóm HOẶC, VD "&gt;=50,&lt;=80" và "95".</summary>
        public readonly List<string> TenNhom = new List<string>();

        /// <summary>Số nhóm HOẶC; 0 = không lọc.</summary>
        public int SoNhom { get { return _nhom.Count; } }

        /// <exception cref="FormatException">Cách ghi không hợp lệ.</exception>
        public static DieuKienMucHuong Parse(string text)
        {
            var dk = new DieuKienMucHuong();
            string s = (text ?? "").Replace("≥", ">=").Replace("≤", "<=").Replace("%", "")
                                   .Replace(" ", "").Replace("\t", "");
            if (s.Length == 0) return dk;

            foreach (string nhomText in s.Split(';'))
            {
                if (nhomText.Length == 0)
                    throw new FormatException("Có nhóm điều kiện trống (dấu \";\" thừa hoặc đứng ở đầu/cuối).");

                var terms = new List<Term>();
                foreach (string t in nhomText.Split(','))
                {
                    if (t.Length == 0)
                        throw new FormatException("Có điều kiện trống (dấu \",\" thừa) trong \"" + nhomText + "\".");
                    terms.Add(ParseTerm(t));
                }
                dk._nhom.Add(terms);
                dk.TenNhom.Add(nhomText);
            }
            return dk;
        }

        private static Term ParseTerm(string t)
        {
            string op = "=";
            string rest = t;
            foreach (string o in new[] { ">=", "<=", "==", ">", "<", "=" })
            {
                if (t.StartsWith(o, StringComparison.Ordinal))
                {
                    op = o == "==" ? "=" : o;
                    rest = t.Substring(o.Length);
                    break;
                }
            }

            double v;
            if (!double.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                throw new FormatException("Điều kiện không hợp lệ: \"" + t +
                    "\" (VD đúng: >=80, <=80, 95; số thập phân dùng dấu \".\").");
            return new Term { Op = op, Value = v };
        }

        /// <summary>
        /// Mức hưởng <paramref name="phanTram"/> có thỏa nhóm HOẶC thứ <paramref name="nhom"/> không
        /// (mọi điều kiện VÀ trong nhóm đều đúng). So sánh sau khi làm tròn mức hưởng đến 2 số lẻ.
        /// </summary>
        public bool Thoa(int nhom, double phanTram)
        {
            double x = Math.Round(phanTram, 2, MidpointRounding.AwayFromZero);
            foreach (Term t in _nhom[nhom])
            {
                bool ok;
                switch (t.Op)
                {
                    case ">=": ok = x >= t.Value - 1e-9; break;
                    case "<=": ok = x <= t.Value + 1e-9; break;
                    case ">": ok = x > t.Value + 1e-9; break;
                    case "<": ok = x < t.Value - 1e-9; break;
                    default: ok = Math.Abs(x - Math.Round(t.Value, 2, MidpointRounding.AwayFromZero)) < 0.0005; break;
                }
                if (!ok) return false;
            }
            return true;
        }
    }

    /// <summary>Một nhóm của báo cáo: một loại hình KCB × một nhóm điều kiện mức hưởng.</summary>
    public sealed class NhomMucHuong
    {
        /// <summary>Mã MA_LOAI_KCB của nhóm; "" = tất cả loại hình.</summary>
        public string LoaiHinh { get; private set; }

        /// <summary>Điều kiện mức hưởng của nhóm (VD "&gt;=50,&lt;=80"); "" = mọi mức.</summary>
        public string MucHuong { get; private set; }

        /// <summary>Chỉ số nhóm HOẶC trong <see cref="DieuKienMucHuong"/>.</summary>
        internal int MucIndex { get; private set; }

        // XML1
        public int Luot;
        public double TienBhtt;
        public double TienThuoc;
        public double TongNgayDtri;

        // XML3
        public readonly SoLieu XetNghiem = new SoLieu();
        public readonly SoLieu CDHA = new SoLieu();
        public readonly SoLieu CT = new SoLieu();
        public readonly SoLieu MRI = new SoLieu();
        public readonly SoLieu GiuongBenh = new SoLieu();
        public readonly SoLieu ThuThuat = new SoLieu();
        public readonly SoLieu PhauThuat = new SoLieu();
        public readonly SoLieu VtytKemPttt = new SoLieu();

        internal NhomMucHuong(string loaiHinh, string mucHuong, int mucIndex)
        {
            LoaiHinh = loaiHinh;
            MucHuong = mucHuong;
            MucIndex = mucIndex;
        }

        /// <summary>Tiêu đề cột nhóm, VD "Loại hình 01 | Mức hưởng &gt;=50,&lt;=80".</summary>
        public string TieuDe
        {
            get
            {
                return (LoaiHinh.Length > 0 ? "Loại hình " + LoaiHinh : "Mọi loại hình")
                     + "  |  "
                     + (MucHuong.Length > 0 ? "Mức hưởng " + MucHuong : "Mọi mức hưởng");
            }
        }
    }

    /// <summary>Kết quả báo cáo chi phí theo loại hình KCB và mức hưởng.</summary>
    public sealed class BaoCaoMucHuong
    {
        /// <summary>Các nhóm theo thứ tự: loại hình (như nhập), trong mỗi loại hình là các nhóm mức hưởng (như nhập).</summary>
        public readonly List<NhomMucHuong> Nhom = new List<NhomMucHuong>();

        public string LoaiHinhText = "";
        public string MucHuongText = "";

        public int SoXml1;

        /// <summary>Hồ sơ có T_TONGCHI_BH bằng 0 hoặc trống nên không tính được mức hưởng (bị loại khi có lọc mức hưởng).</summary>
        public int SoXml1KhongTinhDuocMucHuong;
    }

    /// <summary>
    /// Tính BÁO CÁO CHI PHÍ theo loại hình KCB và mức hưởng từ XML1, XML3.
    /// Mức hưởng (%) = T_BHTT / T_TONGCHI_BH × 100 của từng hồ sơ XML1.
    /// Hồ sơ có nhiều MA_LOAI_KCB (cách nhau ";") lấy mã sau cùng. Không chia theo khoa.
    /// Hồ sơ thỏa nhiều nhóm thì được tính ở từng nhóm.
    /// </summary>
    public static class TinhBaoCaoMucHuong
    {
        /// <summary>Tách các mã loại hình KCB cách nhau ";" (hoặc ","), chuẩn hóa "3" thành "03", bỏ trùng. Rỗng = tất cả.</summary>
        public static List<string> ChuanHoaLoaiHinh(string text)
        {
            var ds = new List<string>();
            foreach (string x in (text ?? "").Split(new[] { ';', ',' }))
            {
                string m = ChuanLoai(x.Trim());
                if (m.Length > 0 && !ds.Contains(m)) ds.Add(m);
            }
            return ds;
        }

        public static BaoCaoMucHuong Tinh(IEnumerable<BhytBase> xml1, IEnumerable<BhytBase> xml3,
                                          IList<string> loaiHinh, DieuKienMucHuong mucHuong)
        {
            var bc = new BaoCaoMucHuong();
            bc.LoaiHinhText = loaiHinh.Count == 0 ? "Tất cả" : string.Join(";", loaiHinh);
            bc.MucHuongText = mucHuong.SoNhom == 0 ? "Mọi mức" : string.Join(";", mucHuong.TenNhom);

            // Nhóm = loại hình × nhóm mức hưởng
            IList<string> dsLoai = loaiHinh.Count == 0 ? new List<string> { "" } : loaiHinh;
            int soMuc = Math.Max(1, mucHuong.SoNhom);
            foreach (string loai in dsLoai)
            {
                for (int m = 0; m < soMuc; m++)
                    bc.Nhom.Add(new NhomMucHuong(loai, mucHuong.SoNhom == 0 ? "" : mucHuong.TenNhom[m], m));
            }

            // MA_LK → các nhóm mà hồ sơ thỏa, để gán dòng XML3
            var lkNhom = new Dictionary<string, List<NhomMucHuong>>(StringComparer.Ordinal);

            // ---------------- XML1 ----------------
            foreach (BhytBase b in xml1)
            {
                var r = b as Bang1_TongHop;
                if (r == null) continue;
                bc.SoXml1++;

                string lk = (r.MA_LK ?? "").Trim();
                string loai = ChuanLoai(MaCuoi(r.MA_LOAI_KCB));
                double tBhtt = So(r.T_BHTT);
                double tongChi = So(r.T_TONGCHI_BH);
                double? phanTram = tongChi > 0 ? tBhtt / tongChi * 100.0 : (double?)null;

                if (mucHuong.SoNhom > 0 && !phanTram.HasValue)
                {
                    bc.SoXml1KhongTinhDuocMucHuong++;
                    continue;
                }

                List<NhomMucHuong> thoa = null;
                foreach (NhomMucHuong n in bc.Nhom)
                {
                    if (n.LoaiHinh.Length > 0 && n.LoaiHinh != loai) continue;
                    if (mucHuong.SoNhom > 0 && !mucHuong.Thoa(n.MucIndex, phanTram.Value)) continue;

                    n.Luot++;
                    n.TienBhtt += tBhtt;
                    n.TienThuoc += So(r.T_THUOC);
                    n.TongNgayDtri += So(r.SO_NGAY_DTRI);

                    if (thoa == null) thoa = new List<NhomMucHuong>();
                    thoa.Add(n);
                }
                if (thoa == null) continue;

                List<NhomMucHuong> cu;
                if (lkNhom.TryGetValue(lk, out cu))
                {
                    foreach (NhomMucHuong n in thoa)
                        if (!cu.Contains(n)) cu.Add(n);
                }
                else
                {
                    lkNhom[lk] = thoa;
                }
            }

            // ---------------- XML3 ----------------
            foreach (BhytBase b in xml3)
            {
                var r = b as Bang3_DVKT_VTYT;
                if (r == null) continue;

                List<NhomMucHuong> nhom;
                if (!lkNhom.TryGetValue((r.MA_LK ?? "").Trim(), out nhom)) continue;

                foreach (NhomMucHuong n in nhom) CongXml3(n, r);
            }

            return bc;
        }

        /// <summary>Cộng một dòng XML3 vào các chỉ tiêu của nhóm (cùng quy tắc với báo cáo khoa).</summary>
        private static void CongXml3(NhomMucHuong n, Bang3_DVKT_VTYT r)
        {
            double sl = So(r.SO_LUONG);
            double tien = So(r.T_BHTT);
            long? nhom = ParseHelper.ToInt(r.MA_NHOM);
            string maMay = (r.MA_MAY ?? "").Trim();

            if (nhom == 1) n.XetNghiem.Cong(sl, tien);
            if (nhom == 2 || nhom == 3)
            {
                n.CDHA.Cong(sl, tien);
                if (maMay.StartsWith("CL.", StringComparison.OrdinalIgnoreCase)) n.CT.Cong(sl, tien);
                if (maMay.StartsWith("MRI.", StringComparison.OrdinalIgnoreCase)) n.MRI.Cong(sl, tien);
            }
            if (nhom == 15) n.GiuongBenh.Cong(sl, tien);
            if (nhom == 18) n.ThuThuat.Cong(sl, tien);
            if (nhom == 8) n.PhauThuat.Cong(sl, tien);
            if ((r.MA_VAT_TU ?? "").Trim().Length > 0 && (r.MA_DICH_VU ?? "").Trim().Length > 0)
                n.VtytKemPttt.Cong(sl, tien);
        }

        /// <summary>Mã sau cùng khác rỗng trong chuỗi nhiều mã cách nhau ";"; không có thì "".</summary>
        private static string MaCuoi(string value)
        {
            string[] parts = ParseHelper.SplitList(value);
            for (int i = parts.Length - 1; i >= 0; i--)
                if (parts[i].Length > 0) return parts[i];
            return "";
        }

        /// <summary>Mã loại KCB một chữ số ("3") được coi như "03".</summary>
        private static string ChuanLoai(string ma)
        {
            if (ma.Length == 1 && char.IsDigit(ma[0])) return "0" + ma;
            return ma;
        }

        /// <summary>Chuỗi → số; rỗng hoặc sai định dạng tính là 0.</summary>
        private static double So(string value)
        {
            double? d = ParseHelper.ToFloat(value);
            if (!d.HasValue || double.IsNaN(d.Value) || double.IsInfinity(d.Value)) return 0;
            return d.Value;
        }
    }
}
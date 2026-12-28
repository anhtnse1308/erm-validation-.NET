using System;
using System.Collections.Generic;
using System.Linq;
using EmrValidation.Core.Helpers;
using EmrValidation.Core.Models;

namespace EmrValidation.Core.BaoCao
{
    /// <summary>Một khoa trong danh mục mã khoa của XML3 (tài liệu yêu cầu phần mềm tổng hợp BHYT BVQY4).</summary>
    public sealed class KhoaInfo
    {
        public string MaKhoa { get; private set; }
        public string KyHieu { get; private set; }
        public string Ten { get; private set; }
        public bool LaKhoaNgoai { get; private set; }

        public KhoaInfo(string maKhoa, string kyHieu, string ten, bool laKhoaNgoai)
        {
            MaKhoa = maKhoa;
            KyHieu = kyHieu;
            Ten = ten;
            LaKhoaNgoai = laKhoaNgoai;
        }
    }

    /// <summary>Danh mục 12 mã khoa; báo cáo chi tiết nội trú dùng 10 khoa (bỏ K01 và K02).</summary>
    public static class DanhMucKhoa
    {
        public static readonly IList<KhoaInfo> TatCa = new List<KhoaInfo>
        {
            new KhoaInfo("K01",     "KB", "KB - Khoa Khám bệnh", false),
            new KhoaInfo("K02",     "CC", "CC - Khoa Cấp cứu", false),
            new KhoaInfo("K03",     "A1", "A1 - Khoa Nội tổng hợp", false),
            new KhoaInfo("K1415",   "A2", "A2 - Khoa Thần kinh - Tâm thần", false),
            new KhoaInfo("K0735",   "A3", "A3 - Nội thận - Lọc máu", false),
            new KhoaInfo("K1631",   "A4", "A4 - Khoa YHCT - PHCN", false),
            new KhoaInfo("K111309", "A5", "A5 - Khoa Truyền Nhiễm - Da liễu - Dị ứng", false),
            new KhoaInfo("K24",     "B1", "B1 - Khoa Chấn thương Chỉnh hình", true),
            new KhoaInfo("K19",     "B2", "B2 - Khoa Ngoại tổng hợp", true),
            new KhoaInfo("K282930", "B3", "B3 - Khoa Chuyên khoa", true),
            new KhoaInfo("K2718",   "B4", "B4 - Khoa Phụ sản - Nhi", true),
            new KhoaInfo("K26",     "B5", "B5 - Gây mê Hồi sức", false),
        };

        /// <summary>Khoa giả cho mã khoa ngoài danh mục (sheet KHAC).</summary>
        public static readonly KhoaInfo Khac = new KhoaInfo("", "KHAC", "KHÁC - mã khoa ngoài danh mục", true);

        private static readonly Dictionary<string, KhoaInfo> _theoMa = TaoTheoMa();

        private static Dictionary<string, KhoaInfo> TaoTheoMa()
        {
            var d = new Dictionary<string, KhoaInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (KhoaInfo k in TatCa) d[k.MaKhoa] = k;
            return d;
        }

        /// <summary>Tìm khoa theo mã (không phân biệt hoa thường); null nếu không có trong danh mục.</summary>
        public static KhoaInfo Tim(string maKhoa)
        {
            KhoaInfo k;
            return _theoMa.TryGetValue((maKhoa ?? "").Trim(), out k) ? k : null;
        }

        /// <summary>K01 (KB) và K02 (CC): có trong danh mục nhưng không lập báo cáo chi tiết nội trú.</summary>
        public static bool LaKbCc(string maKhoa)
        {
            string m = (maKhoa ?? "").Trim();
            return m.Equals("K01", StringComparison.OrdinalIgnoreCase)
                || m.Equals("K02", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>10 khoa lập báo cáo chi tiết nội trú, theo thứ tự ký hiệu A1..A5, B1..B5.</summary>
        public static IList<KhoaInfo> NoiTru
        {
            get
            {
                var ds = new List<KhoaInfo>();
                foreach (KhoaInfo k in TatCa)
                    if (!LaKbCc(k.MaKhoa)) ds.Add(k);
                return ds;
            }
        }
    }

    /// <summary>Số lượng và tiền BHYT của một chỉ tiêu lấy từ XML3.</summary>
    public sealed class SoLieu
    {
        public double SoLuong;
        public double Tien;

        public void Cong(double soLuong, double tien)
        {
            SoLuong += soLuong;
            Tien += tien;
        }

        public bool CoDuLieu
        {
            get { return SoLuong != 0 || Tien != 0; }
        }
    }

    /// <summary>Một dòng ngoại trú theo MA_LOAI_KCB (01, 08, 02, 05 hoặc "Khác").</summary>
    public sealed class DongLoaiKcb
    {
        public string Ma;
        public string NoiDung;
        public int Luot;
        public double Tien;
    }

    /// <summary>Một dòng điều trị ngoại trú (02) theo khoa.</summary>
    public sealed class DongTheoKhoa
    {
        public string Ten;
        public int Luot;
        public double Tien;
    }

    /// <summary>Phần I: tổng hợp tiền BHYT chi trả và số lượt KCB toàn bệnh viện (nguồn XML1).</summary>
    public sealed class TongHopBenhVien
    {
        /// <summary>Theo thứ tự: 01, 08, 02, 05, Khác (các mã còn lại, khác 03 và 09).</summary>
        public readonly List<DongLoaiKcb> NgoaiTru = new List<DongLoaiKcb>();

        /// <summary>Điều trị ngoại trú (02) chia theo khoa; chỉ gồm khoa có lượt KCB.</summary>
        public readonly List<DongTheoKhoa> NgoaiTru02TheoKhoa = new List<DongTheoKhoa>();

        public int NoiTruLuot;
        public double NoiTruTien;

        public int NgoaiTruLuot
        {
            get { int n = 0; foreach (DongLoaiKcb d in NgoaiTru) n += d.Luot; return n; }
        }

        public double NgoaiTruTien
        {
            get { double t = 0; foreach (DongLoaiKcb d in NgoaiTru) t += d.Tien; return t; }
        }

        public int TongLuot { get { return NgoaiTruLuot + NoiTruLuot; } }
        public double TongTien { get { return NgoaiTruTien + NoiTruTien; } }
    }

    /// <summary>
    /// Phần II: các chỉ tiêu chi tiết của một khoa, cho nội trú (NoiTru = true, sheet ...NT)
    /// hoặc ngoại trú (NoiTru = false, sheet ...NGT).
    /// </summary>
    public sealed class BaoCaoKhoa
    {
        public KhoaInfo Khoa { get; private set; }

        /// <summary>true: hồ sơ nội trú (loại KCB sau cùng = 03 hoặc 09); false: hồ sơ ngoại trú (khác 03 và 09).</summary>
        public bool NoiTru { get; private set; }

        // XML1 (Luot: lượt KCB nội trú hoặc lượt điều trị ngoại trú tùy NoiTru)
        public int Luot;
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

        /// <summary>Các mã khoa ngoài danh mục đã gặp (chỉ dùng cho khoa "KHAC").</summary>
        public readonly HashSet<string> MaNgoaiDanhMuc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public BaoCaoKhoa(KhoaInfo khoa, bool noiTru)
        {
            Khoa = khoa;
            NoiTru = noiTru;
        }

        public bool CoDuLieu
        {
            get
            {
                return Luot != 0 || TienThuoc != 0 || TongNgayDtri != 0
                    || XetNghiem.CoDuLieu || CDHA.CoDuLieu || CT.CoDuLieu || MRI.CoDuLieu
                    || GiuongBenh.CoDuLieu || ThuThuat.CoDuLieu || PhauThuat.CoDuLieu || VtytKemPttt.CoDuLieu;
            }
        }
    }

    /// <summary>Kết quả báo cáo chi phí BHYT.</summary>
    public sealed class BaoCaoChiPhi
    {
        public readonly TongHopBenhVien TongHop = new TongHopBenhVien();

        /// <summary>Nội trú: 10 khoa theo thứ tự A1..A5, B1..B5 (luôn đủ 10, khoa không có số liệu thì bằng 0).</summary>
        public readonly List<BaoCaoKhoa> Khoa = new List<BaoCaoKhoa>();

        /// <summary>Nội trú: số liệu của các mã khoa ngoài danh mục (kể cả MA_KHOA trống).</summary>
        public BaoCaoKhoa Khac = new BaoCaoKhoa(DanhMucKhoa.Khac, true);

        /// <summary>Ngoại trú: 12 khoa theo thứ tự danh mục (KB, CC, A1..A5, B1..B5), luôn đủ 12.</summary>
        public readonly List<BaoCaoKhoa> KhoaNgoaiTru = new List<BaoCaoKhoa>();

        /// <summary>Ngoại trú: số liệu của các mã khoa ngoài danh mục (kể cả MA_KHOA trống).</summary>
        public BaoCaoKhoa KhacNgoaiTru = new BaoCaoKhoa(DanhMucKhoa.Khac, false);

        /// <summary>Báo cáo cộng dồn: danh sách file báo cáo đã cộng (rỗng với báo cáo thường).</summary>
        public readonly List<string> NguonCongDon = new List<string>();

        public int SoXml1;
        public int SoXml3;

        /// <summary>Dòng XML3 bị bỏ vì MA_LK không có trong XML1.</summary>
        public int SoXml3KhongCoHoSo;

        /// <summary>Nội trú: hồ sơ (XML1) và dòng XML3 thuộc khoa K01/K02, không đưa vào báo cáo khoa nội trú.</summary>
        public int SoXml1KhoaKbCc;
        public int SoXml3KhoaKbCc;

        /// <summary>Dòng XML3 nội trú (không thuộc K02) không có MA_KHOA_RV trong XML7 nên tính theo MA_KHOA của dòng.</summary>
        public int SoXml3NoiTruKhongCoKhoaRv;
    }

    /// <summary>
    /// Tính BÁO CÁO CHI PHÍ BHYT từ XML1 và XML3.
    /// Quy ước: hồ sơ có nhiều MA_LOAI_KCB hoặc MA_KHOA (cách nhau ";") thì lấy mã SAU CÙNG.
    /// </summary>
    public static class TinhBaoCaoChiPhi
    {
        /// <summary>Loại KCB nội trú: 03 và 09.</summary>
        private static bool LaNoiTru(string loai)
        {
            return loai == "03" || loai == "09";
        }

        /// <param name="xml1">Các dòng XML1 (Bang1_TongHop).</param>
        /// <param name="xml3">
        /// Các dòng XML3 (Bang3_DVKT_VTYT). Mỗi dòng được tính vào nội trú hoặc ngoại trú theo hồ sơ (MA_LK)
        /// trong XML1; MA_LK không có trong XML1 thì bỏ.
        /// </param>
        /// <param name="xml7">
        /// Các dòng XML7 (Bang7_GiayRaVien), có thể null. Chi phí nội trú ở XML3 (trừ dòng thuộc khoa K02) được tính
        /// cho khoa ra viện MA_KHOA_RV của hồ sơ trong XML7; hồ sơ không có MA_KHOA_RV thì giữ MA_KHOA của dòng XML3.
        /// </param>
        public static BaoCaoChiPhi Tinh(IEnumerable<BhytBase> xml1, IEnumerable<BhytBase> xml3,
                                        IEnumerable<BhytBase> xml7 = null)
        {
            BaoCaoChiPhi bc = TaoTrong();

            var khoaNoiTru = new Dictionary<string, BaoCaoKhoa>(StringComparer.OrdinalIgnoreCase);
            foreach (BaoCaoKhoa bk in bc.Khoa) khoaNoiTru[bk.Khoa.MaKhoa] = bk;

            var khoaNgoaiTru = new Dictionary<string, BaoCaoKhoa>(StringComparer.OrdinalIgnoreCase);
            foreach (BaoCaoKhoa bk in bc.KhoaNgoaiTru) khoaNgoaiTru[bk.Khoa.MaKhoa] = bk;

            // Các dòng ngoại trú theo MA_LOAI_KCB (thứ tự do TaoTrong: 01, 08, 02, 05, Khác)
            DongLoaiKcb dong01 = bc.TongHop.NgoaiTru[0];
            DongLoaiKcb dong08 = bc.TongHop.NgoaiTru[1];
            DongLoaiKcb dong02 = bc.TongHop.NgoaiTru[2];
            DongLoaiKcb dong05 = bc.TongHop.NgoaiTru[3];
            DongLoaiKcb dongKhac = bc.TongHop.NgoaiTru[4];

            // Ngoại trú 02 theo khoa: khóa là MaKhoa trong danh mục, "" là khoa ngoài danh mục
            var ngoaiTru02 = new Dictionary<string, DongTheoKhoa>(StringComparer.OrdinalIgnoreCase);

            var noiTruLk = new HashSet<string>(StringComparer.Ordinal);
            var ngoaiTruLk = new HashSet<string>(StringComparer.Ordinal);

            // ---------------- XML1 ----------------
            foreach (BhytBase b in xml1)
            {
                var r = b as Bang1_TongHop;
                if (r == null) continue;
                bc.SoXml1++;

                string lk = (r.MA_LK ?? "").Trim();
                string loai = ChuanLoai(MaCuoi(r.MA_LOAI_KCB));
                string khoa = MaCuoi(r.MA_KHOA);
                double tBhtt = So(r.T_BHTT);

                if (LaNoiTru(loai))
                {
                    bc.TongHop.NoiTruLuot++;
                    bc.TongHop.NoiTruTien += tBhtt;
                    noiTruLk.Add(lk);

                    // Nội trú: khoa là mã ĐẦU TIÊN khác K01, K02 trong MA_KHOA (VD K01;K19;K26 → K19)
                    bool chiKbCc;
                    string khoaNt = KhoaNoiTru(r.MA_KHOA, out chiKbCc);

                    BaoCaoKhoa bk;
                    if (chiKbCc)
                    {
                        bc.SoXml1KhoaKbCc++;
                    }
                    else if (khoaNoiTru.TryGetValue(khoaNt, out bk))
                    {
                        CongXml1(bk, r);
                    }
                    else
                    {
                        bc.Khac.MaNgoaiDanhMuc.Add(khoaNt.Length == 0 ? "(trống)" : khoaNt);
                        CongXml1(bc.Khac, r);
                    }
                }
                else
                {
                    ngoaiTruLk.Add(lk);

                    DongLoaiKcb dong;
                    switch (loai)
                    {
                        case "01": dong = dong01; break;
                        case "08": dong = dong08; break;
                        case "02": dong = dong02; break;
                        case "05": dong = dong05; break;
                        default: dong = dongKhac; break;
                    }
                    dong.Luot++;
                    dong.Tien += tBhtt;

                    BaoCaoKhoa bkn;
                    if (!khoaNgoaiTru.TryGetValue(khoa, out bkn))
                    {
                        bkn = bc.KhacNgoaiTru;
                        bkn.MaNgoaiDanhMuc.Add(khoa.Length == 0 ? "(trống)" : khoa);
                    }
                    CongXml1(bkn, r);

                    if (loai == "02")
                    {
                        KhoaInfo ki = DanhMucKhoa.Tim(khoa);
                        string key = ki != null ? ki.MaKhoa : "";
                        DongTheoKhoa dk;
                        if (!ngoaiTru02.TryGetValue(key, out dk))
                        {
                            dk = new DongTheoKhoa { Ten = ki != null ? ki.Ten : "Khác (khoa ngoài danh mục)" };
                            ngoaiTru02[key] = dk;
                        }
                        dk.Luot++;
                        dk.Tien += tBhtt;
                    }
                }
            }

            // Ngoại trú 02 theo khoa: theo thứ tự danh mục, "Khác" ở cuối
            foreach (KhoaInfo k in DanhMucKhoa.TatCa)
            {
                DongTheoKhoa dk;
                if (ngoaiTru02.TryGetValue(k.MaKhoa, out dk)) bc.TongHop.NgoaiTru02TheoKhoa.Add(dk);
            }
            DongTheoKhoa dkKhac;
            if (ngoaiTru02.TryGetValue("", out dkKhac)) bc.TongHop.NgoaiTru02TheoKhoa.Add(dkKhac);

            // ---------------- XML7: MA_LK → MA_KHOA_RV (khoa ra viện) ----------------
            var khoaRvTheoLk = new Dictionary<string, string>(StringComparer.Ordinal);
            if (xml7 != null)
            {
                foreach (BhytBase b in xml7)
                {
                    var r = b as Bang7_GiayRaVien;
                    if (r == null) continue;
                    string rv = (r.MA_KHOA_RV ?? "").Trim();
                    if (rv.Length == 0) continue;
                    string lk = (r.MA_LK ?? "").Trim();
                    if (!khoaRvTheoLk.ContainsKey(lk)) khoaRvTheoLk[lk] = rv;   // nhiều dòng cùng MA_LK: lấy dòng đầu có MA_KHOA_RV
                }
            }

            // ---------------- XML3 ----------------
            foreach (BhytBase b in xml3)
            {
                var r = b as Bang3_DVKT_VTYT;
                if (r == null) continue;
                bc.SoXml3++;

                string lk = (r.MA_LK ?? "").Trim();
                bool noiTru = noiTruLk.Contains(lk);
                if (!noiTru && !ngoaiTruLk.Contains(lk))
                {
                    bc.SoXml3KhongCoHoSo++;
                    continue;
                }

                string khoa = MaCuoi(r.MA_KHOA);
                BaoCaoKhoa bk;
                if (noiTru)
                {
                    // Chi phí nội trú: trừ dòng thuộc khoa K02, tính cho khoa ra viện (XML7 MA_KHOA_RV, lấy mã đầu tiên
                    // khác K01, K02). Hồ sơ không có MA_KHOA_RV thì giữ MA_KHOA của dòng XML3.
                    string khoaTinh = khoa;
                    if (!khoa.Equals("K02", StringComparison.OrdinalIgnoreCase))
                    {
                        string rv;
                        string khoaRv = "";
                        bool chiKbCcRv = false;
                        if (khoaRvTheoLk.TryGetValue(lk, out rv)) khoaRv = KhoaNoiTru(rv, out chiKbCcRv);
                        if (chiKbCcRv)
                        {
                            bc.SoXml3KhoaKbCc++;
                            continue;
                        }
                        if (khoaRv.Length > 0) khoaTinh = khoaRv;
                        else bc.SoXml3NoiTruKhongCoKhoaRv++;
                    }

                    if (!khoaNoiTru.TryGetValue(khoaTinh, out bk))
                    {
                        if (DanhMucKhoa.LaKbCc(khoaTinh))
                        {
                            bc.SoXml3KhoaKbCc++;
                            continue;
                        }
                        bk = bc.Khac;
                        bk.MaNgoaiDanhMuc.Add(khoaTinh.Length == 0 ? "(trống)" : khoaTinh);
                    }
                }
                else
                {
                    if (!khoaNgoaiTru.TryGetValue(khoa, out bk))
                    {
                        bk = bc.KhacNgoaiTru;
                        bk.MaNgoaiDanhMuc.Add(khoa.Length == 0 ? "(trống)" : khoa);
                    }
                }

                CongXml3(bk, r);
            }

            return bc;
        }

        /// <summary>Cộng một hồ sơ XML1 vào khoa: lượt, tiền thuốc, số ngày điều trị.</summary>
        private static void CongXml1(BaoCaoKhoa bk, Bang1_TongHop r)
        {
            bk.Luot++;
            bk.TienThuoc += So(r.T_THUOC);
            bk.TongNgayDtri += So(r.SO_NGAY_DTRI);
        }

        /// <summary>Cộng một dòng XML3 vào các chỉ tiêu của khoa theo MA_NHOM, MA_MAY, MA_VAT_TU, MA_DICH_VU.</summary>
        private static void CongXml3(BaoCaoKhoa bk, Bang3_DVKT_VTYT r)
        {
            double sl = So(r.SO_LUONG);
            double tien = So(r.T_BHTT);
            long? nhom = ParseHelper.ToInt(r.MA_NHOM);
            string maMay = (r.MA_MAY ?? "").Trim();

            if (nhom == 1) bk.XetNghiem.Cong(sl, tien);
            if (nhom == 2 || nhom == 3)
            {
                bk.CDHA.Cong(sl, tien);
                if (maMay.StartsWith("CL.", StringComparison.OrdinalIgnoreCase)) bk.CT.Cong(sl, tien);
                if (maMay.StartsWith("MRI.", StringComparison.OrdinalIgnoreCase)) bk.MRI.Cong(sl, tien);
            }
            if (nhom == 15) bk.GiuongBenh.Cong(sl, tien);
            if (nhom == 18) bk.ThuThuat.Cong(sl, tien);
            if (nhom == 8) bk.PhauThuat.Cong(sl, tien);
            if ((r.MA_VAT_TU ?? "").Trim().Length > 0 && (r.MA_DICH_VU ?? "").Trim().Length > 0)
                bk.VtytKemPttt.Cong(sl, tien);
        }

        /// <summary>
        /// Báo cáo rỗng (mọi số bằng 0) với đầy đủ cấu trúc: 5 dòng ngoại trú, 10 khoa nội trú, 12 khoa ngoại trú.
        /// Dùng làm khung cho Tinh, cho bộ đọc file báo cáo và cho cộng dồn.
        /// </summary>
        public static BaoCaoChiPhi TaoTrong()
        {
            var bc = new BaoCaoChiPhi();
            foreach (KhoaInfo k in DanhMucKhoa.NoiTru) bc.Khoa.Add(new BaoCaoKhoa(k, true));
            foreach (KhoaInfo k in DanhMucKhoa.TatCa) bc.KhoaNgoaiTru.Add(new BaoCaoKhoa(k, false));

            bc.TongHop.NgoaiTru.Add(TaoDong("01", "Khám bệnh (01)"));
            bc.TongHop.NgoaiTru.Add(TaoDong("08", "Điều trị ngoại trú lọc máu (08)"));
            bc.TongHop.NgoaiTru.Add(TaoDong("02", "Điều trị ngoại trú (phần lớn A4, có thể lấy theo khoa) (02)"));
            bc.TongHop.NgoaiTru.Add(TaoDong("05", "Điều trị ngoại trú các bệnh dài ngày (05)"));
            bc.TongHop.NgoaiTru.Add(TaoDong("", "Khác (các mã loại KCB còn lại, khác 03 và 09)"));
            return bc;
        }

        private static DongLoaiKcb TaoDong(string ma, string noiDung)
        {
            return new DongLoaiKcb { Ma = ma, NoiDung = noiDung };
        }

        /// <summary>
        /// Khoa của hồ sơ nội trú: mã ĐẦU TIÊN khác K01 và K02 trong chuỗi nhiều mã cách nhau ";"
        /// (K02;K03 → K03; K01;K02;K19;K26 → K19). Trả về "" nếu không có mã nào; chiKbCc = true khi
        /// có mã nhưng toàn là K01/K02 (không đưa vào báo cáo khoa nội trú).
        /// </summary>
        private static string KhoaNoiTru(string value, out bool chiKbCc)
        {
            bool coKbCc = false;
            foreach (string ma in ParseHelper.SplitList(value))
            {
                if (ma.Length == 0) continue;
                if (DanhMucKhoa.LaKbCc(ma)) { coKbCc = true; continue; }
                chiKbCc = false;
                return ma;
            }
            chiKbCc = coKbCc;
            return "";
        }

        /// <summary>Mã sau cùng khác rỗng trong chuỗi nhiều mã cách nhau ";" (VD "01;03" → "03"); không có thì "".</summary>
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

    /// <summary>Cộng dồn nhiều báo cáo chi phí (VD báo cáo từng tuần) thành một báo cáo.</summary>
    public static class CongDonBaoCao
    {
        /// <summary>Cộng toàn bộ số liệu của <paramref name="nguon"/> vào <paramref name="dich"/>.</summary>
        public static void Cong(BaoCaoChiPhi dich, BaoCaoChiPhi nguon)
        {
            // Phần I
            for (int i = 0; i < dich.TongHop.NgoaiTru.Count; i++)
            {
                dich.TongHop.NgoaiTru[i].Luot += nguon.TongHop.NgoaiTru[i].Luot;
                dich.TongHop.NgoaiTru[i].Tien += nguon.TongHop.NgoaiTru[i].Tien;
            }
            dich.TongHop.NoiTruLuot += nguon.TongHop.NoiTruLuot;
            dich.TongHop.NoiTruTien += nguon.TongHop.NoiTruTien;

            // Ngoại trú 02 theo khoa: gộp theo tên khoa, file nào thiếu khoa thì tính 0
            foreach (DongTheoKhoa s in nguon.TongHop.NgoaiTru02TheoKhoa)
            {
                DongTheoKhoa d = dich.TongHop.NgoaiTru02TheoKhoa.FirstOrDefault(
                    x => string.Equals(x.Ten, s.Ten, StringComparison.OrdinalIgnoreCase));
                if (d == null)
                {
                    d = new DongTheoKhoa { Ten = s.Ten };
                    dich.TongHop.NgoaiTru02TheoKhoa.Add(d);
                }
                d.Luot += s.Luot;
                d.Tien += s.Tien;
            }
            List<DongTheoKhoa> sapXep = dich.TongHop.NgoaiTru02TheoKhoa.OrderBy(x => ThuTuKhoa(x.Ten)).ToList();
            dich.TongHop.NgoaiTru02TheoKhoa.Clear();
            dich.TongHop.NgoaiTru02TheoKhoa.AddRange(sapXep);

            // Phần II: hai báo cáo cùng dựng từ TaoTrong nên cùng số khoa, cùng thứ tự
            for (int i = 0; i < dich.Khoa.Count; i++) CongKhoa(dich.Khoa[i], nguon.Khoa[i]);
            for (int i = 0; i < dich.KhoaNgoaiTru.Count; i++) CongKhoa(dich.KhoaNgoaiTru[i], nguon.KhoaNgoaiTru[i]);
            CongKhoa(dich.Khac, nguon.Khac);
            CongKhoa(dich.KhacNgoaiTru, nguon.KhacNgoaiTru);

            dich.SoXml1 += nguon.SoXml1;
            dich.SoXml3 += nguon.SoXml3;
            dich.SoXml3KhongCoHoSo += nguon.SoXml3KhongCoHoSo;
            dich.SoXml1KhoaKbCc += nguon.SoXml1KhoaKbCc;
            dich.SoXml3KhoaKbCc += nguon.SoXml3KhoaKbCc;
        }

        private static void CongKhoa(BaoCaoKhoa d, BaoCaoKhoa s)
        {
            d.Luot += s.Luot;
            d.TienThuoc += s.TienThuoc;
            d.TongNgayDtri += s.TongNgayDtri;
            d.XetNghiem.Cong(s.XetNghiem.SoLuong, s.XetNghiem.Tien);
            d.CDHA.Cong(s.CDHA.SoLuong, s.CDHA.Tien);
            d.CT.Cong(s.CT.SoLuong, s.CT.Tien);
            d.MRI.Cong(s.MRI.SoLuong, s.MRI.Tien);
            d.GiuongBenh.Cong(s.GiuongBenh.SoLuong, s.GiuongBenh.Tien);
            d.ThuThuat.Cong(s.ThuThuat.SoLuong, s.ThuThuat.Tien);
            d.PhauThuat.Cong(s.PhauThuat.SoLuong, s.PhauThuat.Tien);
            d.VtytKemPttt.Cong(s.VtytKemPttt.SoLuong, s.VtytKemPttt.Tien);
            d.MaNgoaiDanhMuc.UnionWith(s.MaNgoaiDanhMuc);
        }

        /// <summary>Thứ tự khoa theo danh mục; khoa ngoài danh mục ("Khác") ở cuối.</summary>
        private static int ThuTuKhoa(string ten)
        {
            for (int i = 0; i < DanhMucKhoa.TatCa.Count; i++)
                if (string.Equals(DanhMucKhoa.TatCa[i].Ten, ten, StringComparison.OrdinalIgnoreCase)) return i;
            return int.MaxValue;
        }
    }
}
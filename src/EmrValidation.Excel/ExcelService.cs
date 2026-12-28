using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using EmrValidation.Core.Helpers;
using EmrValidation.Core.Models;

namespace EmrValidation.Excel
{
    /// <summary>Kết quả đọc file Excel BHYT.</summary>
    public class ExcelReadResult
    {
        /// <summary>Tên sheet (XML1, XML2...) → danh sách model, theo thứ tự sheet trong file.</summary>
        public Dictionary<string, List<BhytBase>> AllObjects { get; private set; }

        /// <summary>Lỗi validate dạng "XML3 - Row 5 - nội dung lỗi" (không trùng lặp, giữ thứ tự).</summary>
        public List<string> Errors { get; private set; }

        public ExcelReadResult()
        {
            AllObjects = new Dictionary<string, List<BhytBase>>();
            Errors = new List<string>();
        }
    }

    /// <summary>Dữ liệu một sheet sau khi đọc: tên cột + các dòng (số dòng Excel, giá trị).</summary>
    internal sealed class SheetData
    {
        public List<string> Headers = new List<string>();
        public List<KeyValuePair<int, Dictionary<string, string>>> Rows = new List<KeyValuePair<int, Dictionary<string, string>>>();
    }

    /// <summary>Đọc file Excel BHYT (nhiều sheet XML) thành các model (tương đương services/excel_service.py).</summary>
    public static class ExcelService
    {
        /// <summary>
        /// Đọc toàn bộ các sheet có tên nằm trong <see cref="SheetClassMap"/>.
        /// Mọi giá trị được đọc dưới dạng chuỗi; dòng 1 là tiêu đề; dòng dữ liệu đánh số từ 2.
        /// </summary>
        public static ExcelReadResult ReadExcel(string excelFile)
        {
            return ReadExcel(excelFile, null, true);
        }

        /// <summary>
        /// Như <see cref="ReadExcel(string)"/> nhưng chỉ đọc các sheet trong <paramref name="chiDocSheet"/>
        /// (null = đọc hết) và cho phép bỏ qua validate từng dòng (validate = false thì Errors rỗng).
        /// Dùng cho luồng chỉ cần vài sheet (VD báo cáo chi phí: XML1, XML3) để đọc nhanh hơn.
        /// </summary>
        public static ExcelReadResult ReadExcel(string excelFile, ICollection<string> chiDocSheet, bool validate)
        {
            var result = new ExcelReadResult();
            var seen = new HashSet<string>();

            using (XLWorkbook wb = MoWorkbook(excelFile))
            {
                foreach (IXLWorksheet ws in wb.Worksheets)
                {
                    Func<BhytBase> factory;
                    if (!SheetClassMap.Factories.TryGetValue(ws.Name, out factory))
                        continue;
                    if (chiDocSheet != null && !chiDocSheet.Contains(ws.Name))
                        continue;

                    // Chỉ đọc các cột có header trùng tên field của model
                    var validFields = new HashSet<string>(factory().FieldNames);

                    var objects = new List<BhytBase>();
                    foreach (var rowData in ReadRows(ws, validFields))
                    {
                        BhytBase obj = factory();
                        obj.LoadFrom(rowData.Value);
                        objects.Add(obj);

                        if (!validate) continue;

                        foreach (string err in obj.Validate())
                        {
                            string line = string.Format("{0} - Row {1} - {2}", ws.Name, rowData.Key, err);
                            if (seen.Add(line)) result.Errors.Add(line);
                        }
                    }
                    result.AllObjects[ws.Name] = objects;
                }
            }
            return result;
        }

        /// <summary>
        /// Mở file Excel: đọc vào bộ nhớ ở chế độ chia sẻ (vẫn đọc được khi file đang mở trong Excel),
        /// bỏ autofilter trong BẢN SAO trong bộ nhớ rồi mới nạp vào ClosedXML. Lý do: ClosedXML 0.95.4 ném
        /// NotSupportedException khi một cột autofilter trộn lọc thường và lọc theo nhóm ngày; autofilter
        /// không ảnh hưởng dữ liệu ô. File gốc không bị thay đổi.
        /// </summary>
        internal static XLWorkbook MoWorkbook(string excelFile)
        {
            byte[] bytes;
            using (var fs = new FileStream(excelFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                bytes = new byte[fs.Length];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int n = fs.Read(bytes, offset, bytes.Length - offset);
                    if (n <= 0) break;
                    offset += n;
                }
            }

            // Chỉ chép lại zip để bỏ autofilter khi file có autofilter (kiểm tra nhanh, không giải nén sheet dữ liệu);
            // file không có autofilter thì nạp thẳng.
            byte[] dung = bytes;
            bool daBo = false;
            if (CoAutoFilter(bytes))
            {
                try
                {
                    dung = BoAutoFilter(bytes);
                    daBo = true;
                }
                catch (InvalidDataException)
                {
                    dung = bytes;   // không phải zip hợp lệ: để ClosedXML tự báo lỗi
                }
            }

            try
            {
                return new XLWorkbook(new MemoryStream(dung));
            }
            catch (NotSupportedException e) when (!daBo && e.Message.IndexOf("autofilter", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // Dự phòng: file có autofilter mà phép kiểm tra nhanh không thấy
                return new XLWorkbook(new MemoryStream(BoAutoFilter(bytes)));
            }
        }

        /// <summary>
        /// Kiểm tra nhanh file xlsx có autofilter không, chỉ đọc xl/workbook.xml và xl/tables/*.xml (rất nhỏ):
        /// sheet có autofilter thì Excel luôn ghi tên định nghĩa ẩn _xlnm._FilterDatabase vào workbook.xml;
        /// autofilter của table nằm trong chính file table.
        /// </summary>
        private static bool CoAutoFilter(byte[] bytes)
        {
            try
            {
                using (var src = new MemoryStream(bytes))
                using (var zin = new ZipArchive(src, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in zin.Entries)
                    {
                        string name = entry.FullName;
                        bool workbook = name.Equals("xl/workbook.xml", StringComparison.OrdinalIgnoreCase);
                        bool table = name.StartsWith("xl/tables/", StringComparison.OrdinalIgnoreCase)
                                  && name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
                        if (!workbook && !table) continue;

                        string text;
                        using (var rd = new StreamReader(entry.Open(), Encoding.UTF8))
                            text = rd.ReadToEnd();

                        if (workbook && text.IndexOf("_FilterDatabase", StringComparison.Ordinal) >= 0) return true;
                        if (table && text.IndexOf("autoFilter", StringComparison.Ordinal) >= 0) return true;
                    }
                }
                return false;
            }
            catch (InvalidDataException)
            {
                return false;
            }
        }

        private static readonly Regex AutoFilterRx = new Regex(
            @"<(?:\w+:)?autoFilter\b[^>]*?/>|<(?:\w+:)?autoFilter\b[^>]*>.*?</(?:\w+:)?autoFilter>",
            RegexOptions.Singleline | RegexOptions.Compiled);

        /// <summary>
        /// Bỏ autofilter của sheet (xl/worksheets/*.xml) và của table (xl/tables/*.xml) trong nội dung xlsx.
        /// Chạy theo luồng, sheet lớn chỉ xử lý phần đuôi sau &lt;/sheetData&gt; nên rất nhanh.
        /// </summary>
        private static byte[] BoAutoFilter(byte[] bytes)
        {
            using (var dst = new MemoryStream())
            {
                using (var src = new MemoryStream(bytes))
                using (var zin = new ZipArchive(src, ZipArchiveMode.Read))
                using (var zout = new ZipArchive(dst, ZipArchiveMode.Create, true))
                {
                    foreach (ZipArchiveEntry entry in zin.Entries)
                    {
                        string name = entry.FullName;
                        bool xml = name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
                        bool sheet = xml && name.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase);
                        bool table = xml && name.StartsWith("xl/tables/", StringComparison.OrdinalIgnoreCase);

                        ZipArchiveEntry o = zout.CreateEntry(name, CompressionLevel.Fastest);
                        using (Stream si = entry.Open())
                        using (Stream so = o.Open())
                        {
                            if (sheet)
                            {
                                CopyBoAutoFilterSheet(si, so);
                            }
                            else if (table)
                            {
                                var ms = new MemoryStream();
                                si.CopyTo(ms);
                                var utf8 = new UTF8Encoding(false);
                                byte[] kq = utf8.GetBytes(AutoFilterRx.Replace(utf8.GetString(ms.ToArray()), ""));
                                so.Write(kq, 0, kq.Length);
                            }
                            else
                            {
                                si.CopyTo(so);
                            }
                        }
                    }
                }
                return dst.ToArray();
            }
        }

        /// <summary>
        /// Chép một sheet xml, chỉ giữ lại ~4-8MB cuối để bỏ autofilter (nằm sau &lt;/sheetData&gt;);
        /// phần dữ liệu ô phía trước được chép nguyên.
        /// </summary>
        private static void CopyBoAutoFilterSheet(Stream si, Stream so)
        {
            const int Giu = 4 * 1024 * 1024;
            var buf = new byte[1 << 20];
            var giu = new MemoryStream();
            bool daGhi = false;
            int n;
            while ((n = si.Read(buf, 0, buf.Length)) > 0)
            {
                giu.Write(buf, 0, n);
                if (giu.Length > 2L * Giu)
                {
                    byte[] all = giu.ToArray();
                    int ghi = all.Length - Giu;
                    so.Write(all, 0, ghi);
                    daGhi = true;
                    giu = new MemoryStream();
                    giu.Write(all, ghi, Giu);
                }
            }

            byte[] tail = giu.ToArray();
            int start = ViTriCuoi(tail, "</sheetData>");
            if (start < 0) start = ViTriCuoi(tail, "<sheetData/>");
            if (start < 0) start = daGhi ? tail.Length : 0;   // sheet nhỏ (chưa cắt) thì xử lý cả file

            so.Write(tail, 0, start);
            if (start < tail.Length)
            {
                var utf8 = new UTF8Encoding(false);
                byte[] kq = utf8.GetBytes(AutoFilterRx.Replace(utf8.GetString(tail, start, tail.Length - start), ""));
                so.Write(kq, 0, kq.Length);
            }
        }

        /// <summary>Vị trí xuất hiện CUỐI của chuỗi ASCII trong mảng byte; -1 nếu không có.</summary>
        private static int ViTriCuoi(byte[] hay, string needle)
        {
            byte[] nd = Encoding.ASCII.GetBytes(needle);
            for (int i = hay.Length - nd.Length; i >= 0; i--)
            {
                if (hay[i] != nd[0]) continue;
                bool ok = true;
                for (int j = 1; j < nd.Length; j++)
                {
                    if (hay[i + j] != nd[j]) { ok = false; break; }
                }
                if (ok) return i;
            }
            return -1;
        }

        /// <summary>
        /// Đọc các dòng dữ liệu của sheet: (số dòng Excel, tên cột → giá trị).
        /// Chỉ đọc những cột có header (dòng 1) trùng tên field trong <paramref name="validFields"/>;
        /// các cột khác (sai tên, thừa, nằm lệch vị trí) bị bỏ qua hoàn toàn.
        /// Giữ cả dòng trống ở giữa (để số dòng khớp file gốc).
        /// </summary>
        private static IEnumerable<KeyValuePair<int, Dictionary<string, string>>> ReadRows(
            IXLWorksheet ws, ICollection<string> validFields)
        {
            return ReadSheet(ws, name => validFields.Contains(name)).Rows;
        }

        /// <summary>
        /// Đọc một sheet: tiêu đề ở dòng 1 (chỉ giữ cột có tên thỏa <paramref name="accept"/>, trùng tên lấy cột đầu),
        /// dữ liệu từ dòng 2 đến dòng cuối, giữ cả dòng trống ở giữa.
        /// </summary>
        internal static SheetData ReadSheet(IXLWorksheet ws, Func<string, bool> accept)
        {
            var data = new SheetData();

            IXLCell lastCell = ws.LastCellUsed();
            if (lastCell == null) return data;

            int lastRow = lastCell.Address.RowNumber;

            // Bước 1: header (dòng 1)
            var headerByCol = new Dictionary<int, string>();
            var usedNames = new HashSet<string>();
            foreach (IXLCell cell in ws.Row(1).CellsUsed())
            {
                string name = CellText(cell);
                if (name.Length > 0 && accept(name) && usedNames.Add(name))
                {
                    headerByCol[cell.Address.ColumnNumber] = name;
                    data.Headers.Add(name);
                }
            }
            if (headerByCol.Count == 0) return data;

            // Bước 2: chỉ đọc các ô thuộc cột hợp lệ, gom theo dòng
            var rows = new Dictionary<int, Dictionary<int, string>>();
            foreach (IXLCell cell in ws.CellsUsed())
            {
                int r = cell.Address.RowNumber;
                int c = cell.Address.ColumnNumber;
                if (r == 1 || !headerByCol.ContainsKey(c)) continue;

                Dictionary<int, string> row;
                if (!rows.TryGetValue(r, out row))
                {
                    row = new Dictionary<int, string>();
                    rows[r] = row;
                }
                row[c] = CellText(cell, true);
            }

            for (int r = 2; r <= lastRow; r++)
            {
                var dict = new Dictionary<string, string>();
                Dictionary<int, string> cells;
                rows.TryGetValue(r, out cells);
                foreach (var h in headerByCol)
                {
                    string v = "";
                    if (cells != null) cells.TryGetValue(h.Key, out v);
                    dict[h.Value] = v ?? "";
                }
                data.Rows.Add(new KeyValuePair<int, Dictionary<string, string>>(r, dict));
            }
            return data;
        }

        /// <summary>
        /// Giá trị ô → chuỗi, giống cách pandas (dtype=str) đọc:
        /// số nguyên lưu dạng "20240101", số thực dạng "5.5", ngày dạng "2024-01-01 00:00:00".
        /// </summary>
        private static string CellText(IXLCell cell, bool applyNa = false)
        {
            try
            {
                if (cell.IsEmpty()) return "";
                switch (cell.DataType)
                {
                    case XLDataType.Number:
                        return NumberText(cell.GetDouble());
                    case XLDataType.DateTime:
                        return cell.GetDateTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                    case XLDataType.Boolean:
                        return cell.GetBoolean() ? "True" : "False";
                    default:
                        {
                            string text = cell.GetString() ?? "";
                            // pandas coi "NA", "N/A", "NULL", "nan", "None"... là ô trống
                            return applyNa && PandasNa.IsNa(text) ? "" : text;
                        }
                }
            }
            catch (Exception)
            {
                // Ô lỗi (#N/A, #REF!...) hoặc giá trị không đổi được sang chuỗi:
                // thử lấy giá trị thô, không được thì coi như ô trống
                try
                {
                    object v = cell.Value;
                    return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
                }
                catch (Exception)
                {
                    return "";
                }
            }
        }

        private static string NumberText(double d)
        {
            if (d == Math.Floor(d) && Math.Abs(d) < 1e15)
                return ((long)d).ToString(CultureInfo.InvariantCulture);
            return PyFormat.Str(d);
        }
    }
}
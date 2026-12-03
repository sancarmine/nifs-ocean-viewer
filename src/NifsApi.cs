// 국립수산과학원 어장환경관측자료 OpenAPI 클라이언트 + 데이터 스키마 + 표 변환
// C# 5 / .NET Framework 4.x (Windows 기본 내장 csc.exe로 빌드)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace NifsOceanViewer
{
    public enum FieldKind { Text, Number }

    public sealed class FieldDef
    {
        public readonly string Code;
        public readonly string Label;
        public readonly FieldKind Kind;

        public FieldDef(string code, string label, FieldKind kind)
        {
            Code = code; Label = label; Kind = kind;
        }
    }

    /// <summary>API 문서에 정의된 데이터셋(해수면/내수면)과 항목 정의</summary>
    public sealed class DatasetDef
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string ShortTitle;
        public readonly string NameField;
        public readonly string PointField;
        public readonly string LatField;
        public readonly string LonField;
        public readonly FieldDef[] Fields;

        public static readonly string[] DateParts = { "DATE_Y", "DATE_M", "DATE_D", "TIME_H", "TIME_I" };

        DatasetDef(string id, string title, string shortTitle, string nameField, string pointField,
                   string latField, string lonField, IEnumerable<FieldDef> fields)
        {
            Id = id; Title = title; ShortTitle = shortTitle;
            NameField = nameField; PointField = pointField; LatField = latField; LonField = lonField;
            Fields = fields.ToArray();
        }

        public FieldDef Field(string code) { return Fields.FirstOrDefault(f => f.Code == code); }
        public string NameLabel { get { return Field(NameField).Label; } }
        public override string ToString() { return Title; }

        static FieldDef T(string code, string label) { return new FieldDef(code, label, FieldKind.Text); }
        static FieldDef N(string code, string label) { return new FieldDef(code, label, FieldKind.Number); }
        static FieldDef[] SB(string code, string label)
        {
            return new[] { N(code + "_S", label + "-표층"), N(code + "_B", label + "-저층") };
        }
        static IEnumerable<FieldDef> Join(params FieldDef[][] parts) { return parts.SelectMany(p => p); }

        public static readonly DatasetDef Sea = new DatasetDef(
            "femoSeaList", "해수면 관측 정보", "해수면", "FISHERY", "LOCATION_POINT", "LATITUDE", "LONGITUDE",
            Join(
                new[] { T("FISHERY", "어장명"), N("LOCATION_POINT", "정점"), T("KIND", "어장종류"),
                        T("WEATHER", "기상"), T("LATITUDE", "위도"), T("LONGITUDE", "경도"), N("DEPTH", "수심") },
                SB("TEMP", "수온"), SB("SAL", "염분"), SB("PH", "수소이온농도"), SB("DO", "용존산소"),
                SB("COD", "화학적산소요구량"), SB("NH4_N", "암모니아성질소"), SB("NO3_N", "질산성질소"),
                SB("NO2_N", "아질산염질소"), SB("DIN", "용존무기질소"), SB("TN", "총질소"),
                SB("DIP", "용존무기인"), SB("TP", "총인"), SB("SIL", "규산규소"), SB("CHL", "클로로필a"),
                SB("SS", "부유물질"),
                new[] { N("M", "투명도") }));

        // 문서에는 CDT, CL 모두 '염분'으로 표기되어 있어 코드명을 덧붙여 구분
        public static readonly DatasetDef River = new DatasetDef(
            "femoRivList", "내수면 관측 정보", "내수면", "RIV_NM", "LOC_POINT", "LAT", "LON",
            Join(
                new[] { T("RIV_NM", "내수면 구역명"), N("LOC_POINT", "정점"), T("WEATHER", "기상"),
                        T("LAT", "위도"), T("LON", "경도"), N("DEPTH", "수심") },
                SB("TEMP", "수온"), SB("CDT", "염분(CDT)"), SB("CL", "염분(CL)"), SB("PH", "수소이온농도"),
                SB("DO", "용존산소"), SB("BOD", "생화학적산소요구량"), SB("COD", "화학적산소요구량"),
                SB("NH4_N", "암모니아성질소"), SB("NO3_N", "질산성질소"), SB("NO2_N", "아질산염질소"),
                SB("DIN", "용존무기질소"), SB("TN", "총질소"), SB("DIP", "용존무기인"), SB("TP", "총인"),
                SB("SIL", "규산규소"), SB("CHL", "클로로필a"), SB("SS", "부유물질"),
                new[] { N("M", "투명도") }));

        public static readonly DatasetDef[] All = { Sea, River };

        public static DatasetDef ById(string id) { return All.FirstOrDefault(d => d.Id == id); }

        /// <summary>항목 키를 보고 해수면/내수면 데이터인지 판별 (판별 불가 시 null)</summary>
        public static DatasetDef Detect(IEnumerable<Dictionary<string, object>> items)
        {
            foreach (var it in items)
            {
                if (it.ContainsKey("FISHERY") || it.ContainsKey("LOCATION_POINT")) return Sea;
                if (it.ContainsKey("RIV_NM") || it.ContainsKey("LOC_POINT")) return River;
            }
            return null;
        }
    }

    /// <summary>API 응답 항목 목록을 화면 표시용 DataTable로 변환</summary>
    public static class TableBuilder
    {
        public const string DateTimeCol = "DATETIME";
        public const string LatDecCol = "LAT_DEC";
        public const string LonDecCol = "LON_DEC";

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Regex NumRx = new Regex(@"\d+(?:\.\d+)?");

        public static DataTable Build(DatasetDef ds, IList<Dictionary<string, object>> items)
        {
            var table = new DataTable(ds.Id);
            table.Locale = Inv;

            // 숫자 항목이라도 숫자가 아닌 값(예: "<0.01")이 하나라도 있으면 원본 보존을 위해 문자열 컬럼으로 둔다
            Func<FieldDef, bool> numeric = f => f.Kind == FieldKind.Number && items.All(it =>
            {
                string s = Str(it, f.Code);
                double d;
                return IsMissing(s) || TryNum(s, out d);
            });

            Action<FieldDef> add = f =>
            {
                var dc = table.Columns.Add(f.Code, numeric(f) ? typeof(double) : typeof(string));
                dc.Caption = f.Label;
            };

            add(ds.Field(ds.NameField));
            add(ds.Field(ds.PointField));
            table.Columns.Add(DateTimeCol, typeof(DateTime)).Caption = "측정일시";
            foreach (var f in ds.Fields)
            {
                if (f.Code == ds.NameField || f.Code == ds.PointField) continue;
                add(f);
                if (f.Code == ds.LonField)
                {
                    table.Columns.Add(LatDecCol, typeof(double)).Caption = "위도(십진)";
                    table.Columns.Add(LonDecCol, typeof(double)).Caption = "경도(십진)";
                }
            }

            // 문서에 없는 항목이 응답에 포함되면 버리지 않고 뒤에 문자열 컬럼으로 추가
            var known = new HashSet<string>(ds.Fields.Select(f => f.Code).Concat(DatasetDef.DateParts));
            foreach (var key in items.SelectMany(it => it.Keys).Distinct())
            {
                if (known.Contains(key) || table.Columns.Contains(key)) continue;
                table.Columns.Add(key, typeof(string)).Caption = key;
            }

            table.BeginLoadData();
            foreach (var it in items)
            {
                var row = table.NewRow();
                foreach (DataColumn dc in table.Columns)
                {
                    object value;
                    switch (dc.ColumnName)
                    {
                        case DateTimeCol: value = (object)ParseDateTime(it) ?? DBNull.Value; break;
                        case LatDecCol: value = (object)ParseDms(Str(it, ds.LatField)) ?? DBNull.Value; break;
                        case LonDecCol: value = (object)ParseDms(Str(it, ds.LonField)) ?? DBNull.Value; break;
                        default:
                            string s = Str(it, dc.ColumnName);
                            if (dc.DataType == typeof(double))
                            {
                                double d;
                                value = !IsMissing(s) && TryNum(s, out d) ? (object)d : DBNull.Value;
                            }
                            else value = (object)s ?? DBNull.Value;
                            break;
                    }
                    row[dc] = value;
                }
                table.Rows.Add(row);
            }
            table.EndLoadData();
            return table;
        }

        public static string Str(Dictionary<string, object> item, string key)
        {
            object v;
            if (!item.TryGetValue(key, out v) || v == null) return null;
            string s = Convert.ToString(v, Inv).Trim();
            return s.Length == 0 ? null : s;
        }

        static bool IsMissing(string s) { return s == null || s == "-" || s == "--"; }

        static bool TryNum(string s, out double d)
        {
            return double.TryParse(s, NumberStyles.Float, Inv, out d);
        }

        static bool TryInt(Dictionary<string, object> item, string key, out int v)
        {
            double d;
            v = 0;
            string s = Str(item, key);
            if (s == null || !TryNum(s, out d)) return false;
            v = (int)d;
            return true;
        }

        public static DateTime? ParseDateTime(Dictionary<string, object> item)
        {
            int y, mo, d, h, mi;
            if (!TryInt(item, "DATE_Y", out y) || !TryInt(item, "DATE_M", out mo) || !TryInt(item, "DATE_D", out d))
                return null;
            if (y < 1900 || y > 2100 || mo < 1 || mo > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo)) return null;
            if (!TryInt(item, "TIME_H", out h) || h < 0 || h > 23) h = 0;
            if (!TryInt(item, "TIME_I", out mi) || mi < 0 || mi > 59) mi = 0;
            return new DateTime(y, mo, d, h, mi, 0);
        }

        /// <summary>"35°09´54˝" 같은 도·분·초 표기를 십진 도(35.165)로 변환</summary>
        public static double? ParseDms(string s)
        {
            if (s == null) return null;
            var ms = NumRx.Matches(s);
            if (ms.Count == 0 || ms.Count > 3) return null;
            double v = 0, div = 1;
            foreach (Match m in ms)
            {
                v += double.Parse(m.Value, Inv) / div;
                div *= 60;
            }
            if (s.TrimStart().StartsWith("-") || s.IndexOfAny(new[] { 'S', 'W', 's', 'w' }) >= 0) v = -v;
            return Math.Round(v, 6);
        }
    }

    public sealed class ApiResponse
    {
        public string Code;
        public string Message;
        public List<Dictionary<string, object>> Items = new List<Dictionary<string, object>>();

        public bool IsSuccess
        {
            get { return Code == "00" || (Code == null && Items.Count > 0); }
        }
    }

    public sealed class ApiException : Exception
    {
        public readonly string Code;
        public readonly string ServerMessage;

        public ApiException(string code, string serverMessage) : base(Describe(code, serverMessage))
        {
            Code = code; ServerMessage = serverMessage;
        }

        /// <summary>인증키 오류/파라미터 오류는 기간을 바꿔도 반복되므로 즉시 중단</summary>
        public bool IsFatal { get { return Code == "02" || Code == "04"; } }

        public static string Describe(string code, string msg)
        {
            string detail = "(" + (code ?? "?") + ": " + (msg ?? "응답 메시지 없음") + ")";
            switch (code)
            {
                case "02": return "인증키가 유효하지 않습니다. 국립수산과학원 홈페이지에서 발급받은 인증키를 확인해 주세요. " + detail;
                case "04": return "요청 파라미터가 올바르지 않습니다. " + detail;
                default: return "서버가 오류를 응답했습니다. " + detail;
            }
        }
    }

    public sealed class FetchProgress
    {
        public int Done;
        public int Total;
        public DateTime ChunkStart;
        public DateTime ChunkEnd;
    }

    public sealed class FetchOutcome
    {
        public List<Dictionary<string, object>> Items = new List<Dictionary<string, object>>();
        public List<string> Warnings = new List<string>();
        public int Requests;
    }

    public static class NifsClient
    {
        /// <summary>문서상의 요청 URL (서버가 /api/ 경로로 리다이렉트하며 자동으로 따라감)</summary>
        public static string BaseUrl = "https://www.nifs.go.kr/OpenAPI_json";
        public static int TimeoutMs = 60000;
        public const string UserAgent = "NifsOceanViewer/1.0";

        static void EnsureTls()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        public static string BuildUrl(string datasetId, string key, DateTime start, DateTime end)
        {
            return BaseUrl
                + "?id=" + Uri.EscapeDataString(datasetId)
                + "&key=" + Uri.EscapeDataString(key ?? "")
                + "&sdate=" + start.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
                + "&edate=" + end.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }

        /// <summary>검색 기간 최대 1년 제한에 맞춰 기간을 1년 단위 구간으로 분할</summary>
        public static List<Tuple<DateTime, DateTime>> SplitRange(DateTime start, DateTime end)
        {
            start = start.Date; end = end.Date;
            if (end < start) throw new ArgumentException("종료일이 시작일보다 빠릅니다.");
            var list = new List<Tuple<DateTime, DateTime>>();
            var s = start;
            while (s <= end)
            {
                var e = s.AddYears(1).AddDays(-1);
                if (e > end) e = end;
                list.Add(Tuple.Create(s, e));
                s = e.AddDays(1);
            }
            return list;
        }

        public static async Task<ApiResponse> FetchAsync(string datasetId, string key, DateTime start, DateTime end,
                                                         CancellationToken ct)
        {
            EnsureTls();
            var req = (HttpWebRequest)WebRequest.Create(BuildUrl(datasetId, key, start, end));
            req.Method = "GET";
            req.UserAgent = UserAgent;
            req.Accept = "application/json";
            req.AllowAutoRedirect = true;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                linked.CancelAfter(TimeoutMs);
                using (linked.Token.Register(() => req.Abort()))
                {
                    try
                    {
                        using (var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false))
                        using (var stream = resp.GetResponseStream())
                        using (var ms = new MemoryStream())
                        {
                            await stream.CopyToAsync(ms, 81920, linked.Token).ConfigureAwait(false);
                            return Parse(Decode(ms.ToArray(), resp.ContentType));
                        }
                    }
                    catch (WebException ex)
                    {
                        if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                        if (linked.IsCancellationRequested) throw new TimeoutException("서버 응답 시간이 초과되었습니다.");
                        var hr = ex.Response as HttpWebResponse;
                        if (hr != null)
                            throw new WebException("HTTP " + (int)hr.StatusCode + " " + hr.StatusDescription, ex);
                        throw;
                    }
                    catch (OperationCanceledException)
                    {
                        if (ct.IsCancellationRequested) throw;
                        throw new TimeoutException("서버 응답 시간이 초과되었습니다.");
                    }
                }
            }
        }

        /// <summary>기간을 1년 단위로 나눠 순차 조회 후 결과를 합친다</summary>
        public static async Task<FetchOutcome> FetchRangeAsync(DatasetDef ds, string key, DateTime start, DateTime end,
                                                               IProgress<FetchProgress> progress, CancellationToken ct)
        {
            var chunks = SplitRange(start, end);
            var outcome = new FetchOutcome();
            for (int i = 0; i < chunks.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var c = chunks[i];
                if (progress != null)
                    progress.Report(new FetchProgress { Done = i, Total = chunks.Count, ChunkStart = c.Item1, ChunkEnd = c.Item2 });

                var r = await FetchAsync(ds.Id, key, c.Item1, c.Item2, ct).ConfigureAwait(false);
                outcome.Requests++;
                outcome.Items.AddRange(r.Items);
                if (!r.IsSuccess)
                {
                    var ex = new ApiException(r.Code, r.Message);
                    if (ex.IsFatal) throw ex;
                    outcome.Warnings.Add(string.Format("{0:yyyy-MM-dd} ~ {1:yyyy-MM-dd}: {2}", c.Item1, c.Item2, ex.Message));
                }
            }
            if (progress != null)
                progress.Report(new FetchProgress { Done = chunks.Count, Total = chunks.Count, ChunkStart = start, ChunkEnd = end });
            return outcome;
        }

        static JavaScriptSerializer NewSerializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 };
        }

        public static ApiResponse Parse(string json)
        {
            string trimmed = (json ?? "").Trim();
            if (!trimmed.StartsWith("{"))
            {
                string snippet = trimmed.Length > 200 ? trimmed.Substring(0, 200) + "..." : trimmed;
                throw new FormatException("JSON 형식이 아닌 응답입니다: " + snippet);
            }

            var root = NewSerializer().DeserializeObject(trimmed) as Dictionary<string, object>;
            if (root == null) throw new FormatException("JSON 최상위 구조가 객체가 아닙니다.");

            var result = new ApiResponse();
            var header = Get(root, "header") as Dictionary<string, object>;
            if (header != null)
            {
                result.Code = AsString(Get(header, "resultCode"));
                result.Message = AsString(Get(header, "resultMsg") ?? Get(header, "resultMng"));
            }

            var body = Get(root, "body") as Dictionary<string, object>;
            object item = body != null ? Get(body, "item") : null;
            var single = item as Dictionary<string, object>;
            if (single != null)
            {
                result.Items.Add(single);
            }
            else if (item is IEnumerable && !(item is string))
            {
                foreach (var o in (IEnumerable)item)
                {
                    var d = o as Dictionary<string, object>;
                    if (d != null) result.Items.Add(d);
                }
            }
            return result;
        }

        /// <summary>API 응답과 동일한 형식으로 항목 목록을 JSON 직렬화 (다시 불러오기 가능)</summary>
        public static string Serialize(IList<Dictionary<string, object>> items)
        {
            var root = new Dictionary<string, object>
            {
                { "header", new Dictionary<string, object> { { "resultCode", "00" }, { "resultMsg", "success" } } },
                { "body", new Dictionary<string, object> { { "item", items } } }
            };
            return NewSerializer().Serialize(root);
        }

        public static string Decode(byte[] data, string contentType)
        {
            Encoding enc = null;
            if (!string.IsNullOrEmpty(contentType))
            {
                var m = Regex.Match(contentType, @"charset\s*=\s*""?([\w\-]+)", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    try { enc = Encoding.GetEncoding(m.Groups[1].Value); }
                    catch (ArgumentException) { }
                }
            }
            if (enc == null) enc = DetectEncoding(data);
            return enc.GetString(data).TrimStart('﻿');
        }

        /// <summary>BOM/UTF-8 유효성으로 판별, 아니면 EUC-KR(문서상 XML 인코딩)로 간주</summary>
        public static Encoding DetectEncoding(byte[] data)
        {
            if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) return Encoding.UTF8;
            try
            {
                new UTF8Encoding(false, true).GetString(data);
                return Encoding.UTF8;
            }
            catch (DecoderFallbackException)
            {
                return Encoding.GetEncoding(51949);
            }
        }

        static object Get(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) ? v : null;
        }

        static string AsString(object o)
        {
            return o == null ? null : Convert.ToString(o, CultureInfo.InvariantCulture);
        }
    }
}

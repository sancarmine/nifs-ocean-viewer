// Console test harness for NifsApi.cs (built by: .\build.ps1 -Test)
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NifsOceanViewer;

[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

static class ApiTests
{
    static int passes, failures;

    static void Check(bool cond, string name)
    {
        if (cond) { passes++; Console.WriteLine("  PASS " + name); }
        else { failures++; Console.WriteLine("  FAIL " + name); }
    }

    static void Run(string name, Action a)
    {
        Console.WriteLine("[" + name + "]");
        try { a(); }
        catch (Exception ex) { failures++; Console.WriteLine("  FAIL exception: " + ex); }
    }

    static int Main(string[] args)
    {
        string samples = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "samples";
        bool live = args.Contains("--live");

        Run("Sea sample from PDF", () => TestSeaSample(Path.Combine(samples, "sea_sample.json")));
        Run("River sample from PDF", () => TestRiverSample(Path.Combine(samples, "river_sample.json")));
        Run("Type inference / extra fields", TestTypeInference);
        Run("Range splitting (1-year limit)", TestSplit);
        Run("Mock server end-to-end", () => TestMock().Wait());
        if (live) Run("Live NIFS server (invalid key)", () => TestLive().Wait());

        Console.WriteLine();
        Console.WriteLine(string.Format("{0} passed, {1} failed", passes, failures));
        return failures == 0 ? 0 : 1;
    }

    static ApiResponse Load(string path)
    {
        return NifsClient.Parse(NifsClient.Decode(File.ReadAllBytes(path), null));
    }

    static void TestSeaSample(string path)
    {
        var r = Load(path);
        Check(r.IsSuccess && r.Code == "00" && r.Message == "success", "header parsed");
        Check(r.Items.Count == 2, "2 items");
        var ds = DatasetDef.Detect(r.Items);
        Check(ds == DatasetDef.Sea, "detected as sea dataset");
        var t = TableBuilder.Build(ds, r.Items);
        Check(t.Rows.Count == 2, "2 rows");
        Check(t.Columns[0].ColumnName == "FISHERY" && t.Columns[1].ColumnName == "LOCATION_POINT"
              && t.Columns[2].ColumnName == TableBuilder.DateTimeCol, "key columns first");
        Check(!t.Columns.Contains("DATE_Y") && !t.Columns.Contains("TIME_I"), "date parts folded into DATETIME");
        Check(t.Columns["TEMP_S"].DataType == typeof(double), "TEMP_S numeric");
        Check((double)t.Rows[0]["TEMP_S"] == 18.22 && (double)t.Rows[1]["SS_B"] == 194.5, "numeric values");
        Check((DateTime)t.Rows[0][TableBuilder.DateTimeCol] == new DateTime(2020, 10, 17, 11, 51, 0), "datetime 2020-10-17 11:51");
        Check((string)t.Rows[0]["FISHERY"] == "함평" && (string)t.Rows[0]["WEATHER"] == "구름조금", "Korean text intact");
        double lat = (double)t.Rows[0][TableBuilder.LatDecCol], lon = (double)t.Rows[0][TableBuilder.LonDecCol];
        Check(Math.Abs(lat - (35 + 9 / 60.0 + 54 / 3600.0)) < 1e-5 && Math.Abs(lon - (126 + 17 / 60.0 + 32 / 3600.0)) < 1e-5,
              "DMS -> decimal degrees");
        Check(t.Columns["TEMP_S"].Caption == "수온-표층" && t.Columns["M"].Caption == "투명도", "Korean captions");
        int expectedCols = DatasetDef.Sea.Fields.Length + 3;
        Check(t.Columns.Count == expectedCols, "column count " + t.Columns.Count + " == " + expectedCols);

        // round trip through Serialize
        var again = NifsClient.Parse(NifsClient.Serialize(r.Items));
        Check(again.IsSuccess && again.Items.Count == 2 && (string)again.Items[1]["SS_B"] == "194.50", "JSON save/load round trip");
    }

    static void TestRiverSample(string path)
    {
        var r = Load(path);
        var ds = DatasetDef.Detect(r.Items);
        Check(ds == DatasetDef.River, "detected as river dataset");
        var t = TableBuilder.Build(ds, r.Items);
        Check(t.Rows.Count == 2, "2 rows");
        Check(t.Columns["CL_S"].DataType == typeof(double), "CL_S numeric despite nulls");
        Check(t.Rows[0]["CL_S"] == DBNull.Value && (double)t.Rows[1]["CL_S"] == 44.3, "null -> empty, value kept");
        Check(t.Rows[1]["DEPTH"] == DBNull.Value, "null DEPTH");
        Check((DateTime)t.Rows[0][TableBuilder.DateTimeCol] == new DateTime(2020, 10, 30, 15, 0, 0), "TIME_I '0' -> 15:00");
        Check(t.Rows[1]["CHL_S"] == DBNull.Value, "missing key -> empty");
        Check(t.Columns["CDT_S"].Caption == "염분(CDT)-표층", "CDT caption disambiguated");
    }

    static void TestTypeInference()
    {
        var items = new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { { "FISHERY", "A" }, { "TEMP_S", "<0.01" }, { "SAL_S", "-" },
                                             { "DATE_Y", "2024" }, { "DATE_M", "1" }, { "DATE_D", "5" } },
            new Dictionary<string, object> { { "FISHERY", "B" }, { "TEMP_S", "3.5" }, { "SAL_S", "31.2" },
                                             { "NEW_FIELD", "x" }, { "DATE_Y", "2024" }, { "DATE_M", "13" }, { "DATE_D", "1" } }
        };
        var t = TableBuilder.Build(DatasetDef.Sea, items);
        Check(t.Columns["TEMP_S"].DataType == typeof(string) && (string)t.Rows[0]["TEMP_S"] == "<0.01",
              "non-numeric value keeps column as text (lossless)");
        Check(t.Columns["SAL_S"].DataType == typeof(double) && t.Rows[0]["SAL_S"] == DBNull.Value, "'-' treated as missing");
        Check(t.Columns.Contains("NEW_FIELD") && (string)t.Rows[1]["NEW_FIELD"] == "x", "undocumented field preserved");
        Check((DateTime)t.Rows[0][TableBuilder.DateTimeCol] == new DateTime(2024, 1, 5), "date without time");
        Check(t.Rows[1][TableBuilder.DateTimeCol] == DBNull.Value, "invalid month -> empty datetime");
    }

    static void TestSplit()
    {
        var c = NifsClient.SplitRange(new DateTime(2020, 1, 1), new DateTime(2022, 6, 30));
        Check(c.Count == 3, "2.5 years -> 3 chunks");
        Check(c[0].Item1 == new DateTime(2020, 1, 1) && c[0].Item2 == new DateTime(2020, 12, 31), "chunk 1");
        Check(c[2].Item1 == new DateTime(2022, 1, 1) && c[2].Item2 == new DateTime(2022, 6, 30), "chunk 3");
        Check(NifsClient.SplitRange(new DateTime(2023, 5, 10), new DateTime(2024, 5, 9)).Count == 1, "exactly 1 year -> 1 chunk");
        var two = NifsClient.SplitRange(new DateTime(2023, 5, 10), new DateTime(2024, 5, 10));
        Check(two.Count == 2 && two[1].Item1 == two[1].Item2, "1 year + 1 day -> 2 chunks");
        var leap = NifsClient.SplitRange(new DateTime(2020, 2, 29), new DateTime(2025, 3, 1));
        bool contiguous = true;
        for (int i = 1; i < leap.Count; i++) contiguous &= leap[i].Item1 == leap[i - 1].Item2.AddDays(1);
        Check(contiguous && leap[0].Item1 == new DateTime(2020, 2, 29) && leap.Last().Item2 == new DateTime(2025, 3, 1),
              "leap-day start: contiguous, no gaps");
        Check(leap.All(x => x.Item2 < x.Item1.AddYears(1)), "every chunk within 1 year");
        Check(NifsClient.SplitRange(new DateTime(2024, 3, 1), new DateTime(2024, 3, 1)).Count == 1, "single day");
    }

    const string GoodKey = "AbC+/=&% 123";

    static string Item(string ymd)
    {
        return "{\"FISHERY\":\"함평\",\"LOCATION_POINT\":\"1\",\"DATE_Y\":\"" + ymd.Substring(0, 4) +
               "\",\"DATE_M\":\"" + ymd.Substring(4, 2) + "\",\"DATE_D\":\"" + ymd.Substring(6, 2) +
               "\",\"TIME_H\":\"9\",\"TIME_I\":\"5\",\"TEMP_S\":\"12.5\"}";
    }

    static async Task TestMock()
    {
        using (var server = new MockServer())
        {
            server.Handler = q =>
            {
                if (!q.ContainsKey("key") || q["key"] != GoodKey)
                    return "{\"header\":{\"resultCode\":\"02\",\"resultMsg\":\"invalid license\"},\"body\":{}}";
                if (q["id"] != "femoSeaList")
                    return "{\"header\":{\"resultCode\":\"04\",\"resultMsg\":\"check parameter\"},\"body\":{}}";
                if (q["sdate"].StartsWith("2021"))
                    return "{\"header\":{\"resultCode\":\"03\",\"resultMsg\":\"no data\"},\"body\":{}}";
                if (q["sdate"].StartsWith("2019"))
                {
                    Thread.Sleep(2000);
                    return "{\"header\":{\"resultCode\":\"00\",\"resultMsg\":\"success\"},\"body\":{}}";
                }
                return "{\"header\":{\"resultCode\":\"00\",\"resultMsg\":\"success\"},\"body\":{\"item\":[" +
                       Item(q["sdate"]) + "," + Item(q["edate"]) + "]}}";
            };
            string savedBase = NifsClient.BaseUrl;
            int savedTimeout = NifsClient.TimeoutMs;
            NifsClient.BaseUrl = "http://127.0.0.1:" + server.Port + "/OpenAPI_json";
            try
            {
                var reports = new List<FetchProgress>();
                var outcome = await NifsClient.FetchRangeAsync(DatasetDef.Sea, GoodKey, new DateTime(2020, 1, 1),
                    new DateTime(2022, 6, 30), new SyncProgress<FetchProgress>(reports.Add), CancellationToken.None);
                var hits = server.Snapshot().Where(l => l.StartsWith("/api/")).ToList();
                Check(outcome.Requests == 3, "3 requests for 2.5 years");
                Check(server.Snapshot().Count == 6 && hits.Count == 3, "each request followed the 302 redirect to /api/");
                Check(hits[0].Contains("sdate=20200101") && hits[0].Contains("edate=20201231"), "chunk 1 params");
                Check(hits[2].Contains("sdate=20220101") && hits[2].Contains("edate=20220630"), "chunk 3 params");
                Check(hits[0].Contains("key=" + Uri.EscapeDataString(GoodKey)), "key URL-encoded");
                Check(outcome.Items.Count == 4, "4 items merged (2021 chunk had no data)");
                Check(outcome.Warnings.Count == 1 && outcome.Warnings[0].Contains("03"), "2021 chunk reported as warning");
                Check((string)outcome.Items[0]["FISHERY"] == "함평", "UTF-8 Korean decoded");
                Check(reports.Count == 4 && reports.Last().Done == 3, "progress reported per chunk");
                var t = TableBuilder.Build(DatasetDef.Sea, outcome.Items);
                Check((DateTime)t.Rows[3][TableBuilder.DateTimeCol] == new DateTime(2022, 6, 30, 9, 5, 0), "merged table datetime");

                int before = server.Snapshot().Count;
                try
                {
                    await NifsClient.FetchRangeAsync(DatasetDef.Sea, "WRONG", new DateTime(2020, 1, 1), new DateTime(2022, 6, 30),
                                                     null, CancellationToken.None);
                    Check(false, "invalid key should throw");
                }
                catch (ApiException ex)
                {
                    Check(ex.Code == "02" && ex.IsFatal, "invalid key -> ApiException 02");
                }
                Check(server.Snapshot().Count - before == 2, "stopped after first chunk on fatal error");

                try
                {
                    await NifsClient.FetchRangeAsync(DatasetDef.River, GoodKey, new DateTime(2020, 1, 1), new DateTime(2020, 2, 1),
                                                     null, CancellationToken.None);
                    Check(false, "bad id should throw");
                }
                catch (ApiException ex)
                {
                    Check(ex.Code == "04", "parameter error -> ApiException 04");
                }

                var cancelled = new CancellationTokenSource();
                cancelled.Cancel();
                try
                {
                    await NifsClient.FetchRangeAsync(DatasetDef.Sea, GoodKey, new DateTime(2020, 1, 1), new DateTime(2020, 2, 1),
                                                     null, cancelled.Token);
                    Check(false, "cancel should throw");
                }
                catch (OperationCanceledException)
                {
                    Check(true, "cancellation honored");
                }

                NifsClient.TimeoutMs = 500;
                try
                {
                    await NifsClient.FetchAsync("femoSeaList", GoodKey, new DateTime(2019, 1, 1), new DateTime(2019, 2, 1),
                                                CancellationToken.None);
                    Check(false, "slow server should time out");
                }
                catch (TimeoutException)
                {
                    Check(true, "slow server -> TimeoutException");
                }
            }
            finally
            {
                NifsClient.BaseUrl = savedBase;
                NifsClient.TimeoutMs = savedTimeout;
            }
        }
    }

    static async Task TestLive()
    {
        var r = await NifsClient.FetchAsync("femoSeaList", "INVALID-TEST-KEY", new DateTime(2024, 1, 1), new DateTime(2024, 1, 31),
                                            CancellationToken.None);
        Console.WriteLine("  live response: code=" + r.Code + " msg=" + r.Message);
        Check(r.Code == "02", "real server reachable via documented URL, invalid key -> 02");
    }

    sealed class SyncProgress<T> : IProgress<T>
    {
        readonly Action<T> action;
        public SyncProgress(Action<T> action) { this.action = action; }
        public void Report(T value) { action(value); }
    }

    /// <summary>Minimal HTTP server: /OpenAPI_json -> 302 to /api/OpenAPI_json (like the real server)</summary>
    sealed class MockServer : IDisposable
    {
        readonly TcpListener listener;
        readonly List<string> log = new List<string>();
        public readonly int Port;
        public Func<Dictionary<string, string>, string> Handler;

        public MockServer()
        {
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            new Thread(Loop) { IsBackground = true }.Start();
        }

        public List<string> Snapshot() { lock (log) return log.ToList(); }

        void Loop()
        {
            while (true)
            {
                TcpClient c;
                try { c = listener.AcceptTcpClient(); }
                catch (Exception) { return; }
                try { using (c) Handle(c); }
                catch (Exception) { }
            }
        }

        void Handle(TcpClient c)
        {
            var stream = c.GetStream();
            var reader = new StreamReader(stream, Encoding.ASCII);
            string requestLine = reader.ReadLine();
            string line;
            while (!string.IsNullOrEmpty(line = reader.ReadLine())) { }
            string target = requestLine.Split(' ')[1];
            lock (log) log.Add(target);

            string status = "200 OK", extra = "", body = "";
            if (target.StartsWith("/OpenAPI_json"))
            {
                status = "302 Found";
                extra = "Location: http://127.0.0.1:" + Port + "/api" + target + "\r\n";
            }
            else body = Handler(ParseQuery(target));

            byte[] b = Encoding.UTF8.GetBytes(body);
            byte[] h = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: application/json;charset=UTF-8\r\n" +
                                               "Content-Length: " + b.Length + "\r\nConnection: close\r\n" + extra + "\r\n");
            stream.Write(h, 0, h.Length);
            stream.Write(b, 0, b.Length);
            stream.Flush();
        }

        static Dictionary<string, string> ParseQuery(string target)
        {
            var d = new Dictionary<string, string>();
            int q = target.IndexOf('?');
            if (q < 0) return d;
            foreach (var kv in target.Substring(q + 1).Split('&'))
            {
                int e = kv.IndexOf('=');
                if (e < 0) continue;
                d[Uri.UnescapeDataString(kv.Substring(0, e))] = Uri.UnescapeDataString(kv.Substring(e + 1));
            }
            return d;
        }

        public void Dispose() { listener.Stop(); }
    }
}

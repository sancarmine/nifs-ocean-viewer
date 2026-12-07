using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace NifsOceanViewer
{
    public sealed class MainForm : Form
    {
        public const string AppTitle = "어장환경관측자료 조회";
        public static readonly string AppVersion = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        const string AllNames = "(전체)";
        const string HomepageUrl = "https://www.nifs.go.kr";

        readonly AppSettings settings;
        readonly string startupFile;
        readonly List<Control> lockWhileBusy = new List<Control>();

        ToolStripMenuItem miOpenJson, miSaveJson, miSaveCsv;
        TextBox txtKey;
        CheckBox chkShowKey, chkSaveKey, chkCodes;
        ComboBox cboDataset, cboName;
        DateTimePicker dtStart, dtEnd;
        Button btnQuery, btnCsv;
        Label lblName;
        DataGridView grid;
        ToolStripStatusLabel lblStatus;
        ToolStripProgressBar progressBar;

        CancellationTokenSource cts;
        bool suppressFilter;
        DatasetDef currentDs;
        List<Dictionary<string, object>> currentItems;
        DataTable currentTable;
        DataView currentView;
        string currentLabel;
        string currentSource;

        public MainForm(string startupFile)
        {
            this.startupFile = startupFile;
            settings = AppSettings.Load();
            BuildUi();
            ApplySettings();
        }

        // ───────────────────────────── UI 구성 ─────────────────────────────

        void BuildUi()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Malgun Gothic", 9F);
            Text = AppTitle + " - 국립수산과학원 OpenAPI";
            ClientSize = new Size(1200, 740);
            MinimumSize = new Size(980, 520);
            StartPosition = FormStartPosition.CenterScreen;
            AllowDrop = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }

            // 메뉴
            var menu = new MenuStrip();
            var mFile = new ToolStripMenuItem("파일(&F)");
            miOpenJson = new ToolStripMenuItem("JSON 파일 열기(&O)...", null, (s, e) => OpenJson());
            miOpenJson.ShortcutKeys = Keys.Control | Keys.O;
            miSaveCsv = new ToolStripMenuItem("CSV로 저장(&S)...", null, (s, e) => SaveCsv());
            miSaveCsv.ShortcutKeys = Keys.Control | Keys.S;
            miSaveCsv.Enabled = false;
            miSaveJson = new ToolStripMenuItem("JSON으로 저장(&J)...", null, (s, e) => SaveJson());
            miSaveJson.Enabled = false;
            mFile.DropDownItems.AddRange(new ToolStripItem[]
            {
                miOpenJson, new ToolStripSeparator(), miSaveCsv, miSaveJson, new ToolStripSeparator(),
                new ToolStripMenuItem("종료(&X)", null, (s, e) => Close())
            });
            var mHelp = new ToolStripMenuItem("도움말(&H)");
            mHelp.DropDownItems.AddRange(new ToolStripItem[]
            {
                new ToolStripMenuItem("인증키 발급 안내", null, (s, e) => ShowKeyHelp()),
                new ToolStripMenuItem(InquiryForm.BrandName + " 기술문의...", null, (s, e) => ShowInquiry()),
                new ToolStripSeparator(),
                new ToolStripMenuItem("프로그램 정보", null, (s, e) => ShowAbout())
            });
            var mInquiry = new ToolStripMenuItem("기술문의(&Q)", null, (s, e) => ShowInquiry()) { Name = "mnuInquiry" };
            menu.Items.AddRange(new ToolStripItem[] { mFile, mHelp, mInquiry });
            MainMenuStrip = menu;

            // 조회 조건
            txtKey = new TextBox { Width = 340, UseSystemPasswordChar = true };
            chkShowKey = new CheckBox { Text = "보기", AutoSize = true };
            chkShowKey.CheckedChanged += (s, e) => txtKey.UseSystemPasswordChar = !chkShowKey.Checked;
            chkSaveKey = new CheckBox { Text = "인증키 저장", AutoSize = true, Checked = true };
            var lnkKey = new LinkLabel { Text = "인증키 발급 안내", AutoSize = true };
            lnkKey.LinkClicked += (s, e) => ShowKeyHelp();

            cboDataset = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
            cboDataset.Items.AddRange(DatasetDef.All);
            dtStart = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd", Width = 115 };
            dtEnd = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd", Width = 115 };

            var rangeControls = new List<Control> { L("구분"), cboDataset, Spacer(14), L("기간"), dtStart, L("~"), dtEnd, Spacer(6) };
            var quickButtons = new List<Control>();
            foreach (var q in new[] { Tuple.Create("1개월", 1), Tuple.Create("3개월", 3), Tuple.Create("6개월", 6),
                                      Tuple.Create("1년", 12), Tuple.Create("3년", 36) })
            {
                var b = new Button { Text = q.Item1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(4, 0, 4, 0) };
                int months = q.Item2;
                b.Click += (s, e) => SetQuickRange(months);
                quickButtons.Add(b);
            }
            rangeControls.AddRange(quickButtons);

            btnQuery = new Button { Text = "조회", Size = new Size(96, 30) };
            btnQuery.Font = new Font(Font, FontStyle.Bold);
            btnQuery.Click += OnQueryClick;
            AcceptButton = btnQuery;
            rangeControls.Add(Spacer(14));
            rangeControls.Add(btnQuery);

            var hint = new Label
            {
                Text = "※ 데이터는 2~3개월 주기로 갱신됩니다. 기간이 1년을 넘으면 1년 단위로 나누어 자동 조회합니다.",
                AutoSize = true,
                ForeColor = SystemColors.GrayText
            };

            var grpInner = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 };
            grpInner.Controls.Add(Row(L("인증키"), txtKey, chkShowKey, chkSaveKey, Spacer(8), lnkKey));
            grpInner.Controls.Add(Row(rangeControls.ToArray()));
            grpInner.Controls.Add(Row(hint));
            var grp = new GroupBox
            {
                Text = "조회 조건",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Padding = new Padding(10, 4, 10, 6)
            };
            grp.Controls.Add(grpInner);

            // 필터 바
            lblName = L("어장명");
            cboName = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Enabled = false };
            cboName.SelectedIndexChanged += (s, e) => { if (!suppressFilter) ApplyFilter(); };
            chkCodes = new CheckBox { Text = "컬럼명을 영문 코드로 표시", AutoSize = true };
            chkCodes.CheckedChanged += (s, e) => UpdateHeaders();
            btnCsv = new Button { Text = "CSV 저장", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 0, 6, 0), Enabled = false };
            btnCsv.Click += (s, e) => SaveCsv();
            var filterRow = Row(lblName, cboName, Spacer(16), chkCodes, Spacer(16), btnCsv);
            filterRow.Margin = new Padding(0, 6, 0, 4);

            // 표
            grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithAutoHeaderText,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
                AutoGenerateColumns = true,
                ShowCellToolTips = true
            };
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(244, 248, 252);
            typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(grid, true, null);
            grid.Paint += OnGridPaint;
            grid.DataBindingComplete += (s, e) => grid.ClearSelection();

            // 상태 표시줄
            var status = new StatusStrip();
            lblStatus = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            progressBar = new ToolStripProgressBar { Visible = false, Size = new Size(180, 16) };
            status.Items.AddRange(new ToolStripItem[] { lblStatus, progressBar });

            var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8, 4, 8, 2) };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            main.Controls.Add(grp, 0, 0);
            main.Controls.Add(filterRow, 0, 1);
            main.Controls.Add(grid, 0, 2);

            Controls.Add(main);
            Controls.Add(status);
            Controls.Add(menu);
            main.BringToFront();

            // 접근성/UI 자동화용 이름 (AutomationId)
            txtKey.Name = "txtKey"; cboDataset.Name = "cboDataset"; dtStart.Name = "dtStart"; dtEnd.Name = "dtEnd";
            btnQuery.Name = "btnQuery"; cboName.Name = "cboName"; chkCodes.Name = "chkCodes"; btnCsv.Name = "btnCsv";
            grid.Name = "grid";

            lockWhileBusy.AddRange(new Control[] { txtKey, cboDataset, dtStart, dtEnd, chkSaveKey });
            lockWhileBusy.AddRange(quickButtons);

            Shown += (s, e) => { if (!string.IsNullOrEmpty(startupFile)) LoadJsonFile(startupFile); };
            FormClosing += (s, e) => { if (cts != null) cts.Cancel(); SaveSettings(); };
            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += (s, e) =>
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) LoadJsonFile(files[0]);
            };

            ResumeLayout(false);
            PerformLayout();
            UpdateStatus();
        }

        static Label L(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(3, 0, 4, 0) };
        }

        static Control Spacer(int width)
        {
            return new Panel { Width = width, Height = 1, Margin = Padding.Empty };
        }

        static TableLayoutPanel Row(params Control[] controls)
        {
            var p = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = controls.Length,
                RowCount = 1,
                Margin = new Padding(0, 3, 0, 3)
            };
            for (int i = 0; i < controls.Length; i++)
            {
                p.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                controls[i].Anchor = AnchorStyles.Left;
                p.Controls.Add(controls[i], i, 0);
            }
            return p;
        }

        int Px(int logical)
        {
            return (int)Math.Round(logical * CurrentAutoScaleDimensions.Width / 96F);
        }

        // ───────────────────────────── 설정 ─────────────────────────────

        void ApplySettings()
        {
            txtKey.Text = settings.ApiKey ?? "";
            chkSaveKey.Checked = settings.SaveKey;
            cboDataset.SelectedItem = DatasetDef.ById(settings.DatasetId) ?? DatasetDef.Sea;
            chkCodes.Checked = settings.ShowCodes;
            SetQuickRange(12);
        }

        void SaveSettings()
        {
            settings.SaveKey = chkSaveKey.Checked;
            settings.ApiKey = chkSaveKey.Checked ? txtKey.Text.Trim() : "";
            var ds = cboDataset.SelectedItem as DatasetDef;
            if (ds != null) settings.DatasetId = ds.Id;
            settings.ShowCodes = chkCodes.Checked;
            try { settings.Save(); }
            catch (Exception) { }
        }

        void SetQuickRange(int months)
        {
            var end = DateTime.Today;
            dtEnd.Value = end;
            dtStart.Value = end.AddMonths(-months).AddDays(1);
        }

        // ───────────────────────────── 조회 ─────────────────────────────

        async void OnQueryClick(object sender, EventArgs e)
        {
            if (cts != null) { cts.Cancel(); return; }

            string key = txtKey.Text.Trim();
            if (key.Length == 0)
            {
                Warn("인증키를 입력해 주세요.\n\n국립수산과학원 홈페이지에서 발급받은 OpenAPI 인증키가 필요합니다.");
                txtKey.Focus();
                return;
            }
            DateTime start = dtStart.Value.Date, end = dtEnd.Value.Date;
            if (start > end)
            {
                Warn("시작일이 종료일보다 늦습니다.");
                return;
            }
            var ds = (DatasetDef)cboDataset.SelectedItem;
            SaveSettings();

            cts = new CancellationTokenSource();
            SetBusy(true);
            var progress = new Progress<FetchProgress>(p =>
            {
                if (cts == null || IsDisposed) return;
                progressBar.Maximum = Math.Max(1, p.Total);
                progressBar.Value = Math.Min(p.Done, progressBar.Maximum);
                lblStatus.Text = p.Done < p.Total
                    ? string.Format("조회 중... ({0}/{1}) {2:yyyy-MM-dd} ~ {3:yyyy-MM-dd}", p.Done + 1, p.Total, p.ChunkStart, p.ChunkEnd)
                    : "데이터 정리 중...";
            });

            FetchOutcome outcome = null;
            Exception error = null;
            bool canceled = false;
            try
            {
                outcome = await NifsClient.FetchRangeAsync(ds, key, start, end, progress, cts.Token);
            }
            catch (OperationCanceledException) { canceled = true; }
            catch (Exception ex) { error = ex; }
            finally
            {
                cts.Dispose();
                cts = null;
            }

            if (IsDisposed) return;
            SetBusy(false);

            if (canceled)
            {
                UpdateStatus();
                lblStatus.Text = "조회를 취소했습니다.";
                return;
            }
            if (error != null)
            {
                UpdateStatus();
                string msg = error is ApiException || error is TimeoutException
                    ? error.Message
                    : "서버에 연결하는 중 오류가 발생했습니다.\n\n" + error.Message;
                MessageBox.Show(this, msg, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string label = string.Format("{0:yyyyMMdd}-{1:yyyyMMdd}", start, end);
            ShowData(ds, outcome.Items, label, string.Format("OpenAPI {0:yyyy-MM-dd} ~ {1:yyyy-MM-dd}", start, end));

            if (outcome.Items.Count == 0)
            {
                string msg = "해당 기간에 조회된 데이터가 없습니다.\n(데이터는 2~3개월 주기로 갱신되므로 최근 기간은 비어 있을 수 있습니다.)";
                if (outcome.Warnings.Count > 0) msg += "\n\n서버 응답:\n" + string.Join("\n", outcome.Warnings);
                MessageBox.Show(this, msg, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else if (outcome.Warnings.Count > 0)
            {
                MessageBox.Show(this, "일부 기간은 데이터를 받지 못했습니다.\n\n" + string.Join("\n", outcome.Warnings),
                                AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void SetBusy(bool busy)
        {
            foreach (var c in lockWhileBusy) c.Enabled = !busy;
            miOpenJson.Enabled = !busy;
            btnQuery.Text = busy ? "취소" : "조회";
            progressBar.Visible = busy;
            progressBar.Value = 0;
            UseWaitCursor = false;
            Cursor = busy ? Cursors.AppStarting : Cursors.Default;
        }

        // ───────────────────────────── 표시 ─────────────────────────────

        void ShowData(DatasetDef ds, List<Dictionary<string, object>> items, string label, string source)
        {
            var table = TableBuilder.Build(ds, items);
            var view = new DataView(table);
            view.Sort = string.Format("[{0}] ASC, [{1}] ASC, [{2}] ASC", TableBuilder.DateTimeCol, ds.NameField, ds.PointField);

            currentDs = ds;
            currentItems = items;
            currentLabel = label;
            currentSource = source;

            grid.DataSource = null;
            grid.Columns.Clear();
            currentTable = table;
            currentView = view;
            grid.DataSource = view;
            ConfigureColumns();

            lblName.Text = ds.NameLabel;
            FillNameFilter();

            bool has = items.Count > 0;
            btnCsv.Enabled = miSaveCsv.Enabled = miSaveJson.Enabled = has;
            UpdateStatus();
            grid.Invalidate();
        }

        void ConfigureColumns()
        {
            foreach (DataGridViewColumn col in grid.Columns)
            {
                var dc = currentTable.Columns[col.DataPropertyName];
                col.SortMode = DataGridViewColumnSortMode.Automatic;
                if (dc.DataType == typeof(double))
                {
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    if (dc.ColumnName == TableBuilder.LatDecCol || dc.ColumnName == TableBuilder.LonDecCol)
                        col.DefaultCellStyle.Format = "0.000000";
                }
                else if (dc.DataType == typeof(DateTime))
                {
                    col.DefaultCellStyle.Format = "yyyy-MM-dd HH:mm";
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }
            }
            // 어장명 · 정점 · 측정일시는 가로 스크롤해도 고정
            if (grid.Columns.Count > 3) grid.Columns[2].Frozen = true;
            UpdateHeaders();
        }

        void UpdateHeaders()
        {
            if (currentTable == null) return;
            foreach (DataGridViewColumn col in grid.Columns)
            {
                var dc = currentTable.Columns[col.DataPropertyName];
                col.HeaderText = chkCodes.Checked ? dc.ColumnName : dc.Caption.Replace("-", "\n");
                col.ToolTipText = dc.Caption + " [" + dc.ColumnName + "]";
            }
            // 셀 내용 기준으로 맞춘 뒤, 헤더의 가장 긴 줄이 음절 단위로 쪼개지지 않을 만큼 넓힌다
            grid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.DisplayedCellsExceptHeader);
            var headerFont = grid.ColumnHeadersDefaultCellStyle.Font ?? grid.Font;
            int max = Px(190), min = Px(52), pad = Px(24);
            foreach (DataGridViewColumn col in grid.Columns)
            {
                int header = col.HeaderText.Split('\n').Max(line => TextRenderer.MeasureText(line, headerFont).Width) + pad;
                col.Width = Math.Min(max, Math.Max(min, Math.Max(col.Width, header)));
            }
            grid.AutoResizeColumnHeadersHeight();
        }

        void FillNameFilter()
        {
            var names = new SortedSet<string>(StringComparer.CurrentCulture);
            foreach (DataRow r in currentTable.Rows)
            {
                object v = r[currentDs.NameField];
                if (v != DBNull.Value) names.Add(Convert.ToString(v, CultureInfo.InvariantCulture));
            }
            suppressFilter = true;
            cboName.BeginUpdate();
            cboName.Items.Clear();
            cboName.Items.Add(AllNames);
            foreach (var n in names) cboName.Items.Add(n);
            cboName.SelectedIndex = 0;
            cboName.EndUpdate();
            cboName.Enabled = names.Count > 0;
            suppressFilter = false;
            ApplyFilter();
        }

        void ApplyFilter()
        {
            if (currentView == null) return;
            string sel = cboName.SelectedItem as string;
            currentView.RowFilter = sel == null || sel == AllNames
                ? ""
                : string.Format("[{0}] = '{1}'", currentDs.NameField, sel.Replace("'", "''"));
            UpdateStatus();
        }

        void UpdateStatus()
        {
            if (currentView == null)
            {
                lblStatus.Text = "준비 — 인증키와 기간을 입력한 뒤 [조회]를 누르세요.";
                return;
            }
            lblStatus.Text = string.Format("{0}  |  총 {1:N0}건 (표시 {2:N0}건)  |  {3}",
                currentDs.Title, currentTable.Rows.Count, currentView.Count, currentSource);
        }

        void OnGridPaint(object sender, PaintEventArgs e)
        {
            if (grid.Rows.Count > 0) return;
            string msg = currentView == null
                ? "인증키와 기간을 입력하고 [조회]를 누르세요.\n\n이전에 저장한 JSON 파일을 이 창에 끌어다 놓아도 열 수 있습니다."
                : "표시할 데이터가 없습니다.";
            var rect = grid.ClientRectangle;
            int top = grid.Columns.Count > 0 ? grid.ColumnHeadersHeight : 0;
            rect = new Rectangle(rect.X, rect.Y + top, rect.Width, rect.Height - top);
            TextRenderer.DrawText(e.Graphics, msg, Font, rect, SystemColors.GrayText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        // ───────────────────────────── 파일 ─────────────────────────────

        string DefaultFileName(string ext)
        {
            string name = string.Format("어장환경_{0}_{1}{2}", currentDs.ShortTitle, currentLabel, ext);
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name;
        }

        void SaveCsv()
        {
            if (currentView == null || currentView.Count == 0) return;
            using (var dlg = new SaveFileDialog { Filter = "CSV 파일 (*.csv)|*.csv", FileName = DefaultFileName(".csv") })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var cols = grid.Columns.Cast<DataGridViewColumn>()
                        .Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
                    // Excel에서 한글이 깨지지 않도록 UTF-8 BOM 포함
                    using (var w = new StreamWriter(dlg.FileName, false, new UTF8Encoding(true)))
                    {
                        w.WriteLine(string.Join(",", cols.Select(c => Csv(chkCodes.Checked
                            ? c.DataPropertyName
                            : currentTable.Columns[c.DataPropertyName].Caption))));
                        foreach (DataRowView rv in currentView)
                            w.WriteLine(string.Join(",", cols.Select(c => Csv(FormatValue(rv[c.DataPropertyName], c.DataPropertyName)))));
                    }
                    lblStatus.Text = string.Format("CSV 저장 완료: {0} ({1:N0}건)", dlg.FileName, currentView.Count);
                }
                catch (Exception ex)
                {
                    Error("CSV 파일을 저장하지 못했습니다.", ex);
                }
            }
        }

        static string FormatValue(object v, string column)
        {
            if (v == null || v == DBNull.Value) return "";
            if (v is DateTime) return ((DateTime)v).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            if (v is double)
            {
                double d = (double)v;
                return column == TableBuilder.LatDecCol || column == TableBuilder.LonDecCol
                    ? d.ToString("0.000000", CultureInfo.InvariantCulture)
                    : d.ToString("R", CultureInfo.InvariantCulture);
            }
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        static string Csv(string s)
        {
            if (s == null) return "";
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        void SaveJson()
        {
            if (currentItems == null || currentItems.Count == 0) return;
            using (var dlg = new SaveFileDialog { Filter = "JSON 파일 (*.json)|*.json", FileName = DefaultFileName(".json") })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dlg.FileName, NifsClient.Serialize(currentItems), new UTF8Encoding(false));
                    lblStatus.Text = string.Format("JSON 저장 완료: {0} ({1:N0}건, 필터 미적용 전체)", dlg.FileName, currentItems.Count);
                }
                catch (Exception ex)
                {
                    Error("JSON 파일을 저장하지 못했습니다.", ex);
                }
            }
        }

        void OpenJson()
        {
            using (var dlg = new OpenFileDialog { Filter = "JSON 파일 (*.json)|*.json|모든 파일 (*.*)|*.*" })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadJsonFile(dlg.FileName);
            }
        }

        void LoadJsonFile(string path)
        {
            if (cts != null) return;
            try
            {
                var r = NifsClient.Parse(NifsClient.Decode(File.ReadAllBytes(path), null));
                if (!r.IsSuccess && r.Items.Count == 0)
                {
                    Warn("파일에 관측 데이터가 없습니다.\n\n" + ApiException.Describe(r.Code, r.Message));
                    return;
                }
                var ds = DatasetDef.Detect(r.Items) ?? (DatasetDef)cboDataset.SelectedItem;
                cboDataset.SelectedItem = ds;
                ShowData(ds, r.Items, Path.GetFileNameWithoutExtension(path), "파일: " + Path.GetFileName(path));
            }
            catch (Exception ex)
            {
                Error("JSON 파일을 읽을 수 없습니다.", ex);
            }
        }

        // ───────────────────────────── 안내 ─────────────────────────────

        void ShowKeyHelp()
        {
            const string msg =
                "이 프로그램은 국립수산과학원(NIFS) '어장환경관측자료' OpenAPI를 사용합니다.\n\n" +
                "1. 국립수산과학원 홈페이지(www.nifs.go.kr)에 접속합니다.\n" +
                "2. OpenAPI 안내 페이지에서 활용 신청 후 인증키를 발급받습니다.\n" +
                "3. 발급받은 인증키를 [인증키] 칸에 붙여 넣고 [조회]를 누릅니다.\n\n" +
                "지금 국립수산과학원 홈페이지를 여시겠습니까?";
            if (MessageBox.Show(this, msg, "인증키 발급 안내", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                try { Process.Start(HomepageUrl); }
                catch (Exception ex) { Error("브라우저를 열 수 없습니다.", ex); }
            }
        }

        void ShowInquiry()
        {
            using (var f = new InquiryForm()) f.ShowDialog(this);
        }

        void ShowAbout()
        {
            string msg =
                AppTitle + " v" + AppVersion + "\n\n" +
                "데이터 출처: 국립수산과학원 어장환경관측자료 OpenAPI\n" +
                "  · 해수면 관측 정보 (femoSeaList)\n" +
                "  · 내수면 관측 정보 (femoRivList)\n\n" +
                "설정 파일: " + AppSettings.FilePath + "\n" +
                "(인증키는 현재 Windows 사용자 계정으로 암호화되어 저장됩니다.)\n\n" +
                "기술문의: " + InquiryForm.BrandName + "\n" +
                "  · GitHub Issues: " + InquiryForm.IssuesUrl + "\n" +
                "  · 인스타그램 DM: @" + InquiryForm.InstagramId + "\n" +
                "  (메뉴의 [기술문의]에서 바로 열 수 있습니다.)";
            MessageBox.Show(this, msg, "프로그램 정보", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Warn(string msg)
        {
            MessageBox.Show(this, msg, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void Error(string msg, Exception ex)
        {
            MessageBox.Show(this, msg + "\n\n" + ex.Message, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

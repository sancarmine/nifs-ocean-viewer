using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NifsOceanViewer
{
    /// <summary>롱암몽키 기술문의 창. 문의 창구를 바꾸면 README의 '기술문의' 섹션도 함께 고칩니다.</summary>
    public sealed class InquiryForm : Form
    {
        public const string BrandName = "롱암몽키";
        public const string IssuesUrl = "https://github.com/sancarmine/nifs-ocean-viewer/issues";
        public const string InstagramId = "10n9_arm_monkey";
        public const string InstagramUrl = "https://www.instagram.com/" + InstagramId + "/";

        // build.ps1에서 /resource 로 넣는 로고 (assets/longarmmonkey.png, tools/make-logo.ps1로 생성)
        const string LogoResource = "NifsOceanViewer.LongArmMonkey.png";

        readonly Image logo;

        public InquiryForm()
        {
            logo = LoadLogo();
            BuildUi();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && logo != null) logo.Dispose();
            base.Dispose(disposing);
        }

        static Image LoadLogo()
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(LogoResource))
                {
                    if (s == null) return null;
                    using (var img = Image.FromStream(s)) return new Bitmap(img);
                }
            }
            catch (Exception) { return null; }
        }

        void BuildUi()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Malgun Gothic", 9F);
            Text = BrandName + " 기술문의";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = SystemColors.Window;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            // 왼쪽: 로고
            var logoBox = new Panel { Size = new Size(150, 151), Margin = new Padding(0, 2, 22, 0), Visible = logo != null };
            logoBox.Paint += (s, e) => DrawLogo(e.Graphics, logoBox.ClientRectangle);

            // 오른쪽: 안내 · 문의 창구
            var title = new Label
            {
                Text = BrandName + " 기술문의",
                AutoSize = true,
                Font = new Font(Font.FontFamily, 14F, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 6)
            };
            var intro = new Label
            {
                Text = "프로그램 사용 중 궁금한 점이나 오류가 있으면\n아래 창구로 편하게 문의해 주세요.",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            };

            var channels = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Margin = new Padding(0, 0, 0, 12)
            };
            channels.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            channels.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            AddChannel(channels, "GitHub Issues", "github.com/sancarmine/nifs-ocean-viewer/issues", IssuesUrl);
            AddChannel(channels, "인스타그램 DM", "@" + InstagramId, InstagramUrl);

            var tips = new Label
            {
                Text = "문의할 때 아래 내용을 함께 알려 주시면 더 빨리 확인할 수 있습니다.\n" +
                       " · 프로그램과 Windows 버전 ([환경 정보 복사] 버튼)\n" +
                       " · 조회 조건(구분 · 기간)과 오류 메시지\n\n" +
                       "※ GitHub Issues는 누구나 볼 수 있으니 인증키는 적지 마세요.",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0)
            };

            var text = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Margin = new Padding(0) };
            text.Controls.Add(title);
            text.Controls.Add(intro);
            text.Controls.Add(channels);
            text.Controls.Add(tips);

            var content = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 18, 26, 18),
                Margin = new Padding(0)
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            logoBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            content.Controls.Add(logoBox, 0, 0);
            content.Controls.Add(text, 1, 0);

            // 아래: 버튼 띠
            var btnCopy = new Button { Text = "환경 정보 복사", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 2, 8, 2) };
            btnCopy.Click += (s, e) => CopyEnvironmentInfo();
            var btnClose = new Button { Text = "닫기", Size = new Size(88, 28), DialogResult = DialogResult.OK };
            btnCopy.Anchor = AnchorStyles.Left;
            btnClose.Anchor = AnchorStyles.Right;
            AcceptButton = btnClose;
            CancelButton = btnClose;

            var band = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Dock = DockStyle.Fill,
                BackColor = SystemColors.Control,
                Padding = new Padding(14, 10, 14, 10),
                Margin = new Padding(0)
            };
            band.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            band.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            band.Controls.Add(btnCopy, 0, 0);
            band.Controls.Add(btnClose, 1, 0);

            var root = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.Controls.Add(content, 0, 0);
            root.Controls.Add(band, 0, 1);
            Controls.Add(root);

            btnCopy.Name = "btnCopyEnv"; btnClose.Name = "btnClose";
            ResumeLayout(false);
            PerformLayout();
        }

        void AddChannel(TableLayoutPanel table, string name, string linkText, string url)
        {
            var lbl = new Label { Text = name, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 3, 14, 3), Anchor = AnchorStyles.Left };
            var link = new LinkLabel { Text = linkText, AutoSize = true, Margin = new Padding(0, 3, 0, 3), Anchor = AnchorStyles.Left };
            link.LinkClicked += (s, e) =>
            {
                link.LinkVisited = true;
                OpenUrl(url);
            };
            int row = table.RowCount;
            table.RowCount = row + 1;
            table.Controls.Add(lbl, 0, row);
            table.Controls.Add(link, 1, row);
        }

        void DrawLogo(Graphics g, Rectangle bounds)
        {
            if (logo == null) return;
            float scale = Math.Min((float)bounds.Width / logo.Width, (float)bounds.Height / logo.Height);
            int w = (int)Math.Round(logo.Width * scale), h = (int)Math.Round(logo.Height * scale);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(logo, new Rectangle(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h));
        }

        void OpenUrl(string url)
        {
            try { Process.Start(url); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "브라우저를 열 수 없습니다. 아래 주소로 직접 접속해 주세요.\n\n" + url + "\n\n" + ex.Message,
                                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void CopyEnvironmentInfo()
        {
            string info = EnvironmentInfo();
            try
            {
                Clipboard.SetText(info);
                MessageBox.Show(this, "아래 내용을 클립보드에 복사했습니다. 문의 내용에 붙여 넣어 주세요.\n\n" + info,
                                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "클립보드에 복사하지 못했습니다. 아래 내용을 직접 옮겨 적어 주세요.\n\n" + info + "\n\n" + ex.Message,
                                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        string EnvironmentInfo()
        {
            var sb = new StringBuilder();
            sb.AppendLine("프로그램: " + MainForm.AppTitle + " v" + MainForm.AppVersion);
            sb.AppendLine("Windows: " + WindowsVersion());
            sb.AppendLine(".NET Framework: " + DotNetVersion());
            sb.Append("화면 배율: " + (int)Math.Round(CurrentAutoScaleDimensions.Width * 100 / 96F) + "%");
            return sb.ToString();
        }

        static RegistryKey OpenMachineKey(string path)
        {
            // 32비트로 실행되더라도 64비트 레지스트리 값을 읽는다 (32비트 Windows에서는 기본 보기로 동작)
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                return hklm.OpenSubKey(path);
        }

        static string WindowsVersion()
        {
            try
            {
                using (var k = OpenMachineKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (k != null)
                    {
                        string name = Convert.ToString(k.GetValue("ProductName", "Windows"));
                        string display = Convert.ToString(k.GetValue("DisplayVersion", ""));
                        string build = Convert.ToString(k.GetValue("CurrentBuild", ""));
                        object ubr = k.GetValue("UBR");
                        int buildNo;
                        // Windows 11도 ProductName은 "Windows 10 ..."으로 남아 있어 빌드 번호로 구분한다
                        if (int.TryParse(build, out buildNo) && buildNo >= 22000) name = name.Replace("Windows 10", "Windows 11");
                        var s = new StringBuilder(name);
                        if (display.Length > 0) s.Append(' ').Append(display);
                        if (build.Length > 0) s.Append(" (빌드 ").Append(build).Append(ubr != null ? "." + ubr : "").Append(')');
                        s.Append(Environment.Is64BitOperatingSystem ? ", 64비트" : ", 32비트");
                        return s.ToString();
                    }
                }
            }
            catch (Exception) { }
            return Environment.OSVersion.VersionString;
        }

        static string DotNetVersion()
        {
            try
            {
                using (var k = OpenMachineKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    object v = k == null ? null : k.GetValue("Release");
                    if (v is int)
                    {
                        int release = (int)v;
                        string name = release >= 533320 ? "4.8.1" : release >= 528040 ? "4.8" : release >= 461808 ? "4.7.2" : "4.7.1 이하";
                        return name + " (release " + release + ")";
                    }
                }
            }
            catch (Exception) { }
            return Environment.Version.ToString();
        }
    }
}

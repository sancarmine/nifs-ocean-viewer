using System;
using System.Reflection;
using System.Runtime.Versioning;
using System.Windows.Forms;

[assembly: AssemblyTitle("어장환경관측자료 조회")]
[assembly: AssemblyDescription("국립수산과학원 어장환경관측자료 OpenAPI 조회 프로그램")]
[assembly: AssemblyProduct("NIFS Ocean Viewer")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
// csc.exe 직접 빌드 시 이 특성이 없으면 런타임이 구버전 호환 모드(TLS 1.2 미사용 등)로 동작함
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace NifsOceanViewer
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) =>
                MessageBox.Show("예기치 않은 오류가 발생했습니다.\n\n" + e.Exception.Message, MainForm.AppTitle,
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            Application.Run(new MainForm(args.Length > 0 ? args[0] : null));
        }
    }
}

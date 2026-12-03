using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace NifsOceanViewer
{
    /// <summary>
    /// 사용자 설정 (%APPDATA%\NifsOceanViewer\settings.ini).
    /// 인증키는 Windows DPAPI(현재 사용자 범위)로 암호화하여 저장한다.
    /// </summary>
    public sealed class AppSettings
    {
        public string ApiKey = "";
        public bool SaveKey = true;
        public string DatasetId = "femoSeaList";
        public bool ShowCodes = false;

        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("NifsOceanViewer.v1");

        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NifsOceanViewer"); }
        }

        public static string FilePath { get { return Path.Combine(Folder, "settings.ini"); } }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    if (line.StartsWith(";")) continue;
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                    switch (k)
                    {
                        case "ApiKey": s.ApiKey = Unprotect(v); break;
                        case "SaveKey": s.SaveKey = v == "1"; break;
                        case "Dataset": s.DatasetId = v; break;
                        case "ShowCodes": s.ShowCodes = v == "1"; break;
                    }
                }
            }
            catch (Exception) { }
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            var lines = new List<string>
            {
                "; 어장환경관측자료 조회 설정 (인증키는 현재 Windows 사용자 계정으로 암호화되어 저장됨)",
                "ApiKey=" + (SaveKey && !string.IsNullOrEmpty(ApiKey) ? Protect(ApiKey) : ""),
                "SaveKey=" + (SaveKey ? "1" : "0"),
                "Dataset=" + DatasetId,
                "ShowCodes=" + (ShowCodes ? "1" : "0")
            };
            File.WriteAllLines(FilePath, lines, new UTF8Encoding(false));
        }

        static string Protect(string plain)
        {
            byte[] enc = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(enc);
        }

        static string Unprotect(string b64)
        {
            if (string.IsNullOrEmpty(b64)) return "";
            try
            {
                byte[] dec = ProtectedData.Unprotect(Convert.FromBase64String(b64), Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(dec);
            }
            catch (Exception) { return ""; }
        }
    }
}

// WinNotice · GPL-3.0. No downloads, automatic installs or policy changes.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("WinNotice Setup")]
[assembly: AssemblyProduct("WinNotice")]
[assembly: AssemblyCompany("TIANLI0")]
[assembly: AssemblyVersion("1.0.1.0")]

namespace WinNotice {
    internal static class Host {
        internal const string Mods = @"SOFTWARE\Windhawk\Engine\Mods";
        internal static readonly string Root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Windhawk");
        internal static readonly string AppFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WinNotice");
        const string Classifier = "24CB4BCD79E1CDD44644343BDBBF4533098498AFCC59BBB7A67876D04766FEE5";
        const string Launcher = "52DB87DEE0160A13CF51E31BEE6320DA09767582F1F359F8CF9A787D1228BF44";
        const string Engine = "0AAD074CAF156200BE7A77E4615F9171CEA884CDE96BAF90397366C28C4F10A1";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern uint GetPrivateProfileString(string section, string key, string fallback,
            System.Text.StringBuilder value, uint size, string ini);

        static string Storage(string folder, string key) {
            var text = new System.Text.StringBuilder(1024);
            GetPrivateProfileString("Storage", key, "", text, 1024, Path.Combine(folder, "windhawk.ini"));
            return text.ToString();
        }

        internal static bool NativeCompatible() {
            try {
                string f = Path.Combine(Environment.SystemDirectory, "NotificationIntelligencePlatform.dll");
                return File.Exists(f) && Bundle.FileHash(f) == Classifier;
            } catch (IOException) { return false; }
              catch (UnauthorizedAccessException) { return false; }
        }

        internal static void ValidateSystem() {
            var cpu = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Environment",
                "PROCESSOR_ARCHITECTURE", "") as string;
            int build;
            if (cpu != "AMD64" || !int.TryParse(Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "") as string, out build)
                || build < 26100) throw new Exception("需要 Windows 11 24H2 或更新版本的 x64 系统。");
        }

        internal static string Validate() {
            ValidateSystem();
            var service = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Windhawk", "ImagePath", "") as string;
            Match match = Regex.Match(service ?? "", "^\\s*\"?([a-z]:\\\\[^\"\\r\\n]*\\\\windhawk\\.exe)\"?\\s+-service\\s*$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!match.Success) throw new Exception("一键安装模组需 Windhawk 1.7.3 正式版。便携版可仅装浮层。");
            string exe = match.Groups[1].Value;
            string folder = Path.GetDirectoryName(exe);
            if (!File.Exists(exe) || Bundle.FileHash(exe) != Launcher ||
                Storage(folder, "EnginePath") != @"Engine\1.7.3" ||
                Bundle.FileHash(Path.Combine(folder, @"Engine\1.7.3\64\windhawk.dll")) != Engine)
                throw new Exception("一键安装模组需 Windhawk 1.7.3 正式版。仍可单独安装浮层。");
            if (Storage(folder, "Portable") != "0" ||
                !string.Equals(Storage(folder, "RegistryKey"), @"HKLM\SOFTWARE\Windhawk", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Storage(folder, "AppDataPath"), @"%ProgramData%\Windhawk", StringComparison.OrdinalIgnoreCase) ||
                !Directory.Exists(Root))
                throw new Exception("Windhawk 数据位置与标准安装不一致，请使用手动安装。");
            return exe;
        }

        internal static void Reload() {
            string exe = Validate();
            using (var p = Process.Start(new ProcessStartInfo(exe, "-restart-bg") {
                WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false,
                CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden
            })) {
                if (p == null || !p.WaitForExit(15000) || p.ExitCode != 0)
                    throw new IOException("请手动重启 Windhawk。");
            }
        }
    }

    internal sealed class Setup : Form {
        const string Title = "WinNotice";
        const string Link = "https://github.com/TIANLI0/WinNotice/blob/main/docs/setup.md";
        readonly Color ink = Color.FromArgb(26, 35, 48);
        readonly Color secondary = Color.FromArgb(74, 85, 102);
        readonly Color accent = Color.FromArgb(0, 95, 184);
        readonly ProgressBar progress = new ProgressBar {
            Location = new Point(30, 280), Size = new Size(478, 6),
            Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 24, Visible = false
        };
        Label Caption(string text, int x, int y, int w, int h, float size, Color color, bool bold) {
            var c = new Label { Text = text, Location = new Point(x, y), Size = new Size(w, h),
                ForeColor = color, Font = new Font("Microsoft YaHei UI", size * 0.75f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point),
                TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
            Controls.Add(c);
            return c;
        }

        Button Option(string text, int x, int w, string action, bool primary) {
            var c = new Button { Text = text, Size = new Size(w, 40), Location = new Point(x, 300),
                FlatStyle = FlatStyle.Flat, ForeColor = primary ? Color.White : ink,
                BackColor = primary ? accent : Color.White, Cursor = Cursors.Hand };
            c.FlatAppearance.BorderSize = primary ? 0 : 1;
            c.FlatAppearance.BorderColor = Color.FromArgb(206, 213, 223);
            c.Click += delegate { Launch(action); };
            Controls.Add(c);
            return c;
        }

        Setup() {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = Title + "  ·  安装与卸载";
            Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            ClientSize = new Size(538, 367);
            BackColor = Color.FromArgb(246, 248, 252);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Controls.Add(new PictureBox { Image = Icon.ToBitmap(), Location = new Point(29, 30),
                Size = new Size(36, 36), SizeMode = PictureBoxSizeMode.CenterImage });
            Caption("WinNotice", 76, 19, 290, 50, 28, ink, true);
            Caption("1.0.1   /   x64", 386, 27, 120, 34, 14, secondary, false);
            bool native = Host.NativeCompatible();
            string problem = null;
            try { Host.Validate(); } catch (Exception e) { problem = e.Message; }
            Caption("全屏游戏通知", 28, 84, 325, 28, 17, ink, true);
            Caption("顶部最多显示三条，点击穿透。桌面保留原生横幅。", 28, 113, 490, 25, 14, secondary, false);
            Caption("原生通知中文验证码", 28, 155, 325, 28, 17, ink, true);
            Caption(native ? "系统识别组件匹配，可使用 Windows 自带的复制按钮。" :
                "此系统的识别组件不匹配，将跳过这个模组。", 28, 184, 490, 25, 14,
                native ? secondary : Color.FromArgb(145, 80, 0), false);
            Caption(problem ?? "保留现有模组及其设置。安装后将重启 Windhawk。",
                28, 229, 375, 50, 14, problem == null ? secondary : Color.Maroon, false);
            var link = new LinkLabel { Text = "安装说明", Location = new Point(425, 239), Size = new Size(86, 30),
                TextAlign = ContentAlignment.MiddleCenter, LinkColor = accent, LinkBehavior = LinkBehavior.HoverUnderline };
            link.LinkClicked += delegate { Process.Start(new ProcessStartInfo(Link) { UseShellExecute = true }); };
            Controls.Add(link);
            var install = Option(native ? "安装两个模组" : "安装游戏通知", 30, 174, "--install", true);
            var helper = Option("仅安装浮层组件", 216, 172, "--ui", false);
            var remove = Option("卸载", 400, 108, "--remove", false);
            install.Enabled = problem == null;
            try { Host.ValidateSystem(); } catch { helper.Enabled = false; }
            remove.Enabled = File.Exists(Path.Combine(Host.Root, "." + Bundle.Stamp + "-" + Bundle.Game)) ||
                File.Exists(Path.Combine(Host.Root, "." + Bundle.Stamp + "-" + Bundle.Native)) ||
                File.Exists(Path.Combine(Host.AppFolder, "." + Bundle.Stamp + "-" + Bundle.UI));
            Controls.Add(progress);
            if (problem == null) AcceptButton = install;
            ResumeLayout(false);
        }

        void Launch(string action) {
            if (action == "--remove" && MessageBox.Show(this,
                "卸载本版本安装的模组、模组设置和未被其他副本使用的浮层？\n请先退出全屏游戏。", Title,
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK)
                return;
            try {
                Enabled = false;
                UseWaitCursor = true;
                progress.Visible = true;
                var child = Process.Start(new ProcessStartInfo(Application.ExecutablePath, action) {
                    Verb = "runas", UseShellExecute = true, WorkingDirectory = Environment.SystemDirectory
                });
                if (child == null) throw new IOException("无法启动安装进程。");
                var poll = new System.Windows.Forms.Timer { Interval = 200 };
                poll.Tick += delegate {
                    if (!child.HasExited) return;
                    poll.Stop();
                    poll.Dispose();
                    int code = child.ExitCode;
                    child.Dispose();
                    if (code == 0) Close();
                    else { Enabled = true; UseWaitCursor = false; progress.Visible = false; }
                };
                poll.Start();
            } catch (Exception e) {
                progress.Visible = false;
                Enabled = true;
                UseWaitCursor = false;
                if (!(e is Win32Exception) || ((Win32Exception)e).NativeErrorCode != 1223)
                    MessageBox.Show(this, e.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        [STAThread]
        static int Main(string[] args) {
            bool check = args.Length == 1 && args[0] == "--verify";
            try {
                if (check) { using (new Bundle()) { return 0; } }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (args.Length == 0) { Application.Run(new Setup()); return 0; }
                if (args.Length != 1 || (args[0] != "--install" && args[0] != "--ui" && args[0] != "--remove")) return 2;
                if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
                    throw new Exception("请双击打开安装包，选择操作并允许管理员权限。");
                using (var mutex = new Mutex(false, @"Global\TIANLI0.WinNotice.Setup")) {
                    try {
                        if (!mutex.WaitOne(0)) throw new IOException("另一个 WinNotice 安装进程正在运行。");
                    } catch (AbandonedMutexException) {}
                    try {
                        if (args[0] == "--install") Host.Validate();
                        else if (args[0] == "--ui") Host.ValidateSystem();
                        string report;
                        using (var b = new Bundle())
                        using (var keys = args[0] == "--ui" ? null : args[0] == "--install" ?
                            Registry.LocalMachine.CreateSubKey(Host.Mods) : Registry.LocalMachine.OpenSubKey(Host.Mods, true))
                            report = new Deployment(b, keys, Host.Root, Host.AppFolder).Run(
                                args[0], args[0] == "--install" && Host.NativeCompatible(), Host.Reload);
                        MessageBox.Show(report, Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    } finally { mutex.ReleaseMutex(); }
                }
                return 0;
            } catch (Exception e) {
                if (!check) MessageBox.Show(e.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}

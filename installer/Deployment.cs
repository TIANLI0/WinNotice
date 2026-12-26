// WinNotice · GPL-3.0. The setup payload is fixed at build time.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace WinNotice {
    internal sealed class Bundle : IDisposable {
        internal const string UI = "GameNoticesUI";
        internal const string Game = "game-notices-cn";
        internal const string Native = "native-toast-zh";
        internal const string Stamp = "WinNotice-1.0.1";
        internal readonly ZipArchive Zip;
        internal readonly string[] UiFiles;

        internal static string Hash(Stream stream) {
            using (SHA256 h = new SHA256CryptoServiceProvider())
                return BitConverter.ToString(h.ComputeHash(stream)).Replace("-", "");
        }

        internal static string FileHash(string path) {
            using (Stream s = File.OpenRead(path)) return Hash(s);
        }

        internal static string Version(string id) {
            if (id == Game) return "3.0.1";
            if (id == Native) return "1.2.0";
            throw new ArgumentException("Unknown mod");
        }

        internal static string Library(string id) {
            return "local@" + id + "_" + Version(id) + "_100000.dll";
        }

        internal static string Source(string id) {
            return "local@" + id + ".wh.cpp";
        }

        internal Bundle() {
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WinNotice.payload");
            if (s == null || Hash(s) != Payload.Sha256)
                throw new InvalidDataException("安装包校验失败，请从项目发布页重新下载。");
            s.Position = 0;
            Zip = new ZipArchive(s, ZipArchiveMode.Read, false);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Zip.Entries) {
                string name = e.FullName;
                if (name.Split('/').Any(p => p.Length == 0 || p.TrimEnd('.', ' ') != p ||
                    p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) || !names.Add(name))
                    throw new InvalidDataException("安装包中的文件名无效。");
            }
            UiFiles = names.Where(n => n.StartsWith(UI + "/", StringComparison.Ordinal)).ToArray();
            foreach (var name in new[] { "GameNoticesUI.exe", "GameNoticesUI.dll", "GameNoticesUI.pri",
                    "FlyoutWindow.xbf", "App.xbf", "coreclr.dll", "Microsoft.ui.xaml.dll" })
                Require(UI + "/" + name);
            foreach (var id in new[] { Game, Native }) {
                Require(Library(id));
                Require(Source(id));
            }
        }

        ZipArchiveEntry Require(string name) {
            var item = Zip.GetEntry(name);
            if (item == null || item.Length == 0) throw new InvalidDataException("安装包缺少文件 " + name);
            return item;
        }

        internal bool Matches(string name, string file) {
            var e = Zip.GetEntry(name);
            if (!File.Exists(file) || new FileInfo(file).Length != e.Length) return false;
            using (var s = e.Open()) return Hash(s) == FileHash(file);
        }

        internal void Write(string name, string file) {
            using (var input = Zip.GetEntry(name).Open())
            using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                input.CopyTo(output);
        }

        public void Dispose() { Zip.Dispose(); }
    }

    // Only the Windows entry point supplies the real shared Windhawk directory
    // and HKLM hive. Integration tests use a disposable HKCU hive and folder.
    internal sealed class Deployment {
        readonly Bundle bundle;
        readonly RegistryKey mods;
        readonly string root, binaries, sources, uiBase, ui, stage, uiStage;
        readonly List<string> notes = new List<string>();
        readonly Stack<Action> rollback = new Stack<Action>();
        bool changed;

        internal Deployment(Bundle b, RegistryKey keys, string path, string appFolder) {
            bundle = b;
            mods = keys;
            root = Path.GetFullPath(path);
            binaries = Path.Combine(root, @"Engine\Mods\64");
            sources = Path.Combine(root, "ModsSource");
            uiBase = Path.GetFullPath(appFolder);
            ui = Path.Combine(uiBase, Bundle.UI);
            uiStage = Path.Combine(uiBase, ".WinNotice-" + Guid.NewGuid().ToString("N"));
            stage = Path.Combine(root, ".WinNotice-" + Guid.NewGuid().ToString("N"));
        }

        static void CheckPath(string path) {
            for (var p = new FileInfo(path); p != null; p = p.DirectoryName == null ? null : new FileInfo(p.DirectoryName)) {
                if ((Directory.Exists(p.FullName) || File.Exists(p.FullName)) &&
                    (File.GetAttributes(p.FullName) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("不支持链接或重定向的安装目录。");
            }
        }

        bool Exists(string id) {
            if (mods == null) return false;
            using (var local = mods.OpenSubKey("local@" + id))
            using (var official = mods.OpenSubKey(id))
                return local != null || official != null;
        }

        string Marker(string id) {
            return Path.Combine(id == Bundle.UI ? uiBase : root, "." + Bundle.Stamp + "-" + id);
        }

        bool Owned(string id) {
            var file = Marker(id);
            CheckPath(file);
            return File.Exists(file) && File.ReadAllText(file) == Bundle.Stamp;
        }

        void Mark(string id) {
            var file = Marker(id);
            using (var w = new StreamWriter(new FileStream(file, FileMode.CreateNew, FileAccess.Write)))
                w.Write(Bundle.Stamp);
            rollback.Push(() => File.Delete(file));
        }

        static string Name(string id) {
            return id == Bundle.Game ? "全屏游戏通知" : "中文验证码";
        }

        bool CanAdd(string id) {
            if (!Exists(id) && !File.Exists(Path.Combine(sources, Bundle.Source(id))) &&
                !File.Exists(Path.Combine(binaries, Bundle.Library(id))) && !File.Exists(Marker(id)))
                return true;
            notes.Add(Name(id) + "已有安装或保留文件，未覆盖。");
            return false;
        }

        bool InstallUI() {
            if (Directory.Exists(ui) || File.Exists(ui) || File.Exists(Marker(Bundle.UI))) {
                notes.Add("已保留原有浮层目录。");
                if (!Owned(Bundle.UI)) return false;
                foreach (var name in bundle.UiFiles) {
                    var path = Path.Combine(uiBase, name);
                    CheckPath(path);
                    if (!bundle.Matches(name, path)) return false;
                }
                return true;
            }
            var staged = Path.Combine(uiStage, Bundle.UI);
            foreach (string name in bundle.UiFiles) {
                string file = Path.Combine(uiStage, name);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                bundle.Write(name, file);
            }
            Mark(Bundle.UI);
            Directory.Move(staged, ui);
            rollback.Push(() => Directory.Move(ui, staged));
            notes.Add("已安装 WinUI 浮层组件。");
            return true;
        }

        void InstallFile(string dest, string name) {
            var temp = Path.Combine(stage, name);
            var file = Path.Combine(dest, name);
            bundle.Write(name, temp);
            File.Move(temp, file);
            rollback.Push(() => File.Delete(file));
        }

        void Add(string id) {
            bool game = id == Bundle.Game;
            Mark(id);
            InstallFile(sources, Bundle.Source(id));
            InstallFile(binaries, Bundle.Library(id));
            string key = "local@" + id;
            if (Exists(id)) throw new IOException("请关闭 Windhawk 编辑器后重试。");
            using (var k = mods.CreateSubKey(key)) {
                rollback.Push(() => mods.DeleteSubKeyTree(key, false));
                k.SetValue("Disabled", 1);
                k.SetValue("WinNoticeOwner", Bundle.Stamp);
                k.SetValue("Version", Bundle.Version(id));
                k.SetValue("Include", game ? "ShellExperienceHost.exe|explorer.exe" : "ShellExperienceHost.exe");
                k.SetValue("Exclude", "");
                k.SetValue("Architecture", "x86-64");
                k.SetValue("LoggingEnabled", 0);
                k.SetValue("DebugLoggingEnabled", 0);
                using (var s = k.CreateSubKey("Settings")) {
                    if (game) {
                        s.SetValue("game.mode", "auto");
                        s.SetValue("game.duration", 3500);
                        s.SetValue("game.inset", 26);
                        s.SetValue("game.width", 560);
                        s.SetValue("game.privacy", "mask");
                        s.SetValue("game.sourceOnly", 0);
                        s.SetValue("game.known", 1);
                        s.SetValue("game.processes", "");
                    } else s.SetValue("language.testOnly", 0);
                }
                k.SetValue("SettingsChangeTime", (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                k.SetValue("LibraryFileName", Bundle.Library(id));
                k.SetValue("Disabled", 0);
            }
            notes.Add("已安装" + Name(id) + " " + Bundle.Version(id) + "。");
            changed = true;
        }

        void Install(bool uiOnly, bool compatible) {
            try {
                if (uiOnly) InstallUI();
                else {
                    Directory.CreateDirectory(binaries);
                    Directory.CreateDirectory(stage);
                    Directory.CreateDirectory(sources);
                    if (CanAdd(Bundle.Game)) {
                        if (InstallUI()) Add(Bundle.Game);
                        else notes.Add("无法确认已有浮层的版本，已跳过游戏模组。");
                    }
                    if (!compatible) notes.Add("Windows 识别组件不匹配，已跳过中文验证码。");
                    else if (CanAdd(Bundle.Native)) Add(Bundle.Native);
                }
            } catch {
                bool incomplete = false;
                while (rollback.Count > 0) {
                    try { rollback.Pop()(); } catch { incomplete = true; }
                }
                if (incomplete) throw new IOException("回滚未完成，请关闭全屏游戏后重新打开安装包并选择卸载。");
                throw;
            } finally {
                // Unique staging on each destination volume keeps directory moves atomic.
                if (!uiOnly && Directory.Exists(stage)) Directory.Delete(stage, true);
                if (Directory.Exists(uiStage)) Directory.Delete(uiStage, true);
            }
        }

        void RemoveMod(string id, List<Action> cleanup) {
            if (!Owned(id)) return;
            if (mods == null) throw new IOException("未找到 Windhawk 的模组注册表项。");
            string dll = Path.Combine(binaries, Bundle.Library(id));
            string src = Path.Combine(sources, Bundle.Source(id));
            CheckPath(dll);
            CheckPath(src);
            string key = "local@" + id;
            bool deleteKey;
            using (var k = mods.OpenSubKey(key, true)) {
                deleteKey = k != null;
                if ((k != null && ((string)k.GetValue("WinNoticeOwner") != Bundle.Stamp ||
                    (string)k.GetValue("LibraryFileName") != Bundle.Library(id))) ||
                    (File.Exists(dll) && !bundle.Matches(Bundle.Library(id), dll)) ||
                    (File.Exists(src) && !bundle.Matches(Bundle.Source(id), src))) {
                    notes.Add(Name(id) + "已被修改，保留其文件与设置。");
                    return;
                }
                if (k != null) k.SetValue("Disabled", 1);
            }
            if (deleteKey) mods.DeleteSubKeyTree(key, false);
            changed = true;
            cleanup.Add(() => {
                File.Delete(dll);
                File.Delete(src);
                File.Delete(Marker(id));
                notes.Add("已卸载" + Name(id) + "。");
            });
        }

        void RemoveUI() {
            if (!Owned(Bundle.UI)) return;
            if (Exists(Bundle.Game)) {
                notes.Add("仍有其他游戏通知模组，已保留浮层组件。");
                return;
            }
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in bundle.UiFiles) {
                string file = Path.GetFullPath(Path.Combine(uiBase, name));
                CheckPath(file);
                if (!File.Exists(file)) continue;
                if (bundle.Matches(name, file)) File.Delete(file);
                for (var p = Path.GetDirectoryName(file); p.Length > uiBase.Length; p = Path.GetDirectoryName(p))
                    folders.Add(p);
            }
            foreach (var p in folders.OrderByDescending(x => x.Length)) {
                if (Directory.Exists(p) && !Directory.EnumerateFileSystemEntries(p).Any()) Directory.Delete(p);
            }
            File.Delete(Marker(Bundle.UI));
            if (Directory.Exists(uiBase) && !Directory.EnumerateFileSystemEntries(uiBase).Any()) Directory.Delete(uiBase);
            notes.Add(Directory.Exists(ui) ? "已保留修改过或额外的浮层文件。" : "已卸载浮层组件。");
        }

        internal string Run(string action, bool compatible, Action reload) {
            if (action != "--ui") {
                CheckPath(root);
                CheckPath(binaries);
                CheckPath(sources);
            }
            CheckPath(ui);
            var cleanup = new List<Action>();
            if (action == "--remove") {
                RemoveMod(Bundle.Game, cleanup);
                RemoveMod(Bundle.Native, cleanup);
                cleanup.Add(RemoveUI);
            } else if (action == "--install" || action == "--ui") {
                Install(action == "--ui", compatible);
            } else throw new ArgumentException("Unknown setup action");
            if (changed) {
                try { reload(); }
                catch { notes.Add("Windhawk 未能自动重启，请手动重启 Windhawk 或重新登录 Windows。"); }
            }
            foreach (var task in cleanup) {
                try { task(); }
                catch (IOException) { notes.Add("有文件正被占用。退出游戏并重新登录后，再运行一次卸载。"); }
            }
            if (notes.Count == 0) notes.Add("没有可卸载的安装包文件。");
            return string.Join(Environment.NewLine, notes);
        }
    }
}

// Built into a separate console program, never linked into the setup EXE.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WinNotice {
    internal static class SetupTests {
        static int count, reloads;
        static RegistryKey mods;
        static Bundle bundle;
        static string root, binaries, ui, appFolder;
        static void Check(bool yes, string text) {
            if (!yes) throw new Exception("FAILED: " + text);
            ++count;
        }
        static string Run(string mode, bool native) {
            return new Deployment(bundle, mods, root, appFolder).Run(mode, native, () => ++reloads);
        }
        static object Read(string id, string field, bool settings) {
            using (var k = mods.OpenSubKey("local@" + id + (settings ? @"\Settings" : "")))
                return k == null ? null : k.GetValue(field);
        }
        static void Probe(string exe) {
            string file = Path.Combine(appFolder, "companion.exe");
            File.Copy(exe, file);
            using (var p = Process.Start(new ProcessStartInfo(file) {
                WorkingDirectory = appFolder, UseShellExecute = false, CreateNoWindow = true
            })) Check(p != null && p.WaitForExit(30000) && p.ExitCode == 0, "WinUI lifecycle from installed path");
            File.Delete(file);
        }
        static void Verify(string probe) {
            var game = Bundle.Game;
            var native = Bundle.Native;
            string src = Path.Combine(root, "ModsSource", Bundle.Source(native));
            string dll = Path.Combine(binaries, Bundle.Library(game));
            string config = Path.Combine(ui, "GameNoticesUI.runtimeconfig.json");
            Run("--install", true);
            Check(reloads == 1 && mods.SubKeyCount == 2, "two mods, one reload");
            Check(bundle.Matches(Bundle.Library(game), dll) && bundle.Matches(Bundle.Source(native), src), "files");
            Check((string)Read(game, "Include", false) == "ShellExperienceHost.exe|explorer.exe", "game host scope");
            Check((string)Read(native, "Include", false) == "ShellExperienceHost.exe", "native host scope");
            Check((int)Read(native, "Disabled", false) == 0 && (int)Read(game, "Disabled", false) == 0, "enabled");
            Check((string)Read(game, "game.privacy", true) == "mask", "privacy default");
            Check((int)Read(native, "language.testOnly", true) == 0, "classifier mode");
            Check((string)Read(game, "LibraryFileName", false) == Path.GetFileName(dll), "DLL name");
            Check(File.Exists(config) && File.Exists(Path.Combine(ui, "Licenses", "WinNotice-GPL-3.0.txt")), "UI and licenses");
            Probe(probe);
            using (var s = mods.OpenSubKey(@"local@" + game + @"\Settings", true)) s.SetValue("game.privacy", "skip");
            Run("--install", true);
            Check(reloads == 1 && (string)Read(game, "game.privacy", true) == "skip", "repair keeps user settings");
            Run("--remove", true);
            Check(mods.SubKeyCount == 0 && !Directory.Exists(ui) && !File.Exists(src) && !File.Exists(dll), "uninstall");
            Run("--remove", true);
            Check(reloads == 2, "idempotent uninstall");
            var isolatedPath = Path.Combine(root, "absent-windhawk");
            new Deployment(bundle, null, isolatedPath, appFolder).Run("--ui", false, () => ++reloads);
            Check(!Directory.Exists(isolatedPath) && reloads == 2, "independent UI, no Windhawk footprint");
            Check(!Directory.Exists(Path.Combine(binaries, Bundle.UI)), "no companion under Windhawk");
            Check(mods.SubKeyCount == 0 && File.Exists(config), "UI only");
            Run("--install", false);
            Check(mods.SubKeyCount == 1 && File.Exists(dll) && !File.Exists(src), "classifier mismatch");
            Run("--remove", false);
            Check(mods.SubKeyCount == 0 && !Directory.Exists(ui), "UI removed");
            using (var k = mods.CreateSubKey(game)) k.SetValue("Disabled", 1);
            using (var k = mods.CreateSubKey("local@" + native)) k.SetValue("Version", "user");
            Run("--install", true);
            Run("--remove", true);
            Check(!Directory.Exists(ui) && !File.Exists(dll) && !File.Exists(src), "no duplicate official or local install");
            Check((string)Read(native, "Version", false) == "user" && mods.SubKeyCount == 2, "keep unrelated keys");
            mods.DeleteSubKeyTree(game);
            mods.DeleteSubKeyTree("local@" + native);
            Directory.CreateDirectory(ui);
            File.WriteAllText(config, "custom");
            Run("--install", true);
            Check(mods.SubKeyCount == 1 && !File.Exists(dll) && File.Exists(src), "skip unknown helper");
            Run("--remove", true);
            Check(File.ReadAllText(config) == "custom", "keep unrelated UI");
            File.Delete(config);
            Directory.Delete(ui);
            Directory.CreateDirectory(src); // force failure after UI + game and the native marker
            bool rolledBack = false;
            try { Run("--install", true); } catch (IOException) { rolledBack = true; }
            Check(!Directory.EnumerateFileSystemEntries(appFolder, ".WinNotice-*").Any(), "UI marker rollback");
            Check(rolledBack && !Directory.Exists(ui) && mods.SubKeyCount == 0 && !File.Exists(dll), "rollback");
            Check(!Directory.EnumerateFileSystemEntries(root, ".WinNotice-*").Any(), "no package debris after rollback");
            Directory.Delete(src);
            Run("--install", true);
            File.AppendAllText(src, "// edit");
            File.WriteAllText(config, "custom");
            File.WriteAllText(Path.Combine(ui, "keep.me"), "extra");
            Run("--remove", true);
            Check(File.Exists(src) && mods.SubKeyCount == 1, "keep edited mod");
            Check(File.ReadAllText(config) == "custom" && File.Exists(Path.Combine(ui, "keep.me")), "keep custom UI files");
            Check(!File.Exists(Path.Combine(ui, "GameNoticesUI.exe")), "delete only unchanged files");
        }
        [STAThread]
        static int Main(string[] args) {
            string id = "WinNotice-Tests-" + Guid.NewGuid().ToString("N");
            root = Path.Combine(Path.GetTempPath(), id);
            binaries = Path.Combine(root, @"Engine\Mods\64");
            appFolder = Path.Combine(root, "Program Files", "WinNotice");
            ui = Path.Combine(appFolder, Bundle.UI);
            string hive = @"Software\" + id;
            try {
                Directory.CreateDirectory(root);
                using (mods = Registry.CurrentUser.CreateSubKey(hive))
                using (bundle = new Bundle()) Verify(args[0]);
                Console.WriteLine("{0} installer tests passed", count);
                Console.WriteLine("Host check (read only): {0}, classifier compatible: {1}",
                    Path.GetFileName(Host.Validate()), Host.NativeCompatible());
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var form = (Form)Activator.CreateInstance(typeof(Setup), true)) {
                    // Materialize child controls without showing or focusing a top-level window.
                    var handle = form.Handle;
                    var setState = typeof(Control).GetMethod("SetState", System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance);
                    setState.Invoke(form, new object[]{2, true});
                    form.CreateControl();
                    foreach (Control c in form.Controls) { var child = c.Handle; c.CreateControl(); }
                    form.PerformLayout();
                    using (var view = new Bitmap(form.Width, form.Height)) {
                        form.DrawToBitmap(view, new Rectangle(Point.Empty, form.Size));
                        view.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "preview.png"));
                    }
                    setState.Invoke(form, new object[]{2, false});
                }
                return 0;
            } catch (Exception e) {
                Console.Error.WriteLine(e);
                return 1;
            } finally {
                Registry.CurrentUser.DeleteSubKeyTree(hive, false);
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}

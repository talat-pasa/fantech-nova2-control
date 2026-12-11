using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NovaLight
{
    // Hides the physical Nova II from games with HidHide (like DS4Windows' "Hide DS4 Controller"),
    // so games only see the virtual Xbox 360 pad. NOVA Control is allowed through, so it still reads the pad.
    //
    // HidHide only accepts changes from admin processes. NOVA Control itself stays a normal app:
    // the first time, one admin prompt (--kurulum) creates a scheduled task that runs
    // "NovaControl.exe --gizle" with highest privileges. After that the app triggers that task
    // silently, passing what to do through a request file in the settings folder.
    internal static class Gizleme
    {
        internal const string SetupArgument = "--kurulum", TaskArgument = "--gizle", UninstallArgument = "--kaldir";
        const string TaskName = "NOVA Control Tek Kol";
        static readonly string RequestFile = Path.Combine(Storage.Folder, "gizle-istek.txt");
        static readonly string ResultFile = Path.Combine(Storage.Folder, "gizle-sonuc.txt");

        // Only the Nova II gamepad interfaces (USB and Bluetooth) are eligible.
        static readonly Regex Gamepad = new Regex(
            @"^\\\\\?\\hid#(?<model>vid_054c&pid_09cc&mi_03|\{00001124-0000-1000-8000-00805f9b34fb\}_vid&0002054c_pid&09cc)#(?<instance>[a-z0-9&_-]+)#\{4d1e55b2-f16f-11cf-88cb-001111000030\}$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly HashSet<string> hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool declined;
        internal static bool HiddenThisSession { get { return hidden.Count > 0; } }

        // The scheduled task runs this exe elevated without asking, and it only checks the path, not the file.
        // So it may only point into Program Files, which normal programs cannot write to. Anywhere else
        // (portable copy on the Desktop, Downloads…) another program could swap the exe and skip UAC.
        internal static bool ProtectedLocation(string exe)
        {
            string full;
            try { full = Path.GetFullPath(exe); } catch (Exception) { return false; }
            foreach (var folder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                string root = Environment.GetFolderPath(folder);
                if (root.Length > 0 && full.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        internal static string Instance(string path)
        {
            Match match = Gamepad.Match(path ?? "");
            if (!match.Success) return null;
            return (@"HID\" + match.Groups["model"].Value + @"\" + match.Groups["instance"].Value).ToUpperInvariant();
        }

        static string[] Eligible(IEnumerable<string> paths)
        {
            return paths.Where(p => Instance(p) != null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        // ---------------- Normal app side ----------------

        // Returns null when the pad is hidden from games, otherwise a short reason.
        internal static async Task<string> Hide(IEnumerable<string> paths, bool manual)
        {
            string[] list = Eligible(paths);
            if (list.Length == 0) return L.T("Nova II kolu tanınmadı.","Nova II controller not recognized.");
            if (!ProtectedLocation(Application.ExecutablePath))
                return L.T("taşınabilir sürüm kolu gizleyemez; tek kol için kurulum sürümünü kullan.", "the portable version cannot hide the controller; use the setup version for a single controller.");
            if (list.All(p => hidden.Contains(Instance(p)))) return null;
            if (declined && !manual) return L.T("Yönetici izni verilmedi.","Administrator permission was not given.");
            string error = await Request("gizle", list, true);
            if (error == null) foreach (string p in list) hidden.Add(Instance(p));
            return error;
        }

        // Called when NOVA Control quits, so the pad works normally without it. Never prompts.
        internal static void RevealOnExit()
        {
            if (!HiddenThisSession) return;
            hidden.Clear();
            try {
                WriteRequest("goster", new string[0]);
                if (TaskMatches()) Tool("schtasks.exe", "/run /tn \"" + TaskName + "\"", 5000);
                Storage.Log("Çıkış: fiziksel kol yeniden oyunlara açıldı.");
            } catch (Exception ex) { Storage.Log("Çıkışta gizleme kapatılamadı: " + ex.Message); }
        }

        static string WriteRequest(string action, string[] paths)
        {
            Directory.CreateDirectory(Storage.Folder);
            string nonce = Guid.NewGuid().ToString("N");
            File.Delete(ResultFile);
            File.WriteAllLines(RequestFile, new[] { nonce, action }.Concat(paths), Encoding.UTF8);
            return nonce;
        }

        static Task<string> Request(string action, string[] paths, bool allowPrompt)
        {
            return Task.Run(delegate {
                try {
                    string nonce = WriteRequest(action, paths);
                    if (TaskMatches() && Tool("schtasks.exe", "/run /tn \"" + TaskName + "\"", 10000) == 0) {
                        string result = WaitResult(nonce, 30000);
                        if (result != "zaman aşımı") return result;
                    }
                    if (!allowPrompt) return L.T("Kurulum gerekli.","Setup required.");
                    // First time (or the app moved): one admin prompt to install the task and apply.
                    Storage.Log("Tek kol kurulumu için yönetici izni isteniyor.");
                    var start = new ProcessStartInfo(Application.ExecutablePath, SetupArgument) { UseShellExecute = true, Verb = "runas" };
                    try {
                        using (Process p = Process.Start(start)) p.WaitForExit(60000);
                    } catch (System.ComponentModel.Win32Exception ex) {
                        if (ex.NativeErrorCode == 1223) { declined = true; return L.T("Yönetici izni verilmedi.","Administrator permission was not given."); }
                        throw;
                    }
                    declined = false;
                    return WaitResult(nonce, 5000);
                } catch (Exception ex) { return ex.Message; }
            });
        }

        static string WaitResult(string nonce, int timeout)
        {
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < timeout) {
                try {
                    if (File.Exists(ResultFile)) {
                        string[] lines = File.ReadAllLines(ResultFile, Encoding.UTF8);
                        if (lines.Length >= 2 && lines[0] == nonce)
                            return lines[1] == "OK" ? null : String.Join(" ", lines.Skip(2));
                    }
                } catch (IOException) { }
                System.Threading.Thread.Sleep(250);
            }
            return "zaman aşımı";
        }

        // The task exists and still points at this NovaControl.exe.
        static bool TaskMatches()
        {
            string output;
            if (Tool("schtasks.exe", "/query /tn \"" + TaskName + "\" /xml", 10000, out output) != 0) return false;
            return output.IndexOf(SecurityElement.Escape(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static int Tool(string exe, string args, int timeout) { string ignored; return Tool(exe, args, timeout, out ignored); }
        static int Tool(string exe, string args, int timeout, out string output)
        {
            var start = new ProcessStartInfo(exe, args) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var process = Process.Start(start)) {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(timeout)) { try { process.Kill(); } catch { } output = ""; return -1; }
                Task.WaitAll(stdout, stderr);
                output = stdout.Result.Replace("\0", "");
                return process.ExitCode;
            }
        }

        // ---------------- Elevated side ----------------

        internal static int RunElevated(bool setup)
        {
            string nonce = "";
            try {
                string[] request = File.ReadAllLines(RequestFile, Encoding.UTF8);
                if (request.Length < 2) throw new InvalidDataException(L.T("İstek dosyası eksik.","Request file missing."));
                nonce = request[0];
                if (setup) InstallTask();
                string cli = CliPath();
                Func<string, string> run = a => RunCli(cli, a);
                if (request[1] == "goster") Reveal(run);
                else Configure(Application.ExecutablePath, request.Skip(2), run);
                WriteResult(nonce, null);
                Storage.Log(request[1] == "goster" ? "Fiziksel kol oyunlara açıldı." : "Fiziksel kol oyunlardan gizlendi; NOVA Control izinli.");
                return 0;
            } catch (Exception ex) {
                Storage.Log("Tek kol: " + ex.Message);
                try { WriteResult(nonce, ex.Message); } catch { }
                return 1;
            }
        }

        // Run elevated by the uninstaller: undo everything the app set up outside its own folder.
        // HidHide: unregister this exe, unhide Nova II pads, and turn cloaking off unless other devices still need it.
        internal static int Uninstall()
        {
            int code = 0;
            try {
                string cli = null;
                try { cli = CliPath(); } catch (InvalidOperationException) { }
                if (cli != null) {
                    Func<string, string> run = a => RunCli(cli, a);
                    var state = ReadState(run);
                    var commands = new List<string>();
                    string exe = Application.ExecutablePath;
                    if (state.Contains("--app-reg \"" + exe + "\"")) commands.Add("--app-unreg \"" + exe + "\"");
                    var hiddenDevices = state.Where(line => line.StartsWith("--dev-hide ", StringComparison.OrdinalIgnoreCase)).ToList();
                    foreach (string line in hiddenDevices.Where(IsNovaId))
                        commands.Add("--dev-unhide " + line.Substring("--dev-hide ".Length));
                    if (state.Contains("--cloak-on") && hiddenDevices.All(IsNovaId)) commands.Add("--cloak-off");
                    if (commands.Count > 0) run(String.Join(" ", commands));
                }
            } catch (Exception ex) { Storage.Log("Kaldırma (HidHide): " + ex.Message); code = 1; }
            try {
                string output;
                if (Tool("schtasks.exe", "/query /tn \"" + TaskName + "\"", 10000, out output) == 0
                    && Tool("schtasks.exe", "/delete /tn \"" + TaskName + "\" /f", 10000) != 0) code = 1;
            } catch (Exception ex) { Storage.Log("Kaldırma (görev): " + ex.Message); code = 1; }
            Storage.Log("NOVA Control kaldırıldı" + (code == 0 ? "." : "; bazı adımlar tamamlanamadı."));
            return code;
        }

        static void WriteResult(string nonce, string error)
        {
            File.WriteAllLines(ResultFile, error == null ? new[] { nonce, "OK" } : new[] { nonce, "HATA", error }, Encoding.UTF8);
        }

        static void InstallTask()
        {
            // Checked again on the elevated side, in case the request did not come from the app's own check.
            if (!ProtectedLocation(Application.ExecutablePath))
                throw new InvalidOperationException(L.T("Görev yalnızca Program Files altındaki kuruluma kurulur.", "The task is only installed for a copy in Program Files."));
            string sid = WindowsIdentity.GetCurrent().User.Value;
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<RegistrationInfo><Description>NOVA Control: Nova II kolunu oyunlardan gizler, böylece oyunlar yalnızca sanal Xbox 360 kolunu görür.</Description></RegistrationInfo>" +
                "<Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>Queue</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowStartOnDemand>true</AllowStartOnDemand><ExecutionTimeLimit>PT2M</ExecutionTimeLimit></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>\"" + SecurityElement.Escape(Application.ExecutablePath) + "\"</Command><Arguments>" + TaskArgument + "</Arguments></Exec></Actions>" +
                "</Task>";
            string file = Path.Combine(Path.GetTempPath(), "NovaControl-gorev.xml");
            File.WriteAllText(file, xml, Encoding.Unicode);
            try {
                string output;
                if (Tool("schtasks.exe", "/create /tn \"" + TaskName + "\" /xml \"" + file + "\" /f", 15000, out output) != 0)
                    throw new InvalidOperationException(L.T("Zamanlanmış görev oluşturulamadı. ","Could not create the scheduled task. ") + output.Trim());
            } finally { File.Delete(file); }
            Storage.Log("Tek kol görevi kuruldu.");
        }

        static string CliPath()
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                       @"Nefarius Software Solutions\HidHide");
            if (Directory.Exists(root)) {
                string cli = Directory.GetFiles(root, "HidHideCLI.exe", SearchOption.AllDirectories).FirstOrDefault();
                if (cli != null) return cli;
            }
            // The driver can stay registered after its program files are gone (e.g. an uninstall that waits
            // for a restart), so say "broken" then: reinstalling with the setup repairs it.
            if (HidHideServiceExists())
                throw new InvalidOperationException(L.T("HidHide eksik ya da bozuk; NOVA Control kurulumunu yeniden çalıştır, onarır.","HidHide is incomplete or damaged; run the NOVA Control setup again to repair it."));
            throw new InvalidOperationException(L.T("HidHide kurulu değil; NOVA Control kurulumunu yeniden çalıştır.","HidHide is not installed; run the NOVA Control setup again."));
        }

        static bool HidHideServiceExists()
        {
            try {
                using (var root = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64))
                using (var key = root.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\HidHide"))
                    return key != null;
            } catch (Exception) { return false; }
        }

        static string RunCli(string cli, string arguments)
        {
            var start = new ProcessStartInfo(cli, arguments) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var process = Process.Start(start)) {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(10000)) {
                    process.Kill();
                    throw new TimeoutException(L.T("HidHide yanıt vermedi. HidHide Configuration Client açıksa kapat.","HidHide did not respond. Close HidHide Configuration Client if it is open."));
                }
                Task.WaitAll(stdout, stderr);
                if (process.ExitCode != 0) {
                    string error = stderr.Result.Replace("\0", "").Trim();
                    // 0x0005: HidHide accepts one open handle; Configuration Client holds it while open.
                    if (error.IndexOf("0x0005", StringComparison.OrdinalIgnoreCase) >= 0)
                        throw new InvalidOperationException(L.T("HidHide meşgul. HidHide Configuration Client açıksa kapat.","HidHide is busy. Close HidHide Configuration Client if it is open."));
                    throw new InvalidOperationException(L.T("HidHide sürücüsüne erişilemedi. ","Could not access the HidHide driver. ") + error);
                }
                return stdout.Result.Replace("\0", "");
            }
        }

        static HashSet<string> ReadState(Func<string, string> run)
        {
            string text = run("--inv-state --cloak-state --dev-list --app-list");
            return new HashSet<string>(text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim()), StringComparer.OrdinalIgnoreCase);
        }

        static void Reveal(Func<string, string> run)
        {
            if (ReadState(run).Contains("--cloak-on")) run("--cloak-off");
        }

        internal static void Configure(string exe, IEnumerable<string> paths, Func<string, string> run)
        {
            string[] ids = paths.Select(Instance).Where(id => id != null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (ids.Length == 0) throw new InvalidOperationException(L.T("Nova II kolu tanınmadı.","Nova II controller not recognized."));
            var before = ReadState(run);
            if (!before.Contains("--inv-off") || !(before.Contains("--cloak-on") || before.Contains("--cloak-off")))
                throw new InvalidOperationException(L.T("HidHide’da Inverse application cloak açık; kapatılmalı.","Inverse application cloak is on in HidHide; turn it off."));
            var targets = ids.Select(id => "--dev-hide \"" + id + "\"").ToList();
            if (before.Contains("--cloak-off") && before.Any(line => line.StartsWith("--dev-hide ", StringComparison.OrdinalIgnoreCase) && !targets.Contains(line, StringComparer.OrdinalIgnoreCase)
                    && !IsNovaId(line)))
                throw new InvalidOperationException(L.T("HidHide’da başka aygıtlar da gizleme listesinde; gizlemeyi açmak onları da etkiler.","Other devices are on the HidHide hide list too; turning hiding on would affect them as well."));
            var needed = new List<string> { "--app-reg \"" + exe + "\"" };
            needed.AddRange(targets);
            needed.Add("--cloak-on");
            string delta = String.Join(" ", needed.Where(command => !before.Contains(command)));
            if (delta.Length == 0) return;
            run(delta);
            var after = ReadState(run);
            if (!after.Contains("--inv-off") || !needed.All(after.Contains))
                throw new InvalidOperationException(L.T("HidHide ayarı doğrulanamadı.","Could not verify the HidHide setting."));
        }

        // Earlier Nova II instances (other USB port, old Bluetooth pairing) are ours, not "other devices".
        static bool IsNovaId(string devHideLine)
        {
            return devHideLine.IndexOf("PID_09CC", StringComparison.OrdinalIgnoreCase) >= 0
                && devHideLine.IndexOf("054C", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}

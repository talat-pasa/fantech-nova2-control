using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Nova360;

namespace NovaLight
{
    // Developer probe, windowless: NovaControl.exe --deneme <komut> ...
    //   renk R G B              → light bar colour (0-255 each)
    //   titresim GUCLU ZAYIF MS → rumble both motors for MS milliseconds, then stop
    //   ham SANIYE              → record raw input reports, USB or Bluetooth (battery byte is a fixed 0x0A on both)
    //   pil [gelismis]          → SDL power info (Nova II reports unknown over Bluetooth)
    // Do not read feature report 0x05 over Bluetooth: it switches the pad to 0x11 reports and SDL then loses it until the pad is turned off and on.
    // Output goes to %LOCALAPPDATA%\NovaII_Isik_V2\deneme.txt
    internal static class Deneme
    {
        internal const string Argument = "--deneme";
        static readonly string OutFile = Path.Combine(Storage.Folder, "deneme.txt");

        internal static int Run(string[] args)
        {
            var log = new StringBuilder();
            log.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + String.Join(" ", args));
            int code = 0;
            try
            {
                if (args.Length > 1 && args[1] == "pil") { Battery(log, args.Length > 2 && args[2] == "gelismis"); File.WriteAllText(OutFile, log.ToString(), Encoding.UTF8); return 0; }
                List<Pad> pads = HidControl.Enumerate();
                foreach (Pad p in pads)
                    log.AppendLine("Kol: " + p.Transport + " giriş=" + p.InputLength + " çıkış=" + p.OutputLength + " ışık=" + p.Supported + " " + p.Path);
                Pad pad = pads.FirstOrDefault(p => p.Usb && p.Supported) ?? pads.FirstOrDefault(p => p.Supported);
                if (pad == null) throw new InvalidOperationException("Işık/titreşim destekleyen kol bulunamadı.");
                string cmd = args.Length > 1 ? args[1] : "";
                Func<int, byte> arg = i => (byte)Math.Max(0, Math.Min(255, args.Length > i ? Int32.Parse(args[i]) : 0));
                byte blue = (byte)Math.Round(255.0 * Storage.Load().Brightness / 100.0);
                if (cmd == "renk")
                {
                    HidControl.WriteReport(pad.Path, p => LightReport.BuildEffects(p, arg(2), arg(3), arg(4), 0, 0));
                    log.AppendLine("Renk gönderildi: " + arg(2) + "," + arg(3) + "," + arg(4));
                }
                else if (cmd == "titresim")
                {
                    int ms = args.Length > 4 ? Int32.Parse(args[4]) : 1000;
                    HidControl.WriteReport(pad.Path, p => LightReport.BuildEffects(p, 0, 0, blue, arg(2), arg(3)));
                    Thread.Sleep(Math.Min(ms, 10000));
                    HidControl.WriteReport(pad.Path, p => LightReport.BuildEffects(p, 0, 0, blue, 0, 0));
                    log.AppendLine("Titreşim gönderildi: güçlü=" + arg(2) + " zayıf=" + arg(3) + " süre=" + ms + "ms");
                }
                else if (cmd == "ham") Record(pad, args.Length > 2 ? Int32.Parse(args[2]) : 15, log);
                else throw new ArgumentException("Bilinmeyen komut: " + cmd);
            }
            catch (Exception ex) { log.AppendLine("HATA: " + ex.Message); code = 1; }
            Directory.CreateDirectory(Storage.Folder);
            File.WriteAllText(OutFile, log.ToString(), Encoding.UTF8);
            return code;
        }

        // SDL power info of every gamepad SDL sees (Bluetooth battery).
        static void Battery(StringBuilder log, bool enhanced)
        {
            Sdl.Initialize(enhanced);
            try
            {
                for (int round = 0; round < 4; round++)
                {
                    Sdl.Update();
                    foreach (var d in Sdl.Devices())
                    {
                        IntPtr pad = Sdl.SDL_OpenGamepad(d.Id);
                        if (pad == IntPtr.Zero) { log.AppendLine(d.Name + ": açılamadı"); continue; }
                        Thread.Sleep(300); Sdl.Update();
                        int percent; int state = Sdl.SDL_GetGamepadPowerInfo(pad, out percent);
                        log.AppendLine("tur " + round + " · " + d.Name + " xbox=" + d.NativeXbox + " durum=" + state + " yüzde=" + percent);
                        Sdl.SDL_CloseGamepad(pad);
                    }
                    Thread.Sleep(700);
                }
            }
            finally { Sdl.SDL_Quit(); }
        }

        // Per-byte statistics plus a timeline of the "slow" bytes (buttons, battery, extras).
        static void Record(Pad pad, int seconds, StringBuilder log)
        {
            int shift = pad.UsbInput ? 0 : 2; // Bluetooth report 0x11 carries the USB layout two bytes later
            using (var stream = pad.UsbInput ? HidControl.OpenUsbInput(pad) : HidControl.OpenRawInput(pad))
            {
                byte[] data = new byte[pad.InputLength], first = null, previous = null;
                var seen = new HashSet<byte>[pad.InputLength];
                for (int i = 0; i < seen.Length; i++) seen[i] = new HashSet<byte>();
                var clock = Stopwatch.StartNew();
                int reports = 0;
                var timeline = new StringBuilder();
                while (clock.ElapsedMilliseconds < seconds * 1000L)
                {
                    var read = stream.ReadAsync(data, 0, data.Length);
                    if (!read.Wait(1000) || read.Result == 0) continue;
                    reports++;
                    if (reports <= 3) log.AppendLine("Rapor " + reports + ": kimlik=" + data[0].ToString("X2") + " uzunluk=" + read.Result);
                    for (int i = 0; i < data.Length; i++) seen[i].Add(data[i]);
                    if (first == null) { first = (byte[])data.Clone(); previous = (byte[])data.Clone(); continue; }
                    var changes = new List<string>();
                    for (int i = 5; i < data.Length; i++)
                    {
                        if (i >= 10 + shift && i <= 29 + shift) continue; // timestamp, gyro, accelerometer: always moving
                        byte a = previous[i], b = data[i];
                        if (i == 7 + shift) { a &= 0x03; b &= 0x03; } // high bits are a frame counter
                        if (a != b) changes.Add("[" + i + "] " + a.ToString("X2") + "→" + b.ToString("X2"));
                    }
                    if (changes.Count > 0) timeline.AppendLine((clock.ElapsedMilliseconds / 1000.0).ToString("0.00") + "s  " + String.Join("  ", changes));
                    Array.Copy(data, previous, data.Length);
                }
                log.AppendLine("Rapor sayısı: " + reports + " (" + seconds + " sn)");
                if (first == null) return;
                log.AppendLine("İlk rapor: " + BitConverter.ToString(first, 0, Math.Min(first.Length, 80)));
                log.AppendLine("Bayt istatistiği (sıra: farklı değer sayısı, min-max):");
                for (int i = 0; i < seen.Length; i++)
                    if (seen[i].Count > 1 || i == 30 + shift)
                        log.AppendLine("  [" + i + "] " + seen[i].Count + " değer, " + seen[i].Min().ToString("X2") + "-" + seen[i].Max().ToString("X2"));
                log.AppendLine("Zaman çizelgesi (tuş/pil baytları):");
                log.Append(timeline);
            }
        }
    }
}

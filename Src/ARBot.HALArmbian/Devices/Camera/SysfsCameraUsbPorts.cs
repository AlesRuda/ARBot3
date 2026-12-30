using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace ARBot.HAL.Devices.Camera
{
    /// <summary>
    /// Porty USB pres sysfs jadra: kamera je <c>/sys/bus/usb/devices/X</c>, jeji port odkaz <c>port</c>,
    /// dvojce USB 2 odkaz <c>peer</c> a vypinac soubor <c>disable</c>. Cisla sbernic se tedy nikde
    /// nepisou natvrdo. Zapis do <c>disable</c> smi jen root, proto jde pres <c>sudo -n</c>
    /// (na robotu bez hesla, stejne jako <c>poweroffcmd=</c>).
    /// </summary>
    public sealed class SysfsCameraUsbPorts : ICameraUsbPorts
    {
        private const string Devices = "/sys/bus/usb/devices";

        /// <inheritdoc/>
        public IReadOnlyList<KameraUsb> Kamery()
        {
            var vysledek = new List<KameraUsb>();
            foreach (var d in Directory.GetDirectories(Devices))
            {
                if (Cti(d + "/idVendor") != "8086" || Cti(d + "/idProduct") != "0b07") continue;
                string port = new DirectoryInfo(d + "/port").ResolveLinkTarget(true)?.FullName;
                if (port == null || !int.TryParse(Cti(d + "/speed"), out int mbps)) continue;
                vysledek.Add(new KameraUsb(port, mbps, Directory.Exists(port + "/peer")));
            }
            return vysledek;
        }

        /// <inheritdoc/>
        public IReadOnlyList<string> VypnutePorty()
        {
            var vysledek = new List<string>();
            foreach (var hub in Directory.GetDirectories(Devices))
                foreach (var port in Directory.GetDirectories(hub, "*-port*"))
                    if (Cti(port + "/disable") == "1")
                        vysledek.Add(new DirectoryInfo(hub).ResolveLinkTarget(true) is { } cil
                            ? cil.FullName + "/" + Path.GetFileName(port) : port);
            return vysledek;
        }

        /// <summary>
        /// <inheritdoc/>
        /// <para>Pred vypnutim se kamera probudi: z uspani (autosuspend po ~2 s necinnosti) na USB 2
        /// neprejde a zmizi ze sbernice (zmereno na robotu 30. 12. 2026, spici 0 z 1, vzhuru 2 z 2).</para>
        /// </summary>
        public void NastavPort(string port, bool povolen)
        {
            if (!povolen && File.Exists(port + "/device/power/control"))
            {
                Zapis(port + "/device/power/control", "on");
                Thread.Sleep(300);
            }
            Zapis(port + "/disable", povolen ? "0" : "1");
        }

        /// <summary>Zapise do souboru sysfs jako root.</summary>
        private static void Zapis(string soubor, string hodnota)
        {
            var psi = new ProcessStartInfo("sudo") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in new[] { "-n", "tee", soubor }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            p.StandardInput.Write(hodnota);
            p.StandardInput.Close();
            if (!p.WaitForExit(3000))
            {
                p.Kill();
                throw new TimeoutException($"zapis do {soubor} nedobehl");
            }
            if (p.ExitCode != 0)
                throw new IOException($"zapis do {soubor} selhal: {p.StandardError.ReadToEnd().Trim()}");
        }

        /// <summary>Argument, se kterym se aplikace spusti jen kvuli resetu kamery (<see cref="ResetVTomtoProcesu"/>).</summary>
        public const string ResetArg = "--d435reset";

        /// <summary>
        /// Cesta k .dll aplikace, ktera <see cref="ResetArg"/> umi (nastavuje ARBot.Headless pri startu).
        /// Prazdne = reset neni, kamera prejde na USB 3 az po odpojeni nebo restartu desky.
        /// </summary>
        public static string ResetHelper { get; set; }

        /// <summary>
        /// Telo pomocneho procesu: resetuje jednu D435 na USB 2 a proces ukonci (nevraci se).
        /// </summary>
        public static void ResetVTomtoProcesu()
        {
            void Konec()
            {
                Console.Out.Flush();
                Process.GetCurrentProcess().Kill();   // ne return: ukonceni librealsense po resetu zatuhne
            }
            RealSenseShared.HardwareResetUsb2D435("camerausb=3", Konec);
            Konec();
        }

        /// <summary>
        /// <inheritdoc/>
        /// <para>Ve ZVLASTNIM procesu: v tomtez procesu dalsi <c>QueryDevices</c> po resetu zatuhne a
        /// s nim cely start (zmereno na robotu 30. 12. 2026). Pomocnik se po 6 s ukonci nasilim.</para>
        /// </summary>
        public void ResetKameryNaUsb2()
        {
            if (string.IsNullOrEmpty(ResetHelper))
            {
                Trace.WriteLine("camerausb=3: tahle aplikace reset kamery neumi - odpojit a pripojit kameru, nebo restartovat desku.");
                return;
            }
            var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true };
            psi.ArgumentList.Add(ResetHelper);
            psi.ArgumentList.Add(ResetArg);
            using var p = Process.Start(psi);
            p.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Trace.WriteLine(e.Data); };
            p.BeginOutputReadLine();
            if (!p.WaitForExit(6000))
                p.Kill();
        }

        /// <inheritdoc/>
        public long CasMs => Environment.TickCount64;

        /// <inheritdoc/>
        public void Cekej(int ms) => Thread.Sleep(ms);

        /// <summary>Obsah souboru bez konce radku; null, kdyz neni (zarizeni se prave odpojuje).</summary>
        private static string Cti(string soubor)
        {
            try { return File.Exists(soubor) ? File.ReadAllText(soubor).Trim() : null; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
    }
}

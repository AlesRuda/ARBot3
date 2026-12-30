using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ARBot.HAL.Devices.Camera
{
    /// <summary>
    /// Prepnuti kamer D435 mezi USB 3 a USB 2 (parametr <c>camerausb=</c>). Tady je jen rozhodovani,
    /// pristup k portum dodava platforma pres <see cref="ICameraUsbPorts"/>.
    ///
    /// <para><b>Proc:</b> USB 3 linka kamer rusi GPS. Zmereno na robotu 30. 12. 2026 stejnym obrazem
    /// pres tytez kabely: USB 3 zvedne sum u 1575 MHz o ~6 dB, USB 2 o nic
    /// (registr <c>hw-gps-slaba-po-prestavbe</c>, <c>deploy/gpsusb.sh</c>).</para>
    ///
    /// <para>Vola se pred zalozenim driveru kamer: prepnuti zarizeni odpoji a znovu vycte, bezici
    /// pipeline by to shodilo.</para>
    /// </summary>
    public static class CameraUsbSwitch
    {
        /// <summary>Rychlost linky, od ktere jde o USB 3 [Mb/s].</summary>
        public const int SuperSpeedMbps = 5000;

        /// <summary>Krok cekani na nove vycteni kamer [ms].</summary>
        public const int CekaniMs = 500;

        /// <summary>
        /// Prepne kamery na pozadovanou linku a pocka, az se znovu vyctou. Kdyz uz na ni jsou, nedela nic.
        ///
        /// <para>Cestou na USB 3 se kamera musi i resetovat: po povoleni portu sama zustane na USB 2
        /// (zmereno 30. 12. 2026). Resetuje se jen tehdy, kdyz se tu nejaky port povolil; kamera, ktera
        /// na USB 2 spadla sama, je jina porucha a hlasi ji <see cref="UsbLinkCheck"/>.</para>
        /// </summary>
        /// <param name="usb2">true = USB 2, false = USB 3.</param>
        /// <param name="porty">Pristup k portum.</param>
        /// <param name="maxCekaniMs">Po teto dobe [ms] se uz nic dalsiho nezkousi; musi byt pod <c>hangwatch=</c> (20 s).</param>
        /// <returns>true = vsechny videne kamery jsou na pozadovane lince.</returns>
        public static bool Apply(bool usb2, ICameraUsbPorts porty, int maxCekaniMs = 16000)
        {
            if (porty == null) throw new ArgumentNullException(nameof(porty));
            string cil = usb2 ? "USB 2" : "USB 3";
            try
            {
                var pred = porty.Kamery();
                long zacatek = porty.CasMs, ceka = 0;
                bool zmena = false;

                var vypnute = porty.VypnutePorty();
                int ocekavano = Math.Max(pred.Count, vypnute.Count);

                if (usb2)
                {
                    // Port je vypnuty, ale kamera pod nim na USB 2 neni: drivejsi prepnuti ji ztratilo.
                    // Vrati ji jen povoleni portu, pak se prepne znovu.
                    if (pred.Count(k => k.Mbps < SuperSpeedMbps) < vypnute.Count)
                    {
                        foreach (var p in vypnute) porty.NastavPort(p, povolen: true);
                        zmena = true;
                        while (pred.Count < ocekavano && porty.CasMs - zacatek < 5000)
                        {
                            porty.Cekej(CekaniMs);
                            pred = porty.Kamery();
                        }
                    }
                    foreach (var k in pred.Where(k => k.Mbps >= SuperSpeedMbps))
                    {
                        if (!k.MaUsb2)
                        {
                            Trace.WriteLine($"camerausb=2: {k.Port} nema dvojce USB 2 - port se nevypina, kamera by zmizela.");
                            continue;
                        }
                        porty.NastavPort(k.Port, povolen: false);
                        zmena = true;
                    }
                }
                else
                {
                    foreach (var p in vypnute)
                    {
                        porty.NastavPort(p, povolen: true);
                        zmena = true;
                    }
                }

                bool Hotovo(IReadOnlyList<KameraUsb> k)
                    => k.Count > 0 && k.Count >= ocekavano && k.All(x => x.Mbps >= SuperSpeedMbps != usb2);

                var ted = pred;
                if (zmena)
                {
                    long resetV = 0;
                    do
                    {
                        porty.Cekej(CekaniMs);
                        ceka = porty.CasMs - zacatek;
                        ted = porty.Kamery();
                        if (Hotovo(ted)) break;
                        // Po jedne: reset kameru odpoji a druha se mezitim muze vycitat.
                        if (!usb2 && ceka >= resetV && ted.Count >= ocekavano)
                        {
                            porty.ResetKameryNaUsb2();
                            resetV = porty.CasMs - zacatek + 4000;
                        }
                    } while (ceka < maxCekaniMs);
                }

                bool ok = Hotovo(ted);
                string stav = ted.Count == 0 ? "zadna D435 neni videt"
                    : string.Join(", ", ted.Select(k => $"{k.Port} {k.Mbps} Mb/s"));
                Trace.WriteLine($"camerausb={(usb2 ? 2 : 3)}: "
                    + (ok ? $"kamery na {cil}" : $"POZOR, kamery na {cil} NEJSOU")
                    + (zmena ? $", prepnuto za {ceka / 1000.0:F1} s" : ", beze zmeny") + $" ({stav}).");
                return ok;
            }
            catch (Exception ex)
            {
                // Bez prepnuti kamery jedou dal, jen na jine lince - neni duvod shodit start.
                Trace.WriteLine($"camerausb={(usb2 ? 2 : 3)}: prepnuti kamer na {cil} selhalo: {ex.Message}");
                return false;
            }
        }
    }

    /// <summary>Jedna D435 na sbernici.</summary>
    /// <param name="Port">Oznaceni portu, na kterem visi (platforma podle nej port najde).</param>
    /// <param name="Mbps">Rychlost linky [Mb/s]: 480 = USB 2, 5000 a vic = USB 3.</param>
    /// <param name="MaUsb2">Port USB 3 ma dvojce USB 2, na ktere kamera po vypnuti prejde.</param>
    public sealed record KameraUsb(string Port, int Mbps, bool MaUsb2);

    /// <summary>Pristup k portum USB s kamerami; oddeleny kvuli testum <see cref="CameraUsbSwitch"/>.</summary>
    public interface ICameraUsbPorts
    {
        /// <summary>Prave vyctene D435.</summary>
        IReadOnlyList<KameraUsb> Kamery();

        /// <summary>Porty USB, ktere jsou vypnute (oznaceni jako <see cref="KameraUsb.Port"/>).</summary>
        IReadOnlyList<string> VypnutePorty();

        /// <summary>Povoli nebo vypne port. Vypnuti plati do povoleni nebo restartu desky.</summary>
        /// <param name="port">Oznaceni portu.</param>
        /// <param name="povolen">true = povolit.</param>
        void NastavPort(string port, bool povolen);

        /// <summary>Posle hardwarovy reset jedne D435, ktera je na USB 2.</summary>
        void ResetKameryNaUsb2();

        /// <summary>Monotonni cas [ms] pro strop cekani (reset i zapis portu taky neco trvaji).</summary>
        long CasMs { get; }

        /// <summary>Pocka zadanou dobu [ms].</summary>
        /// <param name="ms">Doba [ms].</param>
        void Cekej(int ms);
    }
}

using System;
using System.Diagnostics;
using System.Threading;
using Intel.RealSense;

namespace ARBot.HAL.Devices.Camera
{
    /// <summary>
    /// <b>Jeden sdílený RealSense <see cref="Context"/> pro všechny drivery</b> (obě D435 i T265)
    /// a jediná fronta na dotazy <c>QueryDevices</c>.
    ///
    /// <para><b>Proč (3. 9. 2026, rozbor minidumpu z Orange Pi):</b> každý driver měl vlastní
    /// <see cref="Context"/> a periodicky volal <c>ctx.QueryDevices()</c>. V RSUSB backendu
    /// librealsense 2.53 ale <b>každý</b> <c>query_devices</c> volá <c>tm_boot</c>, který
    /// nenabootovanou T265 (Movidius <c>03e7:2150</c>) otevře a nahraje do ní firmware. Tři
    /// kontexty = tři konkurenční bootery téže kamery. Výsledek: SIGSEGV v <c>tm_boot</c>
    /// (<c>tm2/tm-boot.h:25</c>, <c>dev-&gt;open(0)</c> na zařízení, které mezi výčtem a otevřením
    /// zmizelo — právě se přehlašovalo na <c>8087:0b37</c>) a T265, která po zpackaném bootu
    /// nikdy nedala pózu (v záznamech jen 100 Hz <c>IMUState</c> z VN100). K tomu dotazy nad
    /// běžícími streamy padaly na „failed to set power state" (viděno už 1. 9.).</para>
    ///
    /// <para><b>Co to řeší:</b> (1) jeden kontext → jeden device watcher a jeden booter;
    /// (2) <see cref="Query"/> serializuje všechny dotazy zámkem, takže <c>tm_boot</c> nikdy neběží
    /// dvakrát naráz; (3) <see cref="BootT265"/> nabootuje T265 <b>jednou, synchronně, před
    /// startem D435</b> (volá konstruktor <c>T265TrackingCamera</c>, který <c>ARBotHW.SetRealHW</c>
    /// zakládá jako první kameru), takže boot neprobíhá pod rukama streamujícím pipeline.</para>
    ///
    /// <para><b>Co to neřeší:</b> race při fyzickém odpojení kamery přesně během dotazu — ten je
    /// v librealsense a náš zámek na něj nedosáhne. Diagnostika jde do <see cref="Trace"/>
    /// (viz hlavička <c>T265TrackingCamera</c>). <b>Ověřeno jen buildem, na zařízení ne.</b></para>
    /// </summary>
    internal static class RealSenseShared
    {
        private static readonly object gate = new object();
        private static Context context;

        /// <summary>Movidius před nahráním firmware — takhle se T265 hlásí po zapnutí napájení.</summary>
        private const string MovidiusName = "Movidius";

        /// <summary>Sdílený kontext (líně založený). Nikdy se nedisposuje — žije s procesem.</summary>
        public static Context Context
        {
            get
            {
                lock (gate)
                    return context ??= new Context();
            }
        }

        /// <summary>
        /// <b>Zahodí sdílený kontext a založí nový.</b> Je to jediná známá léčba na zaseknutý
        /// reconnect — viz níž.
        ///
        /// <para><b>Proč to existuje (12.–13. 9. 2026, ZMĚŘENO NA ZAŘÍZENÍ).</b> Po zbourání
        /// pipeline se stane, že každý další <c>QueryDevices</c> hodí „failed to set power state"
        /// a kamera se do konce běhu nevzpamatuje (jednou 343 s, jindy 22 min). Na živé zaseknuté
        /// kameře se vyzkoušelo, že <b>reset USB portu ani odpojení <c>uvcvideo</c> nepomůže</b>,
        /// zatímco <b>jiný proces si zařízení zabere bez problémů</b> — zaseknutý je tedy vnitřní
        /// stav librealsense/libusb v NAŠEM procesu a spraví ho jedině restart služby. Tohle je
        /// týž restart, jen uvnitř procesu. Viz doc/hardware.md.</para>
        ///
        /// <para>⚠️ <b>Volající MUSÍ mít zbourané všechny pipeline</b> (všech D435 i T265), které
        /// z kontextu vznikly. Zahodit kontext pod běžící pipeline znamená nativní pád — a ten
        /// <c>CrashLog</c> nezachytí. Koordinaci dělá <c>ARBotHW.RecoverCameras</c>.</para>
        ///
        /// <para>⚠️ <b>Starý kontext se ZÁMĚRNĚ nedisposuje.</b> Právě on je v podezření, že drží
        /// zaseknuté handle, takže volat na něj <c>Dispose</c> znamená sáhnout do rozbitého
        /// nativního stavu. Necháme ho GC a jdeme dál s novým — pár kilobajtů za běh, kde se to
        /// stane jednou za desítky minut, je levnější než riziko pádu.</para>
        /// </summary>
        public static void RecycleContext(string caller)
        {
            lock (gate)
            {
                context = null;
                Trace.WriteLine($"{caller}: sdileny RealSense kontext zahozen, zaklada se novy "
                                + "(obdoba restartu sluzby uvnitr procesu).");
            }

            // Zalozeni je mimo zamek cteni vyse jen kvuli citelnosti; Context getter si zamek vezme.
            var novy = Context;
            Trace.WriteLine($"{caller}: novy kontext zalozen ({(novy != null ? "ok" : "SELHALO")}).");
        }

        /// <summary>
        /// Zjistí, zda je mezi vyčtenými zařízeními takové, které splní <paramref name="match"/>.
        /// <b>Jediné místo, kudy se smí volat <c>QueryDevices</c>.</b>
        ///
        /// <para><b>Od 13. 10. 2026 přežije chybu jednoho zařízení</b> (<see cref="VycetZarizeni"/>,
        /// <c>hw-vetev-usb-2-1-3</c>). Do té doby skončil první výjimkou — a čtení údajů D435, která právě
        /// streamuje, hází „failed to set power state". Kamera, která po restartu pipeline hledala sama
        /// sebe a byla ve výčtu ZA streamující kamerou, se proto nenašla nikdy a visela, dokud supervizor
        /// nezboural všechny pipeline (tvrdý zásek podoby A; ze záznamů 2. 9.–1. 10. vždy ta kamera na
        /// vyšším portu hubu, a jen když druhá streamovala). Teď se zařízení s chybou přeskočí, hledá se
        /// dál a do Trace jde, kde a v jakém kroku padlo.</para>
        /// </summary>
        /// <returns>true = je (i když jiné zařízení hodilo); false = dotaz prošel bez chyby a zařízení mezi
        /// vyčtenými není (opravdu chybí); <b>null = nenalezeno a něco hodilo</b> (vyčtení seznamu, nebo
        /// některé zařízení) — to NENÍ důkaz, že zařízení chybí.</returns>
        public static bool? Query(string caller, Func<Device, bool> match)
        {
            VycetZarizeni.Vysledek v;
            try
            {
                lock (gate)
                {
                    using (var devices = Context.QueryDevices())
                        v = VycetZarizeni.Najdi(devices.Count, i => devices[i], match, d => d.Dispose());
                }
            }
            catch (Exception ex)
            {
                // Selhalo uz samo vycteni seznamu, ne jedno zarizeni - tady pomoct nejde.
                Trace.WriteLine($"{caller}: QueryDevices selhalo: {ex.Message} [vycteni seznamu zarizeni]");
                return null;
            }

            if (v.Nalezeno == null)
            {
                // Zacatek hlasky stejny jako do 13. 10. 2026 (rozbory hledaji „QueryDevices selhalo"),
                // navic kde a v jakem kroku padlo. Neskrti se, jako driv - pocet radku je mira zaseku.
                Trace.WriteLine($"{caller}: QueryDevices selhalo: {v.Chyby[0].Zprava} [{v.PopisChyb()}; hledane mezi ostatnimi neni]");
            }
            else if (v.Nalezeno == true && v.Chyby.Count > 0)
            {
                // Prave tenhle pripad do 13. 10. 2026 koncil tvrdym zasekem - skrcene, ale vzdy aspon prvni.
                preskocenoHlasic.Hlas($"{caller}: QueryDevices preskocilo zarizeni",
                    $"{caller}: QueryDevices: {v.PopisChyb()} - preskoceno, hledane nalezeno jako zarizeni "
                    + $"{v.IndexNalezeneho + 1}/{v.Pocet} (do 13. 10. 2026 by dotaz selhal - hw-vetev-usb-2-1-3)");
            }
            return v.Nalezeno;
        }

        /// <summary>Škrcení hlášky „zařízení přeskočeno, hledané nalezeno" (při restartu může přijít každou vteřinu).</summary>
        private static readonly ARBot.Common.Diagnostics.PoruchaHlasic preskocenoHlasic = new ARBot.Common.Diagnostics.PoruchaHlasic();

        /// <summary>Shoda podle sériového čísla, nebo (bez sériového čísla) podle podřetězce jména.</summary>
        public static Func<Device, bool> BySerialOrName(string sn, string namePart)
            => d =>
            {
                if (sn != null)
                    return d.Info[CameraInfo.SerialNumber] == sn;
                var name = d.Info[CameraInfo.Name];
                return name != null && name.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0;
            };

        /// <summary>
        /// Pošle T265 <b>hardware reset</b> a počká, až se znovu vyčte (po resetu se hlásí jako
        /// Movidius a firmware do ní nahraje <c>tm_boot</c> v dalším dotazu; změřeno ~5 s).
        ///
        /// <para><b>K čemu:</b> T265, kterou klient opustil bez <c>Stop</c> (pád procesu, SIGPIPE),
        /// zůstane ve stavu „T265 is running!" a další <c>pipeline.Start</c> selže s „Device is
        /// busy"; a po zpackaném bootu nedává pózu, i když gyro/accel chodí. Obojí léčí jen reset
        /// (ověřeno sondou 3. 9. 2026). Volající si musí předem zbourat vlastní pipeline — reset
        /// zneplatní všechny handle na zařízení.</para>
        /// </summary>
        /// <returns>true = T265 je po resetu zpět a vyčtená.</returns>
        public static bool HardwareResetT265(string caller, TimeSpan timeout)
        {
            bool sent = false;
            try
            {
                lock (gate)
                {
                    using (var devices = Context.QueryDevices())
                    {
                        foreach (var d in devices)
                        {
                            using (d)
                            {
                                if (!BySerialOrName(null, "T265")(d)) continue;
                                d.HardwareReset();
                                sent = true;
                                break;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Reset je asynchronni a zarizeni pri nem zmizi - libusb obcas vrati chybu
                // (EAGAIN) i kdyz reset prosel. Rozhodne az to, jestli se T265 vrati.
                Trace.WriteLine($"{caller}: hardware reset T265 - vyjimka pri odeslani: {ex.Message}");
            }
            if (!sent)
            {
                Trace.WriteLine($"{caller}: hardware reset T265 - zarizeni nenalezeno.");
                return false;
            }
            Trace.WriteLine($"{caller}: hardware reset T265 odeslan, cekam na navrat.");
            Thread.Sleep(1000);   // nechat zarizeni odpadnout ze sbernice, nez se zacne hledat
            return BootT265(caller, timeout);
        }

        /// <summary>
        /// Posle hardwarovy reset prvni D435, ktera je na USB 2; po nem se znovu vycte, a je-li port
        /// USB 3 povoleny, uz na nem (zmereno 30. 12. 2026). Volat jen bez bezicich pipeline
        /// (<see cref="CameraUsbSwitch"/>). Na navrat kamery se neceka.
        /// </summary>
        /// <param name="caller">Kdo vola, do hlasky.</param>
        /// <param name="poResetu">Zavola se hned po odeslani, jeste pred uvolnenim zarizeni: to po
        /// resetu zatuhne (zmereno 30. 12. 2026), takze pomocny proces se tu rovnou ukonci.</param>
        /// <returns>true = reset odeslan.</returns>
        public static bool HardwareResetUsb2D435(string caller, Action poResetu)
        {
            try
            {
                lock (gate)
                {
                    using (var devices = Context.QueryDevices())
                        for (int i = 0; i < devices.Count; i++)
                            using (var d = devices[i])
                            {
                                if (!BySerialOrName(null, "D435")(d)
                                    || !UsbLinkCheck.JeUsb2(d.Info[CameraInfo.UsbTypeDescriptor])) continue;
                                string sn = d.Info[CameraInfo.SerialNumber];
                                d.HardwareReset();
                                Trace.WriteLine($"{caller}: hardware reset D435 {sn}, aby presla z USB 2 na USB 3.");
                                poResetu?.Invoke();
                                return true;
                            }
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"{caller}: hardware reset D435 - {ex.Message}");
            }
            return false;
        }

        /// <summary>
        /// Nabootuje T265 (je-li připojená jako nenabootovaný Movidius) a počká, až se přehlásí
        /// jako T265. Jeden dotaz <c>QueryDevices</c> boot spustí sám (librealsense v něm po
        /// nahrání firmware čeká 2 s a vyčte znovu); tady se to pod zámkem opakuje, dokud T265
        /// není vidět nebo nevyprší <paramref name="timeout"/>.
        /// </summary>
        /// <returns>true = T265 je vyčtená; false = není (chybí, nebo se do timeoutu nepřehlásila).</returns>
        public static bool BootT265(string caller, TimeSpan timeout)
        {
            var sw = Stopwatch.StartNew();
            bool sawMovidius = false;
            while (true)
            {
                bool? t265 = Query(caller, BySerialOrName(null, "T265"));
                if (t265 == true)
                {
                    if (sawMovidius)
                        Trace.WriteLine($"{caller}: T265 nabootovala za {sw.Elapsed.TotalSeconds:F1} s.");
                    return true;
                }

                bool? movidius = Query(caller, BySerialOrName(null, MovidiusName));
                if (movidius == false && t265 == false)
                    return false;                       // ani Movidius, ani T265 - kamera chybi
                if (movidius == true && !sawMovidius)
                {
                    sawMovidius = true;
                    Trace.WriteLine($"{caller}: nalezen nenabootovany Movidius - nahravam firmware T265.");
                }

                if (sw.Elapsed > timeout)
                {
                    Trace.WriteLine($"{caller}: T265 se do {timeout.TotalSeconds:F0} s nepřehlásila "
                                    + $"(Movidius videt: {movidius}, dotaz selhal: {movidius == null || t265 == null}).");
                    return false;
                }
                Thread.Sleep(500);
            }
        }
    }
}

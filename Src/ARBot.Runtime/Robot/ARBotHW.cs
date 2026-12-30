using System;
using System.Linq;
using System.Diagnostics;
using ARBot.Common.Configuration;
using ARBot.HAL;
using ARBot.HAL.Devices.AHRS;
using ARBot.HAL.Devices.GPSs.uBlox;
using ARBot.HAL.Devices.Camera;
using ARBot.HAL.Devices.Uart;
using ARBot.HAL.Devices.NeoPixel;
using ARBot.HAL.Devices.MotorDrivers;
using System.Collections.Generic;
using ARBot.Common.Common;
using ARBot.Common.Devices;
using ARBot.Common.Maps.OsmNav.Graph;
using ARBot.Common.Simulation;
using ARBot.Common.Vision.Synthetic;
using ARBot.HAL.Devices.GPSs;
using ARBot.HAL.Devices.Bms;
using ARBot.HAL.Devices.Ble;
using System.Threading.Tasks;

namespace ARBot.Robot
{
    /// <summary>Ktery hardware je prave zalozeny (viz doc/virtual-hw.md).</summary>
    public enum HwMode
    {
        /// <summary>Zadny - zadne senzory. Stav po startu aplikace.</summary>
        None = 0,
        /// <summary>Skutecne senzory (kamery, IMU, GPS, motor).</summary>
        Real = 1,
        /// <summary>Simulovane senzory renderovane z mapy (vyzaduje mapu a fuzi).</summary>
        Virtual = 2,
    }

    public class ARBotHW
    {
        const string T265Serial = "925122110155";
        const string D435LeftSerial = "740112071040";
        const string D435RightSerial = "740112071021";

        private List<ISensor> sensors= new List<ISensor>();

        private static ARBotHW current;

        /// <summary>
        /// Existuje uz instance? <b>Cteni <see cref="Current"/> ji zaklada a spousti
        /// <see cref="Init"/></b> (tedy dotazovani portu a kamer), takze kdo se jen chce podivat na
        /// stav - webovy nahled, diagnostika - musi se zeptat nejdriv tady. Stejny duvod jako
        /// u <c>ARBotRuntime.HasCurrent</c>.
        /// </summary>
        public static bool HasCurrent => current != null;

        public static ARBotHW Current
        {
            get
            {
                if (current == null)
                {
                    current = new ARBotHW();
                    // Init bezi asynchronne (dotazovani portu/kamer muze trvat). Task
                    // ukladame, aby na nej mohl ARBotRuntime.Start(Run) pockat pred
                    // dratovanim grafu (viz InitTask / WaitReady / IsReady).
                    current.initTask = Task.Run(() => current.Init());
                }
                return current;
            }
        }

        private Task initTask;

        /// <summary>Task probihajiciho asynchronniho <see cref="Init"/> (null jen do prvniho pristupu).</summary>
        public Task InitTask => initTask ?? Task.CompletedTask;

        /// <summary>Je asynchronni init hotov (senzory nadratovane)?</summary>
        public bool IsReady => initTask != null && initTask.IsCompleted;

        /// <summary>Pocka na dokonceni asynchronniho <see cref="Init"/> (idempotentni).</summary>
        public void WaitReady()
        {
            try { initTask?.Wait(); }
            catch (Exception ex) { Debug.WriteLine(ex.ToString()); }
        }

        public IJoystick Joystick { get; set; }
        public ICamera LeftCamera { get; set; }
        public ICamera RightCamera { get; set; }
        public IIMU TrackingCamera { get; set; }
        public IMotorControl Motor { get; set; }
        public IGPS GPS { get; set; }
        public IIMU IMU { get; set; }
        public IBms Bms { get; set; }
        //        public SndGenerator SndGenerator { get; set; }
        public NeoPixelProcessor NeoPixel { get; set; }
        protected IUart UartMotor { get; set; }
        protected IUart UartGPS { get; set; }
        protected IUart UartAHRS { get; set; }
        protected IUart UartBms { get; set; }

        /// <summary>
        /// Zdroj <b>odhadu pozy</b> (fuze) pro metadata snimku — kamery z nej plni
        /// <see cref="ARBot.Common.Devices.CameraFrame.PoseAtCaptureX"/>. Plati pro
        /// <b>realny i virtualni</b> HW, aby se obe vetve chovaly stejne.
        ///
        /// <para><b>Proc property a ne parametr <c>SetRealHW</c>.</b> Realny HW se zaklada
        /// <b>driv, nez existuje fuzni engine</b> (<c>ARBotRuntime.WireRun</c> vola
        /// <c>SetRealHW()</c> pred jeho vytvorenim). Setter proto lambdu <b>rozda i uz zalozenym
        /// kamerám</b> a pamatuje si ji pro ty pristi — poradi zakladani tim prestane hrat roli.</para>
        ///
        /// <para><b>Nezamenovat s <c>VirtualHWOptions.PoseAt</c></b>, coz je RENDEROVACI poza
        /// virtualnich kamer (parametr <c>camerapose=</c>, ve vychozim stavu ground truth).
        /// Tady musi byt vzdy odhad z fuze. Viz doc/virtual-hw.md.</para>
        /// </summary>
        public Func<DateTime, ARBot.Common.Fusion.RobotState> EstimatedPoseAt
        {
            get => estimatedPoseAt;
            set
            {
                estimatedPoseAt = value;
                ApplyEstimatedPose();
            }
        }
        private Func<DateTime, ARBot.Common.Fusion.RobotState> estimatedPoseAt;

        /// <summary>Parametry sceny, se kterymi bezi PRAVE ZALOZENY virtualni HW.</summary>
        private SyntheticSceneOptions activeSceneOptions;

        /// <summary>Rozda <see cref="EstimatedPoseAt"/> aktualne zalozenym kameram.</summary>
        private void ApplyEstimatedPose()
        {
            if (LeftCamera != null) LeftCamera.EstimatedPoseAt = estimatedPoseAt;
            if (RightCamera != null) RightCamera.EstimatedPoseAt = estimatedPoseAt;
        }

        /// <summary>
        /// Ktery hardware je prave zalozeny. Po startu aplikace <see cref="HwMode.None"/> -
        /// co se zalozi, urcuje parametr <c>hw=</c> nebo volba v menu; skutecne se to stane
        /// az v <c>ARBotRuntime.Start</c> (virtualni HW potrebuje fuzi a mapu).
        /// </summary>
        public HwMode Mode { get; private set; } = HwMode.None;

        // Porty UART senzoru zjistene v Init; senzory z nich vznikaji az v SetRealHW.
        private string portAHRS, portMotor, portGPS, portBms;
        // Cesta k BMS (bms=off|uart|ble) a jeji adresa Bluetooth (bmsble=), take z Init.
        private string bmsMode, bmsBle;

        protected ARBotHW()
        {
        }

        /// <summary>
        /// Seznam sensoru
        /// </summary>
        public IEnumerable<ISensor> Sensors => sensors;

        protected virtual void Init()
        {
            // Porty UART senzoru: parametry UartAHRS= / UartMotor= / UartGPS= s defaultem podle
            // platformy (Profile.PortAHRS…, kam se konstanty 4. 9. 2026 presunuly odsud). Jen se
            // zapamatuji - senzory z nich zaklada az SetRealHW, ktery take resi no_uart=. Po startu
            // aplikace zadny HW nebezi (HwMode.None); co se zalozi, urcuje parametr virtualhw= nebo menu.
            // OrangePI/Armbian: senzory jedou pres sdilenou tridu Uart (System.IO.Ports) - stejny kod
            // jako na x64, jen s linuxovym jmenem zarizeni.
            portAHRS = ParamRegistry.UartAHRS.Value;
            portMotor = ParamRegistry.UartMotor.Value;
            portGPS = ParamRegistry.UartGPS.Value;
            portBms = ParamRegistry.UartBms.Value;
            bmsMode = ParamRegistry.Bms.Value;
            bmsBle = ParamRegistry.BmsBle.Value;

            /*
            var f = new FTD2XX_NET.FTDI();
            var spiList = FTD2xxNeoPixelDriver.GetDeviceList(f);
            var n = spiList.FirstOrDefault(i => i.Type == FTDI.FT_DEVICE.FT_DEVICE_4232H && i.Description.EndsWith(" A"));
            if (n != null)
                NeoPixel = new NeoPixelProcessor(new FTD2xxNeoPixelDriver(f, n));
            */

#if IsX64
            Joystick = new HAL.Devices.Joystick.Joystick();
#endif
        }


        /// <summary>
        /// Ground truth simulovaneho robota - nenulovy jen pri virtualnim HW. Slouzi k porovnani
        /// skutecnosti s odhadem fuze (viz doc/virtual-hw.md).
        /// </summary>
        public SimulatedRobot SimulatedRobot { get; private set; }

        /// <summary>
        /// Umela chyba pozy vnucena do renderovaci cesty OBOU virtualnich kamer - ladici pomucka
        /// pro overeni korelace s mapou (viz doc/virtual-hw.md). Nenulova jen kdyz ji nekdo nastavi
        /// nastrojem nad virtualni kamerou; ve vychozim stavu se nedeje nic.
        ///
        /// <para>Zije po celou dobu behu aplikace (ne jen pri virtualnim HW), aby si ji nastroj
        /// mohl drzet i pres prepnuti rezimu HW a nemusel resit null.</para>
        /// </summary>
        public VirtualPoseError VirtualPoseError { get; } = new VirtualPoseError();

        /// <summary>
        /// Sum, biasy a prokluz kol simulovanych senzoru - <b>jedna sdilena instance</b> pro cely
        /// virtualni HW (viz doc/virtual-hw.md). Zije po celou dobu behu aplikace, aby si na ni
        /// nastroj mohl drzet odkaz i pres prepnuti rezimu HW (stejne jako
        /// <see cref="VirtualPoseError"/>).
        ///
        /// <para>Sum a biasy ctou senzory pri kazdem vzorku, takze zmena plati hned. Prokluz kol
        /// drzi <see cref="SimulatedRobot"/>, ktery o teto tride nevi (je v HAL, on v Common) -
        /// po zmene je proto potreba zavolat <see cref="ApplyVirtualSensorOptions"/>.</para>
        /// </summary>
        public ARBot.HAL.Devices.VirtualSensorOptions VirtualSensors { get; }
            = new ARBot.HAL.Devices.VirtualSensorOptions();

        /// <summary>Nastaveni, se kterym bezi PRAVE ZALOZENY virtualni HW - obvykle
        /// <see cref="VirtualSensors"/>, ale test si smi predat vlastni instanci.</summary>
        private ARBot.HAL.Devices.VirtualSensorOptions activeSensorOptions;

        /// <summary>
        /// Vzhled a sum simulovane SCENY (sum hloubky, drsnost a vyska travy, sum barvy). Zije po
        /// celou dobu behu aplikace, aby na ni nastroj mohl drzet odkaz i pres prepnuti rezimu HW.
        ///
        /// <para><b>Zmena plati hned</b> — renderer drzi tuto instanci a cte ji pri kazdem pixelu,
        /// takze neni potreba kamery zakladat znovu.</para>
        ///
        /// <para><b>Nacpak se to da vypinat</b> (23. 8. 2026): hranicni body se do metru prepocitavaji
        /// zpetnou projekci pres MERENOU hloubku, zatimco semanticky kanal occupancy gridu se promita
        /// dopredu na ROVINU zeme. S <c>DepthNoiseM = 0</c>, <c>GrassRoughnessM = 0</c> a
        /// <c>GrassHeightM = 0</c> je scena
        /// dokonala rovina, oba smery se stanou touz geometrii a hranice se ma s hranici v lokalni
        /// mape krýt — zbytek rozdilu je uz jen casovani pozy. Viz doc/virtual-hw.md.</para>
        /// </summary>
        public SyntheticSceneOptions VirtualScene { get; } = new SyntheticSceneOptions();

        /// <summary>
        /// Instance parametru sceny, se kterou kamery <b>skutecne renderuji</b>.
        ///
        /// <para><b>Nemusi to byt <see cref="VirtualScene"/>:</b> <c>SetVirtualHW</c> bere
        /// <c>options.Scene ?? VirtualScene</c>, takze volajici muze podstrcit vlastni instanci.
        /// Kdo chce scenu menit za behu (UI), musi psat do <b>teto</b> — psani do <c>VirtualScene</c>,
        /// ze ktereho nikdo nerenderuje, je <b>tichá</b> vada, ktera uz jednou stala pul dne
        /// (24. 8. 2026, viz hlaska „virtualhw scena" v <c>SetVirtualHW</c>).</para>
        ///
        /// <para>Pred startem virtualniho HW vraci <see cref="VirtualScene"/> — tam se hodnoty
        /// nastavene z prikazove radky nebo z UI dockaji zalozeni kamer.</para>
        /// </summary>
        public SyntheticSceneOptions ActiveVirtualScene => activeSceneOptions ?? VirtualScene;

        /// <summary>
        /// Prenese prokluz kol z nastaveni do beziciho <see cref="SimulatedRobot"/>.
        /// Bez virtualniho HW nedela nic.
        /// <para>Vola se pri zalozeni virtualniho HW a po kazde zmene z UI nebo prikazove radky.
        /// Sum a biasy se prenaset nemusi - senzory ctou tutez instanci pri kazdem vzorku;
        /// prokluz ano, protoze <see cref="SimulatedRobot"/> je v <c>Common</c> a o nastaveni
        /// v <c>HAL</c> nevi.</para>
        /// </summary>
        public void ApplyVirtualSensorOptions()
        {
            var sim = SimulatedRobot;
            var opt = activeSensorOptions;
            if (sim == null || opt == null) return;

            sim.LeftWheelSlip = opt.LeftWheelSlip;
            sim.RightWheelSlip = opt.RightWheelSlip;
            // Otaceni rukou drzi taky SimulatedRobot, ne nastaveni - bez prenosu by panel
            // nastavil hodnotu, kterou nikdo necte.
            sim.HandSpinRadPerSec = opt.HandSpinRadPerSec;
        }

        /// <summary>
        /// Kamery, ktere umi ohlasit zaseknuty reconnect a uvolnit handle
        /// (<see cref="ARBot.HAL.Devices.Camera.IRecoverableCamera"/>).
        /// </summary>
        private IEnumerable<ARBot.HAL.Devices.Camera.IRecoverableCamera> RecoverableCameras()
        {
            foreach (var c in new object[] { LeftCamera, RightCamera, TrackingCamera })
                if (c is ARBot.HAL.Devices.Camera.IRecoverableCamera r)
                    yield return r;
        }

        /// <summary>
        /// Hlasi nektera kamera, ze se ze sveho vypadku sama nedostane? Cte to supervizor zotaveni.
        /// </summary>
        public bool CameraRecoveryNeeded()
        {
            foreach (var r in RecoverableCameras())
                if (r.RecoveryNeeded) return true;
            return false;
        }

        /// <summary>
        /// <b>Jmena kamer</b>, ktere o zotaveni zadaji. Supervizor je potrebuje proto, aby
        /// (a) rekl v logu, KDO si o zotaveni rika — hadat to z textu hlasky je past, a
        /// (b) uměl to <b>vzdat u konkretni kamery</b>, ktere zotaveni opakovane nepomaha,
        /// aniz by tim prisel o zotaveni ostatnich. Viz doc/plan-drive-hold.md.
        /// </summary>
        /// <summary>Jmena vsech kamer, ktere umi zotaveni (bez ohledu na to, jestli o nej zadaji).</summary>
        public List<string> CameraNames()
        {
            var jmena = new List<string>();
            foreach (var c in new object[] { LeftCamera, RightCamera, TrackingCamera })
                if (c is ARBot.HAL.Devices.Camera.IRecoverableCamera)
                    jmena.Add((c as ISensor)?.Name ?? c.GetType().Name);
            return jmena;
        }

        /// <summary>Hloubkove kamery (leva, prava D435 nebo jejich virtualni nahrada), ktere jsou.
        /// Jejich snimek po zotaveni uvolni drzene zastaveni (<see cref="CameraRecoverySupervisor"/>).</summary>
        public List<ICamera> DepthCameras()
        {
            var kamery = new List<ICamera>();
            if (LeftCamera != null) kamery.Add(LeftCamera);
            if (RightCamera != null) kamery.Add(RightCamera);
            return kamery;
        }

        public List<string> CamerasNeedingRecovery()
        {
            var jmena = new List<string>();
            foreach (var c in new object[] { LeftCamera, RightCamera, TrackingCamera })
            {
                if (c is ARBot.HAL.Devices.Camera.IRecoverableCamera r && r.RecoveryNeeded)
                    jmena.Add((c as ISensor)?.Name ?? c.GetType().Name);
            }
            return jmena;
        }

        /// <summary>
        /// <b>Tvrde zotaveni kamer:</b> uvolni handle VSECH kamer a zahodi sdileny RealSense
        /// kontext. Smycky driveru bezi dal a pripoji se samy — uz z noveho kontextu.
        ///
        /// <para><b>Proc tak tvrde.</b> Zmereno 12.–13. 9. 2026 na zaseknute kamere: reset USB
        /// portu ani odpojeni <c>uvcvideo</c> nepomuze, zatimco jiny proces si zarizeni zabere
        /// bez problemu — zaseknuty je vnitrni stav librealsense v nasem procesu a spravi ho jen
        /// restart sluzby. Tohle je tyz restart, jen uvnitr procesu. Viz doc/hardware.md.</para>
        ///
        /// <para>⚠️ <b>Kontext sdileji VSECHNY kamery</b> (zamer z 3. 9. kvuli <c>tm_boot</c>),
        /// takze zotaveni jedne kamery vyradi i druhou a T265. Proto se spousti az
        /// pri <see cref="CameraRecoveryNeeded"/>, a volajici ma pritom drzet robota
        /// (<c>StopHold</c>) — jinak by robot jel naslepo. ⚠️ Metoda se vraci HNED po recyklaci
        /// kontextu, ne az kamery vidi: D435 se pak pripoji samy za 8–16 s (zmereno 12. 10. 2026,
        /// <c>ARBot.Analyze zotaveni</c>, prov-zotaveni-kamer-slepy-po-uvolneni).</para>
        ///
        /// <para>⚠️ <b>Na jine platforme nez OrangePI to zotaveni NEUMI</b> a vrati <c>false</c>:
        /// sdileny kontext je jen v HALArmbian a porucha se jinde nepozorovala.</para>
        /// </summary>
        /// <returns><c>true</c> = zotaveni probehlo.</returns>
        /// <summary>
        /// Jak dlouho se ceka, az kamery potvrdi uvolneni handle. Smycka driveru ceka na snimek
        /// nejvys <c>FrameTimeoutMs</c> (1 s), takze 5 s je volne i pro tri kamery.
        /// </summary>
        private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromSeconds(5);

        public bool RecoverCameras(string caller)
        {
            var kamery = new List<ARBot.HAL.Devices.Camera.IRecoverableCamera>(RecoverableCameras());
            if (kamery.Count == 0)
            {
                Trace.WriteLine($"{caller}: zotaveni kamer - zadna kamera to neumi, nedela se nic.");
                return false;
            }

            // 1) POZADAT o uvolneni. Kazda kamera si pipeline zbourá na SVEM vlakne - primy
            //    Stop z ciziho vlakna zatuhne (zmereno 13. 9. 2026, zustal drzeny StopHold
            //    a spravil to az restart sluzby). Viz IRecoverableCamera.RequestRelease.
            foreach (var r in kamery)
            {
                try { r.RequestRelease(); }
                catch (Exception ex) { Trace.WriteLine($"{caller}: zadost o uvolneni selhala: {ex.Message}"); }
            }

            // 2) POCKAT na potvrzeni od vsech. Bez toho by se kontext menil pod bezici pipeline,
            //    a to je nativni pad, ktery CrashLog nezachyti.
            var doKdy = TimeBase.Now + ReleaseTimeout;
            bool vsechny = false;
            while (TimeBase.Now < doKdy)
            {
                vsechny = true;
                foreach (var r in kamery) if (!r.Released) { vsechny = false; break; }
                if (vsechny) break;
                System.Threading.Thread.Sleep(100);
            }

            if (!vsechny)
            {
                // RADEJI NEDELAT NIC: zotaveni je uzitecne, nativni pad je horsi nez mrtva kamera.
                Trace.WriteLine($"{caller}: kamery se do {ReleaseTimeout.TotalSeconds:F0} s neuvolnily "
                                + "-> kontext se NEMENI (menit ho pod bezici pipeline je nativni pad). "
                                + "Kamery se pustí zpátky k pripojovani.");
                foreach (var r in kamery)
                    try { r.ResumeAfterRecovery(); } catch (Exception ex) { Trace.WriteLine(ex.Message); }
                return false;
            }

#if IsARM64
            // 3) AZ TED, kdyz uz zadna D435 pipeline nezije.
            try
            {
                D435Camera.RecycleSharedContext(caller);
            }
            finally
            {
                // Smycky musi jit zpatky do hry i kdyz recyklace vyhodi - jinak by kamery zustaly
                // zaparkovane navzdy a porucha by byla horsi nez ta puvodni.
                foreach (var r in kamery)
                    try { r.ResumeAfterRecovery(); } catch (Exception ex) { Trace.WriteLine(ex.Message); }
            }
            return true;
#else
            foreach (var r in kamery)
                try { r.ResumeAfterRecovery(); } catch (Exception ex) { Trace.WriteLine(ex.Message); }
            Trace.WriteLine($"{caller}: zotaveni kamer - sdileny kontext je jen na OrangePI, "
                            + "na teto platforme se nedela nic.");
            return false;
#endif
        }

        /// <summary>
        /// Uvolni motory, GPS a IMU (obdoba <see cref="CameraStop"/> pro zbytek senzoru) -
        /// pouziva se pri prepnuti na virtualni HW.
        /// </summary>
        private void MotionSensorsStop()
        {
            foreach (var s in new object[] { Motor, GPS, IMU, Bms })
            {
                if (s == null) continue;
                if (s is ISensor sensor) sensors.Remove(sensor);
                (s as IDisposable)?.Dispose();
            }

            Motor = null;
            GPS = null;
            IMU = null;
            Bms = null;

            // I porty - bez toho by je nasledny SetRealHW nemohl znovu otevrit (obsazene).
            foreach (var u in new object[] { UartMotor, UartGPS, UartAHRS, UartBms })
                (u as IDisposable)?.Dispose();

            UartMotor = null;
            UartGPS = null;
            UartAHRS = null;
            UartBms = null;
        }

        /// <summary>
        /// Uvolni VSECHEN hardware (kamery, IMU, GPS, motor, simulaci) a prepne do
        /// <see cref="HwMode.None"/>. Volaji ho <see cref="SetRealHW"/> i <see cref="SetVirtualHW"/>
        /// na zacatku, takze prepnuti mezi rezimy je ciste v obou smerech - drive slo prejit
        /// jen z realneho na virtualni a zpatky uz ne (<c>SetRealHW</c> zaklada kamery jen kdyz
        /// jsou pole null, a ta po virtualnim HW null nejsou).
        /// </summary>
        public void SetNoHW()
        {
            NeoPixelStop();
            CameraStop();
            MotionSensorsStop();
            SimulatedRobot = null;
            Mode = HwMode.None;

            if (CameraStateChanged != null)
                CameraStateChanged();
        }

#if IsARM64
        /// <summary>SPI pro LED pasek; vlastni ho ARBotHW (driver ho jen pouziva).</summary>
        private System.Device.Spi.SpiDevice neoPixelSpi;
#endif

        /// <summary>
        /// Zalozi LED pasek (WS2812) a spusti jeho animaci - jen na Orange Pi (<c>IsARM64</c>)
        /// a jen kdyz <c>neopixel=true</c>. Do 28. 9. 2026 se nezakladal vubec (blok v
        /// <see cref="Init"/> byl zakomentovany a jen pro FTDI na Windows).
        ///
        /// <para>SPI4 (overlay <c>spi4-m2-cs0-spidev</c>, <c>/dev/spidev4.0</c>, DIN pasku na pinu 13 =
        /// GPIO1_A1 = SPI4_MOSI_M2), casovani <see cref="SpiNeoPixelDriver.PulseConfig.OrangePi"/>.
        /// Do 11. 10. 2026 tu bylo SPI0 (<c>/dev/spidev0.0</c>, pin 19) - jenze pasek je zapojeny
        /// na pin 13, takze od 28. 9. driver posilal snimky do pinu, na kterem nic nevisi, a pasek
        /// nesvitil. Zapojeni: OrangePi5Ultra/POSTUP.md.</para>
        ///
        /// <para>⚠️ <c>SpiDevice.Create</c> soubor jeste neotevira - chyba prav (<c>/dev/spidev4.0</c>
        /// je defaultne jen pro roota, sluzba bezi pod uzivatelem) by se ukazala az v animacni
        /// smycce. Proto se hned posle zhasnuty snimek: kdyz selze, pasek se nezalozi a duvod jde
        /// do Trace. Robot jede dal - LED nejsou podminka jizdy.</para>
        /// </summary>
        private void NeoPixelStart()
        {
#if IsARM64
            if (!ParamRegistry.NeoPixel.Value)
            {
                Trace.WriteLine("NeoPixel: neopixel=false -> LED pasek se nezaklada.");
                return;
            }
            try
            {
                neoPixelSpi = System.Device.Spi.SpiDevice.Create(new System.Device.Spi.SpiConnectionSettings(4, 0)
                {
                    ClockFrequency = SpiNeoPixelDriver.OrangePiClockHz,
                    Mode = System.Device.Spi.SpiMode.Mode0,
                    DataBitLength = 8,
                });
                var driver = new ArmbianSpiNeoPixelDriver(neoPixelSpi, SpiNeoPixelDriver.PulseConfig.OrangePi);
                var dark = new Color[36];
                for (int i = 0; i < dark.Length; i++) dark[i] = new Color(0, 0, 0);
                driver.Send(dark);   // zkouska zapisu (prava, overlay) - viz vyse
                NeoPixel = new NeoPixelProcessor(driver);
                NeoPixel.StartTask();
                Trace.WriteLine("NeoPixel: LED pasek bezi (/dev/spidev4.0, 3,2 MHz).");
            }
            catch (Exception ex)
            {
                Trace.WriteLine("NeoPixel: LED pasek NEJEDE - /dev/spidev4.0 nejde otevrit nebo do nej"
                                + " zapsat (overlay spi4-m2-cs0-spidev? prava - deploy/99-arbot-spidev.rules?): "
                                + ex.Message);
                NeoPixel = null;
                neoPixelSpi?.Dispose();
                neoPixelSpi = null;
            }
#endif
        }

        /// <summary>Zastavi animaci, pasek zhasne a SPI se uvolni. Idempotentni.</summary>
        private void NeoPixelStop()
        {
            try { NeoPixel?.Stop(); }
            catch (Exception ex) { Trace.WriteLine("NeoPixel: zastaveni selhalo: " + ex.Message); }
            NeoPixel = null;
#if IsARM64
            neoPixelSpi?.Dispose();
            neoPixelSpi = null;
#endif
        }

        public Action CameraStateChanged;
        public void CameraStop()
        {
            if (TrackingCamera is IDisposable)
                ((IDisposable)TrackingCamera).Dispose();
            if(TrackingCamera != null)
                sensors.Remove(TrackingCamera);
            TrackingCamera = null;

            if (LeftCamera is IDisposable)
                ((IDisposable)LeftCamera).Dispose();
            if(LeftCamera != null)
                sensors.Remove(LeftCamera);
            LeftCamera = null;

            if (RightCamera is IDisposable)
                ((IDisposable)RightCamera).Dispose();
            if(RightCamera != null)
                sensors.Remove(RightCamera);
            RightCamera = null;

            if (CameraStateChanged != null)
                CameraStateChanged();
        }
        /// <summary>
        /// Zalozi SKUTECNE senzory: kamery i UART (IMU, GPS, motor). Porty zjistil <see cref="Init"/>;
        /// prazdny port (nebo <c>no_uart=true</c>) prislusny senzor preskoci.
        /// <para>Nevola se automaticky - po startu aplikace bezi <see cref="HwMode.None"/> a rezim
        /// urcuje parametr <c>virtualhw=</c> nebo volba v menu. Viz doc/virtual-hw.md.</para>
        /// </summary>
        public void SetRealHW()
        {
            SetNoHW();   // ciste vychozi stav (i kdyz predtim bezel virtualni HW)

            // Diagnosticky prepinac: no_uart=true preskoci UART senzory (IMU/GPS/motor). Odpojene UART
            // drivery hazeji vyjimky v tesne smycce (GC churn + CPU) - takhle jdou pri mereni vykonu
            // vizualni cesty vypnout bez fyzickeho odpojeni (viz devlog 2026-08-01, self-test no_uart).
            // Do Trace, ne Debug: je to duvod, proc senzory nejedou, a v Release by po nem nezbyla stopa.
            bool noUart = ParamRegistry.NoUart.Value;
            if (noUart)
                Trace.WriteLine("ARBotHW: no_uart=true -> UART senzory (IMU/GPS/motor/BMS) preskoceny.");

            if (!noUart && !string.IsNullOrEmpty(portAHRS))
            {
                UartAHRS = new Uart("UartAHRS", portAHRS, 115200);
                //                AHRS = new VN100(UartAHRS);
                // vnout=v6: VpeStatus a UncompAccel misto UncompMag (faze 5, hw-vn100-vpe-ladeni).
                IMU = new VN100IMUBinary(UartAHRS, ParamRegistry.VnOut.Is("v6"));
                sensors.Add(IMU);
            }

            if (!noUart && !string.IsNullOrEmpty(portMotor))
            {
                UartMotor = new Uart("UartMotor", portMotor, 115200, "\r");
                Debug.WriteLine($"MaxTheoreticalSpeed={Profile.MaxTheoreticalSpeed}");
                Debug.WriteLine($"MaxAllowedSpeed={Profile.MaxAllowedSpeed}");
                Debug.WriteLine($"WheelPerimeter={Profile.WheelPerimeter}");
                Debug.WriteLine($"EncoderCounts={Profile.EncoderCounts}");
                Debug.WriteLine($"MotorGearBoxReduction={Profile.MotorGearBoxReduction}");
                Motor = new SDC2160Ex(UartMotor, Profile.MaxTheoreticalSpeed, Profile.MaxAllowedSpeed, Profile.WheelPerimeter, Profile.EncoderCounts * Profile.MotorGearBoxReduction);
                // Rampy zvlast: bezna jizda (rozjezd i brzdeni) a nouzove zastaveni (skript 2.2). Se
                // starym skriptem v jednotce plati jen bezna - driver to po startu ohlasi.
                Motor.SetRamps(MotorRamps.FromProfile());
                sensors.Add(Motor);
            }

            if (!noUart && !string.IsNullOrEmpty(portGPS))
            {
                UartGPS = new Uart("UartGPS", portGPS, 921600);
                GPS = new uBloxGps(UartGPS);
                sensors.Add(GPS);
            }

            // Chytra BMS (doc/plan-bms-jbd.md): jen cteni stavu baterie pro stranku a zaznam. Cesta
            // podle bms=: 'uart' = prevodnik na UartBms= (zalozni), 'ble' = Bluetooth LE na bmsble=
            // (vychozi na Pi od 22. 12. 2026). Driver je v obou pripadech tyz JbdBms - BleUart se
            // tvari jako port. BLE nezavisi na no_uart=, neni to seriovy port.
            if (bmsMode == "uart" && !noUart && !string.IsNullOrEmpty(portBms))
            {
                // Bez hlaseni timeoutu: driver cte s kratkym timeoutem a ticho BMS hlasi sam.
                UartBms = new Uart("UartBms", portBms, JbdProtocol.BaudRate) { ReportReadTimeouts = false };
                Bms = new JbdBms(UartBms);
                sensors.Add(Bms);
            }
            else if (bmsMode == "ble")
            {
                if (string.IsNullOrWhiteSpace(bmsBle))
                    Trace.WriteLine("BMS: bms=ble, ale bmsble= je prazdny - BMS se nezaklada.");
                else
                {
#if IsARM64
                    UartBms = new BleUart(new BlueZLink(bmsBle), "BmsBle");
                    Bms = new JbdBms(UartBms);
                    sensors.Add(Bms);
#else
                    Trace.WriteLine("BMS: Bluetooth LE je jen na Orange Pi (BlueZ) - BMS se nezaklada; "
                                    + "prevodnik je bms=uart UartBms=<port>.");
#endif
                }
            }

            // T265 se od 26. 9. 2026 NEZAKLADA (pokyn autora). Driver ji hledal ~1x za sekundu
            // pres RealSenseShared.Query -> Context.QueryDevices() nad VSEMI produktovymi radami,
            // a cteni d.Info[...] kazde zarizeni plne vytvori a otevre jeho USB rozhrani - i obe
            // D435. U streamujicich to koncilo "failed to set power state", ale D435 uvolnenou po
            // pipeline.Stop (restart zamrzleho streamu) to otviralo a zaviralo porad dokola (kernel:
            // "Found UVC ... 2-1.2" kazde 1-2 s bez konce). Hlidac zarizeni librealsense tak porad
            // vycital a pipeline.Dispose, ktery ho pri ruseni zastavuje, se k jeho mutexu nedostal:
            // leva D435 25. 9. dvakrat zatuhla natrvalo (minidumpy logs/hang-kamera-*-20260925-*.dmp,
            // zasobnik rs2_delete_pipeline -> context::stop -> polling_device_watcher::stop ->
            // dispatcher::stop -> mutex). T265 je navic od 14. 9. odpojena, takze driver nedaval
            // nic. Zbytek kodu s TrackingCamera == null pocita. Vratit = odkomentovat, ale nejdriv
            // omezit hon na produktovou radu T200 (rs2_query_devices_ex s maskou 0x10), aby se D435
            // pri nem nevytvarely. Registr hw-d435-vlakno-zatuhlo-po-restartu, doc/hardware.md.
//            sensors.Add(TrackingCamera = new T265TrackingCamera(T265Serial));
//            TrackingCamera = new T265TrackingCameraNative(T265Serial);
            // Snimkova frekvence kamer: snizit ji jde kvuli drazsi segmentaci (viz camerafps=
            // a doc/semantic-segmentation.md). Povolene hodnoty hlida uz registr, takze sem
            // prijde jen to, co D435 umi.
            int fps = (int)ParamRegistry.CameraFps.Value;
            if (fps != CameraSettings.DefaultFps)
                Trace.WriteLine($"camerafps={fps}: kamery pojedou {fps} sn/s misto "
                                + $"{CameraSettings.DefaultFps} - mene snimku pro segmentaci i do zaznamu.");
            // camerausb=2: kamery po USB 2, protoze jejich USB 3 linka rusi GPS (zmereno 30. 12. 2026,
            // hw-gps-slaba-po-prestavbe). Musi byt PRED zalozenim driveru - prepnuti kamery odpoji.
            bool usb2 = ParamRegistry.CameraUsb.Is("2");
#if IsARM64
            CameraUsbSwitch.Apply(usb2, new SysfsCameraUsbPorts());
#else
            if (usb2)
                Trace.WriteLine("camerausb=2: prepinani je jen na Orange Pi, kamery zustavaji na lince, na ktere jsou.");
#endif
            // Projekce otocene leve kamery (swapproj=, tema vid-leva-kamera-hlavni-bod): vychozi
            // 'legacy' je puvodni projekce, 'fixed' oprava ze SwapProjection. Hlasi se do Trace
            // (journal); do zaznamu jde hodnota ve vypisu konfigurace, podle ni se ridi i ARBot.Analyze.
            bool swapFix = string.Equals(ParamRegistry.SwapProj.Value, "fixed", StringComparison.OrdinalIgnoreCase);
            if (swapFix)
                Trace.WriteLine("swapproj=fixed: leva D435 s opravenou projekci (hlavni bod W-1-PP, "
                                + "extrinsiky S*M*S). Montaz v Profile je namerena proti puvodni projekci.");
            sensors.Add(LeftCamera = new D435Camera(D435LeftSerial, "Left", fps) { Swap = true, SwapFix = swapFix, ExpectUsb2 = usb2 });
            sensors.Add(RightCamera = new D435Camera(D435RightSerial, "Right", fps) { Swap = false, ExpectUsb2 = usb2 });
            ApplyEstimatedPose();   // muze byt jeste null - runtime ji doplni, az bude fuze

            NeoPixelStart();

            Mode = HwMode.Real;
            Debug.WriteLine("ARBotHW: realny HW aktivni.");

            if (CameraStateChanged != null)
                CameraStateChanged();
        }

        /// <summary>
        /// Vymeni kamery za SIMULOVANE, ktere rendruji scenu z OsmNav mapy a pozy robota
        /// (viz doc/virtual-hw.md). Jmena kamer ("Left"/"Right") i montazni transformace zustavaji
        /// stejne jako u realnych, takze zbytek aplikace (vize, occupancy, UI) rozdil nepozna.
        /// <para>
        /// Virtualni kamera nema <c>Swap</c>: prevraceni leve D435 je artefakt fyzicke montaze,
        /// simulace rovnou rendruje podle montazni transformace.
        /// </para>
        /// <para>
        /// T265 (<see cref="TrackingCamera"/>) zustava nezalozena - virtualni IMU/GPS jsou zatim
        /// otevreny ukol.
        /// </para>
        /// </summary>
        public void SetVirtualHW(VirtualHWOptions options)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            options.Validate();

            SetNoHW();   // uvolni pripadny predchozi HW (kamery i UART senzory)

            // Sdilena instance nastaveni senzoru: bez vyslovneho zadani se bere ta, kterou drzi
            // ARBotHW - jen tak se dá sum a chyby menit za behu z UI (viz VirtualSensors).
            var sensorOptions = options.Sensors ?? VirtualSensors;
            activeSensorOptions = sensorOptions;

            // Sdilena instance parametru sceny (stejny duvod jako u sensorOptions vyse): jen tak
            // jde sum hloubky a drsnost travy menit za behu z UI a z prikazove radky.
            activeSceneOptions = options.Scene ?? VirtualScene;

            // Vypsat, s CIM se opravdu renderuje. Bez teto hlasky byla scena z prikazove radky
            // i z panelu pul dne mrtva a nikdo si toho nevsiml: VirtualHWOptions.Scene mela
            // vychozi new SyntheticSceneOptions(), takze se '??' nikdy neuplatnil a kamery jely
            // s vychozimi hodnotami, zatimco parametry se zapisovaly do VirtualScene, ze ktereho
            // nikdo nerenderoval. Viz VirtualHWOptions.Scene (24. 8. 2026).
            Trace.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "virtualhw scena ({0}): grassheight={1} m, grassrough={2} m, depthnoise={3} m",
                ReferenceEquals(activeSceneOptions, VirtualScene) ? "sdilena, lze menit z UI" : "vlastni instance",
                activeSceneOptions.GrassHeightM, activeSceneOptions.GrassRoughnessM,
                activeSceneOptions.DepthNoiseM));

            var scene = new RoadScene(options.Network, options.Origin);

            sensors.Add(LeftCamera = new VirtualCamera(
                "Left", scene, activeSceneOptions, options.LeftCameraTransform, options.PoseAt, options.Camera));
            sensors.Add(RightCamera = new VirtualCamera(
                "Right", scene, activeSceneOptions, options.RightCameraTransform, options.PoseAt, options.Camera));
            ApplyEstimatedPose();   // POZOR: options.PoseAt je render (camerapose=), tohle je odhad z fuze

            // Ground truth: motory ho posouvaji, GPS a IMU ho zasumene meri.
            SimulatedRobot = new SimulatedRobot(options.WheelBase, TimeBase.Now, options.MaxWheelSpeed)
            {
                X = options.StartX,
                Y = options.StartY,
                Theta = options.StartTheta,
            };
            SimulatedRobot.SetAcceleration(options.Acceleration);
            ApplyVirtualSensorOptions();   // prokluz kol ze sdilene instance (options.Sensors)

            // Nastaveni se predava, aby slo za behu prepnout NOUZOVE ZASTAVENI (panel Tools →
            // Virtualni senzory). Bez nej se handshake mise Robotour v simulaci neda projit.
            sensors.Add((ISensor)(Motor = new VirtualMotors(SimulatedRobot, options: VirtualSensors)));
            Motor.SetRamps(new MotorRamps(options.Acceleration, Profile.EmergencyDeceleration));

            sensors.Add(GPS = new VirtualGps(SimulatedRobot, options.Origin, sensorOptions));
            sensors.Add(IMU = new VirtualImu(SimulatedRobot, sensorOptions));
            // BMS cte TUTEZ instanci nastaveni jako panel (stav nabiti, proud, pritomnost BMS).
            sensors.Add(Bms = new VirtualBms(VirtualSensors));

            Mode = HwMode.Virtual;
            Debug.WriteLine("ARBotHW: virtualni HW aktivni (kamery, motory, GPS a IMU ze simulace).");

            if (CameraStateChanged != null)
                CameraStateChanged();
        }
    }
}

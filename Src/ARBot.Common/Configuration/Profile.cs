using ARBot.Common;
using ARBot.Common.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace ARBot.Common.Configuration
{
    public class Profile
    {
        /// <summary>
        /// Perioda vzorkovani v ms
        /// </summary>
        public static int Ts = 100;

        /// <summary>
        /// Timeout zastaralosti dráhy pro nižší řídicí smyčku [ms]. Když path controller nedostane
        /// novou dráhu déle než tento čas, smyčka nouzově dobrzdí po poslední trase. Viz doc/path-following.md.
        /// </summary>
        public static int PathControlTimeOut = 500;
        /// <summary>
        /// Čas dohledu τ_look [s] pro cílový (lookahead) bod sledování dráhy (<c>L_d = τ_look·v</c>).
        /// </summary>
        public static double LookaheadTime = 0.3;
        /// <summary>
        /// Minimální vzdálenost cílového bodu [m] (floor při nízké rychlosti).
        /// </summary>
        public static double LookaheadMin = 0.15;
        /// <summary>
        /// Bezpečnostní rezerva odečtená od tolerance ε při plánování rohů [m].
        /// </summary>
        public static double PathEpsilonMargin = 0.01;

        /// <summary>
        /// Rozchod kol robotu [m] (vzdalenost stredu stop hnanych kol).
        /// <para>Verze 800: 0,38 zmereno na robotu (autor 30. 12. 2026). Verze PI a zaznamy do prosince
        /// 2026 maji <b>0,41</b>: rozbory, ktere z nej pocitaji otaceni z kol (<c>ARBot.Analyze</c>),
        /// jsou nad nimi o ~8 % vedle. Viz <c>hw-rozchod-verze-800</c>.</para>
        /// </summary>
        public static double Rozchod = 0.38;
        /// <summary>
        /// Uhlova rychlost samovolneho zataceni v radianech na ujety meter.
        /// </summary>
        public static double wErr = 0.0;
        /// <summary>
        /// Polomer kola v metrech.
        /// Druhy cinitel je konstanta urcena merenim, reprezentuje zmacknuti pneumatiky vahou robotu
        /// <para>Verze 800: 0,946 z jizdy 31. 12. 2026 (6,8 km, kola / tetiva GPS 0,975; <c>ARBot.Analyze posegps</c>).
        /// Verze PI a zaznamy do konce roku 2026 maji 0,923. Verze 800 ma nove plaste, stare byly po letech
        /// nejspis mekci (predpoklad autora). Viz hw-prumer-kola-verze-800.</para>
        /// </summary>
        public static double WheelRadius = 0.085944 * 0.946;
#if true   //rychly motor: MY36GP-555, 12 V, 296 ot/min (katalog, naprazdno) - viz doc/hardware.md "Pohon"
        /// <summary>
        /// Prevodovy pomer prevodovky
        /// </summary>
        public static double MotorGearBoxReduction = 27;
        /// <summary>
        /// Maximalni otacky nezatizeneho motoru za sekundu.
        /// <para>⚠️ 260 ot/min na vystupu (katalog uvadi 296) a NEMENIT podle stitku: z teto hodnoty
        /// vznika <see cref="MaxTheoreticalSpeed"/>, tedy plny rozsah prikazu pro motorovou jednotku
        /// (rychlost i jednotky ramp) - musi sedet na max. otacky nastavene v Robotequ.</para>
        /// </summary>
        public static double MotorMaxRPS = 260.0 * MotorGearBoxReduction / 60.0;
        /// <summary>
        /// Pocet pulzu encoderu na jednu otacku MOTORU (16 x 4 hrany). Na otacku kola je to
        /// <c>EncoderCounts * MotorGearBoxReduction</c> - tak ho bere i driver (<c>SDC2160Ex</c>).
        /// </summary>
        public static double EncoderCounts = 16*4;
        /// <summary>
        /// Maximalni dovolena rychlost v m/s
        /// </summary>
//        public static double MaxAllowedSpeed = WheelPerimeter * MotorMaxRPS / MotorGearBoxReduction;
        public static double MaxAllowedSpeed = 1.2;
#else
        /// <summary>
        /// Maximalni otacky nezatizeneho motoru za sekundu
        /// </summary>
        public static double MotorMaxRPS = 6400.0 / 60.0;
        /// <summary>
        /// Prevodovy pomer prevodovky
        /// </summary>
        public static double MotorGearBoxReduction = 50.9;
        /// <summary>
        /// Pocet pulzu encoderu na jednu otacku kola
        /// </summary>
        public static double EncoderCounts = 12;
        /// <summary>
        /// Maximalni dovolena rychlost v m/s
        /// </summary>
//        public static double MaxAllowedSpeed = WheelPerimeter * MotorMaxRPS / MotorGearBoxReduction;
        public static double MaxAllowedSpeed = 0.8;
#endif

        /// <summary>
        /// Obvod kola
        /// </summary>
        public static double WheelPerimeter = WheelRadius * 2 * Math.PI;
        /// <summary>
        /// Maximalni dovolena rychlost otaceni v rad/s
        /// </summary>
        public static double MaxAllowedRotationSpeed = Math.PI/6;
        /// <summary>
        /// Maximalni technicky dosazitelna rychlost v m/s 
        /// </summary>
        public static double MaxTheoreticalSpeed = WheelPerimeter*MotorMaxRPS / MotorGearBoxReduction;
        /// <summary>
        /// Maximalni zrychleni v m/(s^2)
        /// </summary>
        /// <remarks>
        /// Magicky koeficient 0.45 je odhad z odezvy na jednotkovy skok, aby fungovat Regulator a nedochazelo k preregulovani
        /// </remarks>
        public static double MaxAcceleration = 0.40;// * WheelPerimeter * MotorMaxRPS / MotorGearBoxReduction ;
        // MaxDecceleration (0,40) zrusena 6. 10. 2026 (rozhodnuti autora): pro beznou jizdu plati JEDNA
        // rampa MaxAcceleration pro rozjezd i brzdeni. Rozjezd a brzdeni s ruznou rampou by u zmeny
        // rychlosti po kolech nebyly symetricke; zvlast je jen nouzove zastaveni
        // (EmergencyDeceleration). Viz doc/decisions.md.

        /// <summary>
        /// Zpomaleni motorove jednotky pri NOUZOVEM zastaveni a watchdogu [m/s²] (skript 2.2,
        /// <c>VAR 9</c>; viz <see cref="Devices.MotorRamps"/>). 1,0 = to, s cim robot fakticky
        /// brzdil cele zari 2026: prevod zrychleni do skriptu byl do 5. 10. 2026 chybne 2,6x
        /// strmejsi (0,40 → 1,04 m/s²), a nouzova zastaveni v zaznamech fungovala (z 1,7 m/s
        /// ~1,4 m). Strmejsi hodnota se musi nejdriv zmerit (prokluz, naklad).
        /// </summary>
        public static double EmergencyDeceleration = 1.0;

        /// <summary>
        /// Robot se bude snazit zastavit dle udaju z lidaru LidarSafetyZone mru pred prekazkou.
        /// </summary>
        public static double LidarSafetyZone = 0.6;

        /// <summary>
        /// Vychozi snimkova frekvence kamer [sn/s]. Bydli tu (a ne v <c>CameraSettings</c>),
        /// aby ji videl registr parametru - <c>Common</c> na <c>HAL</c> nereferencuje a default
        /// se ma psat jen jednou. Povolene hodnoty hlida <c>ParamParsers.CameraFps</c>.
        /// </summary>
        public static int CameraFps = 30;

        /// <summary>
        /// Bezpecna vzdalenost prekazek od robota, aby projel.
        /// TVRDY minimalni odstup - planovac ho nikdy neporusi (blize je neprujezdno).
        /// </summary>
        public static double SafeDist = 0.4;

        /// <summary>
        /// Odstup od prekazek, od ktereho uz se rychlost neomezuje - dal je bezpecne volno pro
        /// prujezd i otoceni. Mezi <see cref="SafeDist"/> a timto odstupem se rychlost linearne
        /// snizuje (u BOCNIHO odstupu nejde o brzdnou drahu - ta je zvlast v brzdne obalce).
        /// Viz doc/occupancy-and-local-planning.md.
        /// </summary>
        public static double PrefDist = 0.8;

        /// <summary>
        /// Seriove porty UART senzoru podle platformy (default parametru UartAHRS= / UartMotor= /
        /// UartGPS=; prazdny = senzor se nezaklada). Do 4. 9. 2026 bydlely v ARBotHW.Init a registr
        /// je vedl jako "default z kodu podle detekce" - zadna detekce ale neni, jsou to konstanty
        /// podle platformy, tedy vlastnost zeleza jako ostatni pole Profile.
        ///
        /// <para>OrangePI/Armbian: zmereno na robotu 31. 8. 2026 (OrangePi5Ultra/find-serial-ports.sh) -
        /// vsechny tri periferie visi na USB, zadny onboard UART se nepouziva: VN100 IMU pres prevodnik
        /// CP2102 (/dev/ttyUSB0), SDC2160Ex ma vlastni USB CDC-ACM (/dev/ttyACM0), u-blox GPS take
        /// (/dev/ttyACM1). Zapsana jsou jmena z /dev/serial/by-id, ne ttyUSB0/ttyACM0: cisla uzlu se
        /// prideluji podle poradi enumerace USB, takze prohozeni GPS a motoru po restartu nebo po
        /// prepojeni kabelu je realne - a bylo by TICHE (oba jsou ttyACM*, oba se otevrou). Jmeno
        /// v by-id plyne z USB deskriptoru, takze drzi. Predchozi "/dev/ttyS0" byl jen odhad a byl
        /// spatne: na RK3588 zadny /dev/ttyS0 neexistuje, jediny zivy onboard UART je ttyS7 a drzi
        /// si ho bluetooth.</para>
        ///
        /// <para>PortBms (chytrá BMS JBD-DP04S007 přes převodník USB–UART, RS485 nemá - doc/hardware.md)
        /// je zatím všude prázdný - cesta by-id se zjistí
        /// až na robotu (doc/plan-bms-jbd.md, fáze 4).</para>
        /// </summary>
#if IsX64
        public static string PortAHRS = "COM5";
        public static string PortMotor = "COM9";
        public static string PortGPS = "COM8";
        public static string PortBms = null;
#elif IsARM64
        public static string PortAHRS = "/dev/serial/by-id/usb-Silicon_Labs_CP2102_USB_to_UART_Bridge_Controller_0001-if00-port0";
        public static string PortMotor = "/dev/serial/by-id/usb-Roboteq_Motor_Controller_SDC2XXX-if00";
        public static string PortGPS = "/dev/serial/by-id/usb-u-blox_AG_-_www.u-blox.com_u-blox_GNSS_receiver-if00";
        public static string PortBms = null;
#else
        public static string PortAHRS = null;
        public static string PortMotor = null;
        public static string PortGPS = null;
        public static string PortBms = null;
#endif

        /// <summary>
        /// Vychozi cesta k chytre BMS (parametr <c>bms=</c>): na Orange Pi <c>ble</c> - BMS v robotu
        /// (JBD-DP04S007) odpovida pres Bluetooth LE a UART prevodnik 22. 12. 2026 znicilo 12,7 V
        /// z konektoru (doc/hardware.md); jinde <c>uart</c>, tedy jen kdyz je zadany <c>UartBms=</c>.
        /// </summary>
        public static string BmsMode =
#if IsARM64
            "ble";
#else
            "uart";
#endif

        /// <summary>
        /// Adresa Bluetooth BMS pro <c>bms=ble</c> (parametr <c>bmsble=</c>). Na Orange Pi je to BMS
        /// tohoto robotu, hlasi se jmenem "ARBot" (zjisteno skenem 22. 12. 2026); jinde prazdna.
        /// Adresa neni tajemstvi - zarizeni ji samo vysila v reklame BLE.
        /// </summary>
        public static string BmsBle =
#if IsARM64
            "A5:C2:3A:5A:C0:B4";
#else
            "";
#endif

        /// <summary>
        /// Posunuti lidaru vuci referencnimu bodu robotu (prusecik osy rotace a zeme).
        /// </summary>
        public static Vector3 LidarOffset = new Vector3(0, 0.08f, 0);
        /// <summary>
        /// Posunuti lidaru vuci referencnimu bodu robotu (prusecik osy rotace a zeme).
        /// </summary>
        public static Point2D LidarOffset2D = new Point2D(0.08, 0);

        /// <summary>
        /// Posunuti leve kamery vuci referencnimu bodu robotu (prusecik osy rotace a zeme).
        /// </summary>
        public static Vector3 LeftCameraOff = new Vector3(0.0155f, 0.1f, 0.491f);
        /// <summary>
        /// Posunuti prave kamery vuci referencnimu bodu robotu (prusecik osy rotace a zeme).
        /// </summary>
        public static Vector3 RightCameraOff = new Vector3(-0.0155f, -0.1f, 0.493f);
        /// <summary>
        /// Pootoceni stereoskopicke kamery oproti primemu smeru v radianech
        /// </summary>
        /// <remarks>Zmereno 25. 12. 2026 proti rovne stene (doc/traversability-grid.md, "Yaw kamer proti
        /// stene"): uhel mezi kamerami 56 stupnu, na kameru +-28 s nejistotou ~0,5-1. Do te doby 29
        /// (nominal, nemereny).</remarks>
        public static double CameraYaw = Conversions.Deg2Rad(28.0);
        // <summary>
        // Skloneni stereoskopicke kamery oproti horizontu v radianech, - je smerem dolu
        // </summary>
//        public static double CameraPitch = Conversions.Deg2Rad(-23.5);



        /// <summary>
        /// Transformace leve kamery
        /// </summary>
        /// <remarks>Sklon, naklon a vyska obou kamer zmereny 25. 12. 2026 po prestavbe robotu z roviny
        /// podlahy, ostruha vzadu (doc/traversability-grid.md, "Montaz kamer po prestavbe"); u leve pro
        /// <c>swapproj=legacy</c>, s <c>fixed</c> vychazi sklon o +0,3 stupne jinak. Yaw viz
        /// <see cref="CameraYaw"/>; posun X/Y zmereny neni, zustal puvodni.</remarks>
        public static Matrix4x4 LeftCameraTransform = Conversions.CameraToWorldTransform(CameraYaw, Conversions.Deg2Rad(-23.7), Conversions.Deg2Rad(-0.7), LeftCameraOff);
        /// <summary>
        /// Transformace prave kamery
        /// </summary>
        public static Matrix4x4 RightCameraTransform = Conversions.CameraToWorldTransform(-CameraYaw, Conversions.Deg2Rad(-21.9), Conversions.Deg2Rad(0.15), RightCameraOff);
        /// <summary>
        /// Rotace leve kamery
        /// </summary>
        public static Matrix4x4 LeftCameraRotation = Conversions.CameraToWorldTransform(CameraYaw, Conversions.Deg2Rad(-23.7), Conversions.Deg2Rad(-0.7), new Vector3(0, 0, 0));
        /// <summary>
        /// Rotace prave kamery
        /// </summary>
        public static Matrix4x4 RightCameraRotation = Conversions.CameraToWorldTransform(-CameraYaw, Conversions.Deg2Rad(-21.9), Conversions.Deg2Rad(0.15), new Vector3(0, 0, 0));


        /// <summary>
        /// Magneticka deklinace - odklon magnetickeho severu od geometrickeho ve stupnich. Kladny na vychod.
        /// Pouzivat jen pokud neni reseno kompasem
        /// </summary>
        public static double DeklinaceDeg = 0;

        /// <summary>
        /// Magneticka deklinace - odklon magnetickeho severu od geometrickeho v darianech. Kladny na vychod.
        /// </summary>
        public static double DeklinaceRad { get { return Conversions.Deg2Rad(DeklinaceDeg); } }
    }
}

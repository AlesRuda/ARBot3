using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ARBot.Common.Common;
using ARBot.Common.Communication;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Models;

namespace ARBot.Common.Diagnostics
{
    /// <summary>Trida hlidace svislice VPE (<see cref="VpeTiltDetector"/>).</summary>
    public enum VpeTiltClass
    {
        /// <summary>Bez dat nebo bez rozporu.</summary>
        Ok = 0,
        /// <summary>Svislice VPE se rozesla s vlastni svislici a tahne VN yaw (δψ).</summary>
        Vpe = 1,
        /// <summary>VN yaw nesouhlasi s kurzem z pole, ale ne kvuli svislici (kalibrace, zelezo, VPE zaostava).</summary>
        Pole = 2,
        /// <summary>Pevna brana |B| je zavrena (zneplatnena kalibrace magnetometru).</summary>
        Brana = 3,
    }

    /// <summary>Odecet hlidace svislice VPE (mediany za posledni sekundu a stav).</summary>
    public readonly struct VpeTiltReading
    {
        /// <summary>Vytvori odecet.</summary>
        public VpeTiltReading(bool valid, VpeTiltClass cls, double tiltErrDeg, double dpsiDeg, double deltaDeg, string text)
        {
            Valid = valid; Class = cls; TiltErrDeg = tiltErrDeg; DpsiDeg = dpsiDeg; DeltaDeg = deltaDeg; Text = text ?? string.Empty;
        }
        /// <summary>Je odecet cerstvy?</summary>
        public bool Valid { get; }
        /// <summary>Trida.</summary>
        public VpeTiltClass Class { get; }
        /// <summary>Uhel mezi svislici VPE a vlastni svislici [°].</summary>
        public double TiltErrDeg { get; }
        /// <summary>δψ: kurz z pole s vlastni svislici minus s VPE svislici [°] (prispevek chyby svislice do kurzu).</summary>
        public double DpsiDeg { get; }
        /// <summary>Δ: kurz z pole (vlastni svislice) minus VN yaw [°].</summary>
        public double DeltaDeg { get; }
        /// <summary>Text pro stranku nahledu, kdyz trida neni OK.</summary>
        public string Text { get; }
    }

    /// <summary>
    /// <b>Hlidac svislice VPE ve VN100</b> (faze 5, doc/plan-ekf-faze5-naklony.md § 6). Vlastni svislice
    /// (<see cref="TiltObserver"/> nad gyrem a akcelerometrem s odectenou dynamikou z kol) proti svislici
    /// VPE z <c>YPR()</c>; kazdou sekundu median <c>δψ = ψ_pole(vlastni) − ψ_pole(VPE)</c> (prispevek
    /// chyby svislice do kurzu, ≈ vychodni slozka × tan I) a <c>Δ = ψ_pole(vlastni) − VN yaw</c>.
    ///
    /// <para><b>Tridy</b> (prahy z navrhu, overene nad dev sadou 25. 11. 2026: na peti jizdach bez
    /// epizody 0 poplachu, extrem 23. 9. poplach za 30–49 s): VPE = median |δψ| za 60 s nad
    /// <see cref="VpeDeg"/> aspon 30 s (konec pod polovinou 60 s); POLE = median |Δ| za 60 s nad
    /// <see cref="PoleDeg"/> aspon 60 s, kdyz neplati VPE (konec pod polovinou 60 s); BRANA = pevna brana
    /// |B| zavrena aspon 10 s. ⚠️ <b>Rozhoduje δψ, ne Δ:</b> 14. 9. 2026 (zelezo kabelu, VPE v poradku)
    /// bylo Δ 15–67°, hlidac podle Δ by tam hlasil falesnou poruchu VPE. Celkovy naklon hlidacem neni
    /// (27. 9. 3–9° a yaw sedel).</para>
    ///
    /// <para>Jen hlasi, fuzi nemeni. Vola se z jednoho vlakna; cas je razitko zprav (<see cref="TimeBase"/>).</para>
    /// </summary>
    public sealed class VpeTiltDetector
    {
        /// <summary>Prah tridy VPE [°].</summary>
        public const double VpeDeg = 6;
        /// <summary>Prah tridy POLE [°].</summary>
        public const double PoleDeg = 8;

        private readonly FusionConfig cfg;
        private readonly AccelTiltWindow acc;
        private readonly TiltObserver obs;
        private readonly FieldWindow pole;
        private readonly List<double> sTilt = new List<double>(), sDpsi = new List<double>(), sDelta = new List<double>();
        private int sBrana, sN;
        private long sekunda = long.MinValue;
        private readonly Queue<(long S, double D, double De)> okno = new Queue<(long, double, double)>();
        private long nadVpe = -1, podVpe = -1, nadPole = -1, podPole = -1, branaOd = -1, branaOtev = -1;
        private VpeTiltClass trida;
        private double lTilt = double.NaN, lDpsi = double.NaN, lDelta = double.NaN;
        private DateTime lastEval;

        /// <param name="config">Konfigurace fuze (okna, brany pole, Kp/Ki filtru, D); <c>null</c> = vychozi.</param>
        public VpeTiltDetector(FusionConfig config = null)
        {
            cfg = config ?? new FusionConfig();
            acc = new AccelTiltWindow(cfg.FieldAccWindowSec, cfg.FieldAccGate, cfg.FieldDynAccMax, cfg.FieldWheelWindowSec, cfg.FieldDynComp);
            obs = new TiltObserver(cfg.FieldTiltKp, cfg.FieldTiltKi);
            pole = new FieldWindow(cfg.FieldAccWindowSec, cfg.FieldBRefG, cfg.FieldBRefTol, cfg.FieldBShortTol, cfg.FieldDipTolRad);
        }

        /// <summary>Aktualni trida.</summary>
        public VpeTiltClass Class => trida;

        /// <summary>Zpracuje zpravu (<see cref="IMUState"/> s absolutnim kurzem, <see cref="MotorStateBase"/>); hlasky prida do <paramref name="lines"/>.</summary>
        public void Feed(Message msg, List<string> lines)
        {
            if (msg is MotorStateBase mo && mo.HasMeasurement && mo.TimeStamp != default)
            {
                acc.AddWheels(mo.TimeStamp, 0.5 * (mo.LeftWheelSpeed + mo.RightWheelSpeed));
                return;
            }
            if (!(msg is IMUState imu) || !imu.HasAbsoluteHeading || !imu.Acceleration.HasValue
                || !imu.AngularVelocity.HasValue || !imu.Rotation.HasValue || imu.TimeStamp == default) return;
            var t = imu.TimeStamp;
            long s = t.Ticks / TimeSpan.TicksPerSecond;
            if (s != sekunda)
            {
                if (sekunda != long.MinValue && s > sekunda) UzavriSekundu(sekunda, lines);
                if (s < sekunda) Reset();
                sekunda = s;
            }
            var a = acc.Add(t, imu.Acceleration.Value, imu.AngularVelocity.Value);
            obs.Step(t, imu.AngularVelocity.Value, a);
            if (!imu.Magnetometer.HasValue || !obs.Initialized) return;
            pole.Add(t, imu.Magnetometer.Value, imu.AngularVelocity.Value.Z);
            var ypr = imu.YPR();
            if (ypr == null) return;
            var (mx, my, mz) = pole.Mean;
            var uv = TiltMath.Up(ypr.Pitch, ypr.Roll);
            // + PhaseLag: prumer pole dava kurz ve stredu okna, yaw je okamzity (v zatacce by se Δ
            // posunulo o ω·W/2; δψ se tim nemeni, obe vetve maji tentyz prumer).
            double psiF = TiltMath.FieldHeading(mx, my, mz, obs.Ux, obs.Uy, obs.Uz, cfg.FieldHeadingOffsetRad, out _) + pole.PhaseLag;
            double psiV = TiltMath.FieldHeading(mx, my, mz, uv.X, uv.Y, uv.Z, cfg.FieldHeadingOffsetRad, out _) + pole.PhaseLag;
            if (!double.IsFinite(psiF) || !double.IsFinite(psiV)) return;
            double dot = Math.Clamp(uv.X * obs.Ux + uv.Y * obs.Uy + uv.Z * obs.Uz, -1, 1);
            sTilt.Add(Conversions.Rad2Deg(Math.Acos(dot)));
            sDpsi.Add(Conversions.Rad2Deg(TiltMath.Wrap(psiF - psiV)));
            sDelta.Add(Conversions.Rad2Deg(TiltMath.Wrap(psiF - ypr.Yaw)));
            string brana = pole.Gate(t, obs.Ux, obs.Uy, obs.Uz, out _, out _);
            if (brana == "pole: |B| mimo kalibraci") sBrana++;
            sN++;
            lastEval = t;
        }

        private void Reset()
        {
            sTilt.Clear(); sDpsi.Clear(); sDelta.Clear(); sBrana = sN = 0;
            okno.Clear(); nadVpe = podVpe = nadPole = podPole = branaOd = branaOtev = -1;
        }

        private void UzavriSekundu(long s, List<string> lines)
        {
            if (sN == 0) return;
            lTilt = Med(sTilt); lDpsi = Med(sDpsi); lDelta = Med(sDelta);
            bool brana = sBrana > sN / 2;
            sTilt.Clear(); sDpsi.Clear(); sDelta.Clear(); sBrana = sN = 0;

            okno.Enqueue((s, Math.Abs(lDpsi), Math.Abs(lDelta)));
            while (okno.Count > 0 && okno.Peek().S <= s - 60) okno.Dequeue();
            double mD = Med(okno.Select(q => q.D)), mDe = Med(okno.Select(q => q.De));
            var pred = trida;

            if (brana) { branaOtev = -1; if (branaOd < 0) branaOd = s; } else { branaOd = -1; if (branaOtev < 0) branaOtev = s; }
            if (trida == VpeTiltClass.Brana)
            {
                if (!brana && s - branaOtev >= 10) trida = VpeTiltClass.Ok;
            }
            else if (branaOd >= 0 && s - branaOd >= 10)
            {
                trida = VpeTiltClass.Brana;
            }

            if (trida != VpeTiltClass.Brana)
            {
                if (trida != VpeTiltClass.Vpe)
                {
                    nadVpe = mD > VpeDeg ? (nadVpe < 0 ? s : nadVpe) : -1;
                    if (nadVpe >= 0 && s - nadVpe >= 30) { trida = VpeTiltClass.Vpe; podVpe = -1; }
                }
                else
                {
                    podVpe = mD < VpeDeg / 2 ? (podVpe < 0 ? s : podVpe) : -1;
                    if (podVpe >= 0 && s - podVpe >= 60) { trida = VpeTiltClass.Ok; nadVpe = -1; }
                }
                if (trida == VpeTiltClass.Ok)
                {
                    nadPole = mDe > PoleDeg ? (nadPole < 0 ? s : nadPole) : -1;
                    if (nadPole >= 0 && s - nadPole >= 60) { trida = VpeTiltClass.Pole; podPole = -1; }
                }
                else if (trida == VpeTiltClass.Pole)
                {
                    podPole = mDe < PoleDeg / 2 ? (podPole < 0 ? s : podPole) : -1;
                    if (podPole >= 0 && s - podPole >= 60) { trida = VpeTiltClass.Ok; nadPole = -1; }
                }
            }

            if (trida != pred)
                lines.Add(string.Format(CultureInfo.InvariantCulture,
                    "VPE: hlidac svislice {0} -> {1} (median 60 s: |δψ| {2:F1} deg, |Δ| {3:F1} deg; posledni s: svislice VPE − vlastni {4:F1} deg, δψ {5:F1}, Δ {6:F1} deg){7}",
                    pred, trida, mD, mDe, lTilt, lDpsi, lDelta, Popis(trida)));
        }

        private static string Popis(VpeTiltClass c) => c switch
        {
            VpeTiltClass.Vpe => " - svislice VPE je vedle a tahne VN yaw (chyba x tan sklonu pole).",
            VpeTiltClass.Pole => " - VN yaw nesouhlasi s kurzem z pole, svislice ne (kalibrace, zelezo, VPE zaostava za polem).",
            VpeTiltClass.Brana => " - |B| mimo kalibraci, kurz z pole neplatny.",
            _ => ".",
        };

        /// <summary>Odecet v case <paramref name="now"/>; neplatny, kdyz posledni vzorek je starsi nez 5 s.</summary>
        public VpeTiltReading Reading(DateTime now)
        {
            bool valid = lastEval != default && (now - lastEval).TotalSeconds <= 5 && double.IsFinite(lTilt);
            string text = trida switch
            {
                VpeTiltClass.Vpe => string.Format(CultureInfo.InvariantCulture, "VPE: svislice vedle o {0:F0}° → VN kurz o {1:F0}°", lTilt, Math.Abs(lDpsi)),
                VpeTiltClass.Pole => string.Format(CultureInfo.InvariantCulture, "VN kurz ≠ pole o {0:F0}° (pole nebo kalibrace)", Math.Abs(lDelta)),
                VpeTiltClass.Brana => "kurz z pole vypnut: |B| mimo kalibraci",
                _ => null,
            };
            return new VpeTiltReading(valid, trida, lTilt, lDpsi, lDelta, text);
        }

        private static double Med(IEnumerable<double> xs)
        {
            var l = xs.Where(double.IsFinite).OrderBy(x => x).ToList();
            if (l.Count == 0) return double.NaN;
            return l.Count % 2 == 1 ? l[l.Count / 2] : 0.5 * (l[l.Count / 2 - 1] + l[l.Count / 2]);
        }
    }

    /// <summary>
    /// <b>Hlidac svislice VPE</b> jako stupen na Streamu (vzor <see cref="GpsDivergenceMonitor"/>): cte
    /// <see cref="IMUState"/> a <see cref="MotorStateBase"/>, zmenu tridy hlasi do Trace a stranka
    /// nahledu cte stav z tehoz objektu. Zapina ho <c>vpewatch=</c> (vychozi vypnuto). Logika je
    /// v <see cref="VpeTiltDetector"/>.
    /// </summary>
    public sealed class VpeTiltMonitor : MessageTarget
    {
        private readonly VpeTiltDetector detector;
        private readonly Action<string> report;
        private readonly object gate = new object();
        private readonly List<string> lines = new List<string>();

        /// <param name="config">Konfigurace fuze (okna, brany, D).</param>
        /// <param name="report">Kam hlasit radky; <c>null</c> = <c>Trace.WriteLine</c>.</param>
        public VpeTiltMonitor(FusionConfig config, Action<string> report = null)
            // IMU 100 Hz + kola 91 Hz ze Streamu, kde tece vsechno: zahozena zprava = mezera ve vzorcich.
            : base(OverflowPolicy.DropOldest, 1024)
        {
            detector = new VpeTiltDetector(config);
            this.report = report ?? (s => System.Diagnostics.Trace.WriteLine(s));
        }

        /// <summary>Zpracuje zpravu synchronne (testy, prehravani). Radky jdou do Trace mimo zamek.</summary>
        public void Process(Message msg)
        {
            string[] toReport = null;
            lock (gate)
            {
                lines.Clear();
                detector.Feed(msg, lines);
                if (lines.Count > 0) toReport = lines.ToArray();
            }
            if (toReport != null) foreach (var l in toReport) report(l);
        }

        /// <summary>Odecet v case <paramref name="now"/>.</summary>
        public VpeTiltReading Read(DateTime now)
        {
            lock (gate) return detector.Reading(now);
        }

        /// <summary>Odecet ted (<see cref="TimeBase.Now"/>).</summary>
        public VpeTiltReading Read() => Read(TimeBase.Now);

        /// <inheritdoc/>
        protected override void Consume(Message msg)
        {
            if (msg is IMUState || msg is MotorStateBase) Process(msg);
        }
    }
}

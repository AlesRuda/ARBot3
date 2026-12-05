using System;
using System.Globalization;
using ARBot.Common.Common;
using ARBot.Common.Fusion;

namespace ARBot.Common.Diagnostics
{
    /// <summary>
    /// Stav hlidace biasu kompasu pro stranku nahledu (<see cref="CompassBiasGuard.Read"/>).
    /// </summary>
    /// <param name="Valid">Odhad biasu uz existuje (aspon jedna kontrola se stavem fuze).</param>
    /// <param name="BiasDeg">Odhad biasu kompasu <c>b_c</c> [°] pri posledni kontrole.</param>
    /// <param name="StdDeg">Jeho sigma z fuze [°].</param>
    /// <param name="Alarm">Alarm <see cref="CompassBiasAlarm"/> je aktivni.</param>
    /// <param name="Dropping">Pojistka prave nepousti kurz z kompasu do fuze.</param>
    /// <param name="AlarmSec">Jak dlouho alarm trva [s] (k posledni kontrole), jinak 0.</param>
    /// <param name="DroppedHeadings">Kolik kurzu z kompasu pojistka od startu nepustila.</param>
    /// <param name="Text">Hlaska pro hlavicku stranky; prazdna, kdyz alarm neni aktivni.</param>
    public readonly record struct CompassBiasGuardReading(bool Valid, double BiasDeg, double StdDeg, bool Alarm,
                                                          bool Dropping, double AlarmSec, long DroppedHeadings,
                                                          string Text);

    /// <summary>
    /// <b>Pojistka biasu kompasu</b> (faze 2 doc/plan-ekf-chyby-senzoru.md, „Vyhodnoceni pro
    /// provoz“): kdyz je aktivni alarm <see cref="CompassBiasAlarm"/> (odhad <c>b_c</c> nad 15° po 10 s),
    /// kurz z kompasu (<c>IMU/heading</c>, s <c>imuheadingsrc=field</c> kurz z pole) do fuze nejde;
    /// zpet az koncem alarmu (pod 10° po 30 s). Kurz mezitim drzi gyro, GPS kurz a koridor.
    /// Parametr <c>ekfcompassalarmdrop=</c> (<see cref="FusionConfig.CompassBiasAlarmDrop"/>); bez
    /// nej hlidac jen hlasi (Trace a stranka), jako do 29. 11. 2026 hlidac v <c>ControlLoop</c>.
    ///
    /// <para><b>Proc:</b> rozbory 25. 11. 2026 (doc/plan-ekf-chyby-senzoru.md) — alarm se nad 20
    /// jizdami spustil 7× a vzdy pri skutecne poruse kompasu, na zdrave jizde ani jednou. Emulace
    /// teto pojistky nad zaznamy: 23. 9. p90 kurzu proti kurzu z pole 30,7 → 8,6° a 41,7 → 20,7°,
    /// 16. 9. 10,1 → 8,4°, jinde zmena do 0,12°. Strop |b_c| skodi, izolace podle inovace by
    /// vyradila dobry kompas pri rucnim otoceni.</para>
    ///
    /// <para><b>Kdo vola:</b> <see cref="Runtime.DefaultMeasurementMapper"/> pred kazdym kurzem
    /// z kompasu, tedy z <b>konzumniho vlakna fuze</b> (v runtime i pri prehravani zaznamu, takze
    /// prehrani pojistku zopakuje). Stav fuze cte nejvys jednou za <see cref="CheckPeriodSec"/>
    /// v case mereni (<see cref="TimeBase"/>), mezi kontrolami plati posledni rozhodnuti.
    /// <see cref="Read"/> vola stranka nahledu z jineho vlakna, proto zamek.</para>
    ///
    /// <para>⚠️ Kdyz kompas nejde do fuze, <c>b_c</c> se z nej neuci: drzi ho jen vazba v kovarianci
    /// a Gauss–Markov (τ 600 s, ve stani zmrazeny), takze konec alarmu muze trvat minuty i po tom,
    /// co se kompas spravi. To je cena „obnovy az koncem alarmu“ a v emulaci je zapocitana.</para>
    /// </summary>
    public sealed class CompassBiasGuard
    {
        /// <summary>Nejkratsi odstup kontrol stavu fuze [s] (cas mereni).</summary>
        public const double CheckPeriodSec = 1.0;

        private readonly CompassBiasAlarm alarm;
        private readonly object zamek = new object();
        private DateTime posledniKontrola;
        private DateTime alarmOd;
        private CompassBiasGuardReading cteni;
        private long vynechano;

        /// <param name="dropHeading">
        /// <c>true</c> = pri alarmu kurz z kompasu do fuze nepoustet (pojistka); <c>false</c> = jen hlasit.
        /// </param>
        public CompassBiasGuard(bool dropHeading)
        {
            DropHeading = dropHeading;
            alarm = new CompassBiasAlarm();
            if (dropHeading)
            {
                alarm.StartNote = "Kompas (IMU/heading) do fuze nejde, dokud alarm neskonci (ekfcompassalarmdrop=true).";
                alarm.EndNote = "Kompas zpet ve fuzi.";
            }
        }

        /// <summary>Ma pojistka pri alarmu kurz z kompasu vyrazovat?</summary>
        public bool DropHeading { get; }

        /// <summary>
        /// Rozhodni o kurzu z kompasu v case <paramref name="t"/>: <c>true</c> = do fuze nepustit.
        /// Nejvys jednou za <see cref="CheckPeriodSec"/> si vyzada stav fuze
        /// (<paramref name="stateAt"/>, typicky <c>AsyncFusionEngine.GetStateAt</c>; <c>null</c>
        /// = stav neznamy, rozhodnuti se nemeni). Cas jdouci zpet (prehravani se seekem) kontrolu
        /// vynuti. Jen jedno vlakno (konzumni vlakno fuze).
        /// </summary>
        public bool ShouldDrop(DateTime t, Func<DateTime, RobotState> stateAt)
        {
            if (stateAt != null && (posledniKontrola == default || t < posledniKontrola
                                    || (t - posledniKontrola).TotalSeconds >= CheckPeriodSec))
            {
                posledniKontrola = t;
                var rs = stateAt(t);
                if (rs != null) Zpracuj(rs, t);
            }
            bool vyradit = DropHeading && alarm.Active;
            if (vyradit)
                lock (zamek) { vynechano++; cteni = cteni with { DroppedHeadings = vynechano }; }
            return vyradit;
        }

        /// <summary>Posledni stav hlidace (pro stranku nahledu). Vlaknove bezpecne.</summary>
        public CompassBiasGuardReading Read()
        {
            lock (zamek) return cteni;
        }

        private void Zpracuj(RobotState rs, DateTime t)
        {
            if (!rs.TryGetSensorError(StateLayout.CompassBiasName, out var b)) return;
            bool predtim = alarm.Active;
            alarm.Check(rs);
            if (alarm.Active && !predtim) alarmOd = t;

            double deg = Conversions.Rad2Deg(b.Value), std = Conversions.Rad2Deg(b.Std);
            double trva = alarm.Active ? Math.Max(0, (t - alarmOd).TotalSeconds) : 0;
            bool vyrazuje = DropHeading && alarm.Active;
            string text = !alarm.Active ? string.Empty : string.Format(CultureInfo.InvariantCulture,
                "BIAS KOMPASU {0:+0.0;-0.0}° (σ {1:0.0}°), alarm {2:0} s — {3}", deg, std, trva,
                vyrazuje ? "kompas vyřazen z fúze, kurz drží gyro, GPS kurz a koridor"
                         : "kompas nesouhlasí s GPS kurzem a koridorem (pojistka vypnutá)");
            lock (zamek)
                cteni = new CompassBiasGuardReading(true, deg, std, alarm.Active, vyrazuje, trva, vynechano, text);
        }
    }
}

namespace ARBot.Common.Fusion
{
    /// <summary>
    /// Spolecne predikaty nad jmeny zdroju merenii (<see cref="IMeasurement.Source"/>), aby hold-outy
    /// v rozborech nevyrazovaly zdroje kazdy po svem (doc/plan-ekf-faze5-naklony.md § 5.3, test 7).
    /// Vznikl pri revizi faze 5b 25. 11. 2026: hold-out „kurz bez absolutnich referenci“ v
    /// <c>ARBot.Analyze chybyab</c> vyrazoval jen <c>IMU/heading</c>, takze s
    /// <c>imuheadingsrc=field</c> by kurz dal drzel magnetometr pres <c>IMU/fieldheading</c>.
    /// </summary>
    public static class MeasurementSources
    {
        /// <summary>
        /// Je zdroj <b>absolutni kurz z IMU</b> (magnetometr: <c>IMU/heading</c> z yaw VN100,
        /// <c>IMU/fieldheading</c> z pole s vlastni svislici)? Gyro (<c>IMU/gyro</c>,
        /// <c>IMU/gyroxy</c>), naklon (<c>IMU/tilt</c>) ani kurz z GPS nebo koridoru sem nepatri —
        /// ty si rozbory vyrazuji podle predpony <c>GPS/</c> nebo zpravy koridoru.
        /// </summary>
        public static bool IsAbsoluteImuHeading(string source)
            => source == "IMU/heading" || source == "IMU/fieldheading";
    }
}

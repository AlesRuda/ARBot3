using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ARBot.Common.Regulators
{
    /// <summary>
    /// Vysledek vypoctu regulatoru
    /// </summary>
    public class RegulatorResult
    {
        /// <summary>
        /// Dopredna rychlost v m/s
        /// </summary>
        public double Speed;
        /// <summary>
        /// Rychlost otaceni v rad/s a matematickem smyslu (proti smeru hodinovych rucicek)
        /// </summary>
        public double RotationSpeed;
        /// <summary>
        /// Vypoctena doba regulacniho zasahu [s]. Z doby rotacniho zasahu odvozuje
        /// <see cref="IMotionProfile.SpeedLimit"/> strop dopredne rychlosti.
        /// </summary>
        public double RegulationTime;

        /// <summary>
        /// Vsechny tri slozky jako text <c>Speed=…, RotationSpeed=…, RegulationTime=…</c> (bez jednotek).
        /// Cisla formatuje podle aktualni kultury (<c>string.Format</c> bez <c>CultureInfo</c>), takze
        /// desetinny oddelovac zavisi na prostredi a ke strojovemu cteni se vystup nehodi.
        /// </summary>
        public override string ToString()
        {
            return string.Format("Speed={0}, RotationSpeed={1}, RegulationTime={2}", Speed, RotationSpeed, RegulationTime);
        }
    }
}

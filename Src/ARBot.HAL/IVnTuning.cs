using System.Collections.Generic;

namespace ARBot.HAL
{
    /// <summary>
    /// <b>IMU VectorNav s pristupem k registrum pro ladeni VPE</b> (faze 5, doc/plan-ekf-faze5-naklony.md;
    /// tema hw-vn100-vpe-ladeni). Dnes ho implementuje <see cref="Devices.AHRS.VN100IMUBinary"/>;
    /// runtime nema vedet, ktery konkretni driver je pripojeny.
    /// </summary>
    public interface IVnTuning
    {
        /// <summary>
        /// Rychlost robotu vpred [m/s] do registru 50 (velocity aiding). Jen RAM; VPE ji pouzije
        /// k odecteni dynamickeho zrychleni. Dnes se registr nikdy nezapisuje, takze VPE predpoklada
        /// v = 0 i za jizdy (registr 51 je podle ICD vychozi Enable). ⚠️ Na senzoru neovereno.
        /// </summary>
        void SetVelocityAiding(double forwardMps);

        /// <summary>
        /// Precte registry (jen cteni, <c>VNRRG</c>); hodnoty <c>null</c> = registr neodpovedel.
        /// ⚠️ Pomale (az ~2 s na registr) - volat jen mimo ridici smycku.
        /// </summary>
        IReadOnlyList<(int Register, double[] Values)> ReadRegisters(IEnumerable<int> registers);
    }
}

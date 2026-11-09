using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ARBot.Common.Regulators
{
    /// <summary>
    /// Uzel drahy pro regulator: poloha, rychlost v uzlu a tolerance. Vstup
    /// <see cref="IPathPlanner.Plan"/> (draha, aspon 2 uzly) i <see cref="PointRegulator"/> (jeden cil);
    /// v runtime ho vyrabi lokalni planovac (<c>LocalPathPlanner</c>) a do zaznamu jde
    /// v <see cref="Logs.LocalPlanMsg"/>. Viz doc/path-following.md.
    /// </summary>
    /// <remarks>
    /// <para><b>Soustava:</b> <see cref="X"/>, <see cref="Y"/> a <see cref="Orientation"/> jsou v soustave
    /// pozy, kterou regulator dostava v <see cref="IRegulator.Control"/>. V runtime je to soustava
    /// lokalni vrstvy (<c>localframe=</c>, <see cref="Fusion.LocalFrame"/>, vychozi odometricka), tedy
    /// ne nutne svet ENU; do sveta je prevadi <see cref="Logs.LocalPlanMsg.InWorldFrame"/>. Viz
    /// doc/occupancy-and-local-planning.md, "Soustava lokalni vrstvy".</para>
    /// <para><b>Uzel se po predani nesmi menit:</b> <see cref="PathPlanner"/> preda pole uzlu do
    /// <see cref="PathResult"/> bez kopie (<see cref="PathResult.WayPoints"/>) a z hodnot v case
    /// planovani predpocita useky a obalku rychlosti; <see cref="PathResult"/> i <see cref="PointRegulator"/>
    /// pak <see cref="X"/>, <see cref="Y"/>, <see cref="Speed"/> a <see cref="MaxPositionError"/> ctou
    /// znovu pri kazdem <see cref="IRegulator.Control"/>. Zmena uzlu po predani by rozesla predpocet
    /// s tim, co regulator cte. Kdo potrebuje jinou hodnotu, vyrobi kopii (tak to dela
    /// <c>ARBot.Analyze drive</c>).</para>
    /// <para><see cref="Logs.LocalPlanMsg"/> zapisuje pole uzlu jedno po druhem (<see cref="Orientation"/>
    /// s priznakem, zda je zadana), takze pridani, odebrani nebo zmena typu pole, ktere ma jit do
    /// zaznamu, znamena novou verzi zpravy (<see cref="Logs.LocalPlanMsg.FormatVersion"/>).</para>
    /// </remarks>
    public class RegulatorWayPoint
    {
        /// <summary>Poloha uzlu, osa X [m], v soustave pozy regulatoru (viz popis tridy).</summary>
        public double X;
        /// <summary>Poloha uzlu, osa Y [m], v soustave pozy regulatoru (viz popis tridy).</summary>
        public double Y;
        /// <summary>Tolerance polohy uzlu [m].</summary>
        /// <remarks>
        /// Vyznam podle mista v draze: u vnitrniho uzlu tolerance pruchodu ε, ze ktere
        /// <see cref="PathPlanner"/> spocte polomer oblouku rohu (<see cref="PathPlanner.CornerSpeed"/>);
        /// u posledniho uzlu (a u cile <see cref="PointRegulator"/>) polomer dojezdu, uvnitr ktereho
        /// regulator hlasi <see cref="IRegulator.IsFinished"/>. U prvniho uzlu drahy se necte.
        /// <c>LocalPathPlanner</c> sem dava volnou rezervu <c>odstup − SafeDist</c> orezanou na
        /// <c>EpsMin..EpsMax</c>, aby zaobleni rohu nezasahlo do bezpecnostniho odstupu.
        /// </remarks>
        public double MaxPositionError=0.1;
        /// <summary>Rychlost v uzlu [m/s].</summary>
        /// <remarks>
        /// U posledniho uzlu (i u cile <see cref="PointRegulator"/>) pozadovana koncova rychlost,
        /// 0 = zastaveni. <see cref="PointRegulator"/> pri <c>Speed &gt; 0</c> cil nikdy neohlasi jako
        /// dosazeny (pruchod); <see cref="PathResult"/> naopak v toleranci posledniho uzlu vrati nulovy
        /// zasah bez ohledu na jeho <c>Speed</c>.
        /// U ostatnich uzlu (vcetne prvniho) strop rychlosti: v uzlu a od 3. 9. 2026 i podel celeho
        /// useku, ktery z nej vychazi (<see cref="PathResult"/>, doc/path-following.md).
        /// <b>0 tam znamena "bez stropu"</b>, ne zastaveni - proto <c>LocalPathPlanner</c> mezilehlym
        /// uzlum nulu nikdy nedava.
        /// </remarks>
        public double Speed;
        /// <summary>Tolerance rychlosti [m/s] (jednotku uvadi jen zobrazeni ve World pohledu).</summary>
        /// <remarks>Regulatory ani <see cref="PathPlanner"/> ji nectou a <c>LocalPathPlanner</c> ji
        /// nenastavuje (zustava 0); jen se prenasi v <see cref="Logs.LocalPlanMsg"/> a zobrazuje.
        /// K cemu byla zamyslena, zapsane neni (pole je tu od uvodniho commitu).</remarks>
        public double MaxSpeedError;
        /// <summary>
        /// Predepsana orientace v uzlu [rad], null = nepredepsana. <see cref="Logs.LocalPlanMsg.InWorldFrame"/>
        /// ji do sveta prevadi jako uhel v lokalni soustave (<see cref="Fusion.FrameTransform.AngleToWorld"/>).
        /// </summary>
        /// <remarks>Regulatory ani <see cref="PathPlanner"/> ji nectou a <c>LocalPathPlanner</c> ji
        /// nenastavuje; jen se prenasi v <see cref="Logs.LocalPlanMsg"/> a World pohled ji ukazuje
        /// jako orientaci v konci useku.</remarks>
        public double? Orientation;
        /// <summary>Tolerance <see cref="Orientation"/> [rad], vychozi π/2. Necte ji zadny regulator
        /// (viz <see cref="Orientation"/>).</summary>
        public double MaxOrientationError =Math.PI/2;
    }
}

using System;
using System.IO;
using ARBot.Common.Fusion;
using ARBot.Common.Occupancy;
using ARBot.Common.Regulators;

namespace ARBot.Common.Logs
{
    /// <summary>
    /// Odvozena zprava: vysledek lokalniho planovani (<see cref="LocalPlanResult"/>) - cil, waypointy
    /// a diagnostika. Umoznuje ve View zpetne videt, kudy chtel robot jet a proc pripadne nejel.
    /// Viz doc/occupancy-and-local-planning.md.
    /// </summary>
    [Serializable()]
    public class LocalPlanMsg : Message, IHasCaptureTime
    {
        /// <summary>Stav planovani (<see cref="LocalPlanStatus"/> jako int, aby zprava prezila
        /// pripadne doplneni hodnot vyctu).</summary>
        public int Status;
        /// <summary>Pozadovany cil [m] v soustave <see cref="Frame"/> (do verze 2 vzdy world ENU).</summary>
        public double RequestedGoalX;
        /// <summary>Pozadovany cil [m] v soustave <see cref="Frame"/>.</summary>
        public double RequestedGoalY;
        /// <summary>Cil, ke kteremu plan skutecne vede (po oriznuti na grid/horizont) [m].</summary>
        public double ReachedGoalX;
        /// <summary>Cil, ke kteremu plan skutecne vede [m].</summary>
        public double ReachedGoalY;
        /// <summary>Cena drahy [s] (jizdni cas vcetne pocatecniho otoceni).</summary>
        public double CostSeconds;
        /// <summary>Delka drahy [m].</summary>
        public double LengthM;
        /// <summary>Nejmensi odstup od neprujezdneho podel drahy [m].</summary>
        public double MinClearanceM;
        /// <summary>Pocet bunek expandovanych v A* (diagnostika vykonu).</summary>
        public int ExpandedCells;
        /// <summary>
        /// Doba prace navigace nad jednim snimkem [ms], wall-clock: <c>GetStateAt</c> (zamek fuze, pripadne
        /// liny prepocet EKF), zapis do gridu, klin, pole odstupu (EDT), A* s vyhlazovanim, stavba regulatoru
        /// a kontrola kolize (<c>LocalNavigator.Process</c>). Bez cekani ve fronte a bez emitu zpravy;
        /// obsahuje preempci, GC i zasek procesu. Rozbor ze zaznamu: <c>ARBot.Analyze perf</c>, blok 7.
        /// </summary>
        public double ComputeMs;

        /// <summary>
        /// Jadro CPU na zacatku a na konci vypoctu (<c>AktualniJadro</c> = sched_getcpu na Linuxu, verze 5,
        /// 13. 10. 2026); -1 = nevi se (starsi verze). RK3588: 0-3 male A55, 4-7 velke A76. Rozlisi,
        /// jestli pomaly prvni snimek po probuzeni navigatoru bezi na malem jadru (lp-vykon-retezu-na-arm).
        /// </summary>
        public short CpuStart = -1, CpuEnd = -1;

        // --- Kde robot stoji (verze 4, 8. 10. 2026) ---
        // Z nich hlidac uvaznuti (StuckMonitor) pojmenuje pricinu stani. Ve starsich verzich chybi
        // (NaN / None) - ze starsiho zaznamu se pricina pozna jen hrubeji (podle stavu planu).

        /// <summary>Vzdalenost robotu od POZADOVANEHO cile [m] (verze 4); NaN = nevi se.</summary>
        public double GoalDistanceM = double.NaN;
        /// <summary>Cim je blokovana bunka pod robotem (<see cref="CellBlockReason"/> jako byte, verze 4).</summary>
        public byte StartBlock;
        /// <summary>Odstup bunky pod robotem od nejblizsi neprujezdne [m] (verze 4); NaN = nevi se.</summary>
        public double StartClearanceM = double.NaN;

        /// <summary>Typovany pohled na <see cref="StartBlock"/>.</summary>
        public CellBlockReason StartBlockReason => (CellBlockReason)StartBlock;

        // --- Objizdeni samostatne prekazky (verze 6, 26. 12. 2026) ---

        /// <summary>Strana, po ktere plan objizdi prekazku: -1 vpravo, +1 vlevo, 0 = nic neobjizdi
        /// (ve verzich do 5 vzdy 0 = nevi se).</summary>
        public sbyte AvoidSide;
        /// <summary>Podelna vzdalenost robotu od blizsiho okraje objizdene prekazky [m]; NaN = zadna.</summary>
        public double AvoidDistanceM = double.NaN;
        /// <summary>Stred objizdene prekazky [m] v soustave <see cref="Frame"/>; NaN = zadna.</summary>
        public double AvoidX = double.NaN, AvoidY = double.NaN;

        // --- Rozpad rychlostni obalky PO UZLECH (verze 2) ---
        // Kazdy waypoint uz nese vyslednou Speed; tohle je jeji ROZPAD, tedy PROC je zrovna takova.
        // Po uzlech, ne jako minimum pres plan: rozdil mezi "leze uz u sebe" a "za dva metry se
        // cesta zuzuje" je pro lecbu podstatny a jedno cislo ho splacne. Do verze 1 se rozpad
        // pocital, ale zustaval v LocalPlanResult, tedy jen v pameti bezici aplikace; ze zaznamu
        // se dal jen REKONSTRUOVAT z gridu (ARBot.Analyze envelope).
        // Uklada se jako float - jsou to metry a rychlosti, kde je krok gridu 5 cm, takze dvojnasobna
        // presnost by jen zdvojnasobila misto (5 hodnot na uzel, ~18 planu/s).
        // Viz doc/occupancy-and-local-planning.md.

        /// <summary>Odstup od nejblizsi neprujezdne bunky u i-teho waypointu [m]; null u verze 1.</summary>
        public float[] EnvClearanceM;

        /// <summary>Priblizovani k prekazce 0..1 ve vzorku, ktery u i-teho waypointu urcil strop
        /// z odstupu (0 = jede podel prekazky, 1 = primo na ni); null u verze 1.</summary>
        public float[] EnvClosing;

        /// <summary>Vzdalenost k prvni bunce, ktera neni <c>Free</c>, merena od i-teho waypointu
        /// DOPREDU [m]; null u verze 1. Male cislo = brzdna obalka vaze.</summary>
        public float[] EnvFreeAheadM;

        /// <summary>Strop z ODSTUPU u i-teho waypointu [m/s]; null u verze 1.</summary>
        public float[] EnvVClearance;

        /// <summary>Strop z BRZDNE OBALKY u i-teho waypointu [m/s]; null u verze 1.</summary>
        public float[] EnvVBrake;

        /// <summary>Nese zprava rozpad obalky? (Verze 1 ho nema.)</summary>
        public bool HasEnvelope => EnvVClearance != null && EnvVClearance.Length > 0;

        /// <summary>Nejmensi vzdalenost k hranici potvrzene sjizdneho podel drahy [m].</summary>
        public double MinFreeAheadM => MinOverInner(EnvFreeAheadM);

        /// <summary>Nejnizsi strop z ODSTUPU od prekazek podel drahy [m/s].</summary>
        public double MinVClear => MinOverInner(EnvVClearance);

        /// <summary>Nejnizsi strop z BRZDNE OBALKY podel drahy [m/s].</summary>
        public double MinVBrake => MinOverInner(EnvVBrake);

        /// <summary>Nejnizsi predepsana rychlost MEZILEHLEHO uzlu [m/s] (uz vcetne podlahy
        /// <c>MinCostSpeed</c>). Rovna-li se podlaze, robot leze.</summary>
        public double MinWayPointSpeed
        {
            get
            {
                if (WayPoints == null || WayPoints.Length < 2) return double.NaN;
                double min = double.MaxValue;
                for (int i = 0; i < WayPoints.Length - 1; i++)
                    if (WayPoints[i].Speed < min) min = WayPoints[i].Speed;
                return min;
            }
        }

        /// <summary>Ktery clen obalky vazal - jen kdyz <see cref="HasEnvelope"/>.</summary>
        public string SpeedLimitedBy
            => !HasEnvelope ? "(neznamo - zaznam verze 1)"
             : MinVBrake <= MinVClear ? "VBrake (hranice potvrzeneho)" : "VClear (odstup od prekazek)";

        /// <summary>
        /// Minimum pres MEZILEHLE uzly (bez posledniho). Posledni uzel je z definice konec drahy -
        /// ma tam freeAhead 0, takze by minimum vzdycky vyslo tam a nic by nereklo.
        /// </summary>
        private static double MinOverInner(float[] v)
        {
            if (v == null || v.Length < 2) return double.NaN;
            double min = double.MaxValue;
            for (int i = 0; i < v.Length - 1; i++) if (v[i] < min) min = v[i];
            return min;
        }
        /// <summary>Waypointy drahy; null nebo prazdne, kdyz plan nevznikl.</summary>
        public RegulatorWayPoint[] WayPoints;
        /// <summary>Cas pozy, ze ktere se planovalo.</summary>
        public DateTime TimeStamp;

        /// <summary>
        /// Soustava, ve ktere jsou souradnice: <see cref="LocalFrame.World"/>, nebo
        /// <see cref="LocalFrame.Odom"/> (parametr <c>localframe=</c>). Do sveta je prevadi
        /// <see cref="Transform"/>, resp. <see cref="InWorldFrame"/>.
        /// </summary>
        public LocalFrame Frame;
        /// <summary>Transformace lokalni soustava → svet v case <see cref="TimeStamp"/>: posun X [m].</summary>
        public double FrameDX;
        /// <summary>Transformace lokalni soustava → svet: posun Y [m].</summary>
        public double FrameDY;
        /// <summary>Transformace lokalni soustava → svet: pootoceni [rad].</summary>
        public double FrameDTheta;

        /// <summary>Transformace lokalni soustava → svet (identita u <see cref="LocalFrame.World"/>).</summary>
        public FrameTransform Transform
        {
            get => new FrameTransform(FrameDX, FrameDY, FrameDTheta);
            set { FrameDX = value.DX; FrameDY = value.DY; FrameDTheta = value.DTheta; }
        }

        /// <summary>
        /// Plan ve <b>svetove</b> soustave pro zobrazeni a rozbor: u identity <b>tentyz objekt</b>,
        /// jinak kopie s prevedenymi waypointy (poloha i orientace) a cili. Rozpad obalky se sdili
        /// (je to skalar na uzel, na soustave nezavisi).
        /// </summary>
        public LocalPlanMsg InWorldFrame()
        {
            var t = Transform;
            if (t.IsIdentity) return this;

            var w = (LocalPlanMsg)MemberwiseClone();
            w.Frame = LocalFrame.World;
            w.Transform = FrameTransform.Identity;
            (w.RequestedGoalX, w.RequestedGoalY) = t.ToWorld(RequestedGoalX, RequestedGoalY);
            (w.ReachedGoalX, w.ReachedGoalY) = t.ToWorld(ReachedGoalX, ReachedGoalY);
            if (!double.IsNaN(AvoidX)) (w.AvoidX, w.AvoidY) = t.ToWorld(AvoidX, AvoidY);
            if (WayPoints != null)
            {
                w.WayPoints = new RegulatorWayPoint[WayPoints.Length];
                for (int i = 0; i < WayPoints.Length; i++)
                {
                    var a = WayPoints[i];
                    var (x, y) = t.ToWorld(a.X, a.Y);
                    w.WayPoints[i] = new RegulatorWayPoint
                    {
                        X = x, Y = y, Speed = a.Speed,
                        MaxPositionError = a.MaxPositionError, MaxSpeedError = a.MaxSpeedError,
                        Orientation = a.Orientation.HasValue ? t.AngleToWorld(a.Orientation.Value) : (double?)null,
                        MaxOrientationError = a.MaxOrientationError,
                    };
                }
            }
            return w;
        }

        /// <summary>Cas porizeni = <see cref="TimeStamp"/>.</summary>
        DateTime IHasCaptureTime.CaptureTime => TimeStamp;

        /// <summary>Typovany pohled na <see cref="Status"/>.</summary>
        public LocalPlanStatus PlanStatus => (LocalPlanStatus)Status;

        /// <summary>Verze formatu serializace (viz doc/record-replay.md -> Verzovani zprav).
        /// <para><b>Verze 2</b> (2026-09-07) pridala <b>rozpad rychlostni obalky</b>
        /// (<see cref="MinFreeAheadM"/>, <see cref="MinVClear"/>, <see cref="MinVBrake"/>,
        /// <see cref="MinWayPointSpeed"/>).</para>
        /// <para><b>Verze 3</b> (2026-10-04) pridala soustavu planu <see cref="Frame"/> a transformaci
        /// do sveta (lp-grid-odometricka-soustava).</para>
        /// <para><b>Verze 4</b> (2026-10-08) pridala, kde robot stoji: <see cref="GoalDistanceM"/>,
        /// <see cref="StartBlock"/>, <see cref="StartClearanceM"/> (hlidac uvaznuti,
        /// nav-uvaznuti-neohlasene).</para>
        /// <para><b>Verze 5</b> (2026-10-13) pridala jadro CPU na zacatku a konci vypoctu
        /// (<see cref="CpuStart"/>, <see cref="CpuEnd"/>; lp-vykon-retezu-na-arm).</para>
        /// <para><b>Verze 6</b> (2026-12-26) pridala objizdenou prekazku a stranu (<see cref="AvoidSide"/>;
        /// lp-vyhybani-citelne-pro-lidi).</para></summary>
        public const int FormatVersion = 6;

        public LocalPlanMsg() : base("LocalPlanMsg", FormatVersion)
        {
        }

        public override void ToData(BinaryWriter bw)
        {
            bw.Write(Status);
            bw.Write(RequestedGoalX);
            bw.Write(RequestedGoalY);
            bw.Write(ReachedGoalX);
            bw.Write(ReachedGoalY);
            bw.Write(CostSeconds);
            bw.Write(LengthM);
            bw.Write(MinClearanceM);
            bw.Write(ExpandedCells);
            bw.Write(ComputeMs);
            Write(bw, TimeStamp);

            int n = WayPoints?.Length ?? 0;
            bw.Write(n);
            for (int i = 0; i < n; i++)
            {
                var w = WayPoints[i];
                bw.Write(w.X);
                bw.Write(w.Y);
                bw.Write(w.Speed);
                bw.Write(w.MaxPositionError);
                bw.Write(w.MaxSpeedError);
                bw.Write(w.Orientation.HasValue);
                if (w.Orientation.HasValue) bw.Write(w.Orientation.Value);
                bw.Write(w.MaxOrientationError);

                // Verze 2: rozpad obalky TOHOTO uzlu. Zapisuje se u waypointu, takze delka pole
                // nemuze rozejit s poctem uzlu; kdyz rozpad chybi, jde tam NaN ("nevim"), ne nula.
                bw.Write(At(EnvClearanceM, i));
                bw.Write(At(EnvClosing, i));
                bw.Write(At(EnvFreeAheadM, i));
                bw.Write(At(EnvVClearance, i));
                bw.Write(At(EnvVBrake, i));
            }

            if (Verze >= 3)
            {
                bw.Write((byte)Frame);
                bw.Write(FrameDX);
                bw.Write(FrameDY);
                bw.Write(FrameDTheta);
            }

            if (Verze >= 4)
            {
                bw.Write(GoalDistanceM);
                bw.Write(StartBlock);
                bw.Write(StartClearanceM);
            }

            if (Verze >= 5)
            {
                bw.Write(CpuStart);
                bw.Write(CpuEnd);
            }

            if (Verze >= 6)
            {
                bw.Write(AvoidSide);
                bw.Write(AvoidDistanceM);
                bw.Write(AvoidX);
                bw.Write(AvoidY);
            }
        }

        public override void FromData(BinaryReader br)
        {
            Status = br.ReadInt32();
            RequestedGoalX = br.ReadDouble();
            RequestedGoalY = br.ReadDouble();
            ReachedGoalX = br.ReadDouble();
            ReachedGoalY = br.ReadDouble();
            CostSeconds = br.ReadDouble();
            LengthM = br.ReadDouble();
            MinClearanceM = br.ReadDouble();
            ExpandedCells = br.ReadInt32();
            ComputeMs = br.ReadDouble();
            TimeStamp = ReadDateTime(br);

            int n = br.ReadInt32();
            WayPoints = new RegulatorWayPoint[n];

            // Verze 2 pridala rozpad obalky u kazdeho uzlu. Starsi zaznamy ho nemaji - pole
            // zustanou null a rozbor si rozpad musi REKONSTRUOVAT z gridu (ARBot.Analyze envelope),
            // ne tvrdit, ze byl nulovy.
            if (Verze >= 2)
            {
                EnvClearanceM = new float[n];
                EnvClosing = new float[n];
                EnvFreeAheadM = new float[n];
                EnvVClearance = new float[n];
                EnvVBrake = new float[n];
            }
            for (int i = 0; i < n; i++)
            {
                var w = new RegulatorWayPoint
                {
                    X = br.ReadDouble(),
                    Y = br.ReadDouble(),
                    Speed = br.ReadDouble(),
                    MaxPositionError = br.ReadDouble(),
                    MaxSpeedError = br.ReadDouble(),
                };
                w.Orientation = br.ReadBoolean() ? br.ReadDouble() : (double?)null;
                w.MaxOrientationError = br.ReadDouble();
                WayPoints[i] = w;

                if (Verze >= 2)
                {
                    EnvClearanceM[i] = br.ReadSingle();
                    EnvClosing[i] = br.ReadSingle();
                    EnvFreeAheadM[i] = br.ReadSingle();
                    EnvVClearance[i] = br.ReadSingle();
                    EnvVBrake[i] = br.ReadSingle();
                }
            }

            // Do verze 2 vcetne je plan vzdy ve svete (Frame = World, transformace identita).
            if (Verze >= 3)
            {
                Frame = (LocalFrame)br.ReadByte();
                FrameDX = br.ReadDouble();
                FrameDY = br.ReadDouble();
                FrameDTheta = br.ReadDouble();
            }

            // Do verze 3 vcetne se nevi, kde robot stoji (NaN / None).
            if (Verze >= 4)
            {
                GoalDistanceM = br.ReadDouble();
                StartBlock = br.ReadByte();
                StartClearanceM = br.ReadDouble();
            }

            // Do verze 4 vcetne se jadro nevi (-1).
            if (Verze >= 5)
            {
                CpuStart = br.ReadInt16();
                CpuEnd = br.ReadInt16();
            }

            // Do verze 5 vcetne se objizdena prekazka nevi (0 / NaN).
            if (Verze >= 6)
            {
                AvoidSide = br.ReadSByte();
                AvoidDistanceM = br.ReadDouble();
                AvoidX = br.ReadDouble();
                AvoidY = br.ReadDouble();
            }
        }

        /// <summary>Prvek pole, nebo NaN, kdyz pole chybi nebo je kratsi (rozpad se neposila).</summary>
        private static float At(float[] v, int i)
            => v != null && i < v.Length ? v[i] : float.NaN;

        public override Message Build() => new LocalPlanMsg();

        public override string ToString()
            => $"LocalPlanMsg {PlanStatus} n={WayPoints?.Length ?? 0} len={LengthM:F2}m " +
               $"clr={MinClearanceM:F2}m cost={CostSeconds:F1}s {ComputeMs:F1}ms";
    }
}

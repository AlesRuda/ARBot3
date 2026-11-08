using System;
using System.IO;

namespace ARBot.Common.Logs
{
    /// <summary>
    /// Odvozena zprava hranove lokalizace: koridor videny kamerami, osa cesty z mapy a rozdil obou
    /// stran — tedy to, co jde (nebo nejde) do fuze.
    ///
    /// <para><b>K cemu to je:</b> aby v telemetrii a v zaznamu bylo videt PROC se (ne)korigovalo,
    /// bez zapinani diagnostiky merenii. Past, kterou to ma vylucit, je stejna jako u plosne
    /// korelace: „duvod = Ok" svitilo i ve chvilich, kdy do fuze nedoslo nic.
    /// Viz doc/map-correlation-localization.md.</para>
    /// </summary>
    [Serializable()]
    public class RoadCorridorMsg : Message, IHasCaptureTime
    {
        /// <summary>Cas snimku, ke kteremu vysledek plati.</summary>
        public DateTime TimeStamp;

        // --- koridor z kamer ---

        /// <summary>Merena sirka koridoru [m].</summary>
        public double Width;

        /// <summary>Merena pricna poloha robotu vuci ose koridoru [m]; kladne = vlevo.</summary>
        public double Lateral;

        /// <summary>Merený smer cesty v ramci robotu [rad].</summary>
        public double DirectionRad;

        /// <summary>Sigma pricne polohy [m] z rozptylu reziduí.</summary>
        public double SigmaLateral;

        /// <summary>Sigma smeru [rad].</summary>
        public double SigmaDirectionRad;

        /// <summary>RMS rezidua bodu od prolozene primky [m] - leva a prava hranice.</summary>
        public double ResidualLeft, ResidualRight;

        /// <summary>Kolik bodu RANSAC pouzil na kazde strane.</summary>
        public int InliersLeft, InliersRight;

        /// <summary>Proc koridor (ne)vznikl (<c>CorridorReason</c> jako byte).</summary>
        public byte CorridorReason;

        // --- mapa a rozdil ---

        /// <summary>Odstup pozy od osy hrany podle mapy [m]; kladne = vlevo.</summary>
        public double MapLateral;

        /// <summary>Sklon hrany vuci kurzu robotu podle mapy [rad].</summary>
        public double MapHeadingRelRad;

        /// <summary>Sirka, se kterou se srovnavalo [m] (z filtru, jinak z mapy).</summary>
        public double MapWidth;

        /// <summary>Sirka po zapracovani tohoto merenia [m].</summary>
        public double FilteredWidth;

        /// <summary>Id cesty (OSM way), ke ktere se merilo.</summary>
        public long WayId;

        /// <summary>Vzdalenost pozy od hrany [m].</summary>
        public double EdgeDistance;

        /// <summary><b>Kamera minus mapa</b> pricne [m] - vlastni chyba lokalizace.</summary>
        public double LateralDisagreement;

        /// <summary>Kamera minus mapa ve sklonu [rad].</summary>
        public double HeadingDisagreementRad;

        /// <summary>
        /// Kamera minus <see cref="MapWidth"/> v sirce [m] — tedy proti <b>filtru</b>, ne proti
        /// mape (mapova hodnota je tu jen u prvniho merenia na hrane).
        ///
        /// <para><b>Past</b> (naměřeno 23. 8. 2026): na rozsirujici se ceste filtr za rampou
        /// trvale zaostava a jeho zaostani se objevi tady, i kdyz kamera meri spravne. Viz
        /// doc/map-correlation-localization.md.</para>
        /// </summary>
        public double WidthDisagreement;

        /// <summary>Poslala se pricna korekce?</summary>
        public bool EmittedLateral;

        /// <summary>Poslala se korekce kurzu?</summary>
        public bool EmittedHeading;

        /// <summary>Proc se z koridoru (ne)stalo merenie (<c>CorridorFixReason</c> jako byte).</summary>
        public byte FixReason;

        /// <summary>
        /// Kolik merenii z hranove lokalizace uz fuze zahodila jako <b>starsi nez okno historie</b>
        /// (kumulativne za beh).
        ///
        /// <para><b>Proc to tu je:</b> <see cref="EmittedLateral"/> rika „poslali jsme", ne
        /// „doslo to". Presne na tuhle past se doplo pocitadlo u plosne korelace
        /// (<see cref="MapCorrelationMsg.DroppedByFusion"/>): telemetrie hlasila „duvod = Ok"
        /// i ve chvili, kdy do fuze nedochazelo nic. Viz doc/map-correlation-localization.md.</para>
        /// </summary>
        public long DroppedByFusion;

        /// <summary>
        /// O kolik se smery obou hranic lisi [rad] - kontrola „je to koridor". Nad
        /// <c>CorridorConfig.MaxParallelErrorRad</c> (10 stupnu) se cyklus zahodi jako
        /// <see cref="ARBot.Common.Localization.CorridorReason.NotParallel"/>.
        ///
        /// <para><b>Proc to je ve zprave</b> (doplneno 22. 8. 2026, verze 2): za jizdy propadalo
        /// <c>NotParallel</c> 132 z 174 sparovanych cyklu, zatimco u stojiciho robota ani jeden -
        /// a ze zaznamu neslo zjistit, jestli je odchylka tesne nad prahem, nebo o rad vedle.
        /// Bez teto hodnoty se ta otazka nedala zodpovedet jinak nez novym behem s ladicim vypisem.
        /// Viz doc/map-correlation-localization.md.</para>
        ///
        /// <para>Ve zpravach verze 1 chybi - nacte se jako 0.</para>
        /// </summary>
        public double ParallelErrorRad;

        /// <summary>
        /// Smery LEVE a PRAVE hranice zvlast [rad] - diagnostika k <see cref="ParallelErrorRad"/>:
        /// rekne, ktera strana je vedle. Ve zpravach verze &lt; 3 chybi (nactou se jako 0).
        /// </summary>
        public double DirectionLeftRad, DirectionRightRad;

        /// <summary>
        /// Prolozene primky jako <b>usecky v ramci robotu</b> [m] (X vpred, Y vlevo) - leva
        /// <c>(LeftFromX, LeftFromY)</c> → <c>(LeftToX, LeftToY)</c>, prava obdobne. Koncove body
        /// odpovidaji rozsahu inlieru, takze usecka ukazuje, ktery usek hranice kamera videla.
        ///
        /// <para><b>Plni se i u ZAMITNUTYCH cyklu</b> (doplneno 23. 8. 2026, verze 4). Cisla
        /// o nerovnobeznosti rikaji ZE je neco spatne, ne CO; usecky jde nakreslit do mapy
        /// (vrstva „Hranice cesty" ve World pohledu) a rovnou videt, kudy prolozeni vedou.
        /// Ve zpravach verze &lt; 4 chybi.</para>
        /// </summary>
        public double LeftFromX, LeftFromY, LeftToX, LeftToY;

        /// <summary>Usecka prave hranice - viz <see cref="LeftFromX"/>.</summary>
        public double RightFromX, RightFromY, RightToX, RightToY;

        /// <summary>Je usecka leve/prave hranice vyplnena?</summary>
        public bool HasLeftLine, HasRightLine;

        /// <summary>
        /// <b>Poza, se kterou se merilo</b> (odhad z fuze v case snimku) — world ENU + kurz [rad].
        /// Od verze 5; ve starsich zpravach chybi a <see cref="HasPose"/> je <c>false</c>.
        ///
        /// <para><b>Nacpak to je:</b> aby se usecky prolozeni daly nakreslit do mapy touz pozou,
        /// se kterou vznikly. Vrstva ve World pohledu driv promitala vsechno „posledni znamou"
        /// pozou, coz za jizdy posouvalo hranice o desitky centimetru (a chyba kurzu se navic
        /// s dalkou nasobi: 1,4 stupne je na 8 m 0,2 m).</para>
        ///
        /// <para><b>Proc ne parovat podle razitka.</b> Neprezilo by to <b>seek</b>: rekonstrukce
        /// stavu dodava posledni zpravu pro kazdy klic <c>(MsgName, Name)</c>, tedy dva snimky
        /// s ruznymi casy, ale jen JEDNU tuto zpravu — ta se trefi nejvys s jednim z nich.
        /// Poza proto musi cestovat ve zprave. Totez plati pro hranicni body, viz
        /// <see cref="ARBot.Common.Devices.CameraFrame.PoseAtCaptureX"/>.</para>
        ///
        /// <para><b>Je to poza PRED korekci</b>, kterou tento cyklus vyrobil — merenie se do fuze
        /// vklada s casem snimku, takze po jeho zapracovani se poza v temze case zmeni
        /// (<c>AsyncFusionEngine</c> je fixed-lag smoother). Pro otazku „souhlasila hranice
        /// s mapou?" je to tak spravne: ukazuje, co se v tu chvili vedelo.</para>
        /// </summary>
        public double PoseX, PoseY, PoseTheta;

        /// <summary>
        /// Chi-kvadrat <b>vybrane</b> hrany a <b>druheho</b> kandidata (verze 6); <c>NaN</c>,
        /// kdyz se prirazeni nepocitalo nebo druhy kandidat nebyl.
        ///
        /// <para><b>Nacpak to je:</b> prah jednoznacnosti jde jen tak proladit <b>offline</b> nad
        /// zaznamem — jinak by se hadal. Hodnoty chodi i u zamitnutych cyklu, protoze prave ty
        /// rikaji, kde byla mapa nejednoznacna.</para>
        /// </summary>
        public double AssocChi2 = double.NaN, AssocChi2Second = double.NaN;

        /// <summary>Kolik kandidatnich hran se posuzovalo, po vetu azimutu (verze 6).</summary>
        public int AssocCandidates;

        /// <summary>Je <see cref="PoseX"/> vyplnena? (Nula je legitimni poloha, proto vlastni priznak.)</summary>
        public bool HasPose;

        /// <summary>Cas porizeni = <see cref="TimeStamp"/>.</summary>
        DateTime IHasCaptureTime.CaptureTime => TimeStamp;

        /// <summary>
        /// <b>Verze 7</b> (24. 9. 2026): merenie z JEDNE hrany. <see cref="SingleSide"/> = ktera
        /// (0 = zadna, 1 = leva, 2 = prava); u prijateho cyklu (<c>FixReason</c> Ok) nese merenie,
        /// jinak jen kandidata. <see cref="Width"/> a <see cref="Lateral"/> jsou u jedne hrany 0 —
        /// pricna poloha je v <see cref="SingleLateral"/> a sirka, se kterou se pocitala,
        /// v <see cref="MapWidth"/>.
        /// </summary>
        public byte SingleSide;

        /// <summary>Znamenkovy odstup jedine hrany od robotu [m] (+ = vlevo).</summary>
        public double EdgeOffset;

        /// <summary>Sigma <see cref="EdgeOffset"/> [m].</summary>
        public double EdgeSigma;

        /// <summary>Pricna poloha z jedne hrany a predpokladane sirky [m].</summary>
        public double SingleLateral;

        /// <summary>Sigma <see cref="SingleLateral"/> vcetne nejistoty sirky [m].</summary>
        public double SingleSigmaLateral;

        /// <summary>Nejistota pouzite sirky (1 sigma) [m].</summary>
        public double SingleWidthStd;

        public RoadCorridorMsg() : base("RoadCorridorMsg", 7)
        {
        }

        public override void ToData(BinaryWriter bw)
        {
            Write(bw, TimeStamp);
            bw.Write(Width);
            bw.Write(Lateral);
            bw.Write(DirectionRad);
            bw.Write(SigmaLateral);
            bw.Write(SigmaDirectionRad);
            bw.Write(ResidualLeft);
            bw.Write(ResidualRight);
            bw.Write(InliersLeft);
            bw.Write(InliersRight);
            bw.Write(CorridorReason);
            bw.Write(MapLateral);
            bw.Write(MapHeadingRelRad);
            bw.Write(MapWidth);
            bw.Write(FilteredWidth);
            bw.Write(WayId);
            bw.Write(EdgeDistance);
            bw.Write(LateralDisagreement);
            bw.Write(HeadingDisagreementRad);
            bw.Write(WidthDisagreement);
            bw.Write(EmittedLateral);
            bw.Write(EmittedHeading);
            bw.Write(FixReason);
            bw.Write(DroppedByFusion);
            bw.Write(ParallelErrorRad);     // verze 2
            bw.Write(DirectionLeftRad);     // verze 3
            bw.Write(DirectionRightRad);

            bw.Write(HasLeftLine);          // verze 4
            bw.Write(LeftFromX); bw.Write(LeftFromY); bw.Write(LeftToX); bw.Write(LeftToY);
            bw.Write(HasRightLine);
            bw.Write(RightFromX); bw.Write(RightFromY); bw.Write(RightToX); bw.Write(RightToY);

            bw.Write(HasPose);              // verze 5
            bw.Write(PoseX); bw.Write(PoseY); bw.Write(PoseTheta);

            bw.Write(AssocChi2);            // verze 6
            bw.Write(AssocChi2Second);
            bw.Write(AssocCandidates);

            bw.Write(SingleSide);           // verze 7
            bw.Write(EdgeOffset);
            bw.Write(EdgeSigma);
            bw.Write(SingleLateral);
            bw.Write(SingleSigmaLateral);
            bw.Write(SingleWidthStd);
        }

        public override void FromData(BinaryReader br)
        {
            TimeStamp = ReadDateTime(br);
            Width = br.ReadDouble();
            Lateral = br.ReadDouble();
            DirectionRad = br.ReadDouble();
            SigmaLateral = br.ReadDouble();
            SigmaDirectionRad = br.ReadDouble();
            ResidualLeft = br.ReadDouble();
            ResidualRight = br.ReadDouble();
            InliersLeft = br.ReadInt32();
            InliersRight = br.ReadInt32();
            CorridorReason = br.ReadByte();
            MapLateral = br.ReadDouble();
            MapHeadingRelRad = br.ReadDouble();
            MapWidth = br.ReadDouble();
            FilteredWidth = br.ReadDouble();
            WayId = br.ReadInt64();
            EdgeDistance = br.ReadDouble();
            LateralDisagreement = br.ReadDouble();
            HeadingDisagreementRad = br.ReadDouble();
            WidthDisagreement = br.ReadDouble();
            EmittedLateral = br.ReadBoolean();
            EmittedHeading = br.ReadBoolean();
            FixReason = br.ReadByte();
            DroppedByFusion = br.ReadInt64();

            // Verze 1 tenhle udaj nemela - starsi zaznamy se nactou s nulou.
            if (Verze >= 2)
                ParallelErrorRad = br.ReadDouble();

            if (Verze >= 3)
            {
                DirectionLeftRad = br.ReadDouble();
                DirectionRightRad = br.ReadDouble();
            }

            if (Verze >= 4)
            {
                HasLeftLine = br.ReadBoolean();
                LeftFromX = br.ReadDouble(); LeftFromY = br.ReadDouble();
                LeftToX = br.ReadDouble(); LeftToY = br.ReadDouble();
                HasRightLine = br.ReadBoolean();
                RightFromX = br.ReadDouble(); RightFromY = br.ReadDouble();
                RightToX = br.ReadDouble(); RightToY = br.ReadDouble();
            }

            if (Verze >= 5)
            {
                HasPose = br.ReadBoolean();
                PoseX = br.ReadDouble(); PoseY = br.ReadDouble(); PoseTheta = br.ReadDouble();
            }

            // Starsi zaznamy prirazeni pres chi-kvadrat nemely - NaN rika "nepocitalo se",
            // coz je jina informace nez nula (ta by znamenala dokonalou shodu).
            if (Verze >= 6)
            {
                AssocChi2 = br.ReadDouble();
                AssocChi2Second = br.ReadDouble();
                AssocCandidates = br.ReadInt32();
            }

            if (Verze >= 7)
            {
                SingleSide = br.ReadByte();
                EdgeOffset = br.ReadDouble();
                EdgeSigma = br.ReadDouble();
                SingleLateral = br.ReadDouble();
                SingleSigmaLateral = br.ReadDouble();
                SingleWidthStd = br.ReadDouble();
            }
        }

        public override Message Build() => new RoadCorridorMsg();
    }
}

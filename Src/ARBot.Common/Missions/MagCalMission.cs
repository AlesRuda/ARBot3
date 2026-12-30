using System;
using System.Diagnostics;
using System.Globalization;
using ARBot.Common.Calibration;
using ARBot.Common.Communication;
using ARBot.Common.Logs;
using ARBot.Common.Models;

namespace ARBot.Common.Missions
{
    /// <summary>
    /// <b>Mise magcal</b> — robot STOJI a meri si vlastni magnetickou kalibraci, kdyz s nim
    /// obsluha otaci rukou. Sourozenec <see cref="FreeRunMission"/>, ale nejjednodussi z misi:
    /// nema cil, nema mapu a <b>neprodukuje mrkev</b>.
    ///
    /// <para><b>Proc mise a ne prepinac.</b> Mise se vylucuji (viz CLAUDE.md), takze se
    /// nevybiraji booleovskymi prepinaci. A jako mise to navic <b>ubira</b> praci:
    /// <see cref="PhaseText"/> JE ten zivy ukazatel pokryti (stranka stav mise uz kresli),
    /// zaznam se rozjede volbou mise, a <see cref="IRegulatorHolder"/> da konstrukcni zaruku,
    /// ze se robot nerozjede.</para>
    ///
    /// <para>⚠️ <b>Bezpecnostni invariant:</b> po <see cref="StartMission"/> je
    /// <c>holder.Regulator == null</c> a mise ho <b>nikdy</b> nenastavi. Hlida to test
    /// <c>PriStartu_JeRegulatorZahozeny</c>.</para>
    ///
    /// <para>Pozor na jmena: <see cref="StartMission"/>, ne <c>Start()</c> — to by kolidovalo se
    /// zdedenou metodou <c>MessageTarget</c>, ktera spousti vlakno stupne (past uz zapsana
    /// u Robotouru).</para>
    ///
    /// <para>Viz doc/plan-vn100-kalibrace.md.</para>
    /// </summary>
    public sealed class MagCalMission : MessageProcessor, IMissionStatus
    {
        private readonly IMagCalControl control;
        private readonly IRegulatorHolder holder;
        private readonly TimeSpan? fitPeriod;
        private MagCalCollector collector;
        private DateTime firstSampleAt, lastSampleAt;
        private bool hsiBezi;

        /// <summary>
        /// Sber stoji: do registru 23 se prave zapisuje, nebo uz je zapsano. Od zapisu cidlo posila
        /// pole OPRAVENE, takze by se dal michaly dve ruzne koule — 29. 12. 2026 z toho stranka po
        /// uspesnem zapisu hlasila „pole se behem mereni menilo".
        /// </summary>
        private volatile bool zmrazeno;

        /// <summary>Stav „zapsano" uz do streamu odesel (staci jednou).</summary>
        private bool zapisOhlasen;

        /// <summary>
        /// Co bylo v registru 23 pred vymazanim — <c>null</c>, kdyz neni co vracet (mise
        /// nezacala, nebo uz se zapsala nova kalibrace).
        /// </summary>
        private string reg23KVraceni;

        /// <summary>Jednotkova kompenzace: <c>C = I</c>, <c>b = 0</c>, tedy nic se neaplikuje.</summary>
        private const string Reg23Jednotkova = "1,0,0,0,1,0,0,0,1,0,0,0";

        public MagCalMission(IMagCalControl control, IRegulatorHolder holder,
                             TimeSpan? fitPeriod = null, int queueCapacity = 4)
            : base(OverflowPolicy.DropOldest, queueCapacity)
        {
            this.control = control ?? throw new ArgumentNullException(nameof(control));
            this.holder = holder ?? throw new ArgumentNullException(nameof(holder));
            this.fitPeriod = fitPeriod;
        }

        /// <summary>Faze automatu.</summary>
        public MagCalPhase Phase { get; private set; } = MagCalPhase.Idle;

        /// <summary>
        /// Referencni <c>|B|</c> [G] z registru 21; nula, dokud mise nezacala. <b>Cte se ze
        /// senzoru</b>, nikde se nepise natvrdo — na tuhle hodnotu se normuje prolozeni.
        /// </summary>
        public double BRefG { get; private set; }

        /// <summary>Registr 23 pri zacatku mise (dvanact cisel), nebo prazdne.</summary>
        public string Reg23Before { get; private set; } = string.Empty;

        /// <summary>Pokryti mericich smeru; <c>null</c>, dokud mise nezacala.</summary>
        public MagCalCoverage Coverage => collector?.Coverage;

        /// <summary>Posledni prolozeni; <c>null</c>, dokud soustava neni urcena.</summary>
        public MagCalResult LastResult => collector?.LastResult;

        /// <summary>Je vysledek pouzitelny k zapisu?</summary>
        public bool Usable => collector?.Usable ?? false;

        /// <summary>Da se zapsat aspon tvrde zelezo? Slabsi brana nez <see cref="Usable"/>.</summary>
        public bool CanWriteHardIron => collector?.CanWriteHardIron ?? false;

        /// <summary>
        /// Byl posledni zapis jen <b>castecny</b> (tvrde zelezo)? Rozhoduje o tom, co se rekne
        /// obsluze — „hotovo" a „hotovo z poloviny" nesmi vypadat stejne.
        /// </summary>
        public bool WrittenHardIronOnly { get; private set; }

        /// <inheritdoc/>
        public string MissionName => "magcal";

        /// <inheritdoc/>
        public string PhaseText => Phase switch
        {
            MagCalPhase.Idle => "Necinna",
            MagCalPhase.NoReference => "NEZACALA: registr 21 (referencni pole) se nepodarilo"
                                       + " precist. Bez nej by se prokladalo proti dohadu.",
            MagCalPhase.NotCleared => "NEZACALA: registr 23 (kompenzace) se nepodarilo precist"
                                      + " nebo vymazat. Merilo by se ze zkompenzovaneho pole,"
                                      + " takze by vysledek nebyl kalibrace, ale zbytek - a jeho"
                                      + " zapis by stavajici kalibraci SMAZAL.",
            MagCalPhase.Written when WrittenHardIronOnly
                => "Zapsano JEN TVRDE ZELEZO - mekke zustava neopravene, takze se chyba kurzu"
                   + " zmensi, ale nezmizi. Pockej ~2 minuty, nez se kurz srovna.",
            MagCalPhase.Written => "Kalibrace zapsana do senzoru a ulozena."
                                   + " Pockej ~2 minuty, nez se kurz srovna.",
            _ => collector?.Verdict ?? "POKRACUJ: jeste zadna data",
        };

        /// <inheritdoc/>
        public MissionWait WaitingFor
            => Phase == MagCalPhase.Collecting || Phase == MagCalPhase.Ready
               ? MissionWait.MagCoverage
               : MissionWait.None;

        /// <inheritdoc/>
        public TimeSpan Elapsed
            => firstSampleAt == default || lastSampleAt <= firstSampleAt
               ? TimeSpan.Zero
               : lastSampleAt - firstSampleAt;

        /// <summary>
        /// Zacatek mise: <b>zahodi regulator</b>, precte registry, <b>vymaze registr 23</b>
        /// a zapne palubni HSI jako nezavislou kontrolu.
        ///
        /// <para>⚠️ <b>Vymazani registru 23 neni opatrnost navic, je to podminka spravnosti.</b>
        /// <c>UncompMag</c> v binarnim vystupu je kompenzovany (zmereno 12. 9. 2026), takze pri
        /// nenulovem registru 23 by mise sbirala uz zkompenzovane pole a prolozeni z nej by
        /// nebylo kalibrace, ale <b>reziduum</b> — a jeho zapis zpatky by dosavadni kalibraci
        /// prepsal matici blizkou jednotkove. Kdyz registr 23 nejde precist ani vymazat, mise
        /// <b>NEZACNE</b> (<see cref="MagCalPhase.NotCleared"/>) — stejny duvod jako u registru 21.
        /// Viz doc/imu-and-frames.md.</para>
        /// </summary>
        public void StartMission()
        {
            // Bezpecnost PRVNI: kdyby cokoli niz vyhodilo vyjimku, robot uz stoji.
            holder.Regulator = null;

            var reg21 = control.ReadRegister(IMagCalControl.RegReference);
            if (reg21 == null || reg21.Length < 3)
            {
                // ⚠️ Radeji stat a rict to, nez merit proti dohadu: bez referencniho |B| by
                // prolozeni normovalo na nahodne cislo a VPE by kalibraci stejne neuveril.
                Phase = MagCalPhase.NoReference;
                Trace.WriteLine("MagCal: registr 21 se nepodarilo precist -> mise NEZACINA."
                                + " Bez referencniho |B| by prolozeni normovalo proti dohadu.");
                return;
            }

            // Prvni tri slozky registru 21 jsou referencni vektor magnetickeho pole.
            BRefG = Math.Sqrt(reg21[0] * reg21[0] + reg21[1] * reg21[1] + reg21[2] * reg21[2]);
            if (!(BRefG > 0))
            {
                Phase = MagCalPhase.NoReference;
                Trace.WriteLine("MagCal: registr 21 hlasi nulove referencni pole -> mise NEZACINA.");
                return;
            }
            Trace.WriteLine($"MagCal: referencni |B| z registru 21 = {BRefG:F4} G.");

            // ⚠️ Registr 23 MUSI byt po dobu mereni jednotkovy - jinak se sbira uz zkompenzovane
            // pole (UncompMag v binarnim vystupu je kompenzovany, zmereno 12. 9. 2026) a
            // prolozeni z nej neni kalibrace, ale REZIDUUM. Zapsat reziduum zpatky do registru 23
            // by dosavadni kalibraci prepsalo matici blizkou jednotkove, tedy smazalo.
            var reg23 = control.ReadRegister(IMagCalControl.RegCompensation);
            if (reg23 == null)
            {
                // Necist a presto mazat nejde: nebylo by co vratit, kdyz mise nedobehne.
                Phase = MagCalPhase.NotCleared;
                Trace.WriteLine("MagCal: registr 23 se nepodarilo precist -> mise NEZACINA."
                                + " Nevime, jestli je jednotkovy, a vymazat ho nejde bezpecne"
                                + " (nebylo by co vratit). Merilo by se ze zkompenzovaneho pole.");
                return;
            }
            Reg23Before = string.Join(",", Array.ConvertAll(reg23,
                v => v.ToString("F6", CultureInfo.InvariantCulture)));

            // Zapisuje se jen do RAM (BEZ SaveToFlash) - vypadek napajeni tim sam vrati puvodni
            // kalibraci z flash. Pojistka zadarmo pro pripad, ze mise nedobehne.
            if (!control.WriteMagCompensation(Reg23Jednotkova))
            {
                Phase = MagCalPhase.NotCleared;
                Trace.WriteLine("MagCal: registr 23 se nepodarilo VYMAZAT -> mise NEZACINA."
                                + " Merilo by se ze zkompenzovaneho pole a vysledek by nebyl"
                                + " kalibrace, ale zbytek.");
                return;
            }
            reg23KVraceni = Reg23Before;
            Trace.WriteLine("MagCal: registr 23 vymazan na dobu mereni (jen v RAM, do flash se"
                            + " neuklada). Stav pred misi: " + Reg23Before);

            // ⚠️ RESET PRVNI, teprve pak Run (TN002 kap. 4.1, krok 1). Podle ICD registru 44 se
            // pri prechodu Run -> Off reseni NEMAZE a dalsi Run pokracuje ze stareho - takze bez
            // resetu by registr 47 nesl vysledek z minule mise a jako "nezavisla kontrola"
            // naseho prolozeni by nefungoval.
            if (!control.ResetOnboardHsi())
                Trace.WriteLine("MagCal: registr 44 se nepodarilo vyresetovat - v registru 47"
                                + " muze zustat reseni z minule mise, neber ho jako nezavislou"
                                + " kontrolu.");
            if (!control.SetOnboardHsi(true))
                Trace.WriteLine("MagCal: registr 44 se nepodarilo zapnout - nezavisla kontrola"
                                + " z registru 47 nebude k dispozici.");
            hsiBezi = true;

            NovySber();
            Phase = MagCalPhase.Collecting;
            Trace.WriteLine("MagCal: sber zapnut. Robot STOJI - otacej s nim rukou podle pokynu"
                            + " na strance.");
        }

        private void NovySber()
        {
            firstSampleAt = lastSampleAt = default;
            collector = new MagCalCollector(BRefG, fitPeriod) { Reg23Before = Reg23Before };
            WrittenHardIronOnly = false;
            zapisOhlasen = false;
            zmrazeno = false;
        }

        /// <summary>
        /// <b>Zacit mereni znovu</b> bez restartu mise (tlacitko na strance) — zahodi nasbirana data.
        /// Vola se z vlakna weboveho serveru.
        ///
        /// <para>Dokud je registr 23 z teto mise vymazany, vymeni se jen sberac: znovu cist registr by
        /// jako „stav pred misi" ulozilo jednotku a puvodni kalibrace by se uz nevratila. Po zapisu
        /// se jede cely <see cref="StartMission"/> (registr se musi vymazat znovu a pri nedokonceni
        /// se vraci to, co se prave zapsalo).</para>
        /// </summary>
        /// <returns><c>true</c>, kdyz sber bezi.</returns>
        public bool Restart()
        {
            if (reg23KVraceni == null || collector == null) StartMission();
            else
            {
                NovySber();
                Phase = MagCalPhase.Collecting;
            }
            Trace.WriteLine("MagCal: zacatek mereni ZNOVU na pokyn obsluhy, faze " + Phase + ".");
            return Phase == MagCalPhase.Collecting;
        }

        /// <summary>
        /// Ukonceni mise — <b>vzdy vypne palubni HSI</b>, i kdyz se nic nezapsalo.
        ///
        /// <para>⚠️ Tohle NENI kosmetika. TN002 kap. 5.2 uvadi „Mode field in Register 44 is set
        /// to Run" primo mezi <b>pricinami ujizdejiciho kurzu</b> a rika, ze mimo kalibraci ma
        /// byt registr 44 vzdy vypnuty. Do 10. 9. 2026 se vypinal jen na ceste po uspesnem
        /// zapisu, takze <b>nedokoncena mise nechala senzor v Run</b> — a nedokoncena mise je
        /// prave to, co se v poli stalo.</para>
        ///
        /// <para>⚠️ A <b>vraci registr 23</b>, kdyz se zadna nova kalibrace nezapsala. Bez toho
        /// by nedokoncena mise — a nedokoncena mise je presne to, co se v poli 10. 9. 2026
        /// dvakrat stalo — nechala robota jezdit <b>bez kalibrace</b> az do restartu senzoru,
        /// tedy ve stavu, ktery 6. 9. 2026 delal chybu kurzu +-25 stupnu.</para>
        ///
        /// <para>Oboji se dela PRED zastavenim stupne: kdyby <c>base.Stop()</c> vyhodilo vyjimku,
        /// senzor uz je v poradku. Poradi je registr 23, pak HSI — kalibrace je ta, ktera
        /// ovlivnuje kurz hned.</para>
        /// </summary>
        public override void Stop()
        {
            ObnovReg23();
            VypniHsi();
            base.Stop();
        }

        /// <summary>
        /// Vrati registr 23 do stavu pred misi — jen kdyz jsme ho sami vymazali a <b>nic noveho
        /// se nezapsalo</b>. Idempotentni.
        ///
        /// <para>Zapisuje se zase jen do RAM: ve flash puvodni kalibrace porad je, tohle jen
        /// vraci bezici senzor do stavu, ve kterem byl.</para>
        /// </summary>
        private void ObnovReg23()
        {
            if (reg23KVraceni == null) return;
            if (control.WriteMagCompensation(reg23KVraceni))
            {
                Trace.WriteLine("MagCal: nic se nezapsalo -> registr 23 vracen do stavu pred"
                                + " misi: " + reg23KVraceni);
                reg23KVraceni = null;
                return;
            }

            // Nenulovat - dalsi pokus (druhy Stop/Dispose) muze projit. A rict to nahlas:
            // robot v tomhle stavu jezdi BEZ kalibrace.
            Trace.WriteLine("MagCal: registr 23 se nepodarilo VRATIT - robot jede BEZ magneticke"
                            + " kalibrace a kurz muze byt desitky stupnu vedle. Puvodni hodnota je"
                            + " ve flash, takze staci RESTART SENZORU (nebo rucne $VNWRG,23,"
                            + reg23KVraceni + ").");
        }

        /// <summary>Vypne palubni HSI, jen kdyz jsme ho sami zapnuli. Idempotentni.</summary>
        private void VypniHsi()
        {
            if (!hsiBezi) return;
            hsiBezi = false;
            if (!control.SetOnboardHsi(false))
                Trace.WriteLine("MagCal: registr 44 se nepodarilo VYPNOUT - senzor zustava"
                                + " v rezimu Run, coz podle TN002 zhorsuje kurz. Vypni ho rucne"
                                + " ($VNWRG,44,0,1,5) nebo restartuj senzor.");
        }

        /// <inheritdoc/>
        protected override void Consume(Message msg)
        {
            var collector = this.collector;   // Restart ho meni z jineho vlakna
            if (collector == null) return;
            if (!(msg is IMUState imu)) return;
            if (zmrazeno)
            {
                if (Phase == MagCalPhase.Written && !zapisOhlasen)
                {
                    zapisOhlasen = true;
                    var hotovo = collector.ToLogMessage();
                    hotovo.Phase = (int)Phase;
                    hotovo.Verdict = PhaseText;
                    hotovo.CanWriteHardIron = false;
                    EmitDerived(hotovo);
                }
                return;
            }
            if (!collector.Add(imu)) return;
            // Prolozeni trva desitky ms a zapis i Restart chodi z jineho vlakna.
            if (zmrazeno || collector != this.collector) return;

            if (firstSampleAt == default) firstSampleAt = imu.TimeStamp;
            lastSampleAt = imu.TimeStamp;

            // Faze se prepina obema smery: kdyz obsluha robotem hne tak, ze se pokryti nebo
            // prolozeni zhorsi, nesmi stranka dal tvrdit HOTOVO.
            if (Phase == MagCalPhase.Collecting && collector.Usable) Phase = MagCalPhase.Ready;
            else if (Phase == MagCalPhase.Ready && !collector.Usable) Phase = MagCalPhase.Collecting;

            var zprava = collector.ToLogMessage();
            zprava.Phase = (int)Phase;
            if (zmrazeno) return;   // fazi mezitim zmenil zapis; „zapsano" ohlasi vetev vys
            EmitDerived(zprava);
        }

        /// <summary>
        /// <b>Zapis kalibrace do senzoru</b> — jen na pokyn cloveka (tlacitko na strance pod
        /// drzenym nouzovym zastavenim). Vraci <c>false</c>, kdyz zapsat nelze, a <b>rika proc</b>
        /// do <see cref="Trace"/>.
        ///
        /// <para>⚠️ Gate na pokryti a verdikt je <b>tady</b>, ne jen v UI: skryte tlacitko neni
        /// pojistka.</para>
        /// </summary>
        public bool WriteToSensor()
        {
            if (collector == null)
            {
                Trace.WriteLine("MagCal: zapis odmitnut - mise nezacala.");
                return false;
            }
            if (!collector.Usable)
            {
                Trace.WriteLine("MagCal: zapis odmitnut - " + collector.Verdict);
                return false;
            }

            return Zapis(collector.LastResult.ToVnwrg23(), castecna: false);
        }

        /// <summary>
        /// <b>Zapis kalibrace JEN TVRDEHO ZELEZA</b> (z prolozeni koule) — pro pripad, kdy na
        /// plnou kalibraci nedoslo, ale obsluha si z pole chce neco odvezt.
        ///
        /// <para>⚠️ <b>Neni to nahrada plne kalibrace.</b> Odstrani prvni harmonickou chyby
        /// kurzu, druhou (mekke zelezo) ne — a <b>i ten odhad tvrdeho zeleza je vychyleny</b>
        /// neopravenym mekkym zelezem. Zmereno 10. 9. 2026: odstrani se 100 % bez mekkeho
        /// zeleza, ~92 % pri mirnem, ~80 % pri tom z referencniho exportu senzoru a jen
        /// <b>38 % pri patologickem</b> (1,5/1,0/0,8). Tomu musi odpovidat i text na strance:
        /// nabizi se to jako lepsi nez nic, ne jako hotovo.</para>
        ///
        /// <para>Brana je slabsi nez u <see cref="WriteToSensor"/> (nezada pokryti naklonu ani
        /// urcenou elipsoidu), ale <b>porad to brana je</b>: data musi lezet na kouli, jinak by
        /// se zapsal nesmysl z rovinne rotace.</para>
        /// </summary>
        public bool WriteHardIronOnly()
        {
            if (collector == null)
            {
                Trace.WriteLine("MagCal: zapis tvrdeho zeleza odmitnut - mise nezacala.");
                return false;
            }
            if (!collector.CanWriteHardIron)
            {
                Trace.WriteLine("MagCal: zapis tvrdeho zeleza odmitnut - " + collector.Verdict);
                return false;
            }

            return Zapis(collector.HardIronOnly.ToVnwrg23(), castecna: true);
        }

        /// <summary>
        /// Samotny zapis do registru 23 a do flash — spolecny pro plnou i castecnou kalibraci.
        ///
        /// <para>Poradi je podstatne: <b>nejdriv registr, pak flash</b>, a kdyz flash selze,
        /// rekne se to nahlas — kalibrace je pak v senzoru jen do vypnuti.</para>
        /// </summary>
        private bool Zapis(string cisla, bool castecna)
        {
            zmrazeno = true;
            if (!control.WriteMagCompensation(cisla))
            {
                zmrazeno = false;
                Trace.WriteLine("MagCal: zapis registru 23 SELHAL - do flash se neuklada."
                                + " Registr zustava vymazany a pri ukonceni mise se vrati.");
                return false;
            }

            // Od tohohle okamziku uz NENI co vracet: v registru je to, co si obsluha vyzadala.
            // Plati i kdyz nize selze flash - zahodit novou kalibraci kvuli tomu by bylo horsi.
            reg23KVraceni = null;

            // Palubni HSI vypnout PRED ulozenim do flash. ⚠️ VNWNV uklada CELOU sadu registru,
            // jak je prave v RAM - do 25. 9. 2026 se HSI vypinala az po nem, takze se do flash
            // ulozil i registr 44 v rezimu Run a senzor od kalibrace 17. 9. startoval po kazdem
            // zapnuti s bezici palubni HSI (nalezeno vnprobe.sh 25. 9.: $VNRRG,44,1,1,5, export
            // ma 0,1,5). TN002 kap. 5.2 to vede mezi pricinami ujizdejiciho kurzu.
            VypniHsi();

            if (!control.SaveToFlash())
            {
                Trace.WriteLine("MagCal: registr 23 zapsan, ale ULOZENI DO FLASH SELHALO -"
                                + " po vypnuti senzoru bude kalibrace pryc.");
                return false;
            }

            Phase = MagCalPhase.Written;
            WrittenHardIronOnly = castecna;
            Trace.WriteLine((castecna ? "MagCal: zapsano JEN TVRDE ZELEZO: "
                                      : "MagCal: kalibrace zapsana a ulozena: ") + cisla);
            if (castecna)
                Trace.WriteLine("MagCal: ⚠️ mekke zelezo zustava neopravene - chyba kurzu"
                                + " se zmensi, ale nezmizi.");
            Trace.WriteLine("MagCal: ⚠️ trvalost overi JEN vypnuti a zapnuti robota.");
            return true;
        }
    }
}

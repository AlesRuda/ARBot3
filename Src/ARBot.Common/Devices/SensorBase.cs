using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ARBot.Common.Devices
{
    /// <summary>
    /// Predek pro sensory
    /// </summary>
    public abstract class SensorBase<TState>:IDisposable, ISensor, IControllableSensor where TState: class
    {
        /// <summary>
        /// Beh smycky <see cref="Process"/> (task s <c>LongRunning</c>, tedy vlastni vlakno senzoru);
        /// ne-<c>null</c> = smycka bezi, viz <see cref="IsRunning"/>. Zaklada ho <see cref="Start"/>
        /// na vlakne volajiciho, nuluje ho az <see cref="Process"/> svym poslednim prikazem na vlakne
        /// senzoru; <see cref="Stop"/> ho zamerne nenuluje (duvod je v komentari uvnitr).
        ///
        /// <para>Neni pod <see cref="lck"/> ani <c>volatile</c>, cte se bez zamku.</para>
        /// </summary>
        protected Task task;
        /// <summary>
        /// Žádost o zastavení smyčky. <b>volatile</b> schválně: píše ji vlákno, které volá
        /// <see cref="Stop"/>, a čte ji smyčka <see cref="Process"/> na vlákně senzoru — bez toho
        /// si ji JIT smí držet v registru a smyčka by se zastavení nikdy nedozvěděla.
        /// </summary>
        protected volatile bool stopRequired = false;
        /// <summary>
        /// Zamek predavani mereni mezi vlaknem senzoru a ctenarem. Pod nim <see cref="Process"/>
        /// (vlakno senzoru) doplni metadata ramce, posune <see cref="frameNum"/> a
        /// <see cref="lastTimeStamp"/>, u kamery publikuje capture slot
        /// (<see cref="CaptureFramePool.Publish"/>) a zapise <see cref="lastMeasurement"/>; pod nim
        /// <see cref="GetLastMeasurement"/> (vlakno ctenare) mereni vyzvedne a zavola
        /// <see cref="Pickedup"/>.
        ///
        /// <para><see cref="GetMeasurement"/> ani <see cref="OnMeasurement"/> pod nim nebezi.</para>
        /// </summary>
        protected object lck = new object();
        /// <summary>
        /// <see cref="SensorStateBase.TimeStamp"/> naposledy <b>vyzvednuteho</b> mereni (razitko
        /// mereni, ne okamzik vyzvednuti); <c>null</c> = zatim nikdo nic nevyzvedl. Zapisuje ho
        /// <see cref="Pickedup"/> na vlakne ctenare, cte <see cref="Process"/> na vlakne senzoru pro
        /// <see cref="SensorStateBase.FramePickupPeriod"/> (bez vyzvednuti vyjde nula); oboji pod
        /// <see cref="lck"/>.
        ///
        /// <para>Zakladna je ta, ve ktere driver razitkuje mereni, tedy <see cref="Common.TimeBase"/>
        /// (hlida <c>CasZTimeBaseTests</c>).</para>
        /// </summary>
        protected DateTime? lastPickupTimeStamp = null;
        /// <summary>
        /// <see cref="SensorStateBase.TimeStamp"/> posledniho <b>prijateho</b> mereni (vyzvednuteho
        /// i nevyzvednuteho); <c>null</c> = zatim zadne. Cte i zapisuje jen <see cref="Process"/>
        /// (vlakno senzoru, pod <see cref="lck"/>) pro <see cref="SensorStateBase.FrameReceivePeriod"/>;
        /// prvni mereni dostane nulu. Zakladna jako u <see cref="lastPickupTimeStamp"/>.
        ///
        /// <para><see cref="Start"/> ho nenuluje, takze prvni perioda po opetovnem startu zahrnuje
        /// i dobu, kdy senzor stal.</para>
        /// </summary>
        protected DateTime? lastTimeStamp = null;
        /// <summary>
        /// Nepouzite: v repozitari ho nic necte ani nezapisuje (tak uz od uvodniho commitu
        /// <c>98d6c14</c>). K cemu bylo urcene, zapsano neni.
        /// </summary>
        protected uint? lastFrameNum = null;
        /// <summary>
        /// Poradove cislo pristiho mereni. <see cref="Process"/> ho pod <see cref="lck"/> (vlakno
        /// senzoru) priradi do <see cref="SensorStateBase.FrameNum"/> a zvysi. Pocita jen nenulova
        /// mereni typu <see cref="SensorStateBase"/>, zacina od 0 a <see cref="Start"/> ho nenuluje,
        /// takze po zastaveni a opetovnem startu cislovani pokracuje.
        /// </summary>
        protected uint frameNum = 0;
        bool disposed = false;

        /// <summary>
        /// Vyvolano (mimo zamek) po prichodu noveho mereni v ramci zpracovani na pozadi.
        /// </summary>
        public event EventHandler<TState> MeasurementArived;


        private bool isError = false;

        // Kdy naposledy dorazilo skutecne merenie (nebo kdy se senzor spustil). Slouzi k detekci
        // TICHEHO senzoru - viz SilentTimeout. Volatile: pise vlakno senzoru, cte volajici IsError.
        private volatile object lastOkAtBox;

        /// <summary>
        /// Jak dlouho smi senzor <b>mlčet</b>, než se to počítá za poruchu.
        /// <see cref="TimeSpan.Zero"/> = hlídání vypnuté.
        ///
        /// <para>⚠️ <b>Nač to je (nález auditu 15. 9. 2026).</b> Po odpojení USB převodníku zůstane
        /// <c>sp.IsOpen</c> <c>true</c>, <c>Read</c> vrací 0 bajtů a ovladač vrátí <c>null</c>
        /// <b>bez výjimky</b> — takže <see cref="Process"/> nastaví <c>isError = false</c>
        /// a senzor se tváří zdravě. V Release buildu je pak IMU/GPS mrtvé, stav na stránce
        /// náhledu zelený a v journalu ani řádek. <b>„Nic neměřím" musí být chyba, ne ticho.</b></para>
        ///
        /// <para>Výchozích 5 s je s velkou rezervou nad periodou všech dnešních senzorů (IMU 100 Hz,
        /// GPS 10 Hz, motor 2 Hz, kamery 30 Hz). Počítá se <b>od startu</b>, ne od nuly — senzor
        /// dostane okno na náběh.</para>
        /// </summary>
        public virtual TimeSpan SilentTimeout => TimeSpan.FromSeconds(5);

        /// <summary>
        /// Jak dlouho <see cref="Stop"/> čeká na doběhnutí vlákna, než to vzdá a jen to ohlásí.
        ///
        /// <para>⚠️ <b>Nač to je (nález auditu 15. 9. 2026).</b> Čekalo se <b>bez timeoutu</b>.
        /// Ovladač, který uvízne uvnitř <c>GetMeasurement</c> (u-blox točil <c>while (pos == null)</c>
        /// bez kontroly zastavení, <c>sp.ReadLine()</c> měl nekonečný <c>ReadTimeout</c>), tím
        /// zastaví <c>ARBotRuntime.Stop()</c> — a ten běží pod zámkem, takže zatuhne celý runtime
        /// (kandidát na zatuhnutí <c>Start()</c> ze 14. 9. 2026).</para>
        ///
        /// <para>Vzdát se čekání je <b>bezpečnější než čekat</b>: vlákno senzoru jen čte port
        /// a nic neřídí, kdežto zatuhlý <c>Stop()</c> znamená, že se nezastaví ani řídicí smyčka.</para>
        /// </summary>
        public virtual TimeSpan StopTimeout => TimeSpan.FromSeconds(3);

        /// <summary>
        /// Behem zpracovani doslo k chybe.
        ///
        /// <para>Chybou je i <b>ticho</b> delší než <see cref="SilentTimeout"/> (jen když senzor
        /// běží — nespuštěný senzor neměří, a to porucha není).</para>
        /// </summary>
        public virtual bool IsError => isError || JeTichy();

        /// <summary>Mlčí senzor déle, než smí? Viz <see cref="SilentTimeout"/>.</summary>
        private bool JeTichy()
        {
            var prah = SilentTimeout;
            if (prah <= TimeSpan.Zero || !IsRunning)
                return false;
            if (lastOkAtBox is not DateTime od)
                return false;                       // jeste nestartoval
            return Common.TimeBase.Now - od > prah;
        }

        /// <summary>
        /// Hook po vyzvednuti mereni. Vola ho <see cref="GetLastMeasurement"/> <b>pod zamkem</b>
        /// <see cref="lck"/> na vlakne ctenare (UI, pull kamer v runtime), a to i tehdy, kdyz neni co
        /// vyzvednout. Zakladni implementace zapamatuje razitko vyzvednuteho mereni do
        /// <see cref="lastPickupTimeStamp"/> a vynuluje <see cref="lastMeasurement"/>.
        ///
        /// <para>Potomek, ktery ho prepisuje, musi zavolat <c>base.Pickedup</c> (jinak se
        /// <see cref="lastMeasurement"/> nevynuluje a ctenar dostane totez mereni znovu) a nesmi
        /// blokovat: na tentyz zamek ceka i vlakno senzoru v <see cref="Process"/>. Prepisuje ho
        /// <c>SDC2160</c> (nuluje prirustky enkoderu).</para>
        /// </summary>
        /// <param name="s">Prave vyzvednute mereni, nebo <c>null</c>, kdyz zadne nove neni.</param>
        protected virtual void Pickedup(TState s)
        {
            var ss = s as SensorStateBase;
            if (ss != null)
                lastPickupTimeStamp = ss.TimeStamp;
            lastMeasurement = null;
        }

        /// <summary>
        /// Posledni dosud nevyzvednute mereni; <c>null</c> = nic noveho. Zapisuje ho
        /// <see cref="Process"/> (vlakno senzoru), vyzvedava a nuluje <see cref="GetLastMeasurement"/>
        /// pres <see cref="Pickedup"/> (vlakno ctenare); oboji pod <see cref="lck"/>. Podle nej
        /// <see cref="Process"/> pozna, ze se prepisuje nevyzvednute mereni
        /// (<see cref="SensorStateBase.DropedOutNum"/>).
        ///
        /// <para>Pozor: <see cref="Process"/> sem zapisuje i <c>null</c>, kdyz
        /// <see cref="GetMeasurement"/> nic nevratil. Dosud nevyzvednute mereni se tim zahodi
        /// a <see cref="SensorStateBase.DropedOutNum"/> dalsiho mereni zacne znovu od 0.</para>
        /// </summary>
        protected TState lastMeasurement;
        /// <summary>
        /// Posledni vzorek, pokud je vyzvednut tak null.
        ///
        /// <para><b>Senzor NESPOUSTI</b> (zmena 21. 8. 2026). Driv tady bylo <c>Start()</c>, takze
        /// vyzvednuti mereni senzor rozjelo — a zastavit se pak nedal vubec: pull kamer v runtime
        /// nebo detailni okno v UI ho do jednoho tiku zapnuly zpatky. Kdo chce mereni, musi si
        /// senzor spustit sam (<see cref="Start"/>); v pipeline to dela
        /// <c>SensorMessageSource(controlSensor: true)</c>, v UI dokumenty senzoru a rucne panel
        /// senzoru. Vraci <c>null</c>, dokud senzor nebezi (stejne jako kdyz jen neni novy vzorek).</para>
        /// </summary>
        public TState GetLastMeasurement()
        {
            TState v = null;
            lock (lck)
            {
                v = lastMeasurement;
                Pickedup(v);
            }
            return v;
        }
        /// <inheritdoc/>
        /// <remarks>
        /// <c>true</c>, dokud existuje <see cref="task"/>: od <see cref="Start"/> do posledniho prikazu
        /// smycky <see cref="Process"/>. Kdyz <see cref="Stop"/> vzda cekani po
        /// <see cref="StopTimeout"/>, zustava <c>true</c>, dokud uvizle vlakno opravdu nedobehne
        /// (viz <see cref="Stop"/>). Cte se bez zamku.
        /// </remarks>
        public bool IsRunning => task != null;

        /// <summary>
        /// Jmeno sensoru, ktere se zobrazuje v logu a GUI
        /// </summary>
        public abstract string Name { get; }

        /// <summary>
        /// Spusti smycku zpracovani
        /// </summary>
        public void Start()
        {
            if (!IsRunning)
            {
                stopRequired = false;
                // Prah ticha se pocita od startu - senzor dostane okno na nabehnuti.
                lastOkAtBox = Common.TimeBase.Now;
                task = Task.Factory.StartNew(() => Process(), TaskCreationOptions.LongRunning);
            }
        }

        /// <summary>
        /// Ukoncuje smycku zpracovani
        /// </summary>
        public virtual void Stop()
        {
            if(IsRunning)
            {
                stopRequired = true;
                var t = task;
                // Cekani S TIMEOUTEM - viz StopTimeout. Zatuhly ovladac nesmi zastavit cely runtime.
                if (t != null && !t.Wait(StopTimeout))
                {
                    // Trace, ne Debug: v Release (na zarizeni) je tohle jedina stopa po tom, ze
                    // senzor zustal viset - a ze se tedy port neuvolnil pro dalsi start.
                    Trace.WriteLine($"{Name}: vlakno senzoru nedobehlo do {StopTimeout.TotalSeconds:0.#} s "
                                  + "(ovladac uvizl ve cteni) - pokracuje se bez nej.");
                    // task se ZAMERNE nenuluje: dokud vlakno zije, IsRunning ma rikat pravdu
                    // a opakovany Start() nesmi rozjet druhe vlakno nad tymz portem.
                }
            }
        }
        /// <summary>
        /// Ziskava mereni senzoru. Ceka az dorazi zmerena hodnota.
        /// <para>V produkcnim kodu ho vola jen <see cref="Process"/> na vlakne senzoru, mimo
        /// <see cref="lck"/> (testy HAL ho volaji i primo).</para>
        /// </summary>
        /// <returns>Nove mereni, nebo <c>null</c>, kdyz zadne neni (senzor nedostupny, zastavuje se);
        /// <see cref="Process"/> pak pocka <see cref="IdleBackoffMs"/>.</returns>
        protected abstract TState GetMeasurement();

        /// <summary>Idle-backoff [ms] pri chybe/prazdnem mereni, aby smycka nebusy-spinovala.</summary>
        protected virtual int IdleBackoffMs => 20;

        /// <summary>Horni mez backoffu [ms] pri trvale chybe (odpojeny senzor polluje pomalu).</summary>
        protected virtual int MaxErrorBackoffMs => 1000;

        // Pocet po sobe jdoucich chyb (0 = OK). Rizeni exponencialniho backoffu a throttlingu logu,
        // aby trvale chybujici senzor (napr. odpojeny UART) NEspaloval CPU ani nealokoval stack-trace
        // stringy kazdou iteraci (jinak periodicky gen2 churn na jeho vlakne - viz devlog 2026-08-01).
        private int errStreak;

        /// <summary>
        /// Smycka zpracovani na vlakne senzoru (spousti ji <see cref="Start"/> jako task
        /// s <c>LongRunning</c>). Bezi, dokud neni nastavene <see cref="stopRequired"/>, a na konci
        /// vynuluje <see cref="task"/>.
        ///
        /// <para>Kazde kolo zavola <see cref="GetMeasurement"/> (mimo zamek), pod <see cref="lck"/>
        /// doplni metadata ramce (<see cref="SensorStateBase.FrameNum"/>, obe periody,
        /// <see cref="SensorStateBase.DropedOutNum"/>), u kamery publikuje capture slot a vysledek
        /// ulozi do <see cref="lastMeasurement"/>. Nenulove mereni pak mimo zamek obnovi hlidani ticha
        /// (<see cref="SilentTimeout"/>) a projde <see cref="OnMeasurement"/>, takze udalost
        /// <see cref="MeasurementArived"/> chodi na vlakne senzoru. Na <c>null</c> smycka pocka
        /// <see cref="IdleBackoffMs"/>.</para>
        ///
        /// <para>Vyjimka z <see cref="GetMeasurement"/> nebo z obsluhy udalosti smycku neukonci:
        /// nastavi <see cref="IsError"/>, do <c>Trace</c> jde prvni a pak kazda 64. (vzdy jen
        /// <c>Message</c>, bez zasobniku) a smycka ceka s exponencialne rostoucim backoffem, nejvys
        /// <see cref="MaxErrorBackoffMs"/>. Prvni kolo bez vyjimky (i s <c>null</c>) tuto chybu shodi;
        /// ticho (<see cref="SilentTimeout"/>) se do <see cref="IsError"/> pocita zvlast.</para>
        /// </summary>
        protected void Process()
        {
            while (!stopRequired)
            {
                try
                {
                    var v = GetMeasurement();
                    lock (lck)
                    {
                        var ss = v as SensorStateBase;
                        if (ss != null)
                        {
                            var ts = ss.TimeStamp;
                            ss.FrameNum = frameNum++;
                            ss.FrameReceivePeriod = ts - (lastTimeStamp ?? ts);
                            ss.FramePickupPeriod = ts - (lastPickupTimeStamp ?? ts);
                            if (lastMeasurement is SensorStateBase)
                                ss.DropedOutNum = (lastMeasurement as SensorStateBase).DropedOutNum + 1;
                            else
                                ss.DropedOutNum = 0;
                            lastTimeStamp = ts;
                        }
                        // Capture slot kamery je hotovy az TED (metadata vyse se pisou do slotu) -> verze
                        // na sudou, drive nez ho kdokoli vyzvedne (lastMeasurement pod timtez zamkem).
                        // Viz CaptureFramePool.Publish, lp-navigator-zivy-slot-kamery.
                        if (v is CameraFrame cf) CaptureFramePool.Publish(cf);
                        lastMeasurement = v;
                    }

                    if (v != null)
                    {
                        lastOkAtBox = Common.TimeBase.Now;   // hlidani ticha - viz SilentTimeout
                        OnMeasurement(v);
                    }
                    else
                        // Zadne mereni (typicky nedostupny senzor/zavreny port): kratky
                        // backoff, aby smycka nebusy-spinovala a nezaplavovala Debug log.
                        System.Threading.Thread.Sleep(IdleBackoffMs);
                    isError = false;
                    errStreak = 0;
                }
                catch (Exception ex)
                {
                    isError = true;
                    // Trvale chybujici senzor (odpojeny UART): NElogovat kazdou iteraci - ex.ToString()
                    // alokuje cely stack-trace string (zbytecny GC churn na vlakne senzoru). Logujeme
                    // jen prvni chybu a pak rIdce jen ex.Message; backoff roste exponencialne (mrtvy
                    // senzor pak polluje ~1x/s misto 50x/s).
                    //
                    // TRACE, ne Debug (2. 9. 2026): Debug.WriteLine je [Conditional("DEBUG")],
                    // takze v Release buildu - a prave ten bezi na zarizeni - nezustane po
                    // poruche senzoru ZADNA stopa. Tady je to obzvlast draze: tohle je
                    // OBECNA chybova cesta VSECH senzoru, takze bez ni se u nefunkcniho
                    // senzoru nedozvis vubec nic. Throttling vyse (prvni chyba a pak kazda
                    // 64.) plati dal, takze proud nezaplavi.
                    if (errStreak == 0 || (errStreak & 63) == 0)
                        Trace.WriteLine($"{Name}: {ex.Message}");
                    errStreak++;
                    int backoff = Math.Min(MaxErrorBackoffMs, IdleBackoffMs << Math.Min(6, errStreak));
                    System.Threading.Thread.Sleep(backoff);
                }
            }
            task = null;
        }

        /// <summary>
        /// Hook volany (mimo zamek) po prichodu a ulozeni noveho mereni. Vychozi implementace
        /// vyvola udalost MeasurementArived; potomci mohou prepsat.
        /// </summary>
        protected virtual void OnMeasurement(TState v)
        {
            MeasurementArived?.Invoke(this, v);
        }
        /// <summary>
        /// Zastavi senzor (<see cref="Stop"/>, ceka nejvys <see cref="StopTimeout"/>) a potlaci
        /// finalizer. Zakladni trida opakovane volani ignoruje (priznak <c>disposed</c>); prepsane
        /// <see cref="Dispose(bool)"/> u D435/T265 ale uvolnuje pipeline pri kazdem volani.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Vzor Dispose: pri <paramref name="disposing"/> = <c>true</c> zavola <see cref="Stop"/>,
        /// z finalizeru (<c>false</c>) zakladni trida nedela nic. Zakladni cast probehne jen jednou.
        ///
        /// <para>Potomci s nativnimi prostredky (D435, T265) volaji nejdriv <c>base.Dispose</c>
        /// a pak uvolnuji pipeline. Pozor: <see cref="Stop"/> se po <see cref="StopTimeout"/>
        /// vrati, i kdyz vlakno senzoru jeste bezi (uvizlo ve cteni), takze uvolnovani v potomkovi
        /// pak muze bezet soubezne s nim.</para>
        /// </summary>
        /// <param name="disposing"><c>true</c> z <see cref="Dispose()"/>, <c>false</c> z finalizeru.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
                return;

            if (disposing)
            {
                Stop();
            }

            disposed = true;
        }

        /// <summary>
        /// Finalizer: jen <see cref="Dispose(bool)"/> s <c>false</c>, tedy senzor <b>nezastavuje</b>
        /// a zakladni trida nic neuvolnuje. Dokud smycka <see cref="Process"/> bezi, drzi na instanci
        /// odkaz jeji vlakno, takze se nad bezicim senzorem finalizer nespusti.
        /// </summary>
        ~SensorBase()
        {
            Dispose(false);
        }
    }
}

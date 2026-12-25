#:package System.IO.Ports@10.0.0

// Laboratorni nastroj pro VN100 pripojeny PRIMO k PC (tema hw-vn100-vpe-ladeni).
// Spousti se z korene repozitare:
//
//   dotnet run tools/vnbench.cs -- probe COM7
//       jen cteni (VNRRG) konfiguracnich registru
//   dotnet run tools/vnbench.cs -- log COM7 <sekund> <vystup.csv> [--rate=50] [--target=N] [--cmd=<s>:<telo>]...
//       prepne v RAM binarni vystup 1 (registr 75) na laboratorni sadu poli a nahrava ji do CSV;
//       --cmd posle v case <s> (od zacatku zaznamu) prikaz <telo>, napr. --cmd=60:VNWRG,35,1,0,1,0
//       nebo --cmd=120:VNRST; udalosti jdou do <vystup.csv>.udalosti.txt.
//       Predcasne ukonceni: Ctrl+C nebo soubor <vystup.csv>.stop. Za behu hlasi ulozene polohy
//       (pipnuti + prehled sten); --target=N skonci po N polohach vcetne vsech 6 sten.
//   dotnet run tools/vnbench.cs -- fit <vstup.csv> [--g=9.81056] [--accsd=0.06] [--gyrsd=0.004]
//       najde useky klidu, prolozi akcelerometr (bias, bias + meritko, bias + symetricka matice),
//       vypise gyro v klidu, AhrsStatus a naklon VPE proti akcelerometru.
//
//   dotnet run tools/vnbench.cs -- flash COM7 [--ano]   (bez --ano jen kontrola RAM)
//       JEDINE misto, kde nastroj ulozi do flash (VNWNV): porovna vsechny konfiguracni registry
//       v RAM se stavem z flash z 29. 11. 2026, pri jakemkoli rozdilu nezapise nic; jinak zapise
//       jen registry v Flash() (25 kalibrace akcelerometru, 40 VAngularWalk 6), VNWNV, zpetne cteni.
//
// POJISTKY (proc: doc/imu-and-frames.md, "Rozbor 14. 10. 2026"):
// - Nastroj neposle VNWNV (ulozi CELOU RAM do flash - tak se tam uz jednou dostal registr 83
//   a 44 = Run) jinak nez z `flash --ano` po kontrole cele RAM, a NIKDY VNRFS (tovarni nastaveni:
//   HeadingMode Relative, registr 26 identita = kurz o 180 st, smaze 23, 25 a 40). Z --cmd projdou jen
//   VNRRG, VNWRG a VNRST.
// - Vsechno zapsane je jen v RAM; VNRST nebo vypnuti senzoru vrati stav z flash.
// - `log` si na zacatku precte registr 75 a na konci ho vrati. Po VNRST z --cmd zapise
//   laboratorni sadu znovu (VNRST nacte 75 z flash).
// - Zmena baudove rychlosti (registr 5) je zakazana - port by pak prestal rozumet.
//
// Laboratorni sada (registr 75 = 1, 800/rate, 14, 071C, 0103), skupiny podle ICD v3.1 kap. 2.4/2.5:
//   IMU: UncompAccel, UncompGyro, Temperature, Mag, Accel, AngularRate
//   Attitude: AhrsStatus, Ypr, YprU
// ⚠️ UncompAccel podle ICD 2.4.3 nese jen tovarni kalibraci, ale ve FW 3.0 NESE I REGISTR 25:
// 29. 11. 2026 se po zapisu 25 zmenil UncompAccel stejne jako Accel (|a| 10,550 -> 9,803 m/s2,
// obe pole shodna). Je to tataz past jako u UncompMag a registru 23 (doc/imu-and-frames.md).
// Kalibraci akcelerometru (`fit`) proto merit jen s registrem 25 = identita, jinak vyjde zbytek.
// Dynamickou kompenzaci akcelerometru filtr VN100 nedela (Accel - UncompAccel = 0 v klidu).
//
//   dotnet run tools/vnbench.cs -- tau <vstup.csv> <t_skoku> [<t_skoku>...]
//       odezva naklonu VPE na skok naklonu, ktery vidi jen akcelerometr (rotace v zesileni
//       registru 25 pres --cmd): uhel mezi svislici VPE a svislici z Accel po sekundach, t63, t90.

using System.Diagnostics;
using System.Globalization;
using System.IO.Ports;
using System.Text;


if (args.Length == 0) { Usage(); return 2; }
try
{
    return args[0] switch
    {
        "probe" => Probe(args.Length > 1 ? args[1] : "COM7"),
        "log" => Log(args),
        "fit" => Fit(args),
        "tau" => Tau(args),
        "flash" => Flash(args),
        _ => Usage(),
    };
}
catch (Exception ex)
{
    Console.Error.WriteLine("CHYBA: " + ex.Message);
    return 1;
}

static int Usage()
{
    Console.Error.WriteLine("pouziti: vnbench probe <port> | log <port> <sekund> <csv> [--rate=50] [--cmd=<s>:<telo>]... | fit <csv> | tau <csv> <t>... | flash <port> --ano");
    return 2;
}

// ------------------------------------------------------------------------------------------
// ZAPIS DO FLASH (pokyn autora 29. 11. 2026: "novou kalibraci akcelerometru a VAngularWalk 6 zapis
// trvale"). VNWNV ulozi CELOU RAM, takze se nejdriv kazdy konfiguracni registr porovna se stavem,
// ktery 29. 11. 2026 senzor hlasil po zapnuti (= flash), a pri JAKEMKOLI rozdilu se nezapise nic.
// U 25 a 40 se pripousti i cilova hodnota (opakovane spusteni). Po VNWNV se vse precte znovu;
// skutecny test trvalosti je az vypnuti a zapnuti senzoru (cteni jde z RAM).
static int Flash(string[] a)
{
    if (a.Length < 2) return Usage();
    bool ano = a.Contains("--ano");   // bez --ano jen kontrola RAM (suchy beh), nic se nezapise
    const string Acc25 = "1.00050,-0.00080,0.00006,-0.00080,1.00047,-0.00105,0.00006,-0.00105,1.00263,0.0559,0.0053,0.7704";
    const string Gyro40 = "6,6,6,4,4,4,0,0,0";
    // Stav flash 29. 11. 2026 (probe po zapnuti senzoru, doc/imu-and-frames.md, "Laborator").
    var ocekavano = new SortedDictionary<int, string[]>
    {
        [5] = new[] { "115200" },
        [6] = new[] { "0" },
        [7] = new[] { "40" },
        [23] = new[] { "1.09236,0.004495,-0.00226,0.004495,1.10041,-0.036768,-0.00226,-0.036768,1.02086,-0.181532,0.163761,-0.109534" },
        [25] = new[] { "1,0,0,0,1,0,0,0,1,0,0,0", Acc25 },
        [26] = new[] { "-1,0,0,0,-1,0,0,0,1" },   // 25. 12. 2026 nova montaz (cidlo vzhuru nohama), drive -1,1,-1
        [30] = new[] { "0,0,0,0,1,0,1" },
        [32] = new[] { "3,0,0,0,3,0,0,500000,0" },
        [35] = new[] { "1,0,1,1" },
        [36] = new[] { "4,4,4,5,5,5,5.5,5.5,5.5" },
        [37] = new[] { "0,0,0,6,6,6,0.4,2,1000" },
        [38] = new[] { "6,6,6,3,3,3,5,5,5" },
        [39] = new[] { "0,0,0,6,6,6,0.4,5,1000" },
        [40] = new[] { "8,8,8,4,4,4,0,0,0", Gyro40 },
        [43] = new[] { "0,0,0" },
        [44] = new[] { "0,1,5" },
        [50] = new[] { "0,0,0" },
        [51] = new[] { "1,0.1,0.01" },
        [75] = new[] { "1,8,14,071A,0102" },
        [76] = new[] { "0,0,00" },
        [77] = new[] { "0,0,00" },
        [82] = new[] { "0,0,0,0,0" },
        [83] = new[] { "1,1,0,0,1000,2026.709,50.03247680,14.52533830,128.150" },
        [84] = new[] { "1,0,0,0,1,0,0,0,1,0,0,0" },
        [85] = new[] { "0,4,4,4,0,0,3,3,3,0" },
    };
    var cil = new SortedDictionary<int, string> { [25] = Acc25, [40] = Gyro40 };

    using var vn = new VnPort(a[1], null);
    Thread.Sleep(300);
    string? Read(int r)
    {
        var s = vn.Request($"VNRRG,{r}", 1.0);
        if (s == null || !s.StartsWith("VNRRG,")) return null;
        var p = s.Split(',', 3);
        return p.Length > 2 ? p[2] : "";
    }
    bool Check(string phase)
    {
        Console.WriteLine($"=== {phase} ===");
        bool vse = true;
        foreach (var (r, ok) in ocekavano)
        {
            string? v = Read(r);
            bool shoda = v != null && ok.Any(o => SameValues(v, o));
            Console.WriteLine($"{(shoda ? "OK" : "!!")} {r,3}: {v ?? "(bez odpovedi)"}");
            vse &= shoda;
        }
        return vse;
    }

    if (!Check("PRED zapisem: RAM proti stavu flash z 29. 11. 2026"))
    {
        Console.WriteLine("RAM se lisi od ocekavaneho stavu (!!) - do senzoru se NEZAPISUJE NIC.");
        return 5;
    }
    if (!ano)
    {
        Console.WriteLine("Suchy beh: RAM odpovida, nic se nezapsalo. Zapis do flash: flash <port> --ano");
        return 0;
    }
    foreach (var (r, v) in cil)
    {
        string? odp = vn.Request($"VNWRG,{r},{v}", 1.5);
        string? zpet = Read(r);
        Console.WriteLine($"zapis {r}: {odp ?? "(bez odpovedi)"}  zpet: {zpet}");
        if (zpet == null || !SameValues(zpet, v))
        {
            Console.WriteLine($"Registr {r} se nezapsal - do flash se NEUKLADA (v RAM muze byt zmena, vypnuti ji vrati).");
            return 5;
        }
    }
    foreach (var (r, v) in cil) ocekavano[r] = new[] { v };
    if (!Check("PRED VNWNV: RAM = flash + cilove registry"))
    {
        Console.WriteLine("Po zapisu se RAM lisi od ocekavaneho - do flash se NEUKLADA.");
        return 5;
    }
    string? w = vn.SaveToFlash(5.0);
    Console.WriteLine($"VNWNV: {w ?? "(bez odpovedi)"}");
    if (w == null || w.StartsWith("VNERR")) return 6;
    Thread.Sleep(1500);
    bool po = Check("PO VNWNV (zpetne cteni z RAM)");
    Console.WriteLine(po ? "Ulozeno. Trvalost overi az vypnuti a zapnuti senzoru a nove `probe`."
                         : "!! Po ulozeni se neco lisi - zkontroluj vypis.");
    return po ? 0 : 6;
}

// Porovnani odpovedi senzoru: stejny pocet poli, kazde pole shodne jako text, nebo jako cislo
// (senzor cisla preformatuje: 0.00006 -> 6E-05, +050.0324768 apod.).
static bool SameValues(string got, string want)
{
    var g = got.Split(','); var w = want.Split(',');
    if (g.Length != w.Length) return false;
    for (int i = 0; i < g.Length; i++)
    {
        if (g[i] == w[i]) continue;
        if (double.TryParse(g[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
            && double.TryParse(w[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double y)
            && Math.Abs(x - y) <= 1e-6 * Math.Max(1, Math.Abs(y))) continue;
        return false;
    }
    return true;
}

// ------------------------------------------------------------------------------------------
static int Probe(string port)
{
    int[] regs = { 1, 2, 3, 4, 5, 6, 7, 8, 21, 23, 25, 26, 27, 30, 32, 35, 36, 37, 38, 39, 40, 43, 44, 47,
                   50, 51, 54, 75, 76, 77, 80, 82, 83, 84, 85, 206 };
    using var vn = new VnPort(port, null);
    Thread.Sleep(300);
    foreach (int r in regs)
        Console.WriteLine(vn.Request($"VNRRG,{r}", 1.0) ?? $"(registr {r}: bez odpovedi)");
    return 0;
}

// ------------------------------------------------------------------------------------------
static int Log(string[] a)
{
    var inv = CultureInfo.InvariantCulture;
    if (a.Length < 4) return Usage();
    string port = a[1];
    double dur = double.Parse(a[2], inv);
    string csv = a[3];
    int rate = 50, target = 0;
    var cmds = new List<(double t, string body)>();
    foreach (var o in a.Skip(4))
    {
        if (o.StartsWith("--rate=")) rate = int.Parse(o[7..], inv);
        else if (o.StartsWith("--target=")) target = int.Parse(o[9..], inv);
        else if (o.StartsWith("--cmd="))
        {
            string s = o[6..];
            int c = s.IndexOf(':');
            if (c < 0) throw new ArgumentException("--cmd ceka <s>:<telo>: " + o);
            string body = s[(c + 1)..];
            VnPort.Guard(body);
            cmds.Add((double.Parse(s[..c], inv), body));
        }
        else throw new ArgumentException("Neznama volba " + o);
    }
    if (rate <= 0 || 800 % rate != 0) throw new ArgumentException("rate musi delit 800 (IMU rate VN100)");
    string bench = $"VNWRG,75,1,{800 / rate},14,071C,0103";
    cmds.Sort((x, y) => x.t.CompareTo(y.t));

    string stopFile = csv + ".stop";
    if (File.Exists(stopFile)) File.Delete(stopFile);
    using var ev = new StreamWriter(csv + ".udalosti.txt", false, new UTF8Encoding(false)) { AutoFlush = true };
    using var w = new StreamWriter(csv, false, new UTF8Encoding(false));
    w.WriteLine("t,uax,uay,uaz,ugx,ugy,ugz,temp,mx,my,mz,ax,ay,az,gx,gy,gz,ahrs,yaw,pitch,roll,uyaw,upitch,uroll");

    double t0 = double.NaN;
    long written = 0, skipped = 0;
    Packet? last = null;
    var live = new LiveCoverage(target);
    using var vn = new VnPort(port, p =>
    {
        if (double.IsNaN(t0) || p.UncompAccel == null || p.Ahrs < 0) { skipped++; return; }
        last = p;
        live.Add(p);
        var sb = new StringBuilder(200);
        sb.Append((p.T - t0).ToString("F4", CultureInfo.InvariantCulture));
        void V(float[]? v) { for (int i = 0; i < 3; i++) sb.Append(',').Append(v == null ? "NaN" : v[i].ToString("R", CultureInfo.InvariantCulture)); }
        V(p.UncompAccel); V(p.UncompGyro);
        sb.Append(',').Append(p.Temp.ToString("R", CultureInfo.InvariantCulture));
        V(p.Mag); V(p.Accel); V(p.Gyro);
        sb.Append(',').Append(p.Ahrs);
        V(p.Ypr); V(p.YprU);
        w.WriteLine(sb.ToString());
        written++;
    });
    var sw = Stopwatch.StartNew();
    void Ev(string co, string? odp)
    {
        string t = double.IsNaN(t0) ? "-" : (vn.Sw.Elapsed.TotalSeconds - t0).ToString("F2", CultureInfo.InvariantCulture);
        string line = $"{t};{co};{odp ?? "(bez odpovedi)"}";
        ev.WriteLine(line);
        Console.WriteLine(line);
    }

    bool restored = false;
    string? origBody = null;
    void Restore()
    {
        if (restored || origBody == null) return;
        restored = true;
        Ev(origBody + "  (vraceni registru 75)", vn.Request(origBody, 1.5));
    }
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; File.WriteAllText(stopFile, ""); };

    Thread.Sleep(300);
    string orig = vn.Request("VNRRG,75", 1.5) ?? throw new IOException("Senzor neodpovida na VNRRG,75.");
    if (orig.StartsWith("VNERR")) throw new IOException("VNRRG,75: " + orig);
    origBody = "VNWRG,75," + string.Join(',', orig.Split(',').Skip(2));
    Ev("VNRRG,75", orig);
    for (int i = 0; i < 3; i++)
    {
        string? r = vn.Request(bench, 1.5);
        Ev(bench, r);
        if (r != null && !r.StartsWith("VNERR")) break;
        if (i == 2) throw new IOException("Laboratorni vystup se nepodarilo nastavit.");
    }
    var ramWrites = new List<string>();
    try
    {
        t0 = vn.Sw.Elapsed.TotalSeconds;
        Ev("ZACATEK ZAZNAMU", $"rate {rate} Hz");
        int next = 0;
        double lastPrint = 0, wdPacketT = 0, wdWrittenT = 0, wdWarnT = -10;
        long wdPackets = vn.Packets, wdWritten = written;
        bool wdLost = false;
        while (true)
        {
            double t = vn.Sw.Elapsed.TotalSeconds - t0;
            if (t >= dur || File.Exists(stopFile) || live.Done) break;
            while (next < cmds.Count && cmds[next].t <= t)
            {
                string body = cmds[next++].body;
                if (body.Trim().Equals("VNRST", StringComparison.OrdinalIgnoreCase))
                {
                    Ev(body, vn.Request(body, 2.0));
                    ramWrites.Clear();
                    Thread.Sleep(1500);
                    for (int i = 0; i < 5; i++)
                    {
                        string? r = vn.Request(bench, 1.5);
                        Ev(bench + "  (po VNRST)", r);
                        if (r != null && !r.StartsWith("VNERR")) break;
                        Thread.Sleep(500);
                    }
                }
                else
                {
                    string? r = vn.Request(body, 1.5);
                    Ev(body, r);
                    if (body.StartsWith("VNWRG", StringComparison.OrdinalIgnoreCase)) ramWrites.Add(body);
                }
            }
            // Hlidac linky (29. 11. 2026 se pri otaceni senzor odmlcel a 3 minuty to nebylo poznat):
            // zadne pakety = kabel / napajeni; pakety bez laboratornich poli = senzor se restartoval
            // a nacetl registr 75 z flash -> laboratorni sadu zapsat znovu (zapisy v RAM jsou pryc).
            if (vn.Packets != wdPackets) { wdPackets = vn.Packets; wdPacketT = t; if (wdLost) { wdLost = false; Ev("DATA ZASE TECOU", null); } }
            if (written != wdWritten) { wdWritten = written; wdWrittenT = t; }
            if (t - wdPacketT > 2 && t - wdWarnT > 5)
            {
                wdWarnT = t; wdLost = true;
                Console.WriteLine($"!!! ZADNA DATA ze senzoru uz {t - wdPacketT:F0} s - zkontroluj kabel a napajeni senzoru");
                _ = Task.Run(() => { try { if (OperatingSystem.IsWindows()) Console.Beep(400, 600); } catch { } });
            }
            else if (t - wdPacketT < 1 && t - wdWrittenT > 2 && t - wdWarnT > 3)
            {
                wdWarnT = t;
                Ev("senzor posila jiny vystup (restart?) - znovu " + bench, vn.Request(bench, 1.5));
                if (ramWrites.Count > 0) Ev("restart senzoru smazal zapisy v RAM", string.Join(" | ", ramWrites));
                ramWrites.Clear();
            }
            if (t - lastPrint >= 30)
            {
                lastPrint = t;
                var p = last;
                string st = p == null ? "-" : $"q={p.Ahrs & 3} acc={(p.Ahrs >> 7) & 3} mag={(p.Ahrs >> 4) & 3} T={p.Temp:F1}";
                Console.WriteLine($"t={t:F0} s  zapsano {written}  {st}");
            }
            Thread.Sleep(20);
        }
    }
    finally
    {
        Ev("KONEC ZAZNAMU", $"zapsano {written}, preskoceno {skipped}, paketu {vn.Packets}, vadnych CRC {vn.CrcErrors}");
        try { Restore(); } catch (Exception ex) { Ev("registr 75 se nepodarilo vratit (VNRST nebo vypnuti ho vrati)", ex.Message); }
        if (ramWrites.Count > 0)
            Ev("POZOR: v RAM zustaly zapisy (VNRST nebo vypnuti je vrati)", string.Join(" | ", ramWrites));
        if (File.Exists(stopFile)) File.Delete(stopFile);
    }
    return 0;
}

// ------------------------------------------------------------------------------------------
static int Fit(string[] a)
{
    var inv = CultureInfo.InvariantCulture;
    if (a.Length < 2) return Usage();
    double g = 9.81056, accThr = 0.06, gyrThr = 0.004;
    foreach (var o in a.Skip(2))
    {
        if (o.StartsWith("--g=")) g = double.Parse(o[4..], inv);
        else if (o.StartsWith("--accsd=")) accThr = double.Parse(o[8..], inv);
        else if (o.StartsWith("--gyrsd=")) gyrThr = double.Parse(o[8..], inv);
        else throw new ArgumentException("Neznama volba " + o);
    }
    var rows = new List<double[]>();
    foreach (var line in File.ReadLines(a[1]).Skip(1))
    {
        var p = line.Split(',');
        if (p.Length < 24) continue;
        rows.Add(p.Select(x => double.Parse(x, inv)).ToArray());
    }
    // sloupce: 0 t | 1-3 ua | 4-6 ug | 7 temp | 8-10 m | 11-13 a | 14-16 gyro | 17 ahrs | 18-20 ypr | 21-23 yprU
    Console.WriteLine($"radku {rows.Count}, delka {(rows.Count > 0 ? rows[^1][0] : 0):F1} s, g = {g}");
    if (rows.Count < 100) { Console.WriteLine("malo dat"); return 1; }

    // --- AhrsStatus pres cely zaznam
    var q = new int[4]; var acc = new int[4]; var mag = new int[4]; int gsat = 0, asat = 0, msat = 0;
    foreach (var r in rows)
    {
        int s = (int)r[17];
        q[s & 3]++; mag[(s >> 4) & 3]++; acc[(s >> 7) & 3]++;
        if ((s & 4) != 0) gsat++;
        if ((s & 64) != 0) msat++;
        if ((s & 512) != 0) asat++;
    }
    string Pct(int[] h) => string.Join(" ", h.Select((c, i) => $"{i}:{100.0 * c / rows.Count:F1}%"));
    Console.WriteLine($"AhrsStatus cely zaznam: AttitudeQuality {Pct(q)} | AccelDisturbance {Pct(acc)} | MagDisturbance {Pct(mag)} | saturace gyro {gsat} acc {asat} mag {msat}");

    // --- okna 1 s a useky klidu
    var wins = new List<(int s, int e, bool st, double[] m)>();
    int ws = 0;
    for (int i = 1; i <= rows.Count; i++)
    {
        if (i < rows.Count && rows[i][0] - rows[ws][0] < 1.0) continue;
        int n = i - ws;
        if (n >= 10)
        {
            var m = new double[24]; var sd = new double[24];
            for (int k = ws; k < i; k++) for (int c = 0; c < 24; c++) m[c] += rows[k][c] / n;
            for (int k = ws; k < i; k++) for (int c = 0; c < 24; c++) sd[c] += (rows[k][c] - m[c]) * (rows[k][c] - m[c]) / n;
            bool st = Math.Sqrt(Math.Max(sd[1], Math.Max(sd[2], sd[3]))) < accThr
                   && Math.Sqrt(Math.Max(sd[4], Math.Max(sd[5], sd[6]))) < gyrThr;
            wins.Add((ws, i, st, m));
        }
        ws = i;
    }
    var segs = new List<(int s, int e)>();
    for (int i = 0; i < wins.Count; i++)
    {
        if (!wins[i].st) continue;
        int j = i;
        while (j + 1 < wins.Count && wins[j + 1].st && Dist3(wins[j + 1].m, wins[i].m, 1) < 0.1) j++;
        if (j - i + 1 >= 4) segs.Add((wins[i + 1].s, wins[j - 1].e));   // bez krajnich oken
        i = j;
    }
    Console.WriteLine($"oken {wins.Count}, v klidu {wins.Count(x => x.st)}, useku klidu {segs.Count}");
    if (segs.Count == 0) return 1;

    var sm = new List<double[]>(); var ahrsSeg = new List<string>();
    foreach (var (s, e) in segs)
    {
        var m = new double[24];
        int n = e - s;
        for (int k = s; k < e; k++) for (int c = 0; c < 24; c++) m[c] += rows[k][c] / n;
        m[0] = rows[s][0]; m[17] = rows[e - 1][0];   // t od / do (ahrs se pocita zvlast)
        sm.Add(m);
        var hq = new int[4]; var ha = new int[4]; var hm = new int[4];
        for (int k = s; k < e; k++) { int st = (int)rows[k][17]; hq[st & 3]++; ha[(st >> 7) & 3]++; hm[(st >> 4) & 3]++; }
        ahrsSeg.Add($"q{Array.IndexOf(hq, hq.Max())} a{Array.IndexOf(ha, ha.Max())}{(ha.Max() < n ? "*" : " ")} m{Array.IndexOf(hm, hm.Max())}");
    }
    int distinct = Clusters(sm.Select(m => Unit(m[1], m[2], m[3])).ToList(), 15.0);
    Console.WriteLine($"ruznych smeru tize (shluky 15 st): {distinct}");

    const double R2D = 180 / Math.PI, RS2DH = 180 / Math.PI * 3600;
    Console.WriteLine();
    Console.WriteLine("useky klidu (UncompAccel m/s2, UncompGyro a AngularRate st/h, naklon st; dPitch/dRoll = VPE - akcelerometr Accel):");
    Console.WriteLine("  #   t od-do      |ua|     uax     uay     uaz    T[C]   ugx    ugy    ugz  | gx   gy   gz  | pitch   roll   dPit  dRol | AHRS");
    for (int i = 0; i < sm.Count; i++)
    {
        var m = sm[i];
        double an = Math.Sqrt(m[11] * m[11] + m[12] * m[12] + m[13] * m[13]);
        double pA = Math.Asin(m[11] / an) * R2D, rA = Math.Atan2(-m[12], -m[13]) * R2D;
        Console.WriteLine($"{i,3} {m[0],6:F0}-{m[17],-5:F0} {Norm(m, 1),7:F4} {m[1],7:F3} {m[2],7:F3} {m[3],7:F3} {m[7],6:F2} {m[4] * RS2DH,6:F0} {m[5] * RS2DH,6:F0} {m[6] * RS2DH,6:F0} |{m[14] * RS2DH,4:F0} {m[15] * RS2DH,4:F0} {m[16] * RS2DH,4:F0} | {m[19],6:F1} {m[20],6:F1} {m[19] - pA,6:F2} {Wrap(m[20] - rA),5:F2} | {ahrsSeg[i]}");
    }
    double dax = sm.Average(m => m[11] - m[1]), day = sm.Average(m => m[12] - m[2]), daz = sm.Average(m => m[13] - m[3]);
    Console.WriteLine($"Accel - UncompAccel (prumer pres useky): {dax:F4} {day:F4} {daz:F4} m/s2");

    // --- prokladani
    var A = sm.Select(m => new[] { m[1], m[2], m[3] }).ToList();
    Console.WriteLine();
    Console.WriteLine($"PROKLADANI |C (a - b)| = g nad {A.Count} useky ({distinct} smeru); LOO = rezidua useku vynechaneho z prolozeni");
    var models = new List<(string name, int np, Func<double[], double[], double[]> apply, double[] p0)>
    {
        ("bias", 3, (p, v) => new[] { v[0] - p[0], v[1] - p[1], v[2] - p[2] }, new double[] { 0, 0, 0 }),
        ("bias+meritko", 6, (p, v) => new[] { p[3] * (v[0] - p[0]), p[4] * (v[1] - p[1]), p[5] * (v[2] - p[2]) }, new double[] { 0, 0, 0, 1, 1, 1 }),
        ("bias+sym.matice", 9, (p, v) =>
        {
            double x = v[0] - p[0], y = v[1] - p[1], z = v[2] - p[2];
            return new[] { p[3] * x + p[6] * y + p[7] * z, p[6] * x + p[4] * y + p[8] * z, p[7] * x + p[8] * y + p[5] * z };
        }, new double[] { 0, 0, 0, 1, 1, 1, 0, 0, 0 }),
    };
    double rms0 = Math.Sqrt(A.Average(v => Math.Pow(Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]) - g, 2)));
    Console.WriteLine($"  bez kalibrace: RMS(|a| - g) = {rms0:F4} m/s2");
    foreach (var (name, np, apply, p0) in models)
    {
        if (A.Count < np + 1) { Console.WriteLine($"  {name}: malo useku ({A.Count} <= {np})"); continue; }
        // Opakovany usek v tez poloze pridava radky, ne informaci: 29. 11. 2026 dalo 5 useku v jedne
        // poloze "bias" s RMS 0,0005 a nesmyslnym b (+-30 m/s2). Pocita se proto se SMERY tize.
        if (distinct < np + 1) { Console.WriteLine($"  {name}: malo ruznych smeru tize ({distinct} <= {np})"); continue; }
        double[] Res(double[] p, List<double[]> data) => data.Select(v => { var c = apply(p, v); return Math.Sqrt(c[0] * c[0] + c[1] * c[1] + c[2] * c[2]) - g; }).ToArray();
        var (pf, sdp) = Lm(p => Res(p, A), p0);
        var res = Res(pf, A);
        double rms = Math.Sqrt(res.Average(x => x * x));
        string loo = "-";
        if (A.Count >= np + 2)
        {
            double sum = 0;
            for (int k = 0; k < A.Count; k++)
            {
                var sub = A.Where((_, i) => i != k).ToList();
                var (pk, _) = Lm(p => Res(p, sub), pf);
                double r = Res(pk, new List<double[]> { A[k] })[0];
                sum += r * r;
            }
            loo = Math.Sqrt(sum / A.Count).ToString("F4", CultureInfo.InvariantCulture);
        }
        Console.WriteLine($"  {name}: RMS {rms:F4}, LOO {loo} m/s2");
        Console.WriteLine($"     b = ({pf[0]:F4} {pf[1]:F4} {pf[2]:F4}) +- ({sdp[0]:F4} {sdp[1]:F4} {sdp[2]:F4}) m/s2");
        if (np >= 6) Console.WriteLine($"     diag = ({pf[3]:F5} {pf[4]:F5} {pf[5]:F5}) +- ({sdp[3]:F5} {sdp[4]:F5} {sdp[5]:F5})");
        if (np >= 9) Console.WriteLine($"     mimo diag xy xz yz = ({pf[6]:F5} {pf[7]:F5} {pf[8]:F5}) +- ({sdp[6]:F5} {sdp[7]:F5} {sdp[8]:F5})");
        // naklon po kalibraci proti VPE (na kolik stupnu bias VPE naklapi)
        var dp = new List<double>(); var dr = new List<double>();
        for (int i = 0; i < sm.Count; i++)
        {
            var c = apply(pf, A[i]);
            double cn = Math.Sqrt(c[0] * c[0] + c[1] * c[1] + c[2] * c[2]);
            dp.Add(sm[i][19] - Math.Asin(c[0] / cn) * R2D);
            dr.Add(Wrap(sm[i][20] - Math.Atan2(-c[1], -c[2]) * R2D));
        }
        Console.WriteLine($"     VPE - naklon z kalibrovaneho UncompAccel: pitch p50 {Med(dp):F2} max|{dp.Max(Math.Abs):F2}|, roll p50 {Med(dr):F2} max|{dr.Max(Math.Abs):F2}| st");
        Console.WriteLine("     rezidua po usecich: " + string.Join(" ", res.Select(x => x.ToString("F3", CultureInfo.InvariantCulture))));
    }
    return 0;
}

// Odezva naklonu VPE na skok (viz hlavicka). Chyba je uhel mezi svislici VPE (z Ypr: pitch, roll,
// f = (sin p, -sin r cos p, -cos r cos p)) a smerem Accel; "pred" = prumer 10 s pred skokem,
// e0 = prumer prvni sekundy po skoku, t63/t90 = prvni sekunda, kdy chyba nad "pred" klesne pod
// 1/e resp. 0,1 hodnoty e0 - pred. Predpoklad: senzor po celou dobu lezi v klidu.
static int Tau(string[] a)
{
    var inv = CultureInfo.InvariantCulture;
    if (a.Length < 3) return Usage();
    var rows = new List<double[]>();
    foreach (var line in File.ReadLines(a[1]).Skip(1))
    {
        var p = line.Split(',');
        if (p.Length >= 24) rows.Add(p.Select(x => double.Parse(x, inv)).ToArray());
    }
    var steps = a.Skip(2).Select(x => double.Parse(x, inv)).OrderBy(x => x).ToList();
    const double D2R = Math.PI / 180, R2D = 180 / Math.PI;
    var t = rows.Select(r => r[0]).ToArray();
    var e = new double[rows.Count];
    var ep = new double[rows.Count];
    var er = new double[rows.Count];
    for (int i = 0; i < rows.Count; i++)
    {
        var r = rows[i];
        double an = Math.Sqrt(r[11] * r[11] + r[12] * r[12] + r[13] * r[13]);
        double th = r[19] * D2R, ph = r[20] * D2R;
        double fx = Math.Sin(th), fy = -Math.Sin(ph) * Math.Cos(th), fz = -Math.Cos(ph) * Math.Cos(th);
        double d = (r[11] * fx + r[12] * fy + r[13] * fz) / an;
        e[i] = Math.Acos(Math.Clamp(d, -1, 1)) * R2D;
        ep[i] = r[19] - Math.Asin(r[11] / an) * R2D;
        er[i] = Wrap(r[20] - Math.Atan2(-r[12], -r[13]) * R2D);
    }
    double Mean(double[] v, double lo, double hi)
    {
        double s = 0; int n = 0;
        for (int i = 0; i < t.Length; i++) if (t[i] >= lo && t[i] < hi) { s += v[i]; n++; }
        return n > 0 ? s / n : double.NaN;
    }
    int[] marks = { 1, 2, 5, 10, 20, 30, 45, 60, 90, 120, 180 };
    Console.WriteLine("chyba svislice VPE proti Accel [st] v case od skoku (prumer 1 s); pred = 10 s pred skokem");
    Console.WriteLine("  skok   pred    e0 (pitch/roll)   " + string.Join(" ", marks.Select(m => $"{m,5}s")) + "    t63    t90");
    for (int k = 0; k < steps.Count; k++)
    {
        double lo = steps[k], hi = k + 1 < steps.Count ? steps[k + 1] : t[^1];
        double before = Mean(e, lo - 10, lo);
        double e0 = Mean(e, lo + 0.2, lo + 1.2);
        double p0 = Mean(ep, lo + 0.2, lo + 1.2), r0 = Mean(er, lo + 0.2, lo + 1.2);
        var sb = new StringBuilder();
        sb.Append($"{lo,6:F0} {before,6:F2} {e0,6:F2} ({p0,6:F2}/{r0,6:F2})  ");
        foreach (int m in marks)
            sb.Append(lo + m + 0.5 <= hi ? $" {Mean(e, lo + m - 0.5, lo + m + 0.5),5:F2}" : "     -");
        string T(double frac)
        {
            double lim = before + (e0 - before) * frac;
            for (double s = lo + 1; s + 1 <= hi; s += 1)
                if (Mean(e, s, s + 1) <= lim) return $"{s - lo + 0.5,5:F0}s";
            return "    >";
        }
        sb.Append($"  {T(1 / Math.E)}  {T(0.1)}");
        Console.WriteLine(sb.ToString());
    }
    return 0;
}

static double Norm(double[] m, int o) => Math.Sqrt(m[o] * m[o] + m[o + 1] * m[o + 1] + m[o + 2] * m[o + 2]);
static double Dist3(double[] x, double[] y, int o) => Math.Sqrt(Math.Pow(x[o] - y[o], 2) + Math.Pow(x[o + 1] - y[o + 1], 2) + Math.Pow(x[o + 2] - y[o + 2], 2));
static double Wrap(double d) { while (d > 180) d -= 360; while (d < -180) d += 360; return d; }
static double Med(List<double> v) { var s = v.OrderBy(x => x).ToList(); return s.Count == 0 ? double.NaN : s[s.Count / 2]; }
static double[] Unit(double x, double y, double z) { double n = Math.Sqrt(x * x + y * y + z * z); return new[] { x / n, y / n, z / n }; }
static int Clusters(List<double[]> u, double deg)
{
    var reps = new List<double[]>();
    double c = Math.Cos(deg * Math.PI / 180);
    foreach (var v in u)
        if (!reps.Any(r => r[0] * v[0] + r[1] * v[1] + r[2] * v[2] > c)) reps.Add(v);
    return reps.Count;
}

// Levenberg-Marquardt s numerickym Jakobianem; vraci parametry a jejich 1 sigma z (J^T J)^-1 * s^2.
static (double[] p, double[] sd) Lm(Func<double[], double[]> res, double[] p0)
{
    var p = (double[])p0.Clone();
    var r = res(p);
    double cost = r.Sum(x => x * x), lambda = 1e-3;
    int n = p.Length;
    double[,] JtJ = new double[n, n];
    for (int it = 0; it < 200; it++)
    {
        int m = r.Length;
        var J = new double[m, n];
        for (int j = 0; j < n; j++)
        {
            var pp = (double[])p.Clone();
            double h = 1e-7 * Math.Max(1, Math.Abs(p[j]));
            pp[j] += h;
            var rj = res(pp);
            for (int i = 0; i < m; i++) J[i, j] = (rj[i] - r[i]) / h;
        }
        JtJ = new double[n, n];
        var Jtr = new double[n];
        for (int a = 0; a < n; a++)
        {
            for (int i = 0; i < m; i++) Jtr[a] += J[i, a] * r[i];
            for (int b = 0; b < n; b++) for (int i = 0; i < m; i++) JtJ[a, b] += J[i, a] * J[i, b];
        }
        bool improved = false;
        while (lambda < 1e12)
        {
            var M = (double[,])JtJ.Clone();
            for (int a = 0; a < n; a++) M[a, a] += lambda * (JtJ[a, a] + 1e-12);
            var d = Solve(M, Jtr.Select(x => -x).ToArray());
            if (d == null) { lambda *= 10; continue; }
            var pn = p.Zip(d, (x, y) => x + y).ToArray();
            var rn = res(pn);
            double cn = rn.Sum(x => x * x);
            if (cn < cost)
            {
                double gain = cost - cn;
                p = pn; r = rn; cost = cn; lambda = Math.Max(lambda * 0.3, 1e-12); improved = true;
                if (gain < 1e-14 * Math.Max(1, cost)) it = 1000;
                break;
            }
            lambda *= 10;
        }
        if (!improved) break;
    }
    var sd = new double[n];
    int dof = r.Length - n;
    var inv = Invert(JtJ);
    if (inv != null && dof > 0)
        for (int a = 0; a < n; a++) sd[a] = Math.Sqrt(Math.Max(0, inv[a, a]) * cost / dof);
    else for (int a = 0; a < n; a++) sd[a] = double.NaN;
    return (p, sd);
}

static double[]? Solve(double[,] M, double[] b)
{
    int n = b.Length;
    var A = (double[,])M.Clone(); var x = (double[])b.Clone();
    for (int c = 0; c < n; c++)
    {
        int piv = c;
        for (int r = c + 1; r < n; r++) if (Math.Abs(A[r, c]) > Math.Abs(A[piv, c])) piv = r;
        if (Math.Abs(A[piv, c]) < 1e-300) return null;
        if (piv != c) { for (int k = 0; k < n; k++) (A[c, k], A[piv, k]) = (A[piv, k], A[c, k]); (x[c], x[piv]) = (x[piv], x[c]); }
        for (int r = c + 1; r < n; r++)
        {
            double f = A[r, c] / A[c, c];
            for (int k = c; k < n; k++) A[r, k] -= f * A[c, k];
            x[r] -= f * x[c];
        }
    }
    for (int c = n - 1; c >= 0; c--)
    {
        double s = x[c];
        for (int k = c + 1; k < n; k++) s -= A[c, k] * x[k];
        x[c] = s / A[c, c];
    }
    return x;
}

static double[,]? Invert(double[,] M)
{
    int n = M.GetLength(0);
    var R = new double[n, n];
    for (int j = 0; j < n; j++)
    {
        var e = new double[n]; e[j] = 1;
        var c = Solve(M, e);
        if (c == null) return null;
        for (int i = 0; i < n; i++) R[i, j] = c[i];
    }
    return R;
}

// ------------------------------------------------------------------------------------------
/// <summary>
/// Ziva odezva pri otaceni senzorem (kalibrace akcelerometru v polohach): okna 1 s, klid podle
/// rozptylu UncompAccel a UncompGyro (stejne prahy jako `fit`), poloha se ulozi po 8 s klidu, kdyz
/// je smer tize aspon 15 st od vsech ulozenych. Pipne a vypise prehled sten. Vola ji cteci vlakno.
/// Je to jen napoveda obsluze - `fit` si useky klidu hleda v CSV znovu a sam.
/// </summary>
sealed class LiveCoverage
{
    const double AccSd = 0.06, GyrSd = 0.004, SameDeg = 15, FaceDeg = 25;
    const int SaveAfter = 8;
    readonly int target;
    readonly List<double[]> saved = new();
    readonly string[] faces = { "+X", "-X", "+Y", "-Y", "+Z", "-Z" };
    readonly bool[] faceDone = new bool[6];
    int tilted;
    double winT0 = double.NaN;
    int n;
    readonly double[] s = new double[6], s2 = new double[6];
    double[]? runMean;
    int runLen;
    bool runHandled, glitch;
    public volatile bool Done;

    public LiveCoverage(int target) { this.target = target; }

    public void Add(Packet p)
    {
        if (double.IsNaN(winT0)) winT0 = p.T;
        for (int i = 0; i < 3; i++)
        {
            double a = p.UncompAccel![i], g = p.UncompGyro?[i] ?? 0;
            s[i] += a; s2[i] += a * a; s[3 + i] += g; s2[3 + i] += g * g;
        }
        n++;
        if (p.T - winT0 < 1.0) return;
        double sdA = 0, sdG = 0;
        var mean = new double[3];
        for (int i = 0; i < 6; i++)
        {
            double m = s[i] / n, sd = Math.Sqrt(Math.Max(0, s2[i] / n - m * m));
            if (i < 3) { mean[i] = m; sdA = Math.Max(sdA, sd); } else sdG = Math.Max(sdG, sd);
        }
        Array.Clear(s); Array.Clear(s2); n = 0; winT0 = p.T;
        Window(sdA < AccSd && sdG < GyrSd, mean);
    }

    void Window(bool still, double[] mean)
    {
        bool near = runMean != null
            && Math.Sqrt(Math.Pow(mean[0] - runMean[0], 2) + Math.Pow(mean[1] - runMean[1], 2) + Math.Pow(mean[2] - runMean[2], 2)) < 0.1;
        if (!still && near && !glitch)
        {
            // Jedno neklidne okno v jinak nehybne poloze (29. 11. 2026: 4 z 597 oken v klidu na stole,
            // panelak) poloh nerozbije; druhe za sebou uz ano.
            glitch = true;
            return;
        }
        if (!still)
        {
            if (runLen >= 3 && !runHandled) Console.WriteLine($"   ... pohyb (klid jen {runLen} s, poloha nezachycena)");
            runLen = 0; runHandled = false; runMean = null; glitch = false;
            return;
        }
        glitch = false;
        if (runMean == null || Math.Sqrt(Math.Pow(mean[0] - runMean[0], 2) + Math.Pow(mean[1] - runMean[1], 2) + Math.Pow(mean[2] - runMean[2], 2)) > 0.1)
        {
            runMean = mean; runLen = 1; runHandled = false;
            return;
        }
        runLen++;
        if (runLen != SaveAfter || runHandled) return;
        runHandled = true;
        double nn = Math.Sqrt(runMean[0] * runMean[0] + runMean[1] * runMean[1] + runMean[2] * runMean[2]);
        var u = new[] { runMean[0] / nn, runMean[1] / nn, runMean[2] / nn };
        double cs = Math.Cos(SameDeg * Math.PI / 180);
        int same = saved.FindIndex(q => q[0] * u[0] + q[1] * u[1] + q[2] * u[2] > cs);
        if (same >= 0)
        {
            Console.WriteLine($"   tahle poloha uz je ulozena (#{same + 1}) - otoc jinam");
            return;
        }
        saved.Add(u);
        int ax = 0;
        for (int i = 1; i < 3; i++) if (Math.Abs(u[i]) > Math.Abs(u[ax])) ax = i;
        string what;
        if (Math.Abs(u[ax]) > Math.Cos(FaceDeg * Math.PI / 180))
        {
            int f = 2 * ax + (u[ax] > 0 ? 0 : 1);
            what = $"stena {faces[f]} nahoru" + (faceDone[f] ? " (podruhe)" : "");
            faceDone[f] = true;
        }
        else { tilted++; what = "sikma"; }
        _ = Task.Run(() => { try { if (OperatingSystem.IsWindows()) Console.Beep(1200, 200); } catch { } });
        string cov = string.Join(" ", faces.Select((f, i) => faceDone[i] ? f : "  ."));
        Console.WriteLine($"[OK] POLOHA {saved.Count} ulozena: {what}, |a| {nn:F3}   steny: {cov} | sikmych {tilted} -> otoc");
        if (target > 0 && saved.Count >= target && faceDone.All(x => x))
        {
            Console.WriteLine($"HOTOVO: {saved.Count} poloh vcetne vsech 6 sten - zaznam konci.");
            Done = true;
        }
    }
}

sealed class Packet
{
    public double T;
    public float[]? UncompMag, UncompAccel, UncompGyro, Mag, Accel, Gyro, Ypr, YprU;
    public float Temp = float.NaN;
    public int Ahrs = -1;
}

/// <summary>
/// Seriova linka VN100: cteci vlakno rozebira smiseny proud (binarni pakety 0xFA i ASCII odpovedi
/// $VN...*XX - po prepnuti do binarniho rezimu jsou odpovedi utopene v binarnich datech, viz
/// VnCommands.TryParseResponse). Binarni paket se bere jen se spravnym CRC16.
/// </summary>
sealed class VnPort : IDisposable
{
    static readonly int[] ImuSz = { 2, 12, 12, 12, 4, 4, 16, 12, 12, 12, 12, 2 };   // ICD 2.4
    static readonly int[] AttSz = { 2, 12, 16, 36, 12, 12, 12, 12, 12 };            // ICD 2.5 (do YprU)

    readonly SerialPort sp;
    readonly Thread th;
    volatile bool run = true;
    readonly List<byte> pend = new();
    readonly Queue<string> ascii = new();
    readonly object lk = new();
    readonly Action<Packet>? onPacket;
    public readonly Stopwatch Sw = Stopwatch.StartNew();
    public long Packets, CrcErrors;

    public VnPort(string port, Action<Packet>? onPacket)
    {
        this.onPacket = onPacket;
        sp = new SerialPort(port, 115200, Parity.None, 8, StopBits.One) { ReadBufferSize = 1 << 20, ReadTimeout = 100 };
        sp.Open();
        th = new Thread(Loop) { IsBackground = true, Name = "vn-read" };
        th.Start();
    }

    public void Dispose()
    {
        run = false;
        th.Join(1000);
        try { sp.Close(); } catch { }
    }

    void Loop()
    {
        var tmp = new byte[16384];
        while (run)
        {
            int n;
            try { n = sp.Read(tmp, 0, tmp.Length); }
            catch (TimeoutException) { continue; }
            catch (Exception) when (!run) { break; }
            catch (Exception ex)
            {
                // Port zmizel (USB prevodnik se znovu vyctl): zkusit ho otevrit znovu, ne spadnout.
                Console.WriteLine("!!! port: " + ex.Message + " - zkousim znovu otevrit");
                try { sp.Close(); } catch { }
                Thread.Sleep(1000);
                try { sp.Open(); } catch { }
                continue;
            }
            double t = Sw.Elapsed.TotalSeconds;
            for (int i = 0; i < n; i++) pend.Add(tmp[i]);
            Scan(t);
        }
    }

    void Scan(double t)
    {
        int i = 0;
        while (i < pend.Count)
        {
            byte c = pend[i];
            int st = c == (byte)'$' ? TryAscii(i) : c == 0xFA ? TryBinary(i, t) : -1;
            if (st == 0) break;          // neuplne - pockat na dalsi data
            i = st > 0 ? st : i + 1;
        }
        pend.RemoveRange(0, i);
    }

    int TryAscii(int i)
    {
        for (int j = i + 1; j < pend.Count && j - i < 300; j++)
        {
            byte c = pend[j];
            if (c == (byte)'*')
            {
                if (j + 2 >= pend.Count) return 0;
                string s = Encoding.ASCII.GetString(pend.GetRange(i + 1, j - i - 1).ToArray());
                string cs = Encoding.ASCII.GetString(new[] { pend[j + 1], pend[j + 2] });
                if (!s.StartsWith("VN")) return -1;
                if (byte.TryParse(cs, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte x) && x == Xor(s))
                    lock (lk) ascii.Enqueue(s);
                return j + 3;
            }
            if (c < 0x20 || c > 0x7E) return -1;
        }
        return pend.Count - i < 300 ? 0 : -1;
    }

    int TryBinary(int i, double t)
    {
        if (i + 2 > pend.Count) return 0;
        int g = pend[i + 1];
        if (g == 0 || (g & ~0x14) != 0) return -1;                 // jen skupiny IMU (bit 2) a Attitude (bit 4)
        int ng = ((g >> 2) & 1) + ((g >> 4) & 1);
        int hdr = 2 + 2 * ng;
        if (i + hdr > pend.Count) return 0;
        int k = i + 2, imu = 0, att = 0;
        if ((g & 0x04) != 0) { imu = pend[k] | (pend[k + 1] << 8); k += 2; }
        if ((g & 0x10) != 0) { att = pend[k] | (pend[k + 1] << 8); }
        int l1 = Len(imu, ImuSz), l2 = Len(att, AttSz);
        if (l1 < 0 || l2 < 0) return -1;
        int total = hdr + l1 + l2 + 2;
        if (i + total > pend.Count) return 0;
        var b = pend.GetRange(i, total).ToArray();
        if (Crc16(b, 1, total - 1) != 0) { CrcErrors++; return -1; }
        var p = new Packet { T = t };
        int o = hdr;
        for (int bit = 0; bit < ImuSz.Length; bit++)
        {
            if ((imu & (1 << bit)) == 0) continue;
            switch (bit)
            {
                case 1: p.UncompMag = V3(b, o); break;
                case 2: p.UncompAccel = V3(b, o); break;
                case 3: p.UncompGyro = V3(b, o); break;
                case 4: p.Temp = BitConverter.ToSingle(b, o); break;
                case 8: p.Mag = V3(b, o); break;
                case 9: p.Accel = V3(b, o); break;
                case 10: p.Gyro = V3(b, o); break;
            }
            o += ImuSz[bit];
        }
        for (int bit = 0; bit < AttSz.Length; bit++)
        {
            if ((att & (1 << bit)) == 0) continue;
            switch (bit)
            {
                case 0: p.Ahrs = BitConverter.ToUInt16(b, o); break;
                case 1: p.Ypr = V3(b, o); break;
                case 8: p.YprU = V3(b, o); break;
            }
            o += AttSz[bit];
        }
        Packets++;
        onPacket?.Invoke(p);
        return i + total;
    }

    static float[] V3(byte[] b, int o) => new[] { BitConverter.ToSingle(b, o), BitConverter.ToSingle(b, o + 4), BitConverter.ToSingle(b, o + 8) };

    static int Len(int mask, int[] sz)
    {
        int l = 0;
        for (int bit = 0; bit < 16; bit++)
            if ((mask & (1 << bit)) != 0) { if (bit >= sz.Length) return -1; l += sz[bit]; }
        return l;
    }

    /// <summary>Posle prikaz a pocka na odpoved se stejnym prikazem a registrem (nebo VNERR).</summary>
    public string? Request(string body, double timeoutS)
    {
        Guard(body);
        var parts = body.Split(',');
        int reg = parts.Length > 1 && int.TryParse(parts[1], out int rr) ? rr : -1;
        lock (lk) ascii.Clear();
        Write(body);
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeoutS)
        {
            lock (lk)
                while (ascii.Count > 0)
                {
                    string s = ascii.Dequeue();
                    if (s.StartsWith("VNERR")) return s;
                    var sp2 = s.Split(',');
                    if (sp2[0] != parts[0]) continue;
                    if (reg < 0) return s;
                    if (sp2.Length > 1 && int.TryParse(sp2[1], out int r2) && r2 == reg) return s;
                }
            Thread.Sleep(10);
        }
        return null;
    }

    /// <summary>
    /// VNWNV mimo <see cref="Guard"/> - vola ho jedine <c>Flash()</c> po kontrole cele RAM.
    /// Senzor pri ukladani ~1 s neodpovida, proto delsi cekani.
    /// </summary>
    public string? SaveToFlash(double timeoutS)
    {
        lock (lk) ascii.Clear();
        sp.Write("$VNWNV*" + Xor("VNWNV").ToString("X2") + "\r\n");
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeoutS)
        {
            lock (lk)
                while (ascii.Count > 0)
                {
                    string s = ascii.Dequeue();
                    if (s.StartsWith("VNERR") || s.StartsWith("VNWNV")) return s;
                }
            Thread.Sleep(10);
        }
        return null;
    }

    void Write(string body)
    {
        Guard(body);
        sp.Write("$" + body + "*" + Xor(body).ToString("X2") + "\r\n");
    }

    /// <summary>Jedine misto, kudy jde prikaz ven: VNWNV, VNRFS a zmena baudu neprojdou nikdy.</summary>
    public static void Guard(string body)
    {
        string u = body.Trim().ToUpperInvariant();
        if (u.StartsWith("VNWNV") || u.StartsWith("VNRFS"))
            throw new InvalidOperationException("VNWNV / VNRFS nastroj nikdy neposila (flash / tovarni nastaveni).");
        if (!(u.StartsWith("VNRRG,") || u.StartsWith("VNWRG,") || u == "VNRST"))
            throw new InvalidOperationException("Povolene jsou jen VNRRG, VNWRG a VNRST: " + body);
        var p = u.Split(',');
        if (p[0] == "VNWRG" && p.Length > 1 && int.TryParse(p[1], out int reg) && reg == 5)
            throw new InvalidOperationException("Zmena baudove rychlosti (registr 5) je zakazana.");
    }

    static byte Xor(string s) { byte c = 0; foreach (char ch in s) c ^= (byte)ch; return c; }

    static ushort Crc16(byte[] data, int start, int len)
    {
        ushort crc = 0;
        for (int i = start; i < start + len; i++)
        {
            crc = (ushort)((crc >> 8) | (crc << 8));
            crc ^= data[i];
            crc ^= (ushort)((crc & 0xFF) >> 4);
            crc ^= (ushort)(crc << 12);
            crc ^= (ushort)((crc & 0xFF) << 5);
        }
        return crc;
    }
}

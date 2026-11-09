#:package Microsoft.CodeAnalysis.CSharp@4.14.0
// File-based app má jinak PublishAot=true a tahá Microsoft.DotNet.ILCompiler (při restore hlásí
// NU1903). Nástroj se nepublikuje, takže AOT nepotřebuje.
#:property PublishAot=false

// Audit komentářů v *.cs a kontrola, že dávka komentářů nemění kód.
// Spouští se z kořene repozitáře:
//   dotnet run tools/komentare.cs                  audit build + rozbor zdrojáků -> doc/komentare.md
//   dotnet run tools/komentare.cs --log <log>...   totéž nad hotovými logy audit buildu (bez buildu;
//                                                  shodu s CI dají jen logy x64 i OrangePI)
//   dotnet run tools/komentare.cs --check [--log <log>...]
//                                                  ratchet (CI): nevzrostl proti doc/komentare.md z HEAD
//                                                  počet CS1591 v žádné knihovně ani vadných XML komentářů?
//   dotnet run tools/komentare.cs --diff [ref]     změnily se v Src/ proti ref (výchozí HEAD) jen komentáře?
// Plán a pravidla: doc/plan-komentare-kodu.md.
//
// AUDIT BUILD jsou dva překlady (od 9. 11. 2026): celé řešení pod x64 a ARBot.Headless pod
// OrangePI. Kód pod #if IsARM64 / #else kompilátor na x64 nevidí, a právě ten běží na robotu
// (NativeComputeUnit, Profile, ARBotHW). Varování obou překladů se sloučí, totéž místo se počítá
// jednou.
//
// RATCHET (--check, od 9. 11. 2026, rozhodnutí 5 v plánu): laťkou jsou počty v souhrnné tabulce
// doc/komentare.md z commitu HEAD (ne z pracovní kopie, ta by se po přegenerování porovnávala
// sama se sebou), a to po projektech. CS1591 se hlídá jen v knihovnách: v UI, Analyze a testech
// se dokumentují jen hlavičky tříd (a veřejné vstupy) a CS1591 je od členů nerozliší, takže
// počet tam nic neměří a hlavičky tam ratchet nehlídá. Vadné XML komentáře se hlídají ve všech
// projektech, lžou všude stejně. Pokles chybu nedělá, jen vyzve k přegenerování (v CI ::warning),
// aby se laťka utáhla. VÝJIMKA: knihovna, která klesne na nulu, je chyba, protože to bývá vypnutá
// dokumentace nebo rozbité měření a ratchet by jinak tiše přestal hlídat. Ze stejného důvodu je
// chyba i log, ze kterého nejde přečíst žádné varování pod Src/. Kdo počet zvýší vědomě,
// přegeneruje komentare.md a změna laťky je pak vidět v diffu commitu.
//
// AUDIT BUILD jde do VLASTNÍCH složek (bin/audit, obj/audit, pro OrangePI bin/audit-orangepi,
// obj/audit-orangepi v každém projektu). Stav restore (obj/project.assets.json) se ale nepřesměruje
// a je společný s běžným buildem, viz SebratVarovani. Projekty mají
// OutputPath v csproj natvrdo (bin\x64\Debug\), takže audit nad nimi by přepsal běžné výstupy,
// vynutil další úplný rebuild (~4 min) a se spuštěnou aplikací by spadl na zamčených DLL.
// V Directory.Build.props to přesměrovat nejde (csproj se vyhodnocuje až po něm a přebil by
// to), proto se OutputPath a IntermediateOutputPath předávají globálně odsud. Samotné zapnutí
// dokumentace dělá přepínač ArbotDocAudit v Src/Directory.Build.props.
//
// --diff porovnává tokeny bez trivia (Roslyn). Do porovnání ale PATŘÍ i to, co Roslyn drží
// v trivia a co mění kód: direktivy preprocesoru (#if, #define, …), kód v neaktivní větvi #if
// a přeskočené tokeny po chybě parsování. Ignorují se jen mezery, konce řádků, komentáře, XML
// dokumentace a #region. Změnu #pragma warning nástroj vypíše, ale za změnu kódu ji nepočítá:
// mění jen varování kompilátoru (fáze 2 plánu je přidává záměrně).
// Větve #if: soubor se parsuje pod víc sadami symbolů (bez nich, každý symbol z jeho #if zvlášť,
// všechny najednou), aby se kód pod #if IsX64 / IsARM64 porovnal jako tokeny. Do 8. 11. 2026 se
// parsovalo jen bez symbolů a oprava <param> pod #if IsX64 (NativeComputeUnit.cs) vypadala jako
// změna kódu. Jako text zůstává jen kód neaktivní ve všech sadách (#if false, #else za #if true);
// tam se i změna komentáře hlásí jako změna kódu (opatrná chyba, falešný poplach).
//
// Výstup je bez časového razítka (stejně jako ukoly.cs), ať jde porovnat s commitem.

using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

if (!File.Exists("Src/ARBot.slnx"))
{
    Console.Error.WriteLine("Nenalezen Src/ARBot.slnx — spouštěj z kořene repozitáře.");
    return 1;
}

try
{
    if (args.Length >= 1 && args[0] == "--diff")
        return Nastroj.Diff(args.Length >= 2 ? args[1] : "HEAD");
    if (args.Length >= 2 && args[0] == "--log")
        return Nastroj.Audit(args[1..]);
    if (args.Length == 0)
        return Nastroj.Audit(null);
    if (args.Length == 1 && args[0] == "--check")
        return Nastroj.Check(null);
    if (args.Length >= 3 && args[0] == "--check" && args[1] == "--log")
        return Nastroj.Check(args[2..]);
    Console.Error.WriteLine("Použití: dotnet run tools/komentare.cs [--log <log>... | --check [--log <log>...] | --diff [ref]]");
    return 2;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

record Varovani(string Soubor, int Radek, string Kod, string Zprava, string Projekt);
record Zdroj(string Rel, string Projekt, SyntaxTree Strom, string Text);
record DlouhaMetoda(string Soubor, string Projekt, int Radek, string Jmeno, int Radku, bool MaHlavicku);
record Prvek(string Text, int Radek);

static class Nastroj
{
    const string Vystup = "doc/komentare.md";

    // Souhrnnou tabulku čte i ratchet (NactiLatku), proto jsou nadpis a jména sloupců na jednom místě.
    const string NadpisSouhrnu = "## Souhrn po projektech";
    const string SloupecProjekt = "projekt", SloupecChybi = "CS1591", SloupecVadne = "vadné XML";
    // Laťka po souborech (jen pro výpis při nárůstu, NactiLatkuSouboru). Za nadpisem je ještě počet.
    const string NadpisPoSouborech = "## CS1591 po souborech v knihovnách";

    /// <summary>Projekty, u kterých se dokumentuje celé veřejné rozhraní (rozhodnutí autora 8. 11. 2026).</summary>
    static readonly string[] Knihovny =
        { "ARBot.Common", "ARBot.HAL", "ARBot.Runtime", "ARBot.HALWindows", "ARBot.HALArmbian" };

    /// <summary>Varování kompilátoru k XML dokumentaci. CS1591 = chybí, ostatní = vadná.</summary>
    static readonly HashSet<string> DokumentacniKody = new()
    {
        "CS1570", "CS1571", "CS1572", "CS1573", "CS1574", "CS1580", "CS1581", "CS1584", "CS1587",
        "CS1589", "CS1590", "CS1591", "CS1592", "CS1710", "CS1711", "CS1712", "CS1723", "CS1734",
        "CS1735",
    };

    /// <summary>Od kolika řádků těla se metoda bez jediného komentáře uvnitř vypíše.</summary>
    const int DlouhaOd = 40;

    static readonly CSharpParseOptions Parse = CSharpParseOptions.Default
        .WithLanguageVersion(LanguageVersion.Preview)
        .WithDocumentationMode(DocumentationMode.Parse);

    static readonly Regex VarRx = new(
        @"^(?<f>.+?\.cs)\((?<l>\d+),(?<c>\d+)\): warning (?<k>CS\d{4}): (?<m>.*?)(?: \[[^\]]+\])?$",
        RegexOptions.Compiled);
    static readonly Regex Diakritika = new("[áčďéěíňóřšťúůýž]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    // Hrubý odhad jazyka komentáře: počet typických slov. Slouží jen k nalezení souborů
    // s anglickými komentáři (fáze 5), ne jako přesné číslo.
    static readonly Regex AnglickaSlova = new(
        @"\b(the|is|of|and|to|this|that|for|with|returns|if|when|value)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex CeskaSlova = new(
        @"\b(je|se|na|pro|kdyz|když|neni|není|jako|ktery|který|tady|proto|nebo|jen|uz|už|aby|pri|při|podle|bez)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static string Skupina(string projekt) =>
        projekt.EndsWith(".Tests", StringComparison.Ordinal) ? "testy"
        : Array.IndexOf(Knihovny, projekt) >= 0 ? "knihovny"
        : "aplikace a nástroje";

    static int PoradiSkupiny(string skupina) => skupina switch { "knihovny" => 0, "aplikace a nástroje" => 1, _ => 2 };

    // ---------------------------------------------------------------------------------- audit

    public static int Audit(string[]? logy)
    {
        var varovani = SebratVarovani(logy);
        var zdroje = NactiZdroje();
        var md = new StringBuilder();
        string puvod = logy == null
            ? "celé řešení pod x64 a `ARBot.Headless` pod OrangePI"
            : $"z hotových logů, počet {logy.Length}; úplná laťka potřebuje log x64 i OrangePI";
        Zapis(md, varovani, zdroje, puvod);
        File.WriteAllText(Vystup, md.ToString(), new UTF8Encoding(false));

        int chybi = varovani.Count(v => v.Kod == "CS1591");
        int vadne = varovani.Count - chybi;
        Console.WriteLine($"OK: {zdroje.Count} souborů, CS1591 {chybi}, vadných XML komentářů {vadne} -> {Vystup}");
        if (logy != null && logy.Length < 2)
            Console.WriteLine("POZOR: jen jeden log. Laťka bez překladu x64 i OrangePI neodpovídá tomu, co měří CI.");
        return 0;
    }

    // ---------------------------------------------------------------------------------- --check

    /// <summary>
    /// Ratchet: porovná počty z audit buildu s laťkou v <c>doc/komentare.md</c> z commitu
    /// <c>HEAD</c> (pravidla v hlavičce souboru). <c>komentare.md</c> se nepřepisuje.
    /// </summary>
    /// <returns>0 = nic nevzrostlo; 1 = vzrostlo, knihovna nemá v laťce řádek, nebo knihovna
    /// klesla na nulu (měření nejspíš selhalo).</returns>
    public static int Check(string[]? logy)
    {
        bool github = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";
        // Na runneru Windows nemusí být konzole v UTF-8 a čeština v anotacích by se rozpadla.
        // Lokálně se kódová stránka nemění: .NET ji po skončení nevrací a změnila by se i konzoli.
        if (github) Console.OutputEncoding = new UTF8Encoding(false);

        // Laťka je komentare.md z COMMITU, ne z pracovní kopie: po přegenerování by se kontrola
        // jinak porovnávala sama se sebou. V CI je to totéž. Čte se PŘED buildem, ať se při
        // chybě nečeká na překlad.
        var radky = Git("show", "HEAD:" + Vystup).TrimStart('﻿').Replace("\r\n", "\n").Split('\n');
        var latka = NactiLatku(radky);
        var latkaSouboru = NactiLatkuSouboru(radky);
        // Laťka vznikla na vývojovém stroji. Kdyby se čísla v CI rozešla bez změny kódu, první
        // podezřelý je jiný kompilátor (setup-dotnet bere nejnovější 10.0.x).
        Console.WriteLine($"SDK: {Prikaz("dotnet", "--version").Trim()}");
        var varovani = SebratVarovani(logy);

        var projekty = varovani.Select(v => v.Projekt).Concat(latka.Keys).Concat(Knihovny).Distinct()
            .OrderBy(p => PoradiSkupiny(Skupina(p))).ThenBy(p => p, StringComparer.Ordinal).ToList();
        var vzrostlo = new List<string>();
        var kleslo = new List<string>();
        bool rosteChybi = false, rostouVadne = false, naNule = false;
        Console.WriteLine($"Ratchet komentářů proti {Vystup} z HEAD (laťka -> teď):");
        foreach (var p in projekty)
        {
            bool knihovna = Skupina(p) == "knihovny";
            int chybi = varovani.Count(v => v.Projekt == p && v.Kod == "CS1591");
            int vadne = varovani.Count(v => v.Projekt == p && v.Kod != "CS1591");
            bool maLatku = latka.TryGetValue(p, out var l);
            if (knihovna && !maLatku)
            {
                // Knihovna bez řádku v laťce: buď nová, nebo se změnil tvar tabulky. Obojí chce
                // přegenerovat komentare.md, tiše projít nesmí.
                Console.WriteLine($"  {p,-20} CHYBÍ v laťce (CS1591 teď {chybi}, vadné {vadne})");
                vzrostlo.Add($"{p}: chybí řádek v {Vystup}");
                naNule = true;
                continue;
            }
            // Projekt bez řádku v laťce (v době generování neměl zdrojáky, tedy nový) má laťku 0.
            int latkaChybi = maLatku ? l.Chybi : 0, latkaVadne = maLatku ? l.Vadne : 0;
            // Pokles knihovny na NULU je skoro jistě porucha měření, ne dokumentace: vypnutá
            // GenerateDocumentationFile nebo NoWarn v csproj, .editorconfig, jiný formát logu.
            // Pokles se jinak bere jako úspěch, takže tady by ratchet tiše přestal hlídat.
            bool podezrele = knihovna && latkaChybi > 0 && chybi == 0;

            string stavChybi = !knihovna ? "nehlídá se" : podezrele ? "NA NULE" : Porovnani(latkaChybi, chybi);
            string stavVadne = Porovnani(latkaVadne, vadne);
            Console.WriteLine($"  {p,-20} CS1591 {latkaChybi,5} -> {chybi,5} {stavChybi,-10}   vadné {latkaVadne,3} -> {vadne,3} {stavVadne}");

            if (podezrele)
            {
                vzrostlo.Add($"{p}: CS1591 {latkaChybi} -> 0");
                naNule = true;
            }
            else if (knihovna && chybi > latkaChybi)
            {
                vzrostlo.Add($"{p}: CS1591 {latkaChybi} -> {chybi}");
                rosteChybi = true;
                VypisNarustSouboru(p, varovani, latkaSouboru, github);
            }
            else if (knihovna && chybi < latkaChybi)
                kleslo.Add($"{p}: CS1591 {latkaChybi} -> {chybi}");
            if (vadne < latkaVadne) kleslo.Add($"{p}: vadné {latkaVadne} -> {vadne}");
            if (vadne > latkaVadne)
            {
                vzrostlo.Add($"{p}: vadné XML komentáře {latkaVadne} -> {vadne}");
                rostouVadne = true;
                // Vadných bývá málo, takže se vypíšou všechna (i ta z laťky, kdyby nějaká byla).
                foreach (var v in varovani.Where(v => v.Projekt == p && v.Kod != "CS1591")
                             .OrderBy(v => v.Soubor, StringComparer.Ordinal).ThenBy(v => v.Radek))
                {
                    Console.WriteLine($"      Src/{v.Soubor}:{v.Radek} {v.Kod}: {v.Zprava}");
                    if (github) Console.WriteLine($"::error file={GhVlastnost("Src/" + v.Soubor)},line={v.Radek}::{GhData(v.Kod + ": " + v.Zprava)}");
                }
            }
        }

        if (vzrostlo.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("RATCHET NEPROŠEL: " + string.Join("; ", vzrostlo) + ".");
            if (rostouVadne)
                Console.WriteLine("- Vadný XML komentář oprav (místa jsou výš).");
            if (rosteChybi)
                Console.WriteLine("- Novým veřejným členům knihoven doplň XML dokumentaci (CLAUDE.md, „Komentáře v kódu“). Soubory jsou výš.");
            if (naNule)
                Console.WriteLine("- Knihovna na nule nebo bez řádku v laťce: nejspíš vypnutá dokumentace (GenerateDocumentationFile,"
                                  + " NoWarn, .editorconfig) nebo nová knihovna. Když je to v pořádku, přegeneruj laťku.");
            Console.WriteLine($"- Když je změna vědomá, přegeneruj {Vystup} a commitni ho: změna laťky je pak vidět v diffu.");
            if (github) Console.WriteLine($"::error file={GhVlastnost(Vystup)}::{GhData("Ratchet komentářů neprošel: " + string.Join("; ", vzrostlo))}");
            return 1;
        }
        if (kleslo.Count > 0)
        {
            string text = $"Kleslo ({string.Join("; ", kleslo)}). Přegeneruj {Vystup} (`dotnet run tools/komentare.cs`) a commitni ho, ať se laťka utáhne; jinak rezervu spotřebuje pozdější nárůst.";
            Console.WriteLine("OK. " + text);
            if (github) Console.WriteLine($"::warning file={GhVlastnost(Vystup)}::{GhData(text)}");
        }
        else
            Console.WriteLine("OK: nic nevzrostlo.");
        return 0;
    }

    /// <summary>
    /// Při nárůstu CS1591 v knihovně vypíše soubory, kde počet proti laťce po souborech vzrostl,
    /// i s členy bez dokumentace. Laťka po souborech je jen pro tuhle diagnostiku: rozhoduje počet
    /// za projekt (přesun členu mezi soubory chybou není).
    /// </summary>
    static void VypisNarustSouboru(string projekt, List<Varovani> varovani,
                                   Dictionary<string, int> latkaSouboru, bool github)
    {
        if (latkaSouboru.Count == 0)
        {
            Console.WriteLine("      (laťka po souborech v komentare.md z HEAD není, soubory nevypisuji)");
            return;
        }
        foreach (var g in varovani.Where(v => v.Projekt == projekt && v.Kod == "CS1591")
                     .GroupBy(v => v.Soubor).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            int pred = latkaSouboru.TryGetValue(g.Key, out int n) ? n : 0;
            if (g.Count() <= pred) continue;
            var serazene = g.OrderBy(v => v.Radek).ToList();
            Console.WriteLine($"      Src/{g.Key}: CS1591 {pred} -> {g.Count()}");
            foreach (var v in serazene.Take(20))
                Console.WriteLine($"        ř. {v.Radek}: {Clen(v.Zprava)}");
            if (serazene.Count > 20) Console.WriteLine($"        … a dalších {serazene.Count - 20}");
            if (github)
                Console.WriteLine($"::error file={GhVlastnost("Src/" + g.Key)},line={serazene[0].Radek}::{GhData($"CS1591 {pred} -> {g.Count()}: veřejné členy bez XML dokumentace (výpis v logu jobu)")}");
        }
    }

    /// <summary>Jméno členu ze zprávy CS1591 („… type or member 'X'“), jinak celá zpráva.</summary>
    static string Clen(string zprava)
    {
        int i = zprava.IndexOf('\'');
        int j = zprava.LastIndexOf('\'');
        return i >= 0 && j > i ? zprava[(i + 1)..j] : zprava;
    }

    static string Porovnani(int latka, int ted) => ted > latka ? "VZROSTLO" : ted < latka ? "kleslo" : "ok";

    // Příkazy pro GitHub Actions (::error, ::warning) vyžadují escapování: v datech %, CR a LF,
    // ve vlastnostech (file=…) navíc dvojtečku a čárku. Jinak se zpráva zalomí, nebo soubor
    // s čárkou ve jméně ukáže na neexistující cestu.
    static string GhData(string s) => s.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");
    static string GhVlastnost(string s) => GhData(s).Replace(":", "%3A").Replace(",", "%2C");

    /// <summary>
    /// Laťka ratchetu ze souhrnné tabulky <c>komentare.md</c>: projekt → (CS1591, vadné). Sloupce
    /// se hledají podle hlavičky (<see cref="SloupecProjekt"/> a další), takže přidaný sloupec
    /// nevadí. Čte se jen souvislá tabulka hned za hlavičkou. Když tabulka nebo sloupec chybí,
    /// je to chyba, ne prázdná laťka.
    /// </summary>
    static Dictionary<string, (int Chybi, int Vadne)> NactiLatku(string[] radky)
    {
        var vysl = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
        int i = Array.FindIndex(radky, r => r.TrimEnd() == NadpisSouhrnu);
        if (i < 0)
            throw new Exception($"{Vystup} v HEAD: chybí nadpis „{NadpisSouhrnu}“. Vyrob laťku: dotnet run tools/komentare.cs");
        while (++i < radky.Length && !radky[i].StartsWith('|'))
            if (radky[i].StartsWith("## ", StringComparison.Ordinal)) break;
        int iProjekt = -1, iChybi = -1, iVadne = -1;
        for (; i < radky.Length && radky[i].StartsWith('|'); i++)
        {
            var b = Bunky(radky[i]);
            if (iProjekt < 0)
            {
                iProjekt = Array.IndexOf(b, SloupecProjekt);
                iChybi = Array.IndexOf(b, SloupecChybi);
                iVadne = Array.IndexOf(b, SloupecVadne);
                if (iProjekt < 0 || iChybi < 0 || iVadne < 0)
                    throw new Exception($"{Vystup} v HEAD: v hlavičce souhrnu chybí sloupec „{SloupecProjekt}“, „{SloupecChybi}“ nebo „{SloupecVadne}“.");
                continue;
            }
            if (b.All(c => Oddelovac.IsMatch(c))) continue;
            if (b.Length <= Math.Max(iProjekt, Math.Max(iChybi, iVadne))) continue;
            // Součtové řádky (projekt prázdný) do laťky nepatří.
            if (b[iProjekt].Length == 0) continue;
            vysl[b[iProjekt]] = (Cele(b[iChybi]), Cele(b[iVadne]));
        }
        if (vysl.Count == 0)
            throw new Exception($"{Vystup} v HEAD: tabulka „{NadpisSouhrnu}“ nemá řádky projektů.");
        return vysl;
    }

    /// <summary>
    /// Laťka po souborech (sekce <see cref="NadpisPoSouborech"/>): soubor → CS1591. Jen pro výpis
    /// při nárůstu, proto smí chybět (starší komentare.md ji nemá) a vrátí se prázdná.
    /// </summary>
    static Dictionary<string, int> NactiLatkuSouboru(string[] radky)
    {
        var vysl = new Dictionary<string, int>(StringComparer.Ordinal);
        int i = Array.FindIndex(radky, r => r.StartsWith(NadpisPoSouborech, StringComparison.Ordinal));
        if (i < 0) return vysl;
        for (i++; i < radky.Length && !radky[i].StartsWith("## ", StringComparison.Ordinal); i++)
        {
            var m = RadekSouboru.Match(radky[i]);
            if (m.Success) vysl[m.Groups["rel"].Value] = Cele(m.Groups["n"].Value);
        }
        return vysl;
    }

    static readonly Regex Oddelovac = new(@"^:?-+:?$", RegexOptions.Compiled);
    static readonly Regex RadekSouboru = new(@"^\|\s*(?<n>[\d ]+?)\s*\|\s*\[(?<rel>[^\]]+)\]", RegexOptions.Compiled);

    /// <summary>Buňky řádku tabulky bez prázdných okrajů za úvodní a koncovou svislicí.</summary>
    static string[] Bunky(string radek)
    {
        var b = radek.Trim().Split('|').Select(s => s.Trim()).ToList();
        if (b.Count > 0 && b[0].Length == 0) b.RemoveAt(0);
        if (b.Count > 0 && b[^1].Length == 0) b.RemoveAt(b.Count - 1);
        return b.ToArray();
    }

    /// <summary>Číslo z tabulky (<see cref="Cislo"/> odděluje tisíce mezerou).</summary>
    static int Cele(string s) =>
        int.TryParse(s.Replace(" ", ""), NumberStyles.None, CultureInfo.InvariantCulture, out int n)
            ? n : throw new Exception($"{Vystup} v HEAD: v tabulce není číslo: „{s}“.");

    /// <summary>Varování z hotových logů, nebo (bez nich) z čerstvého audit buildu; dočasné logy smaže.</summary>
    static List<Varovani> SebratVarovani(string[]? logy)
    {
        if (logy != null)
            return NactiVarovani(logy);
        var docasne = new List<string>();
        try
        {
            // Varování se slučují, na pořadí výsledek nezávisí. Záleží ale na stavu restore:
            // obj/project.assets.json se do audit složek nepřesměruje a je společný s běžným
            // buildem (graf se liší, ARBot.Runtime pod OrangePI odkazuje HALArmbian místo
            // HALWindows). Proto OrangePI jde PRVNÍ a x64 poslední: po auditu odpovídá restore
            // x64, tedy běžnému vývoji. Když OrangePI selže, x64 se už nepouští.
            docasne.Add(AuditBuild("Src/ARBot.Headless/ARBot.Headless.csproj", "OrangePI", "audit-orangepi"));
            docasne.Add(AuditBuild("Src/ARBot.slnx", "x64", "audit"));
            return NactiVarovani(docasne);
        }
        finally
        {
            foreach (var log in docasne) File.Delete(log);
        }
    }

    /// <param name="cil">Řešení nebo projekt, který se přeloží.</param>
    /// <param name="platforma">Hodnota <c>Platform</c> (x64, OrangePI; nikdy AnyCPU).</param>
    /// <param name="slozka">Jméno výstupní složky pod bin/ a obj/ každého projektu.</param>
    /// <returns>Cesta k logu s varováními (dočasný soubor; při selhání buildu zůstane).</returns>
    static string AuditBuild(string cil, string platforma, string slozka)
    {
        string log = Path.Combine(Path.GetTempPath(), $"arbot-komentare-{Environment.ProcessId}-{platforma}.log");
        var psi = new ProcessStartInfo("dotnet") { UseShellExecute = false };
        foreach (var a in new[]
                 {
                     "build", cil, $"-p:Platform={platforma}", "-p:ArbotDocAudit=true",
                     // Každá platforma do své složky, ať si překlady nepřepisují výstupy.
                     $"-p:OutputPath=bin/{slozka}/", $"-p:IntermediateOutputPath=obj/{slozka}/",
                     // VŽDY celý překlad: varování vypíše jen projekt, který se opravdu kompiluje.
                     // Změna komentáře nemění referenční assembly, takže závislé projekty by
                     // inkrementálně přeskočily kompilaci a jejich varování by ve výsledku chyběla
                     // (8. 11. 2026 tak vyšlo CS1591 1 407 místo 3 364, jen za Common a HAL).
                     "--no-incremental",
                     "-nologo", "-v:q", "-clp:NoSummary;ErrorsOnly",
                     $"-flp:logfile={log};verbosity=quiet;warningsonly",
                 })
            psi.ArgumentList.Add(a);
        // Zprávy kompilátoru anglicky, ať je výstup stejný na každém stroji.
        psi.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        Console.WriteLine($"Audit build {cil} ({platforma}, do bin/{slozka} a obj/{slozka})…");
        using var p = Process.Start(psi) ?? throw new Exception("Nepodařilo se spustit dotnet.");
        p.WaitForExit();
        if (p.ExitCode != 0)
            throw new Exception($"Audit build {cil} ({platforma}) selhal (kód {p.ExitCode}), varování jsou v {log}.");
        return log;
    }

    /// <summary>
    /// Varování k XML dokumentaci z logů, sloučená (totéž místo jednou). Log, ze kterého nejde
    /// nic přečíst, nebo s varováními mimo <c>Src/</c> tohoto stromu, je CHYBA: laťka nebo
    /// kontrola z něj by vyšly nesmyslně nízké, a pokles ratchet bere jako úspěch.
    /// </summary>
    static List<Varovani> NactiVarovani(IReadOnlyList<string> logy)
    {
        string koren = Path.GetFullPath("Src").Replace('\\', '/').TrimEnd('/') + "/";
        var videno = new HashSet<string>();
        var vysl = new List<Varovani>();
        foreach (var log in logy)
        {
            int pod = 0, mimo = 0;
            string? prvniMimo = null;
            foreach (var radek in File.ReadLines(log))
            {
                var m = VarRx.Match(radek.Trim());
                if (!m.Success || !DokumentacniKody.Contains(m.Groups["k"].Value)) continue;
                string f = m.Groups["f"].Value.Replace('\\', '/');
                if (!f.StartsWith(koren, StringComparison.OrdinalIgnoreCase))
                {
                    mimo++;
                    prvniMimo ??= f;
                    continue;
                }
                pod++;
                string rel = f[koren.Length..];
                if (rel.StartsWith("ThirdParty/", StringComparison.OrdinalIgnoreCase)) continue;
                // bin/ a obj/ se neměří (generovaný kód). Výstupní složky obou překladů se liší,
                // takže by se totéž místo započítalo dvakrát.
                if (rel.Split('/').Any(s => s.Equals("bin", StringComparison.OrdinalIgnoreCase)
                                         || s.Equals("obj", StringComparison.OrdinalIgnoreCase))) continue;
                // Táž varování jsou v logu víckrát (souhrn, projekt postavený pro dva odkazy)
                // a sdílený kód je v obou překladech.
                if (!videno.Add($"{rel}|{m.Groups["l"].Value}|{m.Groups["c"].Value}|{m.Groups["k"].Value}")) continue;
                vysl.Add(new Varovani(rel, int.Parse(m.Groups["l"].Value, CultureInfo.InvariantCulture),
                                      m.Groups["k"].Value, m.Groups["m"].Value, rel.Split('/')[0]));
            }
            // Žádné varování pod Src/ = porucha (log z jiného stromu, překlad bez dokumentace, jiný
            // formát). Varování MIMO Src/ vedle varování pod ním jsou legitimní (zdrojáky z balíčků
            // NuGet), jen se nepočítají.
            if (pod == 0)
                throw new Exception($"{log}: žádné varování k XML dokumentaci pod {koren}"
                    + (mimo > 0 ? $" ({mimo} jich je mimo, první: {prvniMimo}; log z jiného stromu?)." : ". Překlad bez -p:ArbotDocAudit=true, nebo jiný formát logu?"));
            if (mimo > 0)
                Console.WriteLine($"Pozn.: {log}: {mimo} varování k XML dokumentaci mimo {koren} se nepočítá (první: {prvniMimo}).");
        }
        return vysl;
    }

    static List<Zdroj> NactiZdroje()
    {
        var vysl = new List<Zdroj>();
        foreach (var cesta in Soubory("Src", "*.cs"))
        {
            string rel = Path.GetRelativePath("Src", cesta).Replace('\\', '/');
            var casti = rel.Split('/');
            if (casti.Length < 2 || casti[0] == "ThirdParty") continue;
            string text = File.ReadAllText(cesta);
            vysl.Add(new Zdroj(rel, casti[0], CSharpSyntaxTree.ParseText(text, Parse, cesta), text));
        }
        vysl.Sort((a, b) => string.CompareOrdinal(a.Rel, b.Rel));
        return vysl;
    }

    /// <summary>Soubory pod <paramref name="koren"/> bez bin/, obj/ a skrytých složek (.nuget-arm, .vs).</summary>
    static IEnumerable<string> Soubory(string koren, string maska)
    {
        foreach (var f in Directory.EnumerateFiles(koren, maska)) yield return f;
        foreach (var d in Directory.EnumerateDirectories(koren))
        {
            string jmeno = Path.GetFileName(d);
            if (jmeno.StartsWith('.') || jmeno.Equals("bin", StringComparison.OrdinalIgnoreCase)
                || jmeno.Equals("obj", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var f in Soubory(d, maska)) yield return f;
        }
    }

    static bool JeKomentar(SyntaxTrivia t) =>
        t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia)
        || t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);

    static IEnumerable<string> RadkyKomentaru(SyntaxNode koren) =>
        koren.DescendantTrivia(descendIntoTrivia: false).Where(JeKomentar)
             .SelectMany(t => t.ToFullString().Split('\n'))
             .Select(r => r.Trim())
             .Where(r => r.Length > 0);

    static List<DlouhaMetoda> DlouheMetody(Zdroj z)
    {
        var vysl = new List<DlouhaMetoda>();
        foreach (var node in z.Strom.GetRoot().DescendantNodes())
        {
            SyntaxNode? telo = node switch
            {
                BaseMethodDeclarationSyntax m => (SyntaxNode?)m.Body ?? m.ExpressionBody,
                AccessorDeclarationSyntax a => (SyntaxNode?)a.Body ?? a.ExpressionBody,
                LocalFunctionStatementSyntax lf => (SyntaxNode?)lf.Body ?? lf.ExpressionBody,
                _ => null,
            };
            if (telo == null) continue;
            var span = z.Strom.GetLineSpan(telo.Span);
            int radku = span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
            if (radku < DlouhaOd || telo.DescendantTrivia().Any(JeKomentar)) continue;
            bool hlavicka = node.GetLeadingTrivia().Any(JeKomentar)
                            || (node is AccessorDeclarationSyntax && node.Parent?.Parent is { } vl && vl.GetLeadingTrivia().Any(JeKomentar));
            vysl.Add(new DlouhaMetoda(z.Rel, z.Projekt, z.Strom.GetLineSpan(node.Span).StartLinePosition.Line + 1,
                                      JmenoMetody(node), radku, hlavicka));
        }
        return vysl;
    }

    static string JmenoMetody(SyntaxNode node)
    {
        string typ = node.Ancestors().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? "?";
        return node switch
        {
            MethodDeclarationSyntax m => $"{typ}.{m.Identifier.Text}",
            ConstructorDeclarationSyntax => $"{typ} (konstruktor)",
            DestructorDeclarationSyntax => $"{typ} (finalizér)",
            OperatorDeclarationSyntax o => $"{typ}.operator {o.OperatorToken.Text}",
            ConversionOperatorDeclarationSyntax => $"{typ} (konverze)",
            AccessorDeclarationSyntax a => a.Parent?.Parent switch
            {
                PropertyDeclarationSyntax p => $"{typ}.{p.Identifier.Text} {a.Keyword.Text}",
                IndexerDeclarationSyntax => $"{typ}[] {a.Keyword.Text}",
                EventDeclarationSyntax e => $"{typ}.{e.Identifier.Text} {a.Keyword.Text}",
                _ => $"{typ} {a.Keyword.Text}",
            },
            LocalFunctionStatementSyntax lf =>
                $"{typ}.{(lf.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? "?")} → {lf.Identifier.Text}",
            _ => typ,
        };
    }

    /// <summary>
    /// Typy nejvyšší úrovně, na které v kódu mimo jejich vlastní deklaraci nevede žádný
    /// identifikátor (a nejsou zmíněné ani v .axaml). Jsou to KANDIDÁTI na mrtvý kód:
    /// reflexi, vstupní body a použití jen z jiného repozitáře to nevidí. Testy se nehodnotí.
    /// </summary>
    static List<(string Typ, Zdroj Z, int Radek)> TypyBezOdkazu(List<Zdroj> zdroje)
    {
        var vyskyty = new Dictionary<string, List<(int Soubor, int Pozice)>>();
        var deklarace = new HashSet<(int, int)>();
        for (int i = 0; i < zdroje.Count; i++)
        {
            var koren = zdroje[i].Strom.GetRoot();
            void Pridej(string jmeno, int pozice)
            {
                if (!vyskyty.TryGetValue(jmeno, out var seznam)) vyskyty[jmeno] = seznam = new();
                seznam.Add((i, pozice));
            }
            foreach (var t in koren.DescendantTokens())
            {
                if (t.IsKind(SyntaxKind.IdentifierToken)) Pridej(t.ValueText, t.SpanStart);
                // Jméno v řetězci = možná reflexe (Type.GetType, sestavené jméno typu). Počítá se
                // jako odkaz, ať seznam radši něco vynechá, než aby označil živý typ za mrtvý.
                else if (t.IsKind(SyntaxKind.StringLiteralToken) || t.IsKind(SyntaxKind.InterpolatedStringTextToken))
                    foreach (Match m in Regex.Matches(t.ValueText, "[A-Za-z_][A-Za-z0-9_]*")) Pridej(m.Value, t.SpanStart);
            }
            // Neaktivní větve #if: parsuje se bez symbolů, takže kód pod #if IsX64 / IsARM64 (např.
            // vytváření driverů v ARBotHW) je pro strom jen text. Zakomentovaný kód se nepočítá.
            foreach (var tr in koren.DescendantTrivia().Where(x => x.IsKind(SyntaxKind.DisabledTextTrivia)))
                foreach (var t in SyntaxFactory.ParseTokens(tr.ToFullString(), initialTokenPosition: tr.SpanStart))
                    if (t.IsKind(SyntaxKind.IdentifierToken)) Pridej(t.ValueText, t.SpanStart);
            foreach (var d in koren.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
                deklarace.Add((i, d.Identifier.SpanStart));
        }
        string xaml = string.Join("\n", Soubory("Src", "*.axaml").Concat(Soubory("Src", "*.xaml")).Select(File.ReadAllText));

        var vysl = new List<(string, Zdroj, int)>();
        for (int i = 0; i < zdroje.Count; i++)
        {
            var z = zdroje[i];
            if (Skupina(z.Projekt) == "testy") continue;
            foreach (var d in z.Strom.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
            {
                if (d.Parent is not (CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)) continue;
                string jmeno = d.Identifier.ValueText;
                if (jmeno == "Program" || ObsahujeMain(d) || MaRozsirujiciMetody(d) || MaModuleInitializer(d)) continue;
                var jmena = jmeno.EndsWith("Attribute", StringComparison.Ordinal) && jmeno.Length > 9
                    ? new[] { jmeno, jmeno[..^9] } : new[] { jmeno };
                bool odkaz = jmena.Any(j => vyskyty.TryGetValue(j, out var s) && s.Any(v =>
                                 !(v.Soubor == i && d.Span.Contains(v.Pozice)) && !deklarace.Contains(v)))
                             || jmena.Any(j => Regex.IsMatch(xaml, $@"\b{Regex.Escape(j)}\b"));
                if (!odkaz) vysl.Add((jmeno, z, z.Strom.GetLineSpan(d.Identifier.Span).StartLinePosition.Line + 1));
            }
        }
        return vysl;
    }

    static bool ObsahujeMain(BaseTypeDeclarationSyntax d) =>
        d.DescendantNodes().OfType<MethodDeclarationSyntax>().Any(m =>
            m.Identifier.Text == "Main" && m.Modifiers.Any(SyntaxKind.StaticKeyword));

    static bool MaModuleInitializer(BaseTypeDeclarationSyntax d) =>
        d.DescendantNodes().OfType<AttributeSyntax>().Any(a => a.Name.ToString().EndsWith("ModuleInitializer", StringComparison.Ordinal));

    static bool MaRozsirujiciMetody(BaseTypeDeclarationSyntax d) =>
        d.DescendantNodes().OfType<MethodDeclarationSyntax>().Any(m =>
            m.ParameterList.Parameters.FirstOrDefault()?.Modifiers.Any(SyntaxKind.ThisKeyword) == true);

    // ---------------------------------------------------------------------------------- výstup

    static string Odkaz(string rel, int radek = 0) =>
        $"[{rel}](../Src/{Uri.EscapeDataString(rel).Replace("%2F", "/")}{(radek > 0 ? $"#L{radek}" : "")})";

    static string Cislo(double x, int des = 0) => x.ToString(des == 0 ? "N0" : $"N{des}", CultureInfo.GetCultureInfo("cs-CZ")).Replace('\u00A0', ' ').Replace('\u202F', ' ');

    /// <param name="puvod">Odkud jsou varování (oba překlady, nebo hotové logy); jde do hlavičky.</param>
    static void Zapis(StringBuilder md, List<Varovani> varovani, List<Zdroj> zdroje, string puvod)
    {
        md.Append("# Komentáře v kódu — stav (generováno)\n\n");
        md.Append("> Generuje `dotnet run tools/komentare.cs`. Varování kompilátoru k XML dokumentaci jsou z audit\n");
        md.Append($"> buildu (`-p:ArbotDocAudit=true`; {puvod}), zbytek je rozbor zdrojáků Roslynem.\n");
        md.Append("> **Neupravovat ručně.**\n");
        md.Append("> Plán a pravidla: [plan-komentare-kodu.md](plan-komentare-kodu.md). `ThirdParty/`, `bin/` a `obj/`\n");
        md.Append("> se neměří. CS1591 = veřejný typ nebo člen bez XML dokumentace; vadné = CS1570–CS1574, CS1587 a další\n");
        md.Append("> (komentář, který neodpovídá kódu).\n\n");

        var cs1591 = varovani.Where(v => v.Kod == "CS1591").ToList();
        var vadne = varovani.Where(v => v.Kod != "CS1591").ToList();
        var dlouhe = zdroje.SelectMany(DlouheMetody).ToList();

        // --- souhrn po projektech
        md.Append(NadpisSouhrnu).Append("\n\n");
        md.Append($"Počty v řádcích knihoven (CS1591) a všech projektů (vadné XML) jsou laťka ratchetu v CI\n");
        md.Append("(`dotnet run tools/komentare.cs --check`): nesmí vzrůst. Testy jsou z CS1591 vyjmuté.\n\n");
        md.Append($"| skupina | {SloupecProjekt} | souborů | řádků kódu | `///` na 100 ř. kódu | {SloupecChybi} | {SloupecVadne} | metody ≥ ")
          .Append(DlouhaOd).Append(" ř. bez komentáře |\n");
        md.Append("|---|---|---:|---:|---:|---:|---:|---:|\n");
        var projekty = zdroje.Select(z => z.Projekt).Distinct()
            .OrderBy(p => PoradiSkupiny(Skupina(p))).ThenBy(p => p, StringComparer.Ordinal).ToList();
        foreach (var skupina in projekty.Select(Skupina).Distinct())
        {
            var vSkupine = projekty.Where(p => Skupina(p) == skupina).ToList();
            foreach (var p in vSkupine) RadekSouhrnu(md, skupina, p, zdroje.Where(z => z.Projekt == p).ToList(),
                                                      cs1591.Count(v => v.Projekt == p), vadne.Count(v => v.Projekt == p),
                                                      dlouhe.Count(d => d.Projekt == p));
            if (vSkupine.Count > 1)
                RadekSouhrnu(md, $"**{skupina} celkem**", "", zdroje.Where(z => Skupina(z.Projekt) == skupina).ToList(),
                             cs1591.Count(v => Skupina(v.Projekt) == skupina), vadne.Count(v => Skupina(v.Projekt) == skupina),
                             dlouhe.Count(d => Skupina(d.Projekt) == skupina));
        }
        RadekSouhrnu(md, "**celkem**", "", zdroje, cs1591.Count, vadne.Count, dlouhe.Count);
        md.Append('\n');

        // --- nejvíc CS1591
        md.Append("## Nejvíc chybějící XML dokumentace (CS1591, bez testů)\n\n");
        md.Append("| CS1591 | soubor |\n|---:|---|\n");
        foreach (var g in cs1591.Where(v => Skupina(v.Projekt) != "testy").GroupBy(v => v.Soubor)
                     .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(30))
            md.Append($"| {g.Count()} | {Odkaz(g.Key)} |\n");
        md.Append('\n');

        // --- CS1591 po souborech v knihovnách (laťka po souborech pro výpis ratchetu)
        var poSouborech = cs1591.Where(v => Skupina(v.Projekt) == "knihovny").GroupBy(v => v.Soubor)
            .OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        md.Append($"{NadpisPoSouborech} ({poSouborech.Count} souborů)\n\n");
        md.Append("Úplný výčet. Když `--check` najde v knihovně víc CS1591 než v laťce, vypíše podle něj soubory,\n");
        md.Append("kde počet vzrostl. Rozhoduje ale počet za projekt (přesun členu mezi soubory chybou není).\n\n");
        md.Append("<details><summary>Rozbalit</summary>\n\n");
        md.Append("| CS1591 | soubor |\n|---:|---|\n");
        foreach (var g in poSouborech)
            md.Append($"| {g.Count()} | {Odkaz(g.Key)} |\n");
        md.Append("\n</details>\n\n");

        // --- vadné XML komentáře
        md.Append($"## Vadné XML komentáře ({vadne.Count})\n\n");
        if (vadne.Count == 0) md.Append("Žádné.\n\n");
        foreach (var g in vadne.GroupBy(v => v.Soubor).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            md.Append($"- {Odkaz(g.Key)}\n");
            foreach (var v in g.OrderBy(v => v.Radek).ThenBy(v => v.Kod, StringComparer.Ordinal))
                md.Append($"  - [ř. {v.Radek}](../Src/{g.Key}#L{v.Radek}) {v.Kod}: {v.Zprava.Replace("|", "\\|")}\n");
        }
        md.Append('\n');

        // --- dlouhé metody
        var dlouheMimoTesty = dlouhe.Where(d => Skupina(d.Projekt) != "testy")
            .OrderByDescending(d => d.Radku).ThenBy(d => d.Soubor, StringComparer.Ordinal).ThenBy(d => d.Radek).ToList();
        md.Append($"## Dlouhé metody bez komentáře (tělo ≥ {DlouhaOd} řádků, bez testů)\n\n");
        md.Append($"Celkem {dlouheMimoTesty.Count}, z toho {dlouheMimoTesty.Count(d => !d.MaHlavicku)} bez komentáře i v hlavičce. ");
        md.Append(dlouheMimoTesty.Count > 50 ? "Prvních 50 podle délky:\n\n" : "Seřazeno podle délky:\n\n");
        md.Append("| řádků | metoda | hlavička | soubor |\n|---:|---|---|---|\n");
        foreach (var d in dlouheMimoTesty.Take(50))
            md.Append($"| {d.Radku} | `{d.Jmeno}` | {(d.MaHlavicku ? "ano" : "—")} | {Odkaz(d.Soubor, d.Radek)} |\n");
        md.Append('\n');

        // --- typy bez odkazu
        var bezOdkazu = TypyBezOdkazu(zdroje);
        md.Append($"## Typy bez odkazu z jiného místa ({bezOdkazu.Count}, kandidáti na mrtvý kód)\n\n");
        md.Append("Typ nejvyšší úrovně, na který mimo jeho vlastní deklaraci nevede žádný identifikátor v `Src/` ani zmínka\n");
        md.Append("v `.axaml`. Reflexi a použití z jiného repozitáře to nevidí, takže **ověřit ručně**; o vyřazení rozhoduje autor.\n\n");
        foreach (var g in bezOdkazu.GroupBy(b => b.Z.Projekt).OrderBy(g => PoradiSkupiny(Skupina(g.Key))).ThenBy(g => g.Key, StringComparer.Ordinal))
        {
            md.Append($"- **{g.Key}:** ");
            md.Append(string.Join(", ", g.Select(b => $"[`{b.Typ}`](../Src/{b.Z.Rel}#L{b.Radek})")));
            md.Append('\n');
        }
        md.Append('\n');

        // --- jazyk
        md.Append("## Jazyk komentářů\n\n");
        md.Append("Řádky komentářů včetně `///`. „Anglicky“ je odhad podle typických slov, slouží jen k nalezení souborů.\n\n");
        md.Append("| projekt | řádků komentářů | s diakritikou | anglicky (odhad) |\n|---|---:|---:|---:|\n");
        var jazykSoubory = new List<(string Rel, int Anglicky)>();
        int celkem = 0, diaCelkem = 0, angCelkem = 0;
        foreach (var p in projekty)
        {
            int n = 0, dia = 0, ang = 0;
            foreach (var z in zdroje.Where(z => z.Projekt == p))
            {
                int angSoubor = 0;
                foreach (var r in RadkyKomentaru(z.Strom.GetRoot()))
                {
                    n++;
                    if (Diakritika.IsMatch(r)) dia++;
                    if (AnglickaSlova.Matches(r).Count > CeskaSlova.Matches(r).Count) { ang++; angSoubor++; }
                }
                if (angSoubor > 0) jazykSoubory.Add((z.Rel, angSoubor));
            }
            celkem += n; diaCelkem += dia; angCelkem += ang;
            md.Append($"| {p} | {Cislo(n)} | {Procento(dia, n)} | {Procento(ang, n)} |\n");
        }
        md.Append($"| **celkem** | {Cislo(celkem)} | {Procento(diaCelkem, celkem)} | {Procento(angCelkem, celkem)} |\n\n");
        md.Append("Nejvíc anglických řádků (mimo testy):\n\n");
        foreach (var s in jazykSoubory.Where(s => Skupina(s.Rel.Split('/')[0]) != "testy")
                     .OrderByDescending(s => s.Anglicky).ThenBy(s => s.Rel, StringComparer.Ordinal).Take(15))
            md.Append($"- {Odkaz(s.Rel)} ({s.Anglicky})\n");
    }

    static string Procento(int a, int b) => b == 0 ? "—" : $"{Cislo(100.0 * a / b, 1)} %";

    static void RadekSouhrnu(StringBuilder md, string skupina, string projekt, List<Zdroj> zdroje, int chybi, int vadne, int dlouhe)
    {
        int kod = 0, doc = 0;
        foreach (var z in zdroje)
            foreach (var r in z.Text.Split('\n'))
            {
                string t = r.Trim();
                if (t.Length == 0) continue;
                if (t.StartsWith("///", StringComparison.Ordinal)) doc++;
                else if (!t.StartsWith("//", StringComparison.Ordinal)) kod++;
            }
        md.Append($"| {skupina} | {projekt} | {Cislo(zdroje.Count)} | {Cislo(kod)} | {(kod == 0 ? "—" : Cislo(100.0 * doc / kod, 1))} | {Cislo(chybi)} | {Cislo(vadne)} | {Cislo(dlouhe)} |\n");
    }

    // ---------------------------------------------------------------------------------- --diff

    public static int Diff(string reference)
    {
        try { Git("rev-parse", "--verify", "--quiet", reference + "^{commit}"); }
        catch { throw new Exception($"Neznámá revize '{reference}'."); }
        var polozky = Git("diff", "--name-status", "-z", "-M", reference, "--", "Src/*.cs")
            .Split('\0', StringSplitOptions.RemoveEmptyEntries);
        int jenKomentare = 0, jine = 0;
        for (int i = 0; i < polozky.Length;)
        {
            string stav = polozky[i];
            bool prejmenovani = stav.StartsWith('R') || stav.StartsWith('C');
            string stary = polozky[i + 1], novy = prejmenovani ? polozky[i + 2] : stary;
            i += prejmenovani ? 3 : 2;

            if (stav.StartsWith('M') || prejmenovani)
            {
                var (rozdil, pragmy) = Porovnej(Git("show", $"{reference}:{stary}"), File.ReadAllText(novy));
                if (pragmy) Console.WriteLine($"pragma  {novy}: změnilo se #pragma warning (kód beze změny)");
                if (rozdil == null) jenKomentare++;
                else { jine++; Console.WriteLine($"KÓD     {novy}: {rozdil}"); }
            }
            else
            {
                jine++;
                Console.WriteLine($"{(stav.StartsWith('A') ? "NOVÝ   " : stav.StartsWith('D') ? "SMAZÁN " : stav.PadRight(7))} {novy}");
            }
        }
        foreach (var f in Git("ls-files", "--others", "--exclude-standard", "-z", "--", "Src/*.cs")
                     .Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            jine++;
            Console.WriteLine($"NOVÝ    {f} (nesledovaný)");
        }

        if (jine == 0)
        {
            Console.WriteLine($"OK: proti {reference} se změnily jen komentáře a mezery (souborů: {jenKomentare}).");
            return 0;
        }
        Console.WriteLine($"POZOR: proti {reference} mění víc než komentáře souborů: {jine} (jen komentáře: {jenKomentare}).");
        return 1;
    }

    /// <summary>
    /// Vrátí popis prvního rozdílu v kódu (nebo null) a zda se změnilo #pragma warning.
    /// <para>Soubor se parsuje pod několika sadami symbolů preprocesoru: bez symbolů, s každým
    /// symbolem z jeho #if zvlášť a se všemi najednou. V každé sadě se porovnají jen AKTIVNÍ
    /// tokeny a direktivy, takže komentář pod #if IsX64 projde a změna kódu pod ním se chytí
    /// v sadě s IsX64. Kód neaktivní ve VŠECH sadách (#if false, větev #else za #if true) se
    /// porovná jako text se sjednocenými mezerami; tam se i změna komentáře hlásí jako změna
    /// kódu (opatrná chyba).</para>
    /// </summary>
    static (string? Rozdil, bool Pragmy) Porovnej(string stary, string novy)
    {
        stary = Normalizuj(stary);
        novy = Normalizuj(novy);
        var symboly = Symboly(stary).Union(Symboly(novy)).OrderBy(s => s, StringComparer.Ordinal).ToList();
        var sady = new List<string[]> { Array.Empty<string>() };
        sady.AddRange(symboly.Select(s => new[] { s }));
        if (symboly.Count > 1) sady.Add(symboly.ToArray());

        bool pragmy = false;
        bool[]? vzdyNeaktivniA = null, vzdyNeaktivniB = null;
        foreach (var sada in sady)
        {
            var volby = Parse.WithPreprocessorSymbols(sada);
            var pa = new List<string>();
            var pb = new List<string>();
            var na = new bool[stary.Length];
            var nb = new bool[novy.Length];
            var a = Vyznamne(CSharpSyntaxTree.ParseText(stary, volby), pa, na);
            var b = Vyznamne(CSharpSyntaxTree.ParseText(novy, volby), pb, nb);
            pragmy |= !pa.SequenceEqual(pb);
            string? rozdil = PrvniRozdil(a, b);
            if (rozdil != null)
                return (sada.Length == 0 ? rozdil : $"{rozdil} [symboly: {string.Join(", ", sada)}]", pragmy);
            vzdyNeaktivniA = Prunik(vzdyNeaktivniA, na);
            vzdyNeaktivniB = Prunik(vzdyNeaktivniB, nb);
        }
        string? zbytek = PrvniRozdil(Useky(stary, vzdyNeaktivniA!), Useky(novy, vzdyNeaktivniB!));
        return (zbytek == null ? null : $"{zbytek} [kód neaktivní ve všech sadách symbolů]", pragmy);
    }

    static string? PrvniRozdil(List<Prvek> a, List<Prvek> b)
    {
        int n = Math.Min(a.Count, b.Count);
        for (int i = 0; i < n; i++)
            if (a[i].Text != b[i].Text)
            {
                // U dlouhého prvku (neaktivní kód) ukázat okolí prvního rozdílného znaku,
                // jinak by obě strany začínaly stejně a rozdíl by nebyl vidět.
                int s = 0;
                while (s < a[i].Text.Length && s < b[i].Text.Length && a[i].Text[s] == b[i].Text[s]) s++;
                int od = Math.Max(0, s - 25);
                string Okno(string t) => (od > 0 ? "…" : "") + Zkrat(t[Math.Min(od, t.Length)..]);
                return $"ř. {b[i].Radek} (dřív ř. {a[i].Radek}): `{Okno(a[i].Text)}` → `{Okno(b[i].Text)}`";
            }
        if (a.Count == b.Count) return null;
        return a.Count > b.Count
            ? $"na konci zmizelo `{Zkrat(a[n].Text)}` (dřív ř. {a[n].Radek})"
            : $"na konci přibylo `{Zkrat(b[n].Text)}` (ř. {b[n].Radek})";
    }

    static List<Prvek> Vyznamne(SyntaxTree strom, List<string> pragmy, bool[] neaktivni)
    {
        var vysl = new List<Prvek>();
        foreach (var token in strom.GetRoot().DescendantTokens(descendIntoTrivia: false))
        {
            PridejTrivia(strom, token.LeadingTrivia, vysl, pragmy, neaktivni);
            if (!token.IsKind(SyntaxKind.EndOfFileToken))
                vysl.Add(new Prvek(token.Text, Radek(strom, token.Span)));
            PridejTrivia(strom, token.TrailingTrivia, vysl, pragmy, neaktivni);
        }
        return vysl;
    }

    // Konce řádků se sjednotí: blob v gitu má LF, pracovní kopie na Windows CRLF, a ve
    // víceřádkovém řetězci by to vypadalo jako změna kódu.
    static string Normalizuj(string text) => text.TrimStart('﻿').Replace("\r\n", "\n");

    /// <summary>Jména symbolů, na která se ptají #if/#elif v souboru.</summary>
    static IEnumerable<string> Symboly(string text) =>
        CSharpSyntaxTree.ParseText(text, Parse).GetRoot()
            .DescendantTrivia(descendIntoTrivia: true)
            .Where(t => t.IsKind(SyntaxKind.IfDirectiveTrivia) || t.IsKind(SyntaxKind.ElifDirectiveTrivia))
            .SelectMany(t => t.GetStructure()!.DescendantNodes().OfType<IdentifierNameSyntax>())
            .Select(i => i.Identifier.ValueText)
            .Distinct();

    static bool[] Prunik(bool[]? dosud, bool[] nove)
    {
        if (dosud == null) return nove;
        for (int i = 0; i < dosud.Length; i++) dosud[i] &= nove[i];
        return dosud;
    }

    /// <summary>Souvislé úseky textu označené maskou, se sjednocenými mezerami.</summary>
    static List<Prvek> Useky(string text, bool[] maska)
    {
        var vysl = new List<Prvek>();
        int i = 0;
        while (i < maska.Length)
        {
            if (!maska[i]) { i++; continue; }
            int od = i;
            while (i < maska.Length && maska[i]) i++;
            string usek = Regex.Replace(text[od..i], @"\s+", " ").Trim();
            if (usek.Length > 0)
                vysl.Add(new Prvek(usek, text.AsSpan(0, od).Count('\n') + 1));
        }
        return vysl;
    }

    static void PridejTrivia(SyntaxTree strom, SyntaxTriviaList trivia, List<Prvek> vysl, List<string> pragmy, bool[] neaktivni)
    {
        foreach (var t in trivia)
        {
            switch (t.Kind())
            {
                case SyntaxKind.WhitespaceTrivia:
                case SyntaxKind.EndOfLineTrivia:
                case SyntaxKind.SingleLineCommentTrivia:
                case SyntaxKind.MultiLineCommentTrivia:
                case SyntaxKind.SingleLineDocumentationCommentTrivia:
                case SyntaxKind.MultiLineDocumentationCommentTrivia:
                case SyntaxKind.RegionDirectiveTrivia:
                case SyntaxKind.EndRegionDirectiveTrivia:
                    break;
                case SyntaxKind.PragmaWarningDirectiveTrivia:
                    pragmy.Add(TokenyStruktury(t));
                    break;
                case SyntaxKind.DisabledTextTrivia:
                    // Neaktivní kód v téhle sadě symbolů: jen se označí, porovná se buď v sadě,
                    // kde je aktivní, nebo nakonec jako text, když je neaktivní ve všech.
                    for (int i = t.Span.Start; i < t.Span.End; i++) neaktivni[i] = true;
                    break;
                default:
                    // Direktivy a přeskočené tokeny jako tokeny bez trivia (komentář za #endif
                    // není změna kódu).
                    string text = t.HasStructure ? TokenyStruktury(t) : Regex.Replace(t.ToFullString(), @"\s+", " ").Trim();
                    vysl.Add(new Prvek($"[{t.Kind()}] {text}", Radek(strom, t.Span)));
                    break;
            }
        }
    }

    static string TokenyStruktury(SyntaxTrivia t) =>
        string.Join(" ", t.GetStructure()!.DescendantTokens().Select(x => x.Text).Where(x => x.Length > 0));

    static int Radek(SyntaxTree strom, Microsoft.CodeAnalysis.Text.TextSpan span) =>
        strom.GetLineSpan(span).StartLinePosition.Line + 1;

    static string Zkrat(string s) => s.Length <= 60 ? s : s[..57] + "…";

    static string Git(params string[] argumenty) =>
        Prikaz("git", new[] { "-c", "core.quotepath=off" }.Concat(argumenty).ToArray());

    /// <summary>Spustí program a vrátí jeho standardní výstup (UTF-8); nenulový kód je výjimka.</summary>
    static string Prikaz(string program, params string[] argumenty)
    {
        var psi = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
        };
        foreach (var a in argumenty) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new Exception($"Nepodařilo se spustit {program}.");
        var chyba = p.StandardError.ReadToEndAsync();
        string vystup = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0)
            throw new Exception($"{program} {string.Join(' ', argumenty)} selhal: {chyba.Result.Trim()}");
        return vystup;
    }
}

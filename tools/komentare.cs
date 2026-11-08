#:package Microsoft.CodeAnalysis.CSharp@4.14.0
// File-based app má jinak PublishAot=true a tahá Microsoft.DotNet.ILCompiler (při restore hlásí
// NU1903). Nástroj se nepublikuje, takže AOT nepotřebuje.
#:property PublishAot=false

// Audit komentářů v *.cs a kontrola, že dávka komentářů nemění kód.
// Spouští se z kořene repozitáře:
//   dotnet run tools/komentare.cs                  audit build + rozbor zdrojáků -> doc/komentare.md
//   dotnet run tools/komentare.cs --log <soubor>   totéž nad hotovým logem audit buildu (bez buildu)
//   dotnet run tools/komentare.cs --diff [ref]     změnily se v Src/ proti ref (výchozí HEAD) jen komentáře?
// Plán a pravidla: doc/plan-komentare-kodu.md.
//
// AUDIT BUILD jde do VLASTNÍCH složek (bin/audit, obj/audit v každém projektu). Projekty mají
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
    if (args.Length == 2 && args[0] == "--log")
        return Nastroj.Audit(args[1]);
    if (args.Length == 0)
        return Nastroj.Audit(null);
    Console.Error.WriteLine("Použití: dotnet run tools/komentare.cs [--log <soubor> | --diff [ref]]");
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

    public static int Audit(string? logCesta)
    {
        bool docasnyLog = logCesta == null;
        string log = logCesta ?? AuditBuild();
        var varovani = NactiVarovani(log);
        if (docasnyLog) File.Delete(log);

        var zdroje = NactiZdroje();
        var md = new StringBuilder();
        Zapis(md, varovani, zdroje);
        File.WriteAllText(Vystup, md.ToString(), new UTF8Encoding(false));

        int chybi = varovani.Count(v => v.Kod == "CS1591");
        int vadne = varovani.Count - chybi;
        Console.WriteLine($"OK: {zdroje.Count} souborů, CS1591 {chybi}, vadných XML komentářů {vadne} -> {Vystup}");
        return 0;
    }

    static string AuditBuild()
    {
        string log = Path.Combine(Path.GetTempPath(), $"arbot-komentare-{Environment.ProcessId}.log");
        var psi = new ProcessStartInfo("dotnet") { UseShellExecute = false };
        foreach (var a in new[]
                 {
                     "build", "Src/ARBot.slnx", "-p:Platform=x64", "-p:ArbotDocAudit=true",
                     "-p:OutputPath=bin/audit/", "-p:IntermediateOutputPath=obj/audit/",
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
        Console.WriteLine("Audit build (x64, do bin/audit a obj/audit) — trvá několik minut…");
        using var p = Process.Start(psi) ?? throw new Exception("Nepodařilo se spustit dotnet.");
        p.WaitForExit();
        if (p.ExitCode != 0)
            throw new Exception($"Audit build selhal (kód {p.ExitCode}), varování jsou v {log}.");
        return log;
    }

    static List<Varovani> NactiVarovani(string log)
    {
        string koren = Path.GetFullPath("Src").Replace('\\', '/').TrimEnd('/') + "/";
        var videno = new HashSet<string>();
        var vysl = new List<Varovani>();
        foreach (var radek in File.ReadLines(log))
        {
            var m = VarRx.Match(radek.Trim());
            if (!m.Success || !DokumentacniKody.Contains(m.Groups["k"].Value)) continue;
            string f = m.Groups["f"].Value.Replace('\\', '/');
            if (!f.StartsWith(koren, StringComparison.OrdinalIgnoreCase)) continue;
            string rel = f[koren.Length..];
            if (rel.StartsWith("ThirdParty/", StringComparison.OrdinalIgnoreCase)) continue;
            // Táž varování jsou v logu víckrát (souhrn, projekt postavený pro dva odkazy).
            if (!videno.Add($"{rel}|{m.Groups["l"].Value}|{m.Groups["c"].Value}|{m.Groups["k"].Value}")) continue;
            vysl.Add(new Varovani(rel, int.Parse(m.Groups["l"].Value, CultureInfo.InvariantCulture),
                                  m.Groups["k"].Value, m.Groups["m"].Value, rel.Split('/')[0]));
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

    static void Zapis(StringBuilder md, List<Varovani> varovani, List<Zdroj> zdroje)
    {
        md.Append("# Komentáře v kódu — stav (generováno)\n\n");
        md.Append("> Generuje `dotnet run tools/komentare.cs`: audit build (`-p:ArbotDocAudit=true`, x64) dá varování\n");
        md.Append("> kompilátoru k XML dokumentaci, zbytek je rozbor zdrojáků Roslynem. **Neupravovat ručně.**\n");
        md.Append("> Plán a pravidla: [plan-komentare-kodu.md](plan-komentare-kodu.md). `ThirdParty/`, `bin/` a `obj/`\n");
        md.Append("> se neměří. CS1591 = veřejný typ nebo člen bez XML dokumentace; vadné = CS1570–CS1574, CS1587 a další\n");
        md.Append("> (komentář, který neodpovídá kódu).\n\n");

        var cs1591 = varovani.Where(v => v.Kod == "CS1591").ToList();
        var vadne = varovani.Where(v => v.Kod != "CS1591").ToList();
        var dlouhe = zdroje.SelectMany(DlouheMetody).ToList();

        // --- souhrn po projektech
        md.Append("## Souhrn po projektech\n\n");
        md.Append("| skupina | projekt | souborů | řádků kódu | `///` na 100 ř. kódu | CS1591 | vadné XML | metody ≥ ")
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

    static string Git(params string[] argumenty)
    {
        var psi = new ProcessStartInfo("git")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
        };
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add("core.quotepath=off");
        foreach (var a in argumenty) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new Exception("Nepodařilo se spustit git.");
        var chyba = p.StandardError.ReadToEndAsync();
        string vystup = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0)
            throw new Exception($"git {string.Join(' ', argumenty)} selhal: {chyba.Result.Trim()}");
        return vystup;
    }
}

using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using ARBot.Common.Logs;
using ARBot.Robot.Web;

namespace ARBot.Runtime.Tests.Web
{
    /// <summary>
    /// Webovy nahled: server odpovida na pet cest, POST /stop zavola callback a port 0 si necha
    /// pridelit od OS (pevny port by testy rozbil pri soubehu). Viz doc/plan-headless-web.md.
    /// </summary>
    [NonParallelizable]
    public class WebPreviewServerTests
    {
        private WebStatus status;
        private WebPreviewServer server;
        private HttpClient klient;
        private int stopu;

        [SetUp]
        public void Start()
        {
            stopu = 0;
            status = new WebStatus();
            server = new WebPreviewServer(status, () => stopu++);
            Assert.That(server.Start(0), Is.True, "server se ma nastartovat na portu pridelenem OS");
            klient = new HttpClient { BaseAddress = new System.Uri($"http://127.0.0.1:{server.Port}/") };
        }

        [TearDown]
        public void Konec()
        {
            klient?.Dispose();
            server?.Dispose();
        }

        [Test]
        public async Task Koren_VratiHtmlStranku()
        {
            var r = await klient.GetAsync("/");
            string telo = await r.Content.ReadAsStringAsync();

            Assert.Multiple(() =>
            {
                Assert.That((int)r.StatusCode, Is.EqualTo(200));
                Assert.That(r.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/html"));
                Assert.That(telo, Does.Contain("/world.png"), "stranka ma nacitat pudorys");
                Assert.That(telo, Does.Contain("/camera.jpg"), "stranka ma nacitat kameru");
                Assert.That(telo, Does.Contain("/stop"), "stranka ma mit tlacitko zastaveni");
            });
        }

        [Test]
        public async Task Pudorys_JePngIBezDat()
        {
            var r = await klient.GetAsync("/world.png?t=1");
            byte[] telo = await r.Content.ReadAsByteArrayAsync();

            Assert.Multiple(() =>
            {
                Assert.That((int)r.StatusCode, Is.EqualTo(200));
                Assert.That(r.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
                Assert.That(telo[0], Is.EqualTo(0x89), "magicke bajty PNG");
                Assert.That(telo[1], Is.EqualTo((byte)'P'));
            });
        }

        [Test]
        public async Task Kamera_BezSnimku_Vrati204()
        {
            var r = await klient.GetAsync("/camera.jpg");
            Assert.That((int)r.StatusCode, Is.EqualTo(204), "bez snimku se vraci No Content, ne chyba");
        }

        [Test]
        public async Task Kamera_PosleRgbIPravdepodobnostCesty()
        {
            // Snimek se kopiruje jen pri zajmu - o ten se prvni pozadavek postara.
            await klient.GetAsync("/camera.jpg");

            var frame = new ARBot.Common.Devices.CameraFrame
            {
                Name = "Left",
                ImageRGB = new ARBot.Common.Common.Image<ARBot.Common.Common.BGR32>(8, 4),
                ImageProbability = new ARBot.Common.Common.Image<ARBot.Common.Common.Gray>(8, 4),
            };
            status.Post(frame);

            var rgb = await klient.GetAsync("/camera.jpg?cam=Left");
            var prob = await klient.GetAsync("/camera.jpg?cam=Left&layer=prob");
            byte[] rgbTelo = await rgb.Content.ReadAsByteArrayAsync();
            byte[] probTelo = await prob.Content.ReadAsByteArrayAsync();

            Assert.Multiple(() =>
            {
                Assert.That((int)rgb.StatusCode, Is.EqualTo(200));
                Assert.That(rgb.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/jpeg"));
                Assert.That(rgbTelo[0], Is.EqualTo(0xFF), "magicke bajty JPEG");
                Assert.That(rgbTelo[1], Is.EqualTo(0xD8));
                Assert.That((int)prob.StatusCode, Is.EqualTo(200), "layer=prob posila ImageProbability");
                Assert.That(probTelo[0], Is.EqualTo(0xFF));
            });
            Assert.That(status.CameraNames, Does.Contain("Left"));
        }

        [Test]
        public async Task Status_JeJsonSeStavemRobota()
        {
            status.Post(new RobotStateMsg { X = 1.5, Y = -2.5, Theta = 0.25, V = 0.8 });

            var r = await klient.GetAsync("/status.json");
            string json = await r.Content.ReadAsStringAsync();

            Assert.Multiple(() =>
            {
                Assert.That(r.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/json"));
                Assert.That(json, Does.Contain("\"v\""), "rychlost patri do stavu");
                Assert.That(json, Does.Contain("0.8"));
                Assert.That(json, Does.Contain("\"running\""));
            });
        }

        [Test]
        public async Task Pudorys_RespektujeVolbuMeritka()
        {
            // Stejna scena ve trech meritkach musi dat tri rozdilne obrazky (jiny vyrez).
            status.Post(new RobotStateMsg { X = 0, Y = 0, Theta = 0 });

            byte[] m2 = await klient.GetByteArrayAsync("/world.png?scale=2");
            byte[] m10 = await klient.GetByteArrayAsync("/world.png?scale=10");
            byte[] m50 = await klient.GetByteArrayAsync("/world.png?scale=50");
            byte[] bez = await klient.GetByteArrayAsync("/world.png");

            Assert.Multiple(() =>
            {
                Assert.That(m2, Is.Not.EqualTo(m10), "2 m a 10 m maji jiny vyrez");
                Assert.That(m50, Is.Not.EqualTo(m10), "50 m a 10 m maji jiny vyrez");
                Assert.That(bez.Length, Is.EqualTo(m10.Length), "bez scale= plati 10 m");
                Assert.That(m2[0], Is.EqualTo(0x89), "porad je to PNG");
            });
        }

        [Test]
        public async Task NesmyslneMeritko_SpadneNaVychozi()
        {
            status.Post(new RobotStateMsg { X = 0, Y = 0, Theta = 0 });

            byte[] nesmysl = await klient.GetByteArrayAsync("/world.png?scale=abc");
            byte[] vychozi = await klient.GetByteArrayAsync("/world.png?scale=10");

            Assert.That(nesmysl.Length, Is.EqualTo(vychozi.Length),
                        "nesmyslne meritko nesmi shodit stranku, plati vychozich 10 m");
        }

        [Test]
        public async Task NeznamaCesta_Vrati404()
        {
            var r = await klient.GetAsync("/neexistuje");
            Assert.That((int)r.StatusCode, Is.EqualTo(404));
        }

        [Test]
        public async Task StopJenPostem()
        {
            var get = await klient.GetAsync("/stop");
            Assert.Multiple(() =>
            {
                Assert.That((int)get.StatusCode, Is.EqualTo(405), "GET nesmi zastavit robota");
                Assert.That(stopu, Is.EqualTo(0));
            });

            var post = await klient.PostAsync("/stop", new StringContent(string.Empty));
            Assert.Multiple(() =>
            {
                Assert.That((int)post.StatusCode, Is.EqualTo(200));
                Assert.That(stopu, Is.EqualTo(1), "POST /stop ma zavolat callback presne jednou");
            });
        }

        [Test]
        public async Task PudorysUkazeNeprujezdnouBunku()
        {
            var og = new OccupancyGridMsg
            {
                Size = 8, Resolution = 1.0, OriginX = -4, OriginY = -4,
                Scale = 1f, BlockedThreshold = 0.5f, FreeThreshold = -0.5f,
                Occ = new sbyte[64], Road = new sbyte[64],
            };
            og.Occ[4 + 6 * 8] = 100; og.Road[4 + 6 * 8] = 100;
            status.Post(og);
            status.Post(new RobotStateMsg { X = 0, Y = 0, Theta = 0 });

            byte[] png = await klient.GetByteArrayAsync("/world.png");
            using var bmp = SkiaSharp.SKBitmap.Decode(png);

            bool nasel = false;
            for (int y = 0; y < bmp.Height && !nasel; y++)
                for (int x = 0; x < bmp.Width; x++)
                {
                    var c = bmp.GetPixel(x, y);
                    if (c.Red > 150 && c.Green < 100) { nasel = true; break; }
                }

            Assert.That(nasel, Is.True, "neprujezdna bunka ma byt na pudorysu cervene videt");
        }

        /// <summary>
        /// Draha z <b>lokalniho planovace</b> se na pudorysu objevi azurove. Je to cela cesta
        /// <c>LocalPlanMsg</c> -&gt; <c>WebStatus</c> -&gt; <c>PlanViewRenderer</c>; samo kresleni
        /// testuje <c>PlanViewRendererTests</c>.
        /// </summary>
        [Test]
        public async Task PudorysUkazeDrahuLokalnihoPlanovace()
        {
            status.Post(new RobotStateMsg { X = 0, Y = 0, Theta = 0 });
            status.Post(new LocalPlanMsg
            {
                WayPoints = new[]
                {
                    new ARBot.Common.Regulators.RegulatorWayPoint { X = 0, Y = 0, Speed = 0.5 },
                    new ARBot.Common.Regulators.RegulatorWayPoint { X = 0, Y = 3, Speed = 0.5 },
                },
            });

            using var bmp = SkiaSharp.SKBitmap.Decode(await klient.GetByteArrayAsync("/world.png"));
            Assert.That(NajdiPixel(bmp, c => c.Blue > 150 && c.Green > 150 && c.Red < 100), Is.True,
                        "draha lokalniho planovace ma byt na pudorysu azurove videt");
        }

        /// <summary>
        /// <b>Trasa globalni navigace</b> se objevi fialove - a berou se JEN hrany trasy
        /// (<c>Path</c>), ne uzavrene hrany, ktere tataz zprava nese taky.
        /// </summary>
        [Test]
        public async Task PudorysUkazeTrasuGlobalniNavigace()
        {
            // Bezparametrovy konstruktor je jen prototyp pro katalog zprav a seznamy necha null -
            // produkcni zprava se sklada timhle konstruktorem, stejne jako v GlobalNavigatoru.
            var vrcholy = new System.Collections.Generic.List<GraphNavigationMsg.Vertex>
            {
                new GraphNavigationMsg.Vertex { X = -3, Y = 0 },
                new GraphNavigationMsg.Vertex { X = 3, Y = 0 },
            };
            var hrany = new System.Collections.Generic.List<GraphNavigationMsg.Edge>();
            var g = new GraphNavigationMsg(0, 0, 3, 0, null, null, vrcholy, hrany);
            hrany.Add(new GraphNavigationMsg.Edge(g) { From = 0, To = 1, Path = true, HightLight = true });

            status.Post(new RobotStateMsg { X = 0, Y = 0, Theta = 0 });
            status.Post(g);

            using var bmp = SkiaSharp.SKBitmap.Decode(await klient.GetByteArrayAsync("/world.png"));
            Assert.That(NajdiPixel(bmp, c => c.Blue > 150 && c.Red > 120 && c.Green < 110), Is.True,
                        "trasa globalni navigace ma byt na pudorysu fialove videt");
        }

        /// <summary>
        /// Zotaveni kamer jde jen POSTem (GET by mohl vyvolat prefetch prohlizece) a bez beziciho
        /// runtime vraci 409 - neni co zotavovat.
        /// </summary>
        [Test]
        public async Task ZotaveniKamer_JenPostem_ABezRuntimu409()
        {
            var get = await klient.GetAsync("/camerarecover");
            Assert.That((int)get.StatusCode, Is.EqualTo(405), "GET nesmi nic spustit");

            var post = await klient.PostAsync("/camerarecover", null);
            Assert.That((int)post.StatusCode, Is.EqualTo(409), "bez runtime neni co zotavovat");
        }

        private static bool NajdiPixel(SkiaSharp.SKBitmap bmp, System.Func<SkiaSharp.SKColor, bool> podminka)
        {
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++)
                    if (podminka(bmp.GetPixel(x, y))) return true;
            return false;
        }
    }

    /// <summary>
    /// <b>Vyber mise ze stranky</b> (<c>POST /mission</c>) — jediny zasah, ktery robota nakonec
    /// rozjede, takze se hlida hlavne to, co ho <b>nesmi</b> pustit: bez drzeneho nouzoveho
    /// zastaveni, s neznamou misi, s <c>none</c>, podruhe, nebo jinak nez POSTem.
    ///
    /// <para>Gate se testuje <b>na serveru</b>, ne v prohlizeci: klientska kontrola je pohodli,
    /// tahle je pojistka.</para>
    /// </summary>
    [NonParallelizable]
    public class WebMissionPickTests
    {
        private WebStatus status;
        private WebPreviewServer server;
        private HttpClient klient;
        private readonly List<string> zvolene = new List<string>();

        [SetUp]
        public void Start()
        {
            zvolene.Clear();
            status = new WebStatus { AwaitingMission = true };
            // Callback dela TOTEZ co v aplikaci: hodnota jde do ParamStore, ktery ji taky overi.
            // Kdyby tady byl jen sberac, test by tvrdil, ze neznama mise projde - a v aplikaci by
            // ji odmitl az store. Odmitnuti neplatne hodnoty je soucast tehle cesty, ne detail.
            server = new WebPreviewServer(status, onStop: () => { }, onMission: m =>
            {
                ARBot.Common.Configuration.ParamStore.Current.SetRuntimeOverride("mission", m);
                zvolene.Add(m);
            });
            Assert.That(server.Start(0), Is.True);
            klient = new HttpClient { BaseAddress = new System.Uri($"http://127.0.0.1:{server.Port}/") };
        }

        [TearDown]
        public void Konec()
        {
            klient?.Dispose();
            server?.Dispose();
            // ParamStore je staticky - vratit ho, at si testy nelezou do zeli.
            ARBot.Common.Configuration.ParamStore.Build(new string[0]);
        }

        /// <summary>Stav motoru s nouzovym zastavenim - to je ta fyzicka pojistka.</summary>
        private void Stop(bool drzi)
            => status.Post(new ARBot.Common.Devices.MotorStateBase(drzi, 0, 0, 24, 0, 0, 0, 0));

        [Test]
        public async Task BezDrzenehoStopu_SeMiseNespusti()
        {
            Stop(drzi: false);

            var r = await klient.PostAsync("/mission?m=freerun", null);

            Assert.Multiple(() =>
            {
                Assert.That((int)r.StatusCode, Is.EqualTo(409));
                Assert.That(zvolene, Is.Empty, "mise se NESMI spustit");
            });
            Assert.That(await r.Content.ReadAsStringAsync(), Does.Contain("nouzove zastaveni"),
                        "obsluha musi vedet, co ma udelat - ne jen ze to nejde");
        }

        [Test]
        public async Task BezStavuMotoru_SeMiseNespusti()
        {
            // Motor, ktery nic nehlasi, NENI "stop neni stisknuty" - to je nejnebezpecnejsi zamena.
            var r = await klient.PostAsync("/mission?m=freerun", null);

            Assert.Multiple(() =>
            {
                Assert.That((int)r.StatusCode, Is.EqualTo(409));
                Assert.That(zvolene, Is.Empty);
            });
        }

        [Test]
        public async Task PriDrzenemStopu_SeMiseSpustiAZapiseDoKonfigurace()
        {
            Stop(drzi: true);

            var r = await klient.PostAsync("/mission?m=freerun", null);

            Assert.Multiple(() =>
            {
                Assert.That(r.IsSuccessStatusCode, Is.True);
                Assert.That(zvolene, Is.EqualTo(new[] { "freerun" }));
                // Volba MUSI byt v ucinne konfiguraci: tu cte ARBotRuntime.Start a tece do zaznamu.
                // Kdyby se mise predala bokem, zaznam by tvrdil mission=none, i kdyz se jelo.
                Assert.That(ARBot.Common.Configuration.ParamRegistry.Mission.Value, Is.EqualTo("freerun"));
                Assert.That(ARBot.Common.Configuration.ParamRegistry.Mission.Origin,
                            Is.EqualTo(ARBot.Common.Configuration.ParamOrigin.Runtime));
            });
        }

        [TestCase("none", 400, TestName = "None_NeniMise")]
        [TestCase("neexistuje", 400, TestName = "NeznamaMise_SeOdmitne")]
        [TestCase("", 400, TestName = "PrazdnaHodnota_SeOdmitne")]
        public async Task NeplatnaVolba_SeOdmitne(string mise, int kod)
        {
            Stop(drzi: true);

            var r = await klient.PostAsync("/mission?m=" + mise, null);

            Assert.Multiple(() =>
            {
                Assert.That((int)r.StatusCode, Is.EqualTo(kod));
                Assert.That(zvolene, Is.Empty);
            });
        }

        [Test]
        public async Task Podruhe_SeMiseNezmeni()
        {
            Stop(drzi: true);
            await klient.PostAsync("/mission?m=freerun", null);
            status.AwaitingMission = false;   // aplikace uz Run s misi rozjela

            var r = await klient.PostAsync("/mission?m=robotour", null);

            Assert.Multiple(() =>
            {
                Assert.That((int)r.StatusCode, Is.EqualTo(409));
                Assert.That(zvolene, Is.EqualTo(new[] { "freerun" }), "druha volba se ignoruje");
            });
        }

        /// <summary>
        /// Track bez <c>track=</c> se odmitne HNED (409 s duvodem), ne az po prestavbe runtime.
        /// Do 29. 9. 2026 server odpovedel 200 „mise track spustena", runtime se prestavel
        /// se zaznamem a mise tise nevznikla — stranka ukazala „mise: zadna" a volbu uz nenabizela
        /// (overeno v headless). Proces ted zustane cekat na jinou volbu.
        /// </summary>
        [Test]
        public async Task TrackBezSeznamuMist_SeOdmitneSDuvodem()
        {
            ARBot.Common.Configuration.ParamStore.Build(new[] { "ARBot.exe" });
            Stop(drzi: true);

            var r = await klient.PostAsync("/mission?m=track", null);

            Assert.Multiple(() =>
            {
                Assert.That((int)r.StatusCode, Is.EqualTo(409));
                Assert.That(zvolene, Is.Empty, "runtime se NESMI prestavet na misi, ktera nevznikne");
            });
            Assert.That(await r.Content.ReadAsStringAsync(), Does.Contain("track="),
                        "obsluha musi vedet, co chybi");
        }

        [Test]
        public async Task TrackSNecitelnymSeznamem_SeOdmitne()
        {
            string soubor = System.IO.Path.GetTempFileName();
            try
            {
                System.IO.File.WriteAllText(soubor, "tohle neni misto\n");
                ARBot.Common.Configuration.ParamStore.Build(new[] { "ARBot.exe", "track=" + soubor });
                Stop(drzi: true);

                var r = await klient.PostAsync("/mission?m=track", null);

                Assert.Multiple(() =>
                {
                    Assert.That((int)r.StatusCode, Is.EqualTo(409));
                    Assert.That(zvolene, Is.Empty);
                });
            }
            finally { System.IO.File.Delete(soubor); }
        }

        [Test]
        public async Task TrackSPlatnymSeznamem_SeSpusti()
        {
            string soubor = System.IO.Path.GetTempFileName();
            try
            {
                System.IO.File.WriteAllText(soubor, "50.0,14.4\n50.001,14.401\n");
                ARBot.Common.Configuration.ParamStore.Build(new[] { "ARBot.exe", "track=" + soubor });
                Stop(drzi: true);

                var r = await klient.PostAsync("/mission?m=track", null);

                Assert.Multiple(() =>
                {
                    Assert.That(r.IsSuccessStatusCode, Is.True, "kontrola nesmi blokovat platnou volbu");
                    Assert.That(zvolene, Is.EqualTo(new[] { "track" }));
                });
            }
            finally { System.IO.File.Delete(soubor); }
        }

        [Test]
        public async Task GetMiseNespusti()
        {
            // Prefetch prohlizece ani nahled odkazu nesmi robota rozjet - tyz duvod jako u /stop.
            Stop(drzi: true);

            var r = await klient.GetAsync("/mission?m=freerun");

            Assert.Multiple(() =>
            {
                Assert.That((int)r.StatusCode, Is.EqualTo(405));
                Assert.That(zvolene, Is.Empty);
            });
        }

        // ---------------- Vypnuti zarizeni ----------------

        /// <summary>
        /// Vypnuti se <b>nenabizi</b>, kdyz ho aplikace nepredala (poweroffcmd= prazdny). Robot,
        /// ktery ma na strance tlacitko a po stisku nic neudela, je horsi nez ten bez tlacitka.
        /// </summary>
        [Test]
        public async Task BezCallbacku_SeVypnutiNenabizi()
        {
            var r = await klient.PostAsync("/poweroff", null);

            Assert.Multiple(() =>
            {
                Assert.That((int)r.StatusCode, Is.EqualTo(404));
                Assert.That(server.PowerOffAvailable, Is.False);
            });
        }

        [Test]
        public async Task GetNevypina()
        {
            // Tyz duvod jako u /stop: prefetch prohlizece nebo nahled odkazu nesmi vypnout robota.
            var r = await klient.GetAsync("/poweroff");

            Assert.That((int)r.StatusCode, Is.EqualTo(405).Or.EqualTo(404));
        }

        [Test]
        public async Task SelhaniVypnuti_SeDozviObsluha()
        {
            // Kdyz prikaz selze (chybejici sudo, zakazany polkit), musi to byt videt na strance -
            // jinak clovek odejde v domneni, ze se robot vypina.
            using var srv = new WebPreviewServer(new WebStatus(), onStop: () => { },
                                                 onPowerOff: () => "sudo: prikaz nenalezen");
            Assert.That(srv.Start(0), Is.True);
            using var kl = new HttpClient { BaseAddress = new System.Uri($"http://127.0.0.1:{srv.Port}/") };

            var r = await kl.PostAsync("/poweroff", null);

            Assert.Multiple(() =>
            {
                Assert.That((int)r.StatusCode, Is.EqualTo(500));
                Assert.That(srv.PowerOffAvailable, Is.True);
            });
            Assert.That(await r.Content.ReadAsStringAsync(), Does.Contain("sudo"));
        }

        [Test]
        public async Task UspesneVypnuti_VratiPotvrzeni()
        {
            int volani = 0;
            using var srv = new WebPreviewServer(new WebStatus(), onStop: () => { },
                                                 onPowerOff: () => { volani++; return null; });
            Assert.That(srv.Start(0), Is.True);
            using var kl = new HttpClient { BaseAddress = new System.Uri($"http://127.0.0.1:{srv.Port}/") };

            var r = await kl.PostAsync("/poweroff", null);

            Assert.Multiple(() =>
            {
                Assert.That(r.IsSuccessStatusCode, Is.True);
                Assert.That(volani, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task VirtualniStop_SeSkutecnymHwNeexistuje()
        {
            // Dalkove ovladani nouzoveho zastaveni na skutecnem robotu tu nikdy nesmi byt.
            var r = await klient.PostAsync("/virtualestop?on=true", null);

            Assert.That((int)r.StatusCode, Is.EqualTo(404));
        }

        [Test]
        public async Task NabidkaMisi_JeVeStavuAJdeZRegistru()
        {
            string json = await klient.GetStringAsync("/status.json");

            // Ocekavany seznam se SKLADA Z REGISTRU, ne z pevneho retezce: presne to je totiz
            // vlastnost, kterou test hlida — kdyby stranka mela vlastni druhy seznam, nova mise
            // by na ni chybela a nikdo by nevedel proc. Pevny retezec by naopak nutil test menit
            // s kazdou novou misi, a to uz jednou nastalo (magcal, pak track).
            string ocekavane = "\"pick\":["
                + string.Join(",", ARBot.Common.Configuration.ParamRegistry.Mission.Def.AllowedValues
                    .Where(m => !string.Equals(m, "none", StringComparison.OrdinalIgnoreCase))
                    .Select(m => "\"" + m + "\""))
                + "]";

            Assert.Multiple(() =>
            {
                Assert.That(json, Does.Contain(ocekavane),
                            "seznam misi se bere z registru parametru, ne z druheho seznamu");
                // "none" na vyber neni: bez mise se nejezdi (rozhodnuti autora 5. 9. 2026).
                Assert.That(json, Does.Not.Contain("\"none\""));
                Assert.That(json, Does.Contain("\"track\""), "nova mise se ma objevit sama");
                Assert.That(json, Does.Contain("\"estop\":false"));
                Assert.That(json, Does.Contain("\"pickBlocked\""));
            });
        }

        [Test]
        public async Task KdyzSeNaMisiNeceka_NabidkaNeni()
        {
            status.AwaitingMission = false;

            string json = await klient.GetStringAsync("/status.json");

            Assert.That(json, Does.Not.Contain("\"pick\""), "panel se nesmi ukazat za jizdy");
        }
    }

    /// <summary>
    /// Sam <see cref="WebStatus"/> bez serveru - hlavne <b>lizny render</b>: bez zajmu se snimek
    /// kamery vubec nekopiruje, takze nahled bez publika nestoji ani memcpy. To je jadro navrhu,
    /// protoze rozpocet CPU na Pi neni znamy - viz doc/plan-headless-web.md.
    /// </summary>
    public class WebStatusTests
    {
        private static ARBot.Common.Devices.CameraFrame Snimek() => Snimek("Left", 0);

        /// <summary>Snimek vyplneny jednou hodnotou - podle ni se pozna, ktery snimek to je.</summary>
        private static ARBot.Common.Devices.CameraFrame Snimek(string jmeno, byte hodnota)
        {
            var img = new ARBot.Common.Common.Image<ARBot.Common.Common.BGR32>(16, 16);
            for (int i = 0; i < img.Data.Length; i++) img.Data[i] = hodnota;
            return new ARBot.Common.Devices.CameraFrame { Name = jmeno, ImageRGB = img };
        }

        private static SkiaSharp.SKColor Dekoduj(byte[] jpeg)
        {
            Assert.That(jpeg, Is.Not.Null, "snimek se mel zakodovat");
            using var bmp = SkiaSharp.SKBitmap.Decode(jpeg);
            return bmp.GetPixel(8, 8);
        }

        [Test]
        public void DveKamery_SeObeAktualizuji()
        {
            // Regrese: pool kopii mel kapacitu 2, takze po PRVNIM snimku z kazde ze dvou kamer
            // uz nebyl volny slot a vsechny dalsi se ticho zahazovaly - obraz na strance zamrzl.
            var status = new WebStatus();
            status.NoteCameraInterest();

            status.Post(Snimek("Left", 40));
            status.Post(Snimek("Right", 40));
            status.Post(Snimek("Left", 200));
            status.Post(Snimek("Right", 200));

            var left = Dekoduj(status.RenderCameraJpeg("Left", null));
            var right = Dekoduj(status.RenderCameraJpeg("Right", null));

            Assert.Multiple(() =>
            {
                Assert.That(left.Blue, Is.EqualTo(200).Within(12), "Left ma nest POSLEDNI snimek");
                Assert.That(right.Blue, Is.EqualTo(200).Within(12), "Right ma nest POSLEDNI snimek");
            });
        }

        [Test]
        public void JednaKamera_SeAktualizujeOpakovane()
        {
            var status = new WebStatus();
            status.NoteCameraInterest();

            for (int k = 0; k < 10; k++)
                status.Post(Snimek("Left", (byte)(20 * k)));

            Assert.That(Dekoduj(status.RenderCameraJpeg("Left", null)).Blue,
                        Is.EqualTo(180).Within(12), "po deseti snimcich ma byt videt ten desaty");
        }

        [Test]
        public void BezZajmu_SeSnimekNezkopiruje()
        {
            var status = new WebStatus();

            status.Post(Snimek());

            Assert.Multiple(() =>
            {
                Assert.That(status.CameraNames, Is.Empty, "bez zajmu se snimek zahodi bez kopirovani");
                Assert.That(status.RenderCameraJpeg(null, null), Is.Null);
            });
        }

        [Test]
        public void PoOhlaseniZajmu_SeSnimekZkopirujeAZakoduje()
        {
            var status = new WebStatus();

            status.NoteCameraInterest();
            status.Post(Snimek());

            Assert.Multiple(() =>
            {
                Assert.That(status.CameraNames, Does.Contain("Left"));
                Assert.That(status.RenderCameraJpeg(null, null), Is.Not.Null);
            });
        }

        [Test]
        public void UjetaDrahaSeSbiraAzOdUrciteVzdalenosti()
        {
            var status = new WebStatus();

            status.Post(new RobotStateMsg { X = 0, Y = 0 });
            status.Post(new RobotStateMsg { X = 0.01, Y = 0 });   // pod prahem 0,1 m -> nezapise se
            status.Post(new RobotStateMsg { X = 1.0, Y = 0 });    // nad prahem -> zapise se

            // Draha neni verejna; overi se pres to, ze stav nese posledni pozici a pudorys jde nakreslit.
            string json = status.ToJson(running: true);
            Assert.Multiple(() =>
            {
                Assert.That(json, Does.Contain("\"x\":1"));
                Assert.That(status.RenderPlanView(), Is.Not.Null);
            });
        }

        [Test]
        public void VekSeMeriProtiTimeBase_NeProtiSystemovymHodinam()
        {
            // Vek je "jak davno zprava vysla do streamu" a mericka zakladna musi byt TimeBase
            // (cas startu aplikace + monotonni stopky), tedy tataz, jakou pouziva zbytek aplikace.
            // Test je citlivy na michani zakladen: zapsat TimeBase.Now (lokalni) a odecist
            // DateTime.UtcNow by dalo vek rovny offsetu zony - u nas 3600 nebo 7200 s.
            var status = new WebStatus();

            status.Post(new ARBot.Common.Models.IMUState());

            string json = status.ToJson(running: true);
            var m = System.Text.RegularExpressions.Regex.Match(json, "\"age\":([0-9.]+)");

            Assert.That(m.Success, Is.True, "stav ma nest vek mereni: " + json);
            double vek = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.That(vek, Is.LessThan(1),
                        "prave dorucena zprava ma mit vek pod sekundu; vetsi cislo = michani "
                        + "casovych zakladen (TimeBase proti DateTime.UtcNow/Now)");
        }

        [Test]
        public void StavNeseSenzoryIVekMereni()
        {
            var status = new WebStatus();

            status.Post(new ARBot.Common.Models.IMUState());
            string json = status.ToJson(running: true);

            Assert.Multiple(() =>
            {
                // Senzory se ctou z ARBotHW, ktery v testu neexistuje - pole je prazdne, ne chyba.
                Assert.That(json, Does.Contain("\"sensors\":[]"),
                            "bez ARBotHW je seznam senzoru prazdny (a HW se NESMI zalozit)");
                Assert.That(json, Does.Contain("\"measurements\""));
                Assert.That(json, Does.Contain("IMUState"), "vek mereni se sleduje podle druhu zpravy");
            });
        }

        [Test]
        public void VekMereniOdlisiKameryPodleJmena()
        {
            var status = new WebStatus();
            status.NoteCameraInterest();

            status.Post(new ARBot.Common.Devices.CameraFrame
            {
                Name = "Left",
                ImageRGB = new ARBot.Common.Common.Image<ARBot.Common.Common.BGR32>(4, 4),
            });

            Assert.That(status.ToJson(true), Does.Contain("CameraFrame:Left"),
                        "kamery se rozlisuji jmenem, jinak by dve kamery splynuly v jeden udaj");
        }

        [Test]
        public void MeritkoUrciVyrez_AUseckaOdpovidaCislu()
        {
            // Tlacitko „10 m" na strance = usecka 10 m = vyrez 40 m (ctvrtina). Viz doc/headless.md.
            Assert.Multiple(() =>
            {
                Assert.That(ARBot.Common.Rendering.PlanViewRenderer.SpanForScaleBar(10), Is.EqualTo(40));
                Assert.That(ARBot.Common.Rendering.PlanViewRenderer.SpanForScaleBar(2), Is.EqualTo(8));
                Assert.That(ARBot.Common.Rendering.PlanViewRenderer.SpanForScaleBar(50), Is.EqualTo(200));
                Assert.That(ARBot.Common.Rendering.PlanViewRenderer.ScaleBarMeters(40), Is.EqualTo(10));
                Assert.That(ARBot.Common.Rendering.PlanViewRenderer.ScaleBarMeters(8), Is.EqualTo(2));
                Assert.That(ARBot.Common.Rendering.PlanViewRenderer.ScaleBarMeters(200), Is.EqualTo(50));
                Assert.That(ARBot.Common.Rendering.PlanViewRenderer.SpanForScaleBar(0), Is.EqualTo(40),
                            "nesmyslna hodnota spadne na 10 m");
                Assert.That(ARBot.Common.Rendering.PlanViewRenderer.SpanForScaleBar(-5), Is.EqualTo(40));
            });
        }

        // ---------------- Hlavicka stranky ----------------

        /// <summary>
        /// <b>Držená zastavení musí být na stránce vidět i s důvodem.</b> Robot může stát bez
        /// nouzového zastavení a bez konce mise — třeba po dobu restartu kamer — a bez téhle
        /// informace to vypadá jako zásek, který se začne hledat na špatném místě.
        /// Viz doc/plan-drive-hold.md.
        /// </summary>
        [Test]
        public void Hlavicka_UkazeDrzenaZastaveniISDuvodem()
        {
            var st = new WebStatus { HoldReasonsSource = () => new[] { "restart kamer", "servisni okno" } };
            string json = st.ToJson(running: true);

            Assert.That(json, Does.Contain("\"holds\":[\"restart kamer\",\"servisni okno\"]"));
        }

        [Test]
        public void Hlavicka_BezDrzeniZadneHoldsNepise()
        {
            var prazdno = new WebStatus { HoldReasonsSource = () => new string[0] };
            Assert.That(prazdno.ToJson(running: true), Does.Not.Contain("\"holds\""));

            // A kdyz zdroj spadne, stranka musi prezit - diagnostika nesmi shodit nahled.
            var vadny = new WebStatus { HoldReasonsSource = () => throw new InvalidOperationException("test") };
            Assert.That(vadny.ToJson(running: true), Does.Not.Contain("\"holds\""));
        }

        // ---------------- zaznam (prov-zaznam-nevidet-ze-nebezi, 6. 10. 2026) ----------------

        [Test]
        public void Zaznam_NahravaSe_CestaAVelikostVHlavicce()
        {
            var st = new WebStatus
            {
                RecordSource = () => new WebStatus.RecordInfo("/home/ales/arbot/records/20261006-120000.rec",
                                                             12_582_912, null, false),
            };
            string json = st.ToJson(running: true);

            Assert.That(json, Does.Contain("\"record\":\"/home/ales/arbot/records/20261006-120000.rec\""));
            Assert.That(json, Does.Contain("\"recordMB\":12.0"));
            Assert.That(json, Does.Not.Contain("recordOff"));
        }

        [Test]
        public void Zaznam_BezZaznamu_DuvodAPriznakPoruchy()
        {
            var vypnuty = new WebStatus
            {
                RecordSource = () => new WebStatus.RecordInfo(null, 0, "record=false", false),
            };
            string j1 = vypnuty.ToJson(running: true);
            Assert.That(j1, Does.Contain("\"recordOff\":\"record=false\""));
            Assert.That(j1, Does.Not.Contain("recordFailed"));

            var selhal = new WebStatus
            {
                RecordSource = () => new WebStatus.RecordInfo(null, 0, "soubor záznamu nejde založit (disk)", true),
            };
            string j2 = selhal.ToJson(running: true);
            Assert.That(j2, Does.Contain("\"recordFailed\":true"));

            // Vadny zdroj stranku neshodi.
            var vadny = new WebStatus { RecordSource = () => throw new InvalidOperationException("test") };
            Assert.That(vadny.ToJson(running: true), Does.Not.Contain("\"record"));
        }

        // ---------------- ujeto v misi a rychlost (6. 10. 2026) ----------------

        private sealed class FakeMise : ARBot.Common.Missions.IMissionStatus
        {
            public string MissionName => "track";
            public string PhaseText => "jede";
            public ARBot.Common.Missions.MissionWait WaitingFor => ARBot.Common.Missions.MissionWait.None;
            public TimeSpan Elapsed { get; set; }
        }

        [Test]
        public void Jizda_UjetoVMisi_PrumeryAOkamzitaRychlost()
        {
            var mise = new FakeMise();
            var st = new WebStatus { MissionSource = () => mise };
            var t0 = ARBot.Common.Common.TimeBase.Now;

            // Pred misi 10 m (nesmi se zapocitat), pak mise: 20 s stani a 40 s jizdy 0,5 m/s = 20 m.
            double x = 0;
            for (int i = 0; i <= 100; i++)
            {
                x = 0.1 * i;
                st.Post(new RobotStateMsg { TimeStamp = t0.AddSeconds(0.1 * i), OdomX = x, X = x, V = 1.0 });
            }
            var konec = t0.AddSeconds(10);
            for (int i = 1; i <= 200; i++)
                st.Post(new RobotStateMsg { TimeStamp = konec.AddSeconds(0.1 * i), OdomX = x, X = x, V = 0 });
            konec = konec.AddSeconds(20);
            for (int i = 1; i <= 400; i++)
                st.Post(new RobotStateMsg
                {
                    TimeStamp = konec.AddSeconds(0.1 * i), OdomX = x + 0.05 * i, X = 999 /* skoky fuze */, V = 0.5,
                });
            mise.Elapsed = TimeSpan.FromSeconds(60);

            string json = st.ToJson(running: true);
            Assert.Multiple(() =>
            {
                Assert.That(json, Does.Contain("\"missionDist\":20.0"));
                Assert.That(json, Does.Contain("\"missionAvg\":0.33"));        // 20 m / 60 s
                Assert.That(json, Does.Contain("\"missionMovingAvg\":0.50"));  // 20 m / 40 s
                Assert.That(json, Does.Contain("\"speed\":0.50"));
                Assert.That(json, Does.Not.Contain("missionDistTruncated"));
            });
        }

        [Test]
        public void Jizda_MiseNezacala_JenOkamzitaRychlost()
        {
            var st = new WebStatus { MissionSource = () => new FakeMise { Elapsed = TimeSpan.Zero } };
            st.Post(new RobotStateMsg { TimeStamp = ARBot.Common.Common.TimeBase.Now, V = -0.2 });

            string json = st.ToJson(running: true);
            Assert.That(json, Does.Contain("\"speed\":-0.20"));
            Assert.That(json, Does.Not.Contain("missionDist"));
            Assert.That(json, Does.Not.Contain("missionAvg"));
        }

        // ---------------- baterie (prov-baterie-na-strance, 6. 10. 2026) ----------------

        /// <summary>Monitor naplneny cerstvymi vzorky konstantniho napeti (cas = TimeBase.Now).</summary>
        private static ARBot.Common.Diagnostics.BatteryMonitor Baterie(double volts, double warn = 11.6)
        {
            var m = new ARBot.Common.Diagnostics.BatteryMonitor(warn, report: _ => { });
            var t = ARBot.Common.Common.TimeBase.Now;
            for (int i = 0; i < 20; i++) m.Add(t.AddMilliseconds(-10 * (20 - i)), volts);
            return m;
        }

        /// <summary>Monitor s čerstvým měřením z BMS (čas = TimeBase.Now).</summary>
        private static ARBot.Common.Diagnostics.BatteryMonitor BaterieBms(int soc,
            ARBot.Common.Devices.BmsProtection ochrana = ARBot.Common.Devices.BmsProtection.None)
        {
            var m = new ARBot.Common.Diagnostics.BatteryMonitor(11.6, report: _ => { }, warnSoc: 20);
            m.Add(new ARBot.Common.Devices.BmsState
            {
                TimeStamp = ARBot.Common.Common.TimeBase.Now, SocPercent = soc, PackVoltage = 13.21,
                Current = -4.3, RemainingAh = 9.6, NominalAh = 15, Cycles = 12,
                CellVoltages = new[] { 3.28, 3.30, 3.31, 3.30 }, Temperatures = new[] { 24.5 },
                Protection = ochrana, ChargeFetOn = true, DischargeFetOn = true,
            });
            return m;
        }

        /// <summary>
        /// Hlidac uvaznuti, ktery prave „videl" robot stat <paramref name="sec"/> s pri jizde
        /// (navigace Driving, plan RobotBlocked v hloubce); posledni takt = TimeBase.Now.
        /// </summary>
        private static ARBot.Common.Diagnostics.StuckMonitor Stoji(double sec)
        {
            var m = new ARBot.Common.Diagnostics.StuckMonitor(report: _ => { });
            var konec = ARBot.Common.Common.TimeBase.Now;
            int n = (int)Math.Round(sec * 10);
            for (int k = 0; k <= n; k++)
            {
                var t = konec.AddSeconds((k - n) / 10.0);
                m.Process(new LocalPlanMsg
                {
                    Status = (int)ARBot.Common.Occupancy.LocalPlanStatus.RobotBlocked,
                    StartBlock = (byte)ARBot.Common.Occupancy.CellBlockReason.Geometry, TimeStamp = t,
                });
                m.Process(new GlobalNavMsg
                {
                    Status = (int)ARBot.Common.Maps.OsmNav.Navigation.GlobalNavStatus.Driving, HasGoal = true, TimeStamp = t,
                });
                m.Process(new DriveCommandMsg { TimeStamp = t });
                m.Process(new RobotStateMsg { TimeStamp = t });
            }
            return m;
        }

        /// <summary>
        /// Robot stoji pri jizde: navigace i mise v tu chvili hlasi „jede", takze bez radku v hlavicce
        /// obsluha nepozna, ze robot uvazl (nav-uvaznuti-neohlasene). Text sklada hlidac (tentyz jde
        /// do Trace), stranka jen vybarvi podle urovne.
        /// </summary>
        [Test]
        public void Uvaznuti_VHlavicce_StojiAUvazl()
        {
            string kratce = new WebStatus { StuckSource = () => Stoji(10) }.ToJson(running: true);
            string stoji = new WebStatus { StuckSource = () => Stoji(25) }.ToJson(running: true);
            string uvazl = new WebStatus { StuckSource = () => Stoji(65) }.ToJson(running: true);
            string vadny = new WebStatus { StuckSource = () => throw new InvalidOperationException("test") }.ToJson(running: true);

            Assert.Multiple(() =>
            {
                Assert.That(kratce, Does.Not.Contain("stuck"));
                Assert.That(stoji, Does.Contain("\"stuck\":\"stojí 25 s při jízdě — v buňce blokované hloubkou, únik nenalezen\""));
                Assert.That(stoji, Does.Contain("\"stuckLevel\":1"));
                Assert.That(uvazl, Does.Contain("\"stuck\":\"UVÁZL 65 s — v buňce blokované hloubkou, únik nenalezen — zásah obsluhy\""));
                Assert.That(uvazl, Does.Contain("\"stuckLevel\":2"));
                Assert.That(vadny, Does.Not.Contain("stuck"), "vadny zdroj nesmi shodit stranku");
            });
        }

        /// <summary>
        /// Stranka umi radek vykreslit: oranzove „stoji", cervene „UVAZL" (trida chyba).
        /// </summary>
        [Test]
        public void Uvaznuti_StrankaHoVykresli()
        {
            string html = new WebStatus().ToHtml();
            Assert.That(html, Does.Contain("h.stuck"));
            Assert.That(html, Does.Contain("h.stuckLevel>=2?'chyba':'ceka'"));
        }

        /// <summary>
        /// Hlidac prokluzu, ktery prave „videl" otaceni rukou s koly stojicimi (gyro 1 rad/s) po
        /// dobu <paramref name="otaceniSec"/> s, a pak jeste <paramref name="klidSec"/> s klidu;
        /// posledni vzorek = TimeBase.Now.
        /// </summary>
        private static ARBot.Common.Diagnostics.WheelSlipMonitor Otaceni(double otaceniSec, double klidSec)
        {
            var m = new ARBot.Common.Diagnostics.WheelSlipMonitor(report: _ => { });
            var konec = ARBot.Common.Common.TimeBase.Now;
            double celkem = 1 + otaceniSec + klidSec;
            for (int k = 0; k * 0.01 <= celkem; k++)
            {
                double t = k * 0.01;
                var ts = konec.AddSeconds(t - celkem);
                double w = t >= 1 && t < 1 + otaceniSec ? 1.0 : 0.0;
                m.Process(new ARBot.Common.Models.IMUState { TimeStamp = ts, HasAbsoluteHeading = true,
                                         AngularVelocity = new System.Numerics.Vector3(0, 0, (float)w) });
                m.Process(new ARBot.Common.Devices.MotorStateBase(false, 0, 0, 12, 0, 0, 0, 0) { TimeStamp = ts.AddMilliseconds(-3) });
            }
            return m;
        }

        // Hlidac biasu kompasu po 'sec' s biasem 'deg' (volani jako z mapperu, 10 Hz).
        private static ARBot.Common.Diagnostics.CompassBiasGuard KompasSBiasem(bool pojistka, double deg, double sec)
        {
            var g = new ARBot.Common.Diagnostics.CompassBiasGuard(pojistka);
            var t0 = new DateTime(2026, 11, 29, 12, 0, 0);
            for (int k = 0; k <= sec * 10; k++)
                g.ShouldDrop(t0.AddSeconds(k * 0.1), t => new ARBot.Common.Fusion.RobotState
                {
                    TimeStamp = t,
                    SensorErrors = new[] { new ARBot.Common.Fusion.SensorErrorEstimate(
                        ARBot.Common.Fusion.StateLayout.CompassBiasName, deg * Math.PI / 180, 1.2 * Math.PI / 180) },
                });
            return g;
        }

        // Bias kompasu na strance (lok-bias-senzoru-jako-stav-ekf): hodnota a sigma vzdy, alarm
        // v hlavicce oranzove s pojistkou a cervene bez ni; bez hlidace (vychozi beh) nic.
        [Test]
        public void BiasKompasu_HodnotaAAlarmVHlavicce()
        {
            string klid = new WebStatus { CompassBiasSource = () => KompasSBiasem(true, 3.2, 5) }.ToJson(running: true);
            string alarm = new WebStatus { CompassBiasSource = () => KompasSBiasem(true, 23.4, 25) }.ToJson(running: true);
            string bezPojistky = new WebStatus { CompassBiasSource = () => KompasSBiasem(false, 23.4, 25) }.ToJson(running: true);
            string nic = new WebStatus { CompassBiasSource = () => null }.ToJson(running: true);
            string vadny = new WebStatus { CompassBiasSource = () => throw new InvalidOperationException("test") }.ToJson(running: true);

            Assert.Multiple(() =>
            {
                Assert.That(klid, Does.Contain("\"compassBias\":3.2"));
                Assert.That(klid, Does.Contain("\"compassBiasStd\":1.2"));
                Assert.That(klid, Does.Not.Contain("compassAlarm"));
                Assert.That(alarm, Does.Contain("\"compassAlarm\":\"BIAS KOMPASU +23.4° (σ 1.2°), alarm 15 s — kompas vyřazen z fúze"));
                Assert.That(alarm, Does.Not.Contain("compassAlarmNoDrop"));
                Assert.That(alarm, Does.Contain("\"compassDropped\":"));
                Assert.That(bezPojistky, Does.Contain("pojistka vypnutá"));
                Assert.That(bezPojistky, Does.Contain("\"compassAlarmNoDrop\":true"));
                Assert.That(bezPojistky, Does.Not.Contain("compassDropped"));
                Assert.That(nic, Does.Not.Contain("compassBias"));
                Assert.That(vadny, Does.Not.Contain("compassBias"), "vadny zdroj nesmi shodit stranku");
            });
            string html = new WebStatus().ToHtml();
            Assert.That(html, Does.Contain("h.compassAlarm"));
            Assert.That(html, Does.Contain("compassBias:'bias kompasu"));
        }

        /// <summary>
        /// Prokluz kol v hlavicce (lok-fuze-rucni-otoceni): probihajici oranzove, nedavno skonceny
        /// jako informace - epizoda trva 1-2 s a obsluha by ji jinak minula. Text sklada hlidac.
        /// </summary>
        [Test]
        public void Prokluz_VHlavicce_ProbihajiciANedavny()
        {
            string trva = new WebStatus { SlipSource = () => Otaceni(3, 0) }.ToJson(running: true);
            string skoncil = new WebStatus { SlipSource = () => Otaceni(2, 3) }.ToJson(running: true);
            string nic = new WebStatus { SlipSource = () => Otaceni(0, 3) }.ToJson(running: true);
            string vadny = new WebStatus { SlipSource = () => throw new InvalidOperationException("test") }.ToJson(running: true);

            Assert.Multiple(() =>
            {
                Assert.That(trva, Does.Contain("\"slip\":\"PROKLUZ kol"));
                Assert.That(trva, Does.Contain("kola stojí, robot se otáčí"));
                Assert.That(trva, Does.Not.Contain("slipRecent"));
                Assert.That(skoncil, Does.Contain("\"slip\":\"prokluz kol před"));
                Assert.That(skoncil, Does.Contain("\"slipRecent\":true"));
                Assert.That(nic, Does.Not.Contain("\"slip\""));
                Assert.That(vadny, Does.Not.Contain("\"slip\""), "vadny zdroj nesmi shodit stranku");
            });
            string html = new WebStatus().ToHtml();
            Assert.That(html, Does.Contain("h.slip"));
        }

        /// <summary>
        /// Odstup z planu bez drahy (AlreadyAtGoal) je double.MaxValue - v tabulce by z nej bylo
        /// 309mistne cislo. Neukazuje se.
        /// </summary>
        [Test]
        public void OdstupBezDrahy_SeNeukazuje()
        {
            var st = new WebStatus();
            st.Post(new LocalPlanMsg
            {
                Status = (int)ARBot.Common.Occupancy.LocalPlanStatus.AlreadyAtGoal, MinClearanceM = double.MaxValue,
                LengthM = 0, TimeStamp = ARBot.Common.Common.TimeBase.Now,
            });
            string json = st.ToJson(running: true);
            Assert.That(json, Does.Not.Contain("\"clearance\""));
            Assert.That(json, Does.Contain("\"planLength\":0"));
        }

        [Test]
        public void Bms_ProcentaProudClankyVTabulce()
        {
            var bat = BaterieBms(64);
            string json = new WebStatus { BatterySource = () => bat }.ToJson(running: true);

            Assert.Multiple(() =>
            {
                Assert.That(json, Does.Contain("\"battery\":13.21"));
                Assert.That(json, Does.Contain("\"batterySoc\":64"));
                Assert.That(json, Does.Contain("\"batteryCurrent\":-4.3"));
                Assert.That(json, Does.Contain("\"batteryCells\":\"3.280–3.310 V (Δ 30 mV)\""));
                Assert.That(json, Does.Contain("\"batteryTemp\":24.5"));
                Assert.That(json, Does.Contain("\"batteryAh\":\"9.6 / 15.0 Ah, 12 cyklů\""));
                Assert.That(json, Does.Not.Contain("batteryLow"));
                Assert.That(json, Does.Not.Contain("bmsProtection"));
            });
        }

        [Test]
        public void Bms_PodPrahem_HlavickaVProcentech()
        {
            var bat = BaterieBms(15);
            string json = new WebStatus { BatterySource = () => bat }.ToJson(running: true);
            Assert.That(json, Does.Contain("\"batteryLow\":\"15 % (práh 20 %)\""));
        }

        [Test]
        public void Bms_Ochrana_VHlavicce()
        {
            var bat = BaterieBms(50, ARBot.Common.Devices.BmsProtection.ChargeUndertemp);
            string json = new WebStatus { BatterySource = () => bat }.ToJson(running: true);
            Assert.That(json, Does.Contain("\"bmsProtection\":\"mráz při nabíjení\""));
        }

        [Test]
        public void Baterie_NapetiVTabulce_BezVarovaniNadPrahem()
        {
            var bat = Baterie(12.4);
            var st = new WebStatus { BatterySource = () => bat };
            string json = st.ToJson(running: true);

            Assert.That(json, Does.Contain("\"battery\":12.40"));
            Assert.That(json, Does.Not.Contain("batteryLow"));
        }

        [Test]
        public void Baterie_PodPrahem_CervenyRadekVHlavicce()
        {
            var bat = Baterie(11.2);
            var st = new WebStatus { BatterySource = () => bat };
            string json = st.ToJson(running: true);

            Assert.That(json, Does.Contain("\"battery\":11.20"));
            Assert.That(json, Does.Contain("\"batteryLow\":\"11.2 V (práh 11.6 V)\""));
        }

        [Test]
        public void Baterie_BezMereni_NicNevypise_AVadnyZdrojStrankuNeshodi()
        {
            var prazdny = new ARBot.Common.Diagnostics.BatteryMonitor(11.6, report: _ => { });
            var st = new WebStatus { BatterySource = () => prazdny };
            Assert.That(st.ToJson(running: true), Does.Not.Contain("battery"),
                        "neznamo se nesmi ukazat jako 0 V ani varovat");

            var vadny = new WebStatus { BatterySource = () => throw new InvalidOperationException("test") };
            Assert.That(vadny.ToJson(running: true), Does.Not.Contain("battery"));
        }

        /// <summary>
        /// Hlavicka musi rict, <b>ktera binarka bezi</b> a jak dlouho — na zarizeni se nasazuje casto
        /// a bez toho nejde poznat, jestli na Pi bezi to, co jsem pred chvili nahral, nebo predchozi
        /// verze (a jestli se proces mezitim nerestartoval).
        /// </summary>
        [Test]
        public void Hlavicka_NeseVerziDobuBehuASystemovyCas()
        {
            string json = new WebStatus().ToJson(running: true);

            Assert.Multiple(() =>
            {
                Assert.That(json, Does.Contain("\"head\":{"));
                Assert.That(json, Does.Contain("\"version\":"));
                Assert.That(json, Does.Contain("\"uptime\":"));
                Assert.That(json, Does.Contain("\"now\":"));
            });
        }

        /// <summary>
        /// Bez bezici mise se hlasi prazdne jmeno (stranka pak napise „mise: žádná") — a hlavne to
        /// nesmi spadnout: <c>ARBotRuntime</c> v testech vubec neexistuje a cteni jeho
        /// <c>Current</c> by ho zalozilo i s inicializaci hardwaru.
        /// </summary>
        [Test]
        public void BezMise_JeJmenoPrazdneANesahaSeNaRuntime()
        {
            string json = new WebStatus().ToJson(running: false);

            Assert.Multiple(() =>
            {
                Assert.That(json, Does.Contain("\"mission\":\"\""));
                Assert.That(json, Does.Not.Contain("\"waiting\""), "neni mise, neni na co cekat");
                Assert.That(ARBot.Robot.ARBotRuntime.HasCurrent, Is.False, "hlavicka nesmi runtime zalozit");
            });
        }

        /// <summary>
        /// Doba behu roste a jde z <see cref="ARBot.Common.Common.TimeBase"/> — tedy z monotonni
        /// zakladny, kterou meri cela aplikace, ne ze systemovych hodin.
        /// </summary>
        [Test]
        public void DobaBehu_Roste()
        {
            var status = new WebStatus();
            double prvni = Uptime(status.ToJson(true));

            System.Threading.Thread.Sleep(30);

            Assert.That(Uptime(status.ToJson(true)), Is.GreaterThan(prvni));
        }

        /// <summary>Vytahne <c>uptime</c> z JSON bez parseru - staci na jedno cislo.</summary>
        private static double Uptime(string json)
        {
            const string klic = "\"uptime\":";
            int i = json.IndexOf(klic, StringComparison.Ordinal);
            Assert.That(i, Is.GreaterThanOrEqualTo(0), "hlavicka nema uptime");
            int od = i + klic.Length;
            int po = od;
            while (po < json.Length && (char.IsDigit(json[po]) || json[po] == '.' || json[po] == '-')) po++;
            return double.Parse(json.Substring(od, po - od), System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Faze mise uz v tabulce NENI jako cislo — presla do hlavicky jako text. Cislo fáze
        /// obsluze nic nerika a dve mista se stejnym udajem se rozejdou.
        /// </summary>
        [Test]
        public void FazeMise_NeniVTabulceJakoCislo()
        {
            var status = new WebStatus();
            status.Post(new ARBot.Common.Logs.MissionMsg { Phase = 3, ElapsedSec = 12 });

            string json = status.ToJson(running: true);

            Assert.That(json, Does.Not.Contain("\"missionPhase\""));
        }

        [Test]
        public void NeznamaZpravaSeIgnoruje()
        {
            var status = new WebStatus();

            Assert.DoesNotThrow(() =>
            {
                status.Post(null);
                status.Post(new Info("cokoliv"));
            });
        }

        // ---------------- Zony, ktere maji byt dosazeny ----------------
        // Pri dohledu nad zavodem je z pudorysu potreba poznat, kam robot MUSI dojet. Kresleni
        // testuje PlanViewRendererTests; tady se hlida VYBER zon a prevod LLA -> lokalni ENU.

        /// <summary>Pocatek lokalni roviny pro prevody v testech (Praha).</summary>
        private static ARBot.Common.Coordinates.GeoReference Pocatek()
            => new ARBot.Common.Coordinates.GeoReference(
                   new ARBot.Common.Coordinates.LLA(Rad(50.0), Rad(14.5)));

        private static double Rad(double deg) => deg * System.Math.PI / 180.0;

        /// <summary>
        /// Bez pocatku lokalni roviny (beh bez mapy) zony nevzniknou — mista mise jsou v LLA
        /// a nebylo by je kam prevest. Tise, ne vyjimkou: beh bez mapy je legalni.
        /// </summary>
        [Test]
        public void BezPocatkuRoviny_ZadneZony()
        {
            var status = new WebStatus();
            status.Post(new TrackMsg
            {
                PointIndex = 0, PointCount = 1,
                AllLatitudes = new[] { Rad(50.0) }, AllLongitudes = new[] { Rad(14.5) },
            });

            Assert.That(status.Zones(null), Is.Null);
        }

        /// <summary>
        /// Mise Track dodá <b>cely seznam</b> mist a prave jedno z nich je aktivni — to, na ktere
        /// se jede. Bez toho by se z obrazku nepoznalo, ktery bod robot resi ted.
        /// </summary>
        [Test]
        public void MiseTrack_DaVsechnaMistaAJednoAktivni()
        {
            var status = new WebStatus();
            status.Post(new TrackMsg
            {
                PointIndex = 1, PointCount = 3,
                AllLatitudes = new[] { Rad(50.0000), Rad(50.0005), Rad(50.0010) },
                AllLongitudes = new[] { Rad(14.5), Rad(14.5), Rad(14.5) },
            });

            var zony = status.Zones(Pocatek());

            Assert.That(zony, Is.Not.Null.And.Length.EqualTo(3));
            Assert.Multiple(() =>
            {
                Assert.That(zony[0].Active, Is.False);
                Assert.That(zony[1].Active, Is.True, "aktivni je misto s indexem PointIndex");
                Assert.That(zony[2].Active, Is.False);
                // Prvni misto je presne v pocatku roviny, druhe ~55 m severne (0,0005 stupne sirky).
                Assert.That(zony[0].Y, Is.EqualTo(0).Within(0.5));
                Assert.That(zony[1].Y, Is.EqualTo(55.6).Within(2.0));
            });
        }

        /// <summary>
        /// ⚠️ <b>Zona se kresli na PRICHYCENEM miste, ne na surove souradnici ze souboru.</b>
        /// Robot jede na prumet na sit a proti nemu se meri dojezd, takze zona u surove
        /// souradnice ukazuje jinam, nez kam se jede — na pudorysu to vypadalo, ze se
        /// neprichycuje vubec (nalez autora 13. 9. 2026, snimek nahledu).
        /// </summary>
        [Test]
        public void ZonaSeKresliNaPrichycenemMiste()
        {
            var status = new WebStatus();
            status.Post(new TrackMsg
            {
                PointIndex = 0, PointCount = 1,
                AllLatitudes = new[] { Rad(50.0000) },        // co zadal clovek
                AllLongitudes = new[] { Rad(14.5) },
                SnappedLatitudes = new[] { Rad(50.0005) },    // kam robot opravdu jede
                SnappedLongitudes = new[] { Rad(14.5) },
            });

            var zony = status.Zones(Pocatek());

            Assert.That(zony, Is.Not.Null.And.Length.EqualTo(1));
            // Prichycene misto je ~55 m severne od surove souradnice.
            Assert.That(zony[0].Y, Is.EqualTo(55.6).Within(2.0),
                        "zona ma byt na prichycenem miste, ne na surovem bode ze souboru");
        }

        /// <summary>
        /// Starsi zaznam (<c>TrackMsg</c> verze 2) prichycena mista nenese — zona se pak kresli
        /// ze surovych, protoze poloha je porad pravdiva. Zmizet nesmi.
        /// </summary>
        [Test]
        public void BezPrichycenychMist_SeKresliSurova()
        {
            var status = new WebStatus();
            status.Post(new TrackMsg
            {
                PointIndex = 0, PointCount = 1,
                AllLatitudes = new[] { Rad(50.0005) },
                AllLongitudes = new[] { Rad(14.5) },
                SnappedLatitudes = new double[0],
                SnappedLongitudes = new double[0],
            });

            var zony = status.Zones(Pocatek());

            Assert.That(zony, Is.Not.Null.And.Length.EqualTo(1));
            Assert.That(zony[0].Y, Is.EqualTo(55.6).Within(2.0));
        }

        /// <summary>
        /// Polomer zony je <b>dojezdovy radius navigace</b> ze zpravy; dokud nedosla, bere se
        /// vychozi nastaveni navigatoru (opsana konstanta by se tise rozesla se skutecnosti).
        /// </summary>
        [Test]
        public void PolomerZony_JdeZeZpravyGlobalniNavigace()
        {
            var status = new WebStatus();
            status.Post(new TrackMsg
            {
                PointIndex = 0, PointCount = 1,
                AllLatitudes = new[] { Rad(50.0) }, AllLongitudes = new[] { Rad(14.5) },
            });

            Assert.That(status.Zones(Pocatek())[0].RadiusM,
                        Is.EqualTo(ARBot.Common.Maps.OsmNav.Navigation.NavigatorOptions
                                       .DefaultArrivalRadiusMeters).Within(1e-9),
                        "bez zpravy navigace se bere vychozi radius");

            status.Post(new GlobalNavMsg { HasGoal = true, GoalRadiusM = 7.5 });

            Assert.That(status.Zones(Pocatek())[0].RadiusM, Is.EqualTo(7.5).Within(1e-9),
                        "jakmile navigace radius hlasi, plati ten");
        }

        /// <summary>
        /// Mise Robotour dá tri mista; aktivni je to, kam se prave jede (podle faze automatu).
        /// </summary>
        [Test]
        public void MiseRobotour_DaDepoNakladkuAVykladku()
        {
            var status = new WebStatus();
            status.Post(new MissionMsg
            {
                Phase = (int)ARBot.Common.Missions.RobotourPhase.DrivingToDrop,
                HasDepot = true, DepotLatDeg = 50.0, DepotLonDeg = 14.5,
                HasPickup = true, PickupLatDeg = 50.0005, PickupLonDeg = 14.5,
                HasDrop = true, DropLatDeg = 50.0010, DropLonDeg = 14.5,
            });

            var zony = status.Zones(Pocatek());

            Assert.That(zony, Is.Not.Null.And.Length.EqualTo(3));
            Assert.Multiple(() =>
            {
                Assert.That(zony[0].Label, Is.EqualTo("depo"));
                Assert.That(zony[1].Label, Is.EqualTo("nakladka"));
                Assert.That(zony[2].Label, Is.EqualTo("vykladka"));
                Assert.That(zony[2].Active, Is.True, "jede se na vykladku");
                Assert.That(zony[0].Active, Is.False);
            });
        }

        /// <summary>
        /// Bez mise se kresli <b>cil globalni navigace</b> (<c>goal=</c> z prikazove radky, FreeRun).
        /// A naopak: kdyz mise mista ma, cil navigace uz se NEPRIDAVA — je to totiz tyz bod
        /// <b>prichyceny na sit</b>, takze by vedle sebe vysly dve kruznice par metru od sebe.
        /// </summary>
        [Test]
        public void BezMise_SeKresliCilGlobalniNavigace()
        {
            var status = new WebStatus();
            status.Post(new GlobalNavMsg
            {
                HasGoal = true, GoalLatDeg = 50.0005, GoalLonDeg = 14.5, GoalRadiusM = 3,
            });

            var zony = status.Zones(Pocatek());
            Assert.That(zony, Is.Not.Null.And.Length.EqualTo(1));
            Assert.That(zony[0].Label, Is.EqualTo("cil"));

            status.Post(new TrackMsg
            {
                PointIndex = 0, PointCount = 1,
                AllLatitudes = new[] { Rad(50.0006) }, AllLongitudes = new[] { Rad(14.5) },
            });

            Assert.That(status.Zones(Pocatek()), Has.Length.EqualTo(1),
                        "mista mise a cil navigace se nescitaji");
            Assert.That(status.Zones(Pocatek())[0].Label, Is.EqualTo("1"),
                        "prednost ma to, co zadal clovek, ne prichyceny prumet na sit");
        }
    }
}

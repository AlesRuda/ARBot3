using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ARBot.Common;
using ARBot.Common.Common;
using ARBot.Common.Coordinates;
using ARBot.Common.Vision;

namespace ARBot.Common.Tests.Vision;

/// <summary>
/// Projekce kamery, jejiz obraz driver otaci o 180° (leva D435, <c>Swap</c>), tedy
/// <see cref="SwapProjection"/> a parametr <c>swapproj=fixed</c>. Tema registru
/// <c>vid-leva-kamera-hlavni-bod</c>.
///
/// <para>Test se znamou odpovedi: surova kamera s kalibraci jako leva D435 v zaznamech (hlavni bod
/// mimo stred, extrinsiky barva–hloubka s posunem 15 mm a rotaci ~0,8°) hledi na rovnou zem; hloubka
/// i pixely hrany se vyrenderuji v surovem ramci a pak se otoci stejne jako v driveru (obracene
/// poradi pixelu). Opravena projekce musi z ulozenych pixelu vratit spravne body, puvodni projekce
/// (replika vetve driveru <c>swapproj=legacy</c>) je o stupne vedle. To druhe jen dokumentuje
/// vadu, kvuli ktere oprava vznikla (prehrani 24. 11. 2026, doc/traversability-grid.md).</para>
/// </summary>
public class SwapProjectionTests
{
    private static readonly Matrix4x4 S = Matrix4x4.CreateScale(-1, -1, 1);

    // Surova kalibrace leve D435 ze zaznamu (records/test/20260925-144658.rec, CameraFrame v6).
    private static Intrinsics DepthRaw() => new Intrinsics
    {
        Width = 480, Height = 270, PPx = 237.497f, PPy = 135.468f, Fx = 241.552f, Fy = 241.552f,
        Model = Intrinsics.Distortion.None, Coeffs = new float[5],
    };

    private static Intrinsics ColorRaw() => new Intrinsics
    {
        Width = 640, Height = 480, PPx = 318.284f, PPy = 250.355f, Fx = 614.364f, Fy = 614.504f,
        Model = Intrinsics.Distortion.None, Coeffs = new float[5],
    };

    private static float Rad(double deg) => (float)(deg * Math.PI / 180.0);

    // Barva -> hloubka: rotace (−0,317°, −0,074°, −0,793°) a posun (−14,89; +0,02; −0,19) mm jako v zaznamu.
    private static Matrix4x4 ColorToDepthRaw()
        => Matrix4x4.CreateRotationX(Rad(-0.317)) * Matrix4x4.CreateRotationY(Rad(-0.074))
           * Matrix4x4.CreateRotationZ(Rad(-0.793)) * Matrix4x4.CreateTranslation(-0.014887f, 0.000016f, -0.000188f);

    private static Matrix4x4 DepthToColorRaw()
    {
        Matrix4x4.Invert(ColorToDepthRaw(), out var inv);
        return inv;
    }

    // Montaz otoceneho (spravne postaveneho) ramce kamery v robotu - kopie Profile.LeftCameraTransform z doby pred 25. 12. 2026,
    // aby test nezavisel na pozdejsim premereni montaze.
    private static Matrix4x4 Mount()
        => Conversions.CameraToWorldTransform(Conversions.Deg2Rad(29.0), Conversions.Deg2Rad(-20.2),
                                              Conversions.Deg2Rad(0.9), new Vector3(0.0155f, 0.1f, 0.522f));

    // Replika puvodni vetve D435Camera.CreateProjector (swapproj=legacy, Swap = true).
    private static CameraProjection LegacyDepth()
    {
        var i1 = DepthRaw();
        var ii = i1.Inverse();   // model None: tentyz objekt
        i1.PPx = i1.Width - i1.PPx;
        i1.PPy = i1.Height - i1.PPy;
        ii.PPx = ii.Width - ii.PPx;   // druhe prevraceni tehoz objektu - zrusi prvni
        ii.PPy = ii.Height - ii.PPy;
        var proj = new CameraProjection(i1, ii, Matrix4x4.Identity, Matrix4x4.Identity);
        proj.SetColorAlignment(ColorRaw(), ColorToDepthRaw(), DepthToColorRaw());
        return proj;
    }

    private static CameraProjection FixedDepth()
        => SwapProjection.CreateDepth(ColorRaw(), DepthRaw(), ColorToDepthRaw(), DepthToColorRaw());

    // Prepocet hran jako v CameraFrameProcessor.ProjectPathEdges - z popisu projekce.
    private static ColorPixelTo3D EdgeProjector(CameraProjection proj)
    {
        var info = proj.Info;
        return new ColorPixelTo3D(info.ColorIntrinsics, info.Intrinsics, proj, info.ColorToDepth, info.DepthToColor);
    }

    // Prusecik paprsku s rovinou zeme z = 0 v ramci robotu; null = paprsek zemi netrefi.
    private static Vector3? Ground(Vector3 origin, Vector3 dir)
    {
        if (dir.Z > -1e-6f) return null;
        float t = -origin.Z / dir.Z;
        return origin + t * dir;
    }

    // Bod zeme videny ULOZENYM hloubkovym pixelem a jeho hloubka [m] v ramci kamery. Ulozeny pixel
    // (u', v') je surovy (W−1−u', H−1−v'), surovy ramec se do otoceneho prevadi S.
    private static (Vector3 P, float Z)? DepthTruth(int us, int vs, Matrix4x4 mount)
    {
        var k = DepthRaw();
        int u = k.Width - 1 - us, v = k.Height - 1 - vs;
        var r = new Vector3((u - k.PPx) / k.Fx, (v - k.PPy) / k.Fy, 1);
        var dir = Vector3.TransformNormal(Vector3.TransformNormal(r, S), mount);
        var g = Ground(mount.Translation, dir);
        if (g == null) return null;
        float t = (g.Value - mount.Translation).Length() / dir.Length();   // r.Z = 1, takze t je hloubka
        return (g.Value, t);
    }

    // Hloubkovy obraz rovne zeme, jak ho ulozi driver (obracene poradi pixelu) [mm].
    private static Image<Gray16> DepthImage(Matrix4x4 mount)
    {
        var k = DepthRaw();
        var img = new Image<Gray16>(k.Width, k.Height);
        for (int vs = 0; vs < k.Height; vs++)
            for (int us = 0; us < k.Width; us++)
            {
                var tr = DepthTruth(us, vs, mount);
                if (tr == null || tr.Value.Z < 0.3f || tr.Value.Z > 10f) continue;
                img[us, vs].Value = (int)Math.Round(tr.Value.Z * 1000);
            }
        return img;
    }

    // Bod zeme videny SUROVYM barevnym pixelem (u, v) - pres extrinsiku do hloubkoveho ramce.
    private static Vector3? ColorGround(double u, double v, Matrix4x4 mount)
    {
        var k = ColorRaw();
        var c2d = ColorToDepthRaw();
        var c = new Vector3((float)((u - k.PPx) / k.Fx), (float)((v - k.PPy) / k.Fy), 1);
        var dir = Vector3.TransformNormal(Vector3.TransformNormal(Vector3.TransformNormal(c, c2d), S), mount);
        var origin = Vector3.Transform(Vector3.Transform(c2d.Translation, S), mount);
        return Ground(origin, dir);
    }

    // Pixely hrany y = d0 + x·tan(φ) na zemi v ULOZENEM barevnem obraze (radek po radku, jako PathEdges).
    private static List<(int X, int Y)> EdgePixels(double d0, double phi, Matrix4x4 mount)
    {
        var k = ColorRaw();
        double tph = Math.Tan(phi);
        var pix = new List<(int, int)>();
        for (int v = 0; v < k.Height; v++)
        {
            double? F(double u)
            {
                var g = ColorGround(u, v, mount);
                if (g == null || g.Value.X < 0.5f || g.Value.X > 7.5f) return null;
                return g.Value.Y - (d0 + g.Value.X * tph);
            }
            double a = 0, b = k.Width - 1;
            double? fa = F(a), fb = F(b);
            if (fa == null || fb == null || Math.Sign(fa.Value) == Math.Sign(fb.Value)) continue;
            for (int it = 0; it < 50; it++)
            {
                double m = 0.5 * (a + b);
                double? fm = F(m);
                if (fm == null) break;
                if (Math.Sign(fm.Value) == Math.Sign(fa.Value)) { a = m; fa = fm; } else b = m;
            }
            double uu = 0.5 * (a + b);
            pix.Add(((int)Math.Round(k.Width - 1 - uu), k.Height - 1 - v));
        }
        return pix;
    }

    // Primka nejmensich ctvercu y = a + b·x pres body hrany s x v [1; 6] m.
    private static (double Phi, double D, int N) FitEdge(ColorPixelTo3D proj, List<(int X, int Y)> pix, Image<Gray16> depth)
    {
        var pts = new List<(double x, double y)>();
        foreach (var (u, v) in pix)
        {
            var q = proj.ToRobot(u, v, depth);
            if (q.A == 0 || q.X < 1 || q.X > 6) continue;
            pts.Add((q.X, q.Y));
        }
        if (pts.Count < 5) return (double.NaN, double.NaN, pts.Count);
        double mx = pts.Average(p => p.x), my = pts.Average(p => p.y);
        double sxx = pts.Sum(p => (p.x - mx) * (p.x - mx)), sxy = pts.Sum(p => (p.x - mx) * (p.y - my));
        double b = sxy / sxx, a = my - b * mx;
        return (Math.Atan(b), a, pts.Count);
    }

    [Test]
    public void RotateIntrinsics_HlavniBodWMinus1MinusPP_VstupBezeZmeny()
    {
        var raw = ColorRaw();
        var r = SwapProjection.RotateIntrinsics(raw);

        Assert.Multiple(() =>
        {
            Assert.That(r.PPx, Is.EqualTo(639 - 318.284f).Within(1e-4));
            Assert.That(r.PPy, Is.EqualTo(479 - 250.355f).Within(1e-4));
            Assert.That(r.Fx, Is.EqualTo(raw.Fx));
            Assert.That(r.Fy, Is.EqualTo(raw.Fy));
            Assert.That(r.Width, Is.EqualTo(640));
            Assert.That(r.Height, Is.EqualTo(480));
            Assert.That(raw.PPx, Is.EqualTo(318.284f), "vstup se nesmi zmenit");
            Assert.That(ReferenceEquals(r.Coeffs, raw.Coeffs), Is.False, "koeficienty se kopiruji");
        });
    }

    [Test]
    public void RotateExtrinsics_JeTotezCoOtocitBodPredAPo()
    {
        var m = ColorToDepthRaw();
        var r = SwapProjection.RotateExtrinsics(m);
        var p = new Vector3(0.3f, -0.7f, 2.5f);

        // Bod v otocenem ramci: S·p. Spravna extrinsika v otocenem ramci da S·(M·p).
        var expected = Vector3.Transform(Vector3.Transform(p, m), S);
        var got = Vector3.Transform(Vector3.Transform(p, S), r);

        Assert.That((got - expected).Length(), Is.LessThan(1e-6f));
        Assert.That(r.Translation.X, Is.EqualTo(-m.Translation.X).Within(1e-7), "posun v X meni znamenko");
        Assert.That(r.Translation.Z, Is.EqualTo(m.Translation.Z).Within(1e-7), "posun v Z zustava");
    }

    [Test]
    public void Zkresleni_PromitnutiOtocenehoBoduDaOtocenyPixel()
    {
        // Model s tangencialni slozkou: bez otoceni znamenka p1, p2 by vysel pixel vedle.
        var raw = new Intrinsics
        {
            Width = 640, Height = 480, PPx = 318.3f, PPy = 250.4f, Fx = 614f, Fy = 614f,
            Model = Intrinsics.Distortion.ModifiedBrownConrady,
            Coeffs = new[] { 0.12f, -0.05f, 0.004f, -0.003f, 0.01f },
        };
        var rawProj = new CameraProjection(raw, raw.Inverse(), Matrix4x4.Identity, Matrix4x4.Identity);
        var rot = SwapProjection.RotateIntrinsics(raw);
        var rotProj = new CameraProjection(rot, rot.Inverse(), Matrix4x4.Identity, Matrix4x4.Identity);

        foreach (var p in new[] { new Vector3(0.4f, -0.3f, 2f), new Vector3(-0.6f, 0.25f, 1.5f), new Vector3(0.1f, 0.5f, 3f) })
        {
            var a = rawProj.Camera3DToCamera2D(p);
            var b = rotProj.Camera3DToCamera2D(Vector3.Transform(p, S));
            if (a is not Point2D pa || b is not Point2D pb)
            {
                Assert.Fail($"bod {p} ma byt v obraze");
                return;
            }
            Assert.That(pb.X, Is.EqualTo(639 - pa.X).Within(1e-3), $"x pro {p}");
            Assert.That(pb.Y, Is.EqualTo(479 - pa.Y).Within(1e-3), $"y pro {p}");
        }
    }

    [Test]
    public void Hloubka_OpravenaProjekceVratiBodyZeme_PuvodniJeVedle()
    {
        var mount = Mount();
        var opravena = FixedDepth();
        opravena.SetOrientation(mount);
        var puvodni = LegacyDepth();
        puvodni.SetOrientation(mount);
        var zeZaznamu = opravena.Info.CreateProjection();   // jak ji postavi prehravani ze zaznamu

        double maxOpravena = 0, maxPuvodni = 0, maxZaznam = 0;
        int n = 0;
        for (int vs = 0; vs < 270; vs += 9)
            for (int us = 0; us < 480; us += 12)
            {
                var tr = DepthTruth(us, vs, mount);
                if (tr == null || tr.Value.Z < 0.6f || tr.Value.Z > 6f) continue;
                n++;
                Vector3 Bod(CameraProjection p) => Vector3.Transform(p.Camera2DToCamera3D(us, vs, tr.Value.Z), p.Transformation);
                maxOpravena = Math.Max(maxOpravena, (Bod(opravena) - tr.Value.P).Length());
                maxPuvodni = Math.Max(maxPuvodni, (Bod(puvodni) - tr.Value.P).Length());
                maxZaznam = Math.Max(maxZaznam, (Bod(zeZaznamu) - Bod(opravena)).Length());
            }

        Assert.That(n, Is.GreaterThan(100), "zem musi byt v zaberu");
        Assert.Multiple(() =>
        {
            Assert.That(maxOpravena, Is.LessThan(1e-3), "opravena projekce: bod zeme presne");
            Assert.That(maxZaznam, Is.LessThan(1e-6), "popis projekce (zaznam) nese opravene hodnoty");
            Assert.That(maxPuvodni, Is.GreaterThan(0.02), "puvodni projekce je vedle (dokumentuje vadu)");
        });
    }

    [Test]
    public void HranaCesty_OpravenaProjekceVratiPrimku_PuvodniJeOStupneVedle()
    {
        var mount = Mount();
        var depth = DepthImage(mount);
        var opravena = FixedDepth();
        opravena.SetOrientation(mount);
        var puvodni = LegacyDepth();
        puvodni.SetOrientation(mount);
        var pOpravena = EdgeProjector(opravena);
        var pPuvodni = EdgeProjector(puvodni);

        double maxPuvodniPhi = 0;
        foreach (double phiDeg in new[] { 0.0, 4.0 })
            foreach (double d0 in new[] { 1.0, 2.0, 3.0 })
            {
                double phi = phiDeg * Math.PI / 180;
                var pix = EdgePixels(d0, phi, mount);
                var o = FitEdge(pOpravena, pix, depth);
                var p = FitEdge(pPuvodni, pix, depth);
                string co = $"d0 {d0} m, phi {phiDeg}°";

                Assert.That(o.N, Is.GreaterThan(20), co + ": hrana musi byt v zaberu");
                Assert.That((o.Phi - phi) * 180 / Math.PI, Is.EqualTo(0).Within(0.3), co + ": smer s opravou");
                Assert.That((o.D - d0) * Math.Cos(phi), Is.EqualTo(0).Within(0.02), co + ": odstup s opravou");
                if (p.N >= 5) maxPuvodniPhi = Math.Max(maxPuvodniPhi, Math.Abs(p.Phi - phi) * 180 / Math.PI);
            }

        // Prehrani 24. 11. 2026 dalo na tehle geometrii +1,1 az +5,6° (scratch nastroj, stejny model).
        Assert.That(maxPuvodniPhi, Is.GreaterThan(1.0), "puvodni projekce stoci hranu o stupne (dokumentuje vadu)");
    }

    [Test]
    public void BarevnaProjekce_BodZemePadneNaUlozenyPixel()
    {
        var mount = Mount();
        var proj = SwapProjection.CreateColor(ColorRaw(), ColorToDepthRaw(), DepthToColorRaw());
        proj.SetOrientation(mount);
        var k = ColorRaw();
        Matrix4x4.Invert(mount, out var invMount);

        int n = 0;
        foreach (var (x, y) in new[] { (2.0f, 1.0f), (3.0f, 1.5f), (2.5f, 0.6f), (4.0f, 2.5f), (1.5f, 0.9f) })
        {
            // Pravda: zem -> otoceny ramec hloubky -> surovy (S) -> surova barva -> surovy pixel -> ulozeny.
            var pRaw = Vector3.Transform(Vector3.Transform(new Vector3(x, y, 0), invMount), S);
            var pc = Vector3.Transform(pRaw, DepthToColorRaw());
            double u = pc.X / pc.Z * k.Fx + k.PPx, v = pc.Y / pc.Z * k.Fy + k.PPy;
            double us = k.Width - 1 - u, vs = k.Height - 1 - v;
            if (us < 0 || us >= k.Width || vs < 0 || vs >= k.Height) continue;

            float xc = 0, yc = 0;
            Assert.That(proj.Transform(x, y, ref xc, ref yc), Is.True, $"({x}, {y}) ma byt v obraze");
            Assert.That(xc, Is.EqualTo(us).Within(0.01), $"x pixelu pro ({x}, {y})");
            Assert.That(yc, Is.EqualTo(vs).Within(0.01), $"y pixelu pro ({x}, {y})");
            n++;
        }
        Assert.That(n, Is.GreaterThanOrEqualTo(3), "body musi byt v zaberu");
    }
}

using System;
using System.Collections.Generic;
using ARBot.Common.Vision.Detection;

namespace ARBot.Common.Tests.Vision;

/// <summary>
/// Predzpracovani a dekodovani detektoru YOLOX bez modelu (tema <c>vid-detekce-objektu</c>): letterbox
/// (kanaly B, G, R, vypln 114, obraz vlevo nahore), poradi kotev po krocich 8/16/32, prepocet stredu
/// a rozmeru z mrizky zpet do pixelu snimku, prah skore a potlaceni prekryvu po tridach. Kontrakt je
/// z referencniho <c>demo/ONNXRuntime/onnx_inference.py</c>; chyba v nem se na realnem modelu
/// neprojevi vyjimkou, ale posunutymi nebo chybejicimi obdelniky.
/// </summary>
public class YoloxDecoderTests
{
    [Test]
    public void PocetKotev_odpovidaKrokum()
    {
        Assert.That(YoloxDecoder.AnchorCount(640, 640), Is.EqualTo(8400));
        Assert.That(YoloxDecoder.AnchorCount(416, 416), Is.EqualTo(3549));
    }

    [Test]
    public void Letterbox_kopirujeBgrDoRovinAVyplniZbytek()
    {
        // Snimek 4x2, vstup 4x4: pomer 1, dva spodni radky jsou vypln.
        var src = new byte[4 * 2 * 4];
        for (int i = 0; i < 8; i++)
        {
            src[4 * i] = (byte)(10 + i);      // B
            src[4 * i + 1] = (byte)(100 + i); // G
            src[4 * i + 2] = (byte)(200 + i); // R
        }
        var dst = new float[3 * 16];

        double r = YoloxDecoder.FillInput(src, 4, 2, dst, 4, 4);

        Assert.That(r, Is.EqualTo(1.0));
        int plane = 16;
        Assert.That(dst[0], Is.EqualTo(10f), "prvni rovina je B");
        Assert.That(dst[plane], Is.EqualTo(100f), "druha rovina je G");
        Assert.That(dst[2 * plane], Is.EqualTo(200f), "treti rovina je R");
        Assert.That(dst[4 + 3], Is.EqualTo(17f), "pixel (3,1) v rovine B");
        for (int c = 0; c < 3; c++)
            for (int i = 8; i < 16; i++)
                Assert.That(dst[c * plane + i], Is.EqualTo(YoloxDecoder.PadValue), "radky pod obrazem jsou vypln");
    }

    [Test]
    public void Letterbox_zmenseniZachovaStejnorodouBarvu()
    {
        // Snimek 8x4 do vstupu 4x4: pomer 0,5, obraz 4x2 nahore, zbytek vypln.
        var src = new byte[8 * 4 * 4];
        for (int i = 0; i < 32; i++) { src[4 * i] = 50; src[4 * i + 1] = 60; src[4 * i + 2] = 70; }
        var dst = new float[3 * 16];

        double r = YoloxDecoder.FillInput(src, 8, 4, dst, 4, 4);

        Assert.That(r, Is.EqualTo(0.5));
        for (int i = 0; i < 8; i++)
        {
            Assert.That(dst[i], Is.EqualTo(50f).Within(1e-4));
            Assert.That(dst[16 + i], Is.EqualTo(60f).Within(1e-4));
            Assert.That(dst[32 + i], Is.EqualTo(70f).Within(1e-4));
        }
        for (int i = 8; i < 16; i++) Assert.That(dst[i], Is.EqualTo(YoloxDecoder.PadValue));
    }

    /// <summary>Vystup pro vstup 64x64 a 3 tridy (84 kotev), vsude nulova objektovost.</summary>
    private static float[] PrazdnyVystup(out int anchors)
    {
        anchors = YoloxDecoder.AnchorCount(64, 64);
        return new float[anchors * 8];
    }

    private static void Nastav(float[] o, int anchor, float tx, float ty, float tw, float th, float obj, params float[] cls)
    {
        int b = anchor * 8;
        o[b] = tx; o[b + 1] = ty; o[b + 2] = tw; o[b + 3] = th; o[b + 4] = obj;
        for (int c = 0; c < cls.Length; c++) o[b + 5 + c] = cls[c];
    }

    [Test]
    public void Dekodovani_stredZMrizkyARozmerZExponenty()
    {
        var o = PrazdnyVystup(out int anchors);
        // Krok 16 zacina za 8x8 kotvami kroku 8; mapa 4x4, bunka gx=1, gy=2 -> 64 + 2*4 + 1.
        Nastav(o, 64 + 9, 0.5f, 0.5f, (float)Math.Log(2), 0f, 0.9f, 0.1f, 0.8f, 0.3f);
        var vysledek = new List<ObjectDetection>();

        // Snimek 128x128 zmenseny na vstup 64x64: pomer 0,5.
        YoloxDecoder.Decode(o, anchors, 3, 64, 64, 0.5, 128, 128, 0.3f, vysledek);

        Assert.That(vysledek, Has.Count.EqualTo(1));
        var d = vysledek[0];
        Assert.That(d.ClassId, Is.EqualTo(1), "trida s nejvyssi pravdepodobnosti");
        Assert.That(d.Score, Is.EqualTo(0.72f).Within(1e-5), "skore = obj * cls");
        // Stred (1,5*16; 2,5*16) = (24; 40), rozmer (32; 16), deleno pomerem 0,5.
        Assert.That(d.X1, Is.EqualTo(16f).Within(1e-3));
        Assert.That(d.Y1, Is.EqualTo(64f).Within(1e-3));
        Assert.That(d.X2, Is.EqualTo(80f).Within(1e-3));
        Assert.That(d.Y2, Is.EqualTo(96f).Within(1e-3));
    }

    [Test]
    public void Dekodovani_podPrahemNicNevrati()
    {
        var o = PrazdnyVystup(out int anchors);
        Nastav(o, 3, 0.5f, 0.5f, 0f, 0f, 0.5f, 0.5f, 0.1f, 0.1f);   // 0,25 < 0,3
        var vysledek = new List<ObjectDetection>();

        YoloxDecoder.Decode(o, anchors, 3, 64, 64, 1.0, 64, 64, 0.3f, vysledek);

        Assert.That(vysledek, Is.Empty);
    }

    [Test]
    public void Dekodovani_orizneObdelnikDoSnimku()
    {
        var o = PrazdnyVystup(out int anchors);
        // Krok 8, bunka (0,0): stred (4;4), rozmer exp(2)*8 ~ 59 px -> pres levy i horni okraj.
        Nastav(o, 0, 0.5f, 0.5f, 2f, 2f, 1f, 1f, 0f, 0f);
        var vysledek = new List<ObjectDetection>();

        YoloxDecoder.Decode(o, anchors, 3, 64, 64, 1.0, 64, 48, 0.3f, vysledek);

        Assert.That(vysledek, Has.Count.EqualTo(1));
        Assert.That(vysledek[0].X1, Is.EqualTo(0f));
        Assert.That(vysledek[0].Y1, Is.EqualTo(0f));
        Assert.That(vysledek[0].Y2, Is.LessThanOrEqualTo(48f));
    }

    [Test]
    public void Dekodovani_jinyPocetKotevJeChyba()
    {
        var o = new float[100 * 8];
        Assert.Throws<InvalidOperationException>(
            () => YoloxDecoder.Decode(o, 100, 3, 64, 64, 1.0, 64, 64, 0.3f, new List<ObjectDetection>()));
    }

    [Test]
    public void Nms_potlaciJenVRamciTridy()
    {
        var a = new ObjectDetection(0, 0.9f, 0, 0, 10, 10);
        var b = new ObjectDetection(0, 0.8f, 1, 0, 11, 10);    // IoU ~0,82 s a
        var c = new ObjectDetection(13, 0.7f, 1, 0, 11, 10);   // tyz obdelnik, jina trida
        var d = new ObjectDetection(0, 0.95f, 50, 50, 60, 60); // daleko

        var kept = YoloxDecoder.Nms(new[] { b, c, a, d }, 0.45f);

        Assert.That(kept, Has.Count.EqualTo(3));
        Assert.That(kept[0].Score, Is.EqualTo(0.95f), "serazeno podle skore");
        Assert.That(kept, Does.Contain(a));
        Assert.That(kept, Does.Contain(c));
        Assert.That(kept, Does.Not.Contain(b));
    }

    [Test]
    public void IoU_zakladniPripady()
    {
        var a = new ObjectDetection(0, 1f, 0, 0, 10, 10);
        Assert.That(a.IoU(a), Is.EqualTo(1f).Within(1e-6));
        Assert.That(a.IoU(new ObjectDetection(0, 1f, 20, 20, 30, 30)), Is.EqualTo(0f));
        // Polovicni prekryv: prunik 50, sjednoceni 150.
        Assert.That(a.IoU(new ObjectDetection(0, 1f, 5, 0, 15, 10)), Is.EqualTo(1f / 3f).Within(1e-6));
    }

    [Test]
    public void CocoTridy_poradiAHledani()
    {
        Assert.That(CocoClasses.Names, Has.Length.EqualTo(80));
        Assert.That(CocoClasses.IdOf("Person"), Is.EqualTo(0));
        Assert.That(CocoClasses.IdOf("bench"), Is.EqualTo(13));
        Assert.That(CocoClasses.IdOf("dog"), Is.EqualTo(16));
        Assert.That(CocoClasses.IdOf("toothbrush"), Is.EqualTo(79));
        Assert.That(CocoClasses.IdOf("robot"), Is.EqualTo(-1));
        Assert.That(CocoClasses.Name(80), Is.EqualTo("#80"));
    }
}

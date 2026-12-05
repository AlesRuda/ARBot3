using System;
using System.Collections.Generic;
using ARBot.Common.Common;

namespace ARBot.Common.Vision.Detection
{
    /// <summary>
    /// Predzpracovani vstupu a dekodovani vystupu detektoru <b>YOLOX</b> (Megvii, Apache-2.0) - bez
    /// zavislosti na ONNX Runtime, aby slo testovat bez modelu a aby to slo pozdeji pouzit i pro NPU
    /// (RKNN vraci tytez tenzory).
    ///
    /// <para><b>Kontrakt je opsany z referencni implementace</b> <c>demo/ONNXRuntime/onnx_inference.py</c>
    /// a <c>yolox/data/data_augment.py</c> (<c>preproc</c>) repozitare YOLOX od verze 0.1.1rc0, tedy pro
    /// ONNX z releasu 0.1.1rc0 (<c>yolox_s.onnx</c> a spol.):</para>
    /// <list type="bullet">
    /// <item><b>vstup</b> NCHW float32, kanaly <b>B, G, R</b> (obraz z <c>cv2.imread</c>), hodnoty
    /// <b>0..255 bez normalizace</b> (starsi „legacy" modely do 0.1.0 normalizovaly RGB mean/std - ty tohle
    /// nepodporuje);</item>
    /// <item><b>letterbox</b>: zmenseni pomerem <c>r = min(W/w, H/h)</c>, obraz vlevo nahore, zbytek
    /// vyplneny hodnotou <b>114</b>; zpetny prepocet je proto jen deleni <c>r</c>, bez posunu;</item>
    /// <item><b>vystup</b> <c>[1, N, 5 + C]</c> na kotvu: <c>(tx, ty, tw, th, obj, cls…)</c>, objektovost
    /// i tridy uz po sigmoide; <c>N</c> = soucet <c>(W/s)·(H/s)</c> pres kroky 8, 16, 32 v tomto poradi,
    /// uvnitr kroku po radcich. Stred je <c>(tx + gx)·s</c>, rozmer <c>exp(tw)·s</c> - model je
    /// exportovany s <c>decode_in_inference = False</c> (vychozi <c>tools/export_onnx.py</c>);
    /// jiny pocet kotev hlasi <see cref="Decode"/> chybou.</item>
    /// </list>
    /// <para>Skore je <c>obj · max(cls)</c> a trida je ta s nejvyssi pravdepodobnosti (jako
    /// <c>yolox/utils/boxes.py</c>, funkce <c>postprocess</c>); potlaceni prekryvu je po tridach.</para>
    /// </summary>
    public static class YoloxDecoder
    {
        /// <summary>Hodnota vyplne letterboxu (YOLOX <c>preproc</c>: <c>np.ones(...) * 114</c>).</summary>
        public const float PadValue = 114f;

        /// <summary>Kroky vystupnich map YOLOX (P3, P4, P5) v poradi, v jakem jsou kotvy ve vystupu.</summary>
        public static readonly int[] DefaultStrides = { 8, 16, 32 };

        /// <summary>Pomer zmenseni letterboxu: <c>min(inW/srcW, inH/srcH)</c>.</summary>
        /// <param name="srcW">Sirka snimku [px].</param>
        /// <param name="srcH">Vyska snimku [px].</param>
        /// <param name="inW">Sirka vstupu site [px].</param>
        /// <param name="inH">Vyska vstupu site [px].</param>
        public static double LetterboxScale(int srcW, int srcH, int inW, int inH)
        {
            if (srcW <= 0 || srcH <= 0) throw new ArgumentOutOfRangeException(nameof(srcW), "Prazdny snimek.");
            return Math.Min((double)inW / srcW, (double)inH / srcH);
        }

        /// <summary>Pocet kotev vystupu pro dany vstup a kroky.</summary>
        /// <param name="inW">Sirka vstupu site [px].</param>
        /// <param name="inH">Vyska vstupu site [px].</param>
        /// <param name="strides">Kroky vystupnich map; <c>null</c> = <see cref="DefaultStrides"/>.</param>
        public static int AnchorCount(int inW, int inH, IReadOnlyList<int> strides = null)
        {
            strides ??= DefaultStrides;
            int n = 0;
            foreach (int s in strides) n += (inW / s) * (inH / s);
            return n;
        }

        /// <summary>
        /// Naplni vstupni tenzor NCHW (B, G, R, 0..255) letterboxem snimku. Pri pomeru 1 (snimek 640×480
        /// do vstupu 640×640) se pixely jen kopiruji; jinak bilinearne jako <c>cv2.resize</c> s
        /// <c>INTER_LINEAR</c> (stred pixelu na <c>+0,5</c>).
        /// </summary>
        /// <param name="bgr32">Data snimku, 4 bajty na pixel v poradi B, G, R, X (<see cref="BGR32"/>).</param>
        /// <param name="srcW">Sirka snimku [px].</param>
        /// <param name="srcH">Vyska snimku [px].</param>
        /// <param name="dst">Cilovy tenzor, delka <c>3·inW·inH</c>.</param>
        /// <param name="inW">Sirka vstupu site [px].</param>
        /// <param name="inH">Vyska vstupu site [px].</param>
        /// <returns>Pomer zmenseni <c>r</c> - <see cref="Decode"/> jim souradnice deli zpet.</returns>
        public static double FillInput(byte[] bgr32, int srcW, int srcH, float[] dst, int inW, int inH)
        {
            if (bgr32 == null) throw new ArgumentNullException(nameof(bgr32));
            if (dst == null) throw new ArgumentNullException(nameof(dst));
            int plane = inW * inH;
            if (dst.Length < 3 * plane) throw new ArgumentException("Vstupni tenzor je mensi nez 3·W·H.", nameof(dst));
            if (bgr32.Length < srcW * srcH * 4) throw new ArgumentException("Data snimku jsou kratsi nez W·H·4.", nameof(bgr32));

            double r = LetterboxScale(srcW, srcH, inW, inH);
            // Python: int(img.shape[1] * r) - oriznuti, ne zaokrouhleni.
            int newW = Math.Min(inW, (int)(srcW * r));
            int newH = Math.Min(inH, (int)(srcH * r));

            Array.Fill(dst, PadValue, 0, 3 * plane);

            if (newW == srcW && newH == srcH)
            {
                for (int y = 0; y < newH; y++)
                {
                    int si = y * srcW * 4, di = y * inW;
                    for (int x = 0; x < newW; x++, si += 4, di++)
                    {
                        dst[di] = bgr32[si];
                        dst[plane + di] = bgr32[si + 1];
                        dst[2 * plane + di] = bgr32[si + 2];
                    }
                }
                return r;
            }

            // cv2.resize INTER_LINEAR: zdrojova souradnice (x + 0,5)·(src/dst) − 0,5, oriznuta do obrazu.
            double kx = (double)srcW / newW, ky = (double)srcH / newH;
            for (int y = 0; y < newH; y++)
            {
                double sy = Math.Max(0, Math.Min(srcH - 1, (y + 0.5) * ky - 0.5));
                int y0 = (int)sy, y1 = Math.Min(srcH - 1, y0 + 1);
                double fy = sy - y0;
                for (int x = 0; x < newW; x++)
                {
                    double sx = Math.Max(0, Math.Min(srcW - 1, (x + 0.5) * kx - 0.5));
                    int x0 = (int)sx, x1 = Math.Min(srcW - 1, x0 + 1);
                    double fx = sx - x0;
                    int a = (y0 * srcW + x0) * 4, b = (y0 * srcW + x1) * 4;
                    int c = (y1 * srcW + x0) * 4, d = (y1 * srcW + x1) * 4;
                    int di = y * inW + x;
                    for (int ch = 0; ch < 3; ch++)
                    {
                        double top = bgr32[a + ch] + (bgr32[b + ch] - bgr32[a + ch]) * fx;
                        double bot = bgr32[c + ch] + (bgr32[d + ch] - bgr32[c + ch]) * fx;
                        dst[ch * plane + di] = (float)(top + (bot - top) * fy);
                    }
                }
            }
            return r;
        }

        /// <summary>
        /// Rozbali vystup <c>[N, 5 + C]</c> na detekce se skore aspon <paramref name="scoreThreshold"/>,
        /// v pixelech puvodniho snimku a oriznute do nej. Prekryvy neresi - na to je <see cref="Nms"/>.
        /// </summary>
        /// <param name="output">Vystup modelu (plochy, po kotvach).</param>
        /// <param name="anchors">Pocet kotev <c>N</c> podle tvaru vystupu.</param>
        /// <param name="classes">Pocet trid <c>C</c> (u COCO 80).</param>
        /// <param name="inW">Sirka vstupu site [px].</param>
        /// <param name="inH">Vyska vstupu site [px].</param>
        /// <param name="scale">Pomer letterboxu z <see cref="FillInput"/>.</param>
        /// <param name="srcW">Sirka puvodniho snimku [px] (orez).</param>
        /// <param name="srcH">Vyska puvodniho snimku [px] (orez).</param>
        /// <param name="scoreThreshold">Nejnizsi skore, ktere se vrati.</param>
        /// <param name="result">Seznam, do ktereho se detekce pridaji (nemaze se).</param>
        /// <param name="strides">Kroky vystupnich map; <c>null</c> = <see cref="DefaultStrides"/>.</param>
        public static void Decode(float[] output, int anchors, int classes, int inW, int inH, double scale,
                                  int srcW, int srcH, float scoreThreshold, List<ObjectDetection> result,
                                  IReadOnlyList<int> strides = null)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            if (result == null) throw new ArgumentNullException(nameof(result));
            strides ??= DefaultStrides;
            int expected = AnchorCount(inW, inH, strides);
            if (anchors != expected)
                throw new InvalidOperationException(
                    $"Vystup ma {anchors} kotev, pro vstup {inW}x{inH} a kroky {string.Join("/", strides)} se ceka {expected}. "
                    + "Model nejspis neni YOLOX exportovany bez dekodovani (decode_in_inference = False).");
            int step = 5 + classes;
            if (output.Length < anchors * step)
                throw new ArgumentException($"Vystup ma {output.Length} hodnot, ceka se {anchors}·{step}.", nameof(output));
            if (scale <= 0) throw new ArgumentOutOfRangeException(nameof(scale));

            int i = 0;
            foreach (int s in strides)
            {
                int gw = inW / s, gh = inH / s;
                for (int gy = 0; gy < gh; gy++)
                    for (int gx = 0; gx < gw; gx++, i++)
                    {
                        int o = i * step;
                        float obj = output[o + 4];
                        // cls <= 1, takze skore <= obj: rychle odmitnuti bez pruchodu tridami.
                        if (obj < scoreThreshold) continue;

                        int best = 0;
                        float bestCls = output[o + 5];
                        for (int c = 1; c < classes; c++)
                        {
                            float v = output[o + 5 + c];
                            if (v > bestCls) { bestCls = v; best = c; }
                        }
                        float score = obj * bestCls;
                        if (score < scoreThreshold) continue;

                        double cx = (output[o] + gx) * s;
                        double cy = (output[o + 1] + gy) * s;
                        double w = Math.Exp(output[o + 2]) * s;
                        double h = Math.Exp(output[o + 3]) * s;

                        float x1 = Clip((cx - w / 2) / scale, srcW);
                        float y1 = Clip((cy - h / 2) / scale, srcH);
                        float x2 = Clip((cx + w / 2) / scale, srcW);
                        float y2 = Clip((cy + h / 2) / scale, srcH);
                        if (x2 <= x1 || y2 <= y1) continue;
                        result.Add(new ObjectDetection(best, score, x1, y1, x2, y2));
                    }
            }
        }

        /// <summary>
        /// Potlaceni prekryvu (greedy NMS) <b>v ramci tridy</b>: od nejvyssiho skore, detekce se zahodi,
        /// kdyz se s uz ponechanou detekci tez tridy prekryva vic nez <paramref name="iouThreshold"/>.
        /// Vraci novy seznam serazeny podle skore sestupne.
        /// </summary>
        /// <param name="detections">Detekce z <see cref="Decode"/>.</param>
        /// <param name="iouThreshold">Prah IoU (YOLOX demo: 0,45).</param>
        public static List<ObjectDetection> Nms(IReadOnlyList<ObjectDetection> detections, float iouThreshold)
        {
            if (detections == null) throw new ArgumentNullException(nameof(detections));
            var order = new List<ObjectDetection>(detections);
            order.Sort((a, b) => b.Score.CompareTo(a.Score));
            var kept = new List<ObjectDetection>();
            foreach (var d in order)
            {
                bool suppressed = false;
                foreach (var k in kept)
                    if (k.ClassId == d.ClassId && k.IoU(d) > iouThreshold) { suppressed = true; break; }
                if (!suppressed) kept.Add(d);
            }
            return kept;
        }

        private static float Clip(double v, int max) => (float)Math.Max(0, Math.Min(max, v));
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ARBot.Common.Common;
using Microsoft.ML.OnnxRuntime;

namespace ARBot.Common.Vision.Detection
{
    /// <summary>
    /// Detektor objektu <b>YOLOX</b> nad ONNX Runtime (CPU). Predzpracovani a dekodovani je
    /// v <see cref="YoloxDecoder"/>; tahle trida jen drzi sezeni a buffery.
    ///
    /// <para><b>K cemu dnes je:</b> offline rozbor zaznamu (<c>ARBot.Analyze objekty</c>) - co a na jakou
    /// vzdalenost D435 robotu vidi. Za behu runtime ho nikdo nevola; na robotu by patril na NPU
    /// (Rockchip model zoo ma YOLOX i pro RKNN), ne na CPU.</para>
    ///
    /// <para>Model se ziskava stazenim, ne prevodem - URL a kontrolni soucet jsou v
    /// <c>models/README.md</c>. Ocekava NCHW vstup s pevnym rozmerem a vystup <c>[1, N, 5 + C]</c>
    /// (viz kontrakt v <see cref="YoloxDecoder"/>).</para>
    ///
    /// <para><b>Instance neni thread-safe</b> - drzi predalokovane buffery.</para>
    /// </summary>
    public sealed class YoloxOnnxDetector : IDisposable
    {
        private readonly InferenceSession session;
        private readonly RunOptions runOptions;
        private readonly OrtValue inputValue;
        private readonly OrtValue outputValue;
        private readonly string[] inputNames;
        private readonly string[] outputNames;
        private readonly float[] inputBuffer;
        private readonly float[] outputBuffer;
        private readonly List<ObjectDetection> raw = new List<ObjectDetection>();

        /// <summary>Sirka vstupu modelu [px].</summary>
        public int InputWidth { get; }

        /// <summary>Vyska vstupu modelu [px].</summary>
        public int InputHeight { get; }

        /// <summary>Pocet kotev vystupu.</summary>
        public int Anchors { get; }

        /// <summary>Pocet trid modelu (COCO: 80).</summary>
        public int Classes { get; }

        /// <summary>Pocet vlaken jedne inference, se kterym bylo sezeni zalozeno.</summary>
        public int Threads { get; }

        /// <summary>Cesta k modelu (pro diagnostiku).</summary>
        public string ModelPath { get; }

        /// <param name="modelPath">Cesta k <c>.onnx</c> modelu YOLOX.</param>
        /// <param name="threads">Pocet vlaken jedne inference (ONNX Runtime <c>IntraOpNumThreads</c>).</param>
        public YoloxOnnxDetector(string modelPath, int threads = 1)
        {
            if (string.IsNullOrWhiteSpace(modelPath))
                throw new ArgumentException("Cesta k modelu je prazdna.", nameof(modelPath));
            if (!File.Exists(modelPath))
                throw new FileNotFoundException($"Model detektoru nenalezen: {modelPath} (stazeni viz models/README.md)", modelPath);

            ModelPath = modelPath;
            Threads = Math.Max(1, threads);
            var so = new SessionOptions
            {
                IntraOpNumThreads = Threads,
                InterOpNumThreads = 1,
                ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
                GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            };
            try
            {
                session = new InferenceSession(modelPath, so);
            }
            catch (Exception e)
            {
                so.Dispose();
                throw new InvalidOperationException($"Model '{modelPath}' se nepodarilo nacist do ONNX Runtime: {e.Message}", e);
            }

            var input = session.InputMetadata.First();
            var output = session.OutputMetadata.First();
            inputNames = new[] { input.Key };
            outputNames = new[] { output.Key };

            var di = input.Value.Dimensions;
            if (di == null || di.Length != 4 || di[1] != 3 || di[2] <= 0 || di[3] <= 0 || di[0] > 1)
                throw new InvalidOperationException(
                    $"Vstup '{input.Key}' ma tvar [{string.Join(",", di ?? Array.Empty<int>())}], ceka se [1,3,H,W] s pevnym H a W.");
            InputHeight = di[2];
            InputWidth = di[3];

            var dout = output.Value.Dimensions;
            if (dout == null || dout.Length != 3 || dout[1] <= 0 || dout[2] <= 5)
                throw new InvalidOperationException(
                    $"Vystup '{output.Key}' ma tvar [{string.Join(",", dout ?? Array.Empty<int>())}], ceka se [1,N,5+C].");
            Anchors = dout[1];
            Classes = dout[2] - 5;
            int expected = YoloxDecoder.AnchorCount(InputWidth, InputHeight);
            if (Anchors != expected)
                throw new InvalidOperationException(
                    $"Vystup ma {Anchors} kotev, pro vstup {InputWidth}x{InputHeight} se ceka {expected} - model neni YOLOX bez dekodovani.");
            if (input.Value.ElementType != typeof(float) || output.Value.ElementType != typeof(float))
                throw new InvalidOperationException("Vstup i vystup modelu musi byt float32.");

            inputBuffer = new float[3 * InputWidth * InputHeight];
            outputBuffer = new float[Anchors * (5 + Classes)];
            inputValue = OrtValue.CreateTensorValueFromMemory(inputBuffer, new long[] { 1, 3, InputHeight, InputWidth });
            outputValue = OrtValue.CreateTensorValueFromMemory(outputBuffer, new long[] { 1, Anchors, 5 + Classes });
            runOptions = new RunOptions();
        }

        /// <summary>
        /// Detekce v jednom snimku: letterbox, inference, dekodovani a potlaceni prekryvu po tridach.
        /// Souradnice jsou v pixelech <paramref name="image"/>.
        /// </summary>
        /// <param name="image">Barevny snimek.</param>
        /// <param name="scoreThreshold">Nejnizsi skore (YOLOX demo: 0,3).</param>
        /// <param name="nmsIou">Prah IoU potlaceni prekryvu (YOLOX demo: 0,45).</param>
        public List<ObjectDetection> Detect(Image<BGR32> image, float scoreThreshold = 0.3f, float nmsIou = 0.45f)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));
            double scale = YoloxDecoder.FillInput(image.Data, image.Width, image.Height, inputBuffer, InputWidth, InputHeight);
            session.Run(runOptions, inputNames, new[] { inputValue }, outputNames, new[] { outputValue });
            raw.Clear();
            YoloxDecoder.Decode(outputBuffer, Anchors, Classes, InputWidth, InputHeight, scale,
                                image.Width, image.Height, scoreThreshold, raw);
            return YoloxDecoder.Nms(raw, nmsIou);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            inputValue?.Dispose();
            outputValue?.Dispose();
            runOptions?.Dispose();
            session?.Dispose();
        }
    }
}

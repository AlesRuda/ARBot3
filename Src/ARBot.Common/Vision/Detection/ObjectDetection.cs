using System;

namespace ARBot.Common.Vision.Detection
{
    /// <summary>
    /// Jedna detekce objektu: trida, skore a obdelnik v pixelech <b>puvodniho</b> snimku
    /// (ne vstupu site - prepocet zpet z letterboxu dela <see cref="YoloxDecoder"/>).
    /// Souradnice jsou spojite, osa Y dolu, (0, 0) je levy horni roh obrazu.
    /// </summary>
    public readonly struct ObjectDetection
    {
        /// <param name="classId">Index tridy modelu (u COCO viz <see cref="CocoClasses"/>).</param>
        /// <param name="score">Skore 0..1 (u YOLOX objektovost krat pravdepodobnost tridy).</param>
        /// <param name="x1">Levy okraj [px].</param>
        /// <param name="y1">Horni okraj [px].</param>
        /// <param name="x2">Pravy okraj [px].</param>
        /// <param name="y2">Dolni okraj [px].</param>
        public ObjectDetection(int classId, float score, float x1, float y1, float x2, float y2)
        {
            ClassId = classId;
            Score = score;
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
        }

        /// <summary>Index tridy modelu.</summary>
        public int ClassId { get; }

        /// <summary>Skore 0..1.</summary>
        public float Score { get; }

        /// <summary>Levy okraj [px].</summary>
        public float X1 { get; }

        /// <summary>Horni okraj [px].</summary>
        public float Y1 { get; }

        /// <summary>Pravy okraj [px].</summary>
        public float X2 { get; }

        /// <summary>Dolni okraj [px].</summary>
        public float Y2 { get; }

        /// <summary>Sirka obdelniku [px].</summary>
        public float Width => Math.Max(0f, X2 - X1);

        /// <summary>Vyska obdelniku [px].</summary>
        public float Height => Math.Max(0f, Y2 - Y1);

        /// <summary>Plocha obdelniku [px²].</summary>
        public float Area => Width * Height;

        /// <summary>
        /// Prunik ku sjednoceni (IoU) dvou obdelniku, 0..1. Trida se neporovnava - to je vec volajiciho
        /// (<see cref="YoloxDecoder.Nms"/> potlacuje jen v ramci tridy).
        /// </summary>
        /// <param name="other">Druhy obdelnik.</param>
        public float IoU(in ObjectDetection other)
        {
            float ix = Math.Min(X2, other.X2) - Math.Max(X1, other.X1);
            float iy = Math.Min(Y2, other.Y2) - Math.Max(Y1, other.Y1);
            if (ix <= 0f || iy <= 0f) return 0f;
            float inter = ix * iy;
            float union = Area + other.Area - inter;
            return union > 0f ? inter / union : 0f;
        }

        /// <inheritdoc/>
        public override string ToString()
            => $"{ClassId} {Score:F2} [{X1:F0},{Y1:F0} - {X2:F0},{Y2:F0}]";
    }
}

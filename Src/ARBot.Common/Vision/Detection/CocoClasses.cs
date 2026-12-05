using System;

namespace ARBot.Common.Vision.Detection
{
    /// <summary>
    /// Jmena 80 trid datove sady COCO v poradi, ve kterem je vraci detektory trenovane na COCO
    /// (YOLOX: <c>yolox/data/datasets/coco_classes.py</c>). Index = <see cref="ObjectDetection.ClassId"/>.
    ///
    /// <para>Jmena jsou zamerne puvodni anglicka: jsou to identifikatory trid, podle kterych se filtruje
    /// (<c>--tridy=person,bench</c>) a hleda v dokumentaci modelu; preklad by z nich udelal dalsi
    /// slovnik, ktery se muze rozejit.</para>
    /// </summary>
    public static class CocoClasses
    {
        /// <summary>Jmena trid, index = id tridy.</summary>
        public static readonly string[] Names =
        {
            "person", "bicycle", "car", "motorcycle", "airplane", "bus", "train", "truck", "boat",
            "traffic light", "fire hydrant", "stop sign", "parking meter", "bench", "bird", "cat", "dog",
            "horse", "sheep", "cow", "elephant", "bear", "zebra", "giraffe", "backpack", "umbrella",
            "handbag", "tie", "suitcase", "frisbee", "skis", "snowboard", "sports ball", "kite",
            "baseball bat", "baseball glove", "skateboard", "surfboard", "tennis racket", "bottle",
            "wine glass", "cup", "fork", "knife", "spoon", "bowl", "banana", "apple", "sandwich", "orange",
            "broccoli", "carrot", "hot dog", "pizza", "donut", "cake", "chair", "couch", "potted plant",
            "bed", "dining table", "toilet", "tv", "laptop", "mouse", "remote", "keyboard", "cell phone",
            "microwave", "oven", "toaster", "sink", "refrigerator", "book", "clock", "vase", "scissors",
            "teddy bear", "hair drier", "toothbrush",
        };

        /// <summary>Jmeno tridy, nebo <c>#id</c>, kdyz model vraci vic trid nez COCO.</summary>
        /// <param name="classId">Index tridy.</param>
        public static string Name(int classId)
            => classId >= 0 && classId < Names.Length ? Names[classId] : "#" + classId;

        /// <summary>Id tridy podle jmena (bez ohledu na velikost pismen), -1 = neznama.</summary>
        /// <param name="name">Jmeno tridy, napr. <c>person</c>.</param>
        public static int IdOf(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return -1;
            string n = name.Trim();
            for (int i = 0; i < Names.Length; i++)
                if (string.Equals(Names[i], n, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }
}

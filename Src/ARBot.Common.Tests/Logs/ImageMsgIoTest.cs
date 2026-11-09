using System;
using System.IO;
using System.Text;
using ARBot.Common.Common;
using ARBot.Common.Logs;

namespace ARBot.Common.Tests.Logs
{
    /// <summary>Testy statické (de)serializace <see cref="Image{T}"/> na <see cref="ImageMsg"/> s kompresí.</summary>
    public class ImageMsgIoTest
    {
        private static Image<T> Fill<T>(int w, int h, Func<int, byte> gen) where T : IPixel, new()
        {
            var img = new Image<T>(w, h);
            var d = img.Data;
            for (int i = 0; i < d.Length; i++)
                d[i] = gen(i);
            return img;
        }

        private static Image<T> RoundTrip<T>(Image<T> img, ImageMsg.Compression c) where T : IPixel, new()
        {
            using var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
                ImageMsg.Write(bw, img, c);
            ms.Position = 0;
            using var br = new BinaryReader(ms, Encoding.UTF8);
            return ImageMsg.ReadImage<T>(br);
        }

        // --- bezztrátové: přesná shoda pro libovolný pixel ---

        [TestCase(ImageMsg.Compression.None)]
        [TestCase(ImageMsg.Compression.Deflate)]
        public void Lossless_ExactRoundTrip_Bgr32(ImageMsg.Compression c)
        {
            var img = Fill<BGR32>(4, 3, i => (byte)(i * 7 + 1));
            var r = RoundTrip(img, c);
            Assert.That(r.Width, Is.EqualTo(4));
            Assert.That(r.Height, Is.EqualTo(3));
            Assert.That(r.Data, Is.EqualTo(img.Data));
        }

        [TestCase(ImageMsg.Compression.None)]
        [TestCase(ImageMsg.Compression.Deflate)]
        public void Lossless_ExactRoundTrip_Gray16(ImageMsg.Compression c)
        {
            var img = Fill<Gray16>(5, 2, i => (byte)(i * 3 + 5));
            var r = RoundTrip(img, c);
            Assert.That(r.Data, Is.EqualTo(img.Data));
        }

        // --- PNG: bezztrátové (8bit) ---

        [Test]
        public void Png_ExactRoundTrip_Gray()
        {
            var img = Fill<Gray>(6, 4, i => (byte)(i * 5 + 2));
            var r = RoundTrip(img, ImageMsg.Compression.Png);
            Assert.That(r.Data, Is.EqualTo(img.Data));
        }

        [Test]
        public void Png_ExactRoundTrip_Bgr32_OpaqueAlpha()
        {
            // BGRA Opaque: alfa (4. bajt) se dekóduje jako 255, proto ji ve zdroji nastavíme na 255.
            var img = Fill<BGR32>(4, 4, i => (i % 4 == 3) ? (byte)255 : (byte)(i * 9 + 3));
            var r = RoundTrip(img, ImageMsg.Compression.Png);
            Assert.That(r.Data, Is.EqualTo(img.Data));
        }

        // --- JPEG: ztrátové -> jen rozměry + nenull ---

        [TestCase(1)]  // Gray
        [TestCase(4)]  // BGR32
        public void Jpeg_KeepsDimensions(int step)
        {
            if (step == 1)
            {
                var r = RoundTrip(Fill<Gray>(8, 6, i => (byte)i), ImageMsg.Compression.Jpeg);
                Assert.That(r, Is.Not.Null);
                Assert.That((r.Width, r.Height), Is.EqualTo((8, 6)));
            }
            else
            {
                var r = RoundTrip(Fill<BGR32>(8, 6, i => (byte)i), ImageMsg.Compression.Jpeg);
                Assert.That(r, Is.Not.Null);
                Assert.That((r.Width, r.Height), Is.EqualTo((8, 6)));
            }
        }

        // --- nepodporované / hraniční ---

        [Test]
        public void Jpeg_OnGray16_Throws()
        {
            var img = Fill<Gray16>(2, 2, i => (byte)i);
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            Assert.That(() => ImageMsg.Write(bw, img, ImageMsg.Compression.Jpeg),
                Throws.TypeOf<NotSupportedException>());
        }

        [Test]
        public void Null_RoundTripsToNull()
        {
            Image<Gray> nil = null;
            var r = RoundTrip(nil, ImageMsg.Compression.None);
            Assert.That(r, Is.Null);
        }

        [Test]
        public void WrongPixelType_Throws()
        {
            var img = Fill<BGR32>(3, 3, i => (byte)i);   // step 4
            using var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
                ImageMsg.Write(bw, img, ImageMsg.Compression.None);
            ms.Position = 0;
            using var br = new BinaryReader(ms, Encoding.UTF8);
            Assert.That(() => ImageMsg.ReadImage<Gray>(br), Throws.TypeOf<InvalidDataException>());  // step 1 != 4
        }
    }
}

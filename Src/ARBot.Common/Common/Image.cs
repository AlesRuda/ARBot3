using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections;

namespace ARBot.Common.Common
{
    /// <summary>
    /// Netypovy zaklad <see cref="Image{T}"/> - umoznuje drzet/predavat obraz bez znalosti
    /// pixel typu (napr. vlastnost <c>Image</c> na <see cref="ARBot.Common.Logs.ImageMsg"/>).
    /// Nese rozmery, surova data a identitu pixelu (<see cref="PixelTypeName"/>).
    /// </summary>
    public abstract class Image
    {
        /// <summary>Sirka [px].</summary>
        public abstract int Width { get; }
        /// <summary>Vyska [px].</summary>
        public abstract int Height { get; }
        /// <summary>Pocet bajtu na pixel.</summary>
        public abstract int Step { get; }
        /// <summary>Surova pixelova data (delka = <see cref="DataLength"/>).</summary>
        public abstract byte[] Data { get; set; }
        /// <summary>Nazev pixel typu (<c>typeof(T).Name</c>, napr. "BGR32", "Gray16") - identita obrazu.</summary>
        public abstract string PixelTypeName { get; }

        /// <summary>Delka dat = Width*Height*Step.</summary>
        public int DataLength => Width * Height * Step;

        /// <summary>
        /// Vytvori <see cref="Image{T}"/> podle nazvu pixel typu (napr. "Gray16"). Slouzi k
        /// rekonstrukci pri deserializaci, kdy pixel typ neni znam staticky. Pixel typy zijou
        /// v namespace <c>ARBot.Common.Common</c>.
        /// </summary>
        public static Image Create(string pixelTypeName, int width, int height)
        {
            Type pixel = typeof(IPixel).Assembly.GetType("ARBot.Common.Common." + pixelTypeName);
            if (pixel == null || !typeof(IPixel).IsAssignableFrom(pixel))
                throw new NotSupportedException($"Neznamy pixel typ '{pixelTypeName}'.");
            Type imgType = typeof(Image<>).MakeGenericType(pixel);
            return (Image)Activator.CreateInstance(imgType, width, height);
        }
    }

    /// <summary>
    /// Obrazek s rychlim pristupem
    /// </summary>
    /// <remarks>
    /// Pro rychly pristup se vytvori jeden pixel a nastavuje se mu index=image.Index(x, y).
    /// Indexer <c>this[x, y]</c> dela totez nad jedinou sdilenou instanci: nealokuje, ale vraci
    /// porad tentyz objekt, takze dalsi volani indexeru prepise index i pixelu vracenemu driv.
    /// (Driv tu stalo, ze indexer alokuje vzdy novy pixel; podle kodu to 9. 11. 2026 neplati.)
    /// Data jsou uchovavana v poli byte Data a je mozne je tak velmi rychle vymenit za jine.
    /// </remarks>
    /// <typeparam name="T">Typ pixelu, napr. <see cref="BGR32"/>, <see cref="Gray"/>, <see cref="Gray16"/>.</typeparam>
    public class Image<T>: Image, IEnumerable<T>, ICloneable where T : IPixel, new()
    {
        protected int width;
        protected int height;
        protected int step;

        byte[] data;

        T t;

        public override int Step => step;
        public override string PixelTypeName => typeof(T).Name;

        public Image(int width, int height)
        {
            t = new T();
            step = t.Count;
            this.width = width;
            this.height = height;
            data = new byte[DataLength];
            t.Data = data;
        }

        /// <summary>
        /// Hluboka kopie obrazku - stejne rozmery, ale VLASTNI (nezavisla) kopie dat, takze
        /// zmeny v kopii neovlivni original a naopak.
        /// </summary>
        public Image<T> Clone()
        {
            var copy = new Image<T>(width, height);
            copy.Data = (byte[])data.Clone();   // setter overi delku a nastavi i pixel.Data
            return copy;
        }

        object ICloneable.Clone() => Clone();

        //public static Image<BGR> BGRFromBitmap(string fn)
        //{
        //    return BGRFromBitmap(Image.FromFile(fn) as Bitmap);
        //}

        ///// <summary>
        ///// Convert a bitmap to a byte array
        ///// </summary>
        ///// <param name="bitmap">image to convert</param>
        ///// <returns>image as bytes</returns>
        //public static Image<BGR> BGRFromBitmap(Bitmap bitmap)
        //{
        //    //Code excerpted from Microsoft Robotics Studio v1.5
        //    BitmapData raw = null;  //used to get attributes of the image
        //    Image<BGR> image = null;
        //    try
        //    {
        //        //Freeze the image in memory
        //        raw = bitmap.LockBits(
        //            new System.Drawing.Rectangle(0, 0, (int)bitmap.Width, (int)bitmap.Height),
        //            ImageLockMode.ReadOnly,
        //            System.Drawing.Imaging.PixelFormat.Format24bppRgb
        //         );

        //        int size = raw.Height * raw.Stride;
        //        image = new Image<BGR>(raw.Width, raw.Height);

        //            //Copy the image into the byte[]
        //            System.Runtime.InteropServices.Marshal.Copy(raw.Scan0, image.Data, 0, size);
        //    }
        //    finally
        //    {
        //        if (raw != null)
        //        {
        //            //Unfreeze the memory for the image
        //            bitmap.UnlockBits(raw);
        //        }
        //    }
        //    return image;
        //}

        ///// <summary>
        ///// Convert a bitmap to a byte array
        ///// </summary>
        ///// <param name="bitmap">image to convert</param>
        ///// <returns>image as bytes</returns>
        //public static Image<BGR32> BGR32FromBitmap(Bitmap bitmap)
        //{
        //    //Code excerpted from Microsoft Robotics Studio v1.5
        //    BitmapData raw = null;  //used to get attributes of the image
        //    Image<BGR32> image = null;
        //    try
        //    {
        //        //Freeze the image in memory
        //        raw = bitmap.LockBits(
        //            new System.Drawing.Rectangle(0, 0, (int)bitmap.Width, (int)bitmap.Height),
        //            ImageLockMode.ReadOnly,
        //            System.Drawing.Imaging.PixelFormat.Format32bppRgb
        //         );

        //        int size = raw.Height * raw.Stride;
        //        image = new Image<BGR32>(raw.Width, raw.Height);

        //        //Copy the image into the byte[]
        //        System.Runtime.InteropServices.Marshal.Copy(raw.Scan0, image.Data, 0, size);
        //    }
        //    finally
        //    {
        //        if (raw != null)
        //        {
        //            //Unfreeze the memory for the image
        //            bitmap.UnlockBits(raw);
        //        }
        //    }
        //    return image;
        //}
        //public static Image<BGR32> BGR32FromBitmap(string fn)
        //{
        //    return BGR32FromBitmap(Image.FromFile(fn) as Bitmap);
        //}

        public override int Width
        {
            get
            {
                return width;
            }
        }
        public override int Height
        {
            get
            {
                return height;
            }
        }

        public override byte[] Data
        {
            get
            {
                return data;
            }
            set
            {
                if (DataLength != value.Length)
                    throw new Exception("Wrong length.");
                data = value;
                t.Data = data;
            }
        }

        public int Index(int x, int y)
        {
            return step * (x + y * width);
        }
        /// <summary>
        /// Zpristupnuje pixel podle souradnic.
        /// Rychlejsi je vytvorit si instanci pixelu, nastavit mu Data na image.Data.
        /// Pak pro pristup k urcitemu pixelu nastavit pixel.Index=image.Index(x, y).
        /// Bacha vraci stale stejnou instanci pixelu, ale mneni v ni Index.
        /// </summary>
        /// <param name="x">Sloupec v pixelech (0 = vlevo); mimo obrazek se orizne na
        /// <c>[0, Width − 1]</c>, vyjimka nevznika.</param>
        /// <param name="y">Radek v pixelech (0 = nahore); mimo obrazek se orizne na
        /// <c>[0, Height − 1]</c>.</param>
        /// <value>Sdilena instance pixelu nad <see cref="Data"/> tohoto obrazku s <c>Index</c>
        /// nastavenym na (x, y): zapis do ni meni obrazek a dalsi volani indexeru ji presune na jiny
        /// pixel. Indexer nema setter, zapisuje se pres vraceny pixel (napr. <c>i[x, y].R = 255</c>).</value>
        public T this[int x, int y]
        {
            get
            {
                x = Math.Max(0, Math.Min(x, Width - 1));
                y = Math.Max(0, Math.Min(y, Height - 1));
                t.Index = Index(x, y);
                return t;
            }
        }


        /// <summary>
        /// Konvertuje kazdy pixel pomoci funkce cnv do noveho obrazku.
        /// </summary>
        /// <typeparam name="TDest"></typeparam>
        /// <param name="cnv"></param>
        /// <returns></returns>
        public Image<TDest> ConvertTo<TDest>(Action<T, TDest> cnv) where TDest : IPixel, new()
        {
            Image<TDest> i = new Image<TDest>(width, height);

            T srcPixel = new T();
            srcPixel.Data = Data;
            srcPixel.Index = 0;
            TDest destPixel = new TDest();
            destPixel.Data = i.Data;
            destPixel.Index = 0;

            for (int idx = 0; idx < width * height; idx++)
            {
                cnv(srcPixel, destPixel);

                srcPixel.Index += step;
                destPixel.Index += i.step;
            }

            return i;
        }

        /// <summary>
        /// Projde vsechny pixely tohoto obrazku po radcich (vnejsi smycka <c>y</c>, vnitrni <c>x</c>)
        /// a pro kazdy zavola <paramref name="cnv"/>. Novy obrazek nevznika.
        ///
        /// <para>Pixel predany do <paramref name="cnv"/> je pro vsechna volani <b>tataz instance</b>
        /// nad <see cref="Data"/> tohoto obrazku, jen s posunutym <c>Index</c>: zapis do ni meni
        /// tento obrazek (tak to pouziva <see cref="Resize"/>) a odkaz na ni po navratu z
        /// <paramref name="cnv"/> uz ukazuje na jiny pixel.</para>
        /// </summary>
        /// <param name="cnv">Volano jako <c>cnv(x, y, pixel)</c>; <c>x</c>, <c>y</c> v pixelech,
        /// pocatek vlevo nahore.</param>
        public void ForEach(Action<int, int, T> cnv)
        {
            T srcPixel = new T();
            srcPixel.Data = Data;
            srcPixel.Index = 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    cnv(x, y, srcPixel);

                    srcPixel.Index += step;
                }
            }
        }

        /// <summary>
        /// Jako <see cref="ForEach(Action{int, int, T})"/>, ale jen pro obdelnik
        /// <c>[x1, x2) × [y1, y2)</c>. Novy obrazek nevznika; pixel je opet jedna sdilena instance
        /// nad <see cref="Data"/> tohoto obrazku.
        ///
        /// <para>Meze se <b>nekontroluji ani neorezavaji</b> (na rozdil od indexeru
        /// <c>this[x, y]</c>): souradnice mimo obrazek daji index do jineho radku, nebo mimo
        /// <see cref="Data"/>.</para>
        /// </summary>
        /// <param name="x1">Pocatecni sloupec oblasti v pixelech (vcetne)</param>
        /// <param name="y1">Pocatecni radek oblasti v pixelech (vcetne)</param>
        /// <param name="x2">Koncovy sloupec oblasti v pixelech (bez nej)</param>
        /// <param name="y2">Koncovy radek oblasti v pixelech (bez nej)</param>
        /// <param name="cnv">Volano jako <c>cnv(x, y, pixel)</c> se souradnicemi celeho obrazku
        /// (ne relativne k oblasti).</param>
        public void ForEach(int x1, int y1, int x2, int y2, Action<int, int, T> cnv)
        {
            T srcPixel = new T();
            srcPixel.Data = Data;
            srcPixel.Index = 0;

            for (int y = y1; y < y2; y++)
            {
                for (int x = x1; x < x2; x++)
                {
                    srcPixel.Index = Index(x, y);
                    cnv(x, y, srcPixel);
                }
            }
        }

        /// <summary>
        /// Prevzorkuje <paramref name="from"/> do rozmeru teto instance (prepisuje obsah jejiho pole
        /// <see cref="Data"/>, pole ani rozmery se nemeni). Hodnoty se kopiruji pres
        /// <c>IPixel.Values</c>. Nejblizsi soused: zdrojova souradnice je
        /// <c>(int)(x · from.Width / Width)</c>, tedy oriznuta dolu, bez interpolace.
        /// </summary>
        /// <param name="from">Zdrojovy obrazek libovolnych rozmeru; nemeni se.</param>
        public void Resize(Image<T> from)
        {

            T srcPixel = new T();
            srcPixel.Data = from.Data;
            srcPixel.Index = 0;

            double scaleX = (double)from.Width / (double)Width;
            double scaleY = (double)from.Height / (double)Height;

            ForEach((x, y, p) =>
            {
                srcPixel.Index = from.Index((int)((double)x * scaleX), (int)((double)y * scaleY));
                p.Values = srcPixel.Values;
            });
        }


        ///// <summary>
        ///// BitmapSource z Gray16 obrazku.
        ///// </summary>
        ///// <param name="i"></param>
        ///// <returns></returns>
        //public static WriteableBitmap FromGray16(Image<Gray16> i, double scale)
        //{
        //    Gray16 p = new Gray16();
        //    p.Data = i.Data;
        //    WriteableBitmap w = new WriteableBitmap(i.Width, i.Height, 96, 96, PixelFormats.Bgra32, null);
        //    byte[] b = new byte[i.Width * i.Height * 4];
        //    int idx = 0;
        //    for (int y = 0; y < i.Height; y++)
        //    {
        //        for (int x = 0; x < i.Width; x++)
        //        {
        //            p.Index = i.Index(x, y);
        //            byte b1 = (byte)(p.Value * scale);
        //            b[idx++] = b1;
        //            b[idx++] = b1;
        //            b[idx++] = b1;
        //            b[idx++] = 255;
        //        }
        //    }
        //    w.WritePixels(new Int32Rect(0, 0, i.Width, i.Height), b, i.Width * 4, 0);
        //    return w;
        //}
        ///// <summary>
        ///// Vraci bitmap source z obrazku.
        ///// </summary>
        ///// <returns></returns>
        //public BitmapSource ToBitmapSource()
        //{
        //    if (this is Image<Gray16>)
        //        return FromGray16(this as Image<Gray16>, 0.05);
        //    else
        //    {
        //        if (Width == 0 && Height == 0)
        //            return BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr24, null, new byte[] { 0, 0, 0}, 3);
        //        IPixel p = new T();
        //        return BitmapSource.Create(Width, Height, 96, 96, p.Format, null, Data, p.Count * Width);
        //    }
        //}

        // <summary>
        // Vraci masku pruhlednosti z probability
        // </summary>
        // <returns></returns>
        //public BitmapSource ToMask()
        //{
        //    if (this is Image<Gray>)
        //    {
        //        byte[] d = new byte[Data.Length*4];
        //        for(int i=0;i<Data.Length;i++)
        //            d[4 * i + 3] = Data[i];
        //        return BitmapSource.Create(Width, Height, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, d, 4 * Width);
        //    }
        //    else
        //    {
        //        return BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr24, null, new byte[] { 0, 0, 0 }, 3);
        //    }
        //}

        /// <summary>
        /// pravdepodobnost sjizdnosti pocitana z 3x3
        /// </summary>
        /// <param name="i">Obraz pravdepodobnosti sjizdnosti (0–255 odpovida 0–1); nemeni se.</param>
        /// <returns>Novy obraz stejnych rozmeru: v kazdem pixelu <c>255 · Π(p/255)</c> pres okoli 3x3
        /// (pixel a ti jeho sousede, kteri lezi v obrazku; na okraji tedy mene clenu), oriznuto dolu
        /// na cele cislo. Vysoka hodnota tak vyjde jen tam, kde je vysoka v celem okoli.</returns>
        public static Image<Gray> MulProbability(Image<Gray> i)
        {
            Gray p = new Gray();
            p.Data = i.Data;
            var res = new Image<Gray>(i.Width, i.Height);
            Gray pRes = new Gray();
            pRes.Data = res.Data;
            for (int y = 0; y < i.Height; y++)
            {
                for (int x = 0; x < i.Width; x++)
                {
                    double sum = 255;
                    for (int y1 = -1; y1 < 2; y1++)
                    {
                        for (int x1 = -1; x1 < 2; x1++)
                        {
                            int x2 = x + x1;
                            int y2 = y + y1;
                            if (x2 >= 0 && x2 < i.Width && y2 >= 0 && y2 < i.Height)
                            {
                                p.Index = i.Index(x2, y2);
                                sum *= p.Value;
                                sum /= 255;
                            }
                        }
                    }
                    pRes.Index = res.Index(x, y);
                    pRes.Value = (byte)sum;
                }
            }
            return res;
        }

        /// <summary>
        /// Integralni obraz
        /// </summary>
        /// <param name="i">Zdrojovy sedy obraz (1 bajt na pixel); nemeni se.</param>
        /// <returns>Novy obraz stejnych rozmeru (<see cref="Gray32"/>, <c>Int32</c>), kde
        /// <c>I[x, y]</c> je soucet hodnot vsech pixelu <c>[0, x] × [0, y]</c> vcetne. Obdelnikove
        /// soucty z nej cte <see cref="Sum"/>, hrany <see cref="Hrany"/>.</returns>
        public static Image<Gray32> IntegralImage(Image<Gray> i)
        {
            var p = new Gray();
            p.Data = i.Data;
            var res = new Image<Gray32>(i.Width, i.Height);
            var pRes = new Gray32();
            pRes.Data = res.Data;
            for (int y = 0; y < i.Height; y++)
            {
                for (int x = 0; x < i.Width; x++)
                {
                    Int32 sum = 0;

                    p.Index = i.Index(x, y);
                    sum = p.Value;

                    if (x - 1 >= 0)
                    {
                        pRes.Index = res.Index(x - 1, y);
                        sum += pRes.Value;
                    }

                    if (y - 1 >= 0)
                    {
                        pRes.Index = res.Index(x, y-1);
                        sum += pRes.Value;
                    }

                    if (x - 1 >= 0 && y - 1 >= 0)
                    {
                        pRes.Index = res.Index(x-1, y-1);
                        sum -= pRes.Value;
                    }

                    pRes.Index = res.Index(x, y);
                    pRes.Value = sum;
                }
            }
            return res;
        }

        public static Int32 Sum(Image<Gray32> i, int fromX, int fromY, int toX, int toY)
        {
            var p = new Gray32();
            p.Data = i.Data;
            p.Index = i.Index(toX, toY);
            int sum = p.Value;
            p.Index = i.Index(toX, fromY);
            sum -= p.Value;
            p.Index = i.Index(fromX, toY);
            sum -= p.Value;
            p.Index = i.Index(fromX, fromY);
            sum += p.Value;
            return sum;
        }

        /// <summary>
        /// 2d pravdepodobnostni index hrany
        /// </summary>
        /// <param name="i">integralni obraz pravdepodobnosti sjizdnosti</param>
        /// <param name="r">strana ctvercovych oken v pixelech (ctyri kvadranty r x r kolem bodu), ve kterych se porovnava soucet pravdepodobnosti; pas sirky r u okraje obrazu se nepocita</param>
        /// <returns>P[x, y]=(x*y-I[x, y])+(I[w-1, h-1]+I[x, y]-I[w-1, y]-I[x, h-1])</returns>
        public static Image<Gray> Hrany(Image<Gray32> i, int r)
        {
            int tl = 64 * r * r;
            int th = 192 * r * r;
            float s = 255 * r * r;
            float[,] res = new float[i.Width, i.Height];
            float v;

            for (int y = r; y < i.Height-r; y++)
            {
                for (int x = r; x < i.Width-r; x++)
                {
                    int s1 = Sum(i, x - r, y - r, x, y);
                    int s2 = Sum(i, x, y - r, x+r, y);
                    int s3 = Sum(i, x, y, x+r, y+r);
                    int s4 = Sum(i, x-r, y, x, y+r);
                    v = 0;
                    if (s1 < tl && s3>th)
                        v = (s - s1 + s3) / s;
                    if (s1 > th && s3 < tl)
                        v = (s + s1 - s3) / s;

                    if (s2 < tl && s4 > th)
                        v = Math.Max(v, (s - s2 + s4) / s);
                    if (s2 > th && s4 < tl)
                        v = Math.Max(v, (s + s2 - s4) / s);
                    res[x, y] = v;
                }
            }

            var res2 = new Image<Gray>(i.Width, i.Height);
            var pRes2 = new Gray();
            pRes2.Data = res2.Data;

            float minv;
            float maxv;
            float v1;
            for (int y = 1; y < i.Height - 1; y++)
            {
                for (int x = 1; x < i.Width - 1; x++)
                {
                    v = res[x, y];
                    v1 = res[x - 1, y];
                    minv=maxv = v1;
                    v1 = res[x + 1, y];
                    minv = Math.Min(minv, v1);
                    maxv = Math.Max(maxv, v1);
                    v1 = res[x , y-1];
                    minv = Math.Min(minv, v1);
                    maxv = Math.Max(maxv, v1);
                    v1 = res[x , y+1];
                    minv = Math.Min(minv, v1);
                    maxv = Math.Max(maxv, v1);


                    if (minv<v && maxv<=v)
                    {
                        pRes2.Index = res2.Index(x, y);
                        pRes2.Value = 255;
                    }
                    //                    pRes2.Value = (byte)res[x, y];
                }
            }

            return res2;
        }


        /// <summary>
        /// Prevod na <b>sedy obraz</b> (Y800, 1 bajt na pixel) s volitelnym podvzorkovanim
        /// <paramref name="downscale"/> (1 = bez zmenseni).
        ///
        /// <para><b>Jas je vazeny</b> (ITU-R BT.601, <c>0,299 R + 0,587 G + 0,114 B</c>) v celych
        /// cislech. Barvu bere z <see cref="IPixel.R"/>/<see cref="IPixel.G"/>/<see cref="IPixel.B"/>,
        /// tedy <b>jediné slibené</b> cesty k barve nezavisle na pixel typu — <see cref="IPixel.Values"/>
        /// se k tomu pouzit neda, protoze u nej rozhrani neslibuje ani delku, ani poradi slozek.</para>
        ///
        /// <para>Jednoslozkove (sede) pixely tim projdou <b>presne</b> a bez zvlastni vetve: kanaly
        /// vraci tutez hodnotu ve vsech treh a vahy BT.601 daji dohromady rovne 1000, takze
        /// <c>(299 + 587 + 114) · V / 1000 == V</c>.</para>
        ///
        /// <para><b>Podvzorkuje se vyberem pixelu, ne prumerovanim.</b> Vzniklo to pro cteni QR
        /// kodu, ktery je binarni vzor s ostrymi hranami — prumerovani by rozmazalo presne to, co
        /// dekoder potrebuje. Pro jina uziti muze byt spravnejsi prumer; pak je potreba jina metoda,
        /// ne zmena teto.</para>
        ///
        /// <para><b>Bez <c>System.Drawing</c>.</b> Nabizi se prevest obraz na <c>Bitmap</c> a nechat
        /// prevod na nem, ale <c>System.Drawing.Common</c> je na .NET dostupny <b>jen na Windows</b>,
        /// takze na Armbianu by to spadlo. Proto se pocita rovnou nad <see cref="Data"/>.</para>
        ///
        /// <para><b>Nealokuje na pixel.</b> Nabizelo by se cist <see cref="IPixel.Color"/>, ale
        /// <see cref="Color"/> je <c>class</c>, takze by to na kazdy pixel znamenalo alokaci (u
        /// 640x480 tri sta tisic na snimek). Kanaly R/G/B jsou <c>byte</c>, takze nealokuji nic.</para>
        /// </summary>
        public Image<Gray> ToGray(int downscale = 1)
        {
            if (downscale < 1)
                throw new ArgumentOutOfRangeException(nameof(downscale), downscale,
                                                      "Podvzorkovani musi byt >= 1; 1 = bez zmenseni.");

            // Aspon jeden pixel: podvzorkovani vetsi nez obraz nesmi dat prazdny obraz.
            int w = Math.Max(1, width / downscale);
            int h = Math.Max(1, height / downscale);

            var res = new Image<Gray>(w, h);
            var src = new T { Data = Data };
            var dst = new Gray { Data = res.Data };

            for (int y = 0; y < h; y++)
            {
                int sy = y * downscale;
                for (int x = 0; x < w; x++)
                {
                    src.Index = Index(x * downscale, sy);
                    dst.Index = y * w + x;

                    // Vahy daji dohromady 1000, a kanaly jsou byte, takze vysledek se do bajtu
                    // vejde bez omezovani a sedy zdroj projde presne.
                    dst.Value = (byte)((299 * src.R + 587 * src.G + 114 * src.B) / 1000);
                }
            }

            return res;
        }

        public Image<RGB> ToRGBImage()
        {
            return ConvertTo<RGB>((p, rgb) =>
                {
                    Gray g = p as Gray;
                    if (g != null)
                    {
                        byte v = g.Value;
                        if (v < 128)
                            rgb.R = v;
                        else
                            rgb.G = v;
                    }
                    Gray16 g16 = p as Gray16;
                    if (g16 != null)
                    {
                        var v = (byte)(g16.Value*0.05);
                        rgb.R = v;
                        rgb.G = v;
                        rgb.B= v;
                    }
                });
        }
        public void Plot(IEnumerable<Point2D> points, double minx, double maxx, double miny, double maxy, Action<int, int> setter)
        {
            DrawEngine de = new DrawEngine() { XMin = 0, XMax = width - 1, YMin = 0, YMax = height-1, Clipping = true };
            de.PixelSetter = setter;

            foreach (var v in points)
            {
                int x = (int)(Width * (v.X - minx) / (maxx - minx));
                int y = (int)(Height * (v.Y - miny) / (maxy - miny));
                de.Line(new Point(x, 0), new Point(x, y));
            }
        }
        public void PlotXY(IEnumerable<Point2D> points, double minx, double maxx, double miny, double maxy, int radius, Action<int, int> setter)
        {
            DrawEngine de = new DrawEngine() { XMin = 0, XMax = width - 1, YMin = 0, YMax = height-1, Clipping = true };
            de.PixelSetter = setter;
            foreach (var v in points)
            {
                int x = (int)(Width * (v.X - minx) / (maxx - minx));
                int y = (int)(Height * (v.Y - miny) / (maxy - miny));
                de.FillCircle(new Point(x, y), radius);
            }
        }

        public void PlotLineXY(IEnumerable<Point2D> points, double minx, double maxx, double miny, double maxy, Action<int, int> setter)
        {
            DrawEngine de = new DrawEngine() { XMin = 0, XMax = width - 1, YMin = 0, YMax = height - 1, Clipping = true };
            de.PixelSetter = setter;
            de.PolyLine(points.Select(i => new Point((int)(Width * (i.X - minx) / (maxx - minx)), (int)(Height * (i.Y - miny) / (maxy - miny)))).ToArray());
        }

        public static Image<BGR> Plot(int width, int height, IEnumerable<Point2D> points, double minx, double maxx)
        {
            var i = new Image<BGR>(width, height);
            if(points.Any())
                i.Plot(points, minx, maxx, points.Min(v => v.Y), points.Max(v => v.Y), (x, y) => i[x, y].R = 255);
            return i;
        }

        public IEnumerator<T> GetEnumerator()
        {
            T srcPixel = new T();
            srcPixel.Data = Data;
            srcPixel.Index = 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    yield return srcPixel;

                    srcPixel.Index += step;
                }
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}

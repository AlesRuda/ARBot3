using ARBot.Common.Common;
using ARBot.Common.Devices;
using ARBot.Common.Models;
using MathNet.Numerics.LinearAlgebra;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Point4D = ARBot.Common.Common.Point4D;

namespace ARBot.Common.Logs
{
    /// <summary>
    /// Zaklad vsech zprav: jednotka, ktera tece proudem zprav mezi stupni
    /// (<see cref="ARBot.Common.Communication.MessageTarget"/>), a zaroven jeden ramec zaznamu <c>.rec</c>.
    /// Je to pasivni DTO - nese jen data a jejich serializaci (<see cref="ToData(BinaryWriter)"/> /
    /// <see cref="FromData(BinaryReader)"/>) a nezna domenovy typ, ze ktereho vznikla. Zpravu z domenoveho
    /// stavu vyrabi domena metodou <c>ToLogMessage()</c>; opacne tovarni metody <c>XxxMsg.FromDomain(...)</c>
    /// se nezakladaji (CLAUDE.md, doc/architecture.md).
    ///
    /// <para><b>Ramec zaznamu:</b> <see cref="ARBot.Common.Communication.MessageWriter"/> zapise hlavicku
    /// jako retezec <c>"{MsgName}:{delka payloadu}:{Verze}"</c> (format <c>BinaryWriter.Write(string)</c>)
    /// a za ni payload z <see cref="ToData(BinaryWriter)"/>. Ctenar zaznamu
    /// (<see cref="ARBot.Common.Communication.MessageReader"/>,
    /// <see cref="ARBot.Common.Communication.MessageIndex.Rebuild"/>) najde podle <see cref="MsgName"/>
    /// prototyp v katalogu (<see cref="ARBot.Common.Communication.MessageCatalog"/>), zavola
    /// <see cref="Build()"/>, nastavi <see cref="Verze"/> z hlavicky a teprve pak
    /// <see cref="FromData(Encoding, byte[])"/>. Pravidla verzovani: doc/record-replay.md,
    /// „Verzovani zprav (serializace)".</para>
    ///
    /// <para><b>Pomocnici <c>Write</c> / <c>Read*</c></b> urcuji binarni layout poli, na kterem stoji
    /// kompatibilita zaznamu: zmena kterehokoli z nich zmeni format vsech zprav, ktere ho pouzivaji,
    /// a rozbije cteni starych <c>.rec</c>. <c>BinaryWriter</c>/<c>BinaryReader</c> pisou vzdy
    /// little-endian bez ohledu na platformu, <c>bool</c> ma 1 B. Nullable hodnota = priznak
    /// <c>bool</c> (<c>HasValue</c>) a za nim hodnota jen pri <c>true</c>. Pretizeni <c>Write</c> se
    /// vybira podle STATICKEHO typu argumentu: <c>Point2D</c> se zapise bez priznaku, <c>Point2D?</c>
    /// s nim, a holy <c>int</c> / <c>long</c> / <c>double</c> skonci v nullable variante, tedy
    /// s priznakem (holy <c>float</c> v <c>double?</c>, takze se zapise jako 8 B <c>double</c>); hodnotu
    /// bez priznaku pise primo <c>bw.Write(x)</c>. Cteni musi pouzit zrcadlovou metodu - pozor,
    /// <see cref="ReadInt32"/>, <see cref="ReadInt64"/> a <see cref="ReadDouble"/> ctou NULLABLE format
    /// (s priznakem), kdezto u struktur maji nullable varianty predponu <c>ReadNullable</c>.</para>
    /// </summary>
    [Serializable()]
    public abstract class Message
    {
        /// <summary>Zalozi zpravu s typovym jmenem a verzi formatu.</summary>
        /// <param name="name">Jmeno typu v zaznamu a v katalogu (<see cref="MsgName"/>).
        /// <c>SensorStateBase</c> sem predava prazdny retezec a hned ho prepise na jmeno tridy potomka.</param>
        /// <param name="verze">AKTUALNI verze formatu teto tridy, tedy ta, kterou pise
        /// <see cref="ToData(BinaryWriter)"/> (konvence: konstanta <c>FormatVersion</c>,
        /// viz doc/record-replay.md, „Verzovani zprav (serializace)").</param>
        public Message(string name, int verze)
        {
            MsgName=name;
            Verze = verze;
        }

        /// <summary>
        /// Jmeno typu zpravy: klic v <see cref="ARBot.Common.Communication.MessageCatalog"/>, prvni pole
        /// hlavicky kazdeho ramce v zaznamu a sloupec <c>MsgName</c> v indexu. Potomci <c>SensorStateBase</c>
        /// ho maji rovne jmenu tridy (<c>GetType().Name</c>), ostatni ho predavaji konstruktorem.
        /// <para><b>Nemenit:</b> ramec se jmenem, ktere katalog nezna, <c>MessageReader</c> preskoci
        /// (vrati <c>null</c>), takze po zmene jmena - u senzorovych stavu staci prejmenovat tridu -
        /// se stare zaznamy tvari, jako by tu zpravu vubec neobsahovaly. Jmeno nesmi obsahovat
        /// <c>:</c> (oddelovac poli hlavicky); <c>MessageIndex.Rebuild</c> navic uzna za hlavicku jen
        /// jmeno z pismen, cislic, <c>_</c> a <c>.</c> - na ramci s jinym znakem skonci sken pri oprave
        /// indexu.</para>
        /// </summary>
        public string MsgName { get; protected set; }

        /// <summary>
        /// Verze binarniho formatu zpravy. Konstruktor nastavi aktualni verzi tridy; pri cteni zaznamu ji
        /// <c>MessageReader</c> i <c>MessageIndex.Rebuild</c> PRED <see cref="FromData(Encoding, byte[])"/>
        /// prepisou verzi z hlavicky ramce (chybi-li v hlavicce, 1; kdyz nejde naparsovat,
        /// <c>MessageReader</c> necha verzi z <see cref="Build()"/> a <c>MessageIndex.Rebuild</c> da 1), takze uvnitr
        /// <see cref="FromData(BinaryReader)"/> znamena verzi dat na disku a podle ni se vetvi.
        /// Kdo meni obsah zpravy (pole, jednotku nebo vyznam pole), zvysi verzni konstantu tridy o 1
        /// a do <c>FromData</c> prida vetev pro predchozi verzi, jinak se stare zaznamy ctou posunute
        /// (doc/record-replay.md, „Verzovani zprav (serializace)").
        /// <para><b>Pozor pri opetovnem zapisu:</b> <c>MessageWriter</c> dava do hlavicky ramce prave tuto
        /// hodnotu, ne konstantu tridy. Zprava nactena ze stareho zaznamu ji ma starou, kdezto
        /// <c>ToData</c> pise u vetsiny trid aktualni layout (pravidlo 2 v doc/record-replay.md) -
        /// hlavicka by pak neodpovidala datum. Sest trid naopak vetvi <c>ToData</c> podle <c>Verze</c>
        /// a zapsalo by stary layout (<c>DriveCommandMsg</c>, <c>FreeRunMsg</c>,
        /// <c>GraphNavigationMsg</c>, <c>LocalPlanMsg</c>, <c>OccupancyGridMsg</c>,
        /// <c>RobotStateMsg</c>; overeno 9. 11. 2026). Dnes nactene zpravy nic znovu nezapisuje
        /// (registr: nast-prepis-nactene-zpravy-verze).</para>
        /// </summary>
        public int Verze { get; set; }

        /// <summary>
        /// Zapise payload zpravy (bez hlavicky ramce, tu pise <see cref="ARBot.Common.Communication.MessageWriter"/>)
        /// v aktualnim layoutu tridy (pravidlo 2 v doc/record-replay.md). Musi presne zrcadlit vetev
        /// aktualni verze v <see cref="FromData(BinaryReader)"/>.
        /// </summary>
        /// <remarks>Pri zaznamu ho vola <c>MessageWriter.Write</c> na vlakne, ktere zaznam zapisuje
        /// (<c>Consume</c> v <c>RecordingTarget</c>), do znovupouzivaneho bufferu.</remarks>
        /// <param name="bw">Cil. Jeho kodovani urcuje kodovani retezcu (zaznam z <c>ARBotRuntime</c>
        /// pouziva UTF-8).</param>
        public abstract void ToData(BinaryWriter bw);

        /// <summary>
        /// Serializuje payload (jen <see cref="ToData(BinaryWriter)"/>, bez hlavicky ramce) do noveho pole.
        /// Zaznam tudy nejde: <c>MessageWriter</c> pise do vlastniho znovupouzivaneho bufferu kvuli
        /// alokacim u velkych zprav (duvod viz komentar v <c>MessageWriter</c>).
        /// </summary>
        /// <param name="encoding">Kodovani retezcu v payloadu; pri cteni musi byt stejne.</param>
        /// <returns>Presne zapsane bajty payloadu.</returns>
        public byte[] ToData(Encoding encoding)
        {
            byte[] data = new byte[0];
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms, encoding))
                {
                    ToData(bw);
                    bw.Flush();
                    // ToArray() vraci presne zapsane bajty; GetBuffer() by vratil cele pole
                    // vcetne nuloveho paddingu (u velkych zprav jako ImageMsg nebo CameraFrame
                    // zbytecne misto).
                    data = ms.ToArray();
                }
            }
            return data;
        }

        /// <summary>
        /// Nacte payload jednoho ramce. <see cref="Verze"/> je v tu chvili uz verze DAT (nastavi ji ctenar
        /// zaznamu podle hlavicky), takze se tady vetvi podle ni: starsi layout se nacte a namapuje
        /// na aktualni model - chybejici pole dostanou default, pole se zmenenou jednotkou se prevedou
        /// (doc/record-replay.md, „Verzovani zprav (serializace)").
        /// </summary>
        /// <param name="br">Zdroj. Pri cteni zaznamu je to <c>BinaryReader</c> nad <c>MemoryStream</c>
        /// s payloadem jedineho ramce, takze cteni za jeho konec skonci <c>EndOfStreamException</c>.</param>
        public abstract void FromData(BinaryReader br);

        /// <summary>
        /// Obali <paramref name="data"/> do <c>BinaryReader</c> a zavola <see cref="FromData(BinaryReader)"/>.
        /// Tudy cte zaznam <c>MessageReader.Read</c> i <c>MessageIndex.Rebuild</c>; <see cref="Verze"/> uz
        /// musi byt nastavena na verzi dat.
        /// </summary>
        /// <remarks>Vyjimku z deserializace zapise jen pres <c>Debug.WriteLine</c> (v Release buildu se
        /// neobjevi) a preda ji dal. <c>MessageReader.Read</c> ji spolkne a vrati <c>null</c>,
        /// <c>MessageIndex.Rebuild</c> ji zapise do <c>Trace</c>.</remarks>
        /// <param name="encoding">Kodovani retezcu - stejne, jakym se payload zapisoval.</param>
        /// <param name="data">Payload jednoho ramce bez hlavicky.</param>
        public virtual void FromData(Encoding encoding, byte[] data)
        {
            using (MemoryStream ms = new MemoryStream(data))
            {
                using (BinaryReader br = new BinaryReader(ms, encoding))
                {
                    try
                    {
                        FromData(br);
                    }
                    catch(Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(MsgName +"-"+ex.ToString());
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// Vyrobi NOVOU prazdnou instanci tehoz typu (s aktualni verzi z konstruktoru). Katalog drzi
        /// jediny prototyp na <see cref="MsgName"/> a ctenar zaznamu z nej <c>Build()</c> vola pro kazdy
        /// cteny ramec, takze nesmi vracet <c>this</c> ani jinou sdilenou instanci.
        /// </summary>
        /// <returns>Nova instance pripravena pro <see cref="FromData(Encoding, byte[])"/>.</returns>
        public abstract Message Build();

        /// <summary>
        /// <see cref="Build()"/> a hned <see cref="FromData(Encoding, byte[])"/>. <b>Verzi nenastavuje</b>:
        /// data se ctou jako aktualni verze tridy, takze na payload ze zaznamu tahle zkratka neni - tam se
        /// po <see cref="Build()"/> nastavi <see cref="Verze"/> z hlavicky ramce a teprve pak vola
        /// <c>FromData</c> (jak to dela <c>MessageReader</c>).
        /// </summary>
        /// <param name="encoding">Kodovani retezcu v payloadu.</param>
        /// <param name="data">Payload v aktualnim layoutu tridy, bez hlavicky ramce.</param>
        /// <returns>Nova nactena instance.</returns>
        public Message Build(Encoding encoding, byte[] data)
        {
            Message msg = Build();
            msg.FromData(encoding, data);
            return msg;
        }

        /// <summary>
        /// Zapise <c>int?</c>: priznak <c>bool</c> a pri hodnote <c>Int32</c> (4 B). Cte se
        /// <see cref="ReadInt32"/>. Vybere se i pro holy <c>int</c>, ktery tim dostane priznak taky.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Hodnota; <c>null</c> zapise jen priznak <c>false</c>.</param>
        protected void Write(BinaryWriter bw, int? v)
        {
            bw.Write(v.HasValue);
            if (v.HasValue)
                bw.Write(v.Value);
        }

        /// <summary>
        /// Zapise <c>double?</c>: priznak <c>bool</c> a pri hodnote <c>double</c> (8 B). Cte se
        /// <see cref="ReadDouble"/>. Vybere se i pro holy <c>double</c> a <c>float</c> (ten se tim
        /// rozsiri na 8 B <c>double</c>) - oba dostanou priznak.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Hodnota; <c>null</c> zapise jen priznak <c>false</c>.</param>
        protected void Write(BinaryWriter bw, double? v)
        {
            bw.Write(v.HasValue);
            if (v.HasValue)
                bw.Write(v.Value);
        }

        /// <summary>
        /// Zapise <c>long?</c>: priznak <c>bool</c> a pri hodnote <c>Int64</c> (8 B). Cte se
        /// <see cref="ReadInt64"/>. Vybere se i pro holy <c>long</c>, ktery tim dostane priznak taky.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Hodnota; <c>null</c> zapise jen priznak <c>false</c>.</param>
        protected void Write(BinaryWriter bw, Int64? v)
        {
            bw.Write(v.HasValue);
            if (v.HasValue)
                bw.Write(v.Value);
        }

        /// <summary>
        /// Zapise matici: pocet radku a pocet sloupcu jako <c>Int16</c> (2 B; rozmer nad 32 767 pretypovani
        /// tise pretece) a za nimi prvky jako <c>double</c> PO RADCICH (cely radek 0, pak radek 1, ...).
        /// Priznak <c>null</c> nema - <c>null</c> skonci vyjimkou. Cte se <see cref="ReadMatrixDouble"/>.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="m">Matice, nesmi byt <c>null</c>.</param>
        protected void Write(BinaryWriter bw, Matrix<double> m)
        {
            bw.Write((short)m.RowCount);
            bw.Write((short)m.ColumnCount);

            for (int i = 0; i < m.RowCount; i++)
            {
                for (int j = 0; j < m.ColumnCount; j++)
                {
                    bw.Write(m[i, j]);
                }
            }
        }

        /// <summary>
        /// Zapise pole retezcu: pocet jako <c>Int16</c> (nad 32 767 tise pretece) a pak kazdy retezec ve
        /// formatu <c>BinaryWriter.Write(string)</c> (delka v bajtech jako 7bitove kodovane cislo a bajty
        /// v kodovani writeru). Priznak <c>null</c> nema: <c>null</c> pole ani <c>null</c> prvek zapsat
        /// nejde (vyjimka). Cte se <see cref="ReadStringArray"/>.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="a">Pole; nesmi byt <c>null</c> ani obsahovat <c>null</c>.</param>
        protected void Write(BinaryWriter bw, string[] a)
        {
            bw.Write((short)a.Length);

            foreach (var s in a)
                bw.Write(s);
        }

        /// <summary>
        /// Zapise <c>X</c>, <c>Y</c> jako <c>float</c> (2 x 4 B), bez priznaku. Jednotky a soustavu
        /// urcuje zprava, ktera bod nese (<c>Point2D</c> nese metry i pixely). Cte se
        /// <see cref="ReadPoint2D"/>.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Bod.</param>
        protected void Write(BinaryWriter bw, Point2D v)
        {
            bw.Write(v.X);
            bw.Write(v.Y);
        }

        /// <summary>Priznak <c>bool</c> a pri hodnote bod jako <see cref="Write(BinaryWriter, Point2D)"/>.
        /// Cte se <see cref="ReadNullablePoint2D"/>.</summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Bod; <c>null</c> zapise jen priznak <c>false</c>.</param>
        protected void Write(BinaryWriter bw, Point2D? v)
        {
            bw.Write(v.HasValue);
            if (v.HasValue)
                Write(bw, v.Value);
        }

        /// <summary>
        /// Zapise <c>X</c>, <c>Y</c>, <c>Z</c>, <c>A</c> jako <c>float</c> v tomto poradi (4 x 4 B), bez
        /// priznaku. Cte se <see cref="ReadPoint4D"/>.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Bod.</param>
        protected void Write(BinaryWriter bw, Point4D v)
        {
            bw.Write(v.X);
            bw.Write(v.Y);
            bw.Write(v.Z);
            bw.Write(v.A);
        }

        /// <summary>Priznak <c>bool</c> a pri hodnote bod jako <see cref="Write(BinaryWriter, Point4D)"/>.
        /// Cte se <see cref="ReadNullablePoint4D"/>.</summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Bod; <c>null</c> zapise jen priznak <c>false</c>.</param>
        protected void Write(BinaryWriter bw, Point4D? v)
        {
            bw.Write(v.HasValue);
            if (v.HasValue)
                Write(bw, v.Value);
        }

        /// <summary>
        /// Zapise celociselny bod: <c>X</c>, <c>Y</c> jako <c>Int32</c> (2 x 4 B), bez priznaku. Cte se
        /// <see cref="ReadPoint"/>.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Bod.</param>
        protected void Write(BinaryWriter bw, Point v)
        {
            bw.Write(v.X);
            bw.Write(v.Y);
        }

        /// <summary>Priznak <c>bool</c> a pri hodnote bod jako <see cref="Write(BinaryWriter, Point)"/>.
        /// Cte se <see cref="ReadNullablePoint"/>.</summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Bod; <c>null</c> zapise jen priznak <c>false</c>.</param>
        protected void Write(BinaryWriter bw, Point? v)
        {
            bw.Write(v.HasValue);
            if (v.HasValue)
                Write(bw, v.Value);
        }

        /// <summary>
        /// Zapise <c>X</c>, <c>Y</c>, <c>Z</c> jako <c>float</c> (3 x 4 B), bez priznaku. Soustavu
        /// a jednotky urcuje zprava, ktera vektor nese. Cte se <see cref="ReadVector3"/>.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Vektor.</param>
        protected void Write(BinaryWriter bw, Vector3 v)
        {
            bw.Write(v.X);
            bw.Write(v.Y);
            bw.Write(v.Z);
        }

        /// <summary>Priznak <c>bool</c> a pri hodnote vektor jako <see cref="Write(BinaryWriter, Vector3)"/>.
        /// Cte se <see cref="ReadNullableVector3"/>.</summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Vektor; <c>null</c> zapise jen priznak <c>false</c>.</param>
        protected void Write(BinaryWriter bw, Vector3? v)
        {
            bw.Write(v.HasValue);
            if (v.HasValue)
                Write(bw, v.Value);
        }

        /// <summary>
        /// Zapise kvaternion jako <c>X</c>, <c>Y</c>, <c>Z</c>, <c>W</c> (<c>float</c>, 4 x 4 B), bez
        /// priznaku - skalarni slozka <c>W</c> je POSLEDNI (poradi poli <c>System.Numerics.Quaternion</c>).
        /// Cte se <see cref="ReadQuaternion"/>.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Kvaternion.</param>
        protected void Write(BinaryWriter bw, Quaternion v)
        {
            bw.Write(v.X);
            bw.Write(v.Y);
            bw.Write(v.Z);
            bw.Write(v.W);
        }

        /// <summary>Priznak <c>bool</c> a pri hodnote kvaternion jako
        /// <see cref="Write(BinaryWriter, Quaternion)"/>. Cte se <see cref="ReadNullableQuaternion"/>.</summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Kvaternion; <c>null</c> zapise jen priznak <c>false</c>.</param>
        protected void Write(BinaryWriter bw, Quaternion? v)
        {
            bw.Write(v.HasValue);
            if (v.HasValue)
                Write(bw, v.Value);
        }

        /// <summary>
        /// Zapise spolecna metadata senzoroveho mereni, bez priznaku <c>null</c>: <c>FrameNum</c>
        /// a <c>DropedOutNum</c> (<c>UInt32</c>, 4 B), <c>FrameReceivePeriod</c> a <c>FramePickupPeriod</c>
        /// (<c>TimeSpan.Ticks</c>, <c>Int64</c>, jednotka 100 ns) a <c>TimeStamp</c> jako
        /// <c>DateTime.Ticks</c> (<c>Int64</c>). <c>DateTimeKind</c> se tady NEUKLADA a cteni vrati
        /// <c>Unspecified</c> (stejny <c>Kind</c> maji razitka z <c>TimeBase.Now</c>) - jinak nez
        /// <see cref="Write(BinaryWriter, DateTime)"/>, ktery pouziva <c>ToBinary</c>.
        /// <para>Tudy jde <c>SensorStateBase.WriteMeta</c>, tedy metadata VSECH senzorovych stavu
        /// (<c>GPSState</c>, <c>IMUState</c>, <c>MotorStateBase</c>, <c>BmsState</c>, <c>CameraFrame</c>):
        /// zmena tohoto layoutu zmeni format kazde z nich. Cte se <c>SensorStateBase.ReadMeta</c>
        /// (resp. <c>SensorStateBase(BinaryReader, SensorStateBase)</c> v teto tride).</para>
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="s">Mereni, nesmi byt <c>null</c>.</param>
        protected void Write(BinaryWriter bw, SensorStateBase s)
        {
            bw.Write(s.FrameNum);
            bw.Write(s.DropedOutNum);
            bw.Write(s.FrameReceivePeriod.Ticks);
            bw.Write(s.FramePickupPeriod.Ticks);
            bw.Write(s.TimeStamp.Ticks);
        }

        /// <summary>
        /// Zapise cas jako <c>DateTime.ToBinary()</c> (<c>Int64</c>: ticks po 100 ns a <c>Kind</c> v hornich
        /// dvou bitech). U <c>Unspecified</c> (razitka z <c>TimeBase.Now</c>) a <c>Utc</c> se ticks ulozi beze
        /// zmeny; u <c>Local</c> uklada <c>ToBinary</c> cas v UTC a <see cref="ReadDateTime"/> ho prevede do
        /// casove zony pocitace, ktery zaznam cte. Cte se <see cref="ReadDateTime"/>.
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="dt">Cas.</param>
        protected void Write(BinaryWriter bw, DateTime dt)
        {
            bw.Write(dt.ToBinary());
        }

        /// <summary>
        /// Zapise <c>IMUState</c> vnoreny do JINE zpravy: priznak <c>null</c> (<c>bool</c>), metadata jako
        /// <c>Write(bw, SensorStateBase)</c>, <c>Confidence</c> (<c>double</c>) a pak <c>Acceleration</c>,
        /// <c>Velocity</c>, <c>AngularAcceleration</c>, <c>AngularVelocity</c>, <c>Translation</c>
        /// (kazdy jako <c>Vector3?</c> s priznakem) a <c>Rotation</c> (<c>Quaternion?</c> s priznakem).
        /// Cte se <see cref="ReadIMUState"/>.
        /// <para><b>Neni to layout <c>IMUState.ToData</c></b> (ten ma jine poradi poli) a nema vlastni verzi:
        /// chybi v nem <c>Name</c>, <c>HasAbsoluteHeading</c>, <c>Magnetometer</c>,
        /// <c>OrientationUncertainty</c>, surova data i teplota. Menit ho jde jen spolu s verzi obalujici
        /// zpravy. Pretypovani na <c>SensorStateBase</c> uvnitr je nutne - bez nej by si metoda pri
        /// zapisu metadat zavolala sama sebe.</para>
        /// </summary>
        /// <param name="bw">Cil.</param>
        /// <param name="v">Stav IMU; <c>null</c> zapise jen priznak <c>false</c>.</param>
        protected void Write(BinaryWriter bw, IMUState v)
        {
            bw.Write(v!=null);
            if (v != null)
            {
                Write(bw, (SensorStateBase)v);
                bw.Write(v.Confidence);
                Write(bw, v.Acceleration);
                Write(bw, v.Velocity);
                Write(bw, v.AngularAcceleration);
                Write(bw, v.AngularVelocity);
                Write(bw, v.Translation);
                Write(bw, v.Rotation);
            }
        }

        /// <summary>
        /// Precte cas zapsany <see cref="Write(BinaryWriter, DateTime)"/> (<c>DateTime.FromBinary</c>).
        /// <c>Kind</c> se obnovi; cas s <c>Kind = Local</c> se prevede do casove zony pocitace, ktery cte.
        /// Na <c>TimeStamp</c> v metadatech senzoru (holy <c>Ticks</c>) to neni.
        /// </summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Nacteny cas.</returns>
        protected DateTime ReadDateTime(BinaryReader br)
        {
            return DateTime.FromBinary(br.ReadInt64());
        }

        /// <summary>
        /// Precte NULLABLE <c>int</c> zapsany <c>Write(bw, int?)</c>: priznak <c>bool</c> a pri nem
        /// <c>Int32</c>. Holy <c>Int32</c> bez priznaku cte <c>br.ReadInt32()</c> - pozor na zamenu,
        /// obe metody se jmenuji stejne.
        /// </summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Hodnota, nebo <c>null</c> pri priznaku <c>false</c>.</returns>
        protected int? ReadInt32(BinaryReader br)
        {
            bool n = br.ReadBoolean();
            if (n)
                return br.ReadInt32();
            return null; 
        }

        /// <summary>
        /// Precte NULLABLE <c>long</c> zapsany <c>Write(bw, long?)</c>: priznak <c>bool</c> a pri nem
        /// <c>Int64</c>. Holy <c>Int64</c> bez priznaku cte <c>br.ReadInt64()</c>.
        /// </summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Hodnota, nebo <c>null</c> pri priznaku <c>false</c>.</returns>
        protected long? ReadInt64(BinaryReader br)
        {
            bool n = br.ReadBoolean();
            if (n)
                return br.ReadInt64();
            return null;
        }

        /// <summary>
        /// Precte NULLABLE <c>double</c> zapsany <c>Write(bw, double?)</c>: priznak <c>bool</c> a pri nem
        /// <c>double</c> (8 B). Holy <c>double</c> bez priznaku cte <c>br.ReadDouble()</c>.
        /// </summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Hodnota, nebo <c>null</c> pri priznaku <c>false</c>.</returns>
        protected double? ReadDouble(BinaryReader br)
        {
            bool n = br.ReadBoolean();
            if (n)
                return br.ReadDouble();
            return null;
        }

        /// <summary>
        /// Precte matici zapsanou <see cref="Write(BinaryWriter, Matrix{double})"/>: rozmery jako
        /// <c>Int16</c> a prvky <c>double</c> po radcich.
        /// </summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Nova husta (dense) matice.</returns>
        protected Matrix<double> ReadMatrixDouble(BinaryReader br)
        {
            int r = br.ReadInt16();
            int c = br.ReadInt16();
            double[,] a = new double[r, c];

            for (int i = 0; i < r; i++)
            {
                for (int j = 0; j < c; j++)
                {
                    a[i, j] = br.ReadDouble();
                }
            }
            return Matrix<double>.Build.DenseOfArray(a);
        }

        /// <summary>Precte vektor zapsany <see cref="Write(BinaryWriter, Vector3)"/> (<c>X</c>, <c>Y</c>,
        /// <c>Z</c> jako <c>float</c>, bez priznaku).</summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Nacteny vektor.</returns>
        protected Vector3 ReadVector3(BinaryReader br)
        {
            var v = new Vector3();
            v.X = br.ReadSingle();
            v.Y = br.ReadSingle();
            v.Z = br.ReadSingle();
            return v;
        }

        /// <summary>Precte vektor zapsany <c>Write(bw, Vector3?)</c> (priznak <c>bool</c>, pri nem vektor).</summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Vektor, nebo <c>null</c> pri priznaku <c>false</c>.</returns>
        protected Vector3? ReadNullableVector3(BinaryReader br)
        {
            if (br.ReadBoolean())
                return ReadVector3(br);
            return null;
        }

        /// <summary>Precte bod zapsany <see cref="Write(BinaryWriter, Point2D)"/> (<c>X</c>, <c>Y</c> jako
        /// <c>float</c>, bez priznaku).</summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Nacteny bod.</returns>
        protected Point2D ReadPoint2D(BinaryReader br)
        {
            var v = new Point2D();
            v.X = br.ReadSingle();
            v.Y = br.ReadSingle();
            return v;
        }

        /// <summary>Precte bod zapsany <c>Write(bw, Point2D?)</c> (priznak <c>bool</c>, pri nem bod).</summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Bod, nebo <c>null</c> pri priznaku <c>false</c>.</returns>
        protected Point2D? ReadNullablePoint2D(BinaryReader br)
        {
            if (br.ReadBoolean())
                return ReadPoint2D(br);
            return null;
        }

        /// <summary>Precte bod zapsany <see cref="Write(BinaryWriter, Point4D)"/> (<c>X</c>, <c>Y</c>,
        /// <c>Z</c>, <c>A</c> jako <c>float</c>, bez priznaku).</summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Nacteny bod.</returns>
        protected Point4D ReadPoint4D(BinaryReader br)
        {
            var v = new Point4D();
            v.X = br.ReadSingle();
            v.Y = br.ReadSingle();
            v.Z = br.ReadSingle();
            v.A = br.ReadSingle();
            return v;
        }

        /// <summary>Precte bod zapsany <c>Write(bw, Point4D?)</c> (priznak <c>bool</c>, pri nem bod).</summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Bod, nebo <c>null</c> pri priznaku <c>false</c>.</returns>
        protected Point4D? ReadNullablePoint4D(BinaryReader br)
        {
            if (br.ReadBoolean())
                return ReadPoint4D(br);
            return null;
        }

        /// <summary>Precte celociselny bod zapsany <see cref="Write(BinaryWriter, Point)"/> (<c>X</c>,
        /// <c>Y</c> jako <c>Int32</c>, bez priznaku).</summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Nacteny bod.</returns>
        protected Point ReadPoint(BinaryReader br)
        {
            var v = new Point();
            v.X = br.ReadInt32();
            v.Y = br.ReadInt32();
            return v;
        }

        /// <summary>Precte bod zapsany <c>Write(bw, Point?)</c> (priznak <c>bool</c>, pri nem bod).</summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Bod, nebo <c>null</c> pri priznaku <c>false</c>.</returns>
        protected Point? ReadNullablePoint(BinaryReader br)
        {
            if (br.ReadBoolean())
                return ReadPoint(br);
            return null;
        }


        /// <summary>Precte kvaternion zapsany <see cref="Write(BinaryWriter, Quaternion)"/> v poradi
        /// <c>X</c>, <c>Y</c>, <c>Z</c>, <c>W</c> (<c>W</c> posledni), bez priznaku.</summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Nacteny kvaternion.</returns>
        protected Quaternion ReadQuaternion(BinaryReader br)
        {
            var v = new Quaternion();
            v.X = br.ReadSingle();
            v.Y = br.ReadSingle();
            v.Z = br.ReadSingle();
            v.W = br.ReadSingle();
            return v;
        }

        /// <summary>Precte kvaternion zapsany <c>Write(bw, Quaternion?)</c> (priznak <c>bool</c>, pri nem
        /// kvaternion).</summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Kvaternion, nebo <c>null</c> pri priznaku <c>false</c>.</returns>
        protected Quaternion? ReadNullableQuaternion(BinaryReader br)
        {
            if (br.ReadBoolean())
                return ReadQuaternion(br);
            return null;
        }

        /// <summary>Precte pole retezcu zapsane <see cref="Write(BinaryWriter, string[])"/> (pocet jako
        /// <c>Int16</c>, pak retezce ve formatu <c>BinaryWriter.Write(string)</c>).</summary>
        /// <param name="br">Zdroj; jeho kodovani musi byt stejne, jakym se zapisovalo.</param>
        /// <returns>Nove pole, nikdy <c>null</c>.</returns>
        protected string[] ReadStringArray(BinaryReader br)
        {
            var cnt=br.ReadInt16();

            string[] a = new string[cnt];

            for (int i = 0; i < cnt; i++)
                a[i] = br.ReadString();

            return a;
        }


        /// <summary>
        /// Nacte do <paramref name="s"/> metadata zapsana <c>Write(bw, SensorStateBase)</c>; <c>TimeStamp</c>
        /// dostane <c>Kind = Unspecified</c>. Je to tataz logika jako <c>SensorStateBase.ReadMeta</c>, kterou
        /// pouzivaji potomci senzoroveho stavu; tuhle variantu vola <see cref="ReadIMUState"/>.
        /// </summary>
        /// <param name="br">Zdroj.</param>
        /// <param name="s">Cilove mereni, jehoz metadata se prepisou; nesmi byt <c>null</c>.</param>
        protected void SensorStateBase(BinaryReader br, SensorStateBase s)
        {
            s.FrameNum = br.ReadUInt32();
            s.DropedOutNum = br.ReadUInt32();
            s.FrameReceivePeriod=new TimeSpan(br.ReadInt64());
            s.FramePickupPeriod = new TimeSpan(br.ReadInt64());
            s.TimeStamp = new DateTime(br.ReadInt64());
        }

        /// <summary>
        /// Precte <c>IMUState</c> zapsany vnorene <c>Write(bw, IMUState)</c> - vnoreny layout, NE format
        /// <c>IMUState.FromData</c>. Pole, ktera vnoreny layout nenese (<c>Name</c>, <c>Magnetometer</c>, ...),
        /// zustanou na hodnotach z konstruktoru <c>IMUState</c>.
        /// </summary>
        /// <param name="br">Zdroj.</param>
        /// <returns>Nova instance, nebo <c>null</c> pri priznaku <c>false</c>.</returns>
        protected IMUState ReadIMUState(BinaryReader br)
        {
            if (!br.ReadBoolean())
                return null;
            var v = new IMUState();
            SensorStateBase(br, v);
            v.Confidence= br.ReadDouble();
            v.Acceleration = ReadNullableVector3(br);
            v.Velocity = ReadNullableVector3(br);
            v.AngularAcceleration = ReadNullableVector3(br);
            v.AngularVelocity = ReadNullableVector3(br);
            v.Translation = ReadNullableVector3(br);
            v.Rotation = ReadNullableQuaternion(br);
            return v;
        }
    }
}

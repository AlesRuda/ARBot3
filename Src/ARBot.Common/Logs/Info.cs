using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ARBot.Common.Logs
{
    /// <summary>
    /// Textova zprava v proudu (log). Nese <c>Trace</c>/<c>Debug</c> vystup aplikace, takze se
    /// zaznamena spolu s ostatnimi zpravami a pri cteni zaznamu jde precist, co program v tu chvili
    /// hlasil - i z behu na zarizeni, kde k oknu Debug output nikdo nesedi.
    ///
    /// <para><b>Verze 2</b> (2026-08-14) pridala <see cref="TimeStamp"/>, <see cref="Area"/>
    /// a <see cref="Level"/>. Cas je nutny proto, ze obalka zaznamu ho nenese (kazda zprava si ho
    /// uklada sama) - bez nej by slo jen poradi a log by nesel sparovat s konkretnim snimkem nebo
    /// planem. Oblast a uroven slouzi k filtrovani AZ PRI CTENI: do proudu jde vse (i hlasky
    /// Avalonie/Mapsui), at se nic neztrati, a co je sum se rozhodne az nad zaznamem.</para>
    ///
    /// <para><b>Verze 1</b> nesla jen text. <c>MessageReader</c> nastavuje <see cref="Message.Verze"/>
    /// jeste pred <see cref="FromData(BinaryReader)"/>, takze se stare zaznamy ctou dal.</para>
    /// </summary>
    public class Info:Message
    {
        string msg;

        /// <summary>Prazdna hlaska v aktualni verzi 2. Slouzi i jako prototyp v katalogu zprav
        /// (<c>MessageCatalog.CommonDefaults</c>); vola ho i <see cref="Build()"/>, ktery z prototypu
        /// vyrabi novou instanci.</summary>
        public Info():base("Info", 2)
        {
        }

        /// <summary>Hlaska s textem. Cas, oblast a uroven doplnuje volajici - <c>TraceInfoBridge</c>
        /// je nastavuje z <c>TimeBase.Now</c> a <c>TraceLogContext</c> (jinak <c>"App"</c> / <c>"Debug"</c>).</summary>
        /// <param name="msg">Text hlasky.</param>
        public Info(string msg):this()
        {
            this.msg=msg;
        }

        /// <summary>Text hlasky. U hlasek z <c>TraceInfoBridge</c> je to jeden radek <c>Trace</c>/<c>Debug</c>
        /// (kusy z <c>Write</c> bez konce radku se slepi az do <c>WriteLine</c>). <c>null</c> se zapise
        /// jako prazdny retezec.</summary>
        public string Message
        {
            get
            {
                return msg;
            }
            set
            {
                msg = value;
            }
        }

        /// <summary>Cas vzniku zpravy. Ve verzi 1 se neukladal - tam zustane <c>default</c>.</summary>
        public DateTime TimeStamp { get; set; }

        /// <summary>Zdroj hlasky (napr. "App" pro vlastni Debug.WriteLine, "Avalonia:Layout").
        /// Prazdne = neznamo.</summary>
        public string Area { get; set; } = string.Empty;

        /// <summary>Uroven hlasky (napr. "Debug", "Warning"). Prazdne = neznamo.</summary>
        public string Level { get; set; } = string.Empty;

        /// <inheritdoc/>
        /// <remarks>Layout verze 2: text (<c>BinaryWriter.Write(string)</c>, <c>null</c> jako prazdny),
        /// <see cref="TimeStamp"/> (<c>DateTime.ToBinary</c> pres zakladni <c>Write(bw, DateTime)</c>),
        /// <see cref="Area"/> a <see cref="Level"/> (retezce, <c>null</c> jako prazdne).</remarks>
        public override void ToData(BinaryWriter bw)
        {
            bw.Write(msg ?? string.Empty);
            Write(bw, TimeStamp);
            bw.Write(Area ?? string.Empty);
            bw.Write(Level ?? string.Empty);
        }

        /// <inheritdoc/>
        /// <remarks>Verze 1 nese jen text; <see cref="TimeStamp"/> pak zustane <c>default</c>
        /// a <see cref="Area"/> i <see cref="Level"/> prazdne.</remarks>
        public override void FromData(BinaryReader br)
        {
            msg = br.ReadString();
            if (Verze < 2)
            {
                // Stary zaznam: dal uz nic neni.
                TimeStamp = default;
                Area = string.Empty;
                Level = string.Empty;
                return;
            }
            TimeStamp = ReadDateTime(br);
            Area = br.ReadString();
            Level = br.ReadString();
        }

        /// <inheritdoc/>
        /// <remarks>Jen vola zakladni implementaci. Zakomentovana vetev (kdyz prvni tri bajty vypadaji
        /// jako ASCII, precist cely payload jako text bez delkoveho prefixu) je v souboru od jeho prvni
        /// verze v repozitari (commit 50b5660); k cemu slouzila, zapsane neni.</remarks>
        public override void FromData(Encoding encoding, byte[] data)
        {
    /*        if (data.Length > 3 && !(data[0] >= 128 || data[1] >= 128 || data[2] >= 128))
            {
                msg = Encoding.ASCII.GetString(data);
                return;
            }*/
            base.FromData(encoding, data);
        }

        /// <inheritdoc/>
        public override Message Build()
        {
            return new Info();
        }

        /// <summary>Vrati jen text hlasky (<see cref="Info.Message"/>), bez casu, oblasti a urovne;
        /// u hlasky zalozene bez textu <c>null</c>.</summary>
        /// <returns>Text hlasky.</returns>
        public override string ToString()
        {
            return Message;
        }
    }
}

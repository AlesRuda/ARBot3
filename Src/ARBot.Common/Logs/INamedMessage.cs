using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ARBot.Common.Logs
{
    /// <summary>
    /// Zprava, ktera nese jmeno sveho zdroje - napr. jmeno kamery u <c>CameraFrame</c> nebo IMU
    /// u <c>IMUState</c>. Odlisi tim zpravy tehoz <see cref="Message.MsgName"/> z ruznych zdroju:
    /// <c>RecordingTarget</c> (a pri oprave indexu <c>MessageIndex.Rebuild</c>) ho zapisuje do indexu
    /// zaznamu (<c>IndexEntry.Name</c>), takze zpravy jde rozlisit bez deserializace, a pouziva ho
    /// i telemetrie (<c>TelemetryTableBuilder</c>) a webovy nahled (<c>WebStatus</c>).
    /// </summary>
    public interface INamedMessage
    {
        /// <summary>Jmeno zdroje. <c>null</c> nebo prazdne = bez jmena (do indexu jde prazdny retezec).</summary>
        string Name { get; }
    }
}

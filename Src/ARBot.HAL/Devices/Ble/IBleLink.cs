using System;
using System.Threading;

namespace ARBot.HAL.Devices.Ble
{
    /// <summary>
    /// Spojeni Bluetooth LE se zarizenim, ktere vede bajtovy proud pres dve GATT charakteristiky:
    /// do jedne se zapisuje (write without response), z druhe chodi notifikace. Tak to dela BMS JBD
    /// (sluzba 0xFF00, zapis 0xFF02, notifikace 0xFF01 - doc/hardware.md, 22. 12. 2026).
    ///
    /// <para>Implementace je platformova (Linux: <c>ARBot.HALArmbian</c>, BlueZ pres D-Bus); nad ni
    /// sedi <see cref="BleUart"/>, ktery z toho udela <see cref="IUart"/> pro driver.</para>
    /// </summary>
    public interface IBleLink : IDisposable
    {
        /// <summary>Adresa zarizeni (<c>AA:BB:CC:DD:EE:FF</c>), pro hlasky.</summary>
        string Address { get; }

        /// <summary>Zda je spojeni navazane a prihlasene k notifikacim.</summary>
        bool IsConnected { get; }

        /// <summary>
        /// Rozpis posledniho pripojovani po fazich (napr. <c>"adapter 0,2 s, sken 0,8 s, connect
        /// 1,9 s"</c>) pro hlasku do Trace; prazdne, kdyz implementace nic nemeri. Plni se i pri
        /// neuspechu - podle nej je videt, kde pripojeni uvizlo.
        /// </summary>
        string ConnectDetail { get; }

        /// <summary>
        /// Navaze spojeni: najde zarizeni (kratky sken, kdyz ho system nezna), pripoji se, najde
        /// charakteristiky a prihlasi se k notifikacim. Blokuje; neuspech = vyjimka s duvodem.
        /// Vola se jen z jednoho vlakna (cteci vlakno senzoru).
        /// </summary>
        /// <param name="ct">Zruseni (zastaveni senzoru) - pak <see cref="OperationCanceledException"/>.</param>
        void Connect(CancellationToken ct);

        /// <summary>Ukonci spojeni; chyby pri odpojovani spolkne. Lze volat opakovane.</summary>
        void Disconnect();

        /// <summary>Zapise bajty do zapisove charakteristiky. Neuspech = vyjimka.</summary>
        void Write(byte[] data);

        /// <summary>
        /// Prisla notifikace (kus odpovedi, typicky do 20 B). Vola se z vlakna knihovny, ne
        /// z cteciho vlakna senzoru.
        /// </summary>
        event Action<byte[]> Received;

        /// <summary>Spojeni spadlo samo (zarizeni zmizelo, timeout dohledu). Z vlakna knihovny.</summary>
        event Action Disconnected;
    }
}

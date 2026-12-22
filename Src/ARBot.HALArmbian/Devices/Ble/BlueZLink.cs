using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ARBot.Common.Common;
using Tmds.DBus.Protocol;

namespace ARBot.HAL.Devices.Ble
{
    /// <summary>
    /// <see cref="IBleLink"/> pres BlueZ (system bus D-Bus, knihovna Tmds.DBus.Protocol - tataz verze,
    /// kterou pouziva Avalonia, aby se na Pi nepraly dve). Postup je tyz jako v overenem
    /// <c>deploy/bmsprobe_ble.py</c> (22. 12. 2026): adapter zapnout, kdyz je vypnuty; zarizeni,
    /// ktere BlueZ nezna, najit kratkym LE skenem; <c>Device1.Connect</c>; pockat na
    /// <c>ServicesResolved</c>; najit charakteristiky podle UUID; <c>StartNotify</c> a hodnoty brat
    /// ze signalu <c>PropertiesChanged</c>.
    ///
    /// <para><b>Adapter se hleda, ne pise natvrdo:</b> na Orange Pi 5 Ultra jsou dva uzly hci
    /// (hci0 pres SDIO, hci1 pres UART ttyS7) a bluetoothd pouziva hci1.</para>
    ///
    /// <para><b>Vypnuti adapteru:</b> kdyz ho zapnul tento objekt, pri <see cref="Dispose"/> ho
    /// zase vypne (vychozi stav na robotu je vypnuto). Mezi pokusy o spojeni ho nechava zapnuty.</para>
    ///
    /// <para>Prava: sluzba bezi jako uzivatel <c>ales</c> a vychozi politika BlueZ na D-Bus mu
    /// volani povoluje (overeno skriptem pod tymz uzivatelem).</para>
    /// </summary>
    public sealed class BlueZLink : IBleLink
    {
        private const string Bluez = "org.bluez";
        private const string IfAdapter = "org.bluez.Adapter1";
        private const string IfDevice = "org.bluez.Device1";
        private const string IfChar = "org.bluez.GattCharacteristic1";
        private const string IfProps = "org.freedesktop.DBus.Properties";
        private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(5);

        private readonly string writeUuid;
        private readonly string notifyUuid;
        private readonly TimeSpan scanTimeout;
        private readonly TimeSpan connectTimeout;
        private readonly object sync = new object();
        private DBusConnection conn;
        private IDisposable rxWatch;
        private IDisposable devWatch;
        private string adapterPath;
        private string devPath;
        private string rxPath;
        private string txPath;
        private bool poweredByUs;
        private volatile bool connected;
        private readonly List<string> faze = new List<string>();
        private DateTime fazeOd;

        /// <param name="address">Adresa zarizeni <c>AA:BB:CC:DD:EE:FF</c>.</param>
        /// <param name="writeUuid">Charakteristika pro zapis; vychozi 0xFF02 (BMS JBD).</param>
        /// <param name="notifyUuid">Charakteristika s notifikacemi; vychozi 0xFF01 (BMS JBD).</param>
        /// <param name="scanTimeout">Jak dlouho hledat zarizeni, ktere BlueZ nezna; vychozi 10 s.
        /// Zmereno 22. 12. 2026: BMS se najde za 0,2-1,9 s (15 pokusu), takze rezerva je ~5x; s pauzami
        /// <see cref="BleUart"/> (5-60 s) skenuje radio u trvale nedostupne BMS nejvys ~14 % casu.</param>
        /// <param name="connectTimeout">Strop na <c>Device1.Connect</c> a vyreseni sluzeb; vychozi 15 s.</param>
        public BlueZLink(string address,
                         string writeUuid = "0000ff02-0000-1000-8000-00805f9b34fb",
                         string notifyUuid = "0000ff01-0000-1000-8000-00805f9b34fb",
                         TimeSpan? scanTimeout = null, TimeSpan? connectTimeout = null)
        {
            Address = (address ?? throw new ArgumentNullException(nameof(address))).Trim().ToUpperInvariant();
            this.writeUuid = writeUuid.ToLowerInvariant();
            this.notifyUuid = notifyUuid.ToLowerInvariant();
            this.scanTimeout = scanTimeout ?? TimeSpan.FromSeconds(10);
            this.connectTimeout = connectTimeout ?? TimeSpan.FromSeconds(15);
        }

        /// <inheritdoc/>
        public string Address { get; }

        /// <inheritdoc/>
        public bool IsConnected => connected;

        /// <inheritdoc/>
        public string ConnectDetail
        {
            get { lock (faze) return string.Join(", ", faze); }
        }

        /// <inheritdoc/>
        public event Action<byte[]> Received;

        /// <inheritdoc/>
        public event Action Disconnected;

        /// <inheritdoc/>
        public void Connect(CancellationToken ct)
        {
            Disconnect();
            ConnectAsync(ct).GetAwaiter().GetResult();
        }

        /// <inheritdoc/>
        public void Write(byte[] data)
        {
            var c = conn;
            if (!connected || c == null || txPath == null)
                throw new InvalidOperationException("nepripojeno");
            MessageBuffer msg;
            using (var w = c.GetMessageWriter())
            {
                w.WriteMethodCallHeader(Bluez, txPath, IfChar, "WriteValue", "aya{sv}", MessageFlags.None);
                w.WriteArray(data);
                // "command" = write without response; BMS JBD jine u 0xFF02 nema.
                w.WriteDictionary(new[] { KeyValuePair.Create("type", VariantValue.String("command")) });
                msg = w.CreateMessage();
            }
            c.CallMethodAsync(msg).WaitAsync(CallTimeout).GetAwaiter().GetResult();
        }

        /// <inheritdoc/>
        public void Disconnect()
        {
            DBusConnection c;
            lock (sync)
            {
                connected = false;
                // Nejdriv odhlasit sledovani, at vlastni odpojeni nevypada jako ztrata spojeni.
                rxWatch?.Dispose();
                devWatch?.Dispose();
                rxWatch = devWatch = null;
                c = conn;
            }
            if (c == null) return;
            if (rxPath != null) Ignoruj(() => Call(c, rxPath, IfChar, "StopNotify"));
            if (devPath != null) Ignoruj(() => Call(c, devPath, IfDevice, "Disconnect"));
            rxPath = txPath = null;
        }

        /// <summary>Odpoji a zavre D-Bus; adapter vypne, jestli ho zapnul tento objekt.</summary>
        public void Dispose()
        {
            Disconnect();
            var c = conn;
            if (c != null && poweredByUs && adapterPath != null)
                Ignoruj(() => SetBool(c, adapterPath, IfAdapter, "Powered", false));
            poweredByUs = false;
            conn = null;
            c?.Dispose();
        }

        /// <summary>Uzavre fazi pripojovani a zapise jeji trvani do <see cref="ConnectDetail"/>.</summary>
        private void Faze(string nazev)
        {
            var ted = TimeBase.Now;
            lock (faze) faze.Add($"{nazev} {(ted - fazeOd).TotalSeconds:0.0} s");
            fazeOd = ted;
        }

        private async Task ConnectAsync(CancellationToken ct)
        {
            lock (faze) faze.Clear();
            fazeOd = TimeBase.Now;
            if (conn == null)
            {
                var c = new DBusConnection(DBusAddress.System);
                await c.ConnectAsync().ConfigureAwait(false);
                conn = c;
            }

            var objs = await ManagedObjects(ct).ConfigureAwait(false);
            adapterPath = objs.FirstOrDefault(o => o.Value.ContainsKey(IfAdapter)).Key
                          ?? throw new InvalidOperationException("v systemu neni adapter Bluetooth (bluetoothd bezi?)");
            if (!objs[adapterPath][IfAdapter].TryGetValue("Powered", out var pw) || !pw.GetBool())
            {
                await SetBoolAsync(conn, adapterPath, IfAdapter, "Powered", true).ConfigureAwait(false);
                poweredByUs = true;
                await CekejNa(async () => await GetBool(conn, adapterPath, IfAdapter, "Powered").ConfigureAwait(false),
                              TimeSpan.FromSeconds(5), "adapter se nezapnul", ct).ConfigureAwait(false);
                Faze("zapnuti adapteru");
            }

            devPath = adapterPath + "/dev_" + Address.Replace(':', '_');
            if (!objs.ContainsKey(devPath))
            {
                await Najdi(ct).ConfigureAwait(false);
                Faze("sken");
            }

            // Sledovat odpojeni uz pred Connect - BMS muze spojeni shodit hned.
            devWatch = await Watch(devPath, IfDevice, changed =>
            {
                if (changed.TryGetValue("Connected", out var v) && !v.GetBool()) Ztraceno();
            }).ConfigureAwait(false);

            try
            {
                await Call(conn, devPath, IfDevice, "Connect").WaitAsync(connectTimeout, ct).ConfigureAwait(false);
            }
            catch (DBusErrorReplyException ex) when (ex.ErrorName == "org.bluez.Error.AlreadyConnected")
            {
            }
            catch (TimeoutException)
            {
                throw new TimeoutException($"Device1.Connect nedobehl do {connectTimeout.TotalSeconds:0} s");
            }
            Faze("connect");

            await CekejNa(async () => await GetBool(conn, devPath, IfDevice, "ServicesResolved").ConfigureAwait(false),
                          connectTimeout, "sluzby GATT se nevyresily", ct).ConfigureAwait(false);
            Faze("sluzby");

            objs = await ManagedObjects(ct).ConfigureAwait(false);
            foreach (var (path, ifs) in objs)
            {
                if (!path.StartsWith(devPath + "/", StringComparison.Ordinal) || !ifs.TryGetValue(IfChar, out var p)) continue;
                var uuid = p.TryGetValue("UUID", out var u) ? u.GetString().ToLowerInvariant() : "";
                if (uuid == notifyUuid) rxPath = path;
                if (uuid == writeUuid) txPath = path;
            }
            if (rxPath == null || txPath == null)
                throw new InvalidOperationException($"zarizeni nema charakteristiky {notifyUuid} / {writeUuid} (je to BMS JBD?)");

            rxWatch = await Watch(rxPath, IfChar, changed =>
            {
                if (changed.TryGetValue("Value", out var v)) Received?.Invoke(v.GetArray<byte>());
            }).ConfigureAwait(false);
            await Call(conn, rxPath, IfChar, "StartNotify").WaitAsync(CallTimeout, ct).ConfigureAwait(false);
            // Chvili pockat, nez BMS notifikace opravdu posila: 22. 12. 2026 zustal prvni dotaz po
            // opetovnem pripojeni bez odpovedi; overena sonda deploy/bmsprobe_ble.py ceka 0,3 s.
            await Task.Delay(300, ct).ConfigureAwait(false);
            Faze("notifikace");
            connected = true;
        }

        /// <summary>LE sken, dokud BlueZ zarizeni nezna (nebo do <see cref="scanTimeout"/>).</summary>
        private async Task Najdi(CancellationToken ct)
        {
            MessageBuffer filtr;
            using (var w = conn.GetMessageWriter())
            {
                w.WriteMethodCallHeader(Bluez, adapterPath, IfAdapter, "SetDiscoveryFilter", "a{sv}", MessageFlags.None);
                w.WriteDictionary(new[] { KeyValuePair.Create("Transport", VariantValue.String("le")) });
                filtr = w.CreateMessage();
            }
            await conn.CallMethodAsync(filtr).WaitAsync(CallTimeout, ct).ConfigureAwait(false);
            try
            {
                await Call(conn, adapterPath, IfAdapter, "StartDiscovery").WaitAsync(CallTimeout, ct).ConfigureAwait(false);
            }
            catch (DBusErrorReplyException ex) when (ex.ErrorName == "org.bluez.Error.InProgress")
            {
            }
            try
            {
                var konec = TimeBase.Now + scanTimeout;
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    if ((await ManagedObjects(ct).ConfigureAwait(false)).ContainsKey(devPath)) return;
                    if (TimeBase.Now >= konec)
                        throw new TimeoutException(
                            $"{Address} se za {scanTimeout.TotalSeconds:0} s skenu neozvala (mimo dosah? nedrzi ji mobil?)");
                    await Task.Delay(250, ct).ConfigureAwait(false);
                }
            }
            finally
            {
                // await, ne Ignoruj: tady bezime na vlakne, ktere Tmds.DBus doruci odpoved, a
                // synchronni cekani ho zablokuje az do timeoutu (22. 12. 2026 dbus-monitor: odpoved
                // na StopDiscovery prisla hned, Connect az o 5 s pozdeji).
                var c = conn;
                await IgnorujAsync(() => Call(c, adapterPath, IfAdapter, "StopDiscovery")).ConfigureAwait(false);
            }
        }

        private void Ztraceno()
        {
            if (!connected) return;
            connected = false;
            Disconnected?.Invoke();
        }

        private async Task<IDisposable> Watch(string path, string iface, Action<Dictionary<string, VariantValue>> onChanged)
        {
            var rule = new MatchRule
            {
                Type = MessageType.Signal,
                Sender = Bluez,
                Path = path,
                Interface = IfProps,
                Member = "PropertiesChanged",
                Arg0 = iface,
            };
            return await conn.AddMatchAsync(rule,
                (Message m, object s) =>
                {
                    var r = m.GetBodyReader();
                    r.ReadString();
                    return r.ReadDictionaryOfStringToVariantValue();
                },
                (Exception ex, Dictionary<string, VariantValue> changed, object rs, object hs) =>
                {
                    if (ex == null && changed != null) onChanged(changed);
                },
                ObserverFlags.None, null, null, false).ConfigureAwait(false);
        }

        private async Task<Dictionary<string, Dictionary<string, Dictionary<string, VariantValue>>>> ManagedObjects(CancellationToken ct)
        {
            MessageBuffer msg;
            using (var w = conn.GetMessageWriter())
            {
                w.WriteMethodCallHeader(Bluez, "/", "org.freedesktop.DBus.ObjectManager", "GetManagedObjects", null, MessageFlags.None);
                msg = w.CreateMessage();
            }
            return await conn.CallMethodAsync(msg, (Message m, object s) =>
            {
                var r = m.GetBodyReader();
                var vysledek = new Dictionary<string, Dictionary<string, Dictionary<string, VariantValue>>>();
                ArrayEnd objekty = r.ReadDictionaryStart();
                while (r.HasNext(objekty))
                {
                    var path = r.ReadObjectPathAsString();
                    var ifs = new Dictionary<string, Dictionary<string, VariantValue>>();
                    ArrayEnd rozhrani = r.ReadDictionaryStart();
                    while (r.HasNext(rozhrani))
                    {
                        var iface = r.ReadString();
                        ifs[iface] = r.ReadDictionaryOfStringToVariantValue();
                    }
                    vysledek[path] = ifs;
                }
                return vysledek;
            }, null).WaitAsync(CallTimeout, ct).ConfigureAwait(false);
        }

        private static Task Call(DBusConnection c, string path, string iface, string member)
        {
            MessageBuffer msg;
            using (var w = c.GetMessageWriter())
            {
                w.WriteMethodCallHeader(Bluez, path, iface, member, null, MessageFlags.None);
                msg = w.CreateMessage();
            }
            return c.CallMethodAsync(msg);
        }

        private static Task SetBoolAsync(DBusConnection c, string path, string iface, string prop, bool value)
        {
            MessageBuffer msg;
            using (var w = c.GetMessageWriter())
            {
                w.WriteMethodCallHeader(Bluez, path, IfProps, "Set", "ssv", MessageFlags.None);
                w.WriteString(iface);
                w.WriteString(prop);
                w.WriteVariantBool(value);
                msg = w.CreateMessage();
            }
            return c.CallMethodAsync(msg).WaitAsync(CallTimeout);
        }

        private static Task SetBool(DBusConnection c, string path, string iface, string prop, bool value)
            => SetBoolAsync(c, path, iface, prop, value);

        private static Task<bool> GetBool(DBusConnection c, string path, string iface, string prop)
        {
            MessageBuffer msg;
            using (var w = c.GetMessageWriter())
            {
                w.WriteMethodCallHeader(Bluez, path, IfProps, "Get", "ss", MessageFlags.None);
                w.WriteString(iface);
                w.WriteString(prop);
                msg = w.CreateMessage();
            }
            return c.CallMethodAsync(msg, (Message m, object s) => m.GetBodyReader().ReadVariantValue().GetBool(), null)
                    .WaitAsync(CallTimeout);
        }

        private static async Task CekejNa(Func<Task<bool>> podminka, TimeSpan timeout, string chyba, CancellationToken ct)
        {
            var konec = TimeBase.Now + timeout;
            while (!await podminka().ConfigureAwait(false))
            {
                if (TimeBase.Now >= konec) throw new TimeoutException($"{chyba} do {timeout.TotalSeconds:0} s");
                await Task.Delay(100, ct).ConfigureAwait(false);
            }
        }

        /// <summary>Uklidove volani z async kodu; chyby se spolknou jako v <see cref="Ignoruj"/>.</summary>
        private static async Task IgnorujAsync(Func<Task> akce)
        {
            try { await akce().WaitAsync(CallTimeout).ConfigureAwait(false); }
            catch (Exception) { }
        }

        /// <summary>
        /// Uklidove volani: chyby (zarizeni uz odpojene, D-Bus zavreny) se spolknou. ⚠️ Jen ze
        /// synchronniho kodu (cteci vlakno senzoru, Dispose), nikdy z pokracovani async metody -
        /// tam muze bezet na vlakne D-Bus a zablokovat si vlastni odpoved (viz <see cref="Najdi"/>).
        /// </summary>
        private static void Ignoruj(Func<Task> akce)
        {
            try { akce().WaitAsync(CallTimeout).GetAwaiter().GetResult(); }
            catch (Exception) { }
        }
    }
}

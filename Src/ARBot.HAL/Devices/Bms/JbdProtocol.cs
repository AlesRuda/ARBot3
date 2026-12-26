// Shared copy: CellLedger (the author's BMS app, a private repository for now) uses this file
// unchanged except for the namespace line. Carry changes to frames, checksum or parsing over to
// the copy; the copy's header names the ARBot3 commit it was taken from.
//
// Language: English, unlike the rest of ARBot3, so that the copy needs no translation
// (author 2026-12-26). Errors are returned as codes (JbdError), not as text: the ARBot3 driver
// JbdBms composes its own Czech message for Trace (author 2026-12-27).
#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace ARBot.HAL.Devices.Bms
{
    /// <summary>Result of searching the received bytes for a response frame.</summary>
    public enum JbdExtractResult
    {
        /// <summary>The frame is not complete yet; read more bytes.</summary>
        NeedMoreData,
        /// <summary>A valid frame (checksum matches, status 0).</summary>
        Frame,
        /// <summary>A bad frame (checksum, error status); it was consumed, the reason is in the error.</summary>
        Error,
    }

    /// <summary>
    /// Why a response or its data was rejected. Which fields of <see cref="JbdError"/> carry a value
    /// is stated per code; the others are 0.
    /// </summary>
    public enum JbdErrorCode
    {
        /// <summary>No error.</summary>
        None,
        /// <summary>The response checksum does not match. <see cref="JbdError.Register"/>.</summary>
        BadChecksum,
        /// <summary>
        /// The BMS answered with a non-zero status. <see cref="JbdError.Register"/>,
        /// <see cref="JbdError.Value"/> = the status byte.
        /// </summary>
        ErrorStatus,
        /// <summary>
        /// Basic info (register 0x03) is shorter than its fixed part.
        /// <see cref="JbdError.Length"/> = data length.
        /// </summary>
        BasicTooShort,
        /// <summary>
        /// Basic info: cell count outside 1..<see cref="JbdProtocol.MaxCells"/>.
        /// <see cref="JbdError.Value"/> = the cell count.
        /// </summary>
        InvalidCellCount,
        /// <summary>
        /// Basic info: more than <see cref="JbdProtocol.MaxSensors"/> temperature sensors, or their
        /// values do not fit into the data. <see cref="JbdError.Value"/> = sensor count,
        /// <see cref="JbdError.Length"/> = data length.
        /// </summary>
        InvalidSensorCount,
        /// <summary>Basic info: state of charge above 100 %. <see cref="JbdError.Value"/> = the value.</summary>
        InvalidSoc,
        /// <summary>
        /// Cell voltages (register 0x04): data length is not 2 B per cell.
        /// <see cref="JbdError.Length"/> = data length, <see cref="JbdError.Value"/> = expected cell count.
        /// </summary>
        CellDataLength,
    }

    /// <summary>
    /// A rejected response: the code and the numbers needed to describe it. No text on purpose;
    /// the caller composes its own message (see the file header). <c>default</c> = no error.
    /// </summary>
    /// <param name="Code">What was wrong.</param>
    /// <param name="Register">Register of the rejected response (set for every code except None).</param>
    /// <param name="Value">Status byte, cell count, sensor count or state of charge; see <see cref="JbdErrorCode"/>.</param>
    /// <param name="Length">Data length [B]; see <see cref="JbdErrorCode"/>.</param>
    public readonly record struct JbdError(JbdErrorCode Code, byte Register, int Value = 0, int Length = 0);

    /// <summary>A valid BMS response: register and data.</summary>
    public readonly struct JbdFrame
    {
        /// <summary>Creates a frame from its parts.</summary>
        public JbdFrame(byte reg, byte status, byte[] data) { Reg = reg; Status = status; Data = data; }
        /// <summary>Register the response belongs to.</summary>
        public byte Reg { get; }
        /// <summary>Status byte; always 0 for a frame returned by <see cref="JbdProtocol.TryExtract"/>.</summary>
        public byte Status { get; }
        /// <summary>Data between the length byte and the checksum.</summary>
        public byte[] Data { get; }
    }

    /// <summary>
    /// Register 0x03 (basic info) parsed. Byte offsets are listed at
    /// <see cref="JbdProtocol.TryParseBasic"/>. Cell voltages are a separate register (0x04),
    /// see <see cref="JbdProtocol.TryParseCells"/>.
    /// </summary>
    public sealed class JbdBasicInfo
    {
        /// <summary>Pack voltage [V] (bytes 0-1, 10 mV).</summary>
        public double PackVoltage { get; init; }
        /// <summary>Current [A], positive = charging (JBD convention; bytes 2-3, signed, 10 mA).</summary>
        public double Current { get; init; }
        /// <summary>Remaining capacity [Ah] from the BMS charge counting (bytes 4-5, 10 mAh).</summary>
        public double RemainingAh { get; init; }
        /// <summary>Nominal capacity [Ah] as set in the BMS (bytes 6-7, 10 mAh).</summary>
        public double NominalAh { get; init; }
        /// <summary>Cycle count (bytes 8-9).</summary>
        public int Cycles { get; init; }
        /// <summary>
        /// Cells being balanced, bit 0 = cell 1 (bytes 12-15: the low word is cells 1-16, the high
        /// word cells 17-32).
        /// </summary>
        public uint BalanceMask { get; init; }
        /// <summary>
        /// Protection flags as raw register bits (bytes 16-17): 0 cell overvoltage, 1 cell
        /// undervoltage, 2 pack overvoltage, 3 pack undervoltage, 4 charge overtemperature,
        /// 5 charge undertemperature, 6 discharge overtemperature, 7 discharge undertemperature,
        /// 8 charge overcurrent, 9 discharge overcurrent, 10 short circuit, 11 front-end error,
        /// 12 FETs locked by software (as ARBot3 BmsProtection, whose values are these bits).
        /// </summary>
        public ushort ProtectionFlags { get; init; }
        /// <summary>State of charge [%] 0-100 (byte 19).</summary>
        public int SocPercent { get; init; }
        /// <summary>Charge FET on (byte 20, bit 0).</summary>
        public bool ChargeFetOn { get; init; }
        /// <summary>Discharge FET on (byte 20, bit 1).</summary>
        public bool DischargeFetOn { get; init; }
        /// <summary>Sensor temperatures [deg C] (from byte 23, 2 B each, 0.1 K).</summary>
        public double[] Temperatures { get; init; } = [];
        /// <summary>Cell count (byte 21); pass it to <see cref="JbdProtocol.TryParseCells"/>.</summary>
        public int CellCount { get; init; }
    }

    /// <summary>
    /// JBD (Jiabaida) BMS protocol over bytes, without a port, so it is testable without hardware
    /// (ARBot3 doc/plan-bms-jbd.md). READ only: requests 0x03 (basic info) and 0x04 (cell voltages).
    ///
    /// <para>Request frame <c>DD A5 reg 00 chkH chkL 77</c>, response <c>DD reg status length data
    /// chkH chkL 77</c>; checksum = <c>0x10000 - sum</c> of the bytes after the register (for a
    /// request <c>reg</c> and <c>00</c>, for a response status, length and data). The data layout
    /// is from public documentation; 0x03 and 0x04 were checked against a DP04S007 board 2.1 over
    /// Bluetooth LE on 2026-12-22 (ARBot3 doc/hardware.md, battery section).</para>
    /// </summary>
    public static class JbdProtocol
    {
        /// <summary>First byte of every frame.</summary>
        public const byte Start = 0xDD;
        /// <summary>Last byte of every frame.</summary>
        public const byte End = 0x77;
        /// <summary>Second byte of a read request (a response has the register there).</summary>
        public const byte ReadCmd = 0xA5;
        /// <summary>Register with basic info (voltage, current, capacity, SOC, protections, temperatures).</summary>
        public const byte RegBasic = 0x03;
        /// <summary>Register with cell voltages.</summary>
        public const byte RegCells = 0x04;
        /// <summary>UART baud rate of JBD boards (8N1).</summary>
        public const int BaudRate = 9600;
        /// <summary>Length of a read request [B].</summary>
        public const int RequestLength = 7;
        /// <summary>Longest accepted data part [B]; a longer "length" means 0xDD was not a frame start.</summary>
        public const int MaxDataLength = 64;
        /// <summary>Highest accepted cell count.</summary>
        public const int MaxCells = 32;
        /// <summary>Highest accepted temperature sensor count.</summary>
        public const int MaxSensors = 8;
        private const int BasicMinLength = 23;

        /// <summary>Request to read register <paramref name="reg"/>.</summary>
        public static byte[] ReadRequest(byte reg)
        {
            var b = new byte[] { Start, ReadCmd, reg, 0x00, 0, 0, End };
            ushort chk = Checksum(b, 2, 2);
            b[4] = (byte)(chk >> 8);
            b[5] = (byte)chk;
            return b;
        }

        /// <summary>JBD checksum: <c>0x10000 - sum</c> of bytes <c>b[from .. from+count)</c>.</summary>
        public static ushort Checksum(IReadOnlyList<byte> b, int from, int count)
        {
            int sum = 0;
            for (int i = from; i < from + count; i++) sum += b[i];
            return (ushort)(0x10000 - sum);
        }

        /// <summary>
        /// Finds the first response in <paramref name="buffer"/>. Drops garbage before <c>0xDD</c>,
        /// the echo of our own request (some RS485 converters) and "starts" with a nonsensical length
        /// (a <c>0xDD</c> byte inside data). A returned frame and a bad one are both removed from the
        /// buffer.
        /// </summary>
        public static JbdExtractResult TryExtract(List<byte> buffer, out JbdFrame frame, out JbdError error)
        {
            frame = default;
            error = default;
            while (true)
            {
                int start = buffer.IndexOf(Start);
                if (start < 0) { buffer.Clear(); return JbdExtractResult.NeedMoreData; }
                if (start > 0) buffer.RemoveRange(0, start);
                if (buffer.Count < 4) return JbdExtractResult.NeedMoreData;

                if (buffer[1] == ReadCmd)
                {
                    // Request echo (DD A5 reg 00 chk chk 77): a response has the register here.
                    if (buffer.Count < RequestLength) return JbdExtractResult.NeedMoreData;
                    buffer.RemoveRange(0, RequestLength);
                    continue;
                }

                byte reg = buffer[1];
                byte status = buffer[2];
                int len = buffer[3];
                if (len > MaxDataLength)
                {
                    buffer.RemoveAt(0);   // 0xDD was not a frame start
                    continue;
                }

                int total = 4 + len + 3;
                if (buffer.Count < total) return JbdExtractResult.NeedMoreData;
                if (buffer[total - 1] != End)
                {
                    buffer.RemoveAt(0);
                    continue;
                }

                ushort received = (ushort)((buffer[4 + len] << 8) | buffer[5 + len]);
                ushort computed = Checksum(buffer, 2, 2 + len);
                byte[] data = buffer.GetRange(4, len).ToArray();
                buffer.RemoveRange(0, total);

                if (received != computed)
                {
                    error = new JbdError(JbdErrorCode.BadChecksum, reg);
                    return JbdExtractResult.Error;
                }
                if (status != 0)
                {
                    error = new JbdError(JbdErrorCode.ErrorStatus, reg, Value: status);
                    return JbdExtractResult.Error;
                }
                frame = new JbdFrame(reg, status, data);
                return JbdExtractResult.Frame;
            }
        }

        /// <summary>
        /// Parses the data of register 0x03 (without cell voltages). Big-endian: 0-1 pack voltage,
        /// 2-3 current, 4-5 remaining and 6-7 nominal capacity, 8-9 cycles, 10-11 manufacturing date
        /// (not used), 12-15 balancing, 16-17 protections, 18 software version (not used), 19 state of
        /// charge, 20 FETs, 21 cell count, 22 sensor count, from 23 temperatures. Bytes after the
        /// temperatures are ignored (newer firmware sends 9 more, their meaning is not checked).
        /// </summary>
        public static bool TryParseBasic(byte[]? data, [NotNullWhen(true)] out JbdBasicInfo? info, out JbdError error)
        {
            info = null;
            error = default;
            if (data == null || data.Length < BasicMinLength)
            {
                error = new JbdError(JbdErrorCode.BasicTooShort, RegBasic, Length: data?.Length ?? 0);
                return false;
            }
            int cells = data[21];
            int sensors = data[22];
            if (cells < 1 || cells > MaxCells)
            {
                error = new JbdError(JbdErrorCode.InvalidCellCount, RegBasic, Value: cells);
                return false;
            }
            if (sensors > MaxSensors || data.Length < BasicMinLength + 2 * sensors)
            {
                error = new JbdError(JbdErrorCode.InvalidSensorCount, RegBasic, Value: sensors, Length: data.Length);
                return false;
            }
            int soc = data[19];
            if (soc > 100)
            {
                error = new JbdError(JbdErrorCode.InvalidSoc, RegBasic, Value: soc);
                return false;
            }

            var t = new double[sensors];
            for (int i = 0; i < sensors; i++) t[i] = (U16(data, BasicMinLength + 2 * i) - 2731) / 10.0;
            info = new JbdBasicInfo
            {
                PackVoltage = U16(data, 0) * 0.01,
                Current = (short)U16(data, 2) * 0.01,
                RemainingAh = U16(data, 4) * 0.01,
                NominalAh = U16(data, 6) * 0.01,
                Cycles = U16(data, 8),
                BalanceMask = (uint)U16(data, 12) | ((uint)U16(data, 14) << 16),
                ProtectionFlags = (ushort)U16(data, 16),
                SocPercent = soc,
                ChargeFetOn = (data[20] & 0x01) != 0,
                DischargeFetOn = (data[20] & 0x02) != 0,
                Temperatures = t,
                CellCount = cells,
            };
            return true;
        }

        /// <summary>
        /// Parses the data of register 0x04: 2 B per cell in mV, cell 1 first. <paramref name="cellCount"/>
        /// comes from register 0x03 (<see cref="JbdBasicInfo.CellCount"/>).
        /// </summary>
        public static bool TryParseCells(byte[]? data, int cellCount, [NotNullWhen(true)] out double[]? voltages, out JbdError error)
        {
            voltages = null;
            error = default;
            if (data == null || cellCount < 1 || data.Length != 2 * cellCount)
            {
                error = new JbdError(JbdErrorCode.CellDataLength, RegCells, Value: cellCount, Length: data?.Length ?? 0);
                return false;
            }
            voltages = new double[cellCount];
            for (int i = 0; i < cellCount; i++) voltages[i] = U16(data, 2 * i) * 0.001;
            return true;
        }

        private static int U16(byte[] d, int i) => (d[i] << 8) | d[i + 1];
    }
}

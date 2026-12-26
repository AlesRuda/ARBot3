// Shared copy: CellLedger (the author's BMS app, a private repository for now) uses this file
// unchanged except for the namespace line. Carry changes to frames, checksum or parsing over to
// the copy; the copy's header names the ARBot3 commit it was taken from.
//
// Language: English, unlike the rest of ARBot3, so that the copy needs no translation
// (author 2026-12-26).
#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace ARBot.HAL.Tests
{
    /// <summary>
    /// Test data for the JBD protocol: frame builder, register 0x03 data builder and frames captured
    /// from a real BMS. The checksum in <see cref="Frame"/> is computed SEPARATELY from the production
    /// code, so a mistake in <c>JbdProtocol.Checksum</c> does not cancel out.
    /// </summary>
    internal static class JbdTestData
    {
        /// <summary>BMS response: DD reg status len data chkH chkL 77, checksum = 0x10000 - sum(status, length, data).</summary>
        internal static byte[] Frame(byte reg, byte[] data, byte status = 0)
        {
            int sum = status + data.Length + data.Sum(b => b);
            int chk = (0x10000 - sum) & 0xFFFF;
            return new byte[] { 0xDD, reg, status, (byte)data.Length }
                .Concat(data).Concat(new[] { (byte)(chk >> 8), (byte)chk, (byte)0x77 }).ToArray();
        }

        /// <summary>Register 0x03 data (big-endian) with the given values.</summary>
        internal static byte[] BasicData(double packVoltageV = 13.16, double currentA = -4.3, double remainingAh = 9.6,
            double nominalAh = 15.0, int cycles = 12, int balanceMask = 0, int protection = 0, int soc = 64,
            int fets = 0x03, int cells = 4, double[]? temperaturesC = null)
        {
            temperaturesC ??= new[] { 24.5 };
            var d = new List<byte>();
            void U16(int v) { d.Add((byte)(v >> 8)); d.Add((byte)v); }
            U16((int)Math.Round(packVoltageV * 100));
            U16((ushort)(short)Math.Round(currentA * 100));
            U16((int)Math.Round(remainingAh * 100));
            U16((int)Math.Round(nominalAh * 100));
            U16(cycles);
            U16(0x5A21);                 // manufacturing date - not used
            U16(balanceMask & 0xFFFF);
            U16(balanceMask >> 16);
            U16(protection);
            d.Add(0x10);                 // software version
            d.Add((byte)soc);
            d.Add((byte)fets);
            d.Add((byte)cells);
            d.Add((byte)temperaturesC.Length);
            foreach (var t in temperaturesC) U16((int)Math.Round(t * 10) + 2731);
            return d.ToArray();
        }

        // Real responses of the BMS in the ARBot3 robot (JBD-DP04S007, board 2.1, 0x05 returns
        // "DP04S007L4S60A"), captured on 2026-12-22 over Bluetooth LE (ARBot3 deploy/bmsprobe_ble.py);
        // the protocol is the same as over UART, which could not be captured because the converter
        // was destroyed (ARBot3 doc/hardware.md). The 0x03 data has 34 B: 9 B more after the
        // temperature (newer JBD firmware), their meaning is not checked and the parser ignores them.
        // The Pi was running and nothing was charging -> negative current = discharging.

        /// <summary>Real response to 0x03 from a DP04S007 (see the comment above).</summary>
        internal static readonly byte[] RealBasicFrame =
        {
            0xDD, 0x03, 0x00, 0x22, 0x05, 0x1C, 0xFF, 0xD1, 0x09, 0x03, 0x17, 0x70, 0x00, 0x00, 0x35, 0x36,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x35, 0x26, 0x03, 0x04, 0x01, 0x0B, 0x99, 0x00, 0x00, 0x00,
            0x17, 0x70, 0x09, 0x03, 0x01, 0xDD, 0xFA, 0x77, 0x77,
        };

        /// <summary>Real response to 0x04 from the same BMS, captured together with <see cref="RealBasicFrame"/>.</summary>
        internal static readonly byte[] RealCellsFrame =
            { 0xDD, 0x04, 0x00, 0x08, 0x0C, 0xC6, 0x0C, 0xC6, 0x0C, 0xC5, 0x0C, 0xC5, 0xFC, 0xB2, 0x77 };
    }
}

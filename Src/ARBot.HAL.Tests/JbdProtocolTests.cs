// Shared copy: CellLedger (the author's BMS app, a private repository for now) uses this file
// unchanged except for the namespace line and the using of the protocol's namespace. Carry
// changes to frames, checksum or parsing over to the copy; the copy's header names the ARBot3
// commit it was taken from.
//
// Language: English, unlike the rest of ARBot3, so that the copy needs no translation
// (author 2026-12-26).
#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ARBot.HAL.Devices.Bms;

namespace ARBot.HAL.Tests
{
    /// <summary>
    /// JBD BMS protocol over bytes (ARBot3 doc/plan-bms-jbd.md). Fixed vectors (requests, the 0x04
    /// response) are computed by hand; other frames come from <see cref="JbdTestData.Frame"/>, whose
    /// checksum is computed separately from the production code.
    /// </summary>
    public class JbdProtocolTests
    {
        [Test]
        public void Requests_ExactBytes()
        {
            Assert.That(JbdProtocol.ReadRequest(JbdProtocol.RegBasic),
                        Is.EqualTo(new byte[] { 0xDD, 0xA5, 0x03, 0x00, 0xFF, 0xFD, 0x77 }));
            Assert.That(JbdProtocol.ReadRequest(JbdProtocol.RegCells),
                        Is.EqualTo(new byte[] { 0xDD, 0xA5, 0x04, 0x00, 0xFF, 0xFC, 0x77 }));
        }

        [Test]
        public void Frame_FixedCellVector_IsExtracted()
        {
            // 4 cells of 3290 mV (0x0CDA); checksum 0x10000 - (0+8+4*(0x0C+0xDA)) = 0xFC60, by hand.
            var buf = new List<byte> { 0xDD, 0x04, 0x00, 0x08, 0x0C, 0xDA, 0x0C, 0xDA, 0x0C, 0xDA, 0x0C, 0xDA, 0xFC, 0x60, 0x77 };

            var v = JbdProtocol.TryExtract(buf, out var r, out _);

            Assert.That(v, Is.EqualTo(JbdExtractResult.Frame));
            Assert.That(r.Reg, Is.EqualTo(0x04));
            Assert.That(r.Data.Length, Is.EqualTo(8));
            Assert.That(buf, Is.Empty, "the frame is consumed from the buffer");
        }

        [Test]
        public void Frame_Incomplete_NeedsMoreData()
        {
            var whole = JbdTestData.Frame(0x04, new byte[] { 0x0C, 0xDA });
            var buf = whole.Take(5).ToList();
            Assert.That(JbdProtocol.TryExtract(buf, out _, out _), Is.EqualTo(JbdExtractResult.NeedMoreData));
            buf.AddRange(whole.Skip(5));
            Assert.That(JbdProtocol.TryExtract(buf, out _, out _), Is.EqualTo(JbdExtractResult.Frame));
        }

        [Test]
        public void Frame_GarbageBeforeStart_IsDropped()
        {
            var buf = new List<byte> { 0x00, 0x13, 0x77 };
            buf.AddRange(JbdTestData.Frame(0x04, new byte[] { 0x0C, 0xDA }));
            Assert.That(JbdProtocol.TryExtract(buf, out var r, out _), Is.EqualTo(JbdExtractResult.Frame));
            Assert.That(r.Reg, Is.EqualTo(0x04));
        }

        [Test]
        public void Frame_RequestEcho_IsSkipped()
        {
            var buf = JbdProtocol.ReadRequest(JbdProtocol.RegCells).ToList();
            buf.AddRange(JbdTestData.Frame(0x04, new byte[] { 0x0C, 0xDA }));
            Assert.That(JbdProtocol.TryExtract(buf, out var r, out _), Is.EqualTo(JbdExtractResult.Frame));
            Assert.That(r.Reg, Is.EqualTo(0x04));
        }

        [Test]
        public void Frame_DDInsideData_BadLength_DoesNotWait()
        {
            // Lost frame start: "... 0C DD FF ..." remains - 0xFF as a length is above MaxDataLength.
            var buf = new List<byte> { 0xDD, 0x0C, 0x00, 0xFF, 0x01 };
            buf.AddRange(JbdTestData.Frame(0x03, JbdTestData.BasicData()));
            Assert.That(JbdProtocol.TryExtract(buf, out var r, out _), Is.EqualTo(JbdExtractResult.Frame));
            Assert.That(r.Reg, Is.EqualTo(0x03));
        }

        [Test]
        public void Frame_BadChecksum_IsError()
        {
            var b = JbdTestData.Frame(0x04, new byte[] { 0x0C, 0xDA });
            b[4] ^= 0x01;
            var buf = b.ToList();
            Assert.That(JbdProtocol.TryExtract(buf, out _, out var error), Is.EqualTo(JbdExtractResult.Error));
            Assert.That(error, Is.EqualTo(new JbdError(JbdErrorCode.BadChecksum, 0x04)));
            Assert.That(buf, Is.Empty, "a bad frame is consumed, it does not stay stuck");
        }

        [Test]
        public void Frame_ErrorStatus_IsError()
        {
            var buf = JbdTestData.Frame(0x03, Array.Empty<byte>(), status: 0x80).ToList();
            Assert.That(JbdProtocol.TryExtract(buf, out _, out var error), Is.EqualTo(JbdExtractResult.Error));
            Assert.That(error, Is.EqualTo(new JbdError(JbdErrorCode.ErrorStatus, 0x03, Value: 0x80)));
        }

        [Test]
        public void Basic_ParsesValues()
        {
            bool ok = JbdProtocol.TryParseBasic(
                JbdTestData.BasicData(packVoltageV: 13.16, currentA: -4.3, remainingAh: 9.6, nominalAh: 15, cycles: 12,
                                      balanceMask: 0x0001_0005, protection: 0x0002, soc: 64, fets: 0x01, cells: 4,
                                      temperaturesC: new[] { 24.5, -3.0 }),
                out var info, out var error);

            Assert.That(ok, Is.True, error.ToString());
            Assert.That(info, Is.Not.Null);
            Assert.That(error, Is.EqualTo(default(JbdError)));
            Assert.Multiple(() =>
            {
                Assert.That(info!.CellCount, Is.EqualTo(4));
                Assert.That(info.PackVoltage, Is.EqualTo(13.16).Within(1e-9));
                Assert.That(info.Current, Is.EqualTo(-4.3).Within(1e-9), "the current is signed");
                Assert.That(info.RemainingAh, Is.EqualTo(9.6).Within(1e-9));
                Assert.That(info.NominalAh, Is.EqualTo(15).Within(1e-9));
                Assert.That(info.Cycles, Is.EqualTo(12));
                Assert.That(info.BalanceMask, Is.EqualTo(0x0001_0005u), "low word = cells 1-16, high = 17-32");
                Assert.That(info.ProtectionFlags, Is.EqualTo((ushort)0x0002), "bit 1 = cell undervoltage");
                Assert.That(info.SocPercent, Is.EqualTo(64));
                Assert.That(info.ChargeFetOn, Is.True);
                Assert.That(info.DischargeFetOn, Is.False);
                Assert.That(info.Temperatures, Is.EqualTo(new[] { 24.5, -3.0 }).Within(1e-9), "0.1 K - 273.1");
            });
        }

        [TestCase(0, TestName = "Basic_ZeroCells_Rejected")]
        [TestCase(33, TestName = "Basic_TooManyCells_Rejected")]
        public void Basic_InvalidCellCount(int cells)
        {
            Assert.That(JbdProtocol.TryParseBasic(JbdTestData.BasicData(cells: cells), out _, out var error), Is.False);
            Assert.That(error, Is.EqualTo(new JbdError(JbdErrorCode.InvalidCellCount, 0x03, Value: cells)));
        }

        [Test]
        public void Basic_SocAbove100_Rejected()
        {
            Assert.That(JbdProtocol.TryParseBasic(JbdTestData.BasicData(soc: 101), out _, out var error), Is.False);
            Assert.That(error, Is.EqualTo(new JbdError(JbdErrorCode.InvalidSoc, 0x03, Value: 101)));
        }

        [Test]
        public void Basic_ShortData_Rejected()
        {
            Assert.That(JbdProtocol.TryParseBasic(new byte[10], out _, out var error), Is.False);
            Assert.That(error, Is.EqualTo(new JbdError(JbdErrorCode.BasicTooShort, 0x03, Length: 10)));
        }

        [Test]
        public void Basic_MissingTemperatures_Rejected()
        {
            var d = JbdTestData.BasicData(temperaturesC: new[] { 20.0, 21.0 });
            Assert.That(JbdProtocol.TryParseBasic(d.Take(d.Length - 2).ToArray(), out _, out var error), Is.False);
            Assert.That(error, Is.EqualTo(new JbdError(JbdErrorCode.InvalidSensorCount, 0x03, Value: 2, Length: 25)));
        }

        [Test]
        public void Cells_ParsesVoltages()
        {
            bool ok = JbdProtocol.TryParseCells(new byte[] { 0x0C, 0xDA, 0x0C, 0xD0 }, 2, out var v, out _);
            Assert.That(ok, Is.True);
            Assert.That(v, Is.EqualTo(new[] { 3.290, 3.280 }).Within(1e-9));
        }

        [Test]
        public void Cells_CountDiffersFromBasic_Rejected()
        {
            Assert.That(JbdProtocol.TryParseCells(new byte[] { 0x0C, 0xDA }, 4, out _, out var error), Is.False);
            Assert.That(error, Is.EqualTo(new JbdError(JbdErrorCode.CellDataLength, 0x04, Value: 4, Length: 2)));
        }

        [Test]
        public void RealFrame_DP04S007_Basic()
        {
            var buf = JbdTestData.RealBasicFrame.ToList();
            Assert.That(JbdProtocol.TryExtract(buf, out var r, out var error), Is.EqualTo(JbdExtractResult.Frame), error.ToString());
            Assert.That(buf, Is.Empty);

            Assert.That(JbdProtocol.TryParseBasic(r.Data, out var info, out error), Is.True, error.ToString());
            Assert.Multiple(() =>
            {
                Assert.That(r.Data.Length, Is.EqualTo(34), "9 B more after the temperature");
                Assert.That(info!.CellCount, Is.EqualTo(4));
                Assert.That(info.PackVoltage, Is.EqualTo(13.08).Within(1e-9));
                Assert.That(info.Current, Is.EqualTo(-0.47).Within(1e-9));
                Assert.That(info.RemainingAh, Is.EqualTo(23.07).Within(1e-9));
                Assert.That(info.NominalAh, Is.EqualTo(60.0).Within(1e-9));
                Assert.That(info.Cycles, Is.EqualTo(0));
                Assert.That(info.BalanceMask, Is.EqualTo(0u));
                Assert.That(info.ProtectionFlags, Is.EqualTo((ushort)0));
                Assert.That(info.SocPercent, Is.EqualTo(38));
                Assert.That(info.ChargeFetOn, Is.True);
                Assert.That(info.DischargeFetOn, Is.True);
                Assert.That(info.Temperatures, Is.EqualTo(new[] { 23.8 }).Within(1e-9));
            });
        }

        [Test]
        public void RealFrame_DP04S007_Cells()
        {
            var buf = JbdTestData.RealCellsFrame.ToList();
            Assert.That(JbdProtocol.TryExtract(buf, out var r, out var error), Is.EqualTo(JbdExtractResult.Frame), error.ToString());
            Assert.That(JbdProtocol.TryParseCells(r.Data, 4, out var v, out error), Is.True, error.ToString());
            Assert.That(v, Is.EqualTo(new[] { 3.270, 3.270, 3.269, 3.269 }).Within(1e-9));
        }
    }
}

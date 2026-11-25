using System;
using System.Collections.Generic;
using ARBot.Common.Devices;
using ARBot.Common.Models;
using ARBot.HAL;
using ARBot.Robot;
using NUnit.Framework;

namespace ARBot.Runtime.Tests
{
    /// <summary>
    /// Velocity aiding VN100 (<see cref="VnVelocityAiding"/>, faze 5, tema hw-vn100-vpe-ladeni): rychlost
    /// z kol do registru 50 nejvys 5x za sekundu, pri tichu kol 1 s a pri zastaveni nula.
    /// </summary>
    [TestFixture]
    public class VnVelocityAidingTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 11, 25, 12, 0, 0);

        private sealed class FakeVn : IVnTuning
        {
            public readonly List<double> Zapisy = new List<double>();
            public void SetVelocityAiding(double forwardMps) => Zapisy.Add(forwardMps);
            public IReadOnlyList<(int Register, double[] Values)> ReadRegisters(IEnumerable<int> registers)
                => new List<(int, double[])>();
        }

        private static MotorStateBase Kola(DateTime t, double v)
            => new MotorStateBase(false, 0, 0, 12, 0, 0, v, v) { TimeStamp = t };

        [Test]
        public void ZapisujeRychlostZKol_Nejvys5Hz()
        {
            var vn = new FakeVn();
            var a = new VnVelocityAiding(vn);
            for (int i = 0; i < 91; i++) a.Process(Kola(T0.AddSeconds(i * 0.011), 1.5));
            Assert.That(vn.Zapisy.Count, Is.InRange(4, 6), "1 s kol 91 Hz -> ~5 zapisu");
            Assert.That(vn.Zapisy, Is.All.EqualTo(1.5));
        }

        [Test]
        public void TichoKol_ZapiseNulu()
        {
            var vn = new FakeVn();
            var a = new VnVelocityAiding(vn);
            a.Process(Kola(T0, 1.2));
            a.Process(new IMUState { TimeStamp = T0.AddSeconds(0.5) });
            Assert.That(vn.Zapisy, Is.EqualTo(new[] { 1.2 }));
            a.Process(new IMUState { TimeStamp = T0.AddSeconds(1.2) });
            a.Process(new IMUState { TimeStamp = T0.AddSeconds(1.3) });
            Assert.That(vn.Zapisy, Is.EqualTo(new[] { 1.2, 0.0 }), "nula jen jednou");
        }
    }
}

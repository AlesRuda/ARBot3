using System;
using System.Diagnostics;
using System.Globalization;
using ARBot.Common.Fusion;
using MathNet.Numerics.LinearAlgebra;

namespace ARBot.Analyze
{
    /// <summary>
    /// <b>Cena kroku EKF podle rozmeru stavu</b> (prikaz <c>ekfbench</c>, krok A0-10 specifikace
    /// doc/plan-ekf-faze5-naklony.md): <see cref="Ekf.PredictStep"/> a <see cref="Ekf.UpdateStep"/>
    /// se skalarnim merenim nad syntetickym linearnim modelem rozmeru n. Meri jen pomer cen mezi
    /// rozmery na TOMHLE stroji; na Orange Pi to nerika nic absolutniho (tam az citace fuze v PerfMsg).
    /// </summary>
    public static class EkfBenchReport
    {
        private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        private sealed class Model : Ekf
        {
            private readonly Matrix<double> f, q;
            public Model(int n) : base(Vector<double>.Build.Dense(n, 0.1), Matrix<double>.Build.DenseIdentity(n))
            {
                f = Matrix<double>.Build.DenseIdentity(n);
                for (int i = 0; i + 1 < n; i++) f[i, i + 1] = 0.01;
                q = Matrix<double>.Build.DenseDiagonal(n, 1e-4);
            }
            protected override Vector<double> PredictState(Vector<double> x, double dt) => f * x;
            protected override Matrix<double> JacobianF(Vector<double> x, double dt) => f;
            protected override Matrix<double> ProcessNoise(Vector<double> x, double dt) => q;
        }

        /// <summary>Spusti mereni pro rozmery <paramref name="rozmery"/> (carkou), <paramref name="iter"/> kroku.</summary>
        public static void Run(string rozmery, int iter)
        {
            var dims = (string.IsNullOrEmpty(rozmery) ? "5,6,7,9,11,13" : rozmery).Split(',');
            Console.WriteLine(string.Format(Ci, "EKF krok (predikce + 1 skalarni mereni), {0} kroku na rozmer, Release, tento stroj:", iter));
            double t5 = double.NaN;
            foreach (var d in dims)
            {
                int n = int.Parse(d, Ci);
                var m = new Model(n);
                var x = m.X; var P = m.P;
                var t0 = DateTime.UtcNow;
                // zahrati
                for (int i = 0; i < 2000; i++) Krok(m, ref x, ref P, n, t0, i);
                x = m.X; P = m.P;
                long a0 = GC.GetAllocatedBytesForCurrentThread();
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < iter; i++) Krok(m, ref x, ref P, n, t0, i);
                sw.Stop();
                long a1 = GC.GetAllocatedBytesForCurrentThread();
                double us = sw.Elapsed.TotalMilliseconds * 1000 / iter;
                if (n == 5) t5 = us;
                Console.WriteLine(string.Format(Ci, "   n {0,2}: {1,7:F2} us/krok  ({2,5:F2}x proti n 5)  alokace {3,7:F0} B/krok",
                    n, us, us / t5, (a1 - a0) / (double)iter));
            }
        }

        private static void Krok(Model m, ref Vector<double> x, ref Matrix<double> P, int n, DateTime t0, int i)
        {
            var p = m.PredictStep(x, P, 0.01);
            var meas = new ScalarStateMeasurement(i % n, 0.1, 0.5, t0, "bench");
            var u = m.UpdateStep(p.X, p.P, meas);
            x = u.X; P = u.P;
        }
    }
}

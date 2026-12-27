using System;
using System.Linq;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestScopeBounds() {
            var trace = Enumerable.Range(0, 10001).Select(i => new Sample(i * 2,
                new double[] { i == 8013 ? 138 : 4, i == 5 ? -810 : -40 })).ToArray();
            var s = new Scope();
            s.Seconds = 5;
            s.Set(trace, new[] {"A", "B"});
            Eq(7500, s.First);
            Check(s.High >= 138 && s.Low <= -40 && s.Low > -810);
            Eq(8013, s.Nearest(16026));
            Eq(7500, s.Nearest(14000));
            Eq(10000, s.Nearest(21000));
            s.Toggle(1);
            Check(s.Low >= 0);
            s.Toggle(0);
            Check(s.Enabled(0));
            s.Set(new[] {new Sample(400, new[] {-5.0})}, new[] {"Only"});
            Check(s.Low < -5 && s.High > -5);
        }
    }
}

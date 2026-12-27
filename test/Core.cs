using System;
using System.Linq;
using System.Reflection;
using System.Text;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static int passed, failed;
        static void Check(bool result, string note = "") {
            if (!result) throw new Exception("Assertion failed. " + note);
        }
        static void Eq<T>(T expected, T actual) {
            if (!object.Equals(expected, actual))
                throw new Exception("expected <" + expected + ">, got <" + actual + ">");
        }
        static void Reject(Action action) {
            try { action(); }
            catch (FormatException) { return; }
            catch (ArgumentException) { return; }
            throw new Exception("Invalid input was accepted");
        }
        static void Near(double expected, double result, double delta = 1e-6) {
            Check(Math.Abs(expected - result) <= delta, expected + " vs " + result);
        }
        [STAThread]
        static int Main() {
            Console.OutputEncoding = Encoding.UTF8;
            string filter = Environment.GetEnvironmentVariable("ZE_TEST");
            foreach (var method in typeof(Tests).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                .Where(m => m.Name.StartsWith("Test", StringComparison.Ordinal)).OrderBy(m => m.Name)) {
                if (!string.IsNullOrEmpty(filter) && !method.Name.Contains(filter)) continue;
                try {
                    method.Invoke(null, null);
                    ++passed;
                } catch (TargetInvocationException ex) {
                    ++failed;
                    Console.Error.WriteLine("FAIL " + method.Name + "  " + ex.InnerException);
                }
            }
            Console.WriteLine("ZeroEmbed: {0} tests passed, {1} failed", passed, failed);
            return failed == 0 && passed > 0 ? 0 : 1;
        }
    }
}

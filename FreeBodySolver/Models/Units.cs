using System.Globalization;

namespace FreeBodySolver.Models
{
    // Display unit system for the connection tools. Stored data is always SI (mm, MPa, N).
    public static class Units
    {
        public static bool Imperial;

        private const double MmPerIn = 25.4, MpaPerKsi = 6.894757, NPerLbf = 4.4482216;

        public static double Ksi(double mpa) { return mpa / MpaPerKsi; }
        public static double KsiIn(double ksi) { return ksi * MpaPerKsi; }

        public static string LenU { get { return Imperial ? "in" : "mm"; } }
        public static string StressU { get { return Imperial ? "ksi" : "MPa"; } }
        public static string ForceU { get { return Imperial ? "lbf" : "N"; } }
        public static string BigForceU { get { return Imperial ? "kip" : "kN"; } }

        public static double Len(double mm) { return Imperial ? mm / MmPerIn : mm; }
        public static double LenIn(double v) { return Imperial ? v * MmPerIn : v; }
        public static double Stress(double mpa) { return Imperial ? mpa / MpaPerKsi : mpa; }
        public static double StressIn(double v) { return Imperial ? v * MpaPerKsi : v; }
        public static double Force(double n) { return Imperial ? n / NPerLbf : n; }
        public static double ForceIn(double v) { return Imperial ? v * NPerLbf : v; }

        public static string FmtLen(double mm) { return Len(mm).ToString(Imperial ? "0.####" : "0.##", CultureInfo.InvariantCulture); }
        public static string FmtStress(double mpa) { return Stress(mpa).ToString(Imperial ? "0.0#" : "0.##", CultureInfo.InvariantCulture); }
        public static string FmtForce(double n) { return Force(n).ToString(Imperial ? "0.0" : "0", CultureInfo.InvariantCulture); }
    }
}

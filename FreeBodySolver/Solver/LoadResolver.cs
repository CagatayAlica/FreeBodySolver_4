using System;
using System.Collections.Generic;
using FreeBodySolver.Models;

namespace FreeBodySolver.Solver
{
    public static class LoadResolver
    {
        // Dosyadan okunan yon metnini cozer. Kaldirilmis yonler (LocalPlusY/MinusY) icin false doner.
        public static bool TryParseDirection(string text, out LoadDirection dir)
        {
            dir = LoadDirection.PlusY;
            return Enum.TryParse(text, out dir) && Enum.IsDefined(typeof(LoadDirection), dir);
        }

        // Global (+X/+Y) ve kesit-lokal yukleri, kombinasyon carpanlariyla birlestirip
        // eleman (frame) lokal eksenlerine cevirir. c, s: eleman yon kosinusleri.
        public static void Resolve(IEnumerable<LoadEntry> loads, Dictionary<string, double> factors, double c, double s, double orientationDeg,
            out double wLocalX, out double wLocalZ, out double locY)
        {
            double wX = 0, wZ = 0, secX = 0, secZ = 0;
            if (loads != null)
            {
                foreach (var ld in loads)
                {
                    if (!factors.ContainsKey(ld.Group)) continue;
                    double val = ld.Value * factors[ld.Group];
                    switch (ld.Dir)
                    {
                        case LoadDirection.PlusX: wX += val; break;
                        case LoadDirection.MinusX: wX -= val; break;
                        case LoadDirection.PlusY: wZ += val; break;
                        case LoadDirection.MinusY: wZ -= val; break;
                        case LoadDirection.LocalPlusX: secX += val; break;
                        case LoadDirection.LocalMinusX: secX -= val; break;
                        case LoadDirection.LocalPlusZ: secZ += val; break;
                        case LoadDirection.LocalMinusZ: secZ -= val; break;
                    }
                }
            }

            double theta = orientationDeg * Math.PI / 180.0;
            locY = -secZ * Math.Sin(theta);
            double locZ = secZ * Math.Cos(theta);

            wLocalX = secX + wX * c + wZ * s;
            wLocalZ = locZ + (-wX * s + wZ * c);
        }
    }
}

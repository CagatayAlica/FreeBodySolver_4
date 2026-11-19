using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FreeBodySolver.Models
{
    public enum LoadDirection
    {
        PlusX, MinusX, PlusY, MinusY, LocalPlusX, LocalMinusX, LocalPlusZ, LocalMinusZ
    }
    public class SupportCondition
    {
        // Düzlem İçi (In-Plane) - Matrise girer
        public bool Tx { get; set; }
        public bool Ty { get; set; }
        public bool Rz { get; set; }

        // Düzlem Dışı (Out-of-Plane) - Analitik formüllere girer
        public bool Tz { get; set; }
        public bool Rx { get; set; }
        public bool Ry { get; set; }

        public SupportCondition(bool tx, bool ty, bool rz, bool tz, bool rx, bool ry)
        {
            Tx = tx; Ty = ty; Rz = rz;
            Tz = tz; Rx = rx; Ry = ry;
        }

        public override string ToString()
        {
            return $"[Tx:{Tx} Ty:{Ty} Tz:{Tz} | Rx:{Rx} Ry:{Ry} Rz:{Rz}]";
        }
    }
    public static class GlobalSettings
    {
        public static int Segments = 10;
    }
}

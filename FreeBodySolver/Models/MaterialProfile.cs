using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FreeBodySolver.Models
{
    public class MaterialProfile
    {
        public string Name { get; set; }
        // Değerler veritabanında her zaman Metrik (MPa) cinsinden tutulacaktır.
        public double Fy { get; set; }
        public double Fu { get; set; }
    }
}

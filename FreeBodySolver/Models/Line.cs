using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FreeBodySolver.Models
{
    public class Line
    {
        public int Id { get; set; }
        public int A { get; set; }
        public int B { get; set; }
        public string SectionName { get; set; }
        public float Orientation { get; set; }
        public double SpringMA { get; set; }
        public double SpringMB { get; set; }

        public double Lf_crl_P { get; set; }
        public double Lf_crd_P { get; set; }
        public double Lf_crl_My { get; set; }
        public double Lf_crd_My { get; set; }
        public double Lf_crl_Mz { get; set; }
        public double Lf_crd_Mz { get; set; }

        public double Ly { get; set; } // Güçlü eksen burkulma boyu
        public double Lz { get; set; } // Zayıf eksen burkulma boyu
        public double Lt { get; set; } // Burulma boyu
        public double Ky { get; set; }
        public double Kz { get; set; }
        public double Kt { get; set; }
        public double LtBot { get; set; }
        public double KtBot { get; set; }
        public string MaterialName { get; set; }

        public Line(int id, int a, int b, string sectionName, float orientation,
                    double springMA = -1, double springMB = -1,
                    double lf_crl_p = 1.0, double lf_crd_p = 1.0, double lf_crl_my = 1.0, double lf_crd_my = 1.0,
                    double ly = -1.0, double lz = -1.0, double lt = -1.0,
                    double ky = 1.0, double kz = 1.0, double kt = 1.0, string materialName = "")
        {
            Id = id; A = a; B = b; SectionName = sectionName; Orientation = orientation;
            SpringMA = springMA; SpringMB = springMB;
            Lf_crl_P = lf_crl_p; Lf_crd_P = lf_crd_p;
            Lf_crl_My = lf_crl_my; Lf_crd_My = lf_crd_my;
            Lf_crl_Mz = 1.0; Lf_crd_Mz = 1.0; // Varsayılan zayıf eksen çarpanları
            Ly = ly; Lz = lz; Lt = lt;
            Ky = ky; Kz = kz; Kt = kt; MaterialName = materialName;
            LtBot = lt; KtBot = kt;
        }
    }
}

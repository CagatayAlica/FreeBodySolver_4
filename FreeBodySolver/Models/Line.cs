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

    public class DeflectionGroup
    {
        public string Name { get; set; }
        public int StartNode { get; set; }
        public int EndNode { get; set; }
        public List<int> InternalNodes { get; set; } = new List<int>();
        public bool Gravity { get; set; } = true;
        public bool UseRatio { get; set; } = true;
        public double Limit { get; set; } = 360;
        public string ServiceCombo { get; set; }
        public double? DimOffset { get; set; }

        public DeflectionGroup Clone()
        {
            var c = (DeflectionGroup)MemberwiseClone();
            c.InternalNodes = new List<int>(InternalNodes ?? new List<int>());
            return c;
        }

        public IEnumerable<int> AllNodes { get { return new[] { StartNode }.Concat(InternalNodes).Concat(new[] { EndNode }); } }

        public bool IsValid(Dictionary<int, System.Drawing.PointF> nodes)
        {
            return StartNode != EndNode && Span(nodes) > 1e-9;
        }

        public double Span(Dictionary<int, System.Drawing.PointF> nodes)
        {
            if (!nodes.ContainsKey(StartNode) || !nodes.ContainsKey(EndNode)) return 0;
            var a = nodes[StartNode]; var b = nodes[EndNode];
            return Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
        }

        public double AllowableDeflection(Dictionary<int, System.Drawing.PointF> nodes, double lenToDefl)
        {
            if (Limit <= 0) return 0;
            return UseRatio ? Span(nodes) * lenToDefl / Limit : Limit;
        }

        public void RefreshInternalNodes(Dictionary<int, System.Drawing.PointF> nodes)
        {
            InternalNodes = new List<int>();
            if (!IsValid(nodes)) return;
            var a = nodes[StartNode]; var b = nodes[EndNode];
            double dx = b.X - a.X, dy = b.Y - a.Y, L = Math.Sqrt(dx * dx + dy * dy);
            double tol = Math.Max(1e-4, L * 1e-4);
            var list = new List<KeyValuePair<int, double>>();
            foreach (var kv in nodes)
            {
                if (kv.Key == StartNode || kv.Key == EndNode) continue;
                double px = kv.Value.X - a.X, py = kv.Value.Y - a.Y;
                double t = (px * dx + py * dy) / (L * L);
                double dist = Math.Abs(px * dy - py * dx) / L;
                if (t > 1e-6 && t < 1 - 1e-6 && dist <= tol) list.Add(new KeyValuePair<int, double>(kv.Key, t));
            }
            InternalNodes = list.OrderBy(k => k.Value).Select(k => k.Key).ToList();
        }

        public override string ToString() { return Name; }
    }
}

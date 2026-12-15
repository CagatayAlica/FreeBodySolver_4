namespace FreeBodySolver.Models
{
    public class SectionProfile
    {
        public string Name { get; set; }
        public string ShapeType { get; set; }
        public string MaterialName { get; set; }
        public double MaterialE { get; set; }
        public double MaterialG { get; set; }
        public double MaterialFy { get; set; }
        public double MaterialFu { get; set; }

        public MaterialProfile ResolveMaterial(System.Collections.Generic.IEnumerable<MaterialProfile> library, string lineMaterialName)
        {
            if (MaterialFy > 0 && !string.IsNullOrEmpty(MaterialName) && string.Equals(MaterialName, lineMaterialName, System.StringComparison.OrdinalIgnoreCase))
                return new MaterialProfile { Name = MaterialName, Fy = MaterialFy, Fu = MaterialFu };
            if (library == null) return null;
            foreach (var m in library) if (m.Name == lineMaterialName) return m;
            return null;
        }
        public double MaterialDensity { get; set; }
        public bool HasFsa { get; set; } = true;
        public double P_crl_Len { get; set; }
        public double P_crd_Len { get; set; }
        public double MY_crl_Len { get; set; }
        public double MY_crd_Len { get; set; }
        public double MZ_crl_Len { get; set; }
        public double MZ_crd_Len { get; set; }
        public double M90_crl { get; set; } = 1.0;
        public double M90_crd { get; set; } = 1.0;
        public double M90_crl_Len { get; set; }
        public double M90_crd_Len { get; set; }
        public double M270_crl { get; set; } = 1.0;
        public double M270_crd { get; set; } = 1.0;
        public double M270_crl_Len { get; set; }
        public double M270_crd_Len { get; set; }
        public float A { get; set; }
        public float B { get; set; }
        public float C { get; set; }
        public float R { get; set; }
        public float t { get; set; }

        // --- YENİ EKLENEN ÖZELLİKLER ---
        public bool IsDoubleProfile { get; set; }
        public float MirrorOffset { get; set; }

        // Fiziksel Kesit Özellikleri
        public double GrossArea { get; set; }
        public double GrossIx { get; set; }
        public double GrossIy { get; set; }
        public double GrossJ { get; set; }
        public double GrossSx { get; set; }
        public double GrossSy { get; set; }
        public double GrossCw { get; set; }
        public double GrossXo { get; set; }
        public double GrossYo { get; set; }
        public double GrossRo { get; set; }
        public double Area { get; set; }
        public double Ixx { get; set; }
        public double Iyy { get; set; }
        // --- YENİ EKLENEN DSM PARAMETRELERİ ---
        public double P_crl { get; set; } = 1.0;
        public double P_crd { get; set; } = 1.0;
        public double M_Flange_crl { get; set; } = 1.0;
        public double M_Flange_crd { get; set; } = 1.0;
        public double M_Web_crl { get; set; } = 1.0;
        public double M_Web_crd { get; set; } = 1.0;
        public double M_Lip_crl { get; set; } = 1.0;
        public double M_Lip_crd { get; set; } = 1.0;
    }
}

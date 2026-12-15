using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace FreeBodySolver.Models
{
    public enum FastenerKind { Screw, Bolt, Rivet }
    public enum ConnectionGroup { FaceContact, Splice }
    public enum ContactFace { WebWeb, WebFlange, FlangeFlange }

    public class FastenerDef
    {
        public string Name { get; set; } = "New fastener";
        public FastenerKind Kind { get; set; } = FastenerKind.Screw;
        [Description("Nominal diameter (mm)")]
        public double D { get; set; } = 4.8;
        [Description("Screw head / washer diameter (mm)")]
        public double Dw { get; set; } = 10.0;
        [Description("Nominal shear stress Fnv (MPa) - bolt / rivet")]
        public double Fnv { get; set; } = 372.0;
        [Description("Bolt bearing modification factor mf")]
        public double Mf { get; set; } = 0.75;
        [Description("Bolt grade")]
        public string Grade { get; set; } = "";
        [Description("Nominal tension stress Fnt (MPa) - bolt / rivet")]
        public double Fnt { get; set; } = 0.0;
        [Description("Screw size number, e.g. #12")]
        public string ScrewNo { get; set; } = "";
        [Description("Screw nominal shear strength Pss (N); 0 = not used")]
        public double Pss { get; set; } = 0.0;
        [Description("Screw nominal tension strength Pts (N)")]
        public double Pts { get; set; } = 0.0;
        [Description("Rivet tensile strength Fu (MPa)")]
        public double Fu { get; set; } = 0.0;

        public static double ScrewDw(double d) { return Math.Min(2.0 * d, 12.7); }

        public string Summary()
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Type: " + Kind);
            sb.AppendLine("Name: " + Name);
            switch (Kind)
            {
                case FastenerKind.Bolt:
                    sb.AppendLine("Grade: " + (string.IsNullOrEmpty(Grade) ? "-" : Grade));
                    sb.AppendLine("Diameter: " + Units.FmtLen(D) + " " + Units.LenU);
                    sb.AppendLine("Tension nominal stress Fnt: " + Units.FmtStress(Fnt) + " " + Units.StressU);
                    sb.AppendLine("Shear nominal stress Fnv: " + Units.FmtStress(Fnv) + " " + Units.StressU);
                    sb.AppendLine("Bearing factor mf: " + Mf.ToString("0.##", ci));
                    break;
                case FastenerKind.Screw:
                    sb.AppendLine("Size: " + (string.IsNullOrEmpty(ScrewNo) ? "-" : ScrewNo));
                    sb.AppendLine("Diameter: " + Units.FmtLen(D) + " " + Units.LenU);
                    sb.AppendLine("dw: " + Units.FmtLen(Dw) + " " + Units.LenU + " (2 x D, max " + Units.FmtLen(12.7) + " " + Units.LenU + ")");
                    sb.AppendLine("Pss (nominal shear): " + Units.FmtForce(Pss) + " " + Units.ForceU);
                    sb.AppendLine("Pts (nominal tension): " + Units.FmtForce(Pts) + " " + Units.ForceU);
                    sb.AppendLine("Fu1/Fu2: from member material");
                    sb.AppendLine("phi (LRFD): 0.50");
                    break;
                default:
                    sb.AppendLine("AISI S100 Section J5");
                    sb.AppendLine("Diameter: " + Units.FmtLen(D) + " " + Units.LenU);
                    sb.AppendLine("Shear nominal stress Fnv: " + Units.FmtStress(Fnv) + " " + Units.StressU);
                    sb.AppendLine("Tension nominal stress Fnt: " + Units.FmtStress(Fnt) + " " + Units.StressU);
                    sb.AppendLine("Rivet Fu: " + Units.FmtStress(Fu) + " " + Units.StressU);
                    break;
            }
            return sb.ToString();
        }

        public override string ToString() { return Name; }
    }

    public class ScrewSize
    {
        public string No; public double Inch; public double Mm;
        public ScrewSize(string no, double inch, double mm) { No = no; Inch = inch; Mm = mm; }
        public override string ToString() { return No + "  -  " + Inch.ToString("0.000", CultureInfo.InvariantCulture) + " in  -  " + Mm.ToString("0.00", CultureInfo.InvariantCulture) + " mm"; }
    }

    public static class FastenerTables
    {
        public static readonly ScrewSize[] ScrewSizes =
        {
            new ScrewSize("#0", 0.060, 1.52), new ScrewSize("#1", 0.073, 1.85), new ScrewSize("#2", 0.086, 2.18),
            new ScrewSize("#3", 0.099, 2.51), new ScrewSize("#4", 0.112, 2.84), new ScrewSize("#5", 0.125, 3.18),
            new ScrewSize("#6", 0.138, 3.51), new ScrewSize("#7", 0.151, 3.84), new ScrewSize("#8", 0.164, 4.17),
            new ScrewSize("#10", 0.190, 4.83), new ScrewSize("#12", 0.216, 5.49)
        };
        public static readonly string[] BoltGrades = { "A307", "A325", "A490", "Grade 5", "Grade 8" };

        // Nominal stresses in ksi (Imperial)
        public static bool GradeStressKsi(string grade, out double fnt, out double fnv)
        {
            switch (grade)
            {
                case "A307": fnt = 45; fnv = 27; return true;
                case "A325": case "Grade 5": fnt = 90; fnv = 54; return true;
                case "A490": case "Grade 8": fnt = 113; fnv = 68; return true;
            }
            fnt = fnv = 0; return false;
        }

        public static bool GradeStress(string grade, out double fnt, out double fnv)
        {
            double a, b;
            bool ok = GradeStressKsi(grade, out a, out b);
            fnt = Units.KsiIn(a); fnv = Units.KsiIn(b);
            return ok;
        }
    }

    public class FastenerNameConverter : StringConverter
    {
        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) { return true; }
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) { return false; }
        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            return new StandardValuesCollection(ConnectionLibrary.Fasteners.Select(f => f.Name).ToList());
        }
    }

    public class ConnectionDef
    {
        public string Name { get; set; } = "New connection";
        [Description("Layer 1: contact surfaces")]
        public ContactFace Face { get; set; } = ContactFace.WebWeb;
        [Description("Group: face contact connection or splice")]
        public ConnectionGroup Group { get; set; } = ConnectionGroup.FaceContact;
        [Description("Layer 2: fastener from the library")]
        [TypeConverter(typeof(FastenerNameConverter))]
        public string FastenerName { get; set; } = "";
        [Description("Layer 3: local coordinates in mm, e.g. \"-30,0; 0,0; 30,0\" (x along member axis, y across). Leave empty for a single fastener at the center.")]
        public string Coordinates { get; set; } = "";

        public List<PointF> GetPattern()
        {
            var res = new List<PointF>();
            if (!string.IsNullOrWhiteSpace(Coordinates))
            {
                foreach (var part in Coordinates.Split(new[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var xy = part.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    float x, y;
                    if (xy.Length == 2 && float.TryParse(xy[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && float.TryParse(xy[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out y))
                        res.Add(new PointF(x, y));
                }
            }
            if (res.Count == 0) res.Add(new PointF(0f, 0f));
            if (res.Count > 1)
            {
                float cx = res.Average(p => p.X), cy = res.Average(p => p.Y);
                for (int i = 0; i < res.Count; i++) res[i] = new PointF(res[i].X - cx, res[i].Y - cy);
            }
            return res;
        }

        public string Summary()
        {
            var pts = GetPattern();
            return "Name: " + Name + "\r\nGroup: " + (Group == ConnectionGroup.Splice ? "Splice" : "Face contact (" + Face + ")")
                + "\r\nFastener: " + FastenerName + "\r\nCount: " + pts.Count
                + "\r\nPoints (" + Units.LenU + "): " + string.Join("; ", pts.Select(p => Units.FmtLen(p.X) + "," + Units.FmtLen(p.Y)));
        }

        public override string ToString() { return Name; }
    }

    public class ConnectionLibraryData
    {
        public List<FastenerDef> Fasteners { get; set; } = new List<FastenerDef>();
        public List<ConnectionDef> Connections { get; set; } = new List<ConnectionDef>();
    }

    public static class ConnectionLibrary
    {
        private static ConnectionLibraryData data;

        private static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FreeBodySolver", "ConnectionLibrary.xml"); }
        }

        private static ConnectionLibraryData Data
        {
            get { if (data == null) Load(); return data; }
        }

        public static List<FastenerDef> Fasteners { get { return Data.Fasteners; } }
        public static List<ConnectionDef> Connections { get { return Data.Connections; } }

        public static FastenerDef FindFastener(string name) { return Fasteners.FirstOrDefault(f => f.Name == name); }
        public static ConnectionDef FindConnection(string name) { return Connections.FirstOrDefault(c => c.Name == name); }

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    using (var fs = File.OpenRead(FilePath)) data = (ConnectionLibraryData)new XmlSerializer(typeof(ConnectionLibraryData)).Deserialize(fs);
            }
            catch { data = null; }
            if (data == null)
            {
                data = new ConnectionLibraryData();
                data.Fasteners.Add(new FastenerDef { Name = "Screw #12 (5.5)", Kind = FastenerKind.Screw, D = 5.5, Dw = 11.0 });
                data.Fasteners.Add(new FastenerDef { Name = "Bolt M12", Kind = FastenerKind.Bolt, D = 12.0, Fnv = 372.0, Mf = 0.75 });
                data.Connections.Add(new ConnectionDef { Name = "Web-Web 1 Screw", Face = ContactFace.WebWeb, FastenerName = "Screw #12 (5.5)" });
                data.Connections.Add(new ConnectionDef { Name = "Web-Web 5 Screw", Face = ContactFace.WebWeb, FastenerName = "Screw #12 (5.5)", Coordinates = "-60,0; -30,0; 0,0; 30,0; 60,0" });
                data.Connections.Add(new ConnectionDef { Name = "Web-Web 1 Bolt", Face = ContactFace.WebWeb, FastenerName = "Bolt M12" });
            }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                using (var fs = File.Create(FilePath)) new XmlSerializer(typeof(ConnectionLibraryData)).Serialize(fs, Data);
            }
            catch { }
        }
    }
}

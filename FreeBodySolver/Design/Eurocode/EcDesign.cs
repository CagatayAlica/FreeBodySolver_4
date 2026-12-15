using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FreeBodySolver.Design.Eurocode
{
    // Gross properties of the whole physical section (mm, mm2, mm4, mm6).
    public class EcGross { public double A, Iy, Iz, J, Cw, Y0, Wy, Wz; }

    // Effective buckling lengths (K x L) in mm.
    public class EcLengths { public double Ly, Lz, LtTop, LtBot; }

    public class EcCapacity
    {
        public EcSectionInput Sec; public EcGross Gross; public EcLengths Len;
        public EcEffSection EffN, EffYTop, EffYBot, EffZWeb, EffZTips;
        public double Fy, E, G;
        public double NtRd, NcRd, NRk;
        public double NcrY, NcrZ, NcrT, NcrTF, LamY, LamZ, LamTF, ChiY, ChiZ, ChiTF;
        public double MyRdTop, MyRdBot, MzRdWeb, MzRdTips;
        public double McrTop, McrBot, LamLTTop, LamLTBot, ChiLTTop, ChiLTBot, MbRdTop, MbRdBot;
        public double LamW, FbvW, VzRd, LamF, FbvF, VyRd;
        public List<string> Warnings = new List<string>();
        public string Report = "";
    }

    public class EcStationResult
    {
        public double Dcr, DcrSec, DcrMem, DcrVz, DcrVy, DcrMV;
        public string Gov = "-";
        public string Detail = "";
    }

    // Design to EN 1993-1-3 (with EN 1993-1-5 effective widths and EN 1993-1-1 buckling curves). N, mm, MPa.
    public static class EcDesign
    {
        public const double GammaM0 = 1.0, GammaM1 = 1.0, Nu = 0.3, Alpha = 0.34;

        static string F(double v, int d) { return v.ToString("F" + d, CultureInfo.InvariantCulture); }
        static double Div(double a, double b) { return b <= 1e-12 ? (a > 1e-12 ? 1e9 : 0.0) : a / b; }

        static double Chi(double lam, double lam0)
        {
            if (lam <= lam0) return 1.0;
            double phi = 0.5 * (1 + Alpha * (lam - 0.2) + lam * lam);
            return Math.Min(1.0, 1.0 / (phi + Math.Sqrt(Math.Max(0.0, phi * phi - lam * lam))));
        }

        // EN 1993-1-3 Table 6.1 (web without stiffening at the support)
        static double Fbv(double lamW, double fy)
        {
            if (lamW <= 0.83) return 0.58 * fy;
            if (lamW < 1.40) return 0.48 * fy / lamW;
            return 0.67 * fy / (lamW * lamW);
        }

        public static EcCapacity Capacity(EcSectionInput sec, EcGross g, EcLengths len)
        {
            var c = new EcCapacity { Sec = sec, Gross = g, Len = len, Fy = sec.Fy, E = sec.E };
            c.G = sec.E / (2 * (1 + Nu));
            double fy = c.Fy, E = c.E, G = c.G, t = sec.T;
            var m = new EcSectionModel(sec);
            c.Warnings.AddRange(m.Warnings);
            var sb = new StringBuilder();
            sb.AppendLine("SECTION: " + (sec.IsLippedC ? "Lipped C" : "U (plain channel)") + (sec.IsDouble ? " (back-to-back double)" : "") +
                "   h=" + F(sec.A, 1) + " b=" + F(sec.B, 1) + (sec.IsLippedC ? " c=" + F(sec.C, 1) : "") + " t=" + F(t, 2) + " r=" + F(sec.R, 1) + " mm");
            sb.AppendLine("MATERIAL: fyb = " + F(fy, 0) + " MPa, E = " + F(E, 0) + " MPa, G = " + F(G, 0) + " MPa, gamma_M0 = gamma_M1 = 1.0");
            sb.AppendLine("GROSS: A=" + F(g.A, 1) + " mm2, Iy=" + F(g.Iy, 0) + " mm4, Iz=" + F(g.Iz, 0) + " mm4, It=" + F(g.J, 1) + " mm4, Iw=" + F(g.Cw, 0) + " mm6, y0=" + F(g.Y0, 2) + " mm");
            sb.AppendLine();

            // 6.1.2 tension
            c.NtRd = g.A * fy / GammaM0;
            sb.AppendLine("TENSION (6.1.2):  Nt,Rd = Ag fyb / gM0 = " + F(c.NtRd / 1e3, 1) + " kN");
            sb.AppendLine();

            // 6.1.3 compression
            c.EffN = m.Effective(EcCase.Axial);
            c.NcRd = c.EffN.Aeff * fy / GammaM0; c.NRk = c.EffN.Aeff * fy;
            sb.AppendLine("COMPRESSION (6.1.3):");
            sb.Append(c.EffN.Details);
            sb.AppendLine("  Nc,Rd = Aeff fyb / gM0 = " + F(c.NcRd / 1e3, 1) + " kN");
            sb.AppendLine();

            // 6.2.2 / 6.2.3 buckling
            double pi2E = Math.PI * Math.PI * E;
            double Ly = Math.Max(len.Ly, 1.0), Lz = Math.Max(len.Lz, 1.0), Lt = Math.Max(Math.Max(len.LtTop, len.LtBot), 1.0);
            c.NcrY = pi2E * g.Iy / (Ly * Ly); c.NcrZ = pi2E * g.Iz / (Lz * Lz);
            double i02 = (g.Iy + g.Iz) / g.A + g.Y0 * g.Y0;
            c.NcrT = (G * g.J + pi2E * g.Cw / (Lt * Lt)) / i02;
            double beta = 1 - g.Y0 * g.Y0 / i02;
            if (g.Y0 < 1e-6) c.NcrTF = Math.Min(c.NcrZ, c.NcrT);
            else
            {
                double q = c.NcrT / c.NcrZ;
                c.NcrTF = c.NcrZ / (2 * beta) * (1 + q - Math.Sqrt((1 - q) * (1 - q) + 4 * (g.Y0 * g.Y0 / i02) * q));
            }
            c.LamY = Math.Sqrt(c.NRk / c.NcrY); c.LamZ = Math.Sqrt(c.NRk / c.NcrZ); c.LamTF = Math.Sqrt(c.NRk / c.NcrTF);
            c.ChiY = Chi(c.LamY, 0.2); c.ChiZ = Chi(c.LamZ, 0.2); c.ChiTF = Chi(c.LamTF, 0.2);
            sb.AppendLine("FLEXURAL / TORSIONAL-FLEXURAL BUCKLING (6.2.2, 6.2.3; curve b, alpha = 0.34):");
            sb.AppendLine("  y-y: Lcr=" + F(Ly, 0) + " mm  Ncr=" + F(c.NcrY / 1e3, 1) + " kN  lam=" + F(c.LamY, 3) + "  chi=" + F(c.ChiY, 3) + "  Nb,Rd=" + F(c.ChiY * c.NRk / GammaM1 / 1e3, 1) + " kN");
            sb.AppendLine("  z-z: Lcr=" + F(Lz, 0) + " mm  Ncr=" + F(c.NcrZ / 1e3, 1) + " kN  lam=" + F(c.LamZ, 3) + "  chi=" + F(c.ChiZ, 3) + "  Nb,Rd=" + F(c.ChiZ * c.NRk / GammaM1 / 1e3, 1) + " kN");
            sb.AppendLine("  T / TF: LcrT=" + F(Lt, 0) + " mm  Ncr,T=" + F(c.NcrT / 1e3, 1) + " kN  Ncr,TF=" + F(c.NcrTF / 1e3, 1) + " kN  lam=" + F(c.LamTF, 3) + "  chi=" + F(c.ChiTF, 3) + "  Nb,Rd=" + F(c.ChiTF * c.NRk / GammaM1 / 1e3, 1) + " kN");
            sb.AppendLine();

            // 6.1.4 bending
            c.EffYTop = m.Effective(EcCase.BendYTop); c.EffYBot = m.Effective(EcCase.BendYBottom);
            c.MyRdTop = c.EffYTop.Weff * fy / GammaM0; c.MyRdBot = c.EffYBot.Weff * fy / GammaM0;
            if (sec.IsDouble) { c.EffZTips = m.Effective(EcCase.BendZTips); c.EffZWeb = c.EffZTips; }
            else { c.EffZWeb = m.Effective(EcCase.BendZWeb); c.EffZTips = m.Effective(EcCase.BendZTips); }
            c.MzRdWeb = c.EffZWeb.Weff * fy / GammaM0; c.MzRdTips = c.EffZTips.Weff * fy / GammaM0;
            sb.AppendLine("BENDING (6.1.4):  Mc,Rd = Weff fyb / gM0");
            sb.Append(c.EffYTop.Details);
            sb.AppendLine("  My,c,Rd (top flange compressed) = " + F(c.MyRdTop / 1e6, 2) + " kNm   [Wel,y(gross) = " + F(g.Wy, 0) + " mm3]");
            sb.Append(c.EffYBot.Details);
            sb.AppendLine("  My,c,Rd (bottom flange compressed) = " + F(c.MyRdBot / 1e6, 2) + " kNm");
            if (!sec.IsDouble)
            {
                sb.Append(c.EffZWeb.Details);
                sb.AppendLine("  Mz,c,Rd (web compressed) = " + F(c.MzRdWeb / 1e6, 3) + " kNm   [Wel,z(gross) = " + F(g.Wz, 0) + " mm3]");
            }
            sb.Append(c.EffZTips.Details);
            sb.AppendLine("  Mz,c,Rd (flange tips compressed" + (sec.IsDouble ? ", both directions by symmetry" : "") + ") = " + F(c.MzRdTips / 1e6, 3) + " kNm");
            sb.AppendLine();

            // 6.2.4 lateral-torsional buckling (C1 = 1.0)
            double lt = Math.Max(len.LtTop, 1.0), lb = Math.Max(len.LtBot, 1.0);
            double fz = pi2E * g.Iz / (Lz * Lz);
            c.McrTop = Math.Sqrt(fz * (G * g.J + pi2E * g.Cw / (lt * lt)));
            c.McrBot = Math.Sqrt(fz * (G * g.J + pi2E * g.Cw / (lb * lb)));
            c.LamLTTop = Math.Sqrt(c.MyRdTop * GammaM0 / c.McrTop); c.LamLTBot = Math.Sqrt(c.MyRdBot * GammaM0 / c.McrBot);
            c.ChiLTTop = Chi(c.LamLTTop, 0.4); c.ChiLTBot = Chi(c.LamLTBot, 0.4);
            c.MbRdTop = c.ChiLTTop * c.MyRdTop * GammaM0 / GammaM1; c.MbRdBot = c.ChiLTBot * c.MyRdBot * GammaM0 / GammaM1;
            sb.AppendLine("LATERAL-TORSIONAL BUCKLING (6.2.4; curve b, C1 = 1.0, load at shear centre):");
            sb.AppendLine("  top flange compressed:    Lt=" + F(lt, 0) + " mm  Mcr=" + F(c.McrTop / 1e6, 2) + " kNm  lam_LT=" + F(c.LamLTTop, 3) + "  chi_LT=" + F(c.ChiLTTop, 3) + "  Mb,Rd=" + F(c.MbRdTop / 1e6, 2) + " kNm");
            sb.AppendLine("  bottom flange compressed: Lt=" + F(lb, 0) + " mm  Mcr=" + F(c.McrBot / 1e6, 2) + " kNm  lam_LT=" + F(c.LamLTBot, 3) + "  chi_LT=" + F(c.ChiLTBot, 3) + "  Mb,Rd=" + F(c.MbRdBot / 1e6, 2) + " kNm");
            sb.AppendLine();

            // 6.1.5 shear
            double hw = m.Hw, units = sec.IsDouble ? 2.0 : 1.0;
            c.LamW = 0.346 * (hw / t) * Math.Sqrt(fy / E); c.FbvW = Fbv(c.LamW, fy);
            c.VzRd = hw * t * c.FbvW / GammaM0 * units;
            double sf = sec.IsLippedC ? sec.B - t : sec.B - t / 2.0;
            c.LamF = 0.346 * (sf / t) * Math.Sqrt(fy / E); c.FbvF = Fbv(c.LamF, fy);
            c.VyRd = 2 * sf * t * c.FbvF / GammaM0 * units;
            sb.AppendLine("SHEAR (6.1.5, Table 6.1):");
            sb.AppendLine("  web (z):    sw=" + F(hw, 1) + " mm  lam_w=" + F(c.LamW, 3) + "  fbv=" + F(c.FbvW, 1) + " MPa  Vb,Rd=" + F(c.VzRd / 1e3, 1) + " kN");
            sb.AppendLine("  flanges (y): sw=" + F(sf, 1) + " mm  lam_w=" + F(c.LamF, 3) + "  fbv=" + F(c.FbvF, 1) + " MPa  Vb,Rd=" + F(c.VyRd / 1e3, 1) + " kN (2 flanges)");
            sb.AppendLine();
            sb.AppendLine("NOT CHECKED: web crippling (6.1.7), net section / holes, torsion (6.1.6), deflection (SLS), connections.");
            sb.AppendLine("CONSERVATIVE ASSUMPTIONS: C1 = 1.0 (LTB), Cm = CmLT = 1.0 (Annex B), Mf,Rd = 0 in 6.1.10, fyb = nominal yield (no cold-work gain).");
            if (c.Warnings.Count > 0) { sb.AppendLine(); foreach (var w in c.Warnings) sb.AppendLine("WARNING: " + w); }
            c.Report = sb.ToString();
            return c;
        }

        // N > 0 tension. My > 0: top flange in compression. Mz < 0: flange tips in compression. N, N*mm.
        public static EcStationResult Check(EcCapacity c, double N, double My, double Mz, double Vz, double Vy, bool detail)
        {
            var r = new EcStationResult();
            double aMy = Math.Abs(My), aMz = Math.Abs(Mz);
            bool top = My >= 0;
            double MyRd = top ? c.MyRdTop : c.MyRdBot;
            double MbRd = top ? c.MbRdTop : c.MbRdBot;
            double chiLT = top ? c.ChiLTTop : c.ChiLTBot;
            double MzRd = (Mz < 0 || c.Sec.IsDouble) ? c.MzRdTips : c.MzRdWeb;
            double nEd = 0;
            var sb = detail ? new StringBuilder() : null;
            if (N > 1e-9)
            {
                r.DcrSec = Div(N, c.NtRd) + Div(aMy, MyRd) + Div(aMz, MzRd);
                r.DcrMem = Div(N, c.NtRd) + Div(aMy, MbRd) + Div(aMz, MzRd);
                if (detail) sb.AppendLine("  Tension + bending (6.1.8 / 6.2.5):  N/Nt,Rd + My/Mb,Rd + Mz/Mz,Rd = " + F(Div(N, c.NtRd), 3) + " + " + F(Div(aMy, MbRd), 3) + " + " + F(Div(aMz, MzRd), 3) + " = " + F(r.DcrMem, 3));
            }
            else
            {
                nEd = -N; if (nEd < 0) nEd = 0;
                double dMy = nEd * Math.Abs(c.EffN.EnZ), dMz = nEd * Math.Abs(c.EffN.EnX);
                double myT = aMy + dMy, mzT = aMz + dMz;
                r.DcrSec = Div(nEd, c.NcRd) + Div(myT, MyRd) + Div(mzT, MzRd);
                double nRk = c.NRk, myRk = MyRd * GammaM0, mzRk = MzRd;
                double nY = Div(nEd, c.ChiY * nRk), nZ = Div(nEd, c.ChiZ * nRk);
                double kyy = Math.Min(1 + 0.6 * c.LamY * nY, 1 + 0.6 * nY);
                double kzz = Math.Min(1 + 0.6 * c.LamZ * nZ, 1 + 0.6 * nZ), kyz = kzz;
                double kzyT = Math.Min(1.0, Math.Max(1 - 0.05 * c.LamZ * nZ / 0.75, 1 - 0.05 * nZ / 0.75));
                double kzy = Math.Max(0.8 * kyy, kzyT);
                double chiZmin = Math.Min(c.ChiZ, c.ChiTF);
                double eqY = Div(nEd, c.ChiY * nRk) + kyy * Div(myT, chiLT * myRk) + kyz * Div(mzT, mzRk);
                double eqZ = Div(nEd, chiZmin * nRk) + kzy * Div(myT, chiLT * myRk) + kzz * Div(mzT, mzRk);
                r.DcrMem = Math.Max(eqY, eqZ);
                if (detail)
                {
                    sb.AppendLine("  Section N+M (6.1.9):  NEd/Nc,Rd + (My+dMy)/My,c,Rd + (Mz+dMz)/Mz,c,Rd = " + F(Div(nEd, c.NcRd), 3) + " + " + F(Div(myT, MyRd), 3) + " + " + F(Div(mzT, MzRd), 3) + " = " + F(r.DcrSec, 3) + "   (dMy = " + F(dMy / 1e6, 3) + ", dMz = " + F(dMz / 1e6, 3) + " kNm from eN)");
                    sb.AppendLine("  Member 6.2.5 (Annex B, class 4): kyy=" + F(kyy, 3) + " kyz=" + F(kyz, 3) + " kzy=" + F(kzy, 3) + " kzz=" + F(kzz, 3) + "  chi_y=" + F(c.ChiY, 3) + " chi_z,min=" + F(chiZmin, 3) + " chi_LT=" + F(chiLT, 3));
                    sb.AppendLine("    y-eq = " + F(eqY, 3) + "    z-eq = " + F(eqZ, 3));
                }
            }
            r.DcrVz = Div(Math.Abs(Vz), c.VzRd); r.DcrVy = Div(Math.Abs(Vy), c.VyRd);
            r.DcrMV = 0;
            if (Math.Abs(Vz) > 0.5 * c.VzRd)
            {
                double ax = nEd > 0 ? Div(nEd, c.NcRd) : 0.0;
                double v = 2 * Math.Abs(Vz) / c.VzRd - 1;
                r.DcrMV = ax + Div(aMy, MyRd) + v * v;
                if (detail) sb.AppendLine("  M+V (6.1.10, Mf,Rd = 0): NEd/Nc,Rd + My/Mc,Rd + (2VEd/Vw,Rd - 1)^2 = " + F(r.DcrMV, 3));
            }
            if (detail)
            {
                sb.AppendLine("  Shear z (6.1.5): VEd/Vb,Rd = " + F(Math.Abs(Vz) / 1e3, 2) + " / " + F(c.VzRd / 1e3, 1) + " = " + F(r.DcrVz, 3));
                sb.AppendLine("  Shear y (6.1.5): VEd/Vb,Rd = " + F(Math.Abs(Vy) / 1e3, 2) + " / " + F(c.VyRd / 1e3, 1) + " = " + F(r.DcrVy, 3));
                r.Detail = sb.ToString();
            }
            r.Dcr = r.DcrSec; r.Gov = N > 1e-9 ? "6.1.8 Tension+Bending" : "6.1.9 Section N+M";
            if (r.DcrMem > r.Dcr) { r.Dcr = r.DcrMem; r.Gov = N > 1e-9 ? "6.2.5 Tension+Bending" : "6.2.5 Member stability"; }
            if (r.DcrVz > r.Dcr) { r.Dcr = r.DcrVz; r.Gov = "6.1.5 Shear (web)"; }
            if (r.DcrVy > r.Dcr) { r.Dcr = r.DcrVy; r.Gov = "6.1.5 Shear (flanges)"; }
            if (r.DcrMV > r.Dcr) { r.Dcr = r.DcrMV; r.Gov = "6.1.10 M+V"; }
            if (double.IsNaN(r.Dcr) || double.IsInfinity(r.Dcr)) r.Dcr = 0;
            return r;
        }
    }
}

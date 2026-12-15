using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace FreeBodySolver.Design.Eurocode
{
    // Stress cases for which an effective cross-section is derived (EN 1993-1-3 5.5 / EN 1993-1-5 4.4).
    public enum EcCase { Axial, BendYTop, BendYBottom, BendZWeb, BendZTips }

    public class EcSectionInput
    {
        public bool IsLippedC;
        public bool IsDouble;
        public double A, B, C, T, R, MirrorOffset;   // mm, out-to-out A/B/C, R = inner radius
        public bool SharpCorners;                    // ignore corner radii (benchmark / hand-calc comparison)
        public double Fy, E;                         // MPa
    }

    public class EcEffSection
    {
        public EcCase Case;
        public double Aeff, Ieff, Weff, WeffComp, WeffTen;
        public double EnX, EnZ;                      // shift of the effective centroid (axial case), mm
        public double ChiD = 1.0;                    // lowest distortional reduction factor
        public bool FullyEffective;
        public string Details = "";
    }

    internal enum EcKind { Web, Flange, Lip }

    internal class EcSeg
    {
        public double S0, S1, T;
        public EcSeg(double s0, double s1, double t) { S0 = s0; S1 = s1; T = t; }
    }

    internal class EcElem
    {
        public string Name; public EcKind Kind; public int Unit;
        public double X1, Z1, X2, Z2, T, L, A0, A1;
        public bool Outstand, SpecialK;
        public int RefIdx = -1;
        public List<EcSeg> Segs = new List<EcSeg>();
        public double Sig1, Psi, Ks, Lam, Rho, Beff;
        public string Type = "-";
        public double Bp { get { return L - A0 - A1; } }
        public double X(double s) { return X1 + (X2 - X1) * s / L; }
        public double Z(double s) { return Z1 + (Z2 - Z1) * s / L; }
    }

    internal class EcStiff
    {
        public int Flange, Lip, Unit, Web;
        public bool Active;
        public double Chi = 1.0, As, Is, B1, Kf, K, SigmaCr, LamD;
        public int Iter;
    }

    internal class EcAcc
    {
        public double A, Ax, Az, Iy0, Iz0;
    }

    // Effective-width model of a cold-formed lipped-C / U section (single or back-to-back double).
    public class EcSectionModel
    {
        const double Nu = 0.3;
        readonly EcSectionInput inp;
        readonly List<EcElem> el = new List<EcElem>();
        readonly List<EcStiff> st = new List<EcStiff>();
        public double Delta { get; private set; }
        public double GrossA { get; private set; }
        public double GrossCx { get; private set; }
        public double GrossCz { get; private set; }
        public double Hw { get; private set; }
        public List<string> Warnings { get; private set; }

        public EcSectionModel(EcSectionInput input)
        {
            inp = input; Warnings = new List<string>();
            Build();
        }

        int Add(EcKind kind, string name, int unit, double x1, double z1, double x2, double z2, double a0, double a1, bool outstand)
        {
            var e = new EcElem { Kind = kind, Name = name, Unit = unit, X1 = x1, Z1 = z1, X2 = x2, Z2 = z2, T = inp.T, A0 = a0, A1 = a1, Outstand = outstand };
            e.L = Math.Sqrt((x2 - x1) * (x2 - x1) + (z2 - z1) * (z2 - z1));
            el.Add(e);
            return el.Count - 1;
        }

        void Build()
        {
            double t = inp.T, A = inp.A, B = inp.B, C = inp.C;
            double rm = inp.SharpCorners ? 0.0 : inp.R + t / 2.0;
            double a = 0.29289 * rm;
            double hp = A - t; Hw = hp;
            int units = inp.IsDouble ? 2 : 1;
            double off = inp.MirrorOffset;
            for (int u = 0; u < units; u++)
            {
                int uu = u;
                Func<double, double> X = x => uu == 0 ? x : -off - x;
                string pre = units > 1 ? "P" + (u + 1) + " " : "";
                int iw = Add(EcKind.Web, pre + "Web", u, X(t / 2), -hp / 2, X(t / 2), hp / 2, a, a, false);
                for (int side = 0; side < 2; side++)
                {
                    double zs = side == 0 ? hp / 2 : -hp / 2;
                    string nm = pre + (side == 0 ? "Top " : "Bottom ");
                    if (inp.IsLippedC)
                    {
                        int f = Add(EcKind.Flange, nm + "flange", u, X(t / 2), zs, X(B - t / 2), zs, a, a, false);
                        double zTip = side == 0 ? A / 2 - C : -(A / 2 - C);
                        int l = Add(EcKind.Lip, nm + "lip", u, X(B - t / 2), zs, X(B - t / 2), zTip, a, 0, true);
                        el[l].SpecialK = true; el[l].RefIdx = f;
                        st.Add(new EcStiff { Flange = f, Lip = l, Unit = u, Web = iw });
                    }
                    else Add(EcKind.Flange, nm + "flange", u, X(t / 2), zs, X(B), zs, a, 0, true);
                }
            }

            double ar = 0, ax = 0, az = 0, sumBp = 0;
            foreach (var e in el)
            {
                double w = e.L * t;
                ar += w; ax += w * (e.X1 + e.X2) / 2; az += w * (e.Z1 + e.Z2) / 2;
                sumBp += Math.Max(0, e.Bp);
            }
            GrossA = ar; GrossCx = ax / ar; GrossCz = az / ar;

            int corners = (inp.IsLippedC ? 4 : 2) * units;
            Delta = (!inp.SharpCorners && inp.R > 0 && sumBp > 0) ? 0.43 * corners * inp.R / sumBp : 0.0;
            if (Delta > 0.3) Delta = 0.3;

            double bf = inp.IsLippedC ? B - t : B - t / 2.0;
            if (!inp.SharpCorners)
            {
                if (inp.R > 5 * t) Warnings.Add("r > 5t: corner rounding outside EN 1993-1-3 5.1(3) limits.");
                if (inp.R > 0.10 * Math.Max(bf, 1.0)) Warnings.Add("r > 0.10 bp: corner rounding outside EN 1993-1-3 5.1(3) limits.");
            }
            if (bf / t > 60) Warnings.Add("b/t > 60 (EN 1993-1-3 Table 5.1).");
            if (hp / t > 500) Warnings.Add("h/t > 500 (EN 1993-1-3 Table 5.1).");
            if (inp.IsLippedC)
            {
                if (C / t > 50) Warnings.Add("c/t > 50 (EN 1993-1-3 Table 5.1).");
                double cb = (C - t / 2) / bf;
                if (cb < 0.2 || cb > 0.6) Warnings.Add("c/b = " + F(cb, 2) + " is outside 0.2...0.6 (EN 1993-1-3 5.2 / 5.5.3.2); edge stiffener result is approximate.");
            }
        }

        static string F(double v, int d) { return v.ToString("F" + d, CultureInfo.InvariantCulture); }

        // ---- EN 1993-1-5 Tables 4.1 / 4.2 ------------------------------------------------
        static double KInternal(double psi)
        {
            if (psi >= 1) return 4.0;
            if (psi >= 0) return 8.2 / (1.05 + psi);
            if (psi >= -1) return 7.81 - 6.29 * psi + 9.78 * psi * psi;
            psi = Math.Max(psi, -3.0);
            return 5.98 * (1 - psi) * (1 - psi);
        }
        static double RhoInternal(double lam, double psi)
        {
            psi = Math.Max(psi, -3.0);
            double lim = 0.5 + Math.Sqrt(Math.Max(0.0, 0.085 - 0.055 * psi));
            if (lam <= lim) return 1.0;
            return Math.Min(1.0, (lam - 0.055 * (3 + psi)) / (lam * lam));
        }
        static double KOutstandA(double psi)
        {
            if (psi >= 1) return 0.43;
            if (psi >= 0) return 0.578 / (psi + 0.34);
            if (psi >= -1) return 1.7 - 5 * psi + 17.1 * psi * psi;
            return 23.8;
        }
        static double KOutstandB(double psi)
        {
            psi = Math.Max(-3.0, Math.Min(1.0, psi));
            return 0.57 - 0.21 * psi + 0.07 * psi * psi;
        }
        static double RhoOutstand(double lam)
        {
            if (lam <= 0.748) return 1.0;
            return Math.Min(1.0, (lam - 0.188) / (lam * lam));
        }
        // EN 1993-1-3 (5.13): buckling coefficient of the lip acting as an edge stiffener
        static double KLip(double cb)
        {
            if (cb <= 0.35) return 0.5;
            cb = Math.Min(cb, 0.6);
            return 0.5 + 0.83 * Math.Pow((cb - 0.35) * (cb - 0.35), 1.0 / 3.0);
        }
        // EN 1993-1-3 (5.12)
        static double ChiDist(double lamD)
        {
            if (lamD <= 0.65) return 1.0;
            if (lamD < 1.38) return 1.47 - 0.723 * lamD;
            return 0.66 / lamD;
        }

        void ComputeSegs(EcElem e, Func<EcElem, double, double> sig, double scale)
        {
            e.Segs.Clear();
            double t = e.T;
            if (e.A0 > 1e-9) e.Segs.Add(new EcSeg(0, e.A0, t));
            if (e.A1 > 1e-9) e.Segs.Add(new EcSeg(e.L - e.A1, e.L, t));
            double bp = e.Bp, sA = e.A0, sB = e.A0 + bp;
            e.Rho = 1; e.Psi = 1; e.Ks = 0; e.Lam = 0; e.Beff = Math.Max(0, bp); e.Sig1 = 0; e.Type = "tension";
            if (bp <= 1e-9) return;
            double sa = sig(e, sA), sb = sig(e, sB);
            double s1 = Math.Max(sa, sb), s2 = Math.Min(sa, sb);
            if (s1 <= 1e-9) { e.Segs.Add(new EcSeg(sA, sB, t)); return; }
            e.Sig1 = s1;
            double eps = Math.Sqrt(235.0 / (s1 * scale));
            if (!e.Outstand)
            {
                double psi = s2 / s1;
                double k = KInternal(psi);
                double lam = (bp / t) / (28.4 * eps * Math.Sqrt(k));
                double rho = RhoInternal(lam, psi);
                bool fromStart = sa >= sb;
                Action<double, double> addU = (u0, u1) =>
                {
                    if (u1 - u0 < 1e-9) return;
                    if (fromStart) e.Segs.Add(new EcSeg(sA + u0, sA + u1, t)); else e.Segs.Add(new EcSeg(sB - u1, sB - u0, t));
                };
                double beff;
                if (psi >= 0)
                {
                    beff = rho * bp; double be1 = 2 * beff / (5 - psi), be2 = beff - be1;
                    addU(0, be1); addU(bp - be2, bp);
                }
                else
                {
                    double bc = bp / (1 - psi); beff = rho * bc;
                    double be1 = 0.4 * beff, be2 = 0.6 * beff;
                    addU(0, be1); addU(bc - be2, bc); addU(bc, bp);
                }
                e.Psi = psi; e.Ks = k; e.Lam = lam; e.Rho = rho; e.Beff = beff; e.Type = "internal";
            }
            else
            {
                double ss = sa, sf = sb;
                if (ss >= sf)
                {
                    double psi = sf / ss;
                    double k = (e.SpecialK && psi >= 0 && e.RefIdx >= 0) ? KLip(e.Bp / el[e.RefIdx].Bp) : KOutstandA(psi);
                    double lam = (bp / t) / (28.4 * eps * Math.Sqrt(k));
                    double rho = RhoOutstand(lam), beff;
                    if (psi >= 0) { beff = rho * bp; e.Segs.Add(new EcSeg(sA, sA + beff, t)); }
                    else
                    {
                        double bc = bp / (1 - psi); beff = rho * bc;
                        e.Segs.Add(new EcSeg(sA, sA + beff, t)); e.Segs.Add(new EcSeg(sA + bc, sB, t));
                    }
                    e.Psi = psi; e.Ks = k; e.Lam = lam; e.Rho = rho; e.Beff = beff; e.Type = "outstand A";
                }
                else
                {
                    double psi = ss / sf;
                    double k = KOutstandB(psi);
                    double lam = (bp / t) / (28.4 * eps * Math.Sqrt(k));
                    double rho = RhoOutstand(lam), beff;
                    if (psi >= 0) { beff = rho * bp; e.Segs.Add(new EcSeg(sB - beff, sB, t)); }
                    else
                    {
                        double bc = bp / (1 - psi); beff = rho * bc;
                        e.Segs.Add(new EcSeg(sB - beff, sB, t)); e.Segs.Add(new EcSeg(sA, sB - bc, t));
                    }
                    e.Psi = psi; e.Ks = k; e.Lam = lam; e.Rho = rho; e.Beff = beff; e.Type = "outstand B";
                }
            }
        }

        void AddSeg(EcAcc a, EcElem e, double s0, double s1, double t)
        {
            double l = s1 - s0; if (l <= 1e-9) return;
            double x0 = e.X(s0), z0 = e.Z(s0), x1 = e.X(s1), z1 = e.Z(s1);
            double xc = (x0 + x1) / 2, zc = (z0 + z1) / 2, lx = Math.Abs(x1 - x0), lz = Math.Abs(z1 - z0);
            double ar = l * t;
            a.A += ar; a.Ax += ar * xc; a.Az += ar * zc;
            a.Iy0 += ar * (zc * zc + lz * lz / 12.0) + ar * t * t / 12.0 * (lx / l) * (lx / l);
            a.Iz0 += ar * (xc * xc + lx * lx / 12.0) + ar * t * t / 12.0 * (lz / l) * (lz / l);
        }

        EcSeg FlangeStiffSeg(EcElem f)
        {
            double sB = f.A0 + f.Bp;
            return f.Segs.FirstOrDefault(s => Math.Abs(s.S1 - sB) < 1e-6 && s.S1 - s.S0 > 1e-9 && s.S0 >= f.A0 - 1e-6);
        }
        EcSeg LipStiffSeg(EcElem l)
        {
            return l.Segs.FirstOrDefault(s => Math.Abs(s.S0 - l.A0) < 1e-6 && s.S1 - s.S0 > 1e-9);
        }

        // Edge-stiffener (lip) distortional buckling, EN 1993-1-3 5.5.3.2, iterated on chi_d.
        void Stiffen(EcStiff p, Func<EcElem, double, double> sig)
        {
            var f = el[p.Flange]; var l = el[p.Lip];
            double t = inp.T, fy = inp.Fy, E = inp.E;
            p.Active = false; p.Chi = 1.0; p.Iter = 0;
            if (sig(l, l.A0) <= 1e-9) { ComputeSegs(f, sig, 1.0); ComputeSegs(l, sig, 1.0); return; }

            p.Kf = 0;
            foreach (var o in st)
                if (o != p && o.Unit == p.Unit && sig(el[o.Lip], el[o.Lip].A0) > 1e-9) p.Kf = 1.0;

            double chi = 1.0;
            for (int it = 0; it < 25; it++)
            {
                p.Iter = it + 1;
                ComputeSegs(f, sig, chi); ComputeSegs(l, sig, chi);
                var sf = FlangeStiffSeg(f); var sl = LipStiffSeg(l);
                if (sf == null || sl == null) { p.Chi = chi; return; }
                var acc = new EcAcc();
                AddSeg(acc, f, sf.S0, sf.S1, t); AddSeg(acc, l, sl.S0, sl.S1, t);
                if (acc.A <= 1e-9) return;
                double cxs = acc.Ax / acc.A, czs = acc.Az / acc.A;
                p.As = acc.A; p.Is = Math.Max(1e-9, acc.Iy0 - acc.A * czs * czs);
                p.B1 = Math.Abs(cxs - el[p.Web].X1);
                double hw = Hw, b1 = Math.Max(p.B1, 1e-6);
                p.K = E * t * t * t / (4 * (1 - Nu * Nu)) / (b1 * b1 * hw + b1 * b1 * b1 + 0.5 * b1 * b1 * hw * p.Kf);
                p.SigmaCr = 2 * Math.Sqrt(p.K * E * p.Is) / p.As;
                p.LamD = Math.Sqrt(fy / p.SigmaCr);
                double nc = ChiDist(p.LamD);
                p.Active = true;
                bool done = Math.Abs(nc - chi) < 0.001 || nc >= 0.9999;
                chi = nc;
                if (done) break;
            }
            p.Chi = chi;
            ComputeSegs(f, sig, chi); ComputeSegs(l, sig, chi);
            if (chi < 0.9999)
            {
                var sf = FlangeStiffSeg(f); var sl = LipStiffSeg(l);
                if (sf != null) sf.T = t * chi;
                if (sl != null) sl.T = t * chi;
            }
        }

        EcAcc Pass(bool axial, double nx, double nz, double sNa, double sMax)
        {
            double fy = inp.Fy;
            double den = sMax - sNa;
            Func<EcElem, double, double> sig = (e, s) =>
            {
                if (axial || den < 1e-6) return fy;
                return fy * ((nx * e.X(s) + nz * e.Z(s)) - sNa) / den;
            };
            var inStiff = new HashSet<int>();
            foreach (var p in st) { inStiff.Add(p.Flange); inStiff.Add(p.Lip); }
            for (int i = 0; i < el.Count; i++) if (!inStiff.Contains(i)) ComputeSegs(el[i], sig, 1.0);
            foreach (var p in st) Stiffen(p, sig);

            var acc = new EcAcc();
            foreach (var e in el) foreach (var s in e.Segs) AddSeg(acc, e, s.S0, s.S1, s.T);
            return acc;
        }

        public EcEffSection Effective(EcCase lc)
        {
            double nx = 0, nz = 0;
            switch (lc)
            {
                case EcCase.BendYTop: nz = 1; break;
                case EcCase.BendYBottom: nz = -1; break;
                case EcCase.BendZWeb: nx = -1; break;
                case EcCase.BendZTips: nx = 1; break;
            }
            bool axial = lc == EcCase.Axial;
            double sMax = double.NegativeInfinity, sMin = double.PositiveInfinity;
            foreach (var e in el)
            {
                double s1 = nx * e.X1 + nz * e.Z1, s2 = nx * e.X2 + nz * e.Z2;
                sMax = Math.Max(sMax, Math.Max(s1, s2)); sMin = Math.Min(sMin, Math.Min(s1, s2));
            }
            double sNa = nx * GrossCx + nz * GrossCz;
            EcAcc acc = null;
            for (int it = 0; it < 60; it++)
            {
                acc = Pass(axial, nx, nz, sNa, sMax);
                if (axial) break;
                double sNew = (nx * acc.Ax + nz * acc.Az) / acc.A;
                if (Math.Abs(sNew - sNa) < 1e-4) { sNa = sNew; break; }
                sNa = it < 20 ? sNew : 0.5 * (sNa + sNew);
            }

            var r = new EcEffSection { Case = lc };
            double d = Delta, t = inp.T;
            double cx = acc.Ax / acc.A, cz = acc.Az / acc.A;
            r.Aeff = acc.A * (1 - d);
            r.EnX = cx - GrossCx; r.EnZ = cz - GrossCz;
            if (!axial)
            {
                double I = nz != 0 ? acc.Iy0 - acc.A * cz * cz : acc.Iz0 - acc.A * cx * cx;
                r.Ieff = I * (1 - 2 * d);
                double sc = nx * cx + nz * cz;
                double dComp = sMax - sc + t / 2, dTen = sc - sMin + t / 2;
                r.WeffComp = r.Ieff / Math.Max(dComp, 1e-6); r.WeffTen = r.Ieff / Math.Max(dTen, 1e-6);
                r.Weff = Math.Min(r.WeffComp, r.WeffTen);
            }
            r.FullyEffective = r.Aeff >= GrossA * (1 - d) * 0.9999;
            double chiMin = 1.0; foreach (var p in st) if (p.Active) chiMin = Math.Min(chiMin, p.Chi);
            r.ChiD = chiMin;
            r.Details = Describe(lc, r);
            return r;
        }

        string Describe(EcCase lc, EcEffSection r)
        {
            var sb = new StringBuilder();
            string[] names = { "Uniform compression", "Bending y-y (top flange in compression)", "Bending y-y (bottom flange in compression)", "Bending z-z (web in compression)", "Bending z-z (flange tips / lips in compression)" };
            sb.AppendLine("  Effective section - " + names[(int)lc]);
            sb.AppendLine("  Element              bp[mm]  sig1[MPa]    psi    k_sig  lam_p    rho   beff[mm]  type");
            foreach (var e in el)
            {
                if (e.Sig1 <= 0) sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-20} {1,7:F2}  {2,9}  (tension / fully effective)", e.Name, e.Bp, "-"));
                else sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-20} {1,7:F2}  {2,9:F1}  {3,6:F2}  {4,6:F3}  {5,5:F3}  {6,5:F3}  {7,8:F2}  {8}", e.Name, e.Bp, e.Sig1, e.Psi, e.Ks, e.Lam, e.Rho, e.Beff, e.Type));
            }
            foreach (var p in st)
            {
                if (!p.Active) continue;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  Edge stiffener {0}: As={1:F2} mm2, Is={2:F1} mm4, b1={3:F2} mm, kf={4:F0}, K={5:F4} N/mm2, sig_cr,s={6:F1} MPa, lam_d={7:F3}, chi_d={8:F3} ({9} it.)",
                    el[p.Flange].Name.Replace(" flange", ""), p.As, p.Is, p.B1, p.Kf, p.K, p.SigmaCr, p.LamD, p.Chi, p.Iter));
            }
            if (Delta > 0) sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  Corner rounding (5.1(4)): delta = {0:F4}  ->  A x (1-delta), I x (1-2delta)", Delta));
            if (lc == EcCase.Axial)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  Aeff = {0:F1} mm2   eN,y = {1:F2} mm   eN,z = {2:F2} mm", r.Aeff, r.EnX, r.EnZ));
            else
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  Aeff = {0:F1} mm2   Ieff = {1:F0} mm4   Weff,c = {2:F0} mm3   Weff,t = {3:F0} mm3   Weff = {4:F0} mm3", r.Aeff, r.Ieff, r.WeffComp, r.WeffTen, r.Weff));
            return sb.ToString();
        }
    }
}

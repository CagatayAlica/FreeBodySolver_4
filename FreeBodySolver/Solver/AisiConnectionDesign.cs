using System;

namespace FreeBodySolver.Solver
{
    public class FastenerInput
    {
        public double D = 4.8;       // nominal diameter (mm)
        public double Dw = 10.0;     // screw head / washer diameter (mm)
        public double Fnv = 372.0;   // bolt nominal shear stress (MPa)
        public double MfBearing = 0.75;
        public double Pss = 0.0;     // screw nominal shear strength (N), 0 = not defined
        public double Fnt = 0.0;     // rivet nominal tension stress (MPa)
        public double Fu = 0.0;      // rivet tensile strength (MPa)
        public double Pts = 0.0;     // screw nominal tension strength (N), 0 = not defined
    }

    public class ConnectionResult
    {
        public double PhiPn;        // governing design capacity of one fastener (N)
        public string Governing;
        public string Detail;
        public double PhiPullOut, PhiPullOver;
        public string Kind;          // Screw / Rivet / Bolt
        public double PhiShear;      // resistance factor used for shear
        public double PhiTension;    // resistance factor used for tension
        public double Pns;           // screw nominal shear strength (N)
        public double PnotMin, PnovMin, PtsN; // screw tension strengths, either installation direction (N)
        public double Ab, Fnv, Fnt;  // bolt / rivet area (mm2) and stresses (MPa)
    }

    // AISI S100-16 Chapter J, LRFD. Units: mm, MPa, N.
    public static class AisiConnectionDesign
    {
        public static ConnectionResult Screw(FastenerInput f, double t1, double Fu1, double t2, double Fu2)
        {
            double d = f.D, phi = 0.5, r = t2 / t1;
            double bear1 = 2.7 * t1 * d * Fu1, bear2 = 2.7 * t2 * d * Fu2;
            double tilt = 4.2 * Math.Sqrt(t2 * t2 * t2 * d) * Fu2;
            double pns;
            if (r <= 1.0) pns = Math.Min(tilt, Math.Min(bear1, bear2));
            else if (r >= 2.5) pns = Math.Min(bear1, bear2);
            else
            {
                double a = Math.Min(tilt, Math.Min(bear1, bear2)), b = Math.Min(bear1, bear2);
                pns = a + (b - a) * (r - 1.0) / 1.5;
            }
            var res = new ConnectionResult { PhiPn = phi * pns, Governing = "Screw shear (J4.3.1)" };
            if (f.Pss > 0 && phi * f.Pss < res.PhiPn) { res.PhiPn = phi * f.Pss; res.Governing = "Screw shear strength Pss (J4.3.1)"; }
            res.Kind = "Screw"; res.PhiShear = phi; res.PhiTension = phi; res.Pns = pns;
            if (f.Pss > 0) res.Pns = Math.Min(pns, f.Pss);
            double tfMin = Math.Min(t1 * Fu1, t2 * Fu2);
            res.PnotMin = 0.85 * tfMin * d;
            res.PnovMin = 1.5 * tfMin * f.Dw;
            res.PtsN = f.Pts;
            res.PhiPullOut = phi * 0.85 * t2 * d * Fu2;
            res.PhiPullOver = phi * 1.5 * t1 * f.Dw * Fu1;
            res.Detail = string.Format("Pns={0:0} N (tilt {1:0}, bear1 {2:0}, bear2 {3:0}), phi={4}; pull-out phiPnot={5:0} N; pull-over phiPnov={6:0} N",
                pns, tilt, bear1, bear2, phi, res.PhiPullOut, res.PhiPullOver);
            return res;
        }

        // Rivet, AISI S100-16 Section J5 (shear: Ab*Fnv, phi 0.65; bearing as per J3.3.1 bearing form, phi 0.60). Verify against the standard.
        public static ConnectionResult Rivet(FastenerInput f, double t1, double Fu1, double t2, double Fu2)
        {
            double d = f.D, ab = Math.PI * d * d / 4.0;
            double pnv = f.Fnv * ab, phiV = 0.65;
            double t = Math.Min(t1, t2), fu = t == t1 ? Fu1 : Fu2;
            double pnb = 3.0 * d * t * fu, phiB = 0.60;
            var res = new ConnectionResult { Kind = "Rivet", PhiShear = phiV, PhiTension = phiV, Ab = ab, Fnv = f.Fnv, Fnt = f.Fnt };
            if (phiV * pnv <= phiB * pnb) { res.PhiPn = phiV * pnv; res.Governing = "Rivet shear (J5)"; }
            else { res.PhiPn = phiB * pnb; res.Governing = "Rivet bearing (J5)"; }
            res.Detail = string.Format("Pnv=Fnv*Ab={0:0} N (phi {1}); Pnb=3*d*t*Fu={2:0} N (phi {3}); rivet Fu={4:0}, Fnt={5:0} MPa", pnv, phiV, pnb, phiB, f.Fu, f.Fnt);
            return res;
        }

        public static ConnectionResult Bolt(FastenerInput f, double t1, double Fu1, double t2, double Fu2)
        {
            double d = f.D, ab = Math.PI * d * d / 4.0;
            double pnv = f.Fnv * ab, phiV = 0.75;
            double t = Math.Min(t1, t2), fu = t == t1 ? Fu1 : Fu2;
            double dt = d / t, c = dt < 10 ? 3.0 : (dt <= 22 ? 4.0 - 0.1 * dt : 1.8);
            double pnb = f.MfBearing * c * d * t * fu, phiB = 0.60;
            var res = new ConnectionResult { Kind = "Bolt", PhiShear = phiV, PhiTension = 0.75, Ab = ab, Fnv = f.Fnv, Fnt = f.Fnt };
            if (phiV * pnv <= phiB * pnb) { res.PhiPn = phiV * pnv; res.Governing = "Bolt shear (J3.4)"; }
            else { res.PhiPn = phiB * pnb; res.Governing = "Bolt bearing (J3.3.1)"; }
            res.Detail = string.Format("Pnv=Fnv*Ab={0:0} N (phi {1}); Pnb=mf*C*d*t*Fu={2:0} N (C={3:0.00}, mf={4}, phi {5})", pnv, phiV, pnb, c, f.MfBearing, phiB);
            return res;
        }

        // Combined shear V (N) and tension T (N, >=0) on one fastener. Returns the governing D/C (<=1 OK), or -1 if tension capacity is not defined.
        // Screw: pull-out, pull-over, Pts and the linear shear-tension interaction (S100-16 J4.4, J4.5; interaction limits 1.10*phi, to be verified against the standard).
        // Bolt: Fnt' = 1.3*Fnt - Fnt/(phi*Fnv)*fv <= Fnt (J3.4). Rivet: linear interaction T/phiPnt + V/phiPnv <= 1.
        public static double Combined(ConnectionResult cr, double T, double V, out string mode)
        {
            mode = null;
            if (cr == null) return -1;
            if (cr.Kind == "Screw")
            {
                double phi = cr.PhiTension, pnot = cr.PnotMin, pnov = cr.PnovMin, pns = cr.Pns;
                double pt = Math.Min(pnot, pnov);
                string pm = pnot <= pnov ? "pull-out" : "pull-over";
                if (cr.PtsN > 0 && cr.PtsN < pt) { pt = cr.PtsN; pm = "screw tension Pts"; }
                double dcT = T / (phi * pt), dcPo = (0.71 * T / pnot + V / pns) / (1.10 * phi), dcPv = (T / pnov + 0.71 * V / pns) / (1.10 * phi);
                double dc = dcT; mode = "tension " + pm + " (J4.4)";
                if (T > 0 && V > 0)
                {
                    if (dcPo > dc) { dc = dcPo; mode = "shear + pull-out (J4.5)"; }
                    if (dcPv > dc) { dc = dcPv; mode = "shear + pull-over (J4.5)"; }
                }
                return dc;
            }
            if (cr.Kind == "Bolt")
            {
                if (cr.Fnt <= 0 || cr.Ab <= 0) return -1;
                double fv = V / cr.Ab, fntp = 1.3 * cr.Fnt - cr.Fnt / (cr.PhiShear * cr.Fnv) * fv;
                if (fntp > cr.Fnt) fntp = cr.Fnt;
                mode = "bolt tension + shear (J3.4)";
                if (fntp <= 0) return double.PositiveInfinity;
                return T / (cr.PhiTension * cr.Ab * fntp);
            }
            if (cr.Kind == "Rivet")
            {
                if (cr.Fnt <= 0 || cr.Ab <= 0) return -1;
                mode = "rivet tension + shear (linear)";
                return T / (cr.PhiTension * cr.Ab * cr.Fnt) + V / (cr.PhiShear * cr.Ab * cr.Fnv);
            }
            return -1;
        }
    }
}

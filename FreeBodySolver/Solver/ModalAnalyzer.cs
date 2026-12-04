using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using FreeBodySolver.Core;
using FreeBodySolver.Models;
using FreeBodySolver.Sections;

namespace FreeBodySolver.Solver
{
    public class ModalResult
    {
        public List<int> NodeIds;
        public Dictionary<int, int> NodeMap;
        public double[] Omega;
        public double[] Period;
        public double[] Frequency;
        public double[][] Shapes;
        public double[] ShapeScale;
        public double[] PartX, PartY, SumX, SumY;
        public double TotalMass;
        public double TotalMassY;
        public double[] GammaX, GammaY;
        public int DofTotal, DofMass, DofStatic, DofFixed;
        public List<int> ReactDofs;
        public double[][] ReactShape;
        public int ModeCount { get { return Omega == null ? 0 : Omega.Length; } }
    }

    public static class ModalAnalyzer
    {
        public static ModalResult Run(Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports,
            Dictionary<int, List<LoadEntry>> nodeLoads, Dictionary<int, List<LoadEntry>> lineLoads, int maxModes)
        {
            var nodeIds = nodes.Keys.OrderBy(k => k).ToList();
            var nodeMap = new Dictionary<int, int>();
            for (int i = 0; i < nodeIds.Count; i++) nodeMap[nodeIds[i]] = i;
            int nDof = nodeIds.Count * 3;
            double E = FemSolver.E;
            double g = FemSolver.IsImperial ? 32.174 : 9.80665;
            double[,] K = new double[nDof, nDof];
            double[,] M = new double[nDof, nDof];

            var profiles = SectionDatabase.LoadProfiles();
            var materials = MaterialDatabase.LoadMaterials();
            var props = new Dictionary<string, (double A, double Iyy, double Izz)>();
            var gen = new SectionGenerator();
            var selfArea = new Dictionary<string, double>();
            foreach (var prof in profiles)
            {
                if (prof.ShapeType == "Lipped C Shape") gen.GenerateLippedC(prof.A, prof.B, prof.C, prof.t, prof.R, 2, 4, 4, 3);
                else gen.GenerateUShape(prof.A, prof.B, prof.t, prof.R, 4, 4, 3);
                double ac = FemSolver.IsImperial ? 1.07639e-5 : 1e-6;
                double ic = FemSolver.IsImperial ? 1.15822e-10 : 1e-12;
                double a = gen.Area * ac, iy = gen.Iyy * ic, iz = gen.Izz * ic;
                if (prof.IsDoubleProfile) { a *= 2; iy *= 2; iz *= 2; }
                if (prof.GrossArea > 0) { a = prof.GrossArea * ac; iy = prof.GrossIx * ic; iz = prof.GrossIy * ic; }
                props[prof.Name] = (a, iy, iz);
                selfArea[prof.Name] = prof.GrossArea > 0 ? prof.GrossArea : gen.Area * (prof.IsDoubleProfile ? 2 : 1);
            }

            foreach (var ln in lines)
            {
                var p1 = nodes[ln.A]; var p2 = nodes[ln.B];
                double dx = p2.X - p1.X, dz = p2.Y - p1.Y;
                double L = Math.Sqrt(dx * dx + dz * dz);
                if (L < 1e-6) continue;
                double c = dx / L, s = dz / L;

                double curA = FemSolver.A, curI = FemSolver.I, fs = 1.0, fw = 1.0;
                if (!string.IsNullOrEmpty(ln.SectionName) && props.ContainsKey(ln.SectionName))
                {
                    var profObj = profiles.FirstOrDefault(p => p.Name == ln.SectionName);
                    EffectiveInertia.GetFactors(ln, L, profObj, materials, out fs, out fw);
                    curA = props[ln.SectionName].A;
                    double iyy = props[ln.SectionName].Iyy * fs, izz = props[ln.SectionName].Izz * fw;
                    double al = ln.Orientation * Math.PI / 180.0;
                    curI = iyy * Math.Pow(Math.Cos(al), 2) + izz * Math.Pow(Math.Sin(al), 2);
                }

                double fA = ln.SpringMA == -1 ? 1.0 : ln.SpringMA;
                double fB = ln.SpringMB == -1 ? 1.0 : ln.SpringMB;
                double baseK = 3.0 * E * curI / L;
                double kA = (fA >= 0.999) ? -1 : (fA <= 0.001 ? 0 : baseK * fA / (1.0 - fA));
                double kB = (fB >= 0.999) ? -1 : (fB <= 0.001 ? 0 : baseK * fB / (1.0 - fB));
                double invKa = (kA < 0) ? 0.0 : (kA == 0 ? 1e20 : 1.0 / kA);
                double invKb = (kB < 0) ? 0.0 : (kB == 0 ? 1e20 : 1.0 / kB);
                double f11 = L / (3.0 * E * curI) + invKa;
                double f22 = L / (3.0 * E * curI) + invKb;
                double f12 = -L / (6.0 * E * curI);
                double det = f11 * f22 - f12 * f12;
                double S11 = f22 / det, S22 = f11 / det, S12 = -f12 / det;
                double kvv = (S11 + S22 + 2 * S12) / (L * L);
                double kvtA = (S11 + S12) / L;
                double kvtB = (S22 + S12) / L;
                double eal = E * curA / L;

                double[,] kl = new double[6, 6];
                kl[0, 0] = eal; kl[0, 3] = -eal; kl[3, 0] = -eal; kl[3, 3] = eal;
                kl[1, 1] = kvv; kl[1, 2] = kl[2, 1] = kvtA; kl[1, 4] = kl[4, 1] = -kvv; kl[1, 5] = kl[5, 1] = kvtB;
                kl[2, 2] = S11; kl[2, 4] = kl[4, 2] = -kvtA; kl[2, 5] = kl[5, 2] = S12;
                kl[4, 4] = kvv; kl[4, 5] = kl[5, 4] = -kvtB; kl[5, 5] = S22;

				List<LoadEntry> lds;
				if (lineLoads.TryGetValue(ln.Id, out lds))
				{
					foreach (var ld in lds)
					{
						if (!(ld.Group == "Self" || ld.AddToMass) || ld.Value <= 0) continue;
						double mh = ld.Value / g * L / 2.0;
						double wx, wy;
						wx = 1; wy = 1;
						int ia0 = nodeMap[ln.A] * 3, ib0 = nodeMap[ln.B] * 3;
						M[ia0, ia0] += mh * wx; M[ia0 + 1, ia0 + 1] += mh * wy;
						M[ib0, ib0] += mh * wx; M[ib0 + 1, ib0 + 1] += mh * wy;
					}
				}

				bool hasSelf = lineLoads.TryGetValue(ln.Id, out var chkLds) && chkLds.Any(q => q.Group == "Self" && q.Value > 0);
				if (!hasSelf && !string.IsNullOrEmpty(ln.SectionName) && selfArea.TryGetValue(ln.SectionName, out var aMm2) && aMm2 > 0)
				{
					var pf = profiles.FirstOrDefault(p => p.Name == ln.SectionName);
					double dens = pf != null && pf.MaterialDensity > 0 ? pf.MaterialDensity : 7850.0;
					double wSelf = aMm2 * 1e-6 * dens * 9.80665 / 1000.0;
					if (FemSolver.IsImperial) wSelf *= 0.0685218;
					double mhs = wSelf / g * L / 2.0;
					int sa = nodeMap[ln.A] * 3, sb = nodeMap[ln.B] * 3;
					M[sa, sa] += mhs; M[sa + 1, sa + 1] += mhs;
					M[sb, sb] += mhs; M[sb + 1, sb + 1] += mhs;
				}

				double[,] T = new double[6, 6];
				T[0, 0] = c; T[0, 1] = s; T[1, 0] = -s; T[1, 1] = c; T[2, 2] = 1;
				T[3, 3] = c; T[3, 4] = s; T[4, 3] = -s; T[4, 4] = c; T[5, 5] = 1;
				double[,] kg = Mul(Transpose(T), Mul(kl, T));
				int a0 = nodeMap[ln.A] * 3, b0 = nodeMap[ln.B] * 3;
				int[] d = { a0, a0 + 1, a0 + 2, b0, b0 + 1, b0 + 2 };
				for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) K[d[i], d[j]] += kg[i, j];
			}

			foreach (var kv in nodeLoads)
			{
				if (!nodeMap.ContainsKey(kv.Key)) continue;
				int i0 = nodeMap[kv.Key] * 3;
				foreach (var ld in kv.Value)
				{
					if (!ld.AddToMass || ld.Value <= 0) continue;
					double mn = ld.Value / g;
					M[i0, i0] += mn; M[i0 + 1, i0 + 1] += mn;
				}
			}

			var fixedDof = new bool[nDof];
			foreach (var kv in supports)
			{
				if (!nodeMap.ContainsKey(kv.Key)) continue;
				int idx = nodeMap[kv.Key] * 3;
				if (kv.Value.Tx) fixedDof[idx] = true;
				if (kv.Value.Ty) fixedDof[idx + 1] = true;
				if (kv.Value.Rz) fixedDof[idx + 2] = true;
			}
			for (int i = 0; i < nodeIds.Count; i++) { int rd = i * 3 + 2; if (Math.Abs(K[rd, rd]) < 1e-6) fixedDof[rd] = true; }

			var massDofs = new List<int>(); var statDofs = new List<int>();
			for (int i = 0; i < nDof; i++)
			{
				if (fixedDof[i]) continue;
				if (i % 3 != 2 && M[i, i] > 1e-12) massDofs.Add(i); else statDofs.Add(i);
			}
			int na = massDofs.Count, nb = statDofs.Count;
			double totalX = 0, totalY = 0;
			for (int i = 0; i < nDof; i += 3) { if (!fixedDof[i]) totalX += M[i, i]; if (!fixedDof[i + 1]) totalY += M[i + 1, i + 1]; }
			if (na == 0) throw new InvalidOperationException("No mass found. Lines with assigned sections or loads marked 'Add To Mass' are required.");

			double[,] Kred = new double[na, na];
			for (int i = 0; i < na; i++) for (int j = 0; j < na; j++) Kred[i, j] = K[massDofs[i], massDofs[j]];
			double[,] Xs = null;
			if (nb > 0)
			{
				double[,] Kbb = new double[nb, nb], Kba = new double[nb, na];
				for (int i = 0; i < nb; i++)
				{
					for (int j = 0; j < nb; j++) Kbb[i, j] = K[statDofs[i], statDofs[j]];
					for (int j = 0; j < na; j++) Kba[i, j] = K[statDofs[i], massDofs[j]];
				}
				Xs = GaussSolve(Kbb, nb, Kba, na);
				for (int i = 0; i < na; i++)
					for (int j = 0; j < na; j++)
					{
						double s2 = 0;
						for (int k = 0; k < nb; k++) s2 += K[massDofs[i], statDofs[k]] * Xs[k, j];
						Kred[i, j] -= s2;
					}
			}

			double[] sm = new double[na];
			for (int i = 0; i < na; i++) sm[i] = Math.Sqrt(M[massDofs[i], massDofs[i]]);
			double[,] A = new double[na, na];
			for (int i = 0; i < na; i++) for (int j = 0; j < na; j++) A[i, j] = 0.5 * (Kred[i, j] + Kred[j, i]) / (sm[i] * sm[j]);

			Jacobi(A, na, out double[] w2, out double[,] V);
			var order = Enumerable.Range(0, na).Where(i => w2[i] > 1e-6).OrderBy(i => w2[i]).Take(maxModes).ToList();
			int nm = order.Count;
			if (nm == 0) throw new InvalidOperationException("No valid mode found (the system may be a mechanism).");

			var res = new ModalResult
			{
				NodeIds = nodeIds, NodeMap = nodeMap, TotalMass = totalX,
				Omega = new double[nm], Period = new double[nm], Frequency = new double[nm],
				Shapes = new double[nm][], ShapeScale = new double[nm],
				PartX = new double[nm], PartY = new double[nm], SumX = new double[nm], SumY = new double[nm]
			};
			double cx = 0, cy = 0;
			res.TotalMassY = totalY; res.GammaX = new double[nm]; res.GammaY = new double[nm];
			res.DofTotal = nDof; res.DofMass = na; res.DofStatic = nb; res.DofFixed = fixedDof.Count(b => b);
			res.ReactDofs = Enumerable.Range(0, nDof).Where(i => fixedDof[i] && i % 3 != 2).ToList();
			res.ReactShape = new double[nm][];
			for (int m = 0; m < nm; m++)
			{
				int col = order[m];
				double[] phi = new double[na];
				double gx = 0, gy = 0;
				for (int i = 0; i < na; i++)
				{
					phi[i] = V[i, col] / sm[i];
					double mi = sm[i] * sm[i];
					if (massDofs[i] % 3 == 0) gx += phi[i] * mi; else gy += phi[i] * mi;
				}
				double w = Math.Sqrt(w2[col]);
				res.Omega[m] = w; res.Period[m] = 2 * Math.PI / w; res.Frequency[m] = w / (2 * Math.PI);
				res.GammaX[m] = gx; res.GammaY[m] = gy;
				res.PartX[m] = totalX > 0 ? gx * gx / totalX : 0; res.PartY[m] = totalY > 0 ? gy * gy / totalY : 0;
				cx += res.PartX[m]; cy += res.PartY[m]; res.SumX[m] = cx; res.SumY[m] = cy;

				double[] full = new double[nDof];
				for (int i = 0; i < na; i++) full[massDofs[i]] = phi[i];
				for (int k = 0; k < nb; k++)
				{
					double s2 = 0;
					for (int j = 0; j < na; j++) s2 += Xs[k, j] * phi[j];
					full[statDofs[k]] = -s2;
				}
				double mx = 0;
				for (int i = 0; i < nDof; i++) if (i % 3 != 2) mx = Math.Max(mx, Math.Abs(full[i]));
				res.ShapeScale[m] = mx > 0 ? mx : 1.0;
				if (mx > 0)
				{
					for (int i = 0; i < nDof; i++) full[i] /= mx;
					int big = 0; double bv = 0;
					for (int i = 0; i < nDof; i++) if (i % 3 != 2 && Math.Abs(full[i]) > bv) { bv = Math.Abs(full[i]); big = i; }
					if (full[big] < 0) for (int i = 0; i < nDof; i++) full[i] = -full[i];
				}
				res.Shapes[m] = full;
				res.ReactShape[m] = new double[res.ReactDofs.Count];
				for (int k = 0; k < res.ReactDofs.Count; k++)
				{
					double rs = 0; int fd = res.ReactDofs[k];
					for (int j = 0; j < nDof; j++) if (!fixedDof[j]) rs += K[fd, j] * full[j];
					res.ReactShape[m][k] = rs * res.ShapeScale[m];
				}
			}
            return res;
        }

		private static double[,] GaussSolve(double[,] A, int n, double[,] B, int m)
		{
			double[,] a = (double[,])A.Clone(); double[,] b = (double[,])B.Clone();
			for (int p = 0; p < n; p++)
			{
				int piv = p; double mxv = Math.Abs(a[p, p]);
				for (int r = p + 1; r < n; r++) if (Math.Abs(a[r, p]) > mxv) { mxv = Math.Abs(a[r, p]); piv = r; }
				if (mxv < 1e-12) throw new InvalidOperationException("System is unstable (mechanism). Check supports and connections.");
				if (piv != p)
				{
					for (int c = 0; c < n; c++) { double t = a[p, c]; a[p, c] = a[piv, c]; a[piv, c] = t; }
					for (int c = 0; c < m; c++) { double t = b[p, c]; b[p, c] = b[piv, c]; b[piv, c] = t; }
				}
				for (int r = p + 1; r < n; r++)
				{
					double f = a[r, p] / a[p, p];
					if (f == 0) continue;
					for (int c = p; c < n; c++) a[r, c] -= f * a[p, c];
					for (int c = 0; c < m; c++) b[r, c] -= f * b[p, c];
				}
			}
			double[,] x = new double[n, m];
			for (int c = 0; c < m; c++)
				for (int r = n - 1; r >= 0; r--)
				{
					double s = b[r, c];
					for (int k = r + 1; k < n; k++) s -= a[r, k] * x[k, c];
					x[r, c] = s / a[r, r];
				}
			return x;
		}

        private static double[,] Cholesky(double[,] M, int n)
        {
            double[,] L = new double[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j <= i; j++)
                {
                    double sum = M[i, j];
                    for (int k = 0; k < j; k++) sum -= L[i, k] * L[j, k];
                    if (i == j)
                    {
                        if (sum <= 1e-14) throw new InvalidOperationException("Mass matrix is not positive definite. Some degrees of freedom have no mass.");
                        L[i, i] = Math.Sqrt(sum);
                    }
                    else L[i, j] = sum / L[j, j];
                }
            }
            return L;
        }

        private static void Jacobi(double[,] a, int n, out double[] w, out double[,] v)
        {
            v = new double[n, n];
            for (int i = 0; i < n; i++) v[i, i] = 1.0;
            for (int sweep = 0; sweep < 100; sweep++)
            {
                double off = 0, diag = 0;
                for (int i = 0; i < n; i++) { diag += a[i, i] * a[i, i]; for (int j = i + 1; j < n; j++) off += a[i, j] * a[i, j]; }
                if (off <= 1e-24 * Math.Max(diag, 1e-300)) break;
                for (int p = 0; p < n - 1; p++)
                {
                    for (int q = p + 1; q < n; q++)
                    {
                        double apq = a[p, q];
                        if (Math.Abs(apq) < 1e-300) continue;
                        double theta = (a[q, q] - a[p, p]) / (2.0 * apq);
                        double t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1.0));
                        if (theta == 0) t = 1.0;
                        double c = 1.0 / Math.Sqrt(t * t + 1.0), s = t * c;
                        for (int k = 0; k < n; k++)
                        {
                            double akp = a[k, p], akq = a[k, q];
                            a[k, p] = c * akp - s * akq; a[k, q] = s * akp + c * akq;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            double apk = a[p, k], aqk = a[q, k];
                            a[p, k] = c * apk - s * aqk; a[q, k] = s * apk + c * aqk;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            double vkp = v[k, p], vkq = v[k, q];
                            v[k, p] = c * vkp - s * vkq; v[k, q] = s * vkp + c * vkq;
                        }
                    }
                }
            }
            w = new double[n];
            for (int i = 0; i < n; i++) w[i] = a[i, i];
        }

        private static double[,] Transpose(double[,] m)
        {
            int r = m.GetLength(0), c = m.GetLength(1);
            var t = new double[c, r];
            for (int i = 0; i < r; i++) for (int j = 0; j < c; j++) t[j, i] = m[i, j];
            return t;
        }

        private static double[,] Mul(double[,] a, double[,] b)
        {
            int r = a.GetLength(0), c = b.GetLength(1), m = a.GetLength(1);
            var res = new double[r, c];
            for (int i = 0; i < r; i++) for (int j = 0; j < c; j++) { double s = 0; for (int k = 0; k < m; k++) s += a[i, k] * b[k, j]; res[i, j] = s; }
            return res;
        }
    }
}

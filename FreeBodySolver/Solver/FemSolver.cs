using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using FreeBodySolver.Models;
using FreeBodySolver.Sections;
using FreeBodySolver.Core;

namespace FreeBodySolver.Solver
{
    public class UnstableDofException : InvalidOperationException
    {
        public int Dof { get; }
        public UnstableDofException(int dof, string message) : base(message) { Dof = dof; }
    }
    public class FemSolver
    {
        public static int GlobalSegments = GlobalSettings.Segments;
        public static double E = 2e8;
        public static double A = 0.01;
        public static double I = 5e-5;
        public static bool IsImperial = false;

        public class LoadCombo { public string Name { get; set; } public Dictionary<string, double> Factors { get; set; } public LoadCombo(string name, Dictionary<string, double> factors) { Name = name; Factors = factors; } }
        public const string EnvelopeName = "Str Envelope";
        public static Dictionary<string, LoadCombo> LastSolvedCombos = new Dictionary<string, LoadCombo>();

        public static Dictionary<string, (double[] U, double[] R)> Solve(Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports, Dictionary<int, List<LoadEntry>> nodeLoads, Dictionary<int, List<LoadEntry>> lineLoads)
        {
            var nodeIds = nodes.Keys.OrderBy(k => k).ToList();
            var nodeMap = new Dictionary<int, int>();
            for (int i = 0; i < nodeIds.Count; i++) nodeMap[nodeIds[i]] = i;
            int nDof = nodeIds.Count * 3;
            double[,] K = new double[nDof, nDof];

            var profiles = SectionDatabase.LoadProfiles();
            var profileProps = new Dictionary<string, (double A, double Iyy, double Izz)>();
            SectionGenerator generator = new SectionGenerator();

            var usedSections = new HashSet<string>(lines.Where(l => !string.IsNullOrEmpty(l.SectionName)).Select(l => l.SectionName));
            foreach (var prof in profiles.Where(p => usedSections.Contains(p.Name)))
            {
                if (prof.ShapeType == "Lipped C Shape") generator.GenerateLippedC(prof.A, prof.B, prof.C, prof.t, prof.R, 2, 4, 4, 3);
                else generator.GenerateUShape(prof.A, prof.B, prof.t, prof.R, 4, 4, 3);

                double area_conv = IsImperial ? 1.07639e-5 : 1e-6;
                double i_conv = IsImperial ? 1.15822e-10 : 1e-12;
                double area_val = generator.Area * area_conv;
                double iyy_val = generator.Iyy * i_conv; // Güçlü eksen
                double izz_val = generator.Izz * i_conv; // Zayıf eksen

                if (prof.IsDoubleProfile) { area_val *= 2; iyy_val *= 2; izz_val *= 2; }
                if (prof.GrossArea > 0) { area_val = prof.GrossArea * area_conv; iyy_val = prof.GrossIx * i_conv; izz_val = prof.GrossIy * i_conv; }
                profileProps[prof.Name] = (area_val, iyy_val, izz_val);
            }

            var materialsList = MaterialDatabase.LoadMaterials();
            var ieffFactors = new Dictionary<int, (double Strong, double Weak)>();
            foreach (var ln in lines)
            {
                double fs = 1.0, fw = 1.0;
                if (!string.IsNullOrEmpty(ln.SectionName))
                {
                    var profObj = profiles.FirstOrDefault(p => p.Name == ln.SectionName);
                    var q1 = nodes[ln.A]; var q2 = nodes[ln.B];
                    double Lt0 = Math.Sqrt((q2.X - q1.X) * (q2.X - q1.X) + (q2.Y - q1.Y) * (q2.Y - q1.Y));
                    EffectiveInertia.GetFactors(ln, Lt0, profObj, materialsList, out fs, out fw);
                }
                ieffFactors[ln.Id] = (fs, fw);
            }

            foreach (var ln in lines)
            {
                var p1 = nodes[ln.A]; var p2 = nodes[ln.B];
                double dx = p2.X - p1.X; double dz = p2.Y - p1.Y; // Frame düzlemi X-Z
                double L = Math.Sqrt(dx * dx + dz * dz);
                if (L < 1e-6) continue;
                double c = dx / L; double s = dz / L;

                double currentA = A; double currentI = I;

                if (!string.IsNullOrEmpty(ln.SectionName) && profileProps.ContainsKey(ln.SectionName))
                {
                    currentA = profileProps[ln.SectionName].A;
                    double currentIyy = profileProps[ln.SectionName].Iyy * ieffFactors[ln.Id].Strong; // Güçlü Eksen (My)
                    double currentIzz = profileProps[ln.SectionName].Izz * ieffFactors[ln.Id].Weak; // Zayıf Eksen (Mz)

                    double alphaRad = ln.Orientation * Math.PI / 180.0;
                    currentI = currentIyy * Math.Pow(Math.Cos(alphaRad), 2) + currentIzz * Math.Pow(Math.Sin(alphaRad), 2);
                }

                double fA = ln.SpringMA == -1 ? 1.0 : ln.SpringMA;
                double fB = ln.SpringMB == -1 ? 1.0 : ln.SpringMB;
                double baseK = 3.0 * E * currentI / L;
                double kA = (fA >= 0.999) ? -1 : (fA <= 0.001 ? 0 : baseK * fA / (1.0 - fA));
                double kB = (fB >= 0.999) ? -1 : (fB <= 0.001 ? 0 : baseK * fB / (1.0 - fB));
                double invKa = (kA < 0) ? 0.0 : (kA == 0 ? 1e20 : 1.0 / kA);
                double invKb = (kB < 0) ? 0.0 : (kB == 0 ? 1e20 : 1.0 / kB);

                double f11 = L / (3.0 * E * currentI) + invKa;
                double f22 = L / (3.0 * E * currentI) + invKb;
                double f12 = -L / (6.0 * E * currentI);
                double det = f11 * f22 - f12 * f12;
                double S11 = f22 / det; double S22 = f11 / det; double S12 = -f12 / det;

                double k_vAvA = (S11 + S22 + 2 * S12) / (L * L);
                double k_vAthetaA = (S11 + S12) / L;
                double k_vAthetaB = (S22 + S12) / L;

                double[,] kLocal = new double[6, 6];
                double ea_l = E * currentA / L;

                kLocal[0, 0] = ea_l; kLocal[0, 3] = -ea_l; kLocal[3, 0] = -ea_l; kLocal[3, 3] = ea_l;
                kLocal[1, 1] = k_vAvA; kLocal[1, 2] = kLocal[2, 1] = k_vAthetaA; kLocal[1, 4] = kLocal[4, 1] = -k_vAvA; kLocal[1, 5] = kLocal[5, 1] = k_vAthetaB;
                kLocal[2, 2] = S11; kLocal[2, 4] = kLocal[4, 2] = -k_vAthetaA; kLocal[2, 5] = kLocal[5, 2] = S12;
                kLocal[4, 4] = k_vAvA; kLocal[4, 5] = kLocal[5, 4] = -k_vAthetaB; kLocal[5, 5] = S22;

                double[,] T = new double[6, 6];
                T[0, 0] = c; T[0, 1] = s; T[1, 0] = -s; T[1, 1] = c; T[2, 2] = 1;
                T[3, 3] = c; T[3, 4] = s; T[4, 3] = -s; T[4, 4] = c; T[5, 5] = 1;

                double[,] kG = MultiplyMatrix(Transpose(T), MultiplyMatrix(kLocal, T));
                int[] dofs = new int[] { nodeMap[ln.A] * 3, nodeMap[ln.A] * 3 + 1, nodeMap[ln.A] * 3 + 2, nodeMap[ln.B] * 3, nodeMap[ln.B] * 3 + 1, nodeMap[ln.B] * 3 + 2 };
                for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) K[dofs[i], dofs[j]] += kG[i, j];
            }

            double[,] K_orig = new double[nDof, nDof]; Array.Copy(K, K_orig, K.Length);
            Action<int> constrainDof = (dof) => { for (int i = 0; i < nDof; i++) { K[dof, i] = 0.0; K[i, dof] = 0.0; } K[dof, dof] = 1.0; };

            foreach (var kv in supports)
            {
                if (!nodeMap.ContainsKey(kv.Key)) continue;
                int idx = nodeMap[kv.Key];
                if (kv.Value.Tx) constrainDof(idx * 3);
                if (kv.Value.Ty) constrainDof(idx * 3 + 1);
                if (kv.Value.Rz) constrainDof(idx * 3 + 2);
            }

            var autoFixedRot = new HashSet<int>();
            foreach (var id in nodeIds)
            {
                int rd = nodeMap[id] * 3 + 2;
                if (Math.Abs(K_orig[rd, rd]) < 1e-6) { constrainDof(rd); autoFixedRot.Add(rd); }
            }

            var uniqueGroups = new HashSet<string>();
            foreach (var kv in nodeLoads) foreach (var ld in kv.Value) uniqueGroups.Add(ld.Group);
            foreach (var kv in lineLoads) foreach (var ld in kv.Value) uniqueGroups.Add(ld.Group);
            if (uniqueGroups.Count == 0) throw new InvalidOperationException("There is no load in the model.");

            var activeCombos = BuildCombos(uniqueGroups);
            LastSolvedCombos.Clear();
            var resultsByCombo = new Dictionary<string, (double[] U, double[] R)>();

            foreach (var combo in activeCombos)
            {
                LastSolvedCombos[combo.Name] = combo;
                double[] F = new double[nDof];

                foreach (var ln in lines)
                {
                    if (lineLoads.ContainsKey(ln.Id))
                    {
                        if (lineLoads[ln.Id].Count > 0)
                        {
                            var p1 = nodes[ln.A]; var p2 = nodes[ln.B];
                            double dx = p2.X - p1.X; double dz = p2.Y - p1.Y;
                            double L = Math.Sqrt(dx * dx + dz * dz);
                            if (L < 1e-6) continue;
                            double c = dx / L; double s = dz / L;

                            LoadResolver.Resolve(lineLoads[ln.Id], combo.Factors, c, s, ln.Orientation, out double w_loc_x, out double w_loc_z, out _);

                            double currentI = I;
                            if (!string.IsNullOrEmpty(ln.SectionName) && profileProps.ContainsKey(ln.SectionName))
                            {
                                double currentIyy = profileProps[ln.SectionName].Iyy * ieffFactors[ln.Id].Strong;
                                double currentIzz = profileProps[ln.SectionName].Izz * ieffFactors[ln.Id].Weak;
                                double alphaRad = ln.Orientation * Math.PI / 180.0;
                                currentI = currentIyy * Math.Pow(Math.Cos(alphaRad), 2) + currentIzz * Math.Pow(Math.Sin(alphaRad), 2);
                            }

                            double fA = ln.SpringMA == -1 ? 1.0 : ln.SpringMA; double fB = ln.SpringMB == -1 ? 1.0 : ln.SpringMB;
                            double baseK = 3.0 * E * currentI / L;
                            double realKa = (fA >= 0.999) ? -1 : (fA <= 0.001 ? 0 : baseK * fA / (1.0 - fA));
                            double realKb = (fB >= 0.999) ? -1 : (fB <= 0.001 ? 0 : baseK * fB / (1.0 - fB));
                            double invKa = (realKa < 0) ? 0.0 : (realKa == 0 ? 1e20 : 1.0 / realKa);
                            double invKb = (realKb < 0) ? 0.0 : (realKb == 0 ? 1e20 : 1.0 / realKb);

                            double f11 = L / (3.0 * E * currentI) + invKa; double f22 = L / (3.0 * E * currentI) + invKb; double f12 = -L / (6.0 * E * currentI);
                            double det = f11 * f22 - f12 * f12;
                            double S11 = f22 / det; double S22 = f11 / det; double S12 = -f12 / det;

                            double f_m_A = (S11 - S12) * (w_loc_z * L * L * L) / (24.0 * E * currentI);
                            double f_m_B = (S12 - S22) * (w_loc_z * L * L * L) / (24.0 * E * currentI);
                            double f_z_A = w_loc_z * L / 2.0 + (f_m_A + f_m_B) / L;
                            double f_z_B = w_loc_z * L / 2.0 - (f_m_A + f_m_B) / L;
                            double f_x_A = w_loc_x * L / 2.0; double f_x_B = w_loc_x * L / 2.0;

                            double f_glob_x_A = f_x_A * c - f_z_A * s; double f_glob_z_A = f_x_A * s + f_z_A * c;
                            double f_glob_x_B = f_x_B * c - f_z_B * s; double f_glob_z_B = f_x_B * s + f_z_B * c;

                            int[] dofs = new int[] { nodeMap[ln.A] * 3, nodeMap[ln.A] * 3 + 1, nodeMap[ln.A] * 3 + 2, nodeMap[ln.B] * 3, nodeMap[ln.B] * 3 + 1, nodeMap[ln.B] * 3 + 2 };

                            F[dofs[0]] += f_glob_x_A; F[dofs[1]] += f_glob_z_A; F[dofs[2]] += f_m_A;
                            F[dofs[3]] += f_glob_x_B; F[dofs[4]] += f_glob_z_B; F[dofs[5]] += f_m_B;
                        }
                    }
                }

                foreach (var kv in nodeLoads)
                {
                    if (!nodeMap.ContainsKey(kv.Key)) continue;
                    int idx = nodeMap[kv.Key];
                    foreach (var ld in kv.Value)
                    {
                        if (!combo.Factors.ContainsKey(ld.Group)) continue;
                        double val = ld.Value * combo.Factors[ld.Group];
                        if (ld.Dir == LoadDirection.PlusX) F[idx * 3] += val;
                        if (ld.Dir == LoadDirection.MinusX) F[idx * 3] -= val;
                        if (ld.Dir == LoadDirection.PlusY) F[idx * 3 + 1] += val;
                        if (ld.Dir == LoadDirection.MinusY) F[idx * 3 + 1] -= val;
                    }
                }

                double[] F_orig = new double[nDof]; Array.Copy(F, F_orig, nDof);
                foreach (var kv in supports)
                {
                    if (!nodeMap.ContainsKey(kv.Key)) continue;
                    int idx = nodeMap[kv.Key];
                    if (kv.Value.Tx) F[idx * 3] = 0;
                    if (kv.Value.Ty) F[idx * 3 + 1] = 0;
                    if (kv.Value.Rz) F[idx * 3 + 2] = 0;
                }

                foreach (var d in autoFixedRot) F[d] = 0;
                double[] U;
                try { U = SolveGauss(K, F); }
                catch (UnstableDofException ex)
                {
                    string dir = ex.Dof % 3 == 0 ? "X ötelenmesi" : (ex.Dof % 3 == 1 ? "Y ötelenmesi" : "Z dönmesi");
                    throw new InvalidOperationException($"Sistem stabil değil. Kararsız serbestlik: Node {nodeIds[ex.Dof / 3]}, {dir} (Kombinasyon: {combo.Name}). Mesnetleri ve bağlantıları kontrol edin; truss düğümlerinde mekanizma (üçgenlenmemiş / doğrusal düğüm) olabilir.");
                }
                double[] R = new double[nDof];
                for (int i = 0; i < nDof; i++)
                {
                    double ku = 0; for (int j = 0; j < nDof; j++) ku += K_orig[i, j] * U[j];
                    R[i] = ku - F_orig[i];
                }
                resultsByCombo[combo.Name] = (U, R);
            }
            var lrfdNames = activeCombos.Where(c => IsStrengthCombo(c.Name)).Select(c => c.Name).ToList();
            if (lrfdNames.Count == 0) return resultsByCombo;
            double[] envU = new double[nDof], envR = new double[nDof];
            foreach (var nm in lrfdNames)
            {
                var rr = resultsByCombo[nm];
                for (int i = 0; i < nDof; i++)
                {
                    if (Math.Abs(rr.U[i]) > Math.Abs(envU[i])) envU[i] = rr.U[i];
                    if (Math.Abs(rr.R[i]) > Math.Abs(envR[i])) envR[i] = rr.R[i];
                }
            }
            string lastLrfd = lrfdNames[lrfdNames.Count - 1];
            var ordered = new Dictionary<string, (double[] U, double[] R)>();
            var orderedCombos = new Dictionary<string, LoadCombo>();
            foreach (var combo in activeCombos)
            {
                ordered[combo.Name] = resultsByCombo[combo.Name];
                orderedCombos[combo.Name] = combo;
                if (combo.Name == lastLrfd)
                {
                    ordered[EnvelopeName] = (envU, envR);
                    orderedCombos[EnvelopeName] = new LoadCombo(EnvelopeName, new Dictionary<string, double>());
                }
            }
            LastSolvedCombos.Clear();
            foreach (var kv in orderedCombos) LastSolvedCombos[kv.Key] = kv.Value;
            return ordered;
        }

        public static double[,] MultiplyMatrix(double[,] A, double[,] B) { int rA = A.GetLength(0); int cA = A.GetLength(1); int cB = B.GetLength(1); double[,] res = new double[rA, cB]; for (int i = 0; i < rA; i++) for (int j = 0; j < cB; j++) for (int k = 0; k < cA; k++) res[i, j] += A[i, k] * B[k, j]; return res; }
        public static double[] Multiply(double[,] A, double[] B) { int r = A.GetLength(0); int c = A.GetLength(1); double[] res = new double[r]; for (int i = 0; i < r; i++) for (int j = 0; j < c; j++) res[i] += A[i, j] * B[j]; return res; }
        public static double[,] Transpose(double[,] A) { int r = A.GetLength(0); int c = A.GetLength(1); double[,] res = new double[c, r]; for (int i = 0; i < r; i++) for (int j = 0; j < c; j++) res[j, i] = A[i, j]; return res; }
        private static double[] SolveGauss(double[,] A, double[] B)
        {
            int n = B.Length;
            double[] x = new double[n];
            double[,] a = new double[n, n + 1];
            for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) a[i, j] = A[i, j]; a[i, n] = B[i]; }

            for (int i = 0; i < n; i++)
            {
                double maxEl = Math.Abs(a[i, i]); int maxRow = i;
                for (int k = i + 1; k < n; k++) { if (Math.Abs(a[k, i]) > maxEl) { maxEl = Math.Abs(a[k, i]); maxRow = k; } }
                for (int k = i; k < n + 1; k++) { double tmp = a[maxRow, k]; a[maxRow, k] = a[i, k]; a[i, k] = tmp; }
                if (Math.Abs(a[i, i]) < 1e-9) throw new UnstableDofException(i, "Sistem stabil değil.");
                for (int k = i + 1; k < n; k++)
                {
                    double c = -a[k, i] / a[i, i];
                    for (int j = i; j < n + 1; j++) { if (i == j) a[k, j] = 0; else a[k, j] += c * a[i, j]; }
                }
            }

            for (int i = n - 1; i >= 0; i--)
            {
                x[i] = a[i, n] / a[i, i];
                for (int k = i - 1; k >= 0; k--) a[k, n] -= a[k, i] * x[i];
            }
            return x;
        }

        public static void RestoreCombos(IEnumerable<string> groups, IEnumerable<string> resultNames)
        {
            var names = new HashSet<string>(resultNames);
            LastSolvedCombos.Clear();
            foreach (var combo in BuildCombos(groups))
                if (names.Contains(combo.Name)) LastSolvedCombos[combo.Name] = combo;
            if (names.Contains(EnvelopeName))
                LastSolvedCombos[EnvelopeName] = new LoadCombo(EnvelopeName, new Dictionary<string, double>());
        }

        public static List<LoadCombo> BuildCombos(IEnumerable<string> groups)
        {
            var uniqueGroups = new HashSet<string>(groups.Where(g => !string.IsNullOrEmpty(g)));
            var allCombos = new List<LoadCombo>();
            foreach (var g in uniqueGroups) allCombos.Add(new LoadCombo($"Basic: {g}", new Dictionary<string, double> { { g, 1.0 } }));

            // Tam LRFD Kombinasyon Seti (Eurocode aktifken EN 1990 seti kullanilir)
            if (IsEurocodeActive) AddEurocodeCombos(allCombos);
            else
            {
            allCombos.Add(new LoadCombo("LRFD 1: 1.4D", new Dictionary<string, double> { { "Dead Load", 1.4 } }));
            allCombos.Add(new LoadCombo("LRFD 2: 1.2D + 1.6L + 0.5S", new Dictionary<string, double> { { "Dead Load", 1.2 }, { "Live Load", 1.6 }, { "Snow Load", 0.5 } }));
            allCombos.Add(new LoadCombo("LRFD 3: 1.2D + 1.6S + 1.0L", new Dictionary<string, double> { { "Dead Load", 1.2 }, { "Snow Load", 1.6 }, { "Live Load", 1.0 } }));
            allCombos.Add(new LoadCombo("LRFD 4: 1.2D + 1.0W_pres + 1.0L + 0.5S", new Dictionary<string, double> { { "Dead Load", 1.2 }, { "WindLoadPressure", 1.0 }, { "Live Load", 1.0 }, { "Snow Load", 0.5 } }));
            allCombos.Add(new LoadCombo("LRFD 5: 1.2D + 1.0W_suc + 1.0L + 0.5S", new Dictionary<string, double> { { "Dead Load", 1.2 }, { "WindLoadSuction", 1.0 }, { "Live Load", 1.0 }, { "Snow Load", 0.5 } }));
            allCombos.Add(new LoadCombo("LRFD 6: 0.9D + 1.0W_pres", new Dictionary<string, double> { { "Dead Load", 0.9 }, { "WindLoadPressure", 1.0 } }));
            allCombos.Add(new LoadCombo("LRFD 7: 0.9D + 1.0W_suc", new Dictionary<string, double> { { "Dead Load", 0.9 }, { "WindLoadSuction", 1.0 } }));
            allCombos.Add(new LoadCombo("LRFD 8: 1.2D + 1.6Lr + 1.0L", new Dictionary<string, double> { { "Dead Load", 1.2 }, { "Roof Live Load", 1.6 }, { "Live Load", 1.0 } }));
            allCombos.Add(new LoadCombo("LRFD 9: 1.2D + 1.0W_pres + 1.0L + 0.5Lr", new Dictionary<string, double> { { "Dead Load", 1.2 }, { "WindLoadPressure", 1.0 }, { "Live Load", 1.0 }, { "Roof Live Load", 0.5 } }));
            allCombos.Add(new LoadCombo("LRFD 10: 1.2D + 1.0W_suc + 1.0L + 0.5Lr", new Dictionary<string, double> { { "Dead Load", 1.2 }, { "WindLoadSuction", 1.0 }, { "Live Load", 1.0 }, { "Roof Live Load", 0.5 } }));
            }

            // Servis Kombinasyonlari (ASCE 7 Commentary App. C / ASD 2.4 temelli)
            allCombos.Add(new LoadCombo("SERV 1: D + L", new Dictionary<string, double> { { "Dead Load", 1.0 }, { "Live Load", 1.0 } }));
            allCombos.Add(new LoadCombo("SERV 2: D + Lr", new Dictionary<string, double> { { "Dead Load", 1.0 }, { "Roof Live Load", 1.0 } }));
            allCombos.Add(new LoadCombo("SERV 3: D + S", new Dictionary<string, double> { { "Dead Load", 1.0 }, { "Snow Load", 1.0 } }));
            allCombos.Add(new LoadCombo("SERV 4: D + 0.75L + 0.75Lr", new Dictionary<string, double> { { "Dead Load", 1.0 }, { "Live Load", 0.75 }, { "Roof Live Load", 0.75 } }));
            allCombos.Add(new LoadCombo("SERV 5: D + 0.75L + 0.75S", new Dictionary<string, double> { { "Dead Load", 1.0 }, { "Live Load", 0.75 }, { "Snow Load", 0.75 } }));
            allCombos.Add(new LoadCombo("SERV 6: D + 0.5L + 0.7W_pres", new Dictionary<string, double> { { "Dead Load", 1.0 }, { "Live Load", 0.5 }, { "WindLoadPressure", 0.7 } }));
            allCombos.Add(new LoadCombo("SERV 7: D + 0.5L + 0.7W_suc", new Dictionary<string, double> { { "Dead Load", 1.0 }, { "Live Load", 0.5 }, { "WindLoadSuction", 0.7 } }));
            allCombos.Add(new LoadCombo("SERV 8: L", new Dictionary<string, double> { { "Live Load", 1.0 } }));
            allCombos.Add(new LoadCombo("SERV 9: 0.42W_pres (10 yr)", new Dictionary<string, double> { { "WindLoadPressure", 0.42 } }));
            allCombos.Add(new LoadCombo("SERV 10: 0.42W_suc (10 yr)", new Dictionary<string, double> { { "WindLoadSuction", 0.42 } }));

            var liveGroups = uniqueGroups.Where(u => u == "Live Load" || u.StartsWith("Live Load ")).OrderBy(u => u).ToList();
            var expanded = new List<LoadCombo>();
            foreach (var cb in allCombos)
            {
                if (cb.Name.StartsWith("Basic:") || !cb.Factors.TryGetValue("Live Load", out double lf) || liveGroups.Count == 0) { expanded.Add(cb); continue; }
                foreach (var lg in liveGroups)
                {
                    var f = new Dictionary<string, double>(cb.Factors);
                    f.Remove("Live Load");
                    f[lg] = lf;
                    expanded.Add(new LoadCombo(liveGroups.Count > 1 ? cb.Name + " [" + lg + "]" : cb.Name, f));
                }
            }
            allCombos = expanded;

            foreach (var cb in allCombos)
                if (cb.Factors.ContainsKey("Dead Load") && !cb.Factors.ContainsKey("Self")) cb.Factors["Self"] = cb.Factors["Dead Load"];

            var result = allCombos.Where(c => c.Factors.Keys.Any(k => uniqueGroups.Contains(k))).ToList();
            if (!IsEurocodeActive) return result;

            // EN 1990 combinations collapse onto each other when some actions are absent; keep the first of each distinct set.
            var seen = new HashSet<string>();
            return result.Where(c => c.Name.StartsWith("EC ") ? seen.Add(string.Join(",", c.Factors.Where(kv => uniqueGroups.Contains(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + kv.Value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)))) : true).ToList();
        }

        public static bool IsEurocodeActive { get { return FreeBodySolver.Design.DesignCodeRegistry.Active.Id == "EC3"; } }

        public static bool IsStrengthCombo(string name) { return name.StartsWith("LRFD") || name.StartsWith("EC "); }

        // EN 1990 Eq. 6.10 (STR, set B): gG = 1.35 (1.0 favourable), gQ = 1.5, psi0: imposed 0.7, snow 0.5, wind 0.6, roof imposed (cat. H) 0.
        static void AddEurocodeCombos(List<LoadCombo> list)
        {
            Func<string, double[], LoadCombo> mk = (name, f) =>
            {
                var d = new Dictionary<string, double> { { "Dead Load", f[0] } };
                if (f[1] != 0) d["Live Load"] = f[1];
                if (f[2] != 0) d["Snow Load"] = f[2];
                if (f[3] != 0) d["WindLoadPressure"] = f[3];
                if (f[4] != 0) d["WindLoadSuction"] = f[4];
                if (f[5] != 0) d["Roof Live Load"] = f[5];
                return new LoadCombo(name, d);
            };
            //                                               D     L     S     Wp    Ws    Lr
            list.Add(mk("EC 1: 1.35D",                         new[] { 1.35, 0,    0,    0,    0,    0 }));
            list.Add(mk("EC 2: 1.35D + 1.5L + 0.75S",          new[] { 1.35, 1.5,  0.75, 0,    0,    0 }));
            list.Add(mk("EC 3: 1.35D + 1.5L + 0.75S + 0.9W_pres",  new[] { 1.35, 1.5,  0.75, 0.9,  0,    0 }));
            list.Add(mk("EC 4: 1.35D + 1.5L + 0.75S + 0.9W_suc",  new[] { 1.35, 1.5,  0.75, 0,    0.9,  0 }));
            list.Add(mk("EC 5: 1.35D + 1.5S + 1.05L",          new[] { 1.35, 1.05, 1.5,  0,    0,    0 }));
            list.Add(mk("EC 6: 1.35D + 1.5S + 1.05L + 0.9W_pres",  new[] { 1.35, 1.05, 1.5,  0.9,  0,    0 }));
            list.Add(mk("EC 7: 1.35D + 1.5S + 1.05L + 0.9W_suc",  new[] { 1.35, 1.05, 1.5,  0,    0.9,  0 }));
            list.Add(mk("EC 8: 1.35D + 1.5W_pres + 1.05L + 0.75S", new[] { 1.35, 1.05, 0.75, 1.5,  0,    0 }));
            list.Add(mk("EC 9: 1.35D + 1.5W_suc + 1.05L + 0.75S", new[] { 1.35, 1.05, 0.75, 0,    1.5,  0 }));
            list.Add(mk("EC 10: 1.35D + 1.5Lr + 1.05L",        new[] { 1.35, 1.05, 0,    0,    0,    1.5 }));
            list.Add(mk("EC 11: 1.0D + 1.5W_pres",                 new[] { 1.0,  0,    0,    1.5,  0,    0 }));
            list.Add(mk("EC 12: 1.0D + 1.5W_suc",                 new[] { 1.0,  0,    0,    0,    1.5,  0 }));
        }
    }
}

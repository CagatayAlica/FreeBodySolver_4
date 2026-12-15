using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using FreeBodySolver.Models;

namespace FreeBodySolver.Solver
{
    public static class InternalForceCalculator
    {
        private static readonly Dictionary<(FreeBodySolver.Models.SectionProfile, bool), (double A, double Iyy, double Izz)> sectionPropCache = new Dictionary<(FreeBodySolver.Models.SectionProfile, bool), (double A, double Iyy, double Izz)>();

        public static double GetEffectiveI(Line ln, double L, out double currentA)
        {
            double currentI = FemSolver.I; currentA = FemSolver.A;
            if (!string.IsNullOrEmpty(ln.SectionName))
            {
                var prof = FreeBodySolver.Core.SectionDatabase.LoadProfiles().FirstOrDefault(p => p.Name == ln.SectionName);
                if (prof != null)
                {
                    var key = (prof, FemSolver.IsImperial);
                    if (!sectionPropCache.TryGetValue(key, out var sp))
                    {
                        FreeBodySolver.Sections.SectionGenerator generator = new FreeBodySolver.Sections.SectionGenerator();
                        if (prof.ShapeType == "Lipped C Shape") generator.GenerateLippedC(prof.A, prof.B, prof.C, prof.t, prof.R, 2, 4, 4, 3);
                        else generator.GenerateUShape(prof.A, prof.B, prof.t, prof.R, 4, 4, 3);
                        double ac = FemSolver.IsImperial ? 1.07639e-5 : 1e-6; double ic = FemSolver.IsImperial ? 1.15822e-10 : 1e-12;
                        double a0 = generator.Area * ac, iy0 = generator.Iyy * ic, iz0 = generator.Izz * ic;
                        if (prof.IsDoubleProfile) { a0 *= 2; iy0 *= 2; iz0 *= 2; }
                        if (prof.GrossArea > 0) { a0 = prof.GrossArea * ac; iy0 = prof.GrossIx * ic; iz0 = prof.GrossIy * ic; }
                        sp = (a0, iy0, iz0);
                        sectionPropCache[key] = sp;
                    }
                    currentA = sp.A; double iyy_val = sp.Iyy; double izz_val = sp.Izz;
                    double alphaRad = ln.Orientation * Math.PI / 180.0;
                    EffectiveInertia.GetFactors(ln, L, prof, FreeBodySolver.Core.MaterialDatabase.LoadMaterials(), out double fStrong, out double fWeak);
                    iyy_val *= fStrong; izz_val *= fWeak;
                    currentI = iyy_val * Math.Pow(Math.Cos(alphaRad), 2) + izz_val * Math.Pow(Math.Sin(alphaRad), 2);
                }
            }
            if (currentI <= 0) currentI = 1e-5; if (currentA <= 0) currentA = 0.01;
            return currentI;
        }

        public static void GetLineDataShared(Line ln, string comboName, int segments, Dictionary<int, PointF> nodes, Dictionary<int, int> nodeMap, Dictionary<int, List<LoadEntry>> lineLoads, Dictionary<string, (double[] U, double[] R)> results, out double[] X, out double[] My_frame, out double[] Vz_frame, out double[] N, out double[] D, out double[] Mz_frame, out double[] Vy_frame, Dictionary<int, SupportCondition> supports)
        {
            X = new double[segments + 1]; My_frame = new double[segments + 1]; Vz_frame = new double[segments + 1];
            N = new double[segments + 1]; D = new double[segments + 1];
            Mz_frame = new double[segments + 1]; Vy_frame = new double[segments + 1];

            if (comboName == FemSolver.EnvelopeName)
            {
                bool first = true;
                foreach (var cn in FemSolver.LastSolvedCombos.Keys)
                {
                    if (!FemSolver.IsStrengthCombo(cn)) continue;
                    GetLineDataShared(ln, cn, segments, nodes, nodeMap, lineLoads, results, out double[] ex, out double[] emy, out double[] evz, out double[] en, out double[] ed, out double[] emz, out double[] evy, supports);
                    for (int k = 0; k <= segments; k++)
                    {
                        if (first) { X[k] = ex[k]; My_frame[k] = emy[k]; Vz_frame[k] = evz[k]; N[k] = en[k]; D[k] = ed[k]; Mz_frame[k] = emz[k]; Vy_frame[k] = evy[k]; continue; }
                        if (Math.Abs(emy[k]) > Math.Abs(My_frame[k])) My_frame[k] = emy[k];
                        if (Math.Abs(evz[k]) > Math.Abs(Vz_frame[k])) Vz_frame[k] = evz[k];
                        if (Math.Abs(en[k]) > Math.Abs(N[k])) N[k] = en[k];
                        if (Math.Abs(ed[k]) > Math.Abs(D[k])) D[k] = ed[k];
                        if (Math.Abs(emz[k]) > Math.Abs(Mz_frame[k])) Mz_frame[k] = emz[k];
                        if (Math.Abs(evy[k]) > Math.Abs(Vy_frame[k])) Vy_frame[k] = evy[k];
                    }
                    first = false;
                }
                return;
            }
            if (!results.ContainsKey(comboName)) return;
            if (!FemSolver.LastSolvedCombos.TryGetValue(comboName, out var combo)) return;
            double[] U = results[comboName].U;
            if (!nodes.TryGetValue(ln.A, out var p1) || !nodes.TryGetValue(ln.B, out var p2)) return;
            if (!nodeMap.TryGetValue(ln.A, out int iA) || !nodeMap.TryGetValue(ln.B, out int iB)) return;
            double dx = p2.X - p1.X; double dz = p2.Y - p1.Y;
            double L = Math.Sqrt(dx * dx + dz * dz); if (L < 1e-6) return;
            double c = dx / L; double s = dz / L;
            double[] u_global = new double[6] { U[iA * 3], U[iA * 3 + 1], U[iA * 3 + 2], U[iB * 3], U[iB * 3 + 1], U[iB * 3 + 2] };
            double[,] T = new double[6, 6]; T[0, 0] = c; T[0, 1] = s; T[1, 0] = -s; T[1, 1] = c; T[2, 2] = 1; T[3, 3] = c; T[3, 4] = s; T[4, 3] = -s; T[4, 4] = c; T[5, 5] = 1;
            double[] u_local = FemSolver.Multiply(T, u_global);

            LoadResolver.Resolve(lineLoads.ContainsKey(ln.Id) ? lineLoads[ln.Id] : null, combo.Factors, c, s, ln.Orientation, out double w_local_x, out double w_local_z, out double loc_y);

            double currentI = GetEffectiveI(ln, L, out double currentA);

            double E = FemSolver.E;
            double baseK = 3.0 * E * currentI / L;
            double fA = ln.SpringMA == -1 ? 1.0 : ln.SpringMA; double fB = ln.SpringMB == -1 ? 1.0 : ln.SpringMB;
            double realKa = (fA >= 0.999) ? -1 : (fA <= 0.001 ? 0 : baseK * fA / (1.0 - fA));
            double realKb = (fB >= 0.999) ? -1 : (fB <= 0.001 ? 0 : baseK * fB / (1.0 - fB));
            double invKa = (realKa < 0) ? 0.0 : (realKa == 0 ? 1e20 : 1.0 / realKa);
            double invKb = (realKb < 0) ? 0.0 : (realKb == 0 ? 1e20 : 1.0 / realKb);
            double f11 = L / (3.0 * E * currentI) + invKa; double f22 = L / (3.0 * E * currentI) + invKb; double f12 = -L / (6.0 * E * currentI);
            double det = f11 * f22 - f12 * f12;
            double S11 = f22 / det; double S22 = f11 / det; double S12 = -f12 / det;
            double FEM_a = (S11 - S12) * (w_local_z * L * L * L) / (24.0 * E * currentI);
            double FEM_b = (S12 - S22) * (w_local_z * L * L * L) / (24.0 * E * currentI);
            double k_vAthetaA = (S11 + S12) / L; double k_vAthetaB = (S22 + S12) / L; double k_vAvA = (S11 + S22 + 2 * S12) / (L * L);

            double M_a_end = k_vAthetaA * u_local[1] + S11 * u_local[2] - k_vAthetaA * u_local[4] + S12 * u_local[5] - FEM_a;
            double FER_zA = -(w_local_z * L / 2.0 + (FEM_a + FEM_b) / L);
            double V_a_end = k_vAvA * u_local[1] + k_vAthetaA * u_local[2] - k_vAvA * u_local[4] + k_vAthetaB * u_local[5] + FER_zA;
            double N_a_end = w_local_x * L / 2.0 + (E * currentA / L) * (u_local[3] - u_local[0]);

            bool fixA = false, fixB = false;
            bool freeA = false, freeB = false; // Konsol (Cantilever) durumu için serbestlik kontrolü

            if (supports != null)
            {
                if (supports.TryGetValue(ln.A, out SupportCondition stA))
                {
                    // Eğer Rx veya Ry tutuluysa düzlem dışı moment aktarabilir (Ankastre kabulü)
                    if (stA.Rx || stA.Ry) fixA = true;
                    // Eğer Tz, Rx, Ry'nin hiçbiri tutulu değilse düğüm düzlem dışında tamamen serbesttir
                    if (!stA.Tz && !stA.Rx && !stA.Ry) freeA = true;
                }
                else freeA = true; // Mesnet tanımlı değilse serbesttir

                if (supports.TryGetValue(ln.B, out SupportCondition stB))
                {
                    if (stB.Rx || stB.Ry) fixB = true;
                    if (!stB.Tz && !stB.Rx && !stB.Ry) freeB = true;
                }
                else freeB = true;
            }

            // Ankastrelik momentlerini (FEM) hesapla (Zayıf eksen)
            double M_FEM_A = 0, M_FEM_B = 0;
            if (fixA && fixB)
            {
                // İki ucu ankastre
                M_FEM_A = -(loc_y * L * L) / 12.0;
                M_FEM_B = (loc_y * L * L) / 12.0;
            }
            else if (fixA && !fixB && !freeB)
            {
                // Sol ankastre, sağ mafsallı
                M_FEM_A = -(loc_y * L * L) / 8.0;
            }
            else if (!fixA && fixB && !freeA)
            {
                // Sol mafsallı, sağ ankastre
                M_FEM_B = (loc_y * L * L) / 8.0;
            }
            else if (fixA && freeB)
            {
                // Sol ankastre, sağ serbest (Konsol)
                M_FEM_A = -(loc_y * L * L) / 2.0;
            }
            else if (freeA && fixB)
            {
                // Sağ ankastre, sol serbest (Konsol)
                M_FEM_B = (loc_y * L * L) / 2.0;
            }

            // İki ucu mafsallı veya biri mafsallı diğeri serbestse FEM = 0 kalır (Basit mesnet)

            // ... MEVCUT FOR DÖNGÜSÜ BAŞLIYOR ...
            for (int i = 0; i <= segments; i++)
            {
                double x = L * i / segments; X[i] = x;

                // Kuvvetli eksen (Düzlem içi matris çözümü - AYNEN KALIYOR)
                My_frame[i] = -M_a_end + V_a_end * x + w_local_z * x * x / 2.0;
                Vz_frame[i] = V_a_end + w_local_z * x;
                N[i] = N_a_end - w_local_x * x;

                // 3. ADIM: Zayıf Eksen (Düzlem dışı) kısmını tamamen bununla değiştirin
                // Açıklık momenti (w*x*(L-x)/2) ile Mesnet momentlerinin interpolasyonunu topluyoruz
                double span_moment = (loc_y * x * (L - x)) / 2.0;
                double end_moment_effect = M_FEM_A + (M_FEM_B - M_FEM_A) * (x / L);

                Mz_frame[i] = -(span_moment + end_moment_effect); // Tasarım koduna uyması için eksi

                // Kesme kuvveti (Vy = dM/dx)
                Vy_frame[i] = (loc_y * (L - 2.0 * x)) / 2.0 - (M_FEM_B - M_FEM_A) / L;

                // Düzlem içi deplasman hesapları - AYNEN KALIYOR
                double term1 = -M_a_end * x * x / (2.0 * E * currentI);
                double term2 = V_a_end * x * x * x / (6.0 * E * currentI);
                double term3 = w_local_z * x * x * x * x / (24.0 * E * currentI);
                double C1 = u_local[2] - M_a_end * invKa; double C2 = u_local[1];
                D[i] = (term1 + term2 + term3 + C1 * x + C2) * (FemSolver.IsImperial ? 12.0 : 1000.0);
            }

        }
    }
}

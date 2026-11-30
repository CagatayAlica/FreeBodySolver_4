using System;
using System.Collections.Generic;
using System.Linq;
using FreeBodySolver.Models;
using FreeBodySolver.Solver.Core;

namespace FreeBodySolver.Solver
{
    // Deplasman icin etkin atalet momenti carpani: Ieff = Igross * min(Mnl, Mnd) / Mne (en fazla 1.0)
    // Mne, Mnl, Mnd degerleri DesignCheckForm ile ayni DSM formullerinden eleman bazinda hesaplanir.
    public static class EffectiveInertia
    {
        public static void GetFactors(Line ln, double L_total, SectionProfile profile, List<MaterialProfile> materials, out double fStrong, out double fWeak)
        {
            fStrong = 1.0; fWeak = 1.0;
            if (ln == null || profile == null || !profile.HasFsa || profile.GrossArea <= 0 || materials == null) return;
            var material = materials.FirstOrDefault(m => m.Name == ln.MaterialName);
            if (material == null) return;

            try
            {
                bool imp = FemSolver.IsImperial;
                double len_conv = imp ? 0.00328084 : 0.001;
                double area_conv = imp ? 1.07639e-5 : 1e-6;
                double inertia_conv = imp ? 1.15822e-10 : 1e-12;
                double fy_conv = imp ? 0.145038 : 1000.0;

                double m_Area = profile.GrossArea * area_conv;
                double m_Iyy = profile.GrossIx * inertia_conv;
                double m_Izz = profile.GrossIy * inertia_conv;
                double m_J = profile.GrossJ * inertia_conv;
                double m_Cw = profile.GrossCw * Math.Pow(len_conv, 6);
                double m_ro = profile.GrossRo > 0 ? profile.GrossRo * len_conv : Math.Sqrt((m_Iyy + m_Izz) / m_Area);
                double m_Sf_y = profile.GrossSx > 0 ? profile.GrossSx * Math.Pow(len_conv, 3) : m_Iyy / ((profile.A * len_conv) / 2.0);
                double m_Sf_z = profile.GrossSy > 0 ? profile.GrossSy * Math.Pow(len_conv, 3) : m_Izz / ((profile.B * len_conv) / 2.0);
                double Fy = material.Fy * fy_conv;

                double Lz = (ln.Lz == -1) ? L_total : ln.Lz;
                double Lt = (ln.Lt == -1) ? L_total : ln.Lt; double LtB = (ln.LtBot == -1) ? L_total : ln.LtBot;
                double E = FemSolver.E; double G = E / (2 * (1 + 0.3));
                if (profile.MaterialE > 0) { E = profile.MaterialE * fy_conv; G = (profile.MaterialG > 0 ? profile.MaterialG : profile.MaterialE / 2.6) * fy_conv; }

                double Mne_y = Math.Min(AisiDsmDesign.CalculateBendingGlobal(m_Area, m_Izz, m_J, m_Cw, m_ro, m_Sf_y, Lz, Lt, ln.Kz, ln.Kt, E, G, Fy), AisiDsmDesign.CalculateBendingGlobal(m_Area, m_Izz, m_J, m_Cw, m_ro, m_Sf_y, Lz, LtB, ln.Kz, ln.KtBot, E, G, Fy));
                double Mnl_y = AisiDsmDesign.CalculateBendingLocal(Mne_y, profile.M_Flange_crl, m_Sf_y, Fy);
                double Mnd_y = AisiDsmDesign.CalculateBendingDistortional(profile.M_Flange_crd, m_Sf_y, Fy);
                fStrong = Clamp(Math.Min(Mnl_y, Mnd_y) / Mne_y);

                double Mne_z = m_Sf_z * Fy;
                double r90 = Math.Min(AisiDsmDesign.CalculateBendingLocal(Mne_z, profile.M90_crl, m_Sf_z, Fy), AisiDsmDesign.CalculateBendingDistortional(profile.M90_crd, m_Sf_z, Fy)) / Mne_z;
                double r270 = Math.Min(AisiDsmDesign.CalculateBendingLocal(Mne_z, profile.M270_crl, m_Sf_z, Fy), AisiDsmDesign.CalculateBendingDistortional(profile.M270_crd, m_Sf_z, Fy)) / Mne_z;
                fWeak = Clamp(Math.Min(r90, r270));
            }
            catch (Exception)
            {
                fStrong = 1.0; fWeak = 1.0;
            }
        }

        private static double Clamp(double f)
        {
            if (double.IsNaN(f) || double.IsInfinity(f) || f <= 0) return 1.0;
            return Math.Min(1.0, f);
        }
    }
}

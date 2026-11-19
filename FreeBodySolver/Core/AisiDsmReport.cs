using iTextSharp.text;
using iTextSharp.text.pdf;
using System;
using FreeBodySolver.Models;

namespace FreeBodySolver.Solver.Core
{
    public static partial class AisiDsmDesign
    {
        public static void GenerateDsmDetailSection(
            Document pdfDoc, iTextSharp.text.Font normalFont, iTextSharp.text.Font boldFont, iTextSharp.text.Font mathFont,
            string sectionName, string materialName, SectionProfile profile,
            double E, double Fy, double Area, double Sf_y, double Sf_z,
            double Pne, double Pnl, double Pnd, double Mne_y, double Mnl_y, double Mnd_y, double Mne_z, double Mnl_z, double Mnd_z,
            double phi_c, double phi_b, bool imperial)
        {
            string fu = imperial ? "kip" : "N";
            string mu = imperial ? "kip-ft" : "N-mm";
            string su = imperial ? "ksi" : "MPa";
            string au = imperial ? "" : " mm2";
            string zu = imperial ? "" : " mm3";
            if (!imperial)
            {
                E *= 1e-3; Fy *= 1e-3; Area *= 1e6; Sf_y *= 1e9; Sf_z *= 1e9;
                Pne *= 1e3; Pnl *= 1e3; Pnd *= 1e3;
                Mne_y *= 1e6; Mnl_y *= 1e6; Mnd_y *= 1e6; Mne_z *= 1e6; Mnl_z *= 1e6; Mnd_z *= 1e6;
            }

            pdfDoc.NewPage();
            pdfDoc.Add(new Paragraph("=== DIRECT STRENGTH METHOD (AISI S100-16, Chapter E & F / Appendix 2) - DETAILED CALCULATION ===", boldFont));
            pdfDoc.Add(new Paragraph("\n"));

            pdfDoc.Add(new Paragraph("D1. SECTION AND MATERIAL DATA", boldFont));
            pdfDoc.Add(new Paragraph($"Section: {sectionName}   ({profile.ShapeType}{(profile.IsDoubleProfile ? ", double/back-to-back" : "")})", normalFont));
            pdfDoc.Add(new Paragraph($"Material: {materialName}   Fy = {Fy:0.###} {su}   E = {E:0.###} {su}", normalFont));
            pdfDoc.Add(new Paragraph($"Web height A = {profile.A:0.###} mm, Flange width B = {profile.B:0.###} mm, Lip C = {profile.C:0.###} mm, Inner radius R = {profile.R:0.###} mm, Thickness t = {profile.t:0.###} mm", normalFont));
            pdfDoc.Add(new Paragraph($"Ag = {Area:0.###}{au}, Sf,y = {Sf_y:0.###}{zu}, Sf,z = {Sf_z:0.###}{zu}", normalFont));
            pdfDoc.Add(new Paragraph("\n"));

            pdfDoc.Add(new Paragraph("D2. FINITE STRIP ANALYSIS (FSA) MINIMA READ FROM SECTION DATABASE", boldFont));
            PdfPTable t = new PdfPTable(5) { WidthPercentage = 100 };
            t.SetWidths(new float[] { 28f, 18f, 18f, 18f, 18f });
            foreach (var h in new[] { "Load case", "Local min. LF", "Local half-wavelength (mm)", "Distortional min. LF", "Distortional half-wavelength (mm)" })
                t.AddCell(new PdfPCell(new Phrase(h, boldFont)) { BackgroundColor = BaseColor.LIGHT_GRAY, HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });
            AddFsaRow(t, normalFont, "Axial compression (Pcr/Py)", profile.P_crl, profile.P_crl_Len, profile.P_crd, profile.P_crd_Len);
            AddFsaRow(t, normalFont, "Bending, strong axis (Mcr/My)", profile.M_Flange_crl, profile.MY_crl_Len, profile.M_Flange_crd, profile.MY_crd_Len);
            AddFsaRow(t, normalFont, "Bending, weak axis 90 deg - lip in compression (Mcr/My)", profile.M90_crl, profile.M90_crl_Len, profile.M90_crd, profile.M90_crd_Len);
            AddFsaRow(t, normalFont, "Bending, weak axis 270 deg - web in compression (Mcr/My)", profile.M270_crl, profile.M270_crl_Len, profile.M270_crd, profile.M270_crd_Len);
            pdfDoc.Add(t);
            pdfDoc.Add(new Paragraph("Load factor (LF) = critical elastic buckling load / yield load. The shorter half-wavelength minimum is taken as local, the longer one as distortional buckling.\n", normalFont));

            // ---- AXIAL ----
            double Py = Area * Fy;
            pdfDoc.Add(new Paragraph("D3. AXIAL COMPRESSION - LOCAL BUCKLING (Pnl, Eq. E3.2.1-1..3)", boldFont));
            double Pcrl = profile.P_crl * Py;
            double lamL = Math.Sqrt(Pne / Pcrl);
            pdfDoc.Add(new Paragraph($"Py = Ag * Fy = {Area:0.######} * {Fy:0.###} = {Py:0.###} {fu}", mathFont));
            pdfDoc.Add(new Paragraph($"Pne (global, from member check) = {Pne:0.###} {fu}", mathFont));
            pdfDoc.Add(new Paragraph($"Pcrl = LF_crl * Py = {profile.P_crl:0.####} * {Py:0.###} = {Pcrl:0.###} {fu}", mathFont));
            pdfDoc.Add(new Paragraph($"lambda_l = sqrt(Pne / Pcrl) = sqrt({Pne:0.###} / {Pcrl:0.###}) = {lamL:0.####}", mathFont));
            if (lamL <= 0.776)
                pdfDoc.Add(new Paragraph($"lambda_l <= 0.776  =>  Pnl = Pne = {Pnl:0.###} {fu}", mathFont));
            else
            {
                double r = Math.Pow(Pcrl / Pne, 0.4);
                pdfDoc.Add(new Paragraph($"lambda_l > 0.776  =>  Pnl = [1 - 0.15 (Pcrl/Pne)^0.4] (Pcrl/Pne)^0.4 Pne", mathFont));
                pdfDoc.Add(new Paragraph($"(Pcrl/Pne)^0.4 = {r:0.####}  =>  Pnl = (1 - 0.15*{r:0.####}) * {r:0.####} * {Pne:0.###} = {Pnl:0.###} {fu}", mathFont));
            }
            pdfDoc.Add(new Paragraph("\n"));

            pdfDoc.Add(new Paragraph("D4. AXIAL COMPRESSION - DISTORTIONAL BUCKLING (Pnd, Eq. E4-1..3)", boldFont));
            double Pcrd = profile.P_crd * Py;
            double lamD = Math.Sqrt(Py / Pcrd);
            pdfDoc.Add(new Paragraph($"Pcrd = LF_crd * Py = {profile.P_crd:0.####} * {Py:0.###} = {Pcrd:0.###} {fu}", mathFont));
            pdfDoc.Add(new Paragraph($"lambda_d = sqrt(Py / Pcrd) = sqrt({Py:0.###} / {Pcrd:0.###}) = {lamD:0.####}", mathFont));
            if (lamD <= 0.561)
                pdfDoc.Add(new Paragraph($"lambda_d <= 0.561  =>  Pnd = Py = {Pnd:0.###} {fu}", mathFont));
            else
            {
                double r = Math.Pow(Pcrd / Py, 0.6);
                pdfDoc.Add(new Paragraph("lambda_d > 0.561  =>  Pnd = [1 - 0.25 (Pcrd/Py)^0.6] (Pcrd/Py)^0.6 Py", mathFont));
                pdfDoc.Add(new Paragraph($"(Pcrd/Py)^0.6 = {r:0.####}  =>  Pnd = (1 - 0.25*{r:0.####}) * {r:0.####} * {Py:0.###} = {Pnd:0.###} {fu}", mathFont));
            }
            double Pn = Math.Min(Pne, Math.Min(Pnl, Pnd));
            pdfDoc.Add(new Paragraph($"Pn = min(Pne, Pnl, Pnd) = min({Pne:0.###}, {Pnl:0.###}, {Pnd:0.###}) = {Pn:0.###} {fu}   =>   phi_c*Pn = {phi_c:0.00} * {Pn:0.###} = {phi_c * Pn:0.###} {fu}", mathFont));
            pdfDoc.Add(new Paragraph("\n"));

            // ---- BENDING ----
            AddBending(pdfDoc, normalFont, boldFont, mathFont, "D5", "STRONG AXIS", Sf_y, Fy, Mne_y, Mnl_y, Mnd_y, profile.M_Flange_crl, profile.M_Flange_crd, phi_b, mu);
            double Mnl90 = CalculateBendingLocal(Mne_z, profile.M90_crl, Sf_z, Fy);
            double Mnd90 = CalculateBendingDistortional(profile.M90_crd, Sf_z, Fy);
            double Mnl270 = CalculateBendingLocal(Mne_z, profile.M270_crl, Sf_z, Fy);
            double Mnd270 = CalculateBendingDistortional(profile.M270_crd, Sf_z, Fy);
            AddBending(pdfDoc, normalFont, boldFont, mathFont, "D6", "WEAK AXIS, 90 deg (LIP IN COMPRESSION)", Sf_z, Fy, Mne_z, Mnl90, Mnd90, profile.M90_crl, profile.M90_crd, phi_b, mu);
            AddBending(pdfDoc, normalFont, boldFont, mathFont, "D7", "WEAK AXIS, 270 deg (WEB IN COMPRESSION)", Sf_z, Fy, Mne_z, Mnl270, Mnd270, profile.M270_crl, profile.M270_crd, phi_b, mu);
        }

        private static void AddFsaRow(PdfPTable t, iTextSharp.text.Font f, string name, double lfL, double lenL, double lfD, double lenD)
        {
            t.AddCell(new PdfPCell(new Phrase(name, f)) { Padding = 4 });
            foreach (var v in new[] { lfL.ToString("0.####"), lenL.ToString("0.##"), lfD.ToString("0.####"), lenD.ToString("0.##") })
                t.AddCell(new PdfPCell(new Phrase(v, f)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });
        }

        private static void AddBending(Document pdfDoc, iTextSharp.text.Font normalFont, iTextSharp.text.Font boldFont, iTextSharp.text.Font mathFont,
            string no, string axis, double Sf, double Fy, double Mne, double Mnl, double Mnd, double lfL, double lfD, double phi_b, string mu)
        {
            double My = Sf * Fy;
            pdfDoc.Add(new Paragraph($"{no}. BENDING - {axis} (Mnl, Mnd; Eq. F3.2.1-1..3, F4.1-1..3)", boldFont));
            pdfDoc.Add(new Paragraph($"My = Sf * Fy = {Sf:0.######} * {Fy:0.###} = {My:0.###} {mu}", mathFont));
            pdfDoc.Add(new Paragraph($"Mne (global) = {Mne:0.###} {mu}", mathFont));

            double Mcrl = lfL * My;
            double lamL = Math.Sqrt(Mne / Mcrl);
            pdfDoc.Add(new Paragraph($"Mcrl = LF_crl * My = {lfL:0.####} * {My:0.###} = {Mcrl:0.###} {mu}", mathFont));
            pdfDoc.Add(new Paragraph($"lambda_l = sqrt(Mne / Mcrl) = {lamL:0.####}", mathFont));
            if (lamL <= 0.776)
                pdfDoc.Add(new Paragraph($"lambda_l <= 0.776  =>  Mnl = Mne = {Mnl:0.###} {mu}", mathFont));
            else
            {
                double r = Math.Pow(Mcrl / Mne, 0.4);
                pdfDoc.Add(new Paragraph($"lambda_l > 0.776  =>  Mnl = [1 - 0.15 (Mcrl/Mne)^0.4] (Mcrl/Mne)^0.4 Mne = (1 - 0.15*{r:0.####}) * {r:0.####} * {Mne:0.###} = {Mnl:0.###} {mu}", mathFont));
            }

            double Mcrd = lfD * My;
            double lamD = Math.Sqrt(My / Mcrd);
            pdfDoc.Add(new Paragraph($"Mcrd = LF_crd * My = {lfD:0.####} * {My:0.###} = {Mcrd:0.###} {mu}", mathFont));
            pdfDoc.Add(new Paragraph($"lambda_d = sqrt(My / Mcrd) = {lamD:0.####}", mathFont));
            if (lamD <= 0.673)
                pdfDoc.Add(new Paragraph($"lambda_d <= 0.673  =>  Mnd = My = {Mnd:0.###} {mu}", mathFont));
            else
            {
                double r = Math.Pow(Mcrd / My, 0.5);
                pdfDoc.Add(new Paragraph($"lambda_d > 0.673  =>  Mnd = [1 - 0.22 (Mcrd/My)^0.5] (Mcrd/My)^0.5 My = (1 - 0.22*{r:0.####}) * {r:0.####} * {My:0.###} = {Mnd:0.###} {mu}", mathFont));
            }
            double Mn = Math.Min(Mne, Math.Min(Mnl, Mnd));
            pdfDoc.Add(new Paragraph($"Mn = min(Mne, Mnl, Mnd) = min({Mne:0.###}, {Mnl:0.###}, {Mnd:0.###}) = {Mn:0.###} {mu}   =>   phi_b*Mn = {phi_b:0.00} * {Mn:0.###} = {phi_b * Mn:0.###} {mu}", mathFont));
            pdfDoc.Add(new Paragraph("\n"));
        }
    }
}

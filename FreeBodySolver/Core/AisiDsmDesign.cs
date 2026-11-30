using iTextSharp.text;
using iTextSharp.text.pdf;
using System;
using System.Text;

namespace FreeBodySolver.Solver.Core
{
    public static partial class AisiDsmDesign
    {
        public static double CalculateCompressionGlobal(double Area, double Iyy, double Izz, double J, double Cw, double y0, double z0, double ro, double Ly, double Lz, double Lt, double Ky, double Kz, double Kt, double E, double G, double Fy)
        {
            double phi = 0.85; // LRFD
            double ry = Math.Sqrt(Iyy / Area);
            double rz = Math.Sqrt(Izz / Area);
            double Fey = (Math.PI * Math.PI * E) / Math.Pow((Ky * Ly) / ry, 2);
            double Fez = (Math.PI * Math.PI * E) / Math.Pow((Kz * Lz) / rz, 2);
            double Ft = (1.0 / (Area * ro * ro)) * (G * J + (Math.PI * Math.PI * E * Cw) / Math.Pow(Kt * Lt, 2));
            double beta = 1.0 - Math.Pow(z0 / ro, 2);
            double Fcre_flexTorsional = (1.0 / (2.0 * beta)) * ((Fez + Ft) - Math.Sqrt(Math.Pow(Fez + Ft, 2) - 4.0 * beta * Fez * Ft));
            double Fcre = Math.Min(Fey, Fcre_flexTorsional);
            double lambda_c = Math.Sqrt(Fy / Fcre);
            double Fn = (lambda_c <= 1.5) ? Math.Pow(0.658, lambda_c * lambda_c) * Fy : (0.877 / (lambda_c * lambda_c)) * Fy;
            return Area * Fn;
        }

        public static double CalculateCompressionLocal(double Pne, double Lf_crl_P, double Area, double Fy)
        {
            double Py = Area * Fy; double Pcrl = Lf_crl_P * Py; double lambda_l = Math.Sqrt(Pne / Pcrl);
            return lambda_l <= 0.776 ? Pne : (1.0 - 0.15 * Math.Pow(Pcrl / Pne, 0.4)) * Math.Pow(Pcrl / Pne, 0.4) * Pne;
        }

        public static double CalculateCompressionDistortional(double Lf_crd_P, double Area, double Fy)
        {
            double Py = Area * Fy; double Pcrd = Lf_crd_P * Py; double lambda_d = Math.Sqrt(Py / Pcrd);
            return lambda_d <= 0.561 ? Py : (1.0 - 0.25 * Math.Pow(Pcrd / Py, 0.6)) * Math.Pow(Pcrd / Py, 0.6) * Py;
        }

        public static double CalculateTension(double Area, double Fy) { return Area * Fy; }

        public static double CalculateBendingGlobal(double Area, double Izz, double J, double Cw, double ro, double Sf_y, double Lz, double Lt, double Kz, double Kt, double E, double G, double Fy)
        {
            double rz = Math.Sqrt(Izz / Area);
            double sigma_ez = (Math.PI * Math.PI * E) / Math.Pow((Kz * Lz) / rz, 2);
            double sigma_t = (1.0 / (Area * ro * ro)) * (G * J + (Math.PI * Math.PI * E * Cw) / Math.Pow(Kt * Lt, 2));
            double Cb = 1.0;
            double Fcre = (Cb * ro * Area * Math.Sqrt(sigma_ez * sigma_t)) / Sf_y;
            double Fn = Fcre >= 2.78 * Fy ? Fy : (Fcre > 0.56 * Fy ? (10.0 / 9.0) * Fy * (1.0 - (10.0 * Fy) / (36.0 * Fcre)) : Fcre);
            return Sf_y * Fn;
        }

        public static double CalculateBendingLocal(double Mne, double Lf_crl_M, double Sf, double Fy)
        {
            double My = Sf * Fy; double Mcrl = Lf_crl_M * My; double lambda_l = Math.Sqrt(Mne / Mcrl);
            return lambda_l <= 0.776 ? Mne : (1.0 - 0.15 * Math.Pow(Mcrl / Mne, 0.4)) * Math.Pow(Mcrl / Mne, 0.4) * Mne;
        }

        public static double CalculateBendingDistortional(double Lf_crd_M, double Sf, double Fy)
        {
            double My = Sf * Fy; double Mcrd = Lf_crd_M * My; double lambda_d = Math.Sqrt(My / Mcrd);
            return lambda_d <= 0.673 ? My : (1.0 - 0.22 * Math.Pow(Mcrd / My, 0.5)) * Math.Pow(Mcrd / My, 0.5) * My;
        }

        public static double CalculateShear(double h, double t, double E, double Fy)
        {
            double kv = 5.34; // Unreinforced web kv[cite: 26]
            double mu = 0.3;
            double Aw = h * t;
            if (Aw <= 0 || t <= 0) return 0;

            double Vy = 0.6 * Aw * Fy; //[cite: 25]
            double Fcr = (Math.PI * Math.PI * E * kv) / (12.0 * (1.0 - mu * mu) * Math.Pow(h / t, 2));
            double Vcr = Fcr * Aw;
            double lambda_v = Math.Sqrt(Vy / Vcr); //[cite: 25]

            if (lambda_v <= 0.815) return Vy; //[cite: 24]
            else if (lambda_v <= 1.227) return 0.815 * Math.Sqrt(Vcr * Vy); //[cite: 24]
            else return Vcr; //[cite: 25]
        }

        public static void GenerateDetailedReportToPdf(
    Document pdfDoc, iTextSharp.text.Font normalFont, iTextSharp.text.Font boldFont, iTextSharp.text.Font mathFont, iTextSharp.text.Font subFont, iTextSharp.text.Font symbolFont,
    double m_Area, double m_Iyy, double m_Izz, double m_J, double m_Cw, double m_ro, double m_Sf_y, double m_Sf_z, double E, double G, double m_Fy,
    double Ly, double Lz, double Lt, double Ky, double Kz, double Kt,
    double Pne, double Pnl, double Pnd, double Pn, double Tn,
    double Mne_y, double Mnl_y, double Mnd_y, double Mn_y,
    double Mne_z, double Mnl_z, double Mnd_z, double Mn_z,
    double Vnz, double Vny, double h_web, double h_flange, double t,
    double Lf_crl_P, double Lf_crd_P, double Lf_crl_My, double Lf_crd_My, double Lf_crl_Mz, double Lf_crd_Mz,
    double n_req, double phi_c, double phi_t, double phi_b, double phi_v, string stressUnit = "Pa", string lenUnit = "m", double z0 = 0)
        {
            // --- EKSENEL BASINÇ ARA DEĞERLERİ ---
            double calc_ry = Math.Sqrt(m_Iyy / m_Area);
            double calc_rz = Math.Sqrt(m_Izz / m_Area);
            double calc_Fey = (Math.PI * Math.PI * E) / Math.Pow((Ky * Ly) / calc_ry, 2);
            double calc_Fez = (Math.PI * Math.PI * E) / Math.Pow((Kz * Lz) / calc_rz, 2);
            double calc_Ft = (1.0 / (m_Area * m_ro * m_ro)) * (G * m_J + (Math.PI * Math.PI * E * m_Cw) / Math.Pow(Kt * Lt, 2));
            double calc_beta = 1.0 - Math.Pow(z0 / m_ro, 2);
            double calc_Fcre_FT = (1.0 / (2.0 * calc_beta)) * ((calc_Fez + calc_Ft) - Math.Sqrt(Math.Pow(calc_Fez + calc_Ft, 2) - 4.0 * calc_beta * calc_Fez * calc_Ft));
            double calc_Fcre_P = Math.Min(calc_Fey, calc_Fcre_FT);
            double calc_lambda_c = Math.Sqrt(m_Fy / calc_Fcre_P);
            double calc_Fn_P = (calc_lambda_c <= 1.5) ? Math.Pow(0.658, calc_lambda_c * calc_lambda_c) * m_Fy : (0.877 / (calc_lambda_c * calc_lambda_c)) * m_Fy;

            // --- EĞİLME ARA DEĞERLERİ ---
            double calc_Fcre_My = (1.0 * m_ro * m_Area * Math.Sqrt(calc_Fez * calc_Ft)) / m_Sf_y;
            double calc_Fn_My = calc_Fcre_My >= 2.78 * m_Fy ? m_Fy : (calc_Fcre_My > 0.56 * m_Fy ? (10.0 / 9.0) * m_Fy * (1.0 - (10.0 * m_Fy) / (36.0 * calc_Fcre_My)) : calc_Fcre_My);

            // --- KESME ARA DEĞERLERİ ---
            double calc_kv = 5.34;
            double calc_mu = 0.3;
            double calc_Fcr_z = (Math.PI * Math.PI * E * calc_kv) / (12.0 * (1.0 - calc_mu * calc_mu) * Math.Pow(h_web / t, 2));
            double calc_Vcr_z = calc_Fcr_z * h_web * t;
            double calc_Vy_yield = 0.6 * h_web * t * m_Fy;
            double calc_lambda_v_z = Math.Sqrt(calc_Vy_yield / calc_Vcr_z);

            // 1. EKSENEL KUVVET YAZDIRMA
            pdfDoc.Add(new Paragraph("\n=== 1. EKSENEL KUVVET (Pne, Pnl, Pnd) HESAP ADIMLARI ===", boldFont));
            if (n_req > 0)
            {
                pdfDoc.Add(new Paragraph("Üye Çekme (Tension) etkisindedir. Basınç burkulma adımları atlanmıştır.", normalFont));
                pdfDoc.Add(new Paragraph($"Tn = Ag * Fy = {m_Area:E2} * {m_Fy:E2} = {Tn:0.000}\n", normalFont));
            }
            else
            {
                pdfDoc.Add(new Paragraph($"Atalet Yarıçapları: ry = sqrt({m_Iyy:E2} / {m_Area:E2}) = {calc_ry:0.000} {lenUnit},  rz = sqrt({m_Izz:E2} / {m_Area:E2}) = {calc_rz:0.000} {lenUnit}", normalFont));
                pdfDoc.Add(new Paragraph($"Elastik Burkulma Gerilmeleri:", normalFont));
                pdfDoc.Add(new Paragraph($"   Fey = (pi^2 * {E:E2}) / ({Ky:0.0} * {Ly:0.00} / {calc_ry:0.000})^2 = {calc_Fey:E2} {stressUnit}", normalFont));
                pdfDoc.Add(new Paragraph($"   Fez = (pi^2 * {E:E2}) / ({Kz:0.0} * {Lz:0.00} / {calc_rz:0.000})^2 = {calc_Fez:E2} {stressUnit}", normalFont));
                pdfDoc.Add(new Paragraph($"   Ft = (1 / ({m_Area:E2} * {m_ro:0.000}^2)) * ({G:E2} * {m_J:E2} + (pi^2 * {E:E2} * {m_Cw:E2}) / ({Kt:0.0} * {Lt:0.00})^2) = {calc_Ft:E2} {stressUnit}", normalFont));
                pdfDoc.Add(new Paragraph($"Kritik Elastik Gerilme:", normalFont));
                pdfDoc.Add(new Paragraph($"   Fcre_FT (Eğilmeli-Burulmalı) = {calc_Fcre_FT:E2} {stressUnit}", normalFont));
                pdfDoc.Add(new Paragraph($"   Fcre = min(Fey, Fcre_FT) = {calc_Fcre_P:E2} {stressUnit}", normalFont));
                pdfDoc.Add(new Paragraph($"Narinlik ve Global Kapasite:", normalFont));
                pdfDoc.Add(new Paragraph($"   lambda_c = sqrt({m_Fy:E2} / {calc_Fcre_P:E2}) = {calc_lambda_c:0.000}", normalFont));
                pdfDoc.Add(new Paragraph($"   Fn = {calc_Fn_P:E2} Pa  =>  Pne = Ag * Fn = {Pne:0.000}", normalFont));
                pdfDoc.Add(new Paragraph($"Lokal ve Distorsiyonel Kapasiteler:", normalFont));
                pdfDoc.Add(new Paragraph($"   Pnl = {Pnl:0.000} (Lf_crl_P={Lf_crl_P}), Pnd = {Pnd:0.000} (Lf_crd_P={Lf_crd_P})", normalFont));
                pdfDoc.Add(new Paragraph($"   => Pn = min(Pne, Pnl, Pnd) = {Pn:0.000}\n", normalFont));
            }

            // 2. EĞİLME MOMENTİ YAZDIRMA
            pdfDoc.Add(new Paragraph("=== 2. EĞİLME MOMENTİ (Mne, Mnl, Mnd) HESAP ADIMLARI ===", boldFont));
            pdfDoc.Add(new Paragraph($"Güçlü Eksen (My) Yanal Burulmalı Burkulma Gerilmesi (Fcre):", normalFont));
            pdfDoc.Add(new Paragraph($"   Fcre = (1.0 * {m_ro:0.000} * {m_Area:E2} * sqrt({calc_Fez:E2} * {calc_Ft:E2})) / {m_Sf_y:E2} = {calc_Fcre_My:E2} {stressUnit}", normalFont));
            pdfDoc.Add(new Paragraph($"Güçlü Eksen (My) Nihai Gerilme ve Global Kapasite:", normalFont));
            pdfDoc.Add(new Paragraph($"   Fn = {calc_Fn_My:E2} Pa  =>  Mne,y = Sf_y * Fn = {Mne_y:0.000}", normalFont));
            pdfDoc.Add(new Paragraph($"Güçlü Eksen (My) Lokal ve Distorsiyonel Kapasiteler:", normalFont));
            pdfDoc.Add(new Paragraph($"   Mnl,y = {Mnl_y:0.000} (Lf_crl_My={Lf_crl_My}), Mnd,y = {Mnd_y:0.000} (Lf_crd_My={Lf_crd_My})", normalFont));
            pdfDoc.Add(new Paragraph($"   => Mn,y = min(Mne,y, Mnl,y, Mnd,y) = {Mn_y:0.000}", normalFont));
            pdfDoc.Add(new Paragraph($"Zayıf Eksen (Mz) Kapasiteleri:", normalFont));
            pdfDoc.Add(new Paragraph($"   Mne,z = {Mne_z:0.000}, Mnl,z = {Mnl_z:0.000}, Mnd,z = {Mnd_z:0.000}", normalFont));
            pdfDoc.Add(new Paragraph($"   => Mn,z = min(Mne,z, Mnl,z, Mnd,z) = {Mn_z:0.000}\n", normalFont));

            // 3. KESME KUVVETİ YAZDIRMA
            pdfDoc.Add(new Paragraph("=== 3. KESME KUVVETİ (Vnz, Vny) HESAP ADIMLARI ===", boldFont));
            pdfDoc.Add(new Paragraph($"Gövde (Web) Narinliği (h/t): {h_web:0.000} / {t:0.000} = {(h_web / t):0.00}", normalFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"Gövde Kritik Kesme Kuvveti (Vcr):", normalFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"   Fcr = (pi^2 * {E:E2} * {calc_kv:0.00}) / (12 * (1 - {calc_mu}^2) * (h/t)^2) = {calc_Fcr_z:0.000}", normalFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"   Vcr = Fcr * Aw = {calc_Fcr_z:0.000} * {(h_web * t):0.000} = {calc_Vcr_z:0.000}", normalFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"Narinlik ve Nihai Kesme Kapasitesi (Vnz):", normalFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"   Vy_yield = 0.6 * Aw * Fy = {calc_Vy_yield:0.000}", normalFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"   lambda_v = sqrt(Vy_yield / Vcr) = {calc_lambda_v_z:0.000}", normalFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"   => Vnz (Gövde Kesmesi) = {Vnz:0.000}", normalFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"Flanş Kesme Kapasitesi:", normalFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"   => Vny (Flanş Kesmesi) = {Vny:0.000}\n", normalFont) { IndentationLeft = 24f });
        }
    }
}

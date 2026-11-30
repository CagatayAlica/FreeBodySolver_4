using iTextSharp.text;
using System;

namespace FreeBodySolver.Solver.Core
{
    public static partial class AisiDsmDesign
    {
        public static void GenerateGlobalStrengthSection(
            Document pdfDoc, iTextSharp.text.Font normalFont, iTextSharp.text.Font boldFont, iTextSharp.text.Font mathFont,
            double Area, double Iyy, double Izz, double J, double Cw, double ro, double Sf_y, double Sf_z,
            double E, double G, double Fy,
            double Ly, double Lz, double Lt, double Ky, double Kz, double Kt,
            double h_web, double h_flange, double t, double shearMultZ, double shearMultY,
            double phi_c, double phi_t, double phi_b, double phi_v, bool imperial, double z0 = 0, string compFlange = null)
        {
            string fu = imperial ? "kip" : "N";
            string mu = imperial ? "kip-ft" : "N-mm";
            if (!imperial)
            {
                z0 *= 1e3;
                Area *= 1e6; Iyy *= 1e12; Izz *= 1e12; J *= 1e12; Cw *= 1e18; ro *= 1e3; Sf_y *= 1e9; Sf_z *= 1e9;
                E *= 1e-3; G *= 1e-3; Fy *= 1e-3;
                Ly *= 1e3; Lz *= 1e3; Lt *= 1e3; h_web *= 1e3; h_flange *= 1e3; t *= 1e3;
            }

            pdfDoc.Add(new Paragraph("=== GLOBAL STRENGTH (NOMINAL CAPACITIES) - DETAILED CALCULATION ===", boldFont));
            pdfDoc.Add(new Paragraph("\n"));

            // G1 TENSION
            double Tn = Area * Fy;
            pdfDoc.Add(new Paragraph("G1. AXIAL TENSION (Tn, Eq. D2-1)", boldFont));
            pdfDoc.Add(new Paragraph($"Tn = Ag * Fy = {Area:0.######} * {Fy:0.###} = {Tn:0.###} {fu}", mathFont));
            pdfDoc.Add(new Paragraph($"phi_t*Tn = {phi_t:0.00} * {Tn:0.###} = {phi_t * Tn:0.###} {fu}", mathFont));
            pdfDoc.Add(new Paragraph("\n"));

            // G2 COMPRESSION
            double ry = Math.Sqrt(Iyy / Area);
            double rz = Math.Sqrt(Izz / Area);
            double Fey = Math.PI * Math.PI * E / Math.Pow(Ky * Ly / ry, 2);
            double Fez = Math.PI * Math.PI * E / Math.Pow(Kz * Lz / rz, 2);
            double beta = 1.0 - Math.Pow(z0 / ro, 2);
            double Ft = (1.0 / (Area * ro * ro)) * (G * J + Math.PI * Math.PI * E * Cw / Math.Pow(Kt * Lt, 2));
            double FcreFT = (1.0 / (2.0 * beta)) * ((Fez + Ft) - Math.Sqrt(Math.Pow(Fez + Ft, 2) - 4.0 * beta * Fez * Ft));
            double Fcre = Math.Min(Fey, FcreFT);
            double lamC = Math.Sqrt(Fy / Fcre);
            double Fn = lamC <= 1.5 ? Math.Pow(0.658, lamC * lamC) * Fy : (0.877 / (lamC * lamC)) * Fy;
            double Pne = Area * Fn;
            pdfDoc.Add(new Paragraph("G2. AXIAL COMPRESSION - GLOBAL BUCKLING (Pne, Eq. E2-1..4)", boldFont));
            pdfDoc.Add(new Paragraph($"ry = sqrt(Iyy/Ag) = {ry:0.######},  rz = sqrt(Izz/Ag) = {rz:0.######}", mathFont));
            pdfDoc.Add(new Paragraph($"Ky*Ly/ry = {Ky * Ly / ry:0.###},  Kz*Lz/rz = {Kz * Lz / rz:0.###}", mathFont));
            pdfDoc.Add(new Paragraph($"Fey = pi^2*E/(Ky*Ly/ry)^2 = {Fey:0.###}", mathFont));
            pdfDoc.Add(new Paragraph($"Fez = pi^2*E/(Kz*Lz/rz)^2 = {Fez:0.###}", mathFont));
            pdfDoc.Add(new Paragraph($"Ft = 1/(Ag*ro^2) * (G*J + pi^2*E*Cw/(Kt*Lt)^2) = {Ft:0.###}   (ro = {ro:0.######}, J = {J:0.######E+0}, Cw = {Cw:0.######E+0})", mathFont));
            pdfDoc.Add(new Paragraph($"Fcre,FT = 1/2 * [(Fez+Ft) - sqrt((Fez+Ft)^2 - 4*Fez*Ft)] = {FcreFT:0.###}", mathFont));
            pdfDoc.Add(new Paragraph($"Fcre = min(Fey, Fcre,FT) = min({Fey:0.###}, {FcreFT:0.###}) = {Fcre:0.###}", mathFont));
            pdfDoc.Add(new Paragraph($"lambda_c = sqrt(Fy/Fcre) = sqrt({Fy:0.###}/{Fcre:0.###}) = {lamC:0.####}", mathFont));
            if (lamC <= 1.5)
                pdfDoc.Add(new Paragraph($"lambda_c <= 1.5  =>  Fn = 0.658^(lambda_c^2) * Fy = {Fn:0.###}", mathFont));
            else
                pdfDoc.Add(new Paragraph($"lambda_c > 1.5  =>  Fn = (0.877/lambda_c^2) * Fy = {Fn:0.###}", mathFont));
            pdfDoc.Add(new Paragraph($"Pne = Ag * Fn = {Area:0.######} * {Fn:0.###} = {Pne:0.###} {fu}   =>   phi_c*Pne = {phi_c:0.00} * {Pne:0.###} = {phi_c * Pne:0.###} {fu}", mathFont));
            pdfDoc.Add(new Paragraph("\n"));

            // G3 STRONG AXIS BENDING
            double sigEz = Math.PI * Math.PI * E / Math.Pow(Kz * Lz / rz, 2);
            double sigT = Ft;
            double Cb = 1.0;
            double FcreM = Cb * ro * Area * Math.Sqrt(sigEz * sigT) / Sf_y;
            double FnM = FcreM >= 2.78 * Fy ? Fy : (FcreM > 0.56 * Fy ? (10.0 / 9.0) * Fy * (1.0 - 10.0 * Fy / (36.0 * FcreM)) : FcreM);
            double Mne_y = Sf_y * FnM;
            pdfDoc.Add(new Paragraph("G3. STRONG AXIS BENDING - LATERAL-TORSIONAL BUCKLING (Mne,y, Eq. F2.1-1..4)", boldFont));
            if (compFlange != null)
                pdfDoc.Add(new Paragraph($"Compression region: {compFlange} in compression  =>  Lt = {Lt:0.###}, Kt = {Kt:0.00} used", mathFont));
            pdfDoc.Add(new Paragraph($"sigma_ez = pi^2*E/(Kz*Lz/rz)^2 = pi^2*{E:0.###}/({Kz:0.00}*{Lz:0.###}/{rz:0.###})^2 = {sigEz:0.###}", mathFont));
            pdfDoc.Add(new Paragraph($"sigma_t = 1/(Ag*ro^2) * [G*J + pi^2*E*Cw/(Kt*Lt)^2] = 1/({Area:0.###}*{ro:0.###}^2) * [{G:0.###}*{J:0.###} + pi^2*{E:0.###}*{Cw:0.###E+0}/({Kt:0.00}*{Lt:0.###})^2] = {sigT:0.###}", mathFont));
            pdfDoc.Add(new Paragraph($"Cb = {Cb:0.00}", mathFont));
            pdfDoc.Add(new Paragraph($"Fcre = Cb*ro*Ag*sqrt(sigma_ez*sigma_t)/Sf,y = {Cb:0.00}*{ro:0.######}*{Area:0.######}*sqrt({sigEz:0.###}*{sigT:0.###})/{Sf_y:0.######} = {FcreM:0.###}", mathFont));
            if (FcreM >= 2.78 * Fy)
                pdfDoc.Add(new Paragraph($"Fcre >= 2.78Fy ({2.78 * Fy:0.###})  =>  Fn = Fy = {FnM:0.###}", mathFont));
            else if (FcreM > 0.56 * Fy)
                pdfDoc.Add(new Paragraph($"0.56Fy < Fcre < 2.78Fy  =>  Fn = 10/9*Fy*(1 - 10Fy/(36Fcre)) = {FnM:0.###}", mathFont));
            else
                pdfDoc.Add(new Paragraph($"Fcre <= 0.56Fy ({0.56 * Fy:0.###})  =>  Fn = Fcre = {FnM:0.###}", mathFont));
            pdfDoc.Add(new Paragraph($"Mne,y = Sf,y * Fn = {Sf_y:0.######} * {FnM:0.###} = {Mne_y:0.###} {mu}   =>   phi_b*Mne,y = {phi_b:0.00} * {Mne_y:0.###} = {phi_b * Mne_y:0.###} {mu}", mathFont));
            pdfDoc.Add(new Paragraph("\n"));

            // G4 WEAK AXIS BENDING
            double Mne_z = Sf_z * Fy;
            pdfDoc.Add(new Paragraph("G4. WEAK AXIS BENDING - GLOBAL (Mne,z; no lateral-torsional buckling, Eq. F2.1 yield limit)", boldFont));
            pdfDoc.Add(new Paragraph($"Mne,z = Sf,z * Fy = {Sf_z:0.######} * {Fy:0.###} = {Mne_z:0.###} {mu}", mathFont));
            pdfDoc.Add(new Paragraph($"90 deg  (lip in compression):  Mne,z = {Mne_z:0.###} {mu}   =>   phi_b*Mne,z = {phi_b * Mne_z:0.###} {mu}", mathFont));
            pdfDoc.Add(new Paragraph($"270 deg (web in compression):  Mne,z = {Mne_z:0.###} {mu}   =>   phi_b*Mne,z = {phi_b * Mne_z:0.###} {mu}", mathFont));
            pdfDoc.Add(new Paragraph("\n"));

            // G5 / G6 SHEAR
            AddShear(pdfDoc, boldFont, mathFont, "G5", "STRONG AXIS SHEAR (Vnz, web height)", h_web, t, E, Fy, shearMultZ, phi_v, fu);
            AddShear(pdfDoc, boldFont, mathFont, "G6", "WEAK AXIS SHEAR (Vny, flange height)", h_flange, t, E, Fy, shearMultY, phi_v, fu);
        }

        private static void AddShear(Document pdfDoc, iTextSharp.text.Font boldFont, iTextSharp.text.Font mathFont,
            string no, string title, double h, double t, double E, double Fy, double mult, double phi_v, string fu)
        {
            pdfDoc.Add(new Paragraph($"{no}. {title}  (Eq. G2.1-1..4)", boldFont));
            if (h <= 0 || t <= 0)
            {
                pdfDoc.Add(new Paragraph("Invalid dimensions: Vn = 0\n", mathFont) { IndentationLeft = 24f });
                return;
            }
            double kv = 5.34, mu = 0.3;
            double Aw = h * t;
            double Vy = 0.6 * Aw * Fy;
            double Fcr = Math.PI * Math.PI * E * kv / (12.0 * (1.0 - mu * mu) * Math.Pow(h / t, 2));
            double Vcr = Fcr * Aw;
            double lam = Math.Sqrt(Vy / Vcr);
            double Vn1 = CalculateShear(h, t, E, Fy);
            pdfDoc.Add(new Paragraph($"h = {h:0.######},  t = {t:0.######},  h/t = {h / t:0.###},  Aw = h*t = {Aw:0.######}", mathFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"Vy = 0.6*Aw*Fy = {Vy:0.###} {fu}", mathFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"Fcr = pi^2*E*kv/(12*(1-mu^2)*(h/t)^2) = {Fcr:0.###}   (kv = {kv}, mu = {mu})", mathFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"Vcr = Fcr*Aw = {Fcr:0.###} * {Aw:0.######} = {Vcr:0.###} {fu}", mathFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"lambda_v = sqrt(Vy/Vcr) = {lam:0.####}", mathFont) { IndentationLeft = 24f });
            if (lam <= 0.815) pdfDoc.Add(new Paragraph($"lambda_v <= 0.815  =>  Vn = Vy = {Vn1:0.###} {fu}", mathFont) { IndentationLeft = 24f });
            else if (lam <= 1.227) pdfDoc.Add(new Paragraph($"0.815 < lambda_v <= 1.227  =>  Vn = 0.815*sqrt(Vcr*Vy) = {Vn1:0.###} {fu}", mathFont) { IndentationLeft = 24f });
            else pdfDoc.Add(new Paragraph($"lambda_v > 1.227  =>  Vn = Vcr = {Vn1:0.###} {fu}", mathFont) { IndentationLeft = 24f });
            if (Math.Abs(mult - 1.0) > 1e-9)
                pdfDoc.Add(new Paragraph($"Number of resisting webs/profiles = {mult:0}  =>  Vn,total = {mult:0} * {Vn1:0.###} = {mult * Vn1:0.###} {fu}", mathFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph($"phi_v*Vn = {phi_v:0.00} * {mult * Vn1:0.###} = {phi_v * mult * Vn1:0.###} {fu}", mathFont) { IndentationLeft = 24f });
            pdfDoc.Add(new Paragraph("\n"));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using FreeBodySolver.Models;
using FreeBodySolver.Sections;
using SectionCreator.Core.Fsa;
using SectionCreator.Core.Storage;

namespace FreeBodySolver.Core
{
    /// <summary>Rapor basi: modelde kullanilan her kesit icin geometri, gross ozellikler, signature curve ve FSA sonuclari.</summary>
    public static class ReportSectionPages
    {
        private static string F(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "n/a";
            var ci = CultureInfo.InvariantCulture;
            if (v == Math.Floor(v) && Math.Abs(v) < 1e15) return v.ToString("0", ci);
            if (v != 0 && Math.Abs(v) < 0.0005) return v.ToString("0.000E+00", ci);
            if (Math.Abs(v) >= 1e7) return v.ToString("0.000E+00", ci);
            return v.ToString("0.000", ci);
        }

        public static void Write(iTextSharp.text.Document pdf, IEnumerable<Line> lines, Dictionary<string, SectionProfile> profiles,
            iTextSharp.text.Font titleFont, iTextSharp.text.Font boldFont, iTextSharp.text.Font normalFont, iTextSharp.text.Font mathFont)
        {
            var names = new List<string>();
            foreach (var ln in lines)
                if (!string.IsNullOrEmpty(ln.SectionName) && profiles.ContainsKey(ln.SectionName) && !names.Contains(ln.SectionName))
                    names.Add(ln.SectionName);
            if (names.Count == 0) return;

            pdf.Add(new iTextSharp.text.Paragraph("SECTIONS USED IN THE MODEL", titleFont));
            pdf.Add(new iTextSharp.text.Paragraph("Section properties and FSA results are given in the section database units (mm, mm^2, mm^4, mm^6, MPa).", normalFont));

            for (int k = 0; k < names.Count; k++)
            {
                var prof = profiles[names[k]];
                var rec = SectionDatabase.FindRecord(names[k]);
                if (k > 0) pdf.NewPage();
                pdf.Add(new iTextSharp.text.Paragraph($"SECTION {k + 1}/{names.Count}: {prof.Name}   ({prof.ShapeType}{(prof.IsDoubleProfile ? ", double" : "")})", boldFont));
                pdf.Add(new iTextSharp.text.Paragraph($"A = {F(prof.A)} mm, B = {F(prof.B)} mm, C = {F(prof.C)} mm, R = {F(prof.R)} mm, t = {F(prof.t)} mm" + (prof.IsDoubleProfile ? $", Gap = {F(prof.MirrorOffset)} mm" : ""), normalFont));
                pdf.Add(new iTextSharp.text.Paragraph("\n"));

                using (var bmp = rec != null && rec.Section != null ? SectionImage.Render(rec, 900, 600) : DrawSection(prof, 700, 380))
                    AddImage(pdf, bmp, 330f);

                var g = rec != null ? rec.Gross : null;
                pdf.Add(new iTextSharp.text.Paragraph("GROSS SECTION PROPERTIES", boldFont));
                if (g == null && prof.GrossArea > 0)
                {
                    pdf.Add(new iTextSharp.text.Paragraph($"Area = {F(prof.GrossArea)} mm^2, Ix = {F(prof.GrossIx)} mm^4, Iy = {F(prof.GrossIy)} mm^4, J = {F(prof.GrossJ)} mm^4, Cw = {F(prof.GrossCw)} mm^6", mathFont));
                }
                else if (g != null)
                {
                    pdf.Add(new iTextSharp.text.Paragraph($"Area = {F(g.Area)} mm^2     Perimeter = {F(g.Perimeter)} mm", mathFont));
                    pdf.Add(new iTextSharp.text.Paragraph($"Xc = {F(g.Xc)} mm     Yc = {F(g.Yc)} mm", mathFont));
                    pdf.Add(new iTextSharp.text.Paragraph($"Ix = {F(g.Ix)} mm^4     Iy = {F(g.Iy)} mm^4     Ixy = {F(g.Ixy)} mm^4", mathFont));
                    pdf.Add(new iTextSharp.text.Paragraph($"Imax = {F(g.Imax)} mm^4     Imin = {F(g.Imin)} mm^4     Theta = {F(g.ThetaMax * 180.0 / Math.PI)} deg", mathFont));
                    pdf.Add(new iTextSharp.text.Paragraph($"Sx = {F(g.Sx)} mm^3     Sy = {F(g.Sy)} mm^3     rx = {F(g.Rx)} mm     ry = {F(g.Ry)} mm", mathFont));
                    pdf.Add(new iTextSharp.text.Paragraph($"J = {F(g.J)} mm^4     Cw = {F(g.Cw)} mm^6", mathFont));
                    pdf.Add(new iTextSharp.text.Paragraph($"Shear center offset: xo = {F(g.Xo)} mm, yo = {F(g.Yo)} mm     ro = {F(g.Ro)} mm", mathFont));
                }
                else
                    pdf.Add(new iTextSharp.text.Paragraph("Gross section properties not available.", normalFont));

                var fsa = rec != null ? rec.FsaResult : null;
                if (fsa != null && fsa.Cases != null && fsa.Cases.Count > 0)
                {
                    pdf.NewPage();
                    pdf.Add(new iTextSharp.text.Paragraph($"FSA SIGNATURE CURVES - {prof.Name}   (E = {F(fsa.ElasticModulusMpa)} MPa, Fy = {F(fsa.YieldStressMpa)} MPa)", boldFont));
                    foreach (var c in fsa.Cases)
                    {
                        using (var bmp = DrawCurve(c, 900, 270))
                        {
                            AddImage(pdf, bmp, 125f);
                        }
                    }
                }

                pdf.Add(new iTextSharp.text.Paragraph("\n"));
                pdf.Add(new iTextSharp.text.Paragraph("\n"));
                var sum = rec != null ? rec.FsaSummary : null;
                if (sum == null)
                {
                    pdf.Add(new iTextSharp.text.Paragraph("No FSA results found for this section.", normalFont));
                    continue;
                }
                var tbl = new iTextSharp.text.pdf.PdfPTable(6) { WidthPercentage = 100, KeepTogether = true };
                tbl.AddCell(new iTextSharp.text.pdf.PdfPCell(new iTextSharp.text.Phrase("FSA RESULTS", boldFont)) { Colspan = 6, Border = iTextSharp.text.Rectangle.NO_BORDER, PaddingBottom = 4 });
                tbl.SetWidths(new float[] { 20f, 20f, 15f, 15f, 15f, 15f });
                foreach (var h in new[] { "Load case", "Element", "Lcr,1 (mm)", "Load factor 1", "Lcr,2 (mm)", "Load factor 2" })
                    tbl.AddCell(new iTextSharp.text.pdf.PdfPCell(new iTextSharp.text.Phrase(h, boldFont)) { BackgroundColor = iTextSharp.text.BaseColor.LIGHT_GRAY, HorizontalAlignment = iTextSharp.text.Element.ALIGN_CENTER, Padding = 4 });
                Action<string, string, FsaModeSummary> row = (nm, el, m) =>
                {
                    tbl.AddCell(new iTextSharp.text.pdf.PdfPCell(new iTextSharp.text.Phrase(nm, normalFont)) { Padding = 4 });
                    tbl.AddCell(new iTextSharp.text.pdf.PdfPCell(new iTextSharp.text.Phrase(el, normalFont)) { HorizontalAlignment = iTextSharp.text.Element.ALIGN_CENTER, Padding = 4 });
                    string[] v = m == null ? new[] { "-", "-", "-", "-" } : new[] { F(m.CriticalLengthMm), F(m.MinimumLoadFactor), F(m.CriticalLengthMm2), F(m.MinimumLoadFactor2) };
                    foreach (var s in v)
                        tbl.AddCell(new iTextSharp.text.pdf.PdfPCell(new iTextSharp.text.Phrase(s, normalFont)) { HorizontalAlignment = iTextSharp.text.Element.ALIGN_CENTER, Padding = 4 });
                };
                row("Axial compression", "-", sum.AxialCompression0);
                row("Bending 0 deg", "Flange", sum.Bending0);
                row("Bending 90 deg", "Lip", sum.Bending90);
                row("Bending 270 deg", "Web", sum.Bending270);
                pdf.Add(tbl);
                pdf.Add(new iTextSharp.text.Paragraph("Load factor = critical elastic buckling load / reference load (Pcr/Py or Mcr/My). Lcr = half-wavelength of the buckling mode.", normalFont));
            }
            pdf.NewPage();
        }

        private static void AddImage(iTextSharp.text.Document pdf, Bitmap bmp, float maxH)
        {
            var img = iTextSharp.text.Image.GetInstance(bmp, System.Drawing.Imaging.ImageFormat.Png);
            img.ScaleToFit(pdf.PageSize.Width - pdf.LeftMargin - pdf.RightMargin, maxH);
            img.Alignment = iTextSharp.text.Element.ALIGN_CENTER;
            pdf.Add(img);
        }

        public static Bitmap DrawSection(SectionProfile prof, int W, int H)
        {
            var bmp = new Bitmap(W, H);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var sec = new SectionGenerator();
                if (prof.ShapeType == "Lipped C Shape")
                    sec.GenerateLippedC(prof.A, prof.B, prof.C, prof.t, prof.R, 2, 4, 4, 3, prof.IsDoubleProfile, prof.MirrorOffset);
                else
                    sec.GenerateUShape(prof.A, prof.B, prof.t, prof.R, 4, 4, 3, prof.IsDoubleProfile, prof.MirrorOffset);
                if (sec.Nodes.Count < 2) return bmp;

                float minX = sec.Nodes.Min(n => n.X), maxX = sec.Nodes.Max(n => n.X);
                float minY = sec.Nodes.Min(n => n.Y), maxY = sec.Nodes.Max(n => n.Y);
                if (sec.MirroredNodes.Count > 0)
                {
                    minX = Math.Min(minX, sec.MirroredNodes.Min(n => n.X)); maxX = Math.Max(maxX, sec.MirroredNodes.Max(n => n.X));
                    minY = Math.Min(minY, sec.MirroredNodes.Min(n => n.Y)); maxY = Math.Max(maxY, sec.MirroredNodes.Max(n => n.Y));
                }
                if (Math.Abs(maxX - minX) < 1e-3f) { minX -= 10; maxX += 10; }
                if (Math.Abs(maxY - minY) < 1e-3f) { minY -= 10; maxY += 10; }
                float margin = 40f;
                float zoom = Math.Max(0.001f, Math.Min((W - 2 * margin) / (maxX - minX), (H - 2 * margin) / (maxY - minY)));
                float cx = (minX + maxX) / 2f, cy = (minY + maxY) / 2f;
                float panX = W / 2f - cx * zoom, panY = H / 2f + cy * zoom;
                Func<PointF, PointF> toPix = p => new PointF(panX + p.X * zoom, panY - p.Y * zoom);

                if (sec.MirroredNodes.Count > 1)
                    using (var penM = new Pen(Color.OrangeRed, 3f))
                        for (int i = 0; i < sec.MirroredNodes.Count - 1; i++)
                            g.DrawLine(penM, toPix(sec.MirroredNodes[i]), toPix(sec.MirroredNodes[i + 1]));
                using (var pen = new Pen(Color.DarkBlue, 3f))
                    for (int i = 0; i < sec.Nodes.Count - 1; i++)
                        g.DrawLine(pen, toPix(sec.Nodes[i]), toPix(sec.Nodes[i + 1]));

                float axisLen = Math.Min(W, H) * 0.3f;
                PointF cg = toPix(new PointF(0, 0));
                using (var f = new Font("Arial", 12f, FontStyle.Bold))
                {
                    using (var penZ = new Pen(Color.Blue, 2.5f))
                        g.DrawLine(penZ, cg.X, cg.Y, cg.X, cg.Y - axisLen);
                    g.FillPolygon(Brushes.Blue, new[] { new PointF(cg.X, cg.Y - axisLen - 9), new PointF(cg.X - 6, cg.Y - axisLen + 4), new PointF(cg.X + 6, cg.Y - axisLen + 4) });
                    g.DrawString("Z", f, Brushes.Blue, cg.X + 6, cg.Y - axisLen - 16);
                    using (var penY = new Pen(Color.Green, 2.5f))
                        g.DrawLine(penY, cg.X, cg.Y, cg.X + axisLen, cg.Y);
                    g.FillPolygon(Brushes.Green, new[] { new PointF(cg.X + axisLen + 9, cg.Y), new PointF(cg.X + axisLen - 4, cg.Y - 6), new PointF(cg.X + axisLen - 4, cg.Y + 6) });
                    g.DrawString("Y", f, Brushes.Green, cg.X + axisLen + 8, cg.Y + 2);
                }
            }
            return bmp;
        }

        private static string CaseName(FsaLoadCase c)
        {
            switch (c)
            {
                case FsaLoadCase.AxialCompression0: return "Axial compression";
                case FsaLoadCase.Bending0: return "Bending 0 deg";
                case FsaLoadCase.Bending90: return "Bending 90 deg";
                default: return "Bending 270 deg";
            }
        }

        public static Bitmap DrawCurve(FsaCaseResult c, int W, int H)
        {
            var bmp = new Bitmap(W, H);
            using (var g = Graphics.FromImage(bmp))
            using (var f = new Font("Arial", 10f))
            using (var fb = new Font("Arial", 11f, FontStyle.Bold))
            {
                g.Clear(Color.White);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var pts = c.Curve == null ? new List<FsaCurvePoint>() : c.Curve.Where(p => p.HalfWavelengthMm > 0 && !double.IsNaN(p.LoadFactor)).OrderBy(p => p.HalfWavelengthMm).ToList();
                g.DrawString("Signature curve - " + CaseName(c.LoadCase), fb, Brushes.Black, 10, 6);
                if (pts.Count < 2) return bmp;

                float L = 95, R = 25, T = 35, B = 50;
                float pw = W - L - R, ph = H - T - B;
                double lx0 = Math.Floor(Math.Log10(pts.Min(p => p.HalfWavelengthMm))), lx1 = Math.Ceiling(Math.Log10(pts.Max(p => p.HalfWavelengthMm)));
                if (lx1 <= lx0) lx1 = lx0 + 1;
                double yMax = pts.Max(p => p.LoadFactor) * 1.05; if (yMax <= 0) yMax = 1;
                Func<double, float> px = x => L + (float)((Math.Log10(x) - lx0) / (lx1 - lx0)) * pw;
                Func<double, float> py = y => T + ph - (float)(y / yMax) * ph;

                using (var grid = new Pen(Color.LightGray, 1f))
                {
                    for (double d = lx0; d <= lx1; d++)
                    {
                        float x = px(Math.Pow(10, d));
                        g.DrawLine(grid, x, T, x, T + ph);
                        g.DrawString(Math.Pow(10, d).ToString("0.###", CultureInfo.InvariantCulture), f, Brushes.Black, x - 14, T + ph + 4);
                    }
                    for (int i = 0; i <= 5; i++)
                    {
                        double yv = yMax * i / 5.0; float y = py(yv);
                        g.DrawLine(grid, L, y, L + pw, y);
                        g.DrawString(F(Math.Round(yv, 3)), f, Brushes.Black, 30, y - 8);
                    }
                }
                g.DrawRectangle(Pens.Black, L, T, pw, ph);
                g.DrawString("Half-wavelength (mm)", f, Brushes.Black, L + pw / 2 - 60, H - 24);
                {
                    var st = g.Save();
                    g.TranslateTransform(4, T + ph / 2);
                    g.RotateTransform(-90);
                    SizeF lsz = g.MeasureString("Load factor", f);
                    g.DrawString("Load factor", f, Brushes.Black, -lsz.Width / 2, 0);
                    g.Restore(st);
                }

                using (var pen = new Pen(Color.DarkBlue, 2f))
                    g.DrawLines(pen, pts.Select(p => new PointF(px(p.HalfWavelengthMm), py(p.LoadFactor))).ToArray());

                if (c.Minima != null)
                    foreach (var m in c.Minima)
                    {
                        if (m.HalfWavelengthMm <= 0) continue;
                        float x = px(m.HalfWavelengthMm), y = py(m.LoadFactor);
                        g.FillEllipse(Brushes.Red, x - 4, y - 4, 8, 8);
                        g.DrawString($"L={F(m.HalfWavelengthMm)}, LF={F(m.LoadFactor)}", f, Brushes.Red, x + 6, y - 20);
                    }
            }
            return bmp;
        }
    }
}

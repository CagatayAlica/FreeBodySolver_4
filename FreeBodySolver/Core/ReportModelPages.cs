using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using FreeBodySolver.Models;
using FreeBodySolver.Solver;

namespace FreeBodySolver.Core
{
    /// <summary>Rapor basi: genel model goruntusu (cubuk, mesnet, node no, olculer) ve her yuk grubu icin yuk goruntuleri.</summary>
    public static class ReportModelPages
    {
        private static readonly Color[] Palette = { Color.SaddleBrown, Color.Blue, Color.Firebrick, Color.DarkGreen, Color.Magenta, Color.DeepSkyBlue, Color.Purple, Color.Teal, Color.OrangeRed, Color.DarkOrange };

        public static void Write(iTextSharp.text.Document pdf, Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports,
            Dictionary<int, List<LoadEntry>> lineLoads, Dictionary<int, List<LoadEntry>> nodeLoads,
            iTextSharp.text.Font titleFont, iTextSharp.text.Font boldFont, iTextSharp.text.Font normalFont, bool a4 = true, List<DeflectionGroup> deflGroups = null, List<DimSnapshot> dims = null)
        {
            curDims = dims;
            try { WriteCore(pdf, nodes, lines, supports, lineLoads, nodeLoads, titleFont, boldFont, normalFont, a4, deflGroups); }
            finally { curDims = null; }
        }

        [ThreadStatic] private static List<DimSnapshot> curDims;

        private static void WriteCore(iTextSharp.text.Document pdf, Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports,
            Dictionary<int, List<LoadEntry>> lineLoads, Dictionary<int, List<LoadEntry>> nodeLoads,
            iTextSharp.text.Font titleFont, iTextSharp.text.Font boldFont, iTextSharp.text.Font normalFont, bool a4, List<DeflectionGroup> deflGroups)
        {
            if (nodes == null || nodes.Count == 0 || lines == null || lines.Count == 0) return;
            supports = supports ?? new Dictionary<int, SupportCondition>();
            lineLoads = lineLoads ?? new Dictionary<int, List<LoadEntry>>();
            nodeLoads = nodeLoads ?? new Dictionary<int, List<LoadEntry>>();
            string unitL = FemSolver.IsImperial ? "ft" : "m";
            string unitN = FemSolver.IsImperial ? "kip" : "kN";
            string unitW = FemSolver.IsImperial ? "kip/ft" : "kN/m";
            float aspect = (nodes.Values.Max(p => p.X) - nodes.Values.Min(p => p.X)) / Math.Max(1e-3f, nodes.Values.Max(p => p.Y) - nodes.Values.Min(p => p.Y));
            bool tall = a4 && aspect > 1f;
            float fullW = pdf.PageSize.Width - pdf.LeftMargin - pdf.RightMargin;

            pdf.Add(new iTextSharp.text.Paragraph("MODEL OVERVIEW", titleFont));
            pdf.Add(new iTextSharp.text.Paragraph($"Members, supports, node numbers and dimensions (length unit: {unitL}).", normalFont));
            if (!tall)
                using (var bmp = Render(nodes, lines, supports, lineLoads, nodeLoads, null, unitL, unitN, unitW))
                    AddImage(pdf, bmp, 300f);

            var groups = new List<string>();
            foreach (var kv in lineLoads.OrderBy(k => k.Key)) if (kv.Value != null) foreach (var l in kv.Value) if (!string.IsNullOrEmpty(l.Group) && !groups.Contains(l.Group)) groups.Add(l.Group);
            foreach (var kv in nodeLoads.OrderBy(k => k.Key)) if (kv.Value != null) foreach (var l in kv.Value) if (!string.IsNullOrEmpty(l.Group) && !groups.Contains(l.Group)) groups.Add(l.Group);

            if (tall)
            {
                var tbl = new iTextSharp.text.pdf.PdfPTable(2) { WidthPercentage = 100f };
                var titles = new List<string> { "GEOMETRY" };
                var gsel = new List<string> { null };
                for (int i = 0; i < groups.Count; i++) { titles.Add($"LOAD GROUP {i + 1}/{groups.Count}: {groups[i]}"); gsel.Add(groups[i]); }
                for (int i = 0; i < titles.Count; i++)
                {
                    var cell = new iTextSharp.text.pdf.PdfPCell { Border = iTextSharp.text.Rectangle.NO_BORDER, Padding = 2f };
                    cell.AddElement(new iTextSharp.text.Paragraph(titles[i], boldFont));
                    using (var bmp = Render(nodes, lines, supports, lineLoads, nodeLoads, gsel[i], unitL, unitN, unitW))
                    using (var ms = new MemoryStream())
                    {
                        bmp.RotateFlip(RotateFlipType.Rotate270FlipNone);
                        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                        var img = iTextSharp.text.Image.GetInstance(ms.ToArray());
                        img.ScaleToFit(fullW / 2f - 8f, 640f);
                        cell.AddElement(img);
                    }
                    tbl.AddCell(cell);
                }
                if (titles.Count % 2 == 1) tbl.AddCell(new iTextSharp.text.pdf.PdfPCell { Border = iTextSharp.text.Rectangle.NO_BORDER });
                pdf.Add(tbl);
                WriteDefl(pdf, nodes, lines, supports, deflGroups, boldFont, unitL, true);
                return;
            }

            for (int i = 0; i < groups.Count; i++)
            {
                pdf.Add(new iTextSharp.text.Paragraph($"LOAD GROUP {i + 1}/{groups.Count}: {groups[i]}", boldFont));
                using (var bmp = Render(nodes, lines, supports, lineLoads, nodeLoads, groups[i], unitL, unitN, unitW))
                    AddImage(pdf, bmp, 235f);
            }
            WriteDefl(pdf, nodes, lines, supports, deflGroups, boldFont, unitL);
        }

        private static void WriteDefl(iTextSharp.text.Document pdf, Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports, List<DeflectionGroup> groups, iTextSharp.text.Font boldFont, string unitL, bool rotate = false)
        {
            if (groups == null) return;
            var valid = groups.Where(dg => dg != null && nodes.ContainsKey(dg.StartNode) && nodes.ContainsKey(dg.EndNode) && dg.StartNode != dg.EndNode).ToList();
            if (valid.Count == 0) return;
            using (var bmp = RenderDefl(nodes, lines, supports, valid, unitL))
            {
                if (rotate)
                {
                    bmp.RotateFlip(RotateFlipType.Rotate270FlipNone);
                    pdf.NewPage();
                    pdf.Add(new iTextSharp.text.Paragraph("DEFLECTION GROUPS", boldFont));
                    AddImage(pdf, bmp, pdf.PageSize.Height - pdf.TopMargin - pdf.BottomMargin - 40f);
                }
                else
                {
                    pdf.Add(new iTextSharp.text.Paragraph("DEFLECTION GROUPS", boldFont));
                    AddImage(pdf, bmp, 300f);
                }
            }
        }

        private static Bitmap RenderDefl(Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports, List<DeflectionGroup> groups, string unitL)
        {
            int W = 1100, H = 520; float mx = 130f, my = 130f;
            float asp = (nodes.Values.Max(p => p.X) - nodes.Values.Min(p => p.X)) / Math.Max(1e-3f, nodes.Values.Max(p => p.Y) - nodes.Values.Min(p => p.Y));
            if (asp >= 1f) H = (int)Math.Min(760f, Math.Max(420f, (W - 2 * mx) / asp + 2 * my));
            else { H = 760; W = (int)Math.Min(1100f, Math.Max(560f, (H - 2 * my) * asp + 2 * mx)); }
            var bmp = new Bitmap(W, H);
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Arial", 9f))
            using (var fontB = new Font("Arial", 9f, FontStyle.Bold))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.White);
                float minX = nodes.Values.Min(p => p.X), maxX = nodes.Values.Max(p => p.X), minY = nodes.Values.Min(p => p.Y), maxY = nodes.Values.Max(p => p.Y);
                float rx = Math.Max(maxX - minX, 1e-3f), ry = Math.Max(maxY - minY, 1e-3f);
                float sc = Math.Min((W - 2 * mx) / rx, (H - 2 * my) / ry);
                if (maxY - minY < 1e-3f) sc = (W - 2 * mx) / rx;
                float ox = W / 2f - (minX + maxX) / 2f * sc, oy = H / 2f + (minY + maxY) / 2f * sc;
                Func<PointF, PointF> P = w => new PointF(ox + w.X * sc, oy - w.Y * sc);
                var center = P(new PointF((minX + maxX) / 2f, (minY + maxY) / 2f));

                var gNodes = new HashSet<int>(groups.SelectMany(dg => dg.AllNodes));
                using (var pen = new Pen(Color.SteelBlue, 2.5f))
                    foreach (var ln in lines)
                        if (nodes.ContainsKey(ln.A) && nodes.ContainsKey(ln.B)) g.DrawLine(pen, P(nodes[ln.A]), P(nodes[ln.B]));

                foreach (var kv in supports)
                {
                    if (!nodes.ContainsKey(kv.Key)) continue;
                    var p = P(nodes[kv.Key]);
                    using (var pen = new Pen(Color.DarkGreen, 2f))
                        g.DrawPolygon(pen, new[] { new PointF(p.X, p.Y + 3), new PointF(p.X - 9, p.Y + 17), new PointF(p.X + 9, p.Y + 17) });
                }

                foreach (var ln in lines)
                {
                    if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                    var a = P(nodes[ln.A]); var b = P(nodes[ln.B]);
                    string t = "L" + ln.Id; var sz = g.MeasureString(t, font);
                    float cx = (a.X + b.X) / 2f, cy = (a.Y + b.Y) / 2f;
                    g.FillRectangle(Brushes.White, cx - sz.Width / 2, cy - sz.Height / 2, sz.Width, sz.Height);
                    g.DrawString(t, font, Brushes.SteelBlue, cx - sz.Width / 2, cy - sz.Height / 2);
                }

                foreach (var kv in nodes)
                {
                    var p = P(kv.Value);
                    bool inG = gNodes.Contains(kv.Key);
                    g.FillEllipse(inG ? Brushes.Red : Brushes.Gray, p.X - 3.5f, p.Y - 3.5f, 7, 7);
                    g.DrawString(kv.Key.ToString(), fontB, Brushes.Black, p.X + 4, p.Y - 18);
                }

                var usedOffsets = new List<Tuple<PointF, float>>();
                using (var dimPen = new Pen(Color.Firebrick, 1.3f))
                using (var extPen = new Pen(Color.Firebrick, 1f) { DashStyle = DashStyle.Dash })
                {
                    foreach (var dg in groups)
                    {
                        var a = P(nodes[dg.StartNode]); var b = P(nodes[dg.EndNode]);
                        float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (len < 1f) continue;
                        float ux = dx / len, uy = dy / len, nx = -uy, ny = ux;
                        var mid = new PointF((a.X + b.X) / 2f, (a.Y + b.Y) / 2f);
                        if ((mid.X - center.X) * nx + (mid.Y - center.Y) * ny < 0) { nx = -nx; ny = -ny; }
                        float maxProj = 0f;
                        foreach (var p0 in nodes.Values) { var pp = P(p0); maxProj = Math.Max(maxProj, (pp.X - a.X) * nx + (pp.Y - a.Y) * ny); }
                        float off = maxProj + 45f;
                        var dir = new PointF(nx, ny);
                        while (usedOffsets.Any(u => Math.Abs(u.Item1.X - dir.X) < 0.05f && Math.Abs(u.Item1.Y - dir.Y) < 0.05f && Math.Abs(u.Item2 - off) < 32f)) off += 34f;
                        usedOffsets.Add(Tuple.Create(dir, off));
                        var d1 = new PointF(a.X + nx * off, a.Y + ny * off); var d2 = new PointF(b.X + nx * off, b.Y + ny * off);
                        g.DrawLine(extPen, a, new PointF(d1.X + nx * 6, d1.Y + ny * 6));
                        g.DrawLine(extPen, b, new PointF(d2.X + nx * 6, d2.Y + ny * 6));
                        g.DrawLine(dimPen, d1, d2);
                        foreach (var e in new[] { d1, d2 }) g.DrawLine(dimPen, e.X - (ux + nx) * 5, e.Y - (uy + ny) * 5, e.X + (ux + nx) * 5, e.Y + (uy + ny) * 5);

                        string lim = dg.UseRatio ? "L/" + dg.Limit.ToString("0.##", CultureInfo.InvariantCulture) : dg.Limit.ToString("0.###", CultureInfo.InvariantCulture) + (FemSolver.IsImperial ? " in" : " mm");
                        string txt = $"{dg.Name}: {dg.Span(nodes).ToString("0.###", CultureInfo.InvariantCulture)} {unitL} | {lim} | {(dg.Gravity ? "Gravity" : "Normal")} | {dg.ServiceCombo}";
                        var sz = g.MeasureString(txt, fontB);
                        float ang = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                        if (ang > 90f) ang -= 180f; else if (ang < -90f) ang += 180f;
                        var tm = new PointF((d1.X + d2.X) / 2f + nx * 4f, (d1.Y + d2.Y) / 2f + ny * 4f);
                        var st = g.Save();
                        g.TranslateTransform(tm.X, tm.Y);
                        g.RotateTransform(ang);
                        float ty = ny * (Math.Abs(ang) < 1e-3f ? 1 : 1) >= 0 ? 2f : -sz.Height - 2f;
                        g.FillRectangle(Brushes.White, -sz.Width / 2, ty, sz.Width, sz.Height);
                        g.DrawString(txt, fontB, Brushes.Firebrick, -sz.Width / 2, ty);
                        g.Restore(st);
                    }
                }
            }
            return bmp;
        }

        private static void AddImage(iTextSharp.text.Document pdf, Bitmap bmp, float maxH)
        {
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                var img = iTextSharp.text.Image.GetInstance(ms.ToArray());
                img.ScaleToFit(pdf.PageSize.Width - pdf.LeftMargin - pdf.RightMargin, maxH);
                img.Alignment = iTextSharp.text.Element.ALIGN_CENTER;
                pdf.Add(img);
            }
        }

        private static PointF Dir(LoadDirection d, float c, float s)
        {
            switch (d)
            {
                case LoadDirection.PlusX: return new PointF(1, 0);
                case LoadDirection.MinusX: return new PointF(-1, 0);
                case LoadDirection.PlusY: return new PointF(0, 1);
                case LoadDirection.MinusY: return new PointF(0, -1);
                case LoadDirection.LocalPlusX: return new PointF(c, s);
                case LoadDirection.LocalMinusX: return new PointF(-c, -s);
                case LoadDirection.LocalPlusZ: return new PointF(-s, c);
                case LoadDirection.LocalMinusZ: return new PointF(s, -c);
            }
            return new PointF(0, 0);
        }

        private static string DirText(LoadDirection d)
        {
            switch (d)
            {
                case LoadDirection.PlusX: return "+X";
                case LoadDirection.MinusX: return "-X";
                case LoadDirection.PlusY: return "+Y";
                case LoadDirection.MinusY: return "-Y";
                case LoadDirection.LocalPlusX: return "Local +X";
                case LoadDirection.LocalMinusX: return "Local -X";
                case LoadDirection.LocalPlusZ: return "Local +Z";
                case LoadDirection.LocalMinusZ: return "Local -Z";
            }
            return "";
        }

        private static Bitmap Render(Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports,
            Dictionary<int, List<LoadEntry>> lineLoads, Dictionary<int, List<LoadEntry>> nodeLoads, string group, string unitL, string unitN, string unitW)
        {
            int W = 1100, H = 520; float mx = 110f, my = 90f;
            {
                float asp = (nodes.Values.Max(p => p.X) - nodes.Values.Min(p => p.X)) / Math.Max(1e-3f, nodes.Values.Max(p => p.Y) - nodes.Values.Min(p => p.Y));
                if (asp >= 1f) H = (int)Math.Min(700f, Math.Max(380f, (W - 2 * mx) / asp + 2 * my));
                else { H = 700; W = (int)Math.Min(1100f, Math.Max(520f, (H - 2 * my) * asp + 2 * mx)); }
            }
            var bmp = new Bitmap(W, H);
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Arial", 9f))
            using (var fontB = new Font("Arial", 9f, FontStyle.Bold))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.White);
                float minX = nodes.Values.Min(p => p.X), maxX = nodes.Values.Max(p => p.X), minY = nodes.Values.Min(p => p.Y), maxY = nodes.Values.Max(p => p.Y);
                float rx = Math.Max(maxX - minX, 1e-3f), ry = Math.Max(maxY - minY, 1e-3f);
                float sc = Math.Min((W - 2 * mx) / rx, (H - 2 * my) / ry);
                if (maxY - minY < 1e-3f) sc = (W - 2 * mx) / rx;
                float ox = W / 2f - (minX + maxX) / 2f * sc, oy = H / 2f + (minY + maxY) / 2f * sc;
                Func<PointF, PointF> P = w => new PointF(ox + w.X * sc, oy - w.Y * sc);
                bool geometry = group == null;

                using (var pen = new Pen(geometry ? Color.SteelBlue : Color.Silver, geometry ? 3f : 2f))
                    foreach (var ln in lines)
                        if (nodes.ContainsKey(ln.A) && nodes.ContainsKey(ln.B)) g.DrawLine(pen, P(nodes[ln.A]), P(nodes[ln.B]));

                // Mesnetler
                foreach (var kv in supports)
                {
                    if (!nodes.ContainsKey(kv.Key)) continue;
                    var p = P(nodes[kv.Key]); var s = kv.Value;
                    using (var pen = new Pen(Color.DarkGreen, 2f))
                    {
                        if (s.Tx && s.Ty && s.Rz) { g.FillRectangle(Brushes.DarkGreen, p.X - 12, p.Y + 4, 24, 6); }
                        else
                        {
                            g.DrawPolygon(pen, new[] { new PointF(p.X, p.Y + 3), new PointF(p.X - 11, p.Y + 20), new PointF(p.X + 11, p.Y + 20) });
                            if (!(s.Tx && s.Ty)) g.DrawLine(pen, p.X - 13, p.Y + 24, p.X + 13, p.Y + 24);
                        }
                    }
                }

                // Node'lar ve numaralari
                foreach (var kv in nodes)
                {
                    var p = P(kv.Value);
                    g.FillEllipse(Brushes.Red, p.X - 3.5f, p.Y - 3.5f, 7, 7);
                    if (geometry) g.DrawString(kv.Key.ToString(), fontB, Brushes.Black, p.X + 4, p.Y - 20);
                }

                if (geometry)
                {
                    foreach (var ln in lines)
                    {
                        if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                        var a = P(nodes[ln.A]); var b = P(nodes[ln.B]);
                        string t = "L" + ln.Id; var sz = g.MeasureString(t, font);
                        float cx = (a.X + b.X) / 2f, cy = (a.Y + b.Y) / 2f;
                        g.FillRectangle(Brushes.White, cx - sz.Width / 2, cy - sz.Height / 2, sz.Width, sz.Height);
                        g.DrawString(t, font, Brushes.SteelBlue, cx - sz.Width / 2, cy - sz.Height / 2);
                    }
                    if (curDims == null || curDims.Count == 0) DrawDimensions(g, nodes, supports, P, font, unitL);
                    DrawManualDims(g, nodes, P, sc, font, unitL);
                }
                else
                {
                    int gi = 0; // renk
                    var all = new List<string>();
                    foreach (var kv in lineLoads) if (kv.Value != null) foreach (var l in kv.Value) if (!all.Contains(l.Group ?? "")) all.Add(l.Group ?? "");
                    foreach (var kv in nodeLoads) if (kv.Value != null) foreach (var l in kv.Value) if (!all.Contains(l.Group ?? "")) all.Add(l.Group ?? "");
                    gi = Math.Max(0, all.IndexOf(group));
                    Color col = Palette[gi % Palette.Length];
                    DrawLineLoads(g, nodes, lines, lineLoads, group, P, col, font, unitW);
                    DrawNodeLoads(g, nodes, nodeLoads, group, P, col, font, unitN);
                }
            }
            return bmp;
        }

        private static void Arrow(Graphics g, Color col, PointF tail, PointF head, float w)
        {
            using (var pen = new Pen(Color.FromArgb(190, col), w) { EndCap = LineCap.ArrowAnchor })
                g.DrawLine(pen, tail, head);
        }

        private static void DrawLineLoads(Graphics g, Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, List<LoadEntry>> lineLoads, string group, Func<PointF, PointF> P, Color col, Font font, string unitW)
        {
            float max = 0f;
            foreach (var kv in lineLoads) if (kv.Value != null) foreach (var l in kv.Value) if (l.Group == group) max = Math.Max(max, Math.Abs(l.Value));
            if (max <= 0f) max = 1f;
            foreach (var ln in lines)
            {
                if (!lineLoads.ContainsKey(ln.Id) || lineLoads[ln.Id] == null || !nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                var loads = lineLoads[ln.Id].Where(l => l.Group == group).ToList();
                if (loads.Count == 0) continue;
                var a = P(nodes[ln.A]); var b = P(nodes[ln.B]);
                float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len < 1f) continue;
                float c = dx / len, s = -dy / len; // dunya koordinati (y yukari)
                int count = Math.Max(4, Math.Min(30, (int)(len / 28f)));
                int labelIdx = 0;
                foreach (var ld in loads)
                {
                    var D = Dir(ld.Dir, c, s);
                    float al = 18f + Math.Abs(ld.Value) / max * 30f;
                    for (int i = 0; i < count; i++)
                    {
                        float t = 0.04f + 0.92f * i / (count - 1);
                        var pos = new PointF(a.X + dx * t, a.Y + dy * t);
                        Arrow(g, col, new PointF(pos.X - D.X * al, pos.Y + D.Y * al), pos, 2f);
                    }
                    var mid = new PointF((a.X + b.X) / 2f, (a.Y + b.Y) / 2f);
                    var tail = new PointF(mid.X - D.X * al, mid.Y + D.Y * al);
                    string txt = $"{ld.Value.ToString("0.###", CultureInfo.InvariantCulture)} {unitW} ({DirText(ld.Dir)})";
                    var sz = g.MeasureString(txt, font);
                    float ty = tail.Y + (D.Y > 0 ? -sz.Height - 2 : 2) + (D.Y > 0 ? -labelIdx : labelIdx) * (sz.Height + 1);
                    if (Math.Abs(D.Y) < 0.1f) ty = mid.Y - sz.Height - 4 - labelIdx * (sz.Height + 1);
                    g.FillRectangle(Brushes.White, tail.X - sz.Width / 2, ty, sz.Width, sz.Height);
                    using (var br = new SolidBrush(col)) g.DrawString(txt, font, br, tail.X - sz.Width / 2, ty);
                    labelIdx++;
                }
            }
        }

        private static void DrawNodeLoads(Graphics g, Dictionary<int, PointF> nodes, Dictionary<int, List<LoadEntry>> nodeLoads, string group, Func<PointF, PointF> P, Color col, Font font, string unitN)
        {
            float max = 0f;
            foreach (var kv in nodeLoads) if (kv.Value != null) foreach (var l in kv.Value) if (l.Group == group) max = Math.Max(max, Math.Abs(l.Value));
            if (max <= 0f) max = 1f;
            foreach (var kv in nodeLoads)
            {
                if (kv.Value == null || !nodes.ContainsKey(kv.Key)) continue;
                var p = P(nodes[kv.Key]);
                int labelIdx = 0;
                foreach (var ld in kv.Value.Where(l => l.Group == group))
                {
                    var D = Dir(ld.Dir, 1f, 0f);
                    float al = 30f + Math.Abs(ld.Value) / max * 40f;
                    var head = new PointF(p.X - D.X * 6f, p.Y + D.Y * 6f);
                    var tail = new PointF(p.X - D.X * (6f + al), p.Y + D.Y * (6f + al));
                    Arrow(g, col, tail, head, 4f);
                    string txt = $"{ld.Value.ToString("0.###", CultureInfo.InvariantCulture)} {unitN}";
                    var sz = g.MeasureString(txt, font);
                    float tx = tail.X - (D.X > 0.1f ? 0 : D.X < -0.1f ? sz.Width : sz.Width / 2f);
                    float ty = tail.Y + (D.Y > 0.1f ? -sz.Height - 2 : D.Y < -0.1f ? 2 : -sz.Height / 2f) + labelIdx * (sz.Height + 1);
                    g.FillRectangle(Brushes.White, tx, ty, sz.Width, sz.Height);
                    using (var br = new SolidBrush(col)) g.DrawString(txt, font, br, tx, ty);
                    labelIdx++;
                }
            }
        }

        private static void DrawManualDims(Graphics g, Dictionary<int, PointF> nodes, Func<PointF, PointF> P, float sc, Font font, string unitL)
        {
            if (curDims == null) return;
            using (var pen = new Pen(Color.DarkSlateBlue, 1.2f))
            using (var ext = new Pen(Color.DarkSlateBlue, 1f) { DashStyle = DashStyle.Dash })
            {
                foreach (var d in curDims)
                {
                    if (!nodes.ContainsKey(d.A) || !nodes.ContainsKey(d.B)) continue;
                    PointF wa = nodes[d.A], wb = nodes[d.B];
                    PointF a = P(wa), b = P(wb), off = P(new PointF(d.X, d.Y));
                    PointF a2, b2; double val;
                    if (d.Kind == 0) { a2 = new PointF(a.X, off.Y); b2 = new PointF(b.X, off.Y); val = Math.Abs(wb.X - wa.X); }
                    else if (d.Kind == 1) { a2 = new PointF(off.X, a.Y); b2 = new PointF(off.X, b.Y); val = Math.Abs(wb.Y - wa.Y); }
                    else
                    {
                        float dx = b.X - a.X, dy = b.Y - a.Y, L = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (L < 1e-3f) continue;
                        float nx = -dy / L, ny = dx / L, dist = (off.X - a.X) * nx + (off.Y - a.Y) * ny;
                        a2 = new PointF(a.X + nx * dist, a.Y + ny * dist); b2 = new PointF(b.X + nx * dist, b.Y + ny * dist);
                        val = Math.Sqrt(Math.Pow(wb.X - wa.X, 2) + Math.Pow(wb.Y - wa.Y, 2));
                    }
                    if (val < 1e-6) continue;
                    g.DrawLine(ext, a, a2); g.DrawLine(ext, b, b2);
                    g.DrawLine(pen, a2, b2);
                    foreach (var e in new[] { a2, b2 }) g.DrawLine(pen, e.X - 4, e.Y + 4, e.X + 4, e.Y - 4);
                    string t = $"{val.ToString("0.##", CultureInfo.InvariantCulture)} {unitL}";
                    var sz = g.MeasureString(t, font);
                    float mx = (a2.X + b2.X) / 2f, my = (a2.Y + b2.Y) / 2f;
                    g.FillRectangle(Brushes.White, mx - sz.Width / 2f, my - sz.Height - 1, sz.Width, sz.Height);
                    g.DrawString(t, font, Brushes.DarkSlateBlue, mx - sz.Width / 2f, my - sz.Height - 1);
                }
            }
        }

        private static void DrawDimensions(Graphics g, Dictionary<int, PointF> nodes, Dictionary<int, SupportCondition> supports, Func<PointF, PointF> P, Font font, string unitL)
        {
            var pts = supports.Keys.Where(id => nodes.ContainsKey(id)).Select(id => nodes[id]).ToList();
            if (pts.Count < 2) return;
            var px = pts.Select(P).ToList();
            float offset = 55f, tick = 4f;
            float baseY = px.Max(p => p.Y) + offset, baseX = px.Max(p => p.X) + offset;
            using (var pen = new Pen(Color.DimGray, 1f))
            {
                var xs = pts.Select(p => p.X).Distinct().OrderBy(v => v).ToList();
                for (int i = 0; i < xs.Count - 1; i++)
                {
                    float d = xs[i + 1] - xs[i]; if (d < 1e-3f) continue;
                    var a = pts.Where(p => p.X == xs[i]).Select(P).OrderByDescending(p => p.Y).First();
                    var b = pts.Where(p => p.X == xs[i + 1]).Select(P).OrderByDescending(p => p.Y).First();
                    g.DrawLine(pen, a.X, a.Y + 26, a.X, baseY + 5); g.DrawLine(pen, b.X, b.Y + 26, b.X, baseY + 5);
                    g.DrawLine(pen, a.X, baseY, b.X, baseY);
                    g.DrawLine(pen, a.X - tick, baseY + tick, a.X + tick, baseY - tick); g.DrawLine(pen, b.X - tick, baseY + tick, b.X + tick, baseY - tick);
                    string t = $"{d.ToString("0.##", CultureInfo.InvariantCulture)} {unitL}"; var sz = g.MeasureString(t, font);
                    g.DrawString(t, font, Brushes.DimGray, (a.X + b.X) / 2f - sz.Width / 2f, baseY - sz.Height - 1);
                }
                var ys = pts.Select(p => p.Y).Distinct().OrderBy(v => v).ToList();
                for (int i = 0; i < ys.Count - 1; i++)
                {
                    float d = ys[i + 1] - ys[i]; if (d < 1e-3f) continue;
                    var a = pts.Where(p => p.Y == ys[i]).Select(P).OrderByDescending(p => p.X).First();
                    var b = pts.Where(p => p.Y == ys[i + 1]).Select(P).OrderByDescending(p => p.X).First();
                    g.DrawLine(pen, a.X + 14, a.Y, baseX + 5, a.Y); g.DrawLine(pen, b.X + 14, b.Y, baseX + 5, b.Y);
                    g.DrawLine(pen, baseX, a.Y, baseX, b.Y);
                    g.DrawLine(pen, baseX - tick, a.Y + tick, baseX + tick, a.Y - tick); g.DrawLine(pen, baseX - tick, b.Y + tick, baseX + tick, b.Y - tick);
                    string t = $"{d.ToString("0.##", CultureInfo.InvariantCulture)} {unitL}"; var sz = g.MeasureString(t, font);
                    g.DrawString(t, font, Brushes.DimGray, baseX + 4, (a.Y + b.Y) / 2f - sz.Height / 2f);
                }
            }
        }
    }
}

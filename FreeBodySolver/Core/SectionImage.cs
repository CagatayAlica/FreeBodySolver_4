using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using SectionCreator.Core.Storage;

namespace FreeBodySolver.Core
{
    /// <summary>Section tanimlama penceresindeki (SectionCreator) kesit gorselinin GDI+ karsiligi.</summary>
    public static class SectionImage
    {
        private static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        public static Bitmap Render(SectionRecord rec, int W, int H)
        {
            var bmp = new Bitmap(W, H);
            using (var g = Graphics.FromImage(bmp)) Draw(g, new Rectangle(0, 0, W, H), rec);
            return bmp;
        }

        public static void Draw(Graphics g, Rectangle rc, SectionRecord rec)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            g.Clear(Color.White);
            var sec = rec == null ? null : rec.Section;
            if (sec == null || sec.Nodes.Count == 0 || sec.Elements.Count == 0) return;

            double t = sec.Thickness;
            double minX = sec.Nodes.Min(n => n.X) - t, maxX = sec.Nodes.Max(n => n.X) + t;
            double minY = sec.Nodes.Min(n => n.Y) - t, maxY = sec.Nodes.Max(n => n.Y) + t;
            bool dims = rec.Kind == "C" || rec.Kind == "U";
            double off = 0.12 * Math.Max(maxX - minX, maxY - minY);

            var dimLines = new List<Tuple<double, double, double, double, double, string>>();
            if (dims)
            {
                double x0 = rec.DoubleSection ? rec.Gap / 2 : -t / 2, y0 = -t / 2;
                dimLines.Add(Tuple.Create(x0 - off, y0, x0 - off, y0 + rec.WebHeight, rec.WebHeight, "L"));
                dimLines.Add(Tuple.Create(x0, y0 - off, x0 + rec.FlangeWidth, y0 - off, rec.FlangeWidth, "B"));
                minX = Math.Min(minX, x0 - 2.2 * off);
                minY = Math.Min(minY, y0 - 1.8 * off);
                if (rec.Kind == "C" && rec.LipLength > 0)
                {
                    double lx = x0 + rec.FlangeWidth + off;
                    dimLines.Add(Tuple.Create(lx, y0, lx, y0 + rec.LipLength, rec.LipLength, "R"));
                    maxX = Math.Max(maxX, lx + 2.2 * off);
                }
            }
            else
            {
                double sx0 = sec.Nodes.Min(n => n.X) - t / 2, sx1 = sec.Nodes.Max(n => n.X) + t / 2;
                double sy0 = sec.Nodes.Min(n => n.Y) - t / 2, sy1 = sec.Nodes.Max(n => n.Y) + t / 2;
                dimLines.Add(Tuple.Create(sx0 - off, sy0, sx0 - off, sy1, sy1 - sy0, "L"));
                dimLines.Add(Tuple.Create(sx0, sy0 - off, sx1, sy0 - off, sx1 - sx0, "B"));
                minX = Math.Min(minX, sx0 - 2.2 * off);
                minY = Math.Min(minY, sy0 - 1.8 * off);
            }
            if (rec.DoubleSection)
            {
                int half = sec.Nodes.Count / 2;
                double outerX = sec.Nodes.Take(half).Min(n => n.X) - t / 2;
                double gy = (sec.Nodes.Min(n => n.Y) + sec.Nodes.Max(n => n.Y)) / 2;
                dimLines.Add(Tuple.Create(outerX - rec.Gap, gy, outerX, gy, rec.Gap, "B"));
            }

            double bx0 = 0, bx1 = 0, by0 = 0, by1 = 0, cx = 0, cy = 0;
            bool axes = rec.Gross != null;
            if (axes)
            {
                bx0 = sec.Nodes.Min(n => n.X) - t; bx1 = sec.Nodes.Max(n => n.X) + t;
                by0 = sec.Nodes.Min(n => n.Y) - t; by1 = sec.Nodes.Max(n => n.Y) + t;
                cx = rec.Gross.Xc; cy = rec.Gross.Yc;
                maxX = Math.Max(maxX, bx1 + 0.1 * (bx1 - bx0));
            }
            maxY += 0.3 * (maxY - minY);

            float fs = Math.Max(7f, Math.Min(rc.Width, rc.Height) / 45f);
            double pw = rc.Width * 0.94, ph = rc.Height * 0.94;
            double scale = Math.Min(pw / (maxX - minX), ph / (maxY - minY));
            double ox = rc.X + (rc.Width - scale * (maxX - minX)) / 2, oy = rc.Y + (rc.Height - scale * (maxY - minY)) / 2;
            Func<double, double, PointF> P = (x, y) => new PointF((float)(ox + (x - minX) * scale), (float)(oy + (maxY - y) * scale));

            using (var f = new Font("Segoe UI", fs))
            using (var fb = new Font("Segoe UI", fs * 1.15f, FontStyle.Bold))
            {
                // Kesit cizgisi
                using (var pen = new Pen(Color.SteelBlue, 2f))
                {
                    foreach (var el in sec.Elements)
                    {
                        var a = sec.GetNode(el.StartNodeId); var b = sec.GetNode(el.EndNodeId);
                        g.DrawLine(pen, P(a.X, a.Y), P(b.X, b.Y));
                    }
                }
                foreach (var nd in sec.Nodes)
                {
                    var p = P(nd.X, nd.Y);
                    g.FillEllipse(Brushes.Red, p.X - 2.5f, p.Y - 2.5f, 5, 5);
                }

                // Boyut cizgileri
                using (var dp = new Pen(Color.Firebrick, 1f) { DashStyle = DashStyle.Dash })
                {
                    foreach (var d in dimLines)
                    {
                        PointF p1 = P(d.Item1, d.Item2), p2 = P(d.Item3, d.Item4);
                        g.DrawLine(dp, p1, p2);
                        string txt = N(d.Item5);
                        SizeF sz = g.MeasureString(txt, f);
                        float mx = (p1.X + p2.X) / 2, my = (p1.Y + p2.Y) / 2;
                        if (d.Item6 == "L") g.DrawString(txt, f, Brushes.Firebrick, mx - sz.Width - 2, my - sz.Height / 2);
                        else if (d.Item6 == "R") g.DrawString(txt, f, Brushes.Firebrick, mx + 2, my - sz.Height / 2);
                        else g.DrawString(txt, f, Brushes.Firebrick, mx - sz.Width / 2, my + 2);
                    }
                }

                // Eksenler
                if (axes)
                {
                    PointF ya = P(bx0, cy), yb = P(bx1, cy), za = P(cx, by0), zb = P(cx, by1);
                    g.DrawLine(Pens.Green, ya, yb);
                    g.DrawLine(Pens.Blue, za, zb);
                    g.DrawString("Y", fb, Brushes.Green, yb.X + 2, yb.Y - fb.Height / 2f);
                    SizeF zs = g.MeasureString("Z", fb);
                    g.DrawString("Z", fb, Brushes.Blue, zb.X - zs.Width / 2, zb.Y - zs.Height);
                }

                // Bilgi kutusu
                var info = new List<string>();
                if (dims)
                {
                    info.Add("Web Height: " + N(rec.WebHeight) + " mm");
                    info.Add("Flange Width: " + N(rec.FlangeWidth) + " mm");
                    if (rec.Kind == "C") info.Add("Lip Length: " + N(rec.LipLength) + " mm");
                    info.Add("Inner Radius: " + N(rec.InnerRadius) + " mm");
                }
                info.Add("Thickness: " + N(rec.Thickness) + " mm");
                if (rec.Material != null) info.Add("fy: " + rec.Material.YieldStress.ToString("0.##", CultureInfo.InvariantCulture) + " MPa");
                g.DrawString(string.Join("\n", info), f, Brushes.DimGray, rc.X + 2, rc.Y + 1);
            }
        }
    }
}

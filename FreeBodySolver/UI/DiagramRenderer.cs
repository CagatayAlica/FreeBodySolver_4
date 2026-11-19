using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using FreeBodySolver.Models;
using FreeBodySolver.Solver;

namespace FreeBodySolver.UI
{
    public static class DiagramRenderer
    {
        public static void Render(Graphics g, int w, int h,
            List<Line> lines, Dictionary<int, PointF> nodes, Dictionary<int, int> nodeMap,
            Dictionary<int, List<LoadEntry>> lineLoads, Dictionary<string, (double[] U, double[] R)> results,
            string comboName, string diagType, int selectedLineId, Font font, int segmentCount)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            if (nodes.Count == 0 || string.IsNullOrEmpty(comboName)) return;

            try
            {
                float margin = 60f;
                if (w <= margin * 2 || h <= margin * 2) return;

                float minX = nodes.Values.Min(v => v.X); float maxX = nodes.Values.Max(v => v.X);
                float minY = nodes.Values.Min(v => v.Y); float maxY = nodes.Values.Max(v => v.Y);
                if (Math.Abs(maxX - minX) < 1e-6f) { minX -= 1; maxX += 1; }
                if (Math.Abs(maxY - minY) < 1e-6f) { minY -= 0.05f; maxY += 0.05f; }

                float sx = (w - 2 * margin) / (maxX - minX);
                float sy = (h - 2 * margin) / (maxY - minY);
                float dZoom = (Math.Abs(maxY - minY) <= 0.11f) ? sx : Math.Max(0.01f, Math.Min(sx, sy));
                float cx = (minX + maxX) / 2f;
                float cy = (minY + maxY) / 2f;
                float panX = w / 2f - cx * dZoom;
                float panY = h / 2f + cy * dZoom;
                Func<PointF, PointF> toPix = (world) => new PointF(panX + world.X * dZoom, panY - world.Y * dZoom);

                double maxAbsVal = 1e-6;
                var lineData = new Dictionary<int, double[]>();

                // Tüm verileri topla ve maksimum değeri bul
                foreach (var currentLn in lines)
                {
                    if (!nodes.ContainsKey(currentLn.A) || !nodes.ContainsKey(currentLn.B)) continue;

                    double[] X, M, V, N, D;

                    // YENİ HALİ: En sona AnalysisResultCache.Current.Supports eklendi
                    InternalForceCalculator.GetLineDataShared(currentLn, comboName, segmentCount, nodes, nodeMap, lineLoads, results, out X, out M, out V, out N, out D, out _, out _, AnalysisResultCache.Current.Supports);

                    double[] vals = null;
                    if (diagType.StartsWith("M")) vals = M;
                    else if (diagType.StartsWith("V")) vals = V;
                    else if (diagType.StartsWith("N")) vals = N;
                    else if (diagType.StartsWith("d")) vals = D;

                    if (vals != null)
                    {
                        lineData[currentLn.Id] = vals;
                        double localMax = vals.Max(v => Math.Abs(v));
                        if (localMax > maxAbsVal) maxAbsVal = localMax;
                    }
                }

                float diagHeightLimit = Math.Min(80f, h / 3f);

                // Diyagramları ve Çizgileri Çiz
                foreach (var currentLn in lines)
                {
                    if (!nodes.ContainsKey(currentLn.A) || !nodes.ContainsKey(currentLn.B)) continue;

                    var pA = toPix(nodes[currentLn.A]);
                    var pB = toPix(nodes[currentLn.B]);

                    if (lineData.ContainsKey(currentLn.Id))
                    {
                        double[] vals = lineData[currentLn.Id];
                        float dx = pB.X - pA.X; float dy = pB.Y - pA.Y;
                        float L_pix = (float)Math.Sqrt(dx * dx + dy * dy);

                        if (L_pix > 0)
                        {
                            float nx = -dy / L_pix; float ny = dx / L_pix;
                            List<PointF> poly = new List<PointF>();
                            poly.Add(pA);

                            int maxIdx = 0, minIdx = 0;
                            double maxValInLine = double.MinValue, minValInLine = double.MaxValue;

                            for (int i = 0; i <= segmentCount; i++)
                            {
                                float px = pA.X + (dx * i / segmentCount);
                                float py = pA.Y + (dy * i / segmentCount);
                                float offset = (float)(vals[i] / maxAbsVal * diagHeightLimit);
                                if (!diagType.StartsWith("M")) offset = -offset;

                                poly.Add(new PointF(px + nx * offset, py + ny * offset));

                                if (vals[i] > maxValInLine) { maxValInLine = vals[i]; maxIdx = i; }
                                if (vals[i] < minValInLine) { minValInLine = vals[i]; minIdx = i; }
                            }
                            poly.Add(pB);

                            Color fillColor = Color.FromArgb(100, 100, 100, 200);
                            if (diagType.StartsWith("M")) fillColor = Color.FromArgb(100, 200, 100, 100);
                            else if (diagType.StartsWith("V")) fillColor = Color.FromArgb(100, 100, 200, 100);
                            else if (diagType.StartsWith("d")) fillColor = Color.FromArgb(100, 200, 200, 100);

                            using (var b = new SolidBrush(fillColor)) g.FillPolygon(b, poly.ToArray());
                            using (var p = new Pen(Color.Gray, 1f)) g.DrawPolygon(p, poly.ToArray());

                            Action<int> drawTextAt = (idx) => {
                                string txt = vals[idx].ToString("0.###");
                                var tSz = g.MeasureString(txt, font);
                                float px = pA.X + (dx * idx / segmentCount);
                                float py = pA.Y + (dy * idx / segmentCount);
                                float offset = (float)(vals[idx] / maxAbsVal * diagHeightLimit);
                                if (!diagType.StartsWith("M")) offset = -offset;

                                var pt = new PointF(px + nx * offset, py + ny * offset);
                                var basePt = new PointF(px, py);

                                using (var dashPen = new Pen(Color.Gray, 1.5f))
                                {
                                    dashPen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                                    g.DrawLine(dashPen, basePt, pt);
                                }

                                float pushDir = offset >= 0 ? 1f : -1f;
                                float drawX = pt.X + nx * pushDir * 12f - tSz.Width / 2f;
                                float drawY = pt.Y + ny * pushDir * 12f - tSz.Height / 2f;

                                using (var textBgBrush = new SolidBrush(Color.FromArgb(180, Color.White)))
                                {
                                    g.FillRectangle(textBgBrush, drawX - 2, drawY - 1, tSz.Width + 4, tSz.Height + 2);
                                }
                                g.DrawString(txt, font, Brushes.Black, drawX, drawY);
                            };

                            drawTextAt(0);
                            drawTextAt(segmentCount);
                            if (maxIdx != 0 && maxIdx != segmentCount && Math.Abs(maxValInLine) > 1e-4) drawTextAt(maxIdx);
                            if (minIdx != 0 && minIdx != segmentCount && minIdx != maxIdx && Math.Abs(minValInLine) > 1e-4) drawTextAt(minIdx);
                        }
                    }

                    bool isSelected = (currentLn.Id == selectedLineId);
                    Color lineCol = isSelected ? Color.Red : Color.Black;
                    float lineW = isSelected ? 3f : 2f;
                    using (var p = new Pen(lineCol, lineW)) g.DrawLine(p, pA, pB);
                }

                foreach (var node in nodes.Values)
                {
                    var p = toPix(node);
                    g.FillEllipse(Brushes.Black, p.X - 3, p.Y - 3, 6, 6);
                }

                using (var titleFont = new Font(font.FontFamily, 10f, FontStyle.Bold))
                {
                    string titleText = $"Kombinasyon/Yük: {comboName}\nDiyagram: {diagType}";
                    var tSz = g.MeasureString(titleText, titleFont);
                    using (var bgBrush = new SolidBrush(Color.FromArgb(200, Color.White)))
                    {
                        g.FillRectangle(bgBrush, 8, 8, tSz.Width + 4, tSz.Height + 4);
                    }
                    g.DrawString(titleText, titleFont, Brushes.DarkBlue, 10, 10);
                }
            }
            catch (Exception ex)
            {
                g.DrawString($"Çizim Hatası: {ex.Message}", font, Brushes.Red, 10, 10);
            }
        }
    }
}

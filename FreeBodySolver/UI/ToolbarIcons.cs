using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace FreeBodySolver.UI
{
    // Draws the 16x16 toolbar icons, keyed by the name of the menu item they mirror.
    internal static class ToolbarIcons
    {
        private static readonly Color InkColor = Color.FromArgb(45, 70, 90);
        private static readonly Color BlueColor = Color.FromArgb(0, 102, 204);
        private static readonly Color RedColor = Color.FromArgb(205, 50, 40);
        private static readonly Color GreenColor = Color.FromArgb(40, 150, 70);
        private static readonly Color OrangeColor = Color.FromArgb(235, 140, 20);
        private static readonly Color GoldColor = Color.FromArgb(255, 215, 120);

        public static Bitmap Create(string name)
        {
            var bmp = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                Draw(g, name);
            }
            return bmp;
        }

        private static void Arrow(Graphics g, Pen p, float x1, float y1, float x2, float y2, float head)
        {
            g.DrawLine(p, x1, y1, x2, y2);
            double a = Math.Atan2(y2 - y1, x2 - x1);
            const double spread = 0.55;
            g.DrawLine(p, x2, y2, x2 - (float)(head * Math.Cos(a - spread)), y2 - (float)(head * Math.Sin(a - spread)));
            g.DrawLine(p, x2, y2, x2 - (float)(head * Math.Cos(a + spread)), y2 - (float)(head * Math.Sin(a + spread)));
        }

        private static void Page(Graphics g, Pen ink)
        {
            var pts = new[] { new PointF(3, 1.5f), new PointF(10, 1.5f), new PointF(13, 4.5f), new PointF(13, 14.5f), new PointF(3, 14.5f) };
            g.FillPolygon(Brushes.White, pts);
            g.DrawPolygon(ink, pts);
            g.DrawLine(ink, 10, 1.5f, 10, 4.5f);
            g.DrawLine(ink, 10, 4.5f, 13, 4.5f);
        }

        private static void Floppy(Graphics g, Pen ink)
        {
            g.DrawRectangle(ink, 2, 2, 11, 12);
            g.FillRectangle(Brushes.White, 5, 3, 5, 4);
            g.DrawRectangle(ink, 5, 9, 6, 4);
        }

        private static void Book(Graphics g, Pen ink, SolidBrush fill)
        {
            g.FillRectangle(fill, 3, 2, 10, 12);
            g.DrawRectangle(ink, 3, 2, 10, 12);
            g.DrawLine(ink, 6, 2, 6, 14);
        }

        private static void Draw(Graphics g, string name)
        {
            using (Pen ink = new Pen(InkColor, 1.5f), thin = new Pen(InkColor, 1f), blue = new Pen(BlueColor, 1.5f),
                       red = new Pen(RedColor, 1.5f), green = new Pen(GreenColor, 1.75f), orange = new Pen(OrangeColor, 1.5f))
            using (SolidBrush blueB = new SolidBrush(BlueColor), redB = new SolidBrush(RedColor), greenB = new SolidBrush(GreenColor),
                              orangeB = new SolidBrush(OrangeColor), goldB = new SolidBrush(GoldColor), inkB = new SolidBrush(InkColor),
                              paleB = new SolidBrush(Color.FromArgb(225, 235, 245)))
            using (Font small = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font large = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                switch (name)
                {
                    case "miNew":
                        Page(g, ink);
                        g.DrawLine(green, 8, 7, 8, 12);
                        g.DrawLine(green, 5.5f, 9.5f, 10.5f, 9.5f);
                        break;
                    case "miOpen":
                        g.FillRectangle(goldB, 2, 6, 12, 8);
                        g.DrawLines(ink, new[] { new PointF(2, 14), new PointF(2, 6), new PointF(6, 6), new PointF(8, 8), new PointF(14, 8), new PointF(14, 14), new PointF(2, 14) });
                        break;
                    case "miSave":
                        Floppy(g, ink);
                        break;
                    case "miSaveAs":
                        g.DrawRectangle(ink, 2, 2, 10, 12);
                        g.FillRectangle(Brushes.White, 5, 3, 4, 3);
                        g.DrawLine(blue, 8, 12.5f, 14, 6);
                        g.DrawLine(ink, 7, 13.5f, 9.5f, 13.5f);
                        break;
                    case "miImportDxf":
                        Arrow(g, blue, 8, 1, 8, 10, 4);
                        g.DrawLines(ink, new[] { new PointF(2, 10), new PointF(2, 14), new PointF(14, 14), new PointF(14, 10) });
                        break;
                    case "miExit":
                        g.DrawLines(ink, new[] { new PointF(9, 2), new PointF(2, 2), new PointF(2, 14), new PointF(9, 14) });
                        Arrow(g, red, 6, 8, 14, 8, 4);
                        break;
                    case "miUndo":
                        g.DrawArc(ink, 4, 3, 9, 10, 205, 250);
                        Arrow(g, ink, 7, 7, 2, 7, 3.5f);
                        break;
                    case "miRedo":
                        g.DrawArc(ink, 3, 3, 9, 10, 85, 250);
                        Arrow(g, ink, 9, 7, 14, 7, 3.5f);
                        break;
                    case "miClearSelection":
                        using (var dash = new Pen(InkColor, 1f) { DashStyle = DashStyle.Dash })
                            g.DrawRectangle(dash, 1.5f, 1.5f, 10, 10);
                        g.DrawLine(red, 8, 8, 14, 14);
                        g.DrawLine(red, 14, 8, 8, 14);
                        break;
                    case "miGeoNode":
                        g.FillEllipse(blueB, 4, 4, 8, 8);
                        g.DrawEllipse(ink, 4, 4, 8, 8);
                        break;
                    case "miGeoLine":
                        g.DrawLine(ink, 3, 12, 13, 4);
                        g.FillEllipse(blueB, 1, 10, 4, 4);
                        g.FillEllipse(blueB, 11, 2, 4, 4);
                        break;
                    case "miGeoSupport":
                        g.DrawPolygon(ink, new[] { new PointF(8, 3.5f), new PointF(3, 12.5f), new PointF(13, 12.5f) });
                        g.DrawLine(ink, 1.5f, 14.5f, 14.5f, 14.5f);
                        g.FillEllipse(blueB, 6, 1.5f, 4, 4);
                        break;
                    case "miZoomExtent":
                        g.DrawLines(ink, new[] { new PointF(1.5f, 5), new PointF(1.5f, 1.5f), new PointF(5, 1.5f) });
                        g.DrawLines(ink, new[] { new PointF(11, 1.5f), new PointF(14.5f, 1.5f), new PointF(14.5f, 5) });
                        g.DrawLines(ink, new[] { new PointF(14.5f, 11), new PointF(14.5f, 14.5f), new PointF(11, 14.5f) });
                        g.DrawLines(ink, new[] { new PointF(5, 14.5f), new PointF(1.5f, 14.5f), new PointF(1.5f, 11) });
                        g.FillRectangle(blueB, 6, 6, 4, 4);
                        break;
                    case "miShowSectionInfo":
                        g.DrawLine(ink, 3, 3, 13, 3);
                        g.DrawLine(ink, 8, 3, 8, 13);
                        g.DrawLine(ink, 3, 13, 13, 13);
                        break;
                    case "miShowLineIds":
                        g.DrawLine(ink, 2, 14, 14, 7);
                        g.DrawString("1", small, blueB, 5, 1);
                        break;
                    case "miShowNodeIds":
                        g.FillEllipse(blueB, 7.5f, 8, 6, 6);
                        g.DrawString("1", small, inkB, 3, 0);
                        break;
                    case "miShowMinMax":
                        g.FillPolygon(greenB, new[] { new PointF(4, 2), new PointF(7.5f, 8), new PointF(0.5f, 8) });
                        g.FillPolygon(redB, new[] { new PointF(12, 14), new PointF(15.5f, 8), new PointF(8.5f, 8) });
                        break;
                    case "miShowDimensions":
                        g.DrawLine(thin, 2, 8, 14, 8);
                        g.DrawLine(thin, 2, 4, 2, 12);
                        g.DrawLine(thin, 14, 4, 14, 12);
                        g.DrawLine(thin, 2, 8, 5, 6);
                        g.DrawLine(thin, 2, 8, 5, 10);
                        g.DrawLine(thin, 14, 8, 11, 6);
                        g.DrawLine(thin, 14, 8, 11, 10);
                        break;
                    case "miShowUniformLoads":
                    case "miLineLoad":
                        g.DrawLine(thin, 3, 3, 13, 3);
                        foreach (float x in new[] { 3.5f, 8f, 12.5f }) Arrow(g, thin, x, 3, x, 11, 2.5f);
                        g.DrawLine(ink, 2, 13, 14, 13);
                        break;
                    case "miShowNodalLoads":
                    case "miNodeLoad":
                        Arrow(g, red, 8, 1, 8, 10, 4);
                        g.FillEllipse(blueB, 5.5f, 10.5f, 5, 5);
                        break;
                    case "miShowDeflGroups":
                        using (var dash = new Pen(Color.Gray, 1f) { DashStyle = DashStyle.Dash })
                            g.DrawLine(dash, 1, 5, 15, 5);
                        g.DrawCurve(ink, new[] { new PointF(1, 5), new PointF(8, 12), new PointF(15, 5) });
                        break;
                    case "miShowBuckling":
                        g.DrawCurve(ink, new[] { new PointF(8, 1), new PointF(11, 4.5f), new PointF(8, 8), new PointF(5, 11.5f), new PointF(8, 15) });
                        break;
                    case "miMetric":
                        g.DrawString("m", large, inkB, 3, 1);
                        break;
                    case "miImperial":
                        g.DrawString("ft", small, inkB, 1, 3);
                        break;
                    case "miLoadCode":
                        Book(g, ink, paleB);
                        g.DrawLine(red, 8, 6, 8, 11);
                        break;
                    case "miDesignCode":
                        Book(g, ink, paleB);
                        g.DrawLines(green, new[] { new PointF(7.5f, 8.5f), new PointF(9, 10.5f), new PointF(12.5f, 5.5f) });
                        break;
                    case "miSections":
                        g.DrawLines(ink, new[] { new PointF(13, 2.5f), new PointF(3.5f, 2.5f), new PointF(3.5f, 13.5f), new PointF(13, 13.5f) });
                        g.DrawLine(blue, 6, 5, 6, 11);
                        break;
                    case "miMaterials":
                        using (var hatch = new HatchBrush(HatchStyle.ForwardDiagonal, InkColor, Color.White))
                            g.FillRectangle(hatch, 2, 3, 12, 10);
                        g.DrawRectangle(ink, 2, 3, 12, 10);
                        break;
                    case "miStatic":
                        g.FillPolygon(greenB, new[] { new PointF(4, 2), new PointF(13, 8), new PointF(4, 14) });
                        break;
                    case "miModal":
                        g.DrawCurve(blue, new[] { new PointF(1, 8), new PointF(4.5f, 3), new PointF(8, 8), new PointF(11.5f, 13), new PointF(15, 8) });
                        break;
                    case "miDesignCheck":
                        g.FillRectangle(Brushes.White, 3, 3, 10, 12);
                        g.DrawRectangle(ink, 3, 3, 10, 12);
                        g.FillRectangle(inkB, 6, 1, 4, 3);
                        g.DrawLines(green, new[] { new PointF(5.5f, 9.5f), new PointF(7.5f, 12), new PointF(11, 6.5f) });
                        break;
                    case "miConnections":
                        g.DrawLine(ink, 2, 14, 8, 8);
                        g.DrawLine(ink, 14, 14, 8, 8);
                        g.DrawLine(ink, 8, 1, 8, 8);
                        g.FillEllipse(orangeB, 5, 5, 6, 6);
                        g.DrawEllipse(ink, 5, 5, 6, 6);
                        break;
                    case "miExportImage":
                        g.DrawRectangle(ink, 1.5f, 2.5f, 13, 11);
                        g.DrawLines(blue, new[] { new PointF(2, 13), new PointF(6, 7.5f), new PointF(9, 11), new PointF(11, 9), new PointF(14, 13) });
                        g.FillEllipse(orangeB, 9.5f, 3.5f, 3, 3);
                        break;
                    case "miExportReport":
                        Page(g, ink);
                        g.DrawLine(thin, 5, 7, 11, 7);
                        g.FillRectangle(redB, 4, 10, 8, 3.5f);
                        break;
                    default:
                        g.DrawEllipse(ink, 3, 3, 10, 10);
                        break;
                }
            }
        }
    }
}

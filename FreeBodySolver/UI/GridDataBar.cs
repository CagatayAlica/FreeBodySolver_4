using System;
using System.Drawing;
using System.Windows.Forms;

namespace FreeBodySolver.UI
{
    // Excel-style data bar + colour scale for a numeric grid column. Each cell's Tag must hold its double value.
    // The scale is relative to the values in the column: lightest = short green bar, heaviest = full red bar.
    internal static class GridDataBar
    {
        public static void Apply(DataGridView grid, string columnName)
        {
            double min = double.MaxValue, max = double.MinValue;
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (!(r.Cells[columnName].Tag is double)) continue;
                double v = (double)r.Cells[columnName].Tag;
                if (v < min) min = v;
                if (v > max) max = v;
            }
            if (min > max) return;
            int colIndex = grid.Columns[columnName].Index;

            grid.CellPainting += (s, e) =>
            {
                if (e.ColumnIndex != colIndex || e.RowIndex < 0 || !(grid.Rows[e.RowIndex].Cells[colIndex].Tag is double)) return;
                double v = (double)grid.Rows[e.RowIndex].Cells[colIndex].Tag;
                double t = max > min ? (v - min) / (max - min) : 0.0;

                e.PaintBackground(e.ClipBounds, true);
                var rc = e.CellBounds;
                var bar = new Rectangle(rc.X + 2, rc.Y + 3, (int)Math.Round((rc.Width - 4) * (0.08 + 0.92 * t)), rc.Height - 7);
                if (bar.Width > 0 && bar.Height > 0)
                    using (var br = new SolidBrush(Scale(t)))
                        e.Graphics.FillRectangle(br, bar);
                e.PaintContent(e.ClipBounds);
                e.Handled = true;
            };
        }

        // Green (0) -> yellow (0.5) -> red (1), pastel so the text stays readable.
        static Color Scale(double t)
        {
            Color a = Color.FromArgb(120, 200, 130), m = Color.FromArgb(255, 220, 110), b = Color.FromArgb(240, 120, 110);
            return t < 0.5 ? Lerp(a, m, t * 2) : Lerp(m, b, (t - 0.5) * 2);
        }

        static Color Lerp(Color c1, Color c2, double f)
        {
            return Color.FromArgb(
                (int)(c1.R + (c2.R - c1.R) * f),
                (int)(c1.G + (c2.G - c1.G) * f),
                (int)(c1.B + (c2.B - c1.B) * f));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Models;
using FreeBodySolver.Solver;

namespace FreeBodySolver.UI
{
    public class ModalForm : Form
    {
        private readonly ModalResult res;
        private readonly List<FreeBodySolver.Core.VibrationSensor> sensorList;
        private readonly List<WalkSimForm.WalkPath> walkPaths;
        private readonly Dictionary<int, PointF> nodes;
        private readonly List<Line> lines;
        private readonly Dictionary<int, SupportCondition> supports;
        private readonly DataGridView grid = new DataGridView();
        private readonly Panel canvas = new DoubleBufferedPanel();
        private readonly Label lblInfo = new Label();
        private readonly Button btnAnim = new Button();
        private readonly NumericUpDown numScale = new NumericUpDown();
        private readonly CheckBox chkUndeformed = new CheckBox();
        private readonly Timer timer = new Timer();
        private int mode = 0;
        private double phase = 0;
        private bool animating = false;

        private void ShowParticipation()
        {
            var f = new Form { Text = "Modal Participation Ratios", Size = new Size(640, 480), StartPosition = FormStartPosition.CenterParent };
            var g = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
            g.Columns.Add("m", "Mod"); g.Columns.Add("t", "Periyot T (s)");
            g.Columns.Add("x", "UX"); g.Columns.Add("y", "UY"); g.Columns.Add("sx", "Sum UX"); g.Columns.Add("sy", "Sum UY");
            for (int i = 0; i < res.ModeCount; i++)
                g.Rows.Add(i + 1, res.Period[i].ToString("0.0000"), res.PartX[i].ToString("0.0000"), res.PartY[i].ToString("0.0000"), res.SumX[i].ToString("0.0000"), res.SumY[i].ToString("0.0000"));
            f.Controls.Add(g);
            f.Show(this);
        }

        private class DoubleBufferedPanel : Panel { public DoubleBufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; } }

        public ModalForm(ModalResult result, Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports, List<FreeBodySolver.Core.VibrationSensor> sensors = null, List<WalkSimForm.WalkPath> walkPaths = null)
        {
            this.sensorList = sensors ?? new List<FreeBodySolver.Core.VibrationSensor>();
            this.walkPaths = walkPaths ?? new List<WalkSimForm.WalkPath>();
            res = result; this.nodes = nodes; this.lines = lines; this.supports = supports;
            Text = "Modal Analiz Sonuçları";
            Size = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterParent;

            var left = new Panel { Dock = DockStyle.Left, Width = 520 };
            grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.Columns.Add("c0", "Mod");
            grid.Columns.Add("c1", "Periyot T (s)");
            grid.Columns.Add("c2", "Frekans f (Hz)");
            grid.Columns.Add("c3", "ω (rad/s)");
            grid.Columns.Add("c4", "UX %");
            grid.Columns.Add("c5", "UY %");
            grid.Columns.Add("c6", "ΣUX %");
            grid.Columns.Add("c7", "ΣUY %");
            for (int i = 0; i < res.ModeCount; i++)
                grid.Rows.Add(i + 1, res.Period[i].ToString("0.0000"), res.Frequency[i].ToString("0.0000"), res.Omega[i].ToString("0.0000"),
                    (res.PartX[i] * 100).ToString("0.00"), (res.PartY[i] * 100).ToString("0.00"), (res.SumX[i] * 100).ToString("0.00"), (res.SumY[i] * 100).ToString("0.00"));
            grid.SelectionChanged += (s, e) => { if (grid.CurrentRow != null) { mode = grid.CurrentRow.Index; UpdateInfo(); canvas.Invalidate(); } };
            left.Controls.Add(grid);

            var bar = new Panel { Dock = DockStyle.Top, Height = 36 };
            btnAnim.Text = "Animasyon Başlat"; btnAnim.Location = new Point(6, 5); btnAnim.Size = new Size(120, 26);
            btnAnim.Click += (s, e) => ToggleAnim();
            var lblS = new Label { Text = "Ölçek:", Location = new Point(138, 10), AutoSize = true };
            numScale.Location = new Point(185, 7); numScale.Width = 60; numScale.Minimum = 1; numScale.Maximum = 1000; numScale.Value = 100; numScale.Increment = 10;
            numScale.ValueChanged += (s, e) => canvas.Invalidate();
            chkUndeformed.Text = "Orijinal şekil"; chkUndeformed.Checked = true; chkUndeformed.Location = new Point(255, 8); chkUndeformed.AutoSize = true;
            chkUndeformed.CheckedChanged += (s, e) => canvas.Invalidate();
            var btnPart = new Button { Text = "Participation Ratios", Location = new Point(360, 5), Size = new Size(130, 26) };
            btnPart.Click += (s, e) => ShowParticipation();
            bar.Controls.AddRange(new Control[] { btnAnim, lblS, numScale, chkUndeformed, btnPart });
            var btnWalk = new Button { Text = "Yürüyüş Simülasyonu", Location = new Point(500, 5), Size = new Size(140, 26) };
            btnWalk.Click += (s, e) => new WalkSimForm(res, nodes, lines, supports, sensorList, walkPaths).Show(this);
            bar.Controls.Add(btnWalk);

            lblInfo.Dock = DockStyle.Bottom; lblInfo.Height = 24; lblInfo.TextAlign = ContentAlignment.MiddleLeft;

            canvas.Dock = DockStyle.Fill; canvas.BackColor = Color.White;
            canvas.Paint += Canvas_Paint;

            Controls.Add(canvas);
            Controls.Add(lblInfo);
            Controls.Add(bar);
            Controls.Add(left);
            canvas.BringToFront();

            timer.Interval = 30;
            timer.Tick += (s, e) => { phase += 0.12; if (phase > Math.PI * 2) phase -= Math.PI * 2; canvas.Invalidate(); };
            FormClosed += (s, e) => timer.Stop();
            if (grid.Rows.Count > 0) grid.Rows[0].Selected = true;
            UpdateInfo();
        }

        private void ToggleAnim()
        {
            animating = !animating;
            if (animating) { timer.Start(); btnAnim.Text = "Animasyonu Durdur"; }
            else { timer.Stop(); phase = 0; btnAnim.Text = "Animasyon Başlat"; canvas.Invalidate(); }
        }

        private void UpdateInfo()
        {
            if (res.ModeCount == 0) return;
            lblInfo.Text = $"  Mod {mode + 1}:  T = {res.Period[mode]:0.0000} s   f = {res.Frequency[mode]:0.0000} Hz   ω = {res.Omega[mode]:0.000} rad/s   Toplam kütle = {res.TotalMass:0.###}";
        }

        private void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (nodes.Count == 0 || res.ModeCount == 0) return;
            float minX = nodes.Values.Min(p => p.X), maxX = nodes.Values.Max(p => p.X), minY = nodes.Values.Min(p => p.Y), maxY = nodes.Values.Max(p => p.Y);
            float w = Math.Max(maxX - minX, 1e-6f), h = Math.Max(maxY - minY, 1e-6f);
            float margin = 50f;
            float sc = Math.Min((canvas.Width - 2 * margin) / w, (canvas.Height - 2 * margin) / h);
            if (sc <= 0) return;
            float ox = margin + (canvas.Width - 2 * margin - w * sc) / 2f, oy = margin + (canvas.Height - 2 * margin - h * sc) / 2f;
            Func<double, double, PointF> toPix = (x, y) => new PointF(ox + (float)(x - minX) * sc, canvas.Height - oy - (float)(y - minY) * sc);

            double amp = 0.1 * Math.Max(w, h) * (double)numScale.Value / 100.0 * (animating ? Math.Sin(phase) : 1.0);
            double[] sh = res.Shapes[mode];

            if (chkUndeformed.Checked)
            {
                using (var pen = new Pen(Color.LightGray, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                    foreach (var ln in lines) g.DrawLine(pen, toPix(nodes[ln.A].X, nodes[ln.A].Y), toPix(nodes[ln.B].X, nodes[ln.B].Y));
            }

            using (var pen = new Pen(Color.Red, 2.2f))
            {
                foreach (var ln in lines)
                {
                    var p1 = nodes[ln.A]; var p2 = nodes[ln.B];
                    double dx = p2.X - p1.X, dy = p2.Y - p1.Y, L = Math.Sqrt(dx * dx + dy * dy);
                    if (L < 1e-9) continue;
                    double c = dx / L, s = dy / L;
                    int ia = res.NodeMap[ln.A] * 3, ib = res.NodeMap[ln.B] * 3;
                    double ux1 = sh[ia] * amp, uy1 = sh[ia + 1] * amp, th1 = sh[ia + 2] * amp;
                    double ux2 = sh[ib] * amp, uy2 = sh[ib + 1] * amp, th2 = sh[ib + 2] * amp;
                    double u1 = c * ux1 + s * uy1, v1 = -s * ux1 + c * uy1;
                    double u2 = c * ux2 + s * uy2, v2 = -s * ux2 + c * uy2;
                    int n = 24; var pts = new PointF[n + 1];
                    for (int k = 0; k <= n; k++)
                    {
                        double xi = (double)k / n;
                        double N1 = 1 - 3 * xi * xi + 2 * xi * xi * xi, N2 = L * (xi - 2 * xi * xi + xi * xi * xi);
                        double N3 = 3 * xi * xi - 2 * xi * xi * xi, N4 = L * (-xi * xi + xi * xi * xi);
                        double v = N1 * v1 + N2 * th1 + N3 * v2 + N4 * th2;
                        double u = (1 - xi) * u1 + xi * u2;
                        double lx = xi * L + u;
                        pts[k] = toPix(p1.X + c * lx - s * v, p1.Y + s * lx + c * v);
                    }
                    g.DrawLines(pen, pts);
                }
            }

            foreach (var kv in nodes)
            {
                int i = res.NodeMap[kv.Key] * 3;
                var p = toPix(kv.Value.X + sh[i] * amp, kv.Value.Y + sh[i + 1] * amp);
                g.FillEllipse(Brushes.DarkRed, p.X - 3, p.Y - 3, 6, 6);
            }
            foreach (var kv in supports)
            {
                if (!nodes.ContainsKey(kv.Key)) continue;
                var scn = kv.Value;
                if (scn == null || !(scn.Tx || scn.Ty || scn.Rz || scn.Tz || scn.Rx || scn.Ry)) continue;
                var p = toPix(nodes[kv.Key].X, nodes[kv.Key].Y);
                g.FillPolygon(Brushes.SteelBlue, new[] { new PointF(p.X, p.Y), new PointF(p.X - 8, p.Y + 14), new PointF(p.X + 8, p.Y + 14) });
            }
            g.DrawString($"Mod {mode + 1}   T = {res.Period[mode]:0.0000} s   f = {res.Frequency[mode]:0.0000} Hz", Font, Brushes.Black, 8, 8);
        }
    }
}

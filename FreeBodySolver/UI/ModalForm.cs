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

        private void ShowDetails()
        {
            bool imp = FemSolver.IsImperial;
            string mu = imp ? "kip·s²/ft" : "kN·s²/m (ton)";
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("MODAL ANALYSIS DETAILS");
            sb.AppendLine("==========================================");
            sb.AppendLine($"Total DOF: {res.DofTotal}  |  Mass (dynamic): {res.DofMass}  |  Static (condensed): {res.DofStatic}  |  Restrained: {res.DofFixed}");
            sb.AppendLine($"Free mass  Σmx = {res.TotalMass:0.#####} {mu}   Σmy = {res.TotalMassY:0.#####} {mu}  (excluding mass at restrained DOFs)");
            sb.AppendLine();
            sb.AppendLine("HOW THE MODAL PARTICIPATION MASS RATIO IS CALCULATED");
            sb.AppendLine("------------------------------------------------------------------");
            sb.AppendLine("1) K and the diagonal M matrices are assembled. M: member mass (self-weight/g, half to each end) + 'Add To Mass' loads/g.");
            sb.AppendLine("   Only the X and Y translational DOFs carry mass; the rotational (Rz) DOF has no mass.");
            sb.AppendLine("2) Restrained DOFs are removed. Massless DOFs (Rz etc.) are condensed with Guyan reduction: Kred = Kaa - Kab·Kbb⁻¹·Kba.");
            sb.AppendLine("3) Converted to standard form: A = M⁻½·Kred·M⁻½; eigenvalues (ω²) and eigenvectors V are found with the Jacobi method.");
            sb.AppendLine("4) Mode shape φ = M⁻½·V, so that φᵀ·M·φ = 1 (mass-normalized).");
            sb.AppendLine("5) Modal participation factor (Γ):");
            sb.AppendLine("      Γx = Σ φ_i · m_i   (X DOFs only)");
            sb.AppendLine("      Γy = Σ φ_i · m_i   (Y DOFs only)");
            sb.AppendLine("6) Effective modal mass and ratio:");
            sb.AppendLine("      M_eff,x = Γx²          UX = Γx² / Σmx");
            sb.AppendLine("      M_eff,y = Γy²          UY = Γy² / Σmy");
            sb.AppendLine("7) Cumulative sum: ΣUX = UX₁+UX₂+...  (approaches 100% when all modes are included).");
            sb.AppendLine();
            sb.AppendLine("NOTES");
            sb.AppendLine("- Σmx/Σmy include only the mass of free (unrestrained) DOFs; mass at supports is not in the denominator.");
            sb.AppendLine("- The number of computed modes is limited (maxModes); missing modes lower the Σ values.");
            sb.AppendLine("- Σ >= 90% is generally accepted (e.g. ASCE 7 / Eurocode 8 criterion).");
            sb.AppendLine();
            sb.AppendLine("RESULTS BY MODE");
            sb.AppendLine("Mod |   ω (rad/s) |    f (Hz) |    T (s) |        Γx |        Γy |  Meff,x (" + mu + ") | UX %  | ΣUX % |  Meff,y | UY %  | ΣUY %");
            for (int i = 0; i < res.ModeCount; i++)
            {
                double gxm = res.GammaX != null ? res.GammaX[i] : 0, gym = res.GammaY != null ? res.GammaY[i] : 0;
                sb.AppendLine($"{i + 1,3} | {res.Omega[i],10:0.0000} | {res.Frequency[i],9:0.0000} | {res.Period[i],8:0.0000} | {gxm,9:0.0000} | {gym,9:0.0000} | {gxm * gxm,12:0.00000} | {res.PartX[i] * 100,5:0.00} | {res.SumX[i] * 100,6:0.00} | {gym * gym,8:0.00000} | {res.PartY[i] * 100,5:0.00} | {res.SumY[i] * 100,6:0.00}");
            }
            int n = res.ModeCount;
            if (n > 0)
            {
                sb.AppendLine();
                sb.AppendLine($"Cumulative at last mode: ΣUX = {res.SumX[n - 1] * 100:0.00}%, ΣUY = {res.SumY[n - 1] * 100:0.00}%");
                sb.AppendLine($"Dominant X mode: {Array.IndexOf(res.PartX, res.PartX.Max()) + 1} (UX = {res.PartX.Max() * 100:0.00}%)   Dominant Y mode: {Array.IndexOf(res.PartY, res.PartY.Max()) + 1} (UY = {res.PartY.Max() * 100:0.00}%)");
            }
            var f = new Form { Text = "Modal Analysis Details", Size = new Size(1000, 640), StartPosition = FormStartPosition.CenterParent };
            var tb = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Font = new Font("Consolas", 9f), Text = sb.ToString(), BackColor = Color.White };
            f.Controls.Add(tb);
            f.Show(this);
            tb.Select(0, 0);
        }

        private class DoubleBufferedPanel : Panel { public DoubleBufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; } }

        public ModalForm(ModalResult result, Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports, List<FreeBodySolver.Core.VibrationSensor> sensors = null, List<WalkSimForm.WalkPath> walkPaths = null)
        {
            this.sensorList = sensors ?? new List<FreeBodySolver.Core.VibrationSensor>();
            this.walkPaths = walkPaths ?? new List<WalkSimForm.WalkPath>();
            res = result; this.nodes = nodes; this.lines = lines; this.supports = supports;
            Text = "Modal Analysis Results";
            Size = new Size(1250, 700);
            MinimumSize = new Size(1200, 500);
            StartPosition = FormStartPosition.CenterParent;

            var left = new Panel { Dock = DockStyle.Left, Width = 520 };
            grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.Columns.Add("c0", "Mode");
            grid.Columns.Add("c1", "Period T (s)");
            grid.Columns.Add("c2", "Frequency f (Hz)");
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
            btnAnim.Text = "Start Animation"; btnAnim.Location = new Point(6, 5); btnAnim.Size = new Size(120, 26);
            btnAnim.Click += (s, e) => ToggleAnim();
            var lblS = new Label { Text = "Scale:", Location = new Point(138, 10), AutoSize = true };
            numScale.Location = new Point(185, 7); numScale.Width = 60; numScale.Minimum = 1; numScale.Maximum = 1000; numScale.Value = 100; numScale.Increment = 10;
            numScale.ValueChanged += (s, e) => canvas.Invalidate();
            chkUndeformed.Text = "Original shape"; chkUndeformed.Checked = true; chkUndeformed.Location = new Point(255, 8); chkUndeformed.AutoSize = true;
            chkUndeformed.CheckedChanged += (s, e) => canvas.Invalidate();
            bar.Controls.AddRange(new Control[] { btnAnim, lblS, numScale, chkUndeformed });
            var btnDet = new Button { Text = "Details", Location = new Point(360, 5), Size = new Size(90, 26) };
            btnDet.Click += (s, e) => ShowDetails();
            bar.Controls.Add(btnDet);
            var btnWalk = new Button { Text = "Walking Simulation", Location = new Point(460, 5), Size = new Size(140, 26) };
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
            if (animating) { timer.Start(); btnAnim.Text = "Stop Animation"; }
            else { timer.Stop(); phase = 0; btnAnim.Text = "Start Animation"; canvas.Invalidate(); }
        }

        private void UpdateInfo()
        {
            if (res.ModeCount == 0) return;
            lblInfo.Text = $"  Mode {mode + 1}:  T = {res.Period[mode]:0.0000} s   f = {res.Frequency[mode]:0.0000} Hz   ω = {res.Omega[mode]:0.000} rad/s   Free mass = {res.TotalMass:0.###}";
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
            g.DrawString($"Mode {mode + 1}   T = {res.Period[mode]:0.0000} s   f = {res.Frequency[mode]:0.0000} Hz", Font, Brushes.Black, 8, 8);
        }
    }
}

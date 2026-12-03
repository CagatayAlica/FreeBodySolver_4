using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Core;
using FreeBodySolver.Models;
using FreeBodySolver.Solver;

namespace FreeBodySolver.UI
{
    public class WalkSimForm : Form
    {
        private class BufPanel : Panel { public BufPanel() { DoubleBuffered = true; ResizeRedraw = true; } }

        private readonly ModalResult res;
        private readonly Dictionary<int, PointF> nodes;
        private readonly List<Line> lines;
        private readonly bool imp = FemSolver.IsImperial;

        private readonly NumericUpDown numWeight = new NumericUpDown();
        private readonly NumericUpDown numFs = new NumericUpDown();
        private readonly NumericUpDown numSpeed = new NumericUpDown();
        private readonly NumericUpDown numDamp = new NumericUpDown();
        private readonly NumericUpDown numScale = new NumericUpDown();
        private readonly Button btnRun = new Button();
        private readonly Button btnPlay = new Button();
        private readonly CheckBox chkLoop = new CheckBox();
        private readonly Label lblInfo = new Label();
        private readonly Label lblWarn = new Label();
        private readonly Panel canvas = new BufPanel();
        private readonly Panel plotAcc = new BufPanel();
        private readonly Panel plotDisp = new BufPanel();
        private readonly Timer timer = new Timer();

        private List<VibrationSensor> sensors = new List<VibrationSensor>();
        private readonly List<VibrationSensor> sourceSensors;
        private double[][] acc, disp, qs, loadHist;
        private readonly Panel plotLoad = new BufPanel();
        private double dt = 0.005, T, tNow, tWalk, xStart, xEnd;
        private int nSteps;
        private List<int> pathIds = new List<int>();
        private double[] pathX;
        private string accUnit, dispUnit;
        private static readonly Color[] Colors = { Color.Red, Color.Blue, Color.Green, Color.DarkOrange, Color.Purple, Color.Teal, Color.Brown, Color.Magenta };

        private readonly Dictionary<int, SupportCondition> supports;

        public WalkSimForm(ModalResult result, Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports = null, List<VibrationSensor> modelSensors = null)
        {
            sourceSensors = modelSensors ?? new List<VibrationSensor>();
            res = result; this.nodes = nodes; this.lines = lines; this.supports = supports ?? new Dictionary<int, SupportCondition>();
            Text = "Yürüyüş Simülasyonu (Konfor)";
            Size = new Size(1250, 760);
            StartPosition = FormStartPosition.CenterParent;
            accUnit = imp ? "ft/s²" : "m/s²";
            dispUnit = imp ? "in" : "mm";

            var bar = new Panel { Dock = DockStyle.Top, Height = 40 };
            int x = 6;
            Action<string, NumericUpDown, decimal, decimal, decimal, decimal, int, int> add = (txt, num, min, max, val, inc, dec, w) =>
            {
                var l = new Label { Text = txt, Location = new Point(x, 12), AutoSize = true };
                bar.Controls.Add(l);
                x += l.PreferredWidth + 4;
                num.Minimum = min; num.Maximum = max; num.DecimalPlaces = dec; num.Increment = inc; num.Value = val;
                num.Location = new Point(x, 9); num.Width = w;
                bar.Controls.Add(num);
                x += w + 10;
            };
            add(imp ? "Ağırlık (lb):" : "Ağırlık (kg):", numWeight, 1, 5000, imp ? 165 : 75, 5, 0, 60);
            add("Adım frek. (Hz):", numFs, 0.5m, 4m, 2.0m, 0.1m, 2, 55);
            add(imp ? "Hız (ft/s):" : "Hız (m/s):", numSpeed, 0.1m, 20m, imp ? 4.3m : 1.3m, 0.1m, 2, 55);
            add("Sönüm (%):", numDamp, 0.1m, 20m, 1.0m, 0.1m, 1, 50);
            add("Ölçek:", numScale, 1, 100000, 500, 100, 0, 65);
            btnRun.Text = "Hesapla ve Oynat"; btnRun.Location = new Point(x, 7); btnRun.Size = new Size(120, 26);
            btnRun.Click += (s, e) => RunSimulation();
            btnPlay.Text = "Durdur"; btnPlay.Location = new Point(x + 126, 7); btnPlay.Size = new Size(80, 26); btnPlay.Enabled = false;
            btnPlay.Click += (s, e) => TogglePlay();
            chkLoop.Text = "Sürekli döngü"; chkLoop.AutoSize = true; chkLoop.Location = new Point(x + 214, 10);
            bar.Controls.AddRange(new Control[] { btnRun, btnPlay, chkLoop });

            lblInfo.Dock = DockStyle.Bottom; lblInfo.Height = 70; lblInfo.TextAlign = ContentAlignment.MiddleLeft;

            canvas.Dock = DockStyle.Left; canvas.Width = 520; canvas.BackColor = Color.White;
            canvas.Paint += Canvas_Paint;

            var right = new Panel { Dock = DockStyle.Fill };
            plotAcc.Dock = DockStyle.Top; plotAcc.Height = 300; plotAcc.BackColor = Color.White;
            plotDisp.Dock = DockStyle.Fill; plotDisp.BackColor = Color.White;
            plotAcc.Paint += (s, e) => DrawPlot(e.Graphics, plotAcc.ClientRectangle, "İvme", acc, accUnit, (imp ? 32.174 : 9.80665) * 0.005);
            plotDisp.Paint += (s, e) => DrawPlot(e.Graphics, plotDisp.ClientRectangle, "Deplasman", disp, dispUnit, 0.0);
            plotLoad.Dock = DockStyle.Bottom; plotLoad.Height = 200; plotLoad.BackColor = Color.White;
            plotLoad.Paint += (s, e) => DrawPlot(e.Graphics, plotLoad.ClientRectangle, "Yük", loadHist, imp ? "kip" : "kN", 0.0, new[] { "Yük" });
            right.Controls.Add(plotDisp);
            right.Controls.Add(plotLoad);
            right.Controls.Add(plotAcc);

            Controls.Add(right);
            Controls.Add(canvas);
            lblWarn.Dock = DockStyle.Bottom; lblWarn.Height = 26; lblWarn.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(lblWarn);
            Controls.Add(lblInfo);
            Controls.Add(bar);
            right.BringToFront();

            timer.Interval = 30;
            timer.Tick += (s, e) =>
            {
                tNow += 0.03;
                if (chkLoop.Checked) { if (tNow >= T) tNow = 0; }
                else if (tNow >= tWalk) { tNow = tWalk; timer.Stop(); btnPlay.Text = "Tekrar"; }
                Redraw();
            };
            FormClosed += (s, e) => timer.Stop();
        }

        private void TogglePlay()
        {
            if (acc == null) return;
            if (timer.Enabled) { timer.Stop(); btnPlay.Text = "Devam"; }
            else { if (tNow >= tWalk) tNow = 0; timer.Start(); btnPlay.Text = "Durdur"; }
        }

        private void Redraw() { canvas.Invalidate(); plotAcc.Invalidate(); plotDisp.Invalidate(); plotLoad.Invalidate(); }

        private bool BuildPath()
        {
            pathIds.Clear();
            if (nodes.Count < 2) return false;
            float minX = nodes.Values.Min(p => p.X), maxX = nodes.Values.Max(p => p.X), maxY = nodes.Values.Max(p => p.Y), minY = nodes.Values.Min(p => p.Y);
            double tol = 1e-4 * Math.Max(Math.Max(maxX - minX, maxY - minY), 1e-6) + 1e-9;
            pathIds = nodes.Where(kv => Math.Abs(kv.Value.Y - maxY) <= tol && res.NodeMap.ContainsKey(kv.Key)).OrderBy(kv => kv.Value.X).Select(kv => kv.Key).ToList();
            if (pathIds.Count < 2) return false;
            pathX = pathIds.Select(id => (double)nodes[id].X).ToArray();
            xStart = pathX[0]; xEnd = pathX[pathX.Length - 1];
            return xEnd - xStart > 1e-9;
        }

        private void RunSimulation()
        {
            timer.Stop();
            if (!BuildPath()) { MessageBox.Show("En üst seviyede en az iki node bulunamadı.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            sensors = sourceSensors.Where(vs => nodes.ContainsKey(vs.NodeId) && res.NodeMap.ContainsKey(vs.NodeId)).ToList();
            if (sensors.Count == 0)
            {
                int mid = pathIds[pathIds.Count / 2];
                sensors.Add(new VibrationSensor { Name = "VS (otomatik)", NodeId = mid, Direction = "Y" });
            }

            double W = (double)numWeight.Value / 1000.0;
            if (!imp) W *= 9.80665;
            double fs = (double)numFs.Value, v = (double)numSpeed.Value, zeta = (double)numDamp.Value / 100.0;
            double len = xEnd - xStart;
            tWalk = len / v;
            T = tWalk + 3.0;
            int nm = res.ModeCount;
            nSteps = (int)Math.Ceiling(T / dt) + 1;

            double[] w = res.Omega;
            qs = new double[nSteps][];
            double[][] qa = new double[nSteps][];
            double[] q = new double[nm], vel = new double[nm], a = new double[nm];
            double beta = 0.25, gamma = 0.5;

            for (int n = 0; n < nSteps; n++)
            {
                double t = n * dt;
                double[] p = Force(t, W, fs, v, nm);
                if (n == 0)
                {
                    for (int m = 0; m < nm; m++) a[m] = p[m];
                }
                else
                {
                    for (int m = 0; m < nm; m++)
                    {
                        double c = 2 * zeta * w[m], k = w[m] * w[m];
                        double kh = k + gamma / (beta * dt) * c + 1.0 / (beta * dt * dt);
                        double ph = p[m] + (1.0 / (beta * dt * dt) + gamma * c / (beta * dt)) * q[m]
                            + (1.0 / (beta * dt) + (gamma / beta - 1) * c) * vel[m]
                            + ((1.0 / (2 * beta) - 1) + dt * c * (gamma / (2 * beta) - 1)) * a[m];
                        double qn = ph / kh;
                        double an = (qn - q[m]) / (beta * dt * dt) - vel[m] / (beta * dt) - (1.0 / (2 * beta) - 1) * a[m];
                        double vn = vel[m] + dt * ((1 - gamma) * a[m] + gamma * an);
                        q[m] = qn; vel[m] = vn; a[m] = an;
                    }
                }
                qs[n] = (double[])q.Clone();
                qa[n] = (double[])a.Clone();
            }

            loadHist = new double[1][];
            loadHist[0] = new double[nSteps];
            for (int n = 0; n < nSteps; n++) loadHist[0][n] = LoadMag(n * dt, W, fs);

            double dispF = imp ? 12.0 : 1000.0;
            acc = new double[sensors.Count][]; disp = new double[sensors.Count][];
            for (int i = 0; i < sensors.Count; i++)
            {
                int dof = res.NodeMap[sensors[i].NodeId] * 3 + (sensors[i].Direction == "X" ? 0 : 1);
                acc[i] = new double[nSteps]; disp[i] = new double[nSteps];
                for (int n = 0; n < nSteps; n++)
                {
                    double sa = 0, sd = 0;
                    for (int m = 0; m < nm; m++) { double ph = res.Shapes[m][dof] * res.ShapeScale[m]; sa += ph * qa[n][m]; sd += ph * qs[n][m]; }
                    acc[i][n] = sa; disp[i][n] = sd * dispF;
                }
            }

            var sb = new System.Text.StringBuilder("  ");
            double gAcc = imp ? 32.174 : 9.80665, limitPct = 0.5, worstPct = 0; string worstName = "";
            for (int i = 0; i < sensors.Count; i++)
            {
                double pk = acc[i].Max(z => Math.Abs(z));
                double pct = pk / gAcc * 100.0;
                if (pct >= worstPct) { worstPct = pct; worstName = sensors[i].Name; }
                double rms = Math.Sqrt(acc[i].Sum(z => z * z) / nSteps);
                double pd = disp[i].Max(z => Math.Abs(z));
                sb.Append($"{sensors[i].Name} (N{sensors[i].NodeId},{sensors[i].Direction}): a_max={pk:0.0000} {accUnit} ({pct:0.000}%g), a_rms={rms:0.0000}, u_max={pd:0.000} {dispUnit}     ");
            }
            string accCheck = worstPct <= limitPct
                ? $"  Konfor (pik ivme): UYGUN - maks. {worstPct:0.000}%g <= {limitPct:0.0}%g ({worstName})"
                : $"  Konfor (pik ivme): AŞILDI - maks. {worstPct:0.000}%g > {limitPct:0.0}%g ({worstName}) [Konut/Ofis, AISC DG11 / SCI P354 / ISO 10137]";
            lblInfo.Text = ModeInfoText(fs) + Environment.NewLine + accCheck + Environment.NewLine + sb.ToString();

            tNow = 0;
            btnPlay.Enabled = true; btnPlay.Text = "Durdur";
            timer.Start();
            Redraw();
        }

        private string ModeInfoText(double fs)
        {
            if (res.ModeCount == 0) return "";
            var sbi = new System.Text.StringBuilder($"  Mod 1: T = {res.Period[0]:0.0000} s, f = {res.Frequency[0]:0.0000} Hz");
            var hits = new List<string>();
            for (int h = 1; h <= 3; h++)
            {
                double fh = h * fs;
                for (int m = 0; m < res.ModeCount; m++)
                {
                    double fn = res.Frequency[m];
                    if (fn > 0 && Math.Abs(fh - fn) / fn <= 0.10)
                        hits.Add($"{h}. harmonik ({fh:0.00} Hz) ~ Mod {m + 1} ({fn:0.00} Hz)");
                }
            }
            if (hits.Count > 0)
            {
                lblWarn.Font = new Font(Font, FontStyle.Bold);
                lblWarn.ForeColor = Color.Red;
                lblWarn.Text = "  \u26A0 REZONANS UYARISI: " + string.Join("; ", hits);
            }
            else
            {
                lblWarn.Font = new Font(Font, FontStyle.Regular);
                lblWarn.ForeColor = Color.Black;
                lblWarn.Text = "  Rezonans riski: yok (adım harmonikleri doğal frekanslardan %10'dan fazla uzak)";
            }
            return sbi.ToString();
        }

        private double LoadMag(double t, double W, double fs)
        {
            if (t < 0 || t >= tWalk) return 0;
            double F = W * (1 + 0.4 * Math.Sin(2 * Math.PI * fs * t) + 0.1 * Math.Sin(4 * Math.PI * fs * t - Math.PI / 2) + 0.1 * Math.Sin(6 * Math.PI * fs * t - Math.PI / 2));
            double ramp = 1.0 / fs, edge = tWalk - t;
            if (edge < ramp) F *= 0.5 * (1 - Math.Cos(Math.PI * edge / ramp));
            return F;
        }

        private double[] Force(double t, double W, double fs, double speed, int nm)
        {
            double[] p = new double[nm];
            if (t < 0) return p;
            if (t >= tWalk) return p;
            double F = LoadMag(t, W, fs);
            double x = Math.Min(xEnd, xStart + speed * t);
            int seg; double r;
            Locate(x, out seg, out r);
            int da = res.NodeMap[pathIds[seg]] * 3 + 1, db = res.NodeMap[pathIds[seg + 1]] * 3 + 1;
            for (int m = 0; m < nm; m++) p[m] = -F * res.ShapeScale[m] * ((1 - r) * res.Shapes[m][da] + r * res.Shapes[m][db]);
            return p;
        }

        private void Locate(double x, out int seg, out double r)
        {
            seg = 0;
            for (int i = 0; i < pathX.Length - 1; i++) { seg = i; if (x <= pathX[i + 1]) break; }
            double d = pathX[seg + 1] - pathX[seg];
            r = d > 1e-12 ? Math.Min(1, Math.Max(0, (x - pathX[seg]) / d)) : 0;
        }

        private void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (nodes.Count == 0) return;
            float minX = nodes.Values.Min(p => p.X), maxX = nodes.Values.Max(p => p.X), minY = nodes.Values.Min(p => p.Y), maxY = nodes.Values.Max(p => p.Y);
            float w = Math.Max(maxX - minX, 1e-6f), h = Math.Max(maxY - minY, 1e-6f);
            float margin = 40f;
            float sc = Math.Min((canvas.Width - 2 * margin) / w, (canvas.Height - 2 * margin) / h);
            if (sc <= 0) return;
            float ox = margin + (canvas.Width - 2 * margin - w * sc) / 2f, oy = margin + (canvas.Height - 2 * margin - h * sc) / 2f;
            Func<double, double, PointF> toPix = (px, py) => new PointF(ox + (float)(px - minX) * sc, canvas.Height - oy - (float)(py - minY) * sc);

            int fr = qs == null ? -1 : Math.Min(nSteps - 1, (int)(tNow / dt));
            double mag = (double)numScale.Value;
            Func<int, PointF> def = id =>
            {
                var p = nodes[id];
                if (fr < 0) return toPix(p.X, p.Y);
                int b = res.NodeMap[id] * 3; double ux = 0, uy = 0;
                for (int m = 0; m < res.ModeCount; m++) { ux += res.Shapes[m][b] * res.ShapeScale[m] * qs[fr][m]; uy += res.Shapes[m][b + 1] * res.ShapeScale[m] * qs[fr][m]; }
                return toPix(p.X + ux * mag, p.Y + uy * mag);
            };

            using (var pen = new Pen(Color.LightGray, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                foreach (var ln in lines) g.DrawLine(pen, toPix(nodes[ln.A].X, nodes[ln.A].Y), toPix(nodes[ln.B].X, nodes[ln.B].Y));
            using (var pen = new Pen(Color.Red, 2.2f))
                foreach (var ln in lines) g.DrawLine(pen, def(ln.A), def(ln.B));

            foreach (var kv in supports)
            {
                if (!nodes.ContainsKey(kv.Key)) continue;
                var sc2 = kv.Value;
                if (sc2 == null || !(sc2.Tx || sc2.Ty || sc2.Rz || sc2.Tz || sc2.Rx || sc2.Ry)) continue;
                var sp = toPix(nodes[kv.Key].X, nodes[kv.Key].Y);
                g.FillPolygon(Brushes.SteelBlue, new[] { new PointF(sp.X, sp.Y), new PointF(sp.X - 8, sp.Y + 14), new PointF(sp.X + 8, sp.Y + 14) });
            }
            foreach (var id in nodes.Keys)
            {
                var np = def(id);
                g.FillEllipse(Brushes.DarkRed, np.X - 3, np.Y - 3, 6, 6);
            }

            if (fr >= 0 && pathIds.Count >= 2 && numFs.Value > 0)
            {
                double stepT = 1.0 / (double)numFs.Value, life = 0.45;
                for (int k = (int)Math.Max(0, Math.Floor((tNow - life) / stepT)); k * stepT <= Math.Min(tNow, tWalk); k++)
                {
                    double age = tNow - k * stepT;
                    if (age < 0 || age > life) continue;
                    double sx = Math.Min(xEnd, xStart + (double)numSpeed.Value * k * stepT);
                    int sg; double sr; Locate(sx, out sg, out sr);
                    var qa = def(pathIds[sg]); var qb = def(pathIds[sg + 1]);
                    float cx = qa.X + (float)sr * (qb.X - qa.X), cy = qa.Y + (float)sr * (qb.Y - qa.Y);
                    double f = age / life;
                    float rad = 4f + (float)f * 26f;
                    int alpha = (int)(220 * (1 - f));
                    using (var rp = new Pen(Color.FromArgb(alpha, Color.OrangeRed), 2.5f))
                        g.DrawEllipse(rp, cx - rad, cy - rad, 2 * rad, 2 * rad);
                    using (var rb = new SolidBrush(Color.FromArgb(alpha / 4, Color.Orange)))
                        g.FillEllipse(rb, cx - rad, cy - rad, 2 * rad, 2 * rad);
                }
            }

            for (int i = 0; i < sensors.Count; i++)
            {
                if (!nodes.ContainsKey(sensors[i].NodeId)) continue;
                var p = def(sensors[i].NodeId);
                var col = Colors[i % Colors.Length];
                using (var br = new SolidBrush(col)) g.FillRectangle(br, p.X - 5, p.Y - 5, 10, 10);
                g.DrawString(sensors[i].Name, Font, Brushes.Black, p.X + 6, p.Y - 16);
            }

            if (fr >= 0 && pathIds.Count >= 2)
            {
                double x = Math.Min(xEnd, xStart + (double)numSpeed.Value * Math.Min(tNow, tWalk));
                int seg; double r; Locate(x, out seg, out r);
                var pa = def(pathIds[seg]); var pb = def(pathIds[seg + 1]);
                float px = pa.X + (float)r * (pb.X - pa.X), py = pa.Y + (float)r * (pb.Y - pa.Y);
                g.FillEllipse(Brushes.Black, px - 5, py - 22, 10, 10);
                g.DrawLine(Pens.Black, px, py - 12, px, py - 3);
            }
            g.DrawString($"t = {tNow:0.00} s", Font, Brushes.Black, 8, 8);
        }

        private void DrawPlot(Graphics g, Rectangle r, string title, double[][] data, string unit, double limit, string[] names = null)
        {
            g.Clear(Color.White);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.DrawString($"{title} ({unit})", Font, Brushes.Black, 6, 3);
            var pr = new Rectangle(r.X + 60, r.Y + 22, r.Width - 75, r.Height - 44);
            if (pr.Width < 20 || pr.Height < 20) return;
            g.DrawRectangle(Pens.Gray, pr);
            if (data == null || data.Length == 0) return;

            double mx = 1e-12;
            foreach (var s in data) foreach (var val in s) mx = Math.Max(mx, Math.Abs(val));
            mx = Math.Max(mx, limit); mx *= 1.1;
            Func<double, float> Y = val => (float)(pr.Y + pr.Height / 2.0 - val / mx * pr.Height / 2.0);
            Func<double, float> X = t => (float)(pr.X + t / T * pr.Width);

            using (var gp = new Pen(Color.Gainsboro))
                g.DrawLine(gp, pr.X, Y(0), pr.Right, Y(0));
            if (limit > 0)
            {
                using (var lp = new Pen(Color.Crimson, 1.2f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                {
                    g.DrawLine(lp, pr.X, Y(limit), pr.Right, Y(limit));
                    g.DrawLine(lp, pr.X, Y(-limit), pr.Right, Y(-limit));
                }
                string ll = "±0.5%g = ±" + limit.ToString("0.0000");
                g.DrawString(ll, Font, Brushes.Crimson, pr.Right - g.MeasureString(ll, Font).Width - 4, Y(limit) - 14);
            }
            g.DrawString(mx.ToString("0.####"), Font, Brushes.Black, 2, pr.Y - 6);
            g.DrawString((-mx).ToString("0.####"), Font, Brushes.Black, 2, pr.Bottom - 8);
            g.DrawString("0", Font, Brushes.Black, pr.X - 8, pr.Bottom + 3);
            g.DrawString(T.ToString("0.0") + " s", Font, Brushes.Black, pr.Right - 30, pr.Bottom + 3);

            int step = Math.Max(1, nSteps / Math.Max(1, pr.Width * 2));
            int lx = pr.X + 10;
            for (int i = 0; i < data.Length; i++)
            {
                var col = Colors[i % Colors.Length];
                var pts = new List<PointF>();
                for (int n = 0; n < nSteps; n += step) pts.Add(new PointF(X(n * dt), Y(data[i][n])));
                if (pts.Count > 1) using (var pen = new Pen(col, 1.4f)) g.DrawLines(pen, pts.ToArray());
                int fr = Math.Min(nSteps - 1, (int)(tNow / dt));
                string lbl = $"{(names != null ? names[i] : sensors[i].Name)}: {data[i][fr]:0.0000}";
                using (var br = new SolidBrush(col)) { g.DrawString(lbl, Font, br, lx, pr.Y + 3); g.FillEllipse(br, X(tNow) - 3, Y(data[i][fr]) - 3, 6, 6); }
                lx += (int)g.MeasureString(lbl, Font).Width + 12;
            }
            using (var cp = new Pen(Color.Black) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                g.DrawLine(cp, X(tNow), pr.Y, X(tNow), pr.Bottom);
        }
    }
}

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
        private readonly ComboBox cmbPace = new ComboBox();
        private readonly Panel canvas = new BufPanel();
        private readonly Panel plotAcc = new BufPanel();
        private readonly Panel plotDisp = new BufPanel();
        private readonly Timer timer = new Timer();

        private List<VibrationSensor> sensors = new List<VibrationSensor>();
        private readonly List<VibrationSensor> sourceSensors;
        private bool showUndeformed;
        private const string SymPlay = "\u25B6", SymPause = "\u275A\u275A", SymStop = "\u25A0";
        private double[][] acc, disp, qs, loadHist;
        private readonly Panel plotLoad = new BufPanel();
        private readonly Panel plotReact = new BufPanel();
        private double[][] reactHist;
        private string[] reactNames;
        private double dt = 0.005, T, tNow, tWalk, xStart, xEnd;
        private int nSteps;
        private List<int> pathIds = new List<int>();
        private double[] pathX;
        private int pathStartId = -1, pathEndId = -1;
        private readonly Label lblPath = new Label();
        private string accUnit, dispUnit;
        private double accLimit = 0.005 * (FemSolver.IsImperial ? 32.174 : 9.80665);
        private string accLimitLabel = "±0.50%g";
        private static readonly Color[] Colors = { Color.Red, Color.Blue, Color.Green, Color.DarkOrange, Color.Purple, Color.Teal, Color.Brown, Color.Magenta };

        private readonly Dictionary<int, SupportCondition> supports;

        public WalkSimForm(ModalResult result, Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports = null, List<VibrationSensor> modelSensors = null, List<WalkPath> modelPaths = null)
        {
            sourceSensors = modelSensors ?? new List<VibrationSensor>();
            paths = modelPaths ?? new List<WalkPath>();
            res = result; this.nodes = nodes; this.lines = lines; this.supports = supports ?? new Dictionary<int, SupportCondition>();
            Text = "Walking Simulation (Comfort)";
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
            add(imp ? "Weight (lb):" : "Weight (kg):", numWeight, 1, 5000, imp ? 165 : 75, 5, 0, 60);
            var lblPace = new Label { Text = "Walking pace:", Location = new Point(x, 12), AutoSize = true };
            bar.Controls.Add(lblPace);
            x += lblPace.PreferredWidth + 4;
            cmbPace.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbPace.Items.AddRange(new object[] { "Custom", "Very slow (1.25 Hz)", "Slow (1.60 Hz)", "Moderate (1.85 Hz)", "Fast (2.10 Hz)" });
            cmbPace.SelectedIndex = 0;
            cmbPace.Location = new Point(x, 9); cmbPace.Width = 140;
            bar.Controls.Add(cmbPace);
            x += 150;
            add("Step freq. (Hz):", numFs, 0.5m, 4m, 2.0m, 0.1m, 2, 55);
            double[] paceHz = { 0, 1.25, 1.6, 1.85, 2.1 };
            double spd = imp ? 3.28084 : 1.0;
            double[] paceV = { 0, 0.875 * spd, 1.12 * spd, 1.295 * spd, 1.47 * spd };
            bool paceSync = false;
            cmbPace.SelectedIndexChanged += (s, e) =>
            {
                if (paceSync || cmbPace.SelectedIndex <= 0) return;
                paceSync = true;
                numFs.Value = (decimal)paceHz[cmbPace.SelectedIndex];
                numSpeed.Value = Math.Min(numSpeed.Maximum, Math.Max(numSpeed.Minimum, (decimal)Math.Round(paceV[cmbPace.SelectedIndex], 2)));
                paceSync = false;
            };
            EventHandler paceChanged = (s, e) =>
            {
                if (paceSync) return;
                int k = Array.FindIndex(paceHz, z => z > 0 && Math.Abs((double)numFs.Value - z) < 1e-6);
                if (k > 0 && Math.Abs((double)numSpeed.Value - Math.Round(paceV[k], 2)) > 1e-6) k = -1;
                int target = k < 0 ? 0 : k;
                if (cmbPace.SelectedIndex != target) { paceSync = true; cmbPace.SelectedIndex = target; paceSync = false; }
            };
            numFs.ValueChanged += paceChanged;
            numSpeed.ValueChanged += paceChanged;
            add(imp ? "Speed (ft/s):" : "Speed (m/s):", numSpeed, 0.1m, 20m, imp ? 4.3m : 1.3m, 0.1m, 2, 55);
            add("Damping (%):", numDamp, 0.1m, 20m, 5.0m, 0.1m, 1, 50);
            add("Scale:", numScale, 1, 100000, 500, 100, 0, 65);
            btnRun.Text = SymPlay; btnRun.Font = new Font("Segoe UI Symbol", 11f); btnRun.Location = new Point(x, 7); btnRun.Size = new Size(50, 26);
            btnRun.Click += (s, e) => RunSimulation();
            btnPlay.Text = SymPause; btnPlay.Font = new Font("Segoe UI Symbol", 11f); btnPlay.Location = new Point(x + 56, 7); btnPlay.Size = new Size(50, 26); btnPlay.Enabled = false;
            btnPlay.Click += (s, e) => TogglePlay();
            chkLoop.Text = "Loop"; chkLoop.AutoSize = true; chkLoop.Location = new Point(x + 114, 10);
            bar.Controls.AddRange(new Control[] { btnRun, btnPlay, chkLoop });
            var btnUndef = new Button { Text = SymStop, Font = new Font("Segoe UI Symbol", 11f), Location = new Point(x + 56, 38), Size = new Size(50, 26) };
            btnUndef.Click += (s, e) => { if (qs == null) return; timer.Stop(); tNow = 0; SetPlayState(false); showUndeformed = true; Redraw(); };
            new ToolTip().SetToolTip(btnUndef, "Undeformed Shape"); new ToolTip().SetToolTip(btnRun, "Run and Play"); new ToolTip().SetToolTip(btnPlay, "Pause / Resume");
            bar.Controls.Add(btnUndef);
            bar.Height = 70;
            var btnVs = new Button { Text = "Vibration Sensors", Location = new Point(6, 38), Size = new Size(130, 26) };
            btnVs.Click += (s, e) => ShowSensorList();
            bar.Controls.Add(btnVs);
            var btnPaths = new Button { Text = "Paths...", Location = new Point(146, 38), Size = new Size(90, 26) };
            btnPaths.Click += (s, e) => ShowPathList();
            lblPath.AutoSize = true; lblPath.Location = new Point(246, 44);
            bar.Controls.AddRange(new Control[] { btnPaths, lblPath });
            UpdatePathLabel();

            lblInfo.Dock = DockStyle.Bottom; lblInfo.Height = 70; lblInfo.TextAlign = ContentAlignment.MiddleLeft;

            canvas.Dock = DockStyle.Left; canvas.Width = 520; canvas.BackColor = Color.White;
            canvas.Paint += Canvas_Paint;
            HookCanvas();

            var right = new Panel { Dock = DockStyle.Fill };
            plotAcc.Dock = DockStyle.Fill; plotAcc.Margin = new Padding(0, 0, 0, 2); plotAcc.BackColor = Color.White;
            plotDisp.Dock = DockStyle.Fill; plotDisp.Margin = new Padding(0, 0, 0, 2); plotDisp.BackColor = Color.White;
            plotAcc.Paint += (s, e) => DrawPlot(e.Graphics, plotAcc.ClientRectangle, "Acceleration", acc, accUnit, accLimit, null, true);
            plotDisp.Paint += (s, e) => DrawPlot(e.Graphics, plotDisp.ClientRectangle, "Deplasman", disp, dispUnit, 0.0);
            plotLoad.Dock = DockStyle.Fill; plotLoad.Margin = new Padding(0); plotLoad.BackColor = Color.White;
            plotLoad.Paint += (s, e) => DrawPlot(e.Graphics, plotLoad.ClientRectangle, "Load", loadHist, imp ? "kip" : "kN", 0.0, new[] { "Load" });
            plotReact.Dock = DockStyle.Fill; plotReact.Margin = new Padding(0, 0, 0, 2); plotReact.BackColor = Color.White;
            plotReact.Paint += (s, e) => DrawPlot(e.Graphics, plotReact.ClientRectangle, "Support Reactions", reactHist, imp ? "kip" : "kN", 0.0, reactNames);
            var plotTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = new Padding(0), Padding = new Padding(0) };
            plotTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int ri = 0; ri < 4; ri++) plotTable.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
            plotTable.Controls.Add(plotAcc, 0, 0);
            plotTable.Controls.Add(plotDisp, 0, 1);
            plotTable.Controls.Add(plotReact, 0, 2);
            plotTable.Controls.Add(plotLoad, 0, 3);
            right.Controls.Add(plotTable);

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
                if (chkLoop.Checked) { if (tNow >= Math.Min(T, tWalk + 0.3)) tNow = 0; }
                else if (tNow >= tWalk) { tNow = tWalk; timer.Stop(); SetPlayState(false); }
                Redraw();
            };
            FormClosed += (s, e) => timer.Stop();
        }

        private void SetPlayState(bool playing)
        {
            btnPlay.Text = playing ? SymPause : SymPlay;
            btnPlay.ForeColor = playing ? Color.Black : Color.Gray;
        }

        private void TogglePlay()
        {
            if (acc == null) return;
            showUndeformed = false;
            if (timer.Enabled) { timer.Stop(); SetPlayState(false); }
            else { if (tNow >= tWalk) tNow = 0; timer.Start(); SetPlayState(true); }
        }

        private void Redraw() { canvas.Invalidate(); plotAcc.Invalidate(); plotDisp.Invalidate(); plotLoad.Invalidate(); plotReact.Invalidate(); }

        private void ResetResults()
        {
            timer.Stop();
            acc = null; disp = null; qs = null; loadHist = null; reactHist = null; nSteps = 0; tNow = 0;
            btnPlay.Enabled = false; SetPlayState(true);
            Redraw();
        }

        private void UpdatePathLabel()
        {
            string a = pathStartId >= 0 ? "N" + pathStartId : "?", b = pathEndId >= 0 ? "N" + pathEndId : "?";
            if (pathStartId < 0 && pathEndId < 0) lblPath.Text = "Path: default (top level, left to right)";
            else if (pathIds.Count >= 2 && pathX != null && pathStartId >= 0 && pathEndId >= 0) lblPath.Text = $"Path: {a} → {b}  (length = {pathX[pathX.Length - 1]:0.00} {(imp ? "ft" : "m")})";
            else lblPath.Text = $"Path: {a} → {b}";
        }

        public class WalkPath { public string Name; public List<int> Pts = new List<int>(); }
        private readonly List<WalkPath> paths;
        private int activePath = -1;

        private void ActivatePath(int idx)
        {
            activePath = idx;
            if (idx < 0 || idx >= paths.Count) { activePath = -1; pathStartId = -1; pathEndId = -1; pathIds.Clear(); }
            else { pathStartId = paths[idx].Pts[0]; pathEndId = paths[idx].Pts[paths[idx].Pts.Count - 1]; BuildPath(); }
            ResetResults(); UpdatePathLabel();
        }

        private List<int> ChainPath(List<int> pts)
        {
            var all = new List<int>();
            for (int i = 1; i < pts.Count; i++)
            {
                var sp = ShortestPath(pts[i - 1], pts[i]);
                if (sp == null || sp.Count < 2) return null;
                if (all.Count > 0) sp.RemoveAt(0);
                all.AddRange(sp);
            }
            return all.Count >= 2 ? all : null;
        }

        private void AddPath()
        {
            var ids = selNodes.Where(i => res.NodeMap.ContainsKey(i) && nodes.ContainsKey(i)).ToList();
            if (ids.Count < 2) { MessageBox.Show("Select at least two nodes on the canvas for a path (Ctrl for multi-select).", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            double spanX = ids.Max(i => nodes[i].X) - ids.Min(i => nodes[i].X), spanY = ids.Max(i => nodes[i].Y) - ids.Min(i => nodes[i].Y);
            ids = spanX >= spanY ? ids.OrderBy(i => nodes[i].X).ThenBy(i => nodes[i].Y).ToList() : ids.OrderBy(i => nodes[i].Y).ThenBy(i => nodes[i].X).ToList();
            for (int i = 1; i < ids.Count; i++)
            {
                var chk = ShortestPath(ids[i - 1], ids[i]);
                if (chk == null || chk.Count < 2) { MessageBox.Show("No connected route through lines found between N" + ids[i - 1] + " and N" + ids[i] + ".", "Info", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            }
            int k = 1; string nm;
            do { nm = "P" + k++; } while (paths.Any(p => p.Name == nm));
            paths.Add(new WalkPath { Name = nm, Pts = ids });
            ActivatePath(paths.Count - 1);
        }

        private double PathLength(List<int> pts)
        {
            var sp = ChainPath(pts);
            if (sp == null) return 0;
            double len = 0;
            for (int i = 1; i < sp.Count; i++) { double dx = nodes[sp[i]].X - nodes[sp[i - 1]].X, dy = nodes[sp[i]].Y - nodes[sp[i - 1]].Y; len += Math.Sqrt(dx * dx + dy * dy); }
            return len;
        }

        private Form pathForm;
        private bool definingPath;
        private Action pathFill;

        private void EndPathDefine()
        {
            definingPath = false;
            UpdatePathLabel();
            if (pathForm != null && !pathForm.IsDisposed) { pathFill?.Invoke(); pathForm.Show(this); }
        }

        private void ShowPathDefineMenu(Point loc)
        {
            var cm = new ContextMenuStrip();
            var ok = new ToolStripMenuItem("Define Path") { Enabled = selNodes.Count >= 2 };
            ok.Click += (s, e) => { int before = paths.Count; AddPath(); if (paths.Count > before) EndPathDefine(); };
            var cancel = new ToolStripMenuItem("Cancel");
            cancel.Click += (s, e) => EndPathDefine();
            cm.Items.AddRange(new ToolStripItem[] { ok, cancel });
            cm.Show(canvas, loc);
        }

        private void ShowPathList()
        {
            if (pathForm != null && !pathForm.IsDisposed) { pathForm.Activate(); return; }
            var f = new Form { Text = "Paths", ClientSize = new Size(460, 300), StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false };
            pathForm = f;
            {
                var lv = new ListView { View = View.Details, FullRowSelect = true, GridLines = true, HideSelection = false, MultiSelect = false, Location = new Point(10, 10), Size = new Size(440, 240) };
                lv.Columns.Add("Name", 50); lv.Columns.Add("Points", 240); lv.Columns.Add("Length (" + (imp ? "ft" : "m") + ")", 100);
                bool filling = false;
                Action fill = () =>
                {
                    filling = true;
                    lv.Items.Clear();
                    foreach (var p in paths) lv.Items.Add(new ListViewItem(new[] { p.Name, string.Join(" → ", p.Pts.Select(n => "N" + n)), PathLength(p.Pts).ToString("0.00") }));
                    if (activePath >= 0 && activePath < lv.Items.Count) lv.Items[activePath].Selected = true;
                    filling = false;
                };
                fill();
                lv.SelectedIndexChanged += (s, e) =>
                {
                    if (filling || lv.SelectedIndices.Count == 0) return;
                    int i = lv.SelectedIndices[0];
                    if (i != activePath) ActivatePath(i);
                };
                var add = new Button { Text = "Add (from selected nodes)", Location = new Point(10, 262), Width = 150 };
                pathFill = fill;
                add.Click += (s, e) =>
                {
                    definingPath = true; selNodes.Clear(); canvas.Invalidate();
                    lblPath.Text = "Path definition: select nodes (Ctrl), right-click → Define Path";
                    f.Hide();
                };
                var flip = new Button { Text = "Reverse", Location = new Point(170, 262), Width = 90 };
                flip.Click += (s, e) =>
                {
                    if (lv.SelectedIndices.Count == 0) return;
                    int i = lv.SelectedIndices[0];
                    paths[i].Pts.Reverse();
                    ActivatePath(i); fill();
                };
                var del = new Button { Text = "Delete", Location = new Point(270, 262), Width = 70 };
                del.Click += (s, e) =>
                {
                    if (lv.SelectedIndices.Count == 0) return;
                    int i = lv.SelectedIndices[0];
                    paths.RemoveAt(i);
                    if (i == activePath) ActivatePath(-1); else if (i < activePath) activePath--;
                    fill();
                };
                var close = new Button { Text = "Close", Location = new Point(370, 262), Width = 80 };
                close.Click += (s, e) => f.Close();
                f.Controls.AddRange(new Control[] { lv, add, flip, del, close });
                f.CancelButton = close;
                f.Show(this);
            }
        }

        private List<int> ShortestPath(int a, int b)
        {
            var adj = new Dictionary<int, List<int>>();
            foreach (var ln in lines)
            {
                if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B) || !res.NodeMap.ContainsKey(ln.A) || !res.NodeMap.ContainsKey(ln.B)) continue;
                if (!adj.ContainsKey(ln.A)) adj[ln.A] = new List<int>();
                if (!adj.ContainsKey(ln.B)) adj[ln.B] = new List<int>();
                adj[ln.A].Add(ln.B); adj[ln.B].Add(ln.A);
            }
            var dist = new Dictionary<int, double> { { a, 0 } };
            var prev = new Dictionary<int, int>();
            var done = new HashSet<int>();
            while (true)
            {
                int cur = -1; double best = double.MaxValue;
                foreach (var kv in dist) if (!done.Contains(kv.Key) && kv.Value < best) { best = kv.Value; cur = kv.Key; }
                if (cur < 0) return null;
                if (cur == b) break;
                done.Add(cur);
                List<int> nb;
                if (!adj.TryGetValue(cur, out nb)) continue;
                foreach (var n in nb)
                {
                    double ddx = nodes[n].X - nodes[cur].X, ddy = nodes[n].Y - nodes[cur].Y;
                    double nd = best + Math.Sqrt(ddx * ddx + ddy * ddy), od;
                    if (!dist.TryGetValue(n, out od) || nd < od) { dist[n] = nd; prev[n] = cur; }
                }
            }
            var path = new List<int> { b };
            int c = b;
            while (c != a) { c = prev[c]; path.Add(c); }
            path.Reverse();
            return path;
        }

        private bool BuildPath()
        {
            pathIds.Clear();
            if (nodes.Count < 2) return false;
            if (activePath >= 0 && activePath < paths.Count)
            {
                var wp = paths[activePath].Pts;
                if (wp.Any(n => !res.NodeMap.ContainsKey(n) || !nodes.ContainsKey(n))) return false;
                var sp = ChainPath(wp);
                if (sp == null) return false;
                pathIds = sp;
            }
            else
            {
                float minX = nodes.Values.Min(p => p.X), maxX = nodes.Values.Max(p => p.X), maxY = nodes.Values.Max(p => p.Y), minY = nodes.Values.Min(p => p.Y);
                double tol = 1e-4 * Math.Max(Math.Max(maxX - minX, maxY - minY), 1e-6) + 1e-9;
                pathIds = nodes.Where(kv => Math.Abs(kv.Value.Y - maxY) <= tol && res.NodeMap.ContainsKey(kv.Key)).OrderBy(kv => kv.Value.X).Select(kv => kv.Key).ToList();
                if (pathIds.Count < 2) return false;
            }
            pathX = new double[pathIds.Count];
            for (int i = 1; i < pathIds.Count; i++)
            {
                double ddx = nodes[pathIds[i]].X - nodes[pathIds[i - 1]].X, ddy = nodes[pathIds[i]].Y - nodes[pathIds[i - 1]].Y;
                pathX[i] = pathX[i - 1] + Math.Sqrt(ddx * ddx + ddy * ddy);
            }
            xStart = 0; xEnd = pathX[pathX.Length - 1];
            return xEnd - xStart > 1e-9;
        }

        private void RunSimulation()
        {
            timer.Stop();
            if (pathStartId >= 0 != pathEndId >= 0) { MessageBox.Show("Select both a start and an end node for the path (right-click).", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (!BuildPath()) { MessageBox.Show("Path could not be created (at least two top-level nodes or a connection between the selected points is required).", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            UpdatePathLabel();

            sensors = sourceSensors.Where(vs => nodes.ContainsKey(vs.NodeId) && res.NodeMap.ContainsKey(vs.NodeId)).ToList();
            if (sensors.Count == 0)
            {
                MessageBox.Show("Define at least one Vibration Sensor (VS) before running.\r\n\r\nSelect a node on the canvas and right-click 'Add Vibration Sensor (VS)...' or use the 'Vibration Sensors' button.", "VS Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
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
            int nr = res.ReactDofs == null ? 0 : res.ReactDofs.Count;
            reactHist = new double[nr][]; reactNames = new string[nr];
            for (int k = 0; k < nr; k++)
            {
                int rd = res.ReactDofs[k];
                reactNames[k] = "N" + res.NodeIds[rd / 3] + (rd % 3 == 0 ? " Rx" : " Ry");
                reactHist[k] = new double[nSteps];
                for (int n = 0; n < nSteps; n++) { double rr = 0; for (int m = 0; m < nm; m++) rr += res.ReactShape[m][k] * qs[n][m]; reactHist[k][n] = rr; }
            }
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
            double gAcc = imp ? 32.174 : 9.80665, worstRatio = -1, worstPct = 0, worstLimit = 0.5, worstF = 0; string worstName = "";
            for (int i = 0; i < sensors.Count; i++)
            {
                double pk = acc[i].Max(z => Math.Abs(z));
                double pct = pk / gAcc * 100.0;
                double fdom = res.Frequency[0];
                double lim = LimitPct(fdom);
                if (pct / lim > worstRatio) { worstRatio = pct / lim; worstPct = pct; worstLimit = lim; worstF = fdom; worstName = sensors[i].Name; }
                double rms = Math.Sqrt(acc[i].Sum(z => z * z) / nSteps);
                double pd = disp[i].Max(z => Math.Abs(z));
                sb.Append($"{sensors[i].Name} (N{sensors[i].NodeId},{sensors[i].Direction}): a_max={pk:0.0000} {accUnit} ({pct:0.000}%g, f={fdom:0.00} Hz, limit={lim:0.00}%g), a_rms={rms:0.0000}, u_max={pd:0.000} {dispUnit}     ");
            }
            accLimit = worstLimit / 100.0 * gAcc;
            accLimitLabel = $"±{worstLimit:0.00}%g (f={worstF:0.00} Hz)";
            string accCheck = worstPct <= worstLimit
                ? $"  Comfort (peak acceleration, AISC DG11): OK - max {worstPct:0.000}%g <= {worstLimit:0.00}%g @ {worstF:0.00} Hz ({worstName})"
                : $"  Comfort (peak acceleration, AISC DG11): EXCEEDED - max {worstPct:0.000}%g > {worstLimit:0.00}%g @ {worstF:0.00} Hz ({worstName})";
            lblInfo.Text = ModeInfoText(fs) + Environment.NewLine + accCheck + Environment.NewLine + sb.ToString();

            tNow = 0; showUndeformed = false;
            btnPlay.Enabled = true; SetPlayState(true);
            timer.Start();
            Redraw();
        }

        private static double LimitPct(double f)
        {
            if (f <= 1.0) return 1.0;
            if (f < 4.0) return 1.0 - 0.5 * (f - 1.0) / 3.0;
            if (f <= 8.0) return 0.5;
            return 0.5 + (2.5 - 0.5) / (40.0 - 8.0) * (f - 8.0);
        }

        private string ModeInfoText(double fs)
        {
            if (res.ModeCount == 0) return "";
            var sbi = new System.Text.StringBuilder($"  Mode 1: T = {res.Period[0]:0.0000} s, f = {res.Frequency[0]:0.0000} Hz");
            var hits = new List<string>();
            for (int h = 1; h <= 3; h++)
            {
                double fh = h * fs;
                for (int m = 0; m < res.ModeCount; m++)
                {
                    double fn = res.Frequency[m];
                    if (fn > 0 && Math.Abs(fh - fn) / fn <= 0.10)
                        hits.Add($"harmonic {h} ({fh:0.00} Hz) ~ Mode {m + 1} ({fn:0.00} Hz)");
                }
            }
            if (hits.Count > 0)
            {
                lblWarn.Font = new Font(Font, FontStyle.Bold);
                lblWarn.ForeColor = Color.Red;
                lblWarn.Text = "  \u26A0 RESONANCE WARNING: " + string.Join("; ", hits);
            }
            else
            {
                lblWarn.Font = new Font(Font, FontStyle.Regular);
                lblWarn.ForeColor = Color.Black;
                lblWarn.Text = "  Resonance risk: none (step harmonics are more than 10% away from natural frequencies)";
            }
            return sbi.ToString();
        }

        private double LoadMag(double t, double W, double fs)
        {
            if (t < 0 || t >= tWalk) return 0;
            double F = W * (1 + 0.4 * Math.Sin(2 * Math.PI * fs * t) + 0.1 * Math.Sin(4 * Math.PI * fs * t - Math.PI / 2) + 0.1 * Math.Sin(6 * Math.PI * fs * t - Math.PI / 2));
            double ramp = 1.0 / fs, edge = Math.Min(t, tWalk - t);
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
            double d = pathX[seg + 1] - pathX[seg], r2 = r * r, r3 = r2 * r;
            var pna = nodes[pathIds[seg]]; var pnb = nodes[pathIds[seg + 1]];
            bool horiz = Math.Abs(pnb.Y - pna.Y) <= 1e-4 * Math.Max(d, 1e-9);
            double sgx = pnb.X >= pna.X ? 1.0 : -1.0;
            double h1 = 1 - 3 * r2 + 2 * r3, h2 = d * (r - 2 * r2 + r3) * sgx, h3 = 3 * r2 - 2 * r3, h4 = d * (-r2 + r3) * sgx;
            if (!horiz) { h1 = 1 - r; h3 = r; h2 = 0; h4 = 0; }
            for (int m = 0; m < nm; m++) p[m] = -F * res.ShapeScale[m] * (h1 * res.Shapes[m][da] + h2 * res.Shapes[m][da + 1] + h3 * res.Shapes[m][db] + h4 * res.Shapes[m][db + 1]);
            return p;
        }

        private void Locate(double x, out int seg, out double r)
        {
            seg = 0;
            for (int i = 0; i < pathX.Length - 1; i++) { seg = i; if (x <= pathX[i + 1]) break; }
            double d = pathX[seg + 1] - pathX[seg];
            r = d > 1e-12 ? Math.Min(1, Math.Max(0, (x - pathX[seg]) / d)) : 0;
        }

        private float viewZoom = 1f;
        private PointF viewPan = PointF.Empty;
        private readonly Dictionary<int, PointF> nodeScr = new Dictionary<int, PointF>();
        private Point dragLast, dragStart;
        private readonly HashSet<int> selNodes = new HashSet<int>();
        private bool dragging;

        private void HookCanvas()
        {
            canvas.MouseEnter += (s, e) => canvas.Focus();
            canvas.MouseWheel += (s, e) =>
            {
                float z1 = viewZoom, z2 = Math.Max(0.2f, Math.Min(50f, z1 * (e.Delta > 0 ? 1.25f : 0.8f)));
                float cx = canvas.Width / 2f, cy = canvas.Height / 2f;
                viewPan = new PointF(e.X - cx - (e.X - cx - viewPan.X) * z2 / z1, e.Y - cy - (e.Y - cy - viewPan.Y) * z2 / z1);
                viewZoom = z2; canvas.Invalidate();
            };
            canvas.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Middle) { dragging = true; dragLast = e.Location; dragStart = e.Location; } };
            canvas.MouseMove += (s, e) =>
            {
                if (!dragging) return;
                viewPan = new PointF(viewPan.X + e.X - dragLast.X, viewPan.Y + e.Y - dragLast.Y);
                dragLast = e.Location; canvas.Invalidate();
            };
            canvas.MouseUp += (s, e) =>
            {
                bool wasDrag = dragging; dragging = false;
                if (e.Button == MouseButtons.Left && wasDrag && Math.Abs(e.X - dragStart.X) < 4 && Math.Abs(e.Y - dragStart.Y) < 4)
                {
                    int hid = HitNode(e.Location);
                    if (hid < 0) { if ((ModifierKeys & Keys.Control) == 0) selNodes.Clear(); }
                    else if ((ModifierKeys & Keys.Control) != 0) { if (!selNodes.Remove(hid)) selNodes.Add(hid); }
                    else { selNodes.Clear(); selNodes.Add(hid); }
                    canvas.Invalidate();
                    return;
                }
                if (e.Button != MouseButtons.Right) return;
                if (definingPath) { ShowPathDefineMenu(e.Location); return; }
                int id = HitNode(e.Location);
                if (id >= 0 && !selNodes.Contains(id)) { selNodes.Clear(); selNodes.Add(id); canvas.Invalidate(); }
                if (selNodes.Count > 0) ShowSensorMenu(e.Location);
            };
            canvas.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left) { viewZoom = 1f; viewPan = PointF.Empty; canvas.Invalidate(); } };
        }

        private int HitNode(Point m)
        {
            int best = -1; double bd = 12 * 12;
            foreach (var kv in nodeScr)
            {
                double d = (kv.Value.X - m.X) * (kv.Value.X - m.X) + (kv.Value.Y - m.Y) * (kv.Value.Y - m.Y);
                if (d <= bd) { bd = d; best = kv.Key; }
            }
            return best;
        }

        private void ShowSensorMenu(Point loc)
        {
            var ids = selNodes.ToList();
            var cm = new ContextMenuStrip();
            var add = new ToolStripMenuItem("Add Vibration Sensor (VS)...") { Enabled = ids.Any(i => res.NodeMap.ContainsKey(i) && !sourceSensors.Any(v => v.NodeId == i)) };
            add.Click += (s, e) => { foreach (var i in ids.OrderBy(n => n)) if (res.NodeMap.ContainsKey(i) && !sourceSensors.Any(v => v.NodeId == i) && !AddSensor(i)) break; };
            var rem = new ToolStripMenuItem("Remove Vibration Sensor") { Enabled = sourceSensors.Any(v => ids.Contains(v.NodeId)) };
            rem.Click += (s, e) => { sourceSensors.RemoveAll(v => ids.Contains(v.NodeId)); canvas.Invalidate(); };
            cm.Items.AddRange(new ToolStripItem[] { add, rem });
            cm.Show(canvas, loc);
        }

        private void ShowSensorList()
        {
            using (var f = new Form { Text = "Vibration Sensors", ClientSize = new Size(420, 300), StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false })
            {
                var lv = new ListView { View = View.Details, FullRowSelect = true, GridLines = true, Location = new Point(10, 10), Size = new Size(400, 240) };
                lv.Columns.Add("Name", 100); lv.Columns.Add("Node", 60); lv.Columns.Add("Dir", 50); lv.Columns.Add("X", 90); lv.Columns.Add("Y", 90);
                Action fill = () =>
                {
                    lv.Items.Clear();
                    foreach (var v in sourceSensors)
                        lv.Items.Add(new ListViewItem(new[] { v.Name, v.NodeId.ToString(), v.Direction, v.X.ToString("0.###"), v.Y.ToString("0.###") }));
                };
                fill();
                lv.SelectedIndexChanged += (s, e) =>
                {
                    selNodes.Clear();
                    foreach (ListViewItem it in lv.SelectedItems) selNodes.Add(int.Parse(it.SubItems[1].Text));
                    canvas.Invalidate();
                };
                var del = new Button { Text = "Delete", Location = new Point(10, 262), Width = 90 };
                del.Click += (s, e) => { foreach (ListViewItem it in lv.SelectedItems) sourceSensors.RemoveAll(q => q.Name == it.Text); fill(); canvas.Invalidate(); };
                var close = new Button { Text = "Close", Location = new Point(320, 262), Width = 90, DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { lv, del, close });
                f.CancelButton = close;
                f.ShowDialog(this);
            }
        }

        private bool AddSensor(int id)
        {
            int k = 1; string def;
            do { def = "VS" + k++; } while (sourceSensors.Any(v => v.Name.Equals(def, StringComparison.OrdinalIgnoreCase)));
            using (var f = new Form { Text = "Vibration Sensor - Node " + id, ClientSize = new Size(260, 120), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
            {
                var ln = new Label { Text = "Name :", Location = new Point(12, 17), AutoSize = true };
                var tn = new TextBox { Text = def, Location = new Point(75, 14), Width = 165 };
                var ld = new Label { Text = "Direction :", Location = new Point(12, 49), AutoSize = true };
                var cd = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(75, 46), Width = 165 };
                cd.Items.AddRange(new object[] { "X", "Y" }); cd.SelectedIndex = 1;
                var ok = new Button { Text = "OK", Location = new Point(30, 82), Width = 90, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", Location = new Point(140, 82), Width = 90, DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { ln, tn, ld, cd, ok, cancel });
                f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(this) != DialogResult.OK) return false;
                string name = tn.Text.Trim();
                if (name.Length == 0 || name.Contains(";")) { MessageBox.Show("Enter a valid name.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
                if (sourceSensors.Any(q => q.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) { MessageBox.Show("A sensor with this name already exists.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
                var pt = nodes[id];
                sourceSensors.Add(new VibrationSensor { Name = name, NodeId = id, Direction = cd.SelectedItem.ToString(), X = pt.X, Y = pt.Y });
                canvas.Invalidate();
                return true;
            }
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
            Func<double, double, PointF> toPix = (px, py) =>
            {
                float bx = ox + (float)(px - minX) * sc, by = canvas.Height - oy - (float)(py - minY) * sc;
                float ccx = canvas.Width / 2f, ccy = canvas.Height / 2f;
                return new PointF(ccx + (bx - ccx) * viewZoom + viewPan.X, ccy + (by - ccy) * viewZoom + viewPan.Y);
            };

            int fr = qs == null || showUndeformed ? -1 : Math.Min(nSteps - 1, (int)(tNow / dt));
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
            using (var pen = new Pen(fr < 0 ? Color.DimGray : Color.Red, 2.2f))
                foreach (var ln in lines) g.DrawLine(pen, def(ln.A), def(ln.B));

            if (pathIds.Count >= 2 && pathStartId >= 0 && pathEndId >= 0)
            {
                var pp = pathIds.Select(i => toPix(nodes[i].X, nodes[i].Y)).ToArray();
                using (var pathPen = new Pen(Color.FromArgb(150, Color.LimeGreen), 7f) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round })
                    g.DrawLines(pathPen, pp);
                using (var arrowPen = new Pen(Color.DarkGreen, 3f) { EndCap = System.Drawing.Drawing2D.LineCap.ArrowAnchor })
                    g.DrawLine(arrowPen, pp[pp.Length - 2], pp[pp.Length - 1]);
            }
            using (var lf = new Font(Font, FontStyle.Bold))
            {
                if (pathStartId >= 0 && nodes.ContainsKey(pathStartId)) { var q = toPix(nodes[pathStartId].X, nodes[pathStartId].Y); g.DrawString("A", lf, Brushes.DarkGreen, q.X - 16, q.Y - 22); }
                if (pathEndId >= 0 && nodes.ContainsKey(pathEndId)) { var q = toPix(nodes[pathEndId].X, nodes[pathEndId].Y); g.DrawString("B", lf, Brushes.DarkGreen, q.X - 16, q.Y - 22); }
            }

            foreach (var kv in supports)
            {
                if (!nodes.ContainsKey(kv.Key)) continue;
                var sc2 = kv.Value;
                if (sc2 == null || !(sc2.Tx || sc2.Ty || sc2.Rz || sc2.Tz || sc2.Rx || sc2.Ry)) continue;
                var sp = toPix(nodes[kv.Key].X, nodes[kv.Key].Y);
                g.FillPolygon(Brushes.SteelBlue, new[] { new PointF(sp.X, sp.Y), new PointF(sp.X - 8, sp.Y + 14), new PointF(sp.X + 8, sp.Y + 14) });
            }
            nodeScr.Clear();
            foreach (var id in nodes.Keys)
            {
                var np = def(id);
                nodeScr[id] = toPix(nodes[id].X, nodes[id].Y);
                bool hasVs = sourceSensors.Any(v => v.NodeId == id);
                g.FillEllipse(hasVs ? Brushes.Magenta : Brushes.DarkRed, np.X - 4, np.Y - 4, 8, 8);
                if (selNodes.Contains(id)) using (var sp = new Pen(Color.Orange, 2.5f)) g.DrawEllipse(sp, np.X - 8, np.Y - 8, 16, 16);
                g.DrawString(id.ToString(), Font, Brushes.DimGray, np.X + 4, np.Y + 2);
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

            for (int i = 0; i < sourceSensors.Count; i++)
            {
                if (!nodes.ContainsKey(sourceSensors[i].NodeId)) continue;
                var p = def(sourceSensors[i].NodeId);
                var col = Colors[i % Colors.Length];
                using (var br = new SolidBrush(col)) g.FillRectangle(br, p.X - 5, p.Y - 5, 10, 10);
                g.DrawString(sourceSensors[i].Name + " (" + sourceSensors[i].Direction + ")", Font, Brushes.Black, p.X + 6, p.Y - 16);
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
            if (numFs.Value > 0)
            {
                double stepLen = (double)numSpeed.Value / (double)numFs.Value;
                g.DrawString($"Step length = {stepLen:0.00} {(imp ? "ft" : "m")}  (step interval = {1.0 / (double)numFs.Value:0.00} s)", Font, Brushes.Black, 8, 24);
            }
        }

        private static double NiceStep(double raw)
        {
            if (raw <= 0 || double.IsNaN(raw) || double.IsInfinity(raw)) return 1;
            double p = Math.Pow(10, Math.Floor(Math.Log10(raw))), m = raw / p;
            return (m < 1.5 ? 1 : m < 3.5 ? 2 : m < 7.5 ? 5 : 10) * p;
        }

        private void DrawPlot(Graphics g, Rectangle r, string title, double[][] data, string unit, double limit, string[] names = null, bool stepFx = false)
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
            double Tp = Math.Min(T, tWalk + 0.3);
            Func<double, float> X = t => (float)(pr.X + t / Tp * pr.Width);

            double gdx = NiceStep(Tp / 10.0), gdy = NiceStep(mx / 4.0);
            using (var minorPen = new Pen(Color.FromArgb(235, 235, 235)))
            using (var majorPen = new Pen(Color.FromArgb(210, 210, 210)))
            {
                for (double gt = 0; gt <= Tp + 1e-9; gt += gdx) { float gxp = X(gt); g.DrawLine(Math.Abs(gt / (gdx * 5) - Math.Round(gt / (gdx * 5))) < 1e-6 ? majorPen : minorPen, gxp, pr.Y, gxp, pr.Bottom); }
                for (double gv = 0; gv <= mx + 1e-9; gv += gdy)
                {
                    var gpen = Math.Abs(gv / (gdy * 5) - Math.Round(gv / (gdy * 5))) < 1e-6 ? majorPen : minorPen;
                    g.DrawLine(gpen, pr.X, Y(gv), pr.Right, Y(gv));
                    if (gv > 0) g.DrawLine(gpen, pr.X, Y(-gv), pr.Right, Y(-gv));
                }
            }
            using (var gp = new Pen(Color.Gray))
                g.DrawLine(gp, pr.X, Y(0), pr.Right, Y(0));
            if (limit > 0)
            {
                using (var lp = new Pen(Color.Crimson, 1.2f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                {
                    g.DrawLine(lp, pr.X, Y(limit), pr.Right, Y(limit));
                    g.DrawLine(lp, pr.X, Y(-limit), pr.Right, Y(-limit));
                }
                string ll = accLimitLabel + " = ±" + limit.ToString("0.0000");
                g.DrawString(ll, Font, Brushes.Crimson, pr.Right - g.MeasureString(ll, Font).Width - 4, Y(limit) - 14);
            }
            g.DrawString(mx.ToString("0.####"), Font, Brushes.Black, 2, pr.Y - 6);
            g.DrawString((-mx).ToString("0.####"), Font, Brushes.Black, 2, pr.Bottom - 8);
            g.DrawString("0", Font, Brushes.Black, pr.X - 8, pr.Bottom + 3);
            g.DrawString(Tp.ToString("0.0") + " s", Font, Brushes.Black, pr.Right - 30, pr.Bottom + 3);

            int step = Math.Max(1, nSteps / Math.Max(1, pr.Width * 2));
            int nPlot = Math.Min(nSteps, (int)(Tp / dt) + 1);
            int lx = pr.X + 10;
            for (int i = 0; i < data.Length; i++)
            {
                var col = Colors[i % Colors.Length];
                var pts = new List<PointF>();
                for (int n = 0; n < nPlot; n += step) pts.Add(new PointF(X(n * dt), Y(data[i][n])));
                if (pts.Count > 1) using (var pen = new Pen(col, 1.4f)) g.DrawLines(pen, pts.ToArray());
                int fr = Math.Min(nPlot - 1, (int)(tNow / dt));
                string lbl = $"{(names != null ? names[i] : sensors[i].Name)}: {data[i][fr]:0.0000}";
                using (var br = new SolidBrush(col)) { g.DrawString(lbl, Font, br, lx, pr.Y + 3); g.FillEllipse(br, X(tNow) - 3, Y(data[i][fr]) - 3, 6, 6); }
                lx += (int)g.MeasureString(lbl, Font).Width + 12;
            }
            if (stepFx && numFs.Value > 0 && qs != null)
            {
                double stepT = 1.0 / (double)numFs.Value, life = 0.45;
                for (int k = (int)Math.Max(0, Math.Floor((tNow - life) / stepT)); k * stepT <= Math.Min(tNow, tWalk); k++)
                {
                    double ts = k * stepT, age = tNow - ts;
                    if (age < 0 || age > life) continue;
                    int idx = Math.Min(nSteps - 1, (int)(ts / dt));
                    double f = age / life;
                    float rad = 4f + (float)f * 26f;
                    int alpha = (int)(220 * (1 - f));
                    {
                        float cx = X(ts), cy = Y(0);
                        using (var rp = new Pen(Color.FromArgb(alpha, Color.OrangeRed), 2.5f)) g.DrawEllipse(rp, cx - rad, cy - rad, 2 * rad, 2 * rad);
                        using (var rb = new SolidBrush(Color.FromArgb(alpha / 4, Color.Orange))) g.FillEllipse(rb, cx - rad, cy - rad, 2 * rad, 2 * rad);
                    }
                }
            }
            using (var cp = new Pen(Color.Black) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                g.DrawLine(cp, X(tNow), pr.Y, X(tNow), pr.Bottom);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Models;
using FreeBodySolver.Solver;
using FreeBodySolver.Solver.Core;

namespace FreeBodySolver.UI
{
    public partial class InternalForcesForm : Form
    {
        private List<Line> lines;
        private Dictionary<int, PointF> nodes;
        private Dictionary<int, int> nodeMap;
        private Dictionary<string, (double[] U, double[] R)> results;
        private Dictionary<int, List<LoadEntry>> lineLoads;
        private string currentCombo;
        private ComboBox cmbCombo;
        private ComboBox cmbForceType;
        private NumericUpDown numScale;

        // --- GÖRÜNÜM KONTROLLERİ ---
        private CheckBox chkShowNodeIds;
        private CheckBox chkShowLineIds;
        private CheckBox chkShowMinMax;

        private PictureBox canvas;
        private DataGridView dgvTable;
        private float zoom = 1f;
        private PointF pan = new PointF(0, 0);
        private bool isPanning;
        private Point panStart;
        private PointF panOrigin;

        private sealed class ZoomPictureBox : PictureBox
        {
            public ZoomPictureBox() { SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        }

        private PointF currentMouseLoc;
        private string hoverText = "";
        private bool isHovering = false;
        private Dictionary<int, SupportCondition> supports;

        private class LineDataCache
        {
            public double[] X, N, Vx, Vy, Mx, My, D_raw, D_disp;
            public double MaxN, MaxVx, MaxVy, MaxMx, MaxMy, MaxD;
        }
        private Dictionary<int, LineDataCache> processedData = new Dictionary<int, LineDataCache>();
        private double maxGlobalDisp = 1e-9;

        public InternalForcesForm(List<Line> lines, Dictionary<int, PointF> nodes, Dictionary<int, int> nodeMap, Dictionary<string, (double[] U, double[] R)> results, Dictionary<int, List<LoadEntry>> lineLoads, string activeGroup, Dictionary<int, SupportCondition> supports)
        {
            this.lines = lines;
            this.nodes = nodes;
            this.supports = supports;
            this.nodeMap = nodeMap;
            this.results = results;
            this.lineLoads = lineLoads;
            this.currentCombo = activeGroup;

            this.Text = "İç Kuvvet ve Deformasyon Analizi";
            this.Size = new Size(1200, 850);
            this.StartPosition = FormStartPosition.CenterParent;

            // --- 1. ÜST KONTROL PANELİ ---
            Panel pnlTop = new Panel { Dock = DockStyle.Top, Height = 75 };
            Label lblCombo = new Label { Text = "Yük Kombinasyonu:", Location = new Point(10, 15), AutoSize = true, Font = new Font(this.Font, FontStyle.Bold) };
            cmbCombo = new ComboBox { Location = new Point(150, 12), Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var k in results.Keys) cmbCombo.Items.Add(k);
            cmbCombo.SelectedItem = currentCombo;
            cmbCombo.SelectedIndexChanged += (s, e) => { currentCombo = cmbCombo.SelectedItem.ToString(); this.Text = $"İç Kuvvet Analizi - {currentCombo}"; RefreshDataAndTable(); };

            Label lblForce = new Label { Text = "Diyagram Tipi:", Location = new Point(400, 15), AutoSize = true, Font = new Font(this.Font, FontStyle.Bold) };
            cmbForceType = new ComboBox { Location = new Point(520, 12), Width = 250, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbForceType.Items.Add("Eksenel Kuvvet (N)");
            cmbForceType.Items.Add("Kesme Kuvveti (Vz) - Kuvvetli Eksen");
            cmbForceType.Items.Add("Kesme Kuvveti (Vy) - Zayıf Eksen");
            cmbForceType.Items.Add("Eğilme Momenti (My) - Kuvvetli Eksen");
            cmbForceType.Items.Add("Eğilme Momenti (Mz) - Zayıf Eksen");
            cmbForceType.Items.Add("Çökme (Global Isı Haritası - D)");
            cmbForceType.Items.Add("Mesnet Tepkileri");
            cmbForceType.SelectedIndex = 3;
            cmbForceType.SelectedIndexChanged += (s, e) => canvas.Invalidate();

            Label lblScale = new Label { Text = "Ölçek (Scale):", Location = new Point(10, 45), AutoSize = true, Font = new Font(this.Font, FontStyle.Bold) };
            numScale = new NumericUpDown { Location = new Point(150, 42), Width = 100, DecimalPlaces = 2, Minimum = 0.01M, Maximum = 10000M, Increment = 0.5M, Value = 1.0M };
            numScale.ValueChanged += (s, e) => canvas.Invalidate();

            // --- YENİ EKLENEN GÖRÜNÜM SEÇENEKLERİ ---
            chkShowNodeIds = new CheckBox { Text = "Node No", Location = new Point(270, 43), AutoSize = true, Checked = true };
            chkShowLineIds = new CheckBox { Text = "Çizgi No", Location = new Point(350, 43), AutoSize = true, Checked = true };
            chkShowMinMax = new CheckBox { Text = "Diyagram Min/Max", Location = new Point(430, 43), AutoSize = true, Checked = true };

            // Ayarları Dosyadan Yükle
            LoadPreferences();

            chkShowNodeIds.CheckedChanged += (s, e) => { SavePreferences(); canvas.Invalidate(); };
            chkShowLineIds.CheckedChanged += (s, e) => { SavePreferences(); canvas.Invalidate(); };
            chkShowMinMax.CheckedChanged += (s, e) => { SavePreferences(); canvas.Invalidate(); };

            Func<ComboBox, int, Button> mkArrow = (cb, x) => new Button { Location = new Point(x, cb.Location.Y - 1), Size = new Size(24, 24), Font = new Font(this.Font.FontFamily, 8f), Tag = cb };
            Button btnComboPrev = mkArrow(cmbCombo, 334); btnComboPrev.Text = "◄";
            Button btnComboNext = mkArrow(cmbCombo, 360); btnComboNext.Text = "►";
            Button btnForcePrev = mkArrow(cmbForceType, 774); btnForcePrev.Text = "◄";
            Button btnForceNext = mkArrow(cmbForceType, 800); btnForceNext.Text = "►";
            Action<ComboBox, int> step = (cb, d) => { int n = cb.Items.Count; if (n == 0) return; int i = cb.SelectedIndex + d; if (i < 0) i = n - 1; else if (i >= n) i = 0; cb.SelectedIndex = i; };
            btnComboPrev.Click += (s, e) => step(cmbCombo, -1);
            btnComboNext.Click += (s, e) => step(cmbCombo, 1);
            btnForcePrev.Click += (s, e) => step(cmbForceType, -1);
            btnForceNext.Click += (s, e) => step(cmbForceType, 1);

            pnlTop.Controls.AddRange(new Control[] { lblCombo, cmbCombo, btnComboPrev, btnComboNext, lblForce, cmbForceType, btnForcePrev, btnForceNext, lblScale, numScale, chkShowNodeIds, chkShowLineIds, chkShowMinMax });

            // --- 2. BÖLME (SPLIT CONTAINER) ---
            SplitContainer split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 500
            };

            // --- 3. ÇİZİM ALANI ---
            canvas = new ZoomPictureBox { Dock = DockStyle.Fill, BackColor = Color.White };
            canvas.Paint += Canvas_Paint;
            canvas.MouseEnter += (s, e) => canvas.Focus();
            canvas.MouseWheel += Canvas_MouseWheel;
            canvas.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Middle)
                {
                    isPanning = true; panStart = e.Location; panOrigin = pan; canvas.Cursor = Cursors.SizeAll;
                }
            };
            canvas.MouseUp += (s, e) => { isPanning = false; canvas.Cursor = Cursors.Default; };
            canvas.DoubleClick += (s, e) => { ZoomExtent(); canvas.Invalidate(); };
            canvas.Resize += (s, e) => { ZoomExtent(); canvas.Invalidate(); };
            canvas.MouseMove += Canvas_MouseMove;
            canvas.MouseLeave += (s, e) => { isHovering = false; canvas.Invalidate(); };

            split.Panel1.Controls.Add(canvas);

            // --- 4. VERİ TABLOSU ---
            dgvTable = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.WhiteSmoke }
            };

            string fUnit = FemSolver.IsImperial ? "kip" : "kN";
            string mUnit = FemSolver.IsImperial ? "kip-ft" : "kNm";
            string dUnit = FemSolver.IsImperial ? "in" : "mm";

            dgvTable.Columns.Add("Line", "Çizgi ID");
            dgvTable.Columns.Add("X", "x (m)");
            dgvTable.Columns.Add("N", $"N ({fUnit})");
            dgvTable.Columns.Add("Vx", $"Vz ({fUnit})");
            dgvTable.Columns.Add("Vy", $"Vy ({fUnit})");
            dgvTable.Columns.Add("Mx", $"My ({mUnit})");
            dgvTable.Columns.Add("My", $"Mz ({mUnit})");
            dgvTable.Columns.Add("D", $"Çökme D ({dUnit})");
            dgvTable.Columns.Add("Ieff", $"Ieff ({(FemSolver.IsImperial ? "in⁴" : "mm⁴")})");

            split.Panel2.Controls.Add(dgvTable);

            this.Controls.Add(split);
            this.Controls.Add(pnlTop);

            this.Load += (s, e) => { RefreshDataAndTable(); ZoomExtent(); };
        }

        // --- AYARLARI SAKLAMA / YÜKLEME ---
        private void SavePreferences()
        {
            try
            {
                System.IO.File.WriteAllText("diagram_settings.txt", $"{chkShowNodeIds.Checked};{chkShowLineIds.Checked};{chkShowMinMax.Checked}");
            }
            catch { }
        }

        private void LoadPreferences()
        {
            try
            {
                if (System.IO.File.Exists("diagram_settings.txt"))
                {
                    var parts = System.IO.File.ReadAllText("diagram_settings.txt").Split(';');
                    if (parts.Length >= 3)
                    {
                        chkShowNodeIds.Checked = bool.Parse(parts[0]);
                        chkShowLineIds.Checked = bool.Parse(parts[1]);
                        chkShowMinMax.Checked = bool.Parse(parts[2]);
                    }
                }
            }
            catch { }
        }

        private void RefreshDataAndTable()
        {
            if (nodes.Count == 0 || lines.Count == 0 || string.IsNullOrEmpty(currentCombo)) return;

            int segments = AnalysisResultCache.Current != null ? AnalysisResultCache.Current.Segments : 20;
            processedData.Clear();
            dgvTable.Rows.Clear();

            var U_combo = results[currentCombo].U;
            double uMult = FemSolver.IsImperial ? 12.0 : 1000.0;
            maxGlobalDisp = 1e-9;

            for (int i = 0; i < U_combo.Length / 3; i++)
            {
                double ux = U_combo[i * 3] * uMult;
                double uy = U_combo[i * 3 + 1] * uMult;
                double mag = Math.Sqrt(ux * ux + uy * uy);
                if (mag > maxGlobalDisp) maxGlobalDisp = mag;
            }

            foreach (var ln in lines)
            {
                // YENİ HALİ: En sona "this.supports" eklendi
                InternalForceCalculator.GetLineDataShared(ln, currentCombo, segments, nodes, nodeMap, lineLoads, results, out double[] X, out double[] My_fr, out double[] Vz_fr, out double[] N, out double[] D, out double[] Mz_fr, out double[] Vy_fr, this.supports);

                double theta = ln.Orientation * Math.PI / 180.0;
                var cache = new LineDataCache { X = X, N = N, Vx = new double[X.Length], Vy = new double[X.Length], Mx = new double[X.Length], My = new double[X.Length], D_raw = D, D_disp = new double[X.Length] };

                double d_A = D[0]; double d_B = D[segments]; double maxRelD = 0;
                double lnLen = Math.Sqrt(Math.Pow(nodes[ln.B].X - nodes[ln.A].X, 2) + Math.Pow(nodes[ln.B].Y - nodes[ln.A].Y, 2));
                string ieffText = lnLen >= 1e-6 ? (InternalForceCalculator.GetEffectiveI(ln, lnLen, out double _) * (FemSolver.IsImperial ? 20736.0 : 1e12)).ToString("0.###E+0") : "";
                for (int i = 0; i < X.Length; i++)
                {
                    // Oryantasyon rotasyonu uyguluyoruz (Vx->Vz ve Mx->My UI uyumu için isimleri koruyoruz)
                    cache.Vx[i] = Vz_fr[i] * Math.Cos(theta) - Vy_fr[i] * Math.Sin(theta);
                    cache.Vy[i] = Vz_fr[i] * Math.Sin(theta) + Vy_fr[i] * Math.Cos(theta);
                    cache.Mx[i] = My_fr[i] * Math.Cos(theta) - Mz_fr[i] * Math.Sin(theta);
                    cache.My[i] = My_fr[i] * Math.Sin(theta) + Mz_fr[i] * Math.Cos(theta);

                    float r = (float)i / segments;

                    // Eksik eksi (-) operatörü düzeltildi
                    double rel_D = D[i] - (d_A + (d_B - d_A) * r);
                    cache.D_disp[i] = rel_D;
                    if (Math.Abs(rel_D) > Math.Abs(maxRelD)) maxRelD = rel_D;

                    dgvTable.Rows.Add(ln.Id, X[i].ToString("0.###"), cache.N[i].ToString("0.###"), cache.Vx[i].ToString("0.###"), cache.Vy[i].ToString("0.###"), cache.Mx[i].ToString("0.###"), cache.My[i].ToString("0.###"), cache.D_disp[i].ToString("0.###"), ieffText);
                }

                cache.MaxN = cache.N.OrderByDescending(v => Math.Abs(v)).First();
                cache.MaxVx = cache.Vx.OrderByDescending(v => Math.Abs(v)).First();
                cache.MaxVy = cache.Vy.OrderByDescending(v => Math.Abs(v)).First();
                cache.MaxMx = cache.Mx.OrderByDescending(v => Math.Abs(v)).First();
                cache.MaxMy = cache.My.OrderByDescending(v => Math.Abs(v)).First();
                cache.MaxD = maxRelD;

                processedData[ln.Id] = cache;
            }
            canvas.Invalidate();
        }

        private PointF WorldToPixel(PointF world)
        {
            return new PointF(pan.X + world.X * zoom, pan.Y - world.Y * zoom);
        }

        private PointF GetNodeScreenLocation(int id)
        {
            PointF pw = nodes[id];
            if (cmbForceType.SelectedIndex == 5 && !string.IsNullOrEmpty(currentCombo))
            {
                double uMult = FemSolver.IsImperial ? 12.0 : 1000.0;
                double ux_mm = results[currentCombo].U[nodeMap[id] * 3] * uMult;
                double uy_mm = results[currentCombo].U[nodeMap[id] * 3 + 1] * uMult;

                float userScale = (float)numScale.Value;
                float maxPixels = 80f * userScale;
                float scalePx = (float)(maxPixels / maxGlobalDisp);
                float scaleWorld = scalePx / zoom;

                pw = new PointF(pw.X + (float)(ux_mm * scaleWorld), pw.Y + (float)(uy_mm * scaleWorld));
            }
            return WorldToPixel(pw);
        }

        private void Canvas_MouseWheel(object sender, MouseEventArgs e)
        {
            float factor = e.Delta > 0 ? 1.15f : 1f / 1.15f;
            float newZoom = Math.Max(0.001f, Math.Min(100000f, zoom * factor));
            factor = newZoom / zoom;
            pan = new PointF(e.X - (e.X - pan.X) * factor, e.Y - (e.Y - pan.Y) * factor);
            zoom = newZoom;
            canvas.Invalidate();
        }

        private void Canvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (isPanning)
            {
                pan = new PointF(panOrigin.X + e.X - panStart.X, panOrigin.Y + e.Y - panStart.Y);
                canvas.Invalidate();
                return;
            }
            currentMouseLoc = e.Location;
            string newHoverText = "";
            int forceType = cmbForceType.SelectedIndex;

            if (forceType < 5 && nodes.Count > 0 && lines.Count > 0 && !string.IsNullOrEmpty(currentCombo))
            {
                foreach (var kv in nodes)
                {
                    PointF screenPt = GetNodeScreenLocation(kv.Key);
                    float dist = (float)Math.Sqrt((screenPt.X - e.X) * (screenPt.X - e.X) + (screenPt.Y - e.Y) * (screenPt.Y - e.Y));
                    if (dist < 12f)
                    {
                        newHoverText = $"Düğüm N{kv.Key}";
                        break;
                    }
                }

                if (string.IsNullOrEmpty(newHoverText))
                {
                    float minDist = float.MaxValue;
                    int closestLineId = -1;
                    float closestT = 0;

                    foreach (var ln in lines)
                    {
                        PointF pA = GetNodeScreenLocation(ln.A);
                        PointF pB = GetNodeScreenLocation(ln.B);

                        float l2 = (pB.X - pA.X) * (pB.X - pA.X) + (pB.Y - pA.Y) * (pB.Y - pA.Y);
                        float t = 0;
                        float dist = 0;

                        if (l2 == 0) dist = (float)Math.Sqrt((e.X - pA.X) * (e.X - pA.X) + (e.Y - pA.Y) * (e.Y - pA.Y));
                        else
                        {
                            t = ((e.X - pA.X) * (pB.X - pA.X) + (e.Y - pA.Y) * (pB.Y - pA.Y)) / l2;
                            t = Math.Max(0, Math.Min(1, t));
                            PointF proj = new PointF(pA.X + t * (pB.X - pA.X), pA.Y + t * (pB.Y - pA.Y));
                            dist = (float)Math.Sqrt((e.X - proj.X) * (e.X - proj.X) + (e.Y - proj.Y) * (e.Y - proj.Y));
                        }

                        if (dist < 12f && dist < minDist)
                        {
                            minDist = dist;
                            closestLineId = ln.Id;
                            closestT = t;
                        }
                    }

                    if (closestLineId != -1 && processedData.ContainsKey(closestLineId))
                    {
                        var cache = processedData[closestLineId];
                        int segments = AnalysisResultCache.Current != null ? AnalysisResultCache.Current.Segments : 20;
                        int idx = (int)Math.Round(closestT * segments);
                        if (idx < 0) idx = 0;
                        if (idx > segments) idx = segments;

                        string fUnit = FemSolver.IsImperial ? "kip" : "kN";
                        string mUnit = FemSolver.IsImperial ? "kip-ft" : "kNm";

                        newHoverText = $"Çizgi L{closestLineId} (x = {cache.X[idx]:0.##} m)";
                        if (forceType == 0) newHoverText += $"\nN: {cache.N[idx]:0.###} {fUnit}";
                        else if (forceType == 1) newHoverText += $"\nVx: {cache.Vx[idx]:0.###} {fUnit}";
                        else if (forceType == 2) newHoverText += $"\nVy: {cache.Vy[idx]:0.###} {fUnit}";
                        else if (forceType == 3) newHoverText += $"\nMx: {cache.Mx[idx]:0.###} {mUnit}";
                        else if (forceType == 4) newHoverText += $"\nMy: {cache.My[idx]:0.###} {mUnit}";
                    }
                }
            }

            if (hoverText != newHoverText)
            {
                hoverText = newHoverText;
                isHovering = !string.IsNullOrEmpty(hoverText);
                canvas.Invalidate();
            }
            else if (isHovering) canvas.Invalidate();
        }

        private void ZoomExtent()
        {
            if (nodes.Count == 0) return;
            var w = canvas.ClientSize.Width;
            var h = canvas.ClientSize.Height;
            float margin = 80f;
            float minX = nodes.Values.Min(v => v.X); float maxX = nodes.Values.Max(v => v.X);
            float minY = nodes.Values.Min(v => v.Y); float maxY = nodes.Values.Max(v => v.Y);
            if (Math.Abs(maxX - minX) < 1e-6f) { minX -= 1; maxX += 1; }
            if (Math.Abs(maxY - minY) < 1e-6f) { minY -= 1; maxY += 1; }
            float sx = (w - 2 * margin) / (maxX - minX);
            float sy = (h - 2 * margin) / (maxY - minY);
            zoom = Math.Max(0.01f, Math.Min(sx, sy));
            float cx = (minX + maxX) / 2f;
            float cy = (minY + maxY) / 2f;
            pan = new PointF(w / 2f - cx * zoom, h / 2f + cy * zoom);
        }

        private void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (nodes.Count == 0 || lines.Count == 0 || processedData.Count == 0) return;

            int forceType = cmbForceType.SelectedIndex;
            float userScale = (float)numScale.Value;
            int segments = AnalysisResultCache.Current != null ? AnalysisResultCache.Current.Segments : 20;

            if (forceType == 5)
            {
                DrawDeformationHeatMap(g, userScale, segments);
            }
            else if (forceType == 6)
            {
                DrawReactions(g, userScale);
            }
            else
            {
                DrawForceDiagrams(g, userScale, forceType, segments);

                foreach (var node in nodes.Values)
                {
                    var p = WorldToPixel(node);
                    g.FillEllipse(Brushes.Black, p.X - 4, p.Y - 4, 8, 8);
                }

                // --- Node Numaraları ---
                if (chkShowNodeIds.Checked)
                {
                    foreach (var kv in nodes)
                    {
                        var p = WorldToPixel(kv.Value);
                        var sz = g.MeasureString(kv.Key.ToString(), this.Font);
                        g.DrawString(kv.Key.ToString(), this.Font, Brushes.DarkBlue, p.X - sz.Width / 2, p.Y - sz.Height / 2 - 12);
                    }
                }

                DrawSupports(g, nodes);
            }

            DrawHoverTooltip(g);
        }

        private void DrawReactions(Graphics g, float userScale)
        {
            using (var penLine = new Pen(Color.Gray, 2f))
                foreach (var ln in lines)
                    if (nodes.ContainsKey(ln.A) && nodes.ContainsKey(ln.B))
                        g.DrawLine(penLine, WorldToPixel(nodes[ln.A]), WorldToPixel(nodes[ln.B]));
            foreach (var kv in nodes)
            {
                var pn = WorldToPixel(kv.Value);
                g.FillEllipse(Brushes.Black, pn.X - 4, pn.Y - 4, 8, 8);
            }
            DrawSupports(g, nodes);

            if (chkShowLineIds.Checked)
                foreach (var ln in lines)
                    if (nodes.ContainsKey(ln.A) && nodes.ContainsKey(ln.B))
                        DrawLineId(g, ln.Id, WorldToPixel(nodes[ln.A]), WorldToPixel(nodes[ln.B]));
            if (chkShowNodeIds.Checked)
                foreach (var kv in nodes)
                {
                    var pn = WorldToPixel(kv.Value);
                    var sz = g.MeasureString(kv.Key.ToString(), this.Font);
                    g.DrawString(kv.Key.ToString(), this.Font, Brushes.DarkBlue, pn.X - sz.Width / 2, pn.Y - sz.Height / 2 - 12);
                }

            if (string.IsNullOrEmpty(currentCombo) || !results.ContainsKey(currentCombo) || supports == null) return;
            double[] R = results[currentCombo].R;
            string fUnit = FemSolver.IsImperial ? "kip" : "kN";
            string mUnit = FemSolver.IsImperial ? "kip-ft" : "kNm";

            double maxF = 1e-12;
            foreach (var kv in supports)
            {
                if (!nodeMap.TryGetValue(kv.Key, out int idx)) continue;
                if (kv.Value.Tx) maxF = Math.Max(maxF, Math.Abs(R[idx * 3]));
                if (kv.Value.Ty) maxF = Math.Max(maxF, Math.Abs(R[idx * 3 + 1]));
            }
            float maxLen = 70f * userScale;
            float minLen = 12f;

            using (var pen = new Pen(Color.Crimson, 2.5f) { CustomEndCap = new System.Drawing.Drawing2D.AdjustableArrowCap(4, 5) })
            using (var brush = new SolidBrush(Color.Crimson))
            {
                foreach (var kv in supports)
                {
                    if (!nodes.TryGetValue(kv.Key, out PointF world) || !nodeMap.TryGetValue(kv.Key, out int idx)) continue;
                    var p = WorldToPixel(world);
                    float y = p.Y + 35f;

                    if (kv.Value.Ty)
                    {
                        double ry = R[idx * 3 + 1];
                        float len = Math.Max(minLen, (float)(Math.Abs(ry) / maxF * maxLen));
                        if (Math.Abs(ry) < 1e-9) len = 0;
                        if (len > 0)
                        {
                            if (ry > 0) g.DrawLine(pen, p.X, y + len, p.X, y);
                            else g.DrawLine(pen, p.X, y, p.X, y + len);
                        }
                        g.DrawString($"Ry = {ry:0.###} {fUnit}", this.Font, brush, p.X + 6, y + len / 2f - 7f);
                        y += Math.Max(len, 14f) + 20f;
                    }
                    if (kv.Value.Tx)
                    {
                        double rx = R[idx * 3];
                        float len = Math.Max(minLen, (float)(Math.Abs(rx) / maxF * maxLen));
                        if (Math.Abs(rx) < 1e-9) len = 0;
                        if (len > 0)
                        {
                            if (rx > 0) g.DrawLine(pen, p.X - len / 2f, y, p.X + len / 2f, y);
                            else g.DrawLine(pen, p.X + len / 2f, y, p.X - len / 2f, y);
                        }
                        g.DrawString($"Rx = {rx:0.###} {fUnit}", this.Font, brush, p.X - len / 2f, y + 4f);
                        y += 28f;
                    }
                    if (kv.Value.Rz)
                    {
                        double rm = R[idx * 3 + 2];
                        if (Math.Abs(rm) >= 1e-9)
                        {
                            float rad = 14f;
                            float cy = y + rad + 2f;
                            // Global eksende pozitif moment saat yonunun tersi (CCW); ekranda Y ters oldugundan sweep isareti tersine cevrilir
                            float start = rm > 0 ? 200f : 340f;
                            float sweep = rm > 0 ? -280f : 280f;
                            g.DrawArc(pen, p.X - rad, cy - rad, 2 * rad, 2 * rad, start, sweep);
                        }
                        g.DrawString($"Mz = {rm:0.###} {mUnit}", this.Font, brush, p.X + 20f, y + 6f);
                    }
                }
            }
        }

        private void DrawLineId(Graphics g, int id, PointF pA, PointF pB)
        {
            var mid = new PointF((pA.X + pB.X) / 2f, (pA.Y + pB.Y) / 2f);
            var idSz = g.MeasureString(id.ToString(), this.Font);
            using (var bg = new SolidBrush(Color.FromArgb(200, Color.White)))
                g.FillRectangle(bg, mid.X - idSz.Width / 2f - 2f, mid.Y - idSz.Height / 2f - 1f, idSz.Width + 4f, idSz.Height + 2f);
            g.DrawString(id.ToString(), this.Font, Brushes.Black, mid.X - idSz.Width / 2f, mid.Y - idSz.Height / 2f);
        }

        private Dictionary<int, PointF> DrawDeformationHeatMap(Graphics g, float userScale, int segments)
        {
            var U_combo = results[currentCombo].U;
            double uMult = FemSolver.IsImperial ? 12.0 : 1000.0;
            double maxDispGlobal = 1e-9;

            for (int i = 0; i < U_combo.Length / 3; i++)
            {
                double ux = U_combo[i * 3] * uMult;
                double uy = U_combo[i * 3 + 1] * uMult;
                double mag = Math.Sqrt(ux * ux + uy * uy);
                if (mag > maxDispGlobal) maxDispGlobal = mag;
            }

            foreach (var ln in lines)
            {
                var cache = processedData[ln.Id];
                var pA_w = nodes[ln.A];
                var pB_w = nodes[ln.B];
                float dx_w = pB_w.X - pA_w.X;
                float dy_w = pB_w.Y - pA_w.Y;
                float L_w = (float)Math.Sqrt(dx_w * dx_w + dy_w * dy_w);
                if (L_w < 1e-5) continue;

                float nx = -dy_w / L_w;
                float ny = dx_w / L_w;

                double ux_A = U_combo[nodeMap[ln.A] * 3] * uMult;
                double uy_A = U_combo[nodeMap[ln.A] * 3 + 1] * uMult;
                double ux_B = U_combo[nodeMap[ln.B] * 3] * uMult;
                double uy_B = U_combo[nodeMap[ln.B] * 3 + 1] * uMult;

                for (int i = 0; i <= segments; i++)
                {
                    float r = (float)i / segments;
                    double rel_D = cache.D_disp[i];
                    double real_ux = ux_A + (ux_B - ux_A) * r + rel_D * nx;
                    double real_uy = uy_A + (uy_B - uy_A) * r + rel_D * ny;
                    double dispMag = Math.Sqrt(real_ux * real_ux + real_uy * real_uy);
                    if (dispMag > maxDispGlobal) maxDispGlobal = dispMag;
                }
            }

            float maxPixels = 80f * userScale;
            float scalePx = (float)(maxPixels / maxDispGlobal);
            float scaleWorld = scalePx / zoom;

            using (var dashedPen = new Pen(Color.LightGray, 2f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
            {
                foreach (var ln in lines) g.DrawLine(dashedPen, WorldToPixel(nodes[ln.A]), WorldToPixel(nodes[ln.B]));
            }
            foreach (var node in nodes.Values) g.FillEllipse(Brushes.LightGray, WorldToPixel(node).X - 4, WorldToPixel(node).Y - 4, 8, 8);

            var displacedNodesWorld = new Dictionary<int, PointF>();
            var displacedNodesPx = new Dictionary<int, PointF>();
            foreach (var kv in nodes)
            {
                int id = kv.Key;
                double ux_mm = U_combo[nodeMap[id] * 3] * uMult;
                double uy_mm = U_combo[nodeMap[id] * 3 + 1] * uMult;
                float x_def_w = kv.Value.X + (float)(ux_mm * scaleWorld);
                float y_def_w = kv.Value.Y + (float)(uy_mm * scaleWorld);
                displacedNodesWorld[id] = new PointF(x_def_w, y_def_w);
                displacedNodesPx[id] = WorldToPixel(new PointF(x_def_w, y_def_w));
            }

            foreach (var ln in lines)
            {
                var cache = processedData[ln.Id];
                var pA_w = nodes[ln.A];
                var pB_w = nodes[ln.B];
                float dx_w = pB_w.X - pA_w.X;
                float dy_w = pB_w.Y - pA_w.Y;
                float L_w = (float)Math.Sqrt(dx_w * dx_w + dy_w * dy_w);
                if (L_w < 1e-5) continue;

                float nx = -dy_w / L_w;
                float ny = dx_w / L_w;

                double ux_A = U_combo[nodeMap[ln.A] * 3] * uMult;
                double uy_A = U_combo[nodeMap[ln.A] * 3 + 1] * uMult;
                double ux_B = U_combo[nodeMap[ln.B] * 3] * uMult;
                double uy_B = U_combo[nodeMap[ln.B] * 3 + 1] * uMult;

                PointF defA_px = displacedNodesPx[ln.A];
                PointF defB_px = displacedNodesPx[ln.B];

                for (int i = 0; i < segments; i++)
                {
                    float r1 = (float)i / segments;
                    float r2 = (float)(i + 1) / segments;

                    double rel_D1 = cache.D_disp[i];
                    double rel_D2 = cache.D_disp[i + 1];

                    double real_ux1 = ux_A + (ux_B - ux_A) * r1 + rel_D1 * nx;
                    double real_uy1 = uy_A + (uy_B - uy_A) * r1 + rel_D1 * ny;
                    double dispMag1 = Math.Sqrt(real_ux1 * real_ux1 + real_uy1 * real_uy1);

                    double real_ux2 = ux_A + (ux_B - ux_A) * r2 + rel_D2 * nx;
                    double real_uy2 = uy_A + (uy_B - uy_A) * r2 + rel_D2 * ny;
                    double dispMag2 = Math.Sqrt(real_ux2 * real_ux2 + real_uy2 * real_uy2);

                    double avgDisp = (dispMag1 + dispMag2) / 2.0;
                    double ratio = avgDisp / maxDispGlobal;

                    float shiftX1_px = (float)(rel_D1 * nx * scalePx);
                    float shiftY1_px = -(float)(rel_D1 * ny * scalePx);
                    float shiftX2_px = (float)(rel_D2 * nx * scalePx);
                    float shiftY2_px = -(float)(rel_D2 * ny * scalePx);

                    float x_interp1 = defA_px.X + (defB_px.X - defA_px.X) * r1;
                    float y_interp1 = defA_px.Y + (defB_px.Y - defA_px.Y) * r1;
                    float x_interp2 = defA_px.X + (defB_px.X - defA_px.X) * r2;
                    float y_interp2 = defA_px.Y + (defB_px.Y - defA_px.Y) * r2;

                    PointF px1 = new PointF(x_interp1 + shiftX1_px, y_interp1 + shiftY1_px);
                    PointF px2 = new PointF(x_interp2 + shiftX2_px, y_interp2 + shiftY2_px);

                    using (var pen = new Pen(GetHeatMapColor(ratio), 5f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                    {
                        g.DrawLine(pen, px1, px2);
                    }
                }

                // --- Çizgi No (Çökme Diyagramı İçin) ---
                if (chkShowLineIds.Checked)
                {
                    DrawLineId(g, ln.Id, defA_px, defB_px);
                }
            }

            foreach (var kv in displacedNodesPx)
            {
                int id = kv.Key;
                var p_px = kv.Value;
                g.FillEllipse(Brushes.Red, p_px.X - 5, p_px.Y - 5, 10, 10);

                double ux_mm = U_combo[nodeMap[id] * 3] * uMult;
                double uy_mm = U_combo[nodeMap[id] * 3 + 1] * uMult;

                if (Math.Abs(ux_mm) > 1e-4 || Math.Abs(uy_mm) > 1e-4)
                {
                    string lbl = chkShowNodeIds.Checked ? $"N{id} ({ux_mm:0.##}, {uy_mm:0.##})" : $"({ux_mm:0.##}, {uy_mm:0.##})";
                    var tSz = g.MeasureString(lbl, this.Font);
                    float drawX = p_px.X - tSz.Width - 10f;
                    float drawY = p_px.Y - tSz.Height / 2f;

                    using (var bgBrush = new SolidBrush(Color.FromArgb(220, Color.White)))
                        g.FillRectangle(bgBrush, drawX - 2, drawY - 2, tSz.Width + 4, tSz.Height + 4);

                    g.DrawString(lbl, this.Font, Brushes.DarkRed, drawX, drawY);
                }
                else if (chkShowNodeIds.Checked)
                {
                    string lbl = $"N{id}";
                    var tSz = g.MeasureString(lbl, this.Font);
                    g.DrawString(lbl, this.Font, Brushes.DarkRed, p_px.X - tSz.Width - 10f, p_px.Y - tSz.Height / 2f);
                }
            }

            DrawHeatMapLegend(g, maxDispGlobal);
            DrawSupports(g, displacedNodesWorld);
            return displacedNodesWorld;
        }

        private Color GetHeatMapColor(double ratio)
        {
            ratio = Math.Max(0, Math.Min(1, ratio));
            int r = 0, g = 0, b = 0;
            if (ratio < 0.25) { r = 0; g = (int)(255 * (ratio / 0.25)); b = 255; }
            else if (ratio < 0.5) { r = 0; g = 255; b = (int)(255 * (1 - (ratio - 0.25) / 0.25)); }
            else if (ratio < 0.75) { r = (int)(255 * ((ratio - 0.5) / 0.25)); g = 255; b = 0; }
            else { r = 255; g = (int)(255 * (1 - (ratio - 0.75) / 0.25)); b = 0; }
            return Color.FromArgb(255, r, g, b);
        }

        private void DrawHeatMapLegend(Graphics g, double maxDispGlobal)
        {
            int x = 20, y = 100, width = 20, height = 200;
            for (int i = 0; i < height; i++)
            {
                double ratio = 1.0 - (double)i / height;
                using (var pen = new Pen(GetHeatMapColor(ratio))) g.DrawLine(pen, x, y + i, x + width, y + i);
            }
            g.DrawRectangle(Pens.Black, x, y, width, height);
            string unit = FemSolver.IsImperial ? "in" : "mm";
            g.DrawString($"{maxDispGlobal:0.###} {unit}", this.Font, Brushes.Black, x + width + 5, y - 5);
            g.DrawString($"{(maxDispGlobal / 2.0):0.###} {unit}", this.Font, Brushes.Black, x + width + 5, y + height / 2 - 5);
            g.DrawString($"0 {unit}", this.Font, Brushes.Black, x + width + 5, y + height - 10);
            g.DrawString("GLOBAL ÇÖKME SKALASI", new Font(this.Font, FontStyle.Bold), Brushes.Black, x, y - 25);
        }

        private void DrawForceDiagrams(Graphics g, float userScale, int forceType, int segments)
        {
            double maxVal = 1e-6;
            foreach (var ln in lines)
            {
                var data = processedData[ln.Id];
                double[] targetData = forceType == 0 ? data.N : (forceType == 1 ? data.Vx : (forceType == 2 ? data.Vy : (forceType == 3 ? data.Mx : data.My)));
                foreach (var val in targetData) if (Math.Abs(val) > maxVal) maxVal = Math.Abs(val);
            }
            float maxDiagHeight = 70f;
            float dirMult = (forceType == 3 || forceType == 4) ? 1f : -1f;

            foreach (var ln in lines)
            {
                var pA = WorldToPixel(nodes[ln.A]);
                var pB = WorldToPixel(nodes[ln.B]);
                float dx = pB.X - pA.X;
                float dy = pB.Y - pA.Y;
                float L_px = (float)Math.Sqrt(dx * dx + dy * dy);
                if (L_px < 1e-3) continue;
                float nx = -dy / L_px;
                float ny = dx / L_px;

                var cache = processedData[ln.Id];
                double[] targetData = forceType == 0 ? cache.N : (forceType == 1 ? cache.Vx : (forceType == 2 ? cache.Vy : (forceType == 3 ? cache.Mx : cache.My)));

                double maxInLine = double.MinValue;
                double minInLine = double.MaxValue;
                int maxIdx = 0, minIdx = 0;

                for (int i = 0; i < segments; i++)
                {
                    float px1 = pA.X + dx * i / segments;
                    float py1 = pA.Y + dy * i / segments;
                    float px2 = pA.X + dx * (i + 1) / segments;
                    float py2 = pA.Y + dy * (i + 1) / segments;

                    float off1 = (float)(dirMult * targetData[i] / maxVal) * maxDiagHeight * userScale;
                    float off2 = (float)(dirMult * targetData[i + 1] / maxVal) * maxDiagHeight * userScale;

                    PointF[] poly = new PointF[] { new PointF(px1, py1), new PointF(px1 + nx * off1, py1 + ny * off1), new PointF(px2 + nx * off2, py2 + ny * off2), new PointF(px2, py2) };
                    double avgVal = (targetData[i] + targetData[i + 1]) / 2.0;
                    Color fillColor = avgVal >= 0 ? Color.FromArgb(120, 100, 150, 255) : Color.FromArgb(120, 255, 100, 100);
                    g.FillPolygon(new SolidBrush(fillColor), poly);
                    g.DrawPolygon(Pens.SlateGray, poly);
                }

                g.DrawLine(new Pen(Color.Black, 2f), pA, pB);

                // --- Çizgi No (Diyagramlarda) ---
                if (chkShowLineIds.Checked)
                {
                    DrawLineId(g, ln.Id, pA, pB);
                }

                // --- Min/Max Noktaları (Diyagramlarda) ---
                if (chkShowMinMax.Checked && Math.Abs(maxVal) > 1e-6)
                {
                    for (int i = 0; i <= segments; i++)
                    {
                        if (targetData[i] > maxInLine) { maxInLine = targetData[i]; maxIdx = i; }
                        if (targetData[i] < minInLine) { minInLine = targetData[i]; minIdx = i; }
                    }

                    if (maxInLine > 1e-4) DrawMinMaxText(g, maxIdx, maxInLine, pA, dx, dy, segments, nx, ny, dirMult, maxVal, maxDiagHeight, userScale);
                    if (minInLine < -1e-4) DrawMinMaxText(g, minIdx, minInLine, pA, dx, dy, segments, nx, ny, dirMult, maxVal, maxDiagHeight, userScale);
                }
            }
        }

        private void DrawMinMaxText(Graphics g, int idx, double val, PointF pA, float dx, float dy, int segments, float nx, float ny, float dirMult, double maxVal, float maxDiagHeight, float userScale)
        {
            float px = pA.X + dx * idx / segments;
            float py = pA.Y + dy * idx / segments;
            float off = (float)(dirMult * val / maxVal) * maxDiagHeight * userScale;
            PointF pt = new PointF(px + nx * off, py + ny * off);

            string txt = val.ToString("0.###");
            var tSz = g.MeasureString(txt, this.Font);
            float pushDir = off >= 0 ? 1f : -1f;

            float drawX = pt.X + nx * pushDir * 12f - tSz.Width / 2f;
            float drawY = pt.Y + ny * pushDir * 12f - tSz.Height / 2f;

            using (var textBgBrush = new SolidBrush(Color.FromArgb(180, Color.White)))
                g.FillRectangle(textBgBrush, drawX - 2, drawY - 1, tSz.Width + 4, tSz.Height + 2);

            g.DrawString(txt, this.Font, Brushes.Black, drawX, drawY);

            using (var dashPen = new Pen(Color.Gray, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                g.DrawLine(dashPen, new PointF(px, py), pt);
        }

        private void DrawSupports(Graphics g, Dictionary<int, PointF> targetNodes)
        {
            if (AnalysisResultCache.Current != null && AnalysisResultCache.Current.Supports != null)
            {
                foreach (var kv in AnalysisResultCache.Current.Supports)
                {
                    if (targetNodes.TryGetValue(kv.Key, out PointF nodePt))
                    {
                        var p = WorldToPixel(nodePt);
                        float apexY = p.Y + 6f; float triH = 12f; float halfBase = 10f;
                        SupportCondition st = kv.Value;

                        // Yeni Bool mantığı ile mesnet tiplerini belirliyoruz
                        bool isFixed = st.Tx && st.Ty && st.Rz;
                        bool isPin = st.Tx && st.Ty && !st.Rz;
                        bool isRollerY = !st.Tx && st.Ty && !st.Rz;
                        bool isRollerX = st.Tx && !st.Ty && !st.Rz;

                        // RollerY, Pin veya Fixed için standart dikey üçgen
                        if (isFixed || isPin || isRollerY)
                        {
                            var pts = new PointF[] { new PointF(p.X, apexY), new PointF(p.X + halfBase, apexY + triH), new PointF(p.X - halfBase, apexY + triH) };
                            using (var brushSup = new SolidBrush(Color.Gray)) g.FillPolygon(brushSup, pts);
                            using (var penSup = new Pen(Color.Black, 1f)) g.DrawPolygon(penSup, pts);

                            if (isRollerY)
                            {
                                using (var penLine = new Pen(Color.Black, 3f)) g.DrawLine(penLine, p.X - halfBase - 6f, apexY + triH + 3f, p.X + halfBase + 6f, apexY + triH + 3f);
                            }
                            else if (isFixed)
                            {
                                using (var penLine = new Pen(Color.Black, 4f)) g.DrawLine(penLine, p.X - halfBase - 4f, apexY + triH + 2f, p.X + halfBase + 4f, apexY + triH + 2f);
                            }
                        }
                        // RollerX için yatay üçgen
                        else if (isRollerX)
                        {
                            float apexX = p.X - 6f; float triW = 12f; float halfBaseX = 10f;
                            var ptsX = new PointF[] { new PointF(apexX, p.Y), new PointF(apexX - triW, p.Y + halfBaseX), new PointF(apexX - triW, p.Y - halfBaseX) };
                            using (var brushSupX = new SolidBrush(Color.Gray)) g.FillPolygon(brushSupX, ptsX);
                            using (var penSupX = new Pen(Color.Black, 1f)) g.DrawPolygon(penSupX, ptsX);
                            using (var penLine = new Pen(Color.Black, 3f)) g.DrawLine(penLine, apexX - triW - 3f, p.Y - halfBaseX - 6f, apexX - triW - 3f, p.Y + halfBaseX + 6f);
                        }
                        // Eğer özel, standart dışı bir seçim yapıldıysa (sadece dönme tutulu vb.) genel bir işaret koy
                        else if (st.Tx || st.Ty || st.Rz)
                        {
                            using (var brushSup = new SolidBrush(Color.Purple)) g.FillRectangle(brushSup, p.X - 6, p.Y + 4, 12, 12);
                            using (var penSup = new Pen(Color.Black, 1f)) g.DrawRectangle(penSup, p.X - 6, p.Y + 4, 12, 12);
                        }
                    }
                }
            }
        }

        private void DrawHoverTooltip(Graphics g)
        {
            if (isHovering && !string.IsNullOrEmpty(hoverText))
            {
                var tSz = g.MeasureString(hoverText, this.Font);
                float drawX = currentMouseLoc.X + 15f;
                float drawY = currentMouseLoc.Y - 10f - tSz.Height;
                if (drawX + tSz.Width + 10 > canvas.Width) drawX = currentMouseLoc.X - 10f - tSz.Width;
                if (drawY < 0) drawY = currentMouseLoc.Y + 15f;

                using (var bgBrush = new SolidBrush(Color.FromArgb(230, 255, 255, 200)))
                {
                    g.FillRectangle(bgBrush, drawX, drawY, tSz.Width + 6, tSz.Height + 6);
                    g.DrawRectangle(Pens.Black, drawX, drawY, tSz.Width + 6, tSz.Height + 6);
                }
                using (Font boldFont = new Font(this.Font, FontStyle.Bold))
                {
                    g.DrawString(hoverText, boldFont, Brushes.Black, drawX + 3, drawY + 3);
                }
            }
        }
    }
}
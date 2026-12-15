using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using FreeBodySolver.Core;
using FreeBodySolver.Design;
using FreeBodySolver.Design.Eurocode;
using FreeBodySolver.Models;
using FreeBodySolver.Sections;
using FreeBodySolver.Solver;
using FreeBodySolver.Solver.Core;
using iText = iTextSharp.text;
using iPdf = iTextSharp.text.pdf;

namespace FreeBodySolver.UI
{
    // Eurocode (EN 1993-1-3 effective-width method) design check for lipped C and U sections.
    public class EurocodeDesignCheckForm : Form
    {
        class Station
        {
            public double X, N, My, Mz, Vy, Vz;          // model units
            public double SiN, SiMy, SiMz, SiVy, SiVz;   // N, N*mm
            public double Dcr; public string Combo = "-", Gov = "-", Dem = "-", CapTxt = "-", CompPart = "-";
        }

        class LineRow
        {
            public Line Ln; public string SectionName = "-", MaterialName = "-", Skip;
            public EcCapacity Cap; public Station[] St;
            public double MaxDcr = -1; public int Worst; public string GovCheck = "-", GovCombo = "-";
        }

        readonly DesignCheckContext ctx;
        readonly List<LineRow> rows = new List<LineRow>();
        readonly bool imperial = FemSolver.IsImperial;
        readonly double fMul, lMul, mMul;
        readonly string uF, uM, uL;
        ComboBox cmbLine;
        DataGridView gridResults;
        PictureBox diagramCanvas;
        CheckBox chkShowNodeIds, chkShowLineIds;
        bool panning, panMoved, diagSelected;
        Point panStart;
        float viewZoom = 1f; PointF viewPan = PointF.Empty;
        string modelName = "";

        public EurocodeDesignCheckForm(DesignCheckContext context)
        {
            ctx = context;
            fMul = imperial ? 4448.22 : 1000.0; lMul = imperial ? 304.8 : 1000.0; mMul = fMul * lMul;
            uF = imperial ? "kip" : "kN"; uM = imperial ? "kip-ft" : "kN-m"; uL = imperial ? "ft" : "m";

            var cache = AnalysisResultCache.Current;
            if (cache == null)
            {
                MessageBox.Show("Lütfen önce 'Analiz Yap (Static)' butonuna basarak iç kuvvetleri hesaplatın.", "Analiz Eksik", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Load += (s, e) => Close(); return;
            }

            ComputeAll();
            Text = "Eurocode EN 1993-1-3 Tasarım Kontrolü | Model: " + cache.ModelName + " | Analiz Tarihi: " + cache.AnalysisTime.ToString("dd.MM.yyyy HH:mm");
            Size = new Size(1220, 750); StartPosition = FormStartPosition.CenterParent;
            BuildUi();
            CalculateAndDisplay();
        }

        public void RunPdfExport() { ExportReport(true); }

        void BuildUi()
        {
            var bold = new System.Drawing.Font(Font, FontStyle.Bold);
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 45 };
            var lblSelect = new Label { Text = "İncelenecek Çizgi:", Location = new Point(10, 15), AutoSize = true, Font = bold };
            cmbLine = new ComboBox { Location = new Point(130, 12), Width = 350, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var r in rows) cmbLine.Items.Add("Çizgi " + r.Ln.Id + " (Node " + r.Ln.A + " -> " + r.Ln.B + ") - Kesit: " + r.Ln.SectionName);
            if (cmbLine.Items.Count > 0)
            {
                int worst = 0;
                for (int i = 1; i < rows.Count; i++) if (rows[i].MaxDcr > rows[worst].MaxDcr) worst = i;
                cmbLine.SelectedIndex = worst;
            }
            cmbLine.SelectedIndexChanged += (s, e) => CalculateAndDisplay();
            pnlTop.Controls.Add(lblSelect); pnlTop.Controls.Add(cmbLine);

            var btnExportPdf = new Button { Text = "Rapor Al (PDF)", Location = new Point(500, 10), Width = 120, Height = 28, BackColor = Color.OrangeRed, ForeColor = Color.White, Font = bold };
            btnExportPdf.Click += (s, e) => ExportReport(false);
            pnlTop.Controls.Add(btnExportPdf);
            var btnSegDetail = new Button { Text = "Segment Detail", Location = new Point(630, 10), Width = 120, Height = 28, BackColor = Color.SteelBlue, ForeColor = Color.White, Font = bold };
            btnSegDetail.Click += (s, e) => ShowSegmentDetail();
            pnlTop.Controls.Add(btnSegDetail);
            var btnAlt = new Button { Text = "Kesit Alternatifleri", Location = new Point(1030, 10), Width = 150, Height = 28, BackColor = Color.SeaGreen, ForeColor = Color.White, Font = bold };
            btnAlt.Click += (s, e) => ShowSectionAlternatives();
            pnlTop.Controls.Add(btnAlt);

            chkShowNodeIds = new CheckBox { Text = "Node No Göster", Location = new Point(770, 15), AutoSize = true, Checked = true, Font = bold };
            chkShowNodeIds.CheckedChanged += (s, e) => diagramCanvas.Invalidate();
            chkShowLineIds = new CheckBox { Text = "Çizgi No Göster", Location = new Point(910, 15), AutoSize = true, Checked = true, Font = bold };
            chkShowLineIds.CheckedChanged += (s, e) => diagramCanvas.Invalidate();
            pnlTop.Controls.Add(chkShowNodeIds); pnlTop.Controls.Add(chkShowLineIds);

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 300 };
            gridResults = new DataGridView { Dock = DockStyle.Fill, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, AllowUserToAddRows = false, ReadOnly = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false };
            gridResults.Columns.Add("Seg", "Segment (" + uL + ")");
            gridResults.Columns.Add("Combo", "Kritik Komb.");
            gridResults.Columns.Add("Demand", "İç Kuvvetler (N, My, Mz, Vy, Vz)");
            gridResults.Columns.Add("CompPart", "Basınç Bölgesi");
            gridResults.Columns.Add("Capacity", "Kapasiteler (Nt,Rd/Nc,Rd, My,Rd, Mz,Rd, Vy,Rd, Vz,Rd)");
            gridResults.Columns.Add("Formula", "Eurocode Kontrolü");
            gridResults.Columns.Add("DCR", "DCR");

            diagramCanvas = new PictureBox { Dock = DockStyle.Fill, BackColor = Color.White };
            diagramCanvas.Paint += DiagramCanvas_Paint; diagramCanvas.Resize += (s, e) => diagramCanvas.Invalidate();
            diagramCanvas.MouseEnter += (s, e) => diagramCanvas.Focus();
            diagramCanvas.MouseWheel += (s, e) =>
            {
                float f = e.Delta > 0 ? 1.15f : 1f / 1.15f;
                float nz = Math.Max(0.05f, Math.Min(viewZoom * f, 200f));
                f = nz / viewZoom;
                viewPan = new PointF(e.X - (e.X - viewPan.X) * f, e.Y - (e.Y - viewPan.Y) * f);
                viewZoom = nz;
                diagramCanvas.Invalidate();
            };
            diagramCanvas.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) OpenWorstSegmentAt(e.Location, false); else if (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Right) { panning = true; panMoved = false; panStart = e.Location; } };
            diagramCanvas.MouseMove += (s, e) => { if (panning) { if (Math.Abs(e.X - panStart.X) + Math.Abs(e.Y - panStart.Y) > 3) { panMoved = true; diagramCanvas.Cursor = Cursors.SizeAll; } if (panMoved) { viewPan = new PointF(viewPan.X + e.X - panStart.X, viewPan.Y + e.Y - panStart.Y); panStart = e.Location; diagramCanvas.Invalidate(); } } };
            diagramCanvas.MouseUp += (s, e) =>
            {
                panning = false; diagramCanvas.Cursor = Cursors.Default;
                if (e.Button == MouseButtons.Right && !panMoved) OpenWorstSegmentAt(e.Location, true);
            };
            diagramCanvas.DoubleClick += (s, e) => { viewZoom = 1f; viewPan = PointF.Empty; diagramCanvas.Invalidate(); };

            split.Panel1.Controls.Add(gridResults); split.Panel2.Controls.Add(diagramCanvas);
            Controls.Add(split); Controls.Add(pnlTop);
        }

        static string Num(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        static string N2(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        // ---- calculation ----------------------------------------------------------------
        void ComputeAll()
        {
            var cache = AnalysisResultCache.Current;
            var materials = MaterialDatabase.LoadMaterials();
            var capCache = new Dictionary<string, EcCapacity>();
            var grossCache = new Dictionary<string, EcGross>();
            if (cache != null) modelName = cache.ModelName ?? "";

            foreach (var ln in ctx.Lines.OrderBy(l => l.Id))
            {
                var row = new LineRow { Ln = ln };
                rows.Add(row);
                if (string.IsNullOrEmpty(ln.SectionName) || !ctx.ProfileProps.ContainsKey(ln.SectionName)) { row.Skip = "No section assigned"; continue; }
                var p = ctx.ProfileProps[ln.SectionName]; row.SectionName = p.Name;
                var mat = p.ResolveMaterial(materials, ln.MaterialName);
                if (mat == null) { row.Skip = "No material assigned"; continue; }
                row.MaterialName = mat.Name;
                if (p.ShapeType != "Lipped C Shape" && p.ShapeType != "U Shape") { row.Skip = "Effective-area method (EN 1993-1-3) is implemented for C / U sections only"; continue; }
                if (cache == null || !cache.LineResults.ContainsKey(ln.Id)) { row.Skip = "No analysis results"; continue; }
                var combos = cache.LineResults[ln.Id].Keys.Where(k => k.StartsWith("EC ")).ToList();
                if (combos.Count == 0) { row.Skip = "No Eurocode (EN 1990) combinations - re-run the analysis"; continue; }

                EcSectionInput sec; EcCapacity cap;
                try { cap = BuildCapacity(ln, p, mat, capCache, grossCache, out sec); }
                catch (Exception ex) { row.Skip = "Capacity error: " + ex.Message; continue; }
                row.Cap = cap;

                double th = ln.Orientation * Math.PI / 180.0, cs = Math.Cos(th), sn = Math.Sin(th);
                int segs = cache.Segments;
                row.St = new Station[segs + 1];
                for (int i = 0; i <= segs; i++)
                {
                    var s = new Station();
                    foreach (var cn in combos)
                    {
                        var d = cache.LineResults[ln.Id][cn];
                        if (i >= d.N.Length) continue;
                        double mz = d.Mz != null ? d.Mz[i] : 0.0, vy = d.Vy != null ? d.Vy[i] : 0.0;
                        double myS = d.M[i] * cs - mz * sn, mzS = d.M[i] * sn + mz * cs;
                        double vzS = d.V[i] * cs - vy * sn, vyS = d.V[i] * sn + vy * cs;
                        var res = EcDesign.Check(cap, d.N[i] * fMul, myS * mMul, mzS * mMul, vzS * fMul, vyS * fMul, false);
                        if (res.Dcr >= s.Dcr || s.Combo == "-")
                        {
                            s.Dcr = res.Dcr; s.Combo = cn; s.Gov = res.Gov;
                            s.N = d.N[i]; s.My = myS; s.Mz = mzS; s.Vy = vyS; s.Vz = vzS;
                            s.SiN = d.N[i] * fMul; s.SiMy = myS * mMul; s.SiMz = mzS * mMul; s.SiVy = vyS * fMul; s.SiVz = vzS * fMul;
                            s.Dem = "N:" + N2(s.N) + ", My:" + N2(myS) + ", Mz:" + N2(mzS) + ", Vy:" + N2(vyS) + ", Vz:" + N2(vzS);
                            bool tens = s.SiN > 1e-9;
                            s.CapTxt = (tens ? "Nt,Rd:" + N2(cap.NtRd / fMul) : "Nc,Rd:" + N2(cap.NcRd / fMul)) +
                                ", My,Rd:" + N2((myS >= 0 ? cap.MyRdTop : cap.MyRdBot) / mMul) +
                                ", Mz,Rd:" + N2(((mzS < 0 || sec.IsDouble) ? cap.MzRdTips : cap.MzRdWeb) / mMul) +
                                ", Vy,Rd:" + N2(cap.VyRd / fMul) + ", Vz,Rd:" + N2(cap.VzRd / fMul);
                            if (Math.Abs(myS) > 1e-4 || Math.Abs(mzS) > 1e-4)
                                s.CompPart = Math.Abs(myS) >= Math.Abs(mzS) ? (myS > 0 ? "Top Flange" : "Bottom Flange") : (mzS < 0 ? (sec.IsLippedC ? "Lip" : "Flange Tips") : "Web");
                        }
                    }
                    s.X = (i < cache.LineResults[ln.Id][combos[0]].X.Length) ? cache.LineResults[ln.Id][combos[0]].X[i] : 0;
                    row.St[i] = s;
                    if (s.Dcr > row.MaxDcr) { row.MaxDcr = s.Dcr; row.Worst = i; row.GovCheck = s.Gov; row.GovCombo = s.Combo; }
                }
            }
        }

        EcCapacity BuildCapacity(Line ln, SectionProfile p, MaterialProfile mat, Dictionary<string, EcCapacity> capCache, Dictionary<string, EcGross> grossCache, out EcSectionInput sec)
        {
            sec = new EcSectionInput
            {
                IsLippedC = p.ShapeType == "Lipped C Shape", IsDouble = p.IsDoubleProfile, A = p.A, B = p.B, C = p.C, T = p.t, R = p.R,
                MirrorOffset = p.MirrorOffset, Fy = mat.Fy, E = p.MaterialE > 0 ? p.MaterialE : 210000.0
            };
            EcGross g;
            if (!grossCache.TryGetValue(p.Name, out g)) { g = BuildGross(p); grossCache[p.Name] = g; }

            double lTot = LineLength(ln);
            var len = new EcLengths
            {
                Ly = (ln.Ly == -1 ? lTot : ln.Ly) * ln.Ky * lMul,
                Lz = (ln.Lz == -1 ? lTot : ln.Lz) * ln.Kz * lMul,
                LtTop = (ln.Lt == -1 ? lTot : ln.Lt) * ln.Kt * lMul,
                LtBot = (ln.LtBot == -1 ? lTot : ln.LtBot) * ln.KtBot * lMul
            };
            string key = p.Name + "|" + mat.Name + "|" + len.Ly.ToString("F2") + "|" + len.Lz.ToString("F2") + "|" + len.LtTop.ToString("F2") + "|" + len.LtBot.ToString("F2");
            EcCapacity cap;
            if (!capCache.TryGetValue(key, out cap)) { cap = EcDesign.Capacity(sec, g, len); capCache[key] = cap; }
            return cap;
        }

        double ComputeMaxDcrForProfile(Line ln, SectionProfile p, MaterialProfile mat, Dictionary<string, EcCapacity> capCache, Dictionary<string, EcGross> grossCache, out string note)
        {
            note = "";
            var cache = AnalysisResultCache.Current;
            if (p.ShapeType != "Lipped C Shape" && p.ShapeType != "U Shape") { note = "Yalnızca C / U kesitler"; return -1; }
            if (!cache.LineResults.ContainsKey(ln.Id)) { note = "Analiz sonucu yok"; return -1; }
            var combos = cache.LineResults[ln.Id].Keys.Where(k => k.StartsWith("EC ")).ToList();
            if (combos.Count == 0) { note = "EC kombinasyonu yok"; return -1; }

            EcSectionInput sec;
            var cap = BuildCapacity(ln, p, mat, capCache, grossCache, out sec);
            double th = ln.Orientation * Math.PI / 180.0, cs = Math.Cos(th), sn = Math.Sin(th);
            double maxDcr = 0;
            for (int i = 0; i <= cache.Segments; i++)
                foreach (var cn in combos)
                {
                    var d = cache.LineResults[ln.Id][cn];
                    if (i >= d.N.Length) continue;
                    double mz = d.Mz != null ? d.Mz[i] : 0.0, vy = d.Vy != null ? d.Vy[i] : 0.0;
                    double myS = d.M[i] * cs - mz * sn, mzS = d.M[i] * sn + mz * cs;
                    double vzS = d.V[i] * cs - vy * sn, vyS = d.V[i] * sn + vy * cs;
                    double dcr = EcDesign.Check(cap, d.N[i] * fMul, myS * mMul, mzS * mMul, vzS * fMul, vyS * fMul, false).Dcr;
                    if (dcr > maxDcr) maxDcr = dcr;
                }
            return maxDcr;
        }

        void ShowSectionAlternatives()
        {
            var cur = CurrentLine();
            if (cur == null) return;
            var ln = cur.Ln;
            var materials = MaterialDatabase.LoadMaterials();
            SectionProfile curProfile;
            ctx.ProfileProps.TryGetValue(ln.SectionName ?? "", out curProfile);
            var material = curProfile != null ? curProfile.ResolveMaterial(materials, ln.MaterialName) : materials.FirstOrDefault(m => m.Name == ln.MaterialName);
            if (material == null) { MessageBox.Show("Seçili çizgiye malzeme atanmamış / bulunamadı.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            string wUnit = imperial ? "kip/ft" : "kN/m";
            var res = new List<Tuple<SectionProfile, double, double, string>>();
            var capCache = new Dictionary<string, EcCapacity>();
            var grossCache = new Dictionary<string, EcGross>();
            Cursor = Cursors.WaitCursor;
            try
            {
                var altSource = ctx.AlternativeProfiles != null && ctx.AlternativeProfiles.Count > 0 ? (IEnumerable<SectionProfile>)ctx.AlternativeProfiles : ctx.ProfileProps.Values;
                foreach (var p in altSource.OrderBy(x => x.Name))
                {
                    double density = p.MaterialDensity > 0 ? p.MaterialDensity : 7850.0;
                    double w = p.GrossArea * 1e-6 * density * 9.80665 / 1000.0;
                    if (imperial) w *= 0.0685218;
                    string note; double dcr;
                    try { dcr = ComputeMaxDcrForProfile(ln, p, material, capCache, grossCache, out note); }
                    catch (Exception ex) { dcr = -1; note = "Hesaplanamadı: " + ex.Message; }
                    res.Add(Tuple.Create(p, dcr, w, note));
                }
            }
            finally { Cursor = Cursors.Default; }

            var dlg = new Form { Text = "Kesit Alternatifleri (Eurocode) | Çizgi " + ln.Id + " | Mevcut kesit: " + ln.SectionName + " | Malzeme: " + ln.MaterialName, Size = new Size(760, 560), StartPosition = FormStartPosition.CenterParent };
            var grid = new DataGridView { Dock = DockStyle.Fill, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, AllowUserToAddRows = false, ReadOnly = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false };
            grid.Columns.Add("Sec", "Kesit");
            grid.Columns.Add("Dcr", "Maks. DCR");
            grid.Columns.Add("Wt", "Birim Ağırlık (" + wUnit + ")");
            grid.Columns.Add("Status", "Durum");
            foreach (var r in res.OrderBy(x => x.Item2 < 0 ? 1 : 0).ThenBy(x => x.Item3))
            {
                bool isCur = r.Item1.Name == ln.SectionName;
                string status = r.Item2 < 0 ? r.Item4 : (r.Item2 <= 1.0 ? "OK" : "YETERSİZ");
                int idx = grid.Rows.Add(r.Item1.Name + (isCur ? " (mevcut)" : ""), r.Item2 < 0 ? "-" : r.Item2.ToString("0.###"), r.Item3.ToString("0.####"), status);
                var row = grid.Rows[idx];
                if (r.Item2 > 1.0) row.DefaultCellStyle.ForeColor = Color.Red;
                else if (r.Item2 >= 0) row.DefaultCellStyle.ForeColor = Color.DarkGreen;
                else row.DefaultCellStyle.ForeColor = Color.Gray;
                row.Cells["Wt"].Tag = r.Item3;
                if (isCur) row.DefaultCellStyle.Font = new System.Drawing.Font(grid.Font, FontStyle.Bold);
            }
            GridDataBar.Apply(grid, "Wt");
            var lbl = new Label { Dock = DockStyle.Bottom, Height = 52, Text = "Not: İç kuvvetler mevcut kesitle yapılan analizden alınır (yeniden analiz yapılmaz); kendi ağırlık değişimi ve servis (sehim) kontrolü dahil değildir.\nAğırlık ölçeği listedeki profillere göre: en hafif = kısa yeşil çubuk, en ağır = tam kırmızı çubuk.", TextAlign = ContentAlignment.MiddleLeft };
            dlg.Controls.Add(grid); dlg.Controls.Add(lbl);
            dlg.Show(this);
        }

        static EcGross BuildGross(SectionProfile p)
        {
            var gen = new SectionGenerator();
            if (p.ShapeType == "Lipped C Shape") gen.GenerateLippedC(p.A, p.B, p.C, p.t, p.R, 2, 4, 4, 3, p.IsDoubleProfile, p.MirrorOffset);
            else gen.GenerateUShape(p.A, p.B, p.t, p.R, 4, 4, 3, p.IsDoubleProfile, p.MirrorOffset);
            var g = new EcGross { A = gen.Area, Iy = gen.Iyy, Iz = gen.Izz, J = gen.It, Cw = gen.Iw, Y0 = Math.Abs(gen.Ysc) };
            if (p.GrossArea > 0)
            {
                g.A = p.GrossArea; g.Iy = p.GrossIx; g.Iz = p.GrossIy;
                if (p.GrossJ > 0) g.J = p.GrossJ;
                if (p.GrossCw > 0) g.Cw = p.GrossCw;
                g.Y0 = Math.Abs(p.GrossXo);
            }
            g.Wy = p.GrossSx > 0 ? p.GrossSx : g.Iy / (p.A / 2.0);
            double ext = p.IsDoubleProfile ? p.B + p.MirrorOffset / 2.0 : Math.Max(p.B - gen.OriginalCy, gen.OriginalCy);
            g.Wz = p.GrossSy > 0 ? p.GrossSy : g.Iz / Math.Max(ext, 1.0);
            return g;
        }

        // ---- display --------------------------------------------------------------------
        static Color GetDCRColor(double dcr)
        {
            if (dcr <= 0.10) return Color.FromArgb(255, 34, 139, 34); if (dcr <= 0.20) return Color.FromArgb(255, 50, 205, 50); if (dcr <= 0.30) return Color.FromArgb(255, 144, 238, 144); if (dcr <= 0.40) return Color.FromArgb(255, 173, 255, 47); if (dcr <= 0.50) return Color.FromArgb(255, 255, 255, 0); if (dcr <= 0.60) return Color.FromArgb(255, 255, 215, 0); if (dcr <= 0.70) return Color.FromArgb(255, 255, 165, 0); if (dcr <= 0.80) return Color.FromArgb(255, 255, 140, 0); if (dcr <= 0.90) return Color.FromArgb(255, 255, 69, 0); if (dcr <= 1.00) return Color.FromArgb(255, 255, 0, 0); return Color.FromArgb(255, 139, 0, 0);
        }

        LineRow CurrentLine()
        {
            return cmbLine != null && cmbLine.SelectedIndex >= 0 ? rows[cmbLine.SelectedIndex] : null;
        }

        double LineLength(Line ln)
        {
            var p1 = ctx.Nodes[ln.A]; var p2 = ctx.Nodes[ln.B];
            return Math.Sqrt(Math.Pow(p2.X - p1.X, 2) + Math.Pow(p2.Y - p1.Y, 2));
        }

        void CalculateAndDisplay()
        {
            var r = CurrentLine();
            if (r == null) return;
            gridResults.Rows.Clear();
            var cache = AnalysisResultCache.Current;
            int segs = cache.Segments;
            double lTot = LineLength(r.Ln);
            for (int i = 0; i <= segs; i++)
            {
                string x = (lTot * i / segs).ToString("0.###", CultureInfo.InvariantCulture);
                if (r.Skip != null) { gridResults.Rows.Add(x, r.Skip, "-", "-", "-", r.Skip, "-"); continue; }
                var s = r.St[i];
                int k = gridResults.Rows.Add(x, s.Combo, s.Dem, s.CompPart, s.CapTxt, s.Gov, s.Combo == "-" ? "-; NA" : s.Dcr.ToString("0.###", CultureInfo.InvariantCulture) + "; NA");
                if (s.Combo == "-") continue;
                var rc = GetDCRColor(s.Dcr); var st = gridResults.Rows[k].DefaultCellStyle;
                st.BackColor = rc; st.ForeColor = (rc.R * 299 + rc.G * 587 + rc.B * 114) / 1000 < 128 ? Color.White : Color.Black;
                st.SelectionBackColor = ControlPaint.Dark(rc, 0.35f); st.SelectionForeColor = Color.White;
            }
            diagramCanvas.Invalidate();
        }

        // ---- diagram --------------------------------------------------------------------
        Func<PointF, PointF> MakeToPix(int w, int h)
        {
            float margin = 60f;
            float minX = ctx.Nodes.Values.Min(v => v.X), maxX = ctx.Nodes.Values.Max(v => v.X), minY = ctx.Nodes.Values.Min(v => v.Y), maxY = ctx.Nodes.Values.Max(v => v.Y);
            if (Math.Abs(maxX - minX) < 1e-6f) { minX -= 1; maxX += 1; }
            if (Math.Abs(maxY - minY) < 1e-6f) { minY -= 0.05f; maxY += 0.05f; }
            float sx = (w - 2 * margin) / (maxX - minX), sy = (h - 2 * margin) / (maxY - minY);
            float dZoom = (Math.Abs(maxY - minY) <= 0.11f) ? sx : Math.Max(0.01f, Math.Min(sx, sy));
            float cx = (minX + maxX) / 2f, cy = (minY + maxY) / 2f, panX = w / 2f - cx * dZoom, panY = h / 2f + cy * dZoom;
            return world => new PointF(viewPan.X + (panX + world.X * dZoom) * viewZoom, viewPan.Y + (panY - world.Y * dZoom) * viewZoom);
        }

        void DiagramCanvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var cache = AnalysisResultCache.Current;
            if (ctx.Nodes.Count == 0 || cache == null || rows.Count == 0) return;
            var toPix = MakeToPix(diagramCanvas.Width, diagramCanvas.Height);
            var sel = CurrentLine();
            int selectedLineId = sel != null ? sel.Ln.Id : -1;

            foreach (var r in rows)
            {
                var ln = r.Ln;
                if (!ctx.Nodes.ContainsKey(ln.A) || !ctx.Nodes.ContainsKey(ln.B)) continue;
                var pA = toPix(ctx.Nodes[ln.A]); var pB = toPix(ctx.Nodes[ln.B]);
                bool isSelected = (ln.Id == selectedLineId && diagSelected);
                float lineW = isSelected ? 6f : 4f;
                using (var pBg = new Pen(isSelected ? Color.Magenta : Color.DarkGray, isSelected ? lineW + 6f : lineW + 2f)) g.DrawLine(pBg, pA, pB);
                if (r.Skip != null || r.St == null) continue;

                float dx = pB.X - pA.X, dy = pB.Y - pA.Y; float lPix = (float)Math.Sqrt(dx * dx + dy * dy);
                int segs = cache.Segments;
                if (lPix > 0)
                {
                    for (int i = 0; i < segs && i + 1 < r.St.Length; i++)
                    {
                        float px1 = pA.X + (dx * i / segs), py1 = pA.Y + (dy * i / segs);
                        float px2 = pA.X + (dx * (i + 1) / segs), py2 = pA.Y + (dy * (i + 1) / segs);
                        double segDCR = Math.Max(r.St[i].Dcr, r.St[i + 1].Dcr);
                        using (var pSeg = new Pen(GetDCRColor(segDCR), lineW)) { pSeg.StartCap = System.Drawing.Drawing2D.LineCap.Flat; pSeg.EndCap = System.Drawing.Drawing2D.LineCap.Flat; g.DrawLine(pSeg, px1, py1, px2, py2); }
                    }
                }

                if (chkShowLineIds != null && chkShowLineIds.Checked)
                {
                    var mid = new PointF((pA.X + pB.X) / 2f, (pA.Y + pB.Y) / 2f);
                    var idSz = g.MeasureString(ln.Id.ToString(), Font);
                    using (var bg = new SolidBrush(Color.FromArgb(200, Color.White)))
                        g.FillRectangle(bg, new RectangleF(mid.X - idSz.Width / 2f - 2f, mid.Y - idSz.Height / 2f - 1f, idSz.Width + 4f, idSz.Height + 2f));
                    g.DrawString(ln.Id.ToString(), Font, Brushes.Black, mid.X - idSz.Width / 2f, mid.Y - idSz.Height / 2f);
                }

                if (lPix > 0)
                {
                    string dcrTxt = Math.Max(r.MaxDcr, 0).ToString("0.00");
                    float nnx = -dy / lPix, nny = dx / lPix;
                    if (nny > 0 || (Math.Abs(nny) < 1e-4f && nnx < 0)) { nnx = -nnx; nny = -nny; }
                    var dSz = g.MeasureString(dcrTxt, Font);
                    float off = 14f + Math.Abs(nnx) * dSz.Width / 2f + Math.Abs(nny) * dSz.Height / 2f;
                    var dmid = new PointF((pA.X + pB.X) / 2f + nnx * off, (pA.Y + pB.Y) / 2f + nny * off);
                    var dRect = new RectangleF(dmid.X - dSz.Width / 2f - 2f, dmid.Y - dSz.Height / 2f - 1f, dSz.Width + 4f, dSz.Height + 2f);
                    using (var dbg = new SolidBrush(GetDCRColor(r.MaxDcr))) g.FillRectangle(dbg, dRect);
                    g.DrawRectangle(Pens.Black, dRect.X, dRect.Y, dRect.Width, dRect.Height);
                    g.DrawString(dcrTxt, Font, Brushes.Black, dmid.X - dSz.Width / 2f, dmid.Y - dSz.Height / 2f);
                }
            }

            foreach (var kv in ctx.Nodes)
            {
                var p = toPix(kv.Value);
                g.FillEllipse(Brushes.Black, p.X - 4, p.Y - 4, 8, 8);
                if (chkShowNodeIds != null && chkShowNodeIds.Checked)
                {
                    var sz = g.MeasureString(kv.Key.ToString(), Font);
                    g.DrawString(kv.Key.ToString(), Font, Brushes.DarkBlue, p.X - sz.Width / 2f, p.Y - sz.Height / 2f - 12f);
                }
                SupportCondition st;
                if (cache.Supports != null && cache.Supports.TryGetValue(kv.Key, out st)) DrawSupport(g, p, st);
            }
        }

        static void DrawSupport(Graphics g, PointF p, SupportCondition st)
        {
            if (!(st.Tx || st.Ty || st.Rz || st.Tz || st.Rx || st.Ry)) return;
            float apexY = p.Y + 6f, triH = 12f, halfBase = 10f;
            bool isFixed = st.Tx && st.Ty && st.Rz;
            bool isPin = st.Tx && st.Ty && !st.Rz;
            bool isRollerY = !st.Tx && st.Ty && !st.Rz;
            bool isRollerX = st.Tx && !st.Ty && !st.Rz;

            if (isRollerY || isPin || isFixed)
            {
                var pts = new[] { new PointF(p.X, apexY), new PointF(p.X + halfBase, apexY + triH), new PointF(p.X - halfBase, apexY + triH) };
                using (var br = new SolidBrush(Color.Gray)) g.FillPolygon(br, pts);
                using (var pen = new Pen(Color.Black, 1f)) g.DrawPolygon(pen, pts);
            }
            if (isRollerY)
            {
                using (var pen = new Pen(Color.Black, 3f)) g.DrawLine(pen, p.X - halfBase - 6f, apexY + triH + 3f, p.X + halfBase + 6f, apexY + triH + 3f);
            }
            else if (isRollerX)
            {
                float apexX = p.X - 6f, triW = 12f;
                var ptsX = new[] { new PointF(apexX, p.Y), new PointF(apexX - triW, p.Y + halfBase), new PointF(apexX - triW, p.Y - halfBase) };
                using (var br = new SolidBrush(Color.Gray)) g.FillPolygon(br, ptsX);
                using (var pen = new Pen(Color.Black, 1f)) g.DrawPolygon(pen, ptsX);
                using (var pen = new Pen(Color.Black, 3f)) g.DrawLine(pen, apexX - triW - 3f, p.Y - halfBase - 6f, apexX - triW - 3f, p.Y + halfBase + 6f);
            }
            if (isFixed)
            {
                using (var pen = new Pen(Color.Black, 4f)) g.DrawLine(pen, p.X - halfBase - 4f, apexY + triH + 2f, p.X + halfBase + 4f, apexY + triH + 2f);
            }
            if (!isFixed && !isPin && !isRollerY && !isRollerX && (st.Tx || st.Ty || st.Rz))
            {
                using (var br = new SolidBrush(Color.Purple)) g.FillRectangle(br, p.X - 6, p.Y + 4, 12, 12);
                using (var pen = new Pen(Color.Black, 1f)) g.DrawRectangle(pen, p.X - 6, p.Y + 4, 12, 12);
            }
        }

        void ClearDiagramSelection()
        {
            diagSelected = false;
            gridResults.ClearSelection();
            gridResults.CurrentCell = null;
            diagramCanvas.Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && gridResults != null && (diagSelected || gridResults.SelectedRows.Count > 0)) { ClearDiagramSelection(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void OpenWorstSegmentAt(Point pt, bool open)
        {
            if (ctx.Nodes.Count == 0 || rows.Count == 0) return;
            var toPix = MakeToPix(diagramCanvas.Width, diagramCanvas.Height);
            int best = -1; double bestD = 10;
            for (int i = 0; i < rows.Count; i++)
            {
                var ln = rows[i].Ln;
                if (!ctx.Nodes.ContainsKey(ln.A) || !ctx.Nodes.ContainsKey(ln.B)) continue;
                var a = toPix(ctx.Nodes[ln.A]); var b = toPix(ctx.Nodes[ln.B]);
                double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
                double t = l2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, ((pt.X - a.X) * dx + (pt.Y - a.Y) * dy) / l2));
                double d = Math.Sqrt(Math.Pow(pt.X - (a.X + t * dx), 2) + Math.Pow(pt.Y - (a.Y + t * dy), 2));
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) { ClearDiagramSelection(); return; }
            cmbLine.SelectedIndex = best;
            diagSelected = true; diagramCanvas.Invalidate();
            if (!open) return;
            diagramCanvas.Update();
            var r = rows[best];
            if (r.Skip == null && r.St != null && gridResults.Rows.Count == r.St.Length)
            {
                gridResults.CurrentCell = gridResults.Rows[r.Worst].Cells[0];
                ShowSegmentDetail();
            }
            diagSelected = false; diagramCanvas.Invalidate();
        }

        string StationText(LineRow r, int idx)
        {
            var s = r.St[idx];
            var sb = new StringBuilder();
            sb.AppendLine("LINE " + r.Ln.Id + "  -  station " + idx + "  (x = " + Num(Math.Round(s.X, 4)) + " " + uL + ")  -  combination: " + s.Combo);
            sb.AppendLine("DEMANDS (section axes): N = " + Num(Math.Round(s.N, 3)) + " " + uF + (s.N > 0 ? " (tension)" : " (compression)") +
                ", My = " + Num(Math.Round(s.My, 3)) + " " + uM + ", Mz = " + Num(Math.Round(s.Mz, 3)) + " " + uM +
                ", Vz = " + Num(Math.Round(s.Vz, 3)) + " " + uF + ", Vy = " + Num(Math.Round(s.Vy, 3)) + " " + uF);
            sb.AppendLine("  (My > 0: top flange compressed; Mz < 0: flange tips compressed)");
            var res = EcDesign.Check(r.Cap, s.SiN, s.SiMy, s.SiMz, s.SiVz, s.SiVy, true);
            sb.Append(res.Detail);
            sb.AppendLine("  => DCR = " + res.Dcr.ToString("0.000", CultureInfo.InvariantCulture) + "  (" + res.Gov + ")");
            return sb.ToString();
        }

        void ShowSegmentDetail()
        {
            var r = CurrentLine();
            if (r == null || gridResults.CurrentRow == null) return;
            int idx = gridResults.CurrentRow.Index;
            if (r.Skip != null || r.Cap == null || r.St == null || idx < 0 || idx >= r.St.Length || r.St[idx].Combo == "-")
            {
                MessageBox.Show("No calculation available for the selected segment.", "Segment Detail", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string text = StationText(r, idx) + "\r\n" + new string('-', 110) + "\r\n" + r.Cap.Report;
            using (var f = new SegmentDetailForm("Segment Detail - Line " + r.Ln.Id + ", Segment " + idx, text.Replace("\r\n", "\n").Replace("\n", "\r\n"), true))
                f.ShowDialog(this);
        }

        // ---- report ---------------------------------------------------------------------
        string BuildReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("FREEBODYSOLVER - EUROCODE DESIGN REPORT");
            sb.AppendLine("EN 1993-1-3 (cold-formed members), effective-width method per EN 1993-1-5, buckling curves per EN 1993-1-1");
            sb.AppendLine("Model: " + modelName + "    Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            sb.AppendLine("Units of demands: " + uF + ", " + uM + ", " + uL + "    (resistances in the calculation sections: kN, kNm, mm)");
            sb.AppendLine("Load combinations: EN 1990 Eq. 6.10 (STR), gG = 1.35 (1.0 favourable), gQ = 1.5, psi0: L 0.7, S 0.5, W 0.6, Lr 0 (D = Dead, L = Live, S = Snow, W = Wind, Lr = Roof Live)");
            sb.AppendLine();
            sb.AppendLine("SUMMARY");
            sb.AppendLine(string.Format("{0,-6}{1,-24}{2,-14}{3,9}  {4,-26}{5}", "Line", "Section", "Material", "Max DCR", "Governing check", "Combination"));
            foreach (var r in rows)
                sb.AppendLine(string.Format("{0,-6}{1,-24}{2,-14}{3,9}  {4,-26}{5}", r.Ln.Id, r.SectionName, r.MaterialName,
                    r.Skip != null ? "-" : r.MaxDcr.ToString("0.000", CultureInfo.InvariantCulture), r.Skip ?? r.GovCheck, r.Skip != null ? "" : r.GovCombo));
            foreach (var r in rows)
            {
                sb.AppendLine(); sb.AppendLine(new string('=', 110));
                sb.AppendLine("LINE " + r.Ln.Id + " - " + r.SectionName + " - " + r.MaterialName);
                if (r.Skip != null) { sb.AppendLine("  Not checked: " + r.Skip); continue; }
                sb.AppendLine();
                sb.Append(r.Cap.Report);
                sb.AppendLine();
                sb.AppendLine("GOVERNING STATION");
                sb.Append(StationText(r, r.Worst));
            }
            return sb.ToString();
        }

        void ExportReport(bool pdfOnly)
        {
            using (var dlg = new SaveFileDialog { Filter = "PDF (*.pdf)|*.pdf|Text (*.txt)|*.txt", FileName = "Eurocode_Design_Report", Title = "Export Eurocode design report" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string text = BuildReport();
                    if (Path.GetExtension(dlg.FileName).Equals(".txt", StringComparison.OrdinalIgnoreCase)) File.WriteAllText(dlg.FileName, text, Encoding.UTF8);
                    else WritePdf(dlg.FileName, text);
                    MessageBox.Show(this, "Report saved:\r\n" + dlg.FileName, "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        static void WritePdf(string path, string text)
        {
            var doc = new iText.Document(iText.PageSize.A4, 28, 28, 28, 28);
            using (var fs = new FileStream(path, FileMode.Create))
            {
                iPdf.PdfWriter.GetInstance(doc, fs);
                doc.Open();
                var font = iText.FontFactory.GetFont(iText.FontFactory.COURIER, 6.5f);
                foreach (var line in text.Replace("\r", "").Split('\n'))
                {
                    var p = new iText.Paragraph(line.Length == 0 ? " " : line, font) { Leading = 8f, SpacingAfter = 0f, SpacingBefore = 0f };
                    doc.Add(p);
                }
                doc.Close();
            }
        }
    }
}

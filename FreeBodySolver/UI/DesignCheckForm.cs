using FreeBodySolver.Core;
using FreeBodySolver.Models;
using FreeBodySolver.Sections;
using FreeBodySolver.Solver;
using FreeBodySolver.Solver.Core;
using iTextSharp.text;
using iTextSharp.text.pdf;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace FreeBodySolver.UI
{
    public class DesignCheckForm : Form
    {
        private ComboBox cmbLine;
        private DataGridView gridResults;
        private PictureBox diagramCanvas;
        public Dictionary<int, List<LoadEntry>> NodeLoads { get; set; }
        public List<FreeBodySolver.Core.DimSnapshot> Dims { get; set; }
        private int paintW = -1, paintH = -1;
        private bool panning, panMoved; private Point panStart; private bool diagSelected;
        private float viewZoom = 1f; private PointF viewPan = PointF.Empty;
        private CheckBox chkShowNodeIds;
        private CheckBox chkShowLineIds;

        private Dictionary<int, PointF> nodes;
        private List<Line> lines;
        private Dictionary<string, SectionProfile> profileProps;
        public List<SectionProfile> AlternativeProfiles { get; set; }
        private readonly List<string> noFsaSections = new List<string>();
        private Dictionary<string, (double[] U, double[] R)> results;
        private Dictionary<int, List<LoadEntry>> lineLoads;
        private Dictionary<int, int> nodeMap;

        private Dictionary<int, string[]> allLineCompParts = new Dictionary<int, string[]>();

        private Dictionary<int, double[]> allLineDCRs = new Dictionary<int, double[]>();
        private Dictionary<int, string[]> allLineCombos = new Dictionary<int, string[]>();
        private Dictionary<int, string[]> allLineDemands = new Dictionary<int, string[]>();
        private Dictionary<int, string[]> allLineCapacities = new Dictionary<int, string[]>();
        private Dictionary<int, string[]> allLineFormulas = new Dictionary<int, string[]>();
        private Dictionary<int, bool[]> allLineServ = new Dictionary<int, bool[]>();
        private List<DeflectionGroup> deflectionGroups;

        public List<DeflectionGroup> DeflectionGroups
        {
            get { return deflectionGroups; }
            set
            {
                deflectionGroups = value;
                ApplyDeflectionChecks();
                if (cmbLine != null && cmbLine.SelectedIndex >= 0) CalculateAndDisplay();
            }
        }

        private bool IsServ(int lineId, int i)
        {
            bool[] f; return allLineServ.TryGetValue(lineId, out f) && i < f.Length && f[i];
        }

        private Dictionary<int, double[]> allLineServDcr = new Dictionary<int, double[]>();
        private Dictionary<int, string[]> allLineServInfo = new Dictionary<int, string[]>();
        private class DeflResult { public DeflectionGroup G; public double Defl, Allow, Span, X; public int LineId = -1; public List<PointF> Pts = new List<PointF>(); }
        private List<DeflResult> deflResults = new List<DeflResult>();

        private string DcrText(int lineId, int i, double strength)
        {
            string s = strength < 0 ? "-" : strength.ToString("0.###");
            double[] v; string sv = !allLineServDcr.TryGetValue(lineId, out v) ? "NA" : (i < v.Length && v[i] >= 0 ? v[i].ToString("0.###") : "-");
            return s + "; " + sv;
        }

        private double Gov(int lineId, int i, double strength)
        {
            double[] v; double sv = allLineServDcr.TryGetValue(lineId, out v) && i < v.Length ? v[i] : -1;
            return Math.Max(strength, sv);
        }

        private double GovMax(int lineId, double[] dcrs)
        {
            double m = dcrs.Length > 0 ? dcrs.Max() : 0;
            double[] v; if (allLineServDcr.TryGetValue(lineId, out v) && v.Length > 0) m = Math.Max(m, v.Max());
            return m;
        }

        private void ApplyDeflectionChecks()
        {
            if (deflectionGroups == null || allLineDCRs.Count == 0 || AnalysisResultCache.Current == null) return;
            string sig = ComputeDeflSignature();
            var s = lastDeflSnapshot;
            if (s == null || s.Sig != sig) s = LoadDeflFile(sig);
            if (s != null && RestoreDefl(s)) { lastDeflSnapshot = s; System.Diagnostics.Debug.WriteLine("ApplyDeflectionChecks: cache hit"); return; }
            ApplyDeflectionChecksCore();
            lastDeflSnapshot = TakeDefl(sig);
            SaveDeflFile(lastDeflSnapshot);
        }

        private string baseSignature;

        private class DeflItem { public int Gi, LineId; public double Defl, Allow, Span, X; public PointF[] Pts; }
        private class DeflSnapshot { public string Sig; public Dictionary<int, double[]> Dcr; public Dictionary<int, string[]> Info; public List<DeflItem> Items; }
        private static DeflSnapshot lastDeflSnapshot;

        private string ComputeDeflSignature()
        {
            using (var ms = new System.IO.MemoryStream())
            using (var w = new System.IO.BinaryWriter(ms))
            {
                w.Write(baseSignature ?? ""); w.Write(FemSolver.IsImperial); w.Write(AnalysisResultCache.Current.Segments);
                foreach (var kv in nodes.OrderBy(k => k.Key)) { w.Write(kv.Key); w.Write(kv.Value.X); w.Write(kv.Value.Y); }
                foreach (var kv in nodeMap.OrderBy(k => k.Key)) { w.Write(kv.Key); w.Write(kv.Value); }
                foreach (var g in deflectionGroups)
                {
                    if (g == null) { w.Write("<null>"); continue; }
                    WriteObj(w, g);
                    w.Write(g.DimOffset.HasValue); if (g.DimOffset.HasValue) w.Write(g.DimOffset.Value);
                    foreach (var n in g.InternalNodes ?? new List<int>()) w.Write(n);
                    (double[] U, double[] R) ur;
                    if (!string.IsNullOrEmpty(g.ServiceCombo) && results.TryGetValue(g.ServiceCombo, out ur)) WriteArr(w, ur.U); else w.Write(-2);
                    foreach (var ln in lines)
                    {
                        Dictionary<string, LineAnalysisData> cd; LineAnalysisData ld;
                        if (!string.IsNullOrEmpty(g.ServiceCombo) && AnalysisResultCache.Current.LineResults.TryGetValue(ln.Id, out cd) && cd.TryGetValue(g.ServiceCombo, out ld)) { WriteArr(w, ld.D); WriteArr(w, ld.X); } else w.Write(-3);
                    }
                }
                foreach (var kv in lineLoads.OrderBy(k => k.Key)) { w.Write(kv.Key); foreach (var le in kv.Value) WriteObj(w, le); }
                if (AnalysisResultCache.Current.Supports != null)
                    foreach (var kv in AnalysisResultCache.Current.Supports.OrderBy(k => k.Key)) { w.Write(kv.Key); WriteObj(w, kv.Value); }
                w.Flush(); ms.Position = 0;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    return Convert.ToBase64String(sha.ComputeHash(ms));
            }
        }

        private DeflSnapshot TakeDefl(string sig)
        {
            var s = new DeflSnapshot { Sig = sig, Dcr = new Dictionary<int, double[]>(), Info = new Dictionary<int, string[]>(), Items = new List<DeflItem>() };
            foreach (var kv in allLineServDcr) s.Dcr[kv.Key] = (double[])kv.Value.Clone();
            foreach (var kv in allLineServInfo) s.Info[kv.Key] = (string[])kv.Value.Clone();
            foreach (var d in deflResults)
                s.Items.Add(new DeflItem { Gi = deflectionGroups.IndexOf(d.G), LineId = d.LineId, Defl = d.Defl, Allow = d.Allow, Span = d.Span, X = d.X, Pts = d.Pts.ToArray() });
            return s;
        }

        private bool RestoreDefl(DeflSnapshot s)
        {
            foreach (var it in s.Items) if (it.Gi < 0 || it.Gi >= deflectionGroups.Count) return false;
            allLineServDcr.Clear(); allLineServInfo.Clear(); deflResults.Clear();
            foreach (var kv in s.Dcr) allLineServDcr[kv.Key] = (double[])kv.Value.Clone();
            foreach (var kv in s.Info) allLineServInfo[kv.Key] = (string[])kv.Value.Clone();
            foreach (var it in s.Items)
                deflResults.Add(new DeflResult { G = deflectionGroups[it.Gi], LineId = it.LineId, Defl = it.Defl, Allow = it.Allow, Span = it.Span, X = it.X, Pts = new List<PointF>(it.Pts) });
            return true;
        }

        private static string DeflPath { get { return string.IsNullOrEmpty(CacheFilePath) ? null : CacheFilePath + ".defl"; } }

        private static void SaveDeflFile(DeflSnapshot s)
        {
            var path = DeflPath; if (path == null) return;
            try
            {
                using (var w = new System.IO.BinaryWriter(File.Create(path)))
                {
                    w.Write(SnapMagic); w.Write(SnapVersion); w.Write(s.Sig);
                    w.Write(s.Dcr.Count);
                    foreach (var kv in s.Dcr) { w.Write(kv.Key); w.Write(kv.Value.Length); foreach (var v in kv.Value) w.Write(v); }
                    WriteS(w, s.Info);
                    w.Write(s.Items.Count);
                    foreach (var it in s.Items)
                    {
                        w.Write(it.Gi); w.Write(it.LineId); w.Write(it.Defl); w.Write(it.Allow); w.Write(it.Span); w.Write(it.X);
                        w.Write(it.Pts.Length); foreach (var p in it.Pts) { w.Write(p.X); w.Write(p.Y); }
                    }
                }
            }
            catch { }
        }

        private static DeflSnapshot LoadDeflFile(string sig)
        {
            var path = DeflPath;
            try
            {
                if (path == null || !File.Exists(path)) return null;
                using (var r = new System.IO.BinaryReader(File.OpenRead(path)))
                {
                    if (r.ReadInt32() != SnapMagic || r.ReadInt32() != SnapVersion || r.ReadString() != sig) return null;
                    var s = new DeflSnapshot { Sig = sig, Dcr = new Dictionary<int, double[]>(), Items = new List<DeflItem>() };
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++) { int id = r.ReadInt32(); var a = new double[r.ReadInt32()]; for (int j = 0; j < a.Length; j++) a[j] = r.ReadDouble(); s.Dcr[id] = a; }
                    s.Info = ReadS(r);
                    n = r.ReadInt32();
                    for (int i = 0; i < n; i++)
                    {
                        var it = new DeflItem { Gi = r.ReadInt32(), LineId = r.ReadInt32(), Defl = r.ReadDouble(), Allow = r.ReadDouble(), Span = r.ReadDouble(), X = r.ReadDouble() };
                        it.Pts = new PointF[r.ReadInt32()];
                        for (int j = 0; j < it.Pts.Length; j++) it.Pts[j] = new PointF(r.ReadSingle(), r.ReadSingle());
                        s.Items.Add(it);
                    }
                    return s;
                }
            }
            catch { return null; }
        }

        private void ApplyDeflectionChecksCore()
        {
            if (deflectionGroups == null || allLineDCRs.Count == 0 || AnalysisResultCache.Current == null) return;
            allLineServDcr.Clear(); allLineServInfo.Clear(); deflResults.Clear();
            int segs = AnalysisResultCache.Current.Segments;
            double uMult = FemSolver.IsImperial ? 12.0 : 1000.0;
            string unit = FemSolver.IsImperial ? "in" : "mm";
            foreach (var g in deflectionGroups)
            {
                if (g == null || string.IsNullOrEmpty(g.ServiceCombo) || !results.ContainsKey(g.ServiceCombo)) continue;
                g.RefreshInternalNodes(nodes);
                if (!g.IsValid(nodes) || !nodeMap.ContainsKey(g.StartNode) || !nodeMap.ContainsKey(g.EndNode)) continue;
                double allow = g.AllowableDeflection(nodes, uMult);
                if (allow <= 0) continue;
                var gNodes = new HashSet<int>(g.AllNodes);
                var S = nodes[g.StartNode]; var E = nodes[g.EndNode];
                double gx = E.X - S.X, gy = E.Y - S.Y, gL = Math.Sqrt(gx * gx + gy * gy);
                double ex = gx / gL, ey = gy / gL;
                double dirX = g.Gravity ? 0 : -ey, dirY = g.Gravity ? 1 : ex;
                double[] U = results[g.ServiceCombo].U;
                var dres = new DeflResult { G = g, Allow = allow, Span = g.Span(nodes) };
                deflResults.Add(dres);
                double uxS = U[nodeMap[g.StartNode] * 3] * uMult, uyS = U[nodeMap[g.StartNode] * 3 + 1] * uMult;
                double uxE = U[nodeMap[g.EndNode] * 3] * uMult, uyE = U[nodeMap[g.EndNode] * 3 + 1] * uMult;
                foreach (var ln in lines)
                {
                    if (!gNodes.Contains(ln.A) || !gNodes.Contains(ln.B) || !allLineDCRs.ContainsKey(ln.Id)) continue;
                    if (!nodeMap.ContainsKey(ln.A) || !nodeMap.ContainsKey(ln.B)) continue;
                    var pA = nodes[ln.A]; var pB = nodes[ln.B];
                    double dx = pB.X - pA.X, dy = pB.Y - pA.Y, L = Math.Sqrt(dx * dx + dy * dy);
                    if (L < 1e-9) continue;
                    double nx = -dy / L, ny = dx / L;
                    InternalForceCalculator.GetLineDataShared(ln, g.ServiceCombo, segs, nodes, nodeMap, lineLoads, results, out double[] X, out _, out _, out _, out double[] D, out _, out _, AnalysisResultCache.Current.Supports);
                    if (D == null || D.Length < segs + 1) continue;
                    double uxA = U[nodeMap[ln.A] * 3] * uMult, uyA = U[nodeMap[ln.A] * 3 + 1] * uMult;
                    double uxB = U[nodeMap[ln.B] * 3] * uMult, uyB = U[nodeMap[ln.B] * 3 + 1] * uMult;
                    double[] sdcr; if (!allLineServDcr.TryGetValue(ln.Id, out sdcr)) { sdcr = Enumerable.Repeat(-1.0, segs + 1).ToArray(); allLineServDcr[ln.Id] = sdcr; }
                    string[] sinfo; if (!allLineServInfo.TryGetValue(ln.Id, out sinfo)) { sinfo = new string[segs + 1]; allLineServInfo[ln.Id] = sinfo; }
                    for (int i = 0; i <= segs; i++)
                    {
                        double r = (double)i / segs;
                        double relD = D[i] - (D[0] + (D[segs] - D[0]) * r);
                        double ux = uxA + (uxB - uxA) * r + relD * nx;
                        double uy = uyA + (uyB - uyA) * r + relD * ny;
                        double px = pA.X + dx * r - S.X, py = pA.Y + dy * r - S.Y;
                        double t = Math.Max(0, Math.Min(1, (px * ex + py * ey) / gL));
                        double cx = uxS + (uxE - uxS) * t, cy = uyS + (uyE - uyS) * t;
                        double defl = Math.Abs((ux - cx) * dirX + (uy - cy) * dirY);
                        double ratio = defl / allow;
                        dres.Pts.Add(new PointF((float)(t * gL), (float)((ux - cx) * dirX + (uy - cy) * dirY)));
                        if (defl > dres.Defl) { dres.Defl = defl; dres.LineId = ln.Id; dres.X = L * r; }
                        if (ratio > sdcr[i])
                        {
                            sdcr[i] = ratio;
                            sinfo[i] = g.Name + " / " + g.ServiceCombo + ": δ = " + defl.ToString("0.###") + " / " + allow.ToString("0.###") + " " + unit;
                        }
                    }
                }
            }
        }

        public DesignCheckForm(Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<string, (double[] U, double[] R)> results, Dictionary<string, SectionProfile> profileProps, Dictionary<int, List<LoadEntry>> lineLoads, Dictionary<int, int> nodeMap)
        {
            this.nodes = nodes; this.lines = lines; this.profileProps = profileProps; this.results = results; this.lineLoads = lineLoads; this.nodeMap = nodeMap;

            var cache = AnalysisResultCache.Current;
            if (cache == null)
            {
                MessageBox.Show("Lütfen önce 'Analiz Yap (Static)' butonuna basarak iç kuvvetleri hesaplatın.", "Analiz Eksik", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                this.Load += (s, e) => this.Close(); return;
            }

            CalculateAllLines();
            if (noFsaSections.Count > 0)
                MessageBox.Show("Aşağıdaki kesitler için FSA analizi yapılmamış. Direct Strength Method kapasiteleri hesaplanamadı:\n\n" + string.Join("\n", noFsaSections) + "\n\nLütfen SectionCreator içinde FSA analizi yapıp kesiti Section Database'e kaydedin.", "FSA Analizi Eksik", MessageBoxButtons.OK, MessageBoxIcon.Warning);

            this.Text = $"AISI S100-16 Tasarım Kontrolü | Model: {cache.ModelName} | Analiz Tarihi: {cache.AnalysisTime:dd.MM.yyyy HH:mm}";
            this.Size = new Size(1220, 750); this.StartPosition = FormStartPosition.CenterParent;

            Panel pnlTop = new Panel { Dock = DockStyle.Top, Height = 45 };
            Label lblSelect = new Label { Text = "İncelenecek Çizgi:", Location = new Point(10, 15), AutoSize = true, Font = new System.Drawing.Font(this.Font, FontStyle.Bold) };
            cmbLine = new ComboBox { Location = new Point(130, 12), Width = 350, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var ln in lines) cmbLine.Items.Add($"Çizgi {ln.Id} (Node {ln.A} -> {ln.B}) - Kesit: {ln.SectionName}");
            if (cmbLine.Items.Count > 0) cmbLine.SelectedIndex = 0;
            cmbLine.SelectedIndexChanged += (s, e) => CalculateAndDisplay();
            pnlTop.Controls.Add(lblSelect); pnlTop.Controls.Add(cmbLine);

            Button btnExportPdf = new Button { Text = "Rapor Al (PDF)", Location = new Point(500, 10), Width = 120, Height = 28, BackColor = Color.OrangeRed, ForeColor = Color.White, Font = new System.Drawing.Font(this.Font, FontStyle.Bold) };
            btnExportPdf.Click += (s, e) => ExportToPdf();
            pnlTop.Controls.Add(btnExportPdf);
            Button btnSegDetail = new Button { Text = "Segment Detail", Location = new Point(630, 10), Width = 120, Height = 28, BackColor = Color.SteelBlue, ForeColor = Color.White, Font = new System.Drawing.Font(this.Font, FontStyle.Bold) };
            btnSegDetail.Click += (s, e) => ShowSegmentDetail();
            pnlTop.Controls.Add(btnSegDetail);
            Button btnAlt = new Button { Text = "Kesit Alternatifleri", Location = new Point(1030, 10), Width = 150, Height = 28, BackColor = Color.SeaGreen, ForeColor = Color.White, Font = new System.Drawing.Font(this.Font, FontStyle.Bold) };
            btnAlt.Click += (s, e) => ShowSectionAlternatives();
            pnlTop.Controls.Add(btnAlt);

            // Cizgi
            chkShowNodeIds = new CheckBox { Text = "Node No Göster", Location = new Point(770, 15), AutoSize = true, Checked = true, Font = new System.Drawing.Font(this.Font, FontStyle.Bold) };
            chkShowNodeIds.CheckedChanged += (s, e) => diagramCanvas.Invalidate();

            chkShowLineIds = new CheckBox { Text = "Çizgi No Göster", Location = new Point(910, 15), AutoSize = true, Checked = true, Font = new System.Drawing.Font(this.Font, FontStyle.Bold) };
            chkShowLineIds.CheckedChanged += (s, e) => diagramCanvas.Invalidate();

            pnlTop.Controls.Add(chkShowNodeIds);
            pnlTop.Controls.Add(chkShowLineIds);

            SplitContainer split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 300 };

            gridResults = new DataGridView { Dock = DockStyle.Fill, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, AllowUserToAddRows = false, ReadOnly = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false };
            gridResults.Columns.Add("Seg", "Segment (m)");
            gridResults.Columns.Add("Combo", "Kritik Komb.");
            gridResults.Columns.Add("Demand", "İç Kuvvetler (N, My, Mz, Vy, Vz)");
            gridResults.Columns.Add("CompPart", "Basınç Bölgesi"); // YENİ EKLENEN SÜTUN
            gridResults.Columns.Add("Capacity", "Kapasiteler (fPn/fTn, fMny, fMnz, fVy, fVz)");
            gridResults.Columns.Add("Formula", "AISI Formülü");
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
            this.Controls.Add(split); this.Controls.Add(pnlTop);

            CalculateAndDisplay();
        }

        private void CalculateAllLines()
        {
            var cache = AnalysisResultCache.Current;
            var materials = MaterialDatabase.LoadMaterials();
            double phi_c = 0.85, phi_b = 0.90, phi_t = 0.90, phi_v = 0.95;
            var noFsaSections = this.noFsaSections; noFsaSections.Clear();
            string signature = ComputeInputSignature(cache, materials);
            baseSignature = signature;
            var snap = lastSnapshot;
            if (snap == null || snap.Signature != signature) snap = LoadSnapshotFile(signature);
            if (snap != null)
            {
                lastSnapshot = snap;
                RestoreSnapshot(snap);
                System.Diagnostics.Debug.WriteLine("CalculateAllLines: cache hit");
                return;
            }
            var capCache = new Dictionary<object, DesignCaps>();
            var jobs = new List<Action>();
            var swTotal = System.Diagnostics.Stopwatch.StartNew();

            foreach (var ln in lines)
            {
                int segs = cache.Segments;
                double[] maxDCRs = new double[segs + 1];
                string[] govCombos = new string[segs + 1];
                string[] demands = new string[segs + 1];
                string[] capacities = new string[segs + 1];
                string[] formulas = new string[segs + 1];
                string[] compParts = new string[segs + 1];

                for (int i = 0; i <= segs; i++) { govCombos[i] = "No Load"; demands[i] = "-"; capacities[i] = "-"; formulas[i] = "-"; compParts[i] = "-"; }

                allLineDCRs[ln.Id] = maxDCRs;
                allLineCombos[ln.Id] = govCombos;
                allLineDemands[ln.Id] = demands;
                allLineCapacities[ln.Id] = capacities;
                allLineFormulas[ln.Id] = formulas;
                allLineCompParts[ln.Id] = compParts;

                if (string.IsNullOrEmpty(ln.SectionName) || !profileProps.ContainsKey(ln.SectionName)) { SetSkipReason("Kesit atanmamış / bulunamadı"); continue; }
                var profile = profileProps[ln.SectionName];
                var material = profile.ResolveMaterial(materials, ln.MaterialName); if (material == null) { SetSkipReason("Malzeme atanmamış / bulunamadı"); continue; }

                void SetSkipReason(string reason) { for (int k = 0; k < govCombos.Length; k++) { govCombos[k] = reason; formulas[k] = reason; } }

                if (!profile.HasFsa) { if (!noFsaSections.Contains(profile.Name)) noFsaSections.Add(profile.Name); SetSkipReason("FSA analizi yapılmamış"); continue; }
                object capKey = ValueTuple.Create(profile, material, nodes[ln.A], nodes[ln.B], ValueTuple.Create(ln.Ly, ln.Lz, ln.Lt, ln.LtBot, ln.Ky, ln.Kz, ln.Kt, ln.KtBot));
                DesignCaps caps; if (!capCache.TryGetValue(capKey, out caps)) { caps = ComputeCaps(ln, profile, material); capCache[capKey] = caps; }
                double Pn = caps.Pn, Tn = caps.Tn, Mn_z = caps.Mn_z, Mn_yTop = caps.Mn_yTop, Mn_yB = caps.Mn_yB, Mn_z90 = caps.Mn_z90, Mn_z270 = caps.Mn_z270, Vnz = caps.Vnz, Vny = caps.Vny;

                if (!cache.LineResults.ContainsKey(ln.Id)) { SetSkipReason("Analiz sonucu yok"); continue; }
                var lineDataCache = cache.LineResults[ln.Id];
                var validCombos = lineDataCache.Keys.Where(k => k.StartsWith("LRFD")).ToList();

                double theta = ln.Orientation * Math.PI / 180.0;

                double cosT = Math.Cos(theta), sinT = Math.Sin(theta);
                jobs.Add(() =>
                {
                for (int i = 0; i <= segs; i++)
                {
                    double maxDCR = -1.0; string govCombo = "No Load"; string govFormula = "-"; string govCompPart = "-";
                    double govN = 0, govMy = 0, govMz = 0, govVy = 0, govVz = 0, govMnz = Mn_z, govMny = Mn_yTop;

                    foreach (var comboName in validCombos)
                    {
                        var data = lineDataCache[comboName];
                        // DEĞİŞTİRİLECEK BLOK:
                        // DesignCheckForm.cs - CalculateAllLines metodu içi
                        double n_req = data.N[i];
                        double m_total_frame = data.M[i];
                        double v_total_frame = data.V[i];
                        double mz_total_frame = data.Mz != null ? data.Mz[i] : 0.0;
                        double vy_total_frame = data.Vy != null ? data.Vy[i] : 0.0;

                        // Çerçeve (Frame) momentlerini Kesit (Section) eksenlerine döndürme matrisi
                        double my_req = Math.Abs(m_total_frame * cosT - mz_total_frame * sinT);
                        double mz_req = Math.Abs(m_total_frame * sinT + mz_total_frame * cosT);
                        double vz_req = Math.Abs(v_total_frame * cosT - vy_total_frame * sinT);
                        double vy_req = Math.Abs(v_total_frame * sinT + vy_total_frame * cosT);

                        // Bası Bölgesi Tespiti (İşaretli Değerler ile)
                        double my_signed = m_total_frame * cosT - mz_total_frame * sinT;
                        double mz_signed = m_total_frame * sinT + mz_total_frame * cosT;
                        string currentCompPart = "-";

                        if (Math.Abs(my_signed) > 1e-4 || Math.Abs(mz_signed) > 1e-4)
                        {
                            if (Math.Abs(my_signed) >= Math.Abs(mz_signed))
                            {
                                // Güçlü eksen baskın (Pozitif moment Top Flange, Negatif moment Bottom Flange)
                                currentCompPart = my_signed > 0 ? "Top Flange" : "Bottom Flange";
                            }
                            else
                            {
                                // Zayıf eksen baskın
                                // İşaret kuralına göre: mz_signed > 0 ise Web basınca çalışır, mz_signed < 0 ise Lip basınca çalışır
                                currentCompPart = mz_signed < 0 ? "Web" : "Lip";
                            }
                        }
                        // --------------------------------------------------------------------

                        double currentDCR_AxialBending = 0; string formula = "";

                        // (Aşağıdaki DCR hesaplama kodlarınız aynı kalıyor...)
                        double Mn_z_use = profile.HasFsa ? (mz_signed < 0 ? Mn_z90 : Mn_z270) : Mn_z;
                        double Mn_y_use = my_signed < 0 ? Mn_yB : Mn_yTop;
                        if (n_req > 0)
                        {
                            currentDCR_AxialBending = (n_req / (phi_t * Tn)) + (my_req / (phi_b * Mn_y_use)) + (mz_req / (phi_b * Mn_z_use));
                            formula = "Eq. H1.1-1";
                        }
                        else
                        {
                            currentDCR_AxialBending = (Math.Abs(n_req) / (phi_c * Pn)) + (my_req / (phi_b * Mn_y_use)) + (mz_req / (phi_b * Mn_z_use));
                            formula = "Eq. H1.2-1";
                        }

                        double currentDCR_ShearZ = vz_req / (phi_v * Vnz);
                        double currentDCR_ShearY = vy_req / (phi_v * Vny);
                        double currentDCR = Math.Max(currentDCR_AxialBending, Math.Max(currentDCR_ShearZ, currentDCR_ShearY));
                        if (Math.Max(currentDCR_ShearZ, currentDCR_ShearY) > currentDCR_AxialBending) formula = "Eq. G2.1-1 (Shear)";
                        if (double.IsNaN(currentDCR) || double.IsInfinity(currentDCR)) currentDCR = 0;

                        // En kritik komboda verileri kaydederken bölgeyi de kaydedin
                        if (currentDCR >= maxDCR)
                        {
                            maxDCR = currentDCR; govCombo = comboName;
                            govFormula = formula; govMnz = Mn_z_use; govMny = Mn_y_use;
                            govCompPart = currentCompPart;
                            govVy = vy_req; govVz = vz_req;
                            govN = n_req; govMy = my_req; govMz = mz_req;
                        }
                    }

                    if (maxDCR < 0) maxDCR = 0;
                    maxDCRs[i] = maxDCR;
                    demands[i] = $"N:{govN:0.##}, My:{govMy:0.##}, Mz:{govMz:0.##}, Vy:{govVy:0.##}, Vz:{govVz:0.##}";
                    capacities[i] = govN > 0
                        ? $"fTn:{(phi_t * Tn):0.##}, fMny:{(phi_b * govMny):0.##}, fMnz:{(phi_b * govMnz):0.##}, fVy:{(phi_v * Vny):0.##}, fVz:{(phi_v * Vnz):0.##}"
                        : $"fPn:{(phi_c * Pn):0.##}, fMny:{(phi_b * govMny):0.##}, fMnz:{(phi_b * govMnz):0.##}, fVy:{(phi_v * Vny):0.##}, fVz:{(phi_v * Vnz):0.##}";
                    govCombos[i] = govCombo;
                    formulas[i] = govFormula;
                    compParts[i] = govCompPart;
                }
                });
            }
            System.Threading.Tasks.Parallel.For(0, jobs.Count, k => jobs[k]());
            lastSnapshot = TakeSnapshot(signature);
            SaveSnapshotFile(lastSnapshot);
            System.Diagnostics.Debug.WriteLine("CalculateAllLines: " + swTotal.ElapsedMilliseconds + " ms");
        }

        public static string CacheFilePath { get; set; }
        private const int SnapMagic = 0x46424443, SnapVersion = 1;

        public void RunPdfExport() { ExportToPdf(); }

        private static void WriteS(System.IO.BinaryWriter w, Dictionary<int, string[]> d)
        {
            w.Write(d.Count);
            foreach (var kv in d) { w.Write(kv.Key); w.Write(kv.Value.Length); foreach (var s in kv.Value) { w.Write(s != null); if (s != null) w.Write(s); } }
        }

        private static Dictionary<int, string[]> ReadS(System.IO.BinaryReader r)
        {
            int n = r.ReadInt32(); var d = new Dictionary<int, string[]>(n);
            for (int i = 0; i < n; i++)
            {
                int id = r.ReadInt32(); var a = new string[r.ReadInt32()];
                for (int j = 0; j < a.Length; j++) a[j] = r.ReadBoolean() ? r.ReadString() : null;
                d[id] = a;
            }
            return d;
        }

        private static void SaveSnapshotFile(ResultSnapshot s)
        {
            var path = CacheFilePath; if (string.IsNullOrEmpty(path)) return;
            try
            {
                using (var w = new System.IO.BinaryWriter(File.Create(path)))
                {
                    w.Write(SnapMagic); w.Write(SnapVersion); w.Write(s.Signature);
                    w.Write(s.Dcrs.Count);
                    foreach (var kv in s.Dcrs) { w.Write(kv.Key); w.Write(kv.Value.Length); foreach (var v in kv.Value) w.Write(v); }
                    WriteS(w, s.Combos); WriteS(w, s.Demands); WriteS(w, s.Capacities); WriteS(w, s.Formulas); WriteS(w, s.CompParts);
                    w.Write(s.NoFsa.Count); foreach (var n in s.NoFsa) w.Write(n);
                }
            }
            catch { }
        }

        private static ResultSnapshot LoadSnapshotFile(string signature)
        {
            var path = CacheFilePath;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                using (var r = new System.IO.BinaryReader(File.OpenRead(path)))
                {
                    if (r.ReadInt32() != SnapMagic || r.ReadInt32() != SnapVersion || r.ReadString() != signature) return null;
                    var s = new ResultSnapshot { Signature = signature, Dcrs = new Dictionary<int, double[]>(), NoFsa = new List<string>() };
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++) { int id = r.ReadInt32(); var a = new double[r.ReadInt32()]; for (int j = 0; j < a.Length; j++) a[j] = r.ReadDouble(); s.Dcrs[id] = a; }
                    s.Combos = ReadS(r); s.Demands = ReadS(r); s.Capacities = ReadS(r); s.Formulas = ReadS(r); s.CompParts = ReadS(r);
                    n = r.ReadInt32(); for (int i = 0; i < n; i++) s.NoFsa.Add(r.ReadString());
                    return s;
                }
            }
            catch { return null; }
        }

        private class ResultSnapshot
        {
            public string Signature;
            public Dictionary<int, double[]> Dcrs;
            public Dictionary<int, string[]> Combos, Demands, Capacities, Formulas, CompParts;
            public List<string> NoFsa;
        }

        private static ResultSnapshot lastSnapshot;

        private static Dictionary<int, string[]> CloneS(Dictionary<int, string[]> d)
        {
            var r = new Dictionary<int, string[]>(d.Count);
            foreach (var kv in d) r[kv.Key] = (string[])kv.Value.Clone();
            return r;
        }

        private ResultSnapshot TakeSnapshot(string signature)
        {
            var dcrs = new Dictionary<int, double[]>(allLineDCRs.Count);
            foreach (var kv in allLineDCRs) dcrs[kv.Key] = (double[])kv.Value.Clone();
            return new ResultSnapshot { Signature = signature, Dcrs = dcrs, Combos = CloneS(allLineCombos), Demands = CloneS(allLineDemands), Capacities = CloneS(allLineCapacities), Formulas = CloneS(allLineFormulas), CompParts = CloneS(allLineCompParts), NoFsa = new List<string>(noFsaSections) };
        }

        private void RestoreSnapshot(ResultSnapshot s)
        {
            allLineDCRs.Clear(); foreach (var kv in s.Dcrs) allLineDCRs[kv.Key] = (double[])kv.Value.Clone();
            Action<Dictionary<int, string[]>, Dictionary<int, string[]>> copy = (dst, src) => { dst.Clear(); foreach (var kv in src) dst[kv.Key] = (string[])kv.Value.Clone(); };
            copy(allLineCombos, s.Combos); copy(allLineDemands, s.Demands); copy(allLineCapacities, s.Capacities); copy(allLineFormulas, s.Formulas); copy(allLineCompParts, s.CompParts);
            noFsaSections.Clear(); noFsaSections.AddRange(s.NoFsa);
        }

        private static readonly Dictionary<Type, System.Reflection.PropertyInfo[]> sigProps = new Dictionary<Type, System.Reflection.PropertyInfo[]>();

        private static void WriteObj(System.IO.BinaryWriter w, object o)
        {
            if (o == null) { w.Write("<null>"); return; }
            var t = o.GetType();
            System.Reflection.PropertyInfo[] props;
            if (!sigProps.TryGetValue(t, out props))
            {
                props = t.GetProperties().Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && (p.PropertyType.IsPrimitive || p.PropertyType.IsEnum || p.PropertyType == typeof(string))).OrderBy(p => p.Name, StringComparer.Ordinal).ToArray();
                sigProps[t] = props;
            }
            foreach (var p in props) w.Write(Convert.ToString(p.GetValue(o, null), System.Globalization.CultureInfo.InvariantCulture) ?? "<null>");
        }

        private static void WriteArr(System.IO.BinaryWriter w, double[] a)
        {
            if (a == null) { w.Write(-1); return; }
            w.Write(a.Length);
            for (int i = 0; i < a.Length; i++) w.Write(a[i]);
        }

        private string ComputeInputSignature(AnalysisResultSet cache, List<MaterialProfile> materials)
        {
            using (var ms = new System.IO.MemoryStream())
            using (var w = new System.IO.BinaryWriter(ms))
            {
                w.Write(cache.Segments); w.Write(FemSolver.IsImperial);
                foreach (var m in materials) WriteObj(w, m);
                foreach (var ln in lines)
                {
                    WriteObj(w, ln);
                    PointF pa, pb;
                    if (nodes.TryGetValue(ln.A, out pa)) { w.Write(pa.X); w.Write(pa.Y); }
                    if (nodes.TryGetValue(ln.B, out pb)) { w.Write(pb.X); w.Write(pb.Y); }
                    SectionProfile prof;
                    if (!string.IsNullOrEmpty(ln.SectionName) && profileProps.TryGetValue(ln.SectionName, out prof)) WriteObj(w, prof); else w.Write("<noprofile>");
                    Dictionary<string, LineAnalysisData> combos;
                    if (!cache.LineResults.TryGetValue(ln.Id, out combos)) { w.Write("<noresult>"); continue; }
                    foreach (var kv in combos.Where(k => k.Key.StartsWith("LRFD")).OrderBy(k => k.Key, StringComparer.Ordinal))
                    {
                        w.Write(kv.Key);
                        WriteArr(w, kv.Value.N); WriteArr(w, kv.Value.M); WriteArr(w, kv.Value.V); WriteArr(w, kv.Value.Mz); WriteArr(w, kv.Value.Vy);
                    }
                }
                w.Flush();
                ms.Position = 0;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    return Convert.ToBase64String(sha.ComputeHash(ms));
            }
        }

        private class DesignCaps { public double Pn, Tn, Mn_z, Mn_yTop, Mn_yB, Mn_z90, Mn_z270, Vnz, Vny; }

        private DesignCaps ComputeCaps(Line ln, SectionProfile profile, MaterialProfile material)
        {
        SectionGenerator generator = new SectionGenerator();
        if (profile.ShapeType == "Lipped C Shape") generator.GenerateLippedC(profile.A, profile.B, profile.C, profile.t, profile.R, 2, 4, 4, 3);
        else generator.GenerateUShape(profile.A, profile.B, profile.t, profile.R, 4, 4, 3);
        double genArea = generator.Area; double genIyy = generator.Iyy; double genIzz = generator.Izz;
        if (profile.IsDoubleProfile) { genArea *= 2; genIyy *= 2; genIzz *= 2; }
        if (profile.GrossArea > 0) { genArea = profile.GrossArea; genIyy = profile.GrossIx; genIzz = profile.GrossIy; }
        double len_conv = FemSolver.IsImperial ? 0.00328084 : 0.001;
        double area_conv = FemSolver.IsImperial ? 1.07639e-5 : 1e-6;
        double inertia_conv = FemSolver.IsImperial ? 1.15822e-10 : 1e-12;
        double fy_conv = FemSolver.IsImperial ? 20.88547 : 1000.0;
        double m_Area = genArea * area_conv; if (m_Area <= 0) m_Area = 0.001;
        double m_Iyy = genIyy * inertia_conv; double m_Izz = genIzz * inertia_conv;
        double m_J = m_Iyy * 0.01; double m_Cw = 0.0;
        double m_ro = Math.Sqrt((m_Iyy + m_Izz) / m_Area);
        double m_xo = 0.0, m_yo = 0.0;
        if (profile.GrossArea > 0)
        {
            m_J = profile.GrossJ * inertia_conv; m_Cw = profile.GrossCw * Math.Pow(len_conv, 6);
            m_xo = profile.GrossXo * len_conv; m_yo = profile.GrossYo * len_conv;
            if (profile.GrossRo > 0) m_ro = profile.GrossRo * len_conv;
        }
        double m_Sf_y = m_Iyy / ((profile.A * len_conv) / 2.0);
        double m_Sf_z = m_Izz / ((profile.B * len_conv) / 2.0);
        if (profile.GrossSx > 0) m_Sf_y = profile.GrossSx * Math.Pow(len_conv, 3);
        if (profile.GrossSy > 0) m_Sf_z = profile.GrossSy * Math.Pow(len_conv, 3);
        double m_Fy = material.Fy * fy_conv;
        var p1 = nodes[ln.A]; var p2 = nodes[ln.B];
        double L_total = Math.Sqrt(Math.Pow(p2.X - p1.X, 2) + Math.Pow(p2.Y - p1.Y, 2));
        double Ly = (ln.Ly == -1) ? L_total : ln.Ly; double Lz = (ln.Lz == -1) ? L_total : ln.Lz;
        double Lt = (ln.Lt == -1) ? L_total : ln.Lt; double LtB = (ln.LtBot == -1) ? L_total : ln.LtBot;
        double E = FemSolver.E; double G = E / (2 * (1 + 0.3));
        if (profile.MaterialE > 0) { E = profile.MaterialE * fy_conv; G = (profile.MaterialG > 0 ? profile.MaterialG : profile.MaterialE / 2.6) * fy_conv; }
        double Pne = Math.Min(AisiDsmDesign.CalculateCompressionGlobal(m_Area, m_Iyy, m_Izz, m_J, m_Cw, m_yo, m_xo, m_ro, Ly, Lz, Lt, ln.Ky, ln.Kz, ln.Kt, E, G, m_Fy), AisiDsmDesign.CalculateCompressionGlobal(m_Area, m_Iyy, m_Izz, m_J, m_Cw, m_yo, m_xo, m_ro, Ly, Lz, LtB, ln.Ky, ln.Kz, ln.KtBot, E, G, m_Fy));
        double Pnl = AisiDsmDesign.CalculateCompressionLocal(Pne, profile.P_crl, m_Area, m_Fy);
        double Pnd = AisiDsmDesign.CalculateCompressionDistortional(profile.P_crd, m_Area, m_Fy);
        double Pn = Math.Min(Pne, Math.Min(Pnl, Pnd));
        double Tn = AisiDsmDesign.CalculateTension(m_Area, m_Fy);
        double Mne_y = AisiDsmDesign.CalculateBendingGlobal(m_Area, m_Izz, m_J, m_Cw, m_ro, m_Sf_y, Lz, Lt, ln.Kz, ln.Kt, E, G, m_Fy);
        double Mnl_y = AisiDsmDesign.CalculateBendingLocal(Mne_y, profile.M_Flange_crl, m_Sf_y, m_Fy);
        double Mnd_y = AisiDsmDesign.CalculateBendingDistortional(profile.M_Flange_crd, m_Sf_y, m_Fy);
        double Mn_y = Math.Min(Mne_y, Math.Min(Mnl_y, Mnd_y));
        double Mne_yB = AisiDsmDesign.CalculateBendingGlobal(m_Area, m_Izz, m_J, m_Cw, m_ro, m_Sf_y, Lz, LtB, ln.Kz, ln.KtBot, E, G, m_Fy);
        double Mn_yB = Math.Min(Mne_yB, Math.Min(AisiDsmDesign.CalculateBendingLocal(Mne_yB, profile.M_Flange_crl, m_Sf_y, m_Fy), Mnd_y));
        double Mn_yTop = Mn_y;
        double Mne_z = m_Sf_z * m_Fy;
        double Mn_z90 = Math.Min(Mne_z, Math.Min(AisiDsmDesign.CalculateBendingLocal(Mne_z, profile.M90_crl, m_Sf_z, m_Fy), AisiDsmDesign.CalculateBendingDistortional(profile.M90_crd, m_Sf_z, m_Fy)));
        double Mn_z270 = Math.Min(Mne_z, Math.Min(AisiDsmDesign.CalculateBendingLocal(Mne_z, profile.M270_crl, m_Sf_z, m_Fy), AisiDsmDesign.CalculateBendingDistortional(profile.M270_crd, m_Sf_z, m_Fy)));
        double Mnl_z = AisiDsmDesign.CalculateBendingLocal(Mne_z, profile.M_Web_crl, m_Sf_z, m_Fy);
        double Mnd_z = AisiDsmDesign.CalculateBendingDistortional(profile.M_Web_crd, m_Sf_z, m_Fy);
        double Mn_z = Math.Min(Mne_z, Math.Min(Mnl_z, Mnd_z));
        if (profile.HasFsa) Mn_z = Math.Min(Mn_z90, Mn_z270);
        double h_web = profile.A * len_conv - 2 * profile.R * len_conv - 2 * profile.t * len_conv;
        if (h_web <= 0) h_web = profile.A * len_conv;
        double Vnz = AisiDsmDesign.CalculateShear(h_web, profile.t * len_conv, E, m_Fy);
        double h_flange = profile.B * len_conv - profile.R * len_conv - profile.t * len_conv;
        if (h_flange <= 0) h_flange = profile.B * len_conv;
        double Vny = AisiDsmDesign.CalculateShear(h_flange, profile.t * len_conv, E, m_Fy) * (profile.ShapeType == "Lipped C Shape" ? 2 : 1);
        if (profile.IsDoubleProfile) { Vnz *= 2; Vny *= 2; }
            return new DesignCaps { Pn = Pn, Tn = Tn, Mn_z = Mn_z, Mn_yTop = Mn_yTop, Mn_yB = Mn_yB, Mn_z90 = Mn_z90, Mn_z270 = Mn_z270, Vnz = Vnz, Vny = Vny };
        }

        private double ComputeMaxDcrForProfile(Line ln, SectionProfile profile, MaterialProfile material, out string note)
        {
            note = "";
            var cache = AnalysisResultCache.Current;
            double phi_c = 0.85, phi_b = 0.90, phi_t = 0.90, phi_v = 0.95;
            if (!profile.HasFsa) { note = "FSA yok"; return -1; }
            if (!cache.LineResults.ContainsKey(ln.Id)) { note = "Analiz sonucu yok"; return -1; }

            SectionGenerator generator = new SectionGenerator();
            if (profile.ShapeType == "Lipped C Shape") generator.GenerateLippedC(profile.A, profile.B, profile.C, profile.t, profile.R, 2, 4, 4, 3);
            else generator.GenerateUShape(profile.A, profile.B, profile.t, profile.R, 4, 4, 3);
            double genArea = generator.Area; double genIyy = generator.Iyy; double genIzz = generator.Izz;
            if (profile.IsDoubleProfile) { genArea *= 2; genIyy *= 2; genIzz *= 2; }
            if (profile.GrossArea > 0) { genArea = profile.GrossArea; genIyy = profile.GrossIx; genIzz = profile.GrossIy; }

            double len_conv = FemSolver.IsImperial ? 0.00328084 : 0.001;
            double area_conv = FemSolver.IsImperial ? 1.07639e-5 : 1e-6;
            double inertia_conv = FemSolver.IsImperial ? 1.15822e-10 : 1e-12;
            double fy_conv = FemSolver.IsImperial ? 20.88547 : 1000.0;

            double m_Area = genArea * area_conv; if (m_Area <= 0) m_Area = 0.001;
            double m_Iyy = genIyy * inertia_conv; double m_Izz = genIzz * inertia_conv;
            double m_J = m_Iyy * 0.01; double m_Cw = 0.0;
            double m_ro = Math.Sqrt((m_Iyy + m_Izz) / m_Area);
            double m_xo = 0.0, m_yo = 0.0;
            if (profile.GrossArea > 0)
            {
                m_J = profile.GrossJ * inertia_conv; m_Cw = profile.GrossCw * Math.Pow(len_conv, 6);
                m_xo = profile.GrossXo * len_conv; m_yo = profile.GrossYo * len_conv;
                if (profile.GrossRo > 0) m_ro = profile.GrossRo * len_conv;
            }
            double m_Sf_y = m_Iyy / ((profile.A * len_conv) / 2.0);
            double m_Sf_z = m_Izz / ((profile.B * len_conv) / 2.0);
            if (profile.GrossSx > 0) m_Sf_y = profile.GrossSx * Math.Pow(len_conv, 3);
            if (profile.GrossSy > 0) m_Sf_z = profile.GrossSy * Math.Pow(len_conv, 3);
            double m_Fy = material.Fy * fy_conv;

            var p1 = nodes[ln.A]; var p2 = nodes[ln.B];
            double L_total = Math.Sqrt(Math.Pow(p2.X - p1.X, 2) + Math.Pow(p2.Y - p1.Y, 2));
            double Ly = (ln.Ly == -1) ? L_total : ln.Ly; double Lz = (ln.Lz == -1) ? L_total : ln.Lz;
            double Lt = (ln.Lt == -1) ? L_total : ln.Lt; double LtB = (ln.LtBot == -1) ? L_total : ln.LtBot;
            double E = FemSolver.E; double G = E / (2 * (1 + 0.3));
            if (profile.MaterialE > 0) { E = profile.MaterialE * fy_conv; G = (profile.MaterialG > 0 ? profile.MaterialG : profile.MaterialE / 2.6) * fy_conv; }

            double Pne = Math.Min(AisiDsmDesign.CalculateCompressionGlobal(m_Area, m_Iyy, m_Izz, m_J, m_Cw, m_yo, m_xo, m_ro, Ly, Lz, Lt, ln.Ky, ln.Kz, ln.Kt, E, G, m_Fy), AisiDsmDesign.CalculateCompressionGlobal(m_Area, m_Iyy, m_Izz, m_J, m_Cw, m_yo, m_xo, m_ro, Ly, Lz, LtB, ln.Ky, ln.Kz, ln.KtBot, E, G, m_Fy));
            double Pnl = AisiDsmDesign.CalculateCompressionLocal(Pne, profile.P_crl, m_Area, m_Fy);
            double Pnd = AisiDsmDesign.CalculateCompressionDistortional(profile.P_crd, m_Area, m_Fy);
            double Pn = Math.Min(Pne, Math.Min(Pnl, Pnd));
            double Tn = AisiDsmDesign.CalculateTension(m_Area, m_Fy);

            double Mne_y = AisiDsmDesign.CalculateBendingGlobal(m_Area, m_Izz, m_J, m_Cw, m_ro, m_Sf_y, Lz, Lt, ln.Kz, ln.Kt, E, G, m_Fy);
            double Mnl_y = AisiDsmDesign.CalculateBendingLocal(Mne_y, profile.M_Flange_crl, m_Sf_y, m_Fy);
            double Mnd_y = AisiDsmDesign.CalculateBendingDistortional(profile.M_Flange_crd, m_Sf_y, m_Fy);
            double Mn_yTop = Math.Min(Mne_y, Math.Min(Mnl_y, Mnd_y));
            double Mne_yB = AisiDsmDesign.CalculateBendingGlobal(m_Area, m_Izz, m_J, m_Cw, m_ro, m_Sf_y, Lz, LtB, ln.Kz, ln.KtBot, E, G, m_Fy);
            double Mn_yB = Math.Min(Mne_yB, Math.Min(AisiDsmDesign.CalculateBendingLocal(Mne_yB, profile.M_Flange_crl, m_Sf_y, m_Fy), Mnd_y));

            double Mne_z = m_Sf_z * m_Fy;
            double Mn_z90 = Math.Min(Mne_z, Math.Min(AisiDsmDesign.CalculateBendingLocal(Mne_z, profile.M90_crl, m_Sf_z, m_Fy), AisiDsmDesign.CalculateBendingDistortional(profile.M90_crd, m_Sf_z, m_Fy)));
            double Mn_z270 = Math.Min(Mne_z, Math.Min(AisiDsmDesign.CalculateBendingLocal(Mne_z, profile.M270_crl, m_Sf_z, m_Fy), AisiDsmDesign.CalculateBendingDistortional(profile.M270_crd, m_Sf_z, m_Fy)));

            double h_web = profile.A * len_conv - 2 * profile.R * len_conv - 2 * profile.t * len_conv;
            if (h_web <= 0) h_web = profile.A * len_conv;
            double Vnz = AisiDsmDesign.CalculateShear(h_web, profile.t * len_conv, E, m_Fy);
            double h_flange = profile.B * len_conv - profile.R * len_conv - profile.t * len_conv;
            if (h_flange <= 0) h_flange = profile.B * len_conv;
            double Vny = AisiDsmDesign.CalculateShear(h_flange, profile.t * len_conv, E, m_Fy) * (profile.ShapeType == "Lipped C Shape" ? 2 : 1);
            if (profile.IsDoubleProfile) { Vnz *= 2; Vny *= 2; }

            var lineDataCache = cache.LineResults[ln.Id];
            var validCombos = lineDataCache.Keys.Where(k => k.StartsWith("LRFD")).ToList();
            double theta = ln.Orientation * Math.PI / 180.0;
            double maxDcr = 0;
            for (int i = 0; i <= cache.Segments; i++)
            {
                foreach (var comboName in validCombos)
                {
                    var data = lineDataCache[comboName];
                    double n_req = data.N[i];
                    double m_total_frame = data.M[i];
                    double v_total_frame = data.V[i];
                    double mz_total_frame = data.Mz != null ? data.Mz[i] : 0.0;
                    double vy_total_frame = data.Vy != null ? data.Vy[i] : 0.0;
                    double my_signed = m_total_frame * Math.Cos(theta) - mz_total_frame * Math.Sin(theta);
                    double mz_signed = m_total_frame * Math.Sin(theta) + mz_total_frame * Math.Cos(theta);
                    double my_req = Math.Abs(my_signed), mz_req = Math.Abs(mz_signed);
                    double vz_req = Math.Abs(v_total_frame * Math.Cos(theta) - vy_total_frame * Math.Sin(theta));
                    double vy_req = Math.Abs(v_total_frame * Math.Sin(theta) + vy_total_frame * Math.Cos(theta));
                    double Mn_z_use = mz_signed < 0 ? Mn_z90 : Mn_z270;
                    double Mn_y_use = my_signed < 0 ? Mn_yB : Mn_yTop;
                    double ab = n_req > 0
                        ? (n_req / (phi_t * Tn)) + (my_req / (phi_b * Mn_y_use)) + (mz_req / (phi_b * Mn_z_use))
                        : (Math.Abs(n_req) / (phi_c * Pn)) + (my_req / (phi_b * Mn_y_use)) + (mz_req / (phi_b * Mn_z_use));
                    double dcr = Math.Max(ab, Math.Max(vz_req / (phi_v * Vnz), vy_req / (phi_v * Vny)));
                    if (double.IsNaN(dcr) || double.IsInfinity(dcr)) dcr = 0;
                    if (dcr > maxDcr) maxDcr = dcr;
                }
            }
            return maxDcr;
        }

        private void ShowSectionAlternatives()
        {
            if (cmbLine.SelectedIndex < 0 || cmbLine.SelectedIndex >= lines.Count) return;
            var ln = lines[cmbLine.SelectedIndex];
            var curProfile = !string.IsNullOrEmpty(ln.SectionName) && profileProps.ContainsKey(ln.SectionName) ? profileProps[ln.SectionName] : null;
            var material = curProfile != null ? curProfile.ResolveMaterial(MaterialDatabase.LoadMaterials(), ln.MaterialName) : MaterialDatabase.LoadMaterials().FirstOrDefault(m => m.Name == ln.MaterialName);
            if (material == null) { MessageBox.Show("Seçili çizgiye malzeme atanmamış / bulunamadı.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            string wUnit = FemSolver.IsImperial ? "kip/ft" : "kN/m";
            var rows = new List<Tuple<SectionProfile, double, double, string>>();
            Cursor = Cursors.WaitCursor;
            try
            {
                var altSource = AlternativeProfiles != null && AlternativeProfiles.Count > 0 ? (IEnumerable<SectionProfile>)AlternativeProfiles : profileProps.Values;
                foreach (var p in altSource.OrderBy(x => x.Name))
                {
                    double density = p.MaterialDensity > 0 ? p.MaterialDensity : 7850.0;
                    double w = p.GrossArea * 1e-6 * density * 9.80665 / 1000.0;
                    if (FemSolver.IsImperial) w *= 0.0685218;
                    string note; double dcr;
                    try { dcr = ComputeMaxDcrForProfile(ln, p, material, out note); }
                    catch (Exception ex) { dcr = -1; note = "Hesaplanamadı: " + ex.Message; }
                    rows.Add(Tuple.Create(p, dcr, w, note));
                }
            }
            finally { Cursor = Cursors.Default; }

            var dlg = new Form { Text = $"Kesit Alternatifleri | Çizgi {ln.Id} | Mevcut kesit: {ln.SectionName} | Malzeme: {ln.MaterialName}", Size = new Size(760, 560), StartPosition = FormStartPosition.CenterParent };
            var grid = new DataGridView { Dock = DockStyle.Fill, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, AllowUserToAddRows = false, ReadOnly = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false };
            grid.Columns.Add("Sec", "Kesit");
            grid.Columns.Add("Dcr", "Maks. DCR");
            grid.Columns.Add("Wt", $"Birim Ağırlık ({wUnit})");
            grid.Columns.Add("Status", "Durum");
            foreach (var r in rows.OrderBy(x => x.Item2 < 0 ? 1 : 0).ThenBy(x => x.Item3))
            {
                bool cur = r.Item1.Name == ln.SectionName;
                string status = r.Item2 < 0 ? r.Item4 : (r.Item2 <= 1.0 ? "OK" : "YETERSİZ");
                int idx = grid.Rows.Add(r.Item1.Name + (cur ? " (mevcut)" : ""), r.Item2 < 0 ? "-" : r.Item2.ToString("0.###"), r.Item3.ToString("0.####"), status);
                var row = grid.Rows[idx];
                if (r.Item2 > 1.0) row.DefaultCellStyle.ForeColor = Color.Red;
                else if (r.Item2 >= 0) row.DefaultCellStyle.ForeColor = Color.DarkGreen;
                else row.DefaultCellStyle.ForeColor = Color.Gray;
                row.Cells["Wt"].Tag = r.Item3;
                if (cur) row.DefaultCellStyle.Font = new System.Drawing.Font(grid.Font, FontStyle.Bold);
            }
            GridDataBar.Apply(grid, "Wt");
            var lbl = new Label { Dock = DockStyle.Bottom, Height = 52, Text = "Not: İç kuvvetler mevcut kesitle yapılan analizden alınır (yeniden analiz yapılmaz); kendi ağırlık değişimi ve servis (sehim) kontrolü dahil değildir.\nAğırlık ölçeği listedeki profillere göre: en hafif = kısa yeşil çubuk, en ağır = tam kırmızı çubuk.", TextAlign = ContentAlignment.MiddleLeft };
            dlg.Controls.Add(grid); dlg.Controls.Add(lbl);
            dlg.Show(this);
        }

        private void CalculateAndDisplay()
        {
            if (cmbLine.SelectedIndex < 0) return;
            Line ln = lines[cmbLine.SelectedIndex];
            gridResults.Rows.Clear();
            if (!allLineDCRs.ContainsKey(ln.Id)) { diagramCanvas.Invalidate(); return; }
            var p1 = nodes[ln.A]; var p2 = nodes[ln.B];
            double L_total = Math.Sqrt(Math.Pow(p2.X - p1.X, 2) + Math.Pow(p2.Y - p1.Y, 2));
            string[] cParts = allLineCompParts[ln.Id];

            double[] dcrs = allLineDCRs[ln.Id]; string[] combos = allLineCombos[ln.Id]; string[] dems = allLineDemands[ln.Id]; string[] caps = allLineCapacities[ln.Id]; string[] forms = allLineFormulas[ln.Id];
            int segs = AnalysisResultCache.Current.Segments;
            for (int i = 0; i <= segs; i++)
            {
                double currentX = L_total * i / segs;
                int r = gridResults.Rows.Add(currentX.ToString("0.###"), combos[i], dems[i], cParts[i], caps[i], forms[i], DcrText(ln.Id, i, dcrs[i]));
                double gv = Gov(ln.Id, i, dcrs[i]);
                if (gv > 0.0) { var rc = GetDCRColor(gv); var st = gridResults.Rows[r].DefaultCellStyle; st.BackColor = rc; st.ForeColor = (rc.R * 299 + rc.G * 587 + rc.B * 114) / 1000 < 128 ? Color.White : Color.Black; st.SelectionBackColor = ControlPaint.Dark(rc, 0.35f); st.SelectionForeColor = Color.White; }
            }
            diagramCanvas.Invalidate();
        }

        private Color GetDCRColor(double dcr)
        {
            if (dcr <= 0.10) return Color.FromArgb(255, 34, 139, 34); if (dcr <= 0.20) return Color.FromArgb(255, 50, 205, 50); if (dcr <= 0.30) return Color.FromArgb(255, 144, 238, 144); if (dcr <= 0.40) return Color.FromArgb(255, 173, 255, 47); if (dcr <= 0.50) return Color.FromArgb(255, 255, 255, 0); if (dcr <= 0.60) return Color.FromArgb(255, 255, 215, 0); if (dcr <= 0.70) return Color.FromArgb(255, 255, 165, 0); if (dcr <= 0.80) return Color.FromArgb(255, 255, 140, 0); if (dcr <= 0.90) return Color.FromArgb(255, 255, 69, 0); if (dcr <= 1.00) return Color.FromArgb(255, 255, 0, 0); return Color.FromArgb(255, 139, 0, 0);
        }

        private Color GetHeatMapColor(double ratio)
        {
            ratio = Math.Max(0, Math.Min(1, ratio)); int r = 0, g = 0, b = 0;
            if (ratio < 0.25) { r = 0; g = (int)(255 * (ratio / 0.25)); b = 255; }
            else if (ratio < 0.5) { r = 0; g = 255; b = (int)(255 * (1 - (ratio - 0.25) / 0.25)); }
            else if (ratio < 0.75) { r = (int)(255 * ((ratio - 0.5) / 0.25)); g = 255; b = 0; }
            else { r = 255; g = (int)(255 * (1 - (ratio - 0.75) / 0.25)); b = 0; }
            return Color.FromArgb(255, r, g, b);
        }

        private void DiagramCanvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var cache = AnalysisResultCache.Current; if (nodes.Count == 0 || cache == null || allLineDCRs.Count == 0) return;
            int w = paintW > 0 ? paintW : diagramCanvas.Width; int h = paintH > 0 ? paintH : diagramCanvas.Height; float margin = 60f;
            float minX = nodes.Values.Min(v => v.X); float maxX = nodes.Values.Max(v => v.X); float minY = nodes.Values.Min(v => v.Y); float maxY = nodes.Values.Max(v => v.Y);
            if (Math.Abs(maxX - minX) < 1e-6f) { minX -= 1; maxX += 1; }
            if (Math.Abs(maxY - minY) < 1e-6f) { minY -= 0.05f; maxY += 0.05f; }
            float sx = (w - 2 * margin) / (maxX - minX); float sy = (h - 2 * margin) / (maxY - minY);
            float dZoom = (Math.Abs(maxY - minY) <= 0.11f) ? sx : Math.Max(0.01f, Math.Min(sx, sy));
            float cx = (minX + maxX) / 2f; float cy = (minY + maxY) / 2f; float panX = w / 2f - cx * dZoom; float panY = h / 2f + cy * dZoom;

            Func<PointF, PointF> toPix = (world) => { float bx = panX + world.X * dZoom, by = panY - world.Y * dZoom; return new PointF(viewPan.X + bx * viewZoom, viewPan.Y + by * viewZoom); };
            int selectedLineId = cmbLine.SelectedIndex >= 0 ? lines[cmbLine.SelectedIndex].Id : -1;

            foreach (var ln in lines)
            {
                if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                var pA = toPix(nodes[ln.A]); var pB = toPix(nodes[ln.B]);
                bool isSelected = (ln.Id == selectedLineId && diagSelected);
                float lineW = isSelected ? 6f : 4f;

                using (var pBg = new Pen(isSelected ? Color.Magenta : Color.DarkGray, isSelected ? lineW + 6f : lineW + 2f)) g.DrawLine(pBg, pA, pB);

                if (allLineDCRs.ContainsKey(ln.Id))
                {
                    double[] dcrs = allLineDCRs[ln.Id];
                    float dx = pB.X - pA.X; float dy = pB.Y - pA.Y; float L_pix = (float)Math.Sqrt(dx * dx + dy * dy);

                    if (L_pix > 0)
                    {
                        float nx = -dy / L_pix; float ny = dx / L_pix;
                        for (int i = 0; i < cache.Segments; i++)
                        {
                            float px1 = pA.X + (dx * i / cache.Segments); float py1 = pA.Y + (dy * i / cache.Segments);
                            float px2 = pA.X + (dx * (i + 1) / cache.Segments); float py2 = pA.Y + (dy * (i + 1) / cache.Segments);
                            double segDCR = Math.Max(Gov(ln.Id, i, dcrs[i]), Gov(ln.Id, i + 1, dcrs[i + 1]));
                            using (var pSeg = new Pen(GetDCRColor(segDCR), lineW)) { pSeg.StartCap = System.Drawing.Drawing2D.LineCap.Flat; pSeg.EndCap = System.Drawing.Drawing2D.LineCap.Flat; g.DrawLine(pSeg, px1, py1, px2, py2); }
                        }
                    }

                    // Çizgi numarası gösterimi
                    if (chkShowLineIds != null && chkShowLineIds.Checked)
                    {
                        var mid = new PointF((pA.X + pB.X) / 2f, (pA.Y + pB.Y) / 2f);
                        var idSz = g.MeasureString(ln.Id.ToString(), this.Font);
                        using (var bg = new SolidBrush(Color.FromArgb(200, Color.White)))
                        {
                            g.FillRectangle(bg, new RectangleF(mid.X - idSz.Width / 2f - 2f, mid.Y - idSz.Height / 2f - 1f, idSz.Width + 4f, idSz.Height + 2f));
                        }
                        g.DrawString(ln.Id.ToString(), this.Font, Brushes.Black, mid.X - idSz.Width / 2f, mid.Y - idSz.Height / 2f);
                    }

                    if (dcrs.Length > 0)
                    {
                        double lineMaxDcr = GovMax(ln.Id, dcrs);
                        string dcrTxt = lineMaxDcr.ToString("0.00");
                        float ddx = pB.X - pA.X, ddy = pB.Y - pA.Y; float dLen = (float)Math.Sqrt(ddx * ddx + ddy * ddy);
                        if (dLen > 0)
                        {
                            float nnx = -ddy / dLen, nny = ddx / dLen;
                            if (nny > 0 || (Math.Abs(nny) < 1e-4f && nnx < 0)) { nnx = -nnx; nny = -nny; }
                            var dcrFont = this.Font;
                            var dSz = g.MeasureString(dcrTxt, dcrFont);
                            float off = 14f + Math.Abs(nnx) * dSz.Width / 2f + Math.Abs(nny) * dSz.Height / 2f;
                            var dmid = new PointF((pA.X + pB.X) / 2f + nnx * off, (pA.Y + pB.Y) / 2f + nny * off);
                            var dRect = new RectangleF(dmid.X - dSz.Width / 2f - 2f, dmid.Y - dSz.Height / 2f - 1f, dSz.Width + 4f, dSz.Height + 2f);
                            using (var dbg = new SolidBrush(GetDCRColor(lineMaxDcr))) g.FillRectangle(dbg, dRect);
                            g.DrawRectangle(Pens.Black, dRect.X, dRect.Y, dRect.Width, dRect.Height);
                            g.DrawString(dcrTxt, dcrFont, Brushes.Black, dmid.X - dSz.Width / 2f, dmid.Y - dSz.Height / 2f);
                        }
                    }
                }
            }
            foreach (var kv in nodes)
            {
                int nodeId = kv.Key;
                var p = toPix(kv.Value);
                g.FillEllipse(Brushes.Black, p.X - 4, p.Y - 4, 8, 8);

                // Node numarası gösterimi
                if (chkShowNodeIds != null && chkShowNodeIds.Checked)
                {
                    var sz = g.MeasureString(nodeId.ToString(), this.Font);
                    g.DrawString(nodeId.ToString(), this.Font, Brushes.DarkBlue, p.X - sz.Width / 2f, p.Y - sz.Height / 2f - 12f);
                }

                // Mesnet çizimleri (Eğer node üzerinde mesnet varsa)
                if (cache.Supports != null && cache.Supports.TryGetValue(nodeId, out SupportCondition st))
                {
                    // Sadece herhangi bir serbestlik kısıtlandıysa çizim yap
                    if (st.Tx || st.Ty || st.Rz || st.Tz || st.Rx || st.Ry)
                    {
                        float apexY = p.Y + 6f; float triH = 12f; float halfBase = 10f;

                        // Yeni Bool mantığı ile mesnet tiplerini belirliyoruz
                        bool isFixed = st.Tx && st.Ty && st.Rz;
                        bool isPin = st.Tx && st.Ty && !st.Rz;
                        bool isRollerY = !st.Tx && st.Ty && !st.Rz;
                        bool isRollerX = st.Tx && !st.Ty && !st.Rz;

                        // RollerY, Pin veya Fixed için standart dikey üçgen
                        if (isRollerY || isPin || isFixed)
                        {
                            var pts = new PointF[] { new PointF(p.X, apexY), new PointF(p.X + halfBase, apexY + triH), new PointF(p.X - halfBase, apexY + triH) };
                            using (var brushSup = new SolidBrush(Color.Gray)) g.FillPolygon(brushSup, pts);
                            using (var penSup = new Pen(Color.Black, 1f)) g.DrawPolygon(penSup, pts);
                        }

                        // RollerY alt çizgisi
                        if (isRollerY)
                        {
                            using (var penLine = new Pen(Color.Black, 3f))
                                g.DrawLine(penLine, p.X - halfBase - 6f, apexY + triH + 3f, p.X + halfBase + 6f, apexY + triH + 3f);
                        }
                        // RollerX için yatay üçgen ve dikey çizgi
                        else if (isRollerX)
                        {
                            float apexX = p.X - 6f; float triW = 12f; float halfBaseX = 10f;
                            var ptsX = new PointF[] { new PointF(apexX, p.Y), new PointF(apexX - triW, p.Y + halfBaseX), new PointF(apexX - triW, p.Y - halfBaseX) };
                            using (var brushSupX = new SolidBrush(Color.Gray)) g.FillPolygon(brushSupX, ptsX);
                            using (var penSupX = new Pen(Color.Black, 1f)) g.DrawPolygon(penSupX, ptsX);
                            using (var penLine = new Pen(Color.Black, 3f))
                                g.DrawLine(penLine, apexX - triW - 3f, p.Y - halfBaseX - 6f, apexX - triW - 3f, p.Y + halfBaseX + 6f);
                        }

                        // Ankastre için kalın alt çizgi
                        if (isFixed)
                        {
                            using (var penLine = new Pen(Color.Black, 4f))
                                g.DrawLine(penLine, p.X - halfBase - 4f, apexY + triH + 2f, p.X + halfBase + 4f, apexY + triH + 2f);
                        }

                        // Eğer özel/tanımsız bir kombinasyon seçilmişse (Örn: Sadece Rz tutulu) genel bir mor kutu çiz
                        if (!isFixed && !isPin && !isRollerY && !isRollerX && (st.Tx || st.Ty || st.Rz))
                        {
                            using (var brushSup = new SolidBrush(Color.Purple)) g.FillRectangle(brushSup, p.X - 6, p.Y + 4, 12, 12);
                            using (var penSup = new Pen(Color.Black, 1f)) g.DrawRectangle(penSup, p.X - 6, p.Y + 4, 12, 12);
                        }
                    }
                }
            }
        }

        private Bitmap CreateDeflGroupBitmap(DeflResult dr, int width, int height)
        {
            Bitmap bmp = new Bitmap(width, height);
            using (Graphics g = Graphics.FromImage(bmp))
            using (var fnt = new System.Drawing.Font("Arial", 10))
            using (var fntB = new System.Drawing.Font("Arial", 12, FontStyle.Bold))
            {
                g.Clear(Color.White);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                string dUnit = FemSolver.IsImperial ? "in" : "mm";
                string lUnit = FemSolver.IsImperial ? "ft" : "m";
                var pts = dr.Pts.OrderBy(p => p.X).ToList();
                float left = 80, right = width - 40, top = 50, bottom = height - 50;
                float span = (float)Math.Max(dr.Span, 1e-6);
                double maxAbs = Math.Max(dr.Allow, pts.Count > 0 ? pts.Max(p => Math.Abs(p.Y)) : 0) * 1.15;
                if (maxAbs < 1e-9) maxAbs = 1;
                float midY = (top + bottom) / 2f;
                Func<float, float> sxF = x => left + (right - left) * x / span;
                Func<double, float> syF = y => midY + (float)(y / maxAbs) * (bottom - top) / 2f;

                g.DrawLine(Pens.Black, left, midY, right, midY);
                g.DrawLine(Pens.Gray, left, top, left, bottom);
                using (var limPen = new Pen(Color.Red, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                {
                    g.DrawLine(limPen, left, syF(dr.Allow), right, syF(dr.Allow));
                    g.DrawLine(limPen, left, syF(-dr.Allow), right, syF(-dr.Allow));
                }
                g.DrawString($"+δallow = {dr.Allow:0.###} {dUnit}", fnt, Brushes.Red, right - 170, syF(dr.Allow) + 2);
                g.DrawString($"-δallow", fnt, Brushes.Red, right - 170, syF(-dr.Allow) - 16);

                if (pts.Count > 1)
                {
                    var poly = new List<PointF> { new PointF(sxF(pts[0].X), midY) };
                    poly.AddRange(pts.Select(p => new PointF(sxF(p.X), syF(p.Y))));
                    poly.Add(new PointF(sxF(pts[pts.Count - 1].X), midY));
                    using (var br = new SolidBrush(Color.FromArgb(70, Color.SteelBlue))) g.FillPolygon(br, poly.ToArray());
                    using (var pen = new Pen(Color.SteelBlue, 2f)) g.DrawLines(pen, pts.Select(p => new PointF(sxF(p.X), syF(p.Y))).ToArray());
                    var pm = pts.OrderByDescending(p => Math.Abs(p.Y)).First();
                    var pp = new PointF(sxF(pm.X), syF(pm.Y));
                    g.FillEllipse(Brushes.DarkBlue, pp.X - 4, pp.Y - 4, 8, 8);
                    g.DrawString($"δmax = {Math.Abs(pm.Y):0.###} {dUnit} @ {pm.X:0.###} {lUnit}", fnt, Brushes.DarkBlue, Math.Min(pp.X + 6, right - 220), pp.Y + (pm.Y >= 0 ? 4 : -18));
                }

                g.DrawString("0", fnt, Brushes.Black, left - 5, bottom + 5);
                g.DrawString($"{span:0.###} {lUnit}", fnt, Brushes.Black, right - 50, bottom + 5);
                g.DrawString($"Node {dr.G.StartNode}", fnt, Brushes.Black, left - 30, midY - 18);
                g.DrawString($"Node {dr.G.EndNode}", fnt, Brushes.Black, right - 50, midY - 18);
                double dcr = dr.Allow > 0 ? dr.Defl / dr.Allow : 0;
                g.DrawString($"Deflection Group: {dr.G.Name} | Combination: {dr.G.ServiceCombo} | {(dr.G.Gravity ? "Gravity" : "Normal to chord")} | DCR = {dcr:0.###}", fntB, Brushes.DarkBlue, 10, 10);
                g.DrawRectangle(Pens.Black, 0, 0, width - 1, height - 1);
            }
            return bmp;
        }

        private Bitmap CreateDiagramBitmap(string forceType, string comboName, Line criticalLine, int width, int height)
        {
            Bitmap bmp = new Bitmap(width, height);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                var cache = AnalysisResultCache.Current;
                int segments = cache.Segments;

                float margin = 60f;
                float minX = nodes.Values.Min(v => v.X); float maxX = nodes.Values.Max(v => v.X);
                float minY = nodes.Values.Min(v => v.Y); float maxY = nodes.Values.Max(v => v.Y);
                if (Math.Abs(maxX - minX) < 1e-6f) { minX -= 1; maxX += 1; }
                if (Math.Abs(maxY - minY) < 1e-6f) { minY -= 1; maxY += 1; }

                float sx = (width - 2 * margin) / (maxX - minX);
                float sy = (height - 2 * margin) / (maxY - minY);
                float zoom = Math.Max(0.01f, Math.Min(sx, sy));
                float cx = (minX + maxX) / 2f; float cy = (minY + maxY) / 2f;
                float panX = width / 2f - cx * zoom;
                float panY = height / 2f + cy * zoom;

                Func<PointF, PointF> toPix = (world) => new PointF(panX + world.X * zoom, panY - world.Y * zoom);

                if (forceType == "D")
                {
                    var U_combo = results[comboName].U;
                    double uMult = FemSolver.IsImperial ? 12.0 : 1000.0;
                    double maxDispGlobal = 1e-9;

                    for (int i = 0; i < U_combo.Length / 3; i++)
                    {
                        double ux = U_combo[i * 3] * uMult; double uy = U_combo[i * 3 + 1] * uMult;
                        double mag = Math.Sqrt(ux * ux + uy * uy); if (mag > maxDispGlobal) maxDispGlobal = mag;
                    }

                    var relDCache = new Dictionary<int, double[]>();
                    foreach (var ln in lines)
                    {
                        // YENİ HALİ: En sona AnalysisResultCache.Current.Supports eklendi
                        InternalForceCalculator.GetLineDataShared(ln, comboName, segments, nodes, nodeMap, lineLoads, results, out double[] X, out double[] M_dummy, out double[] V_dummy, out double[] N_dummy, out double[] D, out _, out _, AnalysisResultCache.Current.Supports);

                        double[] rel_D_arr = new double[segments + 1];
                        double d_A = D[0]; double d_B = D[segments];

                        // Eksik operatörler düzeltildi
                        for (int i = 0; i <= segments; i++) { rel_D_arr[i] = D[i] - (d_A + (d_B - d_A) * ((float)i / segments)); }
                        relDCache[ln.Id] = rel_D_arr;

                        var pA_w = nodes[ln.A]; var pB_w = nodes[ln.B];
                        float dx_w = pB_w.X - pA_w.X; float dy_w = pB_w.Y - pA_w.Y;

                        // Eksik operatörler düzeltildi
                        float L_w = (float)Math.Sqrt(dx_w * dx_w + dy_w * dy_w);
                        if (L_w < 1e-5) continue;

                        float nx = -dy_w / L_w; float ny = dx_w / L_w;
                        double ux_A = U_combo[nodeMap[ln.A] * 3] * uMult; double uy_A = U_combo[nodeMap[ln.A] * 3 + 1] * uMult;
                        double ux_B = U_combo[nodeMap[ln.B] * 3] * uMult; double uy_B = U_combo[nodeMap[ln.B] * 3 + 1] * uMult;

                        for (int i = 0; i <= segments; i++)
                        {
                            float r = (float)i / segments;
                            double rel_D = rel_D_arr[i];

                            // Eksik operatörler düzeltildi
                            double real_ux = ux_A + (ux_B - ux_A) * r + rel_D * nx;
                            double real_uy = uy_A + (uy_B - uy_A) * r + rel_D * ny;
                            double dispMag = Math.Sqrt(real_ux * real_ux + real_uy * real_uy);

                            if (dispMag > maxDispGlobal) maxDispGlobal = dispMag;
                        }
                    }

                    float maxPixels = 40f;
                    float scalePx = (float)(maxPixels / maxDispGlobal);
                    float scaleWorld = scalePx / zoom;

                    using (var dashedPen = new Pen(Color.LightGray, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                    {
                        foreach (var ln in lines) g.DrawLine(dashedPen, toPix(nodes[ln.A]), toPix(nodes[ln.B]));
                    }

                    var displacedNodesPx = new Dictionary<int, PointF>();
                    foreach (var kv in nodes)
                    {
                        int id = kv.Key;
                        double ux_mm = U_combo[nodeMap[id] * 3] * uMult; double uy_mm = U_combo[nodeMap[id] * 3 + 1] * uMult;
                        float x_def_w = kv.Value.X + (float)(ux_mm * scaleWorld); float y_def_w = kv.Value.Y + (float)(uy_mm * scaleWorld);
                        displacedNodesPx[id] = toPix(new PointF(x_def_w, y_def_w));
                    }

                    foreach (var ln in lines)
                    {
                        var pA_w = nodes[ln.A]; var pB_w = nodes[ln.B];
                        float dx_w = pB_w.X - pA_w.X; float dy_w = pB_w.Y - pA_w.Y;
                        float L_w = (float)Math.Sqrt(dx_w * dx_w + dy_w * dy_w);
                        if (L_w < 1e-5) continue;
                        float nx = -dy_w / L_w; float ny = dx_w / L_w;
                        double ux_A = U_combo[nodeMap[ln.A] * 3] * uMult; double uy_A = U_combo[nodeMap[ln.A] * 3 + 1] * uMult;
                        double ux_B = U_combo[nodeMap[ln.B] * 3] * uMult; double uy_B = U_combo[nodeMap[ln.B] * 3 + 1] * uMult;
                        PointF defA_px = displacedNodesPx[ln.A]; PointF defB_px = displacedNodesPx[ln.B];

                        for (int i = 0; i < segments; i++)
                        {
                            float r1 = (float)i / segments; float r2 = (float)(i + 1) / segments;
                            double rel_D1 = relDCache[ln.Id][i]; double rel_D2 = relDCache[ln.Id][i + 1];
                            double real_ux1 = ux_A + (ux_B - ux_A) * r1 + rel_D1 * nx; double real_uy1 = uy_A + (uy_B - uy_A) * r1 + rel_D1 * ny;
                            double dispMag1 = Math.Sqrt(real_ux1 * real_ux1 + real_uy1 * real_uy1);
                            double real_ux2 = ux_A + (ux_B - ux_A) * r2 + rel_D2 * nx; double real_uy2 = uy_A + (uy_B - uy_A) * r2 + rel_D2 * ny;
                            double dispMag2 = Math.Sqrt(real_ux2 * real_ux2 + real_uy2 * real_uy2);
                            double avgDisp = (dispMag1 + dispMag2) / 2.0; double ratio = avgDisp / maxDispGlobal;

                            float shiftX1_px = (float)(rel_D1 * nx * scalePx); float shiftY1_px = -(float)(rel_D1 * ny * scalePx);
                            float shiftX2_px = (float)(rel_D2 * nx * scalePx); float shiftY2_px = -(float)(rel_D2 * ny * scalePx);
                            float x_interp1 = defA_px.X + (defB_px.X - defA_px.X) * r1; float y_interp1 = defA_px.Y + (defB_px.Y - defA_px.Y) * r1;
                            float x_interp2 = defA_px.X + (defB_px.X - defA_px.X) * r2; float y_interp2 = defA_px.Y + (defB_px.Y - defA_px.Y) * r2;

                            using (var pen = new Pen(GetHeatMapColor(ratio), ln.Id == criticalLine.Id ? 4.5f : 2.5f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                            {
                                g.DrawLine(pen, new PointF(x_interp1 + shiftX1_px, y_interp1 + shiftY1_px), new PointF(x_interp2 + shiftX2_px, y_interp2 + shiftY2_px));
                            }
                        }
                    }

                    foreach (var kv in displacedNodesPx)
                    {
                        int id = kv.Key; var p_px = kv.Value; g.FillEllipse(Brushes.Red, p_px.X - 3, p_px.Y - 3, 6, 6);
                        double ux_mm = U_combo[nodeMap[id] * 3] * uMult; double uy_mm = U_combo[nodeMap[id] * 3 + 1] * uMult;
                        if (Math.Abs(ux_mm) > 1e-4 || Math.Abs(uy_mm) > 1e-4)
                        {
                            string lbl = $"({ux_mm:0.##}, {uy_mm:0.##})";
                            var tSz = g.MeasureString(lbl, new System.Drawing.Font("Arial", 8f));
                            float drawX = p_px.X - tSz.Width - 5f; float drawY = p_px.Y - tSz.Height / 2f;
                            using (var bgBrush = new SolidBrush(Color.FromArgb(200, Color.White))) g.FillRectangle(bgBrush, drawX - 1, drawY - 1, tSz.Width + 2, tSz.Height + 2);
                            g.DrawString(lbl, new System.Drawing.Font("Arial", 8f), Brushes.DarkRed, drawX, drawY);
                        }
                    }

                    int legX = width - 100, legY = 30, legW = 15, legH = 100;
                    for (int i = 0; i < legH; i++) { double ratio = 1.0 - (double)i / legH; using (var pen = new Pen(GetHeatMapColor(ratio))) g.DrawLine(pen, legX, legY + i, legX + legW, legY + i); }
                    g.DrawRectangle(Pens.Black, legX, legY, legW, legH);
                    string unitD = FemSolver.IsImperial ? "in" : "mm";
                    g.DrawString($"{maxDispGlobal:0.###} {unitD}", new System.Drawing.Font("Arial", 8f), Brushes.Black, legX + legW + 5, legY - 5);
                    g.DrawString($"{(maxDispGlobal / 2.0):0.###} {unitD}", new System.Drawing.Font("Arial", 8f), Brushes.Black, legX + legW + 5, legY + legH / 2 - 5);
                    g.DrawString($"0 {unitD}", new System.Drawing.Font("Arial", 8f), Brushes.Black, legX + legW + 5, legY + legH - 5);

                    if (profileProps.TryGetValue(criticalLine.SectionName ?? "", out var critProfile) && critProfile.GrossArea > 0)
                    {
                        var pcA = nodes[criticalLine.A]; var pcB = nodes[criticalLine.B];
                        double Lcrit = Math.Sqrt(Math.Pow(pcB.X - pcA.X, 2) + Math.Pow(pcB.Y - pcA.Y, 2));
                        EffectiveInertia.GetFactors(criticalLine, Lcrit, critProfile, MaterialDatabase.LoadMaterials(), out double fStrongC, out double fWeakC);
                        bool impC = FemSolver.IsImperial;
                        double iConvC = impC ? 1.0 / 416231.4256 : 1.0;
                        string iUnit = impC ? "in^4" : "mm^4";
                        string iTxt = $"Line {criticalLine.Id} (E: {FemSolver.E:0.###})\n" +
                                      $"Strong: Ig = {critProfile.GrossIx * iConvC:0.###} {iUnit}\n" +
                                      $"        Ieff = {critProfile.GrossIx * iConvC * fStrongC:0.###} {iUnit} (x{fStrongC:0.###})\n" +
                                      $"Weak:   Ig = {critProfile.GrossIy * iConvC:0.###} {iUnit}\n" +
                                      $"        Ieff = {critProfile.GrossIy * iConvC * fWeakC:0.###} {iUnit} (x{fWeakC:0.###})";
                        g.DrawString(iTxt, new System.Drawing.Font("Arial", 8f), Brushes.Black, Math.Max(10, width - 270), legY + legH + 20);
                    }

                    g.DrawString($"Diagram: Deflection Heat Map (D) | Combination: {comboName} | Critical Line: {criticalLine.Id} (Thick)", new System.Drawing.Font("Arial", 12, FontStyle.Bold), Brushes.DarkBlue, 10, 10); return bmp;
                }

                double maxVal = 1e-6;
                var lineDataList = new Dictionary<int, double[]>();

                foreach (var ln in lines)
                {
                    InternalForceCalculator.GetLineDataShared(ln, comboName, segments, nodes, nodeMap, lineLoads, results, out double[] X, out double[] My_frame, out double[] Vz_frame, out double[] N, out double[] D, out double[] Mz_frame, out double[] Vy_frame, AnalysisResultCache.Current.Supports); 
                    double theta = ln.Orientation * Math.PI / 180.0;
                    double[] targetData = new double[segments + 1];

                    for (int i = 0; i <= segments; i++)
                    {
                        if (forceType == "N") targetData[i] = N[i];
                        else if (forceType == "Vz") targetData[i] = Vz_frame[i] * Math.Cos(theta) - Vy_frame[i] * Math.Sin(theta);
                        else if (forceType == "Vy") targetData[i] = Vz_frame[i] * Math.Sin(theta) + Vy_frame[i] * Math.Cos(theta);
                        else if (forceType == "My") targetData[i] = My_frame[i] * Math.Cos(theta) - Mz_frame[i] * Math.Sin(theta);
                        else if (forceType == "Mz") targetData[i] = My_frame[i] * Math.Sin(theta) + Mz_frame[i] * Math.Cos(theta);
                    }

                    lineDataList[ln.Id] = targetData;
                    foreach (var val in targetData) if (Math.Abs(val) > maxVal) maxVal = Math.Abs(val);
                }

                float maxDiagHeight = 50f;
                float dirMult = (forceType == "My" || forceType == "Mz") ? 1f : -1f;

                foreach (var ln in lines)
                {
                    var pA = toPix(nodes[ln.A]);
                    var pB = toPix(nodes[ln.B]);
                    float dx = pB.X - pA.X; float dy = pB.Y - pA.Y;
                    float L_px = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (L_px < 1e-3) continue;
                    float nx = -dy / L_px; float ny = dx / L_px;

                    var targetData = lineDataList[ln.Id];
                    double maxInLine = double.MinValue;
                    double minInLine = double.MaxValue;
                    int maxIdx = 0, minIdx = 0;

                    for (int i = 0; i < segments; i++)
                    {
                        float px1 = pA.X + dx * i / segments; float py1 = pA.Y + dy * i / segments;
                        float px2 = pA.X + dx * (i + 1) / segments; float py2 = pA.Y + dy * (i + 1) / segments;
                        float off1 = (float)(dirMult * targetData[i] / maxVal) * maxDiagHeight;
                        float off2 = (float)(dirMult * targetData[i + 1] / maxVal) * maxDiagHeight;

                        PointF[] poly = new PointF[] { new PointF(px1, py1), new PointF(px1 + nx * off1, py1 + ny * off1), new PointF(px2 + nx * off2, py2 + ny * off2), new PointF(px2, py2) };
                        double avgVal = (targetData[i] + targetData[i + 1]) / 2.0;
                        Color fillColor = avgVal >= 0 ? Color.FromArgb(120, 100, 150, 255) : Color.FromArgb(120, 255, 100, 100);
                        g.FillPolygon(new SolidBrush(fillColor), poly);
                        g.DrawPolygon(Pens.SlateGray, poly);

                        if (targetData[i] > maxInLine) { maxInLine = targetData[i]; maxIdx = i; }
                        if (targetData[i] < minInLine) { minInLine = targetData[i]; minIdx = i; }
                    }

                    if (targetData[segments] > maxInLine) { maxInLine = targetData[segments]; maxIdx = segments; }
                    if (targetData[segments] < minInLine) { minInLine = targetData[segments]; minIdx = segments; }

                    bool isCritical = (ln.Id == criticalLine.Id);
                    g.DrawLine(new Pen(isCritical ? Color.Red : Color.Black, isCritical ? 3f : 1.5f), pA, pB);

                    if (Math.Abs(maxVal) > 1e-6)
                    {
                        Action<int, double> drawVal = (idx, val) => {
                            if (Math.Abs(val) < 1e-4) return;
                            float px = pA.X + dx * idx / segments;
                            float py = pA.Y + dy * idx / segments;
                            float off = (float)(dirMult * val / maxVal) * maxDiagHeight;
                            PointF pt = new PointF(px + nx * off, py + ny * off);

                            string txt = val.ToString("0.###");
                            var tSz = g.MeasureString(txt, new System.Drawing.Font("Arial", 9));
                            float pushDir = off >= 0 ? 1f : -1f;

                            float drawX = pt.X + nx * pushDir * 12f - tSz.Width / 2f;
                            float drawY = pt.Y + ny * pushDir * 12f - tSz.Height / 2f;

                            using (var textBgBrush = new SolidBrush(Color.FromArgb(180, Color.White)))
                                g.FillRectangle(textBgBrush, drawX - 2, drawY - 1, tSz.Width + 4, tSz.Height + 2);

                            g.DrawString(txt, new System.Drawing.Font("Arial", 9), Brushes.Black, drawX, drawY);

                            using (var dashPen = new Pen(Color.Gray, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                                g.DrawLine(dashPen, new PointF(px, py), pt);
                        };

                        if (maxInLine > 1e-4) drawVal(maxIdx, maxInLine);
                        if (minInLine < -1e-4) drawVal(minIdx, minInLine);
                    }
                }

                foreach (var node in nodes.Values)
                {
                    var p = toPix(node);
                    g.FillEllipse(Brushes.Black, p.X - 3, p.Y - 3, 6, 6);
                }

                string unit = forceType == "N" || forceType == "Vz" || forceType == "Vy" ? (FemSolver.IsImperial ? "kip" : "kN") : (FemSolver.IsImperial ? "kip-ft" : "kNm");
                g.DrawString($"Diagram: {forceType} ({unit}) | Combination: {comboName} | Critical Line: {criticalLine.Id} (Red)", new System.Drawing.Font("Arial", 12, FontStyle.Bold), Brushes.DarkBlue, 10, 10); g.DrawRectangle(Pens.Black, 0, 0, width - 1, height - 1);
            }
            return bmp;
        }

        private void ClearDiagramSelection()
        {
            diagSelected = false;
            gridResults.ClearSelection();
            gridResults.CurrentCell = null;
            diagramCanvas.Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && (diagSelected || gridResults.SelectedRows.Count > 0)) { ClearDiagramSelection(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void OpenWorstSegmentAt(Point pt, bool open)
        {
            if (nodes.Count == 0 || allLineDCRs.Count == 0) return;
            int w = diagramCanvas.Width, h = diagramCanvas.Height; float margin = 60f;
            float minX = nodes.Values.Min(v => v.X), maxX = nodes.Values.Max(v => v.X), minY = nodes.Values.Min(v => v.Y), maxY = nodes.Values.Max(v => v.Y);
            if (Math.Abs(maxX - minX) < 1e-6f) { minX -= 1; maxX += 1; }
            if (Math.Abs(maxY - minY) < 1e-6f) { minY -= 0.05f; maxY += 0.05f; }
            float sx = (w - 2 * margin) / (maxX - minX), sy = (h - 2 * margin) / (maxY - minY);
            float dZoom = (Math.Abs(maxY - minY) <= 0.11f) ? sx : Math.Max(0.01f, Math.Min(sx, sy));
            float cx = (minX + maxX) / 2f, cy = (minY + maxY) / 2f, panX = w / 2f - cx * dZoom, panY = h / 2f + cy * dZoom;
            Func<PointF, PointF> toPix = (world) => new PointF(viewPan.X + (panX + world.X * dZoom) * viewZoom, viewPan.Y + (panY - world.Y * dZoom) * viewZoom);
            int best = -1; double bestD = 10;
            for (int i = 0; i < lines.Count; i++)
            {
                var ln = lines[i];
                if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                var a = toPix(nodes[ln.A]); var b = toPix(nodes[ln.B]);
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
            var dcrs = allLineDCRs.ContainsKey(lines[best].Id) ? allLineDCRs[lines[best].Id] : null;
            if (dcrs == null || dcrs.Length == 0 || gridResults.Rows.Count != dcrs.Length) { diagSelected = false; diagramCanvas.Invalidate(); return; }
            int mi = 0; for (int i = 1; i < dcrs.Length; i++) if (dcrs[i] > dcrs[mi]) mi = i;
            gridResults.CurrentCell = gridResults.Rows[mi].Cells[0];
            ShowSegmentDetail();
            diagSelected = false; diagramCanvas.Invalidate();
        }

        private void ShowSegmentDetail()
        {
            var cache = AnalysisResultCache.Current;
            if (cmbLine.SelectedIndex < 0 || cache == null || gridResults.CurrentRow == null) return;
            Line ln = lines[cmbLine.SelectedIndex];
            int idx = gridResults.CurrentRow.Index;
            if (!allLineDCRs.ContainsKey(ln.Id) || idx < 0 || idx >= allLineDCRs[ln.Id].Length || allLineDCRs[ln.Id][idx] <= 0)
            {
                MessageBox.Show("No calculation available for the selected segment.", "Segment Detail", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                var ms = new MemoryStream();
                var doc = new Document(PageSize.A4, 30, 30, 40, 40);
                PdfWriter.GetInstance(doc, ms);
                doc.Open();
                var nf = FontFactory.GetFont(FontFactory.HELVETICA, 9, BaseColor.BLACK);
                var bf = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9, BaseColor.BLACK);
                var mf = FontFactory.GetFont(FontFactory.COURIER, 10, BaseColor.BLUE);
                var sf = FontFactory.GetFont(FontFactory.HELVETICA, 7, BaseColor.BLACK);
                var yf = FontFactory.GetFont(FontFactory.SYMBOL, 10, BaseColor.BLACK);
                WriteSegmentDetail(doc, nf, bf, mf, sf, yf, ln, idx);
                doc.Close();
                var sbTxt = new System.Text.StringBuilder();
                string uF = FemSolver.IsImperial ? "kip" : "kN", uM = FemSolver.IsImperial ? "kip-ft" : "kN-m", uL = FemSolver.IsImperial ? "ft" : "m";
                var pa = nodes[ln.A]; var pb = nodes[ln.B];
                double xs = Math.Sqrt(Math.Pow(pb.X - pa.X, 2) + Math.Pow(pb.Y - pa.Y, 2)) * idx / cache.Segments;
                sbTxt.AppendLine("LINE " + ln.Id + "  -  station " + idx + "  (x = " + xs.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + " " + uL + ")  -  combination: " + allLineCombos[ln.Id][idx]);
                sbTxt.AppendLine("SECTION: " + ln.SectionName + "  -  MATERIAL: " + ln.MaterialName);
                sbTxt.AppendLine("DEMANDS (section axes, forces in " + uF + ", moments in " + uM + "): " + allLineDemands[ln.Id][idx] + "   [compressed part: " + allLineCompParts[ln.Id][idx] + "]");
                sbTxt.AppendLine("CAPACITIES: " + allLineCapacities[ln.Id][idx]);
                sbTxt.AppendLine("  => DCR = " + allLineDCRs[ln.Id][idx].ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + "  (" + allLineFormulas[ln.Id][idx] + ")");
                sbTxt.AppendLine(new string('-', 110));
                var rd = new iTextSharp.text.pdf.PdfReader(ms.ToArray());
                for (int pg = 1; pg <= rd.NumberOfPages; pg++) sbTxt.AppendLine(iTextSharp.text.pdf.parser.PdfTextExtractor.GetTextFromPage(rd, pg));
                rd.Close();
                using (var f = new SegmentDetailForm($"Segment Detail - Line {ln.Id}, Segment {idx}", sbTxt.ToString()))
                    f.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Segment Detail", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void WriteSegmentDetail(Document pdfDoc, iTextSharp.text.Font normalFont, iTextSharp.text.Font boldFont, iTextSharp.text.Font mathFont, iTextSharp.text.Font subFont, iTextSharp.text.Font symbolFont, Line ln, int maxIdx)
        {
            var cache = AnalysisResultCache.Current;
                            string govCombo = allLineCombos[ln.Id][maxIdx];
                            var data = cache.LineResults[ln.Id][govCombo];

                            double n_req = data.N[maxIdx];
                            double m_total = data.M[maxIdx];
                            double v_total_frame = data.V[maxIdx];

                            double theta = ln.Orientation * Math.PI / 180.0;
                            double mz_total = data.Mz != null ? data.Mz[maxIdx] : 0.0;
                            double vy_total = data.Vy != null ? data.Vy[maxIdx] : 0.0;
                            double my_req = Math.Abs(m_total * Math.Cos(theta) - mz_total * Math.Sin(theta));
                            double mz_req = Math.Abs(m_total * Math.Sin(theta) + mz_total * Math.Cos(theta));
                            double vz_req = Math.Abs(v_total_frame * Math.Cos(theta) - vy_total * Math.Sin(theta));
                            double vy_req = Math.Abs(v_total_frame * Math.Sin(theta) + vy_total * Math.Cos(theta));

                            var p1 = nodes[ln.A];
                            var p2 = nodes[ln.B];
                            double L_total = Math.Sqrt(Math.Pow(p2.X - p1.X, 2) + Math.Pow(p2.Y - p1.Y, 2));
                            double currentX = L_total * maxIdx / cache.Segments;

                            pdfDoc.Add(new Paragraph($"Analyzed Member (Line): ID {ln.Id} (Node {ln.A} -> Node {ln.B})", normalFont));
                            pdfDoc.Add(new Paragraph($"Section Profile: {ln.SectionName}  |  Material: {ln.MaterialName}", normalFont));
                            bool rptMetric = !FemSolver.IsImperial;
                            double rF = rptMetric ? 1e3 : 1.0, rM = rptMetric ? 1e6 : 1.0, rL = rptMetric ? 1e3 : 1.0, rS = rptMetric ? 1e-3 : 1.0;
                            pdfDoc.Add(new Paragraph($"Critical Location: {currentX * rL:0.00} {(rptMetric ? "mm" : "m")} (Segment {maxIdx})", normalFont));
                            pdfDoc.Add(new Paragraph($"Critical Combination: {govCombo}", normalFont));
                            pdfDoc.Add(new Paragraph($"Axial Force (N_req): {n_req * rF:0.000} {(rptMetric ? "N" : "kip")} {(n_req > 0 ? "(Tension)" : "(Compression)")}", normalFont));
                            pdfDoc.Add(new Paragraph($"Strong Axis Moment (My_req): {my_req * rM:0.000} {(rptMetric ? "N-mm" : "kip-ft")}", normalFont));
                            pdfDoc.Add(new Paragraph($"Weak Axis Moment (Mz_req): {mz_req * rM:0.000} {(rptMetric ? "N-mm" : "kip-ft")}", normalFont));
                            pdfDoc.Add(new Paragraph($"Strong Axis Shear (Vz_req): {vz_req * rF:0.000} {(rptMetric ? "N" : "kip")}", normalFont));
                            pdfDoc.Add(new Paragraph($"Weak Axis Shear (Vy_req): {vy_req * rF:0.000} {(rptMetric ? "N" : "kip")}\n", normalFont));
                            pdfDoc.Add(new Paragraph(rptMetric ? "UNITS: Force = N | Moment = N-mm | Length = mm | Stress (E, G, Fy, Fcre, Fn) = MPa | Area = mm^2 | Ix, Iy, J = mm^4 | Cw = mm^6 | Section modulus = mm^3" : "UNITS: Force = kip | Moment = kip-ft | Length = ft | Stress (E, G, Fy, Fcre, Fn) = ksi | Area = ft^2 | Ix, Iy, J = ft^4 | Cw = ft^6 | Section modulus = ft^3", normalFont));

                            var profile = profileProps[ln.SectionName];
                            var material = profile.ResolveMaterial(MaterialDatabase.LoadMaterials(), ln.MaterialName);

                            SectionGenerator generator = new SectionGenerator();
                            if (profile.ShapeType == "Lipped C Shape")
                                generator.GenerateLippedC(profile.A, profile.B, profile.C, profile.t, profile.R, 2, 4, 4, 3);
                            else
                                generator.GenerateUShape(profile.A, profile.B, profile.t, profile.R, 4, 4, 3);

                            double genArea = generator.Area;
                            double genIyy = generator.Iyy;
                            double genIzz = generator.Izz;
                            if (profile.IsDoubleProfile) { genArea *= 2; genIyy *= 2; genIzz *= 2; }
                            if (profile.GrossArea > 0) { genArea = profile.GrossArea; genIyy = profile.GrossIx; genIzz = profile.GrossIy; }

                            double len_conv = FemSolver.IsImperial ? 0.00328084 : 0.001;
                            double area_conv = FemSolver.IsImperial ? 1.07639e-5 : 1e-6;
                            double inertia_conv = FemSolver.IsImperial ? 1.15822e-10 : 1e-12;
                            double fy_conv = FemSolver.IsImperial ? 20.88547 : 1000.0;

                            double m_Area = genArea * area_conv;
                            if (m_Area <= 0) m_Area = 0.001;
                            double m_Iyy = genIyy * inertia_conv;
                            double m_Izz = genIzz * inertia_conv;
                            double m_J = m_Iyy * 0.01;
                            double m_Cw = 0.0;
                            double m_ro = Math.Sqrt((m_Iyy + m_Izz) / m_Area);
                            double m_xo = 0.0, m_yo = 0.0;
                            if (profile.GrossArea > 0)
                            {
                                m_J = profile.GrossJ * inertia_conv; m_Cw = profile.GrossCw * Math.Pow(len_conv, 6);
                                m_xo = profile.GrossXo * len_conv; m_yo = profile.GrossYo * len_conv;
                                if (profile.GrossRo > 0) m_ro = profile.GrossRo * len_conv;
                            }

                            double m_Sf_y = m_Iyy / ((profile.A * len_conv) / 2.0);
                            double m_Sf_z = m_Izz / ((profile.B * len_conv) / 2.0);
                            if (profile.GrossSx > 0) m_Sf_y = profile.GrossSx * Math.Pow(len_conv, 3);
                            if (profile.GrossSy > 0) m_Sf_z = profile.GrossSy * Math.Pow(len_conv, 3);
                            double m_Fy = material.Fy * fy_conv;

                            double Ly = (ln.Ly == -1) ? L_total : ln.Ly;
                            double Lz = (ln.Lz == -1) ? L_total : ln.Lz;
                            double Lt = (ln.Lt == -1) ? L_total : ln.Lt; double LtB = (ln.LtBot == -1) ? L_total : ln.LtBot;

                            double E = FemSolver.E;
                            double G = E / (2 * (1 + 0.3));
                            if (profile.MaterialE > 0) { E = profile.MaterialE * fy_conv; G = (profile.MaterialG > 0 ? profile.MaterialG : profile.MaterialE / 2.6) * fy_conv; }

                            double Pne = Math.Min(AisiDsmDesign.CalculateCompressionGlobal(m_Area, m_Iyy, m_Izz, m_J, m_Cw, m_yo, m_xo, m_ro, Ly, Lz, Lt, ln.Ky, ln.Kz, ln.Kt, E, G, m_Fy), AisiDsmDesign.CalculateCompressionGlobal(m_Area, m_Iyy, m_Izz, m_J, m_Cw, m_yo, m_xo, m_ro, Ly, Lz, LtB, ln.Ky, ln.Kz, ln.KtBot, E, G, m_Fy));
                            double Pnl = AisiDsmDesign.CalculateCompressionLocal(Pne, profile.P_crl, m_Area, m_Fy);
                            double Pnd = AisiDsmDesign.CalculateCompressionDistortional(profile.P_crd, m_Area, m_Fy);
                            double Pn = Math.Min(Pne, Math.Min(Pnl, Pnd));

                            double Tn = AisiDsmDesign.CalculateTension(m_Area, m_Fy);

                            bool botComp = (m_total * Math.Cos(theta) - mz_total * Math.Sin(theta)) < 0;
                            double Mne_y = AisiDsmDesign.CalculateBendingGlobal(m_Area, m_Izz, m_J, m_Cw, m_ro, m_Sf_y, Lz, botComp ? LtB : Lt, ln.Kz, botComp ? ln.KtBot : ln.Kt, E, G, m_Fy);
                            double Mnl_y = AisiDsmDesign.CalculateBendingLocal(Mne_y, profile.M_Flange_crl, m_Sf_y, m_Fy);
                            double Mnd_y = AisiDsmDesign.CalculateBendingDistortional(profile.M_Flange_crd, m_Sf_y, m_Fy);
                            double Mn_y = Math.Min(Mne_y, Math.Min(Mnl_y, Mnd_y));

                            double Mne_z = m_Sf_z * m_Fy;
                            double Mnl_z = AisiDsmDesign.CalculateBendingLocal(Mne_z, profile.M_Web_crl, m_Sf_z, m_Fy);
                            double Mnd_z = AisiDsmDesign.CalculateBendingDistortional(profile.M_Web_crd, m_Sf_z, m_Fy);
                            double Mn_z = Math.Min(Mne_z, Math.Min(Mnl_z, Mnd_z));

                            double h_web = profile.A * len_conv - 2 * profile.R * len_conv - 2 * profile.t * len_conv;
                            if (h_web <= 0) h_web = profile.A * len_conv;
                            double Vnz = AisiDsmDesign.CalculateShear(h_web, profile.t * len_conv, E, m_Fy);

                            double h_flange = profile.B * len_conv - profile.R * len_conv - profile.t * len_conv;
                            if (h_flange <= 0) h_flange = profile.B * len_conv;
                            double Vny = AisiDsmDesign.CalculateShear(h_flange, profile.t * len_conv, E, m_Fy) * (profile.ShapeType == "Lipped C Shape" ? 2 : 1);

                            if (profile.IsDoubleProfile) { Vnz *= 2; Vny *= 2; }

                            double phi_c = 0.85, phi_b = 0.90, phi_t = 0.90, phi_v = 0.95;

                            double cap_axial = n_req > 0 ? (phi_t * Tn) : (phi_c * Pn);
                            double cap_moment_y = phi_b * Mn_y;
                            double cap_moment_z = phi_b * Mn_z;
                            if (profile.HasFsa)
                            {
                                double mz_sgn = m_total * Math.Sin(theta) + mz_total * Math.Cos(theta);
                                double z90 = Math.Min(Mne_z, Math.Min(AisiDsmDesign.CalculateBendingLocal(Mne_z, profile.M90_crl, m_Sf_z, m_Fy), AisiDsmDesign.CalculateBendingDistortional(profile.M90_crd, m_Sf_z, m_Fy)));
                                double z270 = Math.Min(Mne_z, Math.Min(AisiDsmDesign.CalculateBendingLocal(Mne_z, profile.M270_crl, m_Sf_z, m_Fy), AisiDsmDesign.CalculateBendingDistortional(profile.M270_crd, m_Sf_z, m_Fy)));
                                cap_moment_z = phi_b * (mz_sgn < 0 ? z90 : z270);
                            }

                            AisiDsmDesign.GenerateDetailedReportToPdf(
                                    pdfDoc, normalFont, boldFont, mathFont, subFont, symbolFont,
                                    m_Area * rL * rL, m_Iyy * Math.Pow(rL, 4), m_Izz * Math.Pow(rL, 4), m_J * Math.Pow(rL, 4), m_Cw * Math.Pow(rL, 6), m_ro * rL, m_Sf_y * Math.Pow(rL, 3), m_Sf_z * Math.Pow(rL, 3), E * rS, G * rS, m_Fy * rS,
                                    Ly * rL, Lz * rL, (botComp ? LtB : Lt) * rL, ln.Ky, ln.Kz, botComp ? ln.KtBot : ln.Kt,
                                    Pne * rF, Pnl * rF, Pnd * rF, Pn * rF, Tn * rF,
                                    Mne_y * rM, Mnl_y * rM, Mnd_y * rM, Mn_y * rM,
                                    Mne_z * rM, Mnl_z * rM, Mnd_z * rM, Mn_z * rM,
                                    Vnz * rF, Vny * rF, h_web * rL, h_flange * rL, profile.t * len_conv * rL,
                                    profile.P_crl, profile.P_crd, profile.M_Flange_crl, profile.M_Flange_crd, profile.M_Web_crl, profile.M_Web_crd, // Düzeltilen Kısım
                                    n_req * rF, phi_c, phi_t, phi_b, phi_v,
                                    rptMetric ? "MPa" : "Pa", rptMetric ? "mm" : "m", m_xo * rL
                                );

                            AisiDsmDesign.GenerateDsmDetailSection(
                                    pdfDoc, normalFont, boldFont, mathFont,
                                    ln.SectionName, ln.MaterialName, profile,
                                    E, m_Fy, m_Area, m_Sf_y, m_Sf_z,
                                    Pne, Pnl, Pnd, Mne_y, Mnl_y, Mnd_y, Mne_z, Mnl_z, Mnd_z,
                                    phi_c, phi_b, FemSolver.IsImperial);

                            AisiDsmDesign.GenerateGlobalStrengthSection(
                                    pdfDoc, normalFont, boldFont, mathFont,
                                    m_Area, m_Iyy, m_Izz, m_J, m_Cw, m_ro, m_Sf_y, m_Sf_z,
                                    E, G, m_Fy,
                                    Ly, Lz, botComp ? LtB : Lt, ln.Ky, ln.Kz, botComp ? ln.KtBot : ln.Kt,
                                    h_web, h_flange, profile.t * len_conv,
                                    profile.IsDoubleProfile ? 2.0 : 1.0,
                                    (profile.ShapeType == "Lipped C Shape" ? 2.0 : 1.0) * (profile.IsDoubleProfile ? 2.0 : 1.0),
                                    phi_c, phi_t, phi_b, phi_v, FemSolver.IsImperial, m_xo, botComp ? "BOTTOM flange" : "TOP flange");
                            pdfDoc.NewPage();

                            // DCR Başlığındaki
                            pdfDoc.Add(new Paragraph("=== 4. AISI S100-16 BIAXIAL INTERACTION AND DCR ===", boldFont));
                            pdfDoc.Add(new Paragraph("\n=== Pne (NOMINAL EKSENEL BASINÇ KUVVETI) HESAP ADIMLARI ===", boldFont));
                            pdfDoc.Add(new Paragraph("   1. Atalet Yaricaplari: ry = sqrt(Iyy / Ag), rz = sqrt(Izz / Ag)", normalFont));
                            pdfDoc.Add(new Paragraph("   2. Elastik Burkulma: Fey = (pi^2*E)/(Ky*Ly/ry)^2, Fez = (pi^2*E)/(Kz*Lz/rz)^2, Ft = (1/(Ag*ro^2))*(G*J + (pi^2*E*Cw)/(Kt*Lt)^2)", normalFont));
                            pdfDoc.Add(new Paragraph("   3. Egilmeli-Burulmali: Fcre_FT = (1/2B) * [(Fez+Ft) - sqrt((Fez+Ft)^2 - 4B*Fez*Ft)]", normalFont));
                            pdfDoc.Add(new Paragraph("   4. Kritik Gerilme: Fcre = min(Fey, Fcre_FT), lambda_c = sqrt(Fy / Fcre)", normalFont));
                            pdfDoc.Add(new Paragraph("   5. Nihai Kapasite: Fn = (lambda_c <= 1.5) ? (0.658^(lambda_c^2))*Fy : (0.877/lambda_c^2)*Fy => Pne = Ag * Fn", normalFont));

                            pdfDoc.Add(new Paragraph("\n=== Mne,y (NOMINAL EGILME MOMENTI) HESAP ADIMLARI ===", boldFont));
                            pdfDoc.Add(new Paragraph("   1. Kritik Gerilmeler: sigma_ez = (pi^2*E)/(Kz*Lz/rz)^2, sigma_t = (1/(Ag*ro^2))*(G*J + (pi^2*E*Cw)/(Kt*Lt)^2)", normalFont));
                            pdfDoc.Add(new Paragraph("   2. Yanal Burulmali Burkulma: Fcre = (Cb * ro * Ag * sqrt(sigma_ez * sigma_t)) / Sf_y", normalFont));
                            pdfDoc.Add(new Paragraph("   3. Nihai Kapasite: (Fcre >= 2.78Fy) => Fn = Fy ; (0.56Fy < Fcre < 2.78Fy) => Fn = 10/9*Fy*(1 - 10Fy/36Fcre) ; (Fcre <= 0.56Fy) => Fn = Fcre", normalFont));
                            pdfDoc.Add(new Paragraph("=> Mne,y = Sf_y * Fn\n", normalFont));

                            pdfDoc.Add(new Paragraph("=== 5. AISI S100-16 BIAXIAL INTERACTION AND DCR ===", boldFont));

                            double dcr_axial = Math.Abs(n_req) / cap_axial;
                            double dcr_moment_y = my_req / cap_moment_y;
                            double dcr_moment_z = mz_req / cap_moment_z;
                            double final_dcr_axial_bend = dcr_axial + dcr_moment_y + dcr_moment_z;
                            double dcr_shear_z = vz_req / (phi_v * Vnz);
                            double dcr_shear_y = vy_req / (phi_v * Vny);
                            double final_dcr = Math.Max(final_dcr_axial_bend, Math.Max(dcr_shear_z, dcr_shear_y));

                            n_req *= rF; cap_axial *= rF; my_req *= rM; mz_req *= rM; cap_moment_y *= rM; cap_moment_z *= rM;
                            vz_req *= rF; vy_req *= rF; Vnz *= rF; Vny *= rF;

                            if (n_req > 0)
                            {
                                pdfDoc.Add(new Paragraph("- Section H1.1: Tension and Bending Interaction (Eq. H1.1-1)", normalFont));
                                pdfDoc.Add(new Paragraph($"  {n_req:0.000} / {cap_axial:0.00} + {my_req:0.000} / {cap_moment_y:0.00} + {mz_req:0.000} / {cap_moment_z:0.00} = {final_dcr_axial_bend:0.000}", mathFont));
                            }
                            else
                            {
                                pdfDoc.Add(new Paragraph("- Section H1.2: Compression and Bending Interaction (Eq. H1.2-1)", normalFont));
                                pdfDoc.Add(new Paragraph($"  {Math.Abs(n_req):0.000} / {cap_axial:0.00} + {my_req:0.000} / {cap_moment_y:0.00} + {mz_req:0.000} / {cap_moment_z:0.00} = {final_dcr_axial_bend:0.000}", mathFont));
                            }

                            pdfDoc.Add(new Paragraph($"  Shear Z DCR: {vz_req:0.000} / {phi_v * Vnz:0.00} = {dcr_shear_z:0.000}", mathFont));
                            pdfDoc.Add(new Paragraph($"  Shear Y DCR: {vy_req:0.000} / {phi_v * Vny:0.00} = {dcr_shear_y:0.000}\n", mathFont));

                            iTextSharp.text.Font resultFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 12, final_dcr > 1.0 ? BaseColor.RED : new BaseColor(0, 128, 0));
                            pdfDoc.Add(new Paragraph($"RESULT EVALUATION: Max DCR = {final_dcr:0.000} {(final_dcr > 1.0 ? "-> FAIL (Section Capacity Exceeded)" : "-> PASS (Design Complies with AISI Standards)")}", resultFont));
        }

        private bool summaryA1;

        private void AddDcrDiagram(Document pdfDoc, bool useA1)
        {
            float oz = viewZoom; PointF op = viewPan; bool osel = diagSelected;
            viewZoom = 1f; viewPan = PointF.Empty; diagSelected = false;
            try
            {
                bool rotDcr = !useA1 && (nodes.Values.Max(v => v.X) - nodes.Values.Min(v => v.X)) > (nodes.Values.Max(v => v.Y) - nodes.Values.Min(v => v.Y)); if (rotDcr) { float asp = (nodes.Values.Max(v => v.X) - nodes.Values.Min(v => v.X)) / Math.Max(1e-3f, nodes.Values.Max(v => v.Y) - nodes.Values.Min(v => v.Y)); paintW = 1100; paintH = (int)Math.Min(700f, Math.Max(380f, (1100f - 140f) / asp + 180f)); }
                using (var dbmp = new Bitmap(paintW > 0 ? paintW : Math.Max(300, diagramCanvas.Width), paintH > 0 ? paintH : Math.Max(200, diagramCanvas.Height)))
                {
                    using (var gb = Graphics.FromImage(dbmp)) { gb.Clear(Color.White); DiagramCanvas_Paint(diagramCanvas, new PaintEventArgs(gb, new System.Drawing.Rectangle(0, 0, dbmp.Width, dbmp.Height))); }
                    if (rotDcr) dbmp.RotateFlip(RotateFlipType.Rotate270FlipNone);
                    using (var dms = new MemoryStream())
                    {
                        dbmp.Save(dms, System.Drawing.Imaging.ImageFormat.Png);
                        var dimg = iTextSharp.text.Image.GetInstance(dms.ToArray());
                        dimg.ScaleToFit(pdfDoc.PageSize.Width - pdfDoc.LeftMargin - pdfDoc.RightMargin - 20f, rotDcr ? 640f : 420f);
                        dimg.Alignment = Element.ALIGN_CENTER;
                        pdfDoc.Add(dimg);
                    }
                }
            }
            finally { paintW = -1; paintH = -1; viewZoom = oz; viewPan = op; diagSelected = osel; diagramCanvas.Invalidate(); }
        }

        private void ExportSummaryPdf(AnalysisResultSet cache, string fileName, bool useA1)
        {
            summaryA1 = useA1;
            Form busy = ShowBusy();
            try
            {
                Stream s = useA1 ? (Stream)new MemoryStream() : new FileStream(fileName, FileMode.Create);
                try
                {
                    var doc = new Document(PageSize.A4, 30, 30, 40, 40);
                    PdfWriter.GetInstance(doc, s);
                    doc.Open();
                    WriteTabularReport(doc, cache);
                    doc.Close();
                    if (useA1) FreeBodySolver.Core.PdfA1Composer.Compose(((MemoryStream)s).ToArray(), fileName);
                }
                finally { s.Dispose(); }
                busy.Close();
                MessageBox.Show($"Report generated successfully:\n{fileName}", "Report Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { busy.Close(); MessageBox.Show($"Error creating PDF: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { busy.Dispose(); }
        }

        private Form ShowBusy()
        {
            var f = new Form { Text = "Report", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, ControlBox = false, ShowInTaskbar = false, ClientSize = new Size(340, 80) };
            f.Controls.Add(new Label { Text = "Creating PDF report, please wait...", Left = 15, Top = 12, Width = 310 });
            f.Controls.Add(new ProgressBar { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Left = 15, Top = 40, Width = 310, Height = 22 });
            f.Show(this);
            f.Refresh();
            Application.DoEvents();
            return f;
        }

        private void WriteTabularReport(Document doc, AnalysisResultSet cache)
        {
            var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 15, BaseColor.DARK_GRAY);
            var secFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 11, BaseColor.BLACK);
            var normalFont = FontFactory.GetFont(FontFactory.HELVETICA, 8, BaseColor.BLACK);
            var boldFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8, BaseColor.BLACK);
            var mathFont = FontFactory.GetFont(FontFactory.COURIER, 10, BaseColor.BLUE);
            var subFont = FontFactory.GetFont(FontFactory.HELVETICA, 7, BaseColor.BLACK);
            var symbolFont = FontFactory.GetFont(FontFactory.SYMBOL, 10, BaseColor.BLACK);
            bool imp = FemSolver.IsImperial;
            string uL = imp ? "ft" : "m", uD = imp ? "in" : "mm", uF = imp ? "kip" : "kN", uM = imp ? "kip-ft" : "kNm", uW = imp ? "kip/ft" : "kN/m";
            double dMult = imp ? 12.0 : 1000.0;
            int segs = cache.Segments;
            int secNo = 0;
            Action<string> Sec = t => { doc.Add(new Paragraph($"{++secNo}. {t}", secFont) { SpacingBefore = 10f, SpacingAfter = 4f }); };
            Func<string[], float[], PdfPTable> Tbl = (heads, widths) =>
            {
                var t = new PdfPTable(heads.Length) { WidthPercentage = 100, HeaderRows = 1 };
                if (widths != null) t.SetWidths(widths);
                foreach (var h in heads) t.AddCell(new PdfPCell(new Phrase(h, boldFont)) { BackgroundColor = BaseColor.LIGHT_GRAY, HorizontalAlignment = Element.ALIGN_CENTER, Padding = 3 });
                return t;
            };
            Action<PdfPTable, string> Cell = (t, s) => t.AddCell(new PdfPCell(new Phrase(s ?? "", normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 3 });
            Func<LoadDirection, string> DirTxt = d => d.ToString();
            var nodeLoadsSafe = NodeLoads ?? new Dictionary<int, List<LoadEntry>>();
            var lineLoadsSafe = lineLoads ?? new Dictionary<int, List<LoadEntry>>();

            doc.Add(new Paragraph("AISI S100-16 DESIGN REPORT", titleFont) { Alignment = Element.ALIGN_CENTER });
            doc.Add(new Paragraph($"Model: {cache.ModelName}    Analysis: {cache.AnalysisTime:dd.MM.yyyy HH:mm}", normalFont) { Alignment = Element.ALIGN_CENTER });

            doc.Add(new Paragraph("UNITS", secFont) { SpacingBefore = 10f });
            doc.Add(new Paragraph($"Length: {uL}    Section dimensions: mm    Displacement: {uD}    Force: {uF}    Moment: {uM}    Distributed load: {uW}    Stress: MPa", normalFont));
            var comboKeys = results.Keys.ToList();
            int nLrfd = comboKeys.Count(k => k.StartsWith("LRFD")), nServ = comboKeys.Count(k => k.StartsWith("SERV"));
            double maxDcr = allLineDCRs.Count == 0 ? 0 : allLineDCRs.Values.Where(a => a != null && a.Length > 0).Select(a => a.Max()).DefaultIfEmpty(0).Max();
            doc.Add(new Paragraph("ANALYSIS RESULT", secFont) { SpacingBefore = 10f });
            doc.Add(new Paragraph($"Method: 2D linear-elastic frame analysis (direct stiffness), AISI S100-16 DSM checks.", normalFont));
            doc.Add(new Paragraph($"Model: {nodes.Count} nodes, {lines.Count} lines, {(cache.Supports?.Count ?? 0)} supported nodes, {segs} segments per line.", normalFont));
            doc.Add(new Paragraph($"Load cases: {comboKeys.Count(k => !k.StartsWith("LRFD") && !k.StartsWith("SERV") && k != FemSolver.EnvelopeName)}, LRFD combinations: {nLrfd}, SERV combinations: {nServ}.", normalFont));
            doc.Add(new Paragraph($"Maximum DCR: {maxDcr:0.000} - {(maxDcr > 1.0 ? "NOT OK" : "OK")}", boldFont));

            // Sections used
            doc.NewPage();
            FreeBodySolver.Core.ReportSectionPages.Write(doc, lines, profileProps, titleFont, boldFont, normalFont, mathFont);

            // Model overview
            doc.NewPage();
            FreeBodySolver.Core.ReportModelPages.Write(doc, nodes, lines, cache.Supports, lineLoadsSafe, nodeLoadsSafe, titleFont, secFont, normalFont, !summaryA1, deflectionGroups, Dims);
            doc.NewPage();
            doc.Add(new Paragraph("DCR DIAGRAM", secFont));
            AddDcrDiagram(doc, summaryA1);
            doc.NewPage();
            doc.Add(new Paragraph("DEFORMED SHAPES", secFont));
            {
                var defLine = lines.FirstOrDefault();
                var envOnly = results.ContainsKey(FemSolver.EnvelopeName) ? new List<string> { FemSolver.EnvelopeName } : results.Keys.ToList();
                foreach (var cn in envOnly)
                {
                    if (defLine == null) break;
                    using (Bitmap bmp = CreateDiagramBitmap("D", cn, defLine, 1200, 520))
                    using (var ms = new MemoryStream())
                    {
                        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                        var img = iTextSharp.text.Image.GetInstance(ms.ToArray());
                        img.ScaleToFit(doc.PageSize.Width - doc.LeftMargin - doc.RightMargin, 330f);
                        img.Alignment = Element.ALIGN_CENTER;
                        doc.Add(new Paragraph(cn, boldFont) { SpacingBefore = 6f });
                        doc.Add(img);
                    }
                }
            }
            doc.NewPage();

            // Internal force diagrams
            {
                Line diagLine = null; double diagMax = -1;
                foreach (var ln in lines) if (allLineDCRs.ContainsKey(ln.Id)) { double mv = GovMax(ln.Id, allLineDCRs[ln.Id]); if (mv > diagMax) { diagMax = mv; diagLine = ln; } }
                if (diagLine == null) diagLine = lines.FirstOrDefault();
                var fTypes = new[] { Tuple.Create("N", "Axial Force N"), Tuple.Create("Vz", "Shear Vz"), Tuple.Create("My", "Moment My"), Tuple.Create("Vy", "Shear Vy"), Tuple.Create("Mz", "Moment Mz") };
                foreach (var cn in results.ContainsKey(FemSolver.EnvelopeName) ? new List<string> { FemSolver.EnvelopeName } : results.Keys.ToList())
                {
                    if (diagLine == null) break;
                    doc.NewPage();
                    doc.Add(new Paragraph($"INTERNAL FORCES - {cn}", secFont));
                    foreach (var ft in fTypes)
                    {
                        using (Bitmap bmp = CreateDiagramBitmap(ft.Item1, cn, diagLine, 1200, 420))
                        using (var ms = new MemoryStream())
                        {
                            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                            var img = iTextSharp.text.Image.GetInstance(ms.ToArray());
                            img.ScaleToFit(doc.PageSize.Width - doc.LeftMargin - doc.RightMargin, 140f);
                            img.Alignment = Element.ALIGN_CENTER;
                            doc.Add(new Paragraph(ft.Item2, boldFont) { SpacingBefore = 4f });
                            doc.Add(img);
                        }
                    }
                }
            }
        }

        private void WriteExtendedTables(Document doc, AnalysisResultSet cache, iTextSharp.text.Font titleFont, iTextSharp.text.Font secFont, iTextSharp.text.Font normalFont, iTextSharp.text.Font boldFont, iTextSharp.text.Font mathFont)
        {
            bool imp = FemSolver.IsImperial;
            string uL = imp ? "ft" : "m", uD = imp ? "in" : "mm", uF = imp ? "kip" : "kN", uM = imp ? "kip-ft" : "kNm", uW = imp ? "kip/ft" : "kN/m";
            double dMult = imp ? 12.0 : 1000.0;
            int segs = cache.Segments;
            int secNo = 0;
            Action<string> Sec = t => { doc.Add(new Paragraph($"{++secNo}. {t}", secFont) { SpacingBefore = 10f, SpacingAfter = 4f }); };
            Func<string[], float[], PdfPTable> Tbl = (heads, widths) =>
            {
                var t = new PdfPTable(heads.Length) { WidthPercentage = 100, HeaderRows = 1 };
                if (widths != null) t.SetWidths(widths);
                foreach (var h in heads) t.AddCell(new PdfPCell(new Phrase(h, boldFont)) { BackgroundColor = BaseColor.LIGHT_GRAY, HorizontalAlignment = Element.ALIGN_CENTER, Padding = 3 });
                return t;
            };
            Action<PdfPTable, string> Cell = (t, s) => t.AddCell(new PdfPCell(new Phrase(s ?? "", normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 3 });
            var nodeLoadsSafe = NodeLoads ?? new Dictionary<int, List<LoadEntry>>();
            var lineLoadsSafe = lineLoads ?? new Dictionary<int, List<LoadEntry>>();
            var comboKeys = results.Keys.ToList();
            var strengthCombos = comboKeys.Where(k => k.StartsWith("LRFD")).ToList();
            var servCombos = comboKeys.Where(k => k.StartsWith("SERV")).ToList();
            var caseCombos = comboKeys.Where(k => !k.StartsWith("LRFD") && !k.StartsWith("SERV") && k != FemSolver.EnvelopeName).ToList();

            doc.Add(new Paragraph("AISI S100-16 DESIGN CHECK REPORT", titleFont) { Alignment = Element.ALIGN_CENTER });
            doc.Add(new Paragraph("North American Specification for the Design of Cold-Formed Steel Structural Members", normalFont) { Alignment = Element.ALIGN_CENTER });
            doc.Add(new Paragraph($"Model: {cache.ModelName}    Analysis: {cache.AnalysisTime:dd.MM.yyyy HH:mm}", normalFont) { Alignment = Element.ALIGN_CENTER });

            Sec("PROJECT INFORMATION");
            doc.Add(new Paragraph("(To be added)", normalFont));

            Sec("UNITS");
            doc.Add(new Paragraph($"Length: {uL}    Section dimensions: mm    Displacement: {uD}    Force: {uF}    Moment: {uM}    Distributed load: {uW}    Stress: MPa", normalFont));

            Sec("MATERIALS USED");
            {
                var t = Tbl(new[] { "Material", "Fy [MPa]", "Fu [MPa]" }, null);
                var used = lines.Select(l => l.MaterialName).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
                var db = FreeBodySolver.Core.MaterialDatabase.LoadMaterials() ?? new List<MaterialProfile>();
                foreach (var mn in used)
                {
                    var mp = db.FirstOrDefault(m => m.Name == mn);
                    Cell(t, mn); Cell(t, mp == null ? "-" : mp.Fy.ToString("0.##")); Cell(t, mp == null ? "-" : mp.Fu.ToString("0.##"));
                }
                doc.Add(t);
            }

            Sec("SECTIONS USED");
            doc.NewPage();
            FreeBodySolver.Core.ReportSectionPages.Write(doc, lines, profileProps, titleFont, boldFont, normalFont, mathFont);
            doc.NewPage();

            Sec("LOAD CASES USED");
            {
                var groups = new List<string>();
                foreach (var d in new[] { lineLoadsSafe, nodeLoadsSafe })
                    foreach (var kv in d) foreach (var le in kv.Value) if (!string.IsNullOrEmpty(le.Group) && !groups.Contains(le.Group)) groups.Add(le.Group);
                var t = Tbl(new[] { "No", "Load Case" }, new float[] { 1f, 6f });
                int gi = 0;
                foreach (var g in groups) { Cell(t, (++gi).ToString()); Cell(t, g); }
                doc.Add(t);
                if (strengthCombos.Count + servCombos.Count > 0)
                {
                    doc.Add(new Paragraph("Load Combinations", boldFont) { SpacingBefore = 8f, SpacingAfter = 3f });
                    var ct = Tbl(new[] { "No", "Combination", "Factors" }, new float[] { 0.6f, 4f, 5f });
                    int ci = 0;
                    foreach (var cn in strengthCombos.Concat(servCombos))
                    {
                        string fac = "-";
                        FemSolver.LoadCombo lc;
                        if (FemSolver.LastSolvedCombos != null && FemSolver.LastSolvedCombos.TryGetValue(cn, out lc) && lc != null)
                            fac = string.Join(", ", lc.Factors.Select(f => f.Key + " x " + f.Value.ToString("0.##")));
                        Cell(ct, (++ci).ToString()); Cell(ct, cn); Cell(ct, fac);
                    }
                    doc.Add(ct);
                }
            }

            Sec("NODES");
            {
                var t = Tbl(new[] { "Node", $"X [{uL}]", $"Y [{uL}]" }, null);
                foreach (var kv in nodes.OrderBy(k => k.Key)) { Cell(t, kv.Key.ToString()); Cell(t, kv.Value.X.ToString("0.###")); Cell(t, kv.Value.Y.ToString("0.###")); }
                doc.Add(t);
            }

            Sec("LINES");
            {
                Func<double, string> bk = v => v < 0 ? "auto" : v.ToString("0.###");
                var t = Tbl(new[] { "Line", "Node i", "Node j", "Section", "Buckling Params" }, new float[] { 0.7f, 0.8f, 0.8f, 2f, 4f });
                foreach (var ln in lines.OrderBy(l => l.Id))
                {
                    Cell(t, ln.Id.ToString()); Cell(t, ln.A.ToString()); Cell(t, ln.B.ToString()); Cell(t, ln.SectionName);
                    Cell(t, $"Ly={bk(ln.Ly)} Lz={bk(ln.Lz)} Lt={bk(ln.Lt)} Ky={ln.Ky:0.##} Kz={ln.Kz:0.##} Kt={ln.Kt:0.##}");
                }
                doc.Add(t);
            }

            Sec("UNIFORM LOADS");
            {
                var t = Tbl(new[] { "Line", "Load Case", $"Value [{uW}]", "Direction" }, null);
                foreach (var kv in lineLoadsSafe.OrderBy(k => k.Key))
                    foreach (var le in kv.Value) { Cell(t, kv.Key.ToString()); Cell(t, le.Group); Cell(t, le.Value.ToString("0.###")); Cell(t, le.Dir.ToString()); }
                doc.Add(t);
            }

            Sec("NODAL LOADS");
            {
                var t = Tbl(new[] { "Node", "Load Case", $"Value [{uF}]", "Direction" }, null);
                foreach (var kv in nodeLoadsSafe.OrderBy(k => k.Key))
                    foreach (var le in kv.Value) { Cell(t, kv.Key.ToString()); Cell(t, le.Group); Cell(t, le.Value.ToString("0.###")); Cell(t, le.Dir.ToString()); }
                doc.Add(t);
            }

            Sec("ANALYSIS NOTES");
            foreach (var s in new[]
            {
                "Method: 2D linear-elastic frame analysis (direct stiffness method), 3 DOF per node.",
                $"Model size: {nodes.Count} nodes, {lines.Count} lines, {(cache.Supports?.Count ?? 0)} supported nodes.",
                $"Each line is divided into {segs} segments for internal force and capacity evaluation.",
                $"Load cases solved: {caseCombos.Count}; LRFD strength combinations: {strengthCombos.Count}; SERV service combinations: {servCombos.Count}.",
                "Strength checks: AISI S100-16 Direct Strength Method using FSA results of each section.",
                $"Analysis completed: {cache.AnalysisTime:dd.MM.yyyy HH:mm}."
            }) doc.Add(new Paragraph("\u2022 " + s, normalFont));

            Sec("NODE REACTIONS");
            {
                var t = Tbl(new[] { "Node", "Load Case", "Value", "Direction" }, null);
                var sup = cache.Supports ?? new Dictionary<int, SupportCondition>();
                foreach (var kv in sup.OrderBy(k => k.Key))
                {
                    if (!nodeMap.ContainsKey(kv.Key)) continue;
                    int b = nodeMap[kv.Key] * 3;
                    foreach (var c in caseCombos.Concat(strengthCombos))
                    {
                        var R = results[c].R; if (R == null || R.Length < b + 3) continue;
                        var dofs = new[] { Tuple.Create(kv.Value.Tx, 0, "Rx [" + uF + "]"), Tuple.Create(kv.Value.Ty, 1, "Ry [" + uF + "]"), Tuple.Create(kv.Value.Rz, 2, "Mz [" + uM + "]") };
                        foreach (var d in dofs) if (d.Item1) { Cell(t, kv.Key.ToString()); Cell(t, c); Cell(t, R[b + d.Item2].ToString("0.###")); Cell(t, d.Item3); }
                    }
                }
                doc.Add(t);
            }

            Sec("DEFORMATION");
            {
                var defCombos = servCombos.Count > 0 ? servCombos : caseCombos;
                doc.Add(new Paragraph($"Maximum absolute nodal displacements over: {string.Join(", ", defCombos)}", normalFont));
                var t = Tbl(new[] { "Node", $"Deflected X [{uD}]", $"Deflected Y [{uD}]" }, null);
                foreach (var kv in nodes.OrderBy(k => k.Key))
                {
                    if (!nodeMap.ContainsKey(kv.Key)) continue;
                    int b = nodeMap[kv.Key] * 3;
                    double mx = 0, my = 0;
                    foreach (var c in defCombos)
                    {
                        var U = results[c].U; if (U == null || U.Length < b + 2) continue;
                        if (Math.Abs(U[b]) > Math.Abs(mx)) mx = U[b];
                        if (Math.Abs(U[b + 1]) > Math.Abs(my)) my = U[b + 1];
                    }
                    Cell(t, kv.Key.ToString()); Cell(t, (mx * dMult).ToString("0.###")); Cell(t, (my * dMult).ToString("0.###"));
                }
                doc.Add(t);
            }

            Sec("FORCES");
            {
                var fCombos = strengthCombos.Count > 0 ? strengthCombos : caseCombos;
                doc.Add(new Paragraph("Maximum absolute internal forces along each line (envelope over LRFD combinations).", normalFont));
                var t = Tbl(new[] { "Line", $"N [{uF}]", $"My [{uM}]", $"Mz [{uM}]", $"Vy [{uF}]", $"Vz [{uF}]" }, null);
                Func<double[], double> AbsMax = a => a == null || a.Length == 0 ? 0 : a.OrderByDescending(v => Math.Abs(v)).First();
                foreach (var ln in lines.OrderBy(l => l.Id))
                {
                    double n = 0, my = 0, mz = 0, vy = 0, vz = 0;
                    foreach (var c in fCombos)
                    {
                        InternalForceCalculator.GetLineDataShared(ln, c, segs, nodes, nodeMap, lineLoads, results, out _, out double[] My, out double[] Vz, out double[] N, out _, out double[] Mz, out double[] Vy, cache.Supports);
                        double v;
                        v = AbsMax(N); if (Math.Abs(v) > Math.Abs(n)) n = v;
                        v = AbsMax(My); if (Math.Abs(v) > Math.Abs(my)) my = v;
                        v = AbsMax(Mz); if (Math.Abs(v) > Math.Abs(mz)) mz = v;
                        v = AbsMax(Vy); if (Math.Abs(v) > Math.Abs(vy)) vy = v;
                        v = AbsMax(Vz); if (Math.Abs(v) > Math.Abs(vz)) vz = v;
                    }
                    Cell(t, ln.Id.ToString()); Cell(t, n.ToString("0.###")); Cell(t, my.ToString("0.###")); Cell(t, mz.ToString("0.###")); Cell(t, vy.ToString("0.###")); Cell(t, vz.ToString("0.###"));
                }
                doc.Add(t);
            }

            Sec("DCR RESULTS");
            {
                var t = Tbl(new[] { "Line", "Section", "Critical Comb.", "Internal Forces", "Compressed Part", "Capacities", "AISI Clause", "DCR" }, new float[] { 0.6f, 1.6f, 1.4f, 2.2f, 1.2f, 2.2f, 1.2f, 1.1f });
                foreach (var ln in lines.OrderBy(l => l.Id))
                {
                    if (!allLineDCRs.ContainsKey(ln.Id)) continue;
                    var d = allLineDCRs[ln.Id];
                    int i = 0; double best = -1;
                    for (int k = 0; k < d.Length; k++) { double gv = Gov(ln.Id, k, d[k]); if (gv > best) { best = gv; i = k; } }
                    string[] cp; allLineCompParts.TryGetValue(ln.Id, out cp);
                    Cell(t, ln.Id.ToString()); Cell(t, ln.SectionName);
                    Cell(t, (allLineCombos[ln.Id][i] ?? "").Replace("Y\u00fck Yok", "No Load"));
                    Cell(t, allLineDemands[ln.Id][i]); Cell(t, cp != null && i < cp.Length ? cp[i] : "-");
                    Cell(t, allLineCapacities[ln.Id][i]); Cell(t, allLineFormulas[ln.Id][i]);
                    var dc = new PdfPCell(new Phrase(DcrText(ln.Id, i, d[i]), normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 3 };
                    dc.BackgroundColor = best > 1.0 ? new BaseColor(255, 150, 150) : new BaseColor(150, 255, 150);
                    t.AddCell(dc);
                }
                doc.Add(t);
            }

            if (deflResults.Count > 0)
            {
                Sec("DEFLECTION CHECKS (SERVICEABILITY)");
                doc.Add(new Paragraph("Deflection is measured relative to the chord connecting the group's start and end nodes. Gravity: vertical component; otherwise normal to the Start-End axis. DCR = \u03B4max / \u03B4allow.", normalFont));
                var dt = Tbl(new[] { "Group", "Nodes", "Service Combo", $"Span [{uL}]", "Direction", "Limit", $"\u03B4max [{uD}]", $"\u03B4allow [{uD}]", "DCR" }, new float[] { 1f, 1.1f, 2.2f, 1f, 1f, 1.1f, 1.2f, 1.2f, 0.9f });
                foreach (var dr in deflResults)
                {
                    double dDcr = dr.Allow > 0 ? dr.Defl / dr.Allow : 0;
                    string lim = dr.G.UseRatio ? "L/" + dr.G.Limit.ToString("0.##") : dr.G.Limit.ToString("0.###") + " " + uD;
                    Cell(dt, dr.G.Name); Cell(dt, dr.G.StartNode + "-" + dr.G.EndNode); Cell(dt, dr.G.ServiceCombo); Cell(dt, dr.Span.ToString("0.###"));
                    Cell(dt, dr.G.Gravity ? "Gravity" : "Normal"); Cell(dt, lim); Cell(dt, dr.Defl.ToString("0.###")); Cell(dt, dr.Allow.ToString("0.###"));
                    dt.AddCell(new PdfPCell(new Phrase(dDcr.ToString("0.###"), normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 3, BackgroundColor = dDcr > 1.0 ? new BaseColor(255, 150, 150) : new BaseColor(150, 255, 150) });
                }
                doc.Add(dt);
                doc.Add(new Paragraph("Calculation details", boldFont) { SpacingBefore = 6f, SpacingAfter = 2f });
                foreach (var dr in deflResults)
                {
                    double dDcr = dr.Allow > 0 ? dr.Defl / dr.Allow : 0;
                    doc.Add(new Paragraph($"{dr.G.Name}  (Nodes {dr.G.StartNode}-{dr.G.EndNode}, Combination: {dr.G.ServiceCombo})", boldFont) { SpacingBefore = 4f });
                    doc.Add(new Paragraph(dr.G.UseRatio ? $"  \u03B4allow = L / {dr.G.Limit:0.##} = {dr.Span:0.###} {uL} / {dr.G.Limit:0.##} = {dr.Allow:0.###} {uD}" : $"  \u03B4allow = {dr.Allow:0.###} {uD} (absolute)", mathFont));
                    doc.Add(new Paragraph($"  Direction: {(dr.G.Gravity ? "Gravity (vertical component)" : "Normal to Start-End axis")}", mathFont));
                    if (dr.LineId >= 0) doc.Add(new Paragraph($"  \u03B4max = {dr.Defl:0.###} {uD} at Line {dr.LineId}, x = {dr.X:0.###} {uL}", mathFont));
                    else doc.Add(new Paragraph($"  \u03B4max = {dr.Defl:0.###} {uD}", mathFont));
                    doc.Add(new Paragraph($"  DCR = {dr.Defl:0.###} / {dr.Allow:0.###} = {dDcr:0.###} -> {(dDcr <= 1.0 ? "OK" : "NOT OK")}", mathFont));
                }
            }

            doc.NewPage();
            doc.Add(new Paragraph($"{++secNo}. DETAILS (most critical segment calculations)", secFont) { SpacingAfter = 4f });
        }

        private void ExportToPdf()
        {
            if (lines.Count == 0 || allLineDCRs.Count == 0)
            {
                MessageBox.Show("No data to report. Please run the analysis first.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var cache = AnalysisResultCache.Current;
            var missingFsa = new List<string>();
            foreach (var secName in lines.Select(l => l.SectionName).Where(n => !string.IsNullOrEmpty(n)).Distinct())
            {
                var secRec = SectionDatabase.FindRecord(secName);
                var fs = secRec == null ? null : secRec.FsaSummary;
                if (fs == null || fs.AxialCompression0 == null || fs.Bending0 == null || fs.Bending90 == null || fs.Bending270 == null)
                    missingFsa.Add(secName);
            }
            if (missingFsa.Count > 0)
            {
                MessageBox.Show("FSA results are missing for the following section(s):\n\n" + string.Join("\n", missingFsa) +
                    "\n\nPlease perform FSA for these sections first, then create the report.", "FSA Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            double globalMaxDCR = -1.0;
            Line criticalLine = null;

            foreach (var line in lines)
            {
                if (allLineDCRs.ContainsKey(line.Id))
                {
                    double maxForLine = GovMax(line.Id, allLineDCRs[line.Id]);
                    if (maxForLine > globalMaxDCR)
                    {
                        globalMaxDCR = maxForLine;
                        criticalLine = line;
                    }
                }
            }

            if (criticalLine == null)
            {
                MessageBox.Show("No calculated capacity ratio found.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Line ln = criticalLine;

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "PDF Documents (*.pdf)|*.pdf";
                sfd.Title = "Save AISI Design Report";
                sfd.FileName = $"AISI_Report_Model_{cache.ModelName}_{DateTime.Now:yyyyMMdd_HHmm}.pdf";

                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    bool extended;
                    bool? paperA1 = FreeBodySolver.Core.PdfA1Composer.AskReportOptions(this, true, out extended);
                    if (paperA1 == null) return;
                    bool useA1 = paperA1.Value;
                    if (!extended) { ExportSummaryPdf(cache, sfd.FileName, useA1); return; }
                    Form busy = ShowBusy();
                    try
                    {
                        Document pdfDoc = new Document(PageSize.A4, 30, 30, 40, 40);
                        Stream a4Stream = useA1 ? (Stream)new MemoryStream() : new FileStream(sfd.FileName, FileMode.Create);
                        PdfWriter.GetInstance(pdfDoc, a4Stream);
                        pdfDoc.Open();

                        iTextSharp.text.Font titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 15, BaseColor.DARK_GRAY);
                        iTextSharp.text.Font subTitleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 12, BaseColor.BLACK);
                        iTextSharp.text.Font normalFont = FontFactory.GetFont(FontFactory.HELVETICA, 9, BaseColor.BLACK);
                        iTextSharp.text.Font boldFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9, BaseColor.BLACK);
                        iTextSharp.text.Font mathFont = FontFactory.GetFont(FontFactory.COURIER, 10, BaseColor.BLUE);
                        iTextSharp.text.Font subFont = FontFactory.GetFont(FontFactory.HELVETICA, 7, BaseColor.BLACK);
                        iTextSharp.text.Font symbolFont = FontFactory.GetFont(FontFactory.SYMBOL, 10, BaseColor.BLACK);

                        iTextSharp.text.Font secFontX = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 11, BaseColor.BLACK);
                        summaryA1 = useA1;
                        WriteExtendedTables(pdfDoc, cache, titleFont, secFontX, normalFont, boldFont, mathFont);
                        int segs = cache.Segments;

                        if (false)
                        {
                        pdfDoc.Add(new Paragraph("AISI S100-16 DESIGN CHECK REPORT", titleFont) { Alignment = Element.ALIGN_CENTER });
                        pdfDoc.Add(new Paragraph("North American Specification for the Design of Cold-Formed Steel Structural Members", normalFont) { Alignment = Element.ALIGN_CENTER });
                        pdfDoc.Add(new Paragraph("\n"));

                        pdfDoc.Add(new Paragraph($"Model Name: {cache.ModelName}", normalFont));
                        pdfDoc.Add(new Paragraph($"Analysis Date: {cache.AnalysisTime:MM/dd/yyyy HH:mm}", normalFont));
                        pdfDoc.Add(new Paragraph($"Total Line Count: {lines.Count}", normalFont));
                        pdfDoc.Add(new Paragraph("\n"));

                        pdfDoc.NewPage();
                        FreeBodySolver.Core.ReportModelPages.Write(pdfDoc, nodes, lines, cache.Supports, lineLoads, NodeLoads, titleFont, boldFont, normalFont, !useA1, deflectionGroups);
                        pdfDoc.NewPage();
                        pdfDoc.Add(new Paragraph("AISI CHECK - CAPACITY RATIOS (DCR)", titleFont));
                        pdfDoc.Add(new Paragraph("Maximum demand/capacity ratio along each member. Labels show the maximum DCR of each line.", normalFont));
                        AddDcrDiagram(pdfDoc, useA1);
                        pdfDoc.NewPage();
                        FreeBodySolver.Core.ReportSectionPages.Write(pdfDoc, lines, profileProps, titleFont, boldFont, normalFont, mathFont);
                        pdfDoc.Add(new Paragraph("OVERALL MODEL SUMMARY RESULTS TABLE", subTitleFont));
                        pdfDoc.Add(new Paragraph("\n"));

                        PdfPTable table = new PdfPTable(7);
                        table.WidthPercentage = 100;
                        table.SetWidths(new float[] { 8f, 10f, 16f, 22f, 22f, 12f, 10f });

                        string[] headers = { "Line", "Seg (m)", "Critical Comb.", "Demands", "Capacities", "Formula", "DCR" };
                        foreach (string head in headers)
                        {
                            PdfPCell cell = new PdfPCell(new Phrase(head, boldFont));
                            cell.BackgroundColor = BaseColor.LIGHT_GRAY;
                            cell.HorizontalAlignment = Element.ALIGN_CENTER;
                            cell.Padding = 5;
                            table.AddCell(cell);
                        }

                        foreach (var currentLine in lines)
                        {
                            if (!allLineDCRs.ContainsKey(currentLine.Id)) continue;

                            var p1_t = nodes[currentLine.A];
                            var p2_t = nodes[currentLine.B];
                            double L_tot = Math.Sqrt(Math.Pow(p2_t.X - p1_t.X, 2) + Math.Pow(p2_t.Y - p1_t.Y, 2));

                            double[] l_dcrs = allLineDCRs[currentLine.Id];
                            string[] l_combos = allLineCombos[currentLine.Id];
                            string[] l_dems = allLineDemands[currentLine.Id];
                            string[] l_caps = allLineCapacities[currentLine.Id];
                            string[] l_forms = allLineFormulas[currentLine.Id];

                            for (int i = 0; i <= segs; i++)
                            {
                                double cX = L_tot * i / segs;
                                table.AddCell(new PdfPCell(new Phrase(currentLine.Id.ToString(), normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 5 });
                                table.AddCell(new PdfPCell(new Phrase(cX.ToString("0.###"), normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 5 });

                                string cCombo = l_combos[i].Replace("Yük Yok", "No Load").Replace("Y k Yok", "No Load");
                                table.AddCell(new PdfPCell(new Phrase(cCombo, normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 5 });

                                table.AddCell(new PdfPCell(new Phrase(l_dems[i], normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 5 });
                                table.AddCell(new PdfPCell(new Phrase(l_caps[i], normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 5 });
                                table.AddCell(new PdfPCell(new Phrase(l_forms[i], normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 5 });

                                PdfPCell dcrCell = new PdfPCell(new Phrase(DcrText(currentLine.Id, i, l_dcrs[i]), normalFont));
                                dcrCell.HorizontalAlignment = Element.ALIGN_CENTER;
                                dcrCell.Padding = 5;

                                double pgv = Gov(currentLine.Id, i, l_dcrs[i]);
                                if (pgv > 1.0) dcrCell.BackgroundColor = new BaseColor(255, 150, 150);
                                else if (pgv > 0) dcrCell.BackgroundColor = new BaseColor(150, 255, 150);

                                table.AddCell(dcrCell);
                            }
                        }

                        pdfDoc.Add(table);
                        pdfDoc.Add(new Paragraph("\n"));

                        if (deflResults.Count > 0)
                        {
                            string dUnit = FemSolver.IsImperial ? "in" : "mm";
                            string lUnit = FemSolver.IsImperial ? "ft" : "m";
                            pdfDoc.Add(new Paragraph("=== DEFLECTION (SERVICEABILITY) CHECKS ===", boldFont));
                            pdfDoc.Add(new Paragraph("Deflection is measured relative to the chord connecting the group's start and end nodes. Gravity: vertical component; otherwise normal to the Start-End axis. DCR = δmax / δallow.", normalFont));
                            pdfDoc.Add(new Paragraph("\n"));
                            var dt = new PdfPTable(9) { WidthPercentage = 100 };
                            dt.SetWidths(new float[] { 1f, 1.1f, 2.2f, 1f, 1f, 1.1f, 1.2f, 1.2f, 0.9f });
                            foreach (var h in new[] { "Group", "Nodes", "Service Combo", $"Span [{lUnit}]", "Direction", "Limit", $"δmax [{dUnit}]", $"δallow [{dUnit}]", "DCR" })
                                dt.AddCell(new PdfPCell(new Phrase(h, boldFont)) { BackgroundColor = new BaseColor(220, 220, 220), HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });
                            foreach (var dr in deflResults)
                            {
                                double dDcr = dr.Allow > 0 ? dr.Defl / dr.Allow : 0;
                                string lim = dr.G.UseRatio ? "L/" + dr.G.Limit.ToString("0.##") : dr.G.Limit.ToString("0.###") + " " + dUnit;
                                string nds = dr.G.StartNode + "-" + dr.G.EndNode;
                                string[] vals = { dr.G.Name, nds, dr.G.ServiceCombo, dr.Span.ToString("0.###"), dr.G.Gravity ? "Gravity" : "Normal", lim, dr.Defl.ToString("0.###"), dr.Allow.ToString("0.###"), dDcr.ToString("0.###") };
                                for (int c = 0; c < vals.Length; c++)
                                {
                                    var cell = new PdfPCell(new Phrase(vals[c] ?? "", normalFont)) { HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 };
                                    if (c == vals.Length - 1) cell.BackgroundColor = dDcr > 1.0 ? new BaseColor(255, 150, 150) : new BaseColor(150, 255, 150);
                                    dt.AddCell(cell);
                                }
                            }
                            pdfDoc.Add(dt);
                            foreach (var dr in deflResults)
                            {
                                if (dr.LineId < 0) continue;
                                double dDcr = dr.Allow > 0 ? dr.Defl / dr.Allow : 0;
                                string allowTxt = dr.G.UseRatio ? $"δallow = L / {dr.G.Limit:0.##} = {dr.Span:0.###} {lUnit} / {dr.G.Limit:0.##} = {dr.Allow:0.###} {dUnit}" : $"δallow = {dr.Allow:0.###} {dUnit} (absolute)";
                                pdfDoc.Add(new Paragraph($"{dr.G.Name}: {allowTxt}; δmax = {dr.Defl:0.###} {dUnit} at Line {dr.LineId}, x = {dr.X:0.###} {lUnit}; DCR = {dr.Defl:0.###} / {dr.Allow:0.###} = {dDcr:0.###} → {(dDcr <= 1.0 ? "OK" : "NOT OK")}", normalFont));
                            }
                            pdfDoc.Add(new Paragraph("\n"));
                        }

                        }

                        var detailLocs = new List<Tuple<Line, int, string>>();
                        foreach (var rptLine in lines)
                        {
                            if (!allLineDCRs.ContainsKey(rptLine.Id)) continue;
                            double[] ld = allLineDCRs[rptLine.Id];
                            int critI = Array.IndexOf(ld, ld.Max());
                            if (ld[critI] <= 0) continue;
                            bool critAtSupport = (critI == 0 || critI == segs);
                            if (ld[0] > 0) detailLocs.Add(Tuple.Create(rptLine, 0, critI == 0 ? "Support A (start) - CRITICAL" : "Support A (start)"));
                            if (!critAtSupport) detailLocs.Add(Tuple.Create(rptLine, critI, "Most critical segment on line"));
                            if (ld[segs] > 0) detailLocs.Add(Tuple.Create(rptLine, segs, critI == segs ? "Support B (end) - CRITICAL" : "Support B (end)"));
                        }

                        if (detailLocs.Count == 0)
                            pdfDoc.Add(new Paragraph("No internal forces (Demands) were detected for load combinations on this model.", normalFont));

                        bool diagDone = false;
                        bool firstLoc = true;
                        foreach (var loc in detailLocs)
                        {
                        ln = loc.Item1;
                        int locIdx = loc.Item2;
                        if (!firstLoc) pdfDoc.NewPage();
                        firstLoc = false;
                        pdfDoc.Add(new Paragraph($"DETAILED ANALYSIS - LINE {ln.Id}: {loc.Item3}", subTitleFont));

                        double[] dcrs = allLineDCRs[ln.Id];
                        double maxDcrOfLine = dcrs[locIdx];
                        bool isGlobalCrit = !diagDone && ln == criticalLine && Math.Abs(dcrs[locIdx] - globalMaxDCR) < 1e-12;

                        if (maxDcrOfLine > 0)
                        {
                            int maxIdx = locIdx;
                            string govCombo = allLineCombos[ln.Id][maxIdx];
                            WriteSegmentDetail(pdfDoc, normalFont, boldFont, mathFont, subFont, symbolFont, ln, maxIdx);

                            if (isGlobalCrit && !govCombo.Contains("No Load"))
                            {
                                diagDone = true;
                                pdfDoc.NewPage();
                                pdfDoc.Add(new Paragraph("=== 6. FORCE AND DEFLECTION DIAGRAMS FOR CRITICAL COMBINATION ===", boldFont));
                                pdfDoc.Add(new Paragraph($"Diagrams calculated for the most critical load combination ({govCombo}).", normalFont));

                                string[] diagramTypes = { "N", "Vz", "Vy", "My", "Mz", "D" };
                                foreach (var diag in diagramTypes)
                                {
                                    using (Bitmap bmp = CreateDiagramBitmap(diag, govCombo, criticalLine, 1200, 350))
                                    {
                                        var img = iTextSharp.text.Image.GetInstance(bmp, System.Drawing.Imaging.ImageFormat.Png);
                                        img.ScaleToFit(pdfDoc.PageSize.Width - pdfDoc.LeftMargin - pdfDoc.RightMargin, 250f);
                                        img.Alignment = Element.ALIGN_CENTER;
                                        pdfDoc.Add(new Paragraph("\n"));
                                        pdfDoc.Add(img);
                                    }
                                }
                            }
                        }
                        else
                        {
                            pdfDoc.Add(new Paragraph("No internal forces (Demands) were detected for load combinations on this model.", normalFont));
                        }
                        }

                        pdfDoc.Close();
                        if (useA1) FreeBodySolver.Core.PdfA1Composer.Compose(((MemoryStream)a4Stream).ToArray(), sfd.FileName);
                        busy.Close();
                        MessageBox.Show($"Report generated successfully:\n{sfd.FileName}", "Report Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        busy.Close();
                        MessageBox.Show($"Error creating PDF: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    finally { busy.Dispose(); }
                }
            }
        }
    }

    public class DeflectionGroupsForm : Form
    {
        private readonly List<DeflectionGroup> groups;
        private readonly List<DeflectionGroup> target;
        public event Action Applied;
        private readonly Dictionary<int, PointF> nodes;
        private readonly Func<List<int>> getSelectedNodes;
        private bool loading;

        private ListBox lst;
        private TextBox txtName, txtStart, txtEnd, txtInternal, txtSpan, txtLimit;
        private CheckBox chkGravity;
        private RadioButton rbRatio, rbAbs;
        private ComboBox cmbCombo;
        private Label lblInfo, lblValid;

        public DeflectionGroupsForm(List<DeflectionGroup> groups, Dictionary<int, PointF> nodes, Func<List<int>> getSelectedNodes, IEnumerable<string> comboNames, int selectIndex = 0)
        {
            this.target = groups;
            this.nodes = nodes;
            this.getSelectedNodes = getSelectedNodes;
            this.groups = groups.Select(dg => dg.Clone()).ToList();
            Text = "Deflection Groups"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(650, 370); ShowInTaskbar = false;

            lst = new ListBox { Location = new Point(10, 10), Size = new Size(170, 305) };
            var btnDelete = new Button { Text = "Delete", Location = new Point(10, 325), Size = new Size(170, 34) };
            Controls.Add(lst); Controls.Add(btnDelete);

            int x = 195, y = 12;
            Action<string, int> lbl = (t, yy) => Controls.Add(new Label { Text = t, Location = new Point(x, yy + 3), AutoSize = true });
            Func<int, bool, int, TextBox> tb = (yy, ro, w) => { var t = new TextBox { Location = new Point(x + 120, yy), Width = w, ReadOnly = ro }; Controls.Add(t); return t; };

            lbl("Name:", y); txtName = tb(y, false, 150); y += 28;
            lbl("Start node:", y); txtStart = tb(y, true, 80); y += 28;
            lbl("End node:", y); txtEnd = tb(y, true, 80); y += 28;
            lbl("Internal nodes:", y); txtInternal = tb(y, true, 310); y += 28;
            lbl("Span:", y); txtSpan = tb(y, true, 150); y += 30;
            chkGravity = new CheckBox { Text = "Direction: Gravity (unchecked = normal to Start-End axis)", Location = new Point(x, y), AutoSize = true }; Controls.Add(chkGravity); y += 28;
            rbRatio = new RadioButton { Text = "Limit = Span / value", Location = new Point(x, y), AutoSize = true, Checked = true };
            rbAbs = new RadioButton { Text = "Limit = absolute [" + (FemSolver.IsImperial ? "in" : "mm") + "]", Location = new Point(x + 170, y), AutoSize = true };
            Controls.Add(rbRatio); Controls.Add(rbAbs); y += 28;
            lbl("Limit value:", y); txtLimit = tb(y, false, 80); y += 28;
            lbl("Service combo:", y);
            cmbCombo = new ComboBox { Location = new Point(x + 120, y), Width = 310, DropDownStyle = ComboBoxStyle.DropDown };
            cmbCombo.Items.AddRange(comboNames.Distinct().Cast<object>().ToArray()); Controls.Add(cmbCombo); y += 32;
            lblInfo = new Label { Location = new Point(x, y), Size = new Size(440, 18), ForeColor = Color.DimGray }; Controls.Add(lblInfo); y += 20;
            lblValid = new Label { Location = new Point(x, y), Size = new Size(440, 18), ForeColor = Color.Firebrick }; Controls.Add(lblValid);
            var btnClose = new Button { Text = "Close", Location = new Point(565, 325), Size = new Size(75, 34), DialogResult = DialogResult.Cancel };
            var btnApply = new Button { Text = "Apply", Location = new Point(485, 325), Size = new Size(75, 34) };
            btnApply.Click += (s, e) =>
            {
                target.Clear();
                target.AddRange(this.groups.Select(dg => dg.Clone()));
                Applied?.Invoke();
            };
            Controls.Add(btnApply);
            Controls.Add(btnClose); CancelButton = btnClose;

            lst.SelectedIndexChanged += (s, e) => LoadSelected();
            btnDelete.Click += (s, e) => { var g = Current(); if (g == null) return; groups.Remove(g); RefreshList(groups.Count - 1); };
            txtName.TextChanged += (s, e) => SaveSelected();
            txtLimit.TextChanged += (s, e) => SaveSelected();
            cmbCombo.TextChanged += (s, e) => SaveSelected();
            chkGravity.CheckedChanged += (s, e) => SaveSelected();
            rbRatio.CheckedChanged += (s, e) => SaveSelected();
            RefreshList(groups.Count > 0 ? (selectIndex >= 0 && selectIndex < groups.Count ? selectIndex : 0) : -1);
        }

        private DeflectionGroup Current() { return lst.SelectedIndex >= 0 && lst.SelectedIndex < groups.Count ? groups[lst.SelectedIndex] : null; }

        private void RefreshList(int sel)
        {
            loading = true; lst.Items.Clear();
            foreach (var g in groups) lst.Items.Add(g.Name);
            loading = false;
            if (sel >= 0 && sel < lst.Items.Count) lst.SelectedIndex = sel; else LoadSelected();
        }

        private void AddFromSelection()
        {
            var sel = getSelectedNodes();
            if (sel == null || sel.Count != 2) { MessageBox.Show(this, "Ana modelde tam olarak iki node seçin, sonra tekrar deneyin.", "Deflection Group", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            int s0 = sel[0], e0 = sel[1];
            var a = nodes[s0]; var b = nodes[e0];
            if (a.X > b.X || (Math.Abs(a.X - b.X) < 1e-9 && a.Y > b.Y)) { s0 = sel[1]; e0 = sel[0]; }
            var allNames = cmbCombo.Items.Cast<object>().Select(o => o.ToString()).ToList();
            string def = allNames.FirstOrDefault(n => n.StartsWith("SERV")) ?? allNames.FirstOrDefault(n => n.StartsWith("Basic:")) ?? "";
            var g = new DeflectionGroup { Name = "DG" + (groups.Count + 1), StartNode = s0, EndNode = e0, ServiceCombo = def };
            g.RefreshInternalNodes(nodes);
            groups.Add(g); RefreshList(groups.Count - 1);
        }

        private void LoadSelected()
        {
            if (loading) return;
            loading = true;
            var g = Current();
            foreach (var c in new Control[] { txtName, txtLimit, cmbCombo, chkGravity, rbRatio, rbAbs }) c.Enabled = g != null;
            if (g == null)
            {
                txtName.Text = txtStart.Text = txtEnd.Text = txtInternal.Text = txtSpan.Text = txtLimit.Text = cmbCombo.Text = lblInfo.Text = lblValid.Text = "";
                loading = false; return;
            }
            g.RefreshInternalNodes(nodes);
            txtName.Text = g.Name; txtStart.Text = g.StartNode.ToString(); txtEnd.Text = g.EndNode.ToString();
            txtInternal.Text = string.Join(", ", g.InternalNodes);
            txtSpan.Text = g.Span(nodes).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + (FemSolver.IsImperial ? " ft" : " m");
            chkGravity.Checked = g.Gravity; rbRatio.Checked = g.UseRatio; rbAbs.Checked = !g.UseRatio;
            txtLimit.Text = g.Limit.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); cmbCombo.Text = g.ServiceCombo ?? "";
            loading = false; UpdateInfo(g);
        }

        private void SaveSelected()
        {
            if (loading) return;
            var g = Current(); if (g == null) return;
            if (!string.IsNullOrWhiteSpace(txtName.Text)) g.Name = txtName.Text.Trim();
            g.Gravity = chkGravity.Checked; g.UseRatio = rbRatio.Checked;
            double v; if (double.TryParse(txtLimit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v)) g.Limit = v;
            g.ServiceCombo = cmbCombo.Text.Trim();
            loading = true; lst.Items[lst.SelectedIndex] = g.Name; loading = false;
            UpdateInfo(g);
        }

        private void UpdateInfo(DeflectionGroup g)
        {
            double lim = g.AllowableDeflection(nodes, FemSolver.IsImperial ? 12.0 : 1000.0);
            lblInfo.Text = "Allowable deflection = " + lim.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + (FemSolver.IsImperial ? " in" : " mm");
            lblValid.Text = !g.IsValid(nodes) ? "Span geçersiz." : g.Limit <= 0 ? "Limit değeri > 0 olmalı." : string.IsNullOrEmpty(g.ServiceCombo) ? "Service combo seçilmedi: kontrol yapılmaz." : "";
        }
    }
}

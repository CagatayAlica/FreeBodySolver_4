using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using FreeBodySolver.Core;
using FreeBodySolver.Models;
using FreeBodySolver.Solver;

namespace FreeBodySolver.UI
{
    public class ConnectionsForm : Form
    {
        private const float NodeRadius = 6f;
        private readonly Dictionary<int, PointF> nodes;
        private readonly List<Line> lines;
        private readonly Dictionary<int, SupportCondition> supports;
        private readonly Dictionary<string, SectionProfile> profiles = new Dictionary<string, SectionProfile>();
        private sealed class CanvasBox : PictureBox
        {
            public CanvasBox() { SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); TabStop = true; }
        }
        private readonly PictureBox canvas = new CanvasBox { Dock = DockStyle.Fill, BackColor = Color.White };
        private readonly Label status = new Label { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft };
        private readonly HashSet<int> selNodes = new HashSet<int>();
        private readonly HashSet<int> selLines = new HashSet<int>();
        private float zoom = 1f;
        private PointF pan = PointF.Empty;
        private bool fitted;
        private Point dragLast, dragStart;
        private bool panning, boxing;
        private Rectangle box;

        private readonly ComboBox cbUnit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
        private double UF { get { return cbUnit.SelectedIndex == 1 ? 1.0 / 4.4482216 : 1.0; } }
        private string US { get { return cbUnit.SelectedIndex == 1 ? "kip" : "kN"; } }
        private readonly Dictionary<int, string> connections;
        private RichTextBox report = new RichTextBox { Dock = DockStyle.Right, Width = 360, ReadOnly = true, ScrollBars = RichTextBoxScrollBars.Vertical, WordWrap = false, DetectUrls = false, Font = new Font("Consolas", 9f), BackColor = Color.White };

        public ConnectionsForm(Dictionary<int, PointF> nodes, List<Line> lines, Dictionary<int, SupportCondition> supports, Dictionary<int, string> connections)
        {
            this.nodes = nodes; this.lines = lines; this.supports = supports; this.connections = connections;
            try { foreach (var p in SectionDatabase.LoadProfiles()) if (!profiles.ContainsKey(p.Name)) profiles[p.Name] = p; } catch { }

            Text = "Connections";
            Size = new Size(1250, 750);
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            Controls.Add(canvas);
            Controls.Add(status);
            var top = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = SystemColors.Control };
            cbUnit.Items.AddRange(new object[] { "Metric", "Imperial" });
            cbUnit.SelectedIndex = FemSolver.IsImperial ? 1 : 0;
            Units.Imperial = cbUnit.SelectedIndex == 1;
            cbUnit.Location = new Point(48, 9);
            cbUnit.SelectedIndexChanged += (s, e) =>
            {
                Units.Imperial = cbUnit.SelectedIndex == 1;
                UpdateReport(); canvas.Invalidate(); if (detailPic != null) detailPic.Invalidate();
            };
            top.Controls.Add(new Label { Text = "Unit:", Location = new Point(8, 13), AutoSize = true });
            top.Controls.Add(cbUnit);
            var btnClear = new Button { Text = "Clear", Location = new Point(140, 8), Size = new Size(60, 25) };
            btnClear.Click += (s, e) => ApplyType(null);
            var btnLib = new Button { Text = "Library...", Location = new Point(206, 8), Size = new Size(80, 25) };
            btnLib.Click += (s, e) => OpenLibrary();
            top.Controls.AddRange(new Control[] { btnClear, btnLib });
            var btnDetails = new Button { Text = "Details", Location = new Point(292, 8), Size = new Size(80, 25) };
            btnDetails.Click += (s, e) => OpenDetails();
            top.Controls.Add(btnDetails);
            Controls.Add(top);
            UpdateStatus();

            canvas.Paint += Canvas_Paint;
            canvas.MouseEnter += (s, e) => canvas.Focus();
            canvas.MouseWheel += (s, e) =>
            {
                float z1 = zoom, z2 = Math.Max(0.05f, Math.Min(2000f, z1 * (e.Delta > 0 ? 1.25f : 0.8f)));
                pan = new PointF(e.X - (e.X - pan.X) * z2 / z1, e.Y - (e.Y - pan.Y) * z2 / z1);
                zoom = z2; canvas.Invalidate();
            };
            canvas.MouseDown += (s, e) =>
            {
                dragLast = dragStart = e.Location;
                if (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Right) panning = true;
                else if (e.Button == MouseButtons.Left) boxing = true;
            };
            canvas.MouseMove += (s, e) =>
            {
                if (panning)
                {
                    pan = new PointF(pan.X + e.X - dragLast.X, pan.Y + e.Y - dragLast.Y);
                    dragLast = e.Location; canvas.Invalidate();
                }
                else if (boxing)
                {
                    box = Rectangle.FromLTRB(Math.Min(dragStart.X, e.X), Math.Min(dragStart.Y, e.Y), Math.Max(dragStart.X, e.X), Math.Max(dragStart.Y, e.Y));
                    canvas.Invalidate();
                }
            };
            canvas.MouseUp += (s, e) =>
            {
                if (e.Button == MouseButtons.Left && boxing)
                {
                    boxing = false;
                    bool ctrl = (ModifierKeys & Keys.Control) != 0;
                    if (Math.Abs(e.X - dragStart.X) < 4 && Math.Abs(e.Y - dragStart.Y) < 4) ClickSelect(e.Location, ctrl);
                    else BoxSelect(box, ctrl);
                    box = Rectangle.Empty; UpdateStatus(); canvas.Invalidate();
                }
                else
                {
                    bool wasPan = panning; panning = false;
                    if (e.Button == MouseButtons.Right && wasPan && Math.Abs(e.X - dragStart.X) < 4 && Math.Abs(e.Y - dragStart.Y) < 4) ShowMenu(e.Location);
                }
            };
            canvas.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Middle) { fitted = false; canvas.Invalidate(); } };
            canvas.Resize += (s, e) => canvas.Invalidate();
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { selNodes.Clear(); selLines.Clear(); UpdateStatus(); canvas.Invalidate(); }
                else if (e.KeyCode == Keys.F) { fitted = false; canvas.Invalidate(); }
            };
        }

        private void UpdateStatus() { UpdateStatusText(); UpdateReport(); }

        private void FillAssignItems(ToolStripItemCollection items)
        {
            for (int i = items.Count - 1; i >= 0; i--) if (items[i].Tag as string == "conn") items.RemoveAt(i);
            int pos = 0;
            foreach (var grp in ConnectionLibrary.Connections.GroupBy(c => c.Group == ConnectionGroup.Splice ? "Splices" : "Face contact - " + c.Face).OrderBy(g => g.Key))
            {
                var parent = new ToolStripMenuItem(grp.Key) { Tag = "conn" };
                foreach (var c in grp)
                {
                    var name = c.Name;
                    var mi = new ToolStripMenuItem(name + "  [" + c.FastenerName + " x" + c.GetPattern().Count + "]", null, (s, e) => ApplyType(name)) { Enabled = selNodes.Count > 0 };
                    parent.DropDownItems.Add(mi);
                }
                items.Insert(pos++, parent);
            }
        }

        private void OpenLibrary()
        {
            using (var f = new ConnectionLibraryForm()) f.ShowDialog(this);
            UpdateStatus(); canvas.Invalidate();
        }

        private void ApplyType(string type)
        {
            foreach (var id in selNodes) { if (type == null) connections.Remove(id); else connections[id] = type; }
            UpdateStatus(); canvas.Invalidate();
        }

        private void ShowMenu(Point loc)
        {
            int nid = -1; float bd = NodeRadius + 4;
            foreach (var kv in nodes)
            {
                var p = W2P(kv.Value);
                float d = (float)Math.Sqrt((p.X - loc.X) * (p.X - loc.X) + (p.Y - loc.Y) * (p.Y - loc.Y));
                if (d <= bd) { bd = d; nid = kv.Key; }
            }
            if (nid >= 0 && !selNodes.Contains(nid)) { selNodes.Clear(); selLines.Clear(); selNodes.Add(nid); UpdateStatus(); canvas.Invalidate(); }
            var cm = new ContextMenuStrip();
            FillAssignItems(cm.Items);
            cm.Items.Add(new ToolStripMenuItem("Library...", null, (s, e) => OpenLibrary()));
            cm.Items.Add(new ToolStripSeparator());
            cm.Items.Add(new ToolStripMenuItem("Clear connection", null, (s, e) => ApplyType(null)) { Enabled = selNodes.Count > 0 });
            cm.Show(canvas, loc);
        }

        private static string Face(Line l, out bool ok)
        {
            double o = ((l.Orientation % 360.0) + 360.0) % 360.0;
            if (Math.Abs(o) < 0.01 || Math.Abs(o - 180) < 0.01 || Math.Abs(o - 360) < 0.01) { ok = true; return "Web"; }
            if (Math.Abs(o - 90) < 0.01 || Math.Abs(o - 270) < 0.01) { ok = true; return "Flange"; }
            ok = false; return "INVALID";
        }

        private double DirDeg(int nodeId, Line l)
        {
            var c = nodes[nodeId]; var o = nodes[l.A == nodeId ? l.B : l.A];
            return Math.Atan2(o.Y - c.Y, o.X - c.X) * 180.0 / Math.PI;
        }

        private static double AngleBetween(double a, double b)
        {
            double d = Math.Abs(a - b) % 360.0; if (d > 180) d = 360 - d; return d;
        }

        private string Contact(Line a, Line b)
        {
            bool oa, ob; string fa = Face(a, out oa), fb = Face(b, out ob);
            if (!oa || !ob) return "cannot determine (orientation must be 0/90/180/270)";
            return fa == fb ? fa + " to " + fb + " (face-to-face contact)" : fa + " to " + fb + " (mixed contact)";
        }

        private void UpdateReport()
        {
            if (IsDisposed || Disposing || report.IsDisposed) return;
            var sb = new StringBuilder();
            var ids = selNodes.OrderBy(i => i).ToList();
            ids = SyncDetailCombo(ids);
            int grandFast = 0;
            if (ids.Count == 0) sb.AppendLine("Select node(s) to see connection details.");
            foreach (int id in ids)
            {
                string type; connections.TryGetValue(id, out type);
                sb.AppendLine("NODE " + id + "   type: " + (type ?? "(none)"));
                int nodeFast = 0;
                var at = lines.Where(l => (l.A == id || l.B == id) && nodes.ContainsKey(l.A) && nodes.ContainsKey(l.B)).ToList();
                if (at.Count < 2) { sb.AppendLine("  Fewer than 2 members: no joint."); sb.AppendLine(); continue; }
                foreach (var l in at)
                {
                    bool ok; string f = Face(l, out ok);
                    SectionProfile sp0; string fyfu = "";
                    if (!string.IsNullOrEmpty(l.SectionName) && profiles.TryGetValue(l.SectionName, out sp0))
                        fyfu = "  (Fy " + (sp0.MaterialFy > 0 ? Units.FmtStress(sp0.MaterialFy) : "-") + ", Fu " + (sp0.MaterialFu > 0 ? Units.FmtStress(sp0.MaterialFu) : "-") + " " + Units.StressU + ")";
                    sb.AppendLine("  L" + l.Id + " " + l.SectionName + fyfu + "  orient " + l.Orientation.ToString("0.##") + " -> " + (ok ? f + " in plane" : "INVALID ORIENTATION"));
                    sb.AppendLine("      End fixity: this node " + FixText(NearFix(l, id)) + ", far end " + FixText(FarFix(l, id)));
                }
                Line t1 = null, t2 = null;
                for (int i = 0; i < at.Count && t1 == null; i++)
                    for (int j = i + 1; j < at.Count; j++)
                        if (Math.Abs(AngleBetween(DirDeg(id, at[i]), DirDeg(id, at[j])) - 180) < 1.0) { t1 = at[i]; t2 = at[j]; break; }
                if (t1 != null)
                {
                    sb.AppendLine("  Through member: L" + t1.Id + " + L" + t2.Id);
                    double td = DirDeg(id, t1);
                    foreach (var l in at.Where(x => x != t1 && x != t2))
                    {
                        double ang = AngleBetween(DirDeg(id, l), td); if (ang > 90) ang = 180 - ang;
                        sb.AppendLine("  JOINT: L" + l.Id + " end -> through L" + t1.Id + "/L" + t2.Id + "  angle " + ang.ToString("0.#") + " deg");
                        sb.AppendLine("    Contact: " + Contact(l, t1));
                        sb.AppendLine("    Joint end fixity: L" + l.Id + " " + FixText(NearFix(l, id)) + (NearFix(l, id) == 0 ? " (no moment transfer, N and V only)" : ""));
                        CheckJoint(sb, id, type, l, t1);
                        nodeFast += FastenerCount(type, l, t1);
                    }
                    if (at.Count == 2)
                    {
                        if (type == null) sb.AppendLine("  Continuous member, no joint end (assign a connection type for a splice check).");
                        else
                        {
                            sb.AppendLine("  SPLICE: L" + t1.Id + " - L" + t2.Id + " (continuous member)");
                            sb.AppendLine("    Contact: " + Contact(t1, t2));
                            sb.AppendLine("    Joint end fixity: L" + t1.Id + " " + FixText(NearFix(t1, id)) + ", L" + t2.Id + " " + FixText(NearFix(t2, id)));
                            nodeFast += FastenerCount(type, t1, t2);
                            var spA = new StringBuilder(); var spB = new StringBuilder();
                            double rA2 = CheckJoint(spA, id, type, t1, t2, true), rB2 = CheckJoint(spB, id, type, t2, t1, true);
                            sb.Append(rB2 > rA2 ? spB.ToString() : spA.ToString());
                        }
                    }
                }
                else
                {
                    sb.AppendLine("  No through member: member ends meet.");
                    for (int i = 0; i < at.Count; i++)
                        for (int j = i + 1; j < at.Count; j++)
                        {
                            double ang = AngleBetween(DirDeg(id, at[i]), DirDeg(id, at[j]));
                            sb.AppendLine("  JOINT: L" + at[i].Id + " - L" + at[j].Id + "  angle " + ang.ToString("0.#") + " deg");
                            sb.AppendLine("    Contact: " + Contact(at[i], at[j]));
                            sb.AppendLine("    Joint end fixity: L" + at[i].Id + " " + FixText(NearFix(at[i], id)) + ", L" + at[j].Id + " " + FixText(NearFix(at[j], id)));
                            nodeFast += FastenerCount(type, at[i], at[j]);
                            bool fi_, fj_; string si_ = Face(at[i], out fi_), sj_ = Face(at[j], out fj_);
                            if (fi_ && fj_ && si_ == "Flange" && sj_ == "Flange")
                            {
                                var sbA = new StringBuilder(); var sbB = new StringBuilder();
                                double rA = CheckJoint(sbA, id, type, at[i], at[j]), rB = CheckJoint(sbB, id, type, at[j], at[i]);
                                sb.Append(rB > rA ? sbB.ToString() : sbA.ToString());
                            }
                            else
                            {
                                CheckJoint(sb, id, type, at[i], at[j]);
                                CheckJoint(sb, id, type, at[j], at[i]);
                            }
                        }
                }
                sb.AppendLine("  TOTAL FASTENERS AT NODE " + id + ": " + nodeFast);
                grandFast += nodeFast;
                sb.AppendLine();
            }
            if (ids.Count > 1) sb.AppendLine("TOTAL FASTENERS (selected nodes): " + grandFast);
            report.Text = sb.ToString();
            FormatDcRows();
            if (detailPic != null && !detailPic.IsDisposed) detailPic.Invalidate();
        }

        private static double Num(TextBox tb, double def)
        {
            double v; return double.TryParse(tb.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && v > 0 ? v : def;
        }

        private double CheckJoint(StringBuilder sb, int nodeId, string type, Line l, Line other, bool splice = false)
        {
            if (type == null) { sb.AppendLine("    AISI check: assign a connection type."); return 0; }
            var cdef = ConnectionLibrary.FindConnection(type);
            var fdef = cdef == null ? null : ConnectionLibrary.FindFastener(cdef.FastenerName);
            if (cdef == null || fdef == null) { sb.AppendLine("    AISI check: connection or fastener not found in library."); return 0; }
            bool fa, fb; string sa = Face(l, out fa), sb2 = Face(other, out fb);
            if (splice != (cdef.Group == ConnectionGroup.Splice)) { sb.AppendLine("    AISI check: NOT PERFORMED - library group (" + cdef.Group + ") does not match this joint (" + (splice ? "splice" : "face contact") + ")."); return 0; }
            bool ff = fa && fb && sa == "Flange" && sb2 == "Flange";
            if (fa && fb && !splice)
            {
                bool aw = sa == "Web", bw = sb2 == "Web";
                ContactFace actual = aw && bw ? ContactFace.WebWeb : (!aw && !bw ? ContactFace.FlangeFlange : ContactFace.WebFlange);
                if (actual != cdef.Face) { sb.AppendLine("    AISI check: NOT PERFORMED - library face " + cdef.Face + " does not match actual contact " + actual + "."); return 0; }
            }
            SectionProfile p1, p2;
            if (string.IsNullOrEmpty(l.SectionName) || string.IsNullOrEmpty(other.SectionName) || !profiles.TryGetValue(l.SectionName, out p1) || !profiles.TryGetValue(other.SectionName, out p2)) { sb.AppendLine("    AISI check: section data missing."); return 0; }
            var rs = AnalysisResultCache.Current;
            Dictionary<string, LineAnalysisData> per;
            if (rs == null || !rs.LineResults.TryGetValue(l.Id, out per)) { sb.AppendLine("    AISI check: no analysis results."); return 0; }
            bool atA = l.A == nodeId;
            double kn = FemSolver.IsImperial ? 4.4482216 : 1.0;
            double rmax = 0; string rc = null; double nAt = 0, vAt = 0;
            foreach (var kv in per)
            {
                if (!kv.Key.StartsWith("LRFD", StringComparison.OrdinalIgnoreCase)) continue;
                var d = kv.Value;
                if (d.X == null || d.X.Length == 0) continue;
                int i = atA ? 0 : d.X.Length - 1;
                double r = Math.Sqrt(d.N[i] * d.N[i] + d.V[i] * d.V[i]) * kn;
                if (r > rmax) { rmax = r; rc = kv.Key; nAt = d.N[i] * kn; vAt = d.V[i] * kn; }
            }
            if (rc == null) { sb.AppendLine("    AISI check: no LRFD combos."); return 0; }
            double lowFu = profiles.Values.Where(q => q.MaterialFu > 0).Select(q => q.MaterialFu).DefaultIfEmpty(310.0).Min();
            double fu1 = p1.MaterialFu > 0 ? p1.MaterialFu : lowFu, fu2 = p2.MaterialFu > 0 ? p2.MaterialFu : lowFu;
            var fi = new FastenerInput { D = fdef.D, Dw = fdef.Dw, Fnv = fdef.Fnv, MfBearing = fdef.Mf, Pss = fdef.Pss, Fnt = fdef.Fnt, Fu = fdef.Fu, Pts = fdef.Pts };
            bool bolt = fdef.Kind == FastenerKind.Bolt;
            var pattern = cdef.GetPattern();
            int n = pattern.Count * (ff ? 2 : 1);
            if (ff) sb.AppendLine("      Flange-flange: double flange, fastener count x2 (" + pattern.Count + " x 2 = " + n + ")");
            var cr = fdef.Kind == FastenerKind.Rivet ? AisiConnectionDesign.Rivet(fi, p1.t, fu1, p2.t, fu2) : (bolt ? AisiConnectionDesign.Bolt(fi, p1.t, fu1, p2.t, fu2) : AisiConnectionDesign.Screw(fi, p1.t, fu1, p2.t, fu2));
            double pY = pattern.Count > 0 ? pattern.Average(q => (double)q.Y) : 0.0;
            double sL = l.A == nodeId ? 1.0 : -1.0, sO = (other.A == nodeId ? 1.0 : -1.0) * (AngleBetween(DirDeg(nodeId, l), DirDeg(nodeId, other)) > 90 ? -1.0 : 1.0);
            double eccE = Math.Max(Math.Abs(pY - sL * CentroidShift(p1, l.Orientation)), Math.Abs(pY - sO * sL * CentroidShift(p2, other.Orientation)));
            double eccM = rmax * 1000.0 * eccE, sumR2 = 0, pcx = 0, pcy = 0;
            int pc = pattern.Count;
            if (pc > 0)
            {
                pcx = pattern.Average(q => (double)q.X); pcy = pattern.Average(q => (double)q.Y);
                foreach (var q in pattern) sumR2 += (q.X - pcx) * (q.X - pcx) + (q.Y - pcy) * (q.Y - pcy);
                sumR2 *= (ff ? 2 : 1);
            }
            bool distM = n > 1 && sumR2 > 1e-9;
            double kM = distM ? eccM / sumR2 : 0.0;
            double fdx = nAt * 1000.0 / n, fdy = vAt * 1000.0 / n, fdMag = Math.Sqrt(fdx * fdx + fdy * fdy);
            double demandPer = fdMag, cX = 0, cY = 0, cEx = 0, cEy = 0;
            foreach (double sg in new[] { 1.0, -1.0 })
                foreach (var q in pattern)
                {
                    double ex = -(q.Y - pcy) * kM * sg, ey = (q.X - pcx) * kM * sg, fr2 = Math.Sqrt((fdx + ex) * (fdx + ex) + (fdy + ey) * (fdy + ey));
                    if (fr2 > demandPer) { demandPer = fr2; cX = q.X - pcx; cY = q.Y - pcy; cEx = ex; cEy = ey; }
                }
            double cap = cr.PhiPn, dcr = demandPer / cap;
            var wwSb = new StringBuilder();
            double dcrWW = -1; string wwMode = null;
            if (fa && fb && sa == "Web" && sb2 == "Web")
                dcrWW = WebWebTension(wwSb, p1, p2, pattern, pcx, pcy, kM, fdx, fdy, nAt, vAt, cr, out wwMode);
            sb.AppendLine("    AISI S100-16 LRFD, L" + l.Id + " end (t1=" + Units.FmtLen(p1.t) + ", t2=" + Units.FmtLen(p2.t) + " " + Units.LenU + ", Fu " + Units.FmtStress(fu1) + "/" + Units.FmtStress(fu2) + " " + Units.StressU + ")");
            sb.AppendLine("      Governing combo: " + rc + "  N=" + (nAt * UF).ToString("0.00") + " V=" + (vAt * UF).ToString("0.00") + " " + US + ", R=" + (rmax * UF).ToString("0.00") + " " + US);
            sb.AppendLine("      Fastener: " + fdef.Name + " (" + fdef.Kind + ", d=" + Units.FmtLen(fdef.D) + " " + Units.LenU + "), Face: " + cdef.Face);
            sb.AppendLine("      Pattern (" + Units.LenU + "): " + string.Join("; ", pattern.Select(q => Units.FmtLen(q.X) + "," + Units.FmtLen(q.Y))));
            sb.AppendLine("      ECCENTRICITY (fastener group centroid -> section centroid, perpendicular to member axis):");
            sb.AppendLine("        e = " + Units.FmtLen(eccE) + " " + Units.LenU + "   M = R*e = " + (rmax * UF).ToString("0.00") + " x " + Units.FmtLen(eccE) + " = " + (rmax * UF * Units.Len(eccE)).ToString("0.00") + " " + US + "." + Units.LenU);
            if (!distM) sb.AppendLine("        Single fastener or no lever arm: moment cannot be distributed, check separately.");
            else
            {
                sb.AppendLine("        Group centroid (" + Units.FmtLen(pcx) + ", " + Units.FmtLen(pcy) + ") " + Units.LenU + "   Sum(r^2) = " + Units.FmtLen(Math.Sqrt(sumR2)) + "^2 (" + Units.LenU + "^2 total, n=" + n + ")");
                sb.AppendLine("        Extra force on fastener i: Fm_i = M*r_i/Sum(r^2), perpendicular to r_i (Fx = -M*y_i/Sum(r^2), Fy = M*x_i/Sum(r^2))");
                sb.AppendLine("        Direct force per fastener: Fx = N/n = " + (fdx / 1000.0 * UF).ToString("0.00") + ", Fy = V/n = " + (fdy / 1000.0 * UF).ToString("0.00") + " -> Fd = " + (fdMag / 1000.0 * UF).ToString("0.00") + " " + US);
                sb.AppendLine("        Critical fastener at (" + Units.FmtLen(cX) + ", " + Units.FmtLen(cY) + ") " + Units.LenU + " from centroid: extra Fx = " + (cEx / 1000.0 * UF).ToString("0.00") + ", Fy = " + (cEy / 1000.0 * UF).ToString("0.00") + " -> Fm = " + (Math.Sqrt(cEx * cEx + cEy * cEy) / 1000.0 * UF).ToString("0.00") + " " + US);
                sb.AppendLine("        Resultant: Fr = sqrt((Fx_d+Fx_m)^2 + (Fy_d+Fy_m)^2) = " + (demandPer / 1000.0 * UF).ToString("0.00") + " " + US);
            }
            if (nAt > 0)
            {
                double fxMax = fdx;
                foreach (double sg in new[] { 1.0, -1.0 })
                    foreach (var q in pattern) fxMax = Math.Max(fxMax, fdx - (q.Y - pcy) * kM * sg);
                double phiE = 0.70, e1 = fxMax / (phiE * p1.t * fu1), e2 = fxMax / (phiE * p2.t * fu2);
                sb.AppendLine("      EDGE DISTANCE (tension, rupture/end-distance, along member axis): Pn = t*e*Fu, phi = 0.70 (AISI S100-16 J3.2 / J4.2)");
                sb.AppendLine("        Max axial force on a fastener Fx = " + (fxMax / 1000.0 * UF).ToString("0.00") + " " + US + "  ->  e_min = Fx/(phi*t*Fu)");
                sb.AppendLine("        L" + l.Id + ": e_min = " + (fxMax / 1000.0 * UF).ToString("0.00") + "/(0.70 x " + Units.FmtLen(p1.t) + " x " + Units.FmtStress(fu1) + ") = " + Units.FmtLen(e1) + " " + Units.LenU + "   (min. recommended 1.5d = " + Units.FmtLen(1.5 * fdef.D) + " " + Units.LenU + ")");
                sb.AppendLine("        L" + other.Id + ": e_min = " + Units.FmtLen(e2) + " " + Units.LenU);
                sb.AppendLine("        Required e_min = " + Units.FmtLen(Math.Max(Math.Max(e1, e2), 1.5 * fdef.D)) + " " + Units.LenU);
            }
            sb.AppendLine("      Per fastener (n=" + n + "): resultant " + (demandPer / 1000.0 * UF).ToString("0.00") + " " + US + "  vs phiPn=" + (cap / 1000.0 * UF).ToString("0.00") + " " + US + "  [" + cr.Governing + "]");
            if (wwSb.Length > 0) sb.Append(wwSb.ToString());
            if (dcrWW > dcr) { dcr = dcrWW; sb.AppendLine("      Governing: " + wwMode + " (web-web axis eccentricity)"); }
            sb.AppendLine("      D/C = " + dcr.ToString("0.00") + (dcr <= 1.0 ? "  OK" : "  NOT OK"));
            sb.AppendLine("      " + cr.Detail);
            return rmax;
        }

        // Back-to-back web contact: distance from the outer web face to the section centroid.
        private static double WebFaceToCentroid(SectionProfile p)
        {
            try
            {
                var g = new FreeBodySolver.Sections.SectionGenerator();
                if (p.ShapeType == "Lipped C Shape") g.GenerateLippedC(p.A, p.B, p.C, p.t, p.R, 2, 4, 4, 3, false, 0f);
                else g.GenerateUShape(p.A, p.B, p.t, p.R, 4, 4, 3, false, 0f);
                return g.OriginalCy;
            }
            catch { return 0; }
        }

        // Web-web joint: the two section axes are e_z = x1 + x2 apart (out of the screw plane). N and V of the member act at that
        // distance, giving out-of-plane moments (My = N*e_z, Mx = V*e_z) that load the screws in tension (plus the existing in-plane shear).
        // Elastic centroid method: T_i = a*x_i + b*y_i from sum(T*x) = My, sum(T*y) = Mx; worst-case signs; only tension is used (compression bears on the web contact).
        private double WebWebTension(StringBuilder sb, SectionProfile p1, SectionProfile p2, List<PointF> pattern, double pcx, double pcy, double kM, double fdx, double fdy, double nAt, double vAt, ConnectionResult cr, out string mode)
        {
            mode = null;
            double x1 = WebFaceToCentroid(p1), x2 = WebFaceToCentroid(p2), ez = x1 + x2;
            double nN = Math.Abs(nAt) * 1000.0, vN = Math.Abs(vAt) * 1000.0, my = nN * ez, mx = vN * ez;
            sb.AppendLine("      WEB-WEB AXIS ECCENTRICITY (back-to-back webs assumed; out-of-plane, causes screw tension):");
            sb.AppendLine("        x1 = " + Units.FmtLen(x1) + ", x2 = " + Units.FmtLen(x2) + " (outer web face -> centroid)  =>  e_z = x1 + x2 = " + Units.FmtLen(ez) + " " + Units.LenU);
            sb.AppendLine("        My = N*e_z = " + (nN / 1000.0 * UF * Units.Len(ez)).ToString("0.00") + ", Mx = V*e_z = " + (vN / 1000.0 * UF * Units.Len(ez)).ToString("0.00") + " " + US + "." + Units.LenU);
            int m = pattern.Count;
            if (m < 2 || ez <= 1e-9) { sb.AppendLine("        Single fastener or e_z = 0: tension from axis eccentricity cannot be distributed, check separately."); return -1; }
            var xs = pattern.Select(q => q.X - pcx).ToArray();
            var ys = pattern.Select(q => q.Y - pcy).ToArray();
            double sxx = xs.Sum(v => v * v), syy = ys.Sum(v => v * v), sxy = 0;
            for (int i = 0; i < m; i++) sxy += xs[i] * ys[i];
            double th = 0.5 * Math.Atan2(2 * sxy, sxx - syy), c = Math.Cos(th), s = Math.Sin(th);
            double[][] ev = { new[] { c, s }, new[] { -s, c } };
            double[] lam = { c * c * sxx + 2 * c * s * sxy + s * s * syy, s * s * sxx - 2 * c * s * sxy + c * c * syy };
            double lmax = Math.Max(lam[0], lam[1]);
            if (lmax <= 1e-9) { sb.AppendLine("        No lever arm in the pattern: tension cannot be distributed, check separately."); return -1; }
            double unresolved = 0;
            bool[] use = new bool[2];
            for (int k = 0; k < 2; k++)
            {
                use[k] = lam[k] > 1e-6 * lmax;
                if (!use[k]) unresolved += Math.Pow(ev[k][0] * my, 2) + Math.Pow(ev[k][1] * mx, 2);
            }
            unresolved = Math.Sqrt(unresolved);
            if (unresolved > 1e-6 * Math.Sqrt(mx * mx + my * my))
                sb.AppendLine("        WARNING: fasteners are (nearly) collinear; moment component " + (unresolved / 1000.0 * UF * Units.Len(1.0)).ToString("0.00") + " " + US + "." + Units.LenU + " cannot be resisted by screw tension. Check web contact / add a fastener row.");
            double bestDc = -1, bestT = 0, bestV = 0, tMax = 0; int bestI = 0;
            foreach (double s1 in new[] { 1.0, -1.0 })
                foreach (double s2 in new[] { 1.0, -1.0 })
                {
                    double a = 0, b = 0;
                    for (int k = 0; k < 2; k++)
                    {
                        if (!use[k]) continue;
                        double w = (ev[k][0] * s1 * my + ev[k][1] * s2 * mx) / lam[k];
                        a += w * ev[k][0]; b += w * ev[k][1];
                    }
                    for (int i = 0; i < m; i++)
                    {
                        double T = Math.Abs(a * xs[i] + b * ys[i]);
                        tMax = Math.Max(tMax, T);
                        foreach (double sg in new[] { 1.0, -1.0 })
                        {
                            double ex = -ys[i] * kM * sg, ey = xs[i] * kM * sg, V = Math.Sqrt((fdx + ex) * (fdx + ex) + (fdy + ey) * (fdy + ey));
                            string md;
                            double dc = AisiConnectionDesign.Combined(cr, T, V, out md);
                            if (dc < 0) { sb.AppendLine("        Tension capacity not defined for this fastener (set Pts / Fnt in the library): tension check NOT PERFORMED."); return -1; }
                            if (dc > bestDc) { bestDc = dc; bestT = T; bestV = V; bestI = i; mode = md; }
                        }
                    }
                }
            sb.AppendLine("        Tension per fastener: T_i = a*x_i + b*y_i (elastic, centroid method); max T = " + (tMax / 1000.0 * UF).ToString("0.00") + " " + US);
            sb.AppendLine("        Critical fastener at (" + Units.FmtLen(xs[bestI]) + ", " + Units.FmtLen(ys[bestI]) + ") " + Units.LenU + ": T = " + (bestT / 1000.0 * UF).ToString("0.00") + " " + US + " with shear V = " + (bestV / 1000.0 * UF).ToString("0.00") + " " + US + "  ->  " + mode + "  ratio " + bestDc.ToString("0.00"));
            return bestDc;
        }

        private void FormatDcRows()
        {
            if (report == null || report.IsDisposed || report.Disposing) return;
            string[] lns = report.Lines;
            int pos = 0;
            using (var big = new Font("Consolas", 13.5f, FontStyle.Bold))
                foreach (string ln in lns)
                {
                    int k = ln.IndexOf("D/C = ", StringComparison.Ordinal);
                    if (k >= 0)
                    {
                        bool ok = ln.IndexOf("NOT OK", k, StringComparison.Ordinal) < 0;
                        report.Select(pos, ln.Length);
                        report.SelectionFont = big;
                        report.SelectionColor = ok ? Color.Green : Color.Red;
                    }
                    pos += ln.Length + 1;
                }
            report.Select(0, 0);
        }

        private static double ExtentAcross(SectionProfile p, double orientationDeg)        {
            double wy = p.A;
            double wx = p.B;
            double o = orientationDeg * Math.PI / 180.0;
            return wy * Math.Abs(Math.Cos(o)) + wx * Math.Abs(Math.Sin(o));
        }

        private static double CentroidShift(SectionProfile p, double orientationDeg)
        {
            try
            {
                var g = new FreeBodySolver.Sections.SectionGenerator();
                if (p.ShapeType == "Lipped C Shape") g.GenerateLippedC(p.A, p.B, p.C, p.t, p.R, 2, 4, 4, 3, false, 0f);
                else g.GenerateUShape(p.A, p.B, p.t, p.R, 4, 4, 3, false, 0f);
                var all = g.Nodes.ToList();
                if (all.Count == 0) return 0;
                double du = -(all.Min(q => q.X) + all.Max(q => q.X)) / 2.0, dv = -(all.Min(q => q.Y) + all.Max(q => q.Y)) / 2.0;
                double o = orientationDeg * Math.PI / 180.0;
                return -du * Math.Sin(o) - dv * Math.Cos(o);
            }
            catch { return 0; }
        }

        private static double NearFix(Line l, int nodeId) { return l.A == nodeId ? l.SpringMA : l.SpringMB; }
        private static double FarFix(Line l, int nodeId) { return l.A == nodeId ? l.SpringMB : l.SpringMA; }

        private static string FixText(double fix)
        {
            if (fix == -1) return "Rigid";
            if (fix == 0) return "Pinned";
            return "Semi-rigid (" + fix.ToString("0.##") + ")";
        }

        private static void DrawRelease(Graphics g, Font f, float x, float y, double fix)
        {
            if (fix == -1) return;
            g.FillEllipse(fix == 0 ? Brushes.White : Brushes.LightGreen, x - 6, y - 6, 12, 12);
            g.DrawEllipse(Pens.DarkRed, x - 6, y - 6, 12, 12);
            g.DrawString(fix == 0 ? "Pin" : "k=" + fix.ToString("0.##"), f, Brushes.DarkRed, x + 7, y - 14);
        }

        private PictureBox detailPic;
        private ComboBox cbDetailNode;
        private int detailNode = -1;
        private bool syncingCombo;
        private int pdfNode = -1;

        private List<int> SyncDetailCombo(List<int> all)
        {
            if (pdfNode >= 0) return new List<int> { pdfNode };
            if (cbDetailNode == null || cbDetailNode.IsDisposed) return all;
            syncingCombo = true;
            var cur = cbDetailNode.Items.Cast<object>().Select(o => (int)o).ToList();
            if (!cur.SequenceEqual(all)) { cbDetailNode.Items.Clear(); foreach (var i in all) cbDetailNode.Items.Add(i); }
            if (!all.Contains(detailNode)) detailNode = all.Count > 0 ? all[0] : -1;
            cbDetailNode.SelectedItem = all.Contains(detailNode) ? (object)detailNode : null;
            syncingCombo = false;
            return detailNode >= 0 ? new List<int> { detailNode } : all;
        }

        private int FastenerCount(string type, Line a, Line b)
        {
            if (type == null) return 0;
            var c = ConnectionLibrary.FindConnection(type);
            if (c == null || ConnectionLibrary.FindFastener(c.FastenerName) == null) return 0;
            bool oa, ob;
            bool ff = Face(a, out oa) == "Flange" && Face(b, out ob) == "Flange";
            return c.GetPattern().Count * (ff ? 2 : 1);
        }

        private bool EndLoad(Line l, int nodeId, out double n, out double v)
        {
            n = 0; v = 0;
            var rs = AnalysisResultCache.Current;
            Dictionary<string, LineAnalysisData> per;
            if (rs == null || !rs.LineResults.TryGetValue(l.Id, out per)) return false;
            double kn = FemSolver.IsImperial ? 4.4482216 : 1.0, best = -1;
            bool atA = l.A == nodeId;
            foreach (var kv in per)
            {
                if (!kv.Key.StartsWith("LRFD", StringComparison.OrdinalIgnoreCase)) continue;
                var d = kv.Value;
                if (d.X == null || d.X.Length == 0) continue;
                int i = atA ? 0 : d.X.Length - 1;
                double r = Math.Sqrt(d.N[i] * d.N[i] + d.V[i] * d.V[i]);
                if (r > best) { best = r; n = d.N[i] * kn; v = d.V[i] * kn; }
            }
            return best >= 0;
        }

        private static void Arrow(Graphics g, Color c, PointF a, PointF b)
        {
            using (var pen = new Pen(c, 2f) { CustomEndCap = new AdjustableArrowCap(6f, 6f, true) }) g.DrawLine(pen, a, b);
        }

        private sealed class DetailBox : PictureBox
        {
            public DetailBox() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable, true); }
        }

        private float dZoom = 1f;
        private PointF dPan = PointF.Empty;
        private Point dLast;
        private bool dDrag;

        private float MemberWidth(Line l)
        {
            SectionProfile p;
            if (string.IsNullOrEmpty(l.SectionName) || !profiles.TryGetValue(l.SectionName, out p)) return 20f;
            bool ok; string face = Face(l, out ok);
            float w = (float)ExtentAcross(p, l.Orientation);
            return w > 0 ? w : 20f;
        }

        private float CentroidOffset(Line l, string face)
        {
            SectionProfile p;
            if (string.IsNullOrEmpty(l.SectionName) || !profiles.TryGetValue(l.SectionName, out p)) return 0f;
            return (float)CentroidShift(p, l.Orientation);
        }

        private void DrawDetail(Graphics g, Size size)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            var ids = selNodes.OrderBy(i => i).ToList();
            if (ids.Count == 0) { g.DrawString("Select a node to see the joint detail.", SystemFonts.DefaultFont, Brushes.Gray, 8, 8); return; }
            int id = pdfNode >= 0 ? pdfNode : (ids.Contains(detailNode) ? detailNode : ids[0]);
            if (!nodes.ContainsKey(id)) return;
            string type; connections.TryGetValue(id, out type);
            var at = lines.Where(l => (l.A == id || l.B == id) && nodes.ContainsKey(l.A) && nodes.ContainsKey(l.B)).ToList();
            float cx = size.Width / 2f + dPan.X, cy = size.Height / 2f + dPan.Y;
            float wmax = at.Count == 0 ? 0f : at.Max(l => MemberWidth(l));
            float lenMm = Math.Max(250f, 2.5f * wmax);
            float sc = (Math.Min(size.Width, size.Height) / 2f - 34f) / lenMm * dZoom;
            float len = lenMm * sc;
            {
                float bx0 = 0f, bx1 = 0f, by0 = 0f, by1 = 0f;
                foreach (var m in at)
                {
                    double am = DirDeg(id, m) * Math.PI / 180.0;
                    float mdx = (float)Math.Cos(am), mdy = -(float)Math.Sin(am);
                    float mhw = Math.Max(4f, MemberWidth(m) * sc) / 2f + 14f;
                    float ex = mdx * len, ey = mdy * len;
                    bx0 = Math.Min(bx0, Math.Min(ex - mhw, -mhw)); bx1 = Math.Max(bx1, Math.Max(ex + mhw, mhw));
                    by0 = Math.Min(by0, Math.Min(ey - mhw, -mhw)); by1 = Math.Max(by1, Math.Max(ey + mhw, mhw));
                }
                cx -= (bx0 + bx1) / 2f; cy -= (by0 + by1) / 2f;
            }
            Line t1 = null, t2 = null;
            for (int i = 0; i < at.Count && t1 == null; i++)
                for (int j = i + 1; j < at.Count; j++)
                    if (Math.Abs(AngleBetween(DirDeg(id, at[i]), DirDeg(id, at[j])) - 180) < 1.0) { t1 = at[i]; t2 = at[j]; break; }
            var cdef = type == null ? null : ConnectionLibrary.FindConnection(type);
            var pattern = cdef == null ? new List<PointF>() : cdef.GetPattern();
            var fdef = cdef == null ? null : ConnectionLibrary.FindFastener(cdef.FastenerName);
            float fr = fdef == null ? 3.5f : Math.Max(3f, (float)fdef.D / 2f * sc);
            float ps = sc;
            string head = "Node " + id + "   Type: " + (type ?? "(none)") + (ids.Count > 1 ? "   (" + ids.Count + " nodes selected)" : "");
            g.DrawString(head, SystemFonts.DefaultFont, Brushes.Black, 6, 4);
            using (var f = new Font(SystemFonts.DefaultFont.FontFamily, 8f))
            {
                foreach (var l in at)
                {
                    double a = DirDeg(id, l) * Math.PI / 180.0;
                    float dx = (float)Math.Cos(a), dy = -(float)Math.Sin(a);
                    float px = -dy, py = dx;
                    bool ok; string face = Face(l, out ok);
                    Color mc = !ok ? Color.Gray : (face == "Web" ? Color.SteelBlue : Color.DarkOrange);
                    float wpx = Math.Max(4f, MemberWidth(l) * sc), hw = wpx / 2f;
                    var poly = new PointF[] { new PointF(cx + px * hw, cy + py * hw), new PointF(cx + dx * len + px * hw, cy + dy * len + py * hw), new PointF(cx + dx * len - px * hw, cy + dy * len - py * hw), new PointF(cx - px * hw, cy - py * hw) };
                    using (var br = new SolidBrush(Color.FromArgb(110, mc))) g.FillPolygon(br, poly);
                    using (var pen = new Pen(mc, 1.5f)) g.DrawPolygon(pen, poly);
                    float co = CentroidOffset(l, face) * sc * (l.A == id ? 1f : -1f);
                    using (var cp = new Pen(Color.Red, 1.5f) { DashStyle = DashStyle.Dash }) g.DrawLine(cp, cx + px * co, cy + py * co, cx + dx * len + px * co, cy + dy * len + py * co);
                    g.DrawString("L" + l.Id + " (" + face + ")", f, Brushes.Black, cx + dx * (len + 4) - 18, cy + dy * (len + 4) - 6);
                    if (!string.IsNullOrEmpty(l.SectionName))
                    {
                        bool flipT = dx < 0;
                        float angT = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI) + (flipT ? 180f : 0f);
                        float th = f.GetHeight(g), yo = flipT ? hw + 4f : -(hw + 4f) - th;
                        var stt = g.Save();
                        g.TranslateTransform(cx + dx * len * 0.55f, cy + dy * len * 0.55f);
                        g.RotateTransform(angT);
                        using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                            g.DrawString(l.SectionName, f, Brushes.Black, 0f, yo, sf);
                        g.Restore(stt);
                    }
                    float rd = Math.Max(hw + 16f, 30f);
                    DrawRelease(g, f, cx + dx * rd, cy + dy * rd, NearFix(l, id));
                    DrawRelease(g, f, cx + dx * (len - 14f), cy + dy * (len - 14f), FarFix(l, id));
                    bool isJoint = (t1 != null && at.Count == 2) ? l == t1 : (t1 == null || (l != t1 && l != t2));
                    if (isJoint)
                        foreach (var q in pattern)
                        {
                            float x = cx + dx * q.X * ps + px * q.Y * ps, y = cy + dy * q.X * ps + py * q.Y * ps;
                            g.FillEllipse(Brushes.Black, x - fr, y - fr, 2 * fr, 2 * fr);
                            g.DrawEllipse(Pens.Black, x - fr, y - fr, 2 * fr, 2 * fr);
                        }
                    double N, V;
                    if (EndLoad(l, id, out N, out V))
                    {
                        float s0 = len * 0.35f, off = hw + 14f;
                        float nx = cx + dx * s0 + px * off, ny = cy + dy * s0 + py * off;
                        float sn = N >= 0 ? 1f : -1f;
                        Arrow(g, Color.Green, new PointF(nx, ny), new PointF(nx + dx * 34 * sn, ny + dy * 34 * sn));
                        g.DrawString("N=" + (N * UF).ToString("0.00"), f, Brushes.Green, nx + px * 6, ny + py * 6);
                        float s1 = len * 0.7f;
                        float vx = cx + dx * s1, vy = cy + dy * s1;
                        float sv = V >= 0 ? 1f : -1f;
                        Arrow(g, Color.Purple, new PointF(vx + px * (hw + 10) * -sv, vy + py * (hw + 10) * -sv), new PointF(vx + px * (hw + 38) * sv, vy + py * (hw + 38) * sv));
                        g.DrawString("V=" + (V * UF).ToString("0.00"), f, Brushes.Purple, vx + px * (hw + 40) * sv, vy + py * (hw + 40) * sv);
                    }
                }
                g.DrawString("N" + id, f, Brushes.Black, cx + 9, cy + 9);
                g.DrawString("Loads in " + US + " (governing LRFD combo per member end)", f, Brushes.Gray, 6, size.Height - 16);
            }
        }

        private void ExportPdf()
        {
            if (selNodes.Count == 0) { MessageBox.Show("Select a node first.", "PDF", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            using (var sfd = new SaveFileDialog { Filter = "PDF (*.pdf)|*.pdf", FileName = "Connection_Node" + selNodes.Min() + ".pdf" })
            {
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var size = new Size(1400, 1000);
                    var doc = new iTextSharp.text.Document(iTextSharp.text.PageSize.A4, 40, 40, 40, 40);
                    float zs = dZoom; var ps0 = dPan; dZoom = 1f; dPan = PointF.Empty;
                    try
                    {
                        using (var fs = new System.IO.FileStream(sfd.FileName, System.IO.FileMode.Create))
                        {
                            iTextSharp.text.pdf.PdfWriter.GetInstance(doc, fs);
                            doc.Open();
                            var title = iTextSharp.text.FontFactory.GetFont(iTextSharp.text.FontFactory.HELVETICA_BOLD, 14);
                            var mono = iTextSharp.text.FontFactory.GetFont(iTextSharp.text.FontFactory.COURIER, 7);
                            bool first = true;
                            foreach (int nid in selNodes.OrderBy(i => i).ToList())
                            {
                                pdfNode = nid;
                                UpdateReport();
                                if (!first) doc.NewPage();
                                first = false;
                                using (var bmp = new Bitmap(size.Width, size.Height))
                                {
                                    bmp.SetResolution(150f, 150f);
                                    using (var gr = Graphics.FromImage(bmp)) DrawDetail(gr, size);
                                    doc.Add(new iTextSharp.text.Paragraph("Connection Details - Node " + nid, title));
                                    doc.Add(new iTextSharp.text.Paragraph(" "));
                                    var img = iTextSharp.text.Image.GetInstance(bmp, System.Drawing.Imaging.ImageFormat.Png);
                                    img.ScaleToFit(doc.PageSize.Width - 80f, 330f);
                                    img.Alignment = iTextSharp.text.Element.ALIGN_CENTER;
                                    doc.Add(img);
                                }
                                doc.Add(new iTextSharp.text.Paragraph(" "));
                                foreach (var rline in report.Text.Replace("\r\n", "\n").Split('\n'))
                                {
                                    bool dc = rline.Contains("D/C = ");
                                    var fnt = dc
                                        ? iTextSharp.text.FontFactory.GetFont(iTextSharp.text.FontFactory.COURIER_BOLD, 10.5f, rline.Contains("NOT OK") ? new iTextSharp.text.BaseColor(220, 0, 0) : new iTextSharp.text.BaseColor(0, 130, 0))
                                        : mono;
                                    doc.Add(new iTextSharp.text.Paragraph(rline.Length == 0 ? " " : rline, fnt));
                                }
                            }
                            doc.Close();
                        }
                    }
                    finally { pdfNode = -1; dZoom = zs; dPan = ps0; UpdateReport(); }
                    System.Diagnostics.Process.Start(sfd.FileName);
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, "PDF", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private sealed class DxfOut
        {
            private readonly StringBuilder sb = new StringBuilder();
            private static string F(double v) { return v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture); }
            public DxfOut() { sb.Append("0\nSECTION\n2\nENTITIES\n"); }
            public void Line(double x1, double y1, double x2, double y2, int col)
            { sb.Append("0\nLINE\n8\n0\n62\n" + col + "\n10\n" + F(x1) + "\n20\n" + F(y1) + "\n30\n0\n11\n" + F(x2) + "\n21\n" + F(y2) + "\n31\n0\n"); }
            public void Circle(double x, double y, double r, int col)
            { sb.Append("0\nCIRCLE\n8\n0\n62\n" + col + "\n10\n" + F(x) + "\n20\n" + F(y) + "\n30\n0\n40\n" + F(r) + "\n"); }
            public void Text(double x, double y, double h, string s, int col)
            {
                var a = new string((s ?? "").Select(c => c >= 32 && c < 127 ? c : '?').ToArray());
                sb.Append("0\nTEXT\n8\n0\n62\n" + col + "\n10\n" + F(x) + "\n20\n" + F(y) + "\n30\n0\n40\n" + F(h) + "\n1\n" + a + "\n");
            }
            public void TextRot(double x, double y, double h, string s, int col, double ang)
            {
                var a = new string((s ?? "").Select(c => c >= 32 && c < 127 ? c : '?').ToArray());
                sb.Append("0\nTEXT\n8\n0\n62\n" + col + "\n10\n" + F(x) + "\n20\n" + F(y) + "\n30\n0\n40\n" + F(h) + "\n1\n" + a + "\n50\n" + F(ang) + "\n");
            }
            public void Arrow(double x1, double y1, double x2, double y2, int col)
            {
                Line(x1, y1, x2, y2, col);
                double L = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
                if (L < 1e-6) return;
                double ux = (x2 - x1) / L, uy = (y2 - y1) / L, hl = Math.Min(L * 0.35, 14), hh = hl * 0.4;
                Line(x2, y2, x2 - ux * hl - uy * hh, y2 - uy * hl + ux * hh, col);
                Line(x2, y2, x2 - ux * hl + uy * hh, y2 - uy * hl - ux * hh, col);
            }
            public void Save(string path) { sb.Append("0\nENDSEC\n0\nEOF\n"); System.IO.File.WriteAllText(path, sb.ToString(), Encoding.ASCII); }
        }

        private double DxfLenMm(int id)
        {
            var at = lines.Where(l => (l.A == id || l.B == id) && nodes.ContainsKey(l.A) && nodes.ContainsKey(l.B)).ToList();
            float wmax = at.Count == 0 ? 0f : at.Max(l => MemberWidth(l));
            return Math.Max(250f, 2.5f * wmax);
        }

        private void DrawDetailDxf(DxfOut d, int id, double ox, double oy)
        {
            string type; connections.TryGetValue(id, out type);
            var at = lines.Where(l => (l.A == id || l.B == id) && nodes.ContainsKey(l.A) && nodes.ContainsKey(l.B)).ToList();
            double len = DxfLenMm(id);
            Line t1 = null, t2 = null;
            for (int i = 0; i < at.Count && t1 == null; i++)
                for (int j = i + 1; j < at.Count; j++)
                    if (Math.Abs(AngleBetween(DirDeg(id, at[i]), DirDeg(id, at[j])) - 180) < 1.0) { t1 = at[i]; t2 = at[j]; break; }
            var cdef = type == null ? null : ConnectionLibrary.FindConnection(type);
            var pattern = cdef == null ? new List<PointF>() : cdef.GetPattern();
            var fdef = cdef == null ? null : ConnectionLibrary.FindFastener(cdef.FastenerName);
            double fr = fdef == null ? 3.5 : fdef.D / 2.0;
            double top = len + 60;
            {
                double bx0 = 0, bx1 = 0, by0 = 0, by1 = 0;
                foreach (var m in at)
                {
                    double am = DirDeg(id, m) * Math.PI / 180.0;
                    double mdx = Math.Cos(am), mdy = -Math.Sin(am), mhw = Math.Max(2.0, MemberWidth(m)) / 2.0 + 14.0;
                    double ex = mdx * len, ey = mdy * len;
                    bx0 = Math.Min(bx0, Math.Min(ex - mhw, -mhw)); bx1 = Math.Max(bx1, Math.Max(ex + mhw, mhw));
                    by0 = Math.Min(by0, Math.Min(ey - mhw, -mhw)); by1 = Math.Max(by1, Math.Max(ey + mhw, mhw));
                }
                ox -= (bx0 + bx1) / 2.0; oy += (by0 + by1) / 2.0;
            }
            d.Text(ox - len, oy + top, 12, "Node " + id + "   Type: " + (type ?? "(none)"), 7);
            foreach (var l in at)
            {
                double a = DirDeg(id, l) * Math.PI / 180.0;
                double dx = Math.Cos(a), dy = -Math.Sin(a), px = -dy, py = dx;
                bool ok; string face = Face(l, out ok);
                int col = !ok ? 8 : (face == "Web" ? 5 : 30);
                double hw = Math.Max(2.0, MemberWidth(l)) / 2.0;
                Func<double, double, double[]> P = (sx, sy) => new[] { ox + sx, oy - sy };
                var c1 = P(px * hw, py * hw); var c2 = P(dx * len + px * hw, dy * len + py * hw);
                var c3 = P(dx * len - px * hw, dy * len - py * hw); var c4 = P(-px * hw, -py * hw);
                d.Line(c1[0], c1[1], c2[0], c2[1], col); d.Line(c2[0], c2[1], c3[0], c3[1], col);
                d.Line(c3[0], c3[1], c4[0], c4[1], col); d.Line(c4[0], c4[1], c1[0], c1[1], col);
                double co = CentroidOffset(l, face) * (l.A == id ? 1.0 : -1.0);
                var r1 = P(px * co, py * co); var r2 = P(dx * len + px * co, dy * len + py * co);
                d.Line(r1[0], r1[1], r2[0], r2[1], 1);
                var lb = P(dx * (len + 4), dy * (len + 4));
                d.Text(lb[0], lb[1], 8, "L" + l.Id + " (" + face + ")", 7);
                if (!string.IsNullOrEmpty(l.SectionName))
                {
                    double ux = dx, uy = -dy;
                    if (ux < 0) { ux = -ux; uy = -uy; }
                    double angD = Math.Atan2(uy, ux) * 180.0 / Math.PI, th = 8.0, tw = l.SectionName.Length * th * 0.6;
                    double upx = -uy, upy = ux, nx = -px, ny = py;
                    double bo = (upx * nx + upy * ny) > 0 ? hw + 4 : hw + 4 + th;
                    var cm = P(dx * len * 0.55 - px * bo, dy * len * 0.55 - py * bo);
                    d.TextRot(cm[0] - ux * tw / 2, cm[1] - uy * tw / 2, th, l.SectionName, 2, angD);
                }
                bool isJoint = (t1 != null && at.Count == 2) ? l == t1 : (t1 == null || (l != t1 && l != t2));
                if (isJoint)
                    foreach (var q in pattern)
                    {
                        var c = P(dx * q.X + px * q.Y, dy * q.X + py * q.Y);
                        d.Circle(c[0], c[1], fr, 7);
                    }
                double N, V;
                if (EndLoad(l, id, out N, out V))
                {
                    double al = Math.Max(40.0, len * 0.2);
                    double s0 = len * 0.35, off = hw + 14, sn = N >= 0 ? 1 : -1;
                    var n1 = P(dx * s0 + px * off, dy * s0 + py * off); var n2 = P(dx * (s0 + al * sn) + px * off, dy * (s0 + al * sn) + py * off);
                    d.Arrow(n1[0], n1[1], n2[0], n2[1], 3);
                    d.Text(n1[0], n1[1] + 4, 7, "N=" + (N * UF).ToString("0.00"), 3);
                    double s1 = len * 0.7, sv = V >= 0 ? 1 : -1;
                    var v1 = P(dx * s1 + px * (hw + 10) * -sv, dy * s1 + py * (hw + 10) * -sv); var v2 = P(dx * s1 + px * (hw + 10 + al) * sv, dy * s1 + py * (hw + 10 + al) * sv);
                    d.Arrow(v1[0], v1[1], v2[0], v2[1], 6);
                    d.Text(v2[0], v2[1] + 4, 7, "V=" + (V * UF).ToString("0.00"), 6);
                }
            }
            d.Text(ox + 9, oy - 9, 7, "N" + id, 7);
        }

        private void ExportDxf()
        {
            if (selNodes.Count == 0) { MessageBox.Show("Select a node first.", "DXF", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            using (var sfd = new SaveFileDialog { Filter = "AutoCAD DXF (*.dxf)|*.dxf", FileName = "Connections.dxf" })
            {
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var d = new DxfOut();
                    var ids = selNodes.OrderBy(i => i).ToList();
                    double pitch = ids.Max(i => DxfLenMm(i)) * 2 + 300;
                    int k = 0;
                    try
                    {
                        foreach (int nid in ids)
                        {
                            double ox = k * pitch, oy = 0, len = DxfLenMm(nid);
                            DrawDetailDxf(d, nid, ox, oy);
                            pdfNode = nid; UpdateReport();
                            var rl = report.Text.Replace("\r\n", "\n").Split('\n');
                            double yy = oy - len - 60;
                            for (int r = 0; r < rl.Length; r++)
                            {
                                bool dc = rl[r].Contains("D/C = ");
                                if (dc)
                                {
                                    int col = rl[r].Contains("NOT OK") ? 1 : 3;
                                    d.Text(ox - len, yy, 9, rl[r], col);
                                    d.Text(ox - len + 0.4, yy, 9, rl[r], col);
                                    d.Text(ox - len, yy + 0.4, 9, rl[r], col);
                                    yy -= 13.5;
                                }
                                else { d.Text(ox - len, yy, 6, rl[r], 7); yy -= 9; }
                            }
                            k++;
                        }
                    }
                    finally { pdfNode = -1; UpdateReport(); }
                    d.Save(sfd.FileName);
                    MessageBox.Show("Saved: " + sfd.FileName, "DXF", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, "DXF", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private Form detailsWin;

        private void OpenDetails()
        {
            if (detailsWin == null || detailsWin.IsDisposed)
            {
                detailsWin = new Form { Text = "Connection Details", Size = new Size(560, 720), StartPosition = FormStartPosition.Manual, ShowInTaskbar = true };
                detailsWin.Location = new Point(Math.Max(0, Left + Width - 580), Top + 40);
                if (report.IsDisposed)
                    report = new RichTextBox { ReadOnly = true, ScrollBars = RichTextBoxScrollBars.Vertical, WordWrap = false, DetectUrls = false, Font = new Font("Consolas", 9f), BackColor = Color.White };
                report.Dock = DockStyle.Fill;
                detailsWin.Controls.Add(report);
                detailPic = new DetailBox { Dock = DockStyle.Bottom, Height = 340, BackColor = Color.White };
                var pic = detailPic;
                pic.Paint += (s, e) => DrawDetail(e.Graphics, pic.ClientSize);
                pic.Resize += (s, e) => pic.Invalidate();
                pic.MouseEnter += (s, e) => pic.Focus();
                pic.MouseWheel += (s, e) =>
                {
                    float z1 = dZoom, z2 = Math.Max(0.1f, Math.Min(50f, z1 * (e.Delta > 0 ? 1.25f : 0.8f)));
                    float mx = e.X - pic.Width / 2f, my = e.Y - pic.Height / 2f;
                    dPan = new PointF(mx - (mx - dPan.X) * z2 / z1, my - (my - dPan.Y) * z2 / z1);
                    dZoom = z2; pic.Invalidate();
                };
                pic.MouseDown += (s, e) => { if (e.Button != MouseButtons.None) { dDrag = true; dLast = e.Location; } };
                pic.MouseMove += (s, e) =>
                {
                    if (!dDrag) return;
                    dPan = new PointF(dPan.X + e.X - dLast.X, dPan.Y + e.Y - dLast.Y);
                    dLast = e.Location; pic.Invalidate();
                };
                pic.MouseUp += (s, e) => dDrag = false;
                pic.MouseDoubleClick += (s, e) => { dZoom = 1f; dPan = PointF.Empty; pic.Invalidate(); };
                detailsWin.Controls.Add(pic);
                cbDetailNode = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, FormattingEnabled = true };
                cbDetailNode.Format += (s, e) => e.Value = "Node " + e.ListItem;
                cbDetailNode.SelectedIndexChanged += (s, e) =>
                {
                    if (syncingCombo || cbDetailNode.SelectedItem == null) return;
                    detailNode = (int)cbDetailNode.SelectedItem;
                    UpdateReport();
                };
                detailsWin.Controls.Add(cbDetailNode);
                var exportBar = new Panel { Dock = DockStyle.Top, Height = 32 };
                var btnExport = new Button { Text = "Export", Location = new Point(4, 3), Size = new Size(80, 25) };
                var exportMenu = new ContextMenuStrip();
                exportMenu.Items.Add("1 - Print to A4 PDF", null, (s, e) => ExportPdf());
                exportMenu.Items.Add("2 - Export all selected nodes to DXF (side by side)", null, (s, e) => ExportDxf());
                btnExport.Click += (s, e) => exportMenu.Show(btnExport, new Point(0, btnExport.Height));
                exportBar.Controls.Add(btnExport);
                detailsWin.Controls.Add(exportBar);
            }
            UpdateReport();
            if (!detailsWin.Visible) detailsWin.Show(this);
            detailsWin.WindowState = FormWindowState.Normal;
            detailsWin.Activate();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (detailsWin != null && !detailsWin.IsDisposed) detailsWin.Close();
            base.OnFormClosed(e);
        }

        private void DrawFasteners(Graphics g, int nodeId, string cname, PointF p)
        {
            var cdef = ConnectionLibrary.FindConnection(cname); if (cdef == null) return;
            var fd = ConnectionLibrary.FindFastener(cdef.FastenerName); if (fd == null) return;
            var at = lines.Where(l => (l.A == nodeId || l.B == nodeId) && nodes.ContainsKey(l.A) && nodes.ContainsKey(l.B)).ToList();
            if (at.Count == 0) return;
            Line t1 = null, t2 = null;
            for (int i = 0; i < at.Count && t1 == null; i++)
                for (int j = i + 1; j < at.Count; j++)
                    if (Math.Abs(AngleBetween(DirDeg(nodeId, at[i]), DirDeg(nodeId, at[j])) - 180) < 1.0) { t1 = at[i]; t2 = at[j]; break; }
            var joint = at.Where(l => (t1 != null && at.Count == 2) ? l == t1 : (t1 == null || (l != t1 && l != t2))).ToList();
            double mm = FemSolver.IsImperial ? 304.8 : 1000.0;
            float rad = Math.Max(3f, (float)(fd.D / 2.0 / mm * zoom));
            var br = fd.Kind == FastenerKind.Bolt ? Brushes.Orange : Brushes.LimeGreen;
            foreach (var ln in joint)
            {
                var o = W2P(nodes[ln.A == nodeId ? ln.B : ln.A]);
                float dx = o.X - p.X, dy = o.Y - p.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-3f) continue;
                float ux = dx / len, uy = dy / len, nx = -uy, ny = ux;
                foreach (var q in cdef.GetPattern())
                {
                    float s = (float)(q.X / mm * zoom), t = (float)(q.Y / mm * zoom);
                    float cx = p.X + ux * s + nx * t, cy = p.Y + uy * s + ny * t;
                    g.FillEllipse(br, cx - rad, cy - rad, rad * 2, rad * 2);
                    g.DrawEllipse(Pens.Black, cx - rad, cy - rad, rad * 2, rad * 2);
                }
            }
        }

        private void UpdateStatusText()
        {
            status.Text = "  Nodes: " + (selNodes.Count == 0 ? "-" : string.Join(",", selNodes.OrderBy(i => i)))
                + "   Lines: " + (selLines.Count == 0 ? "-" : string.Join(",", selLines.OrderBy(i => i)))
                + "   |  Wheel: zoom, Left: select (Ctrl: add, drag: box), Right/Middle drag: pan, F / middle double-click: fit, Esc: clear";
        }

        private PointF W2P(PointF w) { return new PointF(pan.X + w.X * zoom, pan.Y - w.Y * zoom); }

        private void Fit()
        {
            fitted = true;
            if (nodes.Count == 0) return;
            float minX = nodes.Values.Min(p => p.X), maxX = nodes.Values.Max(p => p.X);
            float minY = nodes.Values.Min(p => p.Y), maxY = nodes.Values.Max(p => p.Y);
            float bw = Math.Max(1e-6f, maxX - minX), bh = Math.Max(1e-6f, maxY - minY), m = 60f;
            zoom = Math.Max(1e-6f, Math.Min((canvas.Width - 2 * m) / bw, (canvas.Height - 2 * m) / bh));
            pan = new PointF(canvas.Width / 2f - (minX + maxX) / 2f * zoom, canvas.Height / 2f + (minY + maxY) / 2f * zoom);
        }

        private double WidthModel(Line ln)
        {
            if (string.IsNullOrEmpty(ln.SectionName) || !profiles.TryGetValue(ln.SectionName, out var p)) return 0;
            double r = ln.Orientation * Math.PI / 180.0;
            double wmm = ExtentAcross(p, ln.Orientation);
            return wmm / (FemSolver.IsImperial ? 304.8 : 1000.0);
        }

        private PointF[] Band(Line ln, float minPx)
        {
            var a = W2P(nodes[ln.A]); var b = W2P(nodes[ln.B]);
            float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-3f) return null;
            float w = Math.Max(minPx, (float)WidthModel(ln) * zoom);
            float nx = -dy / len * w / 2f, ny = dx / len * w / 2f;
            return new[] { new PointF(a.X + nx, a.Y + ny), new PointF(b.X + nx, b.Y + ny), new PointF(b.X - nx, b.Y - ny), new PointF(a.X - nx, a.Y - ny) };
        }

        private void DrawSectionLines(Graphics g, Line ln, Color c)
        {
            if (string.IsNullOrEmpty(ln.SectionName) || !profiles.TryGetValue(ln.SectionName, out var p)) return;
            try
            {
                var gen = new FreeBodySolver.Sections.SectionGenerator();
                if (p.ShapeType == "Lipped C Shape") gen.GenerateLippedC(p.A, p.B, p.C, p.t, p.R, 2, 4, 4, 3, false, 0f);
                else gen.GenerateUShape(p.A, p.B, p.t, p.R, 4, 4, 3, false, 0f);
                var halves = new List<List<PointF>> { gen.Nodes.ToList() };
                var all = halves.SelectMany(h => h).ToList();
                if (all.Count == 0) return;
                double cx = (all.Min(q => q.X) + all.Max(q => q.X)) / 2.0, cy = (all.Min(q => q.Y) + all.Max(q => q.Y)) / 2.0;
                double o = ln.Orientation * Math.PI / 180.0;
                double unit = FemSolver.IsImperial ? 304.8 : 1000.0;
                var a = W2P(nodes[ln.A]); var b = W2P(nodes[ln.B]);
                float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-3f) return;
                float nx = -dy / len, ny = dx / len;
                using (var pen = new Pen(c, 1f) { DashStyle = DashStyle.Dash })
                    foreach (var h in halves)
                    {
                        var s = h.Select(q => (q.X - cx) * Math.Sin(o) + (q.Y - cy) * Math.Cos(o)).ToList();
                        foreach (double v in new[] { s.Min(), s.Max() })
                        {
                            float k = (float)(v / unit * zoom);
                            g.DrawLine(pen, a.X + nx * k, a.Y + ny * k, b.X + nx * k, b.Y + ny * k);
                        }
                    }
            }
            catch { }
        }

        private static float DistSeg(PointF p, PointF a, PointF b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            float t = l2 < 1e-9f ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            float qx = a.X + t * dx - p.X, qy = a.Y + t * dy - p.Y;
            return (float)Math.Sqrt(qx * qx + qy * qy);
        }

        private void ClickSelect(Point m, bool ctrl)
        {
            int nid = -1; float bd = NodeRadius + 4;
            foreach (var kv in nodes)
            {
                var p = W2P(kv.Value);
                float d = (float)Math.Sqrt((p.X - m.X) * (p.X - m.X) + (p.Y - m.Y) * (p.Y - m.Y));
                if (d <= bd) { bd = d; nid = kv.Key; }
            }
            int lid = -1;
            if (nid < 0)
            {
                float best = float.MaxValue;
                foreach (var ln in lines)
                {
                    if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                    var a = W2P(nodes[ln.A]); var b = W2P(nodes[ln.B]);
                    float d = DistSeg(m, a, b);
                    float tol = Math.Max(5f, (float)WidthModel(ln) * zoom / 2f);
                    if (d <= tol && d < best) { best = d; lid = ln.Id; }
                }
            }
            if (!ctrl) { selNodes.Clear(); selLines.Clear(); }
            if (nid >= 0) { if (!selNodes.Remove(nid)) selNodes.Add(nid); }
            else if (lid >= 0) { if (!selLines.Remove(lid)) selLines.Add(lid); }
        }

        private void BoxSelect(Rectangle r, bool ctrl)
        {
            if (!ctrl) { selNodes.Clear(); selLines.Clear(); }
            foreach (var kv in nodes) if (r.Contains(Point.Round(W2P(kv.Value)))) selNodes.Add(kv.Key);
            foreach (var ln in lines)
            {
                if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                if (r.Contains(Point.Round(W2P(nodes[ln.A]))) && r.Contains(Point.Round(W2P(nodes[ln.B])))) selLines.Add(ln.Id);
            }
        }

        private void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (nodes.Count == 0) return;
            if (!fitted) Fit();

            foreach (var ln in lines)
            {
                if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                bool sel = selLines.Contains(ln.Id);
                var poly = Band(ln, 4f);
                if (poly == null) continue;
                using (var fill = new SolidBrush(sel ? Color.FromArgb(170, Color.Red) : Color.FromArgb(150, Color.Gray)))
                using (var edge = new Pen(sel ? Color.Red : Color.Black, sel ? 2f : 1.5f))
                {
                    g.FillPolygon(fill, poly);
                    g.DrawPolygon(edge, poly);
                }
                DrawSectionLines(g, ln, sel ? Color.DarkRed : Color.DimGray);
                using (var pen = new Pen(sel ? Color.Red : Color.Black, sel ? 4f : 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(pen, W2P(nodes[ln.A]), W2P(nodes[ln.B]));
            }

            foreach (var kv in nodes)
            {
                var p = W2P(kv.Value);
                bool sel = selNodes.Contains(kv.Key);
                if (supports != null && supports.TryGetValue(kv.Key, out var st) && (st.Tx || st.Ty || st.Rz || st.Tz || st.Rx || st.Ry))
                {
                    float apexY = p.Y + NodeRadius + 2f, triH = 12f, hb = 10f;
                    var pts = new[] { new PointF(p.X, apexY), new PointF(p.X + hb, apexY + triH), new PointF(p.X - hb, apexY + triH) };
                    g.FillPolygon(Brushes.Gray, pts);
                    g.DrawPolygon(Pens.Black, pts);
                    if (st.Tx && st.Ty && st.Rz) g.DrawLine(new Pen(Color.Black, 4f), p.X - hb - 4f, apexY + triH + 2f, p.X + hb + 4f, apexY + triH + 2f);
                }
                Color nc = Color.Gray;
                if (supports != null && supports.TryGetValue(kv.Key, out var s2) && (s2.Tz || s2.Rx || s2.Ry)) nc = Color.LimeGreen;
                if (sel) nc = Color.Yellow;
                using (var br = new SolidBrush(nc)) g.FillEllipse(br, p.X - NodeRadius, p.Y - NodeRadius, NodeRadius * 2, NodeRadius * 2);
                using (var pen = new Pen(sel ? Color.Red : Color.DarkBlue, sel ? 2f : 1f)) g.DrawEllipse(pen, p.X - NodeRadius, p.Y - NodeRadius, NodeRadius * 2, NodeRadius * 2);
                var sz = g.MeasureString(kv.Key.ToString(), Font);
                g.DrawString(kv.Key.ToString(), Font, Brushes.Black, p.X - sz.Width / 2, p.Y - sz.Height / 2 - NodeRadius - 4);
            }

            using (var bf = new Font(Font, FontStyle.Bold))
                foreach (var kv in connections)
                {
                    if (!nodes.ContainsKey(kv.Key)) continue;
                    var p = W2P(kv.Value == null ? nodes[kv.Key] : nodes[kv.Key]);
                    g.DrawEllipse(new Pen(Color.DarkGreen, 2f), p.X - NodeRadius - 4, p.Y - NodeRadius - 4, (NodeRadius + 4) * 2, (NodeRadius + 4) * 2);
                    g.DrawString(kv.Value, bf, Brushes.DarkGreen, p.X + NodeRadius + 6, p.Y + 2);
                    DrawFasteners(g, kv.Key, kv.Value, p);
                }
            if (boxing && box.Width > 0)
            {
                using (var br = new SolidBrush(Color.FromArgb(40, Color.DodgerBlue))) g.FillRectangle(br, box);
                g.DrawRectangle(Pens.DodgerBlue, box);
            }
        }
    }
}

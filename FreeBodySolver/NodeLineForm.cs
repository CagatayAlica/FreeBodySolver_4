using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Models;
using FreeBodySolver.Solver;
using FreeBodySolver.Solver.Core;
using FreeBodySolver.UI;
using FreeBodySolver.Core;
using FreeBodySolver.Sections;
using FreeBodySolver.IO;

namespace FreeBodySolver
{
    public partial class NodeLineForm : Form
    {
        private string NodeLoadUnit = "kN";
        private string LineLoadUnit = "kN/m";


        private bool isAnalyzed = false;
        private string currentFilePath = null;

        private Dictionary<int, List<LoadEntry>> nodeLoads = new Dictionary<int, List<LoadEntry>>();
        private Dictionary<int, List<LoadEntry>> lineLoads = new Dictionary<int, List<LoadEntry>>();
        private HashSet<int> selectedNodeIds = new HashSet<int>();
        private HashSet<int> selectedLineIds = new HashSet<int>();
        private bool isSyncing = false;
        private bool isBoxSelecting = false;
        private Point boxStartPoint;
        private Point boxCurrentPoint;
        private const float NodeRadius = 6f;
        private Dictionary<int, PointF> nodes = new Dictionary<int, PointF>();
        private List<Line> lines = new List<Line>();
        private int nextLineId = 1;
        private Dictionary<int, SupportCondition> supports = new Dictionary<int, SupportCondition>();
        private ContextMenuStrip lineContextMenu;
        private ContextMenuStrip nodeContextMenu;
        private bool addLineMode = false;
        private int addLineFirstNode = -1;

        private float zoom = 1f;
        private PointF pan = new PointF(0, 0);
        private bool isPanning = false;
        private Point lastPanPoint;

        private Stack<ModelSnapshot> undoStack = new Stack<ModelSnapshot>();
        private Stack<ModelSnapshot> redoStack = new Stack<ModelSnapshot>();

		private readonly List<string> browsedDbFiles = new List<string>();
		private const string BrowseItem = "Browse...";
		private bool isLoadingPreferences = false;

		public NodeLineForm()
		{
			InitializeComponent();
			BuildMenu();


			cmbUnitSystem.SelectedIndexChanged -= CmbUnitSystem_SelectedIndexChanged;
			cmbUnitSystem.SelectedIndex = 0;
			cmbUnitSystem.SelectedIndexChanged += CmbUnitSystem_SelectedIndexChanged;

			SetAnalyzedState(false);

			FillSectionDb(null);
			var lastDb = ReadLastSectionDb();
			if (lastDb != null && File.Exists(lastDb))
			{
				if (!browsedDbFiles.Contains(lastDb, StringComparer.OrdinalIgnoreCase) && !cmbSectionDb.Items.Contains(lastDb)) browsedDbFiles.Add(lastDb);
				SectionDatabase.RegisterExternalFile(lastDb);
				FillSectionDb(lastDb);
			}
			if (cmbSectionDb.SelectedIndex < 0 && cmbSectionDb.Items.Count > 1) cmbSectionDb.SelectedIndex = 0;

			isLoadingPreferences = true;
			LoadPreferences();
			isLoadingPreferences = false;

			canvas.Paint += CanvasNodeOnLine_Paint;
			foreach (var tb in new[] { txtNodeX, txtNodeY })
			{
				tb.Enter += (s, e) => { var t = (TextBox)s; t.Text = StripLengthUnit(t.Text); t.SelectAll(); };
				tb.Leave += (s, e) => AppendLengthUnit((TextBox)s);
			}
			AppendLengthUnit(txtNodeX); AppendLengthUnit(txtNodeY);
			canvas.Focus();
		}

		private static string StripLengthUnit(string s)
		{
			s = (s ?? "").Trim();
			while (s.Length > 0 && char.IsLetter(s[s.Length - 1])) s = s.Substring(0, s.Length - 1);
			return s.Trim();
		}

		private void AppendLengthUnit(TextBox tb)
		{
			string v = StripLengthUnit(tb.Text);
			tb.Text = (v.Length == 0 ? "" : v) + (FemSolver.IsImperial ? " ft" : " m");
		}

		private void FillSectionDb(string select)
		{
			var current = select ?? (cmbSectionDb.SelectedItem as string);
			cmbSectionDb.Items.Clear();
			var all = SectionDatabase.GetDatabaseFiles();
			foreach (var b in browsedDbFiles) if (!all.Contains(b, StringComparer.OrdinalIgnoreCase)) all.Add(b);
			foreach (var f in all) cmbSectionDb.Items.Add(f);
			cmbSectionDb.Items.Add(BrowseItem);
			if (current != null && current != BrowseItem && cmbSectionDb.Items.Contains(current)) cmbSectionDb.SelectedItem = current;
		}

		private void CmbSectionDb_DropDown(object sender, EventArgs e) { FillSectionDb(null); }

		private void CmbSectionDb_Format(object sender, ListControlConvertEventArgs e)
		{
			var f = e.ListItem as string;
			if (f != null && f != BrowseItem) e.Value = System.IO.Path.GetFileName(f);
		}

		private static string LastDbFile { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SectionCreator", "last_section_db.txt"); } }
		private static string ReadLastSectionDb() { try { return File.Exists(LastDbFile) ? File.ReadAllText(LastDbFile).Trim() : null; } catch { return null; } }
		private static void WriteLastSectionDb(string path) { try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LastDbFile)); File.WriteAllText(LastDbFile, path ?? ""); } catch { } }

		private void CmbSectionDb_SelectionChangeCommitted(object sender, EventArgs e)
		{
			if (cmbSectionDb.SelectedItem is string chosen && chosen != BrowseItem) WriteLastSectionDb(chosen);
			if (!(cmbSectionDb.SelectedItem is string sel) || sel != BrowseItem) return;
			using (var dlg = new OpenFileDialog { Filter = "Kesit kütüphanesi (*.arksec;*.json)|*.arksec;*.json", InitialDirectory = SectionDatabase.SectionCreatorFolder })
			{
				if (dlg.ShowDialog(this) == DialogResult.OK)
				{
					if (!browsedDbFiles.Contains(dlg.FileName, StringComparer.OrdinalIgnoreCase)) browsedDbFiles.Add(dlg.FileName);
					SectionDatabase.RegisterExternalFile(dlg.FileName);
					FillSectionDb(dlg.FileName);
					WriteLastSectionDb(dlg.FileName);
				}
				else FillSectionDb(null);
			}
		}

		private void ChkDisplayOption_CheckedChanged(object sender, EventArgs e)
		{
			if (isLoadingPreferences) return;
			SavePreferences();
			canvas.Invalidate();
		}

		private void BtnClear_Click(object sender, EventArgs e) { selectedNodeIds.Clear(); selectedLineIds.Clear(); SyncListSelections(); canvas.Invalidate(); }
		private void BtnUndo_Click(object sender, EventArgs e) { if (undoStack.Count > 0) { redoStack.Push(CreateSnapshot()); RestoreSnapshot(undoStack.Pop()); } }
		private void BtnRedo_Click(object sender, EventArgs e) { if (redoStack.Count > 0) { undoStack.Push(CreateSnapshot()); RestoreSnapshot(redoStack.Pop()); } }
		private void BtnSection_Click(object sender, EventArgs e) { if (cmbSectionDb.SelectedItem is string curDb && curDb != BrowseItem) WriteLastSectionDb(curDb); using (var frm = new SectionCreator.MainForm()) { frm.ShowDialog(this); } InvalidateProfileCache(); canvas.Invalidate(); }

						private void WarnMissingMaterials()
						{
							var db = cmbSectionDb.SelectedItem as string;
							if (string.IsNullOrEmpty(db) || db == BrowseItem) return;
							try
							{
								var known = new HashSet<string>(FreeBodySolver.Core.MaterialDatabase.LoadMaterials().Select(m => m.Name), StringComparer.OrdinalIgnoreCase);
								var missing = FreeBodySolver.Core.SectionDatabase.LoadProfilesFromFile(db).Select(p => p.MaterialName).Where(n => !string.IsNullOrEmpty(n) && !known.Contains(n)).Distinct().ToList();
								if (missing.Count == 0) return;
								MessageBox.Show(this, "Seçili kesit kütüphanesindeki şu malzemeler malzeme kütüphanesinde tanımlı değil:\n\n" + string.Join("\n", missing) + "\n\nAISI kontrolü 'Malzeme atanmamış / bulunamadı' verir. Lütfen bu malzemeleri malzeme kütüphanesine ekleyin veya doğru malzeme kütüphanesini kullanın.", "Eksik Malzeme", MessageBoxButtons.OK, MessageBoxIcon.Warning);
							}
							catch (Exception) { }
						}
						private void BtnAssignMaterial_Click(object sender, EventArgs e) { using (var frm = new MaterialDefinitions.materialDefinitions()) { frm.ShowDialog(this); } }
						private void Canvas_MouseEnter(object sender, EventArgs e) { canvas.Focus(); }
		private void NodeLineForm_Resize(object sender, EventArgs e) { if (canvas != null) canvas.Invalidate(); }

        private ModelSnapshot CreateSnapshot()
        {
            return new ModelSnapshot
            {
                Nodes = this.nodes.ToDictionary(k => k.Key, v => new PointF(v.Value.X, v.Value.Y)),
                Lines = this.lines.Select(l => new Line(l.Id, l.A, l.B, l.SectionName, l.Orientation, l.SpringMA, l.SpringMB, l.Lf_crl_P, l.Lf_crd_P, l.Lf_crl_My, l.Lf_crd_My, l.Ly, l.Lz, l.Lt, l.Ky, l.Kz, l.Kt, l.MaterialName) { Lf_crl_Mz = l.Lf_crl_Mz, Lf_crd_Mz = l.Lf_crd_Mz, LtBot = l.LtBot, KtBot = l.KtBot }).ToList(),
                Supports = this.supports.ToDictionary(k => k.Key, v => new SupportCondition(v.Value.Tx, v.Value.Ty, v.Value.Rz, v.Value.Tz, v.Value.Rx, v.Value.Ry)),
                NodeLoads = this.nodeLoads.ToDictionary(k => k.Key, v => v.Value.Select(ld => new LoadEntry(ld.Value, ld.Group, ld.Dir, ld.AddToMass)).ToList()),
                LineLoads = this.lineLoads.ToDictionary(k => k.Key, v => v.Value.Select(ld => new LoadEntry(ld.Value, ld.Group, ld.Dir, ld.AddToMass)).ToList()),
                NextLineId = this.nextLineId,
                IsImperial = FemSolver.IsImperial,
                Dims = this.manualDims.Select(d => new DimSnapshot { A = d.A, B = d.B, Kind = (int)d.Kind, X = d.Offset.X, Y = d.Offset.Y }).ToList(),
                DeflGroups = this.deflectionGroups.Select(dg => dg.Clone()).ToList()
            };
        }

        private void SaveState() { undoStack.Push(CreateSnapshot()); redoStack.Clear(); UpdateUndoRedoButtons(); SetAnalyzedState(false); }
        private void SaveViewState() { undoStack.Push(CreateSnapshot()); redoStack.Clear(); UpdateUndoRedoButtons(); }
        private void RestoreSnapshot(ModelSnapshot snap)
        {
            this.nodes = snap.Nodes.ToDictionary(k => k.Key, v => new PointF(v.Value.X, v.Value.Y));
            this.lines = snap.Lines.Select(l => new Line(l.Id, l.A, l.B, l.SectionName, l.Orientation, l.SpringMA, l.SpringMB, l.Lf_crl_P, l.Lf_crd_P, l.Lf_crl_My, l.Lf_crd_My, l.Ly, l.Lz, l.Lt, l.Ky, l.Kz, l.Kt, l.MaterialName) { Lf_crl_Mz = l.Lf_crl_Mz, Lf_crd_Mz = l.Lf_crd_Mz, LtBot = l.LtBot, KtBot = l.KtBot }).ToList();
            this.supports = snap.Supports.ToDictionary(k => k.Key, v => new SupportCondition(v.Value.Tx, v.Value.Ty, v.Value.Rz, v.Value.Tz, v.Value.Rx, v.Value.Ry));
            this.nodeLoads = snap.NodeLoads.ToDictionary(k => k.Key, v => v.Value.Select(ld => new LoadEntry(ld.Value, ld.Group, ld.Dir, ld.AddToMass)).ToList());
            this.lineLoads = snap.LineLoads.ToDictionary(k => k.Key, v => v.Value.Select(ld => new LoadEntry(ld.Value, ld.Group, ld.Dir, ld.AddToMass)).ToList());
            this.nextLineId = snap.NextLineId;
            if (snap.IsImperial != FemSolver.IsImperial)
            {
                bool imp = snap.IsImperial;
                if (imp) { NodeLoadUnit = "kip"; LineLoadUnit = "kip/ft"; FemSolver.E = 4176000; FemSolver.IsImperial = true; }
                else { NodeLoadUnit = "kN"; LineLoadUnit = "kN/m"; FemSolver.E = 2e8; FemSolver.IsImperial = false; }
                cmbUnitSystem.SelectedIndexChanged -= CmbUnitSystem_SelectedIndexChanged;
                cmbUnitSystem.SelectedIndex = imp ? 1 : 0;
                cmbUnitSystem.SelectedIndexChanged += CmbUnitSystem_SelectedIndexChanged;
            }
            manualDims.Clear();
            if (snap.Dims != null) foreach (var ds in snap.Dims) manualDims.Add(new ManualDim { A = ds.A, B = ds.B, Kind = (DimKind)ds.Kind, Offset = new PointF(ds.X, ds.Y) });
            selectedDims.Clear(); dimDragging = false;
            deflectionGroups.Clear();
            if (snap.DeflGroups != null) deflectionGroups.AddRange(snap.DeflGroups.Select(dg => dg.Clone()));
            selectedDefl = null; deflDragging = false; deflDimHits.Clear();
            selectedNodeIds.Clear(); selectedLineIds.Clear();
            RefreshLists(); canvas.Invalidate(); UpdateUndoRedoButtons(); SetAnalyzedState(false);
        }

        private void SetAnalyzedState(bool state) { isAnalyzed = state; if (btnDesignCheck != null) { btnDesignCheck.Enabled = isAnalyzed; btnDesignCheck.BackColor = isAnalyzed ? Color.LightSeaGreen : Color.Gray; } if (btnConnections != null) { btnConnections.Enabled = isAnalyzed; btnConnections.BackColor = isAnalyzed ? Color.Khaki : Color.Gray; } UpdateMenuState(); }
        private void UpdateUndoRedoButtons() { if (btnUndo != null) btnUndo.Enabled = undoStack.Count > 0; if (btnRedo != null) btnRedo.Enabled = redoStack.Count > 0; UpdateMenuState(); }
        private Color GetGroupColor(string groupName) { switch (groupName) { case "Dead Load": return Color.SaddleBrown; case "Live Load": case "Live Load 1": return Color.Blue; case "Live Load 2": return Color.RoyalBlue; case "Live Load 3": return Color.Teal; case "Live Load 4": return Color.Purple; case "Roof Live Load": return Color.Firebrick; case "WindLoadPressure": return Color.DarkGreen; case "WindLoadSuction": return Color.Magenta; case "Snow Load": return Color.DeepSkyBlue; default: return Color.DarkOrange; } }

        private void RefreshLists()
        {
            isSyncing = true; lstNodes.Items.Clear();
            foreach (var kv in nodes.OrderBy(k => k.Key))
            {
                var sup = supports.ContainsKey(kv.Key) ? supports[kv.Key].ToString() : ""; var add = string.IsNullOrEmpty(sup) ? "" : $" [{sup}]"; foreach (var vsn in vibSensors.Where(q => q.NodeId == kv.Key)) add += $" [VS: {vsn.Name}]";
                lstNodes.Items.Add($"{kv.Key}: X={kv.Value.X.ToString(CultureInfo.CurrentCulture)}, Y={kv.Value.Y.ToString(CultureInfo.CurrentCulture)}{add}");
            }
            lstLines.Items.Clear();
            foreach (var ln in lines)
            {
                string secInfo = string.IsNullOrEmpty(ln.SectionName) ? "" : $" [{ln.SectionName}]";
                string oriInfo = (Math.Abs(ln.Orientation) > 1e-6) ? $" [Θ={ln.Orientation.ToString(CultureInfo.CurrentCulture)}°]" : "";
                lstLines.Items.Add($"{ln.Id}: {ln.A}-{ln.B}{secInfo}{oriInfo}");
            }
            isSyncing = false; SyncListSelections(); UpdateMenuState();
        }

        private void SyncListSelections()
        {
            if (isSyncing) return; isSyncing = true;
            lstNodes.ClearSelected();
            for (int i = 0; i < lstNodes.Items.Count; i++) { if (int.TryParse(lstNodes.Items[i].ToString().Split(':')[0], out int nid)) { if (selectedNodeIds.Contains(nid)) lstNodes.SetSelected(i, true); } }
            lstLines.ClearSelected();
            for (int i = 0; i < lstLines.Items.Count; i++) { if (int.TryParse(lstLines.Items[i].ToString().Split(':')[0].Trim(), out int lid)) { if (selectedLineIds.Contains(lid)) lstLines.SetSelected(i, true); } }
            isSyncing = false;
        }

        private void LstNodes_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isSyncing) return;
            selectedNodeIds.Clear();
            foreach (var it in lstNodes.SelectedItems) if (int.TryParse(it.ToString().Split(':')[0], out int nid)) selectedNodeIds.Add(nid);
            canvas.Invalidate();
        }

        private void LstLines_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isSyncing) return;
            selectedLineIds.Clear();
            foreach (var it in lstLines.SelectedItems) if (int.TryParse(it.ToString().Split(':')[0], out int lid)) selectedLineIds.Add(lid);
            canvas.Invalidate();
        }

        private void BtnAddNode_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(txtNodeId.Text.Trim(), out int id)) { MessageBox.Show("Geçerli bir Node ID girin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            bool parsedX = float.TryParse(StripLengthUnit(txtNodeX.Text), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out float x) || float.TryParse(StripLengthUnit(txtNodeX.Text), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out x);
            if (!parsedX) { MessageBox.Show("Geçerli bir X koordinatı girin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            bool parsedY = float.TryParse(StripLengthUnit(txtNodeY.Text), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out float y) || float.TryParse(StripLengthUnit(txtNodeY.Text), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out y);
            if (!parsedY) { MessageBox.Show("Geçerli bir Y koordinatı girin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (nodes.ContainsKey(id)) { MessageBox.Show("Bu ID zaten var.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            var newNodePoint = new PointF(x, y);
            foreach (var kv in nodes) { if (Distance(kv.Value, newNodePoint) <= 1e-6f) { MessageBox.Show("O noktada bir node var.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; } }

            SaveState();
            nodes[id] = newNodePoint;
            RefreshLists(); canvas.Invalidate();

            if (lines.Count > 0)
            {
                float tolWorld = 0.1f;
                int splitIndex = -1;
                for (int i = 0; i < lines.Count; i++)
                {
                    var ln = lines[i]; if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                    if (DistancePointToSegment(nodes[id], nodes[ln.A], nodes[ln.B]) <= tolWorld) { splitIndex = i; break; }
                }
                if (splitIndex >= 0)
                {
                    var orig = lines[splitIndex];
                    if (MessageBox.Show($"Node {id} çizgi {orig.Id} üzerinde bulunuyor. Çizgiyi bölmek istiyor musunuz?", "Bölme onayı", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        SaveState();
                        lines.RemoveAt(splitIndex);
                        lines.Insert(splitIndex, new Line(orig.Id, orig.A, id, orig.SectionName, orig.Orientation));
                        lines.Insert(splitIndex + 1, new Line(nextLineId++, id, orig.B, orig.SectionName, orig.Orientation));
                        statusLabel.Text = $"Line {orig.Id} split by node {id}.";
                        RefreshLists(); canvas.Invalidate();
                    }
                }
            }
        }

        private bool addNodeOnLineMode = false;
        private int nodeOnLineIdx = -1;
        private bool nodeOnLineFromA = true;
        private string nodeOnLineBuffer = "";

        private void BtnAddNodeOnLine_Click(object sender, EventArgs e)
        {
            SetAddNodeOnLineMode(!addNodeOnLineMode);
        }

        private void SetAddNodeOnLineMode(bool on)
        {
            addNodeOnLineMode = on;
            nodeOnLineIdx = -1; nodeOnLineBuffer = "";
            if (on) { addLineMode = false; addLineFirstNode = -1; btnAddLineBySelect.Text = "Add Line (select)"; canvas.Focus(); }
            btnAddNodeOnLine.Text = on ? "Cancel Node On Line" : "Add Node On Line";
            statusLabel.Text = on ? "Bir cizgiye yaklasin, olcuyu yazip Enter'a basin (Esc/sag tik: cikis)." : "";
            canvas.Invalidate();
        }

        private bool TryParseDistance(string s, out float d)
        {
            s = (s ?? "").Trim();
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) || float.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out d);
        }

        private void UpdateNodeOnLineHover(Point pt)
        {
            if (nodeOnLineBuffer.Length > 0) return;
            int idx = FindLineAt(pt);
            if (idx >= 0)
            {
                var ln = lines[idx];
                nodeOnLineFromA = Distance(new PointF(pt.X, pt.Y), WorldToPixel(nodes[ln.A])) <= Distance(new PointF(pt.X, pt.Y), WorldToPixel(nodes[ln.B]));
            }
            if (idx != nodeOnLineIdx || idx >= 0) { nodeOnLineIdx = idx; canvas.Invalidate(); }
        }

        private void CommitNodeOnLine()
        {
            if (nodeOnLineIdx < 0 || nodeOnLineIdx >= lines.Count) return;
            if (!TryParseDistance(nodeOnLineBuffer, out float d)) { statusLabel.Text = "Gecerli bir olcu girin."; return; }
            var orig = lines[nodeOnLineIdx];
            var pa = nodes[orig.A]; var pb = nodes[orig.B];
            var near = nodeOnLineFromA ? pa : pb; var far = nodeOnLineFromA ? pb : pa;
            float L = Distance(pa, pb);
            if (L < 1e-6f) return;
            if (d <= 1e-6f || d >= L - 1e-6f) { statusLabel.Text = $"Olcu 0 ile {L:0.###} arasinda olmali."; return; }
            var np = new PointF(near.X + (far.X - near.X) / L * d, near.Y + (far.Y - near.Y) / L * d);
            foreach (var kv in nodes) if (Distance(kv.Value, np) <= 1e-6f) { statusLabel.Text = "O noktada bir node var."; return; }

            SaveState();
            int id = nodes.Count == 0 ? 1 : nodes.Keys.Max() + 1;
            nodes[id] = np;
            SplitLineAtNode(nodeOnLineIdx, id);
            statusLabel.Text = $"Node {id} olusturuldu, cizgi {orig.Id} bolundu.";
            nodeOnLineBuffer = ""; nodeOnLineIdx = -1;
            RefreshLists(); canvas.Invalidate();
        }

        private void AddLineSplitByNodes(int a, int b, float orientation)
        {
            var pa = nodes[a]; var pb = nodes[b];
            float L = Distance(pa, pb);
            var chain = new List<int> { a };
            if (L > 1e-6f)
            {
                float tol = 1e-3f;
                var between = nodes.Where(kv => kv.Key != a && kv.Key != b && DistancePointToSegment(kv.Value, pa, pb) <= tol)
                    .Select(kv => new { kv.Key, T = ((kv.Value.X - pa.X) * (pb.X - pa.X) + (kv.Value.Y - pa.Y) * (pb.Y - pa.Y)) / (L * L) })
                    .Where(x => x.T > 1e-6f && x.T < 1f - 1e-6f).OrderBy(x => x.T).Select(x => x.Key);
                chain.AddRange(between);
            }
            chain.Add(b);
            int added = 0;
            for (int i = 0; i < chain.Count - 1; i++)
            {
                int n1 = chain[i], n2 = chain[i + 1];
                if (lines.Any(l => (l.A == n1 && l.B == n2) || (l.A == n2 && l.B == n1))) continue;
                lines.Add(new Line(nextLineId++, n1, n2, "", orientation)); added++;
            }
            if (added > 1) statusLabel.Text = $"Cizgi uzerindeki node'lardan {added} parcaya bolundu.";
        }

        private void SplitLineAtNode(int splitIndex, int id)
        {
            var o = lines[splitIndex];
            var first = new Line(o.Id, o.A, id, o.SectionName, o.Orientation, o.SpringMA, -1, o.Lf_crl_P, o.Lf_crd_P, o.Lf_crl_My, o.Lf_crd_My, o.Ly, o.Lz, o.Lt, o.Ky, o.Kz, o.Kt, o.MaterialName) { Lf_crl_Mz = o.Lf_crl_Mz, Lf_crd_Mz = o.Lf_crd_Mz, LtBot = o.LtBot, KtBot = o.KtBot };
            var second = new Line(nextLineId++, id, o.B, o.SectionName, o.Orientation, -1, o.SpringMB, o.Lf_crl_P, o.Lf_crd_P, o.Lf_crl_My, o.Lf_crd_My, o.Ly, o.Lz, o.Lt, o.Ky, o.Kz, o.Kt, o.MaterialName) { Lf_crl_Mz = o.Lf_crl_Mz, Lf_crd_Mz = o.Lf_crd_Mz, LtBot = o.LtBot, KtBot = o.KtBot };
            lines.RemoveAt(splitIndex);
            lines.Insert(splitIndex, first);
            lines.Insert(splitIndex + 1, second);
            if (lineLoads.TryGetValue(o.Id, out var ll)) lineLoads[second.Id] = ll.Select(ld => new LoadEntry(ld.Value, ld.Group, ld.Dir, ld.AddToMass)).ToList();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (deflAddMode && keyData == Keys.Escape) { SetDeflAddMode(false); return true; }
            if (!deflAddMode && selectedDefl != null && keyData == Keys.Delete && canvas.Focused) { SaveViewState(); deflectionGroups.Remove(selectedDefl); selectedDefl = null; canvas.Invalidate(); return true; }
            if (dimMode != null && keyData == Keys.Escape) { CancelDimMode(); return true; }
            if (dimMode == null && selectedDims.Count > 0 && keyData == Keys.Delete && canvas.Focused) { DeleteSelectedDim(); return true; }
            if (addNodeOnLineMode && canvas.Focused)
            {
                if (keyData == Keys.Escape) { SetAddNodeOnLineMode(false); return true; }
                if (nodeOnLineIdx >= 0)
                {
                    if (keyData == Keys.Enter) { CommitNodeOnLine(); return true; }
                    if (keyData == Keys.Back) { if (nodeOnLineBuffer.Length > 0) nodeOnLineBuffer = nodeOnLineBuffer.Substring(0, nodeOnLineBuffer.Length - 1); canvas.Invalidate(); return true; }
                    char c = '\0';
                    if (keyData >= Keys.D0 && keyData <= Keys.D9) c = (char)('0' + (keyData - Keys.D0));
                    else if (keyData >= Keys.NumPad0 && keyData <= Keys.NumPad9) c = (char)('0' + (keyData - Keys.NumPad0));
                    else if (keyData == Keys.Decimal || keyData == Keys.OemPeriod || keyData == Keys.Oemcomma) c = '.';
                    if (c != '\0')
                    {
                        if (c == '.' && nodeOnLineBuffer.Contains(".")) return true;
                        nodeOnLineBuffer += c; canvas.Invalidate(); return true;
                    }
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private int addHoverNode = -1;
        private int addSnapKind = 0;
        private int addSnapLine = -1;
        private PointF addSnapWorld;
        private PointF addMousePt;

        private void UpdateAddLineHover(Point pt)
        {
            addHoverNode = FindNodeAt(pt);
            addMousePt = new PointF(pt.X, pt.Y);
            addSnapKind = 0; addSnapLine = -1;
            if (addLineFirstNode >= 0 && addHoverNode < 0 && nodes.ContainsKey(addLineFirstNode))
            {
                var m = new PointF(pt.X, pt.Y);
                var fw = nodes[addLineFirstNode];
                float best = 12f;
                for (int i = 0; i < lines.Count; i++)
                {
                    var ln = lines[i];
                    if (ln.A == addLineFirstNode || ln.B == addLineFirstNode) continue;
                    if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                    var wa = nodes[ln.A]; var wb = nodes[ln.B];
                    float d = DistancePointToSegment(m, WorldToPixel(wa), WorldToPixel(wb));
                    if (d > best) continue;
                    best = d;
                    var midW = new PointF((wa.X + wb.X) / 2f, (wa.Y + wb.Y) / 2f);
                    float l2 = (wb.X - wa.X) * (wb.X - wa.X) + (wb.Y - wa.Y) * (wb.Y - wa.Y);
                    float t = l2 > 0 ? ((fw.X - wa.X) * (wb.X - wa.X) + (fw.Y - wa.Y) * (wb.Y - wa.Y)) / l2 : -1f;
                    var footW = new PointF(wa.X + t * (wb.X - wa.X), wa.Y + t * (wb.Y - wa.Y));
                    bool perpOk = t > 0.02f && t < 0.98f && Distance(footW, fw) > 1e-6f;
                    if (perpOk && Distance(m, WorldToPixel(footW)) < Distance(m, WorldToPixel(midW))) { addSnapKind = 2; addSnapWorld = footW; }
                    else { addSnapKind = 1; addSnapWorld = midW; }
                    addSnapLine = i;
                }
            }
            canvas.Cursor = (addHoverNode >= 0 || addSnapKind != 0) ? Cursors.Hand : Cursors.Cross;
            canvas.Invalidate();
        }

        private void DrawAddLineHints(Graphics g)
        {
            using (var red = new Pen(Color.Red, 2f))
            {
                if (addHoverNode >= 0 && nodes.ContainsKey(addHoverNode))
                {
                    var p = WorldToPixel(nodes[addHoverNode]); float r = NodeRadius + 3f;
                    g.DrawEllipse(red, p.X - r, p.Y - r, 2 * r, 2 * r);
                }
                if (addLineFirstNode < 0 || !nodes.ContainsKey(addLineFirstNode)) return;
                var f = WorldToPixel(nodes[addLineFirstNode]);
                PointF target;
                if (addHoverNode >= 0 && nodes.ContainsKey(addHoverNode)) target = WorldToPixel(nodes[addHoverNode]);
                else if (addSnapKind != 0) target = WorldToPixel(addSnapWorld);
                else target = addMousePt;
                if (addHoverNode != addLineFirstNode) g.DrawLine(red, f, target);
                if (addSnapKind == 0) return;
                var s = WorldToPixel(addSnapWorld);
                if (addSnapKind == 1)
                {
                    g.DrawPolygon(red, new PointF[] { new PointF(s.X, s.Y - 8f), new PointF(s.X - 7f, s.Y + 5f), new PointF(s.X + 7f, s.Y + 5f) });
                }
                else
                {
                    var ln = lines[addSnapLine];
                    var pa = WorldToPixel(nodes[ln.A]); var pb = WorldToPixel(nodes[ln.B]);
                    float ll = Distance(pa, pb); if (ll < 1f) return;
                    float ux = (pb.X - pa.X) / ll, uy = (pb.Y - pa.Y) / ll;
                    float vl = Distance(f, s); if (vl < 1f) return;
                    float vx = (f.X - s.X) / vl, vy = (f.Y - s.Y) / vl;
                    if (ux * vx + uy * vy < 0) { }
                    float k = 9f;
                    var c1 = new PointF(s.X + ux * k, s.Y + uy * k);
                    var c2 = new PointF(c1.X + vx * k, c1.Y + vy * k);
                    var c3 = new PointF(s.X + vx * k, s.Y + vy * k);
                    g.DrawLines(red, new PointF[] { c1, c2, c3 });
                    g.FillEllipse(Brushes.Red, s.X - 2f, s.Y - 2f, 4f, 4f);
                }
            }
        }

        private void CanvasNodeOnLine_Paint(object sender, PaintEventArgs e)
        {
            if (addLineMode) { DrawAddLineHints(e.Graphics); return; }
            if (!addNodeOnLineMode || nodeOnLineIdx < 0 || nodeOnLineIdx >= lines.Count) return;
            var ln = lines[nodeOnLineIdx];
            if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) return;
            var g = e.Graphics;
            var wn = nodeOnLineFromA ? nodes[ln.A] : nodes[ln.B]; var wf = nodeOnLineFromA ? nodes[ln.B] : nodes[ln.A];
            var pn = WorldToPixel(wn); var pf = WorldToPixel(wf);
            float Lpx = Distance(pn, pf); float Lw = Distance(wn, wf);
            if (Lpx < 1f || Lw < 1e-6f) return;
            float ux = (pf.X - pn.X) / Lpx, uy = (pf.Y - pn.Y) / Lpx;
            float nx = -uy, ny = ux, off = 24f;
            bool has = TryParseDistance(nodeOnLineBuffer, out float d) && d > 0 && d < Lw;
            float endPx = has ? d / Lw * Lpx : Lpx * 0.5f;
            var a = new PointF(pn.X + nx * off, pn.Y + ny * off);
            var b = new PointF(pn.X + ux * endPx + nx * off, pn.Y + uy * endPx + ny * off);
            using (var pen = new Pen(Color.Blue, 1.5f))
            {
                g.DrawLine(pen, pn.X + nx * 6f, pn.Y + ny * 6f, a.X + nx * 5f, a.Y + ny * 5f);
                g.DrawLine(pen, a, b);
                g.FillEllipse(Brushes.Blue, a.X - 4, a.Y - 4, 8, 8);
                float ah = 10f, aw = 4f;
                var arrow = new PointF[]
                {
                    b,
                    new PointF(b.X - ux * ah + nx * aw, b.Y - uy * ah + ny * aw),
                    new PointF(b.X - ux * ah - nx * aw, b.Y - uy * ah - ny * aw)
                };
                if (endPx > ah) g.FillPolygon(Brushes.Blue, arrow);
                if (has)
                {
                    var m = new PointF(pn.X + ux * endPx, pn.Y + uy * endPx);
                    g.DrawLine(pen, m.X + nx * 6f, m.Y + ny * 6f, b.X + nx * 5f, b.Y + ny * 5f);
                    g.FillEllipse(Brushes.Blue, m.X - 4, m.Y - 4, 8, 8);
                }
            }
            string unit = FreeBodySolver.Solver.FemSolver.IsImperial ? "ft" : "m";
            string txt = (nodeOnLineBuffer.Length > 0 ? nodeOnLineBuffer : "?") + " " + unit + "  (L=" + Lw.ToString("0.###") + ")";
            var sz = g.MeasureString(txt, this.Font);
            var mid = new PointF((a.X + b.X) / 2f + nx * 12f, (a.Y + b.Y) / 2f + ny * 12f);
            g.FillRectangle(Brushes.LightYellow, mid.X - sz.Width / 2f - 2f, mid.Y - sz.Height / 2f - 1f, sz.Width + 4f, sz.Height + 2f);
            g.DrawString(txt, this.Font, Brushes.Blue, mid.X - sz.Width / 2f, mid.Y - sz.Height / 2f);
        }

        private void BtnAddLine_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(txtLineA.Text.Trim(), out int a) || !int.TryParse(txtLineB.Text.Trim(), out int b)) { MessageBox.Show("Geçerli iki node ID girin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (a == b) { MessageBox.Show("Başlangıç ve bitiş farklı olmalı.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!nodes.ContainsKey(a) || !nodes.ContainsKey(b)) { MessageBox.Show("Belirtilen node ID bulunamadı.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (lines.Any(l => (l.A == a && l.B == b) || (l.A == b && l.B == a))) { MessageBox.Show("Bu çizgi zaten var.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            SaveState();
            AddLineSplitByNodes(a, b, 180f); RefreshLists(); canvas.Invalidate();
        }

        private void BtnAddLineBySelect_Click(object sender, EventArgs e)
        {
            addLineMode = !addLineMode; addLineFirstNode = -1;
            btnAddLineBySelect.Text = addLineMode ? "Cancel Add Line" : "Add Line (select)";
            canvas.Invalidate();
        }

        private void BtnDeleteNode_Click(object sender, EventArgs e)
        {
            if (selectedNodeIds.Count == 0) return;
            SaveState();
            foreach (var id in selectedNodeIds.ToList()) { lines.RemoveAll(t => t.A == id || t.B == id); nodes.Remove(id); supports.Remove(id); }
            selectedNodeIds.Clear(); RefreshLists(); canvas.Invalidate();
        }

        private void BtnDeleteLine_Click(object sender, EventArgs e)
        {
            if (selectedLineIds.Count == 0) return;
            SaveState();
            foreach (var id in selectedLineIds.ToList()) { lines.RemoveAll(l => l.Id == id); lineLoads.Remove(id); }
            selectedLineIds.Clear(); RefreshLists(); canvas.Invalidate();
        }

        private void BtnAddSupport_Click(object sender, EventArgs e)
        {
            var targets = new HashSet<int>(selectedNodeIds);
            if (targets.Count == 0) return;

            SupportCondition current = null;
            if (supports.ContainsKey(targets.First())) current = supports[targets.First()];

            using (var frm = new UI.SupportManagerForm(current))
            {
                if (frm.ShowDialog(this) == DialogResult.OK)
                {
                    SaveState();
                    var rc = frm.ResultCondition;
                    bool any = rc != null && (rc.Tx || rc.Ty || rc.Rz || rc.Tz || rc.Rx || rc.Ry);
                    foreach (var id in targets) if (nodes.ContainsKey(id)) { if (any) supports[id] = rc; else supports.Remove(id); }
                    RefreshLists(); canvas.Invalidate();
                }
            }
        }

        private void BtnDeleteSupport_Click(object sender, EventArgs e)
        {
            if (selectedNodeIds.Count == 0) return;
            SaveState(); foreach (var id in selectedNodeIds) supports.Remove(id);
            RefreshLists(); canvas.Invalidate();
        }

        private void BtnAddLoad_Click(object sender, EventArgs e)
        {
            if (selectedNodeIds.Count == 0) return;
            using (var f = new UI.LoadManagerForm(nodeLoads.ContainsKey(selectedNodeIds.First()) ? nodeLoads[selectedNodeIds.First()] : new List<LoadEntry>(), $"Nodes - Yük Yönetimi"))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    SaveState();
                    foreach (var nid in selectedNodeIds) nodeLoads[nid] = f.Loads.Select(l => new LoadEntry(l.Value, l.Group, l.Dir, l.AddToMass)).ToList();
                    RefreshLists(); canvas.Invalidate();
                }
            }
        }

        private void BtnAddLoadLine_Click(object sender, EventArgs e)
        {
            if (selectedLineIds.Count == 0) return;
            using (var f = new UI.LoadManagerForm(lineLoads.ContainsKey(selectedLineIds.First()) ? lineLoads[selectedLineIds.First()] : new List<LoadEntry>(), $"Lines - Yük Yönetimi"))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    SaveState();
                    foreach (var lid in selectedLineIds) lineLoads[lid] = f.Loads.Select(l => new LoadEntry(l.Value, l.Group, l.Dir, l.AddToMass)).ToList();
                    RefreshLists(); canvas.Invalidate();
                }
            }
        }

        private Dictionary<int, List<LoadEntry>> BuildLineLoadsWithSelf()
        {
            var result = lineLoads.ToDictionary(k => k.Key, v => v.Value.Where(l => l.Group != "Self").ToList());
            var profs = new Dictionary<string, SectionProfile>();
            foreach (var p in SectionDatabase.LoadProfiles()) profs[p.Name] = p;
            foreach (var ln in lines)
            {
                if (string.IsNullOrEmpty(ln.SectionName) || !profs.TryGetValue(ln.SectionName, out var prof) || prof.GrossArea <= 0) continue;
                double density = prof.MaterialDensity > 0 ? prof.MaterialDensity : 7850.0;
                double w = prof.GrossArea * 1e-6 * density * 9.80665 / 1000.0;
                if (FemSolver.IsImperial) w *= 0.0685218;
                if (w <= 0) continue;
                if (!result.ContainsKey(ln.Id)) result[ln.Id] = new List<LoadEntry>();
                result[ln.Id].Add(new LoadEntry((float)w, "Self", LoadDirection.MinusY));
            }
            return result;
        }

        private readonly List<DeflectionGroup> deflectionGroups = new List<DeflectionGroup>();

        private bool deflAddMode;
        private int deflFirst = -1, deflHoverNode = -1;
        private Point deflMouse;

        private List<string> GetDeflComboNames()
        {
            var names = new List<string>();
            if (FemSolver.LastSolvedCombos != null) names.AddRange(FemSolver.LastSolvedCombos.Keys);
            var grps = nodeLoads.Values.Concat(lineLoads.Values).SelectMany(l => l).Select(l => l.Group).Where(g => !string.IsNullOrEmpty(g)).Distinct().ToList();
            names.AddRange(FemSolver.BuildCombos(grps).Select(c => c.Name));
            return names.Where(x => x.StartsWith("SERV")).Distinct().ToList();
        }

        private void OpenDeflectionGroupsForm()
        {
            deflDragging = false;
            try
            {
                using (var frm = new DeflectionGroupsForm(deflectionGroups, nodes, () => selectedNodeIds.ToList(), GetDeflComboNames(), selectedDefl != null ? deflectionGroups.IndexOf(selectedDefl) : 0))
                {
                    var before = CreateSnapshot();
                    frm.Applied += () => { undoStack.Push(before); redoStack.Clear(); UpdateUndoRedoButtons(); before = CreateSnapshot(); selectedDefl = null; deflDimHits.Clear(); canvas.Invalidate(); };
                    frm.ShowDialog(this);
                }
            }
            catch (Exception ex) { MessageBox.Show(ex.ToString(), "Deflection Groups", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            canvas.Invalidate();
        }

        private void SetDeflAddMode(bool on)
        {
            deflAddMode = on; deflFirst = -1; deflHoverNode = -1;
            if (on) { CancelDimMode(); addLineMode = false; addLineFirstNode = -1; SetAddNodeOnLineMode(false); statusLabel.Text = "Deflection: ilk node'u secin (ESC / sag tik: iptal)."; canvas.Focus(); }
            if (btnDeflAdd != null) btnDeflAdd.BackColor = on ? Color.Gold : SystemColors.Control;
            canvas.Invalidate();
        }

        private void HandleDeflClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { SetDeflAddMode(false); return; }
            if (e.Button != MouseButtons.Left) return;
            int h = FindNodeAt(e.Location);
            if (h < 0) return;
            if (deflFirst < 0) { deflFirst = h; statusLabel.Text = "Deflection: ikinci node'u secin."; canvas.Invalidate(); return; }
            if (h == deflFirst) return;
            int s0 = deflFirst, e0 = h;
            var a = nodes[s0]; var b = nodes[e0];
            if (a.X > b.X || (Math.Abs(a.X - b.X) < 1e-9 && a.Y > b.Y)) { s0 = h; e0 = deflFirst; }
            int n = deflectionGroups.Count + 1;
            while (deflectionGroups.Any(x => x.Name == "DG" + n)) n++;
            var cNames = GetDeflComboNames();
            var grp = new DeflectionGroup { Name = "DG" + n, StartNode = s0, EndNode = e0, ServiceCombo = cNames.FirstOrDefault(x => x.StartsWith("SERV")) ?? cNames.FirstOrDefault(x => x.StartsWith("Basic:")) ?? "" };
            grp.RefreshInternalNodes(nodes);
            SaveViewState();
            deflectionGroups.Add(grp);
            deflFirst = -1;
            statusLabel.Text = $"{grp.Name} eklendi. Yeni grup icin ilk node'u secin (ESC: cikis).";
            canvas.Invalidate();
        }

        private void DrawDeflPreview(Graphics g)
        {
            if (!deflAddMode) return;
            using (var red = new Pen(Color.Red, 2f))
            {
                foreach (int id in new[] { deflHoverNode, deflFirst })
                {
                    if (id < 0 || !nodes.ContainsKey(id)) continue;
                    var p = WorldToPixel(nodes[id]); float r = NodeRadius + 5f;
                    g.DrawEllipse(red, p.X - r, p.Y - r, r * 2, r * 2);
                }
            }
            if (deflFirst >= 0 && nodes.ContainsKey(deflFirst))
            {
                var f = WorldToPixel(nodes[deflFirst]);
                PointF t = deflHoverNode >= 0 && nodes.ContainsKey(deflHoverNode) ? WorldToPixel(nodes[deflHoverNode]) : (PointF)deflMouse;
                using (var pen = new Pen(Color.MediumBlue, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                    g.DrawLine(pen, f, t);
            }
        }

        private void BtnDeflAdd_Click(object sender, EventArgs e) { SetDeflAddMode(!deflAddMode); }

        private void DrawDeflectionGroups(Graphics g)
        {
            if (chkShowDeflGroups == null || !chkShowDeflGroups.Checked) return;
            string unitStr = FemSolver.IsImperial ? "ft" : "m";
            string dUnit = FemSolver.IsImperial ? "in" : "mm";
            var placedDefl = new List<KeyValuePair<PointF, PointF>>();
            foreach (var grp in deflectionGroups)
            {
                grp.RefreshInternalNodes(nodes);
                if (!grp.IsValid(nodes)) continue;
                var p1 = WorldToPixel(nodes[grp.StartNode]); var p2 = WorldToPixel(nodes[grp.EndNode]);
                float dx = p2.X - p1.X, dy = p2.Y - p1.Y, L = (float)Math.Sqrt(dx * dx + dy * dy);
                if (L < 10f) continue;
                float nx = dy / L, ny = -dx / L;
                if (ny > 0) { nx = -nx; ny = -ny; }
                float ux = dx / L, uy = dy / L;
                Func<PointF, float> proj = q => (q.X - p1.X) * nx + (q.Y - p1.Y) * ny;
                Func<PointF, float> along = q => (q.X - p1.X) * ux + (q.Y - p1.Y) * uy;
                float off = 0f;
                foreach (var kv in nodes) off = Math.Max(off, proj(WorldToPixel(kv.Value)));
                off += 50f;
                bool moved = grp.DimOffset == null; int guard = 0;
                if (grp.DimOffset != null) off = (float)(grp.DimOffset.Value * zoom);
                while (moved && guard++ < 50)
                {
                    moved = false;
                    var segs = new List<KeyValuePair<PointF, PointF>>();
                    foreach (var md in manualDims)
                    {
                        if (!nodes.ContainsKey(md.A) || !nodes.ContainsKey(md.B)) continue;
                        GetDimLine(nodes[md.A], nodes[md.B], WorldToPixel(md.Offset), md.Kind, out PointF m1, out PointF m2);
                        segs.Add(new KeyValuePair<PointF, PointF>(m1, m2));
                    }
                    segs.AddRange(placedDefl);
                    foreach (var s in segs)
                    {
                        float a1 = along(s.Key), a2 = along(s.Value);
                        if (Math.Max(a1, a2) < -10f || Math.Min(a1, a2) > L + 10f) continue;
                        float o1 = proj(s.Key), o2 = proj(s.Value);
                        if (Math.Max(o1, o2) > off - 25f && Math.Min(o1, o2) < off + 25f) { off = Math.Max(o1, o2) + 35f; moved = true; }
                    }
                }
                PointF d1 = new PointF(p1.X + nx * off, p1.Y + ny * off), d2 = new PointF(p2.X + nx * off, p2.Y + ny * off);
                placedDefl.Add(new KeyValuePair<PointF, PointF>(d1, d2));
                deflDimHits[grp] = new[] { d1, d2, p1, new PointF(nx, ny) };
                Color dc = grp == selectedDefl ? Color.Red : Color.MediumBlue;
                using (var pen = new Pen(dc, 1.2f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                {
                    g.DrawLine(pen, p1.X + nx * 8f, p1.Y + ny * 8f, d1.X + nx * 5f, d1.Y + ny * 5f);
                    g.DrawLine(pen, p2.X + nx * 8f, p2.Y + ny * 8f, d2.X + nx * 5f, d2.Y + ny * 5f);
                }
                using (var pen = new Pen(dc, 1.5f))
                {
                    g.DrawLine(pen, d1, d2);
                    foreach (int id in grp.AllNodes)
                    {
                        var p = WorldToPixel(nodes[id]);
                        float t = ((p.X - p1.X) * dx + (p.Y - p1.Y) * dy) / (L * L);
                        var q = new PointF(d1.X + dx * t, d1.Y + dy * t);
                        g.DrawLine(pen, q.X - 4f, q.Y + 4f, q.X + 4f, q.Y - 4f);
                    }
                }
                double allow = grp.AllowableDeflection(nodes, FemSolver.IsImperial ? 12.0 : 1000.0);
                string lim = grp.UseRatio ? "L/" + grp.Limit.ToString("0.##") : grp.Limit.ToString("0.##") + " " + dUnit;
                string txt = $"{grp.Name}: {grp.Span(nodes):0.##} {unitStr} | {lim} = {allow:0.##} {dUnit} | {(grp.Gravity ? "Gravity" : "Normal")}{(string.IsNullOrEmpty(grp.ServiceCombo) ? "" : " | " + grp.ServiceCombo)}";
                var sz = g.MeasureString(txt, this.Font);
                var mid = new PointF((d1.X + d2.X) / 2f + nx * (sz.Height / 2f + 2f), (d1.Y + d2.Y) / 2f + ny * (sz.Height / 2f + 2f));
                using (var bg = new SolidBrush(Color.FromArgb(220, Color.White)))
                    g.FillRectangle(bg, mid.X - sz.Width / 2f - 1f, mid.Y - sz.Height / 2f - 1f, sz.Width + 2f, sz.Height + 2f);
                g.DrawString(txt, this.Font, grp == selectedDefl ? Brushes.Red : Brushes.MediumBlue, mid.X - sz.Width / 2f, mid.Y - sz.Height / 2f);
            }
        }

        private readonly Dictionary<DeflectionGroup, PointF[]> deflDimHits = new Dictionary<DeflectionGroup, PointF[]>();
        private DeflectionGroup selectedDefl;
        private bool deflDragging;

        private DeflectionGroup FindDeflDimAt(Point pt)
        {
            if (chkShowDeflGroups == null || !chkShowDeflGroups.Checked) return null;
            foreach (var kv in deflDimHits)
                if (deflectionGroups.Contains(kv.Key) && DistancePointToSegment(pt, kv.Value[0], kv.Value[1]) <= 6f) return kv.Key;
            return null;
        }

        private FreeBodySolver.UI.ConnectionsForm connectionsWin;
        private readonly Dictionary<int, string> connectionTypes = new Dictionary<int, string>();

        private void BtnConnections_Click(object sender, EventArgs e)
        {
            if (FreeBodySolver.Design.DesignCodeRegistry.Active.Id != "AISI-LRFD") { MessageBox.Show(FreeBodySolver.Design.DesignCodeRegistry.Active.Name + " connection design is not implemented yet (AISI S100 only).", "Design", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (!isAnalyzed) { MessageBox.Show("Run the analysis (Static) first.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (nodes.Count < 2 || lines.Count == 0) { MessageBox.Show("Connections requires at least 2 nodes and 1 line.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (connectionsWin != null && !connectionsWin.IsDisposed) { connectionsWin.WindowState = FormWindowState.Normal; connectionsWin.Activate(); return; }
            connectionsWin = new FreeBodySolver.UI.ConnectionsForm(nodes, lines, supports, connectionTypes);
            connectionsWin.Show();
        }

        private void BtnModal_Click(object sender, EventArgs e)
        {
            if (nodes.Count < 2 || lines.Count == 0) { MessageBox.Show("Modal analysis requires at least 2 nodes and 1 line.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (supports.Count == 0) { MessageBox.Show("Sistem kararsız. Lütfen en az bir mesnet ekleyin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try
            {
                var effLoads = BuildLineLoadsWithSelf();
                var res = ModalAnalyzer.Run(nodes, lines, supports, nodeLoads, effLoads, 12);
                using (var frm = new FreeBodySolver.UI.ModalForm(res, nodes, lines, supports, vibSensors, walkPaths)) frm.ShowDialog(this);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Modal Analysis Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async void BtnSolve_Click(object sender, EventArgs e)
        {
            if (nodes.Count < 2 || lines.Count == 0) { MessageBox.Show("Analiz yapabilmek için en az 2 node ve 1 çizgi gereklidir.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (supports.Count == 0) { MessageBox.Show("Sistem kararsız. Lütfen en az bir mesnet ekleyin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            var connectedNodes = new HashSet<int>();
            foreach (var ln in lines) { connectedNodes.Add(ln.A); connectedNodes.Add(ln.B); }
            foreach (var nid in nodes.Keys) { if (!connectedNodes.Contains(nid)) { MessageBox.Show($"Node {nid} hiçbir çizgiye bağlı değil.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); return; } }

            if (string.IsNullOrEmpty(currentFilePath)) BtnSaveAsModel_Click(sender, e);
            if (string.IsNullOrEmpty(currentFilePath)) { statusLabel.Text = "Çözüm için önce modelin kaydedilmesi gerekir."; return; }
            PerformSave(currentFilePath);

            try
            {
                var fsaProfiles = SectionDatabase.LoadProfiles().GroupBy(p => p.Name).ToDictionary(gp => gp.Key, gp => gp.First());
                var noFsa = lines.Select(l => l.SectionName).Where(n => !string.IsNullOrEmpty(n)).Distinct()
                    .Where(n => !fsaProfiles.ContainsKey(n) || !fsaProfiles[n].HasFsa).ToList();
                if (noFsa.Count > 0)
                {
                    using (var wf = new Form { Text = "FSA Required", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, ClientSize = new Size(440, 60 + 18 * (noFsa.Count + 5)) })
                    {
                        var lbl = new Label { AutoSize = false, Location = new Point(55, 15), Size = new Size(370, 18 * (noFsa.Count + 5)), Text = "FSA results are missing for the following section(s):\n\n" + string.Join("\n", noFsa) + "\n\nPlease perform FSA for these sections first. The analysis was not run." };
                        var pic = new PictureBox { Image = SystemIcons.Warning.ToBitmap(), SizeMode = PictureBoxSizeMode.AutoSize, Location = new Point(12, 15) };
                        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Size = new Size(80, 28), Location = new Point(440 - 95, wf.ClientSize.Height - 40) };
                        wf.Controls.AddRange(new Control[] { pic, lbl, ok });
                        wf.AcceptButton = ok;
                        wf.ShowDialog(this);
                    }
                    return;
                }
                var effLoads = BuildLineLoadsWithSelf();
                if (!nodeLoads.Values.Any(l => l.Count > 0) && !effLoads.Values.Any(l => l.Count > 0))
                {
                    MessageBox.Show(this, "Sistemde çözülecek herhangi bir yük bulunamadı. Lütfen önce en az bir yük tanımlayın.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                Dictionary<string, (double[] U, double[] R)> results;
                var nodeIds = nodes.Keys.OrderBy(k => k).ToList();
                var nodeMap = new Dictionary<int, int>();
                for (int i = 0; i < nodeIds.Count; i++) nodeMap[nodeIds[i]] = i;
                string solveKey = BuildSolveKey();
                var solveGroups = nodeLoads.Values.Concat(effLoads.Values).SelectMany(l => l).Select(l => l.Group).Distinct().ToList();
                if (lastSolveKey == solveKey && lastResults != null && lastRs != null)
                {
                    results = lastResults; AnalysisResultCache.Current = lastRs;
                    FemSolver.RestoreCombos(solveGroups, results.Keys);
                }
                else if (!string.IsNullOrEmpty(currentFilePath) && SolveCacheFile.TryLoad(currentFilePath + ".cache", solveKey, out var cRes, out var cRs))
                {
                    results = cRes; lastResults = cRes; lastRs = cRs; lastSolveKey = solveKey; AnalysisResultCache.Current = cRs;
                    FemSolver.RestoreCombos(solveGroups, results.Keys);
                }
                else
                {
                results = null;
                var prog = new FreeBodySolver.UI.SolveProgressForm();
                prog.Show(this);
                this.Enabled = false;
                try
                {
                    prog.Log($"Model: {nodes.Count} node, {lines.Count} çizgi, {supports.Count} mesnet, {nodeIds.Count * 3} serbestlik derecesi");
                    prog.Log("Self weight yükleri birleştirildi (BuildLineLoadsWithSelf)");
                    prog.Log("FemSolver.Solve: Direct Stiffness Method - rijitlik matrisi (Ieff, serbest bırakmalar, yaylar), yük kombinasyonları ve denklem çözümü...");
                    results = await System.Threading.Tasks.Task.Run(() => FemSolver.Solve(nodes, lines, supports, nodeLoads, effLoads));
                    prog.Log($"FemSolver.Solve tamamlandı: {results.Count} kombinasyon çözüldü");
                    prog.Log("BuildAnalysisResultSet: InternalForceCalculator.GetLineDataShared ile her çizgi/kombinasyon için M, V, N, deplasman hesaplanıyor...");
                    var rs = await System.Threading.Tasks.Task.Run(() => BuildAnalysisResultSet(results, nodeMap, effLoads));
                    AnalysisResultCache.Current = rs;
                    lastResults = results; lastRs = rs; lastSolveKey = solveKey;
                    if (!string.IsNullOrEmpty(currentFilePath)) SolveCacheFile.Save(currentFilePath + ".cache", solveKey, results, rs);
                    prog.Log("İç kuvvet sonuçları hazır (AnalysisResultCache). Sonuç penceresini görmek için bu pencereyi kapatın.");
                    var progClosed = new System.Threading.Tasks.TaskCompletionSource<bool>();
                    if (prog.IsDisposed) progClosed.TrySetResult(true);
                    prog.FormClosed += (s2, e2) => progClosed.TrySetResult(true);
                    prog.Finish();
                    await progClosed.Task;
                }
                finally
                {
                    this.Enabled = true;
                    if (!prog.IsDisposed) prog.Close();
                    prog.Dispose();
                }
                }

                using (var resForm = new AnalysisResultForm(nodeIds, nodeMap, results, supports, lines, nodes, effLoads))                {
                    resForm.ShowDialog();
                }
                SetAnalyzedState(true);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Analiz Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private AnalysisResultSet BuildAnalysisResultSet(Dictionary<string, (double[] U, double[] R)> results, Dictionary<int, int> nodeMap, Dictionary<int, List<LoadEntry>> effLoads)
        {
            int segmentCount = GlobalSettings.Segments;
            var dataSet = new AnalysisResultSet
            {
                ModelName = string.IsNullOrEmpty(currentFilePath) ? "Adsız Model" : System.IO.Path.GetFileNameWithoutExtension(currentFilePath),
                AnalysisTime = DateTime.Now,
                Segments = segmentCount,
                Supports = new Dictionary<int, SupportCondition>(supports)
            };
            foreach (var ln in lines)
            {
                dataSet.LineResults[ln.Id] = new Dictionary<string, LineAnalysisData>();
                foreach (var combo in results.Keys)
                {
                    double[] X, M, V, N, D, Mz, Vy;
                    InternalForceCalculator.GetLineDataShared(ln, combo, segmentCount, nodes, nodeMap, effLoads, results, out X, out M, out V, out N, out D, out Mz, out Vy, this.supports);
                    dataSet.LineResults[ln.Id][combo] = new LineAnalysisData { X = X, M = M, V = V, N = N, D = D, Mz = Mz, Vy = Vy };
                }
            }
            return dataSet;
        }

        private void BtnDesignCheck_Click(object sender, EventArgs e) { RunDesignCheck(FreeBodySolver.Design.DesignCodeRegistry.Active); }

        private async void RunDesignCheck(FreeBodySolver.Design.IDesignCode code, bool exportPdf = false)
        {
            if (!code.IsImplemented) { MessageBox.Show(code.Name + " design checks are not implemented yet (coming soon).", "Design", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            Form frm = null;
            try
            {
                if (nodes.Count == 0 || lines.Count == 0) return;
                using (FreeBodySolver.UI.WaitDialog.StartDelayed(this, "Tasarım kontrolü hazırlanıyor..."))
                {
                    var effLoads = BuildLineLoadsWithSelf();
                    string solveKey = BuildSolveKey();
                    AnalysisResultSet reusedRs = null;
                    Dictionary<string, (double[] U, double[] R)> results;
                    if (lastSolveKey == solveKey && lastResults != null && lastRs != null)
                    {
                        results = lastResults; reusedRs = lastRs;
                        var solveGroups = nodeLoads.Values.Concat(effLoads.Values).SelectMany(l => l).Select(l => l.Group).Distinct().ToList();
                        FemSolver.RestoreCombos(solveGroups, results.Keys);
                    }
                    else results = await System.Threading.Tasks.Task.Run(() => FemSolver.Solve(nodes, lines, supports, nodeLoads, effLoads));
                    if (results == null || results.Count == 0) return;
                var nodeIds = nodes.Keys.OrderBy(k => k).ToList();
                var nodeMap = new Dictionary<int, int>();
                for (int i = 0; i < nodeIds.Count; i++) nodeMap[nodeIds[i]] = i;
                var profileProps = new Dictionary<string, FreeBodySolver.Models.SectionProfile>();
                foreach (var p in SectionDatabase.LoadProfiles()) profileProps[p.Name] = p;
                List<FreeBodySolver.Models.SectionProfile> libProfiles = null;
                var selDb = cmbSectionDb.SelectedItem as string;
                if (selDb != null && selDb != BrowseItem)
                {
                    libProfiles = SectionDatabase.LoadProfilesFromFile(selDb);
                    foreach (var p in libProfiles) profileProps[p.Name] = p;
                }
                if (reusedRs != null) AnalysisResultCache.Current = reusedRs;
                else
                {
                    var newRs = BuildAnalysisResultSet(results, nodeMap, effLoads);
                    AnalysisResultCache.Current = newRs;
                    lastResults = results; lastRs = newRs; lastSolveKey = solveKey;
                    if (!string.IsNullOrEmpty(currentFilePath)) SolveCacheFile.Save(currentFilePath + ".cache", solveKey, results, newRs);
                }
                FreeBodySolver.UI.DesignCheckForm.CacheFilePath = string.IsNullOrEmpty(currentFilePath) ? null : currentFilePath + ".design.cache";

                var ctx = new FreeBodySolver.Design.DesignCheckContext { Nodes = nodes, Lines = lines, Results = results, ProfileProps = profileProps, LineLoads = effLoads, NodeMap = nodeMap, AlternativeProfiles = libProfiles, NodeLoads = nodeLoads, DeflectionGroups = deflectionGroups, Dims = manualDims.Select(d => new DimSnapshot { A = d.A, B = d.B, Kind = (int)d.Kind, X = d.Offset.X, Y = d.Offset.Y }).ToList() };
                    FreeBodySolver.Design.IDesignCode dc = code;
                    frm = dc.CreateDesignCheckForm(ctx);
                }
                if (frm != null)
                {
                    using (frm)
                    {
                        var dcf = frm as FreeBodySolver.UI.DesignCheckForm;
                        if (exportPdf && dcf != null)
                        {
                            dcf.Opacity = 0; dcf.ShowInTaskbar = false;
                            dcf.Shown += (s, e) => { dcf.RunPdfExport(); dcf.Close(); };
                        }
                        var ecf = frm as FreeBodySolver.UI.EurocodeDesignCheckForm;
                        if (exportPdf && ecf != null)
                        {
                            ecf.Opacity = 0; ecf.ShowInTaskbar = false;
                            ecf.Shown += (s, e) => { ecf.RunPdfExport(); ecf.Close(); };
                        }
                        frm.ShowDialog(this);
                    }
                }
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void ShowCoordinateDialog(int nodeId)
        {
            if (!nodes.ContainsKey(nodeId)) return;
            var cur = nodes[nodeId];
            using (var f = new Form())
            {
                f.Text = $"Edit Coordinate - {nodeId}"; f.ClientSize = new Size(260, 110);
                var lblX = new Label { Text = "X:", Location = new Point(8, 10), AutoSize = true };
                var txtX = new TextBox { Location = new Point(40, 8), Width = 200, Text = cur.X.ToString(CultureInfo.CurrentCulture) };
                var lblY = new Label { Text = "Y:", Location = new Point(8, 40), AutoSize = true };
                var txtY = new TextBox { Location = new Point(40, 38), Width = 200, Text = cur.Y.ToString(CultureInfo.CurrentCulture) };
                var btnOk = new Button { Text = "OK", Location = new Point(40, 70), DialogResult = DialogResult.OK };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(140, 70), DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { lblX, txtX, lblY, txtY, btnOk, btnCancel }); f.AcceptButton = btnOk; f.CancelButton = btnCancel;
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    bool px = float.TryParse(txtX.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float nx);
                    bool py = float.TryParse(txtY.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float ny);
                    if (px && py)
                    {
                        SaveState();
                        nodes[nodeId] = new PointF(nx, ny); RefreshLists(); canvas.Invalidate();
                    }
                }
            }
        }

        private void CmbUnitSystem_SelectedIndexChanged(object sender, EventArgs e)
        {
            bool newIsImp = ((ComboBox)sender).SelectedIndex == 1;
            if (newIsImp != FemSolver.IsImperial)
            {
                SaveState();
                float lenMult = newIsImp ? 3.28084f : 0.3048f;
                float forceMult = newIsImp ? 0.224809f : 4.44822f;
                float lineForceMult = newIsImp ? 0.0685218f : 14.5939f;

                nodes = nodes.ToDictionary(k => k.Key, v => new PointF(v.Value.X * lenMult, v.Value.Y * lenMult));
                nodeLoads = nodeLoads.ToDictionary(k => k.Key, v => v.Value.Select(ld => new LoadEntry(ld.Value * forceMult, ld.Group, ld.Dir, ld.AddToMass)).ToList());
                lineLoads = lineLoads.ToDictionary(k => k.Key, v => v.Value.Select(ld => new LoadEntry(ld.Value * lineForceMult, ld.Group, ld.Dir, ld.AddToMass)).ToList());
                foreach (var ln in lines) { if (ln.Ly >= 0) ln.Ly *= lenMult; if (ln.Lz >= 0) ln.Lz *= lenMult; if (ln.Lt >= 0) ln.Lt *= lenMult; if (ln.LtBot >= 0) ln.LtBot *= lenMult; }
            }
            if (newIsImp) { NodeLoadUnit = "kip"; LineLoadUnit = "kip/ft"; FemSolver.E = 4176000; FemSolver.IsImperial = true; }
            else { NodeLoadUnit = "kN"; LineLoadUnit = "kN/m"; FemSolver.E = 2e8; FemSolver.IsImperial = false; }
            if (nodes.Count > 0 || lines.Count > 0) { RefreshLists(); ZoomExtent(); canvas.Invalidate(); }
            AppendLengthUnit(txtNodeX); AppendLengthUnit(txtNodeY);
        }

        private void BtnNewModel_Click(object sender, EventArgs e)
        {
            var dr = DialogResult.Yes;
            if (nodes.Count > 0 || lines.Count > 0)
            {
                var ask = MessageBox.Show("Mevcut model kapatılacak. Kaydetmek ister misiniz?", "Yeni Model", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (ask == DialogResult.Cancel) return;
                if (ask == DialogResult.Yes)
                {
                    BtnSaveModel_Click(sender, e);
                    if (string.IsNullOrEmpty(currentFilePath)) return;
                }
            }
            if (dr == DialogResult.Yes)
            {
                SaveState();
                currentFilePath = null; nodes.Clear(); lines.Clear(); supports.Clear(); nodeLoads.Clear(); lineLoads.Clear();
                selectedNodeIds.Clear(); selectedLineIds.Clear(); nextLineId = 1; vibSensors.Clear(); walkPaths.Clear();
                zoom = 50f; pan = new PointF(canvas.Width / 2f, canvas.Height / 2f);
                RefreshLists(); canvas.Invalidate();
            }
        }

        private void SavePreferences()
        {
            bool showDefl = chkShowDeflGroups == null || chkShowDeflGroups.Checked;
            try { File.WriteAllText("diagram_settings.txt", $"{chkShowNodeIds.Checked};{chkShowLineIds.Checked};{chkShowMinMax.Checked};{chkShowDimensions.Checked};{chkShowSectionInfo.Checked};{chkShowBuckling.Checked};{chkShowUniformLoads.Checked};{chkShowNodalLoads.Checked};{showDefl}"); } catch { }
        }

        private void LoadPreferences()
        {
            try
            {
                if (File.Exists("diagram_settings.txt"))
                {
                    var parts = File.ReadAllText("diagram_settings.txt").Split(';');
                    if (parts.Length >= 3)
                    {
                        chkShowNodeIds.Checked = bool.Parse(parts[0]);
                        chkShowLineIds.Checked = bool.Parse(parts[1]);
                        chkShowMinMax.Checked = bool.Parse(parts[2]);
                    }
                    if (parts.Length >= 4)
                    {
                        chkShowDimensions.Checked = bool.Parse(parts[3]);
                    }
                    if (parts.Length >= 5)
                    {
                        chkShowSectionInfo.Checked = bool.Parse(parts[4]);
                    }
                    if (parts.Length >= 6)
                    {
                        chkShowBuckling.Checked = bool.Parse(parts[5]);
                    }
                    if (parts.Length >= 7) chkShowUniformLoads.Checked = bool.Parse(parts[6]);
                    if (parts.Length >= 8) chkShowNodalLoads.Checked = bool.Parse(parts[7]);
                    if (parts.Length >= 9 && chkShowDeflGroups != null) chkShowDeflGroups.Checked = bool.Parse(parts[8]);
                }
            }
            catch { }
        }

        private void BtnImportDxf_Click(object sender, EventArgs e)
        {
            if (nodes.Count > 0 || lines.Count > 0)
            {
                var dr = MessageBox.Show("DXF içe aktarmak mevcut modeli tamamen silecektir. Devam?", "Uyarı", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (dr != DialogResult.Yes) return;
            }

            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "DXF Dosyaları (*.dxf)|*.dxf|Tüm Dosyalar (*.*)|*.*";

                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    SaveState();
                    bool success = DxfImporter.Import(ofd.FileName, out Dictionary<int, PointF> importedNodes, out List<Line> importedLines);

                    if (success)
                    {
                        nodes = importedNodes;
                        lines = importedLines;
                        supports.Clear(); nodeLoads.Clear(); lineLoads.Clear();
                        selectedNodeIds.Clear(); selectedLineIds.Clear();
                        nextLineId = lines.Count > 0 ? lines.Max(l => l.Id) + 1 : 1;
                        currentFilePath = null;
                        RefreshLists(); ZoomExtent(); canvas.Invalidate();
                        statusLabel.Text = $"DXF başarıyla yüklendi. Bulunan Düğüm: {nodes.Count}, Çizgi: {lines.Count}";
                    }
                    else
                    {
                        MessageBox.Show("DXF okunamadı. Yalnızca EXPLODE edilmiş LINE komutlarını destekler.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private string lastSolveKey;
        private Dictionary<string, (double[] U, double[] R)> lastResults;
        private AnalysisResultSet lastRs;

        private string BuildSolveKey()
        {
            var sb = new System.Text.StringBuilder();
            PerformSave(null, sb);
            string t = sb.ToString(); int i = t.IndexOf("[DIMS]", StringComparison.Ordinal);
            if (i >= 0) t = t.Substring(0, i);
            t += "|SEG" + GlobalSettings.Segments + "|COMBOS" + (FemSolver.IsEurocodeActive ? "EC" : "LRFD");
            try
            {
                var names = new HashSet<string>(lines.Select(l => l.SectionName).Where(n => !string.IsNullOrEmpty(n)));
                foreach (var p in SectionDatabase.LoadProfiles().Where(p => names.Contains(p.Name)).OrderBy(p => p.Name))
                    foreach (var pr in p.GetType().GetProperties())
                        if (pr.PropertyType.IsPrimitive || pr.PropertyType == typeof(string))
                            try { t += "|" + pr.Name + "=" + Convert.ToString(pr.GetValue(p, null), CultureInfo.InvariantCulture); } catch { }
            }
            catch { }
            return SolveCacheFile.Hash(t);
        }

        private void WriteSolveCache()
        {
            if (string.IsNullOrEmpty(currentFilePath) || lastResults == null || lastRs == null || lastSolveKey == null) return;
            if (BuildSolveKey() != lastSolveKey) return;
            SolveCacheFile.Save(currentFilePath + ".cache", lastSolveKey, lastResults, lastRs);
        }

        private void PerformSave(string filePath, System.Text.StringBuilder keyBuf = null)
        {
            try
            {
                using (TextWriter sw = keyBuf != null ? (TextWriter)new StringWriter(keyBuf, CultureInfo.InvariantCulture) : new StreamWriter(filePath))
                {
                    sw.WriteLine("[NODES]"); foreach (var kv in nodes) sw.WriteLine($"{kv.Key};{kv.Value.X.ToString(CultureInfo.InvariantCulture)};{kv.Value.Y.ToString(CultureInfo.InvariantCulture)}");
                    sw.WriteLine("[LINES]");
                    foreach (var ln in lines)
                    {
                        sw.WriteLine($"{ln.Id};{ln.A};{ln.B};{ln.SectionName};{ln.Orientation.ToString(CultureInfo.InvariantCulture)};{ln.SpringMA.ToString(CultureInfo.InvariantCulture)};{ln.SpringMB.ToString(CultureInfo.InvariantCulture)};{ln.Lf_crl_P.ToString(CultureInfo.InvariantCulture)};{ln.Lf_crd_P.ToString(CultureInfo.InvariantCulture)};{ln.Lf_crl_My.ToString(CultureInfo.InvariantCulture)};{ln.Lf_crd_My.ToString(CultureInfo.InvariantCulture)};{ln.Ly.ToString(CultureInfo.InvariantCulture)};{ln.Lz.ToString(CultureInfo.InvariantCulture)};{ln.Lt.ToString(CultureInfo.InvariantCulture)};{ln.Ky.ToString(CultureInfo.InvariantCulture)};{ln.Kz.ToString(CultureInfo.InvariantCulture)};{ln.Kt.ToString(CultureInfo.InvariantCulture)};{ln.MaterialName};{ln.Lf_crl_Mz.ToString(CultureInfo.InvariantCulture)};{ln.Lf_crd_Mz.ToString(CultureInfo.InvariantCulture)};{ln.LtBot.ToString(CultureInfo.InvariantCulture)};{ln.KtBot.ToString(CultureInfo.InvariantCulture)}");
                    }
                    sw.WriteLine("[SUPPORTS]"); foreach (var kv in supports) sw.WriteLine($"{kv.Key};{kv.Value.Tx};{kv.Value.Ty};{kv.Value.Rz};{kv.Value.Tz};{kv.Value.Rx};{kv.Value.Ry}");
                    sw.WriteLine("[NODELOADS]"); foreach (var kv in nodeLoads) foreach (var ld in kv.Value) sw.WriteLine($"{kv.Key};{ld.Value.ToString(CultureInfo.InvariantCulture)};{ld.Group};{ld.Dir.ToString()};{(ld.AddToMass ? 1 : 0)}");
                    sw.WriteLine("[LINELOADS]"); foreach (var kv in lineLoads) foreach (var ld in kv.Value) sw.WriteLine($"{kv.Key};{ld.Value.ToString(CultureInfo.InvariantCulture)};{ld.Group};{ld.Dir.ToString()};{(ld.AddToMass ? 1 : 0)}");
                    sw.WriteLine("[DIMS]"); foreach (var d in manualDims) sw.WriteLine($"{d.A};{d.B};{(int)d.Kind};{d.Offset.X.ToString("R", CultureInfo.InvariantCulture)};{d.Offset.Y.ToString("R", CultureInfo.InvariantCulture)}");
                    sw.WriteLine("[SENSORS]"); foreach (var vs in vibSensors) sw.WriteLine($"{vs.Name.Replace(';', ',')};{vs.NodeId};{vs.Direction}");
                    sw.WriteLine("[WALKPATHS]"); foreach (var wp in walkPaths) sw.WriteLine($"{wp.Name.Replace(';', ',')};{string.Join(",", wp.Pts)}");
                    sw.WriteLine("[DEFLGROUPS]");
                    foreach (var dg in deflectionGroups)
                    {
                        string off = dg.DimOffset.HasValue ? dg.DimOffset.Value.ToString("R", CultureInfo.InvariantCulture) : "";
                        string nm = (dg.Name ?? "").Replace(";", ",");
                        sw.WriteLine($"{dg.StartNode};{dg.EndNode};{(dg.Gravity ? 1 : 0)};{(dg.UseRatio ? 1 : 0)};{dg.Limit.ToString("R", CultureInfo.InvariantCulture)};{off};{nm};{dg.ServiceCombo ?? ""}");
                    }
                    sw.WriteLine("[CONNECTIONS]"); foreach (var kv in connectionTypes) if (!string.IsNullOrEmpty(kv.Value)) sw.WriteLine($"{kv.Key};{kv.Value}");
                }
                if (keyBuf == null) { statusLabel.Text = $"Model kaydedildi: {filePath}"; WriteSolveCache(); }
            }
            catch (Exception ex) { MessageBox.Show($"Kaydetme sırasında bir hata oluştu: {ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void BtnSaveModel_Click(object sender, EventArgs e) { if (!string.IsNullOrEmpty(currentFilePath)) PerformSave(currentFilePath); else BtnSaveAsModel_Click(sender, e); }

        private void BtnSaveAsModel_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "FreeBody Model Dosyası (*.fbm)|*.fbm|Tüm Dosyalar (*.*)|*.*"; sfd.Title = "Modeli Farklı Kaydet";
                if (sfd.ShowDialog() == DialogResult.OK) { currentFilePath = sfd.FileName; PerformSave(currentFilePath); }
            }
        }

        private void BtnLoadModel_Click(object sender, EventArgs e)
        {
            if (nodes.Count > 0 || lines.Count > 0)
            {
                var ask = MessageBox.Show("Mevcut model kapatılacak. Kaydetmek ister misiniz?", "Modeli Yükle", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (ask == DialogResult.Cancel) return;
                if (ask == DialogResult.Yes)
                {
                    BtnSaveModel_Click(sender, e);
                    if (string.IsNullOrEmpty(currentFilePath)) return;
                }
            }
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "FreeBody Model Dosyası (*.fbm)|*.fbm|Tüm Dosyalar (*.*)|*.*"; ofd.Title = "Modeli Yükle";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        SaveState();
                        nodes.Clear(); lines.Clear(); supports.Clear(); nodeLoads.Clear(); selectedLineIds.Clear();
                        lineLoads.Clear(); manualDims.Clear(); vibSensors.Clear(); walkPaths.Clear(); CancelDimMode();
                        deflectionGroups.Clear(); selectedDefl = null; deflDragging = false; deflDimHits.Clear(); SetDeflAddMode(false);
                        selectedNodeIds.Clear(); connectionTypes.Clear();
                        string currentSection = ""; int skippedLoads = 0;
                        using (StreamReader sr = new StreamReader(ofd.FileName))
                        {
                            string line;
                            while ((line = sr.ReadLine()) != null)
                            {
                                line = line.Trim(); if (string.IsNullOrEmpty(line)) continue; if (line.StartsWith("[")) { currentSection = line; continue; }
                                var parts = line.Split(';');
                                if (currentSection == "[NODES]") nodes[int.Parse(parts[0])] = new PointF(float.Parse(parts[1], CultureInfo.InvariantCulture), float.Parse(parts[2], CultureInfo.InvariantCulture));
                                else if (currentSection == "[LINES]")
                                {
                                    string sec = parts.Length > 3 ? parts[3] : ""; string matName = "";
                                    float orient = 0f; double sMA = -1; double sMB = -1;
                                    double crlP = 1.0, crdP = 1.0, crlMy = 1.0, crdMy = 1.0;
                                    double ly = -1.0, lz = -1.0, lt = -1.0; double ky = 1.0, kz = 1.0, kt = 1.0;
                                    double crlMz = 1.0, crdMz = 1.0; bool hasBot = false; double ltBot = 1.0, ktBot = 1.0;

                                    if (parts.Length > 4) float.TryParse(parts[4], NumberStyles.Any, CultureInfo.InvariantCulture, out orient);
                                    if (parts.Length > 6) { double.TryParse(parts[5], NumberStyles.Any, CultureInfo.InvariantCulture, out sMA); double.TryParse(parts[6], NumberStyles.Any, CultureInfo.InvariantCulture, out sMB); }
                                    if (parts.Length > 16)
                                    {
                                        double.TryParse(parts[7], NumberStyles.Any, CultureInfo.InvariantCulture, out crlP); double.TryParse(parts[8], NumberStyles.Any, CultureInfo.InvariantCulture, out crdP);
                                        double.TryParse(parts[9], NumberStyles.Any, CultureInfo.InvariantCulture, out crlMy); double.TryParse(parts[10], NumberStyles.Any, CultureInfo.InvariantCulture, out crdMy);
                                        double.TryParse(parts[11], NumberStyles.Any, CultureInfo.InvariantCulture, out ly); double.TryParse(parts[12], NumberStyles.Any, CultureInfo.InvariantCulture, out lz);
                                        double.TryParse(parts[13], NumberStyles.Any, CultureInfo.InvariantCulture, out lt); double.TryParse(parts[14], NumberStyles.Any, CultureInfo.InvariantCulture, out ky);
                                        double.TryParse(parts[15], NumberStyles.Any, CultureInfo.InvariantCulture, out kz); double.TryParse(parts[16], NumberStyles.Any, CultureInfo.InvariantCulture, out kt);
                                    }
                                    if (parts.Length > 17) matName = parts[17];
                                    if (parts.Length > 18) double.TryParse(parts[18], NumberStyles.Any, CultureInfo.InvariantCulture, out crlMz);
                                    if (parts.Length > 19) double.TryParse(parts[19], NumberStyles.Any, CultureInfo.InvariantCulture, out crdMz);

                                    var loadedLine = new Line(int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2]), sec, orient, sMA, sMB, crlP, crdP, crlMy, crdMy, ly, lz, lt, ky, kz, kt, matName) { Lf_crl_Mz = crlMz, Lf_crd_Mz = crdMz };
                                    if (parts.Length > 21) { hasBot = double.TryParse(parts[20], NumberStyles.Any, CultureInfo.InvariantCulture, out ltBot) & double.TryParse(parts[21], NumberStyles.Any, CultureInfo.InvariantCulture, out ktBot); }
                                    loadedLine.LtBot = hasBot ? ltBot : lt; loadedLine.KtBot = hasBot ? ktBot : kt;
                                    lines.Add(loadedLine);
                                }
                                else if (currentSection == "[SENSORS]")
                                {
                                    if (parts.Length >= 3) vibSensors.Add(new FreeBodySolver.Core.VibrationSensor { Name = parts[0], NodeId = int.Parse(parts[1]), Direction = parts[2] });
                                }
                                else if (currentSection == "[WALKPATHS]")
                                {
                                    if (parts.Length >= 2) { var wp = new FreeBodySolver.UI.WalkSimForm.WalkPath { Name = parts[0] }; foreach (var t in parts[1].Split(',')) if (int.TryParse(t, out int pn)) wp.Pts.Add(pn); if (wp.Pts.Count >= 2) walkPaths.Add(wp); }
                                }
                                else if (currentSection == "[DEFLGROUPS]")
                                {
                                    if (parts.Length >= 8)
                                    {
                                        var dg = new DeflectionGroup { StartNode = int.Parse(parts[0]), EndNode = int.Parse(parts[1]), Gravity = parts[2] == "1", UseRatio = parts[3] == "1", Limit = double.Parse(parts[4], CultureInfo.InvariantCulture), Name = parts[6], ServiceCombo = string.Join(";", parts.Skip(7)) };
                                        if (double.TryParse(parts[5], NumberStyles.Any, CultureInfo.InvariantCulture, out double off)) dg.DimOffset = off;
                                        deflectionGroups.Add(dg);
                                    }
                                }
                                else if (currentSection == "[CONNECTIONS]")
                                {
                                    if (parts.Length >= 2 && int.TryParse(parts[0], out int cLn)) connectionTypes[cLn] = string.Join(";", parts.Skip(1));
                                }
                                else if (currentSection == "[DIMS]") { if (parts.Length >= 5) manualDims.Add(new ManualDim { A = int.Parse(parts[0]), B = int.Parse(parts[1]), Kind = (DimKind)int.Parse(parts[2]), Offset = new PointF(float.Parse(parts[3], CultureInfo.InvariantCulture), float.Parse(parts[4], CultureInfo.InvariantCulture)) }); }                                else if (currentSection == "[SUPPORTS]")
                                {
                                    int nid = int.Parse(parts[0]);

                                    // Yeni Format (6 adet Bool değeri içerir)
                                    if (parts.Length == 7)
                                    {
                                        supports[nid] = new SupportCondition(
                                            bool.Parse(parts[1]), bool.Parse(parts[2]), bool.Parse(parts[3]),
                                            bool.Parse(parts[4]), bool.Parse(parts[5]), bool.Parse(parts[6])
                                        );
                                    }
                                    // Eski Format (Geriye Dönük Uyumluluk - "Pin", "Fixed" gibi metinler içerir)
                                    else if (parts.Length == 2)
                                    {
                                        string oldType = parts[1];
                                        if (oldType == "Pin") supports[nid] = new SupportCondition(true, true, false, false, false, false);
                                        else if (oldType == "RollerY") supports[nid] = new SupportCondition(false, true, false, false, false, false);
                                        else if (oldType == "RollerX") supports[nid] = new SupportCondition(true, false, false, false, false, false);
                                        else if (oldType == "Fixed") supports[nid] = new SupportCondition(true, true, true, true, true, true);
                                    }
                                }
                                else if (currentSection == "[NODELOADS]") { int nid = int.Parse(parts[0]); if (!FreeBodySolver.Solver.LoadResolver.TryParseDirection(parts[3], out LoadDirection nDir)) { skippedLoads++; continue; } if (!nodeLoads.ContainsKey(nid)) nodeLoads[nid] = new List<LoadEntry>(); nodeLoads[nid].Add(new LoadEntry(float.Parse(parts[1], CultureInfo.InvariantCulture), parts[2] == "Live Load" ? "Live Load 1" : parts[2], nDir, parts.Length > 4 && parts[4] == "1")); }
                                else if (currentSection == "[LINELOADS]") { int lid = int.Parse(parts[0]); if (!FreeBodySolver.Solver.LoadResolver.TryParseDirection(parts[3], out LoadDirection lDir)) { skippedLoads++; continue; } if (!lineLoads.ContainsKey(lid)) lineLoads[lid] = new List<LoadEntry>(); lineLoads[lid].Add(new LoadEntry(float.Parse(parts[1], CultureInfo.InvariantCulture), parts[2] == "Live Load" ? "Live Load 1" : parts[2], lDir, parts.Length > 4 && parts[4] == "1")); }
                            }
                        }
                        if (skippedLoads > 0) MessageBox.Show(skippedLoads + " adet duzlem disi (Lokal Y) yuk desteklenmedigi icin yuklenmedi.", "Uyari", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        currentFilePath = ofd.FileName; nextLineId = lines.Count > 0 ? lines.Max(l => l.Id) + 1 : 1;
                        foreach (var dg in deflectionGroups) dg.RefreshInternalNodes(nodes);
                        InvalidateProfileCache();
                        lastResults = null; lastRs = null; lastSolveKey = null;
                        try
                        {
                            string lk = BuildSolveKey();
                            if (SolveCacheFile.TryLoad(currentFilePath + ".cache", lk, out var lRes, out var lRs))
                            {
                                lastResults = lRes; lastRs = lRs; lastSolveKey = lk; AnalysisResultCache.Current = lRs;
                                SetAnalyzedState(true);
                                statusLabel.Text = "Önbellekteki çözüm yüklendi.";
                            }
                        }
                        catch { }
                        RefreshLists(); ZoomExtent();
                    }
                    catch (Exception ex) { MessageBox.Show($"Yükleme sırasında bir hata oluştu: {ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                }
            }
        }

        private PointF WorldToPixel(PointF world) { return new PointF(pan.X + world.X * zoom, pan.Y - world.Y * zoom); }
        private PointF PixelToWorld(PointF pixel) { return new PointF((pixel.X - pan.X) / zoom, (pan.Y - pixel.Y) / zoom); }
        private float Distance(PointF p1, PointF p2) { float dx = p2.X - p1.X; float dy = p2.Y - p1.Y; return (float)Math.Sqrt(dx * dx + dy * dy); }

        private float DistancePointToSegment(PointF pt, PointF p1, PointF p2)
        {
            float l2 = (p1.X - p2.X) * (p1.X - p2.X) + (p1.Y - p2.Y) * (p1.Y - p2.Y);
            if (l2 == 0) return Distance(pt, p1);
            float t = Math.Max(0, Math.Min(1, ((pt.X - p1.X) * (p2.X - p1.X) + (pt.Y - p1.Y) * (p2.Y - p1.Y)) / l2));
            PointF projection = new PointF(p1.X + t * (p2.X - p1.X), p1.Y + t * (p2.Y - p1.Y));
            return Distance(pt, projection);
        }

        private int FindNodeAt(Point pt)
        {
            float hitTolerance = NodeRadius + 4f; PointF clickPt = new PointF(pt.X, pt.Y);
            foreach (var kv in nodes) if (Distance(clickPt, WorldToPixel(kv.Value)) <= hitTolerance) return kv.Key;
            return -1;
        }

        private int FindLineAt(Point pt)
        {
            float hitTolerance = 5f; PointF clickPt = new PointF(pt.X, pt.Y);
            for (int i = 0; i < lines.Count; i++)
            {
                var ln = lines[i]; if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                if (DistancePointToSegment(clickPt, WorldToPixel(nodes[ln.A]), WorldToPixel(nodes[ln.B])) <= hitTolerance) return i;
            }
            return -1;
        }

        private void ZoomExtent_Click(object sender, EventArgs e) { ZoomExtent(); canvas.Invalidate(); }

        private void ZoomExtent()
        {
            if (nodes.Count == 0) return;
            var w = canvas.ClientSize.Width > 0 ? canvas.ClientSize.Width : 800;
            var h = canvas.ClientSize.Height > 0 ? canvas.ClientSize.Height : 600;
            float margin = 80f;
            float minX = nodes.Values.Min(v => v.X); float maxX = nodes.Values.Max(v => v.X);
            float minY = nodes.Values.Min(v => v.Y); float maxY = nodes.Values.Max(v => v.Y);
            if (Math.Abs(maxX - minX) < 1e-6f) { minX -= 1; maxX += 1; }
            if (Math.Abs(maxY - minY) < 1e-6f) { minY -= 1; maxY += 1; }
            float sx = (w - 2 * margin) / (maxX - minX); float sy = (h - 2 * margin) / (maxY - minY);
            zoom = Math.Max(0.01f, Math.Min(sx, sy));
            float cx = (minX + maxX) / 2f; float cy = (minY + maxY) / 2f;
            pan = new PointF(w / 2f - cx * zoom, h / 2f + cy * zoom);
        }

        private void Canvas_MouseDown(object sender, MouseEventArgs e)
        {
            var pt = e.Location;
            if (e.Button == MouseButtons.Middle) { isPanning = true; lastPanPoint = e.Location; canvas.Cursor = Cursors.Hand; return; }
            if (dimMode != null) { HandleDimClick(e); return; }
            if (deflAddMode) { HandleDeflClick(e); return; }
            if (addNodeOnLineMode) { if (e.Button == MouseButtons.Right) SetAddNodeOnLineMode(false); return; }
            int nodeHit = FindNodeAt(pt); int lineHit = FindLineAt(pt);

            if (addLineMode)
            {
                if (e.Button == MouseButtons.Left && nodeHit >= 0)
                {
                    if (addLineFirstNode == -1) addLineFirstNode = nodeHit;
                    else
                    {
                        if (addLineFirstNode != nodeHit && !lines.Any(t => (t.A == addLineFirstNode && t.B == nodeHit) || (t.A == nodeHit && t.B == addLineFirstNode)))
                        {
                            SaveState(); AddLineSplitByNodes(addLineFirstNode, nodeHit, 0f);
                        }
                        addLineFirstNode = -1; RefreshLists(); canvas.Invalidate();
                    }
                }
                else if (e.Button == MouseButtons.Left && addLineFirstNode != -1 && addSnapKind != 0 && addSnapLine >= 0 && addSnapLine < lines.Count)
                {
                    SaveState();
                    int newId = nodes.Count == 0 ? 1 : nodes.Keys.Max() + 1;
                    nodes[newId] = addSnapWorld;
                    SplitLineAtNode(addSnapLine, newId);
                    AddLineSplitByNodes(addLineFirstNode, newId, 0f);
                    addLineFirstNode = -1; addSnapKind = 0; addSnapLine = -1;
                    RefreshLists(); canvas.Invalidate();
                }
                else if (e.Button == MouseButtons.Right) { addLineMode = false; addLineFirstNode = -1; btnAddLineBySelect.Text = "Add Line (select)"; canvas.Invalidate(); }
                return;
            }

            if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right)
            {
                var deflHit = nodeHit < 0 ? FindDeflDimAt(e.Location) : null;
                if (deflHit != null)
                {
                    selectedDefl = deflHit; selectedDims.Clear();
                    selectedNodeIds.Clear(); selectedLineIds.Clear(); SyncListSelections();
                    if (e.Button == MouseButtons.Left && e.Clicks >= 2) { deflDragging = false; canvas.Capture = false; canvas.Invalidate(); BeginInvoke(new Action(OpenDeflectionGroupsForm)); return; }
                    if (e.Button == MouseButtons.Left) { SaveViewState(); deflDragging = true; }
                    else
                    {
                        var cms = new ContextMenuStrip();
                        cms.Items.Add("Otomatik Konum", null, (s2, e2) => { SaveViewState(); deflHit.DimOffset = null; canvas.Invalidate(); });
                        cms.Items.Add("Duzenle...", null, (s2, e2) => OpenDeflectionGroupsForm());
                        cms.Items.Add("Sil", null, (s2, e2) => { SaveViewState(); deflectionGroups.Remove(deflHit); selectedDefl = null; canvas.Invalidate(); });
                        cms.Show(canvas, e.Location);
                    }
                    canvas.Invalidate();
                    return;
                }
                if (selectedDefl != null) { selectedDefl = null; canvas.Invalidate(); }
                int dimHit = nodeHit < 0 ? FindDimAt(e.Location) : -1;
                if (dimHit >= 0)
                {
                    var hitDim = manualDims[dimHit];
                    bool ctrlK = (ModifierKeys & Keys.Control) == Keys.Control, shiftK = (ModifierKeys & Keys.Shift) == Keys.Shift;
                    if (ctrlK) selectedDims.Add(hitDim);
                    else if (shiftK) selectedDims.Remove(hitDim);
                    else if (!selectedDims.Contains(hitDim)) { selectedDims.Clear(); selectedDims.Add(hitDim); }
                    selectedNodeIds.Clear(); selectedLineIds.Clear(); SyncListSelections();
                    dimDragLast = PixelToWorld(e.Location);
                    if (e.Button == MouseButtons.Left && !ctrlK && !shiftK) { SaveState(); dimDragging = true; }
                    else
                    {
                        var cms = new ContextMenuStrip();
                        cms.Items.Add("Olcuyu Sil", null, (s2, e2) => DeleteSelectedDim());
                        cms.Show(canvas, e.Location);
                    }
                    canvas.Invalidate();
                    return;
                }
                if (selectedDims.Count > 0 && (ModifierKeys & (Keys.Control | Keys.Shift)) == 0) { selectedDims.Clear(); canvas.Invalidate(); }
            }

            if (e.Button == MouseButtons.Left)
            {
                if (nodeHit >= 0)
                {
                    if ((ModifierKeys & Keys.Control) == Keys.Control) selectedNodeIds.Add(nodeHit);
                    else if ((ModifierKeys & Keys.Shift) == Keys.Shift) selectedNodeIds.Remove(nodeHit);
                    else { selectedNodeIds.Clear(); selectedNodeIds.Add(nodeHit); }
                    selectedLineIds.Clear(); SyncListSelections();
                }
                else if (lineHit >= 0)
                {
                    var lineId = lines[lineHit].Id;
                    if ((ModifierKeys & Keys.Control) == Keys.Control) selectedLineIds.Add(lineId);
                    else if ((ModifierKeys & Keys.Shift) == Keys.Shift) selectedLineIds.Remove(lineId);
                    else { selectedLineIds.Clear(); selectedLineIds.Add(lineId); }
                    selectedNodeIds.Clear(); SyncListSelections();
                }
                else
                {
                    isBoxSelecting = true; boxStartPoint = e.Location; boxCurrentPoint = e.Location;
                    if ((ModifierKeys & Keys.Control) != Keys.Control && (ModifierKeys & Keys.Shift) != Keys.Shift)
                    {
                        selectedNodeIds.Clear(); selectedLineIds.Clear(); SyncListSelections();
                    }
                }
                canvas.Invalidate();
            }
            else if (e.Button == MouseButtons.Right)
            {
                if (nodeHit >= 0)
                {
                    if (!selectedNodeIds.Contains(nodeHit)) { selectedNodeIds.Clear(); selectedNodeIds.Add(nodeHit); }
                    selectedLineIds.Clear(); SyncListSelections();
                    EnsureNodeContextMenu(); nodeContextMenu.Show(canvas, e.Location);
                }
                else if (lineHit >= 0)
                {
                    var lineId = lines[lineHit].Id;
                    if (!selectedLineIds.Contains(lineId)) { selectedLineIds.Clear(); selectedLineIds.Add(lineId); }
                    selectedNodeIds.Clear(); SyncListSelections();
                    EnsureLineContextMenu(); lineContextMenu.Show(canvas, e.Location);
                }
                else { selectedNodeIds.Clear(); selectedLineIds.Clear(); SyncListSelections(); }
                canvas.Invalidate();
            }
        }

        private void Canvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (isPanning) { pan = new PointF(pan.X + e.Location.X - lastPanPoint.X, pan.Y + e.Location.Y - lastPanPoint.Y); lastPanPoint = e.Location; canvas.Invalidate(); return; }
            if (isBoxSelecting) { boxCurrentPoint = e.Location; canvas.Invalidate(); return; }
            if (deflDragging && selectedDefl != null && deflDimHits.TryGetValue(selectedDefl, out PointF[] dh))
            {
                float o = (e.X - dh[2].X) * dh[3].X + (e.Y - dh[2].Y) * dh[3].Y;
                selectedDefl.DimOffset = o / zoom;
                canvas.Cursor = Cursors.SizeAll; canvas.Invalidate(); return;
            }
            if (dimDragging && selectedDims.Count > 0) { var cur = PixelToWorld(e.Location); foreach (var sd in selectedDims) sd.Offset = new PointF(sd.Offset.X + cur.X - dimDragLast.X, sd.Offset.Y + cur.Y - dimDragLast.Y); dimDragLast = cur; canvas.Cursor = Cursors.SizeAll; canvas.Invalidate(); return; }
            if (deflAddMode) { deflMouse = e.Location; deflHoverNode = FindNodeAt(e.Location); canvas.Cursor = Cursors.Cross; canvas.Invalidate(); return; }
            if (dimMode != null) { dimHover = e.Location; dimHoverNode = FindNodeAt(e.Location); canvas.Cursor = Cursors.Cross; canvas.Invalidate(); return; }
            if (addNodeOnLineMode) { UpdateNodeOnLineHover(e.Location); canvas.Cursor = Cursors.Cross; return; }
            if (addLineMode) { UpdateAddLineHover(e.Location); return; }
            canvas.Cursor = (FindNodeAt(e.Location) >= 0) ? Cursors.Hand : Cursors.Cross;
        }

        private void Canvas_MouseUp(object sender, MouseEventArgs e)
        {
            if (isPanning && e.Button == MouseButtons.Middle) { isPanning = false; canvas.Cursor = Cursors.Default; }
            if (deflDragging) { deflDragging = false; canvas.Cursor = Cursors.Cross; }
            if (dimDragging) { dimDragging = false; canvas.Cursor = Cursors.Cross; }
            if (isBoxSelecting)
            {
                isBoxSelecting = false;
                Rectangle rect = new Rectangle(Math.Min(boxStartPoint.X, boxCurrentPoint.X), Math.Min(boxStartPoint.Y, boxCurrentPoint.Y), Math.Abs(boxStartPoint.X - boxCurrentPoint.X), Math.Abs(boxStartPoint.Y - boxCurrentPoint.Y));
                bool isCrossing = boxCurrentPoint.X < boxStartPoint.X;
                if (nodes.Count > 0 && (rect.Width > 3 || rect.Height > 3))
                {
                    foreach (var kv in nodes) { if (rect.Contains(Point.Round(WorldToPixel(kv.Value)))) { if ((ModifierKeys & Keys.Shift) == Keys.Shift) selectedNodeIds.Remove(kv.Key); else selectedNodeIds.Add(kv.Key); } }
                    foreach (var ln in lines)
                    {
                        if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                        var p1 = WorldToPixel(nodes[ln.A]); var p2 = WorldToPixel(nodes[ln.B]);
                        bool isSel = isCrossing ? LineIntersectsRect(p1, p2, rect) : rect.Contains(Point.Round(p1)) && rect.Contains(Point.Round(p2));
                        if (isSel) { if ((ModifierKeys & Keys.Shift) == Keys.Shift) selectedLineIds.Remove(ln.Id); else selectedLineIds.Add(ln.Id); }
                    }
                }
                if (rect.Width > 3 || rect.Height > 3)
                {
                    foreach (var d in manualDims)
                    {
                        if (!nodes.ContainsKey(d.A) || !nodes.ContainsKey(d.B)) continue;
                        GetDimLine(nodes[d.A], nodes[d.B], WorldToPixel(d.Offset), d.Kind, out PointF a2, out PointF b2);
                        bool inSel = isCrossing ? LineIntersectsRect(a2, b2, rect) : rect.Contains(Point.Round(a2)) && rect.Contains(Point.Round(b2));
                        if (inSel) { if ((ModifierKeys & Keys.Shift) == Keys.Shift) selectedDims.Remove(d); else selectedDims.Add(d); }
                    }
                }
                SyncListSelections(); canvas.Invalidate();
            }
        }

        private enum DimKind { Horizontal, Vertical, Aligned }
        private class ManualDim { public int A, B; public DimKind Kind; public PointF Offset; }
        private readonly List<ManualDim> manualDims = new List<ManualDim>();
        private readonly List<FreeBodySolver.Core.VibrationSensor> vibSensors = new List<FreeBodySolver.Core.VibrationSensor>();
        private readonly List<FreeBodySolver.UI.WalkSimForm.WalkPath> walkPaths = new List<FreeBodySolver.UI.WalkSimForm.WalkPath>();
        private DimKind? dimMode = null;
        private int dimFirst = -1, dimSecond = -1;
        private Point dimHover;

        private void BtnDimH_Click(object sender, EventArgs e) { ToggleDimMode(DimKind.Horizontal); }
        private void BtnDimV_Click(object sender, EventArgs e) { ToggleDimMode(DimKind.Vertical); }
        private void BtnDimA_Click(object sender, EventArgs e) { ToggleDimMode(DimKind.Aligned); }

        private void ToggleDimMode(DimKind kind)
        {
            if (dimMode == kind) { CancelDimMode(); return; }
            addLineMode = false; addLineFirstNode = -1; SetAddNodeOnLineMode(false);
            dimMode = kind; dimFirst = -1; dimSecond = -1;
            UpdateDimButtons();
            statusLabel.Text = "Olcu: ilk dugumu secin (ESC / sag tik: iptal).";
            canvas.Focus(); canvas.Invalidate();
        }

        private void CancelDimMode()
        {
            dimMode = null; dimFirst = -1; dimSecond = -1;
            UpdateDimButtons();
            if (canvas != null) canvas.Invalidate();
        }

        private void UpdateDimButtons()
        {
            if (btnDimH == null) return;
            btnDimH.BackColor = dimMode == DimKind.Horizontal ? Color.Gold : SystemColors.Control;
            btnDimV.BackColor = dimMode == DimKind.Vertical ? Color.Gold : SystemColors.Control;
            btnDimA.BackColor = dimMode == DimKind.Aligned ? Color.Gold : SystemColors.Control;
        }

        private void HandleDimClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { CancelDimMode(); return; }
            if (e.Button != MouseButtons.Left) return;
            if (dimFirst < 0)
            {
                int h = FindNodeAt(e.Location);
                if (h >= 0) { dimFirst = h; statusLabel.Text = "Olcu: ikinci dugumu secin."; }
            }
            else if (dimSecond < 0)
            {
                int h = FindNodeAt(e.Location);
                if (h >= 0 && h != dimFirst) { dimSecond = h; statusLabel.Text = "Olcu: olcu cizgisinin konumunu tiklayin."; }
            }
            else
            {
                SaveState();
                manualDims.Add(new ManualDim { A = dimFirst, B = dimSecond, Kind = dimMode.Value, Offset = PixelToWorld(e.Location) });
                dimFirst = -1; dimSecond = -1;
                statusLabel.Text = "Olcu eklendi. Yeni olcu icin ilk dugumu secin (ESC: cikis).";
            }
            canvas.Invalidate();
        }

        private readonly HashSet<ManualDim> selectedDims = new HashSet<ManualDim>();
        private PointF dimDragLast;
        private int dimHoverNode = -1;
        private bool dimDragging = false;

        private void GetDimLine(PointF wa, PointF wb, PointF off, DimKind kind, out PointF a2, out PointF b2)
        {
            PointF a = WorldToPixel(wa), b = WorldToPixel(wb);
            if (kind == DimKind.Horizontal) { a2 = new PointF(a.X, off.Y); b2 = new PointF(b.X, off.Y); }
            else if (kind == DimKind.Vertical) { a2 = new PointF(off.X, a.Y); b2 = new PointF(off.X, b.Y); }
            else
            {
                float dx = b.X - a.X, dy = b.Y - a.Y; float L = (float)Math.Sqrt(dx * dx + dy * dy);
                if (L < 1e-3f) { a2 = a; b2 = b; return; }
                float nx = -dy / L, ny = dx / L;
                float dist = (off.X - a.X) * nx + (off.Y - a.Y) * ny;
                a2 = new PointF(a.X + nx * dist, a.Y + ny * dist); b2 = new PointF(b.X + nx * dist, b.Y + ny * dist);
            }
        }

        private int FindDimAt(Point pt)
        {
            for (int i = manualDims.Count - 1; i >= 0; i--)
            {
                var d = manualDims[i];
                if (!nodes.ContainsKey(d.A) || !nodes.ContainsKey(d.B)) continue;
                GetDimLine(nodes[d.A], nodes[d.B], WorldToPixel(d.Offset), d.Kind, out PointF a2, out PointF b2);
                if (DistancePointToSegment(pt, a2, b2) <= 6f) return i;
            }
            return -1;
        }

        private void DeleteSelectedDim()
        {
            if (selectedDims.Count == 0) return;
            SaveState();
            manualDims.RemoveAll(x => selectedDims.Contains(x));
            selectedDims.Clear(); dimDragging = false; canvas.Invalidate();
        }

        private void DrawManualDims(Graphics g)
        {
            string unit = FemSolver.IsImperial ? "ft" : "m";
            for (int i = 0; i < manualDims.Count; i++)
            {
                var d = manualDims[i];
                if (!nodes.ContainsKey(d.A) || !nodes.ContainsKey(d.B)) continue;
                DrawOneDim(g, nodes[d.A], nodes[d.B], WorldToPixel(d.Offset), d.Kind, unit, selectedDims.Contains(d) ? Color.Red : Color.DarkSlateBlue);
                if (selectedDims.Contains(d))
                {
                    GetDimLine(nodes[d.A], nodes[d.B], WorldToPixel(d.Offset), d.Kind, out PointF h1, out PointF h2);
                    g.FillRectangle(Brushes.Red, h1.X - 3, h1.Y - 3, 6, 6);
                    g.FillRectangle(Brushes.Red, h2.X - 3, h2.Y - 3, 6, 6);
                }
            }
            if (dimMode != null)
            {
                using (var red = new Pen(Color.Red, 2f))
                {
                    foreach (int id in new[] { dimHoverNode, dimFirst, dimSecond })
                    {
                        if (id < 0 || !nodes.ContainsKey(id)) continue;
                        var p = WorldToPixel(nodes[id]); float r = NodeRadius + 3f;
                        g.DrawEllipse(red, p.X - r, p.Y - r, 2 * r, 2 * r);
                    }
                }
            }
            if (dimMode != null && dimFirst >= 0 && nodes.ContainsKey(dimFirst))
            {
                var pa = WorldToPixel(nodes[dimFirst]);
                if (dimSecond < 0) { using (var pen = new Pen(Color.Orange, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash }) g.DrawLine(pen, pa, dimHover); }
                else if (nodes.ContainsKey(dimSecond)) DrawOneDim(g, nodes[dimFirst], nodes[dimSecond], dimHover, dimMode.Value, unit, Color.Orange);
            }
        }

        private void DrawOneDim(Graphics g, PointF wa, PointF wb, PointF off, DimKind kind, string unit, Color color)
        {
            PointF a = WorldToPixel(wa), b = WorldToPixel(wb);
            PointF a2, b2; double value;
            if (kind == DimKind.Horizontal) { a2 = new PointF(a.X, off.Y); b2 = new PointF(b.X, off.Y); value = Math.Abs(wb.X - wa.X); }
            else if (kind == DimKind.Vertical) { a2 = new PointF(off.X, a.Y); b2 = new PointF(off.X, b.Y); value = Math.Abs(wb.Y - wa.Y); }
            else
            {
                float dx = b.X - a.X, dy = b.Y - a.Y; float L = (float)Math.Sqrt(dx * dx + dy * dy);
                if (L < 1e-3f) return;
                float nx = -dy / L, ny = dx / L;
                float dist = (off.X - a.X) * nx + (off.Y - a.Y) * ny;
                a2 = new PointF(a.X + nx * dist, a.Y + ny * dist); b2 = new PointF(b.X + nx * dist, b.Y + ny * dist);
                value = Math.Sqrt((wb.X - wa.X) * (wb.X - wa.X) + (wb.Y - wa.Y) * (wb.Y - wa.Y));
            }
            using (var pen = new Pen(color, 1f))
            {
                PointF[] src = { a, b }; PointF[] dst = { a2, b2 };
                for (int i = 0; i < 2; i++)
                {
                    float ex = dst[i].X - src[i].X, ey = dst[i].Y - src[i].Y; float el = (float)Math.Sqrt(ex * ex + ey * ey);
                    if (el < 1e-3f) continue;
                    float ux = ex / el, uy = ey / el;
                    g.DrawLine(pen, src[i].X + ux * 4f, src[i].Y + uy * 4f, dst[i].X + ux * 5f, dst[i].Y + uy * 5f);
                }
                g.DrawLine(pen, a2, b2);
                float tick = 4f;
                g.DrawLine(pen, a2.X - tick, a2.Y + tick, a2.X + tick, a2.Y - tick);
                g.DrawLine(pen, b2.X - tick, b2.Y + tick, b2.X + tick, b2.Y - tick);
            }
            string t = $"{value:0.##} {unit}";
            var sz = g.MeasureString(t, this.Font);
            var mid = new PointF((a2.X + b2.X) / 2f, (a2.Y + b2.Y) / 2f);
            var st = g.Save();
            g.TranslateTransform(mid.X, mid.Y);
            if (kind == DimKind.Vertical) g.RotateTransform(-90f);
            else if (kind == DimKind.Aligned)
            {
                float ang = (float)(Math.Atan2(b2.Y - a2.Y, b2.X - a2.X) * 180.0 / Math.PI);
                if (ang > 90f) ang -= 180f; else if (ang < -90f) ang += 180f;
                g.RotateTransform(ang);
            }
            using (var br = new SolidBrush(color)) g.DrawString(t, this.Font, br, -sz.Width / 2f, -sz.Height - 1f);
            g.Restore(st);
        }

        private void DrawSupportDimensions(Graphics g)
        {
            var pts = supports.Keys.Where(id => nodes.ContainsKey(id)).Select(id => nodes[id]).ToList();
            if (pts.Count < 2) return;
            string unitStr = FemSolver.IsImperial ? "ft" : "m";
            float offset = 28f * 3f;
            float tick = 4f;
            var pxPts = pts.Select(WorldToPixel).ToList();
            float maxY = pxPts.Max(p => p.Y) + offset;
            float maxX = pxPts.Max(p => p.X) + offset;

            using (var pen = new Pen(Color.DimGray, 1f))
            {
                var xs = pts.Select(p => p.X).Distinct().OrderBy(v => v).ToList();
                for (int i = 0; i < xs.Count - 1; i++)
                {
                    float d = xs[i + 1] - xs[i];
                    if (d < 1e-3f) continue;
                    var a = pts.Where(p => p.X == xs[i]).Select(WorldToPixel).OrderByDescending(p => p.Y).First();
                    var b = pts.Where(p => p.X == xs[i + 1]).Select(WorldToPixel).OrderByDescending(p => p.Y).First();
                    g.DrawLine(pen, a.X, a.Y + 12f, a.X, maxY + 5f);
                    g.DrawLine(pen, b.X, b.Y + 12f, b.X, maxY + 5f);
                    g.DrawLine(pen, a.X, maxY, b.X, maxY);
                    g.DrawLine(pen, a.X - tick, maxY + tick, a.X + tick, maxY - tick);
                    g.DrawLine(pen, b.X - tick, maxY + tick, b.X + tick, maxY - tick);
                    string t = $"{d:0.##} {unitStr}";
                    var sz = g.MeasureString(t, this.Font);
                    g.DrawString(t, this.Font, Brushes.DimGray, (a.X + b.X) / 2f - sz.Width / 2f, maxY - sz.Height - 1f);
                }
                var ys = pts.Select(p => p.Y).Distinct().OrderBy(v => v).ToList();
                for (int i = 0; i < ys.Count - 1; i++)
                {
                    float d = ys[i + 1] - ys[i];
                    if (d < 1e-3f) continue;
                    var a = pts.Where(p => p.Y == ys[i]).Select(WorldToPixel).OrderByDescending(p => p.X).First();
                    var b = pts.Where(p => p.Y == ys[i + 1]).Select(WorldToPixel).OrderByDescending(p => p.X).First();
                    g.DrawLine(pen, a.X + 12f, a.Y, maxX + 5f, a.Y);
                    g.DrawLine(pen, b.X + 12f, b.Y, maxX + 5f, b.Y);
                    g.DrawLine(pen, maxX, a.Y, maxX, b.Y);
                    g.DrawLine(pen, maxX - tick, a.Y + tick, maxX + tick, a.Y - tick);
                    g.DrawLine(pen, maxX - tick, b.Y + tick, maxX + tick, b.Y - tick);
                    string t = $"{d:0.##} {unitStr}";
                    var sz = g.MeasureString(t, this.Font);
                    g.DrawString(t, this.Font, Brushes.DimGray, maxX + 4f, (a.Y + b.Y) / 2f - sz.Height / 2f);
                }
            }
        }

        private bool LineIntersectsRect(PointF p1, PointF p2, Rectangle r)
        {
            if (r.Contains(Point.Round(p1)) || r.Contains(Point.Round(p2))) return true;
            float t0 = 0f, t1 = 1f;
            float dx = p2.X - p1.X, dy = p2.Y - p1.Y;
            float[] pp = { -dx, dx, -dy, dy };
            float[] qq = { p1.X - r.Left, r.Right - p1.X, p1.Y - r.Top, r.Bottom - p1.Y };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(pp[i]) < 1e-9f) { if (qq[i] < 0) return false; }
                else
                {
                    float t = qq[i] / pp[i];
                    if (pp[i] < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
                    else { if (t < t0) return false; if (t < t1) t1 = t; }
                }
            }
            return true;
        }

        private Dictionary<string, SectionProfile> profileCache = new Dictionary<string, SectionProfile>();
        private Dictionary<string, Tuple<List<PointF>, List<PointF>>> sectionGeoCache = new Dictionary<string, Tuple<List<PointF>, List<PointF>>>();
        private int profileCacheTick = int.MinValue;

        private void InvalidateProfileCache() { profileCacheTick = int.MinValue; }

        private SectionProfile GetCachedProfile(string name)
        {
            int now = Environment.TickCount;
            if (profileCacheTick == int.MinValue || unchecked(now - profileCacheTick) > 2000)
            {
                profileCache = new Dictionary<string, SectionProfile>();
                foreach (var p in FreeBodySolver.Core.SectionDatabase.LoadProfiles()) profileCache[p.Name] = p;
                sectionGeoCache.Clear();
                profileCacheTick = now;
            }
            profileCache.TryGetValue(name, out var prof);
            return prof;
        }

        private Tuple<List<PointF>, List<PointF>> GetSectionGeometry(SectionProfile prof)
        {
            if (sectionGeoCache.TryGetValue(prof.Name, out var geo)) return geo;
            var gen = new FreeBodySolver.Sections.SectionGenerator();
            if (prof.ShapeType == "Lipped C Shape")
                gen.GenerateLippedC(prof.A, prof.B, prof.C, prof.t, prof.R, 4, 8, 8, 4, prof.IsDoubleProfile, prof.MirrorOffset);
            else
                gen.GenerateUShape(prof.A, prof.B, prof.t, prof.R, 8, 8, 4, prof.IsDoubleProfile, prof.MirrorOffset);
            geo = Tuple.Create(new List<PointF>(gen.Nodes), new List<PointF>(gen.MirroredNodes));
            sectionGeoCache[prof.Name] = geo;
            return geo;
        }

        private void Canvas_MouseWheel(object sender, MouseEventArgs e)
        {
            if (nodes.Count == 0) return;
            var mousePt = e.Location; var worldBefore = PixelToWorld(mousePt);
            float factor = (e.Delta > 0) ? 1.15f : (1f / 1.15f); zoom *= factor; zoom = Math.Max(0.01f, Math.Min(zoom, 1000f));
            pan = new PointF(mousePt.X - worldBefore.X * zoom, mousePt.Y + worldBefore.Y * zoom);
            canvas.Invalidate();
        }

        private void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (nodes.Count == 0) return;

            float maxLineLoad = lineLoads.Any() && lineLoads.Values.Any(v => v.Any()) ? lineLoads.Values.SelectMany(v => v).Max(l => Math.Abs(l.Value)) : 1f;
            float maxNodeLoad = nodeLoads.Any() && nodeLoads.Values.Any(v => v.Any()) ? nodeLoads.Values.SelectMany(v => v).Max(l => Math.Abs(l.Value)) : 1f;
            if (maxLineLoad == 0) maxLineLoad = 1f; if (maxNodeLoad == 0) maxNodeLoad = 1f;

            var lineById = new Dictionary<int, Line>();
            foreach (var l0 in lines) lineById[l0.Id] = l0;
            float cw = canvas.ClientSize.Width, ch = canvas.ClientSize.Height;
            for (int i = 0; i < lines.Count; i++)
            {
                var ln = lines[i];
                if (!nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;
                var p1 = WorldToPixel(nodes[ln.A]); var p2 = WorldToPixel(nodes[ln.B]);
                const float cull = 80f;
                if ((p1.X < -cull && p2.X < -cull) || (p1.X > cw + cull && p2.X > cw + cull) || (p1.Y < -cull && p2.Y < -cull) || (p1.Y > ch + cull && p2.Y > ch + cull)) continue;
                bool isLineSelected = selectedLineIds.Contains(ln.Id);

                using (var pen = new Pen(isLineSelected ? Color.Red : Color.Black, isLineSelected ? 4f : 2f))
                {
                    pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    g.DrawLine(pen, p1, p2);
                }

                // --- UÇ SERBESTLİKLERİ (MAFASAL ÇİZİMİ) ---
                if (ln.SpringMA != -1)
                {
                    float dx_px = p2.X - p1.X; float dy_px = p2.Y - p1.Y;
                    float l_px = (float)Math.Sqrt(dx_px * dx_px + dy_px * dy_px);
                    if (l_px > 0)
                    {
                        float px = p1.X + (dx_px / l_px) * 15f; float py = p1.Y + (dy_px / l_px) * 15f;
                        g.FillEllipse(ln.SpringMA == 0 ? Brushes.White : Brushes.LightGreen, px - 4, py - 4, 8, 8);
                        g.DrawEllipse(Pens.DarkRed, px - 4, py - 4, 8, 8);
                    }
                }
                if (ln.SpringMB != -1)
                {
                    float dx_px = p1.X - p2.X; float dy_px = p1.Y - p2.Y;
                    float l_px = (float)Math.Sqrt(dx_px * dx_px + dy_px * dy_px);
                    if (l_px > 0)
                    {
                        float px = p2.X + (dx_px / l_px) * 15f; float py = p2.Y + (dy_px / l_px) * 15f;
                        g.FillEllipse(ln.SpringMB == 0 ? Brushes.White : Brushes.LightGreen, px - 4, py - 4, 8, 8);
                        g.DrawEllipse(Pens.DarkRed, px - 4, py - 4, 8, 8);
                    }
                }

                try
                {
                    // --- ÇİZGİ NUMARASI ---
                    if (chkShowLineIds.Checked)
                    {
                        var mid = new PointF((p1.X + p2.X) / 2f, (p1.Y + p2.Y) / 2f);
                        var idSz = g.MeasureString(ln.Id.ToString(), this.Font);
                        using (var bg = new SolidBrush(Color.FromArgb(200, Color.White)))
                        {
                            g.FillRectangle(bg, new RectangleF(mid.X - idSz.Width / 2f - 2f, mid.Y - idSz.Height / 2f - 1f, idSz.Width + 4f, idSz.Height + 2f));
                        }
                        g.DrawString(ln.Id.ToString(), this.Font, Brushes.Black, mid.X - idSz.Width / 2f, mid.Y - idSz.Height / 2f);
                    }

                    // --- ÖLÇÜ (UZUNLUK) ÇİZİMİ ---
                    if (chkShowDimensions.Checked)
                    {
                        var p1_w_dim = nodes[ln.A];
                        var p2_w_dim = nodes[ln.B];
                        float dw_x = p2_w_dim.X - p1_w_dim.X;
                        float dw_z = p2_w_dim.Y - p1_w_dim.Y;
                        float L_w = (float)Math.Sqrt(dw_x * dw_x + dw_z * dw_z);

                        if (L_w > 1e-3f)
                        {
                            float dx_px = p2.X - p1.X;
                            float dy_px = p2.Y - p1.Y;
                            float L_px = (float)Math.Sqrt(dx_px * dx_px + dy_px * dy_px);

                            if (L_px > 30f)
                            {
                                float nx = -dy_px / L_px;
                                float ny = dx_px / L_px;
                                float offset = 28f;
                                PointF d1 = new PointF(p1.X + nx * offset, p1.Y + ny * offset);
                                PointF d2 = new PointF(p2.X + nx * offset, p2.Y + ny * offset);

                                using (var dimPen = new Pen(Color.DimGray, 1f))
                                {
                                    g.DrawLine(dimPen, p1.X + nx * 12f, p1.Y + ny * 12f, p1.X + nx * (offset + 5f), p1.Y + ny * (offset + 5f));
                                    g.DrawLine(dimPen, p2.X + nx * 12f, p2.Y + ny * 12f, p2.X + nx * (offset + 5f), p2.Y + ny * (offset + 5f));
                                    g.DrawLine(dimPen, d1, d2);
                                    float tickSize = 4f;
                                    g.DrawLine(dimPen, d1.X - tickSize, d1.Y + tickSize, d1.X + tickSize, d1.Y - tickSize);
                                    g.DrawLine(dimPen, d2.X - tickSize, d2.Y + tickSize, d2.X + tickSize, d2.Y - tickSize);
                                }

                                string unitStr = FreeBodySolver.Solver.FemSolver.IsImperial ? "ft" : "m";
                                string dimText = $"{L_w:0.##} {unitStr}";
                                var tSz = g.MeasureString(dimText, this.Font);
                                PointF midDim = new PointF((d1.X + d2.X) / 2f, (d1.Y + d2.Y) / 2f);

                                using (var bgBrush = new SolidBrush(Color.FromArgb(220, Color.White)))
                                    g.FillRectangle(bgBrush, midDim.X - tSz.Width / 2f - 1f, midDim.Y - tSz.Height / 2f - 1f, tSz.Width + 2f, tSz.Height + 2f);
                                using (var txtBrush = new SolidBrush(Color.DarkSlateGray))
                                    g.DrawString(dimText, this.Font, txtBrush, midDim.X - tSz.Width / 2f, midDim.Y - tSz.Height / 2f);
                            }
                        }
                    }

                    // --- KESİT ÖNİZLEMESİ, MALZEME VE Y-Z EKSENLERİ ---
                    if (chkShowSectionInfo.Checked && !string.IsNullOrEmpty(ln.SectionName))
                    {
                        var p1_w = nodes[ln.A];
                        var p2_w = nodes[ln.B];
                        float ratio = 0.7f;
                        var pA_px = WorldToPixel(p1_w);
                        var pB_px = WorldToPixel(p2_w);
                        var previewPos = new PointF(pA_px.X + (pB_px.X - pA_px.X) * ratio, pA_px.Y + (pB_px.Y - pA_px.Y) * ratio);
                        float dx = p2_w.X - p1_w.X;
                        float dz = p2_w.Y - p1_w.Y;
                        float baseAngle = (float)Math.Atan2(dz, dx);

                        var prof = GetCachedProfile(ln.SectionName);
                        if (prof != null)
                        {
                            var geoPair = GetSectionGeometry(prof);
                            var pts_mm = geoPair.Item1;
                            var mirrored_mm = geoPair.Item2;

                            if (pts_mm.Count >= 3)
                            {
                                int minCanvasDim = Math.Min(canvas.ClientSize.Width, canvas.ClientSize.Height);
                                float previewPixelTarget = 0.04f * minCanvasDim;
                                if (previewPixelTarget < 25f) previewPixelTarget = 25f;

                                float minX_prof = pts_mm.Min(p => p.X); float maxX_prof = pts_mm.Max(p => p.X);
                                float minY_prof = pts_mm.Min(p => p.Y); float maxY_prof = pts_mm.Max(p => p.Y);
                                if (mirrored_mm.Count > 0)
                                {
                                    minX_prof = Math.Min(minX_prof, mirrored_mm.Min(p => p.X));
                                    maxX_prof = Math.Max(maxX_prof, mirrored_mm.Max(p => p.X));
                                    minY_prof = Math.Min(minY_prof, mirrored_mm.Min(p => p.Y));
                                    maxY_prof = Math.Max(maxY_prof, mirrored_mm.Max(p => p.Y));
                                }

                                float profMax_mm = Math.Max(maxX_prof - minX_prof, maxY_prof - minY_prof);
                                if (profMax_mm < 1e-6f) profMax_mm = 1f;
                                float rot = baseAngle + ln.Orientation * (float)Math.PI / 180f;

                                List<PointF> TransformNodes(List<PointF> nodesMm)
                                {
                                    var result = new List<PointF>();
                                    foreach (var pp in nodesMm)
                                    {
                                        float scaleX = (pp.X / profMax_mm) * previewPixelTarget;
                                        float scaleY = (pp.Y / profMax_mm) * previewPixelTarget;
                                        var rx = (float)(scaleX * Math.Cos(rot) - scaleY * Math.Sin(rot));
                                        var ry = (float)(scaleX * Math.Sin(rot) + scaleY * Math.Cos(rot));
                                        result.Add(new PointF(previewPos.X + rx, previewPos.Y - ry));
                                    }
                                    return result;
                                }

                                var ptsPx1 = TransformNodes(pts_mm);
                                var ptsPx2 = mirrored_mm.Count > 0 ? TransformNodes(mirrored_mm) : new List<PointF>();

                                using (var penProf = new Pen(Color.DarkBlue, 2.5f))
                                {
                                    penProf.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                                    g.DrawLines(penProf, ptsPx1.ToArray());
                                    if (ptsPx2.Count > 0) g.DrawLines(penProf, ptsPx2.ToArray());
                                }

                                float axisLen = previewPixelTarget * 0.9f;

                                // Kesit tanımına uygun olarak:
                                // Yatay Eksen (Y) -> Cos, Sin ile yönlendirilir
                                var yDir = new PointF((float)Math.Cos(rot) * axisLen, (float)Math.Sin(rot) * axisLen);
                                // Düşey Eksen (Z) -> -Sin, Cos ile yönlendirilir
                                var zDir = new PointF((float)-Math.Sin(rot) * axisLen, (float)Math.Cos(rot) * axisLen);

                                // Y Ekseni Çizimi (Yeşil)
                                using (var penY = new Pen(Color.Green, 2f) { EndCap = System.Drawing.Drawing2D.LineCap.ArrowAnchor })
                                    g.DrawLine(penY, previewPos.X - yDir.X * 0.15f, previewPos.Y + yDir.Y * 0.15f, previewPos.X + yDir.X, previewPos.Y - yDir.Y);
                                using (var fnt = new Font(this.Font, FontStyle.Bold))
                                    g.DrawString("Y", fnt, Brushes.Green, previewPos.X + yDir.X + 2, previewPos.Y - yDir.Y + 2);

                                // Z Ekseni Çizimi (Mavi)
                                using (var penZ = new Pen(Color.Blue, 2f) { EndCap = System.Drawing.Drawing2D.LineCap.ArrowAnchor })
                                    g.DrawLine(penZ, previewPos.X - zDir.X * 0.15f, previewPos.Y + zDir.Y * 0.15f, previewPos.X + zDir.X, previewPos.Y - zDir.Y);
                                using (var fnt = new Font(this.Font.FontFamily, this.Font.Size - 1, FontStyle.Bold))
                                    g.DrawString("Z", fnt, Brushes.Blue, previewPos.X + zDir.X + 4, previewPos.Y - zDir.Y - 6);

                                float textX = previewPos.X + previewPixelTarget * 0.5f;
                                float textY = previewPos.Y + previewPixelTarget * 0.5f;
                                using (var font = new Font(this.Font, FontStyle.Bold))
                                {
                                    g.DrawString(ln.SectionName, font, Brushes.DarkBlue, textX, textY);
                                    textY += font.GetHeight(g) + 2f;
                                }
                                if (!string.IsNullOrEmpty(ln.MaterialName))
                                {
                                    using (var matFont = new Font(this.Font, FontStyle.Italic))
                                    {
                                        g.DrawString(ln.MaterialName, matFont, Brushes.DarkSlateGray, textX, textY);
                                        textY += matFont.GetHeight(g) + 2f;
                                    }
                                }
                                if (chkShowBuckling.Checked)
                                {
                                    double bkLen = Math.Sqrt(dx * dx + dz * dz);
                                    Func<double, double> bkRl = v => v < 0 ? bkLen : v;
                                    using (var bkFont = new Font(this.Font.FontFamily, this.Font.Size - 1f))
                                    {
                                        g.DrawString($"Ly={bkRl(ln.Ly):0.##} Lz={bkRl(ln.Lz):0.##} Lt={bkRl(ln.Lt):0.##}", bkFont, Brushes.DarkRed, textX, textY);
                                        textY += bkFont.GetHeight(g) + 1f;
                                        g.DrawString($"Ky={ln.Ky:0.##} Kz={ln.Kz:0.##} Kt={ln.Kt:0.##}", bkFont, Brushes.DarkRed, textX, textY);
                                        textY += bkFont.GetHeight(g) + 1f;
                                        if (Math.Abs(bkRl(ln.LtBot) - bkRl(ln.Lt)) > 1e-9 || Math.Abs(ln.KtBot - ln.Kt) > 1e-9)
                                            g.DrawString($"LtB={bkRl(ln.LtBot):0.##} KtB={ln.KtBot:0.##}", bkFont, Brushes.DarkRed, textX, textY);
                                    }
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            // --- ÇİZGİ YÜKLERİNİN (LINE LOADS) ÇİZİMİ ---
            if (chkShowUniformLoads.Checked)
            foreach (var kv in lineLoads)
            {
                if (kv.Value == null || kv.Value.Count == 0) continue;
                var ln = lineById.TryGetValue(kv.Key, out var lnFound) ? lnFound : null;
                if (ln == null || !nodes.ContainsKey(ln.A) || !nodes.ContainsKey(ln.B)) continue;

                var a = WorldToPixel(nodes[ln.A]); var b = WorldToPixel(nodes[ln.B]);
                var p1_w = nodes[ln.A]; var p2_w = nodes[ln.B];
                float dx_w = p2_w.X - p1_w.X; float dz_w = p2_w.Y - p1_w.Y;
                float len_w = (float)Math.Sqrt(dx_w * dx_w + dz_w * dz_w);
                if (len_w <= 1e-6f) continue;

                float c_w = dx_w / len_w; float s_w = dz_w / len_w;
                var dir = new PointF(b.X - a.X, b.Y - a.Y);
                float lenDir = (float)Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y);
                if (lenDir <= 1e-3f) continue;
                var ut = new PointF(dir.X / lenDir, dir.Y / lenDir);
                int count = Math.Max(5, Math.Min(200, (int)(len_w * 8f)));
                float startDist = lenDir * 0.05f; float endDist = lenDir * 0.95f;
                float step = (count > 1) ? (endDist - startDist) / (count - 1) : 0f;

                var sortedLineLoads = kv.Value.OrderBy(l => l.Group).ThenByDescending(l => Math.Abs(l.Value)).ToList();
                foreach (var ld in sortedLineLoads)
                {
                    float arrowLen = 15f + (Math.Abs(ld.Value) / maxLineLoad) * 35f;
                    PointF D = new PointF(0, 0);
                    switch (ld.Dir)
                    {
                        case LoadDirection.PlusX: D = new PointF(1, 0); break;
                        case LoadDirection.MinusX: D = new PointF(-1, 0); break;
                        case LoadDirection.PlusY: D = new PointF(0, -1); break;
                        case LoadDirection.MinusY: D = new PointF(0, 1); break;
                        case LoadDirection.LocalPlusX: D = new PointF(c_w, -s_w); break;
                        case LoadDirection.LocalMinusX: D = new PointF(-c_w, s_w); break;
                        case LoadDirection.LocalPlusZ: D = new PointF(-s_w, -c_w); break;
                        case LoadDirection.LocalMinusZ: D = new PointF(s_w, c_w); break;
                    }
                    Color baseColor = GetGroupColor(ld.Group);
                    Color transparentColor = Color.FromArgb(150, baseColor);

                    for (int i = 0; i < count; i++)
                    {
                        var pos = new PointF(a.X + ut.X * (startDist + step * i), a.Y + ut.Y * (startDist + step * i));
                        using (var pen = new Pen(transparentColor, 3f) { EndCap = System.Drawing.Drawing2D.LineCap.ArrowAnchor })
                        {
                            g.DrawLine(pen, new PointF(pos.X - D.X * arrowLen, pos.Y - D.Y * arrowLen), pos);
                        }
                    }
                }

                foreach (var dirGroup in sortedLineLoads.GroupBy(l => l.Dir))
                {
                    float maxArrowLen = 15f + (dirGroup.Max(l => Math.Abs(l.Value)) / maxLineLoad) * 35f;
                    PointF D = new PointF(0, 0);
                    string dirStr = ""; // Yük etiketine yazılacak yön metni

                    switch (dirGroup.Key)
                    {
                        case LoadDirection.PlusX: D = new PointF(1, 0); dirStr = "+X"; break;
                        case LoadDirection.MinusX: D = new PointF(-1, 0); dirStr = "-X"; break;
                        case LoadDirection.PlusY: D = new PointF(0, -1); dirStr = "+Y"; break;
                        case LoadDirection.MinusY: D = new PointF(0, 1); dirStr = "-Y"; break;
                        case LoadDirection.LocalPlusX: D = new PointF(c_w, -s_w); dirStr = "Lokal +X"; break;
                        case LoadDirection.LocalMinusX: D = new PointF(-c_w, s_w); dirStr = "Lokal -X"; break;
                        case LoadDirection.LocalPlusZ:
                            D = new PointF(-s_w, -c_w);
                            dirStr = "Lokal +Z";
                            break;
                        case LoadDirection.LocalMinusZ:
                            D = new PointF(s_w, c_w);
                            dirStr = "Lokal -Z";
                            break;
                    }

                    var midLinePos = new PointF((a.X + b.X) / 2f, (a.Y + b.Y) / 2f);
                    var maxTail = new PointF(midLinePos.X - D.X * maxArrowLen, midLinePos.Y - D.Y * maxArrowLen);
                    float outwardX = -D.X; float outwardY = -D.Y; float stackStepY = (outwardY < -0.1f) ? -1f : 1f;
                    int labelOffset = 0;

                    foreach (var ld in dirGroup)
                    {
                        // Etiketin sonuna yönü parantez içinde ekliyoruz
                        string lblText = $"{ld.Group}: {ld.Value.ToString("0.000", CultureInfo.CurrentCulture)} {LineLoadUnit} ({dirStr})";
                        var tsize = g.MeasureString(lblText, this.Font);

                        float startX = maxTail.X + outwardX * 10f; float startY = maxTail.Y + outwardY * 10f;
                        if (outwardX < -0.1f) startX -= tsize.Width; else if (outwardX <= 0.1f) startX -= tsize.Width / 2f;
                        if (outwardY < -0.1f) startY -= tsize.Height; else if (outwardY <= 0.1f) startY -= tsize.Height / 2f;
                        float finalY = startY + (labelOffset * (tsize.Height + 2f) * stackStepY);

                        g.FillRectangle(Brushes.WhiteSmoke, new RectangleF(startX - 2f, finalY - 1f, tsize.Width + 4f, tsize.Height + 2f));
                        using (var bsh = new SolidBrush(GetGroupColor(ld.Group))) { g.DrawString(lblText, this.Font, bsh, new PointF(startX, finalY)); }
                        labelOffset++;
                    }
                }
            }

            // --- NOKTA YÜKLERİNİN (NODE LOADS) ÇİZİMİ ---
            if (chkShowNodalLoads.Checked)
            foreach (var kvLoad in nodeLoads)
            {
                if (kvLoad.Value == null || kvLoad.Value.Count == 0 || !nodes.ContainsKey(kvLoad.Key)) continue;
                var p = WorldToPixel(nodes[kvLoad.Key]);
                var sortedNodeLoads = kvLoad.Value.OrderBy(l => l.Group).ThenByDescending(l => Math.Abs(l.Value)).ToList();

                foreach (var le in sortedNodeLoads)
                {
                    float len = 15f + (Math.Abs(le.Value) / maxNodeLoad) * 35f;
                    PointF dirVec = le.Dir == LoadDirection.PlusX ? new PointF(1f, 0f) : le.Dir == LoadDirection.MinusX ? new PointF(-1f, 0f) : le.Dir == LoadDirection.PlusY ? new PointF(0f, -1f) : new PointF(0f, 1f);
                    Color baseColor = GetGroupColor(le.Group);
                    Color transparentColor = Color.FromArgb(150, baseColor);

                    using (var pen = new Pen(transparentColor, 5f) { EndCap = System.Drawing.Drawing2D.LineCap.ArrowAnchor, StartCap = System.Drawing.Drawing2D.LineCap.Round })
                    {
                        g.DrawLine(pen, new PointF(p.X - dirVec.X * (NodeRadius + 2f + len), p.Y - dirVec.Y * (NodeRadius + 2f + len)), new PointF(p.X - dirVec.X * (NodeRadius + 2f), p.Y - dirVec.Y * (NodeRadius + 2f)));
                    }
                }

                foreach (var dirGroup in sortedNodeLoads.GroupBy(l => l.Dir))
                {
                    float maxArrowLen = 15f + (dirGroup.Max(l => Math.Abs(l.Value)) / maxNodeLoad) * 35f;
                    PointF dirVec = dirGroup.Key == LoadDirection.PlusX ? new PointF(1f, 0f) : dirGroup.Key == LoadDirection.MinusX ? new PointF(-1f, 0f) : dirGroup.Key == LoadDirection.PlusY ? new PointF(0f, -1f) : new PointF(0f, 1f);
                    var maxTail = new PointF(p.X - dirVec.X * (NodeRadius + 2f + maxArrowLen), p.Y - dirVec.Y * (NodeRadius + 2f + maxArrowLen));
                    float outwardX = -dirVec.X; float outwardY = -dirVec.Y; float stackStepY = (outwardY < -0.1f) ? -1f : 1f;
                    int labelOffset = 0;

                    foreach (var le in dirGroup)
                    {
                        string lblText = $"{le.Group}: {le.Value.ToString("0.000", CultureInfo.CurrentCulture)} {NodeLoadUnit}";
                        var tsize = g.MeasureString(lblText, this.Font);
                        float startX = maxTail.X + outwardX * 10f; float startY = maxTail.Y + outwardY * 10f;
                        if (outwardX < -0.1f) startX -= tsize.Width; else if (outwardX <= 0.1f) startX -= tsize.Width / 2f;
                        if (outwardY < -0.1f) startY -= tsize.Height; else if (outwardY <= 0.1f) startY -= tsize.Height / 2f;

                        float finalY = startY + (labelOffset * (tsize.Height + 2f) * stackStepY);
                        g.FillRectangle(Brushes.WhiteSmoke, new RectangleF(startX - 2f, finalY - 1f, tsize.Width + 4f, tsize.Height + 2f));
                        using (var bsh = new SolidBrush(GetGroupColor(le.Group))) { g.DrawString(lblText, this.Font, bsh, new PointF(startX, finalY)); }
                        labelOffset++;
                    }
                }
            }

            DrawDeflectionGroups(g);

            // --- NOKTALARIN VE MESNETLERİN ÇİZİMİ ---
            foreach (var kv in nodes)
            {
                var id = kv.Key;
                var p = WorldToPixel(kv.Value);
                bool isSelected = selectedNodeIds.Contains(id);

                // Düzlem dışı tutma (Tz, Rx, Ry) kontrolü ve Node renginin belirlenmesi
                Color nodeColor = Color.Orange; // Varsayılan renk
                if (supports.TryGetValue(id, out SupportCondition stCheck) && (stCheck.Tz || stCheck.Rx || stCheck.Ry))
                {
                    nodeColor = Color.LimeGreen; // Düzlem dışı tutulmuşsa yeşil yap
                }
                if (vibSensors.Any(vs => vs.NodeId == id)) nodeColor = Color.Magenta;
                if (id == highlightSensorNode) nodeColor = Color.Red;
                if (isSelected) nodeColor = Color.Yellow; // Seçiliyse sarı öncelikli olsun

                using (var brush = new SolidBrush(nodeColor)) g.FillEllipse(brush, p.X - NodeRadius, p.Y - NodeRadius, NodeRadius * 2, NodeRadius * 2);
                using (var pen = new Pen(isSelected ? Color.Red : Color.DarkBlue, isSelected ? 2f : 1f)) g.DrawEllipse(pen, p.X - NodeRadius, p.Y - NodeRadius, NodeRadius * 2, NodeRadius * 2);

                if (chkShowNodeIds.Checked)
                {
                    var sz = g.MeasureString(id.ToString(), this.Font);
                    g.DrawString(id.ToString(), this.Font, Brushes.Black, p.X - sz.Width / 2, p.Y - sz.Height / 2 - NodeRadius - 4);
                }

                // Herhangi bir serbestlik kısıtlanmışsa çizim yap
                if (supports.TryGetValue(id, out SupportCondition st) && (st.Tx || st.Ty || st.Rz || st.Tz || st.Rx || st.Ry))
                {
                    float apexY = p.Y + NodeRadius + 2f; float triH = 12f; float halfBase = 10f;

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

                    // RollerY için alt çizgi
                    if (isRollerY)
                    {
                        using (var penLine = new Pen(Color.Black, 3f))
                            g.DrawLine(penLine, p.X - halfBase - 6f, apexY + triH + 6f, p.X + halfBase + 6f, apexY + triH + 6f);
                    }
                    // RollerX için yatay üçgen ve dikey çizgi
                    else if (isRollerX)
                    {
                        float apexX = p.X - NodeRadius - 2f; float triW = 12f; float halfBaseX = 10f;
                        var ptsX = new PointF[] { new PointF(apexX, p.Y), new PointF(apexX - triW, p.Y + halfBaseX), new PointF(apexX - triW, p.Y - halfBaseX) };
                        using (var brushSupX = new SolidBrush(Color.Gray)) g.FillPolygon(brushSupX, ptsX);
                        using (var penSupX = new Pen(Color.Black, 1f)) g.DrawPolygon(penSupX, ptsX);
                        using (var penLine = new Pen(Color.Black, 3f))
                            g.DrawLine(penLine, apexX - triW - 6f, p.Y - halfBaseX - 6f, apexX - triW - 6f, p.Y + halfBaseX + 6f);
                    }

                    // Ankastre (Fixed) için daha kalın alt çizgi
                    if (isFixed)
                    {
                        using (var penLine = new Pen(Color.Black, 4f))
                            g.DrawLine(penLine, p.X - halfBase - 4f, apexY + triH + 2f, p.X + halfBase + 4f, apexY + triH + 2f);
                    }

                    // Özel/Tanımsız bir kombinasyon seçilmişse (Örn: Sadece Rz tutulu) genel bir mor kutu çiz
                    if (!isFixed && !isPin && !isRollerY && !isRollerX && (st.Tx || st.Ty || st.Rz))
                    {
                        using (var brushSup = new SolidBrush(Color.Purple)) g.FillRectangle(brushSup, p.X - 6, p.Y + 4, 12, 12);
                        using (var penSup = new Pen(Color.Black, 1f)) g.DrawRectangle(penSup, p.X - 6, p.Y + 4, 12, 12);
                    }
                }
            }

            DrawManualDims(g);
            DrawDeflPreview(g);

            // Seçim Kutusu
            if (isBoxSelecting)
            {
                Rectangle rect = new Rectangle(Math.Min(boxStartPoint.X, boxCurrentPoint.X), Math.Min(boxStartPoint.Y, boxCurrentPoint.Y), Math.Abs(boxStartPoint.X - boxCurrentPoint.X), Math.Abs(boxStartPoint.Y - boxCurrentPoint.Y));
                bool isCrossing = boxCurrentPoint.X < boxStartPoint.X;
                using (var brush = new SolidBrush(isCrossing ? Color.FromArgb(50, Color.Green) : Color.FromArgb(50, Color.Blue))) g.FillRectangle(brush, rect);
                using (var pen = new Pen(isCrossing ? Color.Green : Color.Blue, 1f)) { if (isCrossing) pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash; g.DrawRectangle(pen, rect); }
            }

            // Sol Alt Köşe (Global X-Y Ekseni Gösterimi)
            PointF originHUD = new PointF(40, canvas.Height - 40);

            // Yatay Eksen (X - Kırmızı)
            using (var pX = new Pen(Color.Red, 2f))
            {
                pX.CustomEndCap = new System.Drawing.Drawing2D.AdjustableArrowCap(4, 4);
                g.DrawLine(pX, originHUD, new PointF(90, canvas.Height - 40));
            }
            g.DrawString("X", this.Font, Brushes.Red, 92, canvas.Height - 48);

            // Düşey Eksen (Y - Yeşil)
            using (var pY = new Pen(Color.Green, 2f))
            {
                pY.CustomEndCap = new System.Drawing.Drawing2D.AdjustableArrowCap(4, 4);
                g.DrawLine(pY, originHUD, new PointF(40, canvas.Height - 90));
            }
            g.DrawString("Y", this.Font, Brushes.Green, 34, canvas.Height - 110);
        }

        private void EnsureNodeContextMenu()
        {
            if (nodeContextMenu != null) return;
            nodeContextMenu = new ContextMenuStrip();

            var miLoad = new ToolStripMenuItem("Assign Load");
            miLoad.Click += BtnAddLoad_Click;

            var miDelete = new ToolStripMenuItem("Delete Node");
            miDelete.Click += BtnDeleteNode_Click;

            var miCopyMoveN = new ToolStripMenuItem("Copy / Move...");
            miCopyMoveN.Click += (s, e) => ShowCopyMoveDialog();

            var miSupport = new ToolStripMenuItem("Assign Support");
            miSupport.Click += BtnAddSupport_Click; // Direkt yeni pencereyi açsın

            var miPin = new ToolStripMenuItem("Pin Support");
            miPin.Click += (s, e) => { SaveState(); foreach (var id in selectedNodeIds) supports[id] = new SupportCondition(true, true, false, false, false, false); RefreshLists(); canvas.Invalidate(); };

            var miRollerY = new ToolStripMenuItem("Roller Support (Free at X)");
            miRollerY.Click += (s, e) => { SaveState(); foreach (var id in selectedNodeIds) supports[id] = new SupportCondition(false, true, false, false, false, false); RefreshLists(); canvas.Invalidate(); };

            var miRollerX = new ToolStripMenuItem("Roller Support (Free at Y)");
            miRollerX.Click += (s, e) => { SaveState(); foreach (var id in selectedNodeIds) supports[id] = new SupportCondition(true, false, false, false, false, false); RefreshLists(); canvas.Invalidate(); };

            var miFixed = new ToolStripMenuItem("Fixed Support");
            // Ankastre mesnette 3D uzaydaki tüm serbestlikleri (6 DOF) kilitliyoruz
            miFixed.Click += (s, e) => { SaveState(); foreach (var id in selectedNodeIds) supports[id] = new SupportCondition(true, true, true, true, true, true); RefreshLists(); canvas.Invalidate(); };

            var miRemoveSupport = new ToolStripMenuItem("Remove Support");
            miRemoveSupport.Click += (s, e) => { SaveState(); foreach (var id in selectedNodeIds) supports.Remove(id); RefreshLists(); canvas.Invalidate(); };

            miSupport.DropDownItems.AddRange(new ToolStripItem[] { miPin, miRollerY, miRollerX, miFixed, new ToolStripSeparator(), miRemoveSupport });

            var miVs = new ToolStripMenuItem("Add Vibration Sensor (VS)...");
            miVs.Click += (s, e) => AddVibrationSensor();

            var miVsRem = new ToolStripMenuItem("Remove Vibration Sensor");
            miVsRem.Click += (s, e) =>
            {
                var ids = new HashSet<int>(selectedNodeIds);
                if (vibSensors.RemoveAll(v => ids.Contains(v.NodeId)) > 0) { SaveState(); RefreshLists(); canvas.Invalidate(); statusLabel.Text = "Vibration sensor kaldırıldı."; }
            };
            nodeContextMenu.Opening += (s, e) => { miVsRem.Enabled = vibSensors.Any(v => selectedNodeIds.Contains(v.NodeId)); miRemoveSupport.Enabled = selectedNodeIds.Any(id => supports.ContainsKey(id)); };
            nodeContextMenu.Items.AddRange(new ToolStripItem[] { miSupport, miRemoveSupport, new ToolStripSeparator(), miLoad, new ToolStripSeparator(), miCopyMoveN, new ToolStripSeparator(), miDelete });
        }

        private void AddVibrationSensor()
        {
            if (selectedNodeIds.Count == 0) return;
            var lib = vibSensors;
            foreach (var id in selectedNodeIds.OrderBy(n => n))
            {
                if (!nodes.TryGetValue(id, out var pt)) continue;
                int k = 1; string def;
                do { def = "VS" + k++; } while (lib.Any(v => v.Name.Equals(def, StringComparison.OrdinalIgnoreCase)));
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
                    if (f.ShowDialog(this) != DialogResult.OK) return;
                    string name = tn.Text.Trim();
                    if (name.Length == 0 || name.Contains(";")) { MessageBox.Show("Geçerli bir isim girin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    if (lib.Any(q => q.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) { MessageBox.Show("Bu isimde bir sensör zaten var.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    SaveState();
                    lib.Add(new FreeBodySolver.Core.VibrationSensor { Name = name, NodeId = id, Direction = cd.SelectedItem.ToString(), X = pt.X, Y = pt.Y });
                    statusLabel.Text = $"{name} tanımlandı (Node {id}, {cd.SelectedItem}).";
                    RefreshLists();
                }
            }
        }

        private int highlightSensorNode = -1;
        private Form vibLibForm;

        private void ShowVibrationSensorLibrary()
        {
            if (vibLibForm != null && !vibLibForm.IsDisposed) { vibLibForm.Activate(); return; }
            var f = new Form { Text = "Vibration Sensors", ClientSize = new Size(420, 300), StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false };
            vibLibForm = f;
            {
                var lv = new ListView { View = View.Details, FullRowSelect = true, GridLines = true, Location = new Point(10, 10), Size = new Size(400, 240) };
                lv.Columns.Add("Name", 100); lv.Columns.Add("Node", 60); lv.Columns.Add("Dir", 50); lv.Columns.Add("X", 90); lv.Columns.Add("Y", 90);
                Action fill = () =>
                {
                    lv.Items.Clear();
                    foreach (var v in vibSensors)
                        lv.Items.Add(new ListViewItem(new[] { v.Name, v.NodeId.ToString(), v.Direction, v.X.ToString("0.###"), v.Y.ToString("0.###") }));
                };
                fill();
                lv.SelectedIndexChanged += (s, e) =>
                {
                    highlightSensorNode = lv.SelectedItems.Count > 0 ? int.Parse(lv.SelectedItems[0].SubItems[1].Text) : -1;
                    selectedNodeIds.Clear(); if (highlightSensorNode >= 0) selectedNodeIds.Add(highlightSensorNode);
                    SyncListSelections();
                    canvas.Invalidate();
                };
                f.FormClosed += (s, e) => { highlightSensorNode = -1; canvas.Invalidate(); };
                var del = new Button { Text = "Delete", Location = new Point(10, 262), Width = 90 };
                del.Click += (s, e) => { foreach (ListViewItem it in lv.SelectedItems) vibSensors.RemoveAll(q => q.Name == it.Text); fill(); highlightSensorNode = -1; RefreshLists(); canvas.Invalidate(); };
                var close = new Button { Text = "Close", Location = new Point(320, 262), Width = 90 };
                close.Click += (s, e) => f.Close();
                f.Controls.AddRange(new Control[] { lv, del, close });
                f.CancelButton = close;
                f.Show(this);
            }
        }

        private void ShowCopyMoveDialog()
        {
            var nodeSet = new HashSet<int>(selectedNodeIds);
            var lineSet = lines.Where(l => selectedLineIds.Contains(l.Id)).ToList();
            foreach (var l in lineSet) { nodeSet.Add(l.A); nodeSet.Add(l.B); }
            nodeSet.RemoveWhere(n => !nodes.ContainsKey(n));
            if (nodeSet.Count == 0) { MessageBox.Show("Önce node veya çizgi seçin.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            bool imp = FreeBodySolver.Solver.FemSolver.IsImperial;
            string inUnit = imp ? "in" : "mm";
            float toModel = imp ? 1f / 12f : 0.001f;
            using (var f = new Form { Text = "Copy / Move", ClientSize = new Size(260, 185), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
            {
                var lx = new Label { Text = "dX (" + inUnit + ") :", Location = new Point(12, 17), AutoSize = true };
                var tx = new TextBox { Text = "0", Location = new Point(75, 14), Width = 165 };
                var ly = new Label { Text = "dY (" + inUnit + ") :", Location = new Point(12, 49), AutoSize = true };
                var ty = new TextBox { Text = "0", Location = new Point(75, 46), Width = 165 };
                var btnMove = new Button { Text = "Move", Location = new Point(30, 90), Width = 90 };
                var btnCopy = new Button { Text = "Copy", Location = new Point(140, 90), Width = 90 };
                var btnCancelCm = new Button { Text = "Cancel", Location = new Point(30, 135), Width = 200, DialogResult = DialogResult.Cancel };
                bool doCopy = false;
                btnMove.Click += (s, e) => { doCopy = false; f.DialogResult = DialogResult.OK; };
                btnCopy.Click += (s, e) => { doCopy = true; f.DialogResult = DialogResult.OK; };
                f.Controls.AddRange(new Control[] { lx, tx, ly, ty, btnMove, btnCopy, btnCancelCm });
                f.AcceptButton = btnMove; f.CancelButton = btnCancelCm;
                if (f.ShowDialog(this) != DialogResult.OK) return;
                if (!TryParseDistance(tx.Text, out float dx) || !TryParseDistance(ty.Text, out float dy)) { MessageBox.Show("Geçerli dX ve dY girin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                dx *= toModel; dy *= toModel;
                if (Math.Abs(dx) < 1e-9f && Math.Abs(dy) < 1e-9f) return;

                SaveState();
                if (!doCopy)
                {
                    foreach (var id in nodeSet) nodes[id] = new PointF(nodes[id].X + dx, nodes[id].Y + dy);
                    statusLabel.Text = $"{nodeSet.Count} node tasindi (dX={dx / toModel} {inUnit}, dY={dy / toModel} {inUnit}).";
                }
                else
                {
                    var map = new Dictionary<int, int>();
                    int nextNode = nodes.Keys.Max() + 1;
                    foreach (var id in nodeSet.OrderBy(x => x))
                    {
                        int nid = nextNode++; map[id] = nid;
                        nodes[nid] = new PointF(nodes[id].X + dx, nodes[id].Y + dy);
                        if (supports.TryGetValue(id, out var sc)) supports[nid] = new SupportCondition(sc.Tx, sc.Ty, sc.Rz, sc.Tz, sc.Rx, sc.Ry);
                        if (nodeLoads.TryGetValue(id, out var nl)) nodeLoads[nid] = nl.Select(ld => new LoadEntry(ld.Value, ld.Group, ld.Dir, ld.AddToMass)).ToList();
                    }
                    var toCopy = lines.Where(l => selectedLineIds.Contains(l.Id) || (selectedNodeIds.Contains(l.A) && selectedNodeIds.Contains(l.B))).ToList();
                    foreach (var o in toCopy)
                    {
                        int newLineId = nextLineId++;
                        lines.Add(new Line(newLineId, map[o.A], map[o.B], o.SectionName, o.Orientation, o.SpringMA, o.SpringMB, o.Lf_crl_P, o.Lf_crd_P, o.Lf_crl_My, o.Lf_crd_My, o.Ly, o.Lz, o.Lt, o.Ky, o.Kz, o.Kt, o.MaterialName) { Lf_crl_Mz = o.Lf_crl_Mz, Lf_crd_Mz = o.Lf_crd_Mz, LtBot = o.LtBot, KtBot = o.KtBot });
                        if (lineLoads.TryGetValue(o.Id, out var ll)) lineLoads[newLineId] = ll.Select(ld => new LoadEntry(ld.Value, ld.Group, ld.Dir, ld.AddToMass)).ToList();
                    }
                    selectedNodeIds = new HashSet<int>(map.Values);
                    selectedLineIds.Clear();
                    statusLabel.Text = $"{map.Count} node ve {toCopy.Count} cizgi kopyalandi.";
                }
                RefreshLists(); canvas.Invalidate();
            }
        }

        private void EnsureLineContextMenu()
        {
            if (lineContextMenu != null) return;
            lineContextMenu = new ContextMenuStrip();

            // 1. KESİT ATA (ASSIGN SECTION)
            var miAssignSection = new ToolStripMenuItem("Kesit Ata");
            lineContextMenu.Opening += (s, e) => {
                miAssignSection.DropDownItems.Clear();
                var miDefault = new ToolStripMenuItem("Varsayılan Kesit (Kesiti Temizle)");
                miDefault.Click += (sender, args) => {
                    if (selectedLineIds.Count == 0) return;
                    SaveState();
                    foreach (var lid in selectedLineIds) { var line = lines.FirstOrDefault(l => l.Id == lid); if (line != null) { line.SectionName = ""; line.Orientation = 0f; } }
                    RefreshLists(); canvas.Invalidate();
                };
                miAssignSection.DropDownItems.Add(miDefault);
                miAssignSection.DropDownItems.Add(new ToolStripSeparator());
                var dbFile = cmbSectionDb.SelectedItem as string;
                if (dbFile != null)
                {
                    foreach (var dp in FreeBodySolver.Core.SectionDatabase.LoadProfilesFromFile(dbFile))
                    {
                        var dpName = dp.Name;
                        var dpMat = dp.MaterialName;
                        var miDp = new ToolStripMenuItem(string.IsNullOrEmpty(dp.MaterialName) ? dpName : dpName + "  [" + dp.MaterialName + "]");
                        miDp.Click += (sender, args) => {
                            if (selectedLineIds.Count == 0) return;
                            SaveState();
                            foreach (var lid in selectedLineIds) { var line = lines.FirstOrDefault(l => l.Id == lid); if (line != null) { line.SectionName = dpName; line.Orientation = 0f; if (!string.IsNullOrEmpty(dpMat)) line.MaterialName = dpMat; } }
                            RefreshLists(); canvas.Invalidate();
                        };
                        miAssignSection.DropDownItems.Add(miDp);
                    }
                }
            };

            // 2. MALZEME ATA (ASSIGN MATERIAL)
            var miAssignMaterial = new ToolStripMenuItem("Malzeme Ata");
            lineContextMenu.Opening += (s, e) => {
                miAssignMaterial.DropDownItems.Clear();
                var miDefMat = new ToolStripMenuItem("Varsayılan Malzeme");
                miDefMat.Click += (sender, args) => {
                    if (selectedLineIds.Count == 0) return;
                    SaveState();
                    foreach (var lid in selectedLineIds) { var line = lines.FirstOrDefault(l => l.Id == lid); if (line != null) line.MaterialName = ""; }
                    RefreshLists(); canvas.Invalidate();
                };
                miAssignMaterial.DropDownItems.Add(miDefMat);
                miAssignMaterial.DropDownItems.Add(new ToolStripSeparator());
                foreach (var m in FreeBodySolver.Core.MaterialDatabase.LoadMaterials())
                {
                    var miMat = new ToolStripMenuItem(m.Name);
                    miMat.Click += (sender, args) => {
                        if (selectedLineIds.Count == 0) return;
                        SaveState();
                        foreach (var lid in selectedLineIds) { var line = lines.FirstOrDefault(l => l.Id == lid); if (line != null) line.MaterialName = m.Name; }
                        RefreshLists(); canvas.Invalidate();
                    };
                    miAssignMaterial.DropDownItems.Add(miMat);
                }
            };

            // 3. ORYANTASYON (AÇI)
            var miOrientation = new ToolStripMenuItem("Oryantasyon (Açı)");
            miOrientation.Click += (s, e) => {
                if (selectedLineIds.Count == 0) { MessageBox.Show("Önce bir çizgi seçin.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                float current = 0f;
                var firstLine = lines.FirstOrDefault(l => l.Id == selectedLineIds.First());
                if (firstLine != null) current = firstLine.Orientation;
                using (var f = new Form() { Text = "Oryantasyon (Derece)", ClientSize = new Size(260, 100), StartPosition = FormStartPosition.CenterParent })
                {
                    var lbl = new Label { Text = "Açı (deg):", Location = new Point(8, 12), AutoSize = true };
                    var num = new NumericUpDown { Location = new Point(90, 10), Width = 140, Minimum = -360, Maximum = 360, DecimalPlaces = 1, Increment = 1, Value = (decimal)current };
                    var btnOk = new Button { Text = "OK", Location = new Point(40, 50), DialogResult = DialogResult.OK };
                    var btnCancel = new Button { Text = "İptal", Location = new Point(140, 50), DialogResult = DialogResult.Cancel };
                    f.Controls.AddRange(new Control[] { lbl, num, btnOk, btnCancel }); f.AcceptButton = btnOk; f.CancelButton = btnCancel;
                    if (f.ShowDialog(this) == DialogResult.OK)
                    {
                        SaveState();
                        float ang = (float)num.Value;
                        foreach (var lid in selectedLineIds) { var ln = lines.FirstOrDefault(x => x.Id == lid); if (ln != null) ln.Orientation = ang; }
                        RefreshLists(); canvas.Invalidate();
                    }
                }
            };

            // 4. UÇ SERBESTLİKLERİ (ANKASTRELİK)
            var miSprings = new ToolStripMenuItem("Uç Serbestlikleri (Ankastrelik Oranı)");
            miSprings.Click += (s, e) => {
                if (selectedLineIds.Count == 0) return;
                var firstL = lines.FirstOrDefault(l => l.Id == selectedLineIds.First());
                if (firstL == null) return;
                using (var f = new Form() { Text = "Uç Ankastrelik Oranları", Size = new Size(340, 220), StartPosition = FormStartPosition.CenterParent })
                {
                    var lblInfo = new Label() { Text = "0.0 = Tam Mafsal (Serbest)\n1.0 = Tam Ankastre (Rijit)\nAradaki değerler yarı-rijit bağ ifade eder.", Location = new Point(10, 10), AutoSize = true, ForeColor = Color.DimGray };
                    var lblA = new Label() { Text = "A Ucu:", Location = new Point(10, 70), AutoSize = true, Font = new Font(this.Font, FontStyle.Bold) };
                    var trkA = new TrackBar() { Location = new Point(70, 65), Width = 180, Minimum = 0, Maximum = 10, TickFrequency = 1 };
                    trkA.Value = (firstL.SpringMA == -1) ? 10 : (int)(Math.Round(firstL.SpringMA * 10));
                    var valA = new Label() { Text = (trkA.Value / 10.0).ToString("0.0"), Location = new Point(260, 70), AutoSize = true };
                    trkA.ValueChanged += (sender, args) => { valA.Text = (trkA.Value / 10.0).ToString("0.0"); };

                    var lblB = new Label() { Text = "B Ucu:", Location = new Point(10, 120), AutoSize = true, Font = new Font(this.Font, FontStyle.Bold) };
                    var trkB = new TrackBar() { Location = new Point(70, 115), Width = 180, Minimum = 0, Maximum = 10, TickFrequency = 1 };
                    trkB.Value = (firstL.SpringMB == -1) ? 10 : (int)(Math.Round(firstL.SpringMB * 10));
                    var valB = new Label() { Text = (trkB.Value / 10.0).ToString("0.0"), Location = new Point(260, 120), AutoSize = true };
                    trkB.ValueChanged += (sender, args) => { valB.Text = (trkB.Value / 10.0).ToString("0.0"); };

                    var btnOk = new Button() { Text = "Uygula", Location = new Point(110, 160), Width = 100, DialogResult = DialogResult.OK };
                    f.Controls.AddRange(new Control[] { lblInfo, lblA, trkA, valA, lblB, trkB, valB, btnOk });
                    f.AcceptButton = btnOk;
                    if (f.ShowDialog(this) == DialogResult.OK)
                    {
                        double setA = trkA.Value / 10.0; double setB = trkB.Value / 10.0;
                        if (setA >= 0.99) setA = -1; if (setB >= 0.99) setB = -1;
                        SaveState();
                        foreach (var lid in selectedLineIds) { var ln = lines.FirstOrDefault(x => x.Id == lid); if (ln != null) { ln.SpringMA = setA; ln.SpringMB = setB; } }
                        RefreshLists(); canvas.Invalidate();
                    }
                }
            };

            // 5. ÇİZGİ YÜKÜ (LINE LOAD)
            var miLoad = new ToolStripMenuItem("Çizgi Yükü Ekle (Line Load)");
            miLoad.Click += BtnAddLoadLine_Click;

            // 6. DSM PARAMETRELERİ
            var miDsmParams = new ToolStripMenuItem("Buckling Parameters");
            miDsmParams.Click += (s, e) => {
                if (selectedLineIds.Count == 0) return;
                var firstL = lines.FirstOrDefault(l => l.Id == selectedLineIds.First());
                if (firstL == null) return;

                string lenUnit = FreeBodySolver.Solver.FemSolver.IsImperial ? "ft" : "m";
                using (var f = new FreeBodySolver.UI.BucklingParametersForm(lenUnit))
                {
                    f.SetSection(GetCachedProfile(firstL.SectionName));
                    TextBox txtCrlP = new TextBox { Text = firstL.Lf_crl_P.ToString(CultureInfo.InvariantCulture), Width = 80 };
                    TextBox txtCrdP = new TextBox { Text = firstL.Lf_crd_P.ToString(CultureInfo.InvariantCulture), Width = 80 };
                    TextBox txtCrlMy = new TextBox { Text = firstL.Lf_crl_My.ToString(CultureInfo.InvariantCulture), Width = 80 };
                    TextBox txtCrdMy = new TextBox { Text = firstL.Lf_crd_My.ToString(CultureInfo.InvariantCulture), Width = 80 };
                    TextBox txtCrlMz = new TextBox { Text = firstL.Lf_crl_Mz.ToString(CultureInfo.InvariantCulture), Width = 80 };
                    TextBox txtCrdMz = new TextBox { Text = firstL.Lf_crd_Mz.ToString(CultureInfo.InvariantCulture), Width = 80 };
                    TextBox txtLy = f.TxtLy, txtLz = f.TxtLz, txtKy = f.TxtKy, txtKz = f.TxtKz, txtLt = f.TxtLt, txtKt = f.TxtKt, txtLtBot = f.TxtLtBot, txtKtBot = f.TxtKtBot;
                    double lineLen = Math.Sqrt(Math.Pow(nodes[firstL.B].X - nodes[firstL.A].X, 2) + Math.Pow(nodes[firstL.B].Y - nodes[firstL.A].Y, 2));
                    Func<double, double> defL = v => (v < 0 || Math.Abs(v - 1.0) < 1e-12) ? lineLen : v;
                    txtLy.Text = defL(firstL.Ly).ToString("0.0000", CultureInfo.InvariantCulture);
                    txtLz.Text = defL(firstL.Lz).ToString("0.0000", CultureInfo.InvariantCulture);
                    txtLt.Text = defL(firstL.Lt).ToString("0.0000", CultureInfo.InvariantCulture);
                    txtKy.Text = firstL.Ky.ToString("0.0000", CultureInfo.InvariantCulture);
                    txtKz.Text = firstL.Kz.ToString("0.0000", CultureInfo.InvariantCulture);
                    txtKt.Text = firstL.Kt.ToString("0.0000", CultureInfo.InvariantCulture);
                    txtLtBot.Text = defL(firstL.LtBot).ToString("0.0000", CultureInfo.InvariantCulture);
                    txtKtBot.Text = firstL.KtBot.ToString("0.0000", CultureInfo.InvariantCulture);
                    bool initLy = firstL.Ly < 0, initLz = firstL.Lz < 0, initLt = firstL.Lt < 0, initLtBot = firstL.LtBot < 0; f.ChkLy.Checked = initLy; f.ChkLz.Checked = initLz; f.ChkLt.Checked = initLt; f.ChkLtBot.Checked = initLtBot;
                    var initTxt = new System.Collections.Generic.Dictionary<TextBox, string> { { txtLy, txtLy.Text }, { txtLz, txtLz.Text }, { txtLt, txtLt.Text }, { txtKy, txtKy.Text }, { txtKz, txtKz.Text }, { txtKt, txtKt.Text }, { txtLtBot, txtLtBot.Text }, { txtKtBot, txtKtBot.Text } };

                    if (f.ShowDialog(this) == DialogResult.OK)
                    {
                        SaveState();
                        foreach (var lid in selectedLineIds)
                        {
                            var ln = lines.FirstOrDefault(x => x.Id == lid);
                            if (ln != null)
                            {
                                double.TryParse(txtCrlP.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double crlP); ln.Lf_crl_P = crlP;
                                double.TryParse(txtCrdP.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double crdP); ln.Lf_crd_P = crdP;
                                double.TryParse(txtCrlMy.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double crlMy); ln.Lf_crl_My = crlMy;
                                double.TryParse(txtCrdMy.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double crdMy); ln.Lf_crd_My = crdMy;
                                double.TryParse(txtCrlMz.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double crlMz); ln.Lf_crl_Mz = crlMz;
                                double.TryParse(txtCrdMz.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double crdMz); ln.Lf_crd_Mz = crdMz;

                                if (f.ChkLy.Checked) ln.Ly = -1; else if (initLy || initTxt[txtLy] != txtLy.Text) { double.TryParse(txtLy.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double ly); ln.Ly = ly; }
                                if (f.ChkLz.Checked) ln.Lz = -1; else if (initLz || initTxt[txtLz] != txtLz.Text) { double.TryParse(txtLz.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double lz); ln.Lz = lz; }
                                if (f.ChkLt.Checked) ln.Lt = -1; else if (initLt || initTxt[txtLt] != txtLt.Text) { double.TryParse(txtLt.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double lt); ln.Lt = lt; }
                                if (initTxt[txtKy] != txtKy.Text) { double.TryParse(txtKy.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double ky); ln.Ky = ky; }
                                if (initTxt[txtKz] != txtKz.Text) { double.TryParse(txtKz.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double kz); ln.Kz = kz; }
                                if (initTxt[txtKt] != txtKt.Text) { double.TryParse(txtKt.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double kt); ln.Kt = kt; }
                                if (f.ChkLtBot.Checked) ln.LtBot = -1; else if (initLtBot || initTxt[txtLtBot] != txtLtBot.Text) { double.TryParse(txtLtBot.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double ltBot); ln.LtBot = ltBot; }
                                if (initTxt[txtKtBot] != txtKtBot.Text) { double.TryParse(txtKtBot.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double ktBot); ln.KtBot = ktBot; }
                            }
                        }
                        RefreshLists();
                        canvas.Invalidate();
                    }
                }
            };

            // 7. ÇİZGİYİ SİL
            var miDelete = new ToolStripMenuItem("Çizgiyi Sil");
            miDelete.Click += BtnDeleteLine_Click;

            // MENÜYE EKLENTİLER
            lineContextMenu.Items.Add(miAssignSection);
            lineContextMenu.Items.Add(new ToolStripSeparator());
            lineContextMenu.Items.Add(miOrientation);
            lineContextMenu.Items.Add(miSprings);
            lineContextMenu.Items.Add(new ToolStripSeparator());
            lineContextMenu.Items.Add(miLoad);
            lineContextMenu.Items.Add(miDsmParams);
            lineContextMenu.Items.Add(new ToolStripSeparator());
            var miCopyMoveL = new ToolStripMenuItem("Copy / Move...");
            miCopyMoveL.Click += (s, e) => ShowCopyMoveDialog();
            lineContextMenu.Items.Add(miCopyMoveL);
            lineContextMenu.Items.Add(new ToolStripSeparator());
            lineContextMenu.Items.Add(miDelete);
        }

        private void topPanel_Paint(object sender, PaintEventArgs e)
        {

        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Design;

namespace FreeBodySolver
{
    public partial class NodeLineForm
    {
        private ToolStripMenuItem[] designItems = new ToolStripMenuItem[0];
        private FreeBodySolver.UI.GeometryToolForm nodeToolForm, lineToolForm, supportToolForm;

        // Builds a toolbar under the menu bar: one icon button per menu command, grouped like the menus.
        // Each button forwards to its menu item and mirrors its enabled/checked state.
        private void BuildMenuToolbar()
        {
            var toolbar = new ToolStrip
            {
                Dock = DockStyle.Top,
                GripStyle = ToolStripGripStyle.Hidden,
                ImageScalingSize = new Size(16, 16),
                Name = "menuToolbar",
                RenderMode = ToolStripRenderMode.System
            };

            foreach (ToolStripItem top in mainMenu.Items)
            {
                var topMenu = top as ToolStripMenuItem;
                if (topMenu == null) continue;
                int before = toolbar.Items.Count;
                if (before > 0) toolbar.Items.Add(new ToolStripSeparator());
                int groupStart = toolbar.Items.Count;
                AddToolbarButtons(toolbar, topMenu, topMenu);
                if (toolbar.Items.Count == groupStart && before > 0) toolbar.Items.RemoveAt(toolbar.Items.Count - 1);
            }

            // Controls dock from the highest index down, so sit just below the menu strip.
            int menuIndex = Controls.GetChildIndex(mainMenu);
            Controls.Add(toolbar);
            Controls.SetChildIndex(toolbar, menuIndex);
        }

        private void AddToolbarButtons(ToolStrip toolbar, ToolStripMenuItem parent, ToolStripMenuItem topMenu)
        {
            foreach (ToolStripItem child in parent.DropDownItems)
            {
                if (child is ToolStripSeparator)
                {
                    int last = toolbar.Items.Count - 1;
                    if (last >= 0 && !(toolbar.Items[last] is ToolStripSeparator)) toolbar.Items.Add(new ToolStripSeparator());
                    continue;
                }
                var item = child as ToolStripMenuItem;
                if (item == null) continue;
                if (item.HasDropDownItems) { AddToolbarButtons(toolbar, item, topMenu); continue; }
                toolbar.Items.Add(CreateToolbarButton(item, topMenu));
            }
            int tail = toolbar.Items.Count - 1;
            if (tail >= 0 && toolbar.Items[tail] is ToolStripSeparator && parent == topMenu) toolbar.Items.RemoveAt(tail);
        }

        private static ToolStripButton CreateToolbarButton(ToolStripMenuItem item, ToolStripMenuItem topMenu)
        {
            var button = new ToolStripButton
            {
                AutoSize = false,
                DisplayStyle = ToolStripItemDisplayStyle.Image,
                Image = FreeBodySolver.UI.ToolbarIcons.Create(item.Name),
                ImageScaling = ToolStripItemImageScaling.None,
                Margin = new Padding(1, 0, 1, 0),
                Name = "tb_" + item.Name,
                Size = new Size(24, 22)
            };

            Action sync = () =>
            {
                bool enabled = true;
                for (ToolStripItem it = item; it != null; it = it.OwnerItem) enabled &= it.Enabled;
                button.Enabled = enabled;
                button.Checked = item.Checked;
                string text = item.Text.Replace("&", "").TrimEnd('.');
                string group = topMenu.Text.Replace("&", "");
                string shortcut = item.ShortcutKeys != Keys.None ? " (" + new KeysConverter().ConvertToString(item.ShortcutKeys) + ")" : "";
                button.ToolTipText = group + " > " + text + shortcut;
                button.AccessibleName = text;
            };
            for (ToolStripItem it = item; it != null; it = it.OwnerItem)
            {
                it.EnabledChanged += (s, e) => sync();
                it.TextChanged += (s, e) => sync();
            }
            item.CheckedChanged += (s, e) => sync();
            button.Click += (s, e) => item.PerformClick();
            sync();
            return button;
        }

        private void BuildGeometryForms()
        {
            int shift = groupBox2.Width + 6;
            nodeToolForm = new FreeBodySolver.UI.GeometryToolForm("Geometry - Node", btnAddNode, lblNodeId, txtNodeId, lblNodeX, txtNodeX, lblNodeY, txtNodeY, btnAddNode, btnAddNodeOnLine, btnDeleteNode);
            lineToolForm = new FreeBodySolver.UI.GeometryToolForm("Geometry - Line", btnAddLine, lblLineA, txtLineA, lblLineB, txtLineB, btnAddLine, btnAddLineBySelect, btnDeleteLine);
            supportToolForm = new FreeBodySolver.UI.GeometryToolForm("Geometry - Support", null, btnAddSupport, btnDeleteSupport);
            topPanel.Controls.Remove(groupBox2);
            definitions.Left -= shift;
            groupBox1.Left -= shift;
        }

        private void MiExit_Click(object sender, EventArgs e) { Close(); }
        private void MiGeoNode_Click(object sender, EventArgs e) { nodeToolForm.ShowTool(this); }
        private void MiGeoLine_Click(object sender, EventArgs e) { lineToolForm.ShowTool(this); }
        private void MiGeoSupport_Click(object sender, EventArgs e) { supportToolForm.ShowTool(this); }
        private void MiMetric_Click(object sender, EventArgs e) { cmbUnitSystem.SelectedIndex = 0; }
        private void MiImperial_Click(object sender, EventArgs e) { cmbUnitSystem.SelectedIndex = 1; }
        private void MiDesignCode_Click(object sender, EventArgs e) { using (var dlg = new FreeBodySolver.UI.CodeSettingsDialog("Design Code")) dlg.ShowDialog(this); }
        private void MiDesignCheck_Click(object sender, EventArgs e) { RunDesignCheck(DesignCodeRegistry.Active); }
        private void MiConnections_Click(object sender, EventArgs e)
        {
            var c = DesignCodeRegistry.Active;
            if (c.IsImplemented) BtnConnections_Click(this, EventArgs.Empty);
            else MessageBox.Show(c.Name + " connections are not implemented yet (coming soon).", "Design", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        private void MiExportImage_Click(object sender, EventArgs e) { ExportCanvasImage(); }
        private void MiExportReport_Click(object sender, EventArgs e) { RunDesignCheck(DesignCodeRegistry.Active, true); }

        private void BuildMenu()
        {
            BuildMenuToolbar();
            BuildGeometryForms();
            Bind(miShowSectionInfo, chkShowSectionInfo);
            Bind(miShowLineIds, chkShowLineIds);
            Bind(miShowNodeIds, chkShowNodeIds);
            Bind(miShowMinMax, chkShowMinMax);
            Bind(miShowDimensions, chkShowDimensions);
            Bind(miShowUniformLoads, chkShowUniformLoads);
            Bind(miShowNodalLoads, chkShowNodalLoads);
            Bind(miShowDeflGroups, chkShowDeflGroups);
            Bind(miShowBuckling, chkShowBuckling);

            cmbUnitSystem.SelectedIndexChanged += (s, e) => SyncUnitMenu();
            SyncUnitMenu();

            designItems = new[] { miDesignCheck, miConnections };
            Action syncDesign = () => miDesign.Text = "&Design (" + DesignCodeRegistry.Active.Name + ")";
            syncDesign();
            DesignCodeRegistry.ActiveChanged += (s, e) => { syncDesign(); UpdateMenuState(); };
            UpdateMenuState();
        }

        private static void Bind(ToolStripMenuItem mi, CheckBox cb)
        {
            mi.Checked = cb.Checked;
            mi.Click += (s, e) => cb.Checked = !cb.Checked;
            cb.CheckedChanged += (s, e) => mi.Checked = cb.Checked;
        }

        private void SyncUnitMenu()
        {
            if (miMetric == null || miImperial == null) return;
            miMetric.Checked = cmbUnitSystem.SelectedIndex != 1;
            miImperial.Checked = cmbUnitSystem.SelectedIndex == 1;
        }

        private void UpdateMenuState()
        {
            if (mainMenu == null) return;
            if (miUndo != null) miUndo.Enabled = undoStack.Count > 0;
            if (miRedo != null) miRedo.Enabled = redoStack.Count > 0;
            foreach (var mi in designItems) mi.Enabled = isAnalyzed;
            if (miNodeLoad != null) miNodeLoad.Enabled = nodes.Count > 0;
            if (miLineLoad != null) miLineLoad.Enabled = lines.Count > 0;
            bool hasModel = nodes.Count > 0 || lines.Count > 0;
            if (miLoads != null) miLoads.Enabled = hasModel;
            if (miAnalysis != null) miAnalysis.Enabled = hasModel;
            if (miDesign != null) miDesign.Enabled = hasModel;
            if (miExport != null) miExport.Enabled = hasModel;
            if (miGeoLine != null) miGeoLine.Enabled = nodes.Count > 0;
            if (miGeoSupport != null) miGeoSupport.Enabled = nodes.Count > 0;
        }

        private void ExportCanvasImage()
        {
            using (var sfd = new SaveFileDialog { Filter = "PNG Image (*.png)|*.png", Title = "Export Model Image" })
            {
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                using (var bmp = new Bitmap(canvas.Width, canvas.Height))
                {
                    canvas.DrawToBitmap(bmp, new Rectangle(0, 0, canvas.Width, canvas.Height));
                    bmp.Save(sfd.FileName, ImageFormat.Png);
                }
            }
        }
    }
}

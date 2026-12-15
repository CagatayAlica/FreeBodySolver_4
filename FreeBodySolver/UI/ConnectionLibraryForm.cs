using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Models;

namespace FreeBodySolver.UI
{
    public class ConnectionLibraryForm : Form
    {
        private readonly ListBox lbF = new ListBox { Dock = DockStyle.Left, Width = 220 };
        private readonly ListBox lbC = new ListBox { Dock = DockStyle.Left, Width = 220 };
        private readonly TextBox fSummary = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, BackColor = SystemColors.Window };
        private readonly TextBox cSummary = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, BackColor = SystemColors.Window };
        private readonly ComboBox gGroup = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
        private readonly ComboBox gKind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
        private readonly List<ConnectionDef> shown = new List<ConnectionDef>();
        private bool loading;

        private const string GFF = "Flange-Flange", GFW = "Flange-Web", GWW = "Web-Web", GSP = "Splice";

        public ConnectionLibraryForm()
        {
            Text = "Connection Library";
            Size = new Size(760, 480);
            MinimumSize = new Size(640, 420);
            StartPosition = FormStartPosition.CenterParent;

            gGroup.Items.AddRange(new object[] { GFF, GFW, GWW, GSP });
            gKind.Items.AddRange(new object[] { FastenerKind.Screw, FastenerKind.Bolt, FastenerKind.Rivet });
            gGroup.SelectedIndex = 2; gKind.SelectedIndex = 0;

            var tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(BuildFastenerTab());
            tabs.TabPages.Add(BuildConnectionTab());
            tabs.SelectedIndexChanged += (s, e) => { FillConnections(); };
            Controls.Add(tabs);
            FormClosing += (s, e) => ConnectionLibrary.Save();

            FillFasteners(); FillConnections();
            if (lbF.Items.Count > 0) lbF.SelectedIndex = 0;
        }

        private static Panel ButtonBar(Action add, Action modify, Action del)
        {
            var btns = new Panel { Dock = DockStyle.Bottom, Height = 36 };
            var bNew = new Button { Text = "New", Location = new Point(8, 6), Width = 80 };
            var bMod = new Button { Text = "Modify", Location = new Point(94, 6), Width = 80 };
            var bDel = new Button { Text = "Delete", Location = new Point(180, 6), Width = 80 };
            bNew.Click += (s, e) => add(); bMod.Click += (s, e) => modify(); bDel.Click += (s, e) => del();
            btns.Controls.Add(bNew); btns.Controls.Add(bMod); btns.Controls.Add(bDel);
            return btns;
        }

        private TabPage BuildFastenerTab()
        {
            var page = new TabPage("Fasteners");
            var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
            right.Controls.Add(fSummary);
            page.Controls.Add(right); page.Controls.Add(lbF); page.Controls.Add(ButtonBar(NewFastener, ModifyFastener, DeleteFastener));
            lbF.SelectedIndexChanged += (s, e) => ShowSummary();
            lbF.DoubleClick += (s, e) => ModifyFastener();
            return page;
        }

        private bool NameTaken(string n)
        {
            return ConnectionLibrary.Fasteners.Any(f => string.Equals(f.Name, n, StringComparison.OrdinalIgnoreCase));
        }

        private void NewFastener()
        {
            var f = new FastenerDef { Name = "" };
            using (var dlg = new FastenerEditForm(f, true, NameTaken))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }
            ConnectionLibrary.Fasteners.Add(f);
            FillFasteners(); lbF.SelectedIndex = lbF.Items.Count - 1;
        }

        private void ModifyFastener()
        {
            int i = lbF.SelectedIndex; if (i < 0 || i >= ConnectionLibrary.Fasteners.Count) return;
            var f = ConnectionLibrary.Fasteners[i];
            string old = f.Name;
            var copy = new FastenerDef
            {
                Name = f.Name, Kind = f.Kind, D = f.D, Dw = f.Dw, Fnv = f.Fnv, Mf = f.Mf,
                Grade = f.Grade, Fnt = f.Fnt, ScrewNo = f.ScrewNo, Pss = f.Pss, Pts = f.Pts, Fu = f.Fu
            };
            using (var dlg = new FastenerEditForm(copy, false, NameTaken))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }
            f.Name = copy.Name; f.Kind = copy.Kind; f.D = copy.D; f.Dw = copy.Dw; f.Fnv = copy.Fnv; f.Mf = copy.Mf;
            f.Grade = copy.Grade; f.Fnt = copy.Fnt; f.ScrewNo = copy.ScrewNo; f.Pss = copy.Pss; f.Pts = copy.Pts; f.Fu = copy.Fu;
            if (old != f.Name) foreach (var c in ConnectionLibrary.Connections.Where(c => c.FastenerName == old)) c.FastenerName = f.Name;
            FillFasteners(); lbF.SelectedIndex = i;
        }

        private void DeleteFastener()
        {
            int i = lbF.SelectedIndex; if (i < 0 || i >= ConnectionLibrary.Fasteners.Count) return;
            var f = ConnectionLibrary.Fasteners[i];
            int used = ConnectionLibrary.Connections.Count(c => c.FastenerName == f.Name);
            string msg = used > 0 ? "'" + f.Name + "' is used by " + used + " connection(s). Delete anyway?" : "Delete '" + f.Name + "'?";
            if (MessageBox.Show(msg, Text, MessageBoxButtons.YesNo, used > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question) != DialogResult.Yes) return;
            ConnectionLibrary.Fasteners.RemoveAt(i);
            FillFasteners();
            if (lbF.Items.Count > 0) lbF.SelectedIndex = Math.Min(i, lbF.Items.Count - 1);
        }

        private void ShowSummary()
        {
            int i = lbF.SelectedIndex;
            fSummary.Text = (i < 0 || i >= ConnectionLibrary.Fasteners.Count) ? "" : ConnectionLibrary.Fasteners[i].Summary();
        }

        private TabPage BuildConnectionTab()
        {
            var page = new TabPage("Connections");
            var filter = new Panel { Dock = DockStyle.Top, Height = 34 };
            filter.Controls.Add(new Label { Text = "Group", Location = new Point(8, 10), AutoSize = true });
            gGroup.Location = new Point(55, 6); filter.Controls.Add(gGroup);
            filter.Controls.Add(new Label { Text = "Fastener", Location = new Point(210, 10), AutoSize = true });
            gKind.Location = new Point(270, 6); filter.Controls.Add(gKind);
            gGroup.SelectedIndexChanged += (s, e) => { if (!loading) FillConnections(); };
            gKind.SelectedIndexChanged += (s, e) => { if (!loading) FillConnections(); };

            var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
            right.Controls.Add(cSummary);
            page.Controls.Add(right); page.Controls.Add(lbC); page.Controls.Add(filter); page.Controls.Add(ButtonBar(NewConnection, ModifyConnection, DeleteConnection));
            lbC.SelectedIndexChanged += (s, e) => ShowConnSummary();
            lbC.DoubleClick += (s, e) => ModifyConnection();
            return page;
        }

        private FastenerKind CurKind { get { return gKind.SelectedItem is FastenerKind ? (FastenerKind)gKind.SelectedItem : FastenerKind.Screw; } }

        private bool Matches(ConnectionDef c)
        {
            string g = gGroup.SelectedItem as string;
            var fd = ConnectionLibrary.FindFastener(c.FastenerName);
            if (fd == null || fd.Kind != CurKind) return false;
            if (g == GSP) return c.Group == ConnectionGroup.Splice;
            if (c.Group != ConnectionGroup.FaceContact) return false;
            if (g == GFF) return c.Face == ContactFace.FlangeFlange;
            if (g == GFW) return c.Face == ContactFace.WebFlange;
            return c.Face == ContactFace.WebWeb;
        }

        private void FillFasteners()
        {
            loading = true; lbF.Items.Clear(); foreach (var f in ConnectionLibrary.Fasteners) lbF.Items.Add(f.Name + "  [" + f.Kind + "]"); loading = false;
            ShowSummary();
        }

        private void FillConnections()
        {
            loading = true;
            shown.Clear(); lbC.Items.Clear();
            foreach (var c in ConnectionLibrary.Connections.Where(Matches)) { shown.Add(c); lbC.Items.Add(c.Name); }
            loading = false;
            if (lbC.Items.Count > 0) lbC.SelectedIndex = 0; else ShowConnSummary();
        }

        private void ShowConnSummary()
        {
            if (loading) return;
            int i = lbC.SelectedIndex;
            cSummary.Text = (i < 0 || i >= shown.Count) ? "" : shown[i].Summary();
        }

        private void NewConnection()
        {
            string g = gGroup.SelectedItem as string;
            if (!ConnectionLibrary.Fasteners.Any(f => f.Kind == CurKind)) { MessageBox.Show("Define a " + CurKind + " in the Fasteners tab first.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            var c = new ConnectionDef { Name = "" };
            if (g == GSP) { c.Group = ConnectionGroup.Splice; c.Face = ContactFace.WebWeb; }
            else
            {
                c.Group = ConnectionGroup.FaceContact;
                c.Face = g == GFF ? ContactFace.FlangeFlange : g == GFW ? ContactFace.WebFlange : ContactFace.WebWeb;
            }
            c.FastenerName = ConnectionLibrary.Fasteners.First(f => f.Kind == CurKind).Name;
            using (var dlg = new ConnectionEditForm(c, true, n => ConnectionLibrary.Connections.Any(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }
            ConnectionLibrary.Connections.Add(c);
            FillConnections();
            int idx = shown.IndexOf(c); if (idx >= 0) lbC.SelectedIndex = idx;
        }

        private void ModifyConnection()
        {
            int i = lbC.SelectedIndex; if (i < 0 || i >= shown.Count) return;
            var c = shown[i];
            var copy = new ConnectionDef { Name = c.Name, Face = c.Face, Group = c.Group, FastenerName = c.FastenerName, Coordinates = c.Coordinates };
            using (var dlg = new ConnectionEditForm(copy, false, n => false))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }
            c.FastenerName = copy.FastenerName; c.Coordinates = copy.Coordinates;
            FillConnections();
            int idx = shown.IndexOf(c);
            if (idx >= 0) lbC.SelectedIndex = idx;
        }

        private void DeleteConnection()
        {
            int i = lbC.SelectedIndex; if (i < 0 || i >= shown.Count) return;
            if (MessageBox.Show("Delete '" + shown[i].Name + "'?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            ConnectionLibrary.Connections.Remove(shown[i]);
            FillConnections();
            if (lbC.Items.Count > 0) lbC.SelectedIndex = Math.Min(i, lbC.Items.Count - 1);
        }
    }
}

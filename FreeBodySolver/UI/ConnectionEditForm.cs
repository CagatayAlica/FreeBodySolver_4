using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Models;

namespace FreeBodySolver.UI
{
    public class ConnectionEditForm : Form
    {
        private readonly ConnectionDef def;
        private readonly bool isNew;
        private readonly Func<string, bool> nameTaken;

        private readonly TextBox tbName = new TextBox();
        private readonly Label lblGroup = new Label { AutoSize = true };
        private readonly ComboBox cbType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox cbFastener = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox tbCoords = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
        private readonly Label info = new Label { AutoSize = false, ForeColor = Color.DimGray };

        public ConnectionEditForm(ConnectionDef def, bool isNew, Func<string, bool> nameTaken)
        {
            this.def = def; this.isNew = isNew; this.nameTaken = nameTaken;
            Text = isNew ? "New Connection" : "Modify Connection";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(500, 400);

            Row(0, "Name", tbName, 280);
            Row(1, "Group", lblGroup, 0);
            Row(2, "Fastener type", cbType, 120);
            Row(3, "Fastener", cbFastener, 280);
            Controls.Add(new Label { Text = "Coordinates x,y (" + Units.LenU + ")", Location = new Point(12, 158), AutoSize = true });
            tbCoords.Location = new Point(12, 178); tbCoords.Size = new Size(476, 100);
            Controls.Add(tbCoords);
            info.Location = new Point(12, 284); info.Size = new Size(476, 70);
            Controls.Add(info);

            var ok = new Button { Text = "OK", Location = new Point(320, 366), Width = 80 };
            var cancel = new Button { Text = "Cancel", Location = new Point(406, 366), Width = 80, DialogResult = DialogResult.Cancel };
            ok.Click += (s, e) => OnOk();
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;

            cbType.Items.Add(FastenerKind.Screw); cbType.Items.Add(FastenerKind.Bolt);
            if (def.Group != ConnectionGroup.Splice) cbType.Items.Add(FastenerKind.Rivet);

            tbName.Text = def.Name; tbName.Enabled = isNew;
            lblGroup.Text = def.Group == ConnectionGroup.Splice ? "Splice" : "Face contact - " + def.Face;
            var fd = ConnectionLibrary.FindFastener(def.FastenerName);
            cbType.SelectedItem = fd != null && cbType.Items.Contains(fd.Kind) ? fd.Kind : FastenerKind.Screw;
            FillFasteners();
            if (def.FastenerName != null && cbFastener.Items.Contains(def.FastenerName)) cbFastener.SelectedItem = def.FastenerName;
            tbCoords.Text = string.IsNullOrWhiteSpace(def.Coordinates) ? "" : string.Join("; ", def.GetPattern().Select(p => Units.FmtLen(p.X) + "," + Units.FmtLen(p.Y)));
            cbType.SelectedIndexChanged += (s, e) => FillFasteners();
            tbCoords.TextChanged += (s, e) => UpdateInfo();
            UpdateInfo();
        }

        private void Row(int row, string label, Control c, int width)
        {
            Controls.Add(new Label { Text = label, Location = new Point(12, 18 + row * 32), AutoSize = true });
            c.Location = new Point(150, 14 + row * 32);
            if (width > 0) c.Width = width;
            Controls.Add(c);
        }

        private void FillFasteners()
        {
            var k = cbType.SelectedItem is FastenerKind ? (FastenerKind)cbType.SelectedItem : FastenerKind.Screw;
            cbFastener.Items.Clear();
            foreach (var f in ConnectionLibrary.Fasteners.Where(f => f.Kind == k)) cbFastener.Items.Add(f.Name);
            if (cbFastener.Items.Count > 0) cbFastener.SelectedIndex = 0;
        }

        private ConnectionDef Preview()
        {
            return new ConnectionDef { Coordinates = ToMm(tbCoords.Text) };
        }

        private static string ToMm(string text)
        {
            if (!Units.Imperial || string.IsNullOrWhiteSpace(text)) return text ?? "";
            var parts = new System.Collections.Generic.List<string>();
            foreach (var part in text.Split(new[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var xy = part.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                float x, y;
                if (xy.Length == 2 && float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
                    parts.Add((Units.LenIn(x)).ToString("0.####", CultureInfo.InvariantCulture) + "," + (Units.LenIn(y)).ToString("0.####", CultureInfo.InvariantCulture));
                else parts.Add(part);
            }
            return string.Join("; ", parts);
        }

        private void UpdateInfo()
        {
            var pts = Preview().GetPattern();
            info.Text = "Pattern (" + pts.Count + " fastener" + (pts.Count > 1 ? "s" : "") + ", " + Units.LenU + "): "
                + string.Join("; ", pts.Select(p => Units.FmtLen(p.X) + "," + Units.FmtLen(p.Y)))
                + "\r\nSeparate points with ; or new line, x and y with comma or space. Empty = one fastener at the center.";
        }

        private bool CoordsValid()
        {
            if (string.IsNullOrWhiteSpace(tbCoords.Text)) return true;
            foreach (var part in tbCoords.Text.Split(new[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (string.IsNullOrWhiteSpace(part)) continue;
                var xy = part.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                float x, y;
                if (xy.Length != 2 || !float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) return false;
            }
            return true;
        }

        private void OnOk()
        {
            string name = tbName.Text.Trim();
            if (name.Length == 0) { MessageBox.Show("Name is required.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (isNew && nameTaken(name)) { MessageBox.Show("A connection with this name already exists.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!(cbFastener.SelectedItem is string)) { MessageBox.Show("Select a fastener.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!CoordsValid()) { MessageBox.Show("Coordinates could not be parsed. Use x,y pairs separated by ; or new line.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            def.Name = name;
            def.FastenerName = (string)cbFastener.SelectedItem;
            def.Coordinates = ToMm(tbCoords.Text).Trim();
            DialogResult = DialogResult.OK;
        }
    }
}

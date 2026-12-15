using System;
using System.Drawing;
using System.Windows.Forms;
using FreeBodySolver.Design;

namespace FreeBodySolver.UI
{
    public class CodeSettingsDialog : Form
    {
        private readonly ComboBox cmbCode;

        public CodeSettingsDialog(string title)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            ClientSize = new Size(360, 110);

            var lbl = new Label { Text = "Standard:", Location = new Point(15, 18), AutoSize = true };
            cmbCode = new ComboBox { Location = new Point(85, 15), Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var c in DesignCodeRegistry.Codes) cmbCode.Items.Add(c.Name + (c.IsImplemented ? "" : " (coming soon)"));
            cmbCode.SelectedIndex = Math.Max(0, DesignCodeRegistry.IndexOf(DesignCodeRegistry.Active));

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(185, 65), Width = 75 };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(270, 65), Width = 75 };
            ok.Click += (s, e) => DesignCodeRegistry.Active = DesignCodeRegistry.Codes[cmbCode.SelectedIndex];
            AcceptButton = ok; CancelButton = cancel;
            Controls.AddRange(new Control[] { lbl, cmbCode, ok, cancel });
        }
    }
}

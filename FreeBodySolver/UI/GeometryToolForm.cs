using System;
using System.Drawing;
using System.Windows.Forms;

namespace FreeBodySolver.UI
{
    public class GeometryToolForm : Form
    {
        public GeometryToolForm(string title, Button acceptButton, params Control[] controls)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            MaximizeBox = false; MinimizeBox = false;

            int minX = int.MaxValue, minY = int.MaxValue, maxX = 0, maxY = 0;
            foreach (var c in controls)
            {
                minX = Math.Min(minX, c.Left); minY = Math.Min(minY, c.Top);
                maxX = Math.Max(maxX, c.Right); maxY = Math.Max(maxY, c.Bottom);
            }
            int dx = 10 - minX, dy = 10 - minY;
            foreach (var c in controls)
            {
                var old = c.Parent; if (old != null) old.Controls.Remove(c);
                c.Location = new Point(c.Left + dx, c.Top + dy);
                Controls.Add(c);
            }
            ClientSize = new Size(maxX + dx + 10, maxY + dy + 10);
            if (acceptButton != null) AcceptButton = acceptButton;
        }

        public void ShowTool(Form owner)
        {
            if (!Visible)
            {
                Location = new Point(owner.Left + 30, owner.Top + 110);
                Show(owner);
            }
            else Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            base.OnFormClosing(e);
        }
    }
}

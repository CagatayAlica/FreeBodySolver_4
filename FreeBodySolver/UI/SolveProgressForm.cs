using System;
using System.Drawing;
using System.Windows.Forms;

namespace FreeBodySolver.UI
{
    public class SolveProgressForm : Form
    {
        private readonly TextBox txtLog;
        private readonly Button btnClose;
        private readonly DateTime start = DateTime.Now;

        public SolveProgressForm()
        {
            Text = "Analiz Durumu";
            ClientSize = new Size(620, 380);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            txtLog = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 9F), BackColor = Color.White };
            btnClose = new Button { Text = "Kapat", Dock = DockStyle.Bottom, Height = 30, Enabled = false };
            btnClose.Click += (s, e) => Close();
            Controls.Add(txtLog);
            Controls.Add(btnClose);
        }

        public void Log(string msg)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), msg); return; }
            txtLog.AppendText($"[{(DateTime.Now - start).TotalSeconds:0.00} s] {msg}{Environment.NewLine}");
        }

        public void Finish()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(Finish)); return; }
            btnClose.Enabled = true;
        }
    }
}

using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FreeBodySolver.UI
{
    public sealed class WaitDialog : Form
    {
        private WaitDialog(string message)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ControlBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(320, 80);
            Text = "Please wait";
            var lbl = new Label { Text = message, AutoSize = false, Location = new Point(12, 12), Size = new Size(296, 24), TextAlign = ContentAlignment.MiddleLeft };
            var bar = new ProgressBar { Style = ProgressBarStyle.Marquee, Location = new Point(12, 44), Size = new Size(296, 18) };
            Controls.Add(lbl);
            Controls.Add(bar);
        }

        public static async Task<T> RunAsync<T>(Form owner, string message, Func<T> work, int delayMs = 2000)
        {
            var task = Task.Run(work);
            if (await Task.WhenAny(task, Task.Delay(delayMs)) == task) return await task;
            using (var dlg = new WaitDialog(message))
            {
                dlg.Show(owner);
                owner.Enabled = false;
                try { return await task; }
                finally { owner.Enabled = true; dlg.Close(); }
            }
        }

        public static IDisposable StartDelayed(Form owner, string message, int delayMs = 2000)
        {
            return new DelayedWait(owner, message, delayMs);
        }

        private sealed class DelayedWait : IDisposable
        {
            private readonly Form owner; private readonly string message;
            private readonly object sync = new object();
            private readonly System.Threading.ManualResetEvent cancelEvt = new System.Threading.ManualResetEvent(false);
            private readonly Rectangle ownerBounds;
            private WaitDialog dlg; private bool cancelled, ownerDisabled;

            public DelayedWait(Form o, string msg, int delayMs)
            {
                owner = o; message = msg; ownerBounds = o.Bounds;
                var t = new System.Threading.Thread(() => Run(delayMs)) { IsBackground = true, Name = "WaitDialogThread" };
                t.SetApartmentState(System.Threading.ApartmentState.STA);
                t.Start();
            }

            private void Run(int delayMs)
            {
                if (cancelEvt.WaitOne(delayMs)) return;
                var d = new WaitDialog(message);
                d.StartPosition = FormStartPosition.Manual;
                d.Location = new Point(ownerBounds.Left + (ownerBounds.Width - d.Width) / 2, ownerBounds.Top + (ownerBounds.Height - d.Height) / 2);
                d.Load += (s, e) =>
                {
                    bool close;
                    lock (sync) { close = cancelled; if (!close) dlg = d; }
                    if (close) { d.BeginInvoke(new Action(d.Close)); return; }
                    try { owner.BeginInvoke(new Action(() => { lock (sync) { if (cancelled) return; ownerDisabled = true; } owner.Enabled = false; })); } catch { }
                };
                Application.Run(d);
                d.Dispose();
            }

            public void Dispose()
            {
                WaitDialog d;
                lock (sync) { if (cancelled) return; cancelled = true; d = dlg; if (ownerDisabled) { ownerDisabled = false; owner.Enabled = true; } }
                cancelEvt.Set();
                if (d != null && d.IsHandleCreated) { try { d.BeginInvoke(new Action(d.Close)); } catch { } }
            }
        }

        public static IDisposable ShowNow(Form owner, string message)
        {
            var dlg = new WaitDialog(message);
            dlg.Show(owner);
            dlg.Refresh();
            owner.Enabled = false;
            return new Closer(owner, dlg);
        }

        private sealed class Closer : IDisposable
        {
            private readonly Form owner; private readonly WaitDialog dlg;
            public Closer(Form o, WaitDialog d) { owner = o; dlg = d; }
            public void Dispose() { owner.Enabled = true; dlg.Close(); dlg.Dispose(); }
        }
    }
}

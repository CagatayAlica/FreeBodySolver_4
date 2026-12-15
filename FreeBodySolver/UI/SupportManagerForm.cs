using System;
using System.Drawing;
using System.Windows.Forms;
using FreeBodySolver.Models;

namespace FreeBodySolver.UI
{
    public class SupportManagerForm : Form
    {
        public SupportCondition ResultCondition { get; private set; }

        private CheckBox chkTx, chkTy;
        private CheckBox chkRz;

        public SupportManagerForm(SupportCondition currentCondition = null)
        {
            this.Text = "Mesnet Şartları (Support Conditions)";
            this.Size = new Size(350, 190);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;

            Label lblTrans = new Label { Text = "Ötelenme (Translation):", Location = new Point(20, 20), AutoSize = true, Font = new Font(this.Font, FontStyle.Bold) };
            chkTx = new CheckBox { Text = "Tx (X Yönünde Tutulu)", Location = new Point(20, 45), AutoSize = true };
            chkTy = new CheckBox { Text = "Ty (Y Yönünde Tutulu)", Location = new Point(20, 70), AutoSize = true };

            Label lblRot = new Label { Text = "Dönme (Rotation):", Location = new Point(180, 20), AutoSize = true, Font = new Font(this.Font, FontStyle.Bold) };
            chkRz = new CheckBox { Text = "Rz (Düzlem içi dönme tutulu)", Location = new Point(180, 45), AutoSize = true };

            if (currentCondition != null)
            {
                chkTx.Checked = currentCondition.Tx; chkTy.Checked = currentCondition.Ty;
                chkRz.Checked = currentCondition.Rz;
            }

            Button btnOk = new Button { Text = "Uygula", Location = new Point(150, 100), Width = 80, BackColor = Color.LightGreen, DialogResult = DialogResult.OK };
            Button btnCancel = new Button { Text = "İptal", Location = new Point(240, 100), Width = 80, DialogResult = DialogResult.Cancel };

            btnOk.Click += (s, e) => {
                ResultCondition = new SupportCondition(chkTx.Checked, chkTy.Checked, chkRz.Checked, false, false, false);
            };

            this.Controls.AddRange(new Control[] { lblTrans, chkTx, chkTy, lblRot, chkRz, btnOk, btnCancel });
            this.AcceptButton = btnOk; this.CancelButton = btnCancel;
        }
    }
}
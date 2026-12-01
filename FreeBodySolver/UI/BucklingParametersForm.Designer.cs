namespace FreeBodySolver.UI
{
    partial class BucklingParametersForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            this.grpGlob = new System.Windows.Forms.GroupBox();
            this.lblLy = new System.Windows.Forms.Label();
            this.txtLy = new System.Windows.Forms.TextBox();
            this.chkLy = new System.Windows.Forms.CheckBox();
            this.lblLz = new System.Windows.Forms.Label();
            this.txtLz = new System.Windows.Forms.TextBox();
            this.chkLz = new System.Windows.Forms.CheckBox();
            this.lblKy = new System.Windows.Forms.Label();
            this.txtKy = new System.Windows.Forms.TextBox();
            this.lblKz = new System.Windows.Forms.Label();
            this.txtKz = new System.Windows.Forms.TextBox();
            this.chkLtBot = new System.Windows.Forms.CheckBox();
            this.chkLt = new System.Windows.Forms.CheckBox();
            this.grpLtb = new System.Windows.Forms.GroupBox();
            this.grpTop = new System.Windows.Forms.GroupBox();
            this.lblLtTop = new System.Windows.Forms.Label();
            this.txtLt = new System.Windows.Forms.TextBox();
            this.lblKtTop = new System.Windows.Forms.Label();
            this.txtKt = new System.Windows.Forms.TextBox();
            this.grpBot = new System.Windows.Forms.GroupBox();
            this.lblLtBot = new System.Windows.Forms.Label();
            this.txtLtBot = new System.Windows.Forms.TextBox();
            this.lblKtBot = new System.Windows.Forms.Label();
            this.txtKtBot = new System.Windows.Forms.TextBox();
            this.btnOk = new System.Windows.Forms.Button();
            this.btnClose = new System.Windows.Forms.Button();
            this.pictureBox1 = new System.Windows.Forms.PictureBox();
            this.grpGlob.SuspendLayout();
            this.grpLtb.SuspendLayout();
            this.grpTop.SuspendLayout();
            this.grpBot.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).BeginInit();
            this.SuspendLayout();
            // 
            // grpGlob
            // 
            this.grpGlob.Controls.Add(this.lblLy);
            this.grpGlob.Controls.Add(this.txtLy);
            this.grpGlob.Controls.Add(this.chkLy);
            this.grpGlob.Controls.Add(this.lblLz);
            this.grpGlob.Controls.Add(this.txtLz);
            this.grpGlob.Controls.Add(this.chkLz);
            this.grpGlob.Controls.Add(this.lblKy);
            this.grpGlob.Controls.Add(this.txtKy);
            this.grpGlob.Controls.Add(this.lblKz);
            this.grpGlob.Controls.Add(this.txtKz);
            this.grpGlob.Location = new System.Drawing.Point(9, 9);
            this.grpGlob.Name = "grpGlob";
            this.grpGlob.Size = new System.Drawing.Size(623, 121);
            this.grpGlob.TabIndex = 0;
            this.grpGlob.TabStop = false;
            this.grpGlob.Text = "Global Buckling Values";
            // 
            // lblLy
            // 
            this.lblLy.AutoSize = true;
            this.lblLy.Location = new System.Drawing.Point(9, 22);
            this.lblLy.Name = "lblLy";
            this.lblLy.Size = new System.Drawing.Size(224, 13);
            this.lblLy.TabIndex = 0;
            this.lblLy.Text = "Ly (Strong Axis Unbraced Length / XY Plane):";
            // 
            // txtLy
            // 
            this.txtLy.Location = new System.Drawing.Point(275, 19);
            this.txtLy.Name = "txtLy";
            this.txtLy.Size = new System.Drawing.Size(78, 20);
            this.txtLy.TabIndex = 1;
            // 
            // chkLy
            // 
            this.chkLy.AutoSize = true;
            this.chkLy.Location = new System.Drawing.Point(359, 21);
            this.chkLy.Name = "chkLy";
            this.chkLy.Size = new System.Drawing.Size(96, 17);
            this.chkLy.TabIndex = 20;
            this.chkLy.Text = "Member length";
            this.chkLy.UseVisualStyleBackColor = true;
            // 
            // lblLz
            // 
            this.lblLz.AutoSize = true;
            this.lblLz.Location = new System.Drawing.Point(9, 46);
            this.lblLz.Name = "lblLz";
            this.lblLz.Size = new System.Drawing.Size(222, 13);
            this.lblLz.TabIndex = 2;
            this.lblLz.Text = "Lz (Weak Axis Unbraced Length / XZ Plane):";
            // 
            // txtLz
            // 
            this.txtLz.Location = new System.Drawing.Point(275, 43);
            this.txtLz.Name = "txtLz";
            this.txtLz.Size = new System.Drawing.Size(78, 20);
            this.txtLz.TabIndex = 3;
            // 
            // chkLz
            // 
            this.chkLz.AutoSize = true;
            this.chkLz.Location = new System.Drawing.Point(359, 45);
            this.chkLz.Name = "chkLz";
            this.chkLz.Size = new System.Drawing.Size(96, 17);
            this.chkLz.TabIndex = 20;
            this.chkLz.Text = "Member length";
            this.chkLz.UseVisualStyleBackColor = true;
            // 
            // lblKy
            // 
            this.lblKy.AutoSize = true;
            this.lblKy.Location = new System.Drawing.Point(9, 70);
            this.lblKy.Name = "lblKy";
            this.lblKy.Size = new System.Drawing.Size(172, 13);
            this.lblKy.TabIndex = 4;
            this.lblKy.Text = "Ky (Strong Axis Eff. Length Factor):";
            // 
            // txtKy
            // 
            this.txtKy.Location = new System.Drawing.Point(275, 68);
            this.txtKy.Name = "txtKy";
            this.txtKy.Size = new System.Drawing.Size(78, 20);
            this.txtKy.TabIndex = 5;
            // 
            // lblKz
            // 
            this.lblKz.AutoSize = true;
            this.lblKz.Location = new System.Drawing.Point(9, 94);
            this.lblKz.Name = "lblKz";
            this.lblKz.Size = new System.Drawing.Size(170, 13);
            this.lblKz.TabIndex = 6;
            this.lblKz.Text = "Kz (Weak Axis Eff. Length Factor):";
            // 
            // txtKz
            // 
            this.txtKz.Location = new System.Drawing.Point(275, 92);
            this.txtKz.Name = "txtKz";
            this.txtKz.Size = new System.Drawing.Size(78, 20);
            this.txtKz.TabIndex = 7;
            // 
            // chkLtBot
            // 
            this.chkLtBot.AutoSize = true;
            this.chkLtBot.Location = new System.Drawing.Point(208, 19);
            this.chkLtBot.Name = "chkLtBot";
            this.chkLtBot.Size = new System.Drawing.Size(96, 17);
            this.chkLtBot.TabIndex = 20;
            this.chkLtBot.Text = "Member length";
            this.chkLtBot.UseVisualStyleBackColor = true;
            // 
            // chkLt
            // 
            this.chkLt.AutoSize = true;
            this.chkLt.Location = new System.Drawing.Point(212, 21);
            this.chkLt.Name = "chkLt";
            this.chkLt.Size = new System.Drawing.Size(96, 17);
            this.chkLt.TabIndex = 20;
            this.chkLt.Text = "Member length";
            this.chkLt.UseVisualStyleBackColor = true;
            // 
            // grpLtb
            // 
            this.grpLtb.Controls.Add(this.grpTop);
            this.grpLtb.Controls.Add(this.grpBot);
            this.grpLtb.Location = new System.Drawing.Point(9, 139);
            this.grpLtb.Name = "grpLtb";
            this.grpLtb.Size = new System.Drawing.Size(720, 95);
            this.grpLtb.TabIndex = 1;
            this.grpLtb.TabStop = false;
            this.grpLtb.Text = "Lateral Torsional Buckling";
            // 
            // grpTop
            // 
            this.grpTop.Controls.Add(this.lblLtTop);
            this.grpTop.Controls.Add(this.txtLt);
            this.grpTop.Controls.Add(this.chkLt);
            this.grpTop.Controls.Add(this.lblKtTop);
            this.grpTop.Controls.Add(this.txtKt);
            this.grpTop.Location = new System.Drawing.Point(9, 17);
            this.grpTop.Name = "grpTop";
            this.grpTop.Size = new System.Drawing.Size(345, 69);
            this.grpTop.TabIndex = 0;
            this.grpTop.TabStop = false;
            this.grpTop.Text = "Top Flange Values";
            // 
            // lblLtTop
            // 
            this.lblLtTop.AutoSize = true;
            this.lblLtTop.Location = new System.Drawing.Point(9, 22);
            this.lblLtTop.Name = "lblLtTop";
            this.lblLtTop.Size = new System.Drawing.Size(111, 13);
            this.lblLtTop.TabIndex = 0;
            this.lblLtTop.Text = "Lt (Unbraced Length):";
            // 
            // txtLt
            // 
            this.txtLt.Location = new System.Drawing.Point(142, 19);
            this.txtLt.Name = "txtLt";
            this.txtLt.Size = new System.Drawing.Size(65, 20);
            this.txtLt.TabIndex = 1;
            // 
            // lblKtTop
            // 
            this.lblKtTop.AutoSize = true;
            this.lblKtTop.Location = new System.Drawing.Point(9, 46);
            this.lblKtTop.Name = "lblKtTop";
            this.lblKtTop.Size = new System.Drawing.Size(95, 13);
            this.lblKtTop.TabIndex = 2;
            this.lblKtTop.Text = "Kt (Length Factor):";
            // 
            // txtKt
            // 
            this.txtKt.Location = new System.Drawing.Point(142, 43);
            this.txtKt.Name = "txtKt";
            this.txtKt.Size = new System.Drawing.Size(65, 20);
            this.txtKt.TabIndex = 3;
            // 
            // grpBot
            // 
            this.grpBot.Controls.Add(this.lblLtBot);
            this.grpBot.Controls.Add(this.txtLtBot);
            this.grpBot.Controls.Add(this.chkLtBot);
            this.grpBot.Controls.Add(this.lblKtBot);
            this.grpBot.Controls.Add(this.txtKtBot);
            this.grpBot.Location = new System.Drawing.Point(364, 17);
            this.grpBot.Name = "grpBot";
            this.grpBot.Size = new System.Drawing.Size(345, 69);
            this.grpBot.TabIndex = 1;
            this.grpBot.TabStop = false;
            this.grpBot.Text = "Bottom Flange Values";
            // 
            // lblLtBot
            // 
            this.lblLtBot.AutoSize = true;
            this.lblLtBot.Location = new System.Drawing.Point(9, 22);
            this.lblLtBot.Name = "lblLtBot";
            this.lblLtBot.Size = new System.Drawing.Size(111, 13);
            this.lblLtBot.TabIndex = 0;
            this.lblLtBot.Text = "Lt (Unbraced Length):";
            // 
            // txtLtBot
            // 
            this.txtLtBot.Location = new System.Drawing.Point(138, 17);
            this.txtLtBot.Name = "txtLtBot";
            this.txtLtBot.Size = new System.Drawing.Size(65, 20);
            this.txtLtBot.TabIndex = 1;
            // 
            // lblKtBot
            // 
            this.lblKtBot.AutoSize = true;
            this.lblKtBot.Location = new System.Drawing.Point(9, 46);
            this.lblKtBot.Name = "lblKtBot";
            this.lblKtBot.Size = new System.Drawing.Size(95, 13);
            this.lblKtBot.TabIndex = 2;
            this.lblKtBot.Text = "Kt (Length Factor):";
            // 
            // txtKtBot
            // 
            this.txtKtBot.Location = new System.Drawing.Point(138, 41);
            this.txtKtBot.Name = "txtKtBot";
            this.txtKtBot.Size = new System.Drawing.Size(65, 20);
            this.txtKtBot.TabIndex = 3;
            // 
            // btnOk
            // 
            this.btnOk.BackColor = System.Drawing.Color.LightSkyBlue;
            this.btnOk.DialogResult = System.Windows.Forms.DialogResult.OK;
            this.btnOk.Location = new System.Drawing.Point(567, 243);
            this.btnOk.Name = "btnOk";
            this.btnOk.Size = new System.Drawing.Size(77, 24);
            this.btnOk.TabIndex = 2;
            this.btnOk.Text = "Apply";
            this.btnOk.UseVisualStyleBackColor = false;
            // 
            // btnClose
            // 
            this.btnClose.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.btnClose.Location = new System.Drawing.Point(653, 243);
            this.btnClose.Name = "btnClose";
            this.btnClose.Size = new System.Drawing.Size(77, 24);
            this.btnClose.TabIndex = 3;
            this.btnClose.Text = "Close";
            this.btnClose.UseVisualStyleBackColor = true;
            // 
            // pictureBox1
            // 
            this.pictureBox1.Location = new System.Drawing.Point(638, 12);
            this.pictureBox1.Name = "pictureBox1";
            this.pictureBox1.Size = new System.Drawing.Size(80, 118);
            this.pictureBox1.TabIndex = 4;
            this.pictureBox1.TabStop = false;
            // 
            // BucklingParametersForm
            // 
            this.AcceptButton = this.btnOk;
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.CancelButton = this.btnClose;
            this.ClientSize = new System.Drawing.Size(742, 279);
            this.Controls.Add(this.pictureBox1);
            this.Controls.Add(this.grpGlob);
            this.Controls.Add(this.grpLtb);
            this.Controls.Add(this.btnOk);
            this.Controls.Add(this.btnClose);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "BucklingParametersForm";
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Buckling Parameters";
            this.grpGlob.ResumeLayout(false);
            this.grpGlob.PerformLayout();
            this.grpLtb.ResumeLayout(false);
            this.grpTop.ResumeLayout(false);
            this.grpTop.PerformLayout();
            this.grpBot.ResumeLayout(false);
            this.grpBot.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).EndInit();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.GroupBox grpGlob;
        private System.Windows.Forms.CheckBox chkLtBot;
        private System.Windows.Forms.CheckBox chkLt;
        private System.Windows.Forms.CheckBox chkLz;
        private System.Windows.Forms.CheckBox chkLy;
        private System.Windows.Forms.Label lblLy;
        private System.Windows.Forms.TextBox txtLy;
        private System.Windows.Forms.Label lblLz;
        private System.Windows.Forms.TextBox txtLz;
        private System.Windows.Forms.Label lblKy;
        private System.Windows.Forms.TextBox txtKy;
        private System.Windows.Forms.Label lblKz;
        private System.Windows.Forms.TextBox txtKz;
        private System.Windows.Forms.GroupBox grpLtb;
        private System.Windows.Forms.GroupBox grpTop;
        private System.Windows.Forms.Label lblLtTop;
        private System.Windows.Forms.TextBox txtLt;
        private System.Windows.Forms.Label lblKtTop;
        private System.Windows.Forms.TextBox txtKt;
        private System.Windows.Forms.GroupBox grpBot;
        private System.Windows.Forms.Label lblLtBot;
        private System.Windows.Forms.TextBox txtLtBot;
        private System.Windows.Forms.Label lblKtBot;
        private System.Windows.Forms.TextBox txtKtBot;
        private System.Windows.Forms.Button btnOk;
        private System.Windows.Forms.Button btnClose;
        private System.Windows.Forms.PictureBox pictureBox1;
    }
}

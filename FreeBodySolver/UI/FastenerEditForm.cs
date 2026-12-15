using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Models;

namespace FreeBodySolver.UI
{
    public class FastenerEditForm : Form
    {
        private readonly FastenerDef def;
        private readonly bool isNew;
        private readonly Func<string, bool> nameTaken;

        private readonly ComboBox cbType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox tbName = new TextBox();

        private readonly Panel pBolt = new Panel(), pScrew = new Panel(), pRivet = new Panel();

        private readonly ComboBox bGrade = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox bD = new TextBox(), bFnt = new TextBox { ReadOnly = true, BackColor = SystemColors.Control }, bFnv = new TextBox { ReadOnly = true, BackColor = SystemColors.Control };

        private readonly ComboBox sDia = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Label sDw = new Label { AutoSize = true };
        private readonly TextBox sPss = new TextBox(), sPts = new TextBox();

        private readonly TextBox rD = new TextBox(), rFnv = new TextBox(), rFnt = new TextBox(), rFu = new TextBox();

        public FastenerEditForm(FastenerDef def, bool isNew, Func<string, bool> nameTaken)
        {
            this.def = def; this.isNew = isNew; this.nameTaken = nameTaken;
            Text = isNew ? "New Fastener" : "Modify Fastener";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(480, 340);

            Controls.Add(new Label { Text = "Type", Location = new Point(12, 16), AutoSize = true });
            cbType.Location = new Point(170, 12); cbType.Width = 140;
            cbType.Items.AddRange(new object[] { FastenerKind.Bolt, FastenerKind.Screw, FastenerKind.Rivet });
            Controls.Add(cbType);
            Controls.Add(new Label { Text = "Name", Location = new Point(12, 46), AutoSize = true });
            tbName.Location = new Point(170, 42); tbName.Width = 280;
            Controls.Add(tbName);

            foreach (var p in new[] { pBolt, pScrew, pRivet })
            {
                p.Location = new Point(0, 76); p.Size = new Size(480, 220); Controls.Add(p);
            }

            bGrade.Items.AddRange(FastenerTables.BoltGrades);
            AddRow(pBolt, 0, "Grade", bGrade, 140);
            AddRow(pBolt, 1, "Diameter (" + Units.LenU + ")", bD, 100);
            AddRow(pBolt, 2, "Tension Nominal Stress Fnt (ksi)", bFnt, 100);
            AddRow(pBolt, 3, "Shear Nominal Stress Fnv (ksi)", bFnv, 100);

            foreach (var s in FastenerTables.ScrewSizes) sDia.Items.Add(s);
            AddRow(pScrew, 0, "Diameter", sDia, 210);
            AddRow(pScrew, 1, "dw (" + Units.LenU + ")  [2 x D, max " + Units.FmtLen(12.7) + " " + Units.LenU + "]", sDw, 100);
            AddRow(pScrew, 2, "Pss: nominal shear strength (" + Units.ForceU + ")", sPss, 100);
            AddRow(pScrew, 3, "Pts: nominal tension strength (" + Units.ForceU + ")", sPts, 100);
            AddRow(pScrew, 4, "\u03C6 (ff, LRFD)", new Label { Text = "0.50", AutoSize = true }, 60);
            pScrew.Controls.Add(new Label { Text = "Fu1 / Fu2 are taken from the member materials.", Location = new Point(12, 4 + 5 * 30 + 6), AutoSize = true, ForeColor = Color.DimGray });
            sDia.SelectedIndexChanged += (s, e) => UpdateDw();
            bGrade.SelectedIndexChanged += (s, e) =>
            {
                double fnt, fnv;
                if (FastenerTables.GradeStressKsi(bGrade.Text, out fnt, out fnv)) { bFnt.Text = F(fnt); bFnv.Text = F(fnv); }
            };

            pRivet.Controls.Add(new Label { Text = "Rivet - AISI S100 Section J5", Location = new Point(12, 4), AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
            AddRow(pRivet, 1, "Diameter (" + Units.LenU + ")", rD, 100);
            AddRow(pRivet, 2, "Shear Nominal Stress Fnv (" + Units.StressU + ")", rFnv, 100);
            AddRow(pRivet, 3, "Tension Nominal Stress Fnt (" + Units.StressU + ")", rFnt, 100);
            AddRow(pRivet, 4, "Rivet Tensile Strength Fu (" + Units.StressU + ")", rFu, 100);

            var ok = new Button { Text = "OK", Location = new Point(290, 302), Width = 80 };
            var cancel = new Button { Text = "Cancel", Location = new Point(376, 302), Width = 80, DialogResult = DialogResult.Cancel };
            ok.Click += (s, e) => OnOk();
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;

            cbType.SelectedIndexChanged += (s, e) => ShowPanel();
            LoadValues();
        }

        private static void AddRow(Panel p, int row, string label, Control c, int width)
        {
            p.Controls.Add(new Label { Text = label, Location = new Point(12, 8 + row * 30), AutoSize = true });
            c.Location = new Point(250, 4 + row * 30);
            if (!(c is Label)) c.Width = width;
            p.Controls.Add(c);
        }

        private static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        private static bool TryNum(string s, out double v)
        {
            return double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        private void ShowPanel()
        {
            var k = cbType.SelectedItem is FastenerKind ? (FastenerKind)cbType.SelectedItem : FastenerKind.Bolt;
            pBolt.Visible = k == FastenerKind.Bolt;
            pScrew.Visible = k == FastenerKind.Screw;
            pRivet.Visible = k == FastenerKind.Rivet;
        }

        private void UpdateDw()
        {
            var s = sDia.SelectedItem as ScrewSize;
            sDw.Text = s == null ? "" : Units.FmtLen(FastenerDef.ScrewDw(s.Mm));
        }

        private void LoadValues()
        {
            cbType.SelectedItem = def.Kind;
            tbName.Text = isNew ? "" : def.Name;
            cbType.Enabled = isNew;
            bGrade.SelectedIndex = Math.Max(0, Array.IndexOf(FastenerTables.BoltGrades, def.Grade));
            bD.Text = Units.FmtLen(def.D);
            var match = FastenerTables.ScrewSizes.FirstOrDefault(x => x.No == def.ScrewNo)
                ?? FastenerTables.ScrewSizes.OrderBy(x => Math.Abs(x.Mm - def.D)).First();
            sDia.SelectedItem = match;
            sPss.Text = Units.FmtForce(def.Pss); sPts.Text = Units.FmtForce(def.Pts);
            rD.Text = Units.FmtLen(def.D); rFnv.Text = Units.FmtStress(def.Fnv); rFnt.Text = Units.FmtStress(def.Fnt); rFu.Text = Units.FmtStress(def.Fu);
            ShowPanel(); UpdateDw();
        }

        private bool Pos(string text, string what, out double v)
        {
            if (!TryNum(text, out v) || v <= 0) { MessageBox.Show(what + " must be a positive number.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
            return true;
        }

        private bool NonNeg(string text, string what, out double v)
        {
            if (!TryNum(text, out v) || v < 0) { MessageBox.Show(what + " must be zero or a positive number.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
            return true;
        }

        private void OnOk()
        {
            string name = tbName.Text.Trim();
            if (name.Length == 0) { MessageBox.Show("Name is required.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if ((isNew || name != def.Name) && nameTaken(name)) { MessageBox.Show("A fastener with this name already exists.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var kind = (FastenerKind)cbType.SelectedItem;
            double d, fnt, fnv, pss, pts, fu;
            switch (kind)
            {
                case FastenerKind.Bolt:
                    if (!Pos(bD.Text, "Diameter", out d)) return;
                    if (!FastenerTables.GradeStress(bGrade.Text, out fnt, out fnv)) { MessageBox.Show("Select a grade.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    def.Grade = bGrade.Text.Trim(); def.D = Units.LenIn(d); def.Fnt = fnt; def.Fnv = fnv;
                    break;
                case FastenerKind.Screw:
                    var sz = sDia.SelectedItem as ScrewSize;
                    if (sz == null) { MessageBox.Show("Select a screw diameter.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    if (!NonNeg(sPss.Text, "Pss", out pss) || !NonNeg(sPts.Text, "Pts", out pts)) return;
                    def.ScrewNo = sz.No; def.D = sz.Mm; def.Dw = FastenerDef.ScrewDw(sz.Mm); def.Pss = Units.ForceIn(pss); def.Pts = Units.ForceIn(pts);
                    break;
                default:
                    if (!Pos(rD.Text, "Diameter", out d) || !Pos(rFnv.Text, "Shear nominal stress", out fnv) || !Pos(rFnt.Text, "Tension nominal stress", out fnt) || !Pos(rFu.Text, "Rivet Fu", out fu)) return;
                    def.D = Units.LenIn(d); def.Fnv = Units.StressIn(fnv); def.Fnt = Units.StressIn(fnt); def.Fu = Units.StressIn(fu);
                    break;
            }
            def.Name = name; def.Kind = kind;
            DialogResult = DialogResult.OK;
        }
    }
}

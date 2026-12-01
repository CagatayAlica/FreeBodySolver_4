using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Models;
using FreeBodySolver.Sections;

namespace FreeBodySolver.UI
{
    public partial class BucklingParametersForm : Form
    {
        private SectionGenerator section;

        public void SetSection(SectionProfile prof)
        {
            section = null;
            if (prof != null)
            {
                var gen = new SectionGenerator();
                if (prof.ShapeType == "Lipped C Shape")
                    gen.GenerateLippedC(prof.A, prof.B, prof.C, prof.t, prof.R, 2, 4, 4, 3, prof.IsDoubleProfile, prof.MirrorOffset);
                else
                    gen.GenerateUShape(prof.A, prof.B, prof.t, prof.R, 4, 4, 3, prof.IsDoubleProfile, prof.MirrorOffset);
                section = gen;
            }
            pictureBox1.Invalidate();
        }

        private void PictureBox1_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (section == null || section.Nodes.Count < 2) return;

            float minX = section.Nodes.Min(n => n.X), maxX = section.Nodes.Max(n => n.X);
            float minY = section.Nodes.Min(n => n.Y), maxY = section.Nodes.Max(n => n.Y);
            if (section.MirroredNodes.Count > 0)
            {
                minX = Math.Min(minX, section.MirroredNodes.Min(n => n.X)); maxX = Math.Max(maxX, section.MirroredNodes.Max(n => n.X));
                minY = Math.Min(minY, section.MirroredNodes.Min(n => n.Y)); maxY = Math.Max(maxY, section.MirroredNodes.Max(n => n.Y));
            }
            if (Math.Abs(maxX - minX) < 1e-3f) { minX -= 10; maxX += 10; }
            if (Math.Abs(maxY - minY) < 1e-3f) { minY -= 10; maxY += 10; }

            float w = pictureBox1.ClientSize.Width, h = pictureBox1.ClientSize.Height;
            float margin = 14f;
            float zoom = Math.Max(0.001f, Math.Min((w - 2 * margin) / (maxX - minX), (h - 2 * margin) / (maxY - minY)));
            float cx = (minX + maxX) / 2f, cy = (minY + maxY) / 2f;
            var pan = new PointF(w / 2f - cx * zoom, h / 2f + cy * zoom);
            Func<PointF, PointF> toPix = p => new PointF(pan.X + p.X * zoom, pan.Y - p.Y * zoom);

            if (section.MirroredNodes.Count > 1)
                using (var penM = new Pen(Color.OrangeRed, 2f))
                    for (int i = 0; i < section.MirroredNodes.Count - 1; i++)
                        g.DrawLine(penM, toPix(section.MirroredNodes[i]), toPix(section.MirroredNodes[i + 1]));
            using (var pen = new Pen(Color.DarkBlue, 2f))
                for (int i = 0; i < section.Nodes.Count - 1; i++)
                    g.DrawLine(pen, toPix(section.Nodes[i]), toPix(section.Nodes[i + 1]));

            float axisLen = Math.Min(w, h) * 0.3f;
            PointF cg = toPix(new PointF(0, 0));
            using (var penZ = new Pen(Color.Blue, 2f))
            {
                g.DrawLine(penZ, cg.X, cg.Y, cg.X, cg.Y - axisLen);
                g.FillPolygon(Brushes.Blue, new[] { new PointF(cg.X, cg.Y - axisLen - 6), new PointF(cg.X - 4, cg.Y - axisLen + 3), new PointF(cg.X + 4, cg.Y - axisLen + 3) });
            }
            g.DrawString("Z", this.Font, Brushes.Blue, cg.X + 4, cg.Y - axisLen - 12);
            using (var penY = new Pen(Color.Green, 2f))
            {
                g.DrawLine(penY, cg.X, cg.Y, cg.X + axisLen, cg.Y);
                g.FillPolygon(Brushes.Green, new[] { new PointF(cg.X + axisLen + 6, cg.Y), new PointF(cg.X + axisLen - 3, cg.Y - 4), new PointF(cg.X + axisLen - 3, cg.Y + 4) });
            }
            g.DrawString("Y", this.Font, Brushes.Green, cg.X + axisLen + 6, cg.Y + 2);
        }

        public BucklingParametersForm()
        {
            InitializeComponent();
            pictureBox1.BackColor = Color.White;
            pictureBox1.BorderStyle = BorderStyle.FixedSingle;
            pictureBox1.Paint += PictureBox1_Paint;
            pictureBox1.Resize += (s, e) => pictureBox1.Invalidate();
            chkLy.CheckedChanged += (s, e) => txtLy.Enabled = !chkLy.Checked; chkLz.CheckedChanged += (s, e) => txtLz.Enabled = !chkLz.Checked; chkLt.CheckedChanged += (s, e) => txtLt.Enabled = !chkLt.Checked; chkLtBot.CheckedChanged += (s, e) => txtLtBot.Enabled = !chkLtBot.Checked;
            foreach (var tb in new[] { txtLy, txtLz, txtKy, txtKz, txtLt, txtKt, txtLtBot, txtKtBot })
            {
                tb.Leave += (s, e) =>
                {
                    var t = (TextBox)s;
                    double v;
                    if (double.TryParse(t.Text.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v))
                        t.Text = v.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture);
                };
            }
        }

        public CheckBox ChkLy { get { return chkLy; } }
        public CheckBox ChkLz { get { return chkLz; } }
        public CheckBox ChkLt { get { return chkLt; } }
        public CheckBox ChkLtBot { get { return chkLtBot; } }

        public BucklingParametersForm(string lenUnit) : this()
        {
            lblLy.Text = "Ly (Strong Axis Unbraced Length / XY Plane) [" + lenUnit + "]:";
            lblLz.Text = "Lz (Strong Axis Unbraced Length / XZ Plane) [" + lenUnit + "]:";
            lblLtTop.Text = "Lt [" + lenUnit + "]:";
            lblLtBot.Text = "Lt [" + lenUnit + "]:";
        }

        public TextBox TxtLy { get { return txtLy; } }
        public TextBox TxtLz { get { return txtLz; } }
        public TextBox TxtKy { get { return txtKy; } }
        public TextBox TxtKz { get { return txtKz; } }
        public TextBox TxtLt { get { return txtLt; } }
        public TextBox TxtKt { get { return txtKt; } }
        public TextBox TxtLtBot { get { return txtLtBot; } }
        public TextBox TxtKtBot { get { return txtKtBot; } }
    }
}

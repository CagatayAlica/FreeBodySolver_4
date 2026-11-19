using System;
using System.Drawing;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Sections;
using FreeBodySolver.Models;
using FreeBodySolver.Core;

namespace FreeBodySolver.UI
{
    public class SectionViewerForm : Form
    {
        private PictureBox canvas;
        private SectionGenerator section;
        private DataGridView dgvProperties;
        private ListBox lstLibrary;

        private ComboBox cmbShapeType;
        private TextBox txtA, txtB, txtC, txtR, txtT, txtProfileName, txtMirrorOffset;
        private Button btnSaveProfile;
        private Button btnUpdateProfile;
        private CheckBox chkDoubleProfile;
        private float zoom = 1f;
        private PointF pan = new PointF(0, 0);
        private bool isUpdatingUI = false;

        private TextBox txtPcrl, txtPcrd, txtMFlangecrl, txtMFlangecrd, txtMWebcrl, txtMWebcrd, txtMLipcrl, txtMLipcrd;

        public SectionViewerForm()
        {
            this.Text = "Kesit Kütüphanesi ve Görüntüleyici";
            this.Size = new Size(1100, 750);
            this.StartPosition = FormStartPosition.CenterParent;
            section = new SectionGenerator();

            InitializeTopPanel();

            SplitContainer splitMain = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterDistance = 700 };

            canvas = new PictureBox { Dock = DockStyle.Fill, BackColor = Color.White };
            canvas.Paint += Canvas_Paint;
            canvas.Resize += (s, e) => { ZoomExtent(); canvas.Invalidate(); };
            canvas.MouseWheel += (s, e) =>
            {
                if (section.Nodes.Count == 0) return;
                var mousePt = e.Location;
                var worldBefore = new PointF((mousePt.X - pan.X) / zoom, (pan.Y - mousePt.Y) / zoom);
                zoom *= (e.Delta > 0) ? 1.15f : (1f / 1.15f);
                pan = new PointF(mousePt.X - worldBefore.X * zoom, mousePt.Y + worldBefore.Y * zoom);
                canvas.Invalidate();
            };
            canvas.MouseEnter += (s, e) => canvas.Focus();

            SplitContainer splitRight = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 250 };

            lstLibrary = new ListBox { Dock = DockStyle.Fill, Font = new Font(this.Font.FontFamily, 10f) };
            lstLibrary.SelectedIndexChanged += LstLibrary_SelectedIndexChanged;

            ContextMenuStrip ctxLibrary = new ContextMenuStrip();
            var miDelete = new ToolStripMenuItem("Sil (Delete)");
            miDelete.Click += (s, e) => { if (lstLibrary.SelectedItem != null) { SectionDatabase.DeleteProfile(lstLibrary.SelectedItem.ToString()); RefreshLibraryList(); } };
            ctxLibrary.Items.Add(miDelete);
            lstLibrary.ContextMenuStrip = ctxLibrary;

            GroupBox grpLibrary = new GroupBox { Text = "Kayıtlı Kesitler", Dock = DockStyle.Fill };
            grpLibrary.Controls.Add(lstLibrary);

            dgvProperties = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.WhiteSmoke
            };
            dgvProperties.Columns.Add("Prop", "Özellik / Düğüm");
            dgvProperties.Columns.Add("Val", "Değer");

            GroupBox grpProps = new GroupBox { Text = "Kesit Özellikleri (EN 1993-1-3)", Dock = DockStyle.Fill };
            grpProps.Controls.Add(dgvProperties);

            splitRight.Panel1.Controls.Add(grpLibrary);
            splitRight.Panel2.Controls.Add(grpProps);
            splitMain.Panel1.Controls.Add(canvas);
            splitMain.Panel2.Controls.Add(splitRight);

            Panel pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 45 };
            this.Controls.Add(pnlBottom);

            Button btnClose = new Button { Text = "Kapat", Width = 100, Height = 30, Location = new Point(pnlBottom.Width - 115, 7), Anchor = AnchorStyles.Bottom | AnchorStyles.Right, BackColor = Color.LightCoral, Font = new Font(this.Font, FontStyle.Bold) };
            btnClose.Click += (s, e) => this.Close();
            pnlBottom.Controls.Add(btnClose);
            pnlBottom.BringToFront();

            this.Controls.Add(splitMain);
            splitMain.BringToFront();

            RefreshLibraryList();
            GenerateSection();
        }

        protected override void OnShown(EventArgs e) { base.OnShown(e); ZoomExtent(); canvas.Invalidate(); }

        private void InitializeTopPanel()
        {
            Panel pnlTop = new Panel { Dock = DockStyle.Top, Height = 180 };
            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(5) };

            Label lblShape = new Label { Text = "Tip:", AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
            cmbShapeType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
            cmbShapeType.Items.AddRange(new object[] { "Lipped C Shape", "U Shape" });
            cmbShapeType.SelectedIndex = 0;
            cmbShapeType.SelectedIndexChanged += (s, e) => { txtC.Enabled = cmbShapeType.SelectedIndex == 0; };

            Label lblA = new Label { Text = "A:", AutoSize = true, Margin = new Padding(10, 8, 3, 3) };
            txtA = new TextBox { Width = 45, Text = "90" };
            Label lblB = new Label { Text = "B:", AutoSize = true, Margin = new Padding(10, 8, 3, 3) };
            txtB = new TextBox { Width = 45, Text = "50" };
            Label lblC = new Label { Text = "C:", AutoSize = true, Margin = new Padding(10, 8, 3, 3) };
            txtC = new TextBox { Width = 45, Text = "15" };
            Label lblR = new Label { Text = "R:", AutoSize = true, Margin = new Padding(10, 8, 3, 3) };
            txtR = new TextBox { Width = 45, Text = "2.5" };
            Label lblT = new Label { Text = "t:", AutoSize = true, Margin = new Padding(10, 8, 3, 3) };
            txtT = new TextBox { Width = 45, Text = "1.5" };

            txtPcrl = new TextBox { Width = 40, Text = "1.0" }; txtPcrd = new TextBox { Width = 40, Text = "1.0" };
            txtMFlangecrl = new TextBox { Width = 40, Text = "1.0" }; txtMFlangecrd = new TextBox { Width = 40, Text = "1.0" };
            txtMWebcrl = new TextBox { Width = 40, Text = "1.0" }; txtMWebcrd = new TextBox { Width = 40, Text = "1.0" };
            txtMLipcrl = new TextBox { Width = 40, Text = "1.0" }; txtMLipcrd = new TextBox { Width = 40, Text = "1.0" };


            chkDoubleProfile = new CheckBox { Text = "Çift Profil (Mirror)", AutoSize = true, Margin = new Padding(15, 8, 3, 3) };
            Label lblOffset = new Label { Text = "Gap (mm):", AutoSize = true, Margin = new Padding(10, 8, 3, 3) };
            txtMirrorOffset = new TextBox { Width = 50, Text = "5" };

            Label lblName = new Label { Text = "Profil Adı:", AutoSize = true, Margin = new Padding(30, 8, 3, 3), Font = new Font(this.Font, FontStyle.Bold) };
            txtProfileName = new TextBox { Width = 140, Text = "C90x50x15x1.5" };
            btnSaveProfile = new Button { Text = "Kaydet", Width = 80, BackColor = Color.LightSkyBlue, Margin = new Padding(3, 3, 3, 3) };
            btnSaveProfile.Click += BtnSaveProfile_Click;
            btnUpdateProfile = new Button { Text = "Güncelle", Width = 80, BackColor = Color.LightGreen, Margin = new Padding(3, 3, 3, 3) };
            btnUpdateProfile.Click += BtnUpdateProfile_Click;

            flow.Controls.AddRange(new Control[] { lblShape, cmbShapeType, lblA, txtA, lblB, txtB, lblC, txtC, lblR, txtR, lblT, txtT, chkDoubleProfile, lblOffset, txtMirrorOffset, lblName, txtProfileName, btnSaveProfile });

            cmbShapeType.SelectedIndexChanged += (s, e) => { txtC.Enabled = cmbShapeType.SelectedIndex == 0; GenerateSection(); };
            txtA.TextChanged += (s, e) => GenerateSection();
            txtB.TextChanged += (s, e) => GenerateSection();
            txtC.TextChanged += (s, e) => GenerateSection();
            txtR.TextChanged += (s, e) => GenerateSection();
            txtT.TextChanged += (s, e) => GenerateSection();
            chkDoubleProfile.CheckedChanged += (s, e) => GenerateSection();
            txtMirrorOffset.TextChanged += (s, e) => GenerateSection();

            flow.Controls.AddRange(new Control[] {
                lblShape, cmbShapeType, lblA, txtA, lblB, txtB, lblC, txtC, lblR, txtR, lblT, txtT,
                chkDoubleProfile, lblOffset, txtMirrorOffset,
                new Label { Text = "Axial (crl/crd):", AutoSize = true, Margin = new Padding(10, 8, 3, 3) }, txtPcrl, txtPcrd,
                new Label { Text = "Flange Comp (crl/crd):", AutoSize = true, Margin = new Padding(10, 8, 3, 3) }, txtMFlangecrl, txtMFlangecrd,
                new Label { Text = "Web Comp (crl/crd):", AutoSize = true, Margin = new Padding(10, 8, 3, 3) }, txtMWebcrl, txtMWebcrd,
                new Label { Text = "Lip Comp (crl/crd):", AutoSize = true, Margin = new Padding(10, 8, 3, 3) }, txtMLipcrl, txtMLipcrd,
                lblName, txtProfileName, btnSaveProfile, btnUpdateProfile // <-- Buraya eklendi
                });


            pnlTop.Controls.Add(flow);
            this.Controls.Add(pnlTop);
        }

        private void RefreshLibraryList()
        {
            isUpdatingUI = true; lstLibrary.Items.Clear();
            foreach (var p in SectionDatabase.LoadProfiles()) lstLibrary.Items.Add(p.Name);
            isUpdatingUI = false;
        }

        private void LstLibrary_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isUpdatingUI || lstLibrary.SelectedItem == null) return;
            var profile = SectionDatabase.LoadProfiles().FirstOrDefault(x => x.Name == lstLibrary.SelectedItem.ToString());
            if (profile != null)
            {
                cmbShapeType.SelectedItem = profile.ShapeType;
                txtA.Text = profile.A.ToString(CultureInfo.InvariantCulture);
                txtB.Text = profile.B.ToString(CultureInfo.InvariantCulture);
                txtC.Text = profile.C.ToString(CultureInfo.InvariantCulture);
                txtR.Text = profile.R.ToString(CultureInfo.InvariantCulture);
                txtT.Text = profile.t.ToString(CultureInfo.InvariantCulture);
                txtPcrl.Text = profile.P_crl.ToString(CultureInfo.InvariantCulture);
                txtPcrd.Text = profile.P_crd.ToString(CultureInfo.InvariantCulture);
                txtMFlangecrl.Text = profile.M_Flange_crl.ToString(CultureInfo.InvariantCulture);
                txtMFlangecrd.Text = profile.M_Flange_crd.ToString(CultureInfo.InvariantCulture);
                txtMWebcrl.Text = profile.M_Web_crl.ToString(CultureInfo.InvariantCulture);
                txtMWebcrd.Text = profile.M_Web_crd.ToString(CultureInfo.InvariantCulture);
                txtMLipcrl.Text = profile.M_Lip_crl.ToString(CultureInfo.InvariantCulture);
                txtMLipcrd.Text = profile.M_Lip_crd.ToString(CultureInfo.InvariantCulture);
                chkDoubleProfile.Checked = profile.IsDoubleProfile;
                txtMirrorOffset.Text = profile.MirrorOffset.ToString(CultureInfo.InvariantCulture);
                txtProfileName.Text = profile.Name;
                GenerateSection();
            }
        }

        private void BtnSaveProfile_Click(object sender, EventArgs e)
        {
            string pName = txtProfileName.Text.Trim();
            if (string.IsNullOrEmpty(pName)) { MessageBox.Show("Lütfen bir profil adı girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (SectionDatabase.LoadProfiles().Any(x => x.Name.Equals(pName, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show($"'{pName}' isminde bir kesit kütüphanede zaten mevcut!", "İsim Çakışması", MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
            }
            var profile = new SectionProfile
            {
                IsDoubleProfile = chkDoubleProfile.Checked,
                MirrorOffset = ParseVal(txtMirrorOffset, 5f),
                Name = pName,
                ShapeType = cmbShapeType.SelectedItem.ToString(),
                A = ParseVal(txtA, 90f),
                B = ParseVal(txtB, 50f),
                C = ParseVal(txtC, 15f),
                R = ParseVal(txtR, 2.5f),
                t = ParseVal(txtT, 1.5f),
                P_crl = ParseVal(txtPcrl, 1f),
                P_crd = ParseVal(txtPcrd, 1f),
                M_Flange_crl = ParseVal(txtMFlangecrl, 1f),
                M_Flange_crd = ParseVal(txtMFlangecrd, 1f),
                M_Web_crl = ParseVal(txtMWebcrl, 1f),
                M_Web_crd = ParseVal(txtMWebcrd, 1f),
                M_Lip_crl = ParseVal(txtMLipcrl, 1f),
                M_Lip_crd = ParseVal(txtMLipcrd, 1f)
            };
            SectionDatabase.SaveProfile(profile); RefreshLibraryList();
            MessageBox.Show($"'{pName}' kütüphaneye başarıyla kaydedildi.", "Kayıt Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void BtnUpdateProfile_Click(object sender, EventArgs e)
        {
            string pName = txtProfileName.Text.Trim();
            if (string.IsNullOrEmpty(pName)) { MessageBox.Show("Lütfen bir profil adı girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            // Kaydetmekten farklı olarak, burada profilin kütüphanede ZATEN OLMASINI bekliyoruz
            if (!SectionDatabase.LoadProfiles().Any(x => x.Name.Equals(pName, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show($"'{pName}' isminde bir kesit bulunamadı. Yeni kesit oluşturmak için 'Kaydet' butonunu kullanın.", "Bulunamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var profile = new SectionProfile
            {
                IsDoubleProfile = chkDoubleProfile.Checked,
                MirrorOffset = ParseVal(txtMirrorOffset, 5f),
                Name = pName,
                ShapeType = cmbShapeType.SelectedItem.ToString(),
                A = ParseVal(txtA, 90f),
                B = ParseVal(txtB, 50f),
                C = ParseVal(txtC, 15f),
                R = ParseVal(txtR, 2.5f),
                t = ParseVal(txtT, 1.5f),
                P_crl = ParseVal(txtPcrl, 1f),
                P_crd = ParseVal(txtPcrd, 1f),
                M_Flange_crl = ParseVal(txtMFlangecrl, 1f),
                M_Flange_crd = ParseVal(txtMFlangecrd, 1f),
                M_Web_crl = ParseVal(txtMWebcrl, 1f),
                M_Web_crd = ParseVal(txtMWebcrd, 1f),
                M_Lip_crl = ParseVal(txtMLipcrl, 1f),
                M_Lip_crd = ParseVal(txtMLipcrd, 1f)
            };

            SectionDatabase.SaveProfile(profile);
            RefreshLibraryList();
            MessageBox.Show($"'{pName}' başarıyla güncellendi.", "Güncelleme Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private float ParseVal(TextBox txt, float defaultVal)
        {
            if (float.TryParse(txt.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out float result)) return result;
            return defaultVal;
        }

        private void GenerateSection()
        {
            float A = ParseVal(txtA, 90f); float B = ParseVal(txtB, 50f); float C = ParseVal(txtC, 15f);
            float R = ParseVal(txtR, 2.5f); float t = ParseVal(txtT, 1.5f);
            bool isDouble = chkDoubleProfile.Checked;
            float offset = ParseVal(txtMirrorOffset, 5f);

            section = new SectionGenerator();
            if (cmbShapeType.SelectedIndex == 0) section.GenerateLippedC(A, B, C, t, R, 2, 4, 4, 3, isDouble, offset);
            else section.GenerateUShape(A, B, t, R, 4, 4, 3, isDouble, offset);

            LoadPropertiesToGrid();
            ZoomExtent();
            canvas.Invalidate();
        }

        private void LoadPropertiesToGrid()
        {
            dgvProperties.Rows.Clear();
            dgvProperties.Rows.Add("Alan (Ag)", $"{section.Area:0.00} mm²");
            dgvProperties.Rows.Add("Ağ. Mer. Y (y_gc)", $"{section.OriginalCy:0.00} mm");
            dgvProperties.Rows.Add("Ağ. Mer. Z (z_gc)", $"{section.OriginalCz:0.00} mm");
            dgvProperties.Rows.Add("Atalet (Iy)", $"{section.Iyy:0.00} mm⁴");
            dgvProperties.Rows.Add("Atalet (Iz)", $"{section.Izz:0.00} mm⁴");
            dgvProperties.Rows.Add("Çarpım Atalet (Iyz)", $"{section.Iyz:0.00} mm⁴");
            dgvProperties.Rows.Add("Asal Atalet 1 (Iξ)", $"{section.PrincipalI1:0.00} mm⁴");
            dgvProperties.Rows.Add("Asal Atalet 2 (Iη)", $"{section.PrincipalI2:0.00} mm⁴");
            dgvProperties.Rows.Add("Asal Açı (α)", $"{section.AlphaDeg:0.00}°");
            dgvProperties.Rows.Add("Burulma Sabiti (It)", $"{section.It:0.00} mm⁴");
            dgvProperties.Rows.Add("Warping Sabiti (Iw)", $"{section.Iw:0.00} mm⁶");
            dgvProperties.Rows.Add("Kayma Merkezi Y (y_sc)", $"{section.Ysc:0.00} mm");
            dgvProperties.Rows.Add("Kayma Merkezi Z (z_sc)", $"{section.Zsc:0.00} mm");

            dgvProperties.Rows.Add("---", "---");

            for (int i = 0; i < section.Nodes.Count; i++)
            {
                dgvProperties.Rows.Add($"Node {i + 1}", $"y: {section.Nodes[i].X + section.OriginalCy:0.00} | z: {section.Nodes[i].Y + section.OriginalCz:0.00}");
            }

            if (section.MirroredNodes.Count > 0)
            {
                dgvProperties.Rows.Add("---", "---");
                for (int i = 0; i < section.MirroredNodes.Count; i++)
                {
                    dgvProperties.Rows.Add($"Mirror Node {i + 1}", $"y: {section.MirroredNodes[i].X + section.OriginalCy:0.00} | z: {section.MirroredNodes[i].Y + section.OriginalCz:0.00}");
                }
            }
        }

        private void ZoomExtent()
        {
            if (section == null || section.Nodes.Count == 0) return;
            float minX = section.Nodes.Min(n => n.X); float maxX = section.Nodes.Max(n => n.X);
            float minY = section.Nodes.Min(n => n.Y); float maxY = section.Nodes.Max(n => n.Y);

            if (section.MirroredNodes.Count > 0)
            {
                minX = Math.Min(minX, section.MirroredNodes.Min(n => n.X)); maxX = Math.Max(maxX, section.MirroredNodes.Max(n => n.X));
                minY = Math.Min(minY, section.MirroredNodes.Min(n => n.Y)); maxY = Math.Max(maxY, section.MirroredNodes.Max(n => n.Y));
            }
            if (Math.Abs(maxX - minX) < 1e-3f) { minX -= 10; maxX += 10; }
            if (Math.Abs(maxY - minY) < 1e-3f) { minY -= 10; maxY += 10; }

            int w = canvas.ClientSize.Width > 0 ? canvas.ClientSize.Width : 600;
            int h = canvas.ClientSize.Height > 0 ? canvas.ClientSize.Height : 400;
            float margin = 60f;
            float sx = (w - 2 * margin) / (maxX - minX); float sy = (h - 2 * margin) / (maxY - minY);
            zoom = Math.Max(0.001f, Math.Min(sx, sy));
            float cx = (minX + maxX) / 2f; float cy = (minY + maxY) / 2f;
            pan = new PointF(w / 2f - cx * zoom, h / 2f + cy * zoom);
        }

        private void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (section == null || section.Nodes.Count < 2) return;
            Func<PointF, PointF> toPix = (world) => new PointF(pan.X + world.X * zoom, pan.Y - world.Y * zoom);

            using (var nodeFont = new Font("Arial", 8f, FontStyle.Bold))
            {
                // Çift (Mirror) Kesit Çizimi ve Düğüm Numaraları
                if (section.MirroredNodes.Count > 0)
                {
                    using (var penM = new Pen(Color.OrangeRed, 2f))
                    {
                        for (int i = 0; i < section.MirroredNodes.Count - 1; i++)
                            g.DrawLine(penM, toPix(section.MirroredNodes[i]), toPix(section.MirroredNodes[i + 1]));
                    }

                    for (int i = 0; i < section.MirroredNodes.Count; i++)
                    {
                        PointF p = toPix(section.MirroredNodes[i]);
                        g.FillEllipse(Brushes.OrangeRed, p.X - 3, p.Y - 3, 6, 6);
                        g.DrawString("M" + (i + 1).ToString(), nodeFont, Brushes.DarkRed, p.X + 4, p.Y - 12);
                    }
                }

                // Ana Kesit Çizimi ve Düğüm Numaraları
                using (var pen = new Pen(Color.DarkBlue, 2f))
                {
                    for (int i = 0; i < section.Nodes.Count - 1; i++)
                        g.DrawLine(pen, toPix(section.Nodes[i]), toPix(section.Nodes[i + 1]));
                }

                for (int i = 0; i < section.Nodes.Count; i++)
                {
                    PointF p = toPix(section.Nodes[i]);
                    g.FillEllipse(Brushes.Red, p.X - 3, p.Y - 3, 6, 6);
                    g.DrawString((i + 1).ToString(), nodeFont, Brushes.Black, p.X + 4, p.Y - 12);
                }
            }

            // Eksen Çizimleri
            try
            {
                float axisLen = 60f;
                PointF cgPix = toPix(new PointF(0, 0)); // Ağırlık merkezi orijinde

                // Düşey Eksen Z (Mavi)
                using (var penZ = new Pen(Color.Blue, 3f))
                {
                    g.DrawLine(penZ, cgPix.X, cgPix.Y, cgPix.X, cgPix.Y - axisLen);
                    g.FillPolygon(Brushes.Blue, new PointF[] {
                        new PointF(cgPix.X, cgPix.Y - axisLen - 8),
                        new PointF(cgPix.X - 6, cgPix.Y - axisLen + 6),
                        new PointF(cgPix.X + 6, cgPix.Y - axisLen + 6)
                    });
                }
                g.DrawString("Z (up)", this.Font, Brushes.Blue, cgPix.X + 6, cgPix.Y - axisLen - 18);

                // Yatay Eksen Y (Yeşil)
                using (var penY = new Pen(Color.Green, 3f))
                {
                    g.DrawLine(penY, cgPix.X, cgPix.Y, cgPix.X + axisLen, cgPix.Y);
                    g.FillPolygon(Brushes.Green, new PointF[] {
                        new PointF(cgPix.X + axisLen + 8, cgPix.Y),
                        new PointF(cgPix.X + axisLen - 6, cgPix.Y - 6),
                        new PointF(cgPix.X + axisLen - 6, cgPix.Y + 6)
                    });
                }
                g.DrawString("Y (right)", this.Font, Brushes.Green, cgPix.X + axisLen + 10, cgPix.Y + 4);
            }
            catch { }
        }
    }
}
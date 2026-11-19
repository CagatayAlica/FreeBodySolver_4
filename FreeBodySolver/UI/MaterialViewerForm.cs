using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using FreeBodySolver.Models;
using FreeBodySolver.Core;

namespace FreeBodySolver.UI
{
    public class MaterialViewerForm : Form
    {
        private ListBox lstLibrary;
        private TextBox txtName, txtFy, txtFu;
        private Button btnSave;

        // 1 MPa = 0.1450377 ksi
        private double unitFactor = FreeBodySolver.Solver.FemSolver.IsImperial ? 0.1450377 : 1.0;
        private string unitStr = FreeBodySolver.Solver.FemSolver.IsImperial ? "ksi" : "MPa";
        private bool isUpdatingUI = false;

        public MaterialViewerForm()
        {
            this.Text = "Malzeme Kütüphanesi";
            this.Size = new Size(500, 400);
            this.StartPosition = FormStartPosition.CenterParent;

            // Sol Taraf: Kütüphane Listesi
            lstLibrary = new ListBox { Location = new Point(10, 10), Size = new Size(200, 280), Font = new Font(this.Font.FontFamily, 10f) };
            lstLibrary.SelectedIndexChanged += LstLibrary_SelectedIndexChanged;

            ContextMenuStrip ctxLibrary = new ContextMenuStrip();
            var miDelete = new ToolStripMenuItem("Sil (Delete)");
            miDelete.Click += (s, e) => {
                if (lstLibrary.SelectedItem != null)
                {
                    MaterialDatabase.DeleteMaterial(lstLibrary.SelectedItem.ToString());
                    RefreshLibraryList();
                }
            };
            ctxLibrary.Items.Add(miDelete);
            lstLibrary.ContextMenuStrip = ctxLibrary;

            // Sağ Taraf: Giriş Alanları
            int startX = 230;
            Label lblName = new Label { Text = "Malzeme Adı:", Location = new Point(startX, 20), AutoSize = true };
            txtName = new TextBox { Location = new Point(startX, 40), Width = 200 };

            Label lblFy = new Label { Text = $"Akma Dayanımı (Fy) [{unitStr}]:", Location = new Point(startX, 80), AutoSize = true };
            txtFy = new TextBox { Location = new Point(startX, 100), Width = 200 };

            Label lblFu = new Label { Text = $"Kopma Dayanımı (Fu) [{unitStr}]:", Location = new Point(startX, 140), AutoSize = true };
            txtFu = new TextBox { Location = new Point(startX, 160), Width = 200 };

            btnSave = new Button { Text = "Kaydet", Location = new Point(startX, 210), Width = 100, Height = 35, BackColor = Color.LightSkyBlue };
            btnSave.Click += BtnSave_Click;

            Button btnClose = new Button { Text = "Kapat", Location = new Point(this.ClientSize.Width - 110, this.ClientSize.Height - 40), Width = 100, Height = 30, Anchor = AnchorStyles.Bottom | AnchorStyles.Right, BackColor = Color.LightCoral };
            btnClose.Click += (s, e) => this.Close();

            this.Controls.AddRange(new Control[] { lstLibrary, lblName, txtName, lblFy, txtFy, lblFu, txtFu, btnSave, btnClose });

            RefreshLibraryList();
        }

        private void RefreshLibraryList()
        {
            isUpdatingUI = true;
            lstLibrary.Items.Clear();
            var materials = MaterialDatabase.LoadMaterials();
            foreach (var m in materials) lstLibrary.Items.Add(m.Name);
            isUpdatingUI = false;
        }

        private void LstLibrary_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isUpdatingUI || lstLibrary.SelectedItem == null) return;
            var material = MaterialDatabase.LoadMaterials().FirstOrDefault(x => x.Name == lstLibrary.SelectedItem.ToString());
            if (material != null)
            {
                txtName.Text = material.Name;
                txtFy.Text = (material.Fy * unitFactor).ToString("0.##", CultureInfo.InvariantCulture);
                txtFu.Text = (material.Fu * unitFactor).ToString("0.##", CultureInfo.InvariantCulture);
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            string mName = txtName.Text.Trim();
            if (string.IsNullOrEmpty(mName)) { MessageBox.Show("Lütfen malzeme adı girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            double.TryParse(txtFy.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double inputFy);
            double.TryParse(txtFu.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double inputFu);

            var material = new MaterialProfile
            {
                Name = mName,
                // Girilen değeri veritabanında her zaman baz üniteye (MPa) çevirerek saklıyoruz
                Fy = inputFy / unitFactor,
                Fu = inputFu / unitFactor
            };

            MaterialDatabase.SaveMaterial(material);
            RefreshLibraryList();
            MessageBox.Show($"'{mName}' başarıyla kaydedildi.", "Kayıt Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}

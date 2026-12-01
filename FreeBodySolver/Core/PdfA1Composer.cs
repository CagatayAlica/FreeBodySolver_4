using System;
using System.IO;
using iTextSharp.text;
using iTextSharp.text.pdf;

namespace FreeBodySolver.Core
{
    /// <summary>A4 sayfalardan olusan PDF'i A1 (yatay) sayfalara, sol ustten baslayarak dizer.</summary>
    public static class PdfA1Composer
    {
        public static void Compose(byte[] a4Pdf, string path)
        {
            var reader = new PdfReader(a4Pdf);
            var a1Size = PageSize.A1.Rotate();
            float aw = PageSize.A4.Width, ah = PageSize.A4.Height;
            int cols = Math.Max(1, (int)(a1Size.Width / aw)), rows = Math.Max(1, (int)(a1Size.Height / ah));
            int perSheet = cols * rows;
            var doc = new Document(a1Size, 0, 0, 0, 0);
            var writer = PdfWriter.GetInstance(doc, new FileStream(path, FileMode.Create));
            doc.Open();
            for (int p = 1; p <= reader.NumberOfPages; p++)
            {
                int idx = (p - 1) % perSheet;
                if (idx == 0 && p > 1) doc.NewPage();
                int c = idx % cols, r = idx / cols;
                var page = writer.GetImportedPage(reader, p);
                writer.DirectContent.AddTemplate(page, c * aw, a1Size.Height - (r + 1) * ah);
            }
            doc.Close();
            reader.Close();
        }

        public static bool? AskPaperSize(System.Windows.Forms.IWin32Window owner)
        {
            bool ext;
            return AskReportOptions(owner, false, out ext);
        }

        public static bool? AskReportOptions(System.Windows.Forms.IWin32Window owner, bool showType, out bool extended)
        {
            extended = false;
            using (var f = new System.Windows.Forms.Form { Text = "Report Options", FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog, StartPosition = System.Windows.Forms.FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, ClientSize = new System.Drawing.Size(340, showType ? 210 : 130) })
            {
                var gb = new System.Windows.Forms.GroupBox { Text = "Paper size", Location = new System.Drawing.Point(12, 8), Size = new System.Drawing.Size(316, 72) };
                var a4 = new System.Windows.Forms.RadioButton { Text = "A4 (portrait)", Checked = true, Location = new System.Drawing.Point(14, 20), AutoSize = true };
                var a1 = new System.Windows.Forms.RadioButton { Text = "A1 (A4 pages placed from top-left)", Location = new System.Drawing.Point(14, 44), AutoSize = true };
                gb.Controls.Add(a4); gb.Controls.Add(a1);
                f.Controls.Add(gb);
                System.Windows.Forms.RadioButton rbExt = null;
                int by = 92;
                if (showType)
                {
                    var gt = new System.Windows.Forms.GroupBox { Text = "Report type", Location = new System.Drawing.Point(12, 86), Size = new System.Drawing.Size(316, 72) };
                    var rbSum = new System.Windows.Forms.RadioButton { Text = "Summary", Checked = true, Location = new System.Drawing.Point(14, 20), AutoSize = true };
                    rbExt = new System.Windows.Forms.RadioButton { Text = "Extended", Location = new System.Drawing.Point(14, 44), AutoSize = true };
                    gt.Controls.Add(rbSum); gt.Controls.Add(rbExt);
                    f.Controls.Add(gt);
                    by = 172;
                }
                var ok = new System.Windows.Forms.Button { Text = "OK", DialogResult = System.Windows.Forms.DialogResult.OK, Location = new System.Drawing.Point(172, by), Size = new System.Drawing.Size(75, 26) };
                var cancel = new System.Windows.Forms.Button { Text = "Cancel", DialogResult = System.Windows.Forms.DialogResult.Cancel, Location = new System.Drawing.Point(253, by), Size = new System.Drawing.Size(75, 26) };
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(owner) != System.Windows.Forms.DialogResult.OK) return null;
                extended = rbExt != null && rbExt.Checked;
                return a1.Checked;
            }
        }
    }
}

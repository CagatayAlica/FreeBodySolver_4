using System;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace FreeBodySolver.UI
{
    public class SegmentDetailForm : Form
    {
        private static readonly Regex NumRx = new Regex(@"(?<![A-Za-z0-9_.])\d+\.\d+(?:E[+-]?\d+)?", RegexOptions.Compiled);

        private static string FormatNumbers(string s)
        {
            CultureInfo ci = CultureInfo.InvariantCulture;
            return NumRx.Replace(s, m =>
            {
                double v;
                if (!double.TryParse(m.Value, NumberStyles.Float, ci, out v)) return m.Value;
                if (m.Value.IndexOf('E') >= 0) return v.ToString("0.000E+00", ci);
                if (v == Math.Floor(v) && Math.Abs(v) < 1e15) return v.ToString("0", ci);
                if (v != 0 && Math.Abs(v) < 0.0005) return v.ToString("0.000E+00", ci);
                return v.ToString("0.000", ci);
            });
        }

        private static string IndentShear(string s)
        {
            var sb = new System.Text.StringBuilder();
            bool inShear = false;
            foreach (var raw in s.Split('\n'))
            {
                string tr = raw.TrimStart();
                bool isHead = tr.StartsWith("=== ") || Regex.IsMatch(tr, @"^G\d+\.\s");
                if (isHead) { inShear = tr.Contains("KESME") || tr.Contains("SHEAR"); sb.Append(raw).Append('\n'); continue; }
                if (inShear && tr.Length > 0) sb.Append('\t').Append(tr).Append('\n');
                else sb.Append(raw).Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }

        public SegmentDetailForm(string title, string text, bool raw = false)
        {
            Text = title;
            Size = new Size(1000, 750);
            StartPosition = FormStartPosition.CenterParent;
            string t = raw ? text.Replace("\r\n", "\n").Replace("\n", "\r\n") : IndentShear(FormatNumbers(text).Replace("\r\n", "\n")).Replace("\n", "\r\n");
            var tb = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Font = new Font("Consolas", 9.5f), BackColor = Color.White, Text = t };
            Controls.Add(tb);
            tb.Select(0, 0);
        }
    }
}

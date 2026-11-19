using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace FreeBodySolver.Sections
{
    public class SectionGenerator
    {
        public List<PointF> Nodes { get; private set; }
        public List<PointF> MirroredNodes { get; private set; }

        public float Area { get; private set; }
        public float Cy { get; private set; }
        public float Cz { get; private set; }
        public float Iyy { get; private set; } // Güçlü Eksen
        public float Izz { get; private set; } // Zayıf Eksen
        public float Iyz { get; private set; }
        public float PrincipalI1 { get; private set; }
        public float PrincipalI2 { get; private set; }
        public float AlphaDeg { get; private set; }
        public float It { get; private set; }
        public float Iw { get; private set; }
        public float Ysc { get; private set; }
        public float Zsc { get; private set; }

        public float OriginalCy { get; private set; }
        public float OriginalCz { get; private set; }

        public SectionGenerator()
        {
            Nodes = new List<PointF>();
            MirroredNodes = new List<PointF>();
        }

        public void GenerateLippedC(float A, float B, float C, float t, float r_inner, int nLip, int nRadius, int nWeb, int nFlange, bool isDouble = false, float mirrorOffset = 0f)
        {
            List<PointF> rawNodes = new List<PointF>();
            float r_outer = r_inner + t; float r_mid = r_inner + (t / 2f);
            float H = A; float D = C;

            AddLine(rawNodes, new PointF(B - t / 2f, H - D), new PointF(B - t / 2f, H - r_outer), nLip);
            AddArc(rawNodes, new PointF(B - r_outer, H - r_outer), r_mid, 0, 90, nRadius);
            AddLine(rawNodes, new PointF(B - r_outer, H - t / 2f), new PointF(r_outer, H - t / 2f), nFlange);
            AddArc(rawNodes, new PointF(r_outer, H - r_outer), r_mid, 90, 180, nRadius);
            AddLine(rawNodes, new PointF(t / 2f, H - r_outer), new PointF(t / 2f, r_outer), nWeb);
            AddArc(rawNodes, new PointF(r_outer, r_outer), r_mid, 180, 270, nRadius);
            AddLine(rawNodes, new PointF(r_outer, t / 2f), new PointF(B - r_outer, t / 2f), nFlange);
            AddArc(rawNodes, new PointF(B - r_outer, r_outer), r_mid, 270, 360, nRadius);
            AddLine(rawNodes, new PointF(B - t / 2f, r_outer), new PointF(B - t / 2f, D), nLip);

            FinalizeNodes(rawNodes, t, isDouble, mirrorOffset);
        }

        public void GenerateUShape(float A, float B, float t, float r_inner, int nRadius, int nWeb, int nFlange, bool isDouble = false, float mirrorOffset = 0f)
        {
            List<PointF> rawNodes = new List<PointF>();
            float r_outer = r_inner + t; float r_mid = r_inner + (t / 2f); float H = A;

            AddLine(rawNodes, new PointF(B, H - t / 2f), new PointF(r_outer, H - t / 2f), nFlange);
            AddArc(rawNodes, new PointF(r_outer, H - r_outer), r_mid, 90, 180, nRadius);
            AddLine(rawNodes, new PointF(t / 2f, H - r_outer), new PointF(t / 2f, r_outer), nWeb);
            AddArc(rawNodes, new PointF(r_outer, r_outer), r_mid, 180, 270, nRadius);
            AddLine(rawNodes, new PointF(r_outer, t / 2f), new PointF(B, t / 2f), nFlange);

            FinalizeNodes(rawNodes, t, isDouble, mirrorOffset);
        }

        private void FinalizeNodes(List<PointF> rawNodes, float t, bool isDouble, float mirrorOffset)
        {
            Nodes.Clear(); MirroredNodes.Clear();
            foreach (var p in rawNodes) if (Nodes.Count == 0 || Distance(Nodes.Last(), p) > 1e-3f) Nodes.Add(p);

            if (isDouble && Nodes.Count >= 3)
            {
                float bestLen = 0f; float webY = float.NaN;
                for (int j = 0; j < Nodes.Count - 1; j++)
                {
                    float dy = Nodes[j + 1].X - Nodes[j].X;
                    float dz = Nodes[j + 1].Y - Nodes[j].Y;
                    float len = (float)Math.Sqrt(dy * dy + dz * dz);
                    if (len > 1e-6f && Math.Abs(dy) < Math.Abs(dz) * 0.2f)
                    {
                        if (len > bestLen) { bestLen = len; webY = (Nodes[j].X + Nodes[j + 1].X) / 2f; }
                    }
                }

                if (!float.IsNaN(webY))
                {
                    float planeY = (webY + (webY - (t + mirrorOffset))) / 2f;
                    MirroredNodes = Nodes.Select(n => new PointF(2f * planeY - n.X, n.Y)).ToList();
                }
            }
            CalculateEurocodeProperties(t);
        }

        private void CalculateEurocodeProperties(float t)
        {
            double A_tot = 0, Sz0 = 0, Sy0 = 0, Iyy0 = 0, Izz0 = 0, Iyz0 = 0, It_tot = 0;

            void ProcessSegment(PointF p1, PointF p2)
            {
                double y1 = p1.X; double z1 = p1.Y;
                double y2 = p2.X; double z2 = p2.Y;
                double L = Math.Sqrt((y2 - y1) * (y2 - y1) + (z2 - z1) * (z2 - z1));
                double dAi = t * L;

                if (dAi <= 1e-6) return;

                A_tot += dAi;
                Sy0 += (z2 + z1) * dAi / 2.0;
                Sz0 += (y2 + y1) * dAi / 2.0;
                Iyy0 += (z2 * z2 + z1 * z1 + z2 * z1) * dAi / 3.0;
                Izz0 += (y2 * y2 + y1 * y1 + y2 * y1) * dAi / 3.0;
                Iyz0 += (2 * y1 * z1 + 2 * y2 * z2 + y1 * z2 + y2 * z1) * dAi / 6.0;
                It_tot += dAi * (t * t) / 3.0;
            }

            for (int i = 0; i < Nodes.Count - 1; i++) ProcessSegment(Nodes[i], Nodes[i + 1]);
            if (MirroredNodes.Count > 0) for (int i = 0; i < MirroredNodes.Count - 1; i++) ProcessSegment(MirroredNodes[i], MirroredNodes[i + 1]);

            if (A_tot == 0) return;

            double cy = Sz0 / A_tot;
            double cz = Sy0 / A_tot;

            OriginalCy = (float)cy;
            OriginalCz = (float)cz;
            Area = (float)A_tot;
            It = (float)It_tot;

            double iyy = Iyy0 - A_tot * cz * cz;
            double izz = Izz0 - A_tot * cy * cy;
            double iyz = Iyz0 - A_tot * cy * cz;

            Iyy = (float)iyy;
            Izz = (float)izz;
            Iyz = (float)iyz;

            double diff = izz - iyy;
            double alphaRad = 0;
            if (Math.Abs(diff) > 1e-6) alphaRad = 0.5 * Math.Atan2(2 * iyz, diff);
            AlphaDeg = (float)(alphaRad * 180.0 / Math.PI);

            double avg = (iyy + izz) / 2.0;
            double R = Math.Sqrt(Math.Pow(diff / 2.0, 2) + iyz * iyz);
            PrincipalI1 = (float)(avg + R);
            PrincipalI2 = (float)(avg - R);

            for (int i = 0; i < Nodes.Count; i++) Nodes[i] = new PointF(Nodes[i].X - OriginalCy, Nodes[i].Y - OriginalCz);
            for (int i = 0; i < MirroredNodes.Count; i++) MirroredNodes[i] = new PointF(MirroredNodes[i].X - OriginalCy, MirroredNodes[i].Y - OriginalCz);

            Cy = 0f; Cz = 0f;

            List<(PointF p1, PointF p2, float th)> segments = new List<(PointF, PointF, float)>();
            for (int i = 0; i < Nodes.Count - 1; i++) segments.Add((Nodes[i], Nodes[i + 1], t));
            if (MirroredNodes.Count > 0)
            {
                segments.Add((Nodes.Last(), MirroredNodes.First(), 0f));
                for (int i = 0; i < MirroredNodes.Count - 1; i++) segments.Add((MirroredNodes[i], MirroredNodes[i + 1], t));
            }

            double I_omega = 0, I_y_omega = 0, I_z_omega = 0, I_omega_omega_0 = 0;
            double current_omega = 0;

            foreach (var seg in segments)
            {
                double y1 = seg.p1.X; double z1 = seg.p1.Y;
                double y2 = seg.p2.X; double z2 = seg.p2.Y;
                double th = seg.th;

                double dAi = th * Math.Sqrt((y2 - y1) * (y2 - y1) + (z2 - z1) * (z2 - z1));
                double w0_i = y1 * z2 - y2 * z1;
                double w1 = current_omega;
                double w2 = current_omega + w0_i;

                if (dAi > 1e-6)
                {
                    I_omega += (w1 + w2) * dAi / 2.0;
                    I_y_omega += (2 * y1 * w1 + 2 * y2 * w2 + y1 * w2 + y2 * w1) * dAi / 6.0;
                    I_z_omega += (2 * z1 * w1 + 2 * z2 * w2 + z1 * w2 + z2 * w1) * dAi / 6.0;
                    I_omega_omega_0 += (w1 * w1 + w2 * w2 + w1 * w2) * dAi / 3.0;
                }
                current_omega = w2;
            }

            double I_w0 = I_omega_omega_0 - (I_omega * I_omega) / Area;
            double denominator = (Iyy * Izz - Iyz * Iyz);
            double y_sc = 0, z_sc = 0;

            if (Math.Abs(denominator) > 1e-12)
            {
                y_sc = (I_z_omega * Izz - I_y_omega * Iyz) / denominator;
                z_sc = (-I_y_omega * Iyy + I_z_omega * Iyz) / denominator;
            }

            double iw = I_w0 + z_sc * I_y_omega - y_sc * I_z_omega;

            Ysc = (float)y_sc;
            Zsc = (float)z_sc;
            Iw = (float)iw;
        }

        private void AddLine(List<PointF> pts, PointF p1, PointF p2, int segments)
        {
            for (int i = 0; i <= segments; i++) { float factor = (float)i / segments; pts.Add(new PointF(p1.X + factor * (p2.X - p1.X), p1.Y + factor * (p2.Y - p1.Y))); }
        }
        private void AddArc(List<PointF> pts, PointF center, float r, float startAngle, float endAngle, int segments)
        {
            for (int i = 0; i <= segments; i++) { float factor = (float)i / segments; float angleRad = (startAngle + factor * (endAngle - startAngle)) * (float)Math.PI / 180f; pts.Add(new PointF(center.X + r * (float)Math.Cos(angleRad), center.Y + r * (float)Math.Sin(angleRad))); }
        }
        private float Distance(PointF p1, PointF p2) { float dx = p2.X - p1.X; float dy = p2.Y - p1.Y; return (float)Math.Sqrt(dx * dx + dy * dy); }
    }
}
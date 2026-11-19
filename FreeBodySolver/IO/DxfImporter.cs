using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using FreeBodySolver.Models;

namespace FreeBodySolver.IO
{
    public static class DxfImporter
    {
        /// <summary>
        /// DXF dosyasını okur, kesişimleri bulur, düğümleri (nodes) ve çizgileri (lines) parçalayarak döndürür.
        /// NOT: DXF dosyasındaki çizimler EXPLODE (Patlatılmış) edilmiş LINE'lardan oluşmalıdır.
        /// </summary>
        public static bool Import(string filePath, out Dictionary<int, PointF> outNodes, out List<Line> outLines)
        {
            outNodes = new Dictionary<int, PointF>();
            outLines = new List<Line>();

            try
            {
                var rawLines = ReadDxfLines(filePath);
                if (rawLines.Count == 0) return false;

                ProcessRawLines(rawLines, outNodes, outLines);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static List<Tuple<PointF, PointF>> ReadDxfLines(string filePath)
        {
            var rawLines = new List<Tuple<PointF, PointF>>();
            string[] fileLines = File.ReadAllLines(filePath);

            bool inEntities = false;
            bool inLine = false;
            PointF p1 = PointF.Empty;
            PointF p2 = PointF.Empty;

            // DXF verileri ikili bloklar halindedir: 1. Satır KOD, 2. Satır DEĞER (i += 2 ile ilerliyoruz)
            for (int i = 0; i < fileLines.Length - 1; i += 2)
            {
                string code = fileLines[i].Trim();
                string value = fileLines[i + 1].Trim();

                if (code == "2" && value == "ENTITIES") { inEntities = true; continue; }
                if (code == "0" && value == "ENDSEC" && inEntities) break;

                if (inEntities)
                {
                    if (code == "0")
                    {
                        if (inLine) rawLines.Add(new Tuple<PointF, PointF>(p1, p2));
                        inLine = (value == "LINE"); // Sadece LINE elemanlarını dikkate alır
                        if (inLine) { p1 = PointF.Empty; p2 = PointF.Empty; }
                    }
                    else if (inLine)
                    {
                        float.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out float val);
                        if (code == "10") p1.X = val;
                        else if (code == "20") p1.Y = val;
                        else if (code == "11") p2.X = val;
                        else if (code == "21") p2.Y = val;
                    }
                }
            }
            if (inLine) rawLines.Add(new Tuple<PointF, PointF>(p1, p2));

            return rawLines;
        }

        private static void ProcessRawLines(List<Tuple<PointF, PointF>> rawLines, Dictionary<int, PointF> outNodes, List<Line> outLines)
        {
            float tol = 1e-4f;
            var uniquePoints = new List<PointF>();

            // Tüm çizgilerin kendi aralarındaki KESİŞİM noktalarını buluyoruz
            for (int i = 0; i < rawLines.Count; i++)
            {
                uniquePoints.Add(rawLines[i].Item1);
                uniquePoints.Add(rawLines[i].Item2);

                for (int j = i + 1; j < rawLines.Count; j++)
                {
                    if (GetIntersection(rawLines[i].Item1, rawLines[i].Item2, rawLines[j].Item1, rawLines[j].Item2, out PointF ix))
                    {
                        uniquePoints.Add(ix);
                    }
                }
            }

            // Benzersiz düğümleri (Nodes) kaydediyoruz (Tolerans ile aynı noktaları temizliyoruz)
            int nodeId = 1;
            foreach (var pt in uniquePoints)
            {
                if (!outNodes.Values.Any(n => Distance(n, pt) < tol))
                {
                    outNodes[nodeId++] = pt;
                }
            }

            // Orijinal uzun çizgileri, üzerlerinden geçen düğümlere (Nodes) göre parçalara (Segment) bölüyoruz
            int lineId = 1;
            foreach (var raw in rawLines)
            {
                var pointsOnLine = new List<KeyValuePair<int, PointF>>();

                foreach (var kv in outNodes)
                {
                    if (IsPointOnSegment(kv.Value, raw.Item1, raw.Item2, tol))
                    {
                        pointsOnLine.Add(kv);
                    }
                }

                // Çizgi üzerindeki noktaları A ucundan B ucuna doğru mesafe sırasına diziyoruz
                pointsOnLine = pointsOnLine.OrderBy(p => Distance(raw.Item1, p.Value)).ToList();

                // Her ardışık iki nokta arasına yeni, bölünmüş bir alt çizgi (Line) atıyoruz
                for (int i = 0; i < pointsOnLine.Count - 1; i++)
                {
                    int n1 = pointsOnLine[i].Key;
                    int n2 = pointsOnLine[i + 1].Key;

                    // Eğer noktalar çakışık değilse ve bu hat daha önce eklenmediyse ekle
                    if (n1 != n2 && !outLines.Any(l => (l.A == n1 && l.B == n2) || (l.A == n2 && l.B == n1)))
                    {
                        outLines.Add(new Line(lineId++, n1, n2, "", 0f));
                    }
                }
            }
        }

        // İki çizgi parçasının kesişip kesişmediğini matematiksel olarak bulan fonksiyon
        private static bool GetIntersection(PointF A1, PointF A2, PointF B1, PointF B2, out PointF intersection)
        {
            intersection = PointF.Empty;
            float denominator = (B2.Y - B1.Y) * (A2.X - A1.X) - (B2.X - B1.X) * (A2.Y - A1.Y);

            if (Math.Abs(denominator) < 1e-6f) return false; // Çizgiler paralel

            float ua = ((B2.X - B1.X) * (A1.Y - B1.Y) - (B2.Y - B1.Y) * (A1.X - B1.X)) / denominator;
            float ub = ((A2.X - A1.X) * (A1.Y - B1.Y) - (A2.Y - A1.Y) * (A1.X - B1.X)) / denominator;

            // Kesişim, her iki doğru parçasının sınırları içinde mi?
            if (ua >= -1e-5f && ua <= 1.00001f && ub >= -1e-5f && ub <= 1.00001f)
            {
                intersection = new PointF(A1.X + ua * (A2.X - A1.X), A1.Y + ua * (A2.Y - A1.Y));
                return true;
            }
            return false;
        }

        // Bir noktanın belirli bir doğru parçasının üzerinde olup olmadığını kontrol eder
        private static bool IsPointOnSegment(PointF pt, PointF p1, PointF p2, float tol)
        {
            float dx = p2.X - p1.X;
            float dy = p2.Y - p1.Y;
            float l2 = dx * dx + dy * dy;

            if (l2 == 0) return Distance(pt, p1) < tol;

            float t = ((pt.X - p1.X) * dx + (pt.Y - p1.Y) * dy) / l2;
            if (t < -0.001f || t > 1.001f) return false; // Çizginin dışında

            float projX = p1.X + t * dx;
            float projY = p1.Y + t * dy;

            return Distance(pt, new PointF(projX, projY)) < tol;
        }

        private static float Distance(PointF p1, PointF p2)
        {
            float dx = p2.X - p1.X;
            float dy = p2.Y - p1.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
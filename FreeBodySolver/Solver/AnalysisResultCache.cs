using System;
using System.Collections.Generic;
using FreeBodySolver.Models;

namespace FreeBodySolver.Solver
{
    public class LineAnalysisData
    {
        public double[] X { get; set; }
        public double[] M { get; set; }
        public double[] V { get; set; }
        public double[] N { get; set; }
        public double[] D { get; set; }
        public double[] Mz { get; set; }
        public double[] Vy { get; set; }
    }

    public class AnalysisResultSet
    {
        public string ModelName { get; set; }
        public DateTime AnalysisTime { get; set; }
        public int Segments { get; set; }
        // --- YENİ: Mesnetleri hafızada tutacak sözlük ---
        public Dictionary<int, SupportCondition> Supports { get; set; }

        public Dictionary<int, Dictionary<string, LineAnalysisData>> LineResults { get; set; } = new Dictionary<int, Dictionary<string, LineAnalysisData>>();
    }

    public static class AnalysisResultCache
    {
        public static AnalysisResultSet Current { get; set; }
    }
}
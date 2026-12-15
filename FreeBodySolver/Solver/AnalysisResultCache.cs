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

    public static class SolveCacheFile
    {
        private const int Magic = 0x46425343;
        private const int Version = 1;

        public static string Hash(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-", "");
        }

        private static void WArr(System.IO.BinaryWriter w, double[] a)
        {
            if (a == null) { w.Write(-1); return; }
            w.Write(a.Length); foreach (var d in a) w.Write(d);
        }

        private static double[] RArr(System.IO.BinaryReader r)
        {
            int n = r.ReadInt32(); if (n < 0) return null;
            var a = new double[n]; for (int i = 0; i < n; i++) a[i] = r.ReadDouble();
            return a;
        }

        public static void Save(string path, string key, Dictionary<string, (double[] U, double[] R)> results, AnalysisResultSet rs)
        {
            try
            {
                using (var w = new System.IO.BinaryWriter(System.IO.File.Create(path)))
                {
                    w.Write(Magic); w.Write(Version); w.Write(key);
                    w.Write(results.Count);
                    foreach (var kv in results) { w.Write(kv.Key); WArr(w, kv.Value.U); WArr(w, kv.Value.R); }
                    w.Write(rs.ModelName ?? ""); w.Write(rs.AnalysisTime.Ticks); w.Write(rs.Segments);
                    var sup = rs.Supports ?? new Dictionary<int, SupportCondition>();
                    w.Write(sup.Count);
                    foreach (var kv in sup) { w.Write(kv.Key); w.Write(kv.Value.Tx); w.Write(kv.Value.Ty); w.Write(kv.Value.Rz); w.Write(kv.Value.Tz); w.Write(kv.Value.Rx); w.Write(kv.Value.Ry); }
                    w.Write(rs.LineResults.Count);
                    foreach (var lr in rs.LineResults)
                    {
                        w.Write(lr.Key); w.Write(lr.Value.Count);
                        foreach (var c in lr.Value)
                        {
                            w.Write(c.Key);
                            WArr(w, c.Value.X); WArr(w, c.Value.M); WArr(w, c.Value.V); WArr(w, c.Value.N);
                            WArr(w, c.Value.D); WArr(w, c.Value.Mz); WArr(w, c.Value.Vy);
                        }
                    }
                }
            }
            catch { }
        }

        public static bool TryLoad(string path, string key, out Dictionary<string, (double[] U, double[] R)> results, out AnalysisResultSet rs)
        {
            results = null; rs = null;
            try
            {
                if (!System.IO.File.Exists(path)) return false;
                using (var r = new System.IO.BinaryReader(System.IO.File.OpenRead(path)))
                {
                    if (r.ReadInt32() != Magic || r.ReadInt32() != Version || r.ReadString() != key) return false;
                    var res = new Dictionary<string, (double[] U, double[] R)>();
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++) { string k = r.ReadString(); var u = RArr(r); var rr = RArr(r); res[k] = (u, rr); }
                    var set = new AnalysisResultSet { ModelName = r.ReadString(), AnalysisTime = new DateTime(r.ReadInt64()), Segments = r.ReadInt32(), Supports = new Dictionary<int, SupportCondition>() };
                    n = r.ReadInt32();
                    for (int i = 0; i < n; i++) { int id = r.ReadInt32(); set.Supports[id] = new SupportCondition(r.ReadBoolean(), r.ReadBoolean(), r.ReadBoolean(), r.ReadBoolean(), r.ReadBoolean(), r.ReadBoolean()); }
                    n = r.ReadInt32();
                    for (int i = 0; i < n; i++)
                    {
                        int id = r.ReadInt32(); int m = r.ReadInt32();
                        var d = new Dictionary<string, LineAnalysisData>();
                        for (int j = 0; j < m; j++)
                        {
                            string c = r.ReadString();
                            d[c] = new LineAnalysisData { X = RArr(r), M = RArr(r), V = RArr(r), N = RArr(r), D = RArr(r), Mz = RArr(r), Vy = RArr(r) };
                        }
                        set.LineResults[id] = d;
                    }
                    results = res; rs = set; return true;
                }
            }
            catch { results = null; rs = null; return false; }
        }
    }
}
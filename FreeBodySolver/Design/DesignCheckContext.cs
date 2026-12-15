using System.Collections.Generic;
using System.Drawing;
using FreeBodySolver.Core;
using FreeBodySolver.Models;

namespace FreeBodySolver.Design
{
    public class DesignCheckContext
    {
        public Dictionary<int, PointF> Nodes { get; set; }
        public List<Line> Lines { get; set; }
        public Dictionary<string, (double[] U, double[] R)> Results { get; set; }
        public Dictionary<string, SectionProfile> ProfileProps { get; set; }
        public Dictionary<int, List<LoadEntry>> LineLoads { get; set; }
        public Dictionary<int, int> NodeMap { get; set; }
        public List<SectionProfile> AlternativeProfiles { get; set; }
        public Dictionary<int, List<LoadEntry>> NodeLoads { get; set; }
        public List<DeflectionGroup> DeflectionGroups { get; set; }
        public List<DimSnapshot> Dims { get; set; }
    }
}

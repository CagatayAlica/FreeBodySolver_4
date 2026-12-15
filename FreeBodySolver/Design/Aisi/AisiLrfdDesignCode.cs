using System.Windows.Forms;
using FreeBodySolver.UI;

namespace FreeBodySolver.Design.Aisi
{
    public class AisiLrfdDesignCode : IDesignCode
    {
        public string Id { get { return "AISI-LRFD"; } }
        public string Name { get { return "AISI S100-16 (LRFD)"; } }
        public bool IsImplemented { get { return true; } }

        public Form CreateDesignCheckForm(DesignCheckContext c)
        {
            return new DesignCheckForm(c.Nodes, c.Lines, c.Results, c.ProfileProps, c.LineLoads, c.NodeMap)
            {
                AlternativeProfiles = c.AlternativeProfiles,
                NodeLoads = c.NodeLoads,
                DeflectionGroups = c.DeflectionGroups,
                Dims = c.Dims
            };
        }
    }
}

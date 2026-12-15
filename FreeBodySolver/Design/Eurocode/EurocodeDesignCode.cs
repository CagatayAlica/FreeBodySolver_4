using System.Windows.Forms;

namespace FreeBodySolver.Design.Eurocode
{
    public class EurocodeDesignCode : IDesignCode
    {
        public string Id { get { return "EC3"; } }
        public string Name { get { return "Eurocode (EN 1993)"; } }
        public bool IsImplemented { get { return true; } }

        public Form CreateDesignCheckForm(DesignCheckContext context)
        {
            return new FreeBodySolver.UI.EurocodeDesignCheckForm(context);
        }
    }
}

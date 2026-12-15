using System.Windows.Forms;

namespace FreeBodySolver.Design
{
    public interface IDesignCode
    {
        string Id { get; }
        string Name { get; }
        bool IsImplemented { get; }
        Form CreateDesignCheckForm(DesignCheckContext context);
    }
}

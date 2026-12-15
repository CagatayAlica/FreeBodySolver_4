using System.Collections.Generic;
using FreeBodySolver.Design.Aisi;
using FreeBodySolver.Design.Eurocode;

namespace FreeBodySolver.Design
{
    public static class DesignCodeRegistry
    {
        private static readonly List<IDesignCode> codes = new List<IDesignCode>
        {
            new AisiLrfdDesignCode(),
            new EurocodeDesignCode()
        };

        private static IDesignCode active = codes[0];

        public static IReadOnlyList<IDesignCode> Codes { get { return codes; } }

        public static event System.EventHandler ActiveChanged;

        public static IDesignCode Active
        {
            get { return active; }
            set
            {
                if (value == null || value == active) return;
                active = value;
                var h = ActiveChanged; if (h != null) h(null, System.EventArgs.Empty);
            }
        }

        public static int IndexOf(IDesignCode code) { return codes.IndexOf(code); }
    }
}

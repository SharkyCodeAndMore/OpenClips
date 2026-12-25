using System.Reflection;

[assembly: AssemblyTitle("OpenClips")]
[assembly: AssemblyProduct("OpenClips")]
[assembly: AssemblyVersion(OpenClips.Actualizador.Numero)]

namespace OpenClips
{
    public static partial class Actualizador
    {
        public const string Numero = "0.9.0"; // must match the GitHub tag, for example v0.3.0
    }
}

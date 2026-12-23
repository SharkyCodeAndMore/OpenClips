using System.Reflection;

[assembly: AssemblyTitle("OpenClips")]
[assembly: AssemblyProduct("OpenClips")]
[assembly: AssemblyVersion(OpenClips.Actualizador.Numero)]

namespace OpenClips
{
    public static partial class Actualizador
    {
        public const string Numero = "0.3.0"; // debe coincidir con la etiqueta de GitHub, por ejemplo v0.3.0
    }
}

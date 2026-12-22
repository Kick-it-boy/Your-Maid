using System.Reflection;

[assembly: AssemblyVersion(Your_Maid.BuildVersion.Number + ".0")]
[assembly: AssemblyFileVersion(Your_Maid.BuildVersion.Number + ".0")]
[assembly: AssemblyInformationalVersion(Your_Maid.BuildVersion.Number)]

namespace Your_Maid
{
    internal static class BuildVersion
    {
        internal const string Number = "0.3.4";
    }
}

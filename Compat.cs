global using System.Net.Http;
global using System.Drawing;
global using System.Windows.Forms;

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}

namespace NetPulseMonitor
{
    internal static class Util
    {
        public static T Clamp<T>(T v, T min, T max) where T : IComparable<T> =>
            v.CompareTo(min) < 0 ? min : v.CompareTo(max) > 0 ? max : v;
    }
}

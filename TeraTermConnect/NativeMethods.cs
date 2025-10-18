using System.Runtime.InteropServices;
using System.Text;

namespace TeraTermConnect;

internal static class NativeMethods
{
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  public static extern uint GetShortPathName(string lpszLongPath, StringBuilder lpszShortPath, uint cchBuffer);

  public static string GetTempPathShort(string longPath)
  {
    StringBuilder shortPath = new(260);
    return GetShortPathName(longPath, shortPath, (uint)shortPath.Capacity) == 0 ? longPath : shortPath.ToString();
  }
}

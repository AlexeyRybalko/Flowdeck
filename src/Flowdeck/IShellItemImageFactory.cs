using System.Runtime.InteropServices;

namespace Flowdeck;

[ComImport]
[Guid("bcc18b79-ba16-442f-8a36-3cea29a27693")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IShellItemImageFactory
{
	void GetImage([In] ref SIZE size, [In] SIIGBF flags, out nint phbm);
}

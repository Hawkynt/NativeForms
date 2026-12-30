using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// UI Automation live regions for native windows (PRD §8, #441): a stock control — a label's
/// <c>STATIC</c> — is made a live region by annotating its accessible object with <c>LiveSetting</c>
/// through <c>IAccPropServices</c>, and its change is raised as <c>EVENT_OBJECT_LIVEREGIONCHANGED</c>,
/// which UIA's MSAA proxy turns into the <c>LiveRegionChanged</c> event a screen reader announces. This is
/// the documented route for Win32 controls ("Use live regions in Win32"); an owner-drawn canvas, which
/// answers UIA itself, raises a notification from its own provider instead.
/// </summary>
internal static unsafe partial class Win32LiveRegion {
  private static readonly Guid CLSID_AccPropServices = new("b5f8350b-0548-48b1-a6ee-88bd00b4a5e7");
  private static readonly Guid IID_IAccPropServices = new("6e26e776-04f0-495d-80e4-3330352e3169");
  private static readonly Guid LiveSetting_Property_GUID = new("c12bcd8e-2a8e-4950-8ae7-3625111d58eb");

  private const uint EVENT_OBJECT_LIVEREGIONCHANGED = 0x8019;
  private const int CHILDID_SELF = 0;
  private const uint CLSCTX_INPROC_SERVER = 0x1;

  /// <summary>This thread's <c>IAccPropServices</c>, created on the first announcement; -1 when it cannot be.</summary>
  [ThreadStatic]
  private static nint _services;

  /// <summary>Marks <paramref name="hwnd"/> as a live region of <paramref name="setting"/> and raises its change.</summary>
  internal static void Raise(nint hwnd, AutomationLiveSetting setting) {
    if (hwnd == 0 || setting == AutomationLiveSetting.Off)
      return;

    if (Services() is var services and not 0) {
      var value = new NativeMethods.VARIANT { vt = NativeMethods.VT_I4, value = (int)setting };

      // IAccPropServices::SetHwndProp(hwnd, idObject, idChild, idProp, var) — slot 6 (3 IUnknown,
      // SetPropValue, SetPropServer, ClearProps). The GUID and the VARIANT go by value.
      var setHwndProp = (delegate* unmanaged[Stdcall]<nint, nint, uint, uint, Guid, NativeMethods.VARIANT, int>)(*(void***)services)[6];
      setHwndProp(services, hwnd, unchecked((uint)NativeMethods.OBJID_CLIENT), CHILDID_SELF, LiveSetting_Property_GUID, value);
    }

    NotifyWinEvent(EVENT_OBJECT_LIVEREGIONCHANGED, hwnd, NativeMethods.OBJID_CLIENT, CHILDID_SELF);
  }

  private static nint Services() {
    if (_services == 0)
      _services = CoCreateInstance(CLSID_AccPropServices, 0, CLSCTX_INPROC_SERVER, IID_IAccPropServices, out var created) >= 0 && created != 0
          ? created
          : -1;

    return _services == -1 ? 0 : _services;
  }

  [LibraryImport("ole32.dll")]
  private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint instance);

  [LibraryImport("user32.dll")]
  private static partial void NotifyWinEvent(uint winEvent, nint hwnd, int idObject, int idChild);
}

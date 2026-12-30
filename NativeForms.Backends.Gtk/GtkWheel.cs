namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// Turns GDK's scroll events into whole notches of the wheel, positive away from the user.
///
/// Both GDK forms are honored. The discrete <c>GDK_SCROLL_UP</c>/<c>_DOWN</c> pair is one notch
/// each; <c>GDK_SCROLL_SMOOTH</c> — what XI2 and Wayland deliver for a real wheel, and what a
/// touchpad delivers exclusively — instead carries a continuous <c>delta_y</c>, positive
/// downwards. Its fractions are accumulated so a touchpad's sub-notch steps are neither lost nor
/// magnified into a full notch each.
/// </summary>
internal struct GtkWheel {
  private double _owed;

  /// <summary>The notches the event completes; 0 for a sideways or a partial step.</summary>
  public int Notches(in GdkEventScroll e) {
    switch (e.Direction) {
      case NativeMethods.GDK_SCROLL_UP:
        return 1;
      case NativeMethods.GDK_SCROLL_DOWN:
        return -1;
      case NativeMethods.GDK_SCROLL_SMOOTH:
        _owed -= e.DeltaY;
        var whole = (int)_owed;
        _owed -= whole;
        return whole;
      default:
        return 0;
    }
  }
}

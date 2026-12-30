namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// What a painted control tells an accessibility client beyond its name and role (#1180): its value, whether it is enabled,
/// and the actions press, increment and decrement. A native control answers these from its own cell.
/// </summary>
/// <remarks>
/// The answers come from <see cref="Control.AccessibilityObject"/> when a client asks; nothing is kept per view.
/// <c>isAccessibilitySelectorAllowed:</c> is what keeps a label or a panel from offering a press: AppKit lists an attribute
/// or action for every selector the class implements unless that says no.
/// </remarks>
internal static unsafe class CocoaCanvasAccessibility {
  private static nint _press, _increment, _decrement, _value, _minimum, _maximum, _allowed;
  private static delegate* unmanaged<nint, nint, nint> _inheritedValue;
  private static delegate* unmanaged<nint, nint, nint, byte> _inheritedAllowed;

  /// <summary>Adds the answers to the canvas class while it is built.</summary>
  internal static void AddTo(nint cls, nint superclass) {
    _press = CocoaRuntime.sel_registerName("accessibilityPerformPress");
    _increment = CocoaRuntime.sel_registerName("accessibilityPerformIncrement");
    _decrement = CocoaRuntime.sel_registerName("accessibilityPerformDecrement");
    _value = CocoaRuntime.sel_registerName("accessibilityValue");
    _minimum = CocoaRuntime.sel_registerName("accessibilityMinValue");
    _maximum = CocoaRuntime.sel_registerName("accessibilityMaxValue");
    _allowed = CocoaRuntime.sel_registerName("isAccessibilitySelectorAllowed:");
    _inheritedValue = (delegate* unmanaged<nint, nint, nint>)CocoaRuntime.class_getMethodImplementation(superclass, _value);
    _inheritedAllowed = (delegate* unmanaged<nint, nint, nint, byte>)CocoaRuntime.class_getMethodImplementation(superclass, _allowed);

    foreach (var selector in (ReadOnlySpan<nint>)[_value, _minimum, _maximum])
      CocoaRuntime.class_addMethod(cls, selector, (nint)(delegate* unmanaged<nint, nint, nint>)&Value, "@@:");

    foreach (var selector in (ReadOnlySpan<nint>)[_press, _increment, _decrement])
      CocoaRuntime.class_addMethod(cls, selector, (nint)(delegate* unmanaged<nint, nint, byte>)&Perform, "c@:");

    CocoaRuntime.class_addMethod(cls, CocoaRuntime.sel_registerName("isAccessibilityEnabled"), (nint)(delegate* unmanaged<nint, nint, byte>)&Enabled, "c@:");
    CocoaRuntime.class_addMethod(cls, _allowed, (nint)(delegate* unmanaged<nint, nint, nint, byte>)&Allowed, "c@::");
  }

  /// <summary><c>accessibilityValue</c>, and the least and greatest one of a range, as autoreleased objects.</summary>
  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static nint Value(nint self, nint selector) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CocoaCanvasPeer.OwnerOf(self) is { } owner) {
        if (owner.AccessibleRange is { } range)
          return Number(selector == _minimum ? range.Minimum : selector == _maximum ? range.Maximum : range.Value);

        if (selector == _value && owner.AccessibilityObject is var element) {
          if (element.Role is AccessibleRole.CheckButton or AccessibleRole.RadioButton)
            return Number((element.State & AccessibleStates.Mixed) != 0 ? 2 : (element.State & AccessibleStates.Checked) != 0 ? 1 : 0);

          // The text of a label is its value on this platform.
          if ((element.Value ?? owner.AccessibleValueText ?? (element.Role == AccessibleRole.StaticText ? element.Name : null)) is { } text
              && CocoaRuntime.NSString(text) is var made and not 0)
            return CocoaRuntime.SendPointer(made, CocoaRuntime.sel_registerName("autorelease"));
        }
      }

      return selector == _value ? _inheritedValue(self, selector) : 0;
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static byte Enabled(nint self, nint selector) {
    try {
      using var held = CocoaLifetime.Hold();
      return CocoaCanvasPeer.OwnerOf(self) is { Enabled: false } ? (byte)0 : (byte)1;
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }

    return 1;
  }

  /// <summary>The three actions; 1 when the control had something to do.</summary>
  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static byte Perform(nint self, nint selector) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CocoaCanvasPeer.OwnerOf(self) is not { Enabled: true } owner || !Offers(owner, selector))
        return 0;

      if (selector == _press)
        owner.AccessibilityObject.DoDefaultAction();
      else
        owner.StepAccessible(selector == _increment ? 1 : -1);

      return 1;
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static byte Allowed(nint self, nint selector, nint asked) {
    try {
      using var held = CocoaLifetime.Hold();
      if (asked == _press || asked == _increment || asked == _decrement)
        return CocoaCanvasPeer.OwnerOf(self) is { Enabled: true } owner && Offers(owner, asked) ? (byte)1 : (byte)0;

      if (asked == _minimum || asked == _maximum)
        return CocoaCanvasPeer.OwnerOf(self) is { AccessibleRange: not null } ? (byte)1 : (byte)0;

      return _inheritedAllowed(self, selector, asked);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  private static bool Offers(Control owner, nint action)
      => action == _press
          ? owner.HasAccessiblePress || owner.AccessibilityObject.DefaultAction is not null
          : owner.AccessibleRange is { CanStep: true };

  private static nint Number(long value)
      => CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSNumber"), CocoaRuntime.sel_registerName("numberWithInteger:"), (nint)value);
}

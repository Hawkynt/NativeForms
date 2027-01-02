using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// F1 help per control, the moral equivalent of <c>System.Windows.Forms.HelpProvider</c>. Give a control
/// a help string (<see cref="SetHelpString"/>) and F1 on it shows the string in a small themed popup;
/// give the provider a <see cref="HelpNamespace"/> (a help page, an HTML file, a compiled help file) and
/// F1 opens it instead — at the topic <see cref="SetHelpKeyword"/> names, where
/// <see cref="SetHelpNavigator"/> says <see cref="HelpNavigator.Topic"/>.
/// </summary>
/// <remarks>
/// The provider answers a control's <see cref="Control.HelpRequested"/>, which F1 raises on the focused
/// control and which moves up the parent chain until someone takes it — so a help string on a panel
/// also covers the fields inside it that have none. A control the provider shows no help for
/// (<see cref="SetShowHelp"/> off) is not observed, so its request goes on to its parent.
/// <para>
/// It answers the control's <see cref="Control.QueryAccessibilityHelp"/> too, so a screen reader asked for
/// help on the control reads the same help string (and the keyword as the topic in the help target).
/// </para>
/// </remarks>
[DesignerProvideProperty("HelpString", typeof(Control))]
[DesignerProvideProperty("HelpKeyword", typeof(Control))]
[DesignerProvideProperty("HelpNavigator", typeof(Control))]
[DesignerProvideProperty("ShowHelp", typeof(Control))]
public class HelpProvider : Component {
  private readonly Dictionary<Control, Settings> _settings = [];

  /// <summary>
  /// The help target F1 opens: a web address, a <c>file:</c> URI, or a path — relative to the
  /// application's folder — of an HTML or compiled help file. With a target set, F1 opens it (at the
  /// control's keyword, if it has one) in preference to showing the control's help string, as Windows
  /// Forms does. <see langword="null"/> by default.
  /// </summary>
  public virtual string? HelpNamespace { get; set; }

  /// <summary>Whether this provider can give <paramref name="target"/> help: any <see cref="Control"/>.</summary>
  public virtual bool CanExtend(object? target) => target is Control;

  /// <summary>The help string F1 shows for <paramref name="control"/>, or <see langword="null"/>.</summary>
  public virtual string? GetHelpString(Control control) => this.Find(control)?.HelpString;

  /// <summary>
  /// Sets the help string F1 shows for <paramref name="control"/> as a popup. A non-null string turns
  /// <see cref="GetShowHelp"/> on; <see langword="null"/> clears the string and leaves that alone.
  /// </summary>
  public virtual void SetHelpString(Control control, string? helpString) {
    var settings = this.For(control);
    settings.HelpString = helpString;
    if (helpString is not null)
      settings.ShowHelp = true;

    this.Update(control, settings);
  }

  /// <summary>The topic F1 opens in <see cref="HelpNamespace"/> for <paramref name="control"/>, or <see langword="null"/>.</summary>
  public virtual string? GetHelpKeyword(Control control) => this.Find(control)?.Keyword;

  /// <summary>
  /// Sets the topic F1 opens in <see cref="HelpNamespace"/> for <paramref name="control"/> — read the
  /// way <see cref="GetHelpNavigator"/> says. A non-null keyword turns <see cref="GetShowHelp"/> on.
  /// </summary>
  public virtual void SetHelpKeyword(Control control, string? keyword) {
    var settings = this.For(control);
    settings.Keyword = keyword;
    if (keyword is not null)
      settings.ShowHelp = true;

    this.Update(control, settings);
  }

  /// <summary>How the keyword of <paramref name="control"/> is read; <see cref="HelpNavigator.AssociateIndex"/> by default.</summary>
  public virtual HelpNavigator GetHelpNavigator(Control control) => this.Find(control)?.Navigator ?? HelpNavigator.AssociateIndex;

  /// <summary>Sets how the keyword of <paramref name="control"/> is read, and turns <see cref="GetShowHelp"/> on.</summary>
  public virtual void SetHelpNavigator(Control control, HelpNavigator navigator) {
    if (!Enum.IsDefined(navigator))
      throw new ArgumentOutOfRangeException(nameof(navigator), navigator, "Not a HelpNavigator value.");

    var settings = this.For(control);
    settings.Navigator = navigator;
    settings.ShowHelp = true;
    this.Update(control, settings);
  }

  /// <summary>Whether F1 on <paramref name="control"/> shows its help; <see langword="false"/> until something is set.</summary>
  public virtual bool GetShowHelp(Control control) => this.Find(control)?.ShowHelp == true;

  /// <summary>Sets whether F1 on <paramref name="control"/> shows its help, keeping its help settings either way.</summary>
  public virtual void SetShowHelp(Control control, bool value) {
    var settings = this.For(control);
    settings.ShowHelp = value;
    this.Update(control, settings);
  }

  /// <summary>Forgets an explicit <see cref="SetShowHelp"/> value, so <see cref="GetShowHelp"/> reads <see langword="false"/> again.</summary>
  public virtual void ResetShowHelp(Control control) {
    if (this.Find(control) is not { } settings)
      return;

    settings.ShowHelp = null;
    this.Update(control, settings);
  }

  /// <summary>Stops observing every control and forgets their help settings.</summary>
  protected override void Dispose(bool disposing) {
    foreach (var (control, settings) in _settings)
      if (settings.Hooked) {
        control.HelpRequested -= this.OnHelpRequested;
        control.QueryAccessibilityHelp -= this.OnQueryAccessibilityHelp;
      }

    _settings.Clear();
  }

  /// <summary>
  /// F1 on an observed control. The order is the Windows Forms one: a help target opens at the
  /// control's keyword, else at the navigator's part of it; only without a target does the help string
  /// show. The request counts as taken either way, so it goes no further up the parent chain.
  /// </summary>
  private void OnHelpRequested(object? sender, HelpEventArgs e) {
    if (sender is not Control control || !this.GetShowHelp(control))
      return;

    if (!string.IsNullOrEmpty(this.HelpNamespace)) {
      if (this.GetHelpKeyword(control) is { Length: > 0 } keyword)
        Help.ShowHelp(control, this.HelpNamespace, this.GetHelpNavigator(control), keyword);
      else
        Help.ShowHelp(control, this.HelpNamespace, this.GetHelpNavigator(control));
    } else if (this.GetHelpString(control) is { Length: > 0 } text)
      Help.ShowPopup(control, text, e.MousePos);

    e.Handled = true;
  }

  /// <summary>
  /// A screen reader asks an observed control for help: it hears the help string, and the keyword is the
  /// topic in <see cref="HelpNamespace"/> — what F1 would show, as Windows Forms answers it.
  /// </summary>
  private void OnQueryAccessibilityHelp(object? sender, QueryAccessibilityHelpEventArgs e) {
    if (sender is not Control control)
      return;

    e.HelpString = this.GetHelpString(control);
    e.HelpKeyword = this.GetHelpKeyword(control);
    e.HelpNamespace = this.HelpNamespace;
  }

  private Settings? Find(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    return _settings.GetValueOrDefault(control);
  }

  private Settings For(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    if (!_settings.TryGetValue(control, out var settings))
      _settings[control] = settings = new();

    return settings;
  }

  /// <summary>Observes a control exactly while it shows help, and forgets one with nothing left set.</summary>
  private void Update(Control control, Settings settings) {
    var show = this.GetShowHelp(control);
    if (show != settings.Hooked) {
      if (show) {
        control.HelpRequested += this.OnHelpRequested;
        control.QueryAccessibilityHelp += this.OnQueryAccessibilityHelp;
      } else {
        control.HelpRequested -= this.OnHelpRequested;
        control.QueryAccessibilityHelp -= this.OnQueryAccessibilityHelp;
      }

      settings.Hooked = show;
    }

    if (settings is { HelpString: null, Keyword: null, ShowHelp: null, Navigator: HelpNavigator.AssociateIndex })
      _settings.Remove(control);
  }

  /// <summary>One control's help settings.</summary>
  private sealed class Settings {
    public string? HelpString;
    public string? Keyword;
    public HelpNavigator Navigator = HelpNavigator.AssociateIndex;

    /// <summary>The explicit show-help value; <see langword="null"/> when never set or reset.</summary>
    public bool? ShowHelp;

    /// <summary>Whether <see cref="OnHelpRequested"/> is subscribed to the control.</summary>
    public bool Hooked;
  }
}

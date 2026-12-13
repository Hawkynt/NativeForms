using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The vision simulation pane (#273): the form rendered off-screen as it is now, in its preview theme, and
/// beside it as seen with a colour-vision deficiency or low vision; a severity slider for the modes that
/// take one, and an export of the picture as a PNG.
/// </summary>
internal sealed class VisionPreview {
  /// <summary>The height of the bar of choices over the pictures.</summary>
  public const int HeaderHeight = 36;

  private readonly Func<DesignSurface?> _surface;
  private readonly Label _normalCaption = new() { Text = "Normal vision", AutoSize = true };
  private readonly Label _simulatedCaption = new() { AutoSize = true };
  private readonly Panel _normalCard = new() { Padding = new(4) };
  private readonly Panel _simulatedCard = new() { Padding = new(4) };
  private bool _updating;

  /// <summary>Creates the tab.</summary>
  /// <param name="surface">The design surface to render; <see langword="null"/> when no form is open.</param>
  public VisionPreview(Func<DesignSurface?> surface) {
    ArgumentNullException.ThrowIfNull(surface);
    _surface = surface;
    this.Pane = new("Vision simulation") { AllowClose = true, ImageKey = "Preview" };

    this.ModeBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new(6, 4, 230, 28), AccessibleName = "Vision" };
    foreach (var mode in Enum.GetValues<VisionMode>().Where(m => m != VisionMode.Normal))
      this.ModeBox.Items.Add(VisionSimulation.DisplayName(mode));
    this.SeverityLabel = new() { Text = "Severity", Bounds = new(246, 10, 60, 18) };
    this.SeveritySlider = new() { Minimum = 0, Maximum = 10, TickFrequency = 1, SmallChange = 1, Bounds = new(306, 2, 140, 32), AccessibleName = "Severity" };
    this.CompareBox = new() { Text = "Side by side", Checked = true, Bounds = new(456, 8, 120, 22) };
    this.ExportButton = new() { Text = "Export…", Bounds = new(586, 4, 110, 28) };

    this.ModeBox.SelectedIndex = Array.IndexOf(Enum.GetValues<VisionMode>(), VisionMode.Deuteranopia) - 1;
    this.SeveritySlider.Value = (int)Math.Round(VisionSimulation.DefaultSeverity * 10);
    this.ModeBox.SelectedIndexChanged += (_, _) => this.OnChoice();
    this.SeveritySlider.ValueChanged += (_, _) => this.OnChoice();
    this.CompareBox.CheckedChanged += (_, _) => this.OnChoice();
    this.ExportButton.Click += (_, _) => this.ExportRequested?.Invoke(this, EventArgs.Empty);

    var header = new Panel { Dock = DockStyle.Top, Height = HeaderHeight };
    header.Controls.Add(this.ModeBox);
    header.Controls.Add(this.SeverityLabel);
    header.Controls.Add(this.SeveritySlider);
    header.Controls.Add(this.CompareBox);
    header.Controls.Add(this.ExportButton);

    this.NormalPicture = new() { AccessibleName = "Normal vision", Location = new(4, 26) };
    this.SimulatedPicture = new() { AccessibleName = "Simulated vision", Location = new(4, 26) };
    _normalCaption.Location = new(4, 4);
    _simulatedCaption.Location = new(4, 4);
    _normalCard.Controls.Add(_normalCaption);
    _normalCard.Controls.Add(this.NormalPicture);
    _simulatedCard.Controls.Add(_simulatedCaption);
    _simulatedCard.Controls.Add(this.SimulatedPicture);
    this.Board = new() { Dock = DockStyle.Fill, AutoScroll = true, AccessibleName = "Vision pictures" };
    this.Board.Controls.Add(_normalCard);
    this.Board.Controls.Add(_simulatedCard);

    this.Pane.Controls.Add(this.Board);
    this.Pane.Controls.Add(header);
    this.ShowChoice();
  }

  /// <summary>The tab in the document well.</summary>
  public DockContent Pane { get; }

  /// <summary>The way of seeing (every mode but normal vision).</summary>
  public ComboBox ModeBox { get; }

  /// <summary>The caption of the severity slider.</summary>
  public Label SeverityLabel { get; }

  /// <summary>The severity, 0 to 10 tenths; enabled for the modes that take one.</summary>
  public TrackBar SeveritySlider { get; }

  /// <summary>Whether the normal rendering shows beside the simulated one.</summary>
  public CheckBox CompareBox { get; }

  /// <summary>Saves the picture shown as a PNG (the window asks where).</summary>
  public Button ExportButton { get; }

  /// <summary>The pictures.</summary>
  public FlowLayoutPanel Board { get; }

  /// <summary>The form as rendered.</summary>
  public PictureBox NormalPicture { get; }

  /// <summary>The form as seen in <see cref="Mode"/>.</summary>
  public PictureBox SimulatedPicture { get; }

  /// <summary>The chosen way of seeing.</summary>
  public VisionMode Mode {
    get => Enum.GetValues<VisionMode>()[this.ModeBox.SelectedIndex + 1];
    set {
      ArgumentOutOfRangeException.ThrowIfEqual(value, VisionMode.Normal);
      this.ModeBox.SelectedIndex = Array.IndexOf(Enum.GetValues<VisionMode>(), value) - 1;
    }
  }

  /// <summary>The chosen severity, 0 to 1.</summary>
  public double Severity {
    get => this.SeveritySlider.Value / 10.0;
    set => this.SeveritySlider.Value = (int)Math.Round(Math.Clamp(value, 0, 1) * 10);
  }

  /// <summary>The last rendering of the form; <see langword="null"/> before the first or without a form.</summary>
  public DesignRendering? Normal { get; private set; }

  /// <summary>The last simulated rendering.</summary>
  public DesignRendering? Simulated { get; private set; }

  /// <summary>Whether the form changed while it could not be rendered (hidden behind another document); the next <see cref="Refresh"/> catches up.</summary>
  public bool IsStale { get; private set; }

  /// <summary>What an export writes: both side by side when comparing, else the simulated one.</summary>
  public DesignRendering? Picture
    => this.Normal is null || this.Simulated is null ? null
      : this.CompareBox.Checked ? VisionSimulation.SideBySide(this.Normal, this.Simulated) : this.Simulated;

  /// <summary>Raised when the Export button is clicked.</summary>
  public event EventHandler? ExportRequested;

  /// <summary>Renders the form again, as it is now, and simulates the chosen mode on it.</summary>
  public void Refresh() {
    if (_surface() is not { } surface) {
      this.Normal = this.Simulated = null;
      this.Show(this.NormalPicture, null);
      this.Show(this.SimulatedPicture, null);
      return;
    }

    // A form behind another document tab is not visible, and its controls would not be drawn.
    if (!surface.Scene.Root.Visible) {
      this.IsStale = true;
      return;
    }

    this.IsStale = false;
    var png = (byte[])surface.Commands.Execute("form.render").Value!;
    var (width, height, argb) = ImageDecoder.DecodePng(png);
    this.Normal = new(width, height, argb, png);
    this.Simulate();
  }

  /// <summary>Writes <see cref="Picture"/> to a PNG file.</summary>
  public void Export(string path) {
    ArgumentNullException.ThrowIfNull(path);
    if (this.Picture is not { } picture)
      throw new InvalidOperationException("there is no form to export");

    File.WriteAllBytes(path, picture.Png);
  }

  private void OnChoice() {
    if (_updating)
      return;

    this.ShowChoice();
    this.Simulate();
  }

  private void ShowChoice() {
    _updating = true;
    try {
      var takesSeverity = VisionSimulation.HasSeverity(this.Mode);
      this.SeveritySlider.Enabled = takesSeverity;
      this.SeverityLabel.Enabled = takesSeverity;
      _simulatedCaption.Text = VisionSimulation.DisplayName(this.Mode) + (takesSeverity ? $", {this.SeveritySlider.Value * 10}%" : "");
      _normalCard.Visible = this.CompareBox.Checked;
    } finally {
      _updating = false;
    }
  }

  private void Simulate() {
    if (this.Normal is not { } normal)
      return;

    this.Simulated = VisionSimulation.Apply(normal, this.Mode, this.Severity);
    this.Show(this.NormalPicture, normal);
    this.Show(this.SimulatedPicture, this.Simulated);
  }

  private void Show(PictureBox box, DesignRendering? picture) {
    var old = box.Image;
    box.Image = picture is null ? null : CreateImage(picture);
    old?.Dispose();
    var card = box.Parent!;
    var size = picture is null ? Size.Empty : new Size(picture.Width, picture.Height);
    box.Size = size;
    card.Size = new(Math.Max(size.Width, 260) + 8, size.Height + 30);
  }

  /// <summary>The pixels as a platform image; <see langword="null"/> without a backend (headless).</summary>
  private static IImage? CreateImage(DesignRendering picture) {
    try {
      return BackendRegistry.Resolve().CreateImage(picture.Width, picture.Height, picture.Argb);
    } catch (PlatformNotSupportedException) {
      return null;
    }
  }
}

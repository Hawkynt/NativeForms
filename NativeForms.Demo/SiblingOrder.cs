using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// <c>--sibling-order FILE CONTAINER ORDER</c>: shows overlapping children of a <c>Form</c>, <c>Panel</c> or
/// <c>GroupBox</c> with that <see cref="ContainerChildOrder"/>, photographs the window as added, after each lower one was
/// brought to the front, and after some were sent to the back, one was removed and one added, and writes which control covers
/// each overlap, <c>added: …</c>, <c>raised: …</c> and <c>changed: …</c> (#1165, #1174).
/// </summary>
/// <remarks>
/// <c>SiblingOrderTests</c> starts it on every platform: AppKit works only on the process's main thread, which a test
/// runner's thread is not. The forms for the reading order are here for the same reason (<see cref="AccessibilityTree"/>).
/// </remarks>
internal static class SiblingOrder {
  /// <summary>The containers whose children are checked; each has a native parent of its own kind.</summary>
  public static IReadOnlyList<string> Containers { get; } = ["Form", "Panel", "GroupBox"];

  private static readonly Color _marker = Color.FromArgb(0, 255, 255);

  private static readonly (string Name, Color Color)[] _colors = [
    ("red", Color.FromArgb(255, 0, 0)), ("green", Color.FromArgb(0, 255, 0)), ("blue", Color.FromArgb(0, 0, 255)),
    ("magenta", Color.FromArgb(255, 0, 255)), ("yellow", Color.FromArgb(255, 255, 0)), ("marker", _marker),
  ];

  /// <summary>Where the picture is read: on all three panels, on the first two, and on the button and the panel after it.</summary>
  private static readonly Point[] _samples = [new(80, 70), new(50, 50), new(180, 40)];

  private static Form FormFor(string container, ContainerChildOrder order, Control[] children) {
    var form = new Form { Text = $"siblings {container} {order}", ClientSize = new(320, 240) };
    Control host = form;
    switch (container) {
      case "Panel":
        form.Controls.Add(host = new Panel { Bounds = new(10, 10, 300, 220), ChildOrder = order });
        break;
      case "GroupBox":
        form.Controls.Add(host = new GroupBox { Bounds = new(10, 10, 300, 220), ChildOrder = order });
        break;
      default:
        form.ChildOrder = order;
        break;
    }

    host.Controls.AddRange(children);
    return form;
  }

  /// <summary>The name of a reading order case, for <c>--a11y-show</c>.</summary>
  public static string ReadingCase(string container, ContainerChildOrder order, bool overlap)
      => $"siblings {container} {order}{(overlap ? " overlapping" : "")}";

  /// <summary>The form of a reading order case: four labels, <c>B0</c> to <c>B3</c>; null for another name.</summary>
  public static (Form Form, Control Last)? ReadingForm(string name) {
    foreach (var container in Containers)
      foreach (var order in Enum.GetValues<ContainerChildOrder>())
        foreach (var overlap in (ReadOnlySpan<bool>)[false, true]) {
          if (ReadingCase(container, order, overlap) != name)
            continue;

          var labels = new Control[4];
          for (var i = 0; i < labels.Length; ++i)
            labels[i] = new Label { Text = "B" + i, Bounds = new(20, 30 + i * (overlap ? 12 : 40), 80, 30) };
          return (FormFor(container, order, labels), labels[^1]);
        }

    return null;
  }

  /// <summary>Photographs one case and writes what is on top where; returns the exit code.</summary>
  public static int Run(string file, string container, ContainerChildOrder order) {
    Control[] children = [
      new Panel { Bounds = new(20, 30, 80, 60), BackColor = _colors[0].Color },
      new Panel { Bounds = new(40, 45, 80, 60), BackColor = _colors[1].Color },
      new Panel { Bounds = new(70, 60, 80, 60), BackColor = _colors[2].Color },
      new Button { Bounds = new(160, 25, 100, 40) },
      new Panel { Bounds = new(160, 25, 60, 40), BackColor = _colors[3].Color },
      new Panel { Bounds = new(20, 150, 20, 20), BackColor = _marker },
    ];
    var form = FormFor(container, order, children);
    var first = order == ContainerChildOrder.WindowsForms;
    var ticks = 0;
    var exit = 1;
    var timer = new Timer { Interval = 200 };
    timer.Tick += (_, _) => {
      try {
        switch (++ticks) {
          case 5: // the platform has laid the window out by now
            File.WriteAllText(file, $"added: {Read(form, children[5].Bounds, file)}\n");
            children[first ? 2 : 0].BringToFront();
            children[first ? 4 : 3].BringToFront();
            break;
          case 10:
            File.AppendAllText(file, $"raised: {Read(form, children[5].Bounds, file)}\n");
            var host = children[2].Parent!;
            children[0].SendToBack();
            children[3].SendToBack();
            host.Controls.Remove(children[2]);
            host.Controls.Add(new Panel { Bounds = new(70, 60, 80, 60), BackColor = _colors[4].Color });
            break;
          case 15:
            File.AppendAllText(file, $"changed: {Read(form, children[5].Bounds, file)}\n");
            exit = 0;
            timer.Stop();
            form.Close();
            break;
        }
      } catch (Exception exception) {
        Console.Error.WriteLine(exception);
        timer.Stop();
        form.Close();
      }
    };
    form.Load += (_, _) => timer.Start();
    Application.Run(form);
    return exit;
  }

  private static string Read(Form form, Rectangle marker, string file) {
    var picture = file + ".png";
    if (Shoot.Window(form, picture) is null)
      throw new InvalidOperationException("the window could not be photographed");

    var (width, height, argb) = ImageDecoder.DecodePng(File.ReadAllBytes(picture));
    File.Delete(picture);

    // The marker says where the children begin in the picture and how large it is.
    int left = width, top = height, right = -1;
    for (var i = 0; i < argb.Length; ++i)
      if (NameOf(argb[i]) == "marker") {
        left = Math.Min(left, i % width);
        right = Math.Max(right, i % width);
        top = Math.Min(top, i / width);
      }

    if (right < left)
      throw new InvalidOperationException("the marker is not in the picture");

    var scale = (right - left + 1) / (float)marker.Width;
    return string.Join(' ', _samples.Select(p => NameOf(argb[
        (int)(top + (p.Y - marker.Y) * scale) * width + (int)(left + (p.X - marker.X) * scale)])));
  }

  /// <summary>The control a pixel belongs to; the colours may be off a little where the picture is colour-managed.</summary>
  private static string NameOf(int argb) {
    var color = Color.FromArgb(argb);
    foreach (var (name, expected) in _colors)
      if (Math.Abs(color.R - expected.R) < 90 && Math.Abs(color.G - expected.G) < 90 && Math.Abs(color.B - expected.B) < 90)
        return name;

    return "button";
  }
}

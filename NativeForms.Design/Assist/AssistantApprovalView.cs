using System.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The approval view of the gate, built from toolkit controls: what the caller wants to do and who asks, one tab
/// per file with the change as a unified diff (added lines on green, removed lines on red), the approval mode,
/// and Apply, Skip and Apply all. Host it in a dialog or a pane and hand <see cref="AskAsync"/> to
/// <see cref="AssistantApprovalGate.Ask"/>.
/// </summary>
/// <example>
/// <code>
/// var view = new AssistantApprovalView(gate) { Dock = DockStyle.Fill };
/// gate.Ask = view.AskAsync;     // each change waits in the view until the user answers
/// </code>
/// </example>
public sealed class AssistantApprovalView : Panel {
  private static readonly Color _Added = Color.FromArgb(70, 40, 170, 60);
  private static readonly Color _Removed = Color.FromArgb(70, 210, 50, 50);
  private static readonly Color _Hunk = Color.FromArgb(255, 70, 110, 200);

  private readonly AssistantApprovalGate _gate;
  private readonly Label _title = new() { Dock = DockStyle.Top, Height = 40, AutoSize = false };
  private readonly TabControl _files = new() { Dock = DockStyle.Fill };
  private readonly ComboBox _mode = new() { Size = new(220, 28) };
  private readonly Button _apply = new() { Text = "Apply", Size = new(90, 28), Enabled = false };
  private readonly Button _skip = new() { Text = "Skip", Size = new(90, 28), Enabled = false };
  private readonly Button _applyAll = new() { Text = "Apply all", Size = new(110, 28), Enabled = false };
  private readonly Queue<(AssistantPendingChange Change, TaskCompletionSource<AssistantApprovalChoice> Answer)> _waiting = new();
  private (AssistantPendingChange Change, TaskCompletionSource<AssistantApprovalChoice> Answer)? _current;

  /// <summary>Creates the view for a gate; its mode picker changes <see cref="AssistantApprovalGate.Mode"/>.</summary>
  public AssistantApprovalView(AssistantApprovalGate gate) {
    ArgumentNullException.ThrowIfNull(gate);
    _gate = gate;
    _mode.Items.Add("Ask for every change");
    _mode.Items.Add("Ask for code changes only");
    _mode.Items.Add("Apply automatically");
    _mode.SelectedIndex = (int)gate.Mode;
    _mode.SelectedIndexChanged += (_, _) => {
      if (_mode.SelectedIndex >= 0)
        _gate.Mode = (AssistantApprovalMode)_mode.SelectedIndex;
    };
    _apply.Click += (_, _) => this.Answer(AssistantApprovalChoice.Apply);
    _skip.Click += (_, _) => this.Answer(AssistantApprovalChoice.Skip);
    _applyAll.Click += (_, _) => this.Answer(AssistantApprovalChoice.ApplyAll);

    var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
    buttons.Controls.Add(_mode);
    buttons.Controls.Add(_apply);
    buttons.Controls.Add(_skip);
    buttons.Controls.Add(_applyAll);
    this.Controls.Add(_files);
    this.Controls.Add(buttons);
    this.Controls.Add(_title);
    this.ShowIdle();
  }

  /// <summary>The change shown now, or <see langword="null"/>.</summary>
  public AssistantPendingChange? Current => _current?.Change;

  /// <summary>How many changes wait behind the current one.</summary>
  public int Queued => _waiting.Count;

  /// <summary>The diff text of each file tab, in tab order (what the user sees).</summary>
  public IReadOnlyList<string> FileDiffs => [.. _files.TabPages.Cast<TabPage>().Select(p => ((CodeTextBox)p.Controls[0]).Text)];

  /// <summary>The tab titles: the files.</summary>
  public IReadOnlyList<string> FileNames => [.. _files.TabPages.Cast<TabPage>().Select(p => p.Text)];

  /// <summary>The title line.</summary>
  public string Title => _title.Text;

  /// <summary>Shows a change and waits for Apply, Skip or Apply all; a change arriving meanwhile waits its turn.</summary>
  public ValueTask<AssistantApprovalChoice> AskAsync(AssistantPendingChange change, CancellationToken cancellationToken) {
    ArgumentNullException.ThrowIfNull(change);
    var answer = new TaskCompletionSource<AssistantApprovalChoice>(TaskCreationOptions.RunContinuationsAsynchronously);
    cancellationToken.Register(() => {
      if (answer.TrySetResult(AssistantApprovalChoice.Skip) && _current?.Answer == answer)
        this.Next();
    });
    _waiting.Enqueue((change, answer));
    if (_current is null)
      this.Next();

    return new(answer.Task);
  }

  /// <summary>Answers the change shown now, as the buttons do.</summary>
  public void Answer(AssistantApprovalChoice choice) {
    if (_current is not { } current)
      return;

    current.Answer.TrySetResult(choice);
    this.Next();
  }

  private void Next() {
    _current = null;
    while (_waiting.TryDequeue(out var next))
      if (!next.Answer.Task.IsCompleted) {
        this.Show(next.Change);
        _current = next;
        return;
      }

    this.ShowIdle();
  }

  private void ShowIdle() {
    _title.Text = "No change is waiting.";
    _files.TabPages.Clear();
    _apply.Enabled = _skip.Enabled = _applyAll.Enabled = false;
  }

  private void Show(AssistantPendingChange change) {
    var request = change.Request;
    _title.Text = $"{change.Origin} wants to: {request.Command.Title} ({request.Command.Name}) — {change.Preview.Description}";
    _files.TabPages.Clear();
    foreach (var file in change.Preview.Files) {
      var page = new TabPage($"{file.File} (+{file.AddedLines} −{file.RemovedLines})");
      page.Controls.Add(DiffBox(file.Diff));
      _files.TabPages.Add(page);
    }

    _apply.Enabled = _skip.Enabled = _applyAll.Enabled = true;
  }

  // A unified diff in a code box: hunk headers coloured, added and removed lines on a tinted background.
  // Typing is undone at once, so the box only shows.
  private static CodeTextBox DiffBox(string diff) {
    var text = diff.TrimEnd('\n');
    var box = new CodeTextBox {
      Dock = DockStyle.Fill,
      Text = text,
      Tokenizer = static line => line.StartsWith("@@", StringComparison.Ordinal) || line.StartsWith("---", StringComparison.Ordinal) || line.StartsWith("+++", StringComparison.Ordinal)
        ? [new CodeToken(0, line.Length, _Hunk)]
        : [],
    };
    void Tint() {
      box.ClearMarkers();
      var offset = 0;
      foreach (var line in text.Split('\n')) {
        if (line.Length > 0 && !line.StartsWith("+++", StringComparison.Ordinal) && !line.StartsWith("---", StringComparison.Ordinal) && line[0] is '+' or '-')
          box.AddMarker(new TextMarker(offset, line.Length, TextMarkerKind.Background) { Color = line[0] == '+' ? _Added : _Removed });

        offset += line.Length + 1;
      }
    }

    Tint();
    box.TextChanged += (_, _) => {
      if (!string.Equals(box.Text, text, StringComparison.Ordinal)) {
        box.Text = text;
        Tint();
      }
    };
    return box;
  }
}

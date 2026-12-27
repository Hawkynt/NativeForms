using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

public partial class TextBox {
  /// <summary>
  /// How a single-line box completes what is typed: not at all (the default), by filling the rest of the first
  /// candidate into the box and leaving it selected (<see cref="NativeForms.AutoCompleteMode.Append"/>), by
  /// listing the candidates in a drop-down under the box (<see cref="NativeForms.AutoCompleteMode.Suggest"/>),
  /// or both. The candidates come from <see cref="AutoCompleteSource"/>; a multiline box never completes.
  /// </summary>
  /// <remarks>
  /// The drop-down is drawn by the toolkit in the platform's theme, the way the editable
  /// <see cref="ComboBox"/> draws its list, so it looks and behaves the same on every backend: Up and Down move
  /// through the candidates and put the highlighted one into the box, Enter or a click takes it, Escape closes
  /// the list and keeps what was typed. Deleting never appends, or the text could not be shortened.
  /// </remarks>
  /// <example>
  /// <code>
  /// var fruit = new TextBox { AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.CustomSource };
  /// fruit.AutoCompleteCustomSource.AddRange("apple", "apricot", "banana");
  /// </code>
  /// </example>
  public AutoCompleteMode AutoCompleteMode {
    get => this.ExtrasOrNull?.AutoCompleteMode ?? AutoCompleteMode.None;
    set {
      if (this.AutoCompleteMode == value)
        return;

      this.Extras.AutoCompleteMode = value;
      this.UpdateCompletion();
    }
  }

  /// <summary>
  /// Where completion takes its candidates from: <see cref="NativeForms.AutoCompleteSource.CustomSource"/> (the
  /// strings of <see cref="AutoCompleteCustomSource"/>), <see cref="NativeForms.AutoCompleteSource.FileSystem"/>
  /// (the files and folders of the folder a typed absolute path names) or
  /// <see cref="NativeForms.AutoCompleteSource.FileSystemDirectories"/> (its folders only).
  /// <see cref="NativeForms.AutoCompleteSource.None"/> (the default) and
  /// <see cref="NativeForms.AutoCompleteSource.ListItems"/>, which only a list control has, complete nothing.
  /// </summary>
  public AutoCompleteSource AutoCompleteSource {
    get => this.ExtrasOrNull?.AutoCompleteSource ?? AutoCompleteSource.None;
    set {
      if (this.AutoCompleteSource == value)
        return;

      this.Extras.AutoCompleteSource = value;
      this.UpdateCompletion();
    }
  }

  /// <summary>
  /// The strings completion offers while <see cref="AutoCompleteSource"/> is <see cref="NativeForms.AutoCompleteSource.CustomSource"/>.
  /// Assigning shares the given collection with the box; assigning <see langword="null"/> leaves an empty one. The
  /// designer fills the collection rather than assigning one, so the property grid does not list it.
  /// </summary>
  [DesignerBrowsable(false)]
  public AutoCompleteStringCollection AutoCompleteCustomSource {
    get => this.Extras.CustomSource ??= [];
    set {
      if (ReferenceEquals(this.ExtrasOrNull?.CustomSource, value))
        return;

      this.Extras.CustomSource = value;
      this.UpdateCompletion();
    }
  }

  /// <summary>The candidates the drop-down lists right now; empty while it is closed.</summary>
  internal IReadOnlyList<string> SuggestionsForTest => this.ExtrasOrNull?.Completion is { IsOpen: true } completion ? completion.Matches : [];

  /// <summary>Makes or drops the completion engine to match the mode and the source.</summary>
  private void UpdateCompletion() {
    var extras = this.Extras;
    var active = extras.AutoCompleteMode != AutoCompleteMode.None
        && extras.AutoCompleteSource is not (AutoCompleteSource.None or AutoCompleteSource.ListItems);
    if (active) {
      extras.Completion ??= new(this);
      return;
    }

    extras.Completion?.Close();
    extras.Completion = null;
  }

  /// <summary>The rarely used parts of a <see cref="TextBox"/>, made on first use.</summary>
  private sealed class TextBoxExtras {
    public AutoCompleteMode AutoCompleteMode;
    public AutoCompleteSource AutoCompleteSource;
    public AutoCompleteStringCollection? CustomSource;
    public TextCompletion? Completion;
    public EventHandler? HideSelectionChanged;
    public EventHandler? ModifiedChanged;
    public EventHandler? TextAlignChanged;

    /// <summary>The text <see cref="Undo"/> goes back to while the widget keeps no undo buffer, or
    /// <see langword="null"/>; with the selection it had.</summary>
    public string? UndoText;
    public int UndoStart;
    public int UndoLength;

    /// <summary>Where the run of typing the snapshot stands for left the caret, or -1 when the last edit was no
    /// typing (a paste, a cut, an undo), so the next one starts a snapshot of its own.</summary>
    public int UndoTypingEnd = -1;

    /// <summary>What the edit the snapshot takes back was, as a Rich Edit <c>UNDONAMEID</c> (see
    /// <see cref="UndoActions"/>).</summary>
    public byte UndoAction;

    /// <summary>Whether the snapshot holds an edit <see cref="Undo"/> took back, so applying it redoes that edit.</summary>
    public bool UndoRedoes;

    /// <summary>Whether the core is replacing the selection through the widget, whose change report is then no
    /// typing: it starts no run of the undo buffer and no completion.</summary>
    public bool Replacing;
  }

  /// <summary>
  /// The completion of one box: collects the candidates after each typed edit, appends the first one and lists
  /// them all in a light-dismiss popup drawn in the theme. The box keeps the keyboard; the keys that belong to
  /// the list reach it through <see cref="HandleKey"/>.
  /// </summary>
  private sealed class TextCompletion(TextBox owner) {
    /// <summary>How many candidates the drop-down shows at once.</summary>
    private const int _MaxRows = 8;

    private readonly List<string> _matches = [];
    private IPopupPeer? _popup;
    private int _hover = -1;

    /// <summary>What the user typed, without anything completion filled in, so Escape can give it back.</summary>
    private string _typed = string.Empty;

    /// <summary>The theme the box draws in: its backend's, or the ambient one before it is realized.</summary>
    private ITheme Theme => owner.Backend is { } backend ? owner.ThemeFor(backend) : Application.Theme ?? DefaultTheme.Instance;

    /// <summary>Whether the drop-down is on screen.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>The candidates of the last edit.</summary>
    public IReadOnlyList<string> Matches => _matches;

    /// <summary>Completes a typed edit that turned <paramref name="previous"/> into <paramref name="current"/>.</summary>
    public void OnUserEdit(string previous, string current, int editStart) {
      _typed = current;
      _matches.Clear();
      AutoCompletion.Collect(owner.AutoCompleteSource, owner.ExtrasOrNull?.CustomSource, current, _matches);
      var mode = owner.AutoCompleteMode;
      if ((mode & AutoCompleteMode.Suggest) != 0) {
        _hover = -1;
        if (_matches.Count == 0)
          this.Close();
        else
          this.Show();
      }

      if (IsDeletion(previous, current, editStart) || (mode & AutoCompleteMode.Append) == 0)
        return;

      foreach (var match in _matches)
        if (match.Length > current.Length) {
          this.Fill(string.Concat(current, match.AsSpan(current.Length)), current.Length);
          return;
        }
    }

    /// <summary>
    /// Whether an edit only removed characters, which never appends. The common prefix may not run past where
    /// the edit began: typing <c>p</c> over the selected completion of <c>a|pple</c> leaves <c>ap</c>, which
    /// reads as a deletion when compared from the front alone.
    /// </summary>
    private static bool IsDeletion(string previous, string current, int editStart) {
      editStart = Math.Clamp(editStart, 0, current.Length);
      var prefix = 0;
      while (prefix < editStart && prefix < previous.Length && previous[prefix] == current[prefix])
        ++prefix;

      var suffix = 0;
      var limit = Math.Min(previous.Length - prefix, current.Length - editStart);
      while (suffix < limit && previous[previous.Length - 1 - suffix] == current[current.Length - 1 - suffix])
        ++suffix;

      return current.Length - prefix - suffix <= 0;
    }

    /// <summary>Puts <paramref name="text"/> into the box and selects what follows <paramref name="keep"/> characters.</summary>
    private void Fill(string text, int keep) {
      owner.ReplaceText(text);
      owner.Select(keep, text.Length - keep);
    }

    /// <summary>The keys that belong to an open drop-down; <see langword="true"/> when one was used.</summary>
    public bool HandleKey(KeyEventArgs e) {
      if (!this.IsOpen || e.Modifiers != KeyModifiers.None)
        return false;

      var rows = Math.Min(_matches.Count, _MaxRows);
      switch (e.KeyCode) {
        case Keys.Down:
          this.Hover(_hover + 1 >= rows ? 0 : _hover + 1);
          return true;

        case Keys.Up:
          this.Hover(_hover <= 0 ? rows - 1 : _hover - 1);
          return true;

        case Keys.Enter when _hover >= 0:
          this.Commit(_hover);
          return true;

        case Keys.Escape:
          this.Close();
          owner.ReplaceText(_typed);
          owner.Select(_typed.Length, 0);
          return true;
      }

      return false;
    }

    /// <summary>Highlights a candidate and puts it into the box, as the platform's own completion lists do.</summary>
    private void Hover(int row) {
      _hover = row;
      var match = _matches[row];
      owner.ReplaceText(match);
      owner.Select(match.Length, 0);
      _popup?.InvalidateAll();
    }

    /// <summary>Takes a candidate: the box holds it with the caret at its end, and the list closes.</summary>
    private void Commit(int row) {
      var match = _matches[row];
      this.Close();
      owner.ReplaceText(match);
      owner.Modified = true;
      owner.Select(match.Length, 0);
    }

    /// <summary>Opens the drop-down under the box, or refreshes it.</summary>
    private void Show() {
      if (owner.Backend is not { } backend)
        return;

      var popup = _popup ??= this.CreatePopup(backend);
      var size = new Size(Math.Max(1, owner.Width), Math.Min(_matches.Count, _MaxRows) * this.Theme.RowHeight);
      if (this.IsOpen)
        popup.Resize(size);
      else
        popup.ShowAt(owner.PointToScreen(new Point(0, owner.Height)), size);

      this.IsOpen = true;
      owner.OwnsOpenPopup = true;
      popup.InvalidateAll();
    }

    /// <summary>Closes the drop-down; a no-op while it is closed.</summary>
    public void Close() {
      _hover = -1;
      if (!this.IsOpen)
        return;

      this.IsOpen = false;
      owner.OwnsOpenPopup = false;
      _popup?.Hide();
    }

    private IPopupPeer CreatePopup(IPlatformBackend backend) {
      var popup = backend.CreatePopup(owner.OwnerWindowPeer);
      popup.Paint += (_, e) => this.Paint(e.Graphics);
      popup.MouseMove += (_, e) => this.OnMouseMove(e);
      popup.MouseDown += (_, e) => this.OnMouseDown(e);
      popup.KeyDown += (_, e) => e.Handled = this.HandleKey(e);
      popup.Dismissed += (_, _) => {
        this.IsOpen = false;
        owner.OwnsOpenPopup = false;
        _hover = -1;
      };
      return popup;
    }

    private void Paint(IGraphics g) {
      var theme = this.Theme;
      var rowHeight = theme.RowHeight;
      var width = owner.Width;
      var rows = Math.Min(_matches.Count, _MaxRows);
      g.FillRectangle(theme.FieldBackground, new Rectangle(0, 0, width, rows * rowHeight));
      for (var i = 0; i < rows; ++i) {
        var row = new Rectangle(0, i * rowHeight, width, rowHeight);
        if (i == _hover)
          GlyphRenderer.FillSelection(g, theme, row);

        g.DrawText(_matches[i], owner.Font, i == _hover ? theme.SelectionText : theme.ControlText,
            new Rectangle(row.X + 6, row.Y, row.Width - 12, row.Height), ContentAlignment.MiddleLeft);
      }

      g.DrawRectangle(theme.Border, new Rectangle(0, 0, width - 1, (rows * rowHeight) - 1));
    }

    private void OnMouseMove(MouseEventArgs e) {
      var row = e.Y / this.Theme.RowHeight;
      if (row == _hover || row < 0 || row >= Math.Min(_matches.Count, _MaxRows))
        return;

      _hover = row;
      _popup?.InvalidateAll();
    }

    private void OnMouseDown(MouseEventArgs e) {
      var row = e.Y / this.Theme.RowHeight;
      if (row >= 0 && row < Math.Min(_matches.Count, _MaxRows))
        this.Commit(row);
    }
  }
}

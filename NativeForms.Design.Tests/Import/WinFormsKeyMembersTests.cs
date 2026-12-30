namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>The key members of #769 convert unguarded: SuppressKeyPress, the key-data constructor, a KeyChar assignment, KeyValue and KeysConverter.</summary>
[TestFixture]
internal sealed class WinFormsKeyMembersTests {
  [Test]
  public void Key_event_members_and_KeysConverter_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Windows.Forms;
        class Main : Form {
          readonly KeysConverter converter = new KeysConverter();
          Main() {
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) e.SuppressKeyPress = true; };
            KeyPress += (s, e) => { if (e.KeyChar == ',') e.KeyChar = '.'; };
            PreviewKeyDown += (s, e) => Text = e.KeyValue.ToString();
          }
          string Name(Keys keys) => converter.ConvertToString(keys);
          Keys Parse(string text) => (Keys)converter.ConvertFromString(text);
          void Replay() => OnKeyDown(new KeyEventArgs(Keys.Control | Keys.S));
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("SuppressKeyPress").And.Contain("new KeysConverter()"), result.Files["Main.cs"]);
  }
}

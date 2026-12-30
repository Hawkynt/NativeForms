namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>ErrorProvider bound to data (#769) converts unguarded: the container constructor, <c>DataSource</c>, <c>DataMember</c>, <c>BindToDataAndErrors</c>, <c>UpdateBinding</c>, <c>HasErrors</c>, <c>CanExtend</c>.</summary>
[TestFixture]
internal sealed class WinFormsErrorProviderMembersTests {
  [Test]
  public void ErrorProvider_data_members_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Windows.Forms;
        class Main : Form {
          readonly TextBox name = new TextBox();
          readonly BindingSource people = new BindingSource();
          void Go() {
            var errors = new ErrorProvider(this);
            errors.DataSource = people;
            errors.DataMember = "";
            errors.BindToDataAndErrors(people, null);
            errors.UpdateBinding();
            if (errors.HasErrors && errors.CanExtend(name) && errors.ContainerControl == this && errors.DataSource == people)
              Text = errors.DataMember;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("errors.BindToDataAndErrors(people, null)"), result.Files["Main.cs"]);
  }
}

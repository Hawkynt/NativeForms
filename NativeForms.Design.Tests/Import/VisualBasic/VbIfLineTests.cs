namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// <c>If</c> statements whose blocks stand on one line. The expected text is what the same Visual Basic printed when
/// compiled by <c>vbc</c> and run on the Visual Basic runtime.
/// </summary>
[TestFixture]
internal sealed class VbIfLineTests {
  [Test]
  public void Colons_and_blocks_on_the_line_of_an_If_read_as_Visual_Basic_reads_them() {
    var (cs, report) = VbTestConverter.Convert("""
      Module M
        Dim s As String = ""
        Dim gate As New Object
        Sub Test(n As Integer)
          If Not n > 1 Then : s &= "a" : Else : s &= "b" : End If
          If n > 0 Then : If n > 1 Then : s &= "c" : End If : End If
          If n = 1 Then : s &= "d" : s &= "e"
            s &= "f"
          ElseIf n = 2 Then : s &= "g"
            s &= "h"
          Else : s &= "i"
            s &= "j"
          End If
          If n = 2 Then SyncLock gate : s &= "k" : End SyncLock
          If n = 2 Then For i = 1 To 2 : s &= i : Next Else s &= "l"
          If n > 0 Then While n > 2 : n -= 1 : s &= "w" : End While : s &= "m"
          If n = 0 Then s &= "n" : s &= "o" Else s &= "p" : s &= "q"
          If n = 0 Then
            s &= "r" : Else : s &= "t" : End If
          If n = 9 Then Else s &= "u"
          If n = 3 Then Return : s &= "never"
          If n = 1 Then If s.Length > 3 Then s &= "v" Else s &= "x"
          If n = 2 Then Using New IO.MemoryStream : s &= "y" : End Using Else s &= "z"
          If n = 2 Then With s : s &= .Length : End With
          If n = 1 Then Select Case n : Case 1 : s &= "A" : Case Else : s &= "B" : End Select
          If n = 1 Then s &= "C" : Else : s &= "D"
          If n = 1 Then s &= "E" Else : s &= "F"
          If n < 2 Then If n = 1 Then s &= "G" Else : s &= "H"
          If n = 2 Then s &= "I" : Else s &= "J"
          If n = 0 Then
            s &= "K"
          ElseIf n = 1 Then
            s &= "L"
            s &= "M"
          Else s &= "N" : s &= "O"
            s &= "P"
          End If
          If n = 1 Then Do : n += 1 : Loop Until n > 3
          s &= n
          s &= ";"
        End Sub
        Function Run() As String
          Test(0)
          Test(1)
          Test(2)
          Test(3)
          Return s
        End Function
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("aijlnoruzDFHJK0;adeflmpqtuvzACDEFGHJLM4;bcghk12mpqtuy53DFINOP2;bcijlwmpqtuy75DFINOP2;"), cs);
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void A_block_that_does_not_end_on_the_line_is_reported_alone() {
    var (cs, report) = VbTestConverter.Convert("""
      Module M
        Sub Test(n As Integer)
          If n = 1 Then For i = 1 To 2 : n += i : Next junk junk
          If n = 2 Then n = 3
          n = 4
        End Sub
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(cs, Does.Contain("n = 3;").And.Contain("n = 4;"));
      Assert.That(report.Items.Where(i => i.Item == "Statement").Select(i => i.Line), Is.EqualTo(new[] { 3 }));
    });
  }
}

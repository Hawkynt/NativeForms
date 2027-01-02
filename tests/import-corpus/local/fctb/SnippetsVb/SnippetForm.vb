Imports System.Text.RegularExpressions

Public Class SnippetForm
    Private ReadOnly word As New TextStyle(Brushes.Blue, Nothing, FontStyle.Bold)
    Private menu As AutocompleteMenu

    Private Sub SnippetForm_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        menu = New AutocompleteMenu(Editor)
        menu.MinFragmentLength = 2
        menu.Items.SetAutocompleteItems(New String() {"Class", "Sub", "Function"})
        Editor.OnTextChanged()
    End Sub

    Private Sub Editor_TextChanged(sender As Object, e As TextChangedEventArgs) Handles Editor.TextChanged
        e.ChangedRange.ClearStyle(word)
        e.ChangedRange.SetStyle(word, "\b(Class|Sub|End)\b", RegexOptions.IgnoreCase)
        e.ChangedRange.ClearFoldingMarkers()
        e.ChangedRange.SetFoldingMarkers("\bSub\b", "\bEnd Sub\b", RegexOptions.IgnoreCase)
    End Sub

    Private Sub Editor_AutoIndentNeeded(sender As Object, e As AutoIndentEventArgs) Handles Editor.AutoIndentNeeded
        If Regex.IsMatch(e.LineText, "^\s*Sub\b") Then e.ShiftNextLines = e.TabLength
    End Sub

    Private Sub Mark_Click(sender As Object, e As EventArgs) Handles Mark.Click
        For Each found As Range In Editor.GetRanges("\bSub\b")
            If Not Editor.Bookmarks.Contains(found.Start.iLine) Then Editor.Bookmarks.Add(found.Start.iLine)
        Next
        Editor.Navigate(0)
    End Sub
End Class

Friend Class Underline
    Inherits Style

    Public Overrides Sub Draw(gr As Graphics, position As Point, range As Range)
        Dim size = GetSizeOfRange(range)
        gr.DrawLine(Pens.Red, position.X, position.Y + size.Height, position.X + size.Width, position.Y + size.Height)
    End Sub
End Class

<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class SnippetForm
    Inherits System.Windows.Forms.Form

    <System.Diagnostics.DebuggerNonUserCode()>
    Protected Overrides Sub Dispose(ByVal disposing As Boolean)
        Try
            If disposing AndAlso components IsNot Nothing Then
                components.Dispose()
            End If
        Finally
            MyBase.Dispose(disposing)
        End Try
    End Sub

    Private components As System.ComponentModel.IContainer

    <System.Diagnostics.DebuggerStepThrough()>
    Private Sub InitializeComponent()
        Me.components = New System.ComponentModel.Container()
        Me.Editor = New FastColoredTextBoxNS.FastColoredTextBox()
        Me.Mark = New System.Windows.Forms.Button()
        CType(Me.Editor, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.SuspendLayout()
        '
        'Editor
        '
        Me.Editor.AutoCompleteBrackets = True
        Me.Editor.AutoScrollMinSize = New System.Drawing.Size(27, 14)
        Me.Editor.BackBrush = Nothing
        Me.Editor.CharHeight = 14
        Me.Editor.CharWidth = 8
        Me.Editor.Cursor = System.Windows.Forms.Cursors.IBeam
        Me.Editor.Dock = System.Windows.Forms.DockStyle.Fill
        Me.Editor.Location = New System.Drawing.Point(0, 0)
        Me.Editor.Name = "Editor"
        Me.Editor.Paddings = New System.Windows.Forms.Padding(0)
        Me.Editor.Size = New System.Drawing.Size(384, 238)
        Me.Editor.TabIndex = 0
        Me.Editor.Text = "Class Shop" & Global.Microsoft.VisualBasic.ChrW(13) & Global.Microsoft.VisualBasic.ChrW(10) & "End Class"
        Me.Editor.WordWrapMode = FastColoredTextBoxNS.WordWrapMode.CharWrapControlWidth
        Me.Editor.Zoom = 100
        '
        'Mark
        '
        Me.Mark.Dock = System.Windows.Forms.DockStyle.Bottom
        Me.Mark.Location = New System.Drawing.Point(0, 238)
        Me.Mark.Name = "Mark"
        Me.Mark.Size = New System.Drawing.Size(384, 23)
        Me.Mark.TabIndex = 1
        Me.Mark.Text = "Bookmark every Sub"
        '
        'SnippetForm
        '
        Me.AutoScaleDimensions = New System.Drawing.SizeF(6.0!, 13.0!)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
        Me.ClientSize = New System.Drawing.Size(384, 261)
        Me.Controls.Add(Me.Editor)
        Me.Controls.Add(Me.Mark)
        Me.Name = "SnippetForm"
        Me.Text = "Snippets"
        CType(Me.Editor, System.ComponentModel.ISupportInitialize).EndInit()
        Me.ResumeLayout(False)
    End Sub

    Friend WithEvents Editor As FastColoredTextBoxNS.FastColoredTextBox
    Friend WithEvents Mark As System.Windows.Forms.Button
End Class

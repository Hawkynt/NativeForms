namespace FastColoredTextBoxNS;

partial class HotkeysEditorForm {
  /// <summary>
  /// Required designer variable.
  /// </summary>
  private IContainer components = null;

  /// <summary>
  /// Clean up any resources being used.
  /// </summary>
  /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
  private void DisposeImportedComponents(bool disposing) {
    if (disposing && (components != null)) {
      components.Dispose();
    }
  }


  /// <summary>
  /// Required method for Designer support - do not modify
  /// the contents of this method with the code editor.
  /// </summary>
  private void InitializeComponent() {
    this.dgv = new DataGridView();
    this.cbModifiers = new DataGridViewColumn("");
    this.cbModifiers.Kind = DataGridViewColumnKind.ComboBox;
    this.cbKey = new DataGridViewColumn("");
    this.cbKey.Kind = DataGridViewColumnKind.ComboBox;
    this.cbAction = new DataGridViewColumn("");
    this.cbAction.Kind = DataGridViewColumnKind.ComboBox;
    this.btAdd = new Button();
    this.btRemove = new Button();
    this.btCancel = new Button();
    this.btOk = new Button();
    this.label1 = new Label();
    this.btResore = new Button();
    this.SuspendLayout();
    //
    // dgv
    //
    this.dgv.MultiSelect = true;
    this.dgv.AllowUserToAddRows = false;
    this.dgv.AllowUserToDeleteRows = false;
    this.dgv.AllowUserToResizeColumns = false;
    this.dgv.AllowUserToResizeRows = false;
    this.dgv.Anchor = ((AnchorStyles)((((AnchorStyles.Top | AnchorStyles.Bottom)
    | AnchorStyles.Left)
    | AnchorStyles.Right)));
    this.dgv.BackgroundColor = SystemColors.Control;
    this.dgv.ColumnHeaderHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
    this.dgv.Columns.Add(this.cbModifiers);
    this.dgv.Columns.Add(this.cbKey);
    this.dgv.Columns.Add(this.cbAction);

    this.dgv.DefaultCellStyle = new DataGridViewCellStyle { Alignment = ContentAlignment.MiddleLeft, Font = new Font("Microsoft Sans Serif", 8.25F, FontStyle.Regular), SelectionBackColor = Color.LightSteelBlue, WrapMode = DataGridViewTriState.False };
    this.dgv.GridColor = SystemColors.Control;
    this.dgv.Location = new Point(12, 28);
    this.dgv.Name = "dgv";
    this.dgv.RowHeaderBorderStyle = DataGridViewHeaderBorderStyle.None;
    this.dgv.ShowRowHeaders = false;
    this.dgv.RowHeaderWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
    this.dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    this.dgv.Size = new Size(525, 278);
    this.dgv.TabIndex = 0;
    this.dgv.RowsAdded += this.dgv_RowsAdded;
    //
    // cbModifiers
    //
    this.cbModifiers.DataPropertyName = "Modifiers";
    this.cbModifiers.ValueSelector = static item => ((global::FastColoredTextBoxNS.HotkeyWrapper)item!).Modifiers;
    this.cbModifiers.TextSetter = static (item, text) => ((global::FastColoredTextBoxNS.HotkeyWrapper)item!).Modifiers = text;
    this.cbModifiers.ValueSetter = static (item, value) => ((global::FastColoredTextBoxNS.HotkeyWrapper)item!).Modifiers = (string)value!;
    this.cbModifiers.DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox;
    this.cbModifiers.HeaderText = "Modifiers";
    this.cbModifiers.Name = "cbModifiers";
    //
    // cbKey
    //
    this.cbKey.DataPropertyName = "Key";
    this.cbKey.ValueSelector = static item => ((global::FastColoredTextBoxNS.HotkeyWrapper)item!).Key;
    this.cbKey.ValueType = typeof(Keys);
    this.cbKey.ValueSetter = static (item, value) => ((global::FastColoredTextBoxNS.HotkeyWrapper)item!).Key = (Keys)value!;
    this.cbKey.DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox;
    this.cbKey.HeaderText = "Key";
    this.cbKey.Name = "cbKey";
    this.cbKey.Resizable = DataGridViewTriState.True;
    this.cbKey.Width = 120;
    //
    // cbAction
    //
    this.cbAction.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
    this.cbAction.DataPropertyName = "Action";
    this.cbAction.ValueSelector = static item => ((global::FastColoredTextBoxNS.HotkeyWrapper)item!).Action;
    this.cbAction.ValueType = typeof(global::FastColoredTextBoxNS.FCTBAction);
    this.cbAction.ValueSetter = static (item, value) => ((global::FastColoredTextBoxNS.HotkeyWrapper)item!).Action = (global::FastColoredTextBoxNS.FCTBAction)value!;
    this.cbAction.DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox;
    this.cbAction.HeaderText = "Action";
    this.cbAction.Name = "cbAction";
    //
    // btAdd
    //
    this.btAdd.Anchor = ((AnchorStyles)((AnchorStyles.Bottom | AnchorStyles.Left)));
    this.btAdd.Location = new Point(13, 322);
    this.btAdd.Name = "btAdd";
    this.btAdd.Size = new Size(75, 23);
    this.btAdd.TabIndex = 1;
    this.btAdd.Text = "Add";
    this.btAdd.Click += this.btAdd_Click;
    //
    // btRemove
    //
    this.btRemove.Anchor = ((AnchorStyles)((AnchorStyles.Bottom | AnchorStyles.Left)));
    this.btRemove.Location = new Point(103, 322);
    this.btRemove.Name = "btRemove";
    this.btRemove.Size = new Size(75, 23);
    this.btRemove.TabIndex = 2;
    this.btRemove.Text = "Remove";
    this.btRemove.Click += this.btRemove_Click;
    //
    // btCancel
    //
    this.btCancel.Anchor = ((AnchorStyles)((AnchorStyles.Bottom | AnchorStyles.Right)));
    this.btCancel.DialogResult = DialogResult.Cancel;
    this.btCancel.Location = new Point(460, 322);
    this.btCancel.Name = "btCancel";
    this.btCancel.Size = new Size(75, 23);
    this.btCancel.TabIndex = 4;
    this.btCancel.Text = "Cancel";
    //
    // btOk
    //
    this.btOk.Anchor = ((AnchorStyles)((AnchorStyles.Bottom | AnchorStyles.Right)));
    this.btOk.DialogResult = DialogResult.OK;
    this.btOk.Location = new Point(379, 322);
    this.btOk.Name = "btOk";
    this.btOk.Size = new Size(75, 23);
    this.btOk.TabIndex = 3;
    this.btOk.Text = "OK";
    //
    // label1
    //
    this.label1.AutoSize = true;
    this.label1.Font = new Font("Microsoft Sans Serif", 9.75F, FontStyle.Regular);
    this.label1.Location = new Point(12, 9);
    this.label1.Name = "label1";
    this.label1.Size = new Size(114, 16);
    this.label1.TabIndex = 5;
    this.label1.Text = "Hotkeys mapping";
    //
    // btResore
    //
    this.btResore.Anchor = ((AnchorStyles)((AnchorStyles.Bottom | AnchorStyles.Left)));
    this.btResore.Location = new Point(194, 322);
    this.btResore.Name = "btResore";
    this.btResore.Size = new Size(105, 23);
    this.btResore.TabIndex = 6;
    this.btResore.Text = "Restore default";
    this.btResore.Click += this.btResore_Click;
    //
    // HotkeysEditorForm
    //
    this.StartPosition = FormStartPosition.WindowsDefaultLocation;
    this.AcceptButton = this.btOk;
    this.AutoScaleDimensions = new SizeF(6F, 13F);
    this.AutoScaleMode = AutoScaleMode.Font;
    this.CancelButton = this.btCancel;
    this.ClientSize = new Size(549, 357);
    this.Controls.Add(this.btResore);
    this.Controls.Add(this.label1);
    this.Controls.Add(this.btCancel);
    this.Controls.Add(this.btOk);
    this.Controls.Add(this.btRemove);
    this.Controls.Add(this.btAdd);
    this.Controls.Add(this.dgv);
    this.MaximumSize = new Size(565, 700);
    this.MinimumSize = new Size(565, 395);
    this.Name = "HotkeysEditorForm";
    this.ShowIcon = false;
    this.Text = "Hotkeys Editor";
    this.FormClosing += this.HotkeysEditorForm_FormClosing;
    this.Font = new Font("Microsoft Sans Serif", 8.25F, FontStyle.Regular);
    this.ResumeLayout(false);
    this.PerformLayout();

    this.FormClosed += (_, _) => this.DisposeImportedComponents(true);
  }


  private DataGridView dgv;
  private Button btAdd;
  private Button btRemove;
  private Button btCancel;
  private Button btOk;
  private Label label1;
  private Button btResore;
  private DataGridViewColumn cbModifiers;
  private DataGridViewColumn cbKey;
  private DataGridViewColumn cbAction;
}

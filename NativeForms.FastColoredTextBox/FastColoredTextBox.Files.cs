namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  protected virtual void OnCreateClipboardData(DataObject data) {
    var exp = new ExportToHTML();
    exp.UseBr = false;
    exp.UseNbsp = false;
    exp.UseStyleTag = true;
    string html = "<pre>" + exp.GetHtml(Selection.Clone()) + "</pre>";

    data.SetData(DataFormats.UnicodeText, true, Selection.Text);
    data.SetData(DataFormats.Html, PrepareHtmlForClipboard(html));
    data.SetData(DataFormats.Rtf, new ExportToRTF().GetRtf(Selection.Clone()));
  }

  protected void SetClipboard(DataObject data) {
    Clipboard.SetDataObject(data);
  }

  public static MemoryStream PrepareHtmlForClipboard(string html) {
    Encoding enc = Encoding.UTF8;

    string begin = "Version:0.9\r\nStartHTML:{0:000000}\r\nEndHTML:{1:000000}"
                   + "\r\nStartFragment:{2:000000}\r\nEndFragment:{3:000000}\r\n";

    string html_begin = "<html>\r\n<head>\r\n"
                        + "<meta http-equiv=\"Content-Type\""
                        + " content=\"text/html; charset=" + enc.WebName + "\">\r\n"
                        + "<title>HTML clipboard</title>\r\n</head>\r\n<body>\r\n"
                        + "<!--StartFragment-->";

    string html_end = "<!--EndFragment-->\r\n</body>\r\n</html>\r\n";

    string begin_sample = String.Format(begin, 0, 0, 0, 0);

    int count_begin = enc.GetByteCount(begin_sample);
    int count_html_begin = enc.GetByteCount(html_begin);
    int count_html = enc.GetByteCount(html);
    int count_html_end = enc.GetByteCount(html_end);

    string html_total = String.Format(
        begin
        , count_begin
        , count_begin + count_html_begin + count_html + count_html_end
        , count_begin + count_html_begin
        , count_begin + count_html_begin + count_html
                            ) + html_begin + html + html_end;

    return new MemoryStream(enc.GetBytes(html_total));
  }

  /// <summary>
  /// Open text file
  /// </summary>
  public void OpenFile(string fileName, Encoding enc) {
    var ts = CreateTextSource();
    try {
      InitTextSource(ts);
      Text = File.ReadAllText(fileName, enc);
      ClearUndo();
      IsChanged = false;
      OnVisibleRangeChanged();
    } catch {
      InitTextSource(CreateTextSource());
      lines.InsertLine(0, TextSource.CreateLine());
      IsChanged = false;
      throw;
    }
    Selection.Start = Place.Empty;
    DoSelectionVisible();
  }

  /// <summary>
  /// Open text file (with automatic encoding detector)
  /// </summary>
  public void OpenFile(string fileName) {
    try {
      var enc = EncodingDetector.DetectTextFileEncoding(fileName);
      if (enc != null)
        OpenFile(fileName, enc);
      else
        OpenFile(fileName, Encoding.Default);
    } catch {
      InitTextSource(CreateTextSource());
      lines.InsertLine(0, TextSource.CreateLine());
      IsChanged = false;
      throw;
    }
  }

  /// <summary>
  /// Open file binding mode
  /// </summary>
  /// <param name="fileName"></param>
  /// <param name="enc"></param>
  public void OpenBindingFile(string fileName, Encoding enc) {
    var fts = new FileTextSource(this);
    try {
      InitTextSource(fts);
      fts.OpenFile(fileName, enc);
      IsChanged = false;
      OnVisibleRangeChanged();
    } catch {
      fts.CloseFile();
      InitTextSource(CreateTextSource());
      lines.InsertLine(0, TextSource.CreateLine());
      IsChanged = false;
      throw;
    }
    Invalidate();
  }

  /// <summary>
  /// Close file binding mode
  /// </summary>
  public void CloseBindingFile() {
    if (lines is FileTextSource) {
      var fts = lines as FileTextSource;
      fts.CloseFile();

      InitTextSource(CreateTextSource());
      lines.InsertLine(0, TextSource.CreateLine());
      IsChanged = false;
      Invalidate();
    }
  }

  /// <summary>
  /// Save text to the file
  /// </summary>
  /// <param name="fileName"></param>
  /// <param name="enc"></param>
  public void SaveToFile(string fileName, Encoding enc) {
    lines.SaveToFile(fileName, enc);
    IsChanged = false;
    OnVisibleRangeChanged();
    UpdateScrollbars();
  }
}

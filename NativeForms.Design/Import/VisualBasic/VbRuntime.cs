namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>A C# expression and its precedence, so operands get parentheses only where C# needs them.</summary>
internal readonly record struct CsExpr(string Text, int Precedence = CsExpr.Primary) {
  internal const int Primary = 16;
  internal const int Unary = 15;
  internal const int Multiplicative = 14;
  internal const int Additive = 13;
  internal const int Shift = 12;
  internal const int Relational = 11;
  internal const int Equality = 10;
  internal const int BitAnd = 9;
  internal const int BitXor = 8;
  internal const int BitOr = 7;
  internal const int And = 6;
  internal const int Or = 5;
  internal const int Coalesce = 4;
  internal const int Conditional = 3;
  internal const int Lambda = 2;

  /// <summary>The text, parenthesized if it binds more loosely than <paramref name="precedence"/>.</summary>
  internal string At(int precedence) => this.Precedence < precedence ? "(" + this.Text + ")" : this.Text;

  /// <summary>The text as the target of a member access or call.</summary>
  internal string AsPrimary => this.At(Primary);

  public override string ToString() => this.Text;
}

/// <summary>What a VB runtime or <c>My</c> member becomes: C# text, the namespaces it needs, and a report note.</summary>
internal sealed record VbRuntimeMapping(CsExpr Expression, string[] Usings, string? Note = null, bool NeedsAttention = false);

/// <summary>
/// The members of the Visual Basic runtime library (<c>Microsoft.VisualBasic</c>) that VB code calls unqualified,
/// and the <c>My</c> namespace. Where the BCL says the same thing exactly, the conversion uses it (<c>ChrW(n)</c> is
/// <c>(char)n</c>, <c>vbCrLf</c> is <c>"\r\n"</c>, <c>My.Computer.FileSystem.ReadAllText</c> is <c>File.ReadAllText</c>);
/// other functions keep VB's semantics through the runtime module of the shared framework (<c>Strings.Mid</c>).
/// </summary>
internal static class VbRuntime {
  private const string VisualBasic = "Microsoft.VisualBasic";

  private static readonly Dictionary<string, string> ModuleOf = new(StringComparer.OrdinalIgnoreCase) {
    // Strings
    ["Asc"] = "Strings", ["AscW"] = "Strings", ["Chr"] = "Strings", ["ChrW"] = "Strings", ["Filter"] = "Strings", ["Format"] = "Strings",
    ["FormatCurrency"] = "Strings", ["FormatDateTime"] = "Strings", ["FormatNumber"] = "Strings", ["FormatPercent"] = "Strings",
    ["GetChar"] = "Strings", ["InStr"] = "Strings", ["InStrRev"] = "Strings", ["Join"] = "Strings", ["LCase"] = "Strings", ["Left"] = "Strings",
    ["Len"] = "Strings", ["LSet"] = "Strings", ["LTrim"] = "Strings", ["Mid"] = "Strings", ["Replace"] = "Strings", ["Right"] = "Strings",
    ["RSet"] = "Strings", ["RTrim"] = "Strings", ["Space"] = "Strings", ["Split"] = "Strings", ["StrComp"] = "Strings", ["StrConv"] = "Strings",
    ["StrDup"] = "Strings", ["StrReverse"] = "Strings", ["Trim"] = "Strings", ["UCase"] = "Strings",
    // Conversion
    ["CVErr"] = "Conversion", ["ErrorToString"] = "Conversion", ["Fix"] = "Conversion", ["Hex"] = "Conversion", ["Int"] = "Conversion",
    ["Oct"] = "Conversion", ["Str"] = "Conversion", ["Val"] = "Conversion",
    // Information
    ["Erl"] = "Information", ["Err"] = "Information", ["IsArray"] = "Information", ["IsDate"] = "Information", ["IsDBNull"] = "Information",
    ["IsError"] = "Information", ["IsNothing"] = "Information", ["IsNumeric"] = "Information", ["IsReference"] = "Information",
    ["LBound"] = "Information", ["QBColor"] = "Information", ["RGB"] = "Information", ["SystemTypeName"] = "Information",
    ["TypeName"] = "Information", ["UBound"] = "Information", ["VarType"] = "Information", ["VbTypeName"] = "Information",
    // Interaction
    ["AppActivate"] = "Interaction", ["Beep"] = "Interaction", ["CallByName"] = "Interaction", ["Choose"] = "Interaction",
    ["Command"] = "Interaction", ["CreateObject"] = "Interaction", ["DeleteSetting"] = "Interaction", ["Environ"] = "Interaction",
    ["GetAllSettings"] = "Interaction", ["GetObject"] = "Interaction", ["GetSetting"] = "Interaction", ["IIf"] = "Interaction",
    ["InputBox"] = "Interaction", ["MsgBox"] = "Interaction", ["Partition"] = "Interaction", ["SaveSetting"] = "Interaction",
    ["Shell"] = "Interaction", ["Switch"] = "Interaction",
    // DateAndTime
    ["DateAdd"] = "DateAndTime", ["DateDiff"] = "DateAndTime", ["DatePart"] = "DateAndTime", ["DateSerial"] = "DateAndTime",
    ["DateString"] = "DateAndTime", ["DateValue"] = "DateAndTime", ["Day"] = "DateAndTime", ["Hour"] = "DateAndTime",
    ["Minute"] = "DateAndTime", ["Month"] = "DateAndTime", ["MonthName"] = "DateAndTime", ["Now"] = "DateAndTime",
    ["Second"] = "DateAndTime", ["TimeOfDay"] = "DateAndTime", ["Timer"] = "DateAndTime", ["TimeSerial"] = "DateAndTime",
    ["TimeString"] = "DateAndTime", ["TimeValue"] = "DateAndTime", ["Today"] = "DateAndTime", ["Weekday"] = "DateAndTime",
    ["WeekdayName"] = "DateAndTime", ["Year"] = "DateAndTime",
    // FileSystem
    ["ChDir"] = "FileSystem", ["ChDrive"] = "FileSystem", ["CurDir"] = "FileSystem", ["Dir"] = "FileSystem", ["EOF"] = "FileSystem",
    ["FileAttr"] = "FileSystem", ["FileClose"] = "FileSystem", ["FileCopy"] = "FileSystem", ["FileDateTime"] = "FileSystem",
    ["FileGet"] = "FileSystem", ["FileLen"] = "FileSystem", ["FileOpen"] = "FileSystem", ["FilePut"] = "FileSystem",
    ["FreeFile"] = "FileSystem", ["GetAttr"] = "FileSystem", ["Input"] = "FileSystem", ["InputString"] = "FileSystem",
    ["Kill"] = "FileSystem", ["LineInput"] = "FileSystem", ["Loc"] = "FileSystem", ["LOF"] = "FileSystem", ["MkDir"] = "FileSystem",
    ["Print"] = "FileSystem", ["PrintLine"] = "FileSystem", ["Rename"] = "FileSystem", ["Reset"] = "FileSystem", ["RmDir"] = "FileSystem",
    ["Seek"] = "FileSystem", ["SetAttr"] = "FileSystem", ["Write"] = "FileSystem", ["WriteLine"] = "FileSystem",
    // VBMath, Financial
    ["Randomize"] = "VBMath", ["Rnd"] = "VBMath",
    ["DDB"] = "Financial", ["FV"] = "Financial", ["IPmt"] = "Financial", ["IRR"] = "Financial", ["MIRR"] = "Financial", ["NPer"] = "Financial",
    ["NPV"] = "Financial", ["Pmt"] = "Financial", ["PPmt"] = "Financial", ["PV"] = "Financial", ["Rate"] = "Financial", ["SLN"] = "Financial",
    ["SYD"] = "Financial",
  };

  private static readonly Dictionary<string, string> Characters = new(StringComparer.OrdinalIgnoreCase) {
    ["vbCrLf"] = "\r\n", ["vbNewLine"] = "\r\n", ["vbCr"] = "\r", ["vbLf"] = "\n", ["vbTab"] = "\t", ["vbBack"] = "\b",
    ["vbFormFeed"] = "\f", ["vbVerticalTab"] = "\v", ["vbNullChar"] = "\0",
  };

  private static readonly Dictionary<string, string> ControlCharacters = new(StringComparer.OrdinalIgnoreCase) {
    ["CrLf"] = "\r\n", ["NewLine"] = "\r\n", ["Cr"] = "\r", ["Lf"] = "\n", ["Tab"] = "\t", ["Back"] = "\b", ["FormFeed"] = "\f",
    ["VerticalTab"] = "\v", ["NullChar"] = "\0", ["Quote"] = "\"",
  };

  private static readonly Dictionary<string, string> Results = new(StringComparer.OrdinalIgnoreCase) {
    ["vbOK"] = "OK", ["vbCancel"] = "Cancel", ["vbAbort"] = "Abort", ["vbRetry"] = "Retry", ["vbIgnore"] = "Ignore", ["vbYes"] = "Yes", ["vbNo"] = "No",
  };

  private static readonly Dictionary<string, string> Buttons = new(StringComparer.OrdinalIgnoreCase) {
    ["OkOnly"] = "OK", ["OkCancel"] = "OKCancel", ["AbortRetryIgnore"] = "AbortRetryIgnore", ["YesNoCancel"] = "YesNoCancel",
    ["YesNo"] = "YesNo", ["RetryCancel"] = "RetryCancel",
  };

  private static readonly Dictionary<string, string> Icons = new(StringComparer.OrdinalIgnoreCase) {
    ["Critical"] = "Error", ["Question"] = "Question", ["Exclamation"] = "Warning", ["Information"] = "Information",
  };

  /// <summary>Whether <paramref name="name"/> is a member of a runtime module VB code may call unqualified.</summary>
  internal static bool IsRuntimeMember(string name) => ModuleOf.ContainsKey(name) || Characters.ContainsKey(name) || Results.ContainsKey(name)
    || name.StartsWith("vb", StringComparison.OrdinalIgnoreCase) && name.Length > 2 && char.IsUpper(name[2]);

  /// <summary>The runtime module a member belongs to (<c>Strings</c> for <c>Mid</c>).</summary>
  internal static string? Module(string name) => ModuleOf.GetValueOrDefault(name);

  /// <summary>A runtime constant or parameterless member used without arguments: <c>vbCrLf</c>, <c>Now</c>, <c>MsgBoxResult.Yes</c>.</summary>
  internal static VbRuntimeMapping? Constant(string name) {
    if (Characters.TryGetValue(name, out var text))
      return new(new(CSharpWriter.String(text)), []);
    if (name.Equals("vbNullString", StringComparison.OrdinalIgnoreCase))
      return new(new("null"), []);
    if (Results.TryGetValue(name, out var result))
      return Dialog(result);
    switch (name.ToUpperInvariant()) {
      case "NOW":
        return new(new("DateTime.Now"), ["System"]);
      case "TODAY":
        return new(new("DateTime.Today"), ["System"]);
      case "TIMEOFDAY":
        return new(new("DateTime.Now.TimeOfDay"), ["System"], "TimeOfDay is now a TimeSpan.");
      // Methods of the runtime that Visual Basic calls without parentheses.
      case "ERR" or "ERL":
        return new(new("Information." + Canonical(name) + "()"), [VisualBasic]);
    }
    if (ModuleOf.TryGetValue(name, out var module))
      return new(new(module + "." + Canonical(name)), [VisualBasic]);
    if (name.StartsWith("vb", StringComparison.OrdinalIgnoreCase))
      return new(new("Constants." + name), [VisualBasic]);
    return null;
  }

  private static VbRuntimeMapping Dialog(string result) => new(new("DialogResult." + result), ["System.Windows.Forms"]);

  /// <summary><c>ControlChars.CrLf</c> and the other <c>ControlChars</c> fields.</summary>
  internal static VbRuntimeMapping? ControlChar(string name)
    => ControlCharacters.TryGetValue(name, out var text) ? new(new(text.Length == 1 && name != "NewLine" && name != "CrLf" ? CSharpWriter.Char(text[0]) : CSharpWriter.String(text)), []) : null;

  private static readonly string[] DialogResults = ["OK", "Cancel", "Abort", "Retry", "Ignore", "Yes", "No"];

  /// <summary><c>MsgBoxResult.Yes</c> as <c>DialogResult.Yes</c>.</summary>
  internal static VbRuntimeMapping? MsgBoxResult(string name)
    => DialogResults.FirstOrDefault(r => r.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } result ? Dialog(result) : null;

  private static string Canonical(string name) => ModuleOf.Keys.First(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));

  /// <summary>A runtime function called with arguments; null when it is not one.</summary>
  internal static VbRuntimeMapping? Call(string name, IReadOnlyList<CsExpr> args) {
    var upper = name.ToUpperInvariant();
    switch (upper) {
      case "CHRW" when args.Count == 1 && args[0].Text.All(char.IsAsciiDigit):
        return new(new("(char)" + args[0].Text, CsExpr.Unary), []);
      // A negative code is a character too, and one above 65535 an ArgumentException.
      case "CHRW" when args.Count == 1:
        return new(new("Strings.ChrW(" + args[0].Text + ")"), [VisualBasic]);
      case "CHR" when args.Count == 1 && int.TryParse(args[0].Text, out var code) && code is >= 0 and < 128:
        return new(new(CSharpWriter.Char((char)code)), []);
      case "ASCW" when args.Count == 1:
        return new(new("Strings.AscW(" + args[0].Text + ")"), [VisualBasic]);
      case "LEN" when args.Count == 1:
        return new(new("Strings.Len(" + args[0].Text + ")"), [VisualBasic]);
      case "ISNOTHING" when args.Count == 1:
        return new(new(args[0].At(CsExpr.Relational) + " is null", CsExpr.Relational), []);
      case "ISDBNULL" when args.Count == 1:
        return new(new("Convert.IsDBNull(" + args[0].Text + ")"), ["System"]);
      case "UBOUND" when args.Count is 1 or 2:
        return new(new(args[0].AsPrimary + ".GetUpperBound(" + (args.Count == 1 ? "0" : Minus1(args[1])) + ")"), []);
      case "LBOUND" when args.Count is 1 or 2:
        return new(new(args[0].AsPrimary + ".GetLowerBound(" + (args.Count == 1 ? "0" : Minus1(args[1])) + ")"), []);
      case "IIF" when args.Count == 3:
        return new(new(args[0].At(CsExpr.Coalesce) + " ? " + args[1].At(CsExpr.Conditional) + " : " + args[2].At(CsExpr.Conditional), CsExpr.Conditional), [],
          "IIf evaluated both values; the conditional operator evaluates only the one it returns.");
      case "ENVIRON" when args.Count == 1:
        return new(new("Environment.GetEnvironmentVariable(" + args[0].Text + ")"), ["System"]);
      case "YEAR" or "MONTH" or "DAY" or "HOUR" or "MINUTE" or "SECOND" when args.Count == 1:
        return new(new(args[0].AsPrimary + "." + upper[0] + upper[1..].ToLowerInvariant()), []);
      case "KILL" when args.Count == 1:
        return new(new("File.Delete(" + args[0].Text + ")"), ["System.IO"]);
      case "MKDIR" when args.Count == 1:
        return new(new("Directory.CreateDirectory(" + args[0].Text + ")"), ["System.IO"]);
      case "RMDIR" when args.Count == 1:
        return new(new("Directory.Delete(" + args[0].Text + ")"), ["System.IO"]);
      case "CURDIR" when args.Count == 0:
        return new(new("Directory.GetCurrentDirectory()"), ["System.IO"]);
      case "CHDIR" when args.Count == 1:
        return new(new("Directory.SetCurrentDirectory(" + args[0].Text + ")"), ["System.IO"]);
      case "FILECOPY" when args.Count == 2:
        return new(new("File.Copy(" + args[0].Text + ", " + args[1].Text + ", true)"), ["System.IO"]);
      case "FILELEN" when args.Count == 1:
        return new(new("new FileInfo(" + args[0].Text + ").Length"), ["System.IO"]);
      case "MSGBOX":
        return MsgBox(args);
      case "CALLBYNAME":
        return new(new("Interaction.CallByName(" + string.Join(", ", args.Select(a => a.Text)) + ")"), [VisualBasic],
          "CallByName finds the member by its name at run time through reflection, which trimming and NativeAOT do not keep. Call the member directly.",
          NeedsAttention: true);
      case "CREATEOBJECT" or "GETOBJECT":
        return new(new("Interaction." + Canonical(name) + "(" + string.Join(", ", args.Select(a => a.Text)) + ")"), [VisualBasic],
          $"{Canonical(name)} makes a COM object that is called late-bound through IDispatch; NativeAOT has no built-in COM interop. "
          + ComReplacement(args.Count > 0 ? args[0].Text : ""), NeedsAttention: true);
      case "INPUTBOX" or "APPACTIVATE" or "SHELL" or "GETSETTING" or "SAVESETTING" or "DELETESETTING" or "GETALLSETTINGS":
        return new(new("Interaction." + Canonical(name) + "(" + string.Join(", ", args.Select(a => a.Text)) + ")"), [VisualBasic],
          $"{Canonical(name)} relies on Windows or on late binding. Replace it with a toolkit or BCL call.", NeedsAttention: true);
    }
    if (ModuleOf.TryGetValue(name, out var module))
      return new(new(module + "." + Canonical(name) + "(" + string.Join(", ", args.Select(a => a.Text)) + ")"), [VisualBasic]);
    return null;
  }

  /// <summary>What replaces the COM object a ProgID names, for the ProgIDs Visual Basic projects use most.</summary>
  internal static string ComReplacement(string progId) {
    var id = progId.Trim('"').ToUpperInvariant();
    return id switch {
      "WSCRIPT.SHELL" => "For WScript.Shell use Process.Start, Environment and Microsoft.Win32.Registry.",
      "SCRIPTING.FILESYSTEMOBJECT" => "For Scripting.FileSystemObject use System.IO: File, Directory, Path and DriveInfo.",
      "MSXML2.XMLHTTP" or "MICROSOFT.XMLHTTP" or "MSXML2.SERVERXMLHTTP" or "WINHTTP.WINHTTPREQUEST.5.1" => "For an HTTP request use HttpClient.",
      "MSXML2.DOMDOCUMENT" or "MICROSOFT.XMLDOM" => "For an XML document use XDocument or XmlDocument.",
      "EXCEL.APPLICATION" or "WORD.APPLICATION" or "OUTLOOK.APPLICATION" or "ACCESS.APPLICATION" or "POWERPOINT.APPLICATION"
        => "Office automation has no NativeAOT path: write the document with a file-format library, or keep this part in a separate process.",
      _ when id.StartsWith("ADODB.", StringComparison.Ordinal) || id.StartsWith("ADOX.", StringComparison.Ordinal) => "For ADO use ADO.NET (System.Data) and the database's provider.",
      _ => "Replace it with a typed BCL or toolkit API, or a typed COM interop that the application keeps off NativeAOT.",
    };
  }

  private static string Minus1(CsExpr dimension)
    => int.TryParse(dimension.Text, out var value) ? (value - 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : dimension.At(CsExpr.Additive) + " - 1";

  /// <summary><c>MsgBox(prompt[, style[, title]])</c> as <c>MessageBox.Show(text[, caption[, buttons[, icon]]])</c>.</summary>
  private static VbRuntimeMapping MsgBox(IReadOnlyList<CsExpr> args) {
    if (args.Count == 0)
      return new(new("MessageBox.Show(\"\")"), ["System.Windows.Forms"]);
    var text = args[0].Text;
    var title = args.Count > 2 && args[2].Text.Length > 0 ? args[2].Text : null;
    if (args.Count < 2 || args[1].Text.Length == 0)
      return new(new(title is null ? $"MessageBox.Show({text})" : $"MessageBox.Show({text}, {title})"), ["System.Windows.Forms"]);
    string? buttons = null, icon = null;
    var numeric = false;
    // A sum whose types are still open is written as __Vb.Add(a, b).
    var style = args[1].Text.StartsWith("__Vb.Add(", StringComparison.Ordinal) ? args[1].Text[9..^1] : args[1].Text;
    foreach (var part in style.Split(['|', '+', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) {
      // A number (MsgBox("x", 4 + 32), &H40) is the MsgBoxStyle flags themselves: buttons in the low bits, then the icon.
      if (StyleNumber(part) is { } flags) {
        numeric = true;
        if ((flags & ~0x77) != 0 || (flags & 7) > 5)
          return UnmappedMsgBox(args, numeric);
        if ((flags & 7) != 0)
          buttons = StyleButtons[flags & 7];
        if ((flags & 0x70) != 0)
          icon = StyleIcons[(flags & 0x70) >> 4];
        continue;
      }
      var member = part.Split('.')[^1];
      if (member.StartsWith("vb", StringComparison.OrdinalIgnoreCase))
        member = member[2..];
      if (Buttons.TryGetValue(member, out var b))
        buttons = b;
      else if (Icons.TryGetValue(member, out var i))
        icon = i;
      else if (member is not ("DefaultButton1" or "ApplicationModal"))
        return UnmappedMsgBox(args, numeric || args[1].Text.Any(char.IsDigit));
    }
    var call = $"MessageBox.Show({text}, {title ?? "\"\""}" + (buttons is null && icon is null ? ")"
      : $", MessageBoxButtons.{buttons ?? "OK"}" + (icon is null ? ")" : $", MessageBoxIcon.{icon})"));
    return new(new(call), ["System.Windows.Forms"]);
  }

  /// <summary><c>MsgBoxStyle</c>'s button values 0 to 5 (<c>OkOnly</c> … <c>RetryCancel</c>) as <c>MessageBoxButtons</c>.</summary>
  private static readonly string[] StyleButtons = ["OK", "OKCancel", "AbortRetryIgnore", "YesNoCancel", "YesNo", "RetryCancel"];

  /// <summary><c>MsgBoxStyle</c>'s icon values 16, 32, 48, 64 (<c>Critical</c> … <c>Information</c>) by value / 16, as <c>MessageBoxIcon</c>.</summary>
  private static readonly string?[] StyleIcons = [null, "Error", "Question", "Warning", "Information", null, null, null];

  /// <summary>The value of a converted integer literal (<c>64</c>, <c>0x40</c>); null for anything else.</summary>
  private static int? StyleNumber(string text) {
    var styles = System.Globalization.NumberStyles.None;
    if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) {
      text = text[2..];
      styles = System.Globalization.NumberStyles.AllowHexSpecifier;
    }
    return int.TryParse(text.TrimEnd('u', 'U', 'l', 'L'), styles, System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : null;
  }

  /// <summary>
  /// The Visual Basic call kept for a style <c>MessageBox</c> lacks (a default button, system modality, help);
  /// a style given as a number is cast, as Visual Basic converted it.
  /// </summary>
  private static VbRuntimeMapping UnmappedMsgBox(IReadOnlyList<CsExpr> args, bool numeric) {
    var texts = args.Select(a => a.Text).ToList();
    if (numeric)
      texts[1] = "(MsgBoxStyle)(" + texts[1] + ")";
    return new(new($"Interaction.MsgBox({string.Join(", ", texts)})"), [VisualBasic],
      "MsgBox with this style has no MessageBox counterpart. Choose the buttons and icon.", NeedsAttention: true);
  }

  // ---- My --------------------------------------------------------------------------------------------------

  /// <summary>
  /// <c>My.Computer…</c>, <c>My.Application…</c> and <c>My.User…</c> as BCL or WinForms code. <paramref name="path"/>
  /// holds the member names after <c>My</c>; <paramref name="args"/> the arguments of a final call, or null.
  /// Returns the mapping and how many segments of the path it consumed.
  /// </summary>
  internal static (VbRuntimeMapping Mapping, int Consumed)? My(IReadOnlyList<string> path, IReadOnlyList<CsExpr>? args) {
    string Key(int count) => string.Join('.', path.Take(count)).ToUpperInvariant();
    var all = string.Join(", ", args?.Select(a => a.Text) ?? []);
    for (var count = path.Count; count > 0; --count) {
      var key = Key(count);
      var call = count == path.Count && args is not null;
      VbRuntimeMapping? mapping = key switch {
        "COMPUTER.FILESYSTEM.READALLTEXT" when call => new(new($"File.ReadAllText({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.READALLBYTES" when call => new(new($"File.ReadAllBytes({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.WRITEALLBYTES" when call && args!.Count == 3 && args[2].Text == "false" => new(new($"File.WriteAllBytes({args[0]}, {args[1]})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.WRITEALLTEXT" when call && args!.Count >= 3 => new(new(args[2].Text switch {
          "false" => $"File.WriteAllText({args[0]}, {args[1]}{(args.Count > 3 ? ", " + args[3] : "")})",
          "true" => $"File.AppendAllText({args[0]}, {args[1]}{(args.Count > 3 ? ", " + args[3] : "")})",
          _ => $"({args[2]} ? (Action)(() => File.AppendAllText({args[0]}, {args[1]})) : () => File.WriteAllText({args[0]}, {args[1]}))()",
        }), ["System.IO"]),
        "COMPUTER.FILESYSTEM.FILEEXISTS" when call => new(new($"File.Exists({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.DIRECTORYEXISTS" when call => new(new($"Directory.Exists({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.CREATEDIRECTORY" when call => new(new($"Directory.CreateDirectory({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.DELETEFILE" when call && args!.Count == 1 => new(new($"File.Delete({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.DELETEDIRECTORY" when call && args!.Count >= 1 => new(new($"Directory.Delete({args[0]}, true)"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.COPYFILE" when call && args!.Count is 2 or 3 => new(new($"File.Copy({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.MOVEFILE" when call && args!.Count is 2 or 3 => new(new($"File.Move({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.RENAMEFILE" when call && args!.Count == 2 => new(new($"File.Move({args[0]}, Path.Combine(Path.GetDirectoryName({args[0]})!, {args[1]}))"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.GETFILES" when call && args!.Count == 1 => new(new($"Directory.GetFiles({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.GETDIRECTORIES" when call && args!.Count == 1 => new(new($"Directory.GetDirectories({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.GETFILEINFO" when call => new(new($"new FileInfo({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.GETDIRECTORYINFO" when call => new(new($"new DirectoryInfo({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.GETTEMPFILENAME" when call => new(new("Path.GetTempFileName()"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.COMBINEPATH" when call => new(new($"Path.Combine({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.GETNAME" when call => new(new($"Path.GetFileName({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.GETPARENTPATH" when call => new(new($"Path.GetDirectoryName({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.OPENTEXTFILEREADER" when call => new(new($"new StreamReader({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.OPENTEXTFILEWRITER" when call => new(new($"new StreamWriter({all})"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.CURRENTDIRECTORY" when !call => new(new("Directory.GetCurrentDirectory()"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.SPECIALDIRECTORIES.TEMP" => new(new("Path.GetTempPath()"), ["System.IO"]),
        "COMPUTER.FILESYSTEM.SPECIALDIRECTORIES.MYDOCUMENTS" => Folder("MyDocuments"),
        "COMPUTER.FILESYSTEM.SPECIALDIRECTORIES.MYMUSIC" => Folder("MyMusic"),
        "COMPUTER.FILESYSTEM.SPECIALDIRECTORIES.MYPICTURES" => Folder("MyPictures"),
        "COMPUTER.FILESYSTEM.SPECIALDIRECTORIES.DESKTOP" => Folder("Desktop"),
        "COMPUTER.FILESYSTEM.SPECIALDIRECTORIES.PROGRAMFILES" => Folder("ProgramFiles"),
        "COMPUTER.FILESYSTEM.SPECIALDIRECTORIES.PROGRAMS" => Folder("Programs"),
        "COMPUTER.FILESYSTEM.SPECIALDIRECTORIES.CURRENTUSERAPPLICATIONDATA" => Folder("ApplicationData"),
        "COMPUTER.FILESYSTEM.SPECIALDIRECTORIES.ALLUSERSAPPLICATIONDATA" => Folder("CommonApplicationData"),
        "COMPUTER.CLIPBOARD" => new(new("Clipboard"), ["System.Windows.Forms"]),
        "COMPUTER.KEYBOARD.SHIFTKEYDOWN" => Modifier("Shift"),
        "COMPUTER.KEYBOARD.CTRLKEYDOWN" => Modifier("Control"),
        "COMPUTER.KEYBOARD.ALTKEYDOWN" => Modifier("Alt"),
        "COMPUTER.KEYBOARD.CAPSLOCK" => new(new("Control.IsKeyLocked(Keys.CapsLock)"), ["System.Windows.Forms"]),
        "COMPUTER.KEYBOARD.NUMLOCK" => new(new("Control.IsKeyLocked(Keys.NumLock)"), ["System.Windows.Forms"]),
        "COMPUTER.KEYBOARD.SCROLLLOCK" => new(new("Control.IsKeyLocked(Keys.Scroll)"), ["System.Windows.Forms"]),
        "COMPUTER.MOUSE.BUTTONSSWAPPED" => new(new("SystemInformation.MouseButtonsSwapped"), ["System.Windows.Forms"]),
        "COMPUTER.MOUSE.WHEELEXISTS" => new(new("SystemInformation.MouseWheelPresent"), ["System.Windows.Forms"]),
        "COMPUTER.SCREEN" => new(new("Screen.PrimaryScreen"), ["System.Windows.Forms"]),
        "COMPUTER.NAME" => new(new("Environment.MachineName"), ["System"]),
        "COMPUTER.INFO.OSFULLNAME" => new(new("RuntimeInformation.OSDescription"), ["System.Runtime.InteropServices"]),
        "COMPUTER.INFO.OSVERSION" => new(new("Environment.OSVersion.Version.ToString()"), ["System"]),
        "COMPUTER.INFO.OSPLATFORM" => new(new("Environment.OSVersion.Platform.ToString()"), ["System"]),
        "COMPUTER.CLOCK.LOCALTIME" => new(new("DateTime.Now"), ["System"]),
        "COMPUTER.CLOCK.GMTTIME" => new(new("DateTime.UtcNow"), ["System"]),
        "COMPUTER.CLOCK.TICKCOUNT" => new(new("Environment.TickCount"), ["System"]),
        "COMPUTER.NETWORK.ISAVAILABLE" => new(new("NetworkInterface.GetIsNetworkAvailable()"), ["System.Net.NetworkInformation"]),
        "COMPUTER.REGISTRY" => new(new("Microsoft.Win32.Registry"), [], "The registry exists on Windows only.", NeedsAttention: true),
        "APPLICATION.DOEVENTS" when call => new(new("Application.DoEvents()"), ["System.Windows.Forms"]),
        "APPLICATION.OPENFORMS" => new(new("Application.OpenForms"), ["System.Windows.Forms"]),
        "APPLICATION.COMMANDLINEARGS" => new(new("Environment.GetCommandLineArgs()[1..]"), ["System"]),
        "APPLICATION.CULTURE" => new(new("CultureInfo.CurrentCulture"), ["System.Globalization"]),
        "APPLICATION.UICULTURE" => new(new("CultureInfo.CurrentUICulture"), ["System.Globalization"]),
        "APPLICATION.CHANGECULTURE" when call => new(new($"CultureInfo.CurrentCulture = new CultureInfo({all})", CsExpr.Lambda), ["System.Globalization"]),
        "APPLICATION.CHANGEUICULTURE" when call => new(new($"CultureInfo.CurrentUICulture = new CultureInfo({all})", CsExpr.Lambda), ["System.Globalization"]),
        "APPLICATION.INFO.PRODUCTNAME" or "APPLICATION.INFO.TITLE" or "APPLICATION.INFO.ASSEMBLYNAME" => new(new("Application.ProductName"), ["System.Windows.Forms"]),
        "APPLICATION.INFO.COMPANYNAME" => new(new("Application.CompanyName"), ["System.Windows.Forms"]),
        "APPLICATION.INFO.VERSION" => new(new("Assembly.GetExecutingAssembly().GetName().Version"), ["System.Reflection"]),
        "APPLICATION.INFO.DIRECTORYPATH" => new(new("AppContext.BaseDirectory"), ["System"]),
        "APPLICATION.SHUTDOWN" => new(new("Application.ApplicationExit"), ["System.Windows.Forms"]),
        "APPLICATION.ISNETWORKDEPLOYED" => new(new("false"), [], "ClickOnce deployment does not exist on .NET; this is always false."),
        "USER.NAME" => new(new("Environment.UserName"), ["System"], "My.User.Name included the domain; Environment.UserName does not."),
        _ => null,
      };
      if (mapping is not null)
        return (mapping, count);
    }
    return null;

    static VbRuntimeMapping Folder(string folder) => new(new($"Environment.GetFolderPath(Environment.SpecialFolder.{folder})"), ["System"]);
    static VbRuntimeMapping Modifier(string key)
      => new(new($"(Control.ModifierKeys & Keys.{key}) == Keys.{key}", CsExpr.Equality), ["System.Windows.Forms"]);
  }
}

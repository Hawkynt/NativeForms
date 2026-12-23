// .NET Framework's System.Drawing.dll defines types the toolkit also defines (System.Drawing.Point and
// friends come from the same assembly, so it cannot be dropped). These aliases make every file that
// imports both namespaces mean the toolkit's own type, as it does on every other framework.
global using ContentAlignment = Hawkynt.NativeForms.Drawing.ContentAlignment;
global using Font = Hawkynt.NativeForms.Drawing.Font;
global using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;

#if NETFRAMEWORK
// .NET Framework's System.Drawing.dll defines GDI+'s own types beside Point and Color. As in
// build/NetFrameworkAliases.cs these make every file mean the toolkit's type, as on every other framework.
global using Brush = Hawkynt.NativeForms.WinForms.Drawing.Brush;
global using Brushes = Hawkynt.NativeForms.WinForms.Drawing.Brushes;
global using FontFamily = Hawkynt.NativeForms.WinForms.Drawing.FontFamily;
global using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
global using Pen = Hawkynt.NativeForms.WinForms.Drawing.Pen;
global using Pens = Hawkynt.NativeForms.WinForms.Drawing.Pens;
global using SolidBrush = Hawkynt.NativeForms.WinForms.Drawing.SolidBrush;
global using StringAlignment = Hawkynt.NativeForms.WinForms.Drawing.StringAlignment;
global using StringFormat = Hawkynt.NativeForms.WinForms.Drawing.StringFormat;
global using StringFormatFlags = Hawkynt.NativeForms.WinForms.Drawing.StringFormatFlags;
#endif

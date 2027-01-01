// Both the toolkit and the GDI+ painting define these, and so does .NET Framework's System.Drawing.dll beside
// Point and Color: in this package a brush, a pen and a surface are the GDI+ painting's, a font is the toolkit's.
global using Brush = Hawkynt.NativeForms.WinForms.Drawing.Brush;
global using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
global using Pen = Hawkynt.NativeForms.WinForms.Drawing.Pen;
global using SolidBrush = Hawkynt.NativeForms.WinForms.Drawing.SolidBrush;
global using StringAlignment = Hawkynt.NativeForms.WinForms.Drawing.StringAlignment;
global using StringFormat = Hawkynt.NativeForms.WinForms.Drawing.StringFormat;
#if !NETFRAMEWORK
// build/NetFrameworkAliases.cs has them there.
global using Font = Hawkynt.NativeForms.Drawing.Font;
global using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;
#endif

#if NETFRAMEWORK
// .NET Framework's System.Drawing.dll defines GDI+'s own types beside Point and Color. As in
// build/NetFrameworkAliases.cs these make every file mean this package's type, as on every other framework.
global using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
global using GraphicsUnit = Hawkynt.NativeForms.WinForms.Drawing.GraphicsUnit;
global using Region = Hawkynt.NativeForms.WinForms.Drawing.Region;
#endif

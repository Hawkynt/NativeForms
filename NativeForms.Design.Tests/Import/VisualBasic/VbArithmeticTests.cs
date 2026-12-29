namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Integer arithmetic and conversions, checked and under <c>RemoveIntegerChecks</c>. Every expected text is what the same
/// Visual Basic printed when compiled by <c>vbc</c> with that setting and run on the Visual Basic runtime (invariant culture).
/// </summary>
[TestFixture]
internal sealed class VbArithmeticTests {
  private const string Operators = """
    Module M
      Enum TinyE As Byte
        A = 7
        Z = 255
      End Enum
      Enum E
        A = 1
      End Enum
      Class C
        Public Property P As Byte = 250
        Public F As Short = 32000
      End Class
      Dim Log As String = ""
      Sub T(name As String, f As Func(Of Object))
        Dim r As String
        Try
          Dim o = f()
          r = o.GetType().Name & " " & Convert.ToString(o, Globalization.CultureInfo.InvariantCulture)
        Catch ex As Exception
          r = ex.GetType().Name
        End Try
        Log &= name & ": " & r & vbLf
      End Sub
      Function Hash(s As String) As Integer
        Dim h As Integer = 17
        For Each c In s
          h = h * 31 + AscW(c)
        Next
        Return h
      End Function
      Function Run() As String
        Dim i As Integer = Integer.MaxValue, mi = Integer.MinValue, b As Byte = 200, b2 As Byte = 100, s As Short = 32000, sb As SByte = 100, us As UShort = 65000
        Dim ui As UInteger = 4000000000UI, l As Long = Long.MaxValue, ul As ULong = ULong.MaxValue, d As Double = 1E+20, dm As Decimal = 1E+20D, sg As Single = 1E+20F, neg As Integer = -1, two As Integer = 2, nine As Integer = 9, t1 As Boolean = True
        T("int+", Function() i + 1)
        T("int-", Function() mi - 1)
        T("int*", Function() i * 2)
        T("int neg", Function() -mi)
        T("int\", Function() mi \ neg)
        T("intmod", Function() mi Mod neg)
        T("long+", Function() l + 1)
        T("long*", Function() l * 2)
        T("uint+", Function() ui + ui)
        T("uint-", Function() ui - (ui + 1UI))
        T("uint+int", Function() ui + i)
        T("ulong+", Function() ul + 1UL)
        T("ulong+int", Function() ul + two)
        T("byte+", Function() b + b2)
        T("byte-", Function() b2 - b)
        T("byte*", Function() b * b2)
        T("byte+lit", Function() b + 100)
        T("(b+b)\2", Function() (b + b2) \ 2)
        T("b>255", Function() b + b2 > 255)
        T("short+", Function() s + s)
        T("short+byte", Function() s + b)
        T("byte+ushort", Function() b + us)
        T("ushort+short", Function() us + s)
        T("sbyte+byte", Function() sb + b)
        T("sbyte*", Function() sb * sb)
        T("ushort*", Function() us * us)
        T("-byte", Function() -b)
        T("-short", Function() -s)
        T("-ushort", Function() -us)
        T("-uint", Function() -ui)
        T("not byte", Function() Not b)
        T("not ushort", Function() Not us)
        T("not short", Function() Not s)
        T("not uint", Function() Not ui)
        T("not tinye", Function() Not TinyE.A)
        T("b<<1", Function() b << 1)
        T("b<<9", Function() b << 9)
        T("b<<nine", Function() b << nine)
        T("b>>9", Function() b >> nine)
        T("s<<1", Function() s << 1)
        T("s<<17", Function() s << 17)
        T("us<<4", Function() us << 4)
        T("i<<4", Function() i << 4)
        T("i<<33", Function() i << 33)
        T("CInt long", Function() CInt(l))
        T("CInt dbl", Function() CInt(d))
        T("CInt dbl ok", Function() CInt(2.5))
        T("CInt dec", Function() CInt(dm))
        T("CInt sng", Function() CInt(sg))
        T("CLng dbl", Function() CLng(d))
        T("CByte dbl", Function() CByte(sg))
        T("CByte dbl300", Function() CByte(two * 150.4))
        T("CShort dbl", Function() CShort(two * 20000.0))
        T("CSByte dbl", Function() CSByte(two * 100.0))
        T("CUInt dbl", Function() CUInt(-1.0 * two))
        T("CULng dbl", Function() CULng(-1.0 * two))
        T("CUShort dbl", Function() CUShort(-1.0 * two))
        T("CLng dec", Function() CLng(dm))
        T("CByte dec", Function() CByte(two * 150D))
        T("CInt uint", Function() CInt(ui))
        T("CUInt int", Function() CUInt(neg))
        T("CByte int", Function() CByte(i))
        T("CByte neg", Function() CByte(neg))
        T("CShort int", Function() CShort(i))
        T("CSByte byte", Function() CSByte(b))
        T("CULng neg", Function() CULng(neg))
        T("CByte bool", Function() CByte(t1))
        T("CUShort bool", Function() CUShort(t1))
        T("CUInt bool", Function() CUInt(t1))
        T("CULng bool", Function() CULng(t1))
        T("CSByte bool", Function() CSByte(t1))
        T("CInt str", Function() CInt("3000000000"))
        T("CByte obj", Function() CByte(CObj(300)))
        T("CByte objbool", Function() CByte(CObj(True)))
        T("Fix", Function() CInt(Fix(d)))
        T("Int", Function() CInt(Int(d)))
        T("enum long", Function() CType(l, E))
        T("enum tiny", Function() CType(i, TinyE))
        T("enum+", Function() TinyE.Z + 1)
        T("tiny->int", Function() CInt(TinyE.Z))
        T("hash", Function() Hash("overflowing hash"))
        T("impl byte", Function()
            Dim x As Byte = b
            x = x + b2
            Return x
          End Function)
        T("byte +=", Function()
            Dim x As Byte = b
            x += b2
            Return x
          End Function)
        T("byte += 1", Function()
            Dim x As Byte = 255
            x += 1
            Return x
          End Function)
        T("byte <<=", Function()
            Dim x As Byte = b
            x <<= 1
            Return x
          End Function)
        T("byte <<= nine", Function()
            Dim x As Byte = b
            x <<= nine
            Return x
          End Function)
        T("byte = b<<1", Function()
            Dim x As Byte = b << 1
            Return x
          End Function)
        T("byte = not", Function()
            Dim x As Byte = Not b
            Return x
          End Function)
        T("byte or not", Function()
            Dim x As Byte = b Or Not b2
            Return x
          End Function)
        T("byte xor", Function()
            Dim x As Byte = b Xor b2
            Return x
          End Function)
        T("byte xor lit", Function()
            Dim x As Byte = b
            x = x And Not 8
            Return x
          End Function)
        T("int from bytes", Function()
            Dim x As Integer = b + b2
            Return x
          End Function)
        T("int from shl", Function()
            Dim x As Integer = b << 8 Or b2
            Return x
          End Function)
        T("prop +=", Function()
            Dim x As New C
            x.P += 10
            Return x.P
          End Function)
        T("fld *=", Function()
            Dim x As New C
            x.F *= 2
            Return x.F
          End Function)
        T("int -= dbl", Function()
            Dim x = i
            x += 1.5
            Return x
          End Function)
        T("int /=", Function()
            Dim x = 7
            x /= 2
            Return x
          End Function)
        T("for int", Function()
            Dim c = 0
            For k As Integer = Integer.MaxValue - 1 To Integer.MaxValue
            c += 1
            If c > 5 Then Exit For
            Next
            Return c
          End Function)
        T("for byte", Function()
            Dim c = 0
            For k As Byte = 254 To 255
            c += 1
            If c > 5 Then Exit For
            Next
            Return c
          End Function)
        T("for byte step", Function()
            Dim c = 0
            For k As Byte = 0 To 250 Step 100
            c += 1
            If c > 5 Then Exit For
            Next
            Return c
          End Function)
        T("nullable", Function()
            Dim x As Integer? = i
            Return x + 1
          End Function)
        T("nullable byte", Function()
            Dim x As Byte? = b
            Return x + b2
          End Function)
        T("nullable conv", Function()
            Dim x As Long? = l
            Dim y As Integer? = x
            Return y
          End Function)
        T("array", Function()
            Dim x(i) As Byte
            Return x.Length
          End Function)
        T("intptr", Function() CType(New IntPtr(l), Integer))
        T("intptr conv", Function() CType(l, IntPtr).ToInt64())
        T("uintptr conv", Function() CType(ul, UIntPtr).ToUInt64())
        T("&=^", Function() 2 ^ 40)
        T("int=^", Function()
            Dim x As Integer = two ^ 40
            Return x
          End Function)
        T("date", Function() CInt(DateDiff(DateInterval.Second, New Date(1900,1,1), New Date(2100,1,1)) And &HFFFFFFFFL))
        T("select", Function() If(b + b2 = 44, "wrapped", "no"))
        T("char", Function() ChrW(AscW("a"c) + 1))
        T("asc", Function() Asc("a"c) * i)
        T("sbyte\", Function() CSByte(-128) \ CSByte(neg))
        T("short\", Function() CShort(-32768) \ CShort(neg))
        T("shortmod", Function() (s Mod CShort(7)))
        T("byte\", Function() b \ b2)
        T("byte and", Function() b And b2)
        T("short and byte", Function() s And b)
        T("byte or lit", Function() b Or 256)
        T("lam", Function()
            Dim f As Func(Of Integer, Integer) = Function(q) q * 2
            Return f(i)
          End Function)
        Return Log
      End Function
    End Module
    """;

  /// <summary>What each expression gives with checks, and after the bar without where that differs.</summary>
  private const string OperatorResults = """
    int+: OverflowException | Int32 -2147483648
    int-: OverflowException | Int32 2147483647
    int*: OverflowException | Int32 -2
    int neg: OverflowException | Int32 -2147483648
    int\: OverflowException
    intmod: OverflowException
    long+: OverflowException | Int64 -9223372036854775808
    long*: OverflowException | Int64 -2
    uint+: OverflowException | UInt32 3705032704
    uint-: OverflowException | UInt32 4294967295
    uint+int: Int64 6147483647
    ulong+: OverflowException | UInt64 0
    ulong+int: Decimal 18446744073709551617
    byte+: OverflowException | Byte 44
    byte-: OverflowException | Byte 156
    byte*: OverflowException | Byte 32
    byte+lit: Int32 300
    (b+b)\2: OverflowException | Int32 22
    b>255: OverflowException | Boolean False
    short+: OverflowException | Int16 -1536
    short+byte: Int16 32200
    byte+ushort: UInt16 65200
    ushort+short: Int32 97000
    sbyte+byte: Int16 300
    sbyte*: OverflowException | SByte 16
    ushort*: OverflowException | UInt16 25152
    -byte: Int16 -200
    -short: Int16 -32000
    -ushort: Int32 -65000
    -uint: Int64 -4000000000
    not byte: Byte 55
    not ushort: UInt16 535
    not short: Int16 -32001
    not uint: UInt32 294967295
    not tinye: TinyE 248
    b<<1: Byte 144
    b<<9: Byte 144
    b<<nine: Byte 144
    b>>9: Byte 100
    s<<1: Int16 -1536
    s<<17: Int16 -1536
    us<<4: UInt16 56960
    i<<4: Int32 -16
    i<<33: Int32 -2
    CInt long: OverflowException | Int32 -1
    CInt dbl: OverflowException | Int32 2147483647
    CInt dbl ok: Int32 2
    CInt dec: OverflowException
    CInt sng: OverflowException | Int32 2147483647
    CLng dbl: OverflowException | Int64 9223372036854775807
    CByte dbl: OverflowException | Byte 255
    CByte dbl300: OverflowException | Byte 45
    CShort dbl: OverflowException | Int16 -25536
    CSByte dbl: OverflowException | SByte -56
    CUInt dbl: OverflowException | UInt32 0
    CULng dbl: OverflowException | UInt64 0
    CUShort dbl: OverflowException | UInt16 65534
    CLng dec: OverflowException
    CByte dec: OverflowException
    CInt uint: OverflowException | Int32 -294967296
    CUInt int: OverflowException | UInt32 4294967295
    CByte int: OverflowException | Byte 255
    CByte neg: OverflowException | Byte 255
    CShort int: OverflowException | Int16 -1
    CSByte byte: OverflowException | SByte -56
    CULng neg: OverflowException | UInt64 18446744073709551615
    CByte bool: Byte 255
    CUShort bool: UInt16 65535
    CUInt bool: UInt32 4294967295
    CULng bool: UInt64 18446744073709551615
    CSByte bool: SByte -1
    CInt str: OverflowException
    CByte obj: OverflowException
    CByte objbool: Byte 255
    Fix: OverflowException | Int32 2147483647
    Int: OverflowException | Int32 2147483647
    enum long: OverflowException | E -1
    enum tiny: OverflowException | TinyE Z
    enum+: Int32 256
    tiny->int: Int32 255
    hash: OverflowException | Int32 -1469184353
    impl byte: OverflowException | Byte 44
    byte +=: OverflowException | Byte 44
    byte += 1: OverflowException | Byte 0
    byte <<=: Byte 144
    byte <<= nine: Byte 144
    byte = b<<1: Byte 144
    byte = not: Byte 55
    byte or not: Byte 219
    byte xor: Byte 172
    byte xor lit: Byte 192
    int from bytes: OverflowException | Int32 44
    int from shl: Int32 236
    prop +=: OverflowException | Byte 4
    fld *=: OverflowException | Int16 -1536
    int -= dbl: OverflowException | Int32 2147483647
    int /=: Int32 4
    for int: OverflowException | Int32 6
    for byte: OverflowException | Int32 6
    for byte step: OverflowException | Int32 6
    nullable: OverflowException | Int32 -2147483648
    nullable byte: OverflowException | Byte 44
    nullable conv: OverflowException | Int32 -1
    array: OverflowException
    intptr: OverflowException
    intptr conv: Int64 9223372036854775807
    uintptr conv: UInt64 18446744073709551615
    &=^: Double 1099511627776
    int=^: OverflowException | Int32 2147483647
    date: Int32 2016466304
    select: OverflowException | String wrapped
    char: Char b
    asc: OverflowException | Int32 2147483551
    sbyte\: OverflowException | SByte -128
    short\: OverflowException | Int16 -32768
    shortmod: Int16 3
    byte\: Byte 2
    byte and: Byte 64
    short and byte: Int16 0
    byte or lit: Int32 456
    lam: OverflowException | Int32 -2
    """;

  private const string Code = """
    Module M
      Dim Log As String = ""
      Dim Calls As Integer
      Dim Data As Byte() = {200, 100, 255, 7}
      ReadOnly Seed As Byte = 3
      <Flags> Enum Bits As Byte
        None = 0
        A = 1
        B = 128
      End Enum
      Enum Wide As Long
        Big = 5000000000L
      End Enum
      Structure Pixel
        Public R, G, B As Byte
        Public Level As Short
      End Structure
      Sub T(name As String, f As Func(Of Object))
        Dim r As String
        Try
          Dim o = f()
          r = If(o Is Nothing, "Nothing", o.GetType().Name & " " & Convert.ToString(o, Globalization.CultureInfo.InvariantCulture))
        Catch ex As Exception
          r = ex.GetType().Name
        End Try
        Log &= name & ": " & r & vbLf
      End Sub
      Function At() As Integer
        Calls += 1
        Return 0
      End Function
      Function Average(a As Byte, b As Byte) As Integer
        Return (a + b) / 2
      End Function
      Function Sum(a As Byte, b As Byte) As Integer
        Return a + b
      End Function
      Function Crc(values As Byte()) As UInteger
        Dim c As UInteger = &HFFFFFFFFUI
        For Each v In values
          c = c Xor v
          For k = 1 To 8
            c = If((c And 1) = 1, (c >> 1) Xor &HEDB88320UI, c >> 1)
          Next
        Next
        Return Not c
      End Function
      Function Fnv(text As String) As UInteger
        Dim h As UInteger = 2166136261UI
        For Each c As Char In text
          h = (h Xor AscW(c)) * 16777619UI
        Next
        Return h
      End Function
      Function Mix(a As Integer, b As Integer) As Integer
        Return ((a << 5) + a) Xor (b * &H5BD1E995)
      End Function
      Function Checksum(values As Byte()) As Byte
        Dim s As Byte
        For Each v In values
          s += v
        Next
        Return s
      End Function
      Function Run() As String
        Dim b As Byte = 200, b2 As Byte = 100, s As Short = 30000, i As Integer = 2000000000, n As Integer = 3, l As Long = 9
        Dim p As New Pixel With {.R = 250, .G = 10, .B = 20, .Level = 32767}
        T("average", Function() Average(200, 100))
        T("average low", Function() Average(20, 100))
        T("sum", Function() Sum(200, 100))
        T("crc", Function() Crc(Data))
        T("fnv", Function() Fnv("abc"))
        T("mix", Function() Mix(1, 2))
        T("mix big", Function() Mix(100000000, 5))
        T("checksum", Function() Checksum(Data))
        T("array +=", Function()
            Dim d = CType(Data.Clone(), Byte())
            d(0) += 1
            d(1) <<= 2
            d(2) -= d(3)
            d(3) = Not d(3)
            Return d(0) & "," & d(1) & "," & d(2) & "," & d(3)
          End Function)
        T("array call", Function()
            Dim d = CType(Data.Clone(), Byte())
            Calls = 0
            d(At()) <<= 1
            d(At()) >>= n
            Return d(0) & "," & Calls
          End Function)
        T("gray", Function() (p.R + p.G + p.B) / 3)
        T("gray ok", Function() (CInt(p.R) + p.G + p.B) / 3)
        T("gray \", Function() (p.G + p.B) \ n)
        T("level", Function() p.Level + p.Level)
        T("field", Function()
            Dim q = p
            q.Level += 1
            Return q.Level
          End Function)
        T("var and", Function()
            Dim x = b And b2
            x = x + b
            Return x
          End Function)
        T("var mod", Function()
            Dim x = b Mod b2
            Return x
          End Function)
        T("var neg", Function()
            Dim x = -b
            Return x
          End Function)
        T("var sum", Function()
            Dim x = p.G + p.B
            Return x
          End Function)
        T("var mixed", Function()
            Dim x = b + s
            Return x
          End Function)
        T("nested", Function() b + b2 - b2)
        T("nested to byte", Function()
            Dim x As Byte = b + b2 - b2
            Return x
          End Function)
        T("text", Function() "x" & b And b2)
        T("text sum", Function() "x" & (p.G + p.B) & (b >> 1) & (Not b))
        T("interp", Function() $"{p.G + p.B},{Not b},{b << 1}")
        T("compare not", Function() (Not b) = 55)
        T("int and not", Function() -1 And Not b)
        T("byte and not", Function() b And Not b2)
        T("byte &= not", Function()
            Dim x = b
            x = x And Not b2
            Return x
          End Function)
        T("enum not", Function() Bits.B And Not Bits.A)
        T("enum or", Function() CByte(Bits.B Or Bits.A) + Seed)
        T("enum to int", Function() CInt(CType(l * 1000000000, Wide)))
        T("enum to byte", Function() CByte(Wide.Big And 255))
        T("byte *= dbl", Function()
            Dim x = b
            x *= 1.5
            Return x
          End Function)
        T("byte *= dbl ok", Function()
            Dim x = b
            x *= 1.2
            Return x
          End Function)
        T("int \=", Function()
            Dim x = i
            x \= 7
            Return x
          End Function)
        T("int ^=", Function()
            Dim x = n
            x ^= 30
            Return x
          End Function)
        T("int += long", Function()
            Dim x = i
            x += l * 100000000
            Return x
          End Function)
        T("chrw neg", Function() AscW(ChrW(-n)))
        T("chrw big", Function() AscW(ChrW(n * 30000)))
        T("cint external", Function() CInt(Math.Pow(n, 30)))
        T("cbyte external", Function() CByte(Math.Abs(-300 * n)))
        T("cint sum", Function() CInt({i, i}.Sum(Function(q) CLng(q))))
        T("cint and", Function() CInt(DateDiff(DateInterval.Second, New Date(1900, 1, 1), New Date(2100, 1, 1))) And &HFFFF)
        T("linq sum", Function() {i, i}.Sum())
        T("timespan", Function() CInt(TimeSpan.FromDays(100).TotalMilliseconds))
        T("nullable <<", Function()
            Dim x As Byte? = b
            Return x << 1
          End Function)
        T("nullable nothing", Function()
            Dim x As Byte?
            Return x + b
          End Function)
        T("if", Function() If(n > 2, b, b2) + b2)
        T("cbyte bool cond", Function()
            Dim x As Byte = n > 2
            Dim y As UShort = n > 2
            Return x & "," & y
          End Function)
        T("uint --", Function()
            Dim x As UInteger = 0
            x -= 1
            Return x
          End Function)
        T("rotate", Function()
            Dim x As UInteger = &H80000001UI
            Return (x << n) Or (x >> (32 - n))
          End Function)
        T("rotate byte", Function() CByte(b << 1) Or CByte(b >> 7))
        T("rgb", Function() b << 16 Or CInt(b2) << 8 Or 5)
        T("hash", Function() ("abc".Length * 397) Xor (i * 31))
        T("list", Function()
            Dim q As New List(Of Byte) From {b, b2}
            q.Add(b2 + b2)
            Return q(2)
          End Function)
        T("list big", Function()
            Dim q As New List(Of Byte)
            q.Add(b + b2)
            Return q(0)
          End Function)
        T("list int", Function()
            Dim q As New List(Of Integer)
            q.Add(b + b2)
            Return q(0)
          End Function)
        T("select", Function()
            Select Case b + b2
              Case 200 : Return "200"
              Case 44 : Return "44"
              Case Else : Return "else"
            End Select
          End Function)
        T("ulong", Function() ULong.MaxValue - CULng(n) > n)
        T("dec", Function()
            Dim x As Integer = 3000000000D * n
            Return x
          End Function)
        T("bool", Function() (n > 2) + n)
        T("str", Function()
            Dim x As Byte = "300"
            Return x
          End Function)
        T("short shift", Function()
            Dim x As Short = 1
            x <<= 15
            x >>= 17
            Return x
          End Function)
        T("sbyte abs", Function() Math.Abs(CSByte(-n)))
        Return Log
      End Function
    End Module
    """;

  private const string CodeResults = """
    average: OverflowException | Int32 22
    average low: Int32 60
    sum: OverflowException | Int32 44
    crc: UInt32 3491959512
    fnv: OverflowException | UInt32 440920331
    mix: OverflowException | Int32 -1214000373
    mix big: OverflowException | Int32 262901481
    checksum: OverflowException | Byte 50
    array +=: String 201,144,248,248
    array call: String 18,2
    gray: OverflowException | Double 8
    gray ok: Double 93.33333333333333
    gray \: Int32 10
    level: OverflowException | Int16 -2
    field: OverflowException | Int16 -32768
    var and: OverflowException | Byte 8
    var mod: Byte 0
    var neg: Int16 -200
    var sum: Byte 30
    var mixed: Int16 30200
    nested: OverflowException | Byte 200
    nested to byte: OverflowException | Byte 200
    text: InvalidCastException
    text sum: String x3010055
    interp: String 30,55,144
    compare not: Boolean True
    int and not: Int32 55
    byte and not: Byte 136
    byte &= not: Byte 136
    enum not: Bits B
    enum or: Byte 132
    enum to int: OverflowException | Int32 410065408
    enum to byte: Byte 0
    byte *= dbl: OverflowException | Byte 44
    byte *= dbl ok: Byte 240
    int \=: Int32 285714285
    int ^=: OverflowException | Int32 2147483647
    int += long: OverflowException | Int32 -1394967296
    chrw neg: Int32 65533
    chrw big: ArgumentException
    cint external: OverflowException | Int32 2147483647
    cbyte external: OverflowException | Byte 132
    cint sum: OverflowException | Int32 -294967296
    cint and: OverflowException | Int32 54656
    linq sum: OverflowException
    timespan: OverflowException | Int32 2147483647
    nullable <<: Byte 144
    nullable nothing: Nothing
    if: OverflowException | Byte 44
    cbyte bool cond: String 255,65535
    uint --: OverflowException | UInt32 4294967295
    rotate: UInt32 12
    rotate byte: Byte 145
    rgb: Int32 25805
    hash: OverflowException | Int32 1870456999
    list: Byte 200
    list big: OverflowException | Byte 44
    list int: OverflowException | Int32 44
    select: OverflowException | String 44
    ulong: Boolean True
    dec: OverflowException
    bool: Int32 2
    str: OverflowException
    short shift: Int16 -16384
    sbyte abs: SByte 3
    """;

  private const string LateBound = """
    Module M
      Class Box
        Public Property Count As Integer = 2000000000
        Public Property Low As Integer = 5
        Public Level As Byte = 200
        Public Tiny As Byte = 3
        Public Small As Short = 30000
        Public Big As Long = Long.MaxValue
        Public Word As UInteger = 4000000000UI
        Public Ratio As Double = 2.5
        Public Items As New List(Of Integer) From {1, 2, 3}
        Public Function Twice(n As Integer) As Integer
          Return n * 2
        End Function
      End Class
      Dim Log As String = ""
      Dim Held As Object = New Box()
      Sub T(name As String, f As Func(Of Object))
        Dim r As String
        Try
          Dim o = f()
          r = If(o Is Nothing, "Nothing", Convert.ToString(o, Globalization.CultureInfo.InvariantCulture))
        Catch ex As Exception
          r = ex.GetType().Name
        End Try
        Log &= name & ": " & r & vbLf
      End Sub
      Sub Show(o As Object, n As Integer)
        T("boxed", Function() o.Count + 1000000000)
        T("boxed *", Function() o.Count * 2)
        T("boxed -", Function() -o.Count - o.Count)
        T("boxed long", Function() o.Big - 1)
        T("text", Function() "x" & o.Count * 2 & "," & (o.Low + 1))
        T("compare", Function() o.Count + o.Count > n)
        T("compare long", Function() o.Count * 3 = 6000000000)
        T("divide", Function() o.Count * 2 / 4)
        T("whole", Function() (o.Count * 2) \ 4)
        T("mod", Function() (o.Count * 2) Mod 7)
        T("bytes", Function() o.Level + o.Level)
        T("bytes *", Function() o.Level * o.Level)
        T("byte lit", Function() o.Level + 100)
        T("shorts", Function() o.Small + o.Small)
        T("shorts *", Function() o.Small * o.Small * o.Small)
        T("words", Function() o.Word + o.Word)
        T("ratio", Function() o.Count * o.Ratio)
        T("call", Function() o.Twice(1000000000) + 1000000000)
        T("to int", Function()
            Dim x As Integer = o.Count + 1000000000
            Return x
          End Function)
        T("to int ok", Function()
            Dim x As Integer = o.Count + 1
            Return x
          End Function)
        T("to int through", Function()
            Dim x As Integer = o.Count + o.Count - o.Count
            Return x
          End Function)
        T("to int cint", Function() CInt(o.Count * 2))
        T("to int half", Function() CInt(o.Count * 2 / 4))
        T("to long", Function()
            Dim x As Long = o.Count * 4
            Return x
          End Function)
        T("to double", Function()
            Dim x As Double = o.Count * 4
            Return x
          End Function)
        T("to byte", Function()
            Dim x As Byte = o.Level + o.Level
            Return x
          End Function)
        T("to byte ok", Function()
            Dim x As Byte = o.Level + o.Level - o.Level
            Return x
          End Function)
        T("argument", Function() Math.Max(CInt(o.Low + 1), 3))
        T("argument long", Function() Wide(o.Count * 2))
        T("argument int", Function() Narrow(o.Count * 2))
        T("index", Function() (New Integer() {1, 2, 3, 4, 5, 6, 7})(o.Low + 1))
        T("local", Function()
            Dim c = o.Count
            Dim twice = c * 2
            Return twice + 1
          End Function)
        T("local int", Function()
            Dim c As Integer = o.Count
            Return c * 2
          End Function)
        T("local loop", Function()
            Dim total = 0
            For i = 1 To o.Low - 2
              total += o.Low * i
            Next
            Return total
          End Function)
        T("sum", Function()
            Dim total As Integer
            total += o.Count
            total += o.Count
            Return total
          End Function)
        T("sum long", Function()
            Dim total As Long
            total += o.Count * 2
            Return total
          End Function)
        T("write", Function()
            Dim b As Object = New Box()
            b.Low += 1
            b.Count += 1000000000
            Return b.Count
          End Function)
        T("write ok", Function()
            Dim b As Object = New Box()
            b.Low += 1
            b.Low = b.Low * 2 + 1
            Return b.Low
          End Function)
        T("select", Function()
            Select Case o.Low + 1
              Case 6 : Return "six"
              Case Else : Return "else"
            End Select
          End Function)
        T("if", Function() If(o.Low + 1 > 5, o.Low * 2, 0))
        T("items", Function() o.Items(0) + o.Items(2))
        T("held", Function() Held.Count + Held.Count)
        T("typed", Function() CType(o, Box).Count + 1000000000)
        T("typed bytes", Function() CType(o, Box).Level + CType(o, Box).Level)
        T("shift", Function() (o.Low + 1) << 2)
        T("shift wide", Function() (o.Count * 2) << 1)
        T("shift bits", Function() (o.Count + 1) << 1)
        T("shift right", Function() (o.Count + o.Count) >> 1)
        T("shift minus", Function() (-(o.Count * 2)) >> 4)
        T("shift small", Function() (o.Level + o.Level) << 9)
        T("shift byte", Function() (o.Tiny + o.Tiny) << 9)
        T("shift local", Function()
            Dim s = (o.Count * 2) << 1
            Return s + 1
          End Function)
        T("shift long", Function()
            Dim s As Long = (o.Count * 2) >> n
            Return s
          End Function)
        T("shift int", Function()
            Dim s As Integer = (o.Count * 2) << 1
            Return s
          End Function)
        T("shift compare", Function() ((o.Count * 2) << 1) > 7000000000)
        T("shift and", Function() ((o.Count * 2) >> 8) And 255)
        T("shift and int", Function()
            Dim s As Integer = ((o.Count * 2) >> 8) And 255
            Return s
          End Function)
        T("shift sum", Function() ((o.Count * 2) << 1) + o.Low)
        T("shift sum int", Function()
            Dim s As Integer = ((o.Count * 2) << 1) + o.Low
            Return s
          End Function)
        T("shift cint", Function() CInt((o.Count * 2) >> n))
        T("shift call", Function() Wide((o.Count * 2) << 1))
        T("and", Function() (o.Count * 2) And 255)
        T("neg", Function() -o.Level)
        T("nested", Function() (o.Low + 1) * (o.Low - 1))
        T("interp", Function() $"{o.Count * 2}")
        T("each", Function()
            Dim s = 0
            For Each i In o.Items
              s += i
            Next
            Return s
          End Function)
      End Sub
      Function Wide(x As Long) As Long
        Return x
      End Function
      Function Narrow(x As Integer) As Integer
        Return x
      End Function
      Function Run() As String
        Show(New Box(), 5)
        Return Log
      End Function
    End Module
    """;

  private const string LateBoundResults = """
    boxed: 3000000000
    boxed *: 4000000000
    boxed -: -4000000000
    boxed long: 9223372036854775806
    text: x4000000000,6
    compare: True
    compare long: True
    divide: 1000000000
    whole: 1000000000
    mod: 3
    bytes: 400
    bytes *: 40000
    byte lit: 300
    shorts: 60000
    shorts *: 27000000000000
    words: 8000000000
    ratio: 5000000000
    call: 3000000000
    to int: OverflowException
    to int ok: 2000000001
    to int through: 2000000000
    to int cint: OverflowException
    to int half: 1000000000
    to long: 8000000000
    to double: 8000000000
    to byte: OverflowException
    to byte ok: 200
    argument: 6
    argument long: 4000000000
    argument int: OverflowException
    index: 7
    local: 4000000001
    local int: OverflowException | -294967296
    local loop: 30
    sum: OverflowException
    sum long: 4000000000
    write: OverflowException
    write ok: 13
    select: six
    if: 10
    items: 4
    held: 4000000000
    typed: OverflowException | -1294967296
    typed bytes: OverflowException | 144
    shift: 24
    shift wide: 8000000000
    shift bits: -294967294
    shift right: 2000000000
    shift minus: -250000000
    shift small: 8192
    shift byte: 12
    shift local: 8000000001
    shift long: 125000000
    shift int: OverflowException
    shift compare: True
    shift and: 40
    shift and int: 40
    shift sum: 8000000005
    shift sum int: OverflowException
    shift cint: 125000000
    shift call: 8000000000
    and: 0
    neg: -200
    nested: 24
    interp: 4000000000
    each: 6
    """;

  [TestCase(Operators, OperatorResults, true, TestName = "Operators_and_conversions_that_do_not_fit_overflow")]
  [TestCase(Operators, OperatorResults, false, TestName = "Operators_and_conversions_that_do_not_fit_wrap_without_checks")]
  [TestCase(Code, CodeResults, true, TestName = "Checksums_colors_and_loops_overflow_where_Visual_Basic_does")]
  [TestCase(Code, CodeResults, false, TestName = "Checksums_colors_and_loops_wrap_without_checks")]
  [TestCase(LateBound, LateBoundResults, true, TestName = "Late_bound_integers_widen_until_they_are_converted")]
  [TestCase(LateBound, LateBoundResults, false, TestName = "Late_bound_integers_widen_without_checks_too")]
  [TestCase(Booleans, BooleanResults, true, TestName = "A_Boolean_beside_a_small_integer_computes_in_Short")]
  [TestCase(Booleans, BooleanResults, false, TestName = "A_Boolean_beside_a_small_integer_wraps_without_checks")]
  public void Results_overflow_or_wrap_as_the_project_sets_it(string program, string results, bool checks) {
    var (cs, _) = VbTestConverter.Convert(program, checks: checks);
    var actual = ((string)VbTestConverter.Run(cs, "M", "Run", checks)!).TrimEnd('\n').Split('\n');
    var expected = results.Split('\n').Select(l => l.TrimEnd('\r').Split(" | ") is [var one, var other] ? checks ? one : one[..(one.IndexOf(": ", StringComparison.Ordinal) + 2)] + other : l.TrimEnd('\r')).ToArray();
    Assert.That(actual, Is.EqualTo(expected), () => string.Join("\n", expected.Zip(actual).Where(p => p.First != p.Second).Select(p => p.First + "  <>  " + p.Second)) + "\n\n" + cs);
  }

  private const string Booleans = """
    Module M
      Dim Log As String = ""
      Sub T(name As String, f As Func(Of Object))
        Try
          Dim r = f()
          Log &= name & ": " & r.GetType().Name & " " & r.ToString() & vbLf
        Catch e As Exception
          Log &= name & ": " & e.GetType().Name & vbLf
        End Try
      End Sub
      Function F(x As Short) As String
        Return "short"
      End Function
      Function F(x As Integer) As String
        Return "int"
      End Function
      Function Run() As String
        Dim yes = True, no = False, by As Byte = 200, sb As SByte = -128, sh As Short = -32768, us As UShort = 7, n As Integer = 5, ui As UInteger = 9, l As Long = 11, d As Double = 1.5
        T("bool+bool", Function() yes + yes)
        T("bool+byte", Function() yes + by)
        T("cint", Function() CInt(yes) + by)
        T("byte*bool", Function() by * yes)
        T("bool+sbyte", Function() yes + sb)
        T("bool*sbyte", Function() no * sb)
        T("short+bool", Function() sh + yes)
        T("short+bool ok", Function() sh - yes)
        T("ushort+bool", Function() us + yes)
        T("int+bool", Function() n + yes)
        T("uint+bool", Function() ui + yes)
        T("long+bool", Function() l + yes)
        T("double+bool", Function() d + yes)
        T("bool\byte", Function() yes \ by)
        T("byte\bool", Function() by \ yes)
        T("byte mod bool", Function() by Mod yes)
        T("bool and byte", Function() yes And by)
        T("bool or byte", Function() yes Or by)
        T("bool xor sbyte", Function() yes Xor sb)
        T("bool and int", Function() yes And n)
        T("bool and bool", Function() yes And no)
        T("-bool", Function() -yes)
        T("bool<<", Function() yes << 15)
        T("bool>>", Function() yes >> 17)
        T("nested", Function() (yes + by) * by)
        T("overload", Function() F(yes + by) & F(yes + yes) & F(-yes) & F(yes + n))
        Dim total = yes + by
        T("inferred", Function() total)
        Dim sum As Short = 5
        sum += yes
        sum -= (n > 3)
        T("compound", Function() sum)
        Dim count As Byte = 1
        T("into byte", Function()
            count += yes
            Return count
          End Function)
        T("into byte low", Function()
            count += yes
            Return count
          End Function)
        T("compare", Function() (n > 3) + (n > 4) + (n > 5))
        T("constant", Function() True + by)
        Return Log
      End Function
    End Module
    """;

  // The types of the tables in the Visual Basic Language Specification, 11.13.2: a Boolean counts as a Short beside a Byte, and
  // as an SByte beside an SByte.
  private const string BooleanResults = """
    bool+bool: Int16 -2
    bool+byte: Int16 199
    cint: Int32 199
    byte*bool: Int16 -200
    bool+sbyte: OverflowException | SByte 127
    bool*sbyte: SByte 0
    short+bool: OverflowException | Int16 32767
    short+bool ok: Int16 -32767
    ushort+bool: Int32 6
    int+bool: Int32 4
    uint+bool: Int64 8
    long+bool: Int64 10
    double+bool: Double 0.5
    bool\byte: Int16 0
    byte\bool: Int16 -200
    byte mod bool: Int16 0
    bool and byte: Int16 200
    bool or byte: Int16 -1
    bool xor sbyte: SByte 127
    bool and int: Int32 5
    bool and bool: Boolean False
    -bool: Int16 1
    bool<<: Int16 -32768
    bool>>: Int16 -1
    nested: OverflowException | Int16 -25736
    overload: String shortshortshortint
    inferred: Int16 199
    compound: Int16 5
    into byte: Byte 0
    into byte low: OverflowException | Byte 255
    compare: Int16 -2
    constant: Int16 199
    """;

  // To C# a constant such as 5 fits the overload for short as well as the one for int.
  [TestCase(true)]
  [TestCase(false)]
  public void A_small_sum_beside_a_constant_calls_the_overload_Visual_Basic_calls(bool checks) {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Function F(a As Short, b As Short) As String
          Return "short"
        End Function
        Function F(a As Integer, b As Integer) As String
          Return "int"
        End Function
        Function H(a As Short, b As Short) As String
          Return "short"
        End Function
        Function H(a As Long, b As Integer) As String
          Return "long"
        End Function
        Function Run() As String
          Dim s As Short = 5, t As Short = 6, b As Byte = 5, sb As SByte = 3
          Const C As Integer = 30
          Dim o As Object = Math.Max(b + b, 200)
          Return F(s + t, 5) & "," & F(5, s) & "," & F(s, s) & "," & F(s + t, s) & "," & H(s, 5) & "," & Math.Min(s + t, 3000) & "," & Math.Max(sb + sb, C) & "," & Math.Min(b, 3) & "," & o.GetType().Name
        End Function
      End Module
      """, checks: checks);
    Assert.That(VbTestConverter.Run(cs, "M", "Run", checks), Is.EqualTo("int,int,short,short,long,11,30,3,Int32"), cs);
  }

  // A constant conversion that does not fit is an error to vbc in a project with checks.
  [Test]
  public void Constants_wrap_without_checks() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Enum Wide As Long
          Big = 5000000000L
        End Enum
        Const Low As Short = CShort(40000)
        Const Tiny As Byte = 300
        Function Run() As String
          Dim b As Byte = 200, b2 As Byte = 100, n As Integer = CInt(3000000000L), u As UInteger = -1, x As Byte = 511
          Dim s = Low & "," & Tiny & "," & n & "," & u & "," & x & "," & CInt(Wide.Big) & "," & CULng(-1) & "," & CByte(-1)
          Select Case b + b2
            Case 300
              s &= ",300"
            Case Else
              s &= ",else"
          End Select
          Return s
        End Function
      End Module
      """, checks: false);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("-25536,44,-1294967296,4294967295,255,705032704,18446744073709551615,255,300"), cs);
  }
}

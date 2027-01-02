using Hawkynt.NativeForms;

namespace Company.Namespace;

#if (isGeneric && isUserControl)
public partial class MyForm<TParameter> : UserControl
#elseif (isGeneric)
public partial class MyForm<TParameter> : Form
#elseif (isUserControl)
public partial class MyForm : UserControl
#else
public partial class MyForm : Form
#endif
{
#if (NoDefaultCtor)
    private MyForm()
    {
        InitializeComponent();
    }

#if (isGeneric)
    public static MyForm<TParameter> Create() => new();
#else
    public static MyForm Create() => new();
#endif
#else
    public MyForm()
    {
        InitializeComponent();
    }
#endif
}

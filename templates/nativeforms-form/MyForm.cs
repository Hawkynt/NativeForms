using Hawkynt.NativeForms;

namespace Company.Namespace;

#if (isGeneric)
public partial class MyForm<TParameter> : Form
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

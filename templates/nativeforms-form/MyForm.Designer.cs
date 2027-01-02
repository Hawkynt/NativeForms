using System.Drawing;
using Hawkynt.NativeForms;

namespace Company.Namespace;

#if (isGeneric)
partial class MyForm<TParameter>
#else
partial class MyForm
#endif
{
    private void InitializeComponent()
    {
        this.SuspendLayout();
        // MyForm
#if (isUserControl)
        this.ClientSize = new Size(320, 240);
#else
        this.ClientSize = new Size(640, 400);
        this.Text = "MyForm";
#endif
        this.ResumeLayout(false);
    }
}

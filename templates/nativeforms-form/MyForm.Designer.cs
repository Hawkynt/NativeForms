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
        this.ClientSize = new Size(640, 400);
        this.Text = "MyForm";
        this.ResumeLayout(false);
    }
}

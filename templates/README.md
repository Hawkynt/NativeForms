# Hawkynt.NativeForms.Templates

[![NuGet](https://img.shields.io/nuget/v/Hawkynt.NativeForms.Templates)](https://www.nuget.org/packages/Hawkynt.NativeForms.Templates/)
[![NuGet downloads](https://img.shields.io/nuget/dt/Hawkynt.NativeForms.Templates)](https://www.nuget.org/packages/Hawkynt.NativeForms.Templates/)
[![License](https://img.shields.io/badge/license-LGPL--3.0--or--later-blue)](https://www.gnu.org/licenses/lgpl-3.0.html)
[![CI](https://img.shields.io/github/actions/workflow/status/Hawkynt/NativeForms/ci.yml?branch=main&label=CI)](https://github.com/Hawkynt/NativeForms/actions/workflows/ci.yml)

> `dotnet new` templates for NativeForms: `nativeforms-form` creates both halves of a form for the NativeForms Designer.

## 📦 Installation

```bash
dotnet new install Hawkynt.NativeForms.Templates
```

## ✨ Features

- `nativeforms-form` creates `MyForm.cs` for your code and `MyForm.Designer.cs` for the designer.
- `--generic T` makes the form generic, `--no-default-ctor` gives it a private constructor and a
  `static Create()` factory, `--base UserControl` makes a user control instead of a form, and
  `--namespace` sets the namespace (default: the project's `RootNamespace`).
- Every shape compiles against [NativeForms](https://www.nuget.org/packages/Hawkynt.NativeForms/) and
  opens in the [NativeForms Designer](https://www.nuget.org/packages/Hawkynt.NativeForms.Designer/).

## 🚀 Quick start

```bash
dotnet new nativeforms-form -n MainForm
dotnet new nativeforms-form -n Picker --generic T
dotnet new nativeforms-form -n AddressBox --base UserControl
nativeforms-designer MainForm.cs
```

The [designer guide](https://github.com/Hawkynt/NativeForms/blob/main/docs/designer.md#the-item-template)
lists every option.

## 🔌 Dependencies

None. The forms it creates need [`Hawkynt.NativeForms`](https://www.nuget.org/packages/Hawkynt.NativeForms/).

## ⚠️ Limitations

- One template for now: forms. A user control is a form whose base type you change to `UserControl`.

## ❤️ Support

If this project saves you time or money, consider supporting its development:

[![GitHub Sponsors](https://img.shields.io/badge/GitHub-Sponsor-EA4AAA?logo=githubsponsors)](https://github.com/sponsors/Hawkynt)
[![PayPal](https://img.shields.io/badge/PayPal-Donate-00457C?logo=paypal)](https://www.paypal.me/hawkynt)

## 📜 License

Licensed under LGPL-3.0-or-later — see the repository [LICENSE](https://github.com/Hawkynt/NativeForms/blob/main/LICENSE).

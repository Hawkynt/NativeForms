# Designer rules

The designer checks the form as you edit it. Each rule looks at one component at a time and reports
findings, and many of them offer a fix. Findings show as a badge on the component's top-right corner,
as a count in the status bar, and in the **Rules** menu. From the menu you can select the component
or apply a fix. A fix is a [designer command](designer.md#the-command-layer), so it is one undo step.

The checks are incremental. After each edit, a rule re-checks only the components whose relevant
properties changed (for layout rules, their parent and children too). See
[the rule engine](designer.md#the-rule-engine).

## Severity

Each rule has a default severity. A project changes it in `.editorconfig`, with the rule id in the key:

```ini
[*.Designer.cs]
nativeforms_designer.rule.NFD2001.severity = error
nativeforms_designer.rule.NFD3001.severity = none
```

| Value | Meaning |
|---|---|
| `error` | Wrong; red badge |
| `warning` | Probably wrong; amber badge |
| `suggestion` (or `info`) | A hint; badge in the selection colour |
| `none` (or `silent`) | The rule does not run |
| `default` | The rule's own severity |

The designer reads the `.editorconfig` files from the form's folder upwards, until it reaches one with
`root = true`. A closer file wins over one further up, and a later section wins over an earlier one.

## NFD1001 Image-only control without an accessible name

*Accessibility, warning.* A `PictureBox`, or a button, check box, radio button, label or drop-down
button that shows an image and no text, has no `AccessibleName`. A screen reader then announces only
the control's type. **Fix:** set `AccessibleName` to the component's name as words (`savePictureBox` →
"Save picture box"). Rename the value to what the image means.

## NFD1002 Access key used twice

*Accessibility, warning.* Two controls of the form have the same access key (`&Save` and `&Search` both
take Alt+S), so the key reaches only one of them. A label's key counts too: it moves the focus to the
control after the label. Every control after the first one in the file that uses the key is reported,
and a change to any `Text` re-checks the whole form. **Fix:** move the `&` to the first letter or digit
of the text that no other control uses (`S&earch`, Alt+E).

## NFD2001 Control outside its container

*Layout, warning.* An undocked control reaches past its container's client area (the form, a panel,
a group box), so the part outside is clipped. The rule also re-checks a container's children when the
container is resized. **Fixes:** *Move inside* (when the control fits), *Shrink to fit*.

## NFD2002 Control with zero width or height

*Layout, warning.* An undocked control has its `Size` set to zero width or zero height. It can be
neither seen nor clicked. **Fix:** *Reset Size* (the type's default size).

## NFD3001 Timer faster than the screen

*Resources, suggestion.* A `Timer`'s `Interval` is below 16 ms. That is faster than a 60 Hz screen
refreshes, so the extra ticks only keep the CPU awake. **Fix:** set `Interval` to 16.

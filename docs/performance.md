# Startup and memory budgets

NativeForms promises a small, fast start on modest machines. These promises are numbers that CI
measures: cold start to first paint, working set and managed heap, for the demo gallery and for
forms the designer generated with 100 and 1 000 controls, in JIT and NativeAOT builds. Each number
has a budget per profile, and a regression past its tolerance fails the build and names the metric
([PRD §4](PRD.md#4-performance--footprint-budget), #277).

## What is measured

Each scenario is a fresh process. A run counts as one measurement once it has reported:

| Metric | Meaning |
|---|---|
| `startup_ms` | Process start to the first paint of the form, as the process itself sees it (the operating system's process start time), so the runtime's own start is included. |
| `main_to_paint_ms` | `Main` to the first paint: backend registration, construction, realization and painting. Reported, not budgeted. |
| `main_to_loaded_ms` | `Main` to the form's `Load`, with the whole peer tree realized. Reported, not budgeted. |
| `working_set_kb` | `Environment.WorkingSet` once the first paint has returned. |
| `managed_heap_kb` | The managed heap right after, once two blocking collections ran: the collector's heap size without the free space in it (`GC.GetGCMemoryInfo`), so what the form holds, not when the runtime last collected. |
| `controls` | Controls in the form's tree, counting the children that composite controls create. Reported, not budgeted. |

The first paint is observed, not assumed. A 2-pixel owner-drawn strip is docked to the form's top
edge, and its first `OnPaint` is the form's first paint. It is docked last, so it claims its edge
before every other docked child and nothing covers it. That matters on Win32, where a covered
sibling is clipped and might never be asked to paint. A form that lays out its chrome by hand can still
put a sibling over the strip, as the demo's menu bar does, so on Win32 the strip's window is raised
to the top of its siblings once it exists. (GTK draws covered siblings anyway, and a Cocoa view added
last is already on top.) The next timer tick reads the memory, writes
the report and closes the form.

`GC.GetTotalMemory` is not used for the heap, because it cannot be compared across platforms. The macOS runtime
is built without regions, and there it adds generations 1 and 2 to an ephemeral segment that holds them already.
Once anything survived a collection it answers about twice the heap: 30 000 plain arrays without the toolkit,
3.2 MB of heap, read as 5.8 MB, on macOS and on Linux with the segment collector (`DOTNET_GCName=libclrgc.so`)
alike (#1087).

Free gaps between live objects do not count, as they did not before: they show in `working_set_kb` instead. Objects
kept alive do, whatever the collector: `ManagedHeapTests` keeps 1 KB more per control for 1 000 controls and
expects the figure to rise by that megabyte, with the runtime's own collector and with the one without regions.

The scenarios:

| Scenario | Process |
|---|---|
| `demo` | `NativeForms.Demo --measure-startup`: the whole tabbed gallery, opened on its first page. |
| `fixture-100` | `NativeForms.StartupProbe --scenario fixture-100`: 100 controls on one form, ten each of `Label`, `TextBox`, `Button`, `CheckBox`, `RadioButton`, `ComboBox`, `NumericUpDown`, `ListBox`, `ProgressBar` and `TrackBar`. |
| `fixture-1000` | The same mix ten times over, in ten panels inside a scrolling panel: 1 011 designed components. |

The fixture forms are designer output. `NativeForms.Design.Tests` builds them through the designer's
code model (`DesignDocument.Create`, `AddComponent`, `SetProperty`, `Write`) and requires the
committed `FixtureForm100.Designer.cs` and `FixtureForm1000.Designer.cs` to match what the designer
writes. After a change to the writer, regenerate them with `NATIVEFORMS_REGENERATE_FIXTURES=1`.

Both the demo and the probe write the same one-line report:

```text
startup-report {"scenario":"fixture-100","runtime":"aot","os":"linux","processors":1,"controls":110,"startup_ms":118.2,...}
```

## Running it

The harness is the `startup` command of `NativeForms.Benchmarks`. It runs every scenario once to
warm the file cache, then `--runs` more times (5 by default), and checks the medians:

```sh
dotnet build NativeForms.sln -c Release
dotnet run --project NativeForms.Benchmarks -c Release -- startup --build jit --profile desktop

# NativeAOT: publish both executables, then point the harness at them
dotnet publish NativeForms.Demo/NativeForms.Demo.csproj -c Release -r linux-x64 --self-contained -p:PublishAot=true -o aot
dotnet publish NativeForms.StartupProbe/NativeForms.StartupProbe.csproj -c Release -r linux-x64 --self-contained -p:PublishAot=true -o aot
dotnet run --project NativeForms.Benchmarks -c Release -- startup --build aot --profile low --cgroup require \
  --demo aot/Hawkynt.NativeForms.Demo --probe aot/Hawkynt.NativeForms.StartupProbe --out startup-low-aot.json
```

On Linux the forms need a display; on a headless machine, run the harness under `xvfb-run`.

The harness prints a table and one verdict line per metric:

```text
  FAIL low/linux demo/aot startup_ms: 912 exceeds the budget 600 by 52 %, past the tolerance limit 900
```

It exits 0 when everything is within budget, 1 when a metric regressed (each one is named), and 2
when a run crashed, timed out, reported nothing, or the arguments or the budget file were wrong.
`--out` writes every run, the medians and the verdicts as JSON. CI uploads that file as an
artifact.

| Switch | Meaning |
|---|---|
| `--build jit\|aot` | The build measured. `jit` finds the Release outputs in the repository; `aot` needs `--demo` and `--probe`. |
| `--profile NAME` | The budget profile, `desktop` by default. |
| `--budgets FILE` | The budget file, `NativeForms.Benchmarks/startup-budgets.json` by default. |
| `--runs N` | Measured runs per scenario after the warm-up run. |
| `--scenarios a,b` | A subset of `demo`, `fixture-100`, `fixture-1000` (also `demo-minimal`, `minimal`, `reference`). |
| `--cgroup auto\|off\|require` | How a profile's limits are applied (below). `require` fails when they cannot be. |
| `--os NAME` | Check against another system's budgets. |
| `--out FILE` | Write the results as JSON. |

## In CI

The `startup budgets` job of `ci.yml` runs on the Linux, Windows and macOS runners. It builds the
solution, publishes the demo and the probe with NativeAOT, and runs the harness for both builds:
`desktop` on every runner, and `low` and `tiny` with `--cgroup require` on Linux, under Xvfb. Every
profile and build is measured even after one fails. The tables go to the step summary, and the
results JSON goes to the `startup-results-<rid>` artifact. The job fails if any metric regressed.

## Profiles and budgets

`NativeForms.Benchmarks/startup-budgets.json` holds a tolerance per metric and the profiles:

| Profile | Limits | Measured on |
|---|---|---|
| `desktop` | none | Linux, Windows and macOS CI legs |
| `low` | 1 core, 512 MiB | Linux, inside a cgroup |
| `tiny` | 1 core, 256 MiB | Linux, inside a cgroup |

Each profile has budgets per operating system and per `scenario/build` key (`demo/aot`,
`fixture-1000/jit`, …). A budget is the expected value, and the tolerance is the regression
allowance: a measurement fails when it exceeds `budget × (1 + tolerance)`. Timing is noisier than
memory on shared runners, so `startup_ms` gets a wider tolerance than the two memory metrics. A
limit for `startup_ms` also follows the machine: before every run the harness times fixed managed work
without the toolkit (the probe's `reference` scenario) and compares its median with the profile's
`reference/<build>` budget. A runner that needs 40 % longer for that work gets a limit 40 % higher, at
most twice as high; a faster one keeps the limit. A metric with a budget that a run did not report fails. A metric reported without a budget is
printed and not checked.

The budgets are the figures of the GitHub-hosted runners, with headroom: about 15 % over the
measured median for `startup_ms` on Linux (20 % on Windows, 30 % on macOS, whose runners vary more)
and 10 % for memory. The `reference` budgets are the plain medians over several CI runs (three for
the current ones), so they describe the usual runner, as the `startup_ms` budgets do. A figure from
one run may come from a fast machine, and then every ordinary one counts as slow. A busy or slower
machine exceeds the timings, so read a local run's numbers rather than its verdicts, or pass a
budget file of its own. When an improvement lands, lower the budget to the new figure in the same
change, so the next regression is measured from there.

For scale, the Linux runner measured the NativeAOT demo at about 215 ms from process start to first
paint, with a 109 MB working set and a 3.1 MB managed heap. The 1 000-control fixture took about
330 ms, 113 MB and 1.2 MB.

### Limits on Linux

On Linux, a profile with limits runs each process in a transient systemd scope with
`MemoryMax=<memory_mb>M`, `MemorySwapMax=0` (swap would hide the limit) and
`CPUQuota=<cpus × 100>%`. The .NET runtime reads the quota back as its processor count, and the
report's `processors` field shows it (1 for `low` and `tiny`). The harness first tries the user's
own manager (`systemd-run --user --scope`), then the system one through `sudo -n systemd-run --scope
--uid=… --gid=…`, which is the route on CI runners, where the process still runs as the calling user.
If neither works, `--cgroup auto` measures without limits and records `"constrained": false` in the
results, while `--cgroup require` fails. Windows and macOS have no cgroups, so they measure
unconstrained, and only the `desktop` profile is budgeted there.

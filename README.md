# .NET WASM Bench

Compare browser WebAssembly performance, managed allocations, linear memory and download size across .NET versions. MSBuild publishes a separate Release app for every framework, runtime and workload. For example, the GameLoop download excludes Autofac, the JSON workloads and the 10,000 types used for reflection.

[Latest full run](history/20261226-135045-072938.csv) · [Run analysis](history/20261226-135045-072938.md) · [Previous full run](history/20261225-190032-796850.csv) · [Compare in the local dashboard](http://127.0.0.1:8077/?report=20261226-135045-072938.csv&compare=20261225-190032-796850.csv)

## View the results

Use Python 3.14 or later for the standard library Zstandard module. Run these PowerShell commands from the repository root.

```powershell
python -m venv .venv
$py = '.\.venv\Scripts\python.exe'
& $py -m pip install -r requirements.txt
& $py dashboard.py
```

Open [the dashboard](http://127.0.0.1:8077). You can browse the checked-in history without installing .NET. The dashboard opens the latest full run, or the latest CSV if there is no complete run.

- Select a metric to compare every workload. Green marks the lowest time, allocation or download size. Capacity and the cold memory ramp are unranked. Select a row for details, then select a column heading to sort it.
- Select a run to open it. Use **+** on another run to compare A and B. **Download CSV** saves the primary run. Refresh the history after running benchmarks from a terminal.
- **Analysis** opens a Markdown file with the same base name as the CSV. Use headings and paragraphs separated by blank lines.
- **New run** opens the settings. Check any combination of workloads. **Select all** and **Clear** keep your version and runtime filters. **Full run settings** resets the filters and timing options to the `--all` defaults. Press **Run 225** to start. The dashboard reuses published apps and builds missing ones. Select **Rebuild** after changing the source.
- Leave **Calls per sample** on Auto for three calls per base workload and one per game scenario. HeapGrowth always uses its fixed ramp. GC options appear when the entire selection supports them.
- The dashboard saves each completed combination and updates the table during the run. You can close the tab and reopen it while the Python server stays running.

## Set up the SDKs and browser

Install Chrome or Edge for measurements. Chrome is the default. Pass `--browser msedge` to either Python script for Edge. For `--browser chromium`, run `& $py -m playwright install chromium` first. The dashboard accepts a custom port, for example `--port 9000`.

Set the SDK paths in the shell that starts the dashboard or runner. Both variables fall back to `dotnet` on PATH. The following example assumes SDK 11 is on PATH. Adjust the paths to match your installation. A full publish also needs the [Spine runtime and models](#spine-skeleton-loading-and-animation).

```powershell
$env:DOTNET_11 = 'dotnet'
$env:DOTNET_12 = 'D:\prog\dotnet-sdk-12.0.100-alpha.1.26624.101-win-x64\dotnet.exe'
$feed = 'https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet12/nuget/v3/index.json'

& $env:DOTNET_11 workload install wasm-tools wasm-tools-net10
& $env:DOTNET_12 workload install wasm-tools --skip-manifest-update --source $feed --source https://api.nuget.org/v3/index.json
```

If you already have the local SDK 11 copy with workloads installed, set `$env:DOTNET_11 = (Resolve-Path .\artifacts\sdk11\dotnet.exe).Path`. The `artifacts/` folder is local. The .NET 12 restore feed is configured in [Directory.Build.props](src/Directory.Build.props). The workload installer needs the feed separately.

To keep local paths between sessions, create an optional `bench.env` next to `bench.py`. Use one unquoted `NAME=path` per line for `DOTNET_11`, `DOTNET_12`, `SpineRuntimesDir` and `SpineModelsDir`. Git ignores this file. Shell variables take precedence.

Use SDK 11 for both net10.0 and net11.0. The SDK 12 alpha used here requested an unavailable 11.0.0-rc.1.26453.118 reference pack for net11.0. Restart the dashboard after setting the environment variables.

| Target | Runtime modes |
| --- | --- |
| net10.0 | `mono`, `mono-jiterpreter`, `mono-aot` |
| net11.0 | `mono`, `mono-jiterpreter`, `mono-aot`, `coreclr` |
| net12.0 | `coreclr`, `native-aot` |

- `mono` uses the Mono interpreter with `BlazorWebAssemblyJiterpreter=false`. The dashboard labels it **Interpreter**.
- `mono-jiterpreter` sets `BlazorWebAssemblyJiterpreter=true` without enabling AOT. The [Jiterpreter](https://devblogs.microsoft.com/dotnet/asp-net-core-updates-in-dotnet-8-preview-2/#improved-blazor-webassembly-performance-with-the-jiterpreter) compiles hot interpreter paths to WebAssembly at run time. Keep warmup and batch settings identical when comparing modes. Download sizes exclude code generated inside the browser.
- `mono-aot` sets `RunAOTCompilation=true`. Mono compiles code during publication and can still interpret code left out of AOT compilation.
- `coreclr` sets `UseMonoRuntime=false`. On .NET 11, default builds use the prebuilt runtime pack. Custom memory settings trigger relinking. A [linker descriptor](src/CoreCLR11.LinkDescription.xml) preserves the timer handler needed to generate `SystemJS_ExecuteTimerCallback`. The .NET 12 alpha uses its Release defaults, including ReadyToRun. This affects version comparisons.
- `native-aot` sets `PublishAot=true`. SDK 11.0.101 reports NETSDK1203 for browser-wasm in this mode.

## Run benchmarks from PowerShell

`--all` runs all 25 workloads on nine framework/runtime pairs and saves 225 rows in one `history/<timestamp>.csv`. These defaults match the recorded Full run.

| Workloads | Rows | Warmup batches | Measured batches | Calls per batch |
| --- | ---: | ---: | ---: | ---: |
| 20 base workloads | 180 | 3 | 21 | 3 |
| AssetChurn, SpineBinary, SpineCrowd, SpineJson | 36 | 3 | 21 | 1 |
| HeapGrowth | 9 | 0 | 64 | 1 |

The HTTP workload uses a 1 MiB JSON payload. Both memory scenarios use 448 MiB of initial capacity, 100 MiB linear increments and default GC settings. Explicit timing options override the defaults except for the fixed HeapGrowth ramp. Filters narrow the selection and keep the same per-workload defaults.

```powershell
# Publish and run the complete matrix
& $py bench.py --all

# Repeat the complete matrix with existing builds
& $py bench.py --all --no-build

# Only .NET 12, using existing builds
& $py bench.py --all --framework net12.0 --no-build

# Compare GameLoop across all versions
& $py bench.py --all --workload GameLoop --warmup 5 --samples 31 --batch 10 --reuse

# Run all 50 Jiterpreter combinations on .NET 10 and 11
& $py bench.py --all --runtime mono-jiterpreter --reuse

# Compare all three Mono modes on the same game loop
& $py bench.py --all --runtime mono mono-jiterpreter mono-aot --workload GameLoop `
    --reuse --warmup 3 --samples 21 --batch 3

# Reflection on both .NET 12 runtimes
& $py bench.py --framework net12.0 --runtime coreclr native-aot `
    --workload GenericClasses GenericClassesLevel2 --warmup 3 --samples 21 --batch 3

# Compare Autofac registration strategies
& $py bench.py --framework net12.0 --runtime coreclr native-aot `
    --workload AutofacGeneratedFactories AutofacGeneratedFactoriesRegisterEachTime `
    --warmup 3 --samples 21 --batch 1
```

With no arguments, `bench.py` runs GameLoop on .NET 11 CoreCLR. By default the CLI publishes every selected app. Use `--reuse` to publish only missing apps or `--no-build` to require existing builds. Pass `--dotnet <path>` to override both SDK variables for one command. See `& $py bench.py --help` for workload names and filters.

## Game scenarios

[Open the full report in the local dashboard](http://127.0.0.1:8077/?report=20261226-135045-072938.csv) · [Spine and memory analysis](history/20261226-135045-072938.md#simulation-and-animation)

The full run includes these five scenarios. To run a subset, select one in the dashboard or pass one or more names to `--workload`.

### WASM memory growth

[View WASM capacity in the dashboard](http://127.0.0.1:8077/?report=20261226-135045-072938.csv&metric=wasm_after)

```powershell
# SDK growth policy, 448 MiB start
$env:BenchGrowthMiB = '0'
& $py bench.py --all --workload HeapGrowth AssetChurn --warmup 3 --samples 21 --batch 1

# Linear growth, 448 MiB start
$env:BenchGrowthMiB = '100'
& $py bench.py --all --workload HeapGrowth AssetChurn --warmup 3 --samples 21 --batch 1
Remove-Item Env:BenchGrowthMiB
```

`HeapGrowth` runs once in a fresh browser profile. It overrides warmup, sample count and batch size with 0, 64 and 1. Each step allocates another 8 MiB managed array, writes one byte every 4 KiB and holds all previous arrays through the final collection. The last step reaches 512 MiB of live payload. Allow additional memory for the runtime, GC and browser. For direct page loads use `?warmup=0&samples=64&batch=1`.

`HeapGrowth` and `AssetChurn` default to a 448 MiB start and a 100 MiB linear growth step. Other workloads keep SDK defaults. Both options are link-time settings in [Directory.Build.props](src/Directory.Build.props). For another workload, pass `-p:BenchInitialMiB=448 -p:BenchGrowthMiB=100` to `dotnet publish` or set the corresponding environment variables before starting the runner or dashboard. Zero selects the SDK default for that setting. Rebuild after changing either value. The publish directory is shared, so `--reuse` and `--no-build` can pick up an earlier configuration.

`BenchGrowthMiB=100` passes `-sMEMORY_GROWTH_LINEAR_STEP=104857600` to [Emscripten](https://emscripten.org/docs/tools_reference/settings_reference.html#memory-growth-linear-step). This controls excess capacity when a resize is needed. A larger allocation can require more than one step, and a failed growth attempt can be retried with a smaller increment. The setting does not control managed GC policy. The combined report uses linear growth and a 448 MiB start for all nine builds in both memory scenarios.

Use the **WASM** detail tab to see when capacity first increased and how many steps caused growth. Compare runs with matching starts. The median, p95 and max refer to individual 8 MiB steps, including allocation and page writes. Capacity sampling happens outside the timer. These numbers include GC and first-use overhead and cannot isolate the cost of a single memory growth operation.

### Asset churn

`AssetChurn` starts with 128 MiB of shared buffers and a 128 MiB level. Each call allocates the next level, touches every 4 KiB and releases the previous level only after its replacement is ready. Both layouts repeat 32 groups of 4 MiB. Layout A uses 64, 192, 768 and 3,072 KiB buffers. Layout B uses 32, 96, 384, 512, 1,024 and 2,048 KiB buffers.

The live payload alternates between 256 MiB at rest and 384 MiB during handoff. Uncollected arrays and runtime overhead can raise the actual memory requirement. This models in-memory buffer turnover, excluding file I/O and decompression. GC runs naturally during the measured transitions. The runner forces collections at the boundaries of the measured phase. Use batch 1 for per-transition latency. **Growth steps** counts measured batches where capacity increased, while **WASM growth** includes setup and warmup. **Retained Δ** measures the change after the final GC.

### GC settings on CoreCLR and Native AOT

[GC and growth experiments](history/20261225-190032-796850.md#additional-experiments) · [Default GC measurements](http://127.0.0.1:8077/?report=20261226-135045-072938.csv&metric=gc_committed)

Select **HeapGrowth** or **AssetChurn** with **CoreCLR** or **Native AOT** in the dashboard. For .NET 12 you can also select **All compatible**. Rebuild once to pick up the GC controls. Each new page sets the requested options before `dotnet.create()`. The controls leave the runtime defaults unchanged at zero.

```powershell
$jobs = @('--all', '--runtime', 'coreclr', 'native-aot', '--workload', 'HeapGrowth', 'AssetChurn', '--samples', '21')
& $py bench.py @jobs
& $py bench.py @jobs --no-build --gc-conserve 5
& $py bench.py @jobs --no-build --gc-conserve 7
& $py bench.py @jobs --no-build --gc-segment-mib 8
& $py bench.py @jobs --no-build --gc-conserve 5 --gc-segment-mib 8
```

- `--gc-conserve 5` sets [DOTNET_GCConserveMemory](https://learn.microsoft.com/en-us/dotnet/core/runtime-config/garbage-collector#conserve-memory) on a scale of 0–9. A higher value reduces the allocation budget and can trigger more frequent collections. The runner checks the level reported by the runtime.
- `--gc-segment-mib 8` passes the experimental `DOTNET_GCSegmentSize` as hexadecimal bytes. Supported inputs here are 0, 8, 16, 32, 64 and 128 MiB. This requests a segment size. The GC derives its own large object sizes, including rounding up for an individual allocation. This internal knob can change between SDKs.
- For a direct AssetChurn page, append `?warmup=3&samples=21&batch=1&gcConserve=5&gcSegmentMiB=8`. Use a fresh page for each comparison. In an application using the same JS host, call `dotnet.withEnvironmentVariable('DOTNET_GCConserveMemory', '5')` before creating the runtime.

The 8 MiB blocks in HeapGrowth expose a packing boundary. Two arrays with header overhead cannot fit into one 16 MiB segment. The 512 MiB payload is deliberately unchanged across GC profiles. AssetChurn also exercises reclamation of short-lived buffers, so it responds differently to GC settings.

To reproduce the separate packing experiment, subtract 4096 from the byte array length in [HeapGrowth.cs](src/Scenarios/HeapGrowth.cs) and keep all 64 steps. Compare the first growth **step** because the standard workload assumes 8 MiB per step.

Runtime source inspected at dotnet/runtime revision `ba7e71b3cf9` includes [segment defaults](https://github.com/dotnet/runtime/blob/ba7e71b3cf9/src/coreclr/gc/gcinternal.h#L4452-L4462), [large allocation rounding](https://github.com/dotnet/runtime/blob/ba7e71b3cf9/src/coreclr/gc/allocation.cpp#L3250-L3265), [WASM reservations](https://github.com/dotnet/runtime/blob/ba7e71b3cf9/src/coreclr/gc/wasm/gcenv.cpp#L155-L202) and [GC budget tuning](https://github.com/dotnet/runtime/blob/ba7e71b3cf9/src/coreclr/gc/dynamic_tuning.cpp#L1847-L1859). The measurements use the installed runtime packs.

### Spine skeleton loading and animation

Use a local Spine 4.3 runtime checkout and the matching Models folder from the Spine JSON benchmark project. Set both variables before publishing or starting the dashboard. The source and models stay outside this repository.

```powershell
$env:SpineRuntimesDir = 'D:\public-repos\spine-runtimes'
$env:SpineModelsDir = 'D:\prog\spine-json-benchmarks\Models'
& $py bench.py --all --workload SpineBinary SpineJson --reuse --warmup 3 --samples 21 --batch 1

# Only the two additional scenarios, 18 combinations
& $py bench.py --all --workload AssetChurn SpineCrowd --reuse --warmup 3 --samples 21 --batch 1

# All five game scenarios in a new CSV
& $py bench.py --all --workload HeapGrowth SpineBinary SpineJson AssetChurn SpineCrowd `
    --reuse --warmup 3 --samples 21 --batch 1
```

All Spine scenarios load the Raptor atlas and cache the input bytes before warmup. The two loader scenarios create a fresh skeleton definition on each call. `SpineBinary` reads `raptor-pro.skel` from a memory stream. `SpineJson` reads `raptor-pro.json` through a UTF-8 stream reader. The timed work includes JSON decoding and excludes HTTP, atlas parsing, textures and rendering. The checksum covers counts of bones, slots, skins and animations. It detects structural differences without checking every keyframe. **Input** is the raw skeleton file size. Download metrics cover code only. The local publish folder includes the Spine runtime license.

`SpineCrowd` reads the binary skeleton once and creates 100 independent skeletons and animation states sharing one definition. The looping walk animation starts at evenly spaced phases. Each call advances all actors by 1/60 s, applies animation, updates skeleton time and computes world transforms and constraints. The checksum samples quantized head heights. Batch 1 measures a single simulation tick. Rendering, texture uploads and the rest of the game loop are outside this timing, so 16.67 ms is an upper bound for a 60 FPS frame budget.

## Read the measurements

Each app runs in a fresh browser profile. Without `--all`, the CLI defaults to 3 warmup batches and 15 measured batches of 1 call, except for HeapGrowth. The runner divides each batch time by its call count. Increase `--batch` for operations near the timer resolution. Start with `--batch 1` for slow workloads.

| CSV fields | Meaning |
| --- | --- |
| `median_ms`, `p95_ms`, `max_ms` | Median, 95th percentile and maximum of per-call batch means. Loading, warmup and explicit collections between phases are excluded. |
| `allocated_bytes`, `allocated_per_op` | Total managed bytes allocated during the measured batches and average bytes allocated per call. |
| `managed_before`, `managed_peak`, `retained_delta` | Managed bytes after warmup and GC, maximum sampled at batch boundaries, and change after the final GC. Short peaks inside a batch may be missed. |
| `gc0`, `gc1`, `gc2` | Collection counts by generation. GC implementations can account for generations differently. |
| `wasm_before`, `wasm_after`, `wasm_growth` | WASM linear memory capacity in bytes after runtime initialization, after the run, and the difference including warmup. Browser process RSS is outside the measurement. |
| `growth_policy` | Policy detected in the active Emscripten loader. Unknown means the loader format was unrecognized. Older CSVs omit this field. |
| `gc_conserve`, `gc_segment_mib` | Runtime-reported conservation level and requested segment size in MiB. Zero selects defaults. Available for the two CoreCLR and Native AOT memory scenarios. |
| `gc_committed`, `gc_fragmented` | Bytes reported by GC.GetGCMemoryInfo after the final collection. Committed includes unused segment space. Fragmentation counts holes inside the heap. Both are final snapshots and can be much smaller than the WASM high-water mark. |
| `growth_steps`, `first_growth_mib` | Measured batches with a capacity increase in HeapGrowth or AssetChurn. Only HeapGrowth reports the live payload in MiB at the first increase. Zero means no increase. |
| `input_bytes` | Raw model or HTTP payload size, excluding the Spine atlas. |
| `raw`, `gzip`, `br`, `zstd` | Total bytes across unique loaded .wasm, .dll, .js and .mjs files, including the runtime. Each file is compressed separately at levels 9, 9 and 19 respectively. HTML, payloads and headers are excluded. |

Use `Empty` as a baseline for runtime and harness costs. The size difference includes dependencies and trimming effects. Compressed differences can be negative. The dashboard displays three decimal places and the CSV retains the original precision. **Heap rise** is the sampled maximum minus the post-warmup managed baseline. The dashboard derives this and WASM growth for older CSVs too. Missing measurements are hidden or shown as dashes.

Each run appends and flushes one row per successful combination to `history/<timestamp>-partial.csv`. A successful run drops the `-partial` suffix. If the run stops early or some combinations fail, completed rows stay in the partial file. Local JSON files in `artifacts/<timestamp>/` contain individual sample times and file sizes. The runner waits up to 15 minutes for each browser result. If a variant fails, it continues with the remaining jobs and lists failures. The CLI exits with a nonzero status on failure. The dashboard checks the actual combinations to identify a complete run. Compare rows with matching parameters, browser versions and checksums for each workload.

## Workloads

- `GameLoop` creates an array of 4,096 actors and runs 60 movement ticks with boundary collisions per call.
- `LotOfObjects`, `AllocateStrings`, `ManagedArrays`, `NativeArrays`, `LosFragmentation` and `DoGC` exercise allocation and collection. Both array workloads fill 4 MiB. The fragmentation workload releases alternate blocks before allocating larger ones.
- `Json` round-trips 4,096 records using source-generated System.Text.Json metadata. `FileStream` uses the virtual file system. `RequestLargeJsonAsString` includes local HTTP and string deserialization. Set the approximate payload in MiB with `--json-mb`.
- `Events`, `Actions`, `Exceptions`, `AsyncTaskExceptions` and `CompiledFuncExpressions` exercise delegates, exceptions and expression trees.
- `AutofacGeneratedFactories` creates 100 entities via `Func<object, Entity>` in separate scopes of one container. `AutofacGeneratedFactoriesRegisterEachTime` builds a new container per entity. Both verify the constructor argument. See the [linker descriptor](src/Autofac.LinkDescription.xml) and [constructor annotations](src/Factories.cs). Autofac 8.4.0 reports IL2104 and IL3053 during Native AOT publication.
- `GenericClasses` constructs closed generic types through reflection. `GenericClassesLevel2` also constructs and invokes a generic method. Only these workloads generate 10,000 reference types. The [linker descriptor](src/LinkDescription.xml) preserves the types and generic class members. Both workloads ran on the tested .NET 12 Native AOT build despite IL2026 and IL3050 warnings. Recheck the results and checksums when changing types or SDKs.

To add a workload, create `src/Workloads/Name.cs` with a static `Workload` class and a `public static ValueTask<int> Run()` method. Return a deterministic value that depends on the work. See [GameLoop.cs](src/Workloads/GameLoop.cs). Add workload-specific dependencies to [memtest.csproj](src/memtest.csproj) under a condition on `$(Workload)`.

## Run a published app directly

```powershell
python -m http.server 8080 --bind 127.0.0.1 --directory artifacts/net12.0
```

Open [shared container](http://127.0.0.1:8080/native-aot/AutofacGeneratedFactories/publish/wwwroot/?warmup=3&samples=21&batch=1) or [container per entity](http://127.0.0.1:8080/native-aot/AutofacGeneratedFactoriesRegisterEachTime/publish/wwwroot/?warmup=3&samples=21&batch=1). Replace the runtime and workload in the URL to switch apps. Each page runs on load. In DevTools, inspect `window.result` or run another measurement in the same runtime instance.

```js
const rt = getDotnetRuntime(0);
const { Benchmarks } = await rt.getAssemblyExports(rt.getConfig().mainAssemblyName);
JSON.parse(await Benchmarks.Run(3, 21, 1))
```

To publish one app manually, stop the previous server with Ctrl+C and run the following commands.

```powershell
& $env:DOTNET_12 publish src/memtest.csproj -c Release -p:BenchFramework=net12.0 -p:BenchRuntime=native-aot -p:Workload=GameLoop
python -m http.server 8080 --bind 127.0.0.1 --directory artifacts/net12.0/native-aot/GameLoop/publish/wwwroot
```

Open [the benchmark](http://127.0.0.1:8080/?warmup=5&samples=31&batch=10). For a manual `RequestLargeJsonAsString` run, first create the payload with `python jsonserver/generate_json.py 1 <path-to-wwwroot>/payload.json`. Use the Python runner for fresh profiles and code size measurements.

## Game workloads to explore next

1. **Frame pacing.** Initialize the world once, replay fixed inputs and time one tick per sample. Count ticks above 16.67 ms for a 60 FPS target.
2. **Spawning and despawning.** Compare pooling and fresh allocations for the same projectile and effect bursts. Track p95, allocations and retained pool memory.
3. **C# and JavaScript interop.** Send the same transforms individually and in one buffer to isolate frame preparation costs from GPU work.
4. **Level loading.** Repeatedly load a world snapshot, restore references and unload it. Track WASM capacity and memory retained after GC.

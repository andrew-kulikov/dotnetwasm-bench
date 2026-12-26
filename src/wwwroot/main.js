const output = document.querySelector("#output");

try {
  const params = new URLSearchParams(location.search);
  const startup = params.has("startup");
  const start = performance.now();
  const { dotnet } = await import("./_framework/dotnet.js");
  const imported = performance.now();

  if (startup) {
    let entered;
    globalThis.managedEntry = () => { entered = performance.now(); };
    const runtime = await dotnet.create();
    const ready = performance.now();
    await runtime.runMain();
    if (entered === undefined) throw new Error("Missing managed entry timestamp");
    window.result = {
      import_ms: imported - start,
      create_ms: ready - imported,
      main_ms: entered - ready,
      startup_ms: entered - start,
    };
  } else {
    window.result = await runWorkload(dotnet, params);
  }
  output.textContent = JSON.stringify(window.result, null, 2);
} catch (error) {
  window.failure = String(error);
  output.textContent = window.failure;
  console.error(error);
}

async function runWorkload(dotnet, params) {
  const warmup = Number(params.get("warmup") ?? 3);
  const samples = Number(params.get("samples") ?? 15);
  const batch = Number(params.get("batch") ?? 1);

  if (
    ![warmup, samples, batch].every(Number.isSafeInteger) ||
    warmup < 0 ||
    samples < 1 ||
    batch < 1
  ) {
    throw new Error(
      "Expected integer warmup >= 0, samples >= 1 and batch >= 1",
    );
  }

  const conserve = Number(params.get("gcConserve") ?? 0);
  const segment = Number(params.get("gcSegmentMiB") ?? 0);

  if (
    !Number.isInteger(conserve) ||
    conserve < 0 ||
    conserve > 9 ||
    ![0, 8, 16, 32, 64, 128].includes(segment)
  ) {
    throw new Error("Invalid GC settings");
  }

  if (conserve) {
    dotnet.withEnvironmentVariable("DOTNET_GCConserveMemory", String(conserve));
  }

  if (segment) {
    dotnet.withEnvironmentVariable(
      "DOTNET_GCSegmentSize",
      (segment * 1048576).toString(16),
    );
  }

  const runtime = await dotnet.create();
  globalThis.wasmCapacity = () => runtime.localHeapViewU8().byteLength;
  const exports = await runtime.getAssemblyExports(
    runtime.getConfig().mainAssemblyName,
  );
  const wasm_before = runtime.localHeapViewU8().byteLength;
  output.textContent = "Running…";
  const result = JSON.parse(
    await exports.Benchmarks.Run(warmup, samples, batch),
  );
  const wasm_after = runtime.localHeapViewU8().byteLength;

  if ((segment || conserve) && result.gc_conserve !== conserve) {
    throw new Error(
      "GC settings require a current CoreCLR or Native AOT memory workload build",
    );
  }

  if (result.gc_conserve != null) {
    result.gc_segment_mib = segment;
  }

  return {
    warmup,
    samples,
    batch,
    wasm_before,
    wasm_after,
    ...result,
  };
}

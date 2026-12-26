"""Publish, measure in a fresh browser context, and report bytes per code file."""
import argparse
import csv
import gzip
import json
import math
import os
import re
import statistics
import subprocess
from compression import zstd
from copy import copy
from dataclasses import dataclass
from datetime import datetime
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from tempfile import TemporaryDirectory
from threading import Thread
from urllib.parse import urlsplit

import brotli
from playwright.sync_api import Error as BrowserError, sync_playwright

from jsonserver.generate_json import generate_json_file

ROOT = Path(__file__).resolve().parent
PROJECT = ROOT / "src/memtest.csproj"
OUT = ROOT / "artifacts"
HISTORY = ROOT / "history"
GC_SEGMENTS = (0, 8, 16, 32, 64, 128)
WORKLOADS = sorted(p.stem for p in (ROOT / "src/Workloads").glob("*.cs"))
RUNTIMES = {
    "net10.0": ["mono", "mono-jiterpreter", "mono-aot"],
    "net11.0": ["mono", "mono-jiterpreter", "mono-aot", "coreclr"],
    "net12.0": ["coreclr", "native-aot"],
}

@dataclass(frozen=True)
class WorkloadDefaults:
    batch: int = 3
    memory: bool = False
    asset: str | None = None
    fixed_timing: tuple[int, int, int] | None = None


# Only workloads with nonstandard inputs or timing need an entry.
DEFAULTS = {
    "AssetChurn": WorkloadDefaults(batch=1, memory=True),
    "HeapGrowth": WorkloadDefaults(batch=1, memory=True, fixed_timing=(0, 64, 1)),
    "SpineBinary": WorkloadDefaults(batch=1, asset="raptor-pro.skel"),
    "SpineCrowd": WorkloadDefaults(batch=1, asset="raptor-pro.skel"),
    "SpineJson": WorkloadDefaults(batch=1, asset="raptor-pro.json"),
    "RequestLargeJsonAsString": WorkloadDefaults(asset="payload.json"),
}
MEMORY_WORKLOADS = [name for name, defaults in DEFAULTS.items() if defaults.memory]

# Optional machine-local paths. Explicit shell settings take precedence.
local_paths = ROOT / "bench.env"
if local_paths.is_file():
    for line in local_paths.read_text(encoding="utf-8-sig").splitlines():
        key, _, value = line.partition("=")
        if key in ("DOTNET_11", "DOTNET_12") and value.strip():
            os.environ.setdefault(key, value.strip())


def variants(frameworks, modes, workloads):
    for workload in workloads:
        for framework in frameworks:
            for mode in RUNTIMES[framework]:
                if modes and mode not in modes:
                    continue
                yield framework, mode, workload


def published(site):
    return (site / "index.html").is_file() and any((site / "_framework").glob("*.wasm"))


def supports_gc(job):
    return job[1] in ("coreclr", "native-aot") and job[2] in MEMORY_WORKLOADS


def growth_policy(site):
    # Read the active Emscripten loader. Incremental publishes can leave older files alongside it.
    page = (site / "index.html").read_text(encoding="utf-8")
    for path in (site / "_framework").glob("dotnet.native*.js"):
        if path.name not in page:
            continue
        js = path.read_text(encoding="utf-8")
        step = re.search(r"overGrownHeapSize\s*=\s*oldSize\s*\+\s*(\d+)\s*/\s*cutDown", js)
        if step:
            return f"Linear {int(step[1]) / 1048576:g} MiB"
        if re.search(r"overGrownHeapSize\s*=\s*oldSize\s*\*", js):
            return "Geometric"
    return "Unknown"


class Handler(SimpleHTTPRequestHandler):
    def log_message(self, *args):
        pass


def load_page(pw, folder, browser, query, timeout):
    if not published(folder):
        raise FileNotFoundError(f"Publish first: {folder}")
    handler = partial(Handler, directory=folder)
    with TemporaryDirectory() as profile, ThreadingHTTPServer(("127.0.0.1", 0), handler) as server:
        context = pw.chromium.launch_persistent_context(profile, channel=browser, headless=True)
        Thread(target=server.serve_forever, daemon=True).start()
        page = context.pages[0]
        page.on("pageerror", print)
        page.on("console", lambda msg: print(msg.text) if msg.type == "error" else None)
        files = set()
        page.on("response", lambda r: files.add(urlsplit(r.url).path.lstrip("/")) if r.ok else None)
        try:
            page.goto(f"http://127.0.0.1:{server.server_port}/?{query}")
            page.wait_for_function("window.result || window.failure", timeout=timeout)
            error = page.evaluate("window.failure")
            if error:
                raise RuntimeError(error)
            result = page.evaluate("window.result")
            result["browser"] = f"{browser} {context.browser.version}"
        finally:
            server.shutdown()
            context.close()

    return result, files


def measure(pw, folder, args):
    query = f"warmup={args.warmup}&samples={args.samples}&batch={args.batch}"
    if args.gc_conserve or args.gc_segment_mib:
        query += f"&gcConserve={args.gc_conserve}&gcSegmentMiB={args.gc_segment_mib}"
    # Reflection and large JSON can take several minutes on CoreCLR WASM.
    result, files = load_page(pw, folder, args.browser, query, timeout=900_000)
    code = {name: sizes((folder / name).read_bytes()) for name in sorted(files)
            if name.endswith((".js", ".mjs", ".wasm", ".dll"))}
    if not any(name.endswith(".wasm") for name in code):
        raise RuntimeError("No WebAssembly module loaded")
    return result, code


def sizes(data):
    return dict(raw=len(data), gzip=len(gzip.compress(data, compresslevel=9, mtime=0)),
                br=len(brotli.compress(data, quality=9)), zstd=len(zstd.compress(data, level=19)))


def run_settings(args, workload):
    args = copy(args)
    defaults = DEFAULTS.get(workload, WorkloadDefaults())
    if defaults.fixed_timing:
        args.warmup, args.samples, args.batch = defaults.fixed_timing
    elif args.batch is None:
        args.batch = defaults.batch
    args.asset = defaults.asset
    return args


def publish(args, framework, runtime, workload):
    site = OUT / framework / runtime / workload / "publish/wwwroot"
    if not args.no_build and (not args.reuse or not published(site)):
        sdk = "DOTNET_12" if framework == "net12.0" else "DOTNET_11"
        dotnet = args.dotnet or os.getenv(sdk, "dotnet")
        command = [dotnet, "publish", str(PROJECT), "-c", "Release", "-v:q",
                   f"-p:BenchFramework={framework}", f"-p:BenchRuntime={runtime}",
                   f"-p:Workload={workload}"]
        if args.compact:
            OUT.mkdir(exist_ok=True)
            with TemporaryDirectory(dir=OUT) as build:
                subprocess.run([*command, f"-p:BaseIntermediateOutputPath={build}/obj/",
                                f"-p:BaseOutputPath={build}/bin/"], check=True)
        else:
            subprocess.run(command, check=True)
    return site


def run(pw, args, framework, runtime, workload):
    args = run_settings(args, workload)
    site = publish(args, framework, runtime, workload)
    if args.asset == "payload.json":
        generate_json_file(args.json_mb, site / args.asset)

    result, code = measure(pw, site, args)
    if args.gc_conserve or args.gc_segment_mib:
        if (result.get("gc_conserve"), result.get("gc_segment_mib")) != (args.gc_conserve, args.gc_segment_mib):
            raise RuntimeError("GC settings unavailable. Rebuild the memory workloads.")
    for key in ("gc_conserve", "gc_segment_mib", "gc_committed", "gc_fragmented"):
        result.setdefault(key, None)
    times = result.pop("times_ms")
    result.setdefault("growth_steps", None)
    result.setdefault("first_growth_mib", None)
    totals = {k: sum(size[k] for size in code.values()) for k in ("raw", "gzip", "br", "zstd")}
    row = dict(framework=framework, mode=runtime, workload=workload,
               json_mb=args.json_mb if args.asset == "payload.json" else None,
               **result, allocated_per_op=result["allocated_bytes"] / (args.samples * args.batch),
               median_ms=statistics.median(times), p95_ms=sorted(times)[math.ceil(.95 * len(times)) - 1],
               max_ms=max(times), wasm_growth=result["wasm_after"] - result["wasm_before"],
               growth_policy=growth_policy(site),
               input_bytes=(site / args.asset).stat().st_size if args.asset else None,
               **totals)
    return row, times, code


def suite(args, jobs, progress=None):
    """Keep one CSV per run and the detailed, local JSON files outside Git."""
    stamp = datetime.now().strftime("%Y%m%d-%H%M%S-%f")
    report = OUT / stamp
    report.mkdir(parents=True)
    HISTORY.mkdir(exist_ok=True)
    pending = HISTORY / f"{stamp}-partial.csv"
    failures = []
    checksums = {}
    with sync_playwright() as pw, pending.open("x", encoding="utf-8", newline="") as output:
        writer = None
        for index, job in enumerate(jobs, 1):
            name = "-".join(job)
            if progress:
                progress(pending.name, index, name, len(failures))
            print(f"[{index}/{len(jobs)}] {name}", flush=True)
            try:
                row, times, code = run(pw, args, *job)
            except (subprocess.CalledProcessError, BrowserError, RuntimeError, FileNotFoundError) as error:
                print(f"{name} failed: {error}", flush=True)
                failures.append(name)
                continue
            if checksums.setdefault(row["workload"], row["checksum"]) != row["checksum"]:
                print(f"WARNING: {name} has a different checksum")
            print(f"median {row['median_ms']:.4f} ms  p95 {row['p95_ms']:.4f} ms  "
                  f"{row['allocated_per_op']:.0f} B/op  raw {row['raw']}  gzip {row['gzip']}  "
                  f"br {row['br']}  zstd {row['zstd']}", flush=True)
            (report / f"{name}.json").write_text(json.dumps(dict(**row, times_ms=times, files=code), indent=2))
            if writer is None:
                writer = csv.DictWriter(output, fieldnames=row, lineterminator="\n")
                writer.writeheader()
            writer.writerow(row)
            output.flush()
    if writer is None:
        pending.unlink()
        return None, failures
    path = pending if failures else pending.rename(HISTORY / f"{stamp}.csv")
    print(path, flush=True)
    return path, failures


def add_build_options(parser):
    parser.add_argument("--dotnet", help="Override DOTNET_11 / DOTNET_12 for this run")
    parser.add_argument("--framework", nargs="+", choices=RUNTIMES)
    parser.add_argument("--runtime", nargs="+", metavar="MODE",
                        choices=sorted({mode for modes in RUNTIMES.values() for mode in modes}),
                        help="%(choices)s")
    parser.add_argument("--browser", default="chrome", choices=["chrome", "msedge", "chromium"])
    builds = parser.add_mutually_exclusive_group()
    builds.add_argument("--no-build", action="store_true", help="Only use published applications")
    builds.add_argument("--reuse", action="store_true", help="Publish missing applications only")
    parser.add_argument("--compact", action="store_true",
                        help="Use temporary bin and obj directories when publishing")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    add_build_options(parser)
    parser.add_argument("--all", action="store_true",
                        help="Run all workloads on all compatible runtimes")
    parser.add_argument("--workload", nargs="+", choices=WORKLOADS,
                        metavar="NAME", help=", ".join(WORKLOADS))
    parser.add_argument("--warmup", type=int, default=3)
    parser.add_argument("--samples", type=int, help="Measured batches (default 15, with --all 21)")
    parser.add_argument("--batch", type=int, help="Calls per batch (default 1, with --all 3 except Spine and memory workloads)")
    parser.add_argument("--json-mb", type=int, default=1, help="Payload size for RequestLargeJsonAsString")
    parser.add_argument("--gc-conserve", type=int, choices=range(10), default=0, help="GCConserveMemory level")
    parser.add_argument("--gc-segment-mib", type=int, choices=GC_SEGMENTS, default=0,
                        help="Experimental GCSegmentSize in MiB, 0 uses the runtime default")
    args = parser.parse_args()
    frameworks = args.framework or (RUNTIMES if args.all else ["net11.0"])
    workloads = args.workload or (WORKLOADS if args.all else ["GameLoop"])
    if args.samples is None:
        args.samples = 21 if args.all else 15
    if args.batch is None and not args.all:
        args.batch = 1
    if not args.all and not args.runtime and len(frameworks) == 1:
        args.runtime = ["mono" if frameworks[0] == "net10.0" else "coreclr"]
    if args.warmup < 0 or min(args.samples, args.json_mb) < 1 or (args.batch is not None and args.batch < 1):
        parser.error("Use warmup >= 0, samples >= 1, batch >= 1 and json-mb >= 1")

    jobs = list(variants(frameworks, args.runtime, workloads))
    if not jobs:
        parser.error("No compatible combination of framework, runtime and workload")
    if (args.gc_conserve or args.gc_segment_mib) and not all(map(supports_gc, jobs)):
        parser.error("GC options require HeapGrowth or AssetChurn on CoreCLR or Native AOT")
    if "HeapGrowth" in workloads:
        print("HeapGrowth uses 64 steps of 8 MiB each, batch 1, no warmup (512 MiB live).")
    _, failures = suite(args, jobs)
    if failures:
        raise SystemExit("Failed: " + ", ".join(failures))


if __name__ == "__main__":
    main()

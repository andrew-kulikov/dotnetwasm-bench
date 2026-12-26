"""Measure dotnet.js import through managed Main in fresh browser profiles."""
import argparse
import csv
import statistics
from datetime import datetime

import bench


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    bench.add_build_options(parser)
    parser.add_argument("--all", action="store_true", help="Include every compatible framework and runtime")
    parser.add_argument("--samples", type=int, default=10, help="Fresh profiles per runtime (default 10)")
    args = parser.parse_args()
    if args.samples < 1:
        parser.error("Use --samples >= 1")

    frameworks = args.framework or (bench.RUNTIMES if args.all else ["net11.0"])
    modes = args.runtime
    if not (args.all or args.framework or modes):
        modes = ["mono", "coreclr"]
    jobs = list(bench.variants(frameworks, modes, ["Empty"]))
    if not jobs:
        parser.error("No compatible framework and runtime")
    sites = {job: bench.publish(args, *job) for job in jobs}

    folder = bench.HISTORY / "startup"
    folder.mkdir(parents=True, exist_ok=True)
    path = folder / datetime.now().strftime("%Y%m%d-%H%M%S-%f.csv")
    print(path, flush=True)
    totals = {job: [] for job in jobs}
    with bench.sync_playwright() as pw, path.open("x", encoding="utf-8", newline="") as output:
        fields = ["framework", "mode", "workload", "browser", "sample",
                  "import_ms", "create_ms", "main_ms", "startup_ms"]
        writer = csv.DictWriter(output, fieldnames=fields, lineterminator="\n")
        writer.writeheader()
        for i in range(args.samples):
            # Rotate which runtime runs first to spread out machine load effects.
            offset = i % len(jobs)
            for job in jobs[offset:] + jobs[:offset]:
                framework, mode, workload = job
                result, _ = bench.load_page(pw, sites[job], args.browser, "startup", timeout=90_000)
                if "startup_ms" not in result:
                    raise RuntimeError(f"Rebuild {framework} {mode} Empty with startup support")
                totals[job].append(result["startup_ms"])
                writer.writerow(dict(framework=framework, mode=mode, workload=workload,
                                     sample=i + 1, **result))
                output.flush()
                print(f"[{i+1}/{args.samples}] {framework} {mode} {result['startup_ms']:.1f} ms", flush=True)

    for (framework, mode, _), times in totals.items():
        print(f"{framework} {mode} median startup {statistics.median(times):.1f} ms")


if __name__ == "__main__":
    main()

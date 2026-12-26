"""Local control panel. Runs the same Chrome benchmarks as bench.py."""
import argparse
import csv
import json
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from threading import Lock, Thread
from types import SimpleNamespace
from urllib.parse import unquote, urlsplit

import bench

JOBS = list(bench.variants(bench.RUNTIMES, None, bench.WORKLOADS))
running = Lock()
progress = {"running": False}


def run_jobs(args, jobs):
    global progress

    def update(report, index, name, failed):
        global progress
        progress = dict(running=True, report=report, current=name, total=len(jobs),
                        saved=index - 1 - failed, failed=failed)

    try:
        path, failures = bench.suite(args, jobs, update)
        progress = dict(running=False, report=path.name if path else None, failures=failures)
    except Exception as error:
        progress = dict(progress, running=False, error=str(error))
        raise
    finally:
        running.release()


def reports(folder=bench.HISTORY):
    return {p.name: p for p in sorted(folder.glob("*.csv"), reverse=True)
            if p.is_file() and p.stat().st_size}


def describe(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    jobs = {(r["framework"], r["mode"], r["workload"]) for r in rows}
    policies = {r.get("growth_policy") for r in rows}
    loads = {j[2] for j in jobs}
    title = next(iter(loads)) if len(loads) == 1 else f"{len(loads)} workloads"
    policy = next(iter(policies)) if len(policies) == 1 else None
    settings = {(r.get("gc_conserve"), r.get("gc_segment_mib")) for r in rows}
    conserve, segment = next(iter(settings)) if len(settings) == 1 else (None, None)
    if conserve and segment:
        gc = f"Conserve {conserve}" if conserve != "0" else ""
        if segment != "0":
            gc = (gc + f" Seg {segment} MiB").strip()
        gc = gc or "Default GC"
        policy = f"{policy} · {gc}" if policy else gc
        if len(loads) == 1:
            title += " · " + gc
    if loads == set(bench.MEMORY_WORKLOADS) and policy:
        title = "Memory · " + policy
    return dict(count=len(jobs), full=jobs.issuperset(JOBS), title=title, policy=policy,
                notes=path.with_suffix(".md").is_file())


class Dashboard(SimpleHTTPRequestHandler):
    def respond(self, obj, status=200):
        data = json.dumps(obj).encode()
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        path = urlsplit(self.path).path
        if path == "/progress":
            return self.respond(progress)
        if path == "/api":
            ready = [job for job in JOBS if bench.published(bench.OUT.joinpath(*job, "publish/wwwroot"))]
            files = reports()
            return self.respond(dict(jobs=JOBS, ready=ready, memory=bench.MEMORY_WORKLOADS, reports=list(files),
                                     summary={name: describe(path) for name, path in files.items()},
                                     browser=self.server.browser))
        folder = bench.HISTORY
        if path == "/startup":
            return self.respond(list(reports(folder / "startup")))
        if path.startswith(("/startup/rows/", "/startup/csv/")):
            folder /= "startup"
            path = path.removeprefix("/startup")
        if path.startswith(("/rows/", "/csv/", "/notes/")):
            file = reports(folder).get(unquote(path.split("/", 2)[2]))
            if not file:
                return self.send_error(404)
            if path.startswith("/notes/"):
                notes = file.with_suffix(".md")
                if not notes.is_file():
                    return self.send_error(404)
                return self.respond(notes.read_text(encoding="utf-8-sig"))
            if path.startswith("/rows/"):
                with file.open(encoding="utf-8-sig", newline="") as stream:
                    return self.respond(list(csv.DictReader(stream)))
            data = file.read_bytes()
            self.send_response(200)
            self.send_header("Content-Type", "text/csv; charset=utf-8")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)
            return
        super().do_GET()

    def do_POST(self):
        global progress
        # Only the local page can start a build. Never accept commands or paths from the client.
        hosts = {f"{host}:{self.server.server_port}" for host in ("127.0.0.1", "localhost")}
        host = self.headers.get("Host")
        if (self.path != "/run" or host not in hosts or self.headers.get("Origin") != f"http://{host}"
                or self.headers.get_content_type() != "application/json"):
            return self.send_error(403)
        try:
            length = int(self.headers["Content-Length"])
            if not 0 < length < 4096:
                raise ValueError()
            data = json.loads(self.rfile.read(length))
            if not isinstance(data, dict):
                raise ValueError()
            workloads = data.get("workloads", [data.get("workload")])
            if not isinstance(workloads, list) or not workloads or not set(workloads) <= set(bench.WORKLOADS):
                raise ValueError()
            jobs = [(tfm, mode, workload) for tfm, mode, workload in JOBS
                    if data["framework"] in (tfm, "*") and data["mode"] in (mode, "*")
                    and workload in workloads]
            options = {k: int(data[k]) for k in ("warmup", "samples", "json_mb")}
            options["batch"] = None if data["batch"] is None else int(data["batch"])
            options["gc_conserve"] = int(data.get("gc_conserve", 0))
            options["gc_segment_mib"] = int(data.get("gc_segment_mib", 0))
            if options["gc_conserve"] or options["gc_segment_mib"]:
                if (options["gc_conserve"] not in range(10) or options["gc_segment_mib"] not in bench.GC_SEGMENTS
                        or not all(map(bench.supports_gc, jobs))):
                    raise ValueError()
            if (not jobs or not 0 <= options["warmup"] <= 10000
                    or not 1 <= options["samples"] <= 10000
                    or (options["batch"] is not None and not 1 <= options["batch"] <= 10000)
                    or not 1 <= options["json_mb"] <= 128):
                raise ValueError()
        except (ValueError, KeyError, TypeError):
            return self.respond({"error": "Check your run settings."}, 400)

        if not running.acquire(blocking=False):
            return self.respond({"error": "Wait for the current run to finish."}, 409)
        args = SimpleNamespace(**options, browser=self.server.browser, dotnet=None,
                               compact=self.server.compact, no_build=False, reuse=not data.get("rebuild"))
        progress = dict(running=True, total=len(jobs), saved=0, failed=0)
        Thread(target=run_jobs, args=(args, jobs)).start()
        self.respond(progress, 202)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--port", type=int, default=8077)
    parser.add_argument("--browser", choices=["chrome", "msedge", "chromium"], default="chrome")
    parser.add_argument("--compact", action="store_true", help="Use temporary bin and obj directories when publishing")
    args = parser.parse_args()
    handler = partial(Dashboard, directory=bench.ROOT / "dashboard")
    with ThreadingHTTPServer(("127.0.0.1", args.port), handler) as server:
        server.browser = args.browser
        server.compact = args.compact
        print(f"http://127.0.0.1:{server.server_port}/", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass

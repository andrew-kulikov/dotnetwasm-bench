"""Write a TestDto array of approximately the requested size without buffering it."""
import argparse
import json
from pathlib import Path


def generate_json_file(size_mb, filename, pretty=False):
    if size_mb <= 0:
        raise ValueError("Size must be positive")
    target = int(size_mb * 1024 * 1024)
    written = 1
    i = 0
    with Path(filename).open("w", encoding="utf-8", newline="") as output:
        output.write("[")
        while written < target:
            item = {"Id": i, "Name": f"Test {i}", "Value": i}
            if i:
                written += output.write(",\n" if pretty else ",")
            written += output.write(json.dumps(item, indent=2 if pretty else None, separators=(",", ":")))
            i += 1
        output.write("]")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("size_mb", type=float)
    parser.add_argument("output_filename", nargs="?", default="large_json.json")
    parser.add_argument("--pretty", action="store_true")
    args = parser.parse_args()
    generate_json_file(args.size_mb, args.output_filename, args.pretty)

"""Generate the metadata stress payload only for the reflection workloads."""
import sys
from pathlib import Path

output = Path(sys.argv[1])
classes = "".join(f"public class TestClass{i};\n" for i in range(10_000))
if not output.exists() or output.read_text() != classes:
    output.write_text(classes)

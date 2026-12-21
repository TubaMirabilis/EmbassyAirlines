#!/usr/bin/env python3
import sys
from pathlib import Path

def main() -> int:
    if len(sys.argv) != 2:
        print(f"Usage: {Path(sys.argv[0]).name} EXTENSION", file=sys.stderr)
        return 2

    ext = sys.argv[1].lstrip(".")
    pattern = f"*.{ext}"

    for path in Path(".").rglob(pattern):
        if path.is_file():
            print(f"===== {path} =====")
            try:
                print(path.read_text(), end="")
            except UnicodeDecodeError:
                print(path.read_bytes().decode(errors="replace"), end="")
            print()

    return 0

if __name__ == "__main__":
    raise SystemExit(main())
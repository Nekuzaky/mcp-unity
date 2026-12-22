import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACKAGE = ROOT / "Packages" / "com.ravenlink.core"

MAX_FUNCTION_LINES = 60
CHECK_THRESHOLD_LINES = 12
REQUIRED_CHECKS = 2
CHECKED_FOLDERS = ("Editor/Core/", "Editor/Tools/", "Editor/TestRunner/")

SIGNATURE = re.compile(
    r"^(\s{8,})(?:public |private |internal |protected |static |override |sealed |async |unsafe |new )*"
    r"[\w.?]+(?:<.*?>)?(?:\[\])*\s+(\w+)\s*\([^;{]*\)\s*(?:where[^{]*)?$"
)
CHECK = re.compile(r"Debug\.Assert\(|\bthrow\b|\bRequire\w*\(|\bCheck\w*\(")
KEYWORDS = {"if", "for", "foreach", "while", "switch", "catch", "using", "lock", "return", "new", "typeof", "nameof", "sizeof", "default"}


def strip_comments_and_strings(line):
    line = re.sub(r'"(?:[^"\\]|\\.)*"', '""', line)
    line = re.sub(r"'(?:[^'\\]|\\.)+'", "''", line)
    return re.sub(r"//.*$", "", line)


def functions(path):
    lines = path.read_text(encoding="utf-8").splitlines()
    found = []
    for index, line in enumerate(lines):
        match = SIGNATURE.match(line)
        if not match or index + 1 >= len(lines) or lines[index + 1].strip() != "{":
            continue
        name = match.group(2)
        if name in KEYWORDS:
            continue
        depth = 0
        end = index + 1
        for j in range(index + 1, len(lines)):
            cleaned = strip_comments_and_strings(lines[j])
            depth += cleaned.count("{") - cleaned.count("}")
            if depth == 0:
                end = j
                break
        body = [strip_comments_and_strings(l) for l in lines[index + 1:end + 1]]
        found.append({"name": name, "line": index + 1, "length": end - index + 1, "body": body})
    return found


def find_cycles(funcs):
    names = {f["name"] for f in funcs}
    edges = {name: set() for name in names}
    for f in funcs:
        text = "\n".join(f["body"][1:])
        for other in names:
            if re.search(r"(?<![\w.])" + re.escape(other) + r"\s*\(", text):
                edges[f["name"]].add(other)
    cycles = set()
    for start in names:
        stack = [(start, [start])]
        seen_paths = 0
        while stack and seen_paths < 5000:
            node, path = stack.pop()
            seen_paths += 1
            for nxt in edges[node]:
                if nxt == start:
                    cycles.add(tuple(sorted(set(path))))
                elif nxt not in path and len(path) < 6:
                    stack.append((nxt, path + [nxt]))
    return sorted(cycles)


def main():
    problems = []
    stats = {"functions": 0, "checked": 0, "check_total": 0}
    files = sorted((PACKAGE / "Editor").rglob("*.cs")) + sorted((PACKAGE / "Tests").rglob("*.cs"))
    for path in files:
        relative = path.relative_to(PACKAGE).as_posix()
        text = path.read_text(encoding="utf-8")
        for match in re.finditer(r"catch\s*(\([^)]*\))?\s*\{\s*\}", text):
            line = text.count("\n", 0, match.start()) + 1
            problems.append((relative, line, "rule 7", "empty catch block swallows an error"))
        for match in re.finditer(r"\bwhile\s*\(\s*true\s*\)|\bfor\s*\(\s*;\s*;\s*\)", text):
            line = text.count("\n", 0, match.start()) + 1
            problems.append((relative, line, "rule 2", "loop without a fixed upper bound"))

        funcs = functions(path)
        if relative.startswith("Editor/"):
            for f in funcs:
                stats["functions"] += 1
                if f["length"] > MAX_FUNCTION_LINES:
                    problems.append((relative, f["line"], "rule 4", f"{f['name']} is {f['length']} lines (limit {MAX_FUNCTION_LINES})"))
            for cycle in find_cycles(funcs):
                where = next(f["line"] for f in funcs if f["name"] == cycle[0])
                problems.append((relative, where, "rule 1", "recursion: " + " -> ".join(cycle)))
            if relative.startswith(CHECKED_FOLDERS):
                for f in funcs:
                    if f["length"] <= CHECK_THRESHOLD_LINES:
                        continue
                    stats["checked"] += 1
                    count = sum(len(CHECK.findall(l)) for l in f["body"])
                    stats["check_total"] += count
                    if count < REQUIRED_CHECKS:
                        problems.append((relative, f["line"], "rule 5", f"{f['name']} has {count} checks (needs {REQUIRED_CHECKS}: Debug.Assert, validation or throw)"))

    order = {"rule 1": 1, "rule 2": 2, "rule 4": 4, "rule 5": 5, "rule 7": 7}
    problems.sort(key=lambda p: (order[p[2]], p[0], p[1]))
    for relative, line, rule, message in problems:
        print(f"{relative}:{line}: {rule}: {message}")
    average = stats["check_total"] / stats["checked"] if stats["checked"] else 0
    print(f"\n{stats['functions']} functions, {stats['checked']} checked for rule 5 (average {average:.1f} checks), {len(problems)} problem(s)")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())

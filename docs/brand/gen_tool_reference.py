import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EDITOR = ROOT / "Packages" / "com.ravenlink.core" / "Editor"
OUT = ROOT / "docs" / "wiki" / "Tool-Reference.md"

STR = r'"((?:[^"\\]|\\.)*)"'
TOOL = re.compile(r'\[McpTool\(' + STR + r',\s*' + STR + r'(?P<opts>[^\]]*)\)\]')
PARAM = re.compile(r'\[McpParam\(' + STR + r',\s*' + STR + r',\s*' + STR + r'(?P<req>,\s*true)?\)\]')

GROUPS = [
    ("Scene", "Tools/SceneTools.cs", "Objects are addressed by hierarchy path (`Parent/Child`) or by the `id` the tools return. Position and rotation are local unless a tool says otherwise; rotation is euler degrees."),
    ("Components", "Tools/ComponentTools.cs", "`get_properties` and `set_properties` read and write serialized fields by property path (`m_Mass`, `m_LocalPosition.x`, `myField`), the same paths the Inspector uses."),
    ("Assets", "Tools/AssetTools.cs", "Asset paths start with `Assets/` or `Packages/`. Writes are limited to `Assets` and to embedded or local packages."),
    ("Editor", "Tools/EditorTools.cs", "State, Play Mode, the Console, menu items, selection, undo and screenshots."),
    ("Performance", "Tools/StatsTools.cs", "Reads performance and graphics information, so the AI can judge what a level costs."),
    ("Execution", "Tools/ExecutionTools.cs", "Runs C# inside the Editor. Needs **Full access**."),
    ("Build", "Tools/BuildTools.cs", "Builds the active build target. The build blocks the Editor until it ends: start it with `build_player`, read it with `get_build_report`. Needs **Full access** to start."),
    ("Tests", "TestRunner/TestTools.cs", "Needs the Unity Test Framework package in the project. `run_tests` needs **Full access**, because tests run project code."),
    ("Packages", "Tools/PackageTools.cs", "Package Manager operations. Adding or removing needs **Full access**, and usually recompiles."),
]


def unescape(text):
    return text.replace('\\"', '"').replace("\\\\", "\\")


def parse(path):
    source = path.read_text(encoding="utf-8")
    tools = []
    for match in TOOL.finditer(source):
        name, description = unescape(match.group(1)), unescape(match.group(2))
        opts = match.group("opts")
        start = match.end()
        end = source.find("static object", start)
        block = source[start:end]
        params = [
            (unescape(p.group(1)), unescape(p.group(2)), unescape(p.group(3)), bool(p.group("req")))
            for p in PARAM.finditer(block)
        ]
        tools.append({
            "name": name,
            "description": description,
            "read_only": "ReadOnly = true" in opts,
            "destructive": "Destructive = true" in opts,
            "elevated": "Elevated = true" in opts,
            "undoable": "Undoable = true" in opts,
            "params": params,
        })
    return tools


def render():
    lines = [
        "# Tool reference",
        "",
        "Generated from the `[McpTool]` attributes by `docs/brand/gen_tool_reference.py`. Do not edit by hand.",
        "",
        "**read** tools never change the project and keep working in read-only mode. **write** tools can change it and are refused in read-only mode. **destructive** tools can lose work; they are flagged so clients can ask you to confirm. Tools marked **needs Full access** can run code, build or change packages: they are refused unless the Access level in the Server window is *Full access*. **reviewable** tools are the write tools that keep working while *[Review AI changes](Review.md)* is on.",
        "",
    ]
    total = 0
    for title, filename, intro in GROUPS:
        tools = parse(EDITOR / filename)
        total += len(tools)
        lines += ["## " + title, "", intro, ""]
        for tool in tools:
            flags = "read" if tool["read_only"] else ("write, needs Full access" if tool["elevated"] else ("write, destructive" if tool["destructive"] else "write"))
            if tool["undoable"]:
                flags += ", reviewable"
            lines += ["### `" + tool["name"] + "`", "", "*" + flags + "*", "", tool["description"], ""]
            if tool["params"]:
                lines += ["| Argument | Type | Description |", "| --- | --- | --- |"]
                for name, kind, desc, required in tool["params"]:
                    label = "`" + name + "`" + (" (required)" if required else "")
                    lines.append("| " + label + " | " + kind + " | " + desc.replace("|", "\\|") + " |")
                lines.append("")
            else:
                lines += ["No arguments.", ""]
    lines.insert(2, str(total) + " tools.")
    lines.insert(3, "")
    return "\n".join(lines).rstrip() + "\n", total


if __name__ == "__main__":
    text, count = render()
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="utf-8", newline="\n")
    print("wrote", OUT, count, "tools")
    sys.exit(0 if count == 45 else 1)

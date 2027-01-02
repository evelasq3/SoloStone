"""Compile the production MatchOverlay ActorGuiRect resolver and cache against test Unity boundaries."""
from pathlib import Path
import sys

source = Path(__file__).parents[2] / "plugin/MatchOverlay.cs"
text = source.read_text(encoding="utf-8")
start = text.index("    internal static Rect GuiRect(Renderer renderer, int layer)")
end = text.index("    internal enum Align", start)
Path(sys.argv[1]).write_text(
    "using System.Collections.Generic;\n"
    "using System.Runtime.CompilerServices;\n"
    "namespace MatchOverlayBoundary\n{\n"
    "internal static partial class MatchOverlayTests\n{\n"
    + text[start:end]
    + "}\n}\n",
    encoding="utf-8",
)

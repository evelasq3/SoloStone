# event-traces

The frozen SHA trace fixtures (`1.txt`, `19.txt`, `42.txt`, `123.txt`) were retired
in #739 and replaced by behavioral invariants checked directly in
[`EventTraceProof.cs`](../EventTraceProof.cs): trace on/off invariance of the
history/clone hashes, run-to-run determinism of callback traces, well-formed
callback lines, and zero parent/clone callback leaks at the clone boundary.
